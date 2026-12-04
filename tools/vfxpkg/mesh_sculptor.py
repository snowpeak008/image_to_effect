#!/usr/bin/env python3
"""OpenVFX v1.0 Procedural Stylized 3D VFX Mesh Sculptor (.obj + glTF 2.0 .glb).

Zero heavy dependencies: Python standard library + NumPy only.
Coordinate system: rhs_y_up (glTF 2.0 standard: right-handed, +Y up, CCW front faces).

Generates 6 modern stylized/next-gen 3D VFX meshes with clean unwrapped UVs,
unit-normalized normals, and RGBA vertex color fade (exported to GLB COLOR_0):
  1. vfx_cel_cloud_sphere     - Organic multi-lobe puffed cel explosion sphere
  2. vfx_cel_cloud_cluster    - Compound multi-lobe stylized burst cloud cluster
  3. vfx_ink_swept_ribbon     - Tapered, wavy, twisted calligraphic slash ribbon
  4. vfx_spiral_vortex_shell  - Helical ribbed energy vortex cone shell
  5. vfx_shattered_rock_chunk - Sharp Voronoi half-space clipped rock chunk (hard edges)
  6. vfx_polar_shock_disc     - Arched concentric shockwave disc with polar UVs
"""

from __future__ import annotations

import argparse
import json
import math
import struct
from dataclasses import dataclass
from pathlib import Path
from typing import Callable, Dict, List, Optional, Tuple

import numpy as np

GLB_MAGIC = 0x46546C67       # b"glTF"
GLB_VERSION = 2
GLB_CHUNK_JSON = 0x4E4F534A  # b"JSON"
GLB_CHUNK_BIN = 0x004E4942   # b"BIN\0"


@dataclass
class MeshData:
    name: str
    positions: np.ndarray   # (N, 3) float32
    normals: np.ndarray     # (N, 3) float32, unit length
    uvs: np.ndarray         # (N, 2) float32, OBJ convention (bottom-left origin)
    colors: np.ndarray      # (N, 4) float32, RGBA in [0, 1]
    indices: np.ndarray     # (M, 3) uint32, CCW front-facing triangles
    double_sided: bool = False
    uv_convention: str = "standard"
    description: str = ""

    def validate_arrays(self) -> None:
        n = self.positions.shape[0]
        assert self.positions.shape == (n, 3)
        assert self.normals.shape == (n, 3)
        assert self.uvs.shape == (n, 2)
        assert self.colors.shape == (n, 4)
        assert self.indices.ndim == 2 and self.indices.shape[1] == 3
        assert np.all(np.isfinite(self.positions)), f"{self.name}: non-finite positions"
        assert np.all(np.isfinite(self.normals)), f"{self.name}: non-finite normals"
        assert np.all(np.isfinite(self.uvs)), f"{self.name}: non-finite uvs"
        assert np.all(np.isfinite(self.colors)), f"{self.name}: non-finite colors"
        assert int(self.indices.max()) < n and int(self.indices.min()) >= 0
        lens = np.linalg.norm(self.normals.astype(np.float64), axis=1)
        assert float(lens.min()) > 0.99 and float(lens.max()) < 1.01, (
            f"{self.name}: normals not unit-length [{lens.min():.4f}, {lens.max():.4f}]"
        )


# ---------------------------------------------------------------------------
# Geometry math helpers
# ---------------------------------------------------------------------------

def _smoothstep(edge0: float, edge1: float, x: np.ndarray) -> np.ndarray:
    t = np.clip((x - edge0) / max(edge1 - edge0, 1e-8), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def _normalize_rows(v: np.ndarray, fallback: Tuple[float, float, float] = (0.0, 1.0, 0.0)) -> np.ndarray:
    lens = np.linalg.norm(v, axis=1, keepdims=True)
    out = np.empty_like(v, dtype=np.float64)
    mask = lens[:, 0] > 1e-10
    out[mask] = v[mask] / lens[mask]
    out[~mask] = np.asarray(fallback, dtype=np.float64)
    return out


def _compute_smooth_normals(positions: np.ndarray, indices: np.ndarray) -> np.ndarray:
    pos = positions.astype(np.float64)
    v0 = pos[indices[:, 0]]
    v1 = pos[indices[:, 1]]
    v2 = pos[indices[:, 2]]
    face_normals = np.cross(v1 - v0, v2 - v0)  # area-weighted
    acc = np.zeros_like(pos, dtype=np.float64)
    np.add.at(acc, indices[:, 0], face_normals)
    np.add.at(acc, indices[:, 1], face_normals)
    np.add.at(acc, indices[:, 2], face_normals)
    return _normalize_rows(acc).astype(np.float32)


def _create_icosphere(subdivisions: int = 3) -> Tuple[np.ndarray, np.ndarray]:
    phi = (1.0 + math.sqrt(5.0)) / 2.0
    verts = np.array(
        [
            [-1, phi, 0], [1, phi, 0], [-1, -phi, 0], [1, -phi, 0],
            [0, -1, phi], [0, 1, phi], [0, -1, -phi], [0, 1, -phi],
            [phi, 0, -1], [phi, 0, 1], [-phi, 0, -1], [-phi, 0, 1],
        ],
        dtype=np.float64,
    )
    verts = _normalize_rows(verts)
    faces = np.array(
        [
            [0, 11, 5], [0, 5, 1], [0, 1, 7], [0, 7, 10], [0, 10, 11],
            [1, 5, 9], [5, 11, 4], [11, 10, 2], [10, 7, 6], [7, 1, 8],
            [3, 9, 4], [3, 4, 2], [3, 2, 6], [3, 6, 8], [3, 8, 9],
            [4, 9, 5], [2, 4, 11], [6, 2, 10], [8, 6, 7], [9, 8, 1],
        ],
        dtype=np.int64,
    )

    for _ in range(subdivisions):
        midpoint_cache: Dict[Tuple[int, int], int] = {}
        vert_list = verts.tolist()
        new_faces: List[List[int]] = []

        def get_mid(a: int, b: int) -> int:
            key = (a, b) if a < b else (b, a)
            if key in midpoint_cache:
                return midpoint_cache[key]
            pa = vert_list[a]
            pb = vert_list[b]
            mx, my, mz = (pa[0] + pb[0]) * 0.5, (pa[1] + pb[1]) * 0.5, (pa[2] + pb[2]) * 0.5
            ml = math.sqrt(mx * mx + my * my + mz * mz)
            idx = len(vert_list)
            vert_list.append([mx / ml, my / ml, mz / ml])
            midpoint_cache[key] = idx
            return idx

        for f in faces:
            a, b, c = int(f[0]), int(f[1]), int(f[2])
            ab = get_mid(a, b)
            bc = get_mid(b, c)
            ca = get_mid(c, a)
            new_faces.append([a, ab, ca])
            new_faces.append([b, bc, ab])
            new_faces.append([c, ca, bc])
            new_faces.append([ab, bc, ca])

        verts = np.asarray(vert_list, dtype=np.float64)
        faces = np.asarray(new_faces, dtype=np.int64)

    # Ensure outward CCW winding
    v0 = verts[faces[:, 0]]
    v1 = verts[faces[:, 1]]
    v2 = verts[faces[:, 2]]
    fn = np.cross(v1 - v0, v2 - v0)
    center = (v0 + v1 + v2) / 3.0
    flip = np.sum(fn * center, axis=1) < 0.0
    faces[flip] = faces[flip][:, [0, 2, 1]]

    return verts, faces.astype(np.uint32)


def _spherical_uv_with_seam_split(
    unit_dirs: np.ndarray,
    positions: np.ndarray,
    normals: np.ndarray,
    colors: np.ndarray,
    faces: np.ndarray,
) -> Tuple[np.ndarray, np.ndarray, np.ndarray, np.ndarray, np.ndarray]:
    """Compute spherical UVs and split triangles crossing the U=0/1 longitude seam."""
    u = 0.5 + np.arctan2(unit_dirs[:, 2], unit_dirs[:, 0]) / (2.0 * math.pi)
    v = 0.5 + np.arcsin(np.clip(unit_dirs[:, 1], -1.0, 1.0)) / math.pi
    uvs = np.stack([u, v], axis=1)

    pos_list = positions.tolist()
    nrm_list = normals.tolist()
    uv_list = uvs.tolist()
    col_list = colors.tolist()
    seam_dup: Dict[int, int] = {}
    new_faces = faces.copy()

    for fi in range(new_faces.shape[0]):
        i0, i1, i2 = int(new_faces[fi, 0]), int(new_faces[fi, 1]), int(new_faces[fi, 2])
        us = [uv_list[i0][0], uv_list[i1][0], uv_list[i2][0]]
        if max(us) - min(us) > 0.5:
            tri = [i0, i1, i2]
            for k in range(3):
                vi = tri[k]
                if uv_list[vi][0] < 0.5:
                    if vi not in seam_dup:
                        new_idx = len(pos_list)
                        pos_list.append(pos_list[vi])
                        nrm_list.append(nrm_list[vi])
                        uv_list.append([uv_list[vi][0] + 1.0, uv_list[vi][1]])
                        col_list.append(col_list[vi])
                        seam_dup[vi] = new_idx
                    tri[k] = seam_dup[vi]
            new_faces[fi] = tri

    return (
        np.asarray(pos_list, dtype=np.float32),
        np.asarray(nrm_list, dtype=np.float32),
        np.asarray(uv_list, dtype=np.float32),
        np.asarray(col_list, dtype=np.float32),
        new_faces.astype(np.uint32),
    )


def _puff_displacement(unit_dirs: np.ndarray, rng: np.random.Generator, lobe_count: int = 10, amp: float = 0.24) -> np.ndarray:
    """Organic puffed cel-cloud displacement via smooth Gaussian lobes + harmonic waves."""
    lobe_dirs = _normalize_rows(rng.normal(size=(lobe_count, 3)))
    lobe_weights = rng.uniform(0.55, 1.0, size=(lobe_count,))
    lobe_sharp = rng.uniform(2.8, 5.2, size=(lobe_count,))

    dots = np.clip(unit_dirs @ lobe_dirs.T, -1.0, 1.0)  # (N, L)
    # Soft puffed bump per lobe
    bumps = np.exp(-lobe_sharp[None, :] * (1.0 - dots)) * lobe_weights[None, :]
    # Smooth-max blend for plump billowy cartoon silhouette
    lobe_field = np.max(bumps, axis=1) * 0.72 + np.mean(bumps, axis=1) * 0.55

    # Low-frequency smooth harmonic ripples
    x, y, z = unit_dirs[:, 0], unit_dirs[:, 1], unit_dirs[:, 2]
    wave = (
        0.50 * np.sin(3.0 * x + 1.2 * y) * np.cos(2.6 * z)
        + 0.32 * np.cos(4.1 * y - 2.3 * z) * np.sin(3.2 * x)
        + 0.18 * np.sin(5.2 * z + 2.9 * x - 1.7 * y)
    )
    radius = 0.84 + amp * (lobe_field + 0.28 * wave)
    return radius


# ---------------------------------------------------------------------------
# Mesh 1: 3D Cartoon Puffed Explosion / Smoke Sphere
# ---------------------------------------------------------------------------

def build_cel_cloud_sphere(seed: int = 101) -> MeshData:
    rng = np.random.default_rng(seed)
    unit_dirs, faces = _create_icosphere(subdivisions=3)
    radii = _puff_displacement(unit_dirs, rng, lobe_count=12, amp=0.28)
    positions = (unit_dirs * radii[:, None]).astype(np.float32)
    # Slightly squash Y to give classic anime smoke-ball volume
    positions[:, 1] *= 0.94

    normals = _compute_smooth_normals(positions, faces)
    r_norm = (radii - radii.min()) / max(float(radii.max() - radii.min()), 1e-6)
    alpha = (0.65 + 0.35 * r_norm).astype(np.float32)
    colors = np.ones((positions.shape[0], 4), dtype=np.float32)
    colors[:, 3] = alpha

    pos, nrm, uv, col, idx = _spherical_uv_with_seam_split(unit_dirs, positions, normals, colors, faces)
    return MeshData(
        name="vfx_cel_cloud_sphere",
        positions=pos,
        normals=nrm,
        uvs=uv,
        colors=col,
        indices=idx,
        double_sided=False,
        uv_convention="spherical",
        description="3D stylized puffed cel-shading smoke/explosion sphere with multi-lobe organic silhouette.",
    )


# ---------------------------------------------------------------------------
# Mesh 2: 3D Cartoon Compound Burst Cloud Cluster
# ---------------------------------------------------------------------------

def build_cel_cloud_cluster(seed: int = 202) -> MeshData:
    rng = np.random.default_rng(seed)
    base_dirs, base_faces = _create_icosphere(subdivisions=2)

    # Central hero puff + 7 organically arranged burst satellite lobes
    lobe_specs = [
        # (center_xyz, radius_scale, puff_amp, alpha_base)
        ((0.00, 0.08, 0.00), 0.62, 0.16, 1.00),
        ((0.46, 0.24, 0.14), 0.44, 0.18, 0.92),
        ((-0.44, 0.20, 0.22), 0.42, 0.18, 0.90),
        ((0.12, 0.34, -0.42), 0.40, 0.18, 0.88),
        ((-0.26, -0.18, -0.34), 0.36, 0.16, 0.78),
        ((0.36, -0.22, -0.18), 0.34, 0.16, 0.75),
        ((-0.14, 0.54, 0.10), 0.34, 0.16, 0.95),
        ((0.06, -0.26, 0.38), 0.33, 0.15, 0.72),
    ]

    all_pos: List[np.ndarray] = []
    all_nrm: List[np.ndarray] = []
    all_uv: List[np.ndarray] = []
    all_col: List[np.ndarray] = []
    all_idx: List[np.ndarray] = []
    vert_offset = 0

    for center, scale, amp, a_base in lobe_specs:
        r = _puff_displacement(base_dirs, rng, lobe_count=7, amp=amp) * scale
        local_pos = (base_dirs * r[:, None]).astype(np.float32) + np.asarray(center, dtype=np.float32)
        local_nrm = _compute_smooth_normals(local_pos, base_faces)

        dist = np.linalg.norm(local_pos, axis=1)
        dist_norm = np.clip(dist / 1.05, 0.0, 1.0)
        alpha = np.clip(a_base - 0.22 * dist_norm, 0.55, 1.0).astype(np.float32)
        local_col = np.ones((local_pos.shape[0], 4), dtype=np.float32)
        local_col[:, 3] = alpha

        p, n, u, c, f = _spherical_uv_with_seam_split(base_dirs, local_pos, local_nrm, local_col, base_faces)
        all_pos.append(p)
        all_nrm.append(n)
        all_uv.append(u)
        all_col.append(c)
        all_idx.append(f + vert_offset)
        vert_offset += p.shape[0]

    return MeshData(
        name="vfx_cel_cloud_cluster",
        positions=np.concatenate(all_pos, axis=0),
        normals=np.concatenate(all_nrm, axis=0),
        uvs=np.concatenate(all_uv, axis=0),
        colors=np.concatenate(all_col, axis=0),
        indices=np.concatenate(all_idx, axis=0).astype(np.uint32),
        double_sided=False,
        uv_convention="spherical",
        description="Compound multi-lobe 3D burst cloud cluster for anime/stylized explosions.",
    )


# ---------------------------------------------------------------------------
# Mesh 3: Swept Calligraphic Ink Slash Ribbon
# ---------------------------------------------------------------------------

def build_ink_swept_ribbon() -> MeshData:
    n_u = 72  # along slash arc (tail -> tip)
    n_v = 11  # across blade width (inner -> outer edge)

    u_vals = np.linspace(0.0, 1.0, n_u, dtype=np.float64)
    v_vals = np.linspace(0.0, 1.0, n_v, dtype=np.float64)

    arc_span = math.radians(250.0)
    arc_start = math.radians(-145.0)

    positions = np.zeros((n_u, n_v, 3), dtype=np.float64)
    uvs = np.zeros((n_u, n_v, 2), dtype=np.float32)
    colors = np.ones((n_u, n_v, 4), dtype=np.float32)

    for i, u in enumerate(u_vals):
        theta = arc_start + u * arc_span
        # Non-uniform calligraphic blade width: slender tail -> bold belly -> razor tip
        # Keep tiny non-zero tip floor (0.016..0.022) so edge normals & triangles never degenerate
        tip_floor = 0.022 * (1.0 - u) + 0.016 * u
        width_profile = (
            tip_floor
            + (math.sin(math.pi * (u ** 0.72)) ** 1.15) * 0.82
            + 0.04 * math.sin(math.pi * u)
        )
        # Radius expands slightly toward strike impact peak then whips inward at the very tip
        base_r = 0.88 + 0.34 * math.sin(math.pi * (u ** 0.85)) - 0.14 * (u ** 3)
        # Wavy 3D vertical sweep and dynamic twist roll
        y_wave = 0.24 * math.sin(u * math.pi * 2.15 - 0.35) + 0.07 * math.cos(u * math.pi * 4.5)
        twist = math.radians(28.0) * math.sin(u * math.pi * 1.65 - 0.4) + math.radians(12.0) * (u - 0.5)

        rad_dir = np.array([math.cos(theta), 0.0, math.sin(theta)], dtype=np.float64)
        up_dir = np.array([0.0, 1.0, 0.0], dtype=np.float64)
        # Rotate radial/up vectors around tangent for ribbon twist
        w_dir = rad_dir * math.cos(twist) + up_dir * math.sin(twist)
        n_dir = -rad_dir * math.sin(twist) + up_dir * math.cos(twist)

        spine = rad_dir * base_r + up_dir * y_wave

        for j, v in enumerate(v_vals):
            # v=0 inner edge, v=1 outer razor edge; slight arched camber along spine
            offset_along_w = (v - 0.42) * width_profile
            camber = 0.055 * width_profile * math.sin(math.pi * v)
            positions[i, j] = spine + w_dir * offset_along_w + n_dir * camber
            uvs[i, j] = (float(u), float(v))

            # Smooth fade at tail, tip, and edges for crisp calligraphy
            a_tail = float(_smoothstep(0.0, 0.20, np.array([u]))[0])
            a_tip = float(1.0 - _smoothstep(0.84, 1.0, np.array([u]))[0])
            a_inner = float(_smoothstep(0.0, 0.18, np.array([v]))[0])
            a_outer = float(1.0 - _smoothstep(0.90, 1.0, np.array([v]))[0])
            colors[i, j, 3] = max(0.0, min(1.0, a_tail * a_tip * a_inner * a_outer))

    pos_flat = positions.reshape(-1, 3).astype(np.float32)
    uv_flat = uvs.reshape(-1, 2).astype(np.float32)
    col_flat = colors.reshape(-1, 4).astype(np.float32)

    tris: List[Tuple[int, int, int]] = []
    for i in range(n_u - 1):
        for j in range(n_v - 1):
            a = i * n_v + j
            b = (i + 1) * n_v + j
            c = (i + 1) * n_v + (j + 1)
            d = i * n_v + (j + 1)
            tris.append((a, c, b))
            tris.append((a, d, c))
    indices = np.asarray(tris, dtype=np.uint32)
    normals = _compute_smooth_normals(pos_flat, indices)

    return MeshData(
        name="vfx_ink_swept_ribbon",
        positions=pos_flat,
        normals=normals,
        uvs=uv_flat,
        colors=col_flat,
        indices=indices,
        double_sided=True,
        uv_convention="ribbon_u_length",
        description="Uneven-width wavy twisted 3D slash ribbon for ink-wash and anime sword arcs.",
    )


# ---------------------------------------------------------------------------
# Mesh 4: Spiral Ribbed Energy Vortex Shell
# ---------------------------------------------------------------------------

def build_spiral_vortex_shell() -> MeshData:
    n_u = 64  # radial segments (with explicit u=1 seam column -> n_u + 1)
    n_v = 40  # vertical segments

    height = 2.40
    ribs = 5.0
    twist_turns = 1.65

    positions = np.zeros((n_v, n_u + 1, 3), dtype=np.float64)
    uvs = np.zeros((n_v, n_u + 1, 2), dtype=np.float32)
    colors = np.ones((n_v, n_u + 1, 4), dtype=np.float32)

    for j in range(n_v):
        v = j / (n_v - 1)
        y = v * height
        # Elegant tapered-flare vortex silhouette
        base_r = 0.34 + 0.44 * math.sin(math.pi * (v ** 0.78)) + 0.26 * (v ** 1.6)
        # Subtle helical spine sway
        sway_ang = v * math.pi * 2.2
        sway_amp = 0.06 * math.sin(math.pi * v)
        cx = sway_amp * math.cos(sway_ang)
        cz = sway_amp * math.sin(sway_ang)

        # Bottom & top open-mouth vertex alpha fade
        a_bot = float(_smoothstep(0.0, 0.16, np.array([v]))[0])
        a_top = float(1.0 - _smoothstep(0.82, 1.0, np.array([v]))[0])
        alpha_v = a_bot * a_top

        for i in range(n_u + 1):
            u = i / n_u
            theta = u * 2.0 * math.pi
            spiral_phase = ribs * (theta - twist_turns * 2.0 * math.pi * v)
            ridge = 0.105 * math.sin(spiral_phase) + 0.035 * math.cos(2.0 * spiral_phase + 0.6)
            # Attenuate ridges softly right at the rim
            ridge *= 0.35 + 0.65 * math.sin(math.pi * v)
            r = max(0.08, base_r + ridge)

            x = cx + r * math.cos(theta)
            z = cz + r * math.sin(theta)
            positions[j, i] = (x, y, z)
            uvs[j, i] = (float(u), float(v))
            colors[j, i, 3] = alpha_v

    pos_flat = positions.reshape(-1, 3).astype(np.float32)
    uv_flat = uvs.reshape(-1, 2).astype(np.float32)
    col_flat = colors.reshape(-1, 4).astype(np.float32)

    stride = n_u + 1
    tris: List[Tuple[int, int, int]] = []
    for j in range(n_v - 1):
        for i in range(n_u):
            a = j * stride + i
            b = j * stride + (i + 1)
            c = (j + 1) * stride + (i + 1)
            d = (j + 1) * stride + i
            # Outward CCW winding around +Y axis
            tris.append((a, c, b))
            tris.append((a, d, c))
    indices = np.asarray(tris, dtype=np.uint32)
    normals = _compute_smooth_normals(pos_flat, indices)

    # Harmonize seam normals (i=0 and i=n_u share identical geometry)
    nrm_grid = normals.reshape(n_v, stride, 3).astype(np.float64)
    seam_avg = _normalize_rows(nrm_grid[:, 0, :] + nrm_grid[:, n_u, :])
    nrm_grid[:, 0, :] = seam_avg
    nrm_grid[:, n_u, :] = seam_avg
    normals = nrm_grid.reshape(-1, 3).astype(np.float32)

    return MeshData(
        name="vfx_spiral_vortex_shell",
        positions=pos_flat,
        normals=normals,
        uvs=uv_flat,
        colors=col_flat,
        indices=indices,
        double_sided=True,
        uv_convention="standard",
        description="Helical pleated open-ended energy vortex cone shell with seamless radial UVs.",
    )


# ---------------------------------------------------------------------------
# Mesh 5: Sharp Voronoi Half-Space Clipped Shattered Rock Chunk
# ---------------------------------------------------------------------------

def _clip_polygon_halfspace(
    poly: List[np.ndarray], normal: np.ndarray, dist: float, eps: float = 1e-7
) -> Tuple[List[np.ndarray], List[np.ndarray]]:
    """Sutherland-Hodgman polygon clipping against dot(p, normal) <= dist."""
    if len(poly) < 3:
        return [], []
    out: List[np.ndarray] = []
    plane_pts: List[np.ndarray] = []
    n = len(poly)

    for i in range(n):
        p0 = poly[i]
        p1 = poly[(i + 1) % n]
        d0 = float(np.dot(p0, normal) - dist)
        d1 = float(np.dot(p1, normal) - dist)
        in0 = d0 <= eps
        in1 = d1 <= eps

        if in0 and in1:
            out.append(p1)
            if abs(d1) <= eps:
                plane_pts.append(p1)
        elif in0 and not in1:
            t = d0 / (d0 - d1)
            inter = p0 + t * (p1 - p0)
            out.append(inter)
            plane_pts.append(inter)
        elif not in0 and in1:
            t = d0 / (d0 - d1)
            inter = p0 + t * (p1 - p0)
            out.append(inter)
            plane_pts.append(inter)
            out.append(p1)

    # Deduplicate adjacent nearly-identical vertices
    cleaned: List[np.ndarray] = []
    for p in out:
        if not cleaned or float(np.linalg.norm(p - cleaned[-1])) > 1e-6:
            cleaned.append(p)
    if len(cleaned) > 1 and float(np.linalg.norm(cleaned[0] - cleaned[-1])) <= 1e-6:
        cleaned.pop()
    if len(cleaned) < 3:
        return [], plane_pts
    return cleaned, plane_pts


def _dedup_points(pts: List[np.ndarray], tol: float = 1e-5) -> List[np.ndarray]:
    unique: List[np.ndarray] = []
    for p in pts:
        if all(float(np.linalg.norm(p - q)) > tol for q in unique):
            unique.append(p)
    return unique


def _basis_from_normal(normal: np.ndarray) -> Tuple[np.ndarray, np.ndarray]:
    up = np.array([0.0, 1.0, 0.0]) if abs(normal[1]) < 0.9 else np.array([1.0, 0.0, 0.0])
    t = np.cross(up, normal)
    t /= np.linalg.norm(t)
    b = np.cross(normal, t)
    b /= np.linalg.norm(b)
    return t, b


def build_shattered_rock_chunk(seed: int = 505) -> MeshData:
    rng = np.random.default_rng(seed)

    # Start from a large bounding box (6 CCW outward faces)
    s = 2.0
    box_verts = np.array(
        [
            [-s, -s, -s], [s, -s, -s], [s, s, -s], [-s, s, -s],
            [-s, -s, s],  [s, -s, s],  [s, s, s],  [-s, s, s],
        ],
        dtype=np.float64,
    )
    box_face_indices = [
        [4, 5, 6, 7],  # +Z
        [1, 0, 3, 2],  # -Z
        [5, 1, 2, 6],  # +X
        [0, 4, 7, 3],  # -X
        [7, 6, 2, 3],  # +Y
        [0, 1, 5, 4],  # -Y
    ]
    faces: List[Tuple[np.ndarray, List[np.ndarray]]] = []
    for fidx in box_face_indices:
        pts = [box_verts[i].copy() for i in fidx]
        n = np.cross(pts[1] - pts[0], pts[2] - pts[0])
        n /= np.linalg.norm(n)
        faces.append((n, pts))

    # Generate Voronoi-like anisotropic half-space cutting planes
    planes: List[Tuple[np.ndarray, float]] = [
        # Grounded jagged base & dramatic top bevel planes
        (np.array([0.05, -0.995, -0.08]), 0.42),
        (np.array([0.38, 0.88, 0.28]), 0.72),
        (np.array([-0.46, 0.82, -0.34]), 0.66),
        (np.array([0.14, 0.76, -0.63]), 0.60),
    ]
    # Add 14 directional Voronoi cleavage planes around the azimuth
    for k in range(14):
        ang = (k / 14.0) * 2.0 * math.pi + rng.uniform(-0.18, 0.18)
        elev = rng.uniform(-0.55, 0.62)
        n = np.array([math.cos(ang) * math.cos(elev), math.sin(elev), math.sin(ang) * math.cos(elev)])
        n /= np.linalg.norm(n)
        # Anisotropic stretch makes chunk feel cleaved, not spherical
        dist = float(rng.uniform(0.42, 0.68) * (1.18 if abs(n[0]) > 0.6 else 0.96))
        planes.append((n, dist))

    for pn, pd in planes:
        pn = pn / np.linalg.norm(pn)
        next_faces: List[Tuple[np.ndarray, List[np.ndarray]]] = []
        cap_points: List[np.ndarray] = []

        for fn, poly in faces:
            clipped, on_plane = _clip_polygon_halfspace(poly, pn, pd)
            cap_points.extend(on_plane)
            if len(clipped) >= 3:
                next_faces.append((fn, clipped))

        cap_unique = _dedup_points(cap_points, tol=1e-4)
        if len(cap_unique) >= 3:
            t, b = _basis_from_normal(pn)
            centroid = np.mean(cap_unique, axis=0)
            angles = [math.atan2(float(np.dot(p - centroid, b)), float(np.dot(p - centroid, t))) for p in cap_unique]
            order = np.argsort(angles)
            cap_poly = [cap_unique[int(idx)] for idx in order]
            # Verify CCW winding matches +pn
            e1 = cap_poly[1] - cap_poly[0]
            e2 = cap_poly[2] - cap_poly[0]
            if float(np.dot(np.cross(e1, e2), pn)) < 0.0:
                cap_poly.reverse()
            next_faces.append((pn, cap_poly))

        faces = next_faces

    # Normalize chunk scale slightly and shift base near y = 0
    all_pts = np.array([p for _, poly in faces for p in poly], dtype=np.float64)
    min_y = float(all_pts[:, 1].min())
    max_y = float(all_pts[:, 1].max())
    center_xz = np.array([all_pts[:, 0].mean(), min_y, all_pts[:, 2].mean()])
    scale_factor = 1.25 / max(float(np.max(all_pts - all_pts.mean(axis=0))), 1e-5)

    # Triangulate with hard-edge split vertices & planar orthogonal UV projection per facet
    pos_list: List[np.ndarray] = []
    nrm_list: List[np.ndarray] = []
    uv_list: List[np.ndarray] = []
    col_list: List[np.ndarray] = []
    tri_list: List[Tuple[int, int, int]] = []

    y_span = max((max_y - min_y) * scale_factor, 1e-5)

    for fn, poly in faces:
        scaled = [(p - center_xz) * scale_factor for p in poly]
        # Recompute exact facet normal
        e1 = scaled[1] - scaled[0]
        e2 = scaled[2] - scaled[0]
        exact_n = np.cross(e1, e2)
        nlen = float(np.linalg.norm(exact_n))
        if nlen < 1e-9:
            continue
        exact_n /= nlen
        if float(np.dot(exact_n, fn)) < 0.0:
            scaled.reverse()
            exact_n = -exact_n

        t, b = _basis_from_normal(exact_n)
        proj_u = np.array([float(np.dot(p, t)) for p in scaled])
        proj_v = np.array([float(np.dot(p, b)) for p in scaled])
        span = max(float(proj_u.max() - proj_u.min()), float(proj_v.max() - proj_v.min()), 1e-5)
        u_norm = 0.06 + 0.88 * (proj_u - proj_u.min()) / span
        v_norm = 0.06 + 0.88 * (proj_v - proj_v.min()) / span

        base_idx = len(pos_list)
        for k, p in enumerate(scaled):
            pos_list.append(p.astype(np.float32))
            nrm_list.append(exact_n.astype(np.float32))
            uv_list.append(np.array([u_norm[k], v_norm[k]], dtype=np.float32))
            h_frac = np.clip(float(p[1]) / y_span, 0.0, 1.0)
            col_list.append(np.array([1.0, 1.0, 1.0, 0.45 + 0.55 * h_frac], dtype=np.float32))

        for k in range(1, len(scaled) - 1):
            tri_list.append((base_idx, base_idx + k, base_idx + k + 1))

    return MeshData(
        name="vfx_shattered_rock_chunk",
        positions=np.asarray(pos_list, dtype=np.float32),
        normals=np.asarray(nrm_list, dtype=np.float32),
        uvs=np.asarray(uv_list, dtype=np.float32),
        colors=np.asarray(col_list, dtype=np.float32),
        indices=np.asarray(tri_list, dtype=np.uint32),
        double_sided=False,
        uv_convention="triplanar",
        description="Sharp non-uniform Voronoi half-space clipped rock chunk with hard-edge facets.",
    )


# ---------------------------------------------------------------------------
# Mesh 6: Arched Polar Shockwave Disc
# ---------------------------------------------------------------------------

def build_polar_shock_disc() -> MeshData:
    n_u = 72  # angular segments (with u=1 seam column -> n_u + 1)
    n_v = 18  # radial rings (inner -> outer)

    r_in = 0.22
    r_out = 1.35

    positions = np.zeros((n_v, n_u + 1, 3), dtype=np.float64)
    uvs = np.zeros((n_v, n_u + 1, 2), dtype=np.float32)
    colors = np.ones((n_v, n_u + 1, 4), dtype=np.float32)

    for j in range(n_v):
        v = j / (n_v - 1)
        r = r_in + (r_out - r_in) * v

        # Primary arched shock crest + subtle trailing ripple
        crest_primary = 0.24 * math.exp(-((v - 0.36) / 0.22) ** 2)
        crest_ripple = 0.055 * math.exp(-((v - 0.72) / 0.14) ** 2)
        base_y = (crest_primary + crest_ripple) * math.sin(math.pi * v)

        a_in = float(_smoothstep(0.0, 0.15, np.array([v]))[0])
        a_out = float(1.0 - _smoothstep(0.78, 1.0, np.array([v]))[0])
        alpha_v = a_in * a_out

        for i in range(n_u + 1):
            u = i / n_u
            theta = u * 2.0 * math.pi
            # Subtle 6-fold radial undulation for dynamic stylized silhouette
            petal_mod = 1.0 + 0.045 * math.cos(6.0 * theta) * math.sin(math.pi * v)
            y_mod = base_y * (1.0 + 0.12 * math.sin(6.0 * theta + 0.4))
            rr = r * petal_mod
            positions[j, i] = (rr * math.cos(theta), y_mod, rr * math.sin(theta))
            uvs[j, i] = (float(u), float(v))
            colors[j, i, 3] = alpha_v

    pos_flat = positions.reshape(-1, 3).astype(np.float32)
    uv_flat = uvs.reshape(-1, 2).astype(np.float32)
    col_flat = colors.reshape(-1, 4).astype(np.float32)

    stride = n_u + 1
    tris: List[Tuple[int, int, int]] = []
    for j in range(n_v - 1):
        for i in range(n_u):
            a = j * stride + i
            b = j * stride + (i + 1)
            c = (j + 1) * stride + (i + 1)
            d = (j + 1) * stride + i
            # Upward +Y facing CCW winding in rhs_y_up
            tris.append((a, b, c))
            tris.append((a, c, d))
    indices = np.asarray(tris, dtype=np.uint32)
    normals = _compute_smooth_normals(pos_flat, indices)

    # Harmonize seam normals
    nrm_grid = normals.reshape(n_v, stride, 3).astype(np.float64)
    seam_avg = _normalize_rows(nrm_grid[:, 0, :] + nrm_grid[:, n_u, :])
    nrm_grid[:, 0, :] = seam_avg
    nrm_grid[:, n_u, :] = seam_avg
    normals = nrm_grid.reshape(-1, 3).astype(np.float32)

    return MeshData(
        name="vfx_polar_shock_disc",
        positions=pos_flat,
        normals=normals,
        uvs=uv_flat,
        colors=col_flat,
        indices=indices,
        double_sided=True,
        uv_convention="polar",
        description="Arched concentric shockwave disc with polar UVs for cyber waves and ink ripples.",
    )


MESH_BUILDERS: Dict[str, Callable[[], MeshData]] = {
    "vfx_cel_cloud_sphere": build_cel_cloud_sphere,
    "vfx_cel_cloud_cluster": build_cel_cloud_cluster,
    "vfx_ink_swept_ribbon": build_ink_swept_ribbon,
    "vfx_spiral_vortex_shell": build_spiral_vortex_shell,
    "vfx_shattered_rock_chunk": build_shattered_rock_chunk,
    "vfx_polar_shock_disc": build_polar_shock_disc,
}


# ---------------------------------------------------------------------------
# Exporters: Wavefront .obj & glTF 2.0 binary .glb
# ---------------------------------------------------------------------------

def export_obj(mesh: MeshData, path: Path) -> None:
    mesh.validate_arrays()
    path.parent.mkdir(parents=True, exist_ok=True)
    lines: List[str] = [
        f"# OpenVFX v1.0 Procedural Mesh: {mesh.name}",
        f"# Coordinate Space: rhs_y_up | UV Convention: {mesh.uv_convention}",
        f"# Vertices: {mesh.positions.shape[0]} | Triangles: {mesh.indices.shape[0]}",
        "# Note: Vertex color fade (COLOR_0 RGBA) is preserved in the companion .glb asset.",
        f"o {mesh.name}",
    ]
    for p in mesh.positions:
        lines.append(f"v {p[0]:.6f} {p[1]:.6f} {p[2]:.6f}")
    for uv in mesh.uvs:
        lines.append(f"vt {uv[0]:.6f} {uv[1]:.6f}")
    for n in mesh.normals:
        lines.append(f"vn {n[0]:.6f} {n[1]:.6f} {n[2]:.6f}")
    for tri in mesh.indices:
        i0, i1, i2 = int(tri[0]) + 1, int(tri[1]) + 1, int(tri[2]) + 1
        lines.append(f"f {i0}/{i0}/{i0} {i1}/{i1}/{i1} {i2}/{i2}/{i2}")
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def _pad4(data: bytes, pad_byte: bytes = b"\x00") -> bytes:
    rem = len(data) % 4
    return data if rem == 0 else data + pad_byte * (4 - rem)


def export_glb(mesh: MeshData, path: Path) -> None:
    """Export MeshData as a spec-compliant glTF 2.0 binary (.glb) file."""
    mesh.validate_arrays()
    path.parent.mkdir(parents=True, exist_ok=True)

    pos = np.ascontiguousarray(mesh.positions, dtype="<f4")
    nrm = np.ascontiguousarray(mesh.normals, dtype="<f4")
    # glTF 2.0 texture origin is top-left (flip V from bottom-left OBJ convention)
    uv_gltf = np.ascontiguousarray(
        np.stack([mesh.uvs[:, 0], 1.0 - mesh.uvs[:, 1]], axis=1), dtype="<f4"
    )
    col = np.ascontiguousarray(mesh.colors, dtype="<f4")

    v_count = pos.shape[0]
    flat_idx = mesh.indices.reshape(-1)
    if v_count < 65535:
        idx_arr = np.ascontiguousarray(flat_idx, dtype="<u2")
        idx_comp_type = 5123  # UNSIGNED_SHORT
    else:
        idx_arr = np.ascontiguousarray(flat_idx, dtype="<u4")
        idx_comp_type = 5125  # UNSIGNED_INT

    bin_buf = bytearray()
    buffer_views: List[Dict[str, object]] = []
    accessors: List[Dict[str, object]] = []

    def append_view(raw: bytes, target: int) -> Tuple[int, int]:
        while len(bin_buf) % 4 != 0:
            bin_buf.append(0)
        offset = len(bin_buf)
        bin_buf.extend(raw)
        bv_index = len(buffer_views)
        buffer_views.append(
            {
                "buffer": 0,
                "byteOffset": offset,
                "byteLength": len(raw),
                "target": target,
            }
        )
        return bv_index, len(raw)

    bv_pos, _ = append_view(pos.tobytes(), 34962)
    accessors.append(
        {
            "bufferView": bv_pos,
            "componentType": 5126,
            "count": v_count,
            "type": "VEC3",
            "min": [float(x) for x in pos.min(axis=0)],
            "max": [float(x) for x in pos.max(axis=0)],
        }
    )

    bv_nrm, _ = append_view(nrm.tobytes(), 34962)
    accessors.append(
        {
            "bufferView": bv_nrm,
            "componentType": 5126,
            "count": v_count,
            "type": "VEC3",
        }
    )

    bv_uv, _ = append_view(uv_gltf.tobytes(), 34962)
    accessors.append(
        {
            "bufferView": bv_uv,
            "componentType": 5126,
            "count": v_count,
            "type": "VEC2",
        }
    )

    bv_col, _ = append_view(col.tobytes(), 34962)
    accessors.append(
        {
            "bufferView": bv_col,
            "componentType": 5126,
            "count": v_count,
            "type": "VEC4",
        }
    )

    bv_idx, _ = append_view(idx_arr.tobytes(), 34963)
    accessors.append(
        {
            "bufferView": bv_idx,
            "componentType": idx_comp_type,
            "count": int(idx_arr.size),
            "type": "SCALAR",
            "min": [int(idx_arr.min())],
            "max": [int(idx_arr.max())],
        }
    )

    bin_padded = _pad4(bytes(bin_buf), b"\x00")

    gltf_doc = {
        "asset": {
            "version": "2.0",
            "generator": "OpenVFX mesh_sculptor.py v1.0",
        },
        "scene": 0,
        "scenes": [{"name": mesh.name, "nodes": [0]}],
        "nodes": [{"name": mesh.name, "mesh": 0}],
        "materials": [
            {
                "name": f"mat_{mesh.name}",
                "doubleSided": bool(mesh.double_sided),
                "pbrMetallicRoughness": {
                    "baseColorFactor": [1.0, 1.0, 1.0, 1.0],
                    "metallicFactor": 0.0,
                    "roughnessFactor": 0.85,
                },
            }
        ],
        "meshes": [
            {
                "name": mesh.name,
                "primitives": [
                    {
                        "attributes": {
                            "POSITION": 0,
                            "NORMAL": 1,
                            "TEXCOORD_0": 2,
                            "COLOR_0": 3,
                        },
                        "indices": 4,
                        "material": 0,
                        "mode": 4,
                    }
                ],
            }
        ],
        "buffers": [{"byteLength": len(bin_padded)}],
        "bufferViews": buffer_views,
        "accessors": accessors,
    }

    json_bytes = _pad4(
        json.dumps(gltf_doc, separators=(",", ":"), ensure_ascii=True).encode("utf-8"),
        b" ",
    )

    total_length = 12 + 8 + len(json_bytes) + 8 + len(bin_padded)
    header = struct.pack("<III", GLB_MAGIC, GLB_VERSION, total_length)
    chunk0 = struct.pack("<II", len(json_bytes), GLB_CHUNK_JSON) + json_bytes
    chunk1 = struct.pack("<II", len(bin_padded), GLB_CHUNK_BIN) + bin_padded

    path.write_bytes(header + chunk0 + chunk1)


def generate_all_meshes(out_dir: Path, selected: Optional[List[str]] = None) -> List[Dict[str, object]]:
    out_dir = Path(out_dir)
    out_dir.mkdir(parents=True, exist_ok=True)
    names = selected if selected else list(MESH_BUILDERS.keys())
    summary: List[Dict[str, object]] = []

    for name in names:
        if name not in MESH_BUILDERS:
            raise ValueError(f"Unknown mesh '{name}'. Available: {list(MESH_BUILDERS.keys())}")
        mesh = MESH_BUILDERS[name]()
        obj_path = out_dir / f"{name}.obj"
        glb_path = out_dir / f"{name}.glb"
        export_obj(mesh, obj_path)
        export_glb(mesh, glb_path)
        bmin = mesh.positions.min(axis=0).tolist()
        bmax = mesh.positions.max(axis=0).tolist()
        summary.append(
            {
                "name": name,
                "description": mesh.description,
                "coordSpace": "rhs_y_up",
                "uvConvention": mesh.uv_convention,
                "doubleSided": mesh.double_sided,
                "vertices": int(mesh.positions.shape[0]),
                "triangles": int(mesh.indices.shape[0]),
                "boundsMin": [round(float(x), 4) for x in bmin],
                "boundsMax": [round(float(x), 4) for x in bmax],
                "alphaFadeRange": [
                    round(float(mesh.colors[:, 3].min()), 4),
                    round(float(mesh.colors[:, 3].max()), 4),
                ],
                "objFile": obj_path.name,
                "objBytes": obj_path.stat().st_size,
                "glbFile": glb_path.name,
                "glbBytes": glb_path.stat().st_size,
            }
        )
    return summary


def main(argv: Optional[List[str]] = None) -> int:
    parser = argparse.ArgumentParser(
        description="Generate 6 modern stylized 3D VFX meshes as Wavefront .obj and glTF 2.0 .glb."
    )
    parser.add_argument(
        "--out",
        type=Path,
        default=Path("_asset_inbox/vfx-meshes-glb"),
        help="Output directory (default: _asset_inbox/vfx-meshes-glb)",
    )
    parser.add_argument(
        "--meshes",
        nargs="*",
        default=None,
        choices=list(MESH_BUILDERS.keys()),
        help="Optional subset of meshes to generate",
    )
    parser.add_argument(
        "--manifest",
        action="store_true",
        help="Write mesh_manifest.json into output directory",
    )
    args = parser.parse_args(argv)

    summary = generate_all_meshes(args.out, selected=args.meshes)
    if args.manifest:
        manifest_path = args.out / "mesh_manifest.json"
        manifest_path.write_text(
            json.dumps(
                {
                    "generator": "tools/vfxpkg/mesh_sculptor.py",
                    "schemaVersion": "openvfx.spec/1.0",
                    "coordSpace": "rhs_y_up",
                    "meshCount": len(summary),
                    "meshes": summary,
                },
                indent=2,
                ensure_ascii=False,
            )
            + "\n",
            encoding="utf-8",
        )

    print(f"[OpenVFX Sculptor] Generated {len(summary)} meshes (.obj + .glb) -> {args.out.resolve()}")
    for item in summary:
        print(
            f"  - {item['name']:26s} | verts={item['vertices']:4d} tris={item['triangles']:4d} | "
            f"obj={item['objBytes']:6d}B glb={item['glbBytes']:6d}B | alpha={item['alphaFadeRange']}"
        )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
