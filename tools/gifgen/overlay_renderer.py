"""Studio-grade typography, bottom info bars, grid layout, and contact-sheet rendering.

Strictly uses crisp English/ASCII typography with verified system TrueType fonts
so rendered labels never suffer from missing-glyph tofu boxes.
"""

from __future__ import annotations

import math
from functools import lru_cache
from pathlib import Path
from typing import Sequence

import numpy as np
from PIL import Image, ImageDraw, ImageFont


# Accent color for subtle loop progress indicator & index badges (cool cyan-amber studio palette)
ACCENT_PRIMARY = (72, 198, 255)
ACCENT_GLOW = (150, 228, 255)
BG_CANVAS = (9, 11, 17)
DIVIDER_COLOR = (34, 42, 58)
TEXT_PRIMARY = (242, 245, 250)
TEXT_SECONDARY = (166, 178, 198)
TEXT_MUTED = (128, 140, 160)


_FONT_CANDIDATES = {
    "bold": [
        "C:/Windows/Fonts/segoeuib.ttf",
        "C:/Windows/Fonts/arialbd.ttf",
        "C:/Windows/Fonts/calibrib.ttf",
        "C:/Windows/Fonts/verdanab.ttf",
        "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf",
        "/System/Library/Fonts/Helvetica.ttc",
    ],
    "regular": [
        "C:/Windows/Fonts/segoeui.ttf",
        "C:/Windows/Fonts/arial.ttf",
        "C:/Windows/Fonts/calibri.ttf",
        "C:/Windows/Fonts/verdana.ttf",
        "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
        "/System/Library/Fonts/Helvetica.ttc",
    ],
    "mono": [
        "C:/Windows/Fonts/consolab.ttf",
        "C:/Windows/Fonts/consola.ttf",
        "C:/Windows/Fonts/lucon.ttf",
        "/usr/share/fonts/truetype/dejavu/DejaVuSansMono-Bold.ttf",
    ],
}


def sanitize_ascii(text: str) -> str:
    """Guarantee pure ASCII/Latin-1 safe text to eliminate tofu boxes on all platforms."""
    if not text:
        return ""
    replacements = {
        "—": "-",
        "–": "-",
        "×": "x",
        "·": "|",
        "•": "|",
        "→": "->",
        "“": '"',
        "”": '"',
        "‘": "'",
        "’": "'",
        "…": "...",
    }
    for src, dst in replacements.items():
        text = text.replace(src, dst)
    cleaned = "".join(ch if 32 <= ord(ch) <= 126 else "?" for ch in text)
    return cleaned.strip()


@lru_cache(maxsize=64)
def load_font(style: str, size: int) -> ImageFont.FreeTypeFont | ImageFont.ImageFont:
    """Load a crisp TrueType font by style ('bold', 'regular', 'mono') and pixel size."""
    size = max(9, int(size))
    for path in _FONT_CANDIDATES.get(style, _FONT_CANDIDATES["regular"]):
        if Path(path).is_file():
            try:
                return ImageFont.truetype(path, size=size)
            except OSError:
                continue
    try:
        return ImageFont.load_default(size=size)
    except TypeError:
        return ImageFont.load_default()


def _text_size(draw: ImageDraw.ImageDraw, text: str, font: ImageFont.ImageFont) -> tuple[int, int]:
    bbox = draw.textbbox((0, 0), text, font=font)
    return int(bbox[2] - bbox[0]), int(bbox[3] - bbox[1])


def _truncate_text(
    draw: ImageDraw.ImageDraw, text: str, font: ImageFont.ImageFont, max_width: int
) -> str:
    if max_width <= 20:
        return ""
    tw, _ = _text_size(draw, text, font)
    if tw <= max_width:
        return text
    ellipsis = "..."
    lo, hi = 0, len(text)
    while lo < hi:
        mid = (lo + hi + 1) // 2
        cand = text[:mid].rstrip() + ellipsis
        cw, _ = _text_size(draw, cand, font)
        if cw <= max_width:
            lo = mid
        else:
            hi = mid - 1
    return (text[:lo].rstrip() + ellipsis) if lo > 0 else ellipsis


def resize_frame_lanczos(
    img: Image.Image,
    target_w: int,
    target_h: int,
    fit: str = "contain",
    bg_color: tuple[int, int, int] = BG_CANVAS,
) -> Image.Image:
    """Resize an RGB image sharply with LANCZOS while preserving aspect ratio cleanly."""
    if img.mode != "RGB":
        img = img.convert("RGB")
    if img.size == (target_w, target_h):
        return img

    if fit == "stretch":
        return img.resize((target_w, target_h), Image.Resampling.LANCZOS)

    src_w, src_h = img.size
    if fit == "cover":
        scale = max(target_w / src_w, target_h / src_h)
        nw = max(1, int(round(src_w * scale)))
        nh = max(1, int(round(src_h * scale)))
        resized = img.resize((nw, nh), Image.Resampling.LANCZOS)
        left = (nw - target_w) // 2
        top = (nh - target_h) // 2
        return resized.crop((left, top, left + target_w, top + target_h))

    # Default: "contain" (letterbox with matched dark canvas so zero VFX is cropped)
    scale = min(target_w / src_w, target_h / src_h)
    nw = max(1, int(round(src_w * scale)))
    nh = max(1, int(round(src_h * scale)))
    resized = img.resize((nw, nh), Image.Resampling.LANCZOS)
    canvas = Image.new("RGB", (target_w, target_h), bg_color)
    canvas.paste(resized, ((target_w - nw) // 2, (target_h - nh) // 2))
    return canvas


def draw_single_info_bar(
    frame: Image.Image,
    frame_idx: int,
    total_frames: int,
    fps: float,
    title: str = "",
    subtitle: str = "",
    progress_bar: bool = True,
    show_counter: bool = True,
    bar_mode: str = "overlay",
) -> Image.Image:
    """Draw a sleek semi-transparent dark bottom info bar + subtle loop progress bar.

    Designed to keep the central VFX completely unobstructed while presenting crisp
    English metadata and an instant visual cue of loop timing.
    """
    title_clean = sanitize_ascii(title)
    sub_clean = sanitize_ascii(subtitle)
    has_text = bool(title_clean or sub_clean)

    if not has_text and not progress_bar:
        return frame

    w, h = frame.size
    scale = max(0.65, min(1.5, w / 512.0))

    if has_text:
        bar_h = int(round((54 if sub_clean else 38) * scale))
        bar_h = max(32, min(bar_h, int(h * 0.17)))
    else:
        bar_h = max(6, int(round(8 * scale)))

    if bar_mode == "footer" and has_text:
        base = Image.new("RGBA", (w, h + bar_h), (*BG_CANVAS, 255))
        base.paste(frame.convert("RGBA"), (0, 0))
        y0 = h
        out_h = h + bar_h
    else:
        base = frame.convert("RGBA")
        y0 = h - bar_h
        out_h = h

    overlay = Image.new("RGBA", (w, out_h), (0, 0, 0, 0))
    draw = ImageDraw.Draw(overlay)

    if has_text:
        # Smooth semi-transparent dark slate backdrop
        if bar_mode == "overlay":
            # Subtle vertical fade-in over top 8px for seamless edge
            fade_px = min(8, bar_h // 4)
            for dy in range(fade_px):
                alpha = int(195 * ((dy + 1) / (fade_px + 1)))
                draw.line([(0, y0 - fade_px + dy), (w, y0 - fade_px + dy)], fill=(7, 9, 15, alpha))
        draw.rectangle([(0, y0), (w, out_h)], fill=(7, 9, 15, 208))
        # Subtle 1px studio hairline
        draw.line([(0, y0), (w, y0)], fill=(255, 255, 255, 36), width=1)

        pad_x = max(10, int(round(14 * scale)))
        title_font = load_font("bold", max(12, int(round(16 * scale))))
        sub_font = load_font("regular", max(10, int(round(11.5 * scale))))
        meta_font = load_font("mono", max(10, int(round(11 * scale))))

        # Right-side compact loop/fps readout
        right_w = 0
        if show_counter and w >= 280:
            elapsed = frame_idx / max(1.0, fps)
            counter_txt = f"{int(round(fps))} FPS | {frame_idx + 1:02d}/{total_frames:02d} ({elapsed:.2f}s)"
            cw, ch = _text_size(draw, counter_txt, meta_font)
            if cw < w * 0.42:
                right_w = cw + pad_x
                cy = y0 + (bar_h - (4 if progress_bar else 0) - ch) // 2 - 1
                draw.text(
                    (w - pad_x - cw, cy),
                    counter_txt,
                    font=meta_font,
                    fill=(*TEXT_MUTED, 235),
                )

        max_text_w = w - pad_x * 2 - right_w - 6
        if title_clean and sub_clean:
            t_txt = _truncate_text(draw, title_clean, title_font, max_text_w)
            s_txt = _truncate_text(draw, sub_clean, sub_font, max_text_w)
            _, th = _text_size(draw, t_txt, title_font)
            _, sh = _text_size(draw, s_txt, sub_font)
            usable_h = bar_h - (4 if progress_bar else 0)
            top_pad = max(3, (usable_h - (th + sh + 4)) // 2 - 1)
            draw.text((pad_x, y0 + top_pad), t_txt, font=title_font, fill=(*TEXT_PRIMARY, 252))
            draw.text(
                (pad_x, y0 + top_pad + th + 4),
                s_txt,
                font=sub_font,
                fill=(*TEXT_SECONDARY, 238),
            )
        else:
            only_txt = title_clean or sub_clean
            only_font = title_font if title_clean else sub_font
            o_txt = _truncate_text(draw, only_txt, only_font, max_text_w)
            _, oh = _text_size(draw, o_txt, only_font)
            usable_h = bar_h - (4 if progress_bar else 0)
            ty = y0 + max(3, (usable_h - oh) // 2 - 1)
            draw.text((pad_x, ty), o_txt, font=only_font, fill=(*TEXT_PRIMARY, 252))

    # Subtle bottom loop progress bar (3px tall)
    if progress_bar and total_frames > 1:
        prog_h = max(2, min(4, int(round(3 * scale))))
        py0 = out_h - prog_h
        draw.rectangle([(0, py0), (w, out_h)], fill=(255, 255, 255, 26))
        frac = (frame_idx + 1) / float(total_frames)
        fill_w = max(2, int(round(w * frac)))
        draw.rectangle([(0, py0), (fill_w, out_h)], fill=(*ACCENT_PRIMARY, 220))
        # Subtle bright leading pixel tip
        tip_x = max(0, fill_w - 3)
        draw.rectangle([(tip_x, py0), (fill_w, out_h)], fill=(*ACCENT_GLOW, 255))

    composited = Image.alpha_composite(base, overlay)
    return composited.convert("RGB")


def render_grid_frame(
    cell_images: Sequence[Image.Image],
    labels: Sequence[str],
    cols: int,
    cell_w: int,
    cell_h: int,
    frame_idx: int,
    total_frames: int,
    fps: float,
    header: str = "",
    subheader: str = "",
    gap: int = 3,
    progress_bar: bool = True,
) -> Image.Image:
    """Compose a single synchronized multi-VFX grid frame with header, dividers & corner badges."""
    n = len(cell_images)
    cols = max(1, min(cols, n))
    rows = int(math.ceil(n / cols))

    header_clean = sanitize_ascii(header)
    sub_clean = sanitize_ascii(subheader)

    grid_w = cols * cell_w + (cols + 1) * gap
    grid_h = rows * cell_h + (rows + 1) * gap

    header_h = 0
    if header_clean:
        header_h = 54 if sub_clean else 40

    total_w = grid_w
    total_h = header_h + grid_h

    canvas = Image.new("RGBA", (total_w, total_h), (*BG_CANVAS, 255))
    draw = ImageDraw.Draw(canvas)

    # Top Showcase Header Bar
    if header_h > 0:
        draw.rectangle([(0, 0), (total_w, header_h)], fill=(12, 15, 23, 255))
        draw.line([(0, header_h - 1), (total_w, header_h - 1)], fill=(*DIVIDER_COLOR, 255), width=1)

        pad_x = 14
        h_font = load_font("bold", 17 if total_w >= 640 else 14)
        s_font = load_font("regular", 11)
        m_font = load_font("mono", 11)

        meta_txt = f"{n} VFX | {int(round(fps))} FPS | {frame_idx + 1:02d}/{total_frames:02d}"
        mw, mh = _text_size(draw, meta_txt, m_font)
        meta_reserve = mw + pad_x + 8 if mw < total_w * 0.38 else 0
        if meta_reserve:
            draw.text(
                (total_w - pad_x - mw, (header_h - mh) // 2 - 1),
                meta_txt,
                font=m_font,
                fill=(*TEXT_MUTED, 240),
            )

        max_hw = total_w - pad_x * 2 - meta_reserve
        h_txt = _truncate_text(draw, header_clean, h_font, max_hw)
        if sub_clean:
            s_txt = _truncate_text(draw, sub_clean, s_font, max_hw)
            _, hh = _text_size(draw, h_txt, h_font)
            _, sh = _text_size(draw, s_txt, s_font)
            ty = max(4, (header_h - (hh + sh + 4)) // 2 - 1)
            draw.text((pad_x, ty), h_txt, font=h_font, fill=(*TEXT_PRIMARY, 255))
            draw.text((pad_x, ty + hh + 4), s_txt, font=s_font, fill=(*TEXT_SECONDARY, 240))
        else:
            _, hh = _text_size(draw, h_txt, h_font)
            draw.text((pad_x, (header_h - hh) // 2 - 1), h_txt, font=h_font, fill=(*TEXT_PRIMARY, 255))

    # Draw subtle cell grid borders & paste VFX frames
    badge_font = load_font("bold", max(11, int(round(12.5 * (cell_w / 360.0)))))
    idx_font = load_font("mono", max(10, int(round(11 * (cell_w / 360.0)))))

    overlay = Image.new("RGBA", (total_w, total_h), (0, 0, 0, 0))
    odraw = ImageDraw.Draw(overlay)

    for idx in range(rows * cols):
        r = idx // cols
        c = idx % cols
        x0 = gap + c * (cell_w + gap)
        y0 = header_h + gap + r * (cell_h + gap)
        x1 = x0 + cell_w - 1
        y1 = y0 + cell_h - 1

        if idx < n:
            cell_im = resize_frame_lanczos(cell_images[idx], cell_w, cell_h, fit="contain")
            canvas.paste(cell_im.convert("RGBA"), (x0, y0))

            # Crisp 1px divider outline around cell
            odraw.rectangle([(x0, y0), (x1, y1)], outline=(*DIVIDER_COLOR, 210), width=1)

            # Corner badge pill (top-left) with index tag + clean English title
            lbl = sanitize_ascii(labels[idx])
            idx_str = f"{idx + 1:02d}"
            iw, ih = _text_size(odraw, idx_str, idx_font)
            max_lbl_w = cell_w - iw - 36
            lbl_trunc = _truncate_text(odraw, lbl, badge_font, max_lbl_w)
            lw, lh = _text_size(odraw, lbl_trunc, badge_font)

            pill_pad_x = 8
            pill_pad_y = 4
            pill_h = max(ih, lh) + pill_pad_y * 2
            pill_w = pill_pad_x + iw + 7 + lw + pill_pad_x
            px0 = x0 + 8
            py0 = y0 + 8
            px1 = px0 + pill_w
            py1 = py0 + pill_h

            odraw.rounded_rectangle(
                [(px0, py0), (px1, py1)],
                radius=5,
                fill=(7, 10, 16, 198),
                outline=(255, 255, 255, 42),
                width=1,
            )
            odraw.text(
                (px0 + pill_pad_x, py0 + (pill_h - ih) // 2 - 1),
                idx_str,
                font=idx_font,
                fill=(*ACCENT_PRIMARY, 248),
            )
            odraw.text(
                (px0 + pill_pad_x + iw + 7, py0 + (pill_h - lh) // 2 - 1),
                lbl_trunc,
                font=badge_font,
                fill=(*TEXT_PRIMARY, 252),
            )
        else:
            # Empty grid slot (e.g., 3 items in 2x2): sleek dark placeholder
            odraw.rectangle(
                [(x0, y0), (x1, y1)],
                fill=(11, 14, 21, 255),
                outline=(*DIVIDER_COLOR, 140),
                width=1,
            )

    # Global loop progress bar along bottom edge
    if progress_bar and total_frames > 1:
        prog_h = 3
        py0 = total_h - prog_h
        odraw.rectangle([(0, py0), (total_w, total_h)], fill=(255, 255, 255, 26))
        fill_w = max(2, int(round(total_w * (frame_idx + 1) / float(total_frames))))
        odraw.rectangle([(0, py0), (fill_w, total_h)], fill=(*ACCENT_PRIMARY, 230))
        odraw.rectangle([(max(0, fill_w - 4), py0), (fill_w, total_h)], fill=(*ACCENT_GLOW, 255))

    return Image.alpha_composite(canvas, overlay).convert("RGB")


def render_contact_sheet(
    rows_data: Sequence[tuple[str, Sequence[tuple[Image.Image, int, int, float]]]],
    cell_w: int,
    cell_h: int,
    header: str = "VFX Keyframe Comparison Sheet",
    subtitle: str = "",
    gap: int = 8,
) -> Image.Image:
    """Render a high-precision static PNG contact sheet comparing key moments across VFX.

    Args:
        rows_data: Sequence of `(vfx_label, [(pil_img, frame_idx, total_frames, ratio), ...])`.
    """
    if not rows_data:
        raise ValueError("No VFX rows provided for contact sheet.")

    n_rows = len(rows_data)
    n_cols = max(len(kfs) for _, kfs in rows_data)

    margin = 16
    row_header_h = 28
    header_clean = sanitize_ascii(header)
    sub_clean = sanitize_ascii(subtitle)
    top_header_h = 62 if sub_clean else 48

    content_w = n_cols * cell_w + (n_cols - 1) * gap
    total_w = content_w + margin * 2
    row_block_h = row_header_h + cell_h
    total_h = top_header_h + margin + n_rows * row_block_h + (n_rows - 1) * (gap + 6) + margin

    canvas = Image.new("RGBA", (total_w, total_h), (*BG_CANVAS, 255))
    draw = ImageDraw.Draw(canvas)

    # Top header banner
    draw.rectangle([(0, 0), (total_w, top_header_h)], fill=(13, 17, 26, 255))
    draw.line([(0, top_header_h - 1), (total_w, top_header_h - 1)], fill=(*DIVIDER_COLOR, 255), width=1)

    h_font = load_font("bold", 19)
    s_font = load_font("regular", 12)
    m_font = load_font("mono", 11)
    row_font = load_font("bold", 14)
    tag_font = load_font("mono", 11)

    summary_txt = f"{n_rows} VFX | {n_cols} Keyframes/Row | Lossless PNG"
    sw, sh = _text_size(draw, summary_txt, m_font)
    draw.text(
        (total_w - margin - sw, (top_header_h - sh) // 2 - 1),
        summary_txt,
        font=m_font,
        fill=(*TEXT_MUTED, 240),
    )

    max_hw = total_w - margin * 2 - sw - 16
    h_txt = _truncate_text(draw, header_clean, h_font, max_hw)
    if sub_clean:
        s_txt = _truncate_text(draw, sub_clean, s_font, max_hw)
        _, hh = _text_size(draw, h_txt, h_font)
        _, sbh = _text_size(draw, s_txt, s_font)
        ty = (top_header_h - (hh + sbh + 4)) // 2 - 1
        draw.text((margin, ty), h_txt, font=h_font, fill=(*TEXT_PRIMARY, 255))
        draw.text((margin, ty + hh + 4), s_txt, font=s_font, fill=(*TEXT_SECONDARY, 240))
    else:
        _, hh = _text_size(draw, h_txt, h_font)
        draw.text((margin, (top_header_h - hh) // 2 - 1), h_txt, font=h_font, fill=(*TEXT_PRIMARY, 255))

    overlay = Image.new("RGBA", (total_w, total_h), (0, 0, 0, 0))
    odraw = ImageDraw.Draw(overlay)

    cur_y = top_header_h + margin
    for r_idx, (label, keyframes) in enumerate(rows_data):
        lbl_clean = sanitize_ascii(label)
        tot_frames = keyframes[0][2] if keyframes else 0
        row_title = f"{r_idx + 1:02d}  {lbl_clean}"
        row_meta = f"{tot_frames} frames total"

        # Row title bar
        draw.rectangle([(margin, cur_y), (total_w - margin, cur_y + row_header_h - 4)], fill=(16, 20, 31, 255))
        draw.rectangle([(margin, cur_y), (margin + 3, cur_y + row_header_h - 4)], fill=(*ACCENT_PRIMARY, 255))
        _, rth = _text_size(draw, row_title, row_font)
        draw.text(
            (margin + 10, cur_y + (row_header_h - 4 - rth) // 2 - 1),
            row_title,
            font=row_font,
            fill=(*TEXT_PRIMARY, 255),
        )
        rmw, rmh = _text_size(draw, row_meta, m_font)
        draw.text(
            (total_w - margin - rmw - 8, cur_y + (row_header_h - 4 - rmh) // 2 - 1),
            row_meta,
            font=m_font,
            fill=(*TEXT_MUTED, 235),
        )

        img_y = cur_y + row_header_h
        for c_idx, (kf_img, f_idx, f_tot, ratio) in enumerate(keyframes):
            x0 = margin + c_idx * (cell_w + gap)
            resized = resize_frame_lanczos(kf_img, cell_w, cell_h, fit="contain")
            canvas.paste(resized.convert("RGBA"), (x0, img_y))
            odraw.rectangle(
                [(x0, img_y), (x0 + cell_w - 1, img_y + cell_h - 1)],
                outline=(*DIVIDER_COLOR, 235),
                width=1,
            )

            # Bottom-right keyframe timestamp pill
            pct = int(round(ratio * 100))
            tag = f"F{f_idx + 1:02d}/{f_tot:02d} ({pct}%)"
            tw, th = _text_size(odraw, tag, tag_font)
            px1 = x0 + cell_w - 7
            py1 = img_y + cell_h - 7
            px0 = px1 - tw - 12
            py0 = py1 - th - 6
            odraw.rounded_rectangle(
                [(px0, py0), (px1, py1)],
                radius=4,
                fill=(7, 10, 16, 205),
                outline=(255, 255, 255, 38),
                width=1,
            )
            odraw.text((px0 + 6, py0 + 2), tag, font=tag_font, fill=(*TEXT_SECONDARY, 250))

        cur_y += row_block_h + gap + 6

    return Image.alpha_composite(canvas, overlay).convert("RGB")
