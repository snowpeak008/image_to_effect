"""High-quality dark-background VFX palette synthesis, quantization, and GIF encoding.

Solves the classic dark-background VFX GIF artifacts:
- Green/purple gray blotches in dark bloom halos (via Oklab perceptual quantization
  and stratified dark-halo / mid-body / HDR-highlight sampling).
- Background speckle & temporal shimmer (via soft-knee dark-floor stabilization,
  adaptive dark-masked Bayer dithering, and non-drifting temporal delta deadband).
- File size bloat (via Global Color Table + exact inter-frame transparent delta encoding
  and staged --max-mb optimization).
"""

from __future__ import annotations

import io
from dataclasses import dataclass
from pathlib import Path
from typing import Sequence

import numpy as np
from PIL import Image


# 4x4 Bayer ordered dithering matrix normalized to [-0.5, 0.5]
_BAYER_4X4 = (
    np.array(
        [
            [0, 8, 2, 10],
            [12, 4, 14, 6],
            [3, 11, 1, 9],
            [15, 7, 13, 5],
        ],
        dtype=np.float32,
    )
    / 16.0
    - 0.5
)


@dataclass
class PaletteConfig:
    """Configuration for VFX palette generation and GIF encoding."""

    palette_mode: str = "global"  # "global" | "per-frame" | "hybrid"
    dither: str = "bayer"  # "none" | "bayer" | "floyd-soft" | "floyd"
    colors: int = 256  # 32..256 (1 slot reserved for delta transparency when enabled)
    dark_floor: float = 3.5  # Soft snap threshold around background color (0..24)
    dither_strength: float = 0.65  # Adaptive Bayer dither multiplier (0.0..1.5)
    delta_deadband: float = 2.5  # Non-drifting temporal stability threshold in sRGB units
    use_delta: bool = True  # Inter-frame transparent delta compression
    kmeans_iters: int = 10  # Oklab K-Means refinement iterations
    chroma_dark_weight: float = 1.35  # Extra chroma weight to prevent green/purple casts
    seed: int = 42


@dataclass
class QuantizationMetrics:
    """Objective quality metrics comparing encoded GIF frames against RGB originals."""

    file_size_bytes: int
    n_frames: int
    psnr_db: float
    rmse_overall: float
    rmse_dark_halo: float
    chroma_err_dark_halo: float
    bg_dirty_ratio: float
    bg_temporal_flicker: float
    rmse_highlights: float


def _srgb_to_linear(c: np.ndarray) -> np.ndarray:
    """Convert sRGB [0, 1] float32 array to linear RGB."""
    return np.where(c <= 0.04045, c / 12.92, np.power(np.maximum(c + 0.055, 0.0) / 1.055, 2.4))


def _linear_to_srgb(c: np.ndarray) -> np.ndarray:
    """Convert linear RGB float32 array to sRGB [0, 1]."""
    c = np.clip(c, 0.0, 1.0)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(c, 1.0 / 2.4) - 0.055)


def rgb_u8_to_oklab(rgb_u8: np.ndarray, chroma_weight: float = 1.0) -> np.ndarray:
    """Convert uint8 RGB (..., 3) to perceptual Oklab (..., 3) float32."""
    srgb = rgb_u8.astype(np.float32) * (1.0 / 255.0)
    lin = _srgb_to_linear(srgb)
    r, g, b = lin[..., 0], lin[..., 1], lin[..., 2]

    l = 0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b
    m = 0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b
    s = 0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b

    l_ = np.cbrt(np.maximum(l, 0.0))
    m_ = np.cbrt(np.maximum(m, 0.0))
    s_ = np.cbrt(np.maximum(s, 0.0))

    L = 0.2104542553 * l_ + 0.7936177850 * m_ - 0.0040720468 * s_
    a = 1.9779984951 * l_ - 2.4285922050 * m_ + 0.4505937099 * s_
    b_ = 0.0259040371 * l_ + 0.7827717662 * m_ - 0.8086757660 * s_

    if chroma_weight != 1.0:
        a = a * chroma_weight
        b_ = b_ * chroma_weight

    return np.stack([L, a, b_], axis=-1).astype(np.float32)


def oklab_to_rgb_u8(lab: np.ndarray, chroma_weight: float = 1.0) -> np.ndarray:
    """Convert perceptual Oklab (..., 3) float32 back to uint8 RGB (..., 3)."""
    L = lab[..., 0]
    inv_w = 1.0 / chroma_weight if chroma_weight != 0.0 else 1.0
    a = lab[..., 1] * inv_w
    b = lab[..., 2] * inv_w

    l_ = L + 0.3963377774 * a + 0.2158037573 * b
    m_ = L - 0.1055613458 * a - 0.0638541728 * b
    s_ = L - 0.0894841775 * a - 1.2914855480 * b

    l = l_ * l_ * l_
    m = m_ * m_ * m_
    s = s_ * s_ * s_

    r = +4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s
    g = -1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s
    b_out = -0.0041960863 * l - 0.7034186147 * m + 1.7076147010 * s

    srgb = _linear_to_srgb(np.stack([r, g, b_out], axis=-1))
    return np.clip(np.rint(srgb * 255.0), 0, 255).astype(np.uint8)


def compute_frame_durations_ms(n_frames: int, fps: float) -> list[int]:
    """Compute GIF89a-accurate per-frame durations in multiples of 10 ms.

    Uses Bresenham error accumulation so non-divisor FPS (e.g. 24 fps) hits exact
    average timing while divisor FPS (e.g. 20 fps -> 50 ms) is completely uniform.
    """
    if n_frames <= 0:
        return []
    fps = max(1.0, min(50.0, float(fps)))
    exact_cs = 100.0 / fps  # GIF delay unit is 10ms (1 centisecond)
    durations_ms: list[int] = []
    acc = 0.0
    for _ in range(n_frames):
        acc += exact_cs
        cs = max(2, int(round(acc)))  # 20ms minimum for broad viewer compatibility
        acc -= cs
        durations_ms.append(cs * 10)
    return durations_ms


def estimate_background_color(frames_rgb: Sequence[np.ndarray]) -> np.ndarray:
    """Estimate dominant dark background RGB from border & darkest pixels."""
    samples = []
    step = max(1, len(frames_rgb) // 8)
    for arr in frames_rgb[::step]:
        border = np.concatenate(
            [arr[0, :, :], arr[-1, :, :], arr[:, 0, :], arr[:, -1, :]], axis=0
        )
        luma = 0.299 * border[:, 0] + 0.587 * border[:, 1] + 0.114 * border[:, 2]
        dark_mask = luma <= np.percentile(luma, 35) + 2.0
        if np.any(dark_mask):
            samples.append(border[dark_mask])
    if not samples:
        return np.array([0, 0, 0], dtype=np.uint8)
    pooled = np.concatenate(samples, axis=0)
    bg = np.median(pooled, axis=0)
    return np.clip(np.rint(bg), 0, 255).astype(np.uint8)


def stabilize_dark_background(
    frame_rgb: np.ndarray, bg_rgb: np.ndarray, dark_floor: float
) -> np.ndarray:
    """Apply a tight soft-knee dark cleanup to remove near-black render/ACES noise.

    Pixels within `dark_floor` of `bg_rgb` smoothly settle to exact `bg_rgb`,
    eliminating dark speckle without eroding real dark glow halos.
    """
    if dark_floor <= 0.0:
        return frame_rgb
    diff = frame_rgb.astype(np.float32) - bg_rgb.astype(np.float32)
    dist = np.sqrt(np.sum(diff * diff, axis=-1))
    knee_low = dark_floor * 0.65
    knee_high = dark_floor * 1.40
    t = np.clip((dist - knee_low) / max(knee_high - knee_low, 1e-4), 0.0, 1.0)
    weight = t * t * (3.0 - 2.0 * t)
    cleaned = bg_rgb.astype(np.float32) + diff * weight[..., None]
    return np.clip(np.rint(cleaned), 0, 255).astype(np.uint8)


def _kmeans_pp_init(points: np.ndarray, k: int, rng: np.random.Generator) -> np.ndarray:
    """Fast K-Means++ initialization on float32 3D Oklab points."""
    n = points.shape[0]
    if n <= k:
        if n == 0:
            return np.zeros((k, 3), dtype=np.float32)
        return np.resize(points, (k, 3)).astype(np.float32)

    centers = np.empty((k, 3), dtype=np.float32)
    centers[0] = points[int(rng.integers(0, n))]
    min_dist_sq = np.sum((points - centers[0]) ** 2, axis=1)

    for i in range(1, k):
        total = float(np.sum(min_dist_sq))
        if total <= 1e-12:
            centers[i] = points[int(rng.integers(0, n))]
            continue
        probs = min_dist_sq / total
        idx = int(rng.choice(n, p=probs))
        centers[i] = points[idx]
        d_sq = np.sum((points - centers[i]) ** 2, axis=1)
        np.minimum(min_dist_sq, d_sq, out=min_dist_sq)
    return centers


def _weighted_oklab_kmeans(
    samples_lab: np.ndarray,
    weights: np.ndarray,
    init_centers: np.ndarray,
    fixed_count: int,
    iters: int,
) -> np.ndarray:
    """Refine palette centers in Oklab space while keeping first `fixed_count` anchors locked."""
    centers = init_centers.astype(np.float32).copy()
    k = centers.shape[0]
    n = samples_lab.shape[0]
    if n == 0 or iters <= 0:
        return centers

    x_norm = np.sum(samples_lab * samples_lab, axis=1, keepdims=True)
    chunk_size = 16384

    for _ in range(iters):
        c_norm = np.sum(centers * centers, axis=1)[None, :]
        sum_w = np.zeros(k, dtype=np.float64)
        sum_pts = np.zeros((k, 3), dtype=np.float64)

        for start in range(0, n, chunk_size):
            end = min(start + chunk_size, n)
            xb = samples_lab[start:end]
            wb = weights[start:end]
            dists = x_norm[start:end] + c_norm - 2.0 * (xb @ centers.T)
            labels = np.argmin(dists, axis=1)

            np.add.at(sum_w, labels, wb)
            for ch in range(3):
                np.add.at(sum_pts[:, ch], labels, xb[:, ch] * wb)

        for ci in range(fixed_count, k):
            if sum_w[ci] > 1e-9:
                centers[ci] = (sum_pts[ci] / sum_w[ci]).astype(np.float32)

    return centers


def _collect_stratified_samples(
    frames_rgb: Sequence[np.ndarray],
    bg_rgb: np.ndarray,
    max_samples: int,
    rng: np.random.Generator,
) -> tuple[np.ndarray, np.ndarray]:
    """Sample pixels across dark-halo, mid-body, and HDR-highlight strata across all frames.

    Balances palette representation so dark-background pixels cannot starve subtle bloom
    halos or HDR highlights, while preserving natural density inside each stratum.
    """
    n_frames = len(frames_rgb)
    per_frame_budget = max(1200, max_samples // max(1, n_frames))

    dark_halo_pts = []
    mid_body_pts = []
    highlight_pts = []
    uniform_fg_pts = []

    bg_f = bg_rgb.astype(np.float32)
    bg_luma = float(0.299 * bg_f[0] + 0.587 * bg_f[1] + 0.114 * bg_f[2])

    for arr in frames_rgb:
        flat = arr.reshape(-1, 3)
        n_pix = flat.shape[0]
        stride = max(1, n_pix // (per_frame_budget * 8))
        sub = flat[::stride]
        sub_f = sub.astype(np.float32)
        luma = 0.299 * sub_f[:, 0] + 0.587 * sub_f[:, 1] + 0.114 * sub_f[:, 2]
        chroma = np.max(sub_f, axis=1) - np.min(sub_f, axis=1)
        dist_bg = np.sqrt(np.sum((sub_f - bg_f) ** 2, axis=1))

        m_fg = dist_bg >= 2.0
        m_dark = m_fg & (luma <= max(68.0, bg_luma + 58.0))
        m_mid = m_fg & (~m_dark) & ((luma < 185.0) | (chroma >= 40.0))
        m_high = m_fg & (luma >= 185.0)

        for mask, bucket, frac in (
            (m_fg, uniform_fg_pts, 0.30),
            (m_dark, dark_halo_pts, 0.28),
            (m_mid, mid_body_pts, 0.24),
            (m_high, highlight_pts, 0.18),
        ):
            idx = np.flatnonzero(mask)
            if idx.size == 0:
                continue
            take = max(1, int(per_frame_budget * frac))
            if idx.size > take:
                pick = rng.choice(idx, size=take, replace=False)
                bucket.append(sub[pick])
            else:
                bucket.append(sub[idx])

    parts = []
    weights = []
    for bucket, w in (
        (uniform_fg_pts, 1.0),
        (dark_halo_pts, 1.35),
        (mid_body_pts, 1.15),
        (highlight_pts, 1.10),
    ):
        if bucket:
            pts = np.concatenate(bucket, axis=0)
            parts.append(pts)
            weights.append(np.full(pts.shape[0], w, dtype=np.float32))

    if not parts:
        flat = frames_rgb[0].reshape(-1, 3)
        pick = rng.choice(flat.shape[0], size=min(4096, flat.shape[0]), replace=False)
        return flat[pick], np.ones(pick.size, dtype=np.float32)

    all_pts = np.concatenate(parts, axis=0)
    all_w = np.concatenate(weights, axis=0)

    if all_pts.shape[0] > max_samples:
        pick = rng.choice(all_pts.shape[0], size=max_samples, replace=False)
        all_pts = all_pts[pick]
        all_w = all_w[pick]

    return all_pts, all_w


def _estimate_palette_median_step(palette_rgb: np.ndarray) -> float:
    """Estimate typical nearest-neighbor sRGB step between palette colors."""
    if palette_rgb.shape[0] < 4:
        return 8.0
    p = palette_rgb.astype(np.float32)
    diff = p[:, None, :] - p[None, :, :]
    d = np.sqrt(np.sum(diff * diff, axis=-1))
    np.fill_diagonal(d, 1e6)
    nn = np.min(d, axis=1)
    return float(np.median(nn))


def build_global_vfx_palette(
    frames_rgb: Sequence[np.ndarray],
    config: PaletteConfig,
    bg_rgb: np.ndarray | None = None,
) -> tuple[np.ndarray, np.ndarray]:
    """Synthesize a high-precision Global Optimal Palette for dark-bg VFX sequences.

    Returns:
        palette_rgb: (N_active, 3) uint8 palette (index 0 is always exact bg_rgb).
        bg_rgb: (3,) uint8 detected/used background color.
    """
    if bg_rgb is None:
        bg_rgb = estimate_background_color(frames_rgb)

    max_active = min(255 if config.use_delta else 256, max(16, int(config.colors)))
    rng = np.random.default_rng(config.seed)

    # Anchor only exact background color (slot 0) so 254 slots adapt fully to VFX + UI!
    anchors_rgb = np.array([bg_rgb], dtype=np.uint8)
    fixed_count = 1
    learned_k = max(1, max_active - fixed_count)

    samples_rgb, sample_weights = _collect_stratified_samples(
        frames_rgb, bg_rgb=bg_rgb, max_samples=48000, rng=rng
    )

    cw = config.chroma_dark_weight
    samples_lab = rgb_u8_to_oklab(samples_rgb, chroma_weight=cw)
    anchors_lab = rgb_u8_to_oklab(anchors_rgb, chroma_weight=cw)

    # Seed learned centers via Pillow MEDIANCUT on the stratified sample mosaic
    n_s = samples_rgb.shape[0]
    side = int(np.ceil(np.sqrt(n_s)))
    padded = np.zeros((side * side, 3), dtype=np.uint8)
    padded[:n_s] = samples_rgb
    mosaic = Image.fromarray(padded.reshape(side, side, 3), mode="RGB")
    q_img = mosaic.quantize(
        colors=learned_k, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE
    )
    raw_pal = np.array(q_img.getpalette()[: learned_k * 3], dtype=np.uint8).reshape(-1, 3)
    _, uidx = np.unique(raw_pal, axis=0, return_index=True)
    seed_rgb = raw_pal[np.sort(uidx)]
    seed_lab = rgb_u8_to_oklab(seed_rgb, chroma_weight=cw)

    if seed_lab.shape[0] < learned_k:
        extra = _kmeans_pp_init(samples_lab, learned_k - seed_lab.shape[0], rng)
        seed_lab = np.vstack([seed_lab, extra])
    else:
        seed_lab = seed_lab[:learned_k]

    init_centers = np.vstack([anchors_lab, seed_lab])
    refined_lab = _weighted_oklab_kmeans(
        samples_lab,
        sample_weights,
        init_centers=init_centers,
        fixed_count=fixed_count,
        iters=config.kmeans_iters,
    )

    palette_rgb = oklab_to_rgb_u8(refined_lab, chroma_weight=cw)
    palette_rgb[0] = bg_rgb
    return palette_rgb, bg_rgb


def _nearest_oklab_indices(
    frame_lab: np.ndarray,
    palette_lab: np.ndarray,
    exact_bg_mask: np.ndarray | None = None,
) -> np.ndarray:
    """Map (H, W, 3) Oklab pixels to nearest palette index using chunked BLAS matmul."""
    h, w, _ = frame_lab.shape
    flat = frame_lab.reshape(-1, 3)
    out = np.zeros(flat.shape[0], dtype=np.uint8)

    pal_norm = np.sum(palette_lab * palette_lab, axis=1)[None, :]
    pal_t = palette_lab.T

    if exact_bg_mask is not None:
        fg_idx = np.flatnonzero(~exact_bg_mask.reshape(-1))
    else:
        fg_idx = np.arange(flat.shape[0])

    chunk = 32768
    for start in range(0, fg_idx.size, chunk):
        sel = fg_idx[start : start + chunk]
        xb = flat[sel]
        scores = pal_norm - 2.0 * (xb @ pal_t)
        out[sel] = np.argmin(scores, axis=1).astype(np.uint8)

    return out.reshape(h, w)


def _quantize_single_frame_bayer(
    frame_rgb: np.ndarray,
    palette_rgb: np.ndarray,
    palette_lab: np.ndarray,
    bg_rgb: np.ndarray,
    config: PaletteConfig,
    pal_step: float,
) -> np.ndarray:
    """Quantize a frame in Oklab with adaptive, dark-masked, temporally stable Bayer dithering."""
    h, w, _ = frame_rgb.shape
    bg_f = bg_rgb.astype(np.float32)
    frame_f = frame_rgb.astype(np.float32)

    diff = frame_f - bg_f
    dist_bg = np.sqrt(np.sum(diff * diff, axis=-1))
    exact_bg_mask = dist_bg <= 0.5

    if config.dither == "bayer" and config.dither_strength > 0.0:
        by = np.arange(h) & 3
        bx = np.arange(w) & 3
        bayer = _BAYER_4X4[by[:, None], bx[None, :]]  # [-0.5, 0.5]

        # ZERO dithering on pure dark background; smooth ramp into dark bloom halo
        ramp_lo = max(2.5, config.dark_floor * 1.1)
        ramp_hi = ramp_lo + 16.0
        d_mask = np.clip((dist_bg - ramp_lo) / (ramp_hi - ramp_lo), 0.0, 1.0)
        d_mask = d_mask * d_mask * (3.0 - 2.0 * d_mask)

        # Adaptive amplitude proportional to actual palette color spacing
        # Prevents over-dithering when a 255-color palette is already dense!
        amp = float(np.clip(pal_step * 0.52, 1.2, 4.5)) * float(config.dither_strength)
        perturbed = np.clip(
            frame_f + (bayer * d_mask * amp)[..., None], 0.0, 255.0
        ).astype(np.uint8)
        frame_lab = rgb_u8_to_oklab(perturbed, chroma_weight=config.chroma_dark_weight)
    else:
        frame_lab = rgb_u8_to_oklab(frame_rgb, chroma_weight=config.chroma_dark_weight)

    return _nearest_oklab_indices(frame_lab, palette_lab, exact_bg_mask=exact_bg_mask)


def _make_pillow_palette_image(palette_rgb: np.ndarray) -> Image.Image:
    """Create a 1x1 P-mode reference image holding the given RGB palette (padded to 256)."""
    pal_img = Image.new("P", (1, 1))
    full_pal = np.zeros((256, 3), dtype=np.uint8)
    n = min(256, palette_rgb.shape[0])
    full_pal[:n] = palette_rgb[:n]
    pal_img.putpalette(full_pal.reshape(-1).tolist())
    return pal_img


def _quantize_single_frame_floyd(
    frame_rgb: np.ndarray,
    palette_rgb: np.ndarray,
    bg_rgb: np.ndarray,
    config: PaletteConfig,
    soft_bg_lock: bool,
) -> np.ndarray:
    """Quantize a frame using Pillow Floyd-Steinberg dithering with optional dark-bg lock."""
    pal_ref = _make_pillow_palette_image(palette_rgb)
    pil_rgb = Image.fromarray(frame_rgb, mode="RGB")
    q = pil_rgb.quantize(palette=pal_ref, dither=Image.Dither.FLOYDSTEINBERG)
    idx = np.array(q, dtype=np.uint8)

    if soft_bg_lock:
        diff = frame_rgb.astype(np.float32) - bg_rgb.astype(np.float32)
        dist = np.sqrt(np.sum(diff * diff, axis=-1))
        lock_thresh = max(3.0, config.dark_floor * 1.25)
        idx[dist <= lock_thresh] = 0
    return idx


def quantize_frames(
    frames_rgb: Sequence[np.ndarray],
    config: PaletteConfig,
) -> tuple[list[np.ndarray], list[np.ndarray], np.ndarray]:
    """Quantize a sequence of RGB uint8 frames according to `config`."""
    bg_rgb = estimate_background_color(frames_rgb)
    cleaned = [
        stabilize_dark_background(f, bg_rgb=bg_rgb, dark_floor=config.dark_floor)
        for f in frames_rgb
    ]

    indices_list: list[np.ndarray] = []
    palettes_list: list[np.ndarray] = []

    if config.palette_mode == "global":
        global_pal, bg_rgb = build_global_vfx_palette(cleaned, config, bg_rgb=bg_rgb)
        global_lab = rgb_u8_to_oklab(global_pal, chroma_weight=config.chroma_dark_weight)
        pal_step = _estimate_palette_median_step(global_pal)

        for frame in cleaned:
            if config.dither in ("bayer", "none"):
                idx = _quantize_single_frame_bayer(
                    frame, global_pal, global_lab, bg_rgb, config, pal_step=pal_step
                )
            elif config.dither == "floyd-soft":
                idx = _quantize_single_frame_floyd(
                    frame, global_pal, bg_rgb, config, soft_bg_lock=True
                )
            elif config.dither == "floyd":
                idx = _quantize_single_frame_floyd(
                    frame, global_pal, bg_rgb, config, soft_bg_lock=False
                )
            else:
                raise ValueError(f"Unsupported dither mode: {config.dither}")
            indices_list.append(idx)
            palettes_list.append(global_pal)

    elif config.palette_mode == "per-frame":
        pf_cfg = PaletteConfig(
            palette_mode="global",
            dither=config.dither,
            colors=config.colors,
            dark_floor=0.0,
            dither_strength=config.dither_strength,
            delta_deadband=0.0,
            use_delta=False,
            kmeans_iters=max(5, config.kmeans_iters // 2),
            chroma_dark_weight=config.chroma_dark_weight,
            seed=config.seed,
        )
        for i, frame in enumerate(cleaned):
            pf_cfg.seed = config.seed + i
            pal, _ = build_global_vfx_palette([frame], pf_cfg, bg_rgb=bg_rgb)
            pal_lab = rgb_u8_to_oklab(pal, chroma_weight=config.chroma_dark_weight)
            pal_step = _estimate_palette_median_step(pal)
            if config.dither in ("bayer", "none"):
                idx = _quantize_single_frame_bayer(
                    frame, pal, pal_lab, bg_rgb, pf_cfg, pal_step=pal_step
                )
            elif config.dither == "floyd-soft":
                idx = _quantize_single_frame_floyd(
                    frame, pal, bg_rgb, config, soft_bg_lock=True
                )
            else:
                idx = _quantize_single_frame_floyd(
                    frame, pal, bg_rgb, config, soft_bg_lock=False
                )
            indices_list.append(idx)
            palettes_list.append(pal)

    elif config.palette_mode == "hybrid":
        global_pal, bg_rgb = build_global_vfx_palette(cleaned, config, bg_rgb=bg_rgb)
        global_lab = rgb_u8_to_oklab(global_pal, chroma_weight=config.chroma_dark_weight)
        g_step = _estimate_palette_median_step(global_pal)
        for i, frame in enumerate(cleaned):
            idx = _quantize_single_frame_bayer(
                frame, global_pal, global_lab, bg_rgb, config, pal_step=g_step
            )
            recon = global_pal[idx]
            rmse = float(
                np.sqrt(np.mean((frame.astype(np.float32) - recon.astype(np.float32)) ** 2))
            )
            if rmse > 6.5:
                pf_cfg = PaletteConfig(
                    palette_mode="global",
                    dither=config.dither,
                    colors=min(256, config.colors),
                    dark_floor=0.0,
                    dither_strength=config.dither_strength,
                    delta_deadband=0.0,
                    use_delta=False,
                    kmeans_iters=max(5, config.kmeans_iters // 2),
                    chroma_dark_weight=config.chroma_dark_weight,
                    seed=config.seed + i,
                )
                pal, _ = build_global_vfx_palette([frame], pf_cfg, bg_rgb=bg_rgb)
                pal_lab = rgb_u8_to_oklab(pal, chroma_weight=config.chroma_dark_weight)
                p_step = _estimate_palette_median_step(pal)
                idx = _quantize_single_frame_bayer(
                    frame, pal, pal_lab, bg_rgb, pf_cfg, pal_step=p_step
                )
                indices_list.append(idx)
                palettes_list.append(pal)
            else:
                indices_list.append(idx)
                palettes_list.append(global_pal)
    else:
        raise ValueError(f"Unsupported palette_mode: {config.palette_mode}")

    return indices_list, palettes_list, bg_rgb


def _indices_to_gif_bytes(
    indices_list: Sequence[np.ndarray],
    palettes_list: Sequence[np.ndarray],
    durations_ms: Sequence[int],
    use_delta: bool,
    delta_deadband: float = 2.5,
    loop: int = 0,
) -> bytes:
    """Encode quantized palette-index frames to GIF89a bytes.

    When `use_delta=True` and all frames share a global palette of <= 255 colors,
    index 255 is reserved as transparent (`disposal=1`). Uses a non-drifting
    temporal deadband (`delta_deadband` in sRGB units) against the live displayed
    canvas to eliminate 1-bit dark shimmer and dramatically shrink GIF size.
    """
    n = len(indices_list)
    if n == 0:
        raise ValueError("Cannot encode GIF with 0 frames.")

    shared_palette = (
        len(palettes_list) > 0
        and all(
            p.shape == palettes_list[0].shape and np.array_equal(p, palettes_list[0])
            for p in palettes_list[1:]
        )
    )
    can_delta = use_delta and shared_palette and palettes_list[0].shape[0] <= 255

    pil_frames: list[Image.Image] = []
    trans_idx = 255

    if can_delta:
        p0 = palettes_list[0]
        full_pal = np.zeros((256, 3), dtype=np.uint8)
        full_pal[: p0.shape[0]] = p0
        pal_flat = full_pal.reshape(-1).tolist()
        pal_f = full_pal.astype(np.float32)

        f0 = Image.fromarray(indices_list[0], mode="P")
        f0.putpalette(pal_flat)
        pil_frames.append(f0)

        # Track actual displayed canvas indices so deadband error NEVER accumulates!
        canvas_idx = indices_list[0].copy()
        deadband_sq = float(max(0.0, delta_deadband)) ** 2

        for i in range(1, n):
            cur = indices_list[i]
            if deadband_sq > 0.0:
                cur_rgb = pal_f[cur]
                canv_rgb = pal_f[canvas_idx]
                dist_sq = np.sum((cur_rgb - canv_rgb) ** 2, axis=-1)
                unchanged = (cur == canvas_idx) | (dist_sq <= deadband_sq)
            else:
                unchanged = cur == canvas_idx

            delta = np.where(unchanged, np.uint8(trans_idx), cur)
            # Update displayed canvas only where pixels actually changed
            canvas_idx = np.where(unchanged, canvas_idx, cur)

            if np.all(delta == trans_idx):
                delta = delta.copy()
                delta[0, 0] = canvas_idx[0, 0]

            im = Image.fromarray(delta, mode="P")
            im.putpalette(pal_flat)
            pil_frames.append(im)

        buf = io.BytesIO()
        pil_frames[0].save(
            buf,
            format="GIF",
            save_all=True,
            append_images=pil_frames[1:],
            duration=list(durations_ms),
            loop=loop,
            disposal=1,
            transparency=trans_idx,
            optimize=False,
        )
        return buf.getvalue()

    for idx_arr, pal in zip(indices_list, palettes_list):
        full_pal = np.zeros((256, 3), dtype=np.uint8)
        k = min(256, pal.shape[0])
        full_pal[:k] = pal[:k]
        im = Image.fromarray(idx_arr, mode="P")
        im.putpalette(full_pal.reshape(-1).tolist())
        pil_frames.append(im)

    buf = io.BytesIO()
    pil_frames[0].save(
        buf,
        format="GIF",
        save_all=True,
        append_images=pil_frames[1:],
        duration=list(durations_ms),
        loop=loop,
        disposal=2,
        optimize=shared_palette,
    )
    return buf.getvalue()


def encode_vfx_gif(
    frames_rgb: Sequence[np.ndarray],
    out_path: Path | str,
    fps: float = 20.0,
    config: PaletteConfig | None = None,
    max_mb: float | None = None,
    loop: int = 0,
) -> dict:
    """Quantize and save RGB frames as a high-quality dark-background VFX GIF.

    If `max_mb` is set and the initial high-quality encode exceeds `max_mb`, applies
    progressive, quality-preserving size optimization stages until within budget.
    """
    if config is None:
        config = PaletteConfig()
    out_path = Path(out_path)
    out_path.parent.mkdir(parents=True, exist_ok=True)

    durations_ms = compute_frame_durations_ms(len(frames_rgb), fps)

    def _try_encode(
        cur_frames: Sequence[np.ndarray], cur_cfg: PaletteConfig, cur_fps: float
    ) -> bytes:
        cur_durs = compute_frame_durations_ms(len(cur_frames), cur_fps)
        idxs, pals, _ = quantize_frames(cur_frames, cur_cfg)
        return _indices_to_gif_bytes(
            idxs,
            pals,
            cur_durs,
            use_delta=cur_cfg.use_delta,
            delta_deadband=cur_cfg.delta_deadband,
            loop=loop,
        )

    best_bytes = _try_encode(frames_rgb, config, fps)
    applied_stage = "primary"
    final_frames_count = len(frames_rgb)
    final_size = (frames_rgb[0].shape[1], frames_rgb[0].shape[0])
    final_colors = config.colors
    final_dither = config.dither

    if max_mb is not None and max_mb > 0:
        limit_bytes = int(max_mb * 1024 * 1024)
        if len(best_bytes) > limit_bytes:
            stages: list[tuple[str, float, int, str, float, float]] = [
                # (label, scale, colors, dither, dither_strength, deadband)
                ("colors-192-db4", 1.0, min(192, config.colors), "bayer", 0.45, 4.0),
                ("colors-128-nodither", 1.0, min(128, config.colors), "none", 0.0, 5.5),
                ("scale-0.88-c128", 0.88, min(128, config.colors), "bayer", 0.40, 5.0),
                ("scale-0.78-c96", 0.78, min(96, config.colors), "none", 0.0, 6.0),
                ("scale-0.66-c80", 0.66, min(80, config.colors), "none", 0.0, 6.5),
                ("scale-0.55-c64", 0.55, min(64, config.colors), "none", 0.0, 7.0),
            ]
            for label, scale, colors, dither_mode, d_str, db in stages:
                if scale < 0.999:
                    w0 = frames_rgb[0].shape[1]
                    h0 = frames_rgb[0].shape[0]
                    nw = max(64, int(round(w0 * scale / 2)) * 2)
                    nh = max(64, int(round(h0 * scale / 2)) * 2)
                    work_frames = [
                        np.array(
                            Image.fromarray(f, mode="RGB").resize(
                                (nw, nh), Image.Resampling.LANCZOS
                            ),
                            dtype=np.uint8,
                        )
                        for f in frames_rgb
                    ]
                else:
                    work_frames = list(frames_rgb)

                stage_cfg = PaletteConfig(
                    palette_mode="global",
                    dither=dither_mode,
                    colors=colors,
                    dark_floor=max(config.dark_floor, 5.0),
                    dither_strength=d_str,
                    delta_deadband=max(config.delta_deadband, db),
                    use_delta=True,
                    kmeans_iters=config.kmeans_iters,
                    chroma_dark_weight=config.chroma_dark_weight,
                    seed=config.seed,
                )
                candidate = _try_encode(work_frames, stage_cfg, fps)
                if len(candidate) < len(best_bytes):
                    best_bytes = candidate
                    applied_stage = label
                    final_size = (work_frames[0].shape[1], work_frames[0].shape[0])
                    final_colors = colors
                    final_dither = dither_mode
                if len(best_bytes) <= limit_bytes:
                    break

    out_path.write_bytes(best_bytes)
    return {
        "out_path": str(out_path),
        "file_size_bytes": len(best_bytes),
        "file_size_mb": round(len(best_bytes) / (1024 * 1024), 4),
        "n_frames": final_frames_count,
        "width": final_size[0],
        "height": final_size[1],
        "fps": fps,
        "durations_ms": durations_ms,
        "palette_mode": config.palette_mode,
        "dither": final_dither,
        "colors": final_colors,
        "size_stage": applied_stage,
    }


def decode_gif_frames_rgb(gif_path: Path | str) -> list[np.ndarray]:
    """Decode an animated GIF into full composited RGB uint8 frames."""
    frames: list[np.ndarray] = []
    with Image.open(gif_path) as im:
        n = getattr(im, "n_frames", 1)
        for i in range(n):
            im.seek(i)
            frames.append(np.array(im.convert("RGB"), dtype=np.uint8))
    return frames


def evaluate_gif_quality(
    reference_frames_rgb: Sequence[np.ndarray],
    gif_path: Path | str,
) -> QuantizationMetrics:
    """Measure objective dark-bg VFX quantization quality of a saved GIF against originals."""
    gif_path = Path(gif_path)
    decoded = decode_gif_frames_rgb(gif_path)
    n = min(len(reference_frames_rgb), len(decoded))
    if n == 0:
        raise ValueError("No frames to evaluate.")

    bg_rgb = estimate_background_color(reference_frames_rgb).astype(np.float32)

    sq_all = []
    sq_dark = []
    chroma_dark = []
    sq_high = []
    bg_flickers = []
    bg_total = 0
    bg_dirty = 0
    prev_dec = None
    prev_bg_mask = None

    for i in range(n):
        ref = reference_frames_rgb[i].astype(np.float32)
        dec = decoded[i].astype(np.float32)
        if dec.shape != ref.shape:
            dec = np.array(
                Image.fromarray(decoded[i], mode="RGB").resize(
                    (ref.shape[1], ref.shape[0]), Image.Resampling.LANCZOS
                ),
                dtype=np.float32,
            )

        diff = dec - ref
        sq_err = np.mean(diff * diff, axis=-1)
        sq_all.append(float(np.mean(sq_err)))

        luma = 0.299 * ref[..., 0] + 0.587 * ref[..., 1] + 0.114 * ref[..., 2]
        dist_bg = np.sqrt(np.sum((ref - bg_rgb) ** 2, axis=-1))

        # Pure background dirty-noise check: reference within 4 of bg, decoded strays > 7
        m_bg = dist_bg <= 4.0
        if np.any(m_bg):
            bg_total += int(np.sum(m_bg))
            dec_bg_dist = np.sqrt(np.sum((dec[m_bg] - bg_rgb) ** 2, axis=-1))
            bg_dirty += int(np.sum(dec_bg_dist > 7.0))

        # Temporal flicker in pure background across consecutive frames
        if prev_dec is not None and prev_bg_mask is not None:
            both_bg = m_bg & prev_bg_mask
            if np.any(both_bg):
                tdiff = np.sqrt(np.sum((dec[both_bg] - prev_dec[both_bg]) ** 2, axis=-1))
                bg_flickers.append(float(np.mean(tdiff)))
        prev_dec = dec
        prev_bg_mask = m_bg

        # Dark halo region: subtle glow (dist_bg > 4 and luma <= 65)
        m_dark = (dist_bg > 4.0) & (luma <= 65.0)
        if np.any(m_dark):
            sq_dark.append(float(np.mean(sq_err[m_dark])))
            ref_rg = ref[m_dark, 0] - ref[m_dark, 1]
            ref_gb = ref[m_dark, 1] - ref[m_dark, 2]
            dec_rg = dec[m_dark, 0] - dec[m_dark, 1]
            dec_gb = dec[m_dark, 1] - dec[m_dark, 2]
            c_err = np.sqrt((dec_rg - ref_rg) ** 2 + (dec_gb - ref_gb) ** 2)
            chroma_dark.append(float(np.mean(c_err)))

        # HDR highlight region (luma >= 180)
        m_high = luma >= 180.0
        if np.any(m_high):
            sq_high.append(float(np.mean(sq_err[m_high])))

    mse_overall = float(np.mean(sq_all))
    rmse_overall = float(np.sqrt(mse_overall))
    psnr_db = 99.0 if mse_overall <= 1e-9 else float(10.0 * np.log10((255.0 ** 2) / mse_overall))

    return QuantizationMetrics(
        file_size_bytes=gif_path.stat().st_size,
        n_frames=len(decoded),
        psnr_db=round(psnr_db, 2),
        rmse_overall=round(rmse_overall, 3),
        rmse_dark_halo=round(float(np.sqrt(np.mean(sq_dark))) if sq_dark else 0.0, 3),
        chroma_err_dark_halo=round(float(np.mean(chroma_dark)) if chroma_dark else 0.0, 3),
        bg_dirty_ratio=round(bg_dirty / max(1, bg_total), 6),
        bg_temporal_flicker=round(float(np.mean(bg_flickers)) if bg_flickers else 0.0, 4),
        rmse_highlights=round(float(np.sqrt(np.mean(sq_high))) if sq_high else 0.0, 3),
    )
