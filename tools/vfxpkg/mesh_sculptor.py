#!/usr/bin/env python3
"""OpenVFX v1.0 Procedural Stylized 3D VFX Mesh Sculptor (.obj + glTF 2.0 .glb).

Zero heavy dependencies: Python standard library + NumPy only.
Coordinate system: rhs_y_up (glTF 2.0 standard: right-handed, +Y up, CCW front faces).

Generates 14 modern stylized/next-gen 3D VFX meshes with clean unwrapped UVs,
unit-normalized normals, and RGBA vertex color fade (exported to GLB COLOR_0):
  1.  vfx_cel_cloud_sphere     - Organic multi-lobe puffed cel explosion sphere
  2.  vfx_cel_cloud_cluster    - Compound multi-lobe stylized burst cloud cluster
  3.  vfx_ink_swept_ribbon     - Tapered, wavy, twisted calligraphic slash ribbon
  4.  vfx_spiral_vortex_shell  - Helical ribbed energy vortex cone shell
  5.  vfx_shattered_rock_chunk - Sharp Voronoi half-space clipped rock chunk (hard edges)
  6.  vfx_polar_shock_disc     - Arched concentric shockwave disc with polar UVs
  7.  vfx_cyber_octa_cage      - Dual-layer recessed hard-faceted octahedral prism cage
  8.  vfx_cyber_voxel_shard    - Micro-beveled stepped orthogonal data voxel bar
  9.  vfx_cyber_laser_beam     - Tall slim vertical hex-core + crossed-fin laser beam
  10. vfx_cyber_hex_ring       - True 6-straight-edge hard-corner hexagonal holo ring
  11. vfx_ink_splash_fan       - Asymmetric 4-sheet sweeping calligraphic ink splash fans
  12. vfx_ink_brush_wave       - Ground-hugging open spiral wide ink brushstroke wave
  13. vfx_cel_impact_spikes    - 12-spike staggered 3D anime comic impact flash star core
  14. vfx_fantasy_blast_crown  - Flaring jagged torn dark-fantasy shockwave blast crown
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


# ---------------------------------------------------------------------------
# Hard-edge & multi-part helpers for v3 style-distinctive meshes (7..14)
# ---------------------------------------------------------------------------

def _append_hard_polygon(
    pos_list: List[np.ndarray],
    nrm_list: List[np.ndarray],
    uv_list: List[np.ndarray],
    col_list: List[np.ndarray],
    tri_list: List[Tuple[int, int, int]],
    pts: List[np.ndarray],
    uvs: Optional[List[Tuple[float, float]]] = None,
    alphas: Optional[List[float]] = None,
    expected_normal: Optional[np.ndarray] = None,
) -> None:
    """Append a planar convex polygon with hard-split facet normals and CCW winding."""
    if len(pts) < 3:
        return
    arr = [np.asarray(p, dtype=np.float64) for p in pts]
    # Compute robust Newell normal for polygon
    n = np.zeros(3, dtype=np.float64)
    for k in range(len(arr)):
        p0 = arr[k]
        p1 = arr[(k + 1) % len(arr)]
        n[0] += (p0[1] - p1[1]) * (p0[2] + p1[2])
        n[1] += (p0[2] - p1[2]) * (p0[0] + p1[0])
        n[2] += (p0[0] - p1[0]) * (p0[1] + p1[1])
    nlen = float(np.linalg.norm(n))
    if nlen < 1e-10:
        return
    n /= nlen

    uv_arr = list(uvs) if uvs is not None else None
    al_arr = list(alphas) if alphas is not None else [1.0] * len(arr)

    if expected_normal is not None and float(np.dot(n, expected_normal)) < 0.0:
        arr.reverse()
        if uv_arr is not None:
            uv_arr.reverse()
        al_arr.reverse()
        n = -n

    if uv_arr is None:
        t, b = _basis_from_normal(n)
        pu = np.array([float(np.dot(p, t)) for p in arr], dtype=np.float64)
        pv = np.array([float(np.dot(p, b)) for p in arr], dtype=np.float64)
        span = max(float(pu.max() - pu.min()), float(pv.max() - pv.min()), 1e-5)
        uv_arr = [
            (float((pu[k] - pu.min()) / span), float((pv[k] - pv.min()) / span))
            for k in range(len(arr))
        ]

    base = len(pos_list)
    nf = n.astype(np.float32)
    for k, p in enumerate(arr):
        pos_list.append(p.astype(np.float32))
        nrm_list.append(nf)
        uv_list.append(np.array(uv_arr[k], dtype=np.float32))
        col_list.append(np.array([1.0, 1.0, 1.0, float(np.clip(al_arr[k], 0.0, 1.0))], dtype=np.float32))

    for k in range(1, len(arr) - 1):
        tri_list.append((base, base + k, base + k + 1))


def _append_beveled_box(
    pos_list: List[np.ndarray],
    nrm_list: List[np.ndarray],
    uv_list: List[np.ndarray],
    col_list: List[np.ndarray],
    tri_list: List[Tuple[int, int, int]],
    center: Tuple[float, float, float],
    size: Tuple[float, float, float],
    bevel: float,
    alpha_fn: Callable[[np.ndarray], float],
) -> None:
    """Append a closed hard-faceted micro-beveled orthogonal box (26 faces, 0 organic curves)."""
    cx, cy, cz = center
    hx, hy, hz = size[0] * 0.5, size[1] * 0.5, size[2] * 0.5
    b = min(bevel, hx * 0.42, hy * 0.42, hz * 0.42)
    ix, iy, iz = hx - b, hy - b, hz - b
    cvec = np.array([cx, cy, cz], dtype=np.float64)

    def vx(sx: int, sy: int, sz: int) -> np.ndarray:
        return cvec + np.array([sx * hx, sy * iy, sz * iz], dtype=np.float64)

    def vy(sx: int, sy: int, sz: int) -> np.ndarray:
        return cvec + np.array([sx * ix, sy * hy, sz * iz], dtype=np.float64)

    def vz(sx: int, sy: int, sz: int) -> np.ndarray:
        return cvec + np.array([sx * ix, sy * iy, sz * hz], dtype=np.float64)

    def add_poly(pts: List[np.ndarray], exp_n: Tuple[float, float, float]) -> None:
        en = np.asarray(exp_n, dtype=np.float64)
        en /= np.linalg.norm(en)
        als = [alpha_fn(p) for p in pts]
        _append_hard_polygon(pos_list, nrm_list, uv_list, col_list, tri_list, pts, alphas=als, expected_normal=en)

    # 6 primary axis-aligned faces
    add_poly([vx(1, -1, 1), vx(1, -1, -1), vx(1, 1, -1), vx(1, 1, 1)], (1, 0, 0))
    add_poly([vx(-1, -1, -1), vx(-1, -1, 1), vx(-1, 1, 1), vx(-1, 1, -1)], (-1, 0, 0))
    add_poly([vy(-1, 1, 1), vy(1, 1, 1), vy(1, 1, -1), vy(-1, 1, -1)], (0, 1, 0))
    add_poly([vy(-1, -1, -1), vy(1, -1, -1), vy(1, -1, 1), vy(-1, -1, 1)], (0, -1, 0))
    add_poly([vz(-1, -1, 1), vz(1, -1, 1), vz(1, 1, 1), vz(-1, 1, 1)], (0, 0, 1))
    add_poly([vz(1, -1, -1), vz(-1, -1, -1), vz(-1, 1, -1), vz(1, 1, -1)], (0, 0, -1))

    # 12 edge-bevel quads (45-degree hard chamfers)
    for sx in (-1, 1):
        for sy in (-1, 1):
            add_poly([vx(sx, sy, -1), vx(sx, sy, 1), vy(sx, sy, 1), vy(sx, sy, -1)], (sx, sy, 0))
    for sx in (-1, 1):
        for sz in (-1, 1):
            add_poly([vx(sx, -1, sz), vx(sx, 1, sz), vz(sx, 1, sz), vz(sx, -1, sz)], (sx, 0, sz))
    for sy in (-1, 1):
        for sz in (-1, 1):
            add_poly([vy(-1, sy, sz), vy(1, sy, sz), vz(1, sy, sz), vz(-1, sy, sz)], (0, sy, sz))

    # 8 corner-bevel triangles
    for sx in (-1, 1):
        for sy in (-1, 1):
            for sz in (-1, 1):
                add_poly([vx(sx, sy, sz), vy(sx, sy, sz), vz(sx, sy, sz)], (sx, sy, sz))


# ---------------------------------------------------------------------------
# Mesh 7: Cyber Dual-Layer Recessed Octahedral Prism Cage
# ---------------------------------------------------------------------------

def build_cyber_octa_cage() -> MeshData:
    pos_list: List[np.ndarray] = []
    nrm_list: List[np.ndarray] = []
    uv_list: List[np.ndarray] = []
    col_list: List[np.ndarray] = []
    tri_list: List[Tuple[int, int, int]] = []

    # Outer hollow recessed octahedral frame (radius ~0.85m, sharp geometric facets)
    r_eq = 0.84
    r_y = 0.90
    outer_verts = [
        np.array([r_eq, 0.0, 0.0]),   # 0: +X
        np.array([-r_eq, 0.0, 0.0]),  # 1: -X
        np.array([0.0, r_y, 0.0]),    # 2: +Y
        np.array([0.0, -r_y, 0.0]),   # 3: -Y
        np.array([0.0, 0.0, r_eq]),   # 4: +Z
        np.array([0.0, 0.0, -r_eq]),  # 5: -Z
    ]
    # 8 outward CCW faces
    octa_faces = [
        (2, 4, 0), (2, 0, 5), (2, 5, 1), (2, 1, 4),
        (3, 0, 4), (3, 5, 0), (3, 1, 5), (3, 4, 1),
    ]

    for i0, i1, i2 in octa_faces:
        tri = [outer_verts[i0], outer_verts[i1], outer_verts[i2]]
        cent = (tri[0] + tri[1] + tri[2]) / 3.0
        fn = np.cross(tri[1] - tri[0], tri[2] - tri[0])
        fn /= np.linalg.norm(fn)
        if float(np.dot(fn, cent)) < 0.0:
            tri.reverse()
            fn = -fn

        # Stepped outer frame -> recessed groove bevel -> wide cutout triangular window -> inner wall
        # Thin crisp structural struts leave clean negative-space windows even in pure silhouette
        t1 = [p + 0.14 * (cent - p) for p in tri]
        t2 = [p + 0.21 * (cent - p) - 0.065 * fn for p in tri]
        t3 = [p + 0.29 * (cent - p) - 0.065 * fn for p in tri]
        tri_back = [p * 0.84 for p in tri]
        cent_back = cent * 0.84
        t4 = [p + 0.29 * (cent_back - p) for p in tri_back]

        for k in range(3):
            kn = (k + 1) % 3
            # 1) Outer sharp prism rim
            _append_hard_polygon(
                pos_list, nrm_list, uv_list, col_list, tri_list,
                [tri[k], tri[kn], t1[kn], t1[k]],
                uvs=[(0.0, 0.0), (1.0, 0.0), (0.85, 0.25), (0.15, 0.25)],
                alphas=[1.0, 1.0, 0.94, 0.94],
                expected_normal=fn,
            )
            # 2) Inward-stepped recessed groove bevel wall
            edge_mid = 0.5 * (t1[k] + t1[kn])
            inward_dir = cent - edge_mid
            inward_dir /= max(float(np.linalg.norm(inward_dir)), 1e-8)
            bevel_n = fn * 0.55 + inward_dir * 0.835
            _append_hard_polygon(
                pos_list, nrm_list, uv_list, col_list, tri_list,
                [t1[k], t1[kn], t2[kn], t2[k]],
                uvs=[(0.15, 0.25), (0.85, 0.25), (0.78, 0.45), (0.22, 0.45)],
                alphas=[0.94, 0.94, 0.70, 0.70],
                expected_normal=bevel_n,
            )
            # 3) Recessed groove floor lip
            _append_hard_polygon(
                pos_list, nrm_list, uv_list, col_list, tri_list,
                [t2[k], t2[kn], t3[kn], t3[k]],
                uvs=[(0.22, 0.45), (0.78, 0.45), (0.70, 0.65), (0.30, 0.65)],
                alphas=[0.70, 0.70, 0.84, 0.84],
                expected_normal=fn,
            )
            # 4) Window inner thickness wall facing window center
            _append_hard_polygon(
                pos_list, nrm_list, uv_list, col_list, tri_list,
                [t3[k], t3[kn], t4[kn], t4[k]],
                uvs=[(0.30, 0.65), (0.70, 0.65), (0.70, 0.88), (0.30, 0.88)],
                alphas=[0.84, 0.84, 0.68, 0.68],
                expected_normal=inward_dir,
            )
            # 5) Inner shell back wall
            _append_hard_polygon(
                pos_list, nrm_list, uv_list, col_list, tri_list,
                [t4[kn], t4[k], tri_back[k], tri_back[kn]],
                uvs=[(0.70, 0.88), (0.30, 0.88), (0.0, 1.0), (1.0, 1.0)],
                alphas=[0.68, 0.68, 0.75, 0.75],
                expected_normal=-fn,
            )

    # Counter-rotated inner sharp octahedral prism core (45 deg around Y)
    # Compact enough to reveal crisp negative-space triangular windows through outer cage silhouette!
    ir_eq = 0.42
    ir_y = 0.48
    c45 = math.cos(math.pi * 0.25)
    s45 = math.sin(math.pi * 0.25)
    inner_verts = [
        np.array([ir_eq * c45, 0.0, ir_eq * s45]),
        np.array([-ir_eq * c45, 0.0, -ir_eq * s45]),
        np.array([0.0, ir_y, 0.0]),
        np.array([0.0, -ir_y, 0.0]),
        np.array([-ir_eq * s45, 0.0, ir_eq * c45]),
        np.array([ir_eq * s45, 0.0, -ir_eq * c45]),
    ]
    for i0, i1, i2 in octa_faces:
        tri = [inner_verts[i0], inner_verts[i1], inner_verts[i2]]
        cent = (tri[0] + tri[1] + tri[2]) / 3.0
        fn = np.cross(tri[1] - tri[0], tri[2] - tri[0])
        fn /= np.linalg.norm(fn)
        if float(np.dot(fn, cent)) < 0.0:
            tri.reverse()
            fn = -fn
        # Subtle faceted bevel step on inner core too
        inner_mid = [p + 0.35 * (cent - p) + 0.035 * fn for p in tri]
        for k in range(3):
            kn = (k + 1) % 3
            _append_hard_polygon(
                pos_list, nrm_list, uv_list, col_list, tri_list,
                [tri[k], tri[kn], inner_mid[kn], inner_mid[k]],
                uvs=[(0.0, 0.0), (1.0, 0.0), (0.75, 0.65), (0.25, 0.65)],
                alphas=[0.95, 0.95, 1.0, 1.0],
                expected_normal=fn,
            )
        _append_hard_polygon(
            pos_list, nrm_list, uv_list, col_list, tri_list,
            inner_mid,
            uvs=[(0.5, 1.0), (0.15, 0.35), (0.85, 0.35)],
            alphas=[1.0, 1.0, 1.0],
            expected_normal=fn,
        )

    return MeshData(
        name="vfx_cyber_octa_cage",
        positions=np.asarray(pos_list, dtype=np.float32),
        normals=np.asarray(nrm_list, dtype=np.float32),
        uvs=np.asarray(uv_list, dtype=np.float32),
        colors=np.asarray(col_list, dtype=np.float32),
        indices=np.asarray(tri_list, dtype=np.uint32),
        double_sided=False,
        uv_convention="faceted_prism",
        description="Dual-layer recessed hard-faceted octahedral prism energy cage with counter-rotated inner crystal core.",
    )


# ---------------------------------------------------------------------------
# Mesh 8: Cyber Data Voxel Shard (Micro-Beveled Stepped Orthogonal Pixel Bar)
# ---------------------------------------------------------------------------

def build_cyber_voxel_shard() -> MeshData:
    pos_list: List[np.ndarray] = []
    nrm_list: List[np.ndarray] = []
    uv_list: List[np.ndarray] = []
    col_list: List[np.ndarray] = []
    tri_list: List[Tuple[int, int, int]] = []

    def alpha_by_z(p: np.ndarray) -> float:
        # Brighter leading front (+Z), slightly attenuated rear tail (-Z)
        t = (float(p[2]) + 0.21) / 0.42
        return float(0.70 + 0.30 * np.clip(t, 0.0, 1.0))

    # 3 fused micro-beveled orthogonal data pixel blocks -> exact 0.24 x 0.14 x 0.42 m bounds
    # Bold stepped digital L/Z-notch pixel-bar silhouette with zero organic curves
    _append_beveled_box(
        pos_list, nrm_list, uv_list, col_list, tri_list,
        center=(-0.050, -0.015, -0.075),
        size=(0.14, 0.11, 0.27),
        bevel=0.011,
        alpha_fn=alpha_by_z,
    )
    _append_beveled_box(
        pos_list, nrm_list, uv_list, col_list, tri_list,
        center=(0.045, 0.015, 0.080),
        size=(0.15, 0.11, 0.26),
        bevel=0.011,
        alpha_fn=alpha_by_z,
    )
    _append_beveled_box(
        pos_list, nrm_list, uv_list, col_list, tri_list,
        center=(-0.025, 0.035, -0.105),
        size=(0.11, 0.07, 0.15),
        bevel=0.009,
        alpha_fn=alpha_by_z,
    )

    return MeshData(
        name="vfx_cyber_voxel_shard",
        positions=np.asarray(pos_list, dtype=np.float32),
        normals=np.asarray(nrm_list, dtype=np.float32),
        uvs=np.asarray(uv_list, dtype=np.float32),
        colors=np.asarray(col_list, dtype=np.float32),
        indices=np.asarray(tri_list, dtype=np.uint32),
        double_sided=False,
        uv_convention="box_planar",
        description="Micro-beveled stepped orthogonal digital data voxel shard (0.24x0.14x0.42m) with hard-edge normals.",
    )


# ---------------------------------------------------------------------------
# Mesh 9: Cyber Vertical Laser Beam (Hex Core + Crossed Energy Fins)
# ---------------------------------------------------------------------------

def build_cyber_laser_beam() -> MeshData:
    pos_list: List[np.ndarray] = []
    nrm_list: List[np.ndarray] = []
    uv_list: List[np.ndarray] = []
    col_list: List[np.ndarray] = []
    tri_list: List[Tuple[int, int, int]] = []

    height = 2.60
    r_max = 0.12
    r_core = 0.056
    n_y = 26
    v_vals = np.linspace(0.0, 1.0, n_y, dtype=np.float64)

    def beam_alpha_v(v: float) -> float:
        a_bot = float(_smoothstep(0.0, 0.12, np.array([v]))[0])
        a_top = float(1.0 - _smoothstep(0.84, 1.0, np.array([v]))[0])
        return a_bot * a_top

    def fin_half_width(v: float) -> float:
        # Sleek narrow laser shaft with 3 crisp cyber emitter/focus collar flares up to r_max=0.12
        base_w = 0.090
        flare_base = 0.032 * math.exp(-((v - 0.12) / 0.045) ** 2)
        flare_mid1 = 0.030 * math.exp(-((v - 0.44) / 0.035) ** 2)
        flare_mid2 = 0.028 * math.exp(-((v - 0.74) / 0.035) ** 2)
        taper_top = 1.0 - 0.45 * float(_smoothstep(0.86, 1.0, np.array([v]))[0])
        return min(r_max, (base_w + flare_base + flare_mid1 + flare_mid2) * taper_top)

    # Part A: Slim 6-sided vertical hexagonal laser prism core (hard faceted sides)
    hex_angles = [k * (math.pi / 3.0) for k in range(6)]
    for k in range(6):
        a0 = hex_angles[k]
        a1 = hex_angles[(k + 1) % 6]
        u0 = k / 6.0
        u1 = (k + 1) / 6.0
        c0, s0 = math.cos(a0), math.sin(a0)
        c1, s1 = math.cos(a1), math.sin(a1)
        mid_a = a0 + math.pi / 6.0
        face_n = np.array([math.cos(mid_a), 0.0, math.sin(mid_a)], dtype=np.float64)

        for j in range(n_y - 1):
            v0, v1 = float(v_vals[j]), float(v_vals[j + 1])
            y0, y1 = v0 * height, v1 * height
            r0 = r_core * (1.0 - 0.28 * float(_smoothstep(0.86, 1.0, np.array([v0]))[0]))
            r1 = r_core * (1.0 - 0.28 * float(_smoothstep(0.86, 1.0, np.array([v1]))[0]))
            al0, al1 = beam_alpha_v(v0), beam_alpha_v(v1)
            p00 = np.array([r0 * c0, y0, r0 * s0])
            p10 = np.array([r0 * c1, y0, r0 * s1])
            p11 = np.array([r1 * c1, y1, r1 * s1])
            p01 = np.array([r1 * c0, y1, r1 * s0])
            _append_hard_polygon(
                pos_list, nrm_list, uv_list, col_list, tri_list,
                [p00, p01, p11, p10],
                uvs=[(u0, v0), (u0, v1), (u1, v1), (u1, v0)],
                alphas=[al0, al1, al1, al0],
                expected_normal=face_n,
            )

    # Part B: Two orthogonal crossed vertical razor-thin laser cut planes (XY and ZY)
    plane_specs = [
        (np.array([1.0, 0.0, 0.0]), np.array([0.0, 0.0, 1.0])),
        (np.array([0.0, 0.0, 1.0]), np.array([-1.0, 0.0, 0.0])),
    ]
    u_cols = [0.0, 0.5, 1.0]
    u_edge_alpha = [0.78, 1.0, 0.78]

    for axis_dir, plane_n in plane_specs:
        for j in range(n_y - 1):
            v0, v1 = float(v_vals[j]), float(v_vals[j + 1])
            y0, y1 = v0 * height, v1 * height
            w0, w1 = fin_half_width(v0), fin_half_width(v1)
            al0, al1 = beam_alpha_v(v0), beam_alpha_v(v1)

            for ci in range(len(u_cols) - 1):
                uc0, uc1 = u_cols[ci], u_cols[ci + 1]
                s0 = (uc0 - 0.5) * 2.0
                s1 = (uc1 - 0.5) * 2.0
                p00 = axis_dir * (s0 * w0) + np.array([0.0, y0, 0.0])
                p10 = axis_dir * (s1 * w0) + np.array([0.0, y0, 0.0])
                p11 = axis_dir * (s1 * w1) + np.array([0.0, y1, 0.0])
                p01 = axis_dir * (s0 * w1) + np.array([0.0, y1, 0.0])
                _append_hard_polygon(
                    pos_list, nrm_list, uv_list, col_list, tri_list,
                    [p00, p10, p11, p01],
                    uvs=[(uc0, v0), (uc1, v0), (uc1, v1), (uc0, v1)],
                    alphas=[
                        al0 * u_edge_alpha[ci],
                        al0 * u_edge_alpha[ci + 1],
                        al1 * u_edge_alpha[ci + 1],
                        al1 * u_edge_alpha[ci],
                    ],
                    expected_normal=plane_n,
                )

    return MeshData(
        name="vfx_cyber_laser_beam",
        positions=np.asarray(pos_list, dtype=np.float32),
        normals=np.asarray(nrm_list, dtype=np.float32),
        uvs=np.asarray(uv_list, dtype=np.float32),
        colors=np.asarray(col_list, dtype=np.float32),
        indices=np.asarray(tri_list, dtype=np.uint32),
        double_sided=True,
        uv_convention="beam_v_height",
        description="Slim vertical hexagonal-core and crossed-fin cyber laser beam (r=0.12m, h=2.6m) with smooth top/bottom alpha fade.",
    )


# ---------------------------------------------------------------------------
# Mesh 10: Cyber True Hexagonal Holographic Scan Ring (6 Straight Edges)
# ---------------------------------------------------------------------------

def build_cyber_hex_ring() -> MeshData:
    r_in = 0.78
    r_out = 1.32
    sub_per_edge = 4  # Collinear subdivisions along each of the 6 straight edges
    n_u = 6 * sub_per_edge
    v_levels = np.array([0.0, 0.12, 0.28, 0.50, 0.72, 0.88, 1.0], dtype=np.float64)
    n_v = len(v_levels)

    # Exact 6 unit hexagon corners
    corners = [
        np.array([math.cos(k * math.pi / 3.0), 0.0, math.sin(k * math.pi / 3.0)], dtype=np.float64)
        for k in range(6)
    ]

    positions = np.zeros((n_v, n_u + 1, 3), dtype=np.float64)
    normals = np.zeros((n_v, n_u + 1, 3), dtype=np.float32)
    uvs = np.zeros((n_v, n_u + 1, 2), dtype=np.float32)
    colors = np.ones((n_v, n_u + 1, 4), dtype=np.float32)

    for j, v in enumerate(v_levels):
        r = r_in + (r_out - r_in) * float(v)
        a_in = float(_smoothstep(0.0, 0.24, np.array([v]))[0])
        a_out = float(1.0 - _smoothstep(0.76, 1.0, np.array([v]))[0])
        alpha_v = a_in * a_out

        for i in range(n_u + 1):
            u = i / n_u
            if i == n_u:
                edge_pt = corners[0]
            else:
                edge_idx = i // sub_per_edge
                t = (i % sub_per_edge) / sub_per_edge
                c0 = corners[edge_idx]
                c1 = corners[(edge_idx + 1) % 6]
                # Strict linear interpolation -> 100% straight hexagonal edges
                edge_pt = (1.0 - t) * c0 + t * c1
            positions[j, i] = edge_pt * r
            normals[j, i] = (0.0, 1.0, 0.0)
            uvs[j, i] = (float(u), float(v))
            colors[j, i, 3] = alpha_v

    pos_flat = positions.reshape(-1, 3).astype(np.float32)
    nrm_flat = normals.reshape(-1, 3).astype(np.float32)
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
            # +Y upward CCW winding in rhs_y_up
            tris.append((a, b, c))
            tris.append((a, c, d))

    return MeshData(
        name="vfx_cyber_hex_ring",
        positions=pos_flat,
        normals=nrm_flat,
        uvs=uv_flat,
        colors=col_flat,
        indices=np.asarray(tris, dtype=np.uint32),
        double_sided=True,
        uv_convention="hex_ring",
        description="True 6-straight-edge sharp-corner hexagonal holographic scan ring (r_in=0.78m, r_out=1.32m).",
    )


# ---------------------------------------------------------------------------
# Mesh 11: Ink-Wash Asymmetric Sweeping Splash Fan Cluster (4 Open Sheets)
# ---------------------------------------------------------------------------

def build_ink_splash_fan() -> MeshData:
    # 4 asymmetric staggered curling ink-splash fan sheets (completely open, non-spherical!)
    fan_specs = [
        # (azim_start_deg, azim_sweep_deg, r_start, r_end, y_start, y_peak, y_end, max_w, roll_start_deg, roll_end_deg, curl)
        (10.0,  82.0, 0.22, 1.12, 0.08, 1.20, 1.34, 0.58,  20.0,  56.0, 0.15),  # Hero tall rising wave fan
        (114.0, 92.0, 0.24, 1.14, 0.06, 0.84, 0.72, 0.62, -24.0,  26.0, 0.16),  # Wide sweeping mid-arc fan
        (214.0, 74.0, 0.20, 0.98, 0.16, 1.08, 1.26, 0.46,  34.0, -24.0, 0.13),  # High flicking counter-whip fan
        (296.0, 86.0, 0.24, 1.10, 0.03, 0.64, 0.52, 0.54, -32.0,  14.0, 0.15),  # Sweeping low-mid trailing splash fan
    ]

    n_u = 30
    n_v = 9
    u_vals = np.linspace(0.0, 1.0, n_u, dtype=np.float64)
    v_vals = np.linspace(0.0, 1.0, n_v, dtype=np.float64)

    all_pos: List[np.ndarray] = []
    all_nrm: List[np.ndarray] = []
    all_uv: List[np.ndarray] = []
    all_col: List[np.ndarray] = []
    all_idx: List[np.ndarray] = []
    vert_offset = 0

    for f_idx, (az0_d, az_sw_d, r0, r1, y0, yp, y1, max_w, rl0_d, rl1_d, curl) in enumerate(fan_specs):
        az0 = math.radians(az0_d)
        az_sw = math.radians(az_sw_d)
        rl0 = math.radians(rl0_d)
        rl1 = math.radians(rl1_d)

        pos = np.zeros((n_u, n_v, 3), dtype=np.float64)
        uv = np.zeros((n_u, n_v, 2), dtype=np.float32)
        col = np.ones((n_u, n_v, 4), dtype=np.float32)

        for i, u in enumerate(u_vals):
            # Curved calligraphic sweep along azimuth & radius
            theta = az0 + az_sw * (u ** 0.90) + 0.14 * math.sin(math.pi * u)
            rad = r0 + (r1 - r0) * (u ** 0.78) + 0.06 * math.sin(math.pi * u)
            # Quadratic Bezier arc in Y for graceful rising & curling splash trajectory
            y_spine = ((1.0 - u) ** 2) * y0 + 2.0 * (1.0 - u) * u * yp + (u ** 2) * y1

            # Expressive fan width: slender root -> bold ink belly -> sharp non-degenerate flicked tip
            tip_floor = 0.036
            belly = math.sin(math.pi * (u ** 0.68)) ** 1.05
            ink_ripple = 1.0 + 0.13 * math.sin(3.5 * math.pi * u + f_idx * 1.1)
            width = tip_floor + (max_w - tip_floor) * belly * ink_ripple

            rad_dir = np.array([math.cos(theta), 0.0, math.sin(theta)], dtype=np.float64)
            tan_dir = np.array([-math.sin(theta), 0.0, math.cos(theta)], dtype=np.float64)
            up_dir = np.array([0.0, 1.0, 0.0], dtype=np.float64)

            roll = rl0 * (1.0 - u) + rl1 * u + 0.18 * math.sin(2.0 * math.pi * u)
            # Fan blade spreads primarily across vertical/tilted plane with dynamic roll
            w_dir = up_dir * math.cos(roll) + rad_dir * math.sin(roll)
            n_dir = -up_dir * math.sin(roll) + rad_dir * math.cos(roll)
            # Subtle forward twist into tangent
            w_dir = w_dir * 0.94 + tan_dir * 0.16
            w_dir /= np.linalg.norm(w_dir)
            n_dir = np.cross(tan_dir, w_dir)
            n_dir /= max(float(np.linalg.norm(n_dir)), 1e-8)

            spine = rad_dir * rad + up_dir * y_spine

            a_root = float(0.18 + 0.82 * _smoothstep(0.0, 0.16, np.array([u]))[0])
            a_tip = float(1.0 - _smoothstep(0.68, 1.0, np.array([u]))[0])
            a_u = a_root * a_tip

            for j, v in enumerate(v_vals):
                # Asymmetric fan offset (more flare toward outer crest v=1)
                s_v = v - 0.36
                camber = curl * width * math.sin(math.pi * v)
                # Slight scalloped ink crest along outer edge
                edge_jag = 0.045 * width * (v ** 2) * math.sin(5.0 * math.pi * u + f_idx * 1.7)
                p = spine + w_dir * (s_v * width + edge_jag) + n_dir * camber
                pos[i, j] = p
                uv[i, j] = (float(u), float(v))

                a_v = float(
                    _smoothstep(0.0, 0.14, np.array([v]))[0]
                    * (1.0 - _smoothstep(0.86, 1.0, np.array([v]))[0])
                )
                col[i, j, 3] = max(0.0, min(1.0, a_u * a_v))

        pos_flat = pos.reshape(-1, 3)
        tris: List[Tuple[int, int, int]] = []
        for i in range(n_u - 1):
            for j in range(n_v - 1):
                a = i * n_v + j
                b = (i + 1) * n_v + j
                c = (i + 1) * n_v + (j + 1)
                d = i * n_v + (j + 1)
                tris.append((a, b, c))
                tris.append((a, c, d))
        idx_arr = np.asarray(tris, dtype=np.uint32)
        nrm_flat = _compute_smooth_normals(pos_flat, idx_arr)

        all_pos.append(pos_flat)
        all_nrm.append(nrm_flat)
        all_uv.append(uv.reshape(-1, 2))
        all_col.append(col.reshape(-1, 4))
        all_idx.append(idx_arr + vert_offset)
        vert_offset += pos_flat.shape[0]

    merged_pos = np.concatenate(all_pos, axis=0)
    # Normalize gracefully to match target radius ~1.15m and height ~1.35m, grounded at y >= 0
    min_y = float(merged_pos[:, 1].min())
    merged_pos[:, 1] -= min_y
    cur_h = max(float(merged_pos[:, 1].max()), 1e-5)
    cur_r = max(float(np.sqrt(merged_pos[:, 0] ** 2 + merged_pos[:, 2] ** 2).max()), 1e-5)
    merged_pos[:, 0] *= 1.15 / cur_r
    merged_pos[:, 2] *= 1.15 / cur_r
    merged_pos[:, 1] *= 1.35 / cur_h

    merged_pos_f32 = merged_pos.astype(np.float32)
    merged_idx = np.concatenate(all_idx, axis=0).astype(np.uint32)
    merged_nrm = _compute_smooth_normals(merged_pos_f32, merged_idx)

    return MeshData(
        name="vfx_ink_splash_fan",
        positions=merged_pos_f32,
        normals=merged_nrm,
        uvs=np.concatenate(all_uv, axis=0).astype(np.float32),
        colors=np.concatenate(all_col, axis=0).astype(np.float32),
        indices=merged_idx,
        double_sided=True,
        uv_convention="ribbon_u_length",
        description="Asymmetric 4-sheet curved calligraphic ink-wash splash fan cluster (open, non-spherical, r=1.15m, h=1.35m).",
    )


# ---------------------------------------------------------------------------
# Mesh 12: Ink-Wash Ground-Hugging Open Spiral Brush Wave Ribbon
# ---------------------------------------------------------------------------

def build_ink_brush_wave() -> MeshData:
    n_u = 84
    n_v = 11
    u_vals = np.linspace(0.0, 1.0, n_u, dtype=np.float64)
    v_vals = np.linspace(0.0, 1.0, n_v, dtype=np.float64)

    arc_start = math.radians(-20.0)
    arc_span = math.radians(305.0)  # Open spiral (non-closed!)

    positions = np.zeros((n_u, n_v, 3), dtype=np.float64)
    uvs = np.zeros((n_u, n_v, 2), dtype=np.float32)
    colors = np.ones((n_u, n_v, 4), dtype=np.float32)

    for i, u in enumerate(u_vals):
        theta = arc_start + u * arc_span

        # Minimum non-degenerate width strictly >= 0.024m (> 0.018m requirement)
        min_w = 0.024
        belly = (math.sin(math.pi * (u ** 0.78)) ** 1.15) * (1.0 + 0.14 * math.sin(3.0 * math.pi * u + 0.35))
        width = min_w + 0.36 * max(0.0, belly)

        # Spiral center expands from r_in=0.35m at start to r_out=1.30m at outer flick
        r_center = 0.362 + 0.926 * (u ** 0.88)
        r_inner = max(0.35, r_center - 0.5 * width)
        r_outer = min(1.30, r_inner + width)
        # Re-enforce minimum width >= 0.024m after clamping
        if r_outer - r_inner < min_w:
            r_inner = r_outer - min_w

        # Ground-hugging gentle wave Y in [0.02, 0.32m]
        wave_y = (
            0.020
            + 0.245 * math.sin(math.pi * u)
            + 0.055 * math.sin(2.5 * math.pi * u + 0.35) * math.sin(math.pi * u)
        )

        a_u = float(
            _smoothstep(0.0, 0.15, np.array([u]))[0]
            * (1.0 - _smoothstep(0.84, 1.0, np.array([u]))[0])
        )

        ct, st = math.cos(theta), math.sin(theta)
        for j, v in enumerate(v_vals):
            r = r_inner + (r_outer - r_inner) * v
            # Subtle outer-edge brushstroke crest lift & arch camber
            y = wave_y + 0.075 * math.sin(math.pi * u) * (v ** 1.35) + 0.022 * math.sin(math.pi * v)
            y = max(0.02, min(0.32, y))
            positions[i, j] = (r * ct, y, r * st)
            uvs[i, j] = (float(u), float(v))

            a_v = float(
                _smoothstep(0.0, 0.14, np.array([v]))[0]
                * (1.0 - _smoothstep(0.86, 1.0, np.array([v]))[0])
            )
            colors[i, j, 3] = max(0.0, min(1.0, a_u * a_v))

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
            # +Y upward CCW winding in rhs_y_up
            tris.append((a, b, c))
            tris.append((a, c, d))
    indices = np.asarray(tris, dtype=np.uint32)
    normals = _compute_smooth_normals(pos_flat, indices)

    return MeshData(
        name="vfx_ink_brush_wave",
        positions=pos_flat,
        normals=normals,
        uvs=uv_flat,
        colors=col_flat,
        indices=indices,
        double_sided=True,
        uv_convention="ribbon_u_length",
        description="Ground-hugging open spiral calligraphy brushstroke wave (r=0.35..1.30m, Y=0.02..0.32m, tapered non-degenerate tips).",
    )


# ---------------------------------------------------------------------------
# Mesh 13: Anime Cel Comic Impact Spikes Star Core (12 Staggered 3D Spikes)
# ---------------------------------------------------------------------------

def build_cel_impact_spikes() -> MeshData:
    pos_list: List[np.ndarray] = []
    nrm_list: List[np.ndarray] = []
    uv_list: List[np.ndarray] = []
    col_list: List[np.ndarray] = []
    tri_list: List[Tuple[int, int, int]] = []

    # 12 curated staggered radial spikes: (azim_deg, elev_deg, length, base_r, roll_deg)
    spike_specs = [
        # 4 Hero long spikes
        (12.0,   18.0, 1.15, 0.21, 15.0),
        (108.0, -12.0, 1.12, 0.20, 42.0),
        (215.0,  26.0, 1.10, 0.19, 28.0),
        (305.0, -22.0, 1.08, 0.19, 60.0),
        # 4 Secondary mid spikes
        (58.0,   58.0, 0.94, 0.16, 10.0),
        (162.0,  46.0, 0.88, 0.15, 35.0),
        (260.0, -52.0, 0.90, 0.16, 52.0),
        (350.0,  68.0, 0.84, 0.14, 22.0),
        # 4 Short punchy accent spikes
        (42.0,  -48.0, 0.72, 0.13, 48.0),
        (148.0, -58.0, 0.68, 0.12, 18.0),
        (248.0,  56.0, 0.64, 0.12, 70.0),
        (322.0,  12.0, 0.58, 0.11, 30.0),
    ]

    # Compact faceted octahedral central core bridging all spike roots
    cr = 0.24
    c_verts = [
        np.array([cr, 0.0, 0.0]), np.array([-cr, 0.0, 0.0]),
        np.array([0.0, cr, 0.0]), np.array([0.0, -cr, 0.0]),
        np.array([0.0, 0.0, cr]), np.array([0.0, 0.0, -cr]),
    ]
    c_faces = [
        (2, 4, 0), (2, 0, 5), (2, 5, 1), (2, 1, 4),
        (3, 0, 4), (3, 5, 0), (3, 1, 5), (3, 4, 1),
    ]
    for i0, i1, i2 in c_faces:
        tri = [c_verts[i0], c_verts[i1], c_verts[i2]]
        cent = (tri[0] + tri[1] + tri[2]) / 3.0
        _append_hard_polygon(
            pos_list, nrm_list, uv_list, col_list, tri_list,
            tri,
            uvs=[(0.5, 0.0), (0.0, 0.2), (1.0, 0.2)],
            alphas=[1.0, 1.0, 1.0],
            expected_normal=cent,
        )

    n_sides = 4  # Sharp 4-sided diamond comic spike cross-section
    n_seg = 5
    t_vals = np.linspace(0.0, 1.0, n_seg + 1, dtype=np.float64)
    r_tip = 0.012  # Razor sharp visually, non-zero cap area (> 1e-4 >> 1e-6)

    for az_d, el_d, length, base_r, roll_d in spike_specs:
        az = math.radians(az_d)
        el = math.radians(el_d)
        axis = np.array([
            math.cos(az) * math.cos(el),
            math.sin(el),
            math.sin(az) * math.cos(el),
        ], dtype=np.float64)
        axis /= np.linalg.norm(axis)

        t_dir, b_dir = _basis_from_normal(axis)
        roll = math.radians(roll_d)
        u_dir = t_dir * math.cos(roll) + b_dir * math.sin(roll)
        v_dir = -t_dir * math.sin(roll) + b_dir * math.cos(roll)

        d_start = 0.09
        rings: List[List[np.ndarray]] = []
        alphas_ring: List[float] = []
        for t in t_vals:
            dist = d_start + (length - d_start) * float(t)
            # Concave anime star-spike taper for snappy silhouette
            rad = r_tip + (base_r - r_tip) * ((1.0 - float(t)) ** 1.32)
            ring: List[np.ndarray] = []
            for s in range(n_sides):
                ang = s * (2.0 * math.pi / n_sides)
                # Slight 2:1.35 aspect asymmetry on diamond cross-section makes blade sharper
                rx = rad * (1.12 if s % 2 == 0 else 0.88)
                p = axis * dist + (u_dir * math.cos(ang) + v_dir * math.sin(ang)) * rx
                ring.append(p)
            rings.append(ring)
            # Root white (alpha=1.0), smooth fade to 0.0 at tip
            alphas_ring.append(float(1.0 - _smoothstep(0.28, 1.0, np.array([t]))[0]))

        # Side quads (hard-faceted comic shading)
        for seg in range(n_seg):
            v0, v1 = float(t_vals[seg]), float(t_vals[seg + 1])
            al0, al1 = alphas_ring[seg], alphas_ring[seg + 1]
            for s in range(n_sides):
                sn = (s + 1) % n_sides
                p00 = rings[seg][s]
                p10 = rings[seg][sn]
                p11 = rings[seg + 1][sn]
                p01 = rings[seg + 1][s]
                # Outward normal hint from ring center
                mid = 0.25 * (p00 + p10 + p11 + p01)
                c_axis = axis * float(np.dot(mid, axis))
                exp_n = mid - c_axis
                _append_hard_polygon(
                    pos_list, nrm_list, uv_list, col_list, tri_list,
                    [p00, p10, p11, p01],
                    uvs=[(s / n_sides, v0), ((s + 1) / n_sides, v0), ((s + 1) / n_sides, v1), (s / n_sides, v1)],
                    alphas=[al0, al0, al1, al1],
                    expected_normal=exp_n,
                )

        # Non-degenerate flat tip cap (area > 1e-4)
        _append_hard_polygon(
            pos_list, nrm_list, uv_list, col_list, tri_list,
            rings[-1],
            uvs=[(0.0, 1.0), (0.33, 1.0), (0.66, 1.0), (1.0, 1.0)],
            alphas=[alphas_ring[-1]] * n_sides,
            expected_normal=axis,
        )
        # Base cap (inside core, ensures closed solid spike)
        _append_hard_polygon(
            pos_list, nrm_list, uv_list, col_list, tri_list,
            list(reversed(rings[0])),
            uvs=[(0.0, 0.0), (0.33, 0.0), (0.66, 0.0), (1.0, 0.0)],
            alphas=[alphas_ring[0]] * n_sides,
            expected_normal=-axis,
        )

    return MeshData(
        name="vfx_cel_impact_spikes",
        positions=np.asarray(pos_list, dtype=np.float32),
        normals=np.asarray(nrm_list, dtype=np.float32),
        uvs=np.asarray(uv_list, dtype=np.float32),
        colors=np.asarray(col_list, dtype=np.float32),
        indices=np.asarray(tri_list, dtype=np.uint32),
        double_sided=False,
        uv_convention="spike_v_length",
        description="3D anime comic impact flash star core with 12 staggered sharp polygonal spikes (r=1.15m, root white -> tip fade).",
    )


# ---------------------------------------------------------------------------
# Mesh 14: Dark Fantasy Torn Shockwave Blast Crown Shell
# ---------------------------------------------------------------------------

def build_fantasy_blast_crown() -> MeshData:
    n_u = 84  # radial segments (+1 seam column)
    n_v = 28  # bottom-to-jagged-rim segments

    r_bot = 0.45
    r_top_target = 1.25
    h_target = 1.45

    # Precompute irregular jagged crown peak profile around azimuth (exact periodicity at u=0,1)
    u_grid = np.linspace(0.0, 1.0, n_u + 1, dtype=np.float64)
    thetas = u_grid * 2.0 * math.pi
    raw_wave = (
        0.54 * np.sin(7.0 * thetas + 0.35)
        + 0.28 * np.sin(11.0 * thetas - 1.05)
        + 0.18 * np.cos(3.0 * thetas + 0.75)
    )
    w_min, w_max = float(raw_wave.min()), float(raw_wave.max())
    w_norm = (raw_wave - w_min) / max(w_max - w_min, 1e-6)
    jagged_peaks = w_norm ** 1.90  # Razor-sharp gothic peaks & deep torn valleys in [0, 1]

    # Top rim height varies dramatically from ~0.64m (deep torn valleys) up to 1.45m (tallest jagged peaks)
    y_top_profile = 0.64 + (h_target - 0.64) * jagged_peaks
    # Precompute raw top radii to scale accurately to r_top_target=1.25m
    top_flute = 0.075 * np.sin(7.0 * thetas + 0.35) + 0.032 * np.sin(11.0 * thetas - 1.05)

    positions = np.zeros((n_v, n_u + 1, 3), dtype=np.float64)
    uvs = np.zeros((n_v, n_u + 1, 2), dtype=np.float32)
    colors = np.ones((n_v, n_u + 1, 4), dtype=np.float32)

    for j in range(n_v):
        v = j / (n_v - 1)
        # Tight bottom -> explosive outward flare -> dramatic curling crown rim
        base_r = r_bot + 0.54 * (v ** 1.45) + 0.22 * (v ** 3.1)

        a_bot = float(0.28 + 0.72 * _smoothstep(0.0, 0.10, np.array([v]))[0])
        a_top = float(1.0 - _smoothstep(0.62, 1.0, np.array([v]))[0])
        alpha_v = a_bot * a_top

        for i in range(n_u + 1):
            u = float(u_grid[i])
            theta = float(thetas[i])
            jp = float(jagged_peaks[i])
            # Upper rim flares even further outward at torn peak tips
            r = base_r + (v ** 2.2) * (0.11 * jp) + (v ** 1.2) * float(top_flute[i])
            # Slight curl-over roll right at the very top of tall peaks
            y_curl = -0.055 * (v ** 4.0) * (0.4 + 0.6 * jp)
            y = (v ** 0.92) * float(y_top_profile[i]) + y_curl
            if j == 0:
                y = 0.0
                r = r_bot

            positions[j, i] = (r * math.cos(theta), max(0.0, y), r * math.sin(theta))
            uvs[j, i] = (u, float(v))
            colors[j, i, 3] = alpha_v

    # Normalize exact peak top radius to 1.25m while keeping bottom radius pinned at 0.45m, and max Y = 1.45m
    rad_xz = np.sqrt(positions[:, :, 0] ** 2 + positions[:, :, 2] ** 2)
    cur_max_r = float(rad_xz.max())
    if cur_max_r > r_bot + 1e-5:
        scale_r = (r_top_target - r_bot) / (cur_max_r - r_bot)
        for j in range(1, n_v):
            for i in range(n_u + 1):
                r_old = float(rad_xz[j, i])
                r_new = r_bot + (r_old - r_bot) * scale_r
                factor = r_new / max(r_old, 1e-8)
                positions[j, i, 0] *= factor
                positions[j, i, 2] *= factor
    cur_max_y = float(positions[:, :, 1].max())
    if cur_max_y > 1e-5:
        positions[:, :, 1] *= h_target / cur_max_y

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
        name="vfx_fantasy_blast_crown",
        positions=pos_flat,
        normals=normals,
        uvs=uv_flat,
        colors=col_flat,
        indices=indices,
        double_sided=True,
        uv_convention="standard",
        description="Dark-fantasy open shockwave blast crown shell with tight base (r=0.45m), violently flaring jagged rim (r=1.25m, h=1.45m), and crest alpha fade.",
    )


MESH_BUILDERS: Dict[str, Callable[[], MeshData]] = {
    "vfx_cel_cloud_sphere": build_cel_cloud_sphere,
    "vfx_cel_cloud_cluster": build_cel_cloud_cluster,
    "vfx_ink_swept_ribbon": build_ink_swept_ribbon,
    "vfx_spiral_vortex_shell": build_spiral_vortex_shell,
    "vfx_shattered_rock_chunk": build_shattered_rock_chunk,
    "vfx_polar_shock_disc": build_polar_shock_disc,
    "vfx_cyber_octa_cage": build_cyber_octa_cage,
    "vfx_cyber_voxel_shard": build_cyber_voxel_shard,
    "vfx_cyber_laser_beam": build_cyber_laser_beam,
    "vfx_cyber_hex_ring": build_cyber_hex_ring,
    "vfx_ink_splash_fan": build_ink_splash_fan,
    "vfx_ink_brush_wave": build_ink_brush_wave,
    "vfx_cel_impact_spikes": build_cel_impact_spikes,
    "vfx_fantasy_blast_crown": build_fantasy_blast_crown,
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
        description="Generate 14 modern stylized 3D VFX meshes as Wavefront .obj and glTF 2.0 .glb."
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
