#!/usr/bin/env python3
"""
VFX-Forge Procedural Seamless VFX Noise & Mask Texture Generator (CC0-1.0)
Generates mathematically seamless tileable 1024x1024 / 512x512 modern VFX textures
in AssetPool/04_Textures/ to provide immediate full-spectrum coverage across all 6 archetypes:
  1. vfx_noise_perlin_fbm_1k.png       - Tileable multi-octave value/Perlin fBm (dissolve, smoke, fire)
  2. vfx_noise_voronoi_caustics_1k.png - Tileable Voronoi cellular ridge (water caustics, cracks, lightning, shields)
  3. vfx_noise_domain_warp_1k.png      - Tileable domain-warped turbulence (slash erosion, swirling aura)
  4. vfx_mask_slash_streak_1k.png      - Sweeping blade streak with fibrous trailing edge (Slash_Trail / Beam)
  5. vfx_mask_hex_shield_1k.png        - Seamless hexagonal energy grid (Zone_Shield_Aura)
  6. vfx_mask_magic_ring_1k.png        - Clean arcane geometric ring & radial glyphs (Zone_Shield_Aura / Status)
  7. vfx_mask_soft_radial_glow_512.png - Smooth HDR-ready radial falloff glow (FlashCore / Projectile)
"""

import json
import math
from pathlib import Path

import numpy as np
from PIL import Image


def tileable_value_noise(size: int, freq: int, rng: np.random.Generator) -> np.ndarray:
    grid = rng.random((freq, freq), dtype=np.float32)
    coords = np.linspace(0.0, freq, size, endpoint=False, dtype=np.float32)
    x0 = np.floor(coords).astype(np.int32) % freq
    x1 = (x0 + 1) % freq
    fx = coords - np.floor(coords)
    # Quintic smoothstep
    u = fx * fx * fx * (fx * (fx * 6.0 - 15.0) + 10.0)
    u2d_x = u[None, :]
    u2d_y = u[:, None]

    c00 = grid[x0[:, None], x0[None, :]]
    c10 = grid[x0[:, None], x1[None, :]]
    c01 = grid[x1[:, None], x0[None, :]]
    c11 = grid[x1[:, None], x1[None, :]]

    nx0 = c00 * (1.0 - u2d_x) + c10 * u2d_x
    nx1 = c01 * (1.0 - u2d_x) + c11 * u2d_x
    return nx0 * (1.0 - u2d_y) + nx1 * u2d_y


def tileable_fbm(size: int, base_freq: int = 4, octaves: int = 6, seed: int = 42) -> np.ndarray:
    rng = np.random.default_rng(seed)
    acc = np.zeros((size, size), dtype=np.float32)
    amp = 0.5
    norm = 0.0
    freq = base_freq
    for _ in range(octaves):
        acc += amp * tileable_value_noise(size, freq, rng)
        norm += amp
        amp *= 0.5
        freq *= 2
    acc /= norm
    acc = (acc - acc.min()) / max(1e-6, (acc.max() - acc.min()))
    return acc


def tileable_voronoi_caustics(size: int = 1024, cells: int = 12, seed: int = 101) -> np.ndarray:
    rng = np.random.default_rng(seed)
    pts_x = (np.arange(cells)[None, :] + rng.uniform(0.12, 0.88, (cells, cells))).astype(np.float32)
    pts_y = (np.arange(cells)[:, None] + rng.uniform(0.12, 0.88, (cells, cells))).astype(np.float32)

    lin = np.linspace(0.0, cells, size, endpoint=False, dtype=np.float32)
    gy, gx = np.meshgrid(lin, lin, indexing="ij")
    ix = np.floor(gx).astype(np.int32)
    iy = np.floor(gy).astype(np.int32)

    d1 = np.full((size, size), 1e9, dtype=np.float32)
    d2 = np.full((size, size), 1e9, dtype=np.float32)

    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            cx = (ix + dx) % cells
            cy = (iy + dy) % cells
            # Shift feature point into unwrapped cell space
            fx = pts_x[cy, cx] + (ix + dx - cx)
            fy = pts_y[cy, cx] + (iy + dy - cy)
            dist = np.sqrt((gx - fx) ** 2 + (gy - fy) ** 2)
            closer = dist < d1
            d2 = np.where(closer, d1, np.minimum(d2, dist))
            d1 = np.where(closer, dist, d1)

    # Edge ridge (F2 - F1) inverted into crisp caustics / crack veins + subtle cellular body
    edge = np.exp(-((d2 - d1) * 7.5))
    body = np.clip(d1, 0.0, 1.0) ** 1.6
    out = np.clip(0.75 * edge + 0.35 * body, 0.0, 1.0)
    out = (out - out.min()) / max(1e-6, (out.max() - out.min()))
    return out


def tileable_domain_warp(size: int = 1024, seed: int = 77) -> np.ndarray:
    base = tileable_fbm(size, base_freq=4, octaves=6, seed=seed)
    wx = tileable_fbm(size, base_freq=4, octaves=5, seed=seed + 11)
    wy = tileable_fbm(size, base_freq=4, octaves=5, seed=seed + 23)
    lin = np.arange(size, dtype=np.float32)
    gy, gx = np.meshgrid(lin, lin, indexing="ij")
    sx = ((gx + (wx - 0.5) * size * 0.24) % size).astype(np.int32)
    sy = ((gy + (wy - 0.5) * size * 0.24) % size).astype(np.int32)
    warped = base[sy, sx]
    # Second mild warp for silky fluid tendrils
    sx2 = ((gx + (warped - 0.5) * size * 0.12) % size).astype(np.int32)
    sy2 = ((gy + (wx - 0.5) * size * 0.12) % size).astype(np.int32)
    out = 0.6 * base[sy2, sx2] + 0.4 * warped
    out = (out - out.min()) / max(1e-6, (out.max() - out.min()))
    return out


def make_slash_streak(size: int = 1024, seed: int = 303) -> np.ndarray:
    u = np.linspace(0.0, 1.0, size, dtype=np.float32)[None, :]
    v = np.linspace(0.0, 1.0, size, dtype=np.float32)[:, None]

    # Fibrous stretched noise along U (sweep direction)
    rng = np.random.default_rng(seed)
    streak = np.zeros((size, size), dtype=np.float32)
    for freq_u, freq_v, amp in [(4, 16, 0.5), (8, 32, 0.3), (16, 64, 0.2)]:
        grid = rng.random((freq_v, freq_u), dtype=np.float32)
        cu = np.linspace(0.0, freq_u, size, endpoint=False, dtype=np.float32)
        cv = np.linspace(0.0, freq_v, size, endpoint=False, dtype=np.float32)
        iu0 = np.floor(cu).astype(np.int32) % freq_u
        iu1 = (iu0 + 1) % freq_u
        iv0 = np.floor(cv).astype(np.int32) % freq_v
        iv1 = (iv0 + 1) % freq_v
        fu = cu - np.floor(cu)
        fv = cv - np.floor(cv)
        fu = fu * fu * (3.0 - 2.0 * fu)
        fv = fv * fv * (3.0 - 2.0 * fv)
        c00 = grid[iv0[:, None], iu0[None, :]]
        c10 = grid[iv0[:, None], iu1[None, :]]
        c01 = grid[iv1[:, None], iu0[None, :]]
        c11 = grid[iv1[:, None], iu1[None, :]]
        nx0 = c00 * (1.0 - fu[None, :]) + c10 * fu[None, :]
        nx1 = c01 * (1.0 - fu[None, :]) + c11 * fu[None, :]
        streak += amp * (nx0 * (1.0 - fv[:, None]) + nx1 * fv[:, None])

    # Sharp bright cutting outer edge near v=0.82, fading smoothly toward inner edge v=0
    blade_core = np.exp(-((v - 0.82) / 0.14) ** 2)
    blade_body = np.clip((v - 0.12) / 0.72, 0.0, 1.0) ** 1.4 * np.clip((1.0 - v) / 0.18, 0.0, 1.0)
    # Leading edge taper at u=1, long tail fade toward u=0
    u_env = (np.clip(u / 0.82, 0.0, 1.0) ** 1.2) * np.clip((1.0 - u) / 0.15, 0.0, 1.0)
    val = (0.75 * blade_core + 0.65 * blade_body * (0.45 + 0.9 * streak)) * u_env
    return np.clip(val / max(1e-6, val.max()), 0.0, 1.0)


def make_hex_shield(size: int = 1024, cols: int = 16) -> np.ndarray:
    # Exact tileable pointy-top hex grid
    # Period in X = cols, Period in Y = rows_pairs * sqrt(3)
    rows_pairs = int(round(cols / math.sqrt(3.0)))
    u = np.linspace(0.0, cols, size, endpoint=False, dtype=np.float32)
    v = np.linspace(0.0, rows_pairs * math.sqrt(3.0), size, endpoint=False, dtype=np.float32)
    y, x = np.meshgrid(v, u, indexing="ij")

    s = np.array([1.0, math.sqrt(3.0)], dtype=np.float32)
    # Two offset rectangular lattices form a hexagonal Voronoi tessellation
    ax = np.mod(x, s[0]) - 0.5 * s[0]
    ay = np.mod(y, s[1]) - 0.5 * s[1]
    bx = np.mod(x + 0.5 * s[0], s[0]) - 0.5 * s[0]
    by = np.mod(y + 0.5 * s[1], s[1]) - 0.5 * s[1]

    da = ax * ax + ay * ay
    db = bx * bx + by * by
    px = np.where(da < db, ax, bx)
    py = np.where(da < db, ay, by)

    # Hex distance to border
    apx = np.abs(px)
    apy = np.abs(py)
    hex_dist = np.maximum(apx, 0.5 * apx + (math.sqrt(3.0) * 0.5) * apy)
    edge = np.exp(-((0.5 - hex_dist) / 0.032) ** 2)
    inner_glow = np.clip((hex_dist - 0.30) / 0.20, 0.0, 1.0) ** 2.0 * 0.28
    return np.clip(edge + inner_glow, 0.0, 1.0)


def make_magic_ring(size: int = 1024) -> np.ndarray:
    lin = np.linspace(-1.0, 1.0, size, dtype=np.float32)
    y, x = np.meshgrid(lin, lin, indexing="ij")
    r = np.sqrt(x * x + y * y)
    ang = np.arctan2(y, x)

    # Concentric crisp rings + outer tick notches + 8-fold geometric star inlay
    ring1 = np.exp(-((r - 0.86) / 0.018) ** 2)
    ring2 = np.exp(-((r - 0.78) / 0.010) ** 2) * 0.85
    ring3 = np.exp(-((r - 0.52) / 0.012) ** 2) * 0.70
    # Radial rune-like ticks between ring1 & ring2
    band = ((r >= 0.79) & (r <= 0.85)).astype(np.float32)
    ticks = band * (np.cos(ang * 24.0) > 0.25).astype(np.float32) * 0.75
    # Inner 8-pointed arcane star contour (two rotated squares)
    sq1 = np.maximum(np.abs(x), np.abs(y))
    c45 = math.cos(math.pi / 4.0)
    rx = x * c45 - y * c45
    ry = x * c45 + y * c45
    sq2 = np.maximum(np.abs(rx), np.abs(ry))
    star1 = np.exp(-((sq1 - 0.55) / 0.012) ** 2) * (r <= 0.80)
    star2 = np.exp(-((sq2 - 0.55) / 0.012) ** 2) * (r <= 0.80)
    soft_halo = np.exp(-((r - 0.82) / 0.08) ** 2) * 0.25

    val = np.clip(ring1 + ring2 + ring3 + ticks + 0.65 * star1 + 0.65 * star2 + soft_halo, 0.0, 1.0)
    # Soft outer clip so border is strictly zero (zero edge clipping)
    val *= np.clip((0.97 - r) / 0.05, 0.0, 1.0)
    return val


def make_soft_radial_glow(size: int = 512) -> np.ndarray:
    lin = np.linspace(-1.0, 1.0, size, dtype=np.float32)
    y, x = np.meshgrid(lin, lin, indexing="ij")
    r = np.sqrt(x * x + y * y)
    core = np.exp(-(r / 0.22) ** 2)
    halo = np.exp(-(r / 0.52) ** 2) * 0.45
    val = (core + halo) * np.clip((0.96 - r) / 0.14, 0.0, 1.0)
    return np.clip(val / max(1e-6, val.max()), 0.0, 1.0)


def save_gray_png(path: Path, arr: np.ndarray, check_tileable: bool = False) -> dict:
    u8 = np.clip(np.round(arr * 255.0), 0, 255).astype(np.uint8)
    Image.fromarray(u8, mode="L").save(path)
    seam_err = None
    if check_tileable:
        err_x = float(np.mean(np.abs(arr[:, 0] - arr[:, -1])))
        err_y = float(np.mean(np.abs(arr[0, :] - arr[-1, :])))
        seam_err = round(max(err_x, err_y), 5)
    return {
        "file": path.name,
        "resolution": f"{u8.shape[1]}x{u8.shape[0]}",
        "mode": "L",
        "tileable_checked": check_tileable,
        "max_seam_delta": seam_err,
        "size_kb": round(path.stat().st_size / 1024.0, 1),
    }


def main():
    out_dir = Path(__file__).resolve().parent.parent / "AssetPool" / "04_Textures"
    out_dir.mkdir(parents=True, exist_ok=True)

    specs = [
        ("vfx_noise_perlin_fbm_1k.png", tileable_fbm(1024, 4, 6, seed=42), True),
        ("vfx_noise_voronoi_caustics_1k.png", tileable_voronoi_caustics(1024, 12, seed=101), True),
        ("vfx_noise_domain_warp_1k.png", tileable_domain_warp(1024, seed=77), True),
        ("vfx_mask_slash_streak_1k.png", make_slash_streak(1024, seed=303), False),
        ("vfx_mask_hex_shield_1k.png", make_hex_shield(1024, cols=16), True),
        ("vfx_mask_magic_ring_1k.png", make_magic_ring(1024), False),
        ("vfx_mask_soft_radial_glow_512.png", make_soft_radial_glow(512), False),
    ]

    summary = []
    for fname, arr, tileable in specs:
        info = save_gray_png(out_dir / fname, arr, check_tileable=tileable)
        summary.append(info)
        print(
            f"[OK] {info['file']:36s} | {info['resolution']:9s} | {info['size_kb']:6.1f} KB "
            f"| seam_delta={info['max_seam_delta']}"
        )

    (out_dir / "textures_metadata.json").write_text(json.dumps({"textures": summary}, indent=2), encoding="utf-8")
    print(f"\n[DONE] Generated {len(summary)} CC0 procedural VFX textures in {out_dir}")


if __name__ == "__main__":
    main()
