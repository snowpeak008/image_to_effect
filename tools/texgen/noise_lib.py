"""Deterministic, mathematically tileable procedural noise and mask library for Unity 6 VFX.

All periodic noise functions evaluate on a toroidal UV domain [0, 1) x [0, 1) with
integer periods (period_x, period_y), guaranteeing C1/C2 continuity across both
horizontal and vertical wrap boundaries when sampled at u = i / W, v = j / H.
"""

from __future__ import annotations

import math
from typing import Tuple

import numpy as np


def make_rng(seed: int) -> np.random.Generator:
    """Create a deterministic NumPy Generator from an integer seed."""
    return np.random.default_rng(np.random.PCG64(int(seed) & 0xFFFFFFFFFFFFFFFF))


def fade(t: np.ndarray) -> np.ndarray:
    """Quintic Perlin fade curve: 6t^5 - 15t^4 + 10t^3."""
    return t * t * t * (t * (t * 6.0 - 15.0) + 10.0)


def lerp(a: np.ndarray, b: np.ndarray, t: np.ndarray) -> np.ndarray:
    return a + t * (b - a)


def smoothstep(edge0: float, edge1: float, x: np.ndarray) -> np.ndarray:
    if edge0 == edge1:
        return (x >= edge1).astype(np.float64)
    t = np.clip((x - edge0) / (edge1 - edge0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def make_periodic_uv(width: int, height: int) -> Tuple[np.ndarray, np.ndarray]:
    """Return periodic 2D grid (u, v) in [0, 1) where step across seam equals 1/N."""
    u = np.arange(width, dtype=np.float64) / float(width)
    v = np.arange(height, dtype=np.float64) / float(height)
    return np.meshgrid(u, v, indexing="xy")


def normalize01(arr: np.ndarray, low_pct: float = 0.0, high_pct: float = 100.0) -> np.ndarray:
    """Normalize array to [0, 1], optionally clipping by percentiles."""
    a = np.asarray(arr, dtype=np.float64)
    if low_pct > 0.0 or high_pct < 100.0:
        lo = float(np.percentile(a, low_pct))
        hi = float(np.percentile(a, high_pct))
    else:
        lo = float(a.min())
        hi = float(a.max())
    if hi - lo < 1e-12:
        return np.zeros_like(a, dtype=np.float64)
    return np.clip((a - lo) / (hi - lo), 0.0, 1.0)


def histogram_equalize_uniform(arr: np.ndarray, blend: float = 1.0) -> np.ndarray:
    """Map values to an evenly distributed [0, 1] histogram for linear dissolve response.

    Args:
        arr: Input 2D float array.
        blend: 1.0 = exact uniform rank distribution; <1.0 blends with normalized original.
    """
    a = np.asarray(arr, dtype=np.float64)
    flat = a.ravel()
    n = flat.size
    order = np.argsort(flat, kind="mergesort")
    ranks = np.empty(n, dtype=np.float64)
    ranks[order] = np.linspace(0.0, 1.0, n, dtype=np.float64)
    eq = ranks.reshape(a.shape)
    if blend >= 1.0:
        return eq
    orig = normalize01(a)
    return np.clip((1.0 - blend) * orig + blend * eq, 0.0, 1.0)


def periodic_perlin_uv(
    u: np.ndarray,
    v: np.ndarray,
    period_x: int,
    period_y: int,
    rng: np.random.Generator,
) -> np.ndarray:
    """Evaluate strictly periodic 2D gradient (Perlin) noise at arbitrary UV coordinates.

    Output range is approximately [-0.75, 0.75] (theoretical [-sqrt(2)/2, sqrt(2)/2]).
    """
    px = max(1, int(period_x))
    py = max(1, int(period_y))

    angles = rng.uniform(0.0, 2.0 * math.pi, size=(py, px))
    gx = np.cos(angles)
    gy = np.sin(angles)

    x = (u % 1.0) * px
    y = (v % 1.0) * py

    x0 = np.floor(x).astype(np.int64) % px
    y0 = np.floor(y).astype(np.int64) % py
    x1 = (x0 + 1) % px
    y1 = (y0 + 1) % py

    xf = x - np.floor(x)
    yf = y - np.floor(y)

    u_fade = fade(xf)
    v_fade = fade(yf)

    n00 = gx[y0, x0] * xf + gy[y0, x0] * yf
    n10 = gx[y0, x1] * (xf - 1.0) + gy[y0, x1] * yf
    n01 = gx[y1, x0] * xf + gy[y1, x0] * (yf - 1.0)
    n11 = gx[y1, x1] * (xf - 1.0) + gy[y1, x1] * (yf - 1.0)

    nx0 = lerp(n00, n10, u_fade)
    nx1 = lerp(n01, n11, u_fade)
    return lerp(nx0, nx1, v_fade)


def periodic_fbm_uv(
    u: np.ndarray,
    v: np.ndarray,
    base_period_x: int,
    base_period_y: int,
    octaves: int = 5,
    lacunarity: int = 2,
    persistence: float = 0.5,
    mode: str = "standard",
    rng: np.random.Generator | None = None,
) -> np.ndarray:
    """Strict periodic fractal Brownian motion over arbitrary UV coordinates.

    Args:
        mode: 'standard', 'ridged' (sharp bright veins), or 'billow' (puffy clouds).
    """
    if rng is None:
        rng = make_rng(0)
    total = np.zeros_like(u, dtype=np.float64)
    amp = 1.0
    norm = 0.0
    px = int(base_period_x)
    py = int(base_period_y)
    lac = max(1, int(lacunarity))

    for _ in range(octaves):
        n = periodic_perlin_uv(u, v, px, py, rng) / 0.70710678
        if mode == "ridged":
            n = 1.0 - np.abs(n)
            n = n * n
        elif mode == "billow":
            n = np.abs(n)
        else:
            n = 0.5 * n + 0.5
        total += amp * n
        norm += amp
        amp *= persistence
        px *= lac
        py *= lac

    return total / max(norm, 1e-12)


def periodic_worley_uv(
    u: np.ndarray,
    v: np.ndarray,
    cells_x: int,
    cells_y: int,
    jitter: float = 0.85,
    rng: np.random.Generator | None = None,
) -> Tuple[np.ndarray, np.ndarray, np.ndarray]:
    """Strict toroidal Worley / Voronoi noise returning (f1, f2, cell_id_value).

    Returns:
        f1: Distance to nearest feature point (in cell units).
        f2: Distance to second nearest feature point (in cell units).
        cell_val: Random per-cell scalar in [0, 1] for the nearest feature point.
    """
    if rng is None:
        rng = make_rng(0)
    cx = max(1, int(cells_x))
    cy = max(1, int(cells_y))

    # Feature point offsets inside each cell [0, 1)
    margin = 0.5 * (1.0 - np.clip(jitter, 0.0, 1.0))
    pts_x = rng.uniform(margin, 1.0 - margin, size=(cy, cx))
    pts_y = rng.uniform(margin, 1.0 - margin, size=(cy, cx))
    cell_vals = rng.uniform(0.0, 1.0, size=(cy, cx))

    x = (u % 1.0) * cx
    y = (v % 1.0) * cy

    ix = np.floor(x).astype(np.int64) % cx
    iy = np.floor(y).astype(np.int64) % cy
    fx = x - np.floor(x)
    fy = y - np.floor(y)

    f1_sq = np.full_like(x, np.inf, dtype=np.float64)
    f2_sq = np.full_like(x, np.inf, dtype=np.float64)
    nearest_val = np.zeros_like(x, dtype=np.float64)

    for dy in (-1, 0, 1):
        ny = (iy + dy) % cy
        for dx in (-1, 0, 1):
            nx = (ix + dx) % cx
            px = dx + pts_x[ny, nx] - fx
            py = dy + pts_y[ny, nx] - fy
            d_sq = px * px + py * py

            closer_than_f1 = d_sq < f1_sq
            closer_than_f2 = (~closer_than_f1) & (d_sq < f2_sq)

            f2_sq = np.where(closer_than_f1, f1_sq, np.where(closer_than_f2, d_sq, f2_sq))
            f1_sq = np.where(closer_than_f1, d_sq, f1_sq)
            nearest_val = np.where(closer_than_f1, cell_vals[ny, nx], nearest_val)

    return np.sqrt(f1_sq), np.sqrt(f2_sq), nearest_val


# ---------------------------------------------------------------------------
# High-level VFX seamless texture generators
# ---------------------------------------------------------------------------

def gen_noise_fbm_cloud(size: int, seed: int) -> np.ndarray:
    """Soft volumetric cloud/smoke flowing FBM noise (strictly seamless)."""
    rng = make_rng(seed)
    u, v = make_periodic_uv(size, size)

    # Gentle domain warp to break up axis-aligned grid artifacts while keeping soft feel
    wx = periodic_fbm_uv(u, v, 3, 3, octaves=3, persistence=0.5, mode="standard", rng=rng) - 0.5
    wy = periodic_fbm_uv(u, v, 3, 3, octaves=3, persistence=0.5, mode="standard", rng=rng) - 0.5

    u1 = (u + 0.065 * wx) % 1.0
    v1 = (v + 0.065 * wy) % 1.0

    base = periodic_fbm_uv(u1, v1, 4, 4, octaves=6, persistence=0.52, mode="standard", rng=rng)
    billow = periodic_fbm_uv(u1, v1, 4, 4, octaves=4, persistence=0.5, mode="billow", rng=rng)
    cloud = 0.80 * base + 0.20 * (1.0 - billow)
    cloud = normalize01(cloud, 0.5, 99.5)
    # Soft S-curve for rich cloud contrast without clipping
    cloud = np.clip(0.35 * cloud + 0.65 * smoothstep(0.05, 0.95, cloud), 0.0, 1.0)
    return cloud


def gen_noise_warped_flame(size: int, seed: int) -> np.ndarray:
    """Domain-warped wispy flame streaks ideal for fire shells & fireball tails."""
    rng = make_rng(seed)
    u, v = make_periodic_uv(size, size)

    # First-stage warp: broad sinuous tongues moving vertically
    wx1 = periodic_fbm_uv(u, v, 4, 2, octaves=4, persistence=0.52, mode="standard", rng=rng) - 0.5
    wy1 = periodic_fbm_uv(u, v, 4, 2, octaves=4, persistence=0.52, mode="standard", rng=rng) - 0.5
    u1 = (u + 0.14 * wx1) % 1.0
    v1 = (v + 0.20 * wy1) % 1.0

    # Second-stage warp: finer curling wisps
    wx2 = periodic_fbm_uv(u1, v1, 8, 4, octaves=4, persistence=0.5, mode="standard", rng=rng) - 0.5
    wy2 = periodic_fbm_uv(u1, v1, 8, 4, octaves=4, persistence=0.5, mode="standard", rng=rng) - 0.5
    u2 = (u1 + 0.075 * wx2) % 1.0
    v2 = (v1 + 0.11 * wy2) % 1.0

    ridged = periodic_fbm_uv(u2, v2, 8, 3, octaves=5, persistence=0.52, mode="ridged", rng=rng)
    soft = periodic_fbm_uv(u2, v2, 6, 2, octaves=4, persistence=0.5, mode="standard", rng=rng)

    flame = 0.68 * ridged + 0.32 * soft
    flame = normalize01(flame, 1.0, 99.3)
    flame = np.power(flame, 1.15)
    return np.clip(flame, 0.0, 1.0)


def gen_noise_voronoi_cells(size: int, seed: int) -> np.ndarray:
    """Worley cellular energy texture for shields, magma, and energy cores."""
    rng = make_rng(seed)
    u, v = make_periodic_uv(size, size)

    # Mild organic warp so cellular boundaries feel energetic rather than rigid
    wx = periodic_fbm_uv(u, v, 4, 4, octaves=3, persistence=0.5, mode="standard", rng=rng) - 0.5
    wy = periodic_fbm_uv(u, v, 4, 4, octaves=3, persistence=0.5, mode="standard", rng=rng) - 0.5
    uw = (u + 0.035 * wx) % 1.0
    vw = (v + 0.035 * wy) % 1.0

    f1_a, f2_a, _ = periodic_worley_uv(uw, vw, 8, 8, jitter=0.88, rng=rng)
    f1_b, _, _ = periodic_worley_uv(uw, vw, 16, 16, jitter=0.85, rng=rng)

    # Bright cellular webs + energetic inner glow
    edge_a = np.exp(-5.5 * (f2_a - f1_a))
    cell_a = normalize01(f1_a)
    cell_b = normalize01(f1_b)

    combined = 0.58 * cell_a + 0.22 * cell_b + 0.35 * edge_a
    combined = normalize01(combined, 0.5, 99.5)
    return np.clip(combined, 0.0, 1.0)


def gen_noise_voronoi_cracks(size: int, seed: int) -> np.ndarray:
    """Sharp F2-F1 ice/lightning crack pattern (strictly seamless)."""
    rng = make_rng(seed)
    u, v = make_periodic_uv(size, size)

    # High-frequency micro-warp creates jagged crystalline fracture lines
    wx = periodic_fbm_uv(u, v, 8, 8, octaves=4, persistence=0.55, mode="standard", rng=rng) - 0.5
    wy = periodic_fbm_uv(u, v, 8, 8, octaves=4, persistence=0.55, mode="standard", rng=rng) - 0.5
    uw = (u + 0.032 * wx) % 1.0
    vw = (v + 0.032 * wy) % 1.0

    f1_major, f2_major, _ = periodic_worley_uv(uw, vw, 7, 7, jitter=0.92, rng=rng)
    f1_minor, f2_minor, _ = periodic_worley_uv(uw, vw, 14, 14, jitter=0.90, rng=rng)

    d_major = f2_major - f1_major
    d_minor = f2_minor - f1_minor

    # Crisp primary cracks + delicate secondary fractures
    cracks_major = 1.0 - smoothstep(0.0, 0.11, d_major)
    cracks_major = np.power(cracks_major, 1.4)

    cracks_minor = (1.0 - smoothstep(0.0, 0.085, d_minor)) * 0.55
    # Subtle crystalline facet sheen inside shards
    shard_sheen = (1.0 - normalize01(f1_major)) * 0.12

    cracks = np.maximum(cracks_major, cracks_minor) + shard_sheen
    return normalize01(cracks, 0.0, 99.8)


def gen_noise_streak_vertical(size: int, seed: int) -> np.ndarray:
    """Anisotropic vertically stretched high-speed ribbon/beam streak noise."""
    rng = make_rng(seed)
    u, v = make_periodic_uv(size, size)

    # Subtle lateral sway along V so streaks feel alive and fluid
    wx = periodic_fbm_uv(u, v, 5, 2, octaves=3, persistence=0.48, mode="standard", rng=rng) - 0.5
    wy = periodic_fbm_uv(u, v, 6, 2, octaves=3, persistence=0.48, mode="standard", rng=rng) - 0.5
    u1 = (u + 0.028 * wx) % 1.0
    v1 = (v + 0.09 * wy) % 1.0

    # High X frequency, low Y frequency for crisp, readable vertical speed lines
    broad = periodic_fbm_uv(u1, v1, 10, 2, octaves=4, persistence=0.50, mode="ridged", rng=rng)
    fine = periodic_fbm_uv(u1, v1, 20, 2, octaves=3, persistence=0.46, mode="ridged", rng=rng)
    soft_band = periodic_fbm_uv(u1, v1, 6, 1, octaves=3, persistence=0.48, mode="standard", rng=rng)

    streak = (0.62 * broad + 0.38 * fine) * (0.45 + 0.55 * soft_band)
    streak = normalize01(streak, 1.5, 99.5)
    streak = np.power(streak, 1.2)
    return np.clip(streak, 0.0, 1.0)


def gen_curl_turbulence_and_distortion(size: int, seed: int) -> Tuple[np.ndarray, np.ndarray]:
    """Generate both grayscale curl turbulence and tangent-space RG distortion normal map.

    Returns:
        curl_gray: 2D float array in [0, 1] (swirling turbulence texture).
        distort_rgb: (H, W, 3) float array in [0, 1] tangent-space normal / RG distortion map
                     with zero-mean RG centered cleanly at (0.5, 0.5).
    """
    rng = make_rng(seed)
    u, v = make_periodic_uv(size, size)

    # Smooth periodic scalar streamfunction psi(u, v).
    # Spatial differentiation amplifies frequency by k, so persistence=0.38 yields a lush,
    # flicker-free vortex spectrum ideal for Unity heat-haze distortion.
    psi = periodic_fbm_uv(u, v, 4, 4, octaves=4, persistence=0.38, mode="standard", rng=rng)

    # Periodic central differences -> strictly divergence-free & seamless curl velocity field
    # vx = d(psi)/dy, vy = -d(psi)/dx
    dpsi_dy = 0.5 * (np.roll(psi, -1, axis=0) - np.roll(psi, 1, axis=0))
    dpsi_dx = 0.5 * (np.roll(psi, -1, axis=1) - np.roll(psi, 1, axis=1))

    vx = dpsi_dy
    vy = -dpsi_dx

    # Remove any numerical DC offset so heat-haze distortion never drifts the image
    vx -= vx.mean()
    vy -= vy.mean()

    # Scale to strong yet smooth tangent vector components in [-1, 1]
    scale = float(np.percentile(np.hypot(vx, vy), 99.5))
    if scale < 1e-12:
        scale = 1.0
    nx = np.clip(vx / (scale * 1.18), -0.92, 0.92)
    ny = np.clip(vy / (scale * 1.18), -0.92, 0.92)

    # Ensure unit-length tangent-space normal vector (nx, ny, nz)
    mag_sq = nx * nx + ny * ny
    clamp_mask = mag_sq > 0.92
    if np.any(clamp_mask):
        factor = np.sqrt(0.92 / np.maximum(mag_sq, 1e-12))
        nx = np.where(clamp_mask, nx * factor, nx)
        ny = np.where(clamp_mask, ny * factor, ny)
        mag_sq = nx * nx + ny * ny
    nz = np.sqrt(np.maximum(1.0 - mag_sq, 0.0))

    distort_rgb = np.stack(
        [
            0.5 + 0.5 * nx,
            0.5 + 0.5 * ny,
            0.5 + 0.5 * nz,
        ],
        axis=-1,
    )

    # Multi-step smooth curl advection for unmistakable fluid vortex ribbons
    u_adv = (u + 0.065 * nx) % 1.0
    v_adv = (v + 0.065 * ny) % 1.0
    swirl_a = periodic_fbm_uv(u_adv, v_adv, 5, 5, octaves=4, persistence=0.46, mode="standard", rng=rng)
    swirl_b = periodic_fbm_uv((u_adv + 0.045 * nx) % 1.0, (v_adv + 0.045 * ny) % 1.0, 6, 6, octaves=4, persistence=0.46, mode="ridged", rng=rng)
    curl_mag = normalize01(np.hypot(nx, ny), 0.5, 99.5)
    curl_gray = normalize01(0.50 * swirl_a + 0.30 * swirl_b + 0.20 * curl_mag, 0.5, 99.5)

    return curl_gray, np.clip(distort_rgb, 0.0, 1.0)


# ---------------------------------------------------------------------------
# Dissolve & Particle Mask Generators
# ---------------------------------------------------------------------------

def gen_dissolve_organic_fire(size: int, seed: int) -> np.ndarray:
    """Organic fire erosion dissolve mask with balanced uniform histogram."""
    rng = make_rng(seed)
    u, v = make_periodic_uv(size, size)

    wx = periodic_fbm_uv(u, v, 4, 4, octaves=3, persistence=0.5, mode="standard", rng=rng) - 0.5
    wy = periodic_fbm_uv(u, v, 4, 4, octaves=3, persistence=0.5, mode="standard", rng=rng) - 0.5
    u1 = (u + 0.11 * wx) % 1.0
    v1 = (v + 0.11 * wy) % 1.0

    base = periodic_fbm_uv(u1, v1, 5, 5, octaves=6, persistence=0.54, mode="standard", rng=rng)
    detail = periodic_fbm_uv(u1, v1, 10, 10, octaves=4, persistence=0.5, mode="ridged", rng=rng)

    raw = 0.78 * base + 0.22 * detail
    # Exact rank equalization guarantees linear coverage across thresholds 0.2/0.4/0.6/0.8
    return histogram_equalize_uniform(raw, blend=1.0)


def gen_dissolve_crystalline_ice(size: int, seed: int) -> np.ndarray:
    """Faceted sharp-angled crystalline ice dissolve mask with balanced histogram."""
    rng = make_rng(seed)
    u, v = make_periodic_uv(size, size)

    # Multi-scale crisp Voronoi crystals (minimal warp to preserve polyhedral facets)
    f1_a, f2_a, cid_a = periodic_worley_uv(u, v, 9, 9, jitter=0.92, rng=rng)
    f1_b, f2_b, cid_b = periodic_worley_uv(u, v, 18, 18, jitter=0.90, rng=rng)

    # Combine per-shard height, angled bevel (f2-f1), and secondary crystal facets
    bevel_a = np.clip(f2_a - f1_a, 0.0, 1.0)
    bevel_b = np.clip(f2_b - f1_b, 0.0, 1.0)

    # Sharp directional crystal plane modulation per cell
    raw = (
        0.52 * cid_a
        + 0.24 * bevel_a
        + 0.16 * cid_b
        + 0.08 * bevel_b
        - 0.06 * normalize01(f1_a)
    )
    return histogram_equalize_uniform(raw, blend=1.0)


def _centered_radius(size: int, border_px: float = 4.0) -> np.ndarray:
    """Normalized radius r where r=0 at center and r>=1 within border_px of any edge."""
    coords = np.arange(size, dtype=np.float64)
    center = 0.5 * (size - 1)
    max_r = max(1.0, center - border_px)
    x, y = np.meshgrid(coords - center, coords - center, indexing="xy")
    return np.hypot(x, y) / max_r


def _zero_edge_window(r: np.ndarray, start: float = 0.72, end: float = 1.0) -> np.ndarray:
    """Smooth window strictly 1.0 for r<=start and strictly 0.0 for r>=end."""
    return 1.0 - smoothstep(start, end, r)


def gen_mask_radial_soft_glow(size: int) -> np.ndarray:
    """Soft radial glow particle mask (strictly 0 at outer border -> no quad edges)."""
    r = _centered_radius(size, border_px=4.0)
    # Smooth Gaussian-like falloff multiplied by compact window so edges are identically 0
    glow = np.exp(-4.2 * r * r) * _zero_edge_window(r, 0.55, 0.99)
    glow = np.where(r >= 0.99, 0.0, glow)
    return np.clip(glow, 0.0, 1.0)


def gen_mask_radial_sharp_core(size: int) -> np.ndarray:
    """High-energy bright core + soft outer halo (strictly 0 at outer border)."""
    r = _centered_radius(size, border_px=4.0)
    core = np.exp(-36.0 * r * r)
    inner_glow = 0.55 * np.exp(-9.5 * r * r)
    outer_halo = 0.25 * np.exp(-3.4 * r * r)
    val = (core + inner_glow + outer_halo) * _zero_edge_window(r, 0.60, 0.99)
    val = np.clip(val / max(float(val.max()), 1e-12), 0.0, 1.0)
    # Slight non-linear lift on core while preserving soft tail
    val = np.where(r >= 0.99, 0.0, val)
    return val


def gen_mask_shockwave_ring(size: int) -> np.ndarray:
    """Smooth dual-feathered shockwave ring (strictly 0 at outer border)."""
    r = _centered_radius(size, border_px=5.0)
    ring_center = 0.68
    # Asymmetric feathering: slightly wider soft inner trail, crisp outer front
    inner_sigma = 0.145
    outer_sigma = 0.085
    sigma = np.where(r < ring_center, inner_sigma, outer_sigma)
    ring = np.exp(-0.5 * ((r - ring_center) / sigma) ** 2)
    # Apply strict outer & center cutoffs
    ring *= _zero_edge_window(r, 0.84, 0.99)
    ring *= smoothstep(0.18, 0.42, r)
    ring = np.where(r >= 0.99, 0.0, ring)
    return np.clip(ring / max(float(ring.max()), 1e-12), 0.0, 1.0)


def gen_mask_trail_taper(size: int) -> np.ndarray:
    """Trail mask tapering smoothly along both cross-section (Y) and tail-to-head (X).

    Orientation:
      - X (U): 0 = fading tail end, ~0.82 = brightest head peak, 1 = soft leading tip (0)
      - Y (V): 0 and 1 = strictly 0 edges, 0.5 = bright ribbon centerline
    """
    coords = np.arange(size, dtype=np.float64)
    # Leave small zero border so clamping or bilinear filtering never leaks a quad edge
    u = (coords - 2.0) / max(1.0, float(size - 5))
    v = (coords - 2.0) / max(1.0, float(size - 5))
    ug, vg = np.meshgrid(u, v, indexing="xy")

    in_bounds = (ug >= 0.0) & (ug <= 1.0) & (vg >= 0.0) & (vg <= 1.0)
    uc = np.clip(ug, 0.0, 1.0)
    vc = np.clip(vg, 0.0, 1.0)

    # Cross-section profile: narrows slightly toward the tail for sleek tapered comet shape
    dist_y = np.abs(vc - 0.5) * 2.0  # 0 at center, 1 at top/bottom edges
    half_width = 0.35 + 0.65 * np.power(smoothstep(0.0, 0.85, uc), 0.7)
    cross = 1.0 - smoothstep(0.0, 1.0, dist_y / np.maximum(half_width, 1e-6))
    cross = np.power(cross, 1.25)

    # Longitudinal profile: long smooth tail ramp (0 -> 0.82), soft rounded head tip (0.82 -> 1.0)
    tail_ramp = np.power(smoothstep(0.0, 0.82, uc), 1.35)
    head_tip = 1.0 - smoothstep(0.80, 1.0, uc)
    lengthwise = tail_ramp * head_tip

    val = np.where(in_bounds, cross * lengthwise, 0.0)
    return np.clip(val / max(float(val.max()), 1e-12), 0.0, 1.0)


# ---------------------------------------------------------------------------
# 256x4 Multi-Element Color LUT Generator
# ---------------------------------------------------------------------------

ELEMENT_LUT_STOPS: dict[str, list[tuple[float, tuple[int, int, int]]]] = {
    "lut_fire": [
        (0.00, (6, 1, 1)),
        (0.18, (96, 8, 4)),
        (0.42, (206, 44, 6)),
        (0.66, (250, 128, 16)),
        (0.86, (255, 214, 72)),
        (1.00, (255, 253, 236)),
    ],
    "lut_ice": [
        (0.00, (3, 10, 32)),
        (0.22, (12, 46, 122)),
        (0.48, (26, 126, 214)),
        (0.76, (94, 218, 250)),
        (0.92, (200, 244, 255)),
        (1.00, (244, 253, 255)),
    ],
    "lut_lightning": [
        (0.00, (10, 4, 34)),
        (0.20, (32, 28, 126)),
        (0.46, (62, 108, 242)),
        (0.74, (146, 182, 255)),
        (0.90, (218, 232, 255)),
        (1.00, (252, 254, 255)),
    ],
    "lut_poison": [
        (0.00, (3, 18, 7)),
        (0.22, (12, 72, 24)),
        (0.48, (32, 158, 44)),
        (0.74, (152, 236, 36)),
        (0.90, (212, 255, 132)),
        (1.00, (242, 255, 214)),
    ],
    "lut_holy": [
        (0.00, (30, 12, 2)),
        (0.22, (120, 62, 10)),
        (0.48, (212, 138, 26)),
        (0.74, (255, 206, 82)),
        (0.90, (255, 240, 182)),
        (1.00, (255, 254, 244)),
    ],
    "lut_shadow": [
        (0.00, (0, 0, 0)),
        (0.24, (28, 5, 52)),
        (0.50, (78, 12, 108)),
        (0.74, (158, 28, 136)),
        (0.90, (206, 104, 214)),
        (1.00, (238, 194, 255)),
    ],
}


def generate_lut_strip(
    stops: list[tuple[float, tuple[int, int, int]]],
    width: int = 256,
    height: int = 4,
) -> np.ndarray:
    """Generate a smooth (height, width, 3) uint8 RGB LUT strip from normalized color stops."""
    positions = np.array([s[0] for s in stops], dtype=np.float64)
    colors = np.array([s[1] for s in stops], dtype=np.float64)  # (K, 3)

    t = np.linspace(0.0, 1.0, width, dtype=np.float64)
    row = np.zeros((width, 3), dtype=np.float64)

    # Smoothstepped piecewise interpolation between adjacent stops for lush gradients
    for i in range(len(stops) - 1):
        p0, p1 = positions[i], positions[i + 1]
        c0, c1 = colors[i], colors[i + 1]
        mask = (t >= p0) & (t <= p1 if i == len(stops) - 2 else t < p1)
        if not np.any(mask):
            continue
        local = (t[mask] - p0) / max(p1 - p0, 1e-12)
        # Blend linear + smoothstep (0.65 linear + 0.35 smooth) to avoid flat plateaus
        w = 0.65 * local + 0.35 * (local * local * (3.0 - 2.0 * local))
        row[mask] = c0[None, :] + w[:, None] * (c1 - c0)[None, :]

    row_u8 = np.clip(np.rint(row), 0, 255).astype(np.uint8)
    return np.repeat(row_u8[None, :, :], height, axis=0)
