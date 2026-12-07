#!/usr/bin/env python3
"""
VFX-Forge Procedural Low-Poly Base VFX Mesh Generator (CC0-1.0)
Generates clean, game-ready OBJ meshes in AssetPool/03_Meshes/ with:
  - Triangle count strictly within [64, 512]
  - Smooth outward vertex normals (vn)
  - Clean [0, 1] UV unwrapping tailored for URP Mesh_Erosion_Scroll shaders

Meshes generated:
  1. vfx_mesh_slash_arc_180.obj  - 180-deg tapered crescent slash arc (U=along arc, V=radial inner->outer)
  2. vfx_mesh_slash_arc_240.obj  - 240-deg wide sweeping slash arc (U=along arc, V=radial inner->outer)
  3. vfx_mesh_shield_dome.obj    - Hemispherical Fresnel energy shield dome (U=azimuth, V=base->apex)
  4. vfx_mesh_beam_cylinder.obj  - Dual-layer beam/pillar cylinder (outer sheath + inner core, seamless V scroll)
  5. vfx_mesh_tornado_cone.obj   - Helical twisted ascending vortex cone (seamless swirling UV)
  6. vfx_mesh_shockwave_ring.obj - Ground-hugging radial shockwave ring (U=circumference, V=inner->outer)
"""

import json
import math
from pathlib import Path


def normalize(vx: float, vy: float, vz: float) -> tuple[float, float, float]:
    length = math.sqrt(vx * vx + vy * vy + vz * vz)
    if length < 1e-8:
        return (0.0, 1.0, 0.0)
    return (vx / length, vy / length, vz / length)


def write_obj(
    path: Path,
    name: str,
    verts: list[tuple[float, float, float]],
    uvs: list[tuple[float, float]],
    normals: list[tuple[float, float, float]],
    tris: list[tuple[int, int, int]],
) -> dict:
    assert len(verts) == len(uvs) == len(normals), "Per-vertex arrays must match"
    assert 64 <= len(tris) <= 512, f"{name}: tri count {len(tris)} outside [64, 512]"

    xs = [v[0] for v in verts]
    ys = [v[1] for v in verts]
    zs = [v[2] for v in verts]
    us = [uv[0] for uv in uvs]
    vs = [uv[1] for uv in uvs]
    assert -1e-6 <= min(us) and max(us) <= 1.0 + 1e-6, f"{name}: U out of [0,1]"
    assert -1e-6 <= min(vs) and max(vs) <= 1.0 + 1e-6, f"{name}: V out of [0,1]"

    lines = [
        f"# VFX-Forge Procedural Base VFX Mesh (CC0-1.0)",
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


def build_slash_arc(arc_deg: float, seg_u: int, seg_v: int = 3):
    """
    Crescent blade slash arc on XZ plane (Y-up Unity convention):
    - Tapered smoothly at both leading (u=1) and trailing (u=0) tips
    - Subtle vertical arch camber so it reads cleanly from both 50-deg ARPG and 3/4 cameras
    - U: [0..1] strictly along sweep arc; V: [0..1] from inner edge to outer cutting edge
    """
    arc_rad = math.radians(arc_deg)
    start_ang = -arc_rad * 0.5
    verts, uvs, normals, tris = [], [], [], []

    for iu in range(seg_u + 1):
        u = iu / seg_u
        ang = start_ang + u * arc_rad
        # Asymmetric blade taper: sharp leading tip, elongated trailing tail
        taper = math.sin(u * math.pi) ** 0.65
        width = 0.04 + 0.58 * taper
        r_outer = 1.0 + 0.08 * math.sin(u * math.pi)
        r_inner = max(0.20, r_outer - width)

        ca, sa = math.cos(ang), math.sin(ang)
        for iv in range(seg_v + 1):
            v = iv / seg_v
            r = r_inner + (r_outer - r_inner) * v
            # Gentle camber lift at mid-blade for volumetric silhouette
            y = 0.06 * math.sin(v * math.pi) * taper
            x = r * ca
            z = r * sa
            verts.append((x, y, z))
            uvs.append((u, v))
            # Smooth upward-tilted normal for top-down & 3/4 rim visibility
            nx, ny, nz = normalize(ca * (v - 0.5) * 0.35, 1.0, sa * (v - 0.5) * 0.35)
            normals.append((nx, ny, nz))

    stride = seg_v + 1
    for iu in range(seg_u):
        for iv in range(seg_v):
            a = iu * stride + iv
            b = (iu + 1) * stride + iv
            c = (iu + 1) * stride + (iv + 1)
            d = iu * stride + (iv + 1)
            tris.append((a, c, b))
            tris.append((a, d, c))
    return verts, uvs, normals, tris


def build_shield_dome(seg_u: int = 24, seg_v: int = 10):
    """
    Hemispherical energy shield dome (radius 1.0, base at y=0, apex at y=1.0):
    - Smooth radial outward normals ideal for Fresnel rim lighting
    - U: [0..1] azimuth; V: [0..1] base ring to apex pole
    - Avoids degenerate zero-area pole triangle fan issues by keeping tiny apex cap ring
    """
    verts, uvs, normals, tris = [], [], [], []
    for iv in range(seg_v + 1):
        v = iv / seg_v
        # Elevation from 0 to ~88.5 deg to keep clean tangent space & UV continuity
        phi = v * (math.pi * 0.492)
        y = math.sin(phi)
        r = math.cos(phi)
        for iu in range(seg_u + 1):
            u = iu / seg_u
            theta = u * 2.0 * math.pi
            x = r * math.cos(theta)
            z = r * math.sin(theta)
            verts.append((x, y, z))
            uvs.append((u, v))
            normals.append(normalize(x, y, z))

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


def build_beam_cylinder(seg_u: int = 16, seg_v: int = 4):
    """
    Dual-layer beam / light-pillar mesh aligned along +Y (y in [0, 4]):
    - Outer energy sheath cylinder (radius 0.50) + inner bright core cylinder (radius 0.22)
    - Seamless U=[0..1] around circumference and V=[0..1] along length for continuous scrolling
    """
    verts, uvs, normals, tris = [], [], [], []
    layers = [(0.50, seg_u, seg_v), (0.22, 12, seg_v)]
    length = 4.0

    for radius, su, sv in layers:
        base_idx = len(verts)
        for iv in range(sv + 1):
            v = iv / sv
            y = v * length
            for iu in range(su + 1):
                u = iu / su
                theta = u * 2.0 * math.pi
                ca, sa = math.cos(theta), math.sin(theta)
                verts.append((radius * ca, y, radius * sa))
                uvs.append((u, v))
                normals.append((ca, 0.0, sa))
        stride = su + 1
        for iv in range(sv):
            for iu in range(su):
                a = base_idx + iv * stride + iu
                b = base_idx + iv * stride + (iu + 1)
                c = base_idx + (iv + 1) * stride + (iu + 1)
                d = base_idx + (iv + 1) * stride + iu
                tris.append((a, b, c))
                tris.append((a, c, d))
    return verts, uvs, normals, tris


def build_tornado_cone(seg_u: int = 20, seg_v: int = 10):
    """
    Helical ascending vortex cone (y in [0, 3.0]):
    - Narrow base (r=0.22) flaring smoothly to wide top funnel (r=1.15)
    - Subtle organic helical twist baked into vertices + clean [0,1] cylindrical UV for scrolling wind/dust
    """
    verts, uvs, normals, tris = [], [], [], []
    height = 3.0
    twist_turns = 0.65

    for iv in range(seg_v + 1):
        v = iv / seg_v
        y = v * height
        # Funnel profile: tight base, flared crown
        r = 0.22 + 0.93 * (v ** 1.35)
        # Subtle S-bend spine offset for organic motion silhouette
        cx = 0.08 * math.sin(v * math.pi * 1.5)
        cz = 0.06 * math.cos(v * math.pi * 1.2)
        twist = v * twist_turns * 2.0 * math.pi

        for iu in range(seg_u + 1):
            u = iu / seg_u
            theta = u * 2.0 * math.pi + twist
            ca, sa = math.cos(theta), math.sin(theta)
            x = cx + r * ca
            z = cz + r * sa
            verts.append((x, y, z))
            uvs.append((u, v))
            # Outward conical normal
            normals.append(normalize(ca, -0.35, sa))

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


def build_shockwave_ring(seg_u: int = 32, seg_v: int = 3):
    """
    Ground-hugging radial shockwave ring on XZ plane (inner r=0.45 -> outer r=1.00):
    - Gentle raised crest at mid-ring (y peak 0.10) for 3/4 and top-down parallax readability
    - U: [0..1] seamless around circumference; V: [0..1] radial inner->outer
    """
    verts, uvs, normals, tris = [], [], [], []
    r_inner, r_outer = 0.45, 1.00

    for iv in range(seg_v + 1):
        v = iv / seg_v
        r = r_inner + (r_outer - r_inner) * v
        y = 0.10 * math.sin(v * math.pi)
        for iu in range(seg_u + 1):
            u = iu / seg_u
            theta = u * 2.0 * math.pi
            ca, sa = math.cos(theta), math.sin(theta)
            verts.append((r * ca, y, r * sa))
            uvs.append((u, v))
            # Tilt normal along radial crest
            dy_dv = 0.10 * math.pi * math.cos(v * math.pi)
            dr_dv = r_outer - r_inner
            nx, ny, nz = normalize(-dy_dv * ca, dr_dv, -dy_dv * sa)
            normals.append((nx, ny, nz))

    stride = seg_u + 1
    for iv in range(seg_v):
        for iu in range(seg_u):
            a = iv * stride + iu
            b = iv * stride + (iu + 1)
            c = (iv + 1) * stride + (iu + 1)
            d = (iv + 1) * stride + iu
            tris.append((a, c, b))
            tris.append((a, d, c))
    return verts, uvs, normals, tris


def main():
    out_dir = Path(__file__).resolve().parent.parent / "AssetPool" / "03_Meshes"
    out_dir.mkdir(parents=True, exist_ok=True)

    specs = [
        ("vfx_mesh_slash_arc_180", build_slash_arc(180.0, seg_u=24, seg_v=3)),
        ("vfx_mesh_slash_arc_240", build_slash_arc(240.0, seg_u=32, seg_v=3)),
        ("vfx_mesh_shield_dome", build_shield_dome(seg_u=24, seg_v=10)),
        ("vfx_mesh_beam_cylinder", build_beam_cylinder(seg_u=16, seg_v=4)),
        ("vfx_mesh_tornado_cone", build_tornado_cone(seg_u=20, seg_v=10)),
        ("vfx_mesh_shockwave_ring", build_shockwave_ring(seg_u=32, seg_v=3)),
    ]

    summary = []
    for name, (verts, uvs, normals, tris) in specs:
        info = write_obj(out_dir / f"{name}.obj", name, verts, uvs, normals, tris)
        summary.append(info)
        print(
            f"[OK] {info['file']:30s} | verts={info['vertices']:3d} | tris={info['triangles']:3d} "
            f"| uv={info['uv_range']} | bbox={info['bbox_min']}..{info['bbox_max']}"
        )

    meta_path = out_dir / "meshes_metadata.json"
    meta_path.write_text(json.dumps({"meshes": summary}, indent=2), encoding="utf-8")
    print(f"\n[DONE] Generated {len(summary)} low-poly VFX base meshes in {out_dir}")


if __name__ == "__main__":
    main()
