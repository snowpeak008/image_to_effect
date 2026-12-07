#!/usr/bin/env python3
"""
VFX-Forge Universal Flipbook Origin Centroid & Margin Inspector (CC0-1.0)

Reusable CLI utility for automated M3 asset intake and Gate 1 flipbook auditing.
Measures per-frame and sequence-level metrics in Unity UV space (u: 0->1 L->R, v: 0->1 B->T):
  - origin_uv_y: early-frame 10% root energy line (v10), alpha/luma centroid (cy_a),
                 fire/RGB luma centroid (cy_f), and recommended `flipbookOriginUvY`
  - erupt_direction: automatic classification into "+V", "-V", or "radial"
  - min_margin_pct: minimum L/R/T/B safety margin percentage across active frames
  - border_clip_max_alpha: maximum 1px outer border alpha/energy (detects hard square box clipping)
  - active_frames_ratio: ratio of active non-empty frames to total grid cells

Usage examples:
  Single image:
    python vfx-forge/Tools/inspect_flipbook_centroids.py \
      --image vfx-forge/AssetPool/02_Flipbooks_6Way/embergen_gasoline_exp/embergen_gasoline_exp_fire_alpha.png \
      --cols 8 --rows 8 --out report.json

  Full AssetPool audit (EmberGen 6-Way + Unity Labs CC0 continuous fire/smoke/explosion flipbooks):
    python vfx-forge/Tools/inspect_flipbook_centroids.py --audit-pool \
      --out vfx-forge/Reports/gate1_m1b_archetypes_5_6/flipbook_centroids_audit.json
"""

import argparse
import json
import math
import re
import sys
from datetime import datetime, timezone
from pathlib import Path
from typing import Any

import numpy as np
from PIL import Image


def load_flipbook_channels(image_path: Path) -> tuple[np.ndarray, np.ndarray, str, bool]:
    """
    Returns:
      energy_mask: float32 [H, W] in [0, 1] (Alpha if non-constant RGBA, else RGB luminance)
      luma_rgb:    float32 [H, W] in [0, 1] (Rec.709 RGB luminance)
      mode:        original Pillow image mode
      used_alpha:  True if alpha channel carries the silhouette, False if luminance fallback was used
    """
    with Image.open(image_path) as im:
        orig_mode = im.mode
        rgba = im.convert("RGBA")
        arr = np.asarray(rgba, dtype=np.float32) / 255.0

    rgb = arr[:, :, :3]
    alpha = arr[:, :, 3]
    luma = 0.2126 * rgb[:, :, 0] + 0.7152 * rgb[:, :, 1] + 0.0722 * rgb[:, :, 2]

    # Determine whether alpha actually contains transparency variation
    has_alpha_band = orig_mode in {"RGBA", "LA", "PA"}
    alpha_min = float(alpha.min())
    alpha_max = float(alpha.max())
    alpha_has_signal = has_alpha_band and (alpha_max - alpha_min > 0.02)

    if alpha_has_signal:
        return alpha, luma, orig_mode, True
    return luma, luma, orig_mode, False


def infer_grid_from_name(path: Path) -> tuple[int, int] | None:
    m = re.search(r"(\d+)x(\d+)", path.stem.lower())
    if m:
        return int(m.group(1)), int(m.group(2))
    return None


def analyze_frame(
    energy: np.ndarray,
    luma: np.ndarray,
    active_thresh: float = 0.03,
    bbox_thresh: float = 0.04,
) -> dict[str, Any]:
    """
    Analyze one flipbook tile [th, tw] in Unity UV coordinates:
      u in [0, 1] left -> right
      v in [0, 1] bottom -> top (image row th-1 -> row 0)
    """
    th, tw = energy.shape
    max_e = float(energy.max())
    mean_e = float(energy.mean())
    sum_e = float(energy.sum())

    # 1px outer border max value (check hard square box clipping)
    border_max = float(
        max(
            energy[0, :].max(),
            energy[-1, :].max(),
            energy[:, 0].max(),
            energy[:, -1].max(),
        )
    )

    is_active = (max_e >= active_thresh) and (mean_e >= 2e-4) and (sum_e > 1e-3)
    if not is_active:
        return {
            "active": False,
            "max_energy": round(max_e, 5),
            "mean_energy": round(mean_e, 5),
            "border_max_alpha": round(border_max, 5),
        }

    # Build Unity UV coordinate grids (center of each pixel)
    u_vec = (np.arange(tw, dtype=np.float32) + 0.5) / float(tw)
    # Row 0 is top (v ~ 1), Row th-1 is bottom (v ~ 0)
    v_vec = 1.0 - (np.arange(th, dtype=np.float32) + 0.5) / float(th)

    # Silhouette / Alpha-weighted centroid
    w_a = np.where(energy > active_thresh * 0.5, energy, 0.0)
    w_a_sum = float(w_a.sum())
    if w_a_sum <= 1e-6:
        w_a = energy
        w_a_sum = sum_e

    col_mass_a = w_a.sum(axis=0)
    row_mass_a = w_a.sum(axis=1)
    cx_a = float((col_mass_a * u_vec).sum() / w_a_sum)
    cy_a = float((row_mass_a * v_vec).sum() / w_a_sum)

    # Fire / RGB luminance centroid
    w_f = np.where(luma > active_thresh * 0.5, luma, 0.0)
    w_f_sum = float(w_f.sum())
    if w_f_sum > 1e-6:
        cx_f = float((w_f.sum(axis=0) * u_vec).sum() / w_f_sum)
        cy_f = float((w_f.sum(axis=1) * v_vec).sum() / w_f_sum)
    else:
        cx_f, cy_f = cx_a, cy_a

    # Cumulative energy percentiles along +V (bottom row th-1 -> top row 0)
    row_mass_bottom_up = row_mass_a[::-1]
    cdf_v = np.cumsum(row_mass_bottom_up) / max(w_a_sum, 1e-8)

    def v_percentile(q: float) -> float:
        idx = int(np.searchsorted(cdf_v, q))
        idx = min(max(idx, 0), th - 1)
        return float((idx + 0.5) / float(th))

    v05 = v_percentile(0.05)
    v10 = v_percentile(0.10)
    v50 = v_percentile(0.50)
    v90 = v_percentile(0.90)
    v95 = v_percentile(0.95)

    # Cumulative energy percentiles along +U (left -> right)
    cdf_u = np.cumsum(col_mass_a) / max(w_a_sum, 1e-8)

    def u_percentile(q: float) -> float:
        idx = int(np.searchsorted(cdf_u, q))
        idx = min(max(idx, 0), tw - 1)
        return float((idx + 0.5) / float(tw))

    u05 = u_percentile(0.05)
    u95 = u_percentile(0.95)

    # Effective bounding box & four-side margins
    mask = energy >= bbox_thresh
    if not mask.any():
        mask = energy >= max(max_e * 0.15, 1e-4)
    ys, xs = np.where(mask)
    x_min, x_max = int(xs.min()), int(xs.max())
    y_min_img, y_max_img = int(ys.min()), int(ys.max())

    u_min = x_min / float(tw)
    u_max = (x_max + 1) / float(tw)
    # In Unity UV: bottom is y_max_img, top is y_min_img
    v_min = 1.0 - (y_max_img + 1) / float(th)
    v_max = 1.0 - y_min_img / float(th)

    margin_left = u_min
    margin_right = 1.0 - u_max
    margin_bottom = v_min
    margin_top = 1.0 - v_max

    return {
        "active": True,
        "max_energy": round(max_e, 5),
        "mean_energy": round(mean_e, 5),
        "cx_a": round(cx_a, 4),
        "cy_a": round(cy_a, 4),
        "cx_f": round(cx_f, 4),
        "cy_f": round(cy_f, 4),
        "v05": round(v05, 4),
        "v10": round(v10, 4),
        "v50": round(v50, 4),
        "v90": round(v90, 4),
        "v95": round(v95, 4),
        "u05": round(u05, 4),
        "u95": round(u95, 4),
        "bbox_u": [round(u_min, 4), round(u_max, 4)],
        "bbox_v": [round(v_min, 4), round(v_max, 4)],
        "margins": {
            "left": round(margin_left, 4),
            "right": round(margin_right, 4),
            "top": round(margin_top, 4),
            "bottom": round(margin_bottom, 4),
        },
        "border_max_alpha": round(border_max, 5),
    }


def classify_erupt_direction(active_frames: list[dict[str, Any]]) -> tuple[str, dict[str, Any]]:
    """
    Determine primary plume / eruption flow direction ("+V", "-V", or "radial").
    Combines centroid drift, asymmetric top vs bottom envelope expansion, and vertical anchor bias.
    """
    n = len(active_frames)
    if n < 2:
        return "radial", {"reason": "too_few_active_frames"}

    early_end = max(1, min(3, n // 4))
    late_start = max(early_end, int(n * 0.40))
    late_end = max(late_start + 1, int(n * 0.85))

    early = active_frames[:early_end]
    late = active_frames[late_start:late_end]
    all_mid = active_frames[max(1, n // 5) : max(2, int(n * 0.85))]

    cy_early = float(np.mean([f["cy_a"] for f in early]))
    cy_late = float(np.mean([f["cy_a"] for f in late]))
    delta_cy = cy_late - cy_early

    v95_early = float(np.mean([f["v95"] for f in early]))
    v95_late = float(np.mean([f["v95"] for f in late]))
    v05_early = float(np.mean([f["v05"] for f in early]))
    v05_late = float(np.mean([f["v05"] for f in late]))

    top_growth = v95_late - v95_early
    bot_growth = v05_early - v05_late  # positive when expanding downward

    u_span_early = float(np.mean([f["u95"] - f["u05"] for f in early]))
    u_span_late = float(np.mean([f["u95"] - f["u05"] for f in late]))
    horiz_growth = u_span_late - u_span_early

    # Check if sequence is a continuous rising plume/flame rooted near bottom (looping fluid)
    mean_v10 = float(np.mean([f["v10"] for f in all_mid]))
    mean_v90 = float(np.mean([f["v90"] for f in all_mid]))
    mean_v_span = mean_v90 - mean_v10
    mean_u_span = float(np.mean([f["u95"] - f["u05"] for f in all_mid]))
    mean_cy = float(np.mean([f["cy_a"] for f in all_mid]))

    # Track monotonic drift via linear regression slope of cy_a across first 80% of frames
    seg = active_frames[: max(2, int(n * 0.85))]
    ts = np.linspace(0.0, 1.0, len(seg), dtype=np.float32)
    cys = np.array([f["cy_a"] for f in seg], dtype=np.float32)
    cy_slope = float(np.polyfit(ts, cys, 1)[0]) if len(seg) >= 2 else 0.0

    # Check whether sequence loops back to its starting centroid (centered looping cloud/fireball)
    end_frames = active_frames[max(0, n - early_end) :]
    cy_end = float(np.mean([f["cy_a"] for f in end_frames]))
    v_span_early = float(np.mean([f["v95"] - f["v05"] for f in early]))
    v_span_end = float(np.mean([f["v95"] - f["v05"] for f in end_frames]))
    is_looping_cycle = (abs(cy_end - cy_early) < 0.045) and (abs(v_span_end - v_span_early) < 0.12)

    # Vertical aspect ratio & bottom/top anchoring for looping flame/candle/wispy columns
    is_tall_bottom_rooted = (mean_v_span > mean_u_span * 1.18) and (mean_v10 < 0.28) and (mean_cy < 0.56)
    is_tall_top_rooted = (mean_v_span > mean_u_span * 1.18) and (mean_v90 > 0.72) and (mean_cy > 0.56)

    diag = {
        "cy_early": round(cy_early, 4),
        "cy_late": round(cy_late, 4),
        "cy_end": round(cy_end, 4),
        "delta_cy": round(delta_cy, 4),
        "cy_slope": round(cy_slope, 4),
        "top_growth_v95": round(top_growth, 4),
        "bottom_growth_v05": round(bot_growth, 4),
        "horiz_growth_u": round(horiz_growth, 4),
        "mean_v_span": round(mean_v_span, 4),
        "mean_u_span": round(mean_u_span, 4),
        "is_looping_cycle": is_looping_cycle,
    }

    # Primary classification rules:
    # 1. Continuous looping rising/falling tall column rooted at one end (e.g., CandleSmoke / Flame02)
    if is_tall_bottom_rooted and delta_cy >= -0.05:
        diag["note"] = "looping_tall_bottom_rooted_column"
        return "+V", diag
    if is_tall_top_rooted and delta_cy <= 0.05:
        diag["note"] = "looping_tall_top_rooted_column"
        return "-V", diag

    # 2. Centered looping cycle (e.g., looping FireBall / WispySmoke) -> radial unless strongly asymmetric
    if is_looping_cycle and abs(delta_cy) < 0.12 and max(top_growth, bot_growth) < 0.12:
        diag["note"] = "looping_centered_cycle"
        return "radial", diag

    # 3. Clear upward eruption / rising plume
    if (delta_cy >= 0.06 and top_growth > max(0.08, bot_growth * 1.35)) or (
        cy_slope >= 0.09 and top_growth > max(0.08, bot_growth * 1.25)
    ):
        return "+V", diag

    # 4. Clear downward eruption / falling stream
    if (delta_cy <= -0.06 and bot_growth > max(0.08, top_growth * 1.35)) or (
        cy_slope <= -0.09 and bot_growth > max(0.08, top_growth * 1.25)
    ):
        return "-V", diag

    # 5. Otherwise radial expansion / centered omni-directional burst or disc smoke
    return "radial", diag


def inspect_flipbook(
    image_path: Path,
    cols: int,
    rows: int,
    active_thresh: float = 0.03,
    bbox_thresh: float = 0.04,
    include_per_frame: bool = False,
    rel_base: Path | None = None,
) -> dict[str, Any]:
    energy_atlas, luma_atlas, orig_mode, used_alpha = load_flipbook_channels(image_path)
    h, w = energy_atlas.shape
    tw = w // cols
    th = h // rows
    total_frames = cols * rows

    frames = []
    for idx in range(total_frames):
        r = idx // cols
        c = idx % cols
        e_tile = energy_atlas[r * th : (r + 1) * th, c * tw : (c + 1) * tw]
        l_tile = luma_atlas[r * th : (r + 1) * th, c * tw : (c + 1) * tw]
        f_info = analyze_frame(e_tile, l_tile, active_thresh=active_thresh, bbox_thresh=bbox_thresh)
        f_info["frame"] = idx
        frames.append(f_info)

    active_frames = [f for f in frames if f["active"]]
    active_count = len(active_frames)
    active_ratio = active_count / float(total_frames)

    border_clip_max = float(max(f["border_max_alpha"] for f in frames)) if frames else 0.0

    if active_count == 0:
        return {
            "image": str(image_path.relative_to(rel_base)).replace("\\", "/") if rel_base else str(image_path),
            "resolution": f"{w}x{h}",
            "grid": f"{cols}x{rows}",
            "tile_resolution": f"{tw}x{th}",
            "source_mode": orig_mode,
            "mask_channel": "alpha" if used_alpha else "rgb_luminance",
            "active_frames": 0,
            "total_frames": total_frames,
            "active_frames_ratio": 0.0,
            "origin_uv_y": None,
            "erupt_direction": "empty",
            "min_margin_pct": None,
            "border_clip_max_alpha": round(border_clip_max, 5),
            "border_clip_detected": border_clip_max > 0.02,
        }

    erupt_dir, dir_diag = classify_erupt_direction(active_frames)

    first = active_frames[0]
    early3 = active_frames[: min(3, active_count)]
    early3_v10 = float(np.mean([f["v10"] for f in early3]))
    early3_v90 = float(np.mean([f["v90"] for f in early3]))
    early3_cy_a = float(np.mean([f["cy_a"] for f in early3]))
    early3_cy_f = float(np.mean([f["cy_f"] for f in early3]))
    early3_cx_a = float(np.mean([f["cx_a"] for f in early3]))

    # Recommended flipbookOriginUvY tailored to erupt_direction:
    # - "+V": anchor firmly near root 10% energy line with slight pull toward early core centroid
    #   (aligns closely with Phase 2C-2 empirical 0.21f on embergen_gasoline_exp)
    # - "-V": anchor near top 90% root line
    # - "radial": anchor at early core centroid cy_a
    if erupt_dir == "+V":
        rec_origin_y = 0.72 * first["v10"] + 0.28 * early3_cy_a
        # Blend slightly with early3_v10 for stability when frame 0 is sparse
        rec_origin_y = 0.55 * rec_origin_y + 0.45 * (0.75 * early3_v10 + 0.25 * first["cy_a"])
    elif erupt_dir == "-V":
        rec_origin_y = 0.72 * first["v90"] + 0.28 * early3_cy_a
        rec_origin_y = 0.55 * rec_origin_y + 0.45 * (0.75 * early3_v90 + 0.25 * first["cy_a"])
    else:
        rec_origin_y = early3_cy_a
    rec_origin_y = float(np.clip(rec_origin_y, 0.0, 1.0))

    # Minimum margins across all active frames
    min_left = min(f["margins"]["left"] for f in active_frames)
    min_right = min(f["margins"]["right"] for f in active_frames)
    min_top = min(f["margins"]["top"] for f in active_frames)
    min_bottom = min(f["margins"]["bottom"] for f in active_frames)
    min_overall = min(min_left, min_right, min_top, min_bottom)

    # Sample key milestone frames (0%, 25%, 50%, 75%)
    milestone_indices = sorted(set([0, active_count // 4, active_count // 2, (3 * active_count) // 4, active_count - 1]))
    milestones = [
        {
            "frame": active_frames[i]["frame"],
            "cx_a": active_frames[i]["cx_a"],
            "cy_a": active_frames[i]["cy_a"],
            "v10": active_frames[i]["v10"],
            "bbox_v": active_frames[i]["bbox_v"],
            "border_max_alpha": active_frames[i]["border_max_alpha"],
        }
        for i in milestone_indices
    ]

    rel_img = (
        str(image_path.resolve().relative_to(rel_base.resolve())).replace("\\", "/")
        if rel_base is not None
        else str(image_path).replace("\\", "/")
    )

    result: dict[str, Any] = {
        "image": rel_img,
        "resolution": f"{w}x{h}",
        "grid": f"{cols}x{rows}",
        "tile_resolution": f"{tw}x{th}",
        "source_mode": orig_mode,
        "mask_channel": "alpha" if used_alpha else "rgb_luminance",
        "origin_uv_y": {
            "first_active_frame": first["frame"],
            "f00_v10": first["v10"],
            "f00_cy_a": first["cy_a"],
            "f00_cy_f": first["cy_f"],
            "early3_v10": round(early3_v10, 4),
            "early3_cy_a": round(early3_cy_a, 4),
            "early3_cy_f": round(early3_cy_f, 4),
            "early3_cx_a": round(early3_cx_a, 4),
            "recommended_flipbookOriginUvY": round(rec_origin_y, 3),
        },
        "erupt_direction": erupt_dir,
        "direction_diagnostics": dir_diag,
        "min_margin_pct": {
            "overall": round(min_overall * 100.0, 2),
            "left": round(min_left * 100.0, 2),
            "right": round(min_right * 100.0, 2),
            "top": round(min_top * 100.0, 2),
            "bottom": round(min_bottom * 100.0, 2),
        },
        "border_clip_max_alpha": round(border_clip_max, 5),
        "border_clip_detected": border_clip_max > 0.02,
        "active_frames": active_count,
        "total_frames": total_frames,
        "active_frames_ratio": round(active_ratio, 4),
        "milestone_frames": milestones,
    }
    if include_per_frame:
        result["frames"] = frames
    return result


def build_default_audit_targets(forge_root: Path) -> list[dict[str, Any]]:
    """
    Returns the full audit target list:
      - Both 8x8 EmberGen 6-Way Fire+Alpha Flipbooks in AssetPool/02_Flipbooks_6Way/
      - All 9 Unity Labs CC0 Houdini Flipbooks (TGA sheets) in AssetPool/01_RawCC0/unity_labs_flipbooks/
    """
    targets = [
        {
            "id": "embergen_ground_exp_fire_alpha",
            "category": "02_Flipbooks_6Way",
            "path": forge_root / "AssetPool/02_Flipbooks_6Way/embergen_ground_exp/embergen_ground_exp_fire_alpha.png",
            "cols": 8,
            "rows": 8,
        },
        {
            "id": "embergen_gasoline_exp_fire_alpha",
            "category": "02_Flipbooks_6Way",
            "path": forge_root / "AssetPool/02_Flipbooks_6Way/embergen_gasoline_exp/embergen_gasoline_exp_fire_alpha.png",
            "cols": 8,
            "rows": 8,
        },
        {
            "id": "unity_labs_Flame02_temperature",
            "category": "01_RawCC0_unity_labs_flipbooks",
            "path": forge_root / "AssetPool/01_RawCC0/unity_labs_flipbooks/Flame02_temperature/Flame02-temperature_16x4.tga",
            "cols": 16,
            "rows": 4,
        },
        {
            "id": "unity_labs_WispySmoke01",
            "category": "01_RawCC0_unity_labs_flipbooks",
            "path": forge_root / "AssetPool/01_RawCC0/unity_labs_flipbooks/WispySmoke01/WispySmoke01_8x8.tga",
            "cols": 8,
            "rows": 8,
        },
        {
            "id": "unity_labs_DiscSmoke01",
            "category": "01_RawCC0_unity_labs_flipbooks",
            "path": forge_root / "AssetPool/01_RawCC0/unity_labs_flipbooks/DiscSmoke01/DiscSmoke01_16x4.tga",
            "cols": 16,
            "rows": 4,
        },
        {
            "id": "unity_labs_CandleSmoke01",
            "category": "01_RawCC0_unity_labs_flipbooks",
            "path": forge_root / "AssetPool/01_RawCC0/unity_labs_flipbooks/CandleSmoke01/CandleSmoke01_20x4.tga",
            "cols": 20,
            "rows": 4,
        },
        {
            "id": "unity_labs_FireBall01",
            "category": "01_RawCC0_unity_labs_flipbooks",
            "path": forge_root / "AssetPool/01_RawCC0/unity_labs_flipbooks/FireBall01/FireBall01_8x8.tga",
            "cols": 8,
            "rows": 8,
        },
        {
            "id": "unity_labs_FireBall02",
            "category": "01_RawCC0_unity_labs_flipbooks",
            "path": forge_root / "AssetPool/01_RawCC0/unity_labs_flipbooks/FireBall02/FireBall02_8x8.tga",
            "cols": 8,
            "rows": 8,
        },
        {
            "id": "unity_labs_Explosion02HD",
            "category": "01_RawCC0_unity_labs_flipbooks",
            "path": forge_root / "AssetPool/01_RawCC0/unity_labs_flipbooks/Explosion02HD/Explosion02HD_5x5.tga",
            "cols": 5,
            "rows": 5,
        },
        {
            "id": "unity_labs_Explosion01",
            "category": "01_RawCC0_unity_labs_flipbooks",
            "path": forge_root / "AssetPool/01_RawCC0/unity_labs_flipbooks/Explosion01/Explosion01_5x5.tga",
            "cols": 5,
            "rows": 5,
        },
        {
            "id": "unity_labs_Explosion01_light",
            "category": "01_RawCC0_unity_labs_flipbooks",
            "path": forge_root / "AssetPool/01_RawCC0/unity_labs_flipbooks/Explosion01_light/Explosion01-light_5x5.tga",
            "cols": 5,
            "rows": 5,
        },
    ]
    return targets


def print_summary_row(label: str, r: dict[str, Any]):
    oy = r.get("origin_uv_y") or {}
    mm = r.get("min_margin_pct") or {}
    print(
        f"  {label:34s} | {r['grid']:5s} | dir={r['erupt_direction']:6s} "
        f"| v10={oy.get('f00_v10', -1):.3f} cy_a={oy.get('f00_cy_a', -1):.3f} "
        f"recOriginY={oy.get('recommended_flipbookOriginUvY', -1):.3f} "
        f"| minMargin={mm.get('overall', -1):5.2f}% | borderMax={r['border_clip_max_alpha']:.4f} "
        f"| active={r['active_frames_ratio']*100:5.1f}%"
    )


def main():
    parser = argparse.ArgumentParser(
        description="VFX-Forge Universal Flipbook Origin Centroid & Margin Inspector"
    )
    parser.add_argument("--image", type=str, help="Path to a single flipbook image (PNG/TGA/JPG)")
    parser.add_argument("--cols", type=int, default=0, help="Number of grid columns (auto-inferred from filename if 0)")
    parser.add_argument("--rows", type=int, default=0, help="Number of grid rows (auto-inferred from filename if 0)")
    parser.add_argument(
        "--audit-pool",
        action="store_true",
        help="Run batch audit across AssetPool/02_Flipbooks_6Way and AssetPool/01_RawCC0/unity_labs_flipbooks",
    )
    parser.add_argument("--out", type=str, default="", help="Output JSON report path")
    parser.add_argument("--active-thresh", type=float, default=0.03, help="Minimum frame energy threshold")
    parser.add_argument("--bbox-thresh", type=float, default=0.04, help="Bounding-box alpha/luma threshold")
    parser.add_argument("--include-frames", action="store_true", help="Include full per-frame array in JSON")
    args = parser.parse_args()

    forge_root = Path(__file__).resolve().parent.parent

    if args.audit_pool:
        targets = build_default_audit_targets(forge_root)
        entries = []
        print("=== VFX-Forge Flipbook Centroids & Margins Pool Audit ===")
        for t in targets:
            p = t["path"]
            if not p.exists():
                print(f"  [WARN] Missing target: {p}", file=sys.stderr)
                continue
            info = inspect_flipbook(
                p,
                cols=t["cols"],
                rows=t["rows"],
                active_thresh=args.active_thresh,
                bbox_thresh=args.bbox_thresh,
                include_per_frame=args.include_frames,
                rel_base=forge_root,
            )
            info["id"] = t["id"]
            info["category"] = t["category"]
            entries.append(info)
            print_summary_row(t["id"], info)

        report = {
            "schema_version": "1.0.0",
            "tool": "Tools/inspect_flipbook_centroids.py",
            "generated_at_utc": datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"),
            "coordinate_convention": "Unity UV (u: 0->1 left-to-right, v: 0->1 bottom-to-top)",
            "audited_count": len(entries),
            "summary": {
                "zero_border_clip_count": sum(1 for e in entries if not e["border_clip_detected"]),
                "border_clip_warning_ids": [e["id"] for e in entries if e["border_clip_detected"]],
                "direction_breakdown": {
                    "+V": [e["id"] for e in entries if e["erupt_direction"] == "+V"],
                    "-V": [e["id"] for e in entries if e["erupt_direction"] == "-V"],
                    "radial": [e["id"] for e in entries if e["erupt_direction"] == "radial"],
                },
            },
            "flipbooks": entries,
        }

        out_path = (
            Path(args.out)
            if args.out
            else forge_root / "Reports/gate1_m1b_archetypes_5_6/flipbook_centroids_audit.json"
        )
        out_path.parent.mkdir(parents=True, exist_ok=True)
        out_path.write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding="utf-8")
        print(f"\n[DONE] Audited {len(entries)} flipbooks -> {out_path}")
        return

    if not args.image:
        parser.error("Provide --image <path> or --audit-pool")

    img_path = Path(args.image).resolve()
    if not img_path.exists():
        print(f"[FAIL] Image not found: {img_path}", file=sys.stderr)
        sys.exit(1)

    cols, rows = args.cols, args.rows
    if cols <= 0 or rows <= 0:
        inferred = infer_grid_from_name(img_path)
        if inferred:
            cols, rows = inferred
        else:
            parser.error("Could not infer --cols and --rows from filename; please specify them explicitly.")

    rel_base = forge_root if str(img_path).lower().startswith(str(forge_root.resolve()).lower()) else None
    result = inspect_flipbook(
        img_path,
        cols=cols,
        rows=rows,
        active_thresh=args.active_thresh,
        bbox_thresh=args.bbox_thresh,
        include_per_frame=args.include_frames,
        rel_base=rel_base,
    )
    print("=== VFX-Forge Flipbook Centroid Inspection ===")
    print_summary_row(img_path.name, result)

    if args.out:
        out_path = Path(args.out)
        out_path.parent.mkdir(parents=True, exist_ok=True)
        out_path.write_text(json.dumps(result, indent=2, ensure_ascii=False), encoding="utf-8")
        print(f"[DONE] Saved report -> {out_path}")
    else:
        print(json.dumps(result, indent=2, ensure_ascii=False))


if __name__ == "__main__":
    main()
