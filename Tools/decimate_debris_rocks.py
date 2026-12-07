#!/usr/bin/env python3
"""
VFX-Forge Phase 1B: Decimate CC0 Poly Haven Rock Models to Game-Ready Debris Low-Poly OBJs.
Runs inside Blender 5.3+ headless.

Inputs:
  - AssetPool/01_RawCC0/polyhaven_pbr/model_moon_rock_01_1k/moon_rock_01_1k.gltf (4 rock chunks)
  - AssetPool/01_RawCC0/polyhaven_pbr/model_rock_07_1k/rock_07_1k.gltf (1 angular basalt rock)

Outputs:
  - AssetPool/03_Meshes/debris/vfx_debris_basalt_01..04.obj (strictly 120..250 tris each, normalized UV [0,1])
  - AssetPool/03_Meshes/debris/debris_metadata.json
"""

import json
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Vector


def write_clean_obj(mesh_obj: bpy.types.Object, out_path: Path):
    """Export triangulated OBJ with normals and strictly [0,1] clamped UV coordinates."""
    depsgraph = bpy.context.evaluated_depsgraph_get()
    eval_obj = mesh_obj.evaluated_get(depsgraph)
    mesh = eval_obj.to_mesh()

    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bm.normal_update()

    uv_layer = bm.loops.layers.uv.active
    if uv_layer is None:
        uv_layer = bm.loops.layers.uv.new("UVMap")

    # Normalize UVs strictly into [0.005, 0.995] if any coordinate falls outside [0, 1]
    u_vals, v_vals = [], []
    for f in bm.faces:
        for loop in f.loops:
            uv = loop[uv_layer].uv
            u_vals.append(uv.x)
            v_vals.append(uv.y)
    u_min, u_max = (min(u_vals), max(u_vals)) if u_vals else (0.0, 1.0)
    v_min, v_max = (min(v_vals), max(v_vals)) if v_vals else (0.0, 1.0)

    need_remap = (u_min < 0.0 or u_max > 1.0 or v_min < 0.0 or v_max > 1.0 or (u_max - u_min) < 1e-4)
    if need_remap:
        du = max(u_max - u_min, 1e-5)
        dv = max(v_max - v_min, 1e-5)
        for f in bm.faces:
            for loop in f.loops:
                uv = loop[uv_layer].uv
                uv.x = max(0.0, min(1.0, (uv.x - u_min) / du * 0.96 + 0.02))
                uv.y = max(0.0, min(1.0, (uv.y - v_min) / dv * 0.96 + 0.02))

    # Build OBJ lines
    bm.verts.ensure_lookup_table()
    lines = [
        f"# VFX-Forge Debris Basalt Low-Poly Mesh ({out_path.name})",
        f"o {out_path.stem}",
    ]
    xs, ys, zs = [], [], []
    for v in bm.verts:
        p = v.co
        xs.append(p.x)
        ys.append(p.y)
        zs.append(p.z)
        lines.append(f"v {p.x:.6f} {p.y:.6f} {p.z:.6f}")

    # Collect per-loop UVs and vertex normals
    vt_lines = []
    vn_lines = []
    f_lines = []
    u_out_min, u_out_max = 1e9, -1e9
    v_out_min, v_out_max = 1e9, -1e9

    for v in bm.verts:
        n = v.normal.normalized()
        vn_lines.append(f"vn {n.x:.6f} {n.y:.6f} {n.z:.6f}")

    vt_idx = 0
    for f in bm.faces:
        if len(f.loops) != 3:
            continue
        face_toks = []
        for loop in f.loops:
            uv = loop[uv_layer].uv
            u = max(0.0, min(1.0, float(uv.x)))
            v_c = max(0.0, min(1.0, float(uv.y)))
            u_out_min = min(u_out_min, u)
            u_out_max = max(u_out_max, u)
            v_out_min = min(v_out_min, v_c)
            v_out_max = max(v_out_max, v_c)
            vt_idx += 1
            vt_lines.append(f"vt {u:.6f} {v_c:.6f}")
            vi = loop.vert.index + 1
            face_toks.append(f"{vi}/{vt_idx}/{vi}")
        f_lines.append("f " + " ".join(face_toks))

    lines.extend(vt_lines)
    lines.extend(vn_lines)
    lines.append("s 1")
    lines.extend(f_lines)
    out_path.write_text("\n".join(lines) + "\n", encoding="utf-8")

    tri_count = len(f_lines)
    vert_count = len(bm.verts)
    bbox_min = [round(min(xs), 4), round(min(ys), 4), round(min(zs), 4)]
    bbox_max = [round(max(xs), 4), round(max(ys), 4), round(max(zs), 4)]
    bm.free()
    eval_obj.to_mesh_clear()

    return {
        "file": out_path.name,
        "vertices": vert_count,
        "triangles": tri_count,
        "uv_range": [[round(u_out_min, 4), round(u_out_max, 4)], [round(v_out_min, 4), round(v_out_max, 4)]],
        "bbox_min": bbox_min,
        "bbox_max": bbox_max,
    }


def process_single_rock(src_obj: bpy.types.Object, target_tris: int, out_path: Path, source_label: str) -> dict:
    # Duplicate object cleanly
    mesh_copy = src_obj.data.copy()
    obj = bpy.data.objects.new(name=out_path.stem, object_data=mesh_copy)
    bpy.context.collection.objects.link(obj)
    obj.matrix_world = src_obj.matrix_world.copy()

    # Apply world transform so geometry is in true world space
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Center to bounding box centroid and normalize max dimension to ~1.0m unit scale
    verts_co = [v.co for v in obj.data.vertices]
    mins = Vector((min(v.x for v in verts_co), min(v.y for v in verts_co), min(v.z for v in verts_co)))
    maxs = Vector((max(v.x for v in verts_co), max(v.y for v in verts_co), max(v.z for v in verts_co)))
    center = 0.5 * (mins + maxs)
    span = max((maxs - mins).x, (maxs - mins).y, (maxs - mins).z, 1e-5)
    inv_span = 1.0 / span
    for v in obj.data.vertices:
        v.co = (v.co - center) * inv_span
    obj.data.update()

    # First triangulate cleanly before decimation
    tri_mod = obj.modifiers.new(name="TriangulateInit", type="TRIANGULATE")
    bpy.ops.object.modifier_apply(modifier=tri_mod.name)

    init_tris = len(obj.data.polygons)
    ratio = max(0.004, min(0.95, float(target_tris) / max(init_tris, 1)))

    # Iteratively adjust Collapse Decimate ratio to land squarely in [140, 230] tris (strictly within [120, 250])
    dec = obj.modifiers.new(name="DecimateRock", type="DECIMATE")
    dec.decimate_type = "COLLAPSE"
    dec.use_collapse_triangulate = True
    dec.ratio = ratio

    for _ in range(8):
        bpy.context.view_layer.update()
        depsgraph = bpy.context.evaluated_depsgraph_get()
        ev = obj.evaluated_get(depsgraph)
        m_tmp = ev.to_mesh()
        cur_tris = sum(max(1, len(p.vertices) - 2) for p in m_tmp.polygons)
        ev.to_mesh_clear()
        if 145 <= cur_tris <= 235:
            break
        if cur_tris > 0:
            dec.ratio = max(0.002, min(0.98, dec.ratio * (target_tris / float(cur_tris))))

    bpy.ops.object.modifier_apply(modifier=dec.name)

    # Ensure clean UVs (if UVs broke during decimation, Smart UV Project inside [0,1])
    has_uv = len(obj.data.uv_layers) > 0
    if not has_uv:
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=0.03)
        bpy.ops.object.mode_set(mode="OBJECT")

    # Apply smooth shading
    for p in obj.data.polygons:
        p.use_smooth = True

    meta = write_clean_obj(obj, out_path)
    meta["source_model"] = source_label
    meta["initial_triangles"] = init_tris
    print(
        f"  [OK] {out_path.name}: {init_tris} -> {meta['triangles']} tris "
        f"({meta['vertices']} verts), UV={meta['uv_range']}"
    )

    bpy.data.objects.remove(obj, do_unlink=True)
    bpy.data.meshes.remove(mesh_copy, do_unlink=True)
    return meta


def main():
    forge_root = Path(__file__).resolve().parent.parent
    raw_pbr = forge_root / "AssetPool" / "01_RawCC0" / "polyhaven_pbr"
    out_dir = forge_root / "AssetPool" / "03_Meshes" / "debris"
    out_dir.mkdir(parents=True, exist_ok=True)

    moon_gltf = raw_pbr / "model_moon_rock_01_1k" / "moon_rock_01_1k.gltf"
    rock07_gltf = raw_pbr / "model_rock_07_1k" / "rock_07_1k.gltf"
    namaq_gltf = raw_pbr / "model_namaqualand_stones_01_1k" / "namaqualand_stones_01_1k.gltf"

    print("=== VFX-Forge Phase 1B Debris Rock Decimator (4 Distinct CC0 Silhouettes) ===")
    results = []

    # 1. moon_rock_01_1k highest-detail LOD -> vfx_debris_basalt_01.obj
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(moon_gltf))
    moon_meshes = [o for o in bpy.data.objects if o.type == "MESH" and len(o.data.polygons) > 100]
    moon_meshes.sort(key=lambda o: len(o.data.polygons), reverse=True)
    if moon_meshes:
        out_path = out_dir / "vfx_debris_basalt_01.obj"
        results.append(process_single_rock(moon_meshes[0], 180, out_path, f"moon_rock_01_1k/{moon_meshes[0].name}"))

    # 2. rock_07_1k angular craggy rock -> vfx_debris_basalt_02.obj
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(rock07_gltf))
    r07_meshes = [o for o in bpy.data.objects if o.type == "MESH" and len(o.data.polygons) > 100]
    r07_meshes.sort(key=lambda o: len(o.data.polygons), reverse=True)
    if r07_meshes:
        out_path = out_dir / "vfx_debris_basalt_02.obj"
        results.append(process_single_rock(r07_meshes[0], 210, out_path, f"rock_07_1k/{r07_meshes[0].name}"))

    # 3 & 4. namaqualand_stones_01_1k distinct stones b (elongated shard) & e (chunky cobble) -> 03 & 04
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(namaq_gltf))
    by_name = {o.name: o for o in bpy.data.objects if o.type == "MESH"}
    for idx_out, (stone_key, budget) in enumerate([("namaqualand_stones_01_b", 165), ("namaqualand_stones_01_e", 190)], start=3):
        m_obj = by_name.get(stone_key)
        if m_obj is not None:
            out_path = out_dir / f"vfx_debris_basalt_{idx_out:02d}.obj"
            results.append(process_single_rock(m_obj, budget, out_path, f"namaqualand_stones_01_1k/{stone_key}"))

    # Verify strict 120..250 tris contract
    for r in results:
        if not (120 <= r["triangles"] <= 250):
            print(f"[ERROR] {r['file']} tri count {r['triangles']} outside [120, 250]!", file=sys.stderr)
            sys.exit(1)

    meta_out = {
        "pack_name": "vfxforge_debris_rocks_cc0",
        "blender_version": bpy.app.version_string,
        "spdx_license": "CC0-1.0",
        "tri_budget": [120, 250],
        "mesh_count": len(results),
        "meshes": results,
    }
    (out_dir / "debris_metadata.json").write_text(json.dumps(meta_out, indent=2, ensure_ascii=False), encoding="utf-8")
    print(f"[DONE] Exported {len(results)} game-ready debris rock meshes -> {out_dir}")


if __name__ == "__main__":
    main()
