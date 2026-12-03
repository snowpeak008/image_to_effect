"""Automated quality verification and contact sheet builder for procedural VFX textures.

Generates:
  - 2x2 seamless tiling verification sheet with fine seam guides and quantitative edge error metrics
  - Dissolve multi-threshold (0.2 / 0.4 / 0.6 / 0.8) coverage metrics and preview sheet
  - Zero-border (no quad edge) strict assertions for radial/ring/trail masks
  - Enlarged 6-element LUT preview strip
  - Full asset overview contact sheet (English labels only)
"""

from __future__ import annotations

import json
import os
from pathlib import Path
from typing import Any

import numpy as np
from PIL import Image, ImageDraw, ImageFont


# ---------------------------------------------------------------------------
# Font & Drawing Helpers (ASCII / English only)
# ---------------------------------------------------------------------------

def load_font(size: int = 16, bold: bool = False) -> ImageFont.FreeTypeFont | ImageFont.ImageFont:
    """Load a clean crisp Latin font on Windows/Linux with graceful Pillow fallback."""
    candidates: list[str] = []
    if os.name == "nt":
        win_fonts = Path(os.environ.get("WINDIR", r"C:\Windows")) / "Fonts"
        if bold:
            candidates.extend([
                str(win_fonts / "consolab.ttf"),
                str(win_fonts / "segoeuib.ttf"),
                str(win_fonts / "arialbd.ttf"),
            ])
        else:
            candidates.extend([
                str(win_fonts / "consola.ttf"),
                str(win_fonts / "segoeui.ttf"),
                str(win_fonts / "arial.ttf"),
            ])
    candidates.extend([
        "/usr/share/fonts/truetype/dejavu/DejaVuSansMono-Bold.ttf" if bold else "/usr/share/fonts/truetype/dejavu/DejaVuSansMono.ttf",
        "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf" if bold else "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
    ])
    for path in candidates:
        if os.path.isfile(path):
            try:
                return ImageFont.truetype(path, size=size)
            except OSError:
                continue
    try:
        return ImageFont.load_default(size=size)
    except TypeError:
        return ImageFont.load_default()


def make_checkerboard(width: int, height: int, cell: int = 12) -> Image.Image:
    """Create a dark subtle checkerboard RGB image for previewing RGBA alpha masks."""
    y, x = np.indices((height, width))
    pattern = ((x // cell) + (y // cell)) % 2
    bg = np.where(pattern[..., None] == 0, 26, 42).astype(np.uint8)
    rgb = np.repeat(bg, 3, axis=-1)
    return Image.fromarray(rgb, mode="RGB")


def composite_for_preview(img: Image.Image, target_size: tuple[int, int]) -> Image.Image:
    """Resize an image and composite RGBA over checkerboard if it has an alpha channel."""
    resized = img.resize(target_size, Image.Resampling.LANCZOS)
    if resized.mode == "RGBA":
        bg = make_checkerboard(target_size[0], target_size[1], cell=10).convert("RGBA")
        comp = Image.alpha_composite(bg, resized)
        return comp.convert("RGB")
    return resized.convert("RGB")


# ---------------------------------------------------------------------------
# Quantitative Verification Metrics
# ---------------------------------------------------------------------------

def evaluate_seamless(path: Path) -> dict[str, Any]:
    """Compute edge seam discontinuity metrics vs interior step gradients."""
    img = Image.open(path)
    arr = np.asarray(img, dtype=np.float64)

    lr_diff = float(np.mean(np.abs(arr[:, 0] - arr[:, -1])))
    tb_diff = float(np.mean(np.abs(arr[0, :] - arr[-1, :])))

    lr_max = float(np.max(np.abs(arr[:, 0] - arr[:, -1])))
    tb_max = float(np.max(np.abs(arr[0, :] - arr[-1, :])))

    interior_x = float(np.mean(np.abs(arr[:, 1:] - arr[:, :-1])))
    interior_y = float(np.mean(np.abs(arr[1:, :] - arr[:-1, :])))

    lr_ratio = lr_diff / max(interior_x, 1e-6)
    tb_ratio = tb_diff / max(interior_y, 1e-6)

    # Strict pass criteria: seam edge diff must remain consistent with interior natural gradient
    lr_pass = lr_diff <= max(interior_x * 2.0 + 1.5, 4.0)
    tb_pass = tb_diff <= max(interior_y * 2.0 + 1.5, 4.0)

    return {
        "file": path.name,
        "size": [img.width, img.height],
        "mode": img.mode,
        "lr_mean_diff": round(lr_diff, 4),
        "tb_mean_diff": round(tb_diff, 4),
        "lr_max_diff": round(lr_max, 2),
        "tb_max_diff": round(tb_max, 2),
        "interior_x_diff": round(interior_x, 4),
        "interior_y_diff": round(interior_y, 4),
        "lr_to_interior_ratio": round(lr_ratio, 3),
        "tb_to_interior_ratio": round(tb_ratio, 3),
        "passed": bool(lr_pass and tb_pass),
    }


def evaluate_dissolve(path: Path, thresholds: tuple[float, ...] = (0.2, 0.4, 0.6, 0.8)) -> dict[str, Any]:
    """Evaluate area coverage linearity across dissolve thresholds."""
    img = Image.open(path).convert("L")
    arr = np.asarray(img, dtype=np.float64) / 255.0

    coverages: dict[str, float] = {}
    max_error = 0.0
    for t in thresholds:
        cov = float(np.mean(arr >= t))
        expected = 1.0 - t
        err = abs(cov - expected)
        max_error = max(max_error, err)
        coverages[f"{t:.1f}"] = round(cov, 4)

    # Also check strict monotonic decrease
    vals = [coverages[f"{t:.1f}"] for t in thresholds]
    monotonic = all(vals[i] > vals[i + 1] for i in range(len(vals) - 1))
    passed = bool(monotonic and max_error <= 0.03)

    return {
        "file": path.name,
        "size": [img.width, img.height],
        "mode": Image.open(path).mode,
        "coverage": coverages,
        "max_linearity_error": round(max_error, 4),
        "monotonic": monotonic,
        "passed": passed,
    }


def evaluate_zero_border(path: Path, require_alpha: bool = True) -> dict[str, Any]:
    """Assert that all 4 outer edges have max pixel value == 0 across all channels."""
    img = Image.open(path)
    arr = np.asarray(img, dtype=np.uint8)

    top_max = int(arr[0, :].max())
    bottom_max = int(arr[-1, :].max())
    left_max = int(arr[:, 0].max())
    right_max = int(arr[:, -1].max())
    overall_max = max(top_max, bottom_max, left_max, right_max)

    has_alpha = img.mode == "RGBA"
    alpha_peak = int(arr[:, :, 3].max()) if has_alpha else int(arr.max())
    passed = (overall_max == 0) and (alpha_peak >= 240) and (has_alpha or not require_alpha)

    return {
        "file": path.name,
        "size": [img.width, img.height],
        "mode": img.mode,
        "top_max": top_max,
        "bottom_max": bottom_max,
        "left_max": left_max,
        "right_max": right_max,
        "overall_border_max": overall_max,
        "has_alpha": has_alpha,
        "peak_value": alpha_peak,
        "passed": bool(passed),
    }


def evaluate_lut(path: Path) -> dict[str, Any]:
    """Verify LUT dimensions (256x4), RGB mode, and vertical row consistency."""
    img = Image.open(path)
    arr = np.asarray(img, dtype=np.uint8)
    rows_identical = bool(np.all(arr == arr[0:1, :, :]))
    passed = (img.width == 256) and (img.height == 4) and (img.mode == "RGB") and rows_identical
    return {
        "file": path.name,
        "size": [img.width, img.height],
        "mode": img.mode,
        "rows_identical": rows_identical,
        "left_rgb": [int(x) for x in arr[0, 0]],
        "right_rgb": [int(x) for x in arr[0, -1]],
        "passed": bool(passed),
    }


# ---------------------------------------------------------------------------
# Visual Verification Sheet Builders
# ---------------------------------------------------------------------------

def render_lut_preview(lut_paths: list[Path], out_path: Path) -> None:
    """Create an enlarged high-readability preview of all 6 element LUT strips."""
    bar_w = 768
    bar_h = 54
    left_label_w = 190
    right_pad = 36
    row_gap = 20
    header_h = 74
    footer_h = 34

    total_w = left_label_w + bar_w + right_pad
    total_h = header_h + len(lut_paths) * (bar_h + row_gap) + footer_h

    canvas = Image.new("RGB", (total_w, total_h), (18, 20, 26))
    draw = ImageDraw.Draw(canvas)
    font_title = load_font(20, bold=True)
    font_label = load_font(16, bold=True)
    font_small = load_font(12, bold=False)

    draw.text((22, 16), "MULTI-ELEMENT VFX COLOR LUTS (256x4 RGB)", fill=(235, 240, 250), font=font_title)
    draw.text((left_label_w, 46), "0.0 (Dark / Outer)", fill=(148, 158, 178), font=font_small)
    draw.text((left_label_w + bar_w // 2 - 42, 46), "0.5 (Mid Tone)", fill=(148, 158, 178), font=font_small)
    draw.text((left_label_w + bar_w - 110, 46), "1.0 (Hot Core)", fill=(148, 158, 178), font=font_small)

    # Tick marks along top of strips
    tick_y = header_h - 8
    for frac in (0.0, 0.25, 0.5, 0.75, 1.0):
        tx = left_label_w + int(round(frac * (bar_w - 1)))
        draw.line([(tx, tick_y - 5), (tx, tick_y)], fill=(120, 130, 150), width=1)

    y = header_h
    for lp in lut_paths:
        lut_img = Image.open(lp).convert("RGB")
        strip = lut_img.resize((bar_w, bar_h), Image.Resampling.NEAREST)
        canvas.paste(strip, (left_label_w, y))
        draw.rectangle(
            [left_label_w - 1, y - 1, left_label_w + bar_w, y + bar_h],
            outline=(72, 80, 96),
            width=1,
        )
        name = lp.stem.replace("lut_", "").upper()
        draw.text((24, y + 10), name, fill=(235, 240, 248), font=font_label)
        draw.text((24, y + 32), lp.name, fill=(138, 148, 168), font=font_small)
        y += bar_h + row_gap

    draw.text(
        (left_label_w, total_h - 24),
        "Unity Import Tip: sRGB ON, WrapMode=Clamp, Filter=Bilinear, Compression=None (or High Quality)",
        fill=(130, 142, 165),
        font=font_small,
    )

    out_path.parent.mkdir(parents=True, exist_ok=True)
    canvas.save(out_path, format="PNG")


def _draw_dashed_seam_guides(draw: ImageDraw.ImageDraw, x0: int, y0: int, size: int) -> None:
    """Draw subtle dashed crosshairs + outer ticks marking the 2x2 tile seam."""
    mid_x = x0 + size // 2
    mid_y = y0 + size // 2
    dash_color = (255, 86, 86)
    dash = 6
    gap = 10

    # Vertical dashed line
    for yy in range(y0, y0 + size, dash + gap):
        draw.line([(mid_x, yy), (mid_x, min(yy + dash, y0 + size - 1))], fill=dash_color, width=1)
    # Horizontal dashed line
    for xx in range(x0, x0 + size, dash + gap):
        draw.line([(xx, mid_y), (min(xx + dash, x0 + size - 1), mid_y)], fill=dash_color, width=1)

    # Outer edge locator ticks so eyes immediately find the seam
    tick = 8
    draw.line([(mid_x, y0 - tick), (mid_x, y0)], fill=dash_color, width=2)
    draw.line([(mid_x, y0 + size), (mid_x, y0 + size + tick)], fill=dash_color, width=2)
    draw.line([(x0 - tick, mid_y), (x0, mid_y)], fill=dash_color, width=2)
    draw.line([(x0 + size, mid_y), (x0 + size + tick, mid_y)], fill=dash_color, width=2)


def render_seamless_tile2x2_sheet(
    seamless_paths: list[Path],
    metrics_by_name: dict[str, dict[str, Any]],
    out_path: Path,
) -> None:
    """Render a 2x2 tiled verification sheet for all seamless textures."""
    cols = 4
    rows = (len(seamless_paths) + cols - 1) // cols
    tile_preview = 200  # Each single tile -> 2x2 panel = 400x400
    panel = tile_preview * 2
    pad_x = 28
    pad_y = 26
    label_h = 46
    header_h = 68

    total_w = pad_x + cols * (panel + pad_x)
    total_h = header_h + rows * (panel + label_h + pad_y) + 16

    canvas = Image.new("RGB", (total_w, total_h), (16, 18, 24))
    draw = ImageDraw.Draw(canvas)
    font_title = load_font(22, bold=True)
    font_name = load_font(15, bold=True)
    font_meta = load_font(12, bold=False)

    draw.text(
        (pad_x, 16),
        "SEAMLESS 2x2 TILING VERIFICATION SHEET (RED DASHES = TILE SEAM)",
        fill=(238, 242, 250),
        font=font_title,
    )
    draw.text(
        (pad_x, 44),
        "All textures tiled 2x2 without blending. LR/TB Diff = mean pixel delta across wrap edges (0-255 scale).",
        fill=(148, 158, 178),
        font=font_meta,
    )

    for idx, p in enumerate(seamless_paths):
        r = idx // cols
        c = idx % cols
        x0 = pad_x + c * (panel + pad_x)
        y0 = header_h + r * (panel + label_h + pad_y)

        src = Image.open(p).convert("RGB").resize((tile_preview, tile_preview), Image.Resampling.LANCZOS)
        # Paste 2x2 mosaic
        for ty in range(2):
            for tx in range(2):
                canvas.paste(src, (x0 + tx * tile_preview, y0 + ty * tile_preview))

        draw.rectangle([x0 - 1, y0 - 1, x0 + panel, y0 + panel], outline=(76, 84, 102), width=1)
        _draw_dashed_seam_guides(draw, x0, y0, panel)

        m = metrics_by_name[p.name]
        status_color = (96, 224, 128) if m["passed"] else (255, 96, 96)
        status_txt = "PASS" if m["passed"] else "FAIL"
        draw.text((x0, y0 + panel + 6), p.name, fill=(235, 240, 248), font=font_name)
        draw.text(
            (x0, y0 + panel + 25),
            f"LR={m['lr_mean_diff']:.2f} (int {m['interior_x_diff']:.2f}) | TB={m['tb_mean_diff']:.2f} (int {m['interior_y_diff']:.2f}) [{status_txt}]",
            fill=status_color,
            font=font_meta,
        )

    out_path.parent.mkdir(parents=True, exist_ok=True)
    canvas.save(out_path, format="PNG")


def _apply_dissolve_preview(mask_arr: np.ndarray, threshold: float, theme: str) -> Image.Image:
    """Render stylized dissolve stage with glowing erosion edge band."""
    # mask_arr in [0, 1]
    alive = mask_arr >= threshold
    edge_width = 0.065
    edge = alive & (mask_arr < threshold + edge_width)
    edge_t = np.clip(1.0 - (mask_arr - threshold) / edge_width, 0.0, 1.0)

    h, w = mask_arr.shape
    rgb = np.zeros((h, w, 3), dtype=np.float64)

    if theme == "ice":
        # Dark icy teal body + bright cyan-white crystalline rim
        body = np.stack([
            28.0 + 70.0 * mask_arr,
            95.0 + 110.0 * mask_arr,
            165.0 + 85.0 * mask_arr,
        ], axis=-1)
        rim = np.stack([
            180.0 + 75.0 * edge_t,
            235.0 + 20.0 * edge_t,
            255.0 * np.ones_like(edge_t),
        ], axis=-1)
    else:
        # Warm ember body + incandescent orange-yellow burn edge
        body = np.stack([
            125.0 + 95.0 * mask_arr,
            42.0 + 82.0 * mask_arr,
            18.0 + 36.0 * mask_arr,
        ], axis=-1)
        rim = np.stack([
            255.0 * np.ones_like(edge_t),
            140.0 + 110.0 * edge_t,
            24.0 + 170.0 * (edge_t ** 2),
        ], axis=-1)

    rgb[alive] = body[alive]
    rgb[edge] = rim[edge]
    return Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8), mode="RGB")


def render_dissolve_preview_sheet(
    dissolve_paths: list[Path],
    metrics_by_name: dict[str, dict[str, Any]],
    out_path: Path,
    thresholds: tuple[float, ...] = (0.2, 0.4, 0.6, 0.8),
) -> None:
    """Render Original + 4-threshold (0.2/0.4/0.6/0.8) dissolve preview with coverage stats."""
    cell = 230
    gap = 18
    pad = 26
    label_h = 34
    row_header_h = 28
    header_h = 68

    cols = 1 + len(thresholds)
    total_w = pad * 2 + cols * cell + (cols - 1) * gap
    row_block_h = row_header_h + cell + label_h + 16
    total_h = header_h + len(dissolve_paths) * row_block_h + 16

    canvas = Image.new("RGB", (total_w, total_h), (16, 18, 24))
    draw = ImageDraw.Draw(canvas)
    font_title = load_font(20, bold=True)
    font_row = load_font(15, bold=True)
    font_meta = load_font(12, bold=False)

    draw.text(
        (pad, 16),
        "DISSOLVE MASK LINEARITY & MULTI-THRESHOLD PREVIEW (0.2 / 0.4 / 0.6 / 0.8)",
        fill=(238, 242, 250),
        font=font_title,
    )
    draw.text(
        (pad, 44),
        "Target linear coverage: t=0.2 -> 80%, t=0.4 -> 60%, t=0.6 -> 40%, t=0.8 -> 20%.",
        fill=(148, 158, 178),
        font=font_meta,
    )

    for r, dp in enumerate(dissolve_paths):
        y_top = header_h + r * row_block_h
        m = metrics_by_name[dp.name]
        status = "PASS" if m["passed"] else "FAIL"
        scolor = (96, 224, 128) if m["passed"] else (255, 96, 96)

        draw.text(
            (pad, y_top),
            f"{dp.name}  |  Max Linearity Error: {m['max_linearity_error']*100:.2f}%  [{status}]",
            fill=scolor,
            font=font_row,
        )

        y_img = y_top + row_header_h
        raw_img = Image.open(dp).convert("L")
        raw_arr = np.asarray(raw_img, dtype=np.float64) / 255.0
        theme = "ice" if "ice" in dp.stem.lower() else "fire"

        # Column 0: original grayscale mask
        orig_thumb = raw_img.convert("RGB").resize((cell, cell), Image.Resampling.LANCZOS)
        canvas.paste(orig_thumb, (pad, y_img))
        draw.rectangle([pad - 1, y_img - 1, pad + cell, y_img + cell], outline=(76, 84, 102), width=1)
        draw.text((pad, y_img + cell + 6), "Original Mask (0..1)", fill=(210, 218, 232), font=font_meta)

        # Columns 1..4: threshold slices
        for idx, t in enumerate(thresholds):
            x = pad + (idx + 1) * (cell + gap)
            stage_img = _apply_dissolve_preview(raw_arr, t, theme=theme).resize((cell, cell), Image.Resampling.LANCZOS)
            canvas.paste(stage_img, (x, y_img))
            draw.rectangle([x - 1, y_img - 1, x + cell, y_img + cell], outline=(76, 84, 102), width=1)
            cov_pct = m["coverage"][f"{t:.1f}"] * 100.0
            exp_pct = (1.0 - t) * 100.0
            draw.text(
                (x, y_img + cell + 6),
                f"t={t:.1f} | Area={cov_pct:.1f}% (exp {exp_pct:.0f}%)",
                fill=(210, 218, 232),
                font=font_meta,
            )

    out_path.parent.mkdir(parents=True, exist_ok=True)
    canvas.save(out_path, format="PNG")


def render_overview_sheet(
    seamless_paths: list[Path],
    mask_paths: list[Path],
    lut_paths: list[Path],
    summary: dict[str, Any],
    out_path: Path,
) -> None:
    """Render full asset catalog overview contact sheet (English labels only)."""
    cols = 4
    thumb = 210
    gap_x = 22
    gap_y = 20
    label_h = 34
    pad = 28
    header_h = 84
    section_h = 38

    s_rows = (len(seamless_paths) + cols - 1) // cols
    m_rows = (len(mask_paths) + cols - 1) // cols
    lut_bar_h = 26
    lut_gap = 10
    lut_section_h = len(lut_paths) * (lut_bar_h + lut_gap) + 12

    total_w = pad * 2 + cols * thumb + (cols - 1) * gap_x
    total_h = (
        header_h
        + section_h + s_rows * (thumb + label_h + gap_y)
        + 12
        + section_h + m_rows * (thumb + label_h + gap_y)
        + 12
        + section_h + lut_section_h
        + 44
    )

    canvas = Image.new("RGB", (total_w, total_h), (14, 16, 22))
    draw = ImageDraw.Draw(canvas)
    font_h1 = load_font(24, bold=True)
    font_h2 = load_font(16, bold=True)
    font_name = load_font(12, bold=True)
    font_meta = load_font(12, bold=False)

    all_pass = summary["all_checks_passed"]
    badge_text = "QA: ALL PASS" if all_pass else "QA: CHECK FAILED"
    badge_color = (56, 176, 96) if all_pass else (210, 64, 64)

    draw.text(
        (pad, 18),
        "PROCEDURAL VFX TEXTURE & LUT LIBRARY - OVERVIEW SHEET",
        fill=(240, 244, 252),
        font=font_h1,
    )
    draw.text(
        (pad, 50),
        f"Generator: tools/texgen  |  Size: {summary['size']}x{summary['size']}  |  Seed: {summary['seed']}  |  Assets: {summary['total_assets']} PNGs",
        fill=(146, 158, 180),
        font=font_meta,
    )
    draw.rounded_rectangle([total_w - pad - 148, 18, total_w - pad, 48], radius=6, fill=badge_color)
    draw.text((total_w - pad - 132, 26), badge_text, fill=(255, 255, 255), font=font_h2)

    y = header_h

    # Section 1: Seamless
    draw.text((pad, y), "1. SEAMLESS FLOW & DISTORTION TEXTURES (seamless/)", fill=(120, 186, 255), font=font_h2)
    draw.line([(pad, y + 24), (total_w - pad, y + 24)], fill=(45, 54, 72), width=1)
    y += section_h

    for idx, p in enumerate(seamless_paths):
        r, c = divmod(idx, cols)
        x = pad + c * (thumb + gap_x)
        yy = y + r * (thumb + label_h + gap_y)
        tile = composite_for_preview(Image.open(p), (thumb, thumb))
        canvas.paste(tile, (x, yy))
        draw.rectangle([x - 1, yy - 1, x + thumb, yy + thumb], outline=(68, 76, 94), width=1)
        draw.text((x, yy + thumb + 5), p.name, fill=(230, 236, 246), font=font_name)
        m = summary["seamless_by_name"][p.name]
        draw.text(
            (x, yy + thumb + 20),
            f"{m['mode']} | LR:{m['lr_mean_diff']:.2f} TB:{m['tb_mean_diff']:.2f}",
            fill=(136, 152, 174),
            font=font_meta,
        )

    y += s_rows * (thumb + label_h + gap_y) + 12

    # Section 2: Masks
    draw.text((pad, y), "2. DISSOLVE & PARTICLE MASKS (masks/ - RGBA shown over dark checker)", fill=(120, 186, 255), font=font_h2)
    draw.line([(pad, y + 24), (total_w - pad, y + 24)], fill=(45, 54, 72), width=1)
    y += section_h

    for idx, p in enumerate(mask_paths):
        r, c = divmod(idx, cols)
        x = pad + c * (thumb + gap_x)
        yy = y + r * (thumb + label_h + gap_y)
        src = Image.open(p)
        tile = composite_for_preview(src, (thumb, thumb))
        canvas.paste(tile, (x, yy))
        draw.rectangle([x - 1, yy - 1, x + thumb, yy + thumb], outline=(68, 76, 94), width=1)
        draw.text((x, yy + thumb + 5), p.name, fill=(230, 236, 246), font=font_name)
        if p.name in summary["dissolve_by_name"]:
            dm = summary["dissolve_by_name"][p.name]
            sub = f"{dm['mode']} | maxErr:{dm['max_linearity_error']*100:.2f}%"
        elif p.name in summary["zero_border_by_name"]:
            zm = summary["zero_border_by_name"][p.name]
            sub = f"{zm['mode']} | borderMax:{zm['overall_border_max']}"
        else:
            sub = src.mode
        draw.text((x, yy + thumb + 20), sub, fill=(136, 152, 174), font=font_meta)

    y += m_rows * (thumb + label_h + gap_y) + 12

    # Section 3: LUTs
    draw.text((pad, y), "3. 256x4 MULTI-ELEMENT COLOR LUTS (luts/)", fill=(120, 186, 255), font=font_h2)
    draw.line([(pad, y + 24), (total_w - pad, y + 24)], fill=(45, 54, 72), width=1)
    y += section_h

    label_col_w = 175
    strip_w = total_w - pad * 2 - label_col_w
    for lp in lut_paths:
        lut_img = Image.open(lp).convert("RGB").resize((strip_w, lut_bar_h), Image.Resampling.NEAREST)
        draw.text((pad, y + 5), lp.name, fill=(228, 234, 246), font=font_name)
        canvas.paste(lut_img, (pad + label_col_w, y))
        draw.rectangle(
            [pad + label_col_w - 1, y - 1, pad + label_col_w + strip_w, y + lut_bar_h],
            outline=(68, 76, 94),
            width=1,
        )
        y += lut_bar_h + lut_gap

    draw.text(
        (pad, total_h - 28),
        "100% Original Procedural CC0 Assets - Strictly Deterministic - Ready for Unity 6 URP VFX Shaders",
        fill=(124, 136, 158),
        font=font_meta,
    )

    out_path.parent.mkdir(parents=True, exist_ok=True)
    canvas.save(out_path, format="PNG")


# ---------------------------------------------------------------------------
# Full Verification Pipeline Entrypoint
# ---------------------------------------------------------------------------

def run_verification(out_dir: Path, size: int, seed: int) -> dict[str, Any]:
    """Run all automated quality checks and generate verification sheets."""
    seamless_dir = out_dir / "seamless"
    masks_dir = out_dir / "masks"
    luts_dir = out_dir / "luts"
    verify_dir = out_dir / "verify"
    verify_dir.mkdir(parents=True, exist_ok=True)

    seamless_paths = sorted(seamless_dir.glob("*.png"))
    mask_paths = sorted(masks_dir.glob("*.png"))
    lut_order = ["lut_fire.png", "lut_ice.png", "lut_lightning.png", "lut_poison.png", "lut_holy.png", "lut_shadow.png"]
    lut_order_map = {name: i for i, name in enumerate(lut_order)}
    lut_paths = sorted([p for p in luts_dir.glob("lut_*.png")], key=lambda p: (lut_order_map.get(p.name, 999), p.name))

    seamless_metrics = [evaluate_seamless(p) for p in seamless_paths]
    seamless_by_name = {m["file"]: m for m in seamless_metrics}

    dissolve_paths = [p for p in mask_paths if p.name.startswith("dissolve_")]
    dissolve_metrics = [evaluate_dissolve(p) for p in dissolve_paths]
    dissolve_by_name = {m["file"]: m for m in dissolve_metrics}

    zero_border_targets = [
        p for p in mask_paths
        if p.name.startswith("mask_radial_")
        or p.name == "mask_shockwave_ring.png"
        or p.name == "mask_trail_taper.png"
    ]
    zero_border_metrics = [
        evaluate_zero_border(p, require_alpha=(p.name != "mask_trail_taper.png"))
        for p in zero_border_targets
    ]
    zero_border_by_name = {m["file"]: m for m in zero_border_metrics}

    lut_metrics = [evaluate_lut(p) for p in lut_paths]

    all_passed = (
        all(m["passed"] for m in seamless_metrics)
        and all(m["passed"] for m in dissolve_metrics)
        and all(m["passed"] for m in zero_border_metrics)
        and all(m["passed"] for m in lut_metrics)
        and len(seamless_metrics) >= 6
        and len(mask_paths) >= 6
        and len(lut_metrics) == 6
    )

    summary: dict[str, Any] = {
        "seed": seed,
        "size": size,
        "total_assets": len(seamless_paths) + len(mask_paths) + len(lut_paths),
        "all_checks_passed": all_passed,
        "seamless": seamless_metrics,
        "dissolve": dissolve_metrics,
        "zero_border": zero_border_metrics,
        "luts": lut_metrics,
        "seamless_by_name": seamless_by_name,
        "dissolve_by_name": dissolve_by_name,
        "zero_border_by_name": zero_border_by_name,
    }

    # Build visual sheets
    render_lut_preview(lut_paths, luts_dir / "luts_preview.png")
    render_seamless_tile2x2_sheet(seamless_paths, seamless_by_name, verify_dir / "seamless_tile2x2_sheet.png")
    render_dissolve_preview_sheet(dissolve_paths, dissolve_by_name, verify_dir / "dissolve_preview.png")
    render_overview_sheet(seamless_paths, mask_paths, lut_paths, summary, out_dir / "overview_sheet.png")

    # Persist machine-readable JSON metrics (without redundant lookup dicts)
    export_json = {k: v for k, v in summary.items() if not k.endswith("_by_name")}
    metrics_path = verify_dir / "verification_metrics.json"
    metrics_path.write_text(json.dumps(export_json, indent=2), encoding="utf-8")

    return summary
