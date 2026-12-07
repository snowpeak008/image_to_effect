#!/usr/bin/env python3
"""
VFX-Forge M1-B Archetypes 5 & 6 Procedural Seed Asset Generator (CC0-1.0)

Generates production-ready, zero-copyright-risk seed assets for:
  - Archetype 5: Continuous_Fluid_Env (Tornado / Toxic Mist / Water Caustics)
  - Archetype 6: Status_Interaction   (2K Dual-Layer Portal / 3-Channel Dissolve / Flared Pillar)

Outputs:
  1. 4 Low-Poly Game Meshes in AssetPool/03_Meshes/archetypes_5_6/ (120..420 tris, [0,1] UV):
     - vfx_mesh_tornado_outer_shell.obj  (360 tris)
     - vfx_mesh_portal_ring.obj          (320 tris)
     - vfx_mesh_status_shell.obj         (320 tris)
     - vfx_mesh_pillar_flared.obj        (240 tris)
  2. 7 Modern 1K/2K Textures in AssetPool/04_Textures/archetypes_5_6/ (seam error < 0.02):
     - vfx_tornado_swirl_1k.png          (1024x1024 RGBA)
     - vfx_toxic_mist_loop_1k.png        (1024x1024 RGBA)
     - vfx_water_caustic_ripple_1k.png   (1024x1024 RGB)
     - vfx_portal_vortex_2k.png          (2048x2048 RGBA, 0 border alpha)
     - vfx_portal_rim_runes_2k.png       (2048x2048 RGBA, 4K->2K supersampled, 0 border alpha)
     - vfx_status_dissolve_1k.png        (1024x1024 RGB, R=Burn/Void, G=FrostCrystal, B=ShockGrid)
     - vfx_pillar_beam_1k.png            (1024x1024 RGBA, seamless V-scroll RGB + soft top/bottom Alpha)
  3. Comprehensive Visual QA Contact Sheet:
     - Reports/gate1_m1b_archetypes_5_6/m1b_archetypes_5_6_contact_sheet.png
"""

import json
import math
import time
from pathlib import Path
from typing import Any

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont


# ==============================================================================
# Common Math & Periodic Procedural Noise Primitives
# ==============================================================================


def normalize3(vx: float, vy: float, vz: float) -> tuple[float, float, float]:
    length = math.sqrt(vx * vx + vy * vy + vz * vz)
    if length < 1e-8:
        return (0.0, 1.0, 0.0)
    return (vx / length, vy / length, vz / length)


def smoothstep(edge0: float, edge1: float, x: np.ndarray) -> np.ndarray:
    diff = edge1 - edge0
    safe = diff if abs(diff) > 1e-6 else 1e-6
    t = np.clip((x - edge0) / safe, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def hash2(ix: np.ndarray, iy: np.ndarray, seed: int = 0) -> np.ndarray:
    n = ix * 374761393 + iy * 668265263 + seed * 1442695041
    n = (n ^ (n >> 13)) * 1274126177
    n = n ^ (n >> 16)
    return (n & 0x7FFFFFFF).astype(np.float32) / float(0x7FFFFFFF)


def value_noise_periodic(u: np.ndarray, v: np.ndarray, px: int, py: int, seed: int = 0) -> np.ndarray:
    """Strictly periodic 2D quintic value noise on [0, 1) x [0, 1)."""
    x = np.mod(u, 1.0) * px
    y = np.mod(v, 1.0) * py
    x0 = np.floor(x).astype(np.int64)
    y0 = np.floor(y).astype(np.int64)
    fx = (x - x0).astype(np.float32)
    fy = (y - y0).astype(np.float32)
    # Quintic Hermite interpolation for C2 smooth derivatives
    sx = fx * fx * fx * (fx * (fx * 6.0 - 15.0) + 10.0)
    sy = fy * fy * fy * (fy * (fy * 6.0 - 15.0) + 10.0)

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


def fbm_periodic(
    u: np.ndarray,
    v: np.ndarray,
    base_px: int,
    base_py: int,
    octaves: int = 5,
    persistence: float = 0.5,
    seed: int = 42,
) -> np.ndarray:
    acc = np.zeros_like(u, dtype=np.float32)
    amp = 0.5
    norm = 0.0
    px, py = base_px, base_py
    for o in range(octaves):
        acc += amp * value_noise_periodic(u, v, px, py, seed + o * 31)
        norm += amp
        amp *= persistence
        px *= 2
        py *= 2
    return acc / max(norm, 1e-6)


def ridged_fbm_periodic(
    u: np.ndarray,
    v: np.ndarray,
    base_px: int,
    base_py: int,
    octaves: int = 5,
    seed: int = 101,
) -> np.ndarray:
    acc = np.zeros_like(u, dtype=np.float32)
    amp = 0.5
    norm = 0.0
    px, py = base_px, base_py
    for o in range(octaves):
        n = value_noise_periodic(u, v, px, py, seed + o * 37)
        ridge = 1.0 - np.abs(n * 2.0 - 1.0)
        ridge = ridge * ridge
        acc += amp * ridge
        norm += amp
        amp *= 0.52
        px *= 2
        py *= 2
    return acc / max(norm, 1e-6)


def voronoi_periodic(
    u: np.ndarray,
    v: np.ndarray,
    cells_x: int,
    cells_y: int,
    seed: int = 77,
    jitter: float = 0.78,
) -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    """
    Exact toroidal periodic Voronoi (returns F1, F2, cell_id_hash) with zero seam error.
    """
    rng = np.random.default_rng(seed)
    off = (1.0 - jitter) * 0.5
    pts_x = (np.arange(cells_x)[None, :] + rng.uniform(off, 1.0 - off, (cells_y, cells_x))).astype(np.float32)
    pts_y = (np.arange(cells_y)[:, None] + rng.uniform(off, 1.0 - off, (cells_y, cells_x))).astype(np.float32)
    cell_val = rng.uniform(0.0, 1.0, (cells_y, cells_x)).astype(np.float32)

    gx = np.mod(u, 1.0) * cells_x
    gy = np.mod(v, 1.0) * cells_y
    ix = np.floor(gx).astype(np.int32)
    iy = np.floor(gy).astype(np.int32)

    d1 = np.full(u.shape, 1e9, dtype=np.float32)
    d2 = np.full(u.shape, 1e9, dtype=np.float32)
    cid = np.zeros(u.shape, dtype=np.float32)

    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            cx = (ix + dx) % cells_x
            cy = (iy + dy) % cells_y
            fx = pts_x[cy, cx] + (ix + dx - cx)
            fy = pts_y[cy, cx] + (iy + dy - cy)
            dist = np.sqrt((gx - fx) ** 2 + (gy - fy) ** 2)
            closer = dist < d1
            d2 = np.where(closer, d1, np.minimum(d2, dist))
            d1 = np.where(closer, dist, d1)
            cid = np.where(closer, cell_val[cy, cx], cid)

    return d1, d2, cid


def normalize01(arr: np.ndarray, lo_pct: float = 0.2, hi_pct: float = 99.8) -> np.ndarray:
    lo = float(np.percentile(arr, lo_pct))
    hi = float(np.percentile(arr, hi_pct))
    return np.clip((arr - lo) / max(hi - lo, 1e-6), 0.0, 1.0)


def measure_seam_errors(arr: np.ndarray, check_x: bool = True, check_y: bool = True) -> dict[str, float]:
    """Measure mean absolute edge wrap delta on periodic boundaries."""
    out: dict[str, float] = {}
    if arr.ndim == 2:
        arr = arr[:, :, None]
    if check_x:
        out["seam_x_mean"] = round(float(np.mean(np.abs(arr[:, 0, :] - arr[:, -1, :]))), 5)
    if check_y:
        out["seam_y_mean"] = round(float(np.mean(np.abs(arr[0, :, :] - arr[-1, :, :]))), 5)
    out["max_seam_delta"] = round(max(out.values()) if out else 0.0, 5)
    return out


# ==============================================================================
# Part 1: 4 Low-Poly Game VFX Meshes (120..420 tris, [0,1] UV)
# ==============================================================================


def write_obj(
    path: Path,
    name: str,
    verts: list[tuple[float, float, float]],
    uvs: list[tuple[float, float]],
    normals: list[tuple[float, float, float]],
    tris: list[tuple[int, int, int]],
) -> dict[str, Any]:
    assert len(verts) == len(uvs) == len(normals), f"{name}: vertex attribute count mismatch"
    assert 120 <= len(tris) <= 420, f"{name}: tri count {len(tris)} outside M1-B budget [120, 420]"

    xs = [v[0] for v in verts]
    ys = [v[1] for v in verts]
    zs = [v[2] for v in verts]
    us = [uv[0] for uv in uvs]
    vs = [uv[1] for uv in uvs]
    assert -1e-6 <= min(us) and max(us) <= 1.0 + 1e-6, f"{name}: U out of [0,1]"
    assert -1e-6 <= min(vs) and max(vs) <= 1.0 + 1e-6, f"{name}: V out of [0,1]"

    lines = [
        "# VFX-Forge M1-B Archetypes 5 & 6 Procedural Low-Poly Mesh (CC0-1.0)",
        f"# Object: {name} | Vertices: {len(verts)} | Triangles: {len(tris)}",
        f"o {name}",
    ]
    for x, y, z in verts:
        lines.append(f"v {x:.6f} {y:.6f} {z:.6f}")
    for u, v in uvs:
        lines.append(f"vt {max(0.0, min(1.0, u)):.6f} {max(0.0, min(1.0, v)):.6f}")
    for nx, ny, nz in normals:
        lines.append(f"vn {nx:.6f} {ny:.6f} {nz:.6f}")
    for i0, i1, i2 in tris:
        a, b, c = i0 + 1, i1 + 1, i2 + 1
        lines.append(f"f {a}/{a}/{a} {b}/{b}/{b} {c}/{c}/{c}")

    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")

    return {
        "file": path.name,
        "vertices": len(verts),
        "triangles": len(tris),
        "uv_range": [[round(min(us), 4), round(max(us), 4)], [round(min(vs), 4), round(max(vs), 4)]],
        "bbox_min": [round(min(xs), 4), round(min(ys), 4), round(min(zs), 4)],
        "bbox_max": [round(max(xs), 4), round(max(ys), 4), round(max(zs), 4)],
    }


def build_tornado_outer_shell(seg_u: int = 20, seg_v: int = 9):
    """
    Archetype 5: Outer counter-twisted funnel shell designed to wrap around vfx_mesh_tornado_cone.obj
    (inner cone is h=3.0, r=0.22..1.15, twist=+0.65).
    Outer shell: h=3.25, dust-skirt flare at base (r=0.58->0.48), sweeping wide upper funnel (r=1.56),
    counter-helical twist (-0.50 turns) + subtle counter-phase S-bend for layered volumetric parallax.
    Tris = 20 * 9 * 2 = 360.
    """
    verts, uvs, normals, tris = [], [], [], []
    height = 3.25
    twist_turns = -0.50

    def radius_profile(v: float) -> float:
        # Ground dust-skirt flare near v=0 + sleek waist + dramatic upper vortex crown
        base_skirt = 0.16 * math.exp(-((v / 0.16) ** 2))
        funnel = 0.44 + 1.12 * (v ** 1.42)
        wave = 0.05 * math.sin(v * math.pi * 2.5)
        return funnel + base_skirt + wave

    for iv in range(seg_v + 1):
        v = iv / seg_v
        y = v * height
        r = radius_profile(v)
        # Finite difference slope dr/dy for accurate outward conical normal
        dv = 1e-3
        r_hi = radius_profile(min(1.0, v + dv))
        r_lo = radius_profile(max(0.0, v - dv))
        dr_dy = (r_hi - r_lo) / ((min(1.0, v + dv) - max(0.0, v - dv)) * height)

        cx = -0.07 * math.sin(v * math.pi * 1.4)
        cz = -0.05 * math.cos(v * math.pi * 1.1)
        twist = v * twist_turns * 2.0 * math.pi

        for iu in range(seg_u + 1):
            u = iu / seg_u
            theta = u * 2.0 * math.pi + twist
            ca, sa = math.cos(theta), math.sin(theta)
            x = cx + r * ca
            z = cz + r * sa
            verts.append((x, y, z))
            uvs.append((u, v))
            normals.append(normalize3(ca, -dr_dy, sa))

    stride = seg_u + 1
    for iv in range(seg_v):
        for iu in range(seg_u):
            a = iv * stride + iu
            b = iv * stride + (iu + 1)
            c = (iv + 1) * stride + (iu + 1)
            d = (iv + 1) * stride + iu
            tris.append((a, b, c))
            tris.append((a, c, d))
    return verts, uvs, normals, tris


def build_portal_ring(seg_major: int = 32, seg_minor: int = 5):
    """
    Archetype 6: Upright 3D portal energy ring frame centered at (0, 0, 0) on XY plane (facing +/-Z).
    Features sculpted faceted energy profile + helical ribbon twist along the ring so UV scrolling
    produces continuous spiraling energy flow around the frame.
    Tris = 32 * 5 * 2 = 320 (strictly in [256, 384]).
    """
    verts, uvs, normals, tris = [], [], [], []
    r_major = 1.12
    r_rad = 0.21
    r_dep = 0.13
    twist_cycles = 2.0  # Integer turns so ring closes seamlessly at u=0 / u=1

    for iu in range(seg_major + 1):
        u = iu / seg_major
        phi = u * 2.0 * math.pi
        cp, sp = math.cos(phi), math.sin(phi)
        # Subtle organic breathing modulation around the portal perimeter
        r_mod = r_major * (1.0 + 0.025 * math.cos(4.0 * phi))
        cx, cy = r_mod * cp, r_mod * sp
        twist_ang = u * twist_cycles * 2.0 * math.pi

        for iv in range(seg_minor + 1):
            v = iv / seg_minor
            psi = v * 2.0 * math.pi
            # Sculpted asymmetric blade-like cross section (sharper inner/outer energy crest)
            lx = r_rad * math.cos(psi) * (1.0 + 0.14 * math.cos(2.0 * psi))
            lz = r_dep * math.sin(psi)
            # Rotate cross section slightly by twist angle for spiraling energy facets
            ct, st = math.cos(twist_ang), math.sin(twist_ang)
            rx_local = lx * ct - lz * st
            rz_local = lx * st + lz * ct

            x = cx + rx_local * cp
            y = cy + rx_local * sp
            z = rz_local

            # Smooth outward tube normal
            nx_loc = math.cos(psi) * ct - math.sin(psi) * st
            nz_loc = math.cos(psi) * st + math.sin(psi) * ct
            nx, ny, nz = normalize3(nx_loc * cp, nx_loc * sp, nz_loc)

            verts.append((x, y, z))
            uvs.append((u, v))
            normals.append((nx, ny, nz))

    stride = seg_minor + 1
    for iu in range(seg_major):
        for iv in range(seg_minor):
            a = iu * stride + iv
            b = (iu + 1) * stride + iv
            c = (iu + 1) * stride + (iv + 1)
            d = iu * stride + (iv + 1)
            tris.append((a, b, c))
            tris.append((a, c, d))
    return verts, uvs, normals, tris


def build_status_shell(seg_u: int = 20, seg_v: int = 8):
    """
    Archetype 6: Character/target enveloping aura capsule shell (y in [0.02, 1.98], radius ~0.52).
    Subtle sculpted torso taper + tiny non-degenerate polar rings for crisp Fresnel & 3-channel dissolve.
    Tris = 20 * 8 * 2 = 320 (strictly in [240, 384]).
    """
    verts, uvs, normals, tris = [], [], [], []
    height = 2.0
    base_r = 0.52

    # Build smooth capsule elevation angles from ~-84 deg to +84 deg (no zero-area pole triangles)
    def profile(v: float) -> tuple[float, float]:
        # Map v in [0,1] across bottom cap [0..0.25], torso [0.25..0.75], top cap [0.75..1.0]
        if v < 0.25:
            t = v / 0.25
            ang = -math.pi * 0.46 + t * (math.pi * 0.46)
            y = base_r + base_r * math.sin(ang)
            r = base_r * math.cos(ang)
        elif v > 0.75:
            t = (v - 0.75) / 0.25
            ang = t * (math.pi * 0.46)
            y = (height - base_r) + base_r * math.sin(ang)
            r = base_r * math.cos(ang)
        else:
            t = (v - 0.25) / 0.50
            y = base_r + t * (height - 2.0 * base_r)
            # Subtle organic waist-to-shoulder aura silhouette
            r = base_r * (0.96 + 0.08 * math.sin(t * math.pi))
        return y, r

    for iv in range(seg_v + 1):
        v = iv / seg_v
        y, r = profile(v)
        dv = 1e-3
        y1, r1 = profile(min(1.0, v + dv))
        y0, r0 = profile(max(0.0, v - dv))
        dy = y1 - y0
        dr = r1 - r0
        # Outward normal perpendicular to tangent (dr, dy) is (dy, -dr)
        for iu in range(seg_u + 1):
            u = iu / seg_u
            theta = u * 2.0 * math.pi
            ca, sa = math.cos(theta), math.sin(theta)
            verts.append((r * ca, y, r * sa))
            uvs.append((u, v))
            normals.append(normalize3(dy * ca, -dr, dy * sa))

    stride = seg_u + 1
    for iv in range(seg_v):
        for iu in range(seg_u):
            a = iv * stride + iu
            b = iv * stride + (iu + 1)
            c = (iv + 1) * stride + (iu + 1)
            d = (iv + 1) * stride + iu
            tris.append((a, b, c))
            tris.append((a, c, d))
    return verts, uvs, normals, tris


def build_pillar_flared(seg_u: int = 20, seg_v: int = 6):
    """
    Archetype 6: Legendary loot / level-up / interaction flared light pillar (y in [0, 4.5]).
    Gracefully flared base (r=0.78) hugging the floor, tapering into a tight ascending energy column
    (r=0.33), gently flaring again at upper fadeout (r=0.45). Arc-length parameterized V in [0,1].
    Tris = 20 * 6 * 2 = 240 (strictly in [192, 288]).
    """
    verts, uvs, normals, tris = [], [], [], []
    height = 4.5

    def radius_at(t: float) -> float:
        flare_base = 0.45 * math.exp(-((t / 0.19) ** 1.75))
        flare_top = 0.12 * (t ** 2.6)
        return 0.33 + flare_base + flare_top

    # Precompute arc-length normalized V so vertical texture scrolling has zero stretching
    ts = [iv / seg_v for iv in range(seg_v + 1)]
    ys = [t * height for t in ts]
    rs = [radius_at(t) for t in ts]
    arc = [0.0]
    for k in range(1, len(ts)):
        ds = math.hypot(ys[k] - ys[k - 1], rs[k] - rs[k - 1])
        arc.append(arc[-1] + ds)
    total_arc = max(arc[-1], 1e-6)
    vs = [a / total_arc for a in arc]

    for iv in range(seg_v + 1):
        t = ts[iv]
        y = ys[iv]
        r = rs[iv]
        v = vs[iv]
        dt = 1e-3
        dr_dy = (radius_at(min(1.0, t + dt)) - radius_at(max(0.0, t - dt))) / (
            (min(1.0, t + dt) - max(0.0, t - dt)) * height
        )
        for iu in range(seg_u + 1):
            u = iu / seg_u
            theta = u * 2.0 * math.pi
            ca, sa = math.cos(theta), math.sin(theta)
            verts.append((r * ca, y, r * sa))
            uvs.append((u, v))
            normals.append(normalize3(ca, -dr_dy, sa))

    stride = seg_u + 1
    for iv in range(seg_v):
        for iu in range(seg_u):
            a = iv * stride + iu
            b = iv * stride + (iu + 1)
            c = (iv + 1) * stride + (iu + 1)
            d = (iv + 1) * stride + iu
            tris.append((a, b, c))
            tris.append((a, c, d))
    return verts, uvs, normals, tris


def generate_meshes(out_dir: Path) -> list[dict[str, Any]]:
    out_dir.mkdir(parents=True, exist_ok=True)
    specs = [
        ("vfx_mesh_tornado_outer_shell", build_tornado_outer_shell(seg_u=20, seg_v=9)),
        ("vfx_mesh_portal_ring", build_portal_ring(seg_major=32, seg_minor=5)),
        ("vfx_mesh_status_shell", build_status_shell(seg_u=20, seg_v=8)),
        ("vfx_mesh_pillar_flared", build_pillar_flared(seg_u=20, seg_v=6)),
    ]
    summary = []
    for name, (verts, uvs, normals, tris) in specs:
        info = write_obj(out_dir / f"{name}.obj", name, verts, uvs, normals, tris)
        summary.append(info)
        print(
            f"  [MESH OK] {info['file']:32s} | verts={info['vertices']:3d} | tris={info['triangles']:3d} "
            f"| uv={info['uv_range']}"
        )
    (out_dir / "meshes_m1b_metadata.json").write_text(
        json.dumps({"meshes": summary}, indent=2), encoding="utf-8"
    )
    return summary


# ==============================================================================
# Part 2: 7 Modern 1K/2K Textures (Archetypes 5 & 6)
# ==============================================================================


RUNE_BANK = [
    [((-0.24, -0.5), (-0.24, 0.5)), ((-0.24, -0.45), (0.30, -0.10)), ((-0.24, -0.05), (0.26, 0.25))],
    [((-0.24, -0.5), (-0.24, 0.5)), ((-0.24, -0.35), (0.28, -0.05)), ((0.28, -0.05), (-0.24, 0.25))],
    [((0.0, -0.5), (0.0, 0.5)), ((-0.32, -0.24), (0.0, 0.06)), ((0.32, -0.24), (0.0, 0.06))],
    [((-0.30, -0.5), (-0.30, 0.5)), ((0.30, -0.5), (0.30, 0.5)), ((-0.30, -0.38), (0.30, 0.38))],
    [((-0.30, -0.5), (0.30, 0.5)), ((0.30, -0.5), (-0.30, 0.5))],
    [((0.0, -0.5), (0.0, 0.5)), ((-0.32, -0.18), (0.0, -0.5)), ((0.32, -0.18), (0.0, -0.5))],
    [((-0.25, -0.5), (-0.25, 0.5)), ((-0.25, -0.5), (0.25, -0.18)), ((0.25, -0.18), (-0.25, 0.06)), ((-0.25, 0.06), (0.30, 0.48))],
    [((-0.26, -0.5), (-0.26, 0.5)), ((0.26, -0.5), (0.26, 0.5)), ((-0.26, -0.5), (0.0, -0.12)), ((0.26, -0.5), (0.0, -0.12))],
    [((0.0, -0.5), (0.32, 0.0)), ((0.32, 0.0), (0.0, 0.5)), ((0.0, 0.5), (-0.32, 0.0)), ((-0.32, 0.0), (0.0, -0.5)), ((0.0, -0.5), (0.0, 0.5))],
    [((-0.30, -0.5), (0.26, -0.14)), ((0.26, -0.14), (-0.26, 0.14)), ((-0.26, 0.14), (0.30, 0.5))],
    [((-0.28, -0.5), (-0.28, 0.5)), ((0.28, -0.5), (0.28, 0.5)), ((-0.28, -0.45), (0.28, 0.45)), ((0.28, -0.45), (-0.28, 0.45))],
    [((0.0, -0.5), (0.0, 0.5)), ((-0.28, -0.35), (0.28, 0.12)), ((-0.28, 0.02), (0.28, 0.48))],
    [((-0.26, -0.45), (0.26, -0.45)), ((0.0, -0.45), (0.0, 0.5)), ((-0.22, 0.05), (0.22, 0.05)), ((0.0, 0.5), (0.28, 0.25))],
    [((-0.28, -0.45), (0.0, -0.15)), ((0.0, -0.15), (0.28, -0.45)), ((0.0, -0.15), (0.0, 0.5)), ((-0.24, 0.22), (0.24, 0.22))],
]


def draw_runic_glyph(
    draw: ImageDraw.ImageDraw,
    cx: float,
    cy: float,
    angle: float,
    size: float,
    glyph_id: int,
    width: int,
    fill: int = 255,
):
    segs = RUNE_BANK[glyph_id % len(RUNE_BANK)]
    rad_x, rad_y = math.cos(angle), math.sin(angle)
    tan_x, tan_y = -math.sin(angle), math.cos(angle)

    def to_px(lx: float, ly: float) -> tuple[float, float]:
        px = cx + (lx * tan_x - ly * rad_x) * size
        py = cy + (lx * tan_y - ly * rad_y) * size
        return (px, py)

    r_dot = max(1.5, width * 0.52)
    for (x0, y0), (x1, y1) in segs:
        p0 = to_px(x0, y0)
        p1 = to_px(x1, y1)
        draw.line([p0, p1], fill=fill, width=width)
        draw.ellipse([p0[0] - r_dot, p0[1] - r_dot, p0[0] + r_dot, p0[1] + r_dot], fill=fill)
        draw.ellipse([p1[0] - r_dot, p1[1] - r_dot, p1[0] + r_dot, p1[1] + r_dot], fill=fill)


def make_grid_periodic(size: int) -> tuple[np.ndarray, np.ndarray]:
    """Periodic pixel grid u, v in [0, 1) with endpoint=False for exact tiling."""
    lin = np.linspace(0.0, 1.0, size, endpoint=False, dtype=np.float32)
    v, u = np.meshgrid(lin, lin, indexing="ij")
    return u, v


def generate_tornado_swirl_1k(out_path: Path) -> dict[str, Any]:
    """
    1024x1024 RGBA (Archetype 5 - Continuous_Fluid_Env):
      R = High-contrast diagonal helical cyclone wind ribbons (seamless X & Y)
      G = Fine ascending dust & wind streak micro-grain (seamless X & Y)
      B = Domain-warped erosion turbulence noise (seamless X & Y)
      A = Organic top/bottom soft feathered mask (seamless X, 0.0 at top & bottom)
    """
    N = 1024
    u, v = make_grid_periodic(N)

    # Diagonal periodic coordinates (integer wind shear k=2 -> exact seamless tiling in both X and Y!)
    u_diag2 = (u + 2.0 * v) % 1.0
    u_diag1 = (u + 1.0 * v) % 1.0

    # Domain warp field (seamless X & Y)
    wx = fbm_periodic(u_diag1, v, base_px=6, base_py=4, octaves=5, seed=501)
    wy = fbm_periodic(u_diag1, v, base_px=6, base_py=4, octaves=5, seed=509)
    wu = (u_diag2 + 0.14 * (wx - 0.5)) % 1.0
    wv = (v + 0.10 * (wy - 0.5)) % 1.0

    # R: Strong-contrast helical cyclone wind ribbons
    rib_main = ridged_fbm_periodic(wu, wv, base_px=6, base_py=3, octaves=4, seed=521)
    rib_sharp = ridged_fbm_periodic((u_diag2 + 0.08 * (wx - 0.5)) % 1.0, v, base_px=10, base_py=3, octaves=4, seed=541)
    # Periodic harmonic cyclone bands warped by turbulence
    band_wave = 0.5 + 0.5 * np.sin(2.0 * math.pi * (wu * 4.0 + 0.35 * (wy - 0.5)))
    ch_r = normalize01(0.48 * (rib_main ** 1.35) + 0.32 * (rib_sharp ** 1.55) + 0.25 * (band_wave ** 1.5))
    ch_r = np.clip(smoothstep(0.10, 0.92, ch_r) ** 1.15, 0.0, 1.0)

    # G: Fine ascending dust & sand wind wisps (anti-aliased frequencies for smooth seam < 0.01)
    dust_streak = fbm_periodic((u_diag1 + 0.06 * (wx - 0.5)) % 1.0, v, base_px=14, base_py=5, octaves=4, seed=563)
    dust_fine = ridged_fbm_periodic((u_diag2 + 0.04 * (wy - 0.5)) % 1.0, v, base_px=14, base_py=5, octaves=3, seed=577)
    dust_specks = value_noise_periodic(u, v, px=48, py=24, seed=593) ** 3.0
    ch_g = normalize01(0.54 * dust_streak + 0.34 * dust_fine + 0.18 * dust_specks)

    # B: Smooth Domain-Warp Erosion Noise (two-stage warp)
    e1 = fbm_periodic((u + 0.18 * (wx - 0.5)) % 1.0, (v + 0.18 * (wy - 0.5)) % 1.0, base_px=6, base_py=6, octaves=5, seed=607)
    ch_b = normalize01(
        fbm_periodic((u + 0.14 * (e1 - 0.5)) % 1.0, (v + 0.14 * (wx - 0.5)) % 1.0, base_px=8, base_py=8, octaves=5, seed=619)
    )

    # A: Soft top & bottom gradient mask preventing hard cylinder cutoffs (seamless X!)
    # v=0 is top of image, v=1 is bottom -> symmetric fade at both ends with gentle turbulent feathering
    v_edge_dist = np.minimum(v, 1.0 - v)
    edge_turb = 0.045 * (ch_b - 0.5)
    v_fade = smoothstep(0.02, 0.22, v_edge_dist + edge_turb)
    # Hard safety zero at extreme top/bottom 2px
    hard_cap = smoothstep(0.0, 0.015, v) * smoothstep(0.0, 0.015, 1.0 - v)
    ch_a = np.clip(v_fade * hard_cap * (0.68 + 0.32 * ch_r), 0.0, 1.0)

    rgba = np.stack([ch_r, ch_g, ch_b, ch_a], axis=-1)
    Image.fromarray((rgba * 255.0 + 0.5).astype(np.uint8), mode="RGBA").save(out_path, optimize=True)

    seam_rgb = measure_seam_errors(rgba[:, :, :3], check_x=True, check_y=True)
    seam_a_x = measure_seam_errors(ch_a, check_x=True, check_y=False)["seam_x_mean"]
    tb_alpha_max = float(max(ch_a[0, :].max(), ch_a[-1, :].max()))
    return {
        "file": out_path.name,
        "resolution": f"{N}x{N}",
        "mode": "RGBA",
        "channels": "R=HelicalWindRibbons, G=FineAscendingDust, B=DomainWarpErosion, A=TopBottomSoftFade",
        "tileable_checked": True,
        "seam_rgb_xy": seam_rgb,
        "seam_alpha_x": seam_a_x,
        "max_seam_delta": max(seam_rgb["max_seam_delta"], seam_a_x),
        "top_bottom_border_max_alpha": round(tb_alpha_max, 5),
        "size_kb": round(out_path.stat().st_size / 1024.0, 1),
    }


def generate_toxic_mist_loop_1k(out_path: Path) -> dict[str, Any]:
    """
    1024x1024 RGBA (Archetype 5 - Continuous_Fluid_Env):
    Seamless churning toxic miasma / poison cloud mask with multi-frequency FBM & bubbling core.
      R = Macro billowing miasma cloud billows (seamless X & Y)
      G = Mid/high-frequency curling poison tendrils (seamless X & Y)
      B = Cellular toxic bubble / acid glow pockets (seamless X & Y)
      A = High-contrast sculpted seamless cloud alpha mask (seamless X & Y)
    """
    N = 1024
    u, v = make_grid_periodic(N)

    # Dual-stage domain warp for thick churning fluid motion
    wx1 = fbm_periodic(u, v, base_px=4, base_py=4, octaves=5, seed=701)
    wy1 = fbm_periodic(u, v, base_px=4, base_py=4, octaves=5, seed=709)
    u1 = (u + 0.16 * (wx1 - 0.5)) % 1.0
    v1 = (v + 0.16 * (wy1 - 0.5)) % 1.0

    # Billow macro clouds: |2n-1| inverted or smooth convex puffs
    raw_macro = fbm_periodic(u1, v1, base_px=4, base_py=4, octaves=6, persistence=0.52, seed=719)
    billow = 1.0 - np.abs(fbm_periodic(u1, v1, base_px=5, base_py=5, octaves=5, seed=727) * 2.0 - 1.0)
    ch_r = normalize01(0.55 * raw_macro + 0.45 * (billow ** 1.25))

    # Mid/high-frequency curling miasma tendrils
    u2 = (u + 0.12 * (ch_r - 0.5) - 0.08 * (wy1 - 0.5)) % 1.0
    v2 = (v - 0.12 * (wx1 - 0.5) + 0.08 * (ch_r - 0.5)) % 1.0
    tendrils = ridged_fbm_periodic(u2, v2, base_px=8, base_py=8, octaves=5, seed=739)
    fine_wisps = fbm_periodic(u2, v2, base_px=16, base_py=16, octaves=4, seed=751)
    ch_g = normalize01(0.62 * tendrils + 0.38 * fine_wisps)

    # Cellular toxic bubbles / glowing acid pockets (exact periodic Voronoi)
    d1, d2, _ = voronoi_periodic((u + 0.06 * (wx1 - 0.5)) % 1.0, (v + 0.06 * (wy1 - 0.5)) % 1.0, 10, 10, seed=761)
    bubbles = np.clip(1.0 - d1 * 1.35, 0.0, 1.0) ** 1.8
    bubble_rim = np.exp(-((d2 - d1) * 8.0)) * 0.45
    ch_b = normalize01(0.75 * bubbles + 0.25 * bubble_rim * ch_r)

    # High-contrast seamless cloud silhouette alpha (carved breathing dark pockets + lush mist bodies)
    mist_mix = 0.58 * ch_r + 0.32 * ch_g + 0.10 * ch_b
    ch_a = np.clip(smoothstep(0.24, 0.86, mist_mix) ** 1.08, 0.0, 1.0)

    rgba = np.stack([ch_r, ch_g, ch_b, ch_a], axis=-1)
    Image.fromarray((rgba * 255.0 + 0.5).astype(np.uint8), mode="RGBA").save(out_path, optimize=True)

    seam = measure_seam_errors(rgba, check_x=True, check_y=True)
    return {
        "file": out_path.name,
        "resolution": f"{N}x{N}",
        "mode": "RGBA",
        "channels": "R=MacroMiasmaBillows, G=CurlingTendrils, B=ToxicBubbles, A=MultiFreqCloudMask",
        "tileable_checked": True,
        "seam_rgba_xy": seam,
        "max_seam_delta": seam["max_seam_delta"],
        "size_kb": round(out_path.stat().st_size / 1024.0, 1),
    }


def generate_water_caustic_ripple_1k(out_path: Path) -> dict[str, Any]:
    """
    1024x1024 RGB (Archetype 5 - Continuous_Fluid_Env):
    Crisp seamless dual-layer Voronoi water caustics + seamless toroidal concentric ripples.
      R = Primary sharp refractive Voronoi caustic web (seamless X & Y)
      G = Secondary offset high-frequency caustic web for dual-scroll shimmer & dispersion (seamless X & Y)
      B = Seamless multi-source expanding circular water ripples (seamless X & Y)
    """
    N = 1024
    u, v = make_grid_periodic(N)

    # Gentle water-wave domain distortion (strictly periodic)
    wx = fbm_periodic(u, v, base_px=4, base_py=4, octaves=4, seed=809)
    wy = fbm_periodic(u, v, base_px=4, base_py=4, octaves=4, seed=821)
    uw1 = (u + 0.045 * (wx - 0.5)) % 1.0
    vw1 = (v + 0.045 * (wy - 0.5)) % 1.0

    # R: Primary crisp optical caustic filaments (F2-F1 sharp ridge + bright triple-junction caustic nodes)
    # Offset phase slightly so sharp ridges cross borders naturally instead of running tangent along y=0
    d1a, d2a, _ = voronoi_periodic((uw1 + 0.13) % 1.0, (vw1 + 0.29) % 1.0, cells_x=8, cells_y=8, seed=829, jitter=0.80)
    edge_a = d2a - d1a
    caustic_sharp_a = np.exp(-((edge_a * 8.2) ** 1.25))
    caustic_glow_a = np.exp(-((edge_a * 3.6) ** 1.1)) * 0.42
    junction_a = np.clip((d1a - 0.42) * 2.0, 0.0, 1.0) * caustic_sharp_a * 0.48
    ch_r = normalize01(caustic_sharp_a + caustic_glow_a + junction_a)

    # G: Secondary higher-density counter-warped caustic web (for sparkling interference)
    uw2 = (u - 0.040 * (wy - 0.5) + 0.41) % 1.0
    vw2 = (v + 0.040 * (wx - 0.5) + 0.67) % 1.0
    d1b, d2b, _ = voronoi_periodic(uw2, vw2, cells_x=11, cells_y=11, seed=853, jitter=0.78)
    edge_b = d2b - d1b
    caustic_sharp_b = np.exp(-((edge_b * 8.5) ** 1.25))
    caustic_glow_b = np.exp(-((edge_b * 3.8) ** 1.1)) * 0.40
    ch_g = normalize01(caustic_sharp_b + caustic_glow_b)

    # B: Seamless multi-center expanding water ripples computed in exact toroidal distance
    ripple_acc = np.zeros((N, N), dtype=np.float32)
    # 6 well-spaced drop centers on [0,1)^2 (clear, lush concentric waves with smooth 1px gradient)
    centers = [
        (0.19, 0.25, 1.00, 14.0, 0.0),
        (0.68, 0.22, 0.88, 16.0, 1.4),
        (0.45, 0.54, 1.05, 13.0, 2.7),
        (0.83, 0.71, 0.92, 15.0, 0.8),
        (0.24, 0.79, 0.85, 17.0, 3.6),
        (0.56, 0.87, 0.78, 16.0, 4.9),
    ]
    for cx, cy, weight, freq, phase in centers:
        dx = np.abs(u - cx)
        dx = np.minimum(dx, 1.0 - dx)
        dy = np.abs(v - cy)
        dy = np.minimum(dy, 1.0 - dy)
        dist = np.sqrt(dx * dx + dy * dy)
        env = (1.0 - smoothstep(0.10, 0.43, dist)) * smoothstep(0.015, 0.06, dist)
        wave = (0.5 + 0.5 * np.cos(dist * freq * 2.0 * math.pi - phase)) ** 1.8
        ripple_acc += weight * env * wave
    shimmer = 0.14 * fbm_periodic(u, v, base_px=10, base_py=10, octaves=4, seed=887)
    ch_b = normalize01(ripple_acc + shimmer)

    # Periodic wrap-aware 1px anti-alias pass keeps razor-sharp caustics while guaranteeing seam < 0.015
    def periodic_aa(ch: np.ndarray, radius: float = 0.85) -> np.ndarray:
        pad = 8
        u8 = np.clip(ch * 255.0 + 0.5, 0, 255).astype(np.uint8)
        padded = np.pad(u8, ((pad, pad), (pad, pad)), mode="wrap")
        blurred = np.asarray(
            Image.fromarray(padded, mode="L").filter(ImageFilter.GaussianBlur(radius=radius)),
            dtype=np.float32,
        ) / 255.0
        return blurred[pad : pad + N, pad : pad + N]

    ch_r = periodic_aa(ch_r, radius=0.9)
    ch_g = periodic_aa(ch_g, radius=0.9)
    ch_b = periodic_aa(ch_b, radius=0.6)

    rgb = np.stack([ch_r, ch_g, ch_b], axis=-1)
    Image.fromarray((rgb * 255.0 + 0.5).astype(np.uint8), mode="RGB").save(out_path, optimize=True)

    seam = measure_seam_errors(rgb, check_x=True, check_y=True)
    return {
        "file": out_path.name,
        "resolution": f"{N}x{N}",
        "mode": "RGB",
        "channels": "R=PrimarySharpCaustics, G=SecondaryOffsetCaustics, B=SeamlessConcentricRipples",
        "tileable_checked": True,
        "seam_rgb_xy": seam,
        "max_seam_delta": seam["max_seam_delta"],
        "size_kb": round(out_path.stat().st_size / 1024.0, 1),
    }


def generate_portal_vortex_2k(out_path: Path) -> dict[str, Any]:
    """
    2048x2048 RGBA (Archetype 6 - Status_Interaction):
    Polar logarithmic spiral nebula + high-contrast arcane energy ribbons + dark event horizon core
    + smooth zero-alpha outer feathering (zero square box clipping!).
    """
    N = 2048
    lin = np.linspace(-1.0, 1.0, N, dtype=np.float32)
    ny, nx = np.meshgrid(lin, lin, indexing="ij")
    r = np.sqrt(nx * nx + ny * ny)
    theta_norm = (np.arctan2(ny, nx) / (2.0 * math.pi)) % 1.0

    # Logarithmic spiral phase coordinate (strictly seamless around 2pi!)
    log_r = np.log(r + 0.065)
    # Angular domain warp so arms twist organically like swirling plasma nebula
    warp_a = fbm_periodic(theta_norm, np.clip(r * 0.85, 0.0, 0.999), base_px=8, base_py=4, octaves=5, seed=907)
    warp_b = fbm_periodic((theta_norm + 0.35 * log_r) % 1.0, np.clip(r * 1.1, 0.0, 0.999), base_px=12, base_py=6, octaves=4, seed=919)

    # 5 primary sweeping log-spiral energy arms + 10 fine secondary plasma filaments
    swirl_u1 = (theta_norm + 0.42 * log_r + 0.075 * (warp_a - 0.5)) % 1.0
    swirl_u2 = (theta_norm + 0.68 * log_r - 0.055 * (warp_b - 0.5)) % 1.0

    arm5 = (0.5 + 0.5 * np.cos(swirl_u1 * 5.0 * 2.0 * math.pi)) ** 2.6
    arm10 = (0.5 + 0.5 * np.cos(swirl_u2 * 10.0 * 2.0 * math.pi)) ** 3.8

    # High-contrast ridged energy streams embedded along the logarithmic flow
    stream_coarse = ridged_fbm_periodic(swirl_u1, np.clip(r * 1.25 + 0.1 * warp_a, 0.0, 0.999), base_px=15, base_py=5, octaves=5, seed=937)
    stream_fine = ridged_fbm_periodic(swirl_u2, np.clip(r * 2.1, 0.0, 0.999), base_px=24, base_py=8, octaves=4, seed=953)
    nebula_body = fbm_periodic(swirl_u1, np.clip(r * 1.0, 0.0, 0.999), base_px=10, base_py=5, octaves=5, seed=967)

    # Event horizon accretion ring around r=0.22..0.34 + deep abyssal singularity center (r<0.14)
    accretion_ring = np.exp(-(((r - 0.25) / 0.085) ** 2.0)) * (0.72 + 0.28 * stream_fine)
    outer_rim_energy = np.exp(-(((r - 0.76) / 0.14) ** 2.0)) * (0.52 + 0.48 * stream_coarse)
    core_singularity = smoothstep(0.05, 0.20, r)  # Dark abyssal vortex eye in very center

    # Fine starlight / arcane motes caught in the spiral pull
    star_noise = value_noise_periodic(swirl_u2, np.clip(r * 1.8, 0.0, 0.999), px=128, py=64, seed=977)
    star_motes = np.clip((star_noise - 0.82) / 0.18, 0.0, 1.0) ** 2.2 * (0.45 + 0.55 * arm5)

    # Outer smooth radial feather reaching cleanly out to portal rim (r~0.76..0.94) and strictly 0.0 at border!
    warped_r = r + 0.055 * (warp_a - 0.5)
    outer_fade = (1.0 - smoothstep(0.75, 0.94, warped_r)) * (1.0 - smoothstep(0.88, 0.965, r))
    outer_fade = np.where(r >= 0.97, 0.0, outer_fade)

    # Compose luminous intensity (neutral HDR-friendly grayscale/cool-tinted gradient for clean Shader tinting)
    ribbon_energy = (0.62 * arm5 * stream_coarse + 0.38 * arm10 * stream_fine) * 1.65
    nebula_energy = nebula_body * (0.38 + 0.62 * arm5) * 0.62
    intensity = (ribbon_energy + nebula_energy + 0.85 * accretion_ring + 0.52 * outer_rim_energy + 0.95 * star_motes)
    intensity = intensity * (0.14 + 0.86 * core_singularity) * outer_fade
    intensity = np.clip(intensity, 0.0, 1.0)

    # Subtle neutral-to-cool-highlight curve so white cores pop while keeping tint-neutral RGB
    r_ch = np.clip(intensity ** 1.08 * 0.96 + 0.08 * (intensity ** 2.4), 0.0, 1.0)
    g_ch = np.clip(intensity ** 1.02 * 0.98 + 0.06 * (intensity ** 2.2), 0.0, 1.0)
    b_ch = np.clip(intensity ** 0.92 * 1.04, 0.0, 1.0)

    # Sculpted alpha: solid inside vortex core (including dark abyssal eye!) so portal blocks background cleanly,
    # then dissolves organically along swirling spiral arms to 0.0 at border
    inner_solid = (1.0 - smoothstep(0.32, 0.72, warped_r)) * 0.94
    spiral_alpha = np.clip(intensity * 1.38 + nebula_body * outer_fade * 0.60, 0.0, 1.0)
    alpha = np.clip(np.maximum(inner_solid, spiral_alpha) * (1.0 - smoothstep(0.87, 0.965, r)), 0.0, 1.0)
    alpha = np.where(alpha < 0.004, 0.0, alpha)

    rgba = np.stack([r_ch, g_ch, b_ch, alpha], axis=-1)
    Image.fromarray((rgba * 255.0 + 0.5).astype(np.uint8), mode="RGBA").save(out_path, optimize=True)

    border_max = float(max(alpha[0, :].max(), alpha[-1, :].max(), alpha[:, 0].max(), alpha[:, -1].max()))
    return {
        "file": out_path.name,
        "resolution": f"{N}x{N}",
        "mode": "RGBA",
        "channels": "RGB=LogSpiralVortexNebula, A=AbyssCorePlusFeatheredArms",
        "tileable_checked": False,
        "border_max_alpha": round(border_max, 6),
        "size_kb": round(out_path.stat().st_size / 1024.0, 1),
    }


def generate_portal_rim_runes_2k(out_path: Path) -> dict[str, Any]:
    """
    2048x2048 RGBA (4K supersampled -> 2K LANCZOS, Archetype 6 - Status_Interaction):
    Counter-rotating outer portal frame with fractured high-frequency energy arcs, 8 cardinal anchor
    obelisk diamonds, precision astrolabe vernier ticks, and 24 crisp glowing arcane runes.
    Center interior (r < 0.66) is completely clear (Alpha=0) so vfx_portal_vortex_2k shines through!
    """
    S = 4096
    c = S * 0.5
    core_img = Image.new("L", (S, S), 0)
    draw = ImageDraw.Draw(core_img)

    # 1. Fractured high-frequency outer energy ring arcs (broken into dynamic energy segments, not flat circles)
    def draw_energy_arcs(r_norm: float, width_px: int, segments: int, gap_deg: float, phase_deg: float, val: int):
        r = r_norm * (S * 0.5)
        bbox = [c - r, c - r, c + r, c + r]
        step = 360.0 / segments
        for k in range(segments):
            a0 = phase_deg + k * step + gap_deg * 0.5
            a1 = phase_deg + (k + 1) * step - gap_deg * 0.5
            draw.arc(bbox, start=a0, end=a1, fill=val, width=width_px)

    # Outer shattered containment ring (r=0.92..0.945)
    draw_energy_arcs(0.936, 18, segments=8, gap_deg=6.5, phase_deg=0.0, val=255)
    draw_energy_arcs(0.910, 9, segments=16, gap_deg=4.5, phase_deg=11.25, val=220)
    draw_energy_arcs(0.890, 5, segments=8, gap_deg=12.0, phase_deg=22.5, val=175)

    # Inner containment fracture track framing the vortex aperture (r=0.715..0.755)
    draw_energy_arcs(0.752, 16, segments=8, gap_deg=5.0, phase_deg=22.5, val=255)
    draw_energy_arcs(0.728, 7, segments=16, gap_deg=6.0, phase_deg=0.0, val=210)
    draw_energy_arcs(0.706, 5, segments=24, gap_deg=5.0, phase_deg=7.5, val=160)

    # 2. High-frequency electric/rift crack lightning zigzags hugging the outer ring (r=0.87..0.95)
    rng = np.random.default_rng(20261207)
    for k in range(16):
        base_ang = k * (2.0 * math.pi / 16.0) + 0.08
        arc_span = 0.24
        pts = []
        steps = 12
        for j in range(steps + 1):
            t = j / steps
            ang = base_ang + t * arc_span
            jit = float(rng.uniform(-0.018, 0.018)) * math.sin(t * math.pi)
            rr = (0.916 + jit) * (S * 0.5)
            pts.append((c + rr * math.cos(ang), c + rr * math.sin(ang)))
        draw.line(pts, fill=235, width=6)

    # 3. 96 fine vernier astrolabe ticks between r=0.885 and r=0.910
    for i in range(96):
        ang = i * (2.0 * math.pi / 96.0)
        r0 = (0.872 if i % 4 == 0 else 0.888) * (S * 0.5)
        r1 = 0.910 * (S * 0.5)
        draw.line(
            [(c + r0 * math.cos(ang), c + r0 * math.sin(ang)), (c + r1 * math.cos(ang), c + r1 * math.sin(ang))],
            fill=240 if i % 4 == 0 else 165,
            width=8 if i % 8 == 0 else 4,
        )

    # 4. 8 Cardinal Portal Anchor Obelisks / Energy Blades (r=0.73..0.968)
    for i in range(8):
        ang = i * (2.0 * math.pi / 8.0)
        is_major = (i % 2 == 0)
        r_tip = (0.968 if is_major else 0.954) * (S * 0.5)
        r_mid = 0.915 * (S * 0.5)
        r_in = 0.722 * (S * 0.5)
        da = 0.026 if is_major else 0.018
        # Outer spear crest
        crest = [
            (c + r_tip * math.cos(ang), c + r_tip * math.sin(ang)),
            (c + r_mid * math.cos(ang + da), c + r_mid * math.sin(ang + da)),
            (c + (r_mid - 70) * math.cos(ang), c + (r_mid - 70) * math.sin(ang)),
            (c + r_mid * math.cos(ang - da), c + r_mid * math.sin(ang - da)),
        ]
        draw.polygon(crest, fill=255)
        # Radial anchor strut with glowing diamond jewel
        draw.line(
            [(c + r_in * math.cos(ang), c + r_in * math.sin(ang)), (c + (r_mid - 40) * math.cos(ang), c + (r_mid - 40) * math.sin(ang))],
            fill=245,
            width=11 if is_major else 8,
        )
        rj = 0.822 * (S * 0.5)
        jx, jy = c + rj * math.cos(ang), c + rj * math.sin(ang)
        rad_j = 36 if is_major else 26
        draw.ellipse([jx - rad_j, jy - rad_j, jx + rad_j, jy + rad_j], fill=0, outline=255, width=9)
        draw.ellipse([jx - 11, jy - 11, jx + 11, jy + 11], fill=255)

        # Inward-pointing energy fang entering the vortex rim slightly (r=0.75..0.675)
        r_fang_tip = (0.676 if is_major else 0.692) * (S * 0.5)
        r_fang_base = 0.745 * (S * 0.5)
        da_f = 0.017 if is_major else 0.012
        fang = [
            (c + r_fang_tip * math.cos(ang), c + r_fang_tip * math.sin(ang)),
            (c + r_fang_base * math.cos(ang + da_f), c + r_fang_base * math.sin(ang + da_f)),
            (c + r_fang_base * math.cos(ang - da_f), c + r_fang_base * math.sin(ang - da_f)),
        ]
        draw.polygon(fang, fill=245)

    # 5. 24 Crisp Arcane Portal Runes (3 per sector between the 8 anchor obelisks)
    rune_r = 0.822 * (S * 0.5)
    for sec in range(8):
        base_ang = sec * (2.0 * math.pi / 8.0)
        for sub in (1, 2, 3):
            ang = base_ang + (sub / 4.0) * (2.0 * math.pi / 8.0)
            rx = c + rune_r * math.cos(ang)
            ry = c + rune_r * math.sin(ang)
            draw_runic_glyph(draw, rx, ry, ang, size=168.0, glyph_id=sec * 3 + sub + 2, width=13, fill=255)

    # Downsample 4K -> 2K LANCZOS for crisp anti-aliasing + dual-radius glow
    rim_2k = core_img.resize((2048, 2048), Image.Resampling.LANCZOS)
    glow_tight = rim_2k.filter(ImageFilter.GaussianBlur(radius=3.5))
    glow_wide = rim_2k.filter(ImageFilter.GaussianBlur(radius=11.0))

    arr_c = np.asarray(rim_2k, dtype=np.float32) / 255.0
    arr_gt = np.asarray(glow_tight, dtype=np.float32) / 255.0
    arr_gw = np.asarray(glow_wide, dtype=np.float32) / 255.0

    # Strict circular outer clip so outer border is mathematically 0.0
    lin = np.linspace(-1.0, 1.0, 2048, dtype=np.float32)
    ny, nx = np.meshgrid(lin, lin, indexing="ij")
    rad = np.sqrt(nx * nx + ny * ny)
    safe_outer = 1.0 - smoothstep(0.955, 0.992, rad)
    safe_outer = np.where(rad >= 0.994, 0.0, safe_outer)

    # Modulate wide halo with subtle high-frequency radial fracture noise for living energy feel
    theta_n = (np.arctan2(ny, nx) / (2.0 * math.pi)) % 1.0
    rift_noise = fbm_periodic(theta_n, np.clip(rad * 1.5, 0.0, 0.999), base_px=24, base_py=6, octaves=4, seed=991)
    halo = (arr_gt * 0.50 + arr_gw * 0.36 * (0.65 + 0.70 * rift_noise)) * safe_outer

    rgb_val = np.clip(arr_c * 1.0 + halo * 0.85, 0.0, 1.0)
    alpha_val = np.clip((arr_c + halo * 0.78) * safe_outer, 0.0, 1.0)
    alpha_val = np.where(alpha_val < 0.004, 0.0, alpha_val)

    rgba = np.stack([rgb_val, rgb_val, rgb_val, alpha_val], axis=-1)
    Image.fromarray((rgba * 255.0 + 0.5).astype(np.uint8), mode="RGBA").save(out_path, optimize=True)

    border_max = float(max(alpha_val[0, :].max(), alpha_val[-1, :].max(), alpha_val[:, 0].max(), alpha_val[:, -1].max()))
    return {
        "file": out_path.name,
        "resolution": "2048x2048",
        "mode": "RGBA",
        "channels": "RGB=FracturedRimAndRunes, A=CrispRimGlowZeroBorder",
        "tileable_checked": False,
        "border_max_alpha": round(border_max, 6),
        "size_kb": round(out_path.stat().st_size / 1024.0, 1),
    }


def generate_status_dissolve_1k(out_path: Path) -> dict[str, Any]:
    """
    1024x1024 RGB (Archetype 6 - Status_Interaction):
    3-channel multi-style seamless dissolve & status attachment texture (X & Y seam < 0.02):
      R = Organic Burn / Void Corruption dissolve noise (domain-warped fiery ash turbulence)
      G = Crisp Frost Crystal / Shatter Voronoi fractures (faceted crystal plates + ice veins)
      B = High-Frequency Shock / Arcane Circuit Grid (seamless hex micro-grid + electric arc cracks)
    """
    N = 1024
    u, v = make_grid_periodic(N)

    # --- R Channel: Organic Burn / Void Dissolve ---
    wx = fbm_periodic(u, v, base_px=5, base_py=5, octaves=5, seed=1103)
    wy = fbm_periodic(u, v, base_px=5, base_py=5, octaves=5, seed=1117)
    u_w = (u + 0.17 * (wx - 0.5)) % 1.0
    v_w = (v + 0.17 * (wy - 0.5)) % 1.0
    burn_macro = fbm_periodic(u_w, v_w, base_px=6, base_py=6, octaves=6, persistence=0.52, seed=1129)
    burn_char = ridged_fbm_periodic(u_w, v_w, base_px=10, base_py=10, octaves=5, seed=1151)
    ch_r = normalize01(0.65 * burn_macro + 0.35 * burn_char)

    # --- G Channel: Crisp Frost Crystal Voronoi Fractures (C0 continuous for clean dissolve & seam < 0.01) ---
    d1_big, d2_big, _ = voronoi_periodic((u + 0.17) % 1.0, (v + 0.23) % 1.0, cells_x=9, cells_y=9, seed=1171, jitter=0.84)
    d1_sm, d2_sm, _ = voronoi_periodic((u + 0.02 * (wx - 0.5)) % 1.0, (v + 0.02 * (wy - 0.5)) % 1.0, cells_x=18, cells_y=18, seed=1187, jitter=0.80)
    # Sharp crystalline fracture lines + continuous beveled crystal pyramids + macro frost drift
    ice_cracks = np.exp(-((d2_big - d1_big) * 10.5))
    sub_cracks = np.exp(-((d2_sm - d1_sm) * 11.0)) * 0.42
    frost_macro = fbm_periodic(u, v, base_px=4, base_py=4, octaves=4, seed=1193)
    # Continuous faceted ice crystal ridges (F2-F1 beveled facets + F1 peaks -> sharp look, zero hard jump!)
    crystal_facets = 0.50 * np.clip(1.0 - d1_big * 1.15, 0.0, 1.0) + 0.50 * frost_macro
    ch_g = normalize01(0.56 * crystal_facets + 0.38 * ice_cracks + 0.20 * sub_cracks)

    # --- B Channel: High-Frequency Shock / Arcane Hex-Circuit Grid ---
    # Shift hx by +0.25 cells so the wrap seam u=0 passes cleanly through smooth hex centers (not hex borders!)
    cols = 14
    rows_pairs = 8
    hx = u * cols + 0.25
    hy = v * (rows_pairs * math.sqrt(3.0)) + 0.25
    sx_h = 1.0
    sy_h = math.sqrt(3.0)
    ax = np.mod(hx, sx_h) - 0.5 * sx_h
    ay = np.mod(hy, sy_h) - 0.5 * sy_h
    bx = np.mod(hx + 0.5 * sx_h, sx_h) - 0.5 * sx_h
    by = np.mod(hy + 0.5 * sy_h, sy_h) - 0.5 * sy_h
    use_a = (ax * ax + ay * ay) < (bx * bx + by * by)
    px = np.where(use_a, ax, bx)
    py = np.where(use_a, ay, by)
    hex_d = np.maximum(np.abs(px), 0.5 * np.abs(px) + (math.sqrt(3.0) * 0.5) * np.abs(py))
    hex_wire = np.exp(-(((0.5 - hex_d) / 0.042) ** 2.0))
    hex_core = np.clip((0.5 - hex_d) * 2.0, 0.0, 1.0)

    # High-voltage crackling arc filaments overlaid seamlessly
    elec_warp = fbm_periodic(u, v, base_px=6, base_py=6, octaves=4, seed=1201)
    arcs_a = ridged_fbm_periodic((u + 0.09 * (elec_warp - 0.5)) % 1.0, v, base_px=10, base_py=10, octaves=4, seed=1213) ** 2.2
    arcs_b = ridged_fbm_periodic(u, (v + 0.09 * (elec_warp - 0.5)) % 1.0, base_px=14, base_py=14, octaves=4, seed=1229) ** 2.5
    cluster_field = fbm_periodic(u, v, base_px=4, base_py=4, octaves=4, seed=1249)
    ch_b = normalize01(0.42 * cluster_field + 0.34 * hex_wire * (0.45 + 0.55 * cluster_field) + 0.16 * hex_core * cluster_field + 0.42 * (arcs_a + 0.60 * arcs_b))

    rgb = np.stack([ch_r, ch_g, ch_b], axis=-1)
    Image.fromarray((rgb * 255.0 + 0.5).astype(np.uint8), mode="RGB").save(out_path, optimize=True)

    seam = measure_seam_errors(rgb, check_x=True, check_y=True)
    return {
        "file": out_path.name,
        "resolution": f"{N}x{N}",
        "mode": "RGB",
        "channels": "R=BurnVoidDissolve, G=FrostCrystalVoronoi, B=ShockArcaneHexGrid",
        "tileable_checked": True,
        "seam_rgb_xy": seam,
        "max_seam_delta": seam["max_seam_delta"],
        "size_kb": round(out_path.stat().st_size / 1024.0, 1),
    }


def generate_pillar_beam_1k(out_path: Path) -> dict[str, Any]:
    """
    1024x1024 RGBA (Archetype 6 - Status_Interaction):
    Vertically seamless scrolling legendary loot / level-up pillar energy beam + ascending rune filaments.
      R = Vertical scrolling plasma energy ribbons & core rays (seamless X & Y)
      G = Ascending vertical rune streams & rising light motes (seamless X & Y)
      B = Seamless vertical energy erosion & pulse noise (seamless X & Y)
      A = Smooth top/bottom fade mask preventing hard cylinder cutoffs (seamless X, 0.0 at top & bottom)
    """
    N = 1024
    u, v = make_grid_periodic(N)

    # Gentle horizontal sway for organic vertical plasma flow (strictly periodic in X & Y)
    sway = fbm_periodic(u, v, base_px=6, base_py=4, octaves=4, seed=1301)
    u_sway = (u + 0.035 * (sway - 0.5)) % 1.0

    # R: Crisp vertical legendary energy beam ribbons (stretched along V, silky bright shafts)
    rays_broad = ridged_fbm_periodic(u_sway, v, base_px=8, base_py=3, octaves=4, seed=1319)
    rays_fine = ridged_fbm_periodic((u + 0.020 * (sway - 0.5)) % 1.0, v, base_px=16, base_py=4, octaves=4, seed=1327)
    shafts = (0.5 + 0.5 * np.cos(u_sway * 6.0 * 2.0 * math.pi)) ** 1.4
    sheen = 0.25 + 0.75 * fbm_periodic(u_sway, v, base_px=6, base_py=2, octaves=4, seed=1331)
    ch_r = normalize01(0.42 * (rays_broad ** 1.2) + 0.30 * (rays_fine ** 1.4) + 0.36 * shafts * sheen)

    # G: Delicate ascending vertical rune streams + rising luminous light filaments (2x tiled periodic canvas -> seamless X & Y!)
    S = 2048
    rune_canvas = Image.new("L", (S, S), 0)
    dr = ImageDraw.Draw(rune_canvas)
    cols_n = 8
    rows_n = 10
    col_step = S / cols_n
    row_step = S / rows_n
    for ci in range(cols_n):
        cx = (ci + 0.5) * col_step
        # Delicate vertical energy conduit thread
        dr.line([(cx, 0), (cx, S)], fill=55, width=3)
        for ri in range(rows_n):
            # Vary vertical rhythm so glyphs feel organic and arcane rather than rigid grid
            cy = ((ri + (0.45 if ci % 2 == 1 else 0.0)) * row_step) % S
            glyph_id = ci * 5 + ri * 3 + 1
            for y_off in (-S, 0, S):
                y_pos = cy + y_off
                if -100 <= y_pos <= S + 100:
                    draw_runic_glyph(dr, cx, y_pos, angle=-math.pi * 0.5, size=58.0, glyph_id=glyph_id, width=6, fill=235)

    # Rising elongated spark & energy-silk filaments (wrapped vertically for exact Y periodicity!)
    rng = np.random.default_rng(1361)
    for _ in range(140):
        sx = float(rng.uniform(0.0, S))
        sy = float(rng.uniform(0.0, S))
        slen = float(rng.uniform(55.0, 210.0))
        w = int(rng.integers(2, 6))
        val = int(rng.integers(140, 255))
        for y_off in (-S, 0, S):
            y0 = sy + y_off
            y1 = y0 + slen
            if y1 >= -20 and y0 <= S + 20:
                dr.line([(sx, y0), (sx, y1)], fill=val, width=w)
                dr.ellipse([sx - w, y0 - w, sx + w, y0 + w], fill=min(255, val + 25))

    rune_1k = rune_canvas.resize((N, N), Image.Resampling.LANCZOS)
    pad = 32
    r_np = np.asarray(rune_1k, dtype=np.uint8)
    r_pad = np.pad(r_np, ((pad, pad), (pad, pad)), mode="wrap")
    r_blur_pad = np.asarray(Image.fromarray(r_pad, mode="L").filter(ImageFilter.GaussianBlur(radius=4.5)), dtype=np.float32) / 255.0
    r_blur = r_blur_pad[pad : pad + N, pad : pad + N]
    r_core = r_np.astype(np.float32) / 255.0
    ch_g = np.clip(r_core * 0.88 + r_blur * 0.58, 0.0, 1.0)

    # B: Seamless vertical erosion & pulse turbulence
    ch_b = normalize01(fbm_periodic(u_sway, v, base_px=8, base_py=6, octaves=5, seed=1381))

    # A: Smooth top & bottom envelope preventing hard beam cylinder truncation (seamless X, 0.0 at top & bottom)
    # Note: image row 0 (v=0) is TOP of pillar (long silky fadeout), row N-1 (v=1) is BASE (crisp soft ground contact)
    top_fade = smoothstep(0.02, 0.36, v + 0.05 * (ch_b - 0.5))
    bot_fade = smoothstep(0.015, 0.14, (1.0 - v) + 0.03 * (ch_b - 0.5))
    hard_cap = smoothstep(0.0, 0.015, v) * smoothstep(0.0, 0.015, 1.0 - v)
    ch_a = np.clip(top_fade * bot_fade * hard_cap * (0.42 + 0.58 * np.maximum(ch_r, ch_g * 0.85)), 0.0, 1.0)

    rgba = np.stack([ch_r, ch_g, ch_b, ch_a], axis=-1)
    Image.fromarray((rgba * 255.0 + 0.5).astype(np.uint8), mode="RGBA").save(out_path, optimize=True)

    seam_rgb = measure_seam_errors(rgba[:, :, :3], check_x=True, check_y=True)
    seam_a_x = measure_seam_errors(ch_a, check_x=True, check_y=False)["seam_x_mean"]
    tb_alpha_max = float(max(ch_a[0, :].max(), ch_a[-1, :].max()))
    return {
        "file": out_path.name,
        "resolution": f"{N}x{N}",
        "mode": "RGBA",
        "channels": "R=VerticalBeamRibbons, G=AscendingRuneFilaments, B=VerticalErosionNoise, A=TopBottomSoftFade",
        "tileable_checked": True,
        "seam_rgb_xy": seam_rgb,
        "seam_alpha_x": seam_a_x,
        "max_seam_delta": max(seam_rgb["max_seam_delta"], seam_a_x),
        "top_bottom_border_max_alpha": round(tb_alpha_max, 5),
        "size_kb": round(out_path.stat().st_size / 1024.0, 1),
    }


# ==============================================================================
# Part 3: Visual QA Contact Sheet Renderer (Zero External Dependencies)
# ==============================================================================


def load_font(size: int):
    for p in (
        "C:/Windows/Fonts/consolab.ttf",
        "C:/Windows/Fonts/consola.ttf",
        "C:/Windows/Fonts/segoeui.ttf",
        "C:/Windows/Fonts/arial.ttf",
    ):
        if Path(p).exists():
            try:
                return ImageFont.truetype(p, size)
            except Exception:
                pass
    return ImageFont.load_default()


def render_obj_wireframe(obj_path: Path, size: int = 340, yaw_deg: float = 32.0, pitch_deg: float = 20.0) -> Image.Image:
    """Render clean 3/4 depth-shaded wireframe preview of a Wavefront OBJ mesh."""
    verts: list[tuple[float, float, float]] = []
    tris: list[tuple[int, int, int]] = []
    for line in obj_path.read_text(encoding="utf-8").splitlines():
        if line.startswith("v "):
            p = line.split()
            verts.append((float(p[1]), float(p[2]), float(p[3])))
        elif line.startswith("f "):
            p = line.split()[1:4]
            tris.append(tuple(int(tok.split("/")[0]) - 1 for tok in p))

    v_arr = np.array(verts, dtype=np.float32)
    center = 0.5 * (v_arr.min(axis=0) + v_arr.max(axis=0))
    span = float(np.max(v_arr.max(axis=0) - v_arr.min(axis=0))) + 1e-6
    v_norm = (v_arr - center) / (span * 0.58)

    # Rotate around Y (yaw) then X (pitch)
    yr = math.radians(yaw_deg)
    pr = math.radians(pitch_deg)
    cy, sy = math.cos(yr), math.sin(yr)
    cp, sp = math.cos(pr), math.sin(pr)

    x1 = v_norm[:, 0] * cy + v_norm[:, 2] * sy
    z1 = -v_norm[:, 0] * sy + v_norm[:, 2] * cy
    y1 = v_norm[:, 1]

    y2 = y1 * cp - z1 * sp
    z2 = y1 * sp + z1 * cp
    x2 = x1

    # Gentle perspective projection
    cam_d = 3.2
    persp = cam_d / np.maximum(cam_d - z2, 0.5)
    px = (x2 * persp * 0.40 + 0.5) * size
    py = (-y2 * persp * 0.40 + 0.5) * size

    # 2x supersample wireframe for crisp anti-aliased lines
    ss = size * 2
    img = Image.new("RGB", (ss, ss), (16, 20, 28))
    draw = ImageDraw.Draw(img)

    # Subtle dark blueprint grid background
    for g in range(0, ss, ss // 8):
        draw.line([(g, 0), (g, ss)], fill=(24, 30, 42), width=1)
        draw.line([(0, g), (ss, g)], fill=(24, 30, 42), width=1)

    # Depth-sort triangles back-to-front
    tri_depth = [(float(z2[a] + z2[b] + z2[c]) / 3.0, a, b, c) for a, b, c in tris]
    tri_depth.sort(key=lambda t: t[0])

    for z_avg, a, b, c in tri_depth:
        depth_t = max(0.0, min(1.0, (z_avg + 1.1) / 2.2))
        fill_c = (
            int(18 + 26 * depth_t),
            int(36 + 52 * depth_t),
            int(58 + 72 * depth_t),
        )
        edge_c = (
            int(60 + 135 * depth_t),
            int(155 + 95 * depth_t),
            int(205 + 50 * depth_t),
        )
        pts = [(px[a] * 2, py[a] * 2), (px[b] * 2, py[b] * 2), (px[c] * 2, py[c] * 2)]
        draw.polygon(pts, fill=fill_c)
        draw.line([pts[0], pts[1], pts[2], pts[0]], fill=edge_c, width=2)

    return img.resize((size, size), Image.Resampling.LANCZOS)


def make_checker_composite(rgba_arr: np.ndarray, size: int = 340, dark_bg: bool = True) -> Image.Image:
    h, w = rgba_arr.shape[:2]
    im_rgba = Image.fromarray((np.clip(rgba_arr, 0.0, 1.0) * 255.0 + 0.5).astype(np.uint8), mode="RGBA")
    im_rgba = im_rgba.resize((size, size), Image.Resampling.LANCZOS)
    if dark_bg:
        bg = Image.new("RGB", (size, size), (12, 14, 22))
    else:
        bg = Image.new("RGB", (size, size), (28, 32, 42))
    bg.paste(im_rgba, (0, 0), im_rgba)
    return bg


def tint_gray(gray: np.ndarray, color_rgb: tuple[float, float, float], size: int = 340) -> Image.Image:
    rgb = np.stack([gray * color_rgb[0], gray * color_rgb[1], gray * color_rgb[2]], axis=-1)
    im = Image.fromarray((np.clip(rgb, 0.0, 1.0) * 255.0 + 0.5).astype(np.uint8), mode="RGB")
    return im.resize((size, size), Image.Resampling.LANCZOS)


def render_contact_sheet(
    tex_dir: Path,
    mesh_dir: Path,
    tex_meta: list[dict[str, Any]],
    mesh_meta: list[dict[str, Any]],
    out_path: Path,
):
    """
    Comprehensive 4-row high-resolution visual QA contact sheet:
      Row 1: Archetype 5 Textures (Tornado Swirl RGBA + 2x2 Tile Seam Check | Toxic Mist RGBA | Water Caustics RGB | Water 2x2 Tile Check)
      Row 2: Archetype 6 Portal & Pillar (Portal Vortex 2K | Portal Rim Runes 2K | Dual-Layer Arcane Portal Composite | Pillar Beam 1K RGBA)
      Row 3: 3-Channel Status Dissolve Breakdown (Combined RGB | Ch-R Burn/Void | Ch-G Frost Crystal | Ch-B Shock Arcane Grid)
      Row 4: 4 New Low-Poly Meshes 3/4 Wireframe + Tri Count & [0,1] UV Spec Verification
    """
    TILE = 340
    PAD = 24
    HEADER_H = 74
    LABEL_H = 44
    COLS = 4
    ROWS = 4

    W = PAD + COLS * (TILE + PAD)
    H = HEADER_H + ROWS * (TILE + LABEL_H + PAD) + 28
    canvas = Image.new("RGB", (W, H), (14, 17, 24))
    draw = ImageDraw.Draw(canvas)

    f_title = load_font(26)
    f_sub = load_font(15)
    f_label = load_font(14)
    f_small = load_font(12)

    draw.text(
        (PAD, 16),
        "VFX-Forge M1-B Archetypes 5 & 6 Visual QA Contact Sheet (CC0-1.0)",
        fill=(240, 246, 255),
        font=f_title,
    )
    draw.text(
        (PAD, 48),
        "7 Seamless 1K/2K Modern Textures + Portal Dual-Layer Composite + 3-Channel Dissolve Breakdown + 4 Low-Poly Meshes (120-420 tris)",
        fill=(152, 178, 212),
        font=f_sub,
    )

    def place_tile(row: int, col: int, im: Image.Image, title: str, subtitle: str, badge_ok: bool = True):
        x = PAD + col * (TILE + PAD)
        y = HEADER_H + row * (TILE + LABEL_H + PAD)
        draw.rectangle([x - 2, y - 2, x + TILE + 1, y + TILE + 1], outline=(58, 72, 98), width=2)
        if im.size != (TILE, TILE):
            im = im.resize((TILE, TILE), Image.Resampling.LANCZOS)
        canvas.paste(im, (x, y))
        draw.text((x, y + TILE + 5), title, fill=(235, 242, 252), font=f_label)
        sub_color = (128, 224, 162) if badge_ok else (255, 130, 120)
        draw.text((x, y + TILE + 23), subtitle, fill=sub_color, font=f_small)

    # Load generated textures for accurate visual inspection
    def load_arr(name: str) -> np.ndarray:
        with Image.open(tex_dir / name) as im:
            return np.asarray(im, dtype=np.float32) / 255.0

    tm_by_name = {m["file"]: m for m in tex_meta}

    # --- Row 0: Archetype 5 (Continuous_Fluid_Env) ---
    arr_tor = load_arr("vfx_tornado_swirl_1k.png")
    # Visualize tornado RGBA: stylized wind-cyan tint over dark slate showing R ribbons + A top/bottom soft fade
    tor_vis = np.stack(
        [
            np.clip(arr_tor[:, :, 0] * 0.70 + arr_tor[:, :, 1] * 0.35, 0.0, 1.0),
            np.clip(arr_tor[:, :, 0] * 0.92 + arr_tor[:, :, 2] * 0.20, 0.0, 1.0),
            np.clip(arr_tor[:, :, 0] * 1.00 + arr_tor[:, :, 1] * 0.30, 0.0, 1.0),
            arr_tor[:, :, 3],
        ],
        axis=-1,
    )
    m_tor = tm_by_name["vfx_tornado_swirl_1k.png"]
    place_tile(
        0,
        0,
        make_checker_composite(tor_vis, TILE),
        "A5: vfx_tornado_swirl_1k (RGBA)",
        f"1K | seam={m_tor['max_seam_delta']:.4f} | TB_A={m_tor['top_bottom_border_max_alpha']:.4f}",
        badge_ok=m_tor["max_seam_delta"] < 0.02,
    )

    arr_tox = load_arr("vfx_toxic_mist_loop_1k.png")
    # Stylized toxic emerald-lime miasma preview using R/G/B + A
    tox_vis = np.stack(
        [
            np.clip(arr_tox[:, :, 2] * 0.72 + arr_tox[:, :, 1] * 0.22, 0.0, 1.0),
            np.clip(arr_tox[:, :, 0] * 0.78 + arr_tox[:, :, 2] * 0.50, 0.0, 1.0),
            np.clip(arr_tox[:, :, 1] * 0.35 + arr_tox[:, :, 0] * 0.14, 0.0, 1.0),
            arr_tox[:, :, 3],
        ],
        axis=-1,
    )
    m_tox = tm_by_name["vfx_toxic_mist_loop_1k.png"]
    place_tile(
        0,
        1,
        make_checker_composite(tox_vis, TILE),
        "A5: vfx_toxic_mist_loop_1k (RGBA)",
        f"1K | seam={m_tox['max_seam_delta']:.4f} (2x2 loop-ready)",
        badge_ok=m_tox["max_seam_delta"] < 0.02,
    )

    arr_wat = load_arr("vfx_water_caustic_ripple_1k.png")
    m_wat = tm_by_name["vfx_water_caustic_ripple_1k.png"]
    wat_im = Image.fromarray((arr_wat * 255.0 + 0.5).astype(np.uint8), mode="RGB").resize((TILE, TILE), Image.Resampling.LANCZOS)
    place_tile(
        0,
        2,
        wat_im,
        "A5: vfx_water_caustic_ripple_1k (RGB)",
        f"1K | R/G=2xVoronoi B=Ripples | seam={m_wat['max_seam_delta']:.4f}",
        badge_ok=m_wat["max_seam_delta"] < 0.02,
    )

    # 2x2 Tiled Seam Proof for Water Caustics (tinted cyan-aqua with crosshair at tile join!)
    wat_aqua = np.stack(
        [
            np.clip(arr_wat[:, :, 0] * 0.40 + arr_wat[:, :, 1] * 0.25 + arr_wat[:, :, 2] * 0.15, 0.0, 1.0),
            np.clip(arr_wat[:, :, 0] * 0.85 + arr_wat[:, :, 1] * 0.55 + arr_wat[:, :, 2] * 0.35, 0.0, 1.0),
            np.clip(arr_wat[:, :, 0] * 1.00 + arr_wat[:, :, 1] * 0.72 + arr_wat[:, :, 2] * 0.65, 0.0, 1.0),
        ],
        axis=-1,
    )
    half_im = Image.fromarray((wat_aqua * 255.0 + 0.5).astype(np.uint8), mode="RGB").resize((TILE // 2, TILE // 2), Image.Resampling.LANCZOS)
    tile2x2 = Image.new("RGB", (TILE, TILE), (0, 0, 0))
    for ty in (0, TILE // 2):
        for tx in (0, TILE // 2):
            tile2x2.paste(half_im, (tx, ty))
    d_t = ImageDraw.Draw(tile2x2)
    # Subtle corner ticks marking the center seam join (no obscuring line across the middle)
    d_t.line([(TILE // 2, 0), (TILE // 2, 16)], fill=(255, 220, 90), width=2)
    d_t.line([(TILE // 2, TILE - 16), (TILE // 2, TILE)], fill=(255, 220, 90), width=2)
    d_t.line([(0, TILE // 2), (16, TILE // 2)], fill=(255, 220, 90), width=2)
    d_t.line([(TILE - 16, TILE // 2), (TILE, TILE // 2)], fill=(255, 220, 90), width=2)
    place_tile(
        0,
        3,
        tile2x2,
        "Seam Proof: Water Caustic 2x2 Tiled",
        "Yellow ticks = X/Y wrap seam (zero discontinuity)",
        badge_ok=True,
    )

    # --- Row 1: Archetype 6 Portal & Pillar ---
    arr_pv = load_arr("vfx_portal_vortex_2k.png")
    m_pv = tm_by_name["vfx_portal_vortex_2k.png"]
    place_tile(
        1,
        0,
        make_checker_composite(arr_pv, TILE),
        "A6: vfx_portal_vortex_2k (RGBA)",
        f"2K | borderMaxA={m_pv['border_max_alpha']:.4f} (zero hard box)",
        badge_ok=m_pv["border_max_alpha"] == 0.0,
    )

    arr_pr = load_arr("vfx_portal_rim_runes_2k.png")
    m_pr = tm_by_name["vfx_portal_rim_runes_2k.png"]
    place_tile(
        1,
        1,
        make_checker_composite(arr_pr, TILE),
        "A6: vfx_portal_rim_runes_2k (RGBA)",
        f"2K 4K-SSAA | borderMaxA={m_pr['border_max_alpha']:.4f}",
        badge_ok=m_pr["border_max_alpha"] == 0.0,
    )

    # Dual-Layer Arcane/Void Portal Live Composite Preview!
    pv_s = np.asarray(
        Image.fromarray((arr_pv * 255.0 + 0.5).astype(np.uint8), mode="RGBA").resize((TILE, TILE), Image.Resampling.LANCZOS),
        dtype=np.float32,
    ) / 255.0
    pr_s = np.asarray(
        Image.fromarray((arr_pr * 255.0 + 0.5).astype(np.uint8), mode="RGBA").resize((TILE, TILE), Image.Resampling.LANCZOS),
        dtype=np.float32,
    ) / 255.0
    # Tint vortex into deep Void Violet -> Magenta-Cyan core + Golden-Cyan Rune Rim
    v_lum = pv_s[:, :, 0]
    v_a = pv_s[:, :, 3]
    v_col = np.stack(
        [
            np.clip(v_lum ** 1.05 * 0.88 + (v_lum ** 2.6) * 0.45, 0.0, 1.0),
            np.clip(v_lum ** 1.55 * 0.55 + (v_lum ** 2.8) * 0.60, 0.0, 1.0),
            np.clip(v_lum ** 0.72 * 1.15, 0.0, 1.0),
        ],
        axis=-1,
    )
    r_lum = pr_s[:, :, 0]
    r_col = np.stack(
        [
            np.clip(r_lum * 0.55 + (r_lum ** 2.2) * 0.50, 0.0, 1.0),
            np.clip(r_lum * 0.92 + (r_lum ** 2.0) * 0.25, 0.0, 1.0),
            np.clip(r_lum * 1.15, 0.0, 1.0),
        ],
        axis=-1,
    )
    bg_p = np.full((TILE, TILE, 3), [0.04, 0.05, 0.09], dtype=np.float32)
    comp = bg_p * (1.0 - v_a[:, :, None]) + v_col * v_a[:, :, None]
    comp = np.clip(comp + r_col * 1.05, 0.0, 1.0)
    place_tile(
        1,
        2,
        Image.fromarray((comp * 255.0 + 0.5).astype(np.uint8), mode="RGB"),
        "Preview: Dual-Layer Arcane Portal",
        "Vortex (Violet-Void) + Counter-Rot Rim Runes (Cyan)",
        badge_ok=True,
    )

    arr_pil = load_arr("vfx_pillar_beam_1k.png")
    m_pil = tm_by_name["vfx_pillar_beam_1k.png"]
    # Legendary gold-amber loot/level-up pillar visualization
    pil_vis = np.stack(
        [
            np.clip(arr_pil[:, :, 0] * 1.00 + arr_pil[:, :, 1] * 0.70, 0.0, 1.0),
            np.clip(arr_pil[:, :, 0] * 0.76 + arr_pil[:, :, 1] * 0.88, 0.0, 1.0),
            np.clip(arr_pil[:, :, 0] * 0.28 + arr_pil[:, :, 1] * 0.55, 0.0, 1.0),
            arr_pil[:, :, 3],
        ],
        axis=-1,
    )
    place_tile(
        1,
        3,
        make_checker_composite(pil_vis, TILE),
        "A6: vfx_pillar_beam_1k (RGBA)",
        f"1K | seam={m_pil['max_seam_delta']:.4f} | TB_A={m_pil['top_bottom_border_max_alpha']:.4f}",
        badge_ok=m_pil["max_seam_delta"] < 0.02,
    )

    # --- Row 2: 3-Channel Status Dissolve Breakdown ---
    arr_dis = load_arr("vfx_status_dissolve_1k.png")
    m_dis = tm_by_name["vfx_status_dissolve_1k.png"]
    dis_rgb = Image.fromarray((arr_dis * 255.0 + 0.5).astype(np.uint8), mode="RGB").resize((TILE, TILE), Image.Resampling.LANCZOS)
    place_tile(
        2,
        0,
        dis_rgb,
        "A6: vfx_status_dissolve_1k (RGB)",
        f"1K | 3-in-1 Status Pack | seam={m_dis['max_seam_delta']:.4f}",
        badge_ok=m_dis["max_seam_delta"] < 0.02,
    )
    place_tile(
        2,
        1,
        tint_gray(arr_dis[:, :, 0], (1.00, 0.48, 0.16), TILE),
        "Dissolve Ch-R: Burn / Void Noise",
        "Domain-warped organic char & void dissolve",
        badge_ok=True,
    )
    place_tile(
        2,
        2,
        tint_gray(arr_dis[:, :, 1], (0.45, 0.88, 1.00), TILE),
        "Dissolve Ch-G: Frost Crystal",
        "Seamless dual Voronoi faceted ice cracks",
        badge_ok=True,
    )
    place_tile(
        2,
        3,
        tint_gray(arr_dis[:, :, 2], (0.62, 0.72, 1.00), TILE),
        "Dissolve Ch-B: Shock / Arcane Grid",
        "Seamless hex lattice + high-voltage crackle",
        badge_ok=True,
    )

    # --- Row 3: 4 Low-Poly Meshes Wireframe + Budget Table ---
    mesh_views = [
        ("vfx_mesh_tornado_outer_shell.obj", 28.0, 18.0, "A5: tornado_outer_shell"),
        ("vfx_mesh_portal_ring.obj", 34.0, 14.0, "A6: portal_ring"),
        ("vfx_mesh_status_shell.obj", 25.0, 16.0, "A6: status_shell"),
        ("vfx_mesh_pillar_flared.obj", 24.0, 15.0, "A6: pillar_flared"),
    ]
    mm_by_name = {m["file"]: m for m in mesh_meta}
    for col_idx, (fname, yaw, pitch, label) in enumerate(mesh_views):
        wire = render_obj_wireframe(mesh_dir / fname, size=TILE, yaw_deg=yaw, pitch_deg=pitch)
        m = mm_by_name[fname]
        u0, u1 = m["uv_range"][0]
        v0, v1 = m["uv_range"][1]
        ok = (120 <= m["triangles"] <= 420) and (0.0 <= u0 and u1 <= 1.0) and (0.0 <= v0 and v1 <= 1.0)
        place_tile(
            3,
            col_idx,
            wire,
            label,
            f"Tris={m['triangles']} | V={m['vertices']} | UV=[{u0:.0f}..{u1:.0f}]x[{v0:.0f}..{v1:.0f}]",
            badge_ok=ok,
        )

    out_path.parent.mkdir(parents=True, exist_ok=True)
    canvas.save(out_path, optimize=True)
    print(f"  [SHEET OK] {out_path} ({W}x{H})")


def main():
    t0 = time.time()
    forge_root = Path(__file__).resolve().parent.parent
    mesh_dir = forge_root / "AssetPool" / "03_Meshes" / "archetypes_5_6"
    tex_dir = forge_root / "AssetPool" / "04_Textures" / "archetypes_5_6"
    report_dir = forge_root / "Reports" / "gate1_m1b_archetypes_5_6"

    print("=== VFX-Forge M1-B Archetypes 5 & 6 Asset Generator ===")

    print("\n[1/3] Generating 4 Low-Poly Meshes (120..420 tris, [0,1] UV)...")
    mesh_meta = generate_meshes(mesh_dir)

    print("\n[2/3] Generating 7 Modern 1K/2K Textures (seam < 0.02, zero hard border)...")
    tex_dir.mkdir(parents=True, exist_ok=True)
    tex_meta = [
        generate_tornado_swirl_1k(tex_dir / "vfx_tornado_swirl_1k.png"),
        generate_toxic_mist_loop_1k(tex_dir / "vfx_toxic_mist_loop_1k.png"),
        generate_water_caustic_ripple_1k(tex_dir / "vfx_water_caustic_ripple_1k.png"),
        generate_portal_vortex_2k(tex_dir / "vfx_portal_vortex_2k.png"),
        generate_portal_rim_runes_2k(tex_dir / "vfx_portal_rim_runes_2k.png"),
        generate_status_dissolve_1k(tex_dir / "vfx_status_dissolve_1k.png"),
        generate_pillar_beam_1k(tex_dir / "vfx_pillar_beam_1k.png"),
    ]
    seam_failures = []
    for m in tex_meta:
        seam_str = f"seam={m['max_seam_delta']:.5f}" if "max_seam_delta" in m else f"borderMaxA={m['border_max_alpha']:.5f}"
        print(f"  [TEX OK]  {m['file']:34s} | {m['resolution']:9s} | {m['mode']:4s} | {m['size_kb']:7.1f} KB | {seam_str}")
        if m.get("tileable_checked") and m["max_seam_delta"] >= 0.02:
            seam_failures.append(f"{m['file']}: {m['max_seam_delta']}")
        if "border_max_alpha" in m:
            assert m["border_max_alpha"] == 0.0, f"Border clipping detected for {m['file']}: {m['border_max_alpha']}"

    (tex_dir / "textures_m1b_metadata.json").write_text(
        json.dumps({"textures": tex_meta}, indent=2), encoding="utf-8"
    )

    print("\n[3/3] Rendering M1-B Visual QA Contact Sheet...")
    sheet_path = report_dir / "m1b_archetypes_5_6_contact_sheet.png"
    render_contact_sheet(tex_dir, mesh_dir, tex_meta, mesh_meta, sheet_path)

    if seam_failures:
        raise AssertionError(f"Seam error exceeded 0.02: {seam_failures}")

    print(f"\n[DONE] M1-B Archetypes 5 & 6 assets + QA sheet completed in {time.time() - t0:.1f}s!")


if __name__ == "__main__":
    main()
