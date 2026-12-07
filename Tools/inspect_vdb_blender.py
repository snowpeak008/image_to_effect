#!/usr/bin/env python3
"""
VFX-Forge OpenVDB Inspector (Blender 5.3+ Headless Script)
Usage:
  blender --background --python Tools/inspect_vdb_blender.py -- \
    --root AssetPool/01_RawCC0/jangafx_vdb \
    --out Reports/vdb_inspection.json
"""

import argparse
import json
import os
import re
import sys
from pathlib import Path

import bpy


def parse_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    else:
        argv = []
    parser = argparse.ArgumentParser(description="Inspect OpenVDB sequences in Blender.")
    parser.add_argument("--root", required=True, help="Root directory containing VDB sequence folders.")
    parser.add_argument("--out", default="", help="Optional JSON report output path.")
    return parser.parse_args(argv)


def natural_key(path: Path):
    return [int(tok) if tok.isdigit() else tok.lower() for tok in re.split(r"(\d+)", path.name)]


def find_vdb_sequences(root: Path):
    sequences = {}
    for vdb_path in root.rglob("*.vdb"):
        rel_dir = vdb_path.parent.relative_to(root)
        key = str(rel_dir).replace("\\", "/")
        sequences.setdefault(key, []).append(vdb_path)
    for key in sequences:
        sequences[key].sort(key=natural_key)
    return dict(sorted(sequences.items()))


def try_import_openvdb():
    for mod_name in ("openvdb", "pyopenvdb"):
        try:
            return __import__(mod_name)
        except Exception:
            continue
    return None


def inspect_single_vdb(vdb_path: Path, ovdb_mod=None):
    # Clear existing volume objects/data for a clean read
    bpy.ops.wm.read_factory_settings(use_empty=True)

    vol_data = bpy.data.volumes.new(name="InspectVolume")
    vol_data.filepath = str(vdb_path.resolve())
    vol_data.is_sequence = False
    vol_obj = bpy.data.objects.new(name="InspectVolumeObj", object_data=vol_data)
    bpy.context.collection.objects.link(vol_obj)

    # Ensure volume grids are loaded
    loaded = False
    try:
        loaded = bool(vol_data.grids.load())
    except Exception:
        loaded = False

    bpy.context.view_layer.update()
    depsgraph = bpy.context.evaluated_depsgraph_get()
    eval_obj = vol_obj.evaluated_get(depsgraph)
    eval_vol = eval_obj.data

    grids_info = []
    grids_collection = getattr(eval_vol, "grids", None) or vol_data.grids
    for g in grids_collection:
        entry = {
            "name": g.name,
            "data_type": str(getattr(g, "data_type", "UNKNOWN")),
            "channels": int(getattr(g, "channels", 1)),
            "is_loaded": bool(getattr(g, "is_loaded", True)),
        }
        grids_info.append(entry)

    # Compute world/local bounding box from Blender Volume Object
    bb = [list(v) for v in eval_obj.bound_box]
    xs = [p[0] for p in bb]
    ys = [p[1] for p in bb]
    zs = [p[2] for p in bb]
    bbox_min = [round(min(xs), 4), round(min(ys), 4), round(min(zs), 4)]
    bbox_max = [round(max(xs), 4), round(max(ys), 4), round(max(zs), 4)]
    dimensions = [round(d, 4) for d in eval_obj.dimensions]

    # Optional: enrich with OpenVDB Python bindings if available
    ovdb_stats = {}
    if ovdb_mod is not None:
        try:
            grids, meta = ovdb_mod.readAll(str(vdb_path.resolve()))
            for g in grids:
                g_stat = {
                    "active_voxel_count": int(g.activeVoxelCount()),
                    "voxel_size": [round(float(x), 5) for x in g.voxelSize()],
                }
                try:
                    min_val, max_val = g.evalMinMax()
                    if isinstance(min_val, (tuple, list)):
                        g_stat["min"] = [round(float(x), 4) for x in min_val]
                        g_stat["max"] = [round(float(x), 4) for x in max_val]
                    else:
                        g_stat["min"] = round(float(min_val), 4)
                        g_stat["max"] = round(float(max_val), 4)
                except Exception:
                    pass
                try:
                    ib_min, ib_max = g.evalActiveVoxelBoundingBox()
                    g_stat["index_bbox_min"] = list(ib_min)
                    g_stat["index_bbox_max"] = list(ib_max)
                except Exception:
                    pass
                ovdb_stats[g.name] = g_stat
        except Exception as exc:
            ovdb_stats["_error"] = str(exc)

    for g in grids_info:
        if g["name"] in ovdb_stats:
            g.update(ovdb_stats[g["name"]])

    # Verify VDB magic header directly (OpenVDB little-endian magic: 0x0000000056444220 -> b" BDV\x00")
    with open(vdb_path, "rb") as f:
        header = f.read(8)
    magic_ok = header.startswith(b" BDV\x00")

    return {
        "file": vdb_path.name,
        "size_bytes": vdb_path.stat().st_size,
        "size_mb": round(vdb_path.stat().st_size / (1024 * 1024), 3),
        "magic_ok": magic_ok,
        "grids_loaded": loaded or len(grids_info) > 0,
        "grid_count": len(grids_info),
        "grid_names": [g["name"] for g in grids_info],
        "grids": grids_info,
        "bbox_min": bbox_min,
        "bbox_max": bbox_max,
        "dimensions": dimensions,
    }


def main():
    args = parse_args()
    root = Path(args.root).resolve()
    if not root.exists():
        print(f"[ERROR] Root path does not exist: {root}", file=sys.stderr)
        sys.exit(1)

    ovdb_mod = try_import_openvdb()
    sequences = find_vdb_sequences(root)

    report = {
        "blender_version": bpy.app.version_string,
        "openvdb_python_module": getattr(ovdb_mod, "__name__", None),
        "root": str(root),
        "sequence_count": len(sequences),
        "sequences": [],
    }

    print(f"=== VFX-Forge Blender VDB Inspector (Blender {bpy.app.version_string}) ===")
    print(f"Root: {root} | Sequences found: {len(sequences)}")

    for seq_key, files in sequences.items():
        total_frames = len(files)
        sizes = [p.stat().st_size for p in files]
        total_bytes = sum(sizes)
        avg_mb = (total_bytes / total_frames) / (1024 * 1024) if total_frames else 0.0

        # Sample first, quarter, middle, three-quarter, and last frames (deduplicated)
        sample_indices = sorted(
            set(
                [
                    0,
                    max(0, total_frames // 4),
                    max(0, total_frames // 2),
                    max(0, (3 * total_frames) // 4),
                    max(0, total_frames - 1),
                ]
            )
        )

        samples = []
        union_grids = set()
        global_min = [float("inf")] * 3
        global_max = [float("-inf")] * 3

        for idx in sample_indices:
            info = inspect_single_vdb(files[idx], ovdb_mod=ovdb_mod)
            info["frame_index"] = idx
            samples.append(info)
            union_grids.update(info["grid_names"])
            for axis in range(3):
                global_min[axis] = min(global_min[axis], info["bbox_min"][axis])
                global_max[axis] = max(global_max[axis], info["bbox_max"][axis])

        seq_entry = {
            "sequence_key": seq_key,
            "first_file": files[0].name,
            "last_file": files[-1].name,
            "frame_count": total_frames,
            "total_size_mb": round(total_bytes / (1024 * 1024), 2),
            "avg_frame_size_mb": round(avg_mb, 3),
            "min_frame_size_mb": round(min(sizes) / (1024 * 1024), 3),
            "max_frame_size_mb": round(max(sizes) / (1024 * 1024), 3),
            "all_grid_names": sorted(union_grids),
            "sampled_bbox_min": [round(x, 4) for x in global_min],
            "sampled_bbox_max": [round(x, 4) for x in global_max],
            "sampled_bbox_span": [round(global_max[i] - global_min[i], 4) for i in range(3)],
            "samples": samples,
        }
        report["sequences"].append(seq_entry)

        print(f"\n--- Sequence: {seq_key} ---")
        print(f"  Frames: {total_frames} ({files[0].name} .. {files[-1].name})")
        print(
            f"  Total Size: {seq_entry['total_size_mb']} MB | "
            f"Per-frame: avg {seq_entry['avg_frame_size_mb']} MB "
            f"(min {seq_entry['min_frame_size_mb']}, max {seq_entry['max_frame_size_mb']})"
        )
        print(f"  Grids: {', '.join(seq_entry['all_grid_names']) or '(none)'}")
        print(
            f"  Sampled BBox: min={seq_entry['sampled_bbox_min']} "
            f"max={seq_entry['sampled_bbox_max']} span={seq_entry['sampled_bbox_span']}"
        )
        for s in samples:
            print(
                f"    [idx={s['frame_index']:3d}] {s['file']} ({s['size_mb']} MB) "
                f"magic={s['magic_ok']} grids={s['grid_names']} dim={s['dimensions']}"
            )

    if args.out:
        out_path = Path(args.out)
        out_path.parent.mkdir(parents=True, exist_ok=True)
        out_path.write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding="utf-8")
        print(f"\n[OK] Wrote inspection report to: {out_path.resolve()}")


if __name__ == "__main__":
    main()
