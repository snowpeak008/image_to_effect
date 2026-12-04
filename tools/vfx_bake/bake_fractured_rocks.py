#!/usr/bin/env python3
"""
v5 Production Procedural Fractured Basalt Rock Generator (Blender 5.3 Headless).

Generates 5 distinct fractured volcanic basalt chunks (~250-450 triangles each):
  - Multi-plane Voronoi/half-space brittle fracture carving
  - Subtle edge beveling to catch specular highlights while preserving sharp silhouette
  - Multi-frequency rock surface displacement
  - Raytraced cavity Ambient Occlusion baked into vertex color `COLOR`
  - Clean Smart UV unwrap, unit normals, 0 NaN, 0 degenerate triangles
  - Exports right-handed Y-up `.obj` with vertex colors (`v x y z r g b`)
  - Renders `preview_5_basalt_rocks.png` studio turntable inspection sheet

Usage (orchestrator):
  python tools/vfx_bake/bake_fractured_rocks.py --out _asset_inbox/v5_blender_bakes/dark_fantasy_explosion
"""

from __future__ import annotations

import argparse
import json
import math
import random
import shutil
import subprocess
import sys
import time
from pathlib import Path

IN_BLENDER = False
try:
    import bmesh  # type: ignore
    import bpy  # type: ignore
    import mathutils  # type: ignore
    from mathutils.bvhtree import BVHTree  # type: ignore

    IN_BLENDER = True
except ImportError:
    IN_BLENDER = False

DEFAULT_BLENDER_CANDIDATES = [
    r"F:\SteamLibrary\steamapps\common\Blender\blender.exe",
    r"C:\Program Files (x86)\Steam\steamapps\common\Blender\blender.exe",
    r"D:\SteamLibrary\steamapps\common\Blender\blender.exe",
    r"E:\SteamLibrary\steamapps\common\Blender\blender.exe",
]


# =============================================================================
# PART 1: BLENDER WORKER (ROCK SCULPTING, AO BAKE, OBJ EXPORT, PREVIEW RENDER)
# =============================================================================

ROCK_SPECS = [
    {
        "name": "v5_basalt_chunk_01",
        "label": "01 Columnar Prism",
        "seed": 1041,
        "base_scale": (0.72, 0.64, 1.32),
        "plane_count": 13,
        "plane_dist_range": (0.42, 0.72),
        "columnar_bias": True,
        "bevel_width": 0.022,
        "disp_low": 0.048,
        "disp_mid": 0.022,
        "disp_high": 0.010,
        "target_tris": 340,
    },
    {
        "name": "v5_basalt_chunk_02",
        "label": "02 Sharp Wedge Shard",
        "seed": 2087,
        "base_scale": (1.28, 0.52, 0.88),
        "plane_count": 14,
        "plane_dist_range": (0.36, 0.66),
        "columnar_bias": False,
        "bevel_width": 0.016,
        "disp_low": 0.040,
        "disp_mid": 0.020,
        "disp_high": 0.011,
        "target_tris": 320,
    },
    {
        "name": "v5_basalt_chunk_03",
        "label": "03 Heavy Polyhedral Block",
        "seed": 3199,
        "base_scale": (1.02, 0.96, 0.92),
        "plane_count": 15,
        "plane_dist_range": (0.46, 0.74),
        "columnar_bias": False,
        "bevel_width": 0.026,
        "disp_low": 0.055,
        "disp_mid": 0.026,
        "disp_high": 0.012,
        "target_tris": 390,
    },
    {
        "name": "v5_basalt_chunk_04",
        "label": "04 Spalled Slate Plate",
        "seed": 4423,
        "base_scale": (1.35, 1.08, 0.42),
        "plane_count": 12,
        "plane_dist_range": (0.35, 0.68),
        "columnar_bias": False,
        "bevel_width": 0.018,
        "disp_low": 0.036,
        "disp_mid": 0.018,
        "disp_high": 0.009,
        "target_tris": 310,
    },
    {
        "name": "v5_basalt_chunk_05",
        "label": "05 Jagged Breccia Crag",
        "seed": 5651,
        "base_scale": (1.12, 0.74, 1.15),
        "plane_count": 16,
        "plane_dist_range": (0.38, 0.68),
        "columnar_bias": False,
        "bevel_width": 0.019,
        "disp_low": 0.062,
        "disp_mid": 0.028,
        "disp_high": 0.013,
        "target_tris": 410,
    },
]


def _set_cycles_gpu(scene):
    scene.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    for backend in ("CUDA", "OPTIX"):
        try:
            prefs.compute_device_type = backend
            prefs.get_devices()
            active = False
            for d in prefs.devices:
                d.use = d.type == backend
                if d.use:
                    active = True
            if active:
                scene.cycles.device = "GPU"
                return backend
        except Exception:
            continue
    scene.cycles.device = "CPU"
    return "CPU"


def _random_unit_vec(rng: random.Random) -> mathutils.Vector:
    while True:
        x = rng.uniform(-1.0, 1.0)
        y = rng.uniform(-1.0, 1.0)
        z = rng.uniform(-1.0, 1.0)
        v = mathutils.Vector((x, y, z))
        if 0.05 < v.length <= 1.0:
            return v.normalized()


def _create_voronoi_fractured_rock(spec: dict):
    rng = random.Random(spec["seed"])
    seed_offset = mathutils.Vector((rng.uniform(-50, 50), rng.uniform(-50, 50), rng.uniform(-50, 50)))

    # 1. Start from dense icosphere stretched to target aspect ratio
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1.0)
    sx, sy, sz = spec["base_scale"]
    for v in bm.verts:
        v.co.x *= sx
        v.co.y *= sy
        v.co.z *= sz

    # 2. Multi-plane Voronoi half-space fracture cuts (convex intersection => guaranteed watertight!)
    planes: list[tuple[mathutils.Vector, mathutils.Vector]] = []
    if spec.get("columnar_bias"):
        # Hexagonal/columnar basalt cleavage sides + oblique top/bottom snaps
        for k in range(6):
            ang = k * (math.tau / 6.0) + rng.uniform(-0.22, 0.22)
            n = mathutils.Vector((math.cos(ang), math.sin(ang), rng.uniform(-0.14, 0.14))).normalized()
            d = rng.uniform(0.38, 0.56)
            planes.append((n * d, n))
        # Diagonal fracture caps at top and bottom
        for z_sign in (-1.0, 1.0):
            n = mathutils.Vector((rng.uniform(-0.48, 0.48), rng.uniform(-0.48, 0.48), z_sign)).normalized()
            d = rng.uniform(0.72, 0.98)
            planes.append((n * d, n))

    while len(planes) < spec["plane_count"]:
        n = _random_unit_vec(rng)
        # Scale plane distance along ellipsoid radius so elongated rocks keep aspect ratio
        ellip_r = math.sqrt((n.x * sx) ** 2 + (n.y * sy) ** 2 + (n.z * sz) ** 2)
        d = ellip_r * rng.uniform(*spec["plane_dist_range"])
        planes.append((n * d, n))

    for pt, normal in planes:
        geom = list(bm.verts) + list(bm.edges) + list(bm.faces)
        bmesh.ops.bisect_plane(
            bm,
            geom=geom,
            plane_co=pt,
            plane_no=normal,
            clear_outer=True,
            clear_inner=False,
            dist=1e-4,
        )
        # Find ALL open boundary edges and cap cleanly
        boundary_edges = [e for e in bm.edges if e.is_boundary]
        if boundary_edges:
            bmesh.ops.holes_fill(bm, edges=boundary_edges, sides=0)
            # If any boundary remains, cap by angularly sorting boundary verts on cut plane
            rem_edges = [e for e in bm.edges if e.is_boundary]
            if rem_edges:
                bverts = list({v for e in rem_edges for v in e.verts})
                if len(bverts) >= 3:
                    center_c = sum((v.co for v in bverts), mathutils.Vector()) / len(bverts)
                    up_ref = mathutils.Vector((0.0, 0.0, 1.0)) if abs(normal.z) < 0.9 else mathutils.Vector((1.0, 0.0, 0.0))
                    u_ax = up_ref.cross(normal).normalized()
                    v_ax = normal.cross(u_ax).normalized()
                    bverts.sort(key=lambda v: math.atan2((v.co - center_c).dot(v_ax), (v.co - center_c).dot(u_ax)))
                    try:
                        bm.faces.new(bverts)
                    except ValueError:
                        pass
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-3)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    # Guarantee 100% watertight convex core before displacement
    if any(e.is_boundary for e in bm.edges):
        bmesh.ops.convex_hull(bm, input=list(bm.verts))
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-3)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    # Ensure valid closed manifold and clean polygons
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.dissolve_degenerate(bm, dist=1e-4, edges=bm.edges)

    # 3. Subtle bevel on sharp fracture ridges before surface detail
    sharp_edges = [
        e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0.0) > math.radians(24.0)
    ]
    if sharp_edges:
        bmesh.ops.bevel(
            bm,
            geom=sharp_edges,
            offset=spec["bevel_width"],
            offset_type="OFFSET",
            segments=1,
            profile=0.5,
            affect="EDGES",
            clamp_overlap=True,
        )
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-3)

    # 4. Triangulate and subdivide edges so rock has enough resolution for crisp multi-freq displacement
    bmesh.ops.triangulate(bm, faces=bm.faces)
    # Iteratively split long edges until we have ~600-900 verts before controlled displacement & decimation
    for _ in range(3):
        edge_lens = [e.calc_length() for e in bm.edges]
        if not edge_lens:
            break
        thresh = sorted(edge_lens)[int(len(edge_lens) * 0.55)]
        long_edges = [e for e in bm.edges if e.calc_length() >= max(thresh, 0.14)]
        if not long_edges:
            break
        bmesh.ops.subdivide_edges(bm, edges=long_edges, cuts=1, use_grid_fill=True)
        bmesh.ops.triangulate(bm, faces=bm.faces)
        if len(bm.faces) >= 900:
            break

    bm.normal_update()

    # 5. Multi-frequency basalt rock surface displacement (crisp cellular/ridge + coarse strata + micro grit)
    d_low = spec["disp_low"]
    d_mid = spec["disp_mid"]
    d_high = spec["disp_high"]
    for v in bm.verts:
        p = v.co + seed_offset
        # Ridged cellular feel via 1 - abs(noise)
        n1 = 1.0 - 2.0 * abs(mathutils.noise.noise(p * 1.65))
        n2 = mathutils.noise.turbulence_vector(p * 3.8, 3, True).x
        n3 = mathutils.noise.noise(p * 8.5)
        # Subtle stepped volcanic strata along local diagonal
        strata = math.sin((v.co.z * 7.5 + v.co.x * 2.2) + n1 * 1.4) * 0.012
        disp = n1 * d_low + n2 * d_mid + n3 * d_high + strata
        v.co += v.normal * disp

    # Add 2-3 sharp terraced fracture notches for strong silhouette & deep AO crevices
    for _ in range(3):
        gouge_dir = _random_unit_vec(rng)
        gouge_center = gouge_dir * 0.46
        gouge_rad = rng.uniform(0.28, 0.44)
        gouge_depth = rng.uniform(0.11, 0.19)
        for v in bm.verts:
            dist = (v.co - gouge_center).length
            if dist < gouge_rad:
                t = 1.0 - dist / gouge_rad
                # Sharp V-groove profile
                v.co -= gouge_dir * (t * t * gouge_depth)

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.dissolve_degenerate(bm, dist=1e-4, edges=bm.edges)

    # Create Blender mesh object
    mesh = bpy.data.meshes.new(spec["name"])
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new(spec["name"], mesh)
    bpy.context.scene.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)

    # 6. Decimate precisely into target triangle budget (~280-420 tris) while keeping sharp fracture silhouette
    cur_tris = sum(max(1, len(p.vertices) - 2) for p in obj.data.polygons)
    target_tris = spec["target_tris"]
    if cur_tris > target_tris:
        dec = obj.modifiers.new("DecimateRock", type="DECIMATE")
        dec.decimate_type = "COLLAPSE"
        dec.ratio = max(0.08, min(1.0, target_tris / float(cur_tris)))
        dec.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=dec.name)

    # Final cleanup, triangulation, centering, normalization to unit bounding radius ~0.5m
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
    bmesh.ops.dissolve_degenerate(bm, dist=1e-5, edges=bm.edges)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    # Center at bounding-box center & normalize max extent to 1.0m (radius ~0.5m)
    coords = [v.co.copy() for v in bm.verts]
    mins = mathutils.Vector((min(c.x for c in coords), min(c.y for c in coords), min(c.z for c in coords)))
    maxs = mathutils.Vector((max(c.x for c in coords), max(c.y for c in coords), max(c.z for c in coords)))
    center = (mins + maxs) * 0.5
    for v in bm.verts:
        v.co -= center
    max_rad = max(v.co.length for v in bm.verts)
    if max_rad > 1e-6:
        scale_norm = 0.5 / max_rad
        for v in bm.verts:
            v.co *= scale_norm

    bm.normal_update()

    # 7. Compute Cavity Ambient Occlusion + Curvature and bake into vertex color `COLOR`
    bvh = BVHTree.FromBMesh(bm)
    ao_rng = random.Random(spec["seed"] + 999)
    num_rays = 48
    ray_dist = 0.45

    # Precompute hemisphere directions (Fibonacci hemisphere)
    hemi_dirs = []
    golden = math.pi * (3.0 - math.sqrt(5.0))
    for i in range(num_rays):
        z = (i + 0.5) / num_rays  # [0, 1] cosine-ish bias
        r = math.sqrt(max(0.0, 1.0 - z * z))
        theta = golden * i
        hemi_dirs.append(mathutils.Vector((math.cos(theta) * r, math.sin(theta) * r, z)))

    vert_ao: dict[int, float] = {}
    for v in bm.verts:
        n = v.normal.normalized()
        # Build tangent frame
        up = mathutils.Vector((0.0, 0.0, 1.0)) if abs(n.z) < 0.9 else mathutils.Vector((1.0, 0.0, 0.0))
        t = up.cross(n).normalized()
        b = n.cross(t).normalized()

        # Raytraced self-occlusion
        origin = v.co + n * 0.0025
        hits = 0
        rot_ang = ao_rng.uniform(0.0, math.tau)
        ca, sa = math.cos(rot_ang), math.sin(rot_ang)
        for d in hemi_dirs:
            rx = d.x * ca - d.y * sa
            ry = d.x * sa + d.y * ca
            world_d = (t * rx + b * ry + n * d.z).normalized()
            loc, _, _, dist = bvh.ray_cast(origin, world_d, ray_dist)
            if loc is not None and dist is not None:
                hits += 1
        ray_ao = 1.0 - (hits / float(num_rays))

        # Local concavity (neighbors ahead of vertex plane = concave crevice; behind = convex ridge)
        if v.link_edges:
            avg_dot = 0.0
            for e in v.link_edges:
                other = e.other_vert(v)
                dv = (other.co - v.co).normalized()
                avg_dot += dv.dot(n)
            avg_dot /= len(v.link_edges)
            # avg_dot > 0 means neighbors are in front of normal => concave crevice
            # avg_dot < 0 means convex peak/ridge
            curv_ao = max(0.0, min(1.0, 0.72 - avg_dot * 0.85))
        else:
            curv_ao = 0.75

        ao = max(0.04, min(1.0, 0.50 * ray_ao + 0.50 * curv_ao))
        vert_ao[v.index] = ao

    # Normalize AO contrast firmly so deep crevices read clearly dark (linear 0.05 -> sRGB ~0.25) and ridges crisp (~0.98)
    ao_vals = list(vert_ao.values())
    ao_min, ao_max = min(ao_vals), max(ao_vals)
    ao_span = max(ao_max - ao_min, 1e-4)
    for idx in vert_ao:
        t = (vert_ao[idx] - ao_min) / ao_span
        vert_ao[idx] = 0.05 + 0.93 * (t ** 1.35)

    bm.to_mesh(obj.data)
    bm.free()

    # Write vertex color attribute `COLOR` (BYTE_COLOR / FLOAT_COLOR on POINT domain)
    if "COLOR" in obj.data.color_attributes:
        obj.data.color_attributes.remove(obj.data.color_attributes["COLOR"])
    col_attr = obj.data.color_attributes.new(name="COLOR", type="FLOAT_COLOR", domain="POINT")
    for idx, ao in vert_ao.items():
        # Subtle warm-ash basalt tint modulated by cavity AO
        col_attr.data[idx].color = (ao, ao * 0.97, ao * 0.94, 1.0)
    obj.data.color_attributes.active_color = col_attr
    obj.data.color_attributes.render_color_index = obj.data.color_attributes.find("COLOR")

    # 8. Clean Smart UV Project
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=0.03)
    bpy.ops.object.mode_set(mode="OBJECT")

    # Flat-ish sharp basalt shading (autosmooth feel via weighted edge normals or flat faces for crisp volcanic facets)
    for poly in obj.data.polygons:
        poly.use_smooth = False

    return obj


def _build_basalt_preview_material():
    mat = bpy.data.materials.new("Mat_Basalt_Preview")
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    vcol = nt.nodes.new("ShaderNodeVertexColor")
    vcol.layer_name = "COLOR"

    # Modulate dark volcanic basalt albedo by baked vertex cavity AO
    mix_col = nt.nodes.new("ShaderNodeMix")
    mix_col.data_type = "RGBA"
    mix_col.blend_type = "MULTIPLY"
    mix_col.inputs["Factor"].default_value = 1.0
    mix_col.inputs["A"].default_value = (0.14, 0.135, 0.13, 1.0)

    # Subtle glowing ember crevice hint in deepest AO? Keep neutral physical rock so silhouette & AO are super clear
    bsdf.inputs["Roughness"].default_value = 0.72
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.45

    nt.links.new(vcol.outputs["Color"], mix_col.inputs["B"])
    nt.links.new(mix_col.outputs["Result"], bsdf.inputs["Base Color"])
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


def _build_ao_debug_material():
    mat = bpy.data.materials.new("Mat_Basalt_AO_Debug")
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    emit = nt.nodes.new("ShaderNodeEmission")
    vcol = nt.nodes.new("ShaderNodeVertexColor")
    vcol.layer_name = "COLOR"
    emit.inputs["Strength"].default_value = 1.0
    nt.links.new(vcol.outputs["Color"], emit.inputs["Color"])
    nt.links.new(emit.outputs["Emission"], out.inputs["Surface"])
    return mat


def _add_area_light(scene, name, loc, target, color, energy, size):
    ldata = bpy.data.lights.new(name, type="AREA")
    ldata.color = color
    ldata.energy = energy
    ldata.size = size
    lobj = bpy.data.objects.new(name, ldata)
    scene.collection.objects.link(lobj)
    lobj.location = loc
    direction = (mathutils.Vector(target) - mathutils.Vector(loc)).normalized()
    lobj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    return lobj


def run_blender_worker(out_dir: Path):
    rocks_dir = out_dir / "rocks"
    rocks_dir.mkdir(parents=True, exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    backend = _set_cycles_gpu(scene)

    # World dim studio fill
    world = bpy.data.worlds.new("RockStudioWorld")
    scene.world = world
    if world.node_tree is None:
        world.use_nodes = True
    nt = world.node_tree
    nt.nodes.clear()
    bg = nt.nodes.new("ShaderNodeBackground")
    bg.inputs["Color"].default_value = (0.04, 0.045, 0.055, 1.0)
    bg.inputs["Strength"].default_value = 1.0
    out_w = nt.nodes.new("ShaderNodeOutputWorld")
    nt.links.new(bg.outputs["Background"], out_w.inputs["Surface"])

    # Generate 5 basalt chunks at origin and export each individually as right-handed Y-up OBJ
    objs = []
    export_meta = []
    for spec in ROCK_SPECS:
        obj = _create_voronoi_fractured_rock(spec)
        objs.append((spec, obj))

        # Select only this object at origin and export right-handed Y-up .obj with vertex colors
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        obj_path = rocks_dir / f"{spec['name']}.obj"
        bpy.ops.wm.obj_export(
            filepath=str(obj_path),
            export_selected_objects=True,
            forward_axis="NEGATIVE_Z",
            up_axis="Y",
            export_uv=True,
            export_normals=True,
            export_colors=True,
            export_materials=False,
            export_triangulated_mesh=True,
        )

        tri_count = sum(max(1, len(p.vertices) - 2) for p in obj.data.polygons)
        export_meta.append(
            {
                "name": spec["name"],
                "label": spec["label"],
                "obj_path": str(obj_path),
                "vertices": len(obj.data.vertices),
                "triangles": tri_count,
            }
        )
        print(f"[rocks] Generated & exported {spec['name']}.obj (verts={len(obj.data.vertices)}, tris={tri_count})")

    # -------------------------------------------------------------------------
    # Render 2-Row Studio Inspection Sheet (Top row: Lit Volcanic Basalt; Bottom row: Vertex AO + Back-3/4)
    # -------------------------------------------------------------------------
    mat_basalt = _build_basalt_preview_material()
    mat_ao = _build_ao_debug_material()

    # Arrange 5 rocks along X for hero row, and duplicate rotated 140deg below for AO / back-silhouette row
    spacing = 1.28
    xs = [((i - 2.0) * spacing) for i in range(5)]

    for i, (spec, obj) in enumerate(objs):
        obj.location = (xs[i], 0.0, 0.52)
        obj.rotation_euler = (math.radians(18), math.radians(-12), math.radians(24 + i * 17))
        obj.data.materials.clear()
        obj.data.materials.append(mat_basalt)

        # Duplicate for second row (Vertex Color AO + opposite angle)
        dup_mesh = obj.data.copy()
        dup = bpy.data.objects.new(f"{spec['name']}_ao", dup_mesh)
        scene.collection.objects.link(dup)
        dup.location = (xs[i], 0.0, -0.56)
        dup.rotation_euler = (math.radians(-22), math.radians(15), math.radians(165 + i * 23))
        dup.data.materials.clear()
        dup.data.materials.append(mat_ao)

    # Studio lights: strong cool key to define dark basalt facets + restrained warm lava rim from below
    _add_area_light(scene, "KeyCool", (3.2, -4.8, 4.2), (0.0, 0.0, 0.4), (0.90, 0.95, 1.0), 720.0, 2.2)
    _add_area_light(scene, "FillSide", (-3.8, -3.5, 1.6), (0.0, 0.0, 0.4), (0.65, 0.74, 0.88), 220.0, 3.0)
    _add_area_light(scene, "LavaUnder", (-0.8, -2.5, -2.6), (0.0, 0.0, 0.4), (1.0, 0.36, 0.08), 115.0, 2.8)
    _add_area_light(scene, "RimBack", (-2.5, 3.5, 2.8), (0.0, 0.0, 0.4), (0.80, 0.88, 1.0), 380.0, 2.0)

    # Ortho camera framing all 5 rocks (2 rows)
    cam_data = bpy.data.cameras.new("RockPreviewCam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = 7.0
    cam_obj = bpy.data.objects.new("RockPreviewCam", cam_data)
    scene.collection.objects.link(cam_obj)
    cam_obj.location = (0.0, -6.5, -0.02)
    cam_obj.rotation_euler = mathutils.Vector((0.0, 1.0, 0.0)).to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam_obj

    scene.render.resolution_x = 1600
    scene.render.resolution_y = 760
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = False
    scene.render.image_settings.media_type = "IMAGE"
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"
    scene.cycles.samples = 48
    scene.cycles.use_denoising = True
    try:
        scene.cycles.denoiser = "OPENIMAGEDENOISE"
        scene.cycles.denoising_use_gpu = True
    except Exception:
        pass
    scene.view_settings.view_transform = "AgX"

    raw_preview = out_dir / "_tmp_rocks_render.png"
    scene.render.filepath = str(raw_preview)
    bpy.ops.render.render(write_still=True)

    meta_path = out_dir / "_tmp_rocks_meta.json"
    with open(meta_path, "w", encoding="utf-8") as f:
        json.dump({"backend": backend, "rocks": export_meta}, f, indent=2)
    print(f"[rocks] Preview render done on {backend}.")


# =============================================================================
# PART 2: PYTHON OBJ VALIDATION & ANNOTATED PREVIEW SHEET
# =============================================================================


def _validate_obj_file(obj_path: Path) -> dict:
    """Strict numerical verification of exported Y-up OBJ mesh."""
    import numpy as np

    verts = []
    vcolors = []
    normals = []
    uvs = []
    faces = []  # list of tuples of 0-based vertex indices

    with open(obj_path, "r", encoding="utf-8") as f:
        for line in f:
            line = line.strip()
            if not line or line.startswith("#"):
                continue
            parts = line.split()
            tag = parts[0]
            if tag == "v":
                nums = [float(x) for x in parts[1:]]
                verts.append(nums[:3])
                if len(nums) >= 6:
                    vcolors.append(nums[3:6])
            elif tag == "vn":
                normals.append([float(x) for x in parts[1:4]])
            elif tag == "vt":
                uvs.append([float(x) for x in parts[1:3]])
            elif tag == "f":
                idxs = []
                for tok in parts[1:]:
                    v_i = int(tok.split("/")[0])
                    idxs.append(v_i - 1 if v_i > 0 else len(verts) + v_i)
                # Fan triangulate if any polygon > 3
                for k in range(1, len(idxs) - 1):
                    faces.append((idxs[0], idxs[k], idxs[k + 1]))

    v_arr = np.asarray(verts, dtype=np.float64)
    n_arr = np.asarray(normals, dtype=np.float64) if normals else np.zeros((0, 3))
    uv_arr = np.asarray(uvs, dtype=np.float64) if uvs else np.zeros((0, 2))
    vc_arr = np.asarray(vcolors, dtype=np.float64) if vcolors else np.zeros((0, 3))
    f_arr = np.asarray(faces, dtype=np.int32)

    nan_count = int(
        np.isnan(v_arr).sum()
        + np.isinf(v_arr).sum()
        + np.isnan(n_arr).sum()
        + np.isinf(n_arr).sum()
        + np.isnan(uv_arr).sum()
        + np.isinf(uv_arr).sum()
        + np.isnan(vc_arr).sum()
        + np.isinf(vc_arr).sum()
    )

    # Check degenerate triangles
    p0 = v_arr[f_arr[:, 0]]
    p1 = v_arr[f_arr[:, 1]]
    p2 = v_arr[f_arr[:, 2]]
    areas = 0.5 * np.linalg.norm(np.cross(p1 - p0, p2 - p0), axis=1)
    degen_count = int(np.sum(areas < 1e-7))

    # Check normal lengths
    n_lens = np.linalg.norm(n_arr, axis=1) if len(n_arr) > 0 else np.array([0.0])
    max_norm_err = float(np.max(np.abs(n_lens - 1.0))) if len(n_arr) > 0 else 1.0

    # Check watertightness (every undirected edge shared by exactly 2 triangles)
    edge_counts: dict[tuple[int, int], int] = {}
    for a, b, c in faces:
        for u, v in ((a, b), (b, c), (c, a)):
            key = (u, v) if u < v else (v, u)
            edge_counts[key] = edge_counts.get(key, 0) + 1
    boundary_edges = sum(1 for cnt in edge_counts.values() if cnt == 1)
    non_manifold_edges = sum(1 for cnt in edge_counts.values() if cnt > 2)

    # Bounding box (Y-up)
    bmin = v_arr.min(axis=0)
    bmax = v_arr.max(axis=0)

    tri_count = int(len(f_arr))
    in_budget = 250 <= tri_count <= 450

    return {
        "file": obj_path.name,
        "vertices": int(len(v_arr)),
        "triangles": tri_count,
        "in_tri_budget_250_450": in_budget,
        "watertight_boundary_edges": boundary_edges,
        "non_manifold_edges": non_manifold_edges,
        "has_normals": len(n_arr) > 0,
        "max_normal_unit_error": round(max_norm_err, 6),
        "has_uv": len(uv_arr) > 0,
        "uv_range": [round(float(uv_arr.min()), 4), round(float(uv_arr.max()), 4)] if len(uv_arr) > 0 else None,
        "has_vertex_color_ao": len(vc_arr) == len(v_arr) and len(vc_arr) > 0,
        "ao_min_max": [round(float(vc_arr.min()), 4), round(float(vc_arr.max()), 4)] if len(vc_arr) > 0 else None,
        "nan_or_inf_count": nan_count,
        "degenerate_triangles": degen_count,
        "min_tri_area": float(f"{areas.min():.2e}") if len(areas) > 0 else 0.0,
        "bounds_y_up": {
            "min": [round(float(x), 4) for x in bmin],
            "max": [round(float(x), 4) for x in bmax],
        },
        "passed": (
            nan_count == 0
            and degen_count == 0
            and boundary_edges == 0
            and non_manifold_edges == 0
            and max_norm_err < 1e-3
            and len(uv_arr) > 0
            and len(vc_arr) == len(v_arr)
            and in_budget
        ),
    }


def _annotate_preview_and_validate(out_dir: Path):
    from PIL import Image, ImageDraw

    rocks_dir = out_dir / "rocks"
    raw_preview = out_dir / "_tmp_rocks_render.png"
    meta_path = out_dir / "_tmp_rocks_meta.json"

    validations = []
    for spec in ROCK_SPECS:
        obj_path = rocks_dir / f"{spec['name']}.obj"
        report = _validate_obj_file(obj_path)
        report["label"] = spec["label"]
        validations.append(report)

    im = Image.open(raw_preview).convert("RGB")
    w, h = im.size
    header_h = 56
    footer_h = 46
    canvas = Image.new("RGB", (w, h + header_h + footer_h), (18, 20, 24))
    canvas.paste(im, (0, header_h))
    draw = ImageDraw.Draw(canvas)

    draw.rectangle([0, 0, w, header_h], fill=(24, 27, 34))
    draw.text(
        (20, 12),
        "v5 Procedural Fractured Volcanic Basalt Chunks (Right-Handed Y-Up OBJ + Raytraced Cavity AO Vertex Color)",
        fill=(242, 245, 250),
    )
    draw.text(
        (20, 32),
        "Top Row: Lit Dark Basalt (Cool Key + Lava Under-Rim)   |   Bottom Row: Back-3/4 Angle + Baked Vertex Color Cavity AO",
        fill=(180, 192, 210),
    )

    # Column labels
    col_w = w / 5.0
    for i, rep in enumerate(validations):
        cx = int((i + 0.5) * col_w)
        x0 = int(i * col_w) + 14
        status = "OK" if rep["passed"] else "CHECK"
        txt1 = f"{rep['label']}"
        txt2 = f"{rep['triangles']} tris | {rep['vertices']} v | AO {rep['ao_min_max'][0]:.2f}-{rep['ao_min_max'][1]:.2f} [{status}]"
        draw.text((x0, header_h + h + 6), txt1, fill=(240, 220, 180))
        draw.text((x0, header_h + h + 24), txt2, fill=(165, 225, 175) if rep["passed"] else (255, 120, 120))
        if i > 0:
            lx = int(i * col_w)
            draw.line([(lx, header_h), (lx, header_h + h + footer_h)], fill=(45, 50, 60), width=1)

    draw.line([(0, header_h + h // 2), (w, header_h + h // 2)], fill=(45, 50, 60), width=1)

    final_preview = out_dir / "preview_5_basalt_rocks.png"
    canvas.save(final_preview)

    # Clean temp files
    raw_preview.unlink(missing_ok=True)
    meta_path.unlink(missing_ok=True)

    # Print JSON validation report
    summary = {
        "all_passed": all(r["passed"] for r in validations),
        "rocks": validations,
    }
    print(json.dumps(summary, indent=2, ensure_ascii=False))
    if not summary["all_passed"]:
        sys.exit(2)


def _find_blender(explicit: str | None) -> str:
    if explicit and Path(explicit).is_file():
        return explicit
    for cand in DEFAULT_BLENDER_CANDIDATES:
        if Path(cand).is_file():
            return cand
    which = shutil.which("blender")
    if which:
        return which
    raise FileNotFoundError("Could not locate Blender executable. Pass --blender <path>.")


def main():
    argv = sys.argv
    if IN_BLENDER:
        argv = argv[argv.index("--") + 1 :] if "--" in argv else []
    else:
        argv = argv[1:]

    parser = argparse.ArgumentParser(description="v5 Procedural Fractured Basalt Rock Generator")
    parser.add_argument("--blender", default=None, help="Path to blender.exe")
    parser.add_argument(
        "--out",
        default="_asset_inbox/v5_blender_bakes/dark_fantasy_explosion",
        help="Output base directory (OBJs go to <out>/rocks/)",
    )
    args = parser.parse_args(argv)
    out_dir = Path(args.out).resolve()

    if IN_BLENDER:
        run_blender_worker(out_dir)
        return

    out_dir.mkdir(parents=True, exist_ok=True)
    blender_exe = _find_blender(args.blender)
    cmd = [
        blender_exe,
        "--background",
        "--factory-startup",
        "--python-exit-code",
        "1",
        "--python",
        str(Path(__file__).resolve()),
        "--",
        "--out",
        str(out_dir),
    ]
    print(f"[rocks-orchestrator] Running Blender 5.3 headless:\n  {' '.join(cmd)}")
    t0 = time.perf_counter()
    proc = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace")
    elapsed = time.perf_counter() - t0
    print(f"[rocks-orchestrator] Blender exited with code {proc.returncode} in {elapsed:.2f}s")
    if proc.returncode != 0:
        print("=== STDOUT ===\n", proc.stdout[-4000:])
        print("=== STDERR ===\n", proc.stderr[-4000:])
        sys.exit(proc.returncode)

    for line in proc.stdout.splitlines():
        if line.startswith("[rocks]"):
            print(line)

    _annotate_preview_and_validate(out_dir)


if __name__ == "__main__":
    main()
