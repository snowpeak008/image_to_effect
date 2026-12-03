# `tools/gifgen` — High-Quality Dark-Background VFX GIF & Contact-Sheet Compositor

Python (`Pillow` + `NumPy`) CLI toolkit designed for Unity 6 offline-captured VFX PNG sequences. Solves the classic dark-background VFX GIF pitfalls—greenish/purplish gray blotches, dark halo color banding, crawling background noise, and file-size bloat—while producing studio-grade single loops, synchronized `2x2` / `4x2` animated overview grids, and high-precision keyframe comparison sheets.

## Dependencies

- Python 3.10+
- `Pillow` (tested on `12.2.0`)
- `NumPy` (tested on `2.4.5`)
- Zero external binary dependencies (no `ffmpeg` or `gifsicle` required).

## Quick Start CLI

### 1. Single VFX Looping GIF (`single`)

```bash
python tools/gifgen/gif_composer.py single \
  --frames-dir captures/FX_U6_Fireball \
  --out showcase/FX_U6_Fireball.gif \
  --fps 20 \
  --size 512 \
  --title "FX_U6_Fireball" \
  --subtitle "No Flipbook | URP 17 | Flow+Dissolve+LUT" \
  --crossfade-frames 4 \
  --max-mb 6.0
```

- Supports `--frames-dir <dir>` or `--glob "captures/fb_*.png"` (natural filename sorting).
- Use `--crossfade-frames 4` for smooth looping ambient/aura VFX; use `--crossfade-frames 0` for one-shot burst/impact VFX.
- Bottom info bar uses crisp pure-English TrueType typography (`Segoe UI` / `Arial` / `Consolas`) with a subtle animated loop progress bar—zero missing-glyph tofu boxes.
- Use `--bar-mode footer` if you want the info bar appended below the frame instead of semi-transparent overlay.

### 2. Multi-VFX Synchronized Animated Grid GIF (`grid`)

```bash
# 2x2 synchronized showcase
python tools/gifgen/gif_composer.py grid \
  --inputs \
    "Fireball=captures/FX_Fireball" \
    "IceSpike=captures/FX_IceSpike" \
    "LightningArc=captures/FX_LightningArc" \
    "VoidPortal=captures/FX_VoidPortal" \
  --cols 2 \
  --cell-size 360 \
  --fps 20 \
  --header "Unity 6 Non-Flipbook VFX Showcase" \
  --subheader "URP 17 | Procedural Flow + Dissolve + LUT" \
  --max-mb 8.0 \
  --out showcase/vfx_showcase_2x2.gif

# 4x2 (8-effect) full portfolio wall
python tools/gifgen/gif_composer.py grid \
  --inputs "Fire=dir1" "Ice=dir2" "Bolt=dir3" "Poison=dir4" "Holy=dir5" "Shadow=dir6" "Slash=dir7" "Shield=dir8" \
  --cols 4 \
  --cell-size 280 \
  --fps 20 \
  --align resample \
  --target-frames 48 \
  --header "Unity 6 Non-Flipbook VFX 8-Pack Overview" \
  --out showcase/vfx_showcase_4x2.gif
```

- `--align loop` (default) cycles shorter sequences to match the longest sequence at native motion speed.
- `--align resample` uniformly resamples every sequence to `--target-frames` (or max frame count) so all cells finish one cycle in lockstep.

### 3. High-Precision Static Keyframe Comparison Sheet (`contact-sheet`)

```bash
python tools/gifgen/gif_composer.py contact-sheet \
  --inputs \
    "FX_Fireball=captures/FX_Fireball" \
    "FX_IceSpike=captures/FX_IceSpike" \
    "FX_LightningArc=captures/FX_LightningArc" \
    "FX_VoidPortal=captures/FX_VoidPortal" \
  --keyframes 4 \
  --cell-size 320 \
  --header "Unity 6 VFX Keyframe Comparison Sheet" \
  --subtitle "12% Build-up | 38% Peak | 65% Evolution | 90% Dissipation" \
  --out showcase/vfx_contact_sheet.png
```

- By default extracts 4 representative moments (`12% / 38% / 65% / 90%`) so burst VFX skip empty spawn frame `0`. Customize via `--ratios "0.10,0.35,0.60,0.85"`.

---

## Dark-Background Quantization Modes

Why naive Pillow `save_all` ruins dark-bg VFX:
1. Default quantizers let 70%+ near-black background pixels starve palette slots for dark glow halos and bright HDR cores.
2. Euclidean sRGB quantization shifts near-neutral dark glow into ugly green/purple blotches.
3. Unconstrained per-frame Floyd-Steinberg error diffusion creates shimmering dark background speckles and breaks GIF LZW delta compression.

`tools/gifgen` solves this in `palette_engine.py`:
- **Soft-Knee Dark-Floor Stabilization (`--dark-floor 3.5`)**: Smoothly settles near-black render/ACES noise to exact background color without eroding real dark glow halos.
- **Stratified Oklab Global Optimal Palette (`--palette-mode global`, default)**: Jointly samples all frames across uniform foreground + three strata (*dark halo*, *saturated mid-body*, *HDR highlights*), locks exact background at index `0`, and refines remaining 254 entries with chroma-weighted Oklab K-Means.
- **Adaptive Dark-Masked Bayer Dithering (`--dither bayer`, default)**: Applies zero dither on pure dark background and scales spatially fixed 4×4 Bayer amplitude to the palette's actual color spacing—eliminating banding with zero frame-to-frame speckle crawl.
- **Non-Drifting Inter-Frame Transparent Delta Compression (`--delta-deadband 2.5`)**: Reserves index `255` as transparent (`disposal=1`) and compares against the live displayed canvas so unchanged or sub-threshold pixels stay transparent without error accumulation, cutting GIF size by 45–60% vs raw Pillow `save_all`.

| Mode Combination | Best For | Visual Characteristics | File Size |
| --- | --- | --- | --- |
| `--palette-mode global --dither bayer` *(Default)* | Almost all dark-bg single VFX & 2×2 grids | Cleanest pitch-dark background, smooth glow, zero shimmer | Smallest (with delta) |
| `--palette-mode global --dither floyd-soft` | Ultra-soft low-contrast smoke/nebula halos | Silky gradient transitions, locked clean dark background | Medium |
| `--palette-mode global --dither none` | Crisp toon/stylized VFX, strict `--max-mb` budgets | Sharpest LZW compression, ultra-clean flat areas | Smallest |
| `--palette-mode per-frame --dither bayer` | 4×2 rainbow showcases with 8+ radically different palettes | Maximum color fidelity per frame (no shared palette limit) | Larger (no delta) |
| `--palette-mode hybrid --dither bayer` | Sequences that radically change hue mid-clip | Global efficiency on normal frames, local upgrade on spikes | Medium |

## Recommended Capture & Export Parameters (Unity 6)

| Deliverable | Capture Frames | `--fps` | `--size` / `--cell-size` | `--crossfade-frames` | `--max-mb` |
| --- | --- | --- | --- | --- | --- |
| Hero Single VFX (Looping) | 48–60 PNGs (2.4–3.0s) | `20` | `512` (or `480`) | `4` | `5.0`–`6.0` |
| Hero Single VFX (One-shot Burst) | 40–50 PNGs (2.0–2.5s) | `20` | `512` (or `480`) | `0` | `5.0`–`6.0` |
| 2×2 Synchronized Grid | 48 PNGs each | `20` | `360` | `0` or `4` | `8.0` |
| 4×2 Full Showcase Grid | 40–48 PNGs each | `18`–`20` | `260`–`300` | `0` or `4` | `10.0` |
| Keyframe Contact Sheet | Any length | N/A | `320` | N/A | Lossless PNG |

> Tip: `20 fps` maps to exact `50 ms` (5 centiseconds) per frame in the GIF89a spec for butter-smooth playback across browsers, GitHub, Discord, and Windows viewers. `24 fps` is also supported via Bresenham centisecond timing (`40/50 ms` distribution hitting exact `41.67 ms` average).

## Automated Self-Test

```bash
python tools/gifgen/self_test.py
```

Generates two 512×512×24-frame synthetic dark-bg HDR VFX sequences in an ephemeral temp directory, runs the dark-bg quantization A/B benchmark against naive Pillow, verifies `single`, `grid`, and `contact-sheet` end-to-end, and cleans up all temporary files automatically.
