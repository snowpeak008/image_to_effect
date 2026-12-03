#!/usr/bin/env python3
"""Deterministic procedural VFX texture, dissolve mask, and multi-element LUT generator.

Usage:
    python tools/texgen/generate_vfx_textures.py --out _asset_inbox/proc-textures --size 512 --seed 42 --verify
"""

from __future__ import annotations

import argparse
import sys
import time
from pathlib import Path

import numpy as np
from PIL import Image

# Allow running both as `python tools/texgen/generate_vfx_textures.py` and `python -m tools.texgen.generate_vfx_textures`
_THIS_DIR = Path(__file__).resolve().parent
if str(_THIS_DIR) not in sys.path:
    sys.path.insert(0, str(_THIS_DIR))

from noise_lib import (  # noqa: E402
    ELEMENT_LUT_STOPS,
    gen_curl_turbulence_and_distortion,
    gen_dissolve_crystalline_ice,
    gen_dissolve_organic_fire,
    gen_mask_radial_sharp_core,
    gen_mask_radial_soft_glow,
    gen_mask_shockwave_ring,
    gen_mask_trail_taper,
    gen_noise_fbm_cloud,
    gen_noise_streak_vertical,
    gen_noise_voronoi_cells,
    gen_noise_voronoi_cracks,
    gen_noise_warped_flame,
    generate_lut_strip,
)
from verify_sheets import run_verification  # noqa: E402


def is_power_of_two(n: int) -> bool:
    return n > 0 and (n & (n - 1)) == 0


def save_gray_png(arr01: np.ndarray, path: Path) -> None:
    """Save a [0, 1] float array as an 8-bit grayscale PNG ('L')."""
    u8 = np.clip(np.rint(arr01 * 255.0), 0, 255).astype(np.uint8)
    path.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(u8, mode="L").save(path, format="PNG", optimize=True)


def save_rgb_png(arr01_rgb: np.ndarray, path: Path) -> None:
    """Save a [0, 1] float (H, W, 3) array as an 8-bit RGB PNG."""
    u8 = np.clip(np.rint(arr01_rgb * 255.0), 0, 255).astype(np.uint8)
    path.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(u8, mode="RGB").save(path, format="PNG", optimize=True)


def save_rgba_mask_png(alpha01: np.ndarray, path: Path) -> None:
    """Save a [0, 1] float mask as RGBA with R=G=B=A=mask (premultiplied-friendly & zero-border safe)."""
    u8 = np.clip(np.rint(alpha01 * 255.0), 0, 255).astype(np.uint8)
    rgba = np.stack([u8, u8, u8, u8], axis=-1)
    path.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(rgba, mode="RGBA").save(path, format="PNG", optimize=True)


def generate_all_assets(out_dir: Path, size: int, seed: int) -> None:
    """Generate seamless noises, dissolve & particle masks, and 256x4 element LUTs."""
    seamless_dir = out_dir / "seamless"
    masks_dir = out_dir / "masks"
    luts_dir = out_dir / "luts"
    for d in (seamless_dir, masks_dir, luts_dir):
        d.mkdir(parents=True, exist_ok=True)

    print(f"[texgen] Generating procedural VFX assets -> {out_dir} (size={size}x{size}, seed={seed})")

    # 1. Seamless flow & distortion textures (6 grayscale + 1 tangent-space RG distortion normal map)
    t0 = time.perf_counter()
    save_gray_png(gen_noise_fbm_cloud(size, seed + 101), seamless_dir / "noise_fbm_cloud.png")
    save_gray_png(gen_noise_warped_flame(size, seed + 202), seamless_dir / "noise_warped_flame.png")
    save_gray_png(gen_noise_voronoi_cells(size, seed + 303), seamless_dir / "noise_voronoi_cells.png")
    save_gray_png(gen_noise_voronoi_cracks(size, seed + 404), seamless_dir / "noise_voronoi_cracks.png")
    save_gray_png(gen_noise_streak_vertical(size, seed + 505), seamless_dir / "noise_streak_vertical.png")

    curl_gray, distort_rgb = gen_curl_turbulence_and_distortion(size, seed + 606)
    save_gray_png(curl_gray, seamless_dir / "noise_curl_turbulence.png")
    save_rgb_png(distort_rgb, seamless_dir / "distort_rg_turbulence.png")
    print(f"[texgen]  -> seamless/ (7 PNGs) done in {time.perf_counter() - t0:.2f}s")

    # 2. Dissolve & particle masks (6 PNGs)
    t1 = time.perf_counter()
    save_gray_png(gen_dissolve_organic_fire(size, seed + 707), masks_dir / "dissolve_organic_fire.png")
    save_gray_png(gen_dissolve_crystalline_ice(size, seed + 808), masks_dir / "dissolve_crystalline_ice.png")
    save_rgba_mask_png(gen_mask_radial_soft_glow(size), masks_dir / "mask_radial_soft_glow.png")
    save_rgba_mask_png(gen_mask_radial_sharp_core(size), masks_dir / "mask_radial_sharp_core.png")
    save_rgba_mask_png(gen_mask_shockwave_ring(size), masks_dir / "mask_shockwave_ring.png")
    save_rgba_mask_png(gen_mask_trail_taper(size), masks_dir / "mask_trail_taper.png")
    print(f"[texgen]  -> masks/    (6 PNGs) done in {time.perf_counter() - t1:.2f}s")

    # 3. 256x4 multi-element RGB LUTs (6 PNGs)
    t2 = time.perf_counter()
    for name, stops in ELEMENT_LUT_STOPS.items():
        lut_arr = generate_lut_strip(stops, width=256, height=4)
        Image.fromarray(lut_arr, mode="RGB").save(luts_dir / f"{name}.png", format="PNG", optimize=True)
    print(f"[texgen]  -> luts/     (6 PNGs, 256x4 RGB) done in {time.perf_counter() - t2:.2f}s")


def print_verification_report(summary: dict) -> None:
    print("\n[texgen] === AUTOMATED QUALITY VERIFICATION ===")
    print("  1) Seamless Wrap Edge Discontinuity (0-255 scale):")
    for m in summary["seamless"]:
        status = "PASS" if m["passed"] else "FAIL"
        print(
            f"     - {m['file']:28s} | LR={m['lr_mean_diff']:5.2f} (int {m['interior_x_diff']:5.2f}, x{m['lr_to_interior_ratio']:.2f}) "
            f"| TB={m['tb_mean_diff']:5.2f} (int {m['interior_y_diff']:5.2f}, x{m['tb_to_interior_ratio']:.2f}) [{status}]"
        )

    print("  2) Dissolve Coverage Linearity (target 0.80 / 0.60 / 0.40 / 0.20):")
    for m in summary["dissolve"]:
        status = "PASS" if m["passed"] else "FAIL"
        cov = m["coverage"]
        print(
            f"     - {m['file']:28s} | t0.2={cov['0.2']*100:5.1f}%  t0.4={cov['0.4']*100:5.1f}%  "
            f"t0.6={cov['0.6']*100:5.1f}%  t0.8={cov['0.8']*100:5.1f}% | maxErr={m['max_linearity_error']*100:.2f}% [{status}]"
        )

    print("  3) Zero-Border Particle Masks (all 4 edges max must == 0):")
    for m in summary["zero_border"]:
        status = "PASS" if m["passed"] else "FAIL"
        print(
            f"     - {m['file']:28s} | mode={m['mode']:4s} | borderMax(T/B/L/R)="
            f"{m['top_max']}/{m['bottom_max']}/{m['left_max']}/{m['right_max']} | peak={m['peak_value']} [{status}]"
        )

    print("  4) 256x4 Multi-Element LUTs:")
    for m in summary["luts"]:
        status = "PASS" if m["passed"] else "FAIL"
        print(
            f"     - {m['file']:28s} | {m['size'][0]}x{m['size'][1]} {m['mode']} | "
            f"rowsIdentical={m['rows_identical']} | {m['left_rgb']} -> {m['right_rgb']} [{status}]"
        )

    overall = "ALL CHECKS PASSED" if summary["all_checks_passed"] else "VERIFICATION FAILED"
    print(f"\n[texgen] Result: {overall}")


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="Deterministic procedural VFX seamless noise, dissolve mask, and 256x4 LUT generator."
    )
    parser.add_argument(
        "--out",
        type=Path,
        default=Path("_asset_inbox/proc-textures"),
        help="Output directory (default: _asset_inbox/proc-textures)",
    )
    parser.add_argument(
        "--size",
        type=int,
        default=512,
        help="Power-of-two texture resolution for seamless & mask PNGs (default: 512)",
    )
    parser.add_argument(
        "--seed",
        type=int,
        default=42,
        help="Deterministic integer random seed (default: 42)",
    )
    parser.add_argument(
        "--verify",
        action="store_true",
        help="Run automated quality verification and render verification & overview sheets.",
    )
    return parser.parse_args(argv)


def main(argv: list[str] | None = None) -> int:
    args = parse_args(argv)
    if not is_power_of_two(args.size) or args.size < 64:
        print(f"[texgen] ERROR: --size must be a power of two >= 64, got {args.size}", file=sys.stderr)
        return 2

    t_start = time.perf_counter()
    generate_all_assets(args.out, size=args.size, seed=args.seed)

    if args.verify:
        t_v = time.perf_counter()
        summary = run_verification(args.out, size=args.size, seed=args.seed)
        print_verification_report(summary)
        print(f"[texgen] Verification & contact sheets finished in {time.perf_counter() - t_v:.2f}s (total {time.perf_counter() - t_start:.2f}s)")
        return 0 if summary["all_checks_passed"] else 1

    print(f"[texgen] Finished in {time.perf_counter() - t_start:.2f}s (pass --verify to run QA & contact sheets)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
