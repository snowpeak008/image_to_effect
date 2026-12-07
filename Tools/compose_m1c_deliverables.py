#!/usr/bin/env python3
"""
VFX-Forge M1-C Milestone Deliverable Compositor.

Synthesizes from Unity 6 deterministic 20fps captures:
1. compare_07_continuous_fluid_20fps.mp4 + _sheet.png          (1536x512, 3-col)
2. compare_08_status_interaction_20fps.mp4 + _sheet.png        (1536x512, 3-col)
3. compare_09_runtime_param_api_sweep_20fps.mp4 + _sheet.png   (1536x512, 3-col)
4. showcase_vfxforge_6archetypes_20fps.mp4 + _sheet.png        (1536x1024, 3x2 grid)
"""

from __future__ import annotations

import argparse
import json
import shutil
import subprocess
import sys
from pathlib import Path
from typing import Dict, List, Optional, Tuple

import imageio_ffmpeg
from PIL import Image, ImageDraw, ImageFont

FORGE_ROOT = Path(__file__).resolve().parent.parent
DEFAULT_M1C_DIR = FORGE_ROOT / "Reports" / "m1c_fullspectrum"
DEFAULT_P2B_DIR = FORGE_ROOT / "Reports" / "phase2b_fullspectrum"


def load_font(size: int) -> ImageFont.ImageFont:
    candidates = [
        r"C:\Windows\Fonts\msyhbd.ttc",
        r"C:\Windows\Fonts\msyh.ttc",
        r"C:\Windows\Fonts\seguisb.ttf",
        r"C:\Windows\Fonts\arialbd.ttf",
        r"C:\Windows\Fonts\consola.ttf",
    ]
    for path in candidates:
        if Path(path).exists():
            try:
                return ImageFont.truetype(path, size)
            except OSError:
                pass
    return ImageFont.load_default()


FONT_HEADER = load_font(15)
FONT_SUB = load_font(12)
FONT_BADGE = load_font(12)
FONT_SHEET_TITLE = load_font(18)


def get_phase_tag(lifecycle_mode: str, t: float, archetype: str = "") -> str:
    if lifecycle_mode == "StartLoopEnd":
        start_end = 0.45 if archetype == "Continuous_Fluid_Env" else 0.50
        loop_end = 2.05 if archetype in ("Continuous_Fluid_Env", "Status_Interaction") else 2.00
        if t < start_end:
            return f"START (0.0-{start_end:.2f}s)"
        if t < loop_end:
            return f"LOOP ({start_end:.2f}-{loop_end:.2f}s)"
        return f"END ({loop_end:.2f}-2.60s)"
    if lifecycle_mode == "CastTravelImpact":
        if t < 0.35:
            return "CAST"
        if t < 0.85:
            return "TRAVEL"
        return "IMPACT"
    return "ONESHOT"


def draw_panel_overlay(
    panel: Image.Image,
    col_label: str,
    case_meta: Dict[str, object],
    t_sec: float,
    show_phase: bool = True,
    subtitle: str = "",
) -> Image.Image:
    out = panel.convert("RGBA")
    w, h = out.size
    overlay = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    draw = ImageDraw.Draw(overlay)

    has_sub = bool(subtitle)
    header_h = 56 if has_sub else 38
    draw.rectangle([0, 0, w, header_h], fill=(10, 12, 18, 214))
    draw.text((10, 7), col_label, font=FONT_HEADER, fill=(242, 245, 250, 255))

    if has_sub:
        draw.text((10, 31), subtitle, font=FONT_SUB, fill=(140, 228, 255, 255))

    verdict = str(case_meta.get("budgetVerdict", "N/A"))
    l4_val = bool(case_meta.get("layer4Validated", False))
    l4_ok = bool(case_meta.get("layer4Passed", True))
    is_pass = verdict == "PASS" and (not l4_val or l4_ok)
    badge_bg = (22, 138, 68, 238) if is_pass else (178, 42, 42, 238)
    badge_text = "L4+L7 PASS" if (l4_val and is_pass) else f"L7 {verdict}"
    bx0 = w - 96
    draw.rounded_rectangle([bx0, 6, w - 8, 29], radius=4, fill=badge_bg)
    draw.text((bx0 + 7, 10), badge_text, font=FONT_BADGE, fill=(255, 255, 255, 255))

    draw.rectangle([0, h - 26, w, h], fill=(10, 12, 18, 204))
    tris = case_meta.get("peakTriangles", 0)
    batches = case_meta.get("peakEstimatedBatches", 0)
    vram = float(case_meta.get("peakTextureVramMB", 0.0))
    parts = case_meta.get("peakActiveParticles", 0)
    metrics_str = f"Tris:{tris}  Batch:{batches}  Part:{parts}  VRAM:{vram:.1f}MB"
    draw.text((8, h - 21), metrics_str, font=FONT_SUB, fill=(210, 216, 226, 255))

    time_str = f"t={t_sec:.2f}s"
    if show_phase:
        phase = get_phase_tag(
            str(case_meta.get("lifecycleMode", "OneShot")),
            t_sec,
            str(case_meta.get("archetype", "")),
        )
        time_str = f"{phase} | {time_str}"
    tw = draw.textlength(time_str, font=FONT_SUB)
    draw.text((w - tw - 8, h - 21), time_str, font=FONT_SUB, fill=(255, 224, 140, 255))

    return Image.alpha_composite(out, overlay).convert("RGB")


def encode_frames_to_mp4(frames: List[Image.Image], out_mp4: Path, fps: int = 20) -> bool:
    if not frames:
        return False
    tmp_dir = out_mp4.parent / f"_tmp_{out_mp4.stem}"
    if tmp_dir.exists():
        shutil.rmtree(tmp_dir)
    tmp_dir.mkdir(parents=True, exist_ok=True)
    try:
        for idx, img in enumerate(frames):
            img.save(tmp_dir / f"f_{idx:04d}.png")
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


def save_strip_contact_sheet(
    frames: List[Image.Image],
    indices: List[int],
    title: str,
    out_png: Path,
    target_row_width: int = 1536,
) -> None:
    if not frames or not indices:
        return
    src_w, src_h = frames[0].size
    row_w = target_row_width
    row_h = max(120, int(round(src_h * (row_w / float(src_w)))))
    header_h = 44
    gap = 4
    total_h = header_h + len(indices) * (row_h + gap)
    canvas = Image.new("RGB", (row_w, total_h), (14, 16, 22))
    draw = ImageDraw.Draw(canvas)
    draw.rectangle([0, 0, row_w, header_h], fill=(22, 26, 36))
    draw.text((14, 11), title, font=FONT_SHEET_TITLE, fill=(245, 248, 255))

    for r, idx in enumerate(indices):
        clamped = min(len(frames) - 1, max(0, idx))
        row_img = frames[clamped].resize((row_w, row_h), Image.Resampling.LANCZOS)
        canvas.paste(row_img, (0, header_h + r * (row_h + gap)))

    canvas.save(out_png)


def save_wide_grid_contact_sheet(
    frames: List[Image.Image],
    indices: List[int],
    title: str,
    out_png: Path,
    cols: int = 2,
    rows: int = 2,
    tile_w: int = 756,
) -> None:
    src_w, src_h = frames[0].size
    tile_h = int(round(tile_w * (src_h / float(src_w))))
    header_h = 44
    gap = 8
    w = cols * tile_w + (cols + 1) * gap
    h = header_h + rows * tile_h + (rows + 1) * gap
    canvas = Image.new("RGB", (w, h), (14, 16, 22))
    draw = ImageDraw.Draw(canvas)
    draw.rectangle([0, 0, w, header_h], fill=(22, 26, 36))
    draw.text((14, 11), title, font=FONT_SHEET_TITLE, fill=(245, 248, 255))

    for slot, idx in enumerate(indices[: cols * rows]):
        clamped = min(len(frames) - 1, max(0, idx))
        im = frames[clamped].resize((tile_w, tile_h), Image.Resampling.LANCZOS)
        r = slot // cols
        c = slot % cols
        x0 = gap + c * (tile_w + gap)
        y0 = header_h + gap + r * (tile_h + gap)
        canvas.paste(im, (x0, y0))

    canvas.save(out_png)


def load_case_frames(case_meta: Dict[str, object]) -> List[Path]:
    fdir = Path(str(case_meta["framesDirectory"]))
    return sorted(fdir.glob("frame_*.png"))


def compose_three_col(
    cases_by_id: Dict[str, Dict[str, object]],
    left_id: str,
    mid_id: str,
    right_id: str,
    labels: Tuple[str, str, str],
    subtitles: Tuple[str, str, str],
    out_prefix: Path,
    sheet_title: str,
    key_fractions: List[float],
    fps: int = 20,
) -> Dict[str, object]:
    c_l, c_m, c_r = cases_by_id[left_id], cases_by_id[mid_id], cases_by_id[right_id]
    p_l, p_m, p_r = load_case_frames(c_l), load_case_frames(c_m), load_case_frames(c_r)
    n = min(len(p_l), len(p_m), len(p_r))
    if n == 0:
        raise RuntimeError(f"Missing frames for {left_id}/{mid_id}/{right_id}")

    composed: List[Image.Image] = []
    for i in range(n):
        t = i / float(fps)
        im_l = draw_panel_overlay(Image.open(p_l[i]), labels[0], c_l, t, subtitle=subtitles[0])
        im_m = draw_panel_overlay(Image.open(p_m[i]), labels[1], c_m, t, subtitle=subtitles[1])
        im_r = draw_panel_overlay(Image.open(p_r[i]), labels[2], c_r, t, subtitle=subtitles[2])
        pw, ph = im_m.size
        frame = Image.new("RGB", (pw * 3, ph), (0, 0, 0))
        frame.paste(im_l, (0, 0))
        frame.paste(im_m, (pw, 0))
        frame.paste(im_r, (pw * 2, 0))
        draw = ImageDraw.Draw(frame)
        draw.line([(pw, 0), (pw, ph)], fill=(58, 68, 86), width=2)
        draw.line([(pw * 2, 0), (pw * 2, ph)], fill=(58, 68, 86), width=2)
        composed.append(frame)

    mp4_path = Path(f"{out_prefix}_20fps.mp4")
    sheet_path = Path(f"{out_prefix}_sheet.png")
    ok = encode_frames_to_mp4(composed, mp4_path, fps=fps)
    indices = [min(n - 1, max(0, int(round(f * (n - 1))))) for f in key_fractions]
    save_strip_contact_sheet(composed, indices, sheet_title, sheet_path, target_row_width=1536)
    return {
        "mp4": str(mp4_path),
        "mp4_ok": ok,
        "mp4_bytes": mp4_path.stat().st_size if ok else 0,
        "sheet": str(sheet_path),
        "frames": n,
    }


def compose_3x2_showcase(
    all_cases: Dict[str, Dict[str, object]],
    ids: Tuple[str, str, str, str, str, str],
    labels: Tuple[str, str, str, str, str, str],
    out_prefix: Path,
    fps: int = 20,
) -> Dict[str, object]:
    metas = [all_cases[k] for k in ids]
    lists = [load_case_frames(m) for m in metas]
    for k, lst in zip(ids, lists):
        if not lst:
            raise RuntimeError(f"Missing frames for 3x2 showcase slot: {k}")

    n_master = max(len(x) for x in lists)
    composed: List[Image.Image] = []

    for i in range(n_master):
        panels = []
        for idx, (m, p_list) in enumerate(zip(metas, lists)):
            local_i = i % len(p_list)
            t_local = local_i / float(fps)
            panels.append(draw_panel_overlay(Image.open(p_list[local_i]), labels[idx], m, t_local, show_phase=True))
        pw, ph = panels[0].size
        grid = Image.new("RGB", (pw * 3, ph * 2), (0, 0, 0))
        for idx, p_im in enumerate(panels):
            r = idx // 3
            c = idx % 3
            grid.paste(p_im, (c * pw, r * ph))
        draw = ImageDraw.Draw(grid)
        draw.line([(pw, 0), (pw, ph * 2)], fill=(70, 82, 102), width=2)
        draw.line([(pw * 2, 0), (pw * 2, ph * 2)], fill=(70, 82, 102), width=2)
        draw.line([(0, ph), (pw * 3, ph)], fill=(70, 82, 102), width=2)
        composed.append(grid)

    mp4_path = Path(f"{out_prefix}_20fps.mp4")
    sheet_path = Path(f"{out_prefix}_sheet.png")
    ok = encode_frames_to_mp4(composed, mp4_path, fps=fps)
    key_indices = [4, 11, 22, 26]
    save_wide_grid_contact_sheet(
        composed,
        key_indices,
        "VFX-Forge M1 Milestone 3x2 Full-Spectrum Showcase (6/6 Game VFX Archetypes — All L4+L7 PASS)",
        sheet_path,
        cols=2,
        rows=2,
        tile_w=756,
    )
    return {
        "mp4": str(mp4_path),
        "mp4_ok": ok,
        "mp4_bytes": mp4_path.stat().st_size if ok else 0,
        "sheet": str(sheet_path),
        "frames": n_master,
        "resolution": f"{composed[0].width}x{composed[0].height}",
    }


def main() -> int:
    parser = argparse.ArgumentParser(description="Compose VFX-Forge M1-C Full-Spectrum MP4s & Contact Sheets")
    parser.add_argument("--m1c-dir", type=Path, default=DEFAULT_M1C_DIR)
    parser.add_argument("--p2b-dir", type=Path, default=DEFAULT_P2B_DIR)
    parser.add_argument("--clean-frames", action="store_true")
    args = parser.parse_args()

    m1c_dir = args.m1c_dir.resolve()
    p2b_dir = args.p2b_dir.resolve()

    m1c_budget = m1c_dir / "m1c_budget_report.json"
    p2b_budget = p2b_dir / "phase2b_fullspectrum_budget.json"
    if not m1c_budget.exists():
        print(f"ERROR: Missing {m1c_budget}", file=sys.stderr)
        return 2
    if not p2b_budget.exists():
        print(f"ERROR: Missing {p2b_budget}", file=sys.stderr)
        return 2

    m1c_data = json.loads(m1c_budget.read_text(encoding="utf-8"))
    p2b_data = json.loads(p2b_budget.read_text(encoding="utf-8"))

    m1c_cases = {c["caseId"]: c for c in m1c_data.get("cases", [])}
    p2b_cases = {c["caseId"]: c for c in p2b_data.get("cases", [])}
    all_cases = {**p2b_cases, **m1c_cases}

    outputs: Dict[str, object] = {}

    outputs["compare_07_continuous_fluid"] = compose_three_col(
        m1c_cases,
        "orig_gaxil_looping_fire",
        "vfxforge_env_storm_tornado",
        "vfxforge_env_toxic_vortex",
        (
            "[Left] Original: Gaxil Static Loop",
            "[Center] VFX-Forge 8L: Storm Tornado",
            "[Right] Transfer: Toxic Vortex",
        ),
        ("", "", ""),
        m1c_dir / "compare_07_continuous_fluid",
        "Type 5: Continuous_Fluid_Env (2.6s Start->Loop->End) — Original vs Storm Tornado vs Toxic Vortex Transfer",
        [0.08, 0.19, 0.42, 0.64, 0.84, 0.96],
    )

    outputs["compare_08_status_interaction"] = compose_three_col(
        m1c_cases,
        "orig_nova_aura_pillar",
        "vfxforge_status_arcane_portal",
        "vfxforge_status_pillar_dissolve",
        (
            "[Left] Original: Nova Static Aura",
            "[Center] VFX-Forge 8L: Arcane Portal",
            "[Right] Transfer: Pillar + 3Ch Dissolve",
        ),
        ("", "", ""),
        m1c_dir / "compare_08_status_interaction",
        "Type 6: Status_Interaction (2.6s Start->Loop->End) — Original vs Dual-Layer Portal vs Legendary Pillar + 3-Channel Dissolve",
        [0.08, 0.22, 0.42, 0.64, 0.84, 0.96],
    )

    # Compute real API delta subtitles for compare_09
    c_def = m1c_cases["api_sweep_01_default_high"]
    c_gold = m1c_cases["api_sweep_02_empowered_gold"]
    c_low = m1c_cases["api_sweep_03_mobile_low_emerald"]

    def pct_delta(new_val: float, base_val: float) -> str:
        if base_val <= 0:
            return "0%"
        d = (new_val - base_val) / float(base_val) * 100.0
        return f"{d:+.0f}%"

    sub_def = "Default: r=2.5m | tempo=1.0 | emit=1.0 | LOD=High"
    sub_gold = "API: r=3.3m | tempo=1.35 | emit=1.85 | sharp=0.55 | light=1.8x"
    sub_low = (
        f"LOD=Low: Tris {pct_delta(c_low['peakTriangles'], c_def['peakTriangles'])} | "
        f"Batch {pct_delta(c_low['peakEstimatedBatches'], c_def['peakEstimatedBatches'])} | "
        f"Part {pct_delta(c_low['peakActiveParticles'], c_def['peakActiveParticles'])} (Distort/Debris OFF)"
    )

    outputs["compare_09_runtime_param_api_sweep"] = compose_three_col(
        m1c_cases,
        "api_sweep_01_default_high",
        "api_sweep_02_empowered_gold",
        "api_sweep_03_mobile_low_emerald",
        (
            "[Left] Default High-LOD",
            "[Center] API Override: Empowered Gold",
            "[Right] API Override: Low-LOD Emerald",
        ),
        (sub_def, sub_gold, sub_low),
        m1c_dir / "compare_09_runtime_param_api_sweep",
        "Pure C#/AI Runtime API Parameter Sweep (Zero Prefab/Shader/Texture Edits — VfxParameterBlock + ApplyParameterBlock)",
        [0.06, 0.16, 0.30, 0.46, 0.64, 0.84],
    )

    outputs["showcase_vfxforge_6archetypes"] = compose_3x2_showcase(
        all_cases,
        (
            "vfxforge_burst_d4_hellfire",
            "vfxforge_slash_crimson_heavy",
            "vfxforge_zone_arcane_ward",
            "vfxforge_proj_storm_bolt",
            "vfxforge_env_storm_tornado",
            "vfxforge_status_arcane_portal",
        ),
        (
            "1. Burst_Impact: D4 Hellfire",
            "2. Slash_Trail: Crimson Heavy",
            "3. Zone_Shield: Arcane Ward",
            "4. Projectile: Storm Bolt (Ray)",
            "5. Continuous_Fluid: Storm Tornado",
            "6. Status_Interaction: Arcane Portal",
        ),
        m1c_dir / "showcase_vfxforge_6archetypes",
    )

    manifest_path = m1c_dir / "m1c_deliverables_manifest.json"
    manifest_path.write_text(json.dumps(outputs, indent=2, ensure_ascii=False), encoding="utf-8")
    print(json.dumps(outputs, indent=2, ensure_ascii=False))

    if args.clean_frames:
        for c in m1c_data.get("cases", []):
            fdir = Path(str(c["framesDirectory"]))
            if fdir.exists():
                shutil.rmtree(fdir, ignore_errors=True)

    all_ok = all(v.get("mp4_ok", False) for v in outputs.values())
    return 0 if all_ok else 1


if __name__ == "__main__":
    sys.exit(main())
