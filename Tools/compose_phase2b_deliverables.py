#!/usr/bin/env python3
"""
VFX-Forge Phase 2B Full-Spectrum Deliverable Compositor.

Synthesizes from Unity 6 deterministic 20fps captures:
1. compare_01_burst_fluid_20fps.mp4 + _sheet.png          (1536x512, 3-col)
2. compare_02_slash_trail_20fps.mp4 + _sheet.png          (1536x512, 3-col)
3. compare_03_zone_shield_20fps.mp4 + _sheet.png          (1536x512, 3-col)
4. compare_04_projectile_lightning_20fps.mp4 + _sheet.png (1536x512, 3-col)
5. compare_05_dual_lighting_camera_20fps.mp4 + _sheet.png (1024x512, 2-col)
6. showcase_vfxforge_4archetypes_20fps.mp4 + _sheet.png   (1024x1024, 2x2 grid)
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
DEFAULT_REPORT_DIR = FORGE_ROOT / "Reports" / "phase2b_fullspectrum"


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


def get_phase_tag(lifecycle_mode: str, t: float) -> str:
    if lifecycle_mode == "StartLoopEnd":
        if t < 0.50:
            return "PHASE: START (0.0-0.5s)"
        if t < 2.00:
            return "PHASE: LOOP (0.5-2.0s)"
        return "PHASE: END (2.0-2.6s)"
    if lifecycle_mode == "CastTravelImpact":
        if t < 0.35:
            return "PHASE: CAST (0.00-0.35s)"
        if t < 0.85:
            return "PHASE: TRAVEL (0.35-0.85s)"
        return "PHASE: IMPACT (0.85-1.60s)"
    return "PHASE: ONESHOT"


def draw_panel_overlay(
    panel: Image.Image,
    col_label: str,
    case_meta: Dict[str, object],
    t_sec: float,
    show_phase: bool = True,
    show_impact_telemetry: bool = False,
) -> Image.Image:
    out = panel.convert("RGBA")
    w, h = out.size
    overlay = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    draw = ImageDraw.Draw(overlay)

    # Top sleek header bar (taller when displaying runtime HitPoint & HitNormal telemetry)
    has_telemetry = show_impact_telemetry and bool(case_meta.get("hasImpactTelemetry", False))
    header_h = 56 if has_telemetry else 40
    draw.rectangle([0, 0, w, header_h], fill=(10, 12, 18, 210))
    draw.text((10, 6), col_label, font=FONT_HEADER, fill=(242, 245, 250, 255))

    if has_telemetry:
        pt_str = str(case_meta.get("impactPointStr", ""))
        n_str = str(case_meta.get("impactNormalStr", ""))
        tele_str = f"Raycast Hit: {pt_str}  |  Normal: {n_str}"
        draw.text((10, 31), tele_str, font=FONT_SUB, fill=(130, 224, 255, 255))

    # Budget badge on top right
    verdict = str(case_meta.get("budgetVerdict", "N/A"))
    l4_val = bool(case_meta.get("layer4Validated", False))
    l4_ok = bool(case_meta.get("layer4Passed", True))
    is_pass = verdict == "PASS" and (not l4_val or l4_ok)
    badge_bg = (22, 138, 68, 235) if is_pass else (178, 42, 42, 235)
    badge_text = "L4+L7 PASS" if (l4_val and is_pass) else (f"L7 {verdict}")
    bx0 = w - 98
    draw.rounded_rectangle([bx0, 7, w - 8, 31], radius=4, fill=badge_bg)
    draw.text((bx0 + 8, 11), badge_text, font=FONT_BADGE, fill=(255, 255, 255, 255))

    # Bottom metrics & timestamp strip
    draw.rectangle([0, h - 26, w, h], fill=(10, 12, 18, 195))
    tris = case_meta.get("peakTriangles", 0)
    batches = case_meta.get("peakEstimatedBatches", 0)
    vram = float(case_meta.get("peakTextureVramMB", 0.0))
    parts = case_meta.get("peakActiveParticles", 0)
    metrics_str = f"Tris:{tris}  Batch:{batches}  Part:{parts}  VRAM:{vram:.1f}MB"
    draw.text((8, h - 21), metrics_str, font=FONT_SUB, fill=(208, 214, 224, 255))

    time_str = f"t={t_sec:.2f}s"
    if show_phase:
        phase = get_phase_tag(str(case_meta.get("lifecycleMode", "OneShot")), t_sec)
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


def save_grid_contact_sheet(
    frames: List[Image.Image],
    indices: List[int],
    title: str,
    out_png: Path,
    cols: int = 3,
    rows: int = 2,
    tile_size: int = 440,
) -> None:
    header_h = 44
    gap = 6
    w = cols * tile_size + (cols + 1) * gap
    h = header_h + rows * tile_size + (rows + 1) * gap
    canvas = Image.new("RGB", (w, h), (14, 16, 22))
    draw = ImageDraw.Draw(canvas)
    draw.rectangle([0, 0, w, header_h], fill=(22, 26, 36))
    draw.text((14, 11), title, font=FONT_SHEET_TITLE, fill=(245, 248, 255))

    for slot, idx in enumerate(indices[: cols * rows]):
        clamped = min(len(frames) - 1, max(0, idx))
        im = frames[clamped].resize((tile_size, tile_size), Image.Resampling.LANCZOS)
        r = slot // cols
        c = slot % cols
        x0 = gap + c * (tile_size + gap)
        y0 = header_h + gap + r * (tile_size + gap)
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
    out_prefix: Path,
    sheet_title: str,
    key_fractions: List[float],
    fps: int = 20,
    show_impact_telemetry: bool = False,
) -> Dict[str, object]:
    c_l, c_m, c_r = cases_by_id[left_id], cases_by_id[mid_id], cases_by_id[right_id]
    p_l, p_m, p_r = load_case_frames(c_l), load_case_frames(c_m), load_case_frames(c_r)
    n = min(len(p_l), len(p_m), len(p_r))
    if n == 0:
        raise RuntimeError(f"Missing frames for {left_id}/{mid_id}/{right_id}")

    composed: List[Image.Image] = []
    for i in range(n):
        t = i / float(fps)
        im_l = draw_panel_overlay(Image.open(p_l[i]), labels[0], c_l, t, show_impact_telemetry=show_impact_telemetry)
        im_m = draw_panel_overlay(Image.open(p_m[i]), labels[1], c_m, t, show_impact_telemetry=show_impact_telemetry)
        im_r = draw_panel_overlay(Image.open(p_r[i]), labels[2], c_r, t, show_impact_telemetry=show_impact_telemetry)
        pw, ph = im_m.size
        frame = Image.new("RGB", (pw * 3, ph), (0, 0, 0))
        frame.paste(im_l, (0, 0))
        frame.paste(im_m, (pw, 0))
        frame.paste(im_r, (pw * 2, 0))
        # Subtle vertical dividers
        draw = ImageDraw.Draw(frame)
        draw.line([(pw, 0), (pw, ph)], fill=(55, 65, 82), width=2)
        draw.line([(pw * 2, 0), (pw * 2, ph)], fill=(55, 65, 82), width=2)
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


def compose_dual_lighting(
    cases_by_id: Dict[str, Dict[str, object]],
    dark_id: str,
    bright_id: str,
    out_prefix: Path,
    fps: int = 20,
) -> Dict[str, object]:
    c_d, c_b = cases_by_id[dark_id], cases_by_id[bright_id]
    p_d, p_b = load_case_frames(c_d), load_case_frames(c_b)
    n = min(len(p_d), len(p_b))
    composed: List[Image.Image] = []
    for i in range(n):
        t = i / float(fps)
        im_d = draw_panel_overlay(Image.open(p_d[i]), "[Dark Dungeon] 50deg Iso ARPG", c_d, t, show_phase=False)
        im_b = draw_panel_overlay(Image.open(p_b[i]), "[Bright Courtyard] 3/4 Action Cam", c_b, t, show_phase=False)
        pw, ph = im_d.size
        frame = Image.new("RGB", (pw * 2, ph), (0, 0, 0))
        frame.paste(im_d, (0, 0))
        frame.paste(im_b, (pw, 0))
        draw = ImageDraw.Draw(frame)
        draw.line([(pw, 0), (pw, ph)], fill=(55, 65, 82), width=2)
        composed.append(frame)

    mp4_path = Path(f"{out_prefix}_20fps.mp4")
    sheet_path = Path(f"{out_prefix}_sheet.png")
    ok = encode_frames_to_mp4(composed, mp4_path, fps=fps)
    key_fractions = [0.06, 0.16, 0.30, 0.48, 0.72, 0.94]
    indices = [min(n - 1, max(0, int(round(f * (n - 1))))) for f in key_fractions]
    save_strip_contact_sheet(
        composed,
        indices,
        "VFX-Forge Layer 6 Dual-Lighting & Dual-Camera Verification (D4 Hellfire Burst)",
        sheet_path,
        target_row_width=1024,
    )
    return {
        "mp4": str(mp4_path),
        "mp4_ok": ok,
        "mp4_bytes": mp4_path.stat().st_size if ok else 0,
        "sheet": str(sheet_path),
        "frames": n,
    }


def compose_2x2_showcase(
    cases_by_id: Dict[str, Dict[str, object]],
    ids: Tuple[str, str, str, str],
    labels: Tuple[str, str, str, str],
    out_prefix: Path,
    fps: int = 20,
) -> Dict[str, object]:
    metas = [cases_by_id[k] for k in ids]
    lists = [load_case_frames(m) for m in metas]
    n_master = max(len(x) for x in lists)
    composed: List[Image.Image] = []

    for i in range(n_master):
        panels = []
        for idx, (m, p_list) in enumerate(zip(metas, lists)):
            local_i = i % len(p_list)
            t_local = local_i / float(fps)
            panels.append(draw_panel_overlay(Image.open(p_list[local_i]), labels[idx], m, t_local, show_phase=True))
        pw, ph = panels[0].size
        grid = Image.new("RGB", (pw * 2, ph * 2), (0, 0, 0))
        grid.paste(panels[0], (0, 0))
        grid.paste(panels[1], (pw, 0))
        grid.paste(panels[2], (0, ph))
        grid.paste(panels[3], (pw, ph))
        draw = ImageDraw.Draw(grid)
        draw.line([(pw, 0), (pw, ph * 2)], fill=(70, 82, 102), width=2)
        draw.line([(0, ph), (pw * 2, ph)], fill=(70, 82, 102), width=2)
        composed.append(grid)

    mp4_path = Path(f"{out_prefix}_20fps.mp4")
    sheet_path = Path(f"{out_prefix}_sheet.png")
    ok = encode_frames_to_mp4(composed, mp4_path, fps=fps)
    key_indices = [3, 8, 16, 22, 34, 46]
    save_grid_contact_sheet(
        composed,
        key_indices,
        "VFX-Forge 8-Layer Full-Spectrum 2x2 Showcase (4 Heterogeneous Archetypes)",
        sheet_path,
        cols=3,
        rows=2,
        tile_size=460,
    )
    return {
        "mp4": str(mp4_path),
        "mp4_ok": ok,
        "mp4_bytes": mp4_path.stat().st_size if ok else 0,
        "sheet": str(sheet_path),
        "frames": n_master,
    }


def main() -> int:
    parser = argparse.ArgumentParser(description="Compose VFX-Forge Phase 2B Full-Spectrum MP4s & Contact Sheets")
    parser.add_argument("--report-dir", type=Path, default=DEFAULT_REPORT_DIR)
    parser.add_argument("--clean-frames", action="store_true")
    args = parser.parse_args()

    report_dir = args.report_dir.resolve()
    budget_json = report_dir / "phase2b_fullspectrum_budget.json"
    if not budget_json.exists():
        print(f"ERROR: Missing {budget_json}", file=sys.stderr)
        return 2

    data = json.loads(budget_json.read_text(encoding="utf-8"))
    cases_by_id = {c["caseId"]: c for c in data.get("cases", [])}

    outputs: Dict[str, object] = {}

    outputs["compare_01_burst_fluid"] = compose_three_col(
        cases_by_id,
        "orig_gaxil_explosion",
        "vfxforge_burst_d4_hellfire",
        "vfxforge_burst_frost_arcane",
        ("[Left] Original: Gaxil 6-Way", "[Center] VFX-Forge 8L: D4 Hellfire", "[Right] Style Transfer: Frost Arcane"),
        report_dir / "compare_01_burst_fluid",
        "Type 1: Burst_Impact (1.6s OneShot) — Original vs VFX-Forge 8L Hellfire vs Frost Arcane Style Transfer",
        [0.06, 0.16, 0.30, 0.48, 0.72, 0.94],
    )

    outputs["compare_02_slash_trail"] = compose_three_col(
        cases_by_id,
        "orig_nova_slash",
        "vfxforge_slash_crimson_heavy",
        "vfxforge_slash_storm_lightning",
        ("[Left] Original: NovaShader Slash", "[Center] VFX-Forge 8L: Crimson Heavy", "[Right] Style Transfer: Storm Lightning"),
        report_dir / "compare_02_slash_trail",
        "Type 2: Slash_Trail (1.0s OneShot) — Original vs VFX-Forge 8L Crimson Heavy vs Storm Lightning Transfer",
        [0.08, 0.20, 0.35, 0.52, 0.72, 0.92],
    )

    outputs["compare_03_zone_shield"] = compose_three_col(
        cases_by_id,
        "orig_nova_barrier",
        "vfxforge_zone_arcane_ward",
        "vfxforge_zone_hell_curse",
        ("[Left] Original: NovaShader Barrier", "[Center] VFX-Forge 8L: Arcane Ward", "[Right] Style Transfer: Hell Curse"),
        report_dir / "compare_03_zone_shield",
        "Type 3: Zone_Shield_Aura (2.6s Start->Loop->End) — Original vs VFX-Forge 8L Arcane Ward vs Hell Curse",
        [0.06, 0.18, 0.38, 0.62, 0.84, 0.96],
    )

    outputs["compare_04_projectile_lightning"] = compose_three_col(
        cases_by_id,
        "orig_unity_lightning",
        "vfxforge_proj_storm_bolt",
        "vfxforge_proj_hellfire_orb",
        ("[Left] Original: UnityLightning", "[Center] VFX-Forge 8L: Storm Bolt", "[Right] Style Transfer: Hellfire Orb"),
        report_dir / "compare_04_projectile_lightning",
        "Type 4: Projectile_Beam (1.6s Cast->Travel->Impact) — Original vs VFX-Forge 8L Storm Bolt vs Hellfire Orb",
        [0.10, 0.28, 0.44, 0.56, 0.74, 0.94],
    )

    outputs["compare_05_dual_lighting_camera"] = compose_dual_lighting(
        cases_by_id,
        "vfxforge_burst_d4_hellfire",
        "vfxforge_burst_bright_3quarter",
        report_dir / "compare_05_dual_lighting_camera",
    )

    if all(
        k in cases_by_id
        for k in ("vfxforge_surface_wall_hit", "vfxforge_surface_slope_hit", "vfxforge_surface_ground_hit")
    ):
        outputs["compare_06_dynamic_impact_surfaces"] = compose_three_col(
            cases_by_id,
            "vfxforge_surface_wall_hit",
            "vfxforge_surface_slope_hit",
            "vfxforge_surface_ground_hit",
            (
                "[Left] Vertical Wall Hit (Normal = -X)",
                "[Center] 45deg Ramp Slope Hit",
                "[Right] Flat Ground Hit (Normal = +Y)",
            ),
            report_dir / "compare_06_dynamic_impact_surfaces",
            "Phase 2C Dynamic Surface Impact API — Same Hellfire Orb Recipe, Zero VFX Changes (Real Physics.Raycast)",
            [0.16, 0.44, 0.55, 0.65, 0.78, 0.94],
            show_impact_telemetry=True,
        )

    outputs["showcase_vfxforge_4archetypes"] = compose_2x2_showcase(
        cases_by_id,
        (
            "vfxforge_burst_d4_hellfire",
            "vfxforge_slash_crimson_heavy",
            "vfxforge_zone_arcane_ward",
            "vfxforge_proj_storm_bolt",
        ),
        (
            "1. Burst_Impact: D4 Hellfire (6-Way)",
            "2. Slash_Trail: Crimson Heavy Cleave",
            "3. Zone_Shield: Arcane Ward (S->L->E)",
            "4. Projectile: Storm Bolt (C->T->I)",
        ),
        report_dir / "showcase_vfxforge_4archetypes",
    )

    manifest_path = report_dir / "phase2b_deliverables_manifest.json"
    manifest_path.write_text(json.dumps(outputs, indent=2, ensure_ascii=False), encoding="utf-8")
    print(json.dumps(outputs, indent=2, ensure_ascii=False))

    if args.clean_frames:
        for c in data.get("cases", []):
            fdir = Path(str(c["framesDirectory"]))
            if fdir.exists():
                shutil.rmtree(fdir, ignore_errors=True)

    all_ok = all(v.get("mp4_ok", False) for v in outputs.values())
    return 0 if all_ok else 1


if __name__ == "__main__":
    sys.exit(main())
