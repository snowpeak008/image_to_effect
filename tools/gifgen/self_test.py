#!/usr/bin/env python3
"""End-to-end automated self-test and dark-background palette benchmark for tools/gifgen.

Synthesizes two dark-background HDR animated VFX sequences (24 frames each):
  1. FX_FlamePulse   - Pulsing turbulent fireball with white-hot core, orange-red corona,
                       rising embers, and dark-background bloom falloff.
  2. FX_ArcaneHalo   - Rotating violet/cyan energy ring with plasma arcs and electric core.

Validates:
  - Dark-background quantization A/B benchmark vs Pillow default WEB palette (`convert('P')`)
    and Pillow raw `save_all` default encoding (comparing file size, PSNR, dark-halo chroma
    shift, background dirty pixel ratio, and temporal background flicker).
  - `single` (normal loop, crossfade loop, and strict --max-mb budget enforcement)
  - `grid` (2x2 synchronized grid with mixed input frame counts 24 vs 18 to test alignment)
  - `contact-sheet` (4 keyframes per VFX lossless PNG comparison sheet)

All temporary test artifacts live in an ephemeral system temp directory and are cleaned up
automatically upon exit (leaving zero junk files in the repository).
"""

from __future__ import annotations

import json
import subprocess
import sys
import tempfile
import time
from pathlib import Path

import numpy as np
from PIL import Image

TOOL_DIR = Path(__file__).resolve().parent
COMPOSER_SCRIPT = TOOL_DIR / "gif_composer.py"
if str(TOOL_DIR) not in sys.path:
    sys.path.insert(0, str(TOOL_DIR))

from palette_engine import (  # type: ignore
    PaletteConfig,
    decode_gif_frames_rgb,
    encode_vfx_gif,
    evaluate_gif_quality,
)


def _generate_flame_pulse_frames(
    out_dir: Path, n_frames: int = 24, size: int = 512
) -> tuple[list[np.ndarray], list[np.ndarray]]:
    """Synthesize a dark-bg HDR pulsing fireball (returns clean ground-truth and realistic noisy input)."""
    out_dir.mkdir(parents=True, exist_ok=True)
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    nx = (xx - size * 0.5) / (size * 0.5)
    ny = (yy - size * 0.5) / (size * 0.5)
    r = np.sqrt(nx * nx + ny * ny) + 1e-6
    theta = np.arctan2(ny, nx)

    rng = np.random.default_rng(101)
    bg_base = np.array([6.0, 7.0, 11.0], dtype=np.float32)
    n_sparks = 18
    spark_r0 = rng.uniform(0.24, 0.72, n_sparks)
    spark_ang0 = rng.uniform(0, 2 * np.pi, n_sparks)
    spark_spd = rng.uniform(0.8, 1.8, n_sparks)

    clean_frames: list[np.ndarray] = []
    noisy_frames: list[np.ndarray] = []

    for i in range(n_frames):
        phase = 2.0 * np.pi * (i / float(n_frames))
        pulse = 1.0 + 0.14 * np.sin(phase)

        swirl = (
            0.22 * np.sin(3.0 * theta - phase + 4.5 * r)
            + 0.14 * np.cos(5.0 * theta + 2.0 * phase - 6.0 * r)
            + 0.08 * np.sin(8.0 * theta - phase * 2.0 + 9.0 * ny)
        )
        r_warp = r / pulse + swirl * np.clip(r * 1.4, 0.0, 0.45) - 0.06 * np.maximum(-ny, 0.0)

        # Compact bloom envelope so outer dark background is realistic studio pitch-dark
        env = np.clip(1.0 - (r / 0.92) ** 4, 0.0, 1.0)
        soft_bloom = 0.52 * np.exp(-4.4 * r_warp * r_warp) * env
        body = 1.65 * np.exp(-10.5 * np.maximum(r_warp, 0.0) ** 2.1)
        core = 2.20 * np.exp(-42.0 * r * r / (pulse * pulse))

        embers = np.zeros_like(r)
        for s in range(n_sparks):
            ang = spark_ang0[s] + phase * round(spark_spd[s])
            rad = spark_r0[s] + 0.05 * np.sin(phase + s)
            sx = rad * np.cos(ang)
            sy = rad * np.sin(ang) - 0.05 * np.sin(phase + s * 0.7)
            d2 = (nx - sx) ** 2 + (ny - sy) ** 2
            embers += 1.4 * np.exp(-d2 / 0.00055)

        e = soft_bloom + body + core + embers

        R = 1.0 - np.exp(-e * 2.35)
        G = 1.0 - np.exp(-np.maximum(e - 0.16, 0.0) * 1.35)
        B = 1.0 - np.exp(-np.maximum(e - 0.85, 0.0) * 1.10)

        clean_rgb = np.stack([R, G, B], axis=-1) * 255.0 + bg_base
        clean_arr = np.clip(np.rint(clean_rgb), 0, 255).astype(np.uint8)
        clean_frames.append(clean_arr)

        # Realistic Unity ACES/8-bit render floor dithering (+-0.9 luma)
        noise = rng.normal(0.0, 0.9, (size, size, 3)).astype(np.float32)
        noisy_arr = np.clip(np.rint(clean_rgb + noise), 0, 255).astype(np.uint8)
        noisy_frames.append(noisy_arr)
        Image.fromarray(noisy_arr, mode="RGB").save(out_dir / f"frame_{i:04d}.png")

    return clean_frames, noisy_frames


def _generate_arcane_halo_frames(
    out_dir: Path, n_frames: int = 24, size: int = 512
) -> tuple[list[np.ndarray], list[np.ndarray]]:
    """Synthesize a dark-bg HDR rotating arcane/electric violet-cyan energy halo."""
    out_dir.mkdir(parents=True, exist_ok=True)
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    nx = (xx - size * 0.5) / (size * 0.5)
    ny = (yy - size * 0.5) / (size * 0.5)
    r = np.sqrt(nx * nx + ny * ny) + 1e-6
    theta = np.arctan2(ny, nx)

    rng = np.random.default_rng(202)
    bg_base = np.array([5.0, 7.0, 12.0], dtype=np.float32)

    clean_frames: list[np.ndarray] = []
    noisy_frames: list[np.ndarray] = []

    for i in range(n_frames):
        phase = 2.0 * np.pi * (i / float(n_frames))
        ring_r = 0.45 + 0.045 * np.sin(3.0 * theta - phase) + 0.02 * np.cos(6.0 * theta + 2.0 * phase)
        ring_dist = np.abs(r - ring_r)

        env = np.clip(1.0 - (r / 0.94) ** 4, 0.0, 1.0)
        rim = 2.1 * np.exp(-((ring_dist / 0.032) ** 2))
        aura = 0.70 * np.exp(-((ring_dist / 0.155) ** 2)) * env

        nodes = (0.55 + 0.45 * np.cos(4.0 * theta - 2.0 * phase)) ** 2
        arcs = 1.35 * np.exp(-((ring_dist / 0.055) ** 2)) * nodes

        core_pulse = 0.85 + 0.25 * np.cos(phase)
        inner_core = 1.85 * core_pulse * np.exp(-26.0 * r * r)
        inner_glow = 0.45 * np.exp(-5.5 * r * r)

        violet_e = aura * 1.1 + rim * 0.75 + inner_glow * 0.9
        cyan_e = arcs * 1.15 + rim * 0.85 + inner_core * 1.25

        R = 1.0 - np.exp(-(0.78 * violet_e + 0.32 * np.maximum(cyan_e - 0.75, 0.0)))
        G = 1.0 - np.exp(-(0.18 * violet_e + 1.05 * cyan_e))
        B = 1.0 - np.exp(-(1.35 * violet_e + 1.45 * cyan_e))

        clean_rgb = np.stack([R, G, B], axis=-1) * 255.0 + bg_base
        clean_arr = np.clip(np.rint(clean_rgb), 0, 255).astype(np.uint8)
        clean_frames.append(clean_arr)

        noise = rng.normal(0.0, 0.85, (size, size, 3)).astype(np.float32)
        noisy_arr = np.clip(np.rint(clean_rgb + noise), 0, 255).astype(np.uint8)
        noisy_frames.append(noisy_arr)
        Image.fromarray(noisy_arr, mode="RGB").save(out_dir / f"frame_{i:04d}.png")

    return clean_frames, noisy_frames


def _save_pillow_convert_p_web(frames_rgb: list[np.ndarray], out_path: Path, fps: float = 20.0) -> None:
    """Baseline 1: classic Pillow `im.convert('P')` default WEB palette (severe dark-bg blotches)."""
    pil_frames = [Image.fromarray(arr, mode="RGB").convert("P") for arr in frames_rgb]
    dur = int(round(1000.0 / fps))
    pil_frames[0].save(
        out_path,
        format="GIF",
        save_all=True,
        append_images=pil_frames[1:],
        duration=dur,
        loop=0,
    )


def _save_pillow_raw_save_all(frames_rgb: list[np.ndarray], out_path: Path, fps: float = 20.0) -> None:
    """Baseline 2: Pillow `save_all=True` directly on RGB frames (per-frame palette + BG flicker + bloat)."""
    pil_frames = [Image.fromarray(arr, mode="RGB") for arr in frames_rgb]
    dur = int(round(1000.0 / fps))
    pil_frames[0].save(
        out_path,
        format="GIF",
        save_all=True,
        append_images=pil_frames[1:],
        duration=dur,
        loop=0,
    )


def _run_cli(args: list[str]) -> dict:
    cmd = [sys.executable, str(COMPOSER_SCRIPT), "--json", *args]
    res = subprocess.run(cmd, capture_output=True, text=True, check=False)
    if res.returncode != 0:
        raise RuntimeError(
            f"CLI failed (exit={res.returncode}): {' '.join(cmd)}\n"
            f"STDOUT:\n{res.stdout}\nSTDERR:\n{res.stderr}"
        )
    return json.loads(res.stdout)


def _verify_gif_integrity(
    gif_path: Path,
    expected_frames: int,
    expected_fps: float,
    max_mb: float | None = None,
) -> dict:
    """Strictly inspect a generated GIF for validity, timing, non-black frames, and color fidelity."""
    assert gif_path.is_file(), f"Missing output GIF: {gif_path}"
    size_bytes = gif_path.stat().st_size
    assert size_bytes > 4096, f"Suspiciously tiny GIF ({size_bytes} bytes): {gif_path}"
    if max_mb is not None:
        assert size_bytes <= max_mb * 1024 * 1024, (
            f"GIF exceeded --max-mb={max_mb}: {size_bytes / (1024 * 1024):.3f} MiB"
        )

    durations: list[int] = []
    with Image.open(gif_path) as im:
        assert im.format == "GIF", f"Unexpected format {im.format}"
        assert getattr(im, "is_animated", False) is True, f"GIF is not animated: {gif_path}"
        n_frames = getattr(im, "n_frames", 0)
        assert n_frames == expected_frames, (
            f"Frame count mismatch for {gif_path.name}: got {n_frames}, expected {expected_frames}"
        )
        width, height = im.size
        for i in range(n_frames):
            im.seek(i)
            durations.append(int(im.info.get("duration", 0)))

    avg_dur = float(np.mean(durations))
    expected_dur = 1000.0 / expected_fps
    assert abs(avg_dur - expected_dur) <= 6.0, (
        f"Duration drift too large: avg={avg_dur:.2f}ms vs expected={expected_dur:.2f}ms"
    )

    decoded = decode_gif_frames_rgb(gif_path)
    assert len(decoded) == expected_frames
    min_peak = 255
    min_chroma = 255.0
    for idx, arr in enumerate(decoded):
        peak = int(arr.max())
        mean_val = float(arr.mean())
        chroma = float(
            np.max(arr.astype(np.float32), axis=-1).mean()
            - np.min(arr.astype(np.float32), axis=-1).mean()
        )
        min_peak = min(min_peak, peak)
        min_chroma = min(min_chroma, chroma)
        assert peak >= 140, f"Frame {idx} looks abnormally dark/empty (peak={peak})"
        assert mean_val >= 5.0, f"Frame {idx} looks pure black (mean={mean_val:.2f})"
        assert chroma >= 2.5, f"Frame {idx} color collapsed to grayscale (chroma={chroma:.2f})"

    return {
        "file": gif_path.name,
        "size_kb": round(size_bytes / 1024.0, 1),
        "size_mb": round(size_bytes / (1024.0 * 1024.0), 3),
        "dimensions": f"{width}x{height}",
        "n_frames": n_frames,
        "avg_duration_ms": round(avg_dur, 2),
        "min_frame_peak": min_peak,
        "min_frame_chroma": round(min_chroma, 2),
    }


def _print_bench_table(title: str, rows: list[dict]) -> None:
    print(f"\n--- {title} ---")
    print(
        f"{'Mode':<26} {'Size(KB)':>9} {'PSNR(dB)':>9} {'RMSE':>6} "
        f"{'DarkRMSE':>9} {'DarkChroma':>10} {'BGFlicker':>10} {'BGDirty%':>9} {'HighRMSE':>9}"
    )
    for r in rows:
        print(
            f"{r['mode']:<26} {r['file_size_bytes']/1024.0:>9.1f} {r['psnr_db']:>9.2f} "
            f"{r['rmse_overall']:>6.3f} {r['rmse_dark_halo']:>9.3f} "
            f"{r['chroma_err_dark_halo']:>10.3f} {r['bg_temporal_flicker']:>10.4f} "
            f"{r['bg_dirty_ratio']*100.0:>8.3f}% {r['rmse_highlights']:>9.3f}"
        )


def main() -> int:
    t0 = time.perf_counter()
    print("=== tools/gifgen Automated Self-Test & Dark-BG Palette Benchmark ===")

    with tempfile.TemporaryDirectory(prefix="gifgen_selftest_") as tmp:
        tmp_dir = Path(tmp)
        flame_dir = tmp_dir / "FX_FlamePulse"
        halo_dir = tmp_dir / "FX_ArcaneHalo"
        halo_short_dir = tmp_dir / "FX_ArcaneShort18"
        out_dir = tmp_dir / "outputs"
        out_dir.mkdir()

        print("[1/5] Generating synthetic dark-bg HDR VFX sequences (512x512, 24 frames each)...")
        flame_clean, flame_noisy = _generate_flame_pulse_frames(flame_dir, n_frames=24, size=512)
        halo_clean, halo_noisy = _generate_arcane_halo_frames(halo_dir, n_frames=24, size=512)
        halo_short_dir.mkdir()
        for idx in range(18):
            Image.fromarray(halo_noisy[idx], mode="RGB").save(halo_short_dir / f"frame_{idx:04d}.png")

        # ------------------------------------------------------------------
        # 2. Dark-Background Palette Benchmark (evaluated against clean GT!)
        # ------------------------------------------------------------------
        print("[2/5] Running Dark-BG Palette A/B Benchmark (FlamePulse & ArcaneHalo)...")
        bench_flame: list[dict] = []

        p_web = out_dir / "bench_flame_web.gif"
        _save_pillow_convert_p_web(flame_noisy, p_web, fps=20.0)
        bench_flame.append({"mode": "pillow_convert_P_web", **evaluate_gif_quality(flame_clean, p_web).__dict__})

        p_raw = out_dir / "bench_flame_raw.gif"
        _save_pillow_raw_save_all(flame_noisy, p_raw, fps=20.0)
        bench_flame.append({"mode": "pillow_save_all_rgb", **evaluate_gif_quality(flame_clean, p_raw).__dict__})

        variants = [
            ("gifgen_global_bayer", PaletteConfig(palette_mode="global", dither="bayer", colors=256)),
            ("gifgen_global_floyd_soft", PaletteConfig(palette_mode="global", dither="floyd-soft", colors=256)),
            ("gifgen_global_none", PaletteConfig(palette_mode="global", dither="none", colors=256)),
            ("gifgen_perframe_bayer", PaletteConfig(palette_mode="per-frame", dither="bayer", colors=256, use_delta=False)),
        ]
        for name, cfg in variants:
            g_path = out_dir / f"bench_flame_{name}.gif"
            encode_vfx_gif(flame_noisy, g_path, fps=20.0, config=cfg)
            bench_flame.append({"mode": name, **evaluate_gif_quality(flame_clean, g_path).__dict__})

        _print_bench_table("FX_FlamePulse (512x512 x 24f @ 20fps, vs clean HDR ground truth)", bench_flame)

        # Assertions on FlamePulse:
        # 1. Crushes Pillow convert('P') WEB palette on PSNR & dark chroma & bg dirty ratio
        # 2. Beats Pillow raw save_all on file size (dramatically smaller!) AND zero bg flicker!
        r_web = bench_flame[0]
        r_raw = bench_flame[1]
        r_opt = bench_flame[2]
        assert r_opt["psnr_db"] > r_web["psnr_db"] + 15.0, (
            f"Expected gifgen PSNR ({r_opt['psnr_db']}) >> convert('P') ({r_web['psnr_db']})"
        )
        assert r_opt["psnr_db"] >= 44.0, f"Expected gifgen high PSNR >= 44 dB, got {r_opt['psnr_db']}"
        assert r_opt["bg_dirty_ratio"] <= 0.001, f"Background dirty ratio too high: {r_opt['bg_dirty_ratio']}"
        assert r_opt["bg_temporal_flicker"] < r_raw["bg_temporal_flicker"] * 0.15, (
            f"Expected near-zero dark-bg temporal flicker ({r_opt['bg_temporal_flicker']}) "
            f"vs raw save_all ({r_raw['bg_temporal_flicker']})"
        )
        assert r_opt["file_size_bytes"] < r_raw["file_size_bytes"] * 0.65, (
            f"Expected gifgen file size ({r_opt['file_size_bytes']}) significantly smaller than "
            f"raw save_all ({r_raw['file_size_bytes']})"
        )

        # Benchmark FX_ArcaneHalo (violet/cyan glow)
        bench_halo: list[dict] = []
        h_web = out_dir / "bench_halo_web.gif"
        _save_pillow_convert_p_web(halo_noisy, h_web, fps=20.0)
        bench_halo.append({"mode": "pillow_convert_P_web", **evaluate_gif_quality(halo_clean, h_web).__dict__})

        h_raw = out_dir / "bench_halo_raw.gif"
        _save_pillow_raw_save_all(halo_noisy, h_raw, fps=20.0)
        bench_halo.append({"mode": "pillow_save_all_rgb", **evaluate_gif_quality(halo_clean, h_raw).__dict__})

        h_opt = out_dir / "bench_halo_opt.gif"
        encode_vfx_gif(halo_noisy, h_opt, fps=20.0, config=PaletteConfig(palette_mode="global", dither="bayer"))
        bench_halo.append({"mode": "gifgen_global_bayer", **evaluate_gif_quality(halo_clean, h_opt).__dict__})

        _print_bench_table("FX_ArcaneHalo (512x512 x 24f @ 20fps, vs clean HDR ground truth)", bench_halo)
        assert bench_halo[2]["psnr_db"] > bench_halo[0]["psnr_db"] + 15.0
        assert bench_halo[2]["psnr_db"] > bench_halo[1]["psnr_db"] + 0.5
        assert bench_halo[2]["rmse_highlights"] < bench_halo[1]["rmse_highlights"] * 0.75
        assert bench_halo[2]["bg_temporal_flicker"] < bench_halo[1]["bg_temporal_flicker"] * 0.15
        assert bench_halo[2]["file_size_bytes"] < bench_halo[1]["file_size_bytes"] * 0.65

        # ------------------------------------------------------------------
        # 3. CLI Test: `single` (normal, crossfade=4, and strict --max-mb)
        # ------------------------------------------------------------------
        print("\n[3/5] Testing CLI subcommand `single` (normal, crossfade=4, and --max-mb)...")
        single_out = out_dir / "fx_flame_single.gif"
        rep_s1 = _run_cli(
            [
                "single",
                "--frames-dir", str(flame_dir),
                "--out", str(single_out),
                "--fps", "20",
                "--size", "512",
                "--title", "FX_U6_FlamePulse",
                "--subtitle", "No Flipbook | URP 17 | Flow+Dissolve+LUT",
                "--crossfade-frames", "0",
                "--max-mb", "6.0",
            ]
        )
        v_s1 = _verify_gif_integrity(single_out, expected_frames=24, expected_fps=20.0, max_mb=6.0)
        print("  PASS single (24f @ 20fps):", v_s1, "stage=", rep_s1["size_stage"])

        # Crossfade loop test (24 frames with 4 crossfade -> 20 seamless frames) + glob + 24fps + strict max-mb
        single_cf_out = out_dir / "fx_halo_crossfade.gif"
        rep_s2 = _run_cli(
            [
                "single",
                "--glob", str(halo_dir / "frame_*.png"),
                "--out", str(single_cf_out),
                "--fps", "24",
                "--size", "480",
                "--title", "FX_U6_ArcaneHalo",
                "--subtitle", "Seamless Loop Crossfade | 24 FPS",
                "--crossfade-frames", "4",
                "--max-mb", "1.0",
            ]
        )
        v_s2 = _verify_gif_integrity(single_cf_out, expected_frames=20, expected_fps=24.0, max_mb=1.0)
        print("  PASS single (crossfade=4, 20f @ 24fps, max-mb=1.0):", v_s2, "stage=", rep_s2["size_stage"])

        # ------------------------------------------------------------------
        # 4. CLI Test: `grid` (2x2 synchronized grid with mixed frame counts)
        # ------------------------------------------------------------------
        print("\n[4/5] Testing CLI subcommand `grid` (2x2 synchronized mixed frame counts 24 vs 18)...")
        grid_out = out_dir / "vfx_grid_2x2.gif"
        rep_grid = _run_cli(
            [
                "grid",
                "--inputs",
                f"FlamePulse={flame_dir}",
                f"ArcaneHalo={halo_dir}",
                f"ArcaneShort18={halo_short_dir}",
                f"FlameAlt={flame_dir}",
                "--cols", "2",
                "--cell-size", "320",
                "--fps", "20",
                "--header", "Unity 6 Non-Flipbook VFX Showcase",
                "--subheader", "2x2 Synchronized Dark-BG Preview",
                "--max-mb", "6.0",
                "--out", str(grid_out),
            ]
        )
        v_grid = _verify_gif_integrity(grid_out, expected_frames=24, expected_fps=20.0, max_mb=6.0)
        assert rep_grid["cols"] == 2 and rep_grid["rows"] == 2
        print("  PASS grid (2x2, 24f @ 20fps):", v_grid, "stage=", rep_grid["size_stage"])

        # ------------------------------------------------------------------
        # 5. CLI Test: `contact-sheet` (2 VFX x 4 keyframes static PNG)
        # ------------------------------------------------------------------
        print("\n[5/5] Testing CLI subcommand `contact-sheet` (2 VFX x 4 keyframes lossless PNG)...")
        sheet_out = out_dir / "vfx_contact_sheet.png"
        rep_sheet = _run_cli(
            [
                "contact-sheet",
                "--inputs",
                f"FX_FlamePulse={flame_dir}",
                f"FX_ArcaneHalo={halo_dir}",
                "--keyframes", "4",
                "--cell-size", "300",
                "--header", "Unity 6 VFX Keyframe Comparison",
                "--subtitle", "12% / 38% / 65% / 90% Key Moments",
                "--out", str(sheet_out),
            ]
        )
        assert sheet_out.is_file() and sheet_out.stat().st_size > 20000
        with Image.open(sheet_out) as sim:
            assert sim.format == "PNG" and sim.mode == "RGB"
            sw, sh = sim.size
            assert sw >= 4 * 300 and sh >= 2 * 300
            s_arr = np.array(sim, dtype=np.uint8)
            assert int(s_arr.max()) >= 220 and float(s_arr.mean()) > 10.0
        print(
            f"  PASS contact-sheet: {sheet_out.name} | {rep_sheet['width']}x{rep_sheet['height']} PNG | "
            f"{rep_sheet['file_size_bytes']/1024:.1f} KB"
        )

    elapsed = time.perf_counter() - t0
    print(f"\nALL TESTS PASSED in {elapsed:.2f}s! Temporary test files cleaned up automatically.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
