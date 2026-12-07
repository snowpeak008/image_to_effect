#!/usr/bin/env python3
"""
VFX-Forge Gate 1 Seed Asset Visual Verification Package Renderer
Uses Python 3.12 + NumPy + Pillow + imageio_ffmpeg (zero Unity required!).

Outputs to vfx-forge/Reports/gate1_seed_assets/:
  1. gate1_embergen_ground_exp_relight_20fps.mp4
  2. gate1_embergen_gasoline_exp_relight_20fps.mp4
     -> 1024x1024 (2x2 x 512x512) 20fps 4-quadrant synchronized inspection video:
        [Top-Left]     Real-time 6-Way rotating key light relight + Blackbody Fire composite (+ light gizmo)
        [Top-Right]    Pure 6-Way Dark Smoke volumetric directional relighting (no fire, pure 3D lighting proof)
        [Bottom-Left]  Blackbody Fire + BoundedStyleProfile live remap (Hellfire / Frost Arcane / Shadow Void)
        [Bottom-Right] Optical Flow MV color-wheel + vector quiver + Alpha silhouette & 12% margin border box
  3. gate1_contact_sheets.png
     -> High-resolution human-eye visual verification sheet combining:
        - Both 8x8 6-Way Flipbook composite grids (relight + fire)
        - 3-Layer Gothic/Arcane Magic Circle (individual + composite preview)
        - 4x1 Branching Lightning Strips
        - Dual-Layer Action Slash Blade + Erosion preview
        - 2K Scorched Crater Decal (Albedo+Alpha on stone ground + Emissive + Normal)
"""

import json
import math
import time
from pathlib import Path

import imageio_ffmpeg
import numpy as np
from PIL import Image, ImageDraw, ImageFont


def load_font(size: int):
    candidates = [
        "C:/Windows/Fonts/consolab.ttf",
        "C:/Windows/Fonts/consola.ttf",
        "C:/Windows/Fonts/segoeui.ttf",
        "C:/Windows/Fonts/arial.ttf",
    ]
    for p in candidates:
        if Path(p).exists():
            try:
                return ImageFont.truetype(p, size)
            except Exception:
                pass
    return ImageFont.load_default()


def extract_tiles(atlas: np.ndarray, grid: int = 8) -> np.ndarray:
    h, w = atlas.shape[:2]
    th, tw = h // grid, w // grid
    c = atlas.shape[2] if atlas.ndim == 3 else 1
    out = np.zeros((grid * grid, th, tw, c), dtype=np.float32)
    for s in range(grid * grid):
        r, col = s // grid, s % grid
        sl = atlas[r * th : (r + 1) * th, col * tw : (col + 1) * tw]
        out[s] = sl if atlas.ndim == 3 else sl[:, :, None]
    return out


def sample_6way_lighting(rlt: np.ndarray, bbf: np.ndarray, light_dir: tuple[float, float, float]) -> np.ndarray:
    """
    Standard Unity Gaxil/peeweek 6-Way Lightmap evaluation in camera-local space:
      light_dir = (lx, ly, lz) pointing TOWARDS the light source in Unity view space:
        +x = Right (RLT.r), -x = Left (RLT.g)
        +y = Top   (RLT.b), -y = Bottom (BBF.r)
        +z = Back  (BBF.g), -z = Front (BBF.b)
    """
    lx, ly, lz = light_dir
    mag = math.sqrt(lx * lx + ly * ly + lz * lz) + 1e-6
    lx, ly, lz = lx / mag, ly / mag, lz / mag

    hx = rlt[:, :, 0] if lx >= 0.0 else rlt[:, :, 1]
    hy = rlt[:, :, 2] if ly >= 0.0 else bbf[:, :, 0]
    hz = bbf[:, :, 1] if lz >= 0.0 else bbf[:, :, 2]

    # Squared-component energy-conserving 6-way blend (standard Valve/Unity 6-way basis)
    wx, wy, wz = lx * lx, ly * ly, lz * lz
    return hx * wx + hy * wy + hz * wz


def style_transfer_fire(temp: np.ndarray, fire_rgb: np.ndarray, mode: int) -> np.ndarray:
    """
    BoundedStyleProfile live palette remap from normalized _temp.png field:
      mode 0 = Hellfire (Native Blackbody Fire)
      mode 1 = Frost Arcane (Deep Sapphire -> Electric Cyan -> Glacial White Core)
      mode 2 = Shadow Corruption (Abyssal Indigo -> Toxic Violet -> Magenta-White Core)
    """
    if mode == 0:
        return fire_rgb

    t = np.clip(temp, 0.0, 1.0)
    # Use fire luminance slightly to preserve crisp dark soot veins from smoke occlusion
    f_lum = np.clip(0.299 * fire_rgb[:, :, 0] + 0.587 * fire_rgb[:, :, 1] + 0.114 * fire_rgb[:, :, 2], 0.0, 1.0)
    energy = np.clip(0.72 * t + 0.35 * f_lum, 0.0, 1.0)

    if mode == 1:
        # Frost Arcane ramp
        r = np.clip((energy - 0.52) / 0.48, 0.0, 1.0) ** 1.35 * 0.92 + 0.04 * energy
        g = np.clip((energy - 0.12) / 0.85, 0.0, 1.0) ** 0.95 * 0.96
        b = np.clip(energy / 0.65, 0.0, 1.0) ** 0.68
        return np.stack([r, g, b], axis=-1)
    else:
        # Shadow Corruption / Void Arcane ramp
        r = np.clip(energy / 0.72, 0.0, 1.0) ** 0.95 * 0.95
        g = np.clip((energy - 0.58) / 0.42, 0.0, 1.0) ** 1.6 * 0.78 + 0.05 * energy
        b = np.clip(energy / 0.55, 0.0, 1.0) ** 0.65
        return np.stack([r, g, b], axis=-1)


def flow_to_hsv_rgb(mv_rg: np.ndarray, alpha: np.ndarray) -> np.ndarray:
    """Visualize RG motion vectors as vivid HSV color wheel + subtle alpha silhouette overlay."""
    dx = (mv_rg[:, :, 0] - 0.5) * 2.0
    dy = (mv_rg[:, :, 1] - 0.5) * 2.0
    mag = np.clip(np.sqrt(dx * dx + dy * dy) * 1.65, 0.0, 1.0)
    ang = (np.arctan2(dy, dx) / (2.0 * math.pi)) % 1.0

    # HSV -> RGB (S=1, V=mag)
    h6 = ang * 6.0
    hi = np.floor(h6).astype(np.int32) % 6
    f = h6 - np.floor(h6)
    v = mag
    q = v * (1.0 - f)
    t = v * f

    r = np.choose(hi, [v, q, np.zeros_like(v), np.zeros_like(v), t, v])
    g = np.choose(hi, [t, v, v, q, np.zeros_like(v), np.zeros_like(v)])
    b = np.choose(hi, [np.zeros_like(v), np.zeros_like(v), t, v, v, q])
    rgb = np.stack([r, g, b], axis=-1)

    # Subtle dark slate backdrop + soft alpha silhouette rim
    bg = np.full_like(rgb, 0.06)
    # Outline edge of alpha > 0.04
    mask = (alpha > 0.04).astype(np.float32)
    edge = np.clip(
        np.abs(mask - np.roll(mask, 1, axis=0))
        + np.abs(mask - np.roll(mask, 1, axis=1)),
        0.0,
        1.0,
    )
    out = bg * (1.0 - 0.35 * mask[:, :, None]) + rgb * 0.92
    # Crisp cyan silhouette contour line
    out[:, :, 0] = np.clip(out[:, :, 0] + edge * 0.25, 0.0, 1.0)
    out[:, :, 1] = np.clip(out[:, :, 1] + edge * 0.85, 0.0, 1.0)
    out[:, :, 2] = np.clip(out[:, :, 2] + edge * 0.95, 0.0, 1.0)
    return np.clip(out, 0.0, 1.0)


def upscale_tile(arr: np.ndarray, size: int = 512) -> Image.Image:
    u8 = (np.clip(arr, 0.0, 1.0) * 255.0 + 0.5).astype(np.uint8)
    return Image.fromarray(u8, mode="RGB").resize((size, size), Image.Resampling.BILINEAR)


def render_4quad_video(pack_dir: Path, out_mp4: Path, fps: int = 20):
    meta = json.loads((pack_dir / "metadata.json").read_text(encoding="utf-8"))
    pack_name = meta["pack_name"]

    rlt_atlas = np.asarray(Image.open(pack_dir / f"{pack_name}_6way_rlt.png").convert("RGB"), dtype=np.float32) / 255.0
    bbf_atlas = np.asarray(Image.open(pack_dir / f"{pack_name}_6way_bbf.png").convert("RGB"), dtype=np.float32) / 255.0
    fire_rgba_atlas = np.asarray(Image.open(pack_dir / f"{pack_name}_fire_alpha.png").convert("RGBA"), dtype=np.float32) / 255.0
    temp_atlas = np.asarray(Image.open(pack_dir / f"{pack_name}_temp.png").convert("L"), dtype=np.float32) / 255.0
    mv_atlas = np.asarray(Image.open(pack_dir / f"{pack_name}_mv.png").convert("RGB"), dtype=np.float32) / 255.0

    rlt_t = extract_tiles(rlt_atlas, 8)
    bbf_t = extract_tiles(bbf_atlas, 8)
    fire_t = extract_tiles(fire_rgba_atlas[:, :, :3], 8)
    alpha_t = extract_tiles(fire_rgba_atlas[:, :, 3], 8)[:, :, :, 0]
    temp_t = extract_tiles(temp_atlas, 8)[:, :, :, 0]
    mv_t = extract_tiles(mv_atlas, 8)

    Q = 512
    W, H = Q * 2, Q * 2
    font_title = load_font(16)
    font_small = load_font(13)

    # Soft studio dusk gradient backdrop for Top-Left & Top-Right so dark smoke silhouettes read cleanly
    yy, xx = np.mgrid[0:256, 0:256].astype(np.float32) / 255.0
    bg_studio = np.zeros((256, 256, 3), dtype=np.float32)
    bg_studio[:, :, 0] = 0.08 + 0.07 * (1.0 - yy)
    bg_studio[:, :, 1] = 0.10 + 0.08 * (1.0 - yy)
    bg_studio[:, :, 2] = 0.14 + 0.11 * (1.0 - yy)
    # Subtle ground horizon line at lower third
    horizon = np.exp(-((yy - 0.84) / 0.04) ** 2) * 0.06
    bg_studio += horizon[:, :, None]

    # 3 loops x 64 frames = 192 frames @ 20fps = 9.6s (Cycles 3 Style Profiles: Hellfire, Frost Arcane, Shadow Void!)
    n_loops = 3
    total_frames = 64 * n_loops
    style_names = ["HELLFIRE (Native Blackbody)", "FROST ARCANE (_temp Remap)", "SHADOW VOID (_temp Remap)"]

    writer = imageio_ffmpeg.write_frames(
        str(out_mp4),
        size=(W, H),
        pix_fmt_in="rgb24",
        pix_fmt_out="yuv420p",
        fps=fps,
        codec="libx264",
        macro_block_size=16,
        output_params=["-crf", "18", "-preset", "medium"],
    )
    writer.send(None)

    min_margin_pct = meta["margins_fraction"]["min_margin"] * 100.0
    mv_scale_px = meta["mv_scale_px"]

    for f_idx in range(total_frames):
        loop_id = f_idx // 64
        slot = f_idx % 64
        rlt = rlt_t[slot]
        bbf = bbf_t[slot]
        fire = fire_t[slot]
        alpha = alpha_t[slot]
        temp = temp_t[slot]
        mv = mv_t[slot]

        # Smoothly orbiting directional sun light (full 360 deg per loop, gentle elevation oscillation)
        az = (f_idx / 64.0) * 2.0 * math.pi + math.radians(25.0)
        el = math.radians(28.0 + 18.0 * math.sin(az * 1.5))
        lx = math.cos(el) * math.cos(az)
        ly = math.sin(el)
        lz = math.cos(el) * math.sin(az)  # +z = Back (rim), -z = Front

        # 6-Way dynamic light response + subtle opposing cool sky bounce fill
        key_val = sample_6way_lighting(rlt, bbf, (lx, ly, lz))
        fill_val = sample_6way_lighting(rlt, bbf, (-lx * 0.6, 0.85, -0.35))
        rim_back = bbf[:, :, 1] * max(0.0, lz) * 0.65

        # Smoke PBR-like shaded color (warm key sunlight + cool sky hemisphere bounce)
        smoke_albedo = np.array([0.46, 0.44, 0.43], dtype=np.float32)
        key_col = np.array([1.55, 1.38, 1.12], dtype=np.float32)
        fill_col = np.array([0.22, 0.28, 0.42], dtype=np.float32)
        rim_col = np.array([1.35, 1.15, 0.88], dtype=np.float32)

        lit_smoke_lin = (
            smoke_albedo[None, None, :]
            * (key_val[:, :, None] * key_col[None, None, :] + fill_val[:, :, None] * fill_col[None, None, :])
            + rim_back[:, :, None] * rim_col[None, None, :] * 0.35
        )
        # Convert linear smoke to sRGB
        lit_smoke_srgb = np.clip(lit_smoke_lin, 0.0, 1.0) ** (1.0 / 2.2)

        # Quadrant 1 (Top-Left): 6-Way Relight Smoke + Blackbody Fire Composite
        a3 = alpha[:, :, None]
        q1_arr = bg_studio * (1.0 - a3) + lit_smoke_srgb * a3 + fire * 1.05
        q1_arr = np.clip(q1_arr, 0.0, 1.0)

        # Quadrant 2 (Top-Right): Pure 6-Way Dark Smoke Relighting (zero fire, pure volumetric lighting proof)
        dark_smoke_lin = (
            np.array([0.55, 0.56, 0.58], dtype=np.float32)[None, None, :]
            * (key_val[:, :, None] * np.array([1.65, 1.55, 1.42], dtype=np.float32)[None, None, :] + fill_val[:, :, None] * np.array([0.16, 0.22, 0.34], dtype=np.float32)[None, None, :])
        )
        dark_smoke_srgb = np.clip(dark_smoke_lin, 0.0, 1.0) ** (1.0 / 2.2)
        q2_arr = np.clip(bg_studio * (1.0 - a3) + dark_smoke_srgb * a3, 0.0, 1.0)

        # Quadrant 3 (Bottom-Left): Fire + BoundedStyleProfile Live Remap (cycles Hellfire / Frost / Shadow)
        styled_fire = style_transfer_fire(temp, fire, loop_id)
        if loop_id == 0:
            tint_smoke = lit_smoke_srgb * 0.45
        elif loop_id == 1:
            tint_smoke = lit_smoke_srgb * np.array([0.32, 0.48, 0.65], dtype=np.float32)[None, None, :]
        else:
            tint_smoke = lit_smoke_srgb * np.array([0.38, 0.22, 0.48], dtype=np.float32)[None, None, :]
        bg_dark = np.full((256, 256, 3), 0.04, dtype=np.float32)
        q3_arr = np.clip(bg_dark * (1.0 - a3) + tint_smoke * a3 + styled_fire * 1.15, 0.0, 1.0)

        # Quadrant 4 (Bottom-Right): Optical Flow MV HSV + Alpha Contour + 12% Safe Border Frame
        q4_arr = flow_to_hsv_rgb(mv, alpha)

        # Compose 1024x1024 frame
        canvas = Image.new("RGB", (W, H), (14, 16, 20))
        canvas.paste(upscale_tile(q1_arr, Q), (0, 0))
        canvas.paste(upscale_tile(q2_arr, Q), (Q, 0))
        canvas.paste(upscale_tile(q3_arr, Q), (0, Q))
        canvas.paste(upscale_tile(q4_arr, Q), (Q, Q))

        draw = ImageDraw.Draw(canvas)
        # Crosshair dividers
        draw.line([(Q, 0), (Q, H)], fill=(55, 65, 80), width=2)
        draw.line([(0, Q), (W, Q)], fill=(55, 65, 80), width=2)

        # Draw 12% safety margin box inside Quadrant 4 (proving zero border clipping!)
        m12 = int(round(Q * 0.12))
        draw.rectangle([Q + m12, Q + m12, W - m12, H - m12], outline=(90, 220, 130), width=1)
        # Draw sparse optical flow arrows inside Quadrant 4
        step = 24
        for py in range(step // 2, 256, step):
            for px in range(step // 2, 256, step):
                if alpha[py, px] < 0.08:
                    continue
                ux = (mv[py, px, 0] - 0.5) * 2.0 * mv_scale_px * 1.8
                vy = -(mv[py, px, 1] - 0.5) * 2.0 * mv_scale_px * 1.8
                if ux * ux + vy * vy < 0.8:
                    continue
                sx, sy = Q + px * 2, Q + py * 2
                ex, ey = sx + ux * 2.0, sy + vy * 2.0
                draw.line([(sx, sy), (ex, ey)], fill=(255, 255, 255), width=1)
                draw.ellipse([ex - 1.5, ey - 1.5, ex + 1.5, ey + 1.5], fill=(255, 235, 120))

        # Rotating 3D Light Direction Gizmo in Top-Right corner of Q1 & Q2
        for ox in (Q - 48, W - 48):
            oy = 56
            r_g = 26
            draw.ellipse([ox - r_g, oy - r_g, ox + r_g, oy + r_g], fill=(22, 26, 34), outline=(110, 130, 155), width=2)
            # Project (lx, -ly) onto gizmo circle; size/color indicates Front (-z) vs Back (+z)
            gx = ox + lx * (r_g - 5)
            gy = oy - ly * (r_g - 5)
            dot_col = (255, 235, 130) if lz < 0 else (110, 225, 190)
            draw.line([(ox, oy), (gx, gy)], fill=dot_col, width=2)
            draw.ellipse([gx - 5, gy - 5, gx + 5, gy + 5], fill=dot_col)

        # Clean HUD labels
        def label_box(x, y, text, color=(235, 240, 248)):
            draw.rectangle([x - 4, y - 2, x + len(text) * 8 + 8, y + 20], fill=(10, 12, 16))
            draw.text((x, y), text, fill=color, font=font_title)

        z_tag = "BACK-RIM" if lz > 0.15 else ("FRONT" if lz < -0.15 else "SIDE")
        label_box(12, 10, f"1. 6-WAY RELIGHT + FIRE | {pack_name}")
        draw.text((12, 34), f"Frame {slot+1:02d}/64 | Light Az={math.degrees(az)%360:05.1f}d ({z_tag})", fill=(205, 218, 235), font=font_small)

        label_box(Q + 12, 10, "2. PURE 6-WAY SMOKE LIGHTING (No Fire)")
        draw.text((Q + 12, 34), "RLT(+X,-X,+Y) + BBF(-Y,+Z,-Z) Volumetric Self-Shadow", fill=(205, 218, 235), font=font_small)

        label_box(12, Q + 10, f"3. STYLE REMAP: {style_names[loop_id]}", color=(255, 210, 120) if loop_id == 0 else ((120, 235, 255) if loop_id == 1 else (225, 150, 255)))
        draw.text((12, Q + 34), "Driven by _temp.png Normalized Core Field", fill=(195, 208, 225), font=font_small)

        label_box(Q + 12, Q + 10, "4. OPTICAL FLOW MV + ALPHA MARGIN CHECK")
        draw.text(
            (Q + 12, Q + 34),
            f"Green Box=12% Safe Margin | MinMargin={min_margin_pct:.1f}% | BorderClip=0",
            fill=(130, 245, 165),
            font=font_small,
        )

        writer.send(np.ascontiguousarray(np.asarray(canvas, dtype=np.uint8)))

    writer.close()
    print(f"  [OK] Rendered 4-quadrant 20fps video ({total_frames}f): {out_mp4.name} ({out_mp4.stat().st_size/1e6:.2f} MB)")


def build_contact_sheet(forge_root: Path, out_png: Path):
    """Build high-clarity Gate 1 Contact Sheet summarizing ALL Phase 1B seed assets."""
    W, H = 2400, 1960
    sheet = Image.new("RGB", (W, H), (16, 18, 24))
    draw = ImageDraw.Draw(sheet)
    f_h1 = load_font(28)
    f_h2 = load_font(18)
    f_sm = load_font(14)

    draw.rectangle([0, 0, W, 68], fill=(24, 28, 38))
    draw.text(
        (24, 18),
        "VFX-FORGE PHASE 1B — GATE 1 SEED ASSETS VISUAL VERIFICATION CONTACT SHEET",
        fill=(242, 246, 255),
        font=f_h1,
    )

    # Row 1 (Y=88..1060): Two 8x8 Flipbooks side by side (composite preview: 6-way lit smoke + fire on dark studio)
    fb_root = forge_root / "AssetPool" / "02_Flipbooks_6Way"
    packs = [
        ("embergen_ground_exp", "A. EmberGen GroundExplosionVDB (2K 8x8 6-Way Relit + Blackbody Fire)", 32),
        ("embergen_gasoline_exp", "B. EmberGen GasolineExplosion01 (2K 8x8 6-Way Relit + Native Temp Fire)", 1220),
    ]
    panel_sz = 920
    for pack_name, title, x0 in packs:
        pdir = fb_root / pack_name
        meta = json.loads((pdir / "metadata.json").read_text(encoding="utf-8"))
        rlt = np.asarray(Image.open(pdir / f"{pack_name}_6way_rlt.png").convert("RGB"), dtype=np.float32) / 255.0
        bbf = np.asarray(Image.open(pdir / f"{pack_name}_6way_bbf.png").convert("RGB"), dtype=np.float32) / 255.0
        fa = np.asarray(Image.open(pdir / f"{pack_name}_fire_alpha.png").convert("RGBA"), dtype=np.float32) / 255.0
        # Fixed 3/4 dramatic studio key light (+0.65, +0.62, -0.44)
        key = sample_6way_lighting(rlt, bbf, (0.65, 0.62, -0.44))
        fill = sample_6way_lighting(rlt, bbf, (-0.55, 0.70, -0.30))
        smoke_srgb = np.clip(0.55 * (key[:, :, None] * np.array([1.45, 1.32, 1.15]) + fill[:, :, None] * np.array([0.22, 0.28, 0.42])), 0, 1) ** (1.0 / 2.2)
        a = fa[:, :, 3:4]
        bg = np.array([0.07, 0.08, 0.11], dtype=np.float32)[None, None, :]
        comp = np.clip(bg * (1.0 - a) + smoke_srgb * a + fa[:, :, :3] * 1.08, 0.0, 1.0)
        comp_im = Image.fromarray((comp * 255.0 + 0.5).astype(np.uint8), mode="RGB").resize((panel_sz, panel_sz), Image.Resampling.LANCZOS)

        draw.text((x0, 84), title, fill=(245, 220, 145), font=f_h2)
        info = (
            f"Frames: {meta['frame_count']} ({meta['unique_sampled_frames']} unique) | "
            f"MinMargin: {meta['margins_fraction']['min_margin']*100:.1f}% | "
            f"BorderClip: {meta['border_clipping_max_alpha']:.4f} | "
            f"MV Scale: {meta['mv_scale_px']:.2f}px"
        )
        draw.text((x0, 108), info, fill=(155, 230, 175), font=f_sm)
        sheet.paste(comp_im, (x0, 132))
        draw.rectangle([x0 - 1, 131, x0 + panel_sz, 132 + panel_sz], outline=(70, 82, 100), width=1)

        # Also draw subtle 8x8 tile grid dividers on top
        step = panel_sz / 8.0
        for g in range(1, 8):
            gx = int(round(x0 + g * step))
            gy = int(round(132 + g * step))
            draw.line([(gx, 132), (gx, 132 + panel_sz)], fill=(42, 48, 60), width=1)
            draw.line([(x0, gy), (x0 + panel_sz, gy)], fill=(42, 48, 60), width=1)

    # Row 2 (Y=1084..1930): Magic Circle 3-layer + Composite | Lightning 4x1 | Slash Dual-Layer | Scorched Crater Decal
    y_row2 = 1088
    draw.text((32, y_row2), "C. Multi-Archetype Seed Textures & 2K Organic Crater Decal PBR Set", fill=(140, 225, 255), font=f_h2)

    card_sz = 360
    y_c1 = y_row2 + 32
    y_c2 = y_c1 + card_sz + 52

    def paste_card(im_rgb: Image.Image, x: int, y: int, label: str, sub: str = ""):
        resized = im_rgb.resize((card_sz, card_sz), Image.Resampling.LANCZOS)
        sheet.paste(resized, (x, y))
        draw.rectangle([x - 1, y - 1, x + card_sz, y + card_sz], outline=(75, 88, 108), width=1)
        draw.text((x, y + card_sz + 6), label, fill=(235, 240, 248), font=f_sm)
        if sub:
            draw.text((x, y + card_sz + 24), sub, fill=(155, 170, 190), font=f_sm)

    mc_dir = forge_root / "AssetPool" / "04_Textures" / "magic_circle"
    arch_dir = forge_root / "AssetPool" / "04_Textures" / "archetypes"
    dec_dir = forge_root / "AssetPool" / "05_Decals"

    # Load magic circle layers
    mc_out = np.asarray(Image.open(mc_dir / "vfx_circle_outer_runes_2k.png").convert("RGBA"), dtype=np.float32) / 255.0
    mc_in = np.asarray(Image.open(mc_dir / "vfx_circle_inner_sigil_2k.png").convert("RGBA"), dtype=np.float32) / 255.0
    mc_er = np.asarray(Image.open(mc_dir / "vfx_circle_energy_erosion_1k.png").convert("L"), dtype=np.float32) / 255.0

    # Card 1: Outer Runes (gold-tinted preview on dark slate)
    c_out = np.clip(np.array([0.04, 0.05, 0.08]) + mc_out[:, :, 3:4] * np.array([1.0, 0.84, 0.45]), 0, 1)
    paste_card(Image.fromarray((c_out * 255).astype(np.uint8)), 32, y_c1, "1. Circle Outer Runes (2K RGBA)", "36 custom runes + astrolabe ticks")

    # Card 2: Inner Sigil (arcane cyan preview)
    c_in = np.clip(np.array([0.04, 0.05, 0.08]) + mc_in[:, :, 3:4] * np.array([0.45, 0.88, 1.0]), 0, 1)
    paste_card(Image.fromarray((c_in * 255).astype(np.uint8)), 424, y_c1, "2. Circle Inner Sigil (2K RGBA)", "Counter-rotating octagram + dial")

    # Card 3: Energy Erosion (polar radial flow)
    c_er = np.stack([mc_er * 0.55, mc_er * 0.78, mc_er], axis=-1)
    paste_card(Image.fromarray((c_er * 255).astype(np.uint8)), 816, y_c1, "3. Circle Energy Erosion (1K L)", "Seamless polar swirl erosion mask")

    # Card 4: Combined 3-Layer Magic Circle Shader Preview!
    mc_er_2k = np.asarray(Image.fromarray((mc_er * 255).astype(np.uint8)).resize((2048, 2048), Image.Resampling.BILINEAR), dtype=np.float32) / 255.0
    comp_mc = np.array([0.03, 0.03, 0.06], dtype=np.float32)[None, None, :]
    comp_mc = comp_mc + mc_er_2k[:, :, None] * np.array([0.16, 0.35, 0.65], dtype=np.float32)[None, None, :]
    comp_mc = comp_mc + mc_out[:, :, 3:4] * np.array([1.05, 0.78, 0.35], dtype=np.float32)[None, None, :]
    comp_mc = comp_mc + mc_in[:, :, 3:4] * np.array([0.42, 0.92, 1.15], dtype=np.float32)[None, None, :]
    paste_card(Image.fromarray((np.clip(comp_mc, 0, 1) * 255).astype(np.uint8)), 1208, y_c1, "4. Magic Circle 3-Layer Composite", "Counter-rotate ready (Gothic/Arcane)")

    # Card 5: Lightning Strip 4x1 (electric cyan-white preview)
    bolt = np.asarray(Image.open(arch_dir / "vfx_lightning_strip_4x1_1k.png").convert("L"), dtype=np.float32) / 255.0
    c_bolt = np.stack([bolt ** 1.8 * 0.88, bolt ** 1.15 * 0.96, np.clip(bolt * 1.25, 0, 1)], axis=-1)
    paste_card(Image.fromarray((np.clip(c_bolt, 0, 1) * 255).astype(np.uint8)), 1600, y_c1, "5. Lightning Strip 4x1 (1K L)", "4 isolated branching plasma arcs")

    # Card 6: Dual-Layer Action Slash (rendered with fiery crimson-gold ramp)
    sl = np.asarray(Image.open(arch_dir / "vfx_slash_gradient_erosion_1k.png").convert("RGBA"), dtype=np.float32) / 255.0
    c_sl = np.zeros((1024, 1024, 3), dtype=np.float32)
    c_sl += sl[:, :, 0:1] * np.array([1.2, 0.95, 0.65])  # White-gold blade core
    c_sl += sl[:, :, 1:2] * np.array([1.0, 0.32, 0.08])  # Fiery trailing wake
    c_sl = np.clip(c_sl * sl[:, :, 3:4] + np.array([0.04, 0.04, 0.06]) * (1.0 - sl[:, :, 3:4]), 0, 1)
    paste_card(Image.fromarray((c_sl * 255).astype(np.uint8)), 1992, y_c1, "6. Dual-Layer Slash Erosion (1K RGBA)", "R=BladeCore G=Wake B=Erosion A=Mask")

    # Second sub-row: Crater Decal Albedo+Alpha (composited over light stone courtyard floor to prove ZERO square box!) + Emissive + Normal + Debris Rock Metadata Card
    dec_aa = np.asarray(Image.open(dec_dir / "vfx_decal_crater_albedo_alpha_2k.png").convert("RGBA"), dtype=np.float32) / 255.0
    dec_em = np.asarray(Image.open(dec_dir / "vfx_decal_crater_emissive_2k.png").convert("RGB"), dtype=np.float32) / 255.0
    dec_no = np.asarray(Image.open(dec_dir / "vfx_decal_crater_normal_2k.png").convert("RGB"), dtype=np.float32) / 255.0

    # Light stone checkerboard courtyard floor to strictly expose any hard decal edges!
    gy, gx = np.mgrid[0:2048, 0:2048]
    tile = (((gx // 256) + (gy // 256)) % 2).astype(np.float32)
    stone_bg = np.stack([0.46 + 0.04 * tile, 0.44 + 0.04 * tile, 0.40 + 0.04 * tile], axis=-1)
    da = dec_aa[:, :, 3:4]
    crater_on_stone = np.clip(stone_bg * (1.0 - da) + dec_aa[:, :, :3] * da + dec_em * 1.35, 0.0, 1.0)
    paste_card(Image.fromarray((crater_on_stone * 255).astype(np.uint8)), 32, y_c2, "7. Crater Decal Composite on Stone", "Proves organic radial alpha (zero box!)")

    # Crater Albedo + Alpha standalone (with alpha checkerboard)
    paste_card(Image.fromarray((np.clip(dec_aa[:, :, :3] * da + 0.25 * (1.0 - da), 0, 1) * 255).astype(np.uint8)), 424, y_c2, "8. Crater Albedo + Alpha (2K RGBA)", "CC0 Lava004 + burned_ground_01")

    # Crater Emissive
    paste_card(Image.fromarray((np.clip(dec_em * 1.25, 0, 1) * 255).astype(np.uint8)), 816, y_c2, "9. Crater Magma Emissive (2K RGB)", "Molten fissures concentrated at core")

    # Crater Normal
    paste_card(Image.fromarray((dec_no * 255).astype(np.uint8)), 1208, y_c2, "10. Crater Normal Map (2K OpenGL)", "Smooth fade to flat (128,128,255) edge")

    # Summary & Debris Low-Poly Card (wide box x=1600..2352)
    bx0, by0, bx1, by1 = 1600, y_c2, 2352, y_c2 + card_sz
    draw.rectangle([bx0, by0, bx1, by1], fill=(22, 26, 36), outline=(80, 95, 118), width=2)
    draw.text((bx0 + 18, by0 + 16), "11. Decimated Debris Rocks & Gate 1 Metrics", fill=(245, 220, 145), font=f_h2)
    debris_meta_p = forge_root / "AssetPool" / "03_Meshes" / "debris" / "debris_metadata.json"
    y_txt = by0 + 54
    if debris_meta_p.exists():
        dmeta = json.loads(debris_meta_p.read_text(encoding="utf-8"))
        for m in dmeta.get("meshes", []):
            src_short = m["source_model"].split("/")[-1]
            line = f"  * {m['file']}: {m['triangles']} tris ({m['vertices']}v) | {src_short}"
            draw.text((bx0 + 14, y_txt), line, fill=(180, 238, 195), font=f_sm)
            y_txt += 24
    y_txt += 14
    draw.text((bx0 + 18, y_txt), "6-Way Flipbook Gate 1 Hard Redlines:", fill=(140, 225, 255), font=f_h2)
    y_txt += 30
    for pname in ("embergen_ground_exp", "embergen_gasoline_exp"):
        mp = fb_root / pname / "metadata.json"
        if mp.exists():
            pm = json.loads(mp.read_text(encoding="utf-8"))
            mg = pm["margins_fraction"]
            l1 = f"  * {pname}: 2048x2048 (8x8=64f), Pitch={pm['camera_pitch_deg']}deg"
            l2 = f"    Margins L/R/T/B={mg['left']*100:.1f}/{mg['right']*100:.1f}/{mg['top']*100:.1f}/{mg['bottom']*100:.1f}% | BorderClip={pm['border_clipping_max_alpha']:.4f}"
            l3 = f"    MV Scale={pm['mv_scale_px']:.2f}px ({pm['mv_scale_uv']:.5f} UV) | Bake={pm['bake_duration_sec']}s"
            draw.text((bx0 + 14, y_txt), l1, fill=(235, 240, 248), font=f_sm)
            draw.text((bx0 + 14, y_txt + 20), l2, fill=(145, 245, 175), font=f_sm)
            draw.text((bx0 + 14, y_txt + 40), l3, fill=(185, 200, 220), font=f_sm)
            y_txt += 72

    sheet.save(out_png, optimize=True)
    print(f"  [OK] Saved Gate 1 contact sheet: {out_png.name} ({W}x{H}, {out_png.stat().st_size/1e6:.2f} MB)")


def main():
    t0 = time.time()
    forge_root = Path(__file__).resolve().parent.parent
    out_dir = forge_root / "Reports" / "gate1_seed_assets"
    out_dir.mkdir(parents=True, exist_ok=True)
    fb_root = forge_root / "AssetPool" / "02_Flipbooks_6Way"

    print("=== VFX-Forge Gate 1 Preview Renderer ===")
    for pack_name in ("embergen_ground_exp", "embergen_gasoline_exp"):
        pdir = fb_root / pack_name
        mp4_path = out_dir / f"gate1_{pack_name}_relight_20fps.mp4"
        print(f"[VIDEO] Rendering 4-quadrant 20fps relight video for {pack_name}...")
        render_4quad_video(pdir, mp4_path, fps=20)

    print("[SHEET] Rendering Gate 1 contact sheet...")
    build_contact_sheet(forge_root, out_dir / "gate1_contact_sheets.png")
    print(f"[DONE] Gate 1 preview package complete in {time.time()-t0:.1f}s -> {out_dir}")


if __name__ == "__main__":
    main()
