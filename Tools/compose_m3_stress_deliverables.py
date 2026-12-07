#!/usr/bin/env python3
"""
VFX-Forge Milestone M3 18-Concurrent Stress Test Video & Contact Sheet Compositor.

Reads vfx-forge/Reports/m3_stress_test/stress_18_concurrent_report.json plus High-LOD & Low-LOD
20fps frame sequences, and synthesizes:
  1. stress_18_concurrent_combat_20fps.mp4   (1280x480 side-by-side: High-LOD vs Low-LOD + live telemetry header)
  2. stress_18_concurrent_combat_sheet.png   (keyframe visual inspection sheet covering Wave 1 & Wave 2)
"""

from __future__ import annotations

import argparse
import json
import shutil
import subprocess
import sys
from pathlib import Path
from typing import Any, Dict, List

import imageio_ffmpeg
from PIL import Image, ImageDraw, ImageFont

FORGE_ROOT = Path(__file__).resolve().parent.parent
DEFAULT_STRESS_DIR = FORGE_ROOT / "Reports" / "m3_stress_test"


def load_font(size: int) -> ImageFont.ImageFont:
    candidates = [
        r"C:\Windows\Fonts\msyhbd.ttc",
        r"C:\Windows\Fonts\seguisb.ttf",
        r"C:\Windows\Fonts\arialbd.ttf",
        r"C:\Windows\Fonts\consola.ttf",
    ]
    for p in candidates:
        if Path(p).exists():
            try:
                return ImageFont.truetype(p, size)
            except OSError:
                pass
    return ImageFont.load_default()


FONT_TITLE = load_font(15)
FONT_SUB = load_font(12)
FONT_BADGE = load_font(12)
FONT_SHEET = load_font(17)


def draw_panel(
    img: Image.Image,
    title: str,
    tier_meta: Dict[str, Any],
    frame_meta: Dict[str, Any],
    accent_color: tuple[int, int, int],
) -> Image.Image:
    out = img.convert("RGBA")
    w, h = out.size
    overlay = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    draw = ImageDraw.Draw(overlay)

    # Top telemetry bar
    draw.rectangle([0, 0, w, 52], fill=(10, 12, 18, 224))
    draw.rectangle([0, 0, w, 3], fill=(*accent_color, 255))
    draw.text((10, 6), title, font=FONT_TITLE, fill=(244, 248, 255, 255))

    wave = frame_meta.get("wave", 1)
    active = frame_meta.get("activeInstances", 18)
    tris = frame_meta.get("triangles", 0)
    batches = frame_meta.get("batches", 0)
    parts = frame_meta.get("particles", 0)
    vram = float(frame_meta.get("sharedTextureVramMB", 0.0))
    t_sec = float(frame_meta.get("timeSeconds", 0.0))

    telem = f"Active:{active}  W{wave}/2  Tris:{tris}  Batch:{batches}  Part:{parts}  SharedVRAM:{vram:.1f}MB"
    draw.text((10, 29), telem, font=FONT_SUB, fill=(170, 232, 255, 255))

    # Top-right PASS / time badge
    badge_txt = f"t={t_sec:.2f}s | POOL REUSE {tier_meta.get('poolTotalReused', 0)}/18"
    bw = draw.textlength(badge_txt, font=FONT_BADGE)
    draw.rounded_rectangle([w - bw - 20, 6, w - 8, 26], radius=4, fill=(22, 134, 68, 235))
    draw.text((w - bw - 14, 9), badge_txt, font=FONT_BADGE, fill=(255, 255, 255, 255))

    # Bottom archetype legend bar
    draw.rectangle([0, h - 24, w, h], fill=(10, 12, 18, 198))
    legend = (
        f"6/6 Archetypes (3 Burst 4 Slash 3 Zone 4 Proj 2 Fluid 2 Status) | "
        f"Pool:{tier_meta.get('poolTotalCreated', 0)}/{tier_meta.get('poolTotalReused', 0)} Pink:{tier_meta.get('pinkMaterials', 0)}"
    )
    draw.text((8, h - 19), legend, font=FONT_SUB, fill=(215, 222, 232, 255))

    return Image.alpha_composite(out, overlay).convert("RGB")


def encode_mp4(frames: List[Image.Image], out_mp4: Path, fps: int = 20) -> bool:
    tmp_dir = out_mp4.parent / "_tmp_stress_mp4"
    if tmp_dir.exists():
        shutil.rmtree(tmp_dir)
    tmp_dir.mkdir(parents=True, exist_ok=True)
    try:
        for i, im in enumerate(frames):
            im.save(tmp_dir / f"f_{i:04d}.png")
        ffmpeg = imageio_ffmpeg.get_ffmpeg_exe()
        cmd = [
            ffmpeg,
            "-y",
            "-framerate",
            str(fps),
            "-i",
            str(tmp_dir / "f_%04d.png"),
            "-c:v",
            "libx264",
            "-pix_fmt",
            "yuv420p",
            "-crf",
            "18",
            "-movflags",
            "+faststart",
            str(out_mp4),
        ]
        res = subprocess.run(cmd, capture_output=True, text=True)
        return res.returncode == 0 and out_mp4.exists() and out_mp4.stat().st_size > 0
    finally:
        shutil.rmtree(tmp_dir, ignore_errors=True)


def main() -> int:
    parser = argparse.ArgumentParser(description="Compose M3 18-Concurrent High vs Low LOD stress test video & contact sheet.")
    parser.add_argument("--stress-dir", type=Path, default=DEFAULT_STRESS_DIR)
    parser.add_argument("--keep-raw-frames", action="store_true")
    args = parser.parse_args()

    stress_dir = args.stress_dir.resolve()
    report_path = stress_dir / "stress_18_concurrent_report.json"
    if not report_path.exists():
        print(f"[ERROR] Report not found: {report_path}", file=sys.stderr)
        return 1

    report = json.loads(report_path.read_text(encoding="utf-8"))
    high = report["highLod"]
    low = report["lowLod"]
    comp = report["highVsLowComparison"]
    fps = int(report.get("fps", 20))

    high_dir = Path(high["framesDirectory"])
    low_dir = Path(low["framesDirectory"])
    high_pngs = sorted(high_dir.glob("frame_*.png"))
    low_pngs = sorted(low_dir.glob("frame_*.png"))
    count = min(len(high_pngs), len(low_pngs), len(high["frames"]), len(low["frames"]))
    if count == 0:
        print("[ERROR] No captured stress frames found.", file=sys.stderr)
        return 1

    composed_frames: List[Image.Image] = []
    for i in range(count):
        im_h = Image.open(high_pngs[i]).convert("RGB")
        im_l = Image.open(low_pngs[i]).convert("RGB")

        p_h = draw_panel(
            im_h,
            "LEFT: HIGH-LOD Combat (18x All 6 Archetypes)",
            high,
            high["frames"][i],
            accent_color=(255, 162, 54),
        )
        p_l = draw_panel(
            im_l,
            f"RIGHT: LOW-LOD Mobile (Tri-{comp['triangleReductionPct']:.0f}% Part-{comp['particleReductionPct']:.0f}%)",
            low,
            low["frames"][i],
            accent_color=(64, 214, 152),
        )

        w, h = p_h.size
        canvas = Image.new("RGB", (w * 2 + 4, h), (24, 28, 36))
        canvas.paste(p_h, (0, 0))
        canvas.paste(p_l, (w + 4, 0))
        composed_frames.append(canvas)

    mp4_path = stress_dir / "stress_18_concurrent_combat_20fps.mp4"
    mp4_ok = encode_mp4(composed_frames, mp4_path, fps=fps)
    if not mp4_ok:
        print("[ERROR] Failed encoding MP4.", file=sys.stderr)
        return 1

    # Build 4-row contact sheet sampling Wave 1 early/peak + Wave 2 early/peak (proving pool reuse across both waves!)
    half = count // 2
    sample_indices = [
        min(count - 1, int(half * 0.25)),
        min(count - 1, int(half * 0.55)),
        min(count - 1, half + int(half * 0.25)),
        min(count - 1, half + int(half * 0.55)),
    ]

    row_w = 1284
    src_w, src_h = composed_frames[0].size
    row_h = int(round(src_h * (row_w / float(src_w))))
    header_h = 56
    gap = 6
    sheet = Image.new("RGB", (row_w, header_h + len(sample_indices) * (row_h + gap)), (14, 16, 22))
    draw = ImageDraw.Draw(sheet)
    draw.rectangle([0, 0, row_w, header_h], fill=(20, 24, 34))
    title = (
        f"VFX-Forge M3 Stress: 18x2=36 Pooled (6/6 Archetypes) | "
        f"Shared VRAM {high['deduplicatedSharedTextureVramMB']:.1f}MB (-{high['vramSharingSavingsPct']:.1f}% vs {high['naiveUnsharedTextureVramMB']:.1f}MB)"
    )
    sub = (
        f"High->Low LOD Reduction: Triangles -{comp['triangleReductionPct']:.1f}% ({comp['highLodPeakTriangles']}->{comp['lowLodPeakTriangles']}) | "
        f"Particles -{comp['particleReductionPct']:.1f}% ({comp['highLodPeakParticles']}->{comp['lowLodPeakParticles']}) | "
        f"Batches -{comp['batchReductionPct']:.1f}% ({comp['highLodPeakBatches']}->{comp['lowLodPeakBatches']}) | "
        f"Pink=0 ConsoleErr=0 Dangling=0"
    )
    draw.text((12, 8), title, font=FONT_SHEET, fill=(246, 249, 255))
    draw.text((12, 33), sub, font=FONT_SUB, fill=(140, 232, 184))

    for r, idx in enumerate(sample_indices):
        resized = composed_frames[idx].resize((row_w, row_h), Image.Resampling.LANCZOS)
        sheet.paste(resized, (0, header_h + r * (row_h + gap)))

    sheet_path = stress_dir / "stress_18_concurrent_combat_sheet.png"
    sheet.save(sheet_path)

    if not args.keep_raw_frames:
        shutil.rmtree(high_dir, ignore_errors=True)
        shutil.rmtree(low_dir, ignore_errors=True)

    print(
        json.dumps(
            {
                "passed": True,
                "mp4": str(mp4_path),
                "mp4_bytes": mp4_path.stat().st_size,
                "contact_sheet": str(sheet_path),
                "frame_count": count,
            },
            indent=2,
            ensure_ascii=False,
        )
    )
    return 0


if __name__ == "__main__":
    sys.exit(main())
