#!/usr/bin/env python3
"""
VFX-Forge Phase 1B: Multi-Archetype Seed Textures & Decals Generator
Generates production-grade crisp 2K/1K textures using Python 3.12 + NumPy + Pillow:
  1. Magic Circle 3-Layer Set (AssetPool/04_Textures/magic_circle/):
     - vfx_circle_outer_runes_2k.png  (2048x2048 RGBA, gothic/arcane outer rune ring & filigree)
     - vfx_circle_inner_sigil_2k.png  (2048x2048 RGBA, counter-rotating inner star sigil & dial)
     - vfx_circle_energy_erosion_1k.png (1024x1024 L, polar radial streaming & erosion mask)
  2. Archetype Textures (AssetPool/04_Textures/archetypes/):
     - vfx_lightning_strip_4x1_1k.png (1024x1024 L, 4 crisp branching electric arc strips)
     - vfx_slash_gradient_erosion_1k.png (1024x1024 RGBA, dual-layer action slash blade + ember erosion)
  3. Crater Scorch Decal Set (AssetPool/05_Decals/):
     - Built from real CC0 AmbientCG Lava004_2K + Poly Haven burned_ground_01_2k!
     - vfx_decal_crater_albedo_alpha_2k.png (2048x2048 RGBA, organic radial falloff, zero square edge)
     - vfx_decal_crater_emissive_2k.png     (2048x2048 RGB, molten magma cracks concentrated at core)
     - vfx_decal_crater_normal_2k.png       (2048x2048 RGB, OpenGL tangent-space normal blended flat at border)
"""

import json
import math
import time
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter


def hash2(ix: np.ndarray, iy: np.ndarray, seed: int = 0) -> np.ndarray:
    n = ix * 374761393 + iy * 668265263 + seed * 1442695041
    n = (n ^ (n >> 13)) * 1274126177
    n = n ^ (n >> 16)
    return (n & 0x7FFFFFFF).astype(np.float32) / float(0x7FFFFFFF)


def value_noise_periodic(u: np.ndarray, v: np.ndarray, px: int, py: int, seed: int = 0) -> np.ndarray:
    x = u * px
    y = v * py
    x0 = np.floor(x).astype(np.int64)
    y0 = np.floor(y).astype(np.int64)
    fx = (x - x0).astype(np.float32)
    fy = (y - y0).astype(np.float32)
    sx = fx * fx * (3.0 - 2.0 * fx)
    sy = fy * fy * (3.0 - 2.0 * fy)

    ix0 = x0 % px
    ix1 = (x0 + 1) % px
    iy0 = y0 % py
    iy1 = (y0 + 1) % py

    c00 = hash2(ix0, iy0, seed)
    c10 = hash2(ix1, iy0, seed)
    c01 = hash2(ix0, iy1, seed)
    c11 = hash2(ix1, iy1, seed)

    nx0 = c00 * (1.0 - sx) + c10 * sx
    nx1 = c01 * (1.0 - sx) + c11 * sx
    return nx0 * (1.0 - sy) + nx1 * sy


def fbm_periodic(u: np.ndarray, v: np.ndarray, base_px: int, base_py: int, octaves: int = 5, seed: int = 42) -> np.ndarray:
    acc = np.zeros_like(u, dtype=np.float32)
    amp = 0.5
    norm = 0.0
    px, py = base_px, base_py
    for o in range(octaves):
        acc += amp * value_noise_periodic(u, v, px, py, seed + o * 17)
        norm += amp
        amp *= 0.5
        px *= 2
        py *= 2
    return acc / max(norm, 1e-6)


def smoothstep(edge0, edge1, x: np.ndarray) -> np.ndarray:
    diff = edge1 - edge0
    safe_diff = np.where(np.abs(diff) < 1e-6, 1e-6, diff)
    t = np.clip((x - edge0) / safe_diff, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def draw_runic_glyph(draw: ImageDraw.ImageDraw, cx: float, cy: float, angle: float, size: float, glyph_id: int, width: int):
    """Draw sharp custom Elder-Futhark / Gothic arcane rune strokes oriented radially."""
    # Local glyph segments in [-0.45, 0.45] x [-0.5, 0.5]
    RUNE_BANK = [
        [((-0.25, -0.5), (-0.25, 0.5)), ((-0.25, -0.45), (0.3, -0.1)), ((-0.25, -0.05), (0.25, 0.25))],  # Fehu-like
        [((-0.25, -0.5), (-0.25, 0.5)), ((-0.25, -0.35), (0.25, -0.05)), ((0.25, -0.05), (-0.25, 0.25))],  # Thurisaz
        [((0.0, -0.5), (0.0, 0.5)), ((-0.3, -0.25), (0.0, 0.05)), ((0.3, -0.25), (0.0, 0.05))],  # Algiz
        [((-0.3, -0.5), (-0.3, 0.5)), ((0.3, -0.5), (0.3, 0.5)), ((-0.3, -0.4), (0.3, 0.4))],  # Hagalaz
        [((-0.3, -0.5), (0.3, 0.5)), ((0.3, -0.5), (-0.3, 0.5))],  # Gebo
        [((0.0, -0.5), (0.0, 0.5)), ((-0.32, -0.2), (0.0, -0.5)), ((0.32, -0.2), (0.0, -0.5))],  # Tiwaz
        [((-0.25, -0.5), (-0.25, 0.5)), ((-0.25, -0.5), (0.25, -0.2)), ((0.25, -0.2), (-0.25, 0.05)), ((-0.25, 0.05), (0.3, 0.45))],  # Raido
        [((-0.25, -0.5), (-0.25, 0.5)), ((0.25, -0.5), (0.25, 0.5)), ((-0.25, -0.5), (0.0, -0.15)), ((0.25, -0.5), (0.0, -0.15))],  # Ehwaz
        [((0.0, -0.5), (0.32, 0.0)), ((0.32, 0.0), (0.0, 0.5)), ((0.0, 0.5), (-0.32, 0.0)), ((-0.32, 0.0), (0.0, -0.5)), ((0.0, -0.5), (0.0, 0.5))],  # Ingwaz+stem
        [((-0.3, -0.5), (0.25, -0.15)), ((0.25, -0.15), (-0.25, 0.15)), ((-0.25, 0.15), (0.3, 0.5))],  # Sowilo
        [((-0.28, -0.5), (-0.28, 0.5)), ((0.28, -0.5), (0.28, 0.5)), ((-0.28, -0.45), (0.28, 0.45)), ((0.28, -0.45), (-0.28, 0.45))],  # Dagaz
        [((0.0, -0.5), (0.0, 0.5)), ((-0.28, -0.35), (0.28, 0.15)), ((-0.28, 0.0), (0.28, 0.45))],  # Ansuz-variant
    ]
    segs = RUNE_BANK[glyph_id % len(RUNE_BANK)]
    # Tangent & radial basis at `angle` (so top of rune points outward)
    rad_x, rad_y = math.cos(angle), math.sin(angle)
    tan_x, tan_y = -math.sin(angle), math.cos(angle)

    def to_px(lx: float, ly: float):
        # ly=-0.5 is outer top, ly=+0.5 is inner bottom
        px = cx + (lx * tan_x - ly * rad_x) * size
        py = cy + (lx * tan_y - ly * rad_y) * size
        return (px, py)

    for (x0, y0), (x1, y1) in segs:
        p0 = to_px(x0, y0)
        p1 = to_px(x1, y1)
        draw.line([p0, p1], fill=255, width=width)
        # Subtle gothic diamond serif endpoints
        r_dot = max(1.5, width * 0.55)
        draw.ellipse([p0[0] - r_dot, p0[1] - r_dot, p0[0] + r_dot, p0[1] + r_dot], fill=255)
        draw.ellipse([p1[0] - r_dot, p1[1] - r_dot, p1[0] + r_dot, p1[1] + r_dot], fill=255)


def generate_magic_circle_set(out_dir: Path) -> list[dict]:
    out_dir.mkdir(parents=True, exist_ok=True)
    meta = []

    # ------------------------------------------------------------------
    # 1. Outer Gothic/Arcane Rune Ring (4K supersampled -> 2048x2048 RGBA)
    # ------------------------------------------------------------------
    S = 4096
    c = S / 2.0
    img_outer = Image.new("L", (S, S), 0)
    draw = ImageDraw.Draw(img_outer)

    def circle_ring(r_norm: float, width_px: int, val: int = 255):
        r = r_norm * (S * 0.5)
        draw.ellipse([c - r, c - r, c + r, c + r], outline=val, width=width_px)

    # Outer double border + gothic crown points
    circle_ring(0.935, 16, 255)
    circle_ring(0.910, 7, 215)
    circle_ring(0.892, 5, 175)
    circle_ring(0.755, 14, 255)
    circle_ring(0.732, 6, 210)
    circle_ring(0.695, 4, 150)

    # 72 fine astrolabe degree ticks between r=0.892 and r=0.910
    for i in range(72):
        ang = i * (2.0 * math.pi / 72.0)
        r0 = (0.875 if i % 3 == 0 else 0.890) * (S * 0.5)
        r1 = 0.910 * (S * 0.5)
        w = 8 if i % 6 == 0 else 4
        draw.line(
            [(c + r0 * math.cos(ang), c + r0 * math.sin(ang)), (c + r1 * math.cos(ang), c + r1 * math.sin(ang))],
            fill=235 if i % 3 == 0 else 170,
            width=w,
        )

    # 12 gothic pointed arch medallions & cardinal diamond nodes around the outer ring
    for i in range(12):
        ang = i * (2.0 * math.pi / 12.0)
        # Spiked gothic spear pointing outward at r=0.935..0.975
        r_tip = (0.978 if i % 3 == 0 else 0.962) * (S * 0.5)
        r_base = 0.930 * (S * 0.5)
        da = 0.022 if i % 3 == 0 else 0.015
        poly = [
            (c + r_tip * math.cos(ang), c + r_tip * math.sin(ang)),
            (c + r_base * math.cos(ang + da), c + r_base * math.sin(ang + da)),
            (c + (r_base - 40) * math.cos(ang), c + (r_base - 40) * math.sin(ang)),
            (c + r_base * math.cos(ang - da), c + r_base * math.sin(ang - da)),
        ]
        draw.polygon(poly, fill=255)

        # Divider pillars between rune sectors
        r_in = 0.755 * (S * 0.5)
        r_out = 0.892 * (S * 0.5)
        draw.line(
            [(c + r_in * math.cos(ang), c + r_in * math.sin(ang)), (c + r_out * math.cos(ang), c + r_out * math.sin(ang))],
            fill=240,
            width=8,
        )
        # Small glowing jewel circle on each divider
        rm = 0.824 * (S * 0.5)
        mx, my = c + rm * math.cos(ang), c + rm * math.sin(ang)
        draw.ellipse([mx - 22, my - 22, mx + 22, my + 22], fill=0, outline=255, width=7)
        draw.ellipse([mx - 8, my - 8, mx + 8, my + 8], fill=255)

        # Gothic trefoil arch between adjacent dividers at r=0.732..0.695
        ang_mid = ang + math.pi / 12.0
        r_arc = 0.714 * (S * 0.5)
        ax, ay = c + r_arc * math.cos(ang_mid), c + r_arc * math.sin(ang_mid)
        draw.ellipse([ax - 24, ay - 24, ax + 24, ay + 24], outline=210, width=5)

    # 36 crisp custom arcane runes evenly placed in the main rune track (3 per sector, skipping dividers)
    rune_r = 0.824 * (S * 0.5)
    for sec in range(12):
        base_ang = sec * (2.0 * math.pi / 12.0)
        for sub in (1, 2, 3):
            ang = base_ang + (sub / 4.0) * (2.0 * math.pi / 12.0)
            rx = c + rune_r * math.cos(ang)
            ry = c + rune_r * math.sin(ang)
            draw_runic_glyph(draw, rx, ry, ang, size=145.0, glyph_id=sec * 3 + sub, width=11)

    # Subtle interlaced sinusoidal filigree wave along r=0.714
    pts_w1, pts_w2 = [], []
    steps = 720
    for k in range(steps + 1):
        ang = k * (2.0 * math.pi / steps)
        r1 = (0.714 + 0.014 * math.sin(24.0 * ang)) * (S * 0.5)
        r2 = (0.714 - 0.014 * math.sin(24.0 * ang)) * (S * 0.5)
        pts_w1.append((c + r1 * math.cos(ang), c + r1 * math.sin(ang)))
        pts_w2.append((c + r2 * math.cos(ang), c + r2 * math.sin(ang)))
    draw.line(pts_w1, fill=195, width=5)
    draw.line(pts_w2, fill=195, width=5)

    # Downsample 4K -> 2K LANCZOS for razor-sharp anti-aliasing + subtle bloom halo
    outer_2k = img_outer.resize((2048, 2048), Image.Resampling.LANCZOS)
    outer_glow = outer_2k.filter(ImageFilter.GaussianBlur(radius=4.5))
    arr_core = np.asarray(outer_2k, dtype=np.float32) / 255.0
    arr_glow = np.asarray(outer_glow, dtype=np.float32) / 255.0
    alpha_o = np.clip(arr_core + 0.42 * arr_glow, 0.0, 1.0)
    rgb_o = np.clip(arr_core * 1.0 + 0.65 * arr_glow, 0.0, 1.0)
    rgba_o = np.stack([rgb_o, rgb_o, rgb_o, alpha_o], axis=-1)
    p_outer = out_dir / "vfx_circle_outer_runes_2k.png"
    Image.fromarray((rgba_o * 255.0 + 0.5).astype(np.uint8), mode="RGBA").save(p_outer, optimize=True)
    meta.append({"file": p_outer.name, "resolution": "2048x2048", "mode": "RGBA"})

    # ------------------------------------------------------------------
    # 2. Inner Counter-Rotating Star Sigil & Vernier Dial (4K -> 2048x2048 RGBA)
    # ------------------------------------------------------------------
    img_inner = Image.new("L", (S, S), 0)
    draw_i = ImageDraw.Draw(img_inner)

    def circle_i(r_norm: float, width_px: int, val: int = 255):
        r = r_norm * (S * 0.5)
        draw_i.ellipse([c - r, c - r, c + r, c + r], outline=val, width=width_px)

    circle_i(0.665, 14, 255)
    circle_i(0.642, 6, 205)
    circle_i(0.460, 10, 235)
    circle_i(0.440, 5, 175)
    circle_i(0.245, 11, 250)
    circle_i(0.115, 8, 255)

    # Interlaced 8-pointed Gothic Octagram (two rotated squares + inner star polygon)
    r_oct = 0.642 * (S * 0.5)
    for rot_deg in (0.0, 45.0):
        sq_pts = []
        for k in range(5):
            ang = math.radians(rot_deg + k * 90.0)
            sq_pts.append((c + r_oct * math.cos(ang), c + r_oct * math.sin(ang)))
        draw_i.line(sq_pts, fill=255, width=12)
        # Inner parallel bevel line
        sq_in = []
        for k in range(5):
            ang = math.radians(rot_deg + k * 90.0)
            sq_in.append((c + (r_oct - 26) * math.cos(ang), c + (r_oct - 26) * math.sin(ang)))
        draw_i.line(sq_in, fill=185, width=5)

    # Secondary 12-point star geometry (two hexagrams rotated 30 deg) inside r=0.460
    r_hex = 0.455 * (S * 0.5)
    for rot_deg in (0.0, 60.0, 30.0, 90.0):
        tri = []
        for k in range(4):
            ang = math.radians(rot_deg + k * 120.0)
            tri.append((c + r_hex * math.cos(ang), c + r_hex * math.sin(ang)))
        w = 9 if rot_deg in (0.0, 60.0) else 5
        val = 240 if rot_deg in (0.0, 60.0) else 160
        draw_i.line(tri, fill=val, width=w)

    # 8 radial compass rays + crescent moons on octagram vertices
    for i in range(8):
        ang = i * (math.pi / 4.0)
        r0 = 0.115 * (S * 0.5)
        r1 = 0.642 * (S * 0.5)
        draw_i.line(
            [(c + r0 * math.cos(ang), c + r0 * math.sin(ang)), (c + r1 * math.cos(ang), c + r1 * math.sin(ang))],
            fill=210,
            width=7 if i % 2 == 0 else 4,
        )
        # Node orb at r=0.555
        ro = 0.555 * (S * 0.5)
        ox, oy = c + ro * math.cos(ang), c + ro * math.sin(ang)
        draw_i.ellipse([ox - 46, oy - 46, ox + 46, oy + 46], fill=0, outline=255, width=10)
        draw_i.ellipse([ox - 24, oy - 24, ox + 24, oy + 24], outline=210, width=5)
        draw_i.ellipse([ox - 10, oy - 10, ox + 10, oy + 10], fill=255)

        # Sharp diamond petal in central core (r=0.115..0.245)
        r_c0, r_c1 = 0.115 * (S * 0.5), 0.245 * (S * 0.5)
        r_cm = 0.180 * (S * 0.5)
        da = 0.13
        petal = [
            (c + r_c0 * math.cos(ang), c + r_c0 * math.sin(ang)),
            (c + r_cm * math.cos(ang + da), c + r_cm * math.sin(ang + da)),
            (c + r_c1 * math.cos(ang), c + r_c1 * math.sin(ang)),
            (c + r_cm * math.cos(ang - da), c + r_cm * math.sin(ang - da)),
        ]
        draw_i.polygon(petal, outline=245, width=6)

    # 48 vernier dial ticks around r=0.642..0.665
    for i in range(48):
        ang = i * (2.0 * math.pi / 48.0)
        r0 = 0.642 * (S * 0.5)
        r1 = 0.665 * (S * 0.5)
        draw_i.line(
            [(c + r0 * math.cos(ang), c + r0 * math.sin(ang)), (c + r1 * math.cos(ang), c + r1 * math.sin(ang))],
            fill=230 if i % 2 == 0 else 160,
            width=6 if i % 6 == 0 else 4,
        )

    # Central crisp 4-point star emblem
    r_star_out = 0.095 * (S * 0.5)
    r_star_in = 0.028 * (S * 0.5)
    star_pts = []
    for k in range(8):
        ang = k * (math.pi / 4.0)
        rr = r_star_out if k % 2 == 0 else r_star_in
        star_pts.append((c + rr * math.cos(ang), c + rr * math.sin(ang)))
    draw_i.polygon(star_pts, fill=255)

    inner_2k = img_inner.resize((2048, 2048), Image.Resampling.LANCZOS)
    inner_glow = inner_2k.filter(ImageFilter.GaussianBlur(radius=4.5))
    arr_ic = np.asarray(inner_2k, dtype=np.float32) / 255.0
    arr_ig = np.asarray(inner_glow, dtype=np.float32) / 255.0
    alpha_i = np.clip(arr_ic + 0.42 * arr_ig, 0.0, 1.0)
    rgb_i = np.clip(arr_ic * 1.0 + 0.65 * arr_ig, 0.0, 1.0)
    rgba_i = np.stack([rgb_i, rgb_i, rgb_i, alpha_i], axis=-1)
    p_inner = out_dir / "vfx_circle_inner_sigil_2k.png"
    Image.fromarray((rgba_i * 255.0 + 0.5).astype(np.uint8), mode="RGBA").save(p_inner, optimize=True)
    meta.append({"file": p_inner.name, "resolution": "2048x2048", "mode": "RGBA"})

    # ------------------------------------------------------------------
    # 3. Polar Radial Energy & Erosion Mask (1024x1024 L)
    # ------------------------------------------------------------------
    N = 1024
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
    nx = (xx / (N - 1) - 0.5) * 2.0
    ny = (yy / (N - 1) - 0.5) * 2.0
    rad = np.sqrt(nx * nx + ny * ny)
    theta = (np.arctan2(ny, nx) / (2.0 * math.pi)) % 1.0  # Seamlessly periodic in [0, 1)

    # Swirled polar coordinates (seamless angular periodicity!)
    swirl_theta = (theta + 0.22 * rad) % 1.0
    n_stream = fbm_periodic(swirl_theta, rad * 0.9, base_px=16, base_py=4, octaves=5, seed=101)
    n_warp = fbm_periodic((theta - 0.15 * rad) % 1.0, rad * 1.4, base_px=12, base_py=6, octaves=4, seed=207)
    n_fine = fbm_periodic((theta + 0.08 * n_warp) % 1.0, rad * 2.0 + 0.12 * n_stream, base_px=24, base_py=8, octaves=4, seed=313)

    # Smooth circular energy envelope: zero at edges (r>=0.98) and softly hollow/breathing center
    outer_fade = 1.0 - smoothstep(0.68, 0.97, rad)
    ring_band = np.exp(-((rad - 0.72) / 0.22) ** 2) * 0.55 + 0.45
    energy = (0.50 * n_stream + 0.35 * n_fine + 0.15 * n_warp) * outer_fade * ring_band
    energy = np.clip((energy - 0.08) / 0.72, 0.0, 1.0) ** 0.92
    p_erosion = out_dir / "vfx_circle_energy_erosion_1k.png"
    Image.fromarray((energy * 255.0 + 0.5).astype(np.uint8), mode="L").save(p_erosion, optimize=True)
    meta.append({"file": p_erosion.name, "resolution": "1024x1024", "mode": "L"})

    return meta


def build_lightning_branch(
    rng: np.random.Generator,
    x0: float,
    y0: float,
    x1: float,
    y1: float,
    jitter: float,
    depth: int = 6,
) -> list[tuple[float, float]]:
    """Midpoint-displacement jagged lightning polyline."""
    pts = [(x0, y0), (x1, y1)]
    cur_j = jitter
    for _ in range(depth):
        new_pts = [pts[0]]
        for a, b in zip(pts[:-1], pts[1:]):
            mx = 0.5 * (a[0] + b[0])
            my = 0.5 * (a[1] + b[1])
            dx, dy = b[0] - a[0], b[1] - a[1]
            seg_len = math.hypot(dx, dy) + 1e-6
            # Displace perpendicular to segment (mostly vertical for horizontal strip)
            nx, ny = -dy / seg_len, dx / seg_len
            disp = rng.normal(0.0, cur_j)
            new_pts.append((mx + nx * disp * 0.35, my + ny * disp))
            new_pts.append(b)
        pts = new_pts
        cur_j *= 0.54
    return pts


def generate_archetype_textures(out_dir: Path) -> list[dict]:
    out_dir.mkdir(parents=True, exist_ok=True)
    meta = []

    # ------------------------------------------------------------------
    # 1. 4x1 High-Contrast Branching Lightning Strip (1024x1024 L)
    #    4 horizontal strips (each 1024x256), crisp core + plasma forks + glow, zero strip bleed!
    # ------------------------------------------------------------------
    W, H = 2048, 2048  # 2x supersample -> 1024x1024
    strip_h = H // 4
    core_canvas = Image.new("L", (W, H), 0)
    glow_canvas = Image.new("L", (W, H), 0)
    dc = ImageDraw.Draw(core_canvas)
    dg = ImageDraw.Draw(glow_canvas)

    rng = np.random.default_rng(20261209)
    half_band = strip_h * 0.40

    def soft_bound_y(y_val: float, center_y: float) -> float:
        return center_y + half_band * math.tanh((y_val - center_y) / half_band)

    for row in range(4):
        yc = (row + 0.5) * strip_h

        # Primary high-voltage trunk from x=24 to x=W-24 with smooth soft-tanh bounding (zero flat clamping!)
        main_pts = build_lightning_branch(rng, 24.0, yc, W - 24.0, yc, jitter=68.0 + row * 6.0, depth=7)
        main_pts = [(x, soft_bound_y(y, yc)) for x, y in main_pts]
        dc.line(main_pts, fill=255, width=10)
        dg.line(main_pts, fill=235, width=22)

        # Secondary interwoven plasma filament hugging main trunk
        sec_pts = build_lightning_branch(rng, 48.0, yc, W - 48.0, yc, jitter=78.0, depth=6)
        sec_pts = [(x, soft_bound_y(y, yc)) for x, y in sec_pts]
        dc.line(sec_pts, fill=195, width=4)
        dg.line(sec_pts, fill=150, width=11)

        # 7..9 forked crackling side branches tapering naturally inside strip bounds
        n_forks = 7 + (row % 2)
        for k in range(n_forks):
            idx = int(rng.integers(14, len(main_pts) - 18))
            sx, sy = main_pts[idx]
            dir_y = 1.0 if (k % 2 == 0) else -1.0
            branch_len_x = float(rng.uniform(150.0, 360.0))
            branch_len_y = dir_y * float(rng.uniform(55.0, 125.0))
            ex = min(W - 32.0, sx + branch_len_x)
            ey = soft_bound_y(sy + branch_len_y, yc)
            b_pts = build_lightning_branch(rng, sx, sy, ex, ey, jitter=32.0, depth=5)
            b_pts = [(x, soft_bound_y(y, yc)) for x, y in b_pts]
            dc.line(b_pts, fill=220, width=5)
            dg.line(b_pts, fill=165, width=12)

            if len(b_pts) > 10:
                tx, ty = b_pts[len(b_pts) // 2]
                tex = min(W - 32.0, tx + float(rng.uniform(65.0, 150.0)))
                tey = soft_bound_y(ty + dir_y * float(rng.uniform(22.0, 62.0)), yc)
                t_pts = build_lightning_branch(rng, tx, ty, tex, tey, jitter=16.0, depth=4)
                t_pts = [(x, soft_bound_y(y, yc)) for x, y in t_pts]
                dc.line(t_pts, fill=170, width=3)
                dg.line(t_pts, fill=115, width=7)

    # Combine crisp core + dual-scale electric corona bloom
    core_1k = np.asarray(core_canvas.resize((1024, 1024), Image.Resampling.LANCZOS), dtype=np.float32) / 255.0
    glow_1k_img = glow_canvas.resize((1024, 1024), Image.Resampling.LANCZOS)
    g_tight = np.asarray(glow_1k_img.filter(ImageFilter.GaussianBlur(radius=3.5)), dtype=np.float32) / 255.0
    g_wide = np.asarray(glow_1k_img.filter(ImageFilter.GaussianBlur(radius=11.0)), dtype=np.float32) / 255.0

    # Strict vertical strip isolation mask so adjacent strips NEVER bleed into each other!
    yy = np.arange(1024, dtype=np.float32)[:, None]
    local_v = (yy % 256.0) / 256.0
    strip_mask = smoothstep(0.02, 0.10, local_v) * (1.0 - smoothstep(0.90, 0.98, local_v))
    # Gentle X-endpoint taper for ribbon/beam tileability
    xx = np.arange(1024, dtype=np.float32)[None, :] / 1023.0
    x_mask = smoothstep(0.0, 0.03, xx) * (1.0 - smoothstep(0.97, 1.0, xx))

    lightning = np.clip((core_1k * 1.15 + g_tight * 0.65 + g_wide * 0.35) * strip_mask * x_mask, 0.0, 1.0)
    p_bolt = out_dir / "vfx_lightning_strip_4x1_1k.png"
    Image.fromarray((lightning * 255.0 + 0.5).astype(np.uint8), mode="L").save(p_bolt, optimize=True)
    meta.append({"file": p_bolt.name, "resolution": "1024x1024", "mode": "L", "strips": "4x1 horizontal"})

    # ------------------------------------------------------------------
    # 2. Modern Action-Game Dual-Layer Slash Blade + Ember Erosion (1024x1024 RGBA)
    #    UV contract matching vfx_mesh_slash_arc_180/240.obj:
    #      U (horizontal 0->1): sweep from tail (0) to sharp leading blade tip (1)
    #      V (vertical 0->1): radial cross-section from inner edge (0) to sharp outer cutting edge (1)
    #    Channels:
    #      R = Primary Razor Blade Core (high contrast leading edge + velocity streaks)
    #      G = Secondary Trailing Afterglow / Flame Ribbon
    #      B = Dissolve / Ember Erosion Noise Field (for NovaShader / Erosion Cutout)
    #      A = Combined Sculpted Slash Alpha Silhouette
    # ------------------------------------------------------------------
    N = 1024
    v_grid, u_grid = np.mgrid[0:N, 0:N].astype(np.float32) / float(N - 1)
    # Flip v so v=1 (outer cutting edge) sits at top of image for intuitive visual inspection
    v_rad = 1.0 - v_grid

    # Anisotropic high-speed motion streaks stretched along U
    n_streak = fbm_periodic(u_grid * 0.5, v_rad * 1.0, base_px=4, base_py=28, octaves=5, seed=701)
    n_wisps = fbm_periodic(u_grid * 1.0 + 0.12 * n_streak, v_rad * 1.0, base_px=8, base_py=18, octaves=4, seed=733)
    n_ember = fbm_periodic(u_grid * 1.0, v_rad * 1.0, base_px=12, base_py=12, octaves=5, seed=769)

    # Curved razor-sharp blade profile sweeping toward leading outer cutting tip near u=0.86
    u_envelope = smoothstep(0.06, 0.56, u_grid) * (1.0 - smoothstep(0.88, 0.99, u_grid))
    outer_edge_pos = 0.90 - 0.16 * (1.0 - smoothstep(0.0, 0.80, u_grid)) ** 1.7
    # Crisp, razor-sharp primary cutting edge
    dist_blade = np.abs(v_rad - outer_edge_pos)
    blade_width = 0.016 + 0.024 * u_envelope
    blade_core = np.exp(-((dist_blade / blade_width) ** 2.2)) * smoothstep(0.22, 0.78, u_grid) * (1.0 - smoothstep(0.89, 0.99, u_grid))
    blade_core = np.clip(blade_core * (0.85 + 0.30 * n_streak), 0.0, 1.0)

    # Secondary crisp inner edge streak + swept plasma wake
    behind_edge = smoothstep(outer_edge_pos + 0.025, outer_edge_pos - 0.025, v_rad)
    inner_taper = smoothstep(0.18 + 0.38 * (1.0 - u_envelope), outer_edge_pos - 0.03, v_rad)
    wake_body = behind_edge * inner_taper * u_envelope
    # High-contrast sharp speed-line ribbons carved into wake
    streaks = smoothstep(0.36, 0.72, 0.68 * n_streak + 0.32 * n_wisps) ** 1.3
    secondary_flame = np.clip(wake_body * (0.16 + 1.08 * streaks), 0.0, 1.0)

    # Crisp highlight ribbon + sparks along the sweep
    spark_field = np.clip((n_ember - 0.68) / 0.28, 0.0, 1.0) ** 2.0 * wake_body * 0.85

    # Channel packing
    ch_r = np.clip(blade_core * 1.15 + secondary_flame * 0.32, 0.0, 1.0)
    ch_g = np.clip(secondary_flame * 0.95 + blade_core * 0.60 + spark_field * 0.5, 0.0, 1.0)
    ch_b = np.clip(0.55 * n_ember + 0.45 * n_streak, 0.0, 1.0)
    # Zero border guarantee
    border_fade = (
        smoothstep(0.0, 0.03, u_grid)
        * (1.0 - smoothstep(0.97, 1.0, u_grid))
        * smoothstep(0.0, 0.04, v_rad)
        * (1.0 - smoothstep(0.96, 1.0, v_rad))
    )
    ch_a = np.clip(np.maximum(blade_core, secondary_flame * 0.92 + spark_field) * border_fade, 0.0, 1.0)

    slash_rgba = np.stack([ch_r * border_fade, ch_g * border_fade, ch_b, ch_a], axis=-1)
    p_slash = out_dir / "vfx_slash_gradient_erosion_1k.png"
    Image.fromarray((slash_rgba * 255.0 + 0.5).astype(np.uint8), mode="RGBA").save(p_slash, optimize=True)
    meta.append(
        {
            "file": p_slash.name,
            "resolution": "1024x1024",
            "mode": "RGBA",
            "channels": "R=BladeCore, G=TrailingFlameWake, B=ErosionNoise, A=SculptedAlpha",
        }
    )

    return meta


def generate_crater_decal_set(forge_root: Path, out_dir: Path) -> list[dict]:
    out_dir.mkdir(parents=True, exist_ok=True)
    lava_dir = forge_root / "AssetPool" / "01_RawCC0" / "extra_cc0_vfx" / "ambientcg_Lava004_2K"
    burn_dir = forge_root / "AssetPool" / "01_RawCC0" / "polyhaven_pbr" / "tex_burned_ground_01_2k"

    N = 2048

    def load_rgb(p: Path) -> np.ndarray:
        with Image.open(p) as im:
            im_rgb = im.convert("RGB")
            if im_rgb.size != (N, N):
                im_rgb = im_rgb.resize((N, N), Image.Resampling.LANCZOS)
            return np.asarray(im_rgb, dtype=np.float32) / 255.0

    lava_col = load_rgb(lava_dir / "Lava004_2K-JPG_Color.jpg")
    lava_emi = load_rgb(lava_dir / "Lava004_2K-JPG_Emission.jpg")
    lava_nor = load_rgb(lava_dir / "Lava004_2K-JPG_NormalGL.jpg")

    burn_col = load_rgb(burn_dir / "burned_ground_01_diff_2k.png")
    burn_nor = load_rgb(burn_dir / "burned_ground_01_nor_gl_2k.png")

    # Coordinate grid in [-1, 1]
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
    nx = (xx / (N - 1) - 0.5) * 2.0
    ny = (yy / (N - 1) - 0.5) * 2.0
    rad = np.sqrt(nx * nx + ny * ny)
    theta = (np.arctan2(ny, nx) / (2.0 * math.pi)) % 1.0

    # Organic domain-warped irregular blast crater mask (strictly 0.0 on all 4 borders!)
    u = xx / float(N - 1)
    v = yy / float(N - 1)
    n_macro = fbm_periodic(u, v, base_px=6, base_py=6, octaves=5, seed=901)
    n_ray = fbm_periodic(theta, np.clip(rad * 0.65, 0.0, 0.999), base_px=14, base_py=4, octaves=4, seed=929)
    n_detail = fbm_periodic(u, v, base_px=18, base_py=18, octaves=4, seed=953)

    # Distort radius organically with blast rays & rocky breakup
    warped_r = rad + 0.16 * (n_macro - 0.5) + 0.12 * (n_ray - 0.5) + 0.06 * (n_detail - 0.5)
    # Hard safety falloff inside r=0.94 so border pixels are mathematically 0.0 (ZERO square box!)
    safe_circle = 1.0 - smoothstep(0.80, 0.95, rad)
    organic_alpha = (1.0 - smoothstep(0.42, 0.86, warped_r)) * safe_circle
    # Subtle soot breakup near outer edge
    edge_breakup = smoothstep(0.18, 0.68, 0.55 * n_macro + 0.45 * n_detail)
    outer_zone = smoothstep(0.35, 0.82, warped_r)
    alpha_mask = np.clip(organic_alpha * (1.0 - 0.45 * outer_zone * (1.0 - edge_breakup)), 0.0, 1.0)
    alpha_mask = np.where(alpha_mask < 0.004, 0.0, alpha_mask)

    # Blend Lava004 dark cracked basalt in crater core -> burned_ground_01 charred earth outward
    core_blend = 1.0 - smoothstep(0.22, 0.68, warped_r)
    # Darken center blast scorch cavity
    blast_char = 1.0 - 0.62 * np.exp(-((warped_r / 0.45) ** 2.0))
    albedo_rgb = (lava_col * core_blend[:, :, None] + burn_col * (1.0 - core_blend[:, :, None])) * blast_char[:, :, None]
    # Add rich dark charcoal tint on scorch rim
    albedo_rgb = np.clip(albedo_rgb * 0.72, 0.0, 1.0)

    # 1. Albedo + Organic Alpha (RGBA 2K)
    albedo_rgba = np.concatenate([albedo_rgb, alpha_mask[:, :, None]], axis=-1)
    p_albedo = out_dir / "vfx_decal_crater_albedo_alpha_2k.png"
    Image.fromarray((albedo_rgba * 255.0 + 0.5).astype(np.uint8), mode="RGBA").save(p_albedo, optimize=True)

    # 2. Molten Magma Cracks Emissive (RGB 2K, hottest at core, naturally fading along cracks)
    crack_mask = (1.0 - smoothstep(0.18, 0.72, warped_r)) * safe_circle
    # Boost lava emission contrast so cracks glow sharply while cooled basalt stays pitch black
    emi_lum = 0.299 * lava_emi[:, :, 0] + 0.587 * lava_emi[:, :, 1] + 0.114 * lava_emi[:, :, 2]
    emi_sharp = smoothstep(0.08, 0.65, emi_lum)
    emissive_rgb = np.clip(lava_emi * (0.45 + 1.35 * emi_sharp[:, :, None]) * crack_mask[:, :, None] * alpha_mask[:, :, None], 0.0, 1.0)
    p_emissive = out_dir / "vfx_decal_crater_emissive_2k.png"
    Image.fromarray((emissive_rgb * 255.0 + 0.5).astype(np.uint8), mode="RGB").save(p_emissive, optimize=True)

    # 3. OpenGL Tangent-Space Normal Map (RGB 2K, blended cleanly to flat (0.5, 0.5, 1.0) at borders)
    # Decode [0,1] -> [-1,1], blend lava + burned ground normals + subtle crater bowl slope
    n_lava = lava_nor * 2.0 - 1.0
    n_burn = burn_nor * 2.0 - 1.0
    n_mix = n_lava * core_blend[:, :, None] + n_burn * (1.0 - core_blend[:, :, None])
    # Add subtle radial crater rim depression normal
    bowl_slope = -0.22 * np.exp(-((rad - 0.34) / 0.18) ** 2) * (rad / (rad + 0.05))
    n_mix[:, :, 0] += (nx / (rad + 1e-4)) * bowl_slope
    n_mix[:, :, 1] += (-ny / (rad + 1e-4)) * bowl_slope  # OpenGL +Y up
    # Fade normal perturbation cleanly to flat (0, 0, 1) using alpha_mask
    n_flat = np.zeros_like(n_mix)
    n_flat[:, :, 2] = 1.0
    w_n = alpha_mask[:, :, None]
    n_final = n_mix * w_n + n_flat * (1.0 - w_n)
    n_len = np.sqrt(np.sum(n_final * n_final, axis=-1, keepdims=True)) + 1e-6
    n_final = np.clip((n_final / n_len) * 0.5 + 0.5, 0.0, 1.0)
    p_normal = out_dir / "vfx_decal_crater_normal_2k.png"
    Image.fromarray((n_final * 255.0 + 0.5).astype(np.uint8), mode="RGB").save(p_normal, optimize=True)

    border_alpha_max = float(
        max(alpha_mask[0, :].max(), alpha_mask[-1, :].max(), alpha_mask[:, 0].max(), alpha_mask[:, -1].max())
    )
    print(f"  [OK] Crater Decal 2K set: border_max_alpha={border_alpha_max:.6f} (zero hard square box!)")
    return [
        {"file": p_albedo.name, "resolution": "2048x2048", "mode": "RGBA", "border_max_alpha": round(border_alpha_max, 6)},
        {"file": p_emissive.name, "resolution": "2048x2048", "mode": "RGB"},
        {"file": p_normal.name, "resolution": "2048x2048", "mode": "RGB", "normal_space": "OpenGL"},
    ]


def main():
    t0 = time.time()
    forge_root = Path(__file__).resolve().parent.parent
    print("=== VFX-Forge Phase 1B Multi-Archetype Seed Texture & Decal Generator ===")

    mc_dir = forge_root / "AssetPool" / "04_Textures" / "magic_circle"
    arch_dir = forge_root / "AssetPool" / "04_Textures" / "archetypes"
    decal_dir = forge_root / "AssetPool" / "05_Decals"

    print("[1/3] Generating 3-layer Gothic/Arcane Magic Circle set...")
    mc_meta = generate_magic_circle_set(mc_dir)
    for m in mc_meta:
        print(f"  [OK] {m['file']} ({m['resolution']} {m['mode']})")

    print("[2/3] Generating Lightning Strip 4x1 & Action Slash Dual-Layer Erosion...")
    arch_meta = generate_archetype_textures(arch_dir)
    for m in arch_meta:
        print(f"  [OK] {m['file']} ({m['resolution']} {m['mode']})")

    print("[3/3] Generating 2K Organic Scorched Crater Decal PBR set...")
    decal_meta = generate_crater_decal_set(forge_root, decal_dir)
    for m in decal_meta:
        print(f"  [OK] {m['file']} ({m['resolution']} {m['mode']})")

    summary = {
        "magic_circle": mc_meta,
        "archetypes": arch_meta,
        "decals": decal_meta,
        "elapsed_sec": round(time.time() - t0, 2),
    }
    (decal_dir / "decals_metadata.json").write_text(json.dumps(summary, indent=2, ensure_ascii=False), encoding="utf-8")
    print(f"[DONE] All multi-archetype textures & decals generated in {time.time()-t0:.1f}s!")


if __name__ == "__main__":
    main()
