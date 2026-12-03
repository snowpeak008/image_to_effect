#!/usr/bin/env python3
"""High-quality VFX GIF & multi-panel showcase compositor CLI.

Subcommands:
    single         Compose a single looping VFX GIF with dark-bg optimal palette & info bar.
    grid           Compose a synchronized 2x2 / 4x2 multi-VFX animated overview GIF.
    contact-sheet  Extract key moments from VFX sequences into a high-precision PNG comparison sheet.
"""

from __future__ import annotations

import argparse
import glob
import json
import math
import re
import sys
from pathlib import Path
from typing import Sequence

import numpy as np
from PIL import Image

# Support both `python tools/gifgen/gif_composer.py` and `python -m tools.gifgen.gif_composer`
if __package__ in (None, ""):
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    from overlay_renderer import (  # type: ignore
        draw_single_info_bar,
        render_contact_sheet,
        render_grid_frame,
        resize_frame_lanczos,
    )
    from palette_engine import (  # type: ignore
        PaletteConfig,
        encode_vfx_gif,
        estimate_background_color,
    )
else:
    from .overlay_renderer import (
        draw_single_info_bar,
        render_contact_sheet,
        render_grid_frame,
        resize_frame_lanczos,
    )
    from .palette_engine import (
        PaletteConfig,
        encode_vfx_gif,
        estimate_background_color,
    )


IMAGE_EXTS = {".png", ".jpg", ".jpeg", ".bmp", ".tga", ".webp", ".tif", ".tiff"}


def _natural_sort_key(path: Path) -> list[object]:
    parts = re.split(r"(\d+)", path.name.lower())
    return [int(p) if p.isdigit() else p for p in parts]


def parse_size(spec: str | int) -> tuple[int, int]:
    """Parse '512' -> (512, 512) or '640x360' -> (640, 360)."""
    if isinstance(spec, int):
        if spec < 32:
            raise ValueError(f"Size must be >= 32, got {spec}")
        return spec, spec
    s = str(spec).strip().lower()
    if "x" in s:
        w_str, h_str = s.split("x", 1)
        w, h = int(w_str.strip()), int(h_str.strip())
    else:
        w = h = int(s)
    if w < 32 or h < 32:
        raise ValueError(f"Size dimensions must be >= 32, got {w}x{h}")
    return w, h


def discover_frame_paths(
    frames_dir: str | Path | None = None,
    glob_pattern: str | None = None,
) -> list[Path]:
    """Find and naturally sort image frames from a directory or glob pattern."""
    paths: list[Path] = []
    if glob_pattern:
        matched = [Path(p) for p in glob.glob(glob_pattern, recursive=True)]
        paths = [p for p in matched if p.is_file() and p.suffix.lower() in IMAGE_EXTS]
    elif frames_dir:
        d = Path(frames_dir)
        if not d.exists():
            raise FileNotFoundError(f"Frames path does not exist: {d}")
        if d.is_file():
            paths = [d]
        else:
            paths = [
                p for p in d.iterdir() if p.is_file() and p.suffix.lower() in IMAGE_EXTS
            ]
    else:
        raise ValueError("Either --frames-dir or --glob must be specified.")

    paths.sort(key=_natural_sort_key)
    if not paths:
        src = glob_pattern or str(frames_dir)
        raise FileNotFoundError(f"No supported image frames found in: {src}")
    return paths


def parse_labeled_input(spec: str) -> tuple[str, list[Path]]:
    """Parse 'Label=path_or_glob' or bare 'path_or_glob' into (label, sorted_frame_paths)."""
    if "=" in spec:
        label, raw_src = spec.split("=", 1)
        label = label.strip()
        raw_src = raw_src.strip()
    else:
        raw_src = spec.strip()
        p = Path(raw_src)
        label = p.parent.name if ("*" in raw_src or "?" in raw_src) else p.name

    if any(ch in raw_src for ch in ("*", "?", "[")):
        paths = discover_frame_paths(glob_pattern=raw_src)
    else:
        paths = discover_frame_paths(frames_dir=raw_src)
    return label or "VFX", paths


def load_rgb_frames(
    paths: Sequence[Path],
    target_w: int | None = None,
    target_h: int | None = None,
    fit: str = "contain",
) -> list[Image.Image]:
    """Load image paths as RGB PIL images, optionally resizing sharply with LANCZOS."""
    raw_imgs: list[Image.Image] = []
    for p in paths:
        with Image.open(p) as im:
            # Composite RGBA over black so additive/transparent PNG captures stay clean
            if im.mode in ("RGBA", "LA") or (im.mode == "P" and "transparency" in im.info):
                rgba = im.convert("RGBA")
                bg = Image.new("RGBA", rgba.size, (0, 0, 0, 255))
                rgb = Image.alpha_composite(bg, rgba).convert("RGB")
            else:
                rgb = im.convert("RGB")
            raw_imgs.append(rgb)

    if target_w is None or target_h is None:
        return raw_imgs

    # Match letterbox background to detected dark background of sequence
    sample_arrs = [np.array(raw_imgs[0], dtype=np.uint8)]
    if len(raw_imgs) > 1:
        sample_arrs.append(np.array(raw_imgs[len(raw_imgs) // 2], dtype=np.uint8))
    bg_rgb = tuple(int(v) for v in estimate_background_color(sample_arrs))

    return [
        resize_frame_lanczos(im, target_w, target_h, fit=fit, bg_color=bg_rgb)
        for im in raw_imgs
    ]


def apply_loop_crossfade(
    frames: Sequence[Image.Image], crossfade_frames: int
) -> list[Image.Image]:
    """Apply smooth cosine-eased tail-to-head loop crossfade.

    Blends the last K frames into the first K frames and trims the redundant tail,
    yielding N - K seamlessly looping frames with zero seam jump.
    """
    k = int(crossfade_frames)
    n = len(frames)
    if k <= 0 or n < 4:
        return list(frames)

    k = min(k, (n - 1) // 2)
    if k <= 0:
        return list(frames)

    arrs = [np.array(im, dtype=np.float32) for im in frames]
    out: list[Image.Image] = []

    for i in range(k):
        # Smooth cosine blend: alpha increases from near 0 (tail) to near 1 (head)
        t = (i + 1) / float(k + 1)
        alpha = 0.5 - 0.5 * math.cos(math.pi * t)
        blended = arrs[n - k + i] * (1.0 - alpha) + arrs[i] * alpha
        out.append(Image.fromarray(np.clip(np.rint(blended), 0, 255).astype(np.uint8), mode="RGB"))

    for i in range(k, n - k):
        out.append(frames[i])

    return out


def align_sequence_frames(
    frames: Sequence[Image.Image], target_frames: int, mode: str = "loop"
) -> list[Image.Image]:
    """Align a sequence of frames to `target_frames` via cyclic looping or uniform resampling."""
    n = len(frames)
    if n == target_frames:
        return list(frames)
    if n == 0:
        raise ValueError("Cannot align an empty frame sequence.")

    if mode == "resample":
        if target_frames == 1:
            return [frames[0]]
        indices = np.linspace(0, n - 1, target_frames)
        return [frames[int(round(idx))] for idx in indices]

    # Default: "loop" (cyclic repetition preserves native motion speed)
    return [frames[i % n] for i in range(target_frames)]


def select_keyframe_indices(
    total_frames: int,
    count: int = 4,
    ratios: Sequence[float] | None = None,
) -> list[tuple[int, float]]:
    """Choose representative keyframe indices across a VFX sequence.

    Defaults to `[0.12, 0.38, 0.65, 0.90]` for 4 keyframes so burst VFX skip empty
    spawn frame 0 and showcase build-up, peak, evolution, and dissipation.
    """
    if total_frames <= 0:
        raise ValueError("Sequence has 0 frames.")

    if ratios:
        norm_ratios = [max(0.0, min(1.0, float(r))) for r in ratios]
    elif count == 4:
        norm_ratios = [0.12, 0.38, 0.65, 0.90]
    elif count == 1:
        norm_ratios = [0.5]
    else:
        norm_ratios = list(np.linspace(0.08, 0.92, count))

    result: list[tuple[int, float]] = []
    for r in norm_ratios:
        idx = int(round(r * (total_frames - 1)))
        idx = max(0, min(total_frames - 1, idx))
        result.append((idx, r))
    return result


def run_single(args: argparse.Namespace) -> dict:
    """Execute the `single` subcommand."""
    paths = discover_frame_paths(frames_dir=args.frames_dir, glob_pattern=args.glob)
    target_w, target_h = parse_size(args.size)
    frames = load_rgb_frames(paths, target_w=target_w, target_h=target_h, fit=args.fit)

    if args.crossfade_frames > 0:
        frames = apply_loop_crossfade(frames, args.crossfade_frames)

    n_total = len(frames)
    decorated = [
        draw_single_info_bar(
            im,
            frame_idx=i,
            total_frames=n_total,
            fps=args.fps,
            title=args.title,
            subtitle=args.subtitle,
            progress_bar=not args.no_progress_bar,
            show_counter=not args.no_frame_counter,
            bar_mode=args.bar_mode,
        )
        for i, im in enumerate(frames)
    ]

    rgb_arrays = [np.array(im, dtype=np.uint8) for im in decorated]
    cfg = PaletteConfig(
        palette_mode=args.palette_mode,
        dither=args.dither,
        colors=args.colors,
        dark_floor=args.dark_floor,
        dither_strength=args.dither_strength,
        delta_deadband=args.delta_deadband,
        use_delta=not args.no_delta,
        seed=args.seed,
    )
    report = encode_vfx_gif(
        rgb_arrays,
        out_path=args.out,
        fps=args.fps,
        config=cfg,
        max_mb=args.max_mb,
        loop=args.loop,
    )
    report["command"] = "single"
    report["input_frames"] = len(paths)
    report["crossfade_frames"] = args.crossfade_frames
    return report


def run_grid(args: argparse.Namespace) -> dict:
    """Execute the `grid` subcommand."""
    cell_w, cell_h = parse_size(args.cell_size)
    parsed = [parse_labeled_input(spec) for spec in args.inputs]

    labels: list[str] = []
    sequences: list[list[Image.Image]] = []
    raw_counts: list[int] = []

    for label, paths in parsed:
        seq = load_rgb_frames(paths, target_w=cell_w, target_h=cell_h, fit=args.fit)
        if args.crossfade_frames > 0:
            seq = apply_loop_crossfade(seq, args.crossfade_frames)
        labels.append(label)
        sequences.append(seq)
        raw_counts.append(len(seq))

    target_frames = args.target_frames if args.target_frames else max(raw_counts)
    aligned = [
        align_sequence_frames(seq, target_frames=target_frames, mode=args.align)
        for seq in sequences
    ]

    grid_frames_rgb: list[np.ndarray] = []
    for f_idx in range(target_frames):
        cells = [seq[f_idx] for seq in aligned]
        composed = render_grid_frame(
            cell_images=cells,
            labels=labels,
            cols=args.cols,
            cell_w=cell_w,
            cell_h=cell_h,
            frame_idx=f_idx,
            total_frames=target_frames,
            fps=args.fps,
            header=args.header,
            subheader=args.subheader,
            gap=args.gap,
            progress_bar=not args.no_progress_bar,
        )
        grid_frames_rgb.append(np.array(composed, dtype=np.uint8))

    cfg = PaletteConfig(
        palette_mode=args.palette_mode,
        dither=args.dither,
        colors=args.colors,
        dark_floor=args.dark_floor,
        dither_strength=args.dither_strength,
        delta_deadband=args.delta_deadband,
        use_delta=not args.no_delta,
        seed=args.seed,
    )
    report = encode_vfx_gif(
        grid_frames_rgb,
        out_path=args.out,
        fps=args.fps,
        config=cfg,
        max_mb=args.max_mb,
        loop=args.loop,
    )
    report["command"] = "grid"
    report["cols"] = args.cols
    report["rows"] = int(math.ceil(len(labels) / max(1, min(args.cols, len(labels)))))
    report["labels"] = labels
    report["input_frame_counts"] = raw_counts
    report["align_mode"] = args.align
    return report


def run_contact_sheet(args: argparse.Namespace) -> dict:
    """Execute the `contact-sheet` subcommand."""
    cell_w, cell_h = parse_size(args.cell_size)

    input_specs: list[str] = list(args.inputs or [])
    if args.frames_dir:
        p = Path(args.frames_dir)
        input_specs.append(f"{p.name}={args.frames_dir}")
    if not input_specs:
        raise ValueError("Provide --inputs 'Label=dir' ... or --frames-dir <dir>.")

    ratios: list[float] | None = None
    if args.ratios:
        ratios = [float(x.strip()) for x in args.ratios.split(",") if x.strip()]

    rows_data = []
    labels = []
    for spec in input_specs:
        label, paths = parse_labeled_input(spec)
        total = len(paths)
        picks = select_keyframe_indices(total, count=args.keyframes, ratios=ratios)
        kf_items = []
        for f_idx, ratio in picks:
            img = load_rgb_frames([paths[f_idx]], target_w=cell_w, target_h=cell_h, fit=args.fit)[0]
            kf_items.append((img, f_idx, total, ratio))
        rows_data.append((label, kf_items))
        labels.append(label)

    sheet = render_contact_sheet(
        rows_data=rows_data,
        cell_w=cell_w,
        cell_h=cell_h,
        header=args.header,
        subtitle=args.subtitle,
        gap=args.gap,
    )
    out_path = Path(args.out)
    out_path.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(out_path, format="PNG", compress_level=6)

    return {
        "command": "contact-sheet",
        "out_path": str(out_path),
        "file_size_bytes": out_path.stat().st_size,
        "file_size_mb": round(out_path.stat().st_size / (1024 * 1024), 4),
        "width": sheet.size[0],
        "height": sheet.size[1],
        "rows": len(rows_data),
        "keyframes_per_row": len(rows_data[0][1]) if rows_data else 0,
        "labels": labels,
    }


def _add_palette_args(parser: argparse.ArgumentParser) -> None:
    grp = parser.add_argument_group("Dark-Background Palette & Compression")
    grp.add_argument(
        "--palette-mode",
        choices=("global", "per-frame", "hybrid"),
        default="global",
        help="Palette strategy: 'global' (default, Oklab stratified shared palette + delta), "
        "'per-frame' (local Oklab palette per frame), or 'hybrid'.",
    )
    grp.add_argument(
        "--dither",
        choices=("bayer", "floyd-soft", "floyd", "none"),
        default="bayer",
        help="Dithering mode: 'bayer' (default, dark-masked temporally stable 4x4 ordered), "
        "'floyd-soft' (Floyd-Steinberg with dark-bg lock), 'floyd', or 'none'.",
    )
    grp.add_argument(
        "--colors",
        type=int,
        default=256,
        help="Max palette colors (32..256; 1 slot reserved for delta transparency when enabled).",
    )
    grp.add_argument(
        "--dark-floor",
        type=float,
        default=3.5,
        help="Soft-knee dark background cleanup radius in sRGB units (0 disables). Default: 3.5.",
    )
    grp.add_argument(
        "--dither-strength",
        type=float,
        default=0.65,
        help="Adaptive Bayer dither amplitude multiplier (0.0..1.5). Default: 0.65.",
    )
    grp.add_argument(
        "--delta-deadband",
        type=float,
        default=2.5,
        help="Non-drifting temporal delta stability threshold in sRGB units (0 = lossless delta). Default: 2.5.",
    )
    grp.add_argument(
        "--max-mb",
        type=float,
        default=None,
        help="Optional smart output file-size ceiling in MiB (e.g. 6.0).",
    )
    grp.add_argument(
        "--no-delta",
        action="store_true",
        help="Disable inter-frame transparent delta encoding.",
    )
    grp.add_argument("--loop", type=int, default=0, help="GIF loop count (0 = infinite).")
    grp.add_argument("--seed", type=int, default=42, help="Deterministic RNG seed.")


def build_arg_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        prog="gif_composer.py",
        description="High-quality dark-background VFX animated GIF, multi-VFX grid GIF, "
        "and keyframe contact-sheet compositor.",
    )
    parser.add_argument("--json", action="store_true", help="Print output summary as JSON.")
    sub = parser.add_subparsers(dest="command", required=True)

    # Subcommand 1: single
    p_single = sub.add_parser(
        "single", help="Compose a single high-quality looping VFX GIF."
    )
    src_grp = p_single.add_mutually_exclusive_group(required=True)
    src_grp.add_argument("--frames-dir", help="Directory containing sequential PNG/image frames.")
    src_grp.add_argument("--glob", help="Glob pattern for sequential frames (e.g. 'captures/fb_*.png').")
    p_single.add_argument("--out", required=True, help="Output GIF file path.")
    p_single.add_argument("--fps", type=float, default=20.0, help="Playback FPS (default: 20).")
    p_single.add_argument(
        "--size",
        default="512",
        help="Output frame size as square int (e.g. 512 or 480) or WxH (default: 512).",
    )
    p_single.add_argument(
        "--fit",
        choices=("contain", "cover", "stretch"),
        default="contain",
        help="Aspect-ratio resize fit mode (default: contain).",
    )
    p_single.add_argument("--title", default="", help="English title on bottom info bar.")
    p_single.add_argument("--subtitle", default="", help="English subtitle on bottom info bar.")
    p_single.add_argument(
        "--crossfade-frames",
        type=int,
        default=0,
        help="Tail-to-head smooth crossfade frames for seamless loops (e.g. 4; 0 for burst VFX).",
    )
    p_single.add_argument(
        "--bar-mode",
        choices=("overlay", "footer"),
        default="overlay",
        help="Info bar placement: semi-transparent bottom 'overlay' (default) or appended 'footer'.",
    )
    p_single.add_argument("--no-progress-bar", action="store_true", help="Hide bottom loop progress bar.")
    p_single.add_argument("--no-frame-counter", action="store_true", help="Hide FPS/frame counter readout.")
    _add_palette_args(p_single)

    # Subcommand 2: grid
    p_grid = sub.add_parser(
        "grid", help="Compose a synchronized 2x2 / 4x2 multi-VFX animated grid GIF."
    )
    p_grid.add_argument(
        "--inputs",
        nargs="+",
        required=True,
        help='List of "Label=frames_dir" (or "Label=glob_pattern") entries.',
    )
    p_grid.add_argument("--cols", type=int, default=2, help="Number of grid columns (default: 2).")
    p_grid.add_argument(
        "--cell-size",
        default="360",
        help="Per-cell size as int (e.g. 360) or WxH (default: 360).",
    )
    p_grid.add_argument("--fps", type=float, default=20.0, help="Playback FPS (default: 20).")
    p_grid.add_argument(
        "--align",
        choices=("loop", "resample"),
        default="loop",
        help="Frame-count alignment across directories: 'loop' (default) or 'resample'.",
    )
    p_grid.add_argument(
        "--target-frames",
        type=int,
        default=None,
        help="Optional explicit output frame count for grid alignment.",
    )
    p_grid.add_argument(
        "--crossfade-frames",
        type=int,
        default=0,
        help="Optional per-cell tail-to-head loop crossfade frames before alignment.",
    )
    p_grid.add_argument(
        "--header",
        default="Unity 6 Non-Flipbook VFX Showcase",
        help="Top English showcase header banner.",
    )
    p_grid.add_argument("--subheader", default="", help="Optional secondary English header line.")
    p_grid.add_argument("--gap", type=int, default=3, help="Grid divider gap in pixels (default: 3).")
    p_grid.add_argument(
        "--fit",
        choices=("contain", "cover", "stretch"),
        default="contain",
        help="Per-cell aspect-ratio fit mode (default: contain).",
    )
    p_grid.add_argument("--no-progress-bar", action="store_true", help="Hide bottom loop progress bar.")
    p_grid.add_argument("--out", required=True, help="Output grid GIF file path.")
    _add_palette_args(p_grid)

    # Subcommand 3: contact-sheet
    p_sheet = sub.add_parser(
        "contact-sheet",
        help="Generate a high-precision static PNG keyframe comparison contact sheet.",
    )
    p_sheet.add_argument(
        "--inputs",
        nargs="+",
        default=None,
        help='List of "Label=frames_dir" entries (1 row per VFX).',
    )
    p_sheet.add_argument("--frames-dir", default=None, help="Single frames directory shortcut.")
    p_sheet.add_argument(
        "--keyframes",
        type=int,
        default=4,
        help="Keyframes extracted per VFX row (default: 4).",
    )
    p_sheet.add_argument(
        "--ratios",
        default="",
        help="Optional comma-separated normalized ratios (e.g. '0.12,0.38,0.65,0.90').",
    )
    p_sheet.add_argument(
        "--cell-size",
        default="320",
        help="Per-keyframe panel size as int or WxH (default: 320).",
    )
    p_sheet.add_argument(
        "--fit",
        choices=("contain", "cover", "stretch"),
        default="contain",
        help="Panel aspect-ratio fit mode (default: contain).",
    )
    p_sheet.add_argument(
        "--header",
        default="Unity 6 VFX Keyframe Comparison Sheet",
        help="Top English sheet title.",
    )
    p_sheet.add_argument("--subtitle", default="", help="Optional English subtitle.")
    p_sheet.add_argument("--gap", type=int, default=8, help="Gap between panels in pixels (default: 8).")
    p_sheet.add_argument("--out", required=True, help="Output PNG file path.")

    return parser


def main(argv: Sequence[str] | None = None) -> int:
    parser = build_arg_parser()
    args = parser.parse_args(argv)

    if args.command == "single":
        report = run_single(args)
    elif args.command == "grid":
        report = run_grid(args)
    elif args.command == "contact-sheet":
        report = run_contact_sheet(args)
    else:
        parser.error(f"Unknown command: {args.command}")
        return 2

    if args.json:
        print(json.dumps(report, indent=2))
    else:
        cmd = report["command"]
        out_p = report["out_path"]
        mb = report["file_size_mb"]
        w, h = report["width"], report["height"]
        if cmd == "contact-sheet":
            print(
                f"[gifgen:{cmd}] Saved {out_p} | {w}x{h} PNG | "
                f"{report['rows']} VFX x {report['keyframes_per_row']} keyframes | {mb:.3f} MiB"
            )
        else:
            print(
                f"[gifgen:{cmd}] Saved {out_p} | {w}x{h} GIF | {report['n_frames']} frames @ "
                f"{report['fps']} fps | palette={report['palette_mode']} dither={report['dither']} "
                f"colors={report['colors']} stage={report['size_stage']} | {mb:.3f} MiB"
            )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
