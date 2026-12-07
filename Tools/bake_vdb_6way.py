#!/usr/bin/env python3
"""
VFX-Forge Phase 1B: EmberGen OpenVDB -> 2K 64-Frame (8x8) 6-Way + Fire/Alpha + Temp + MV Baker
Runs inside Steam Blender 5.3+ headless with Cycles GPU (OPTIX/CUDA).
Uses HDR OpenEXR intermediate passes for zero highlight clipping and exact linear lightmaps.
"""

import argparse
import json
import math
import re
import sys
import time
from pathlib import Path

import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector

try:
    import openvdb as ovdb
except ImportError:
    ovdb = None


PACK_PRESETS = {
    "embergen_ground_exp": {
        "start_frame": 3,
        "end_frame": 173,
        "gamma": 1.22,
        "pitch_deg": 25.0,
        "bbox_margin_ratio": 0.095,  # Guarantees >=12.5% real pixel margin on all 4 sides
        "density_scale": 12.5,
        "fire_density_boost": 0.14,
        "anisotropy": 0.22,
        "rlt_sun_energy": 6.8,
        "bbf_sun_energy_bottom": 6.8,
        "bbf_sun_energy_back": 5.0,
        "bbf_sun_energy_front": 6.8,
        "has_temperature_grid": False,
        "fire_emission_gain": 6.5,
        "fire_max_ref": 6.2,
        "temp_max_ref": 6.5,
        "temp_emission_gain": 1.25,
    },
    "embergen_gasoline_exp": {
        "start_frame": 4,
        "end_frame": 128,
        "gamma": 1.12,
        "pitch_deg": 25.0,
        "bbox_margin_ratio": 0.078,  # Guarantees >=13.5% real pixel margin on all 4 sides
        "density_scale": 13.5,
        "fire_density_boost": 0.10,
        "anisotropy": 0.22,
        "rlt_sun_energy": 6.8,
        "bbf_sun_energy_bottom": 6.8,
        "bbf_sun_energy_back": 5.0,
        "bbf_sun_energy_front": 6.8,
        "has_temperature_grid": True,
        "fire_emission_gain": 12.5,
        "fire_max_ref": 0.92,
        "temp_max_ref": 1.60,
        "temp_emission_gain": 1.45,
    },
}


def parse_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    else:
        argv = []
    parser = argparse.ArgumentParser(description="Bake OpenVDB sequence to 2K 8x8 6-Way Flipbooks.")
    parser.add_argument("--pack", required=True, choices=list(PACK_PRESETS.keys()))
    parser.add_argument("--vdb-dir", required=True)
    parser.add_argument("--out-dir", required=True)
    parser.add_argument("--tile-size", type=int, default=256)
    parser.add_argument("--grid-dim", type=int, default=8)
    parser.add_argument("--samples", type=int, default=20)
    parser.add_argument("--temp-samples", type=int, default=12)
    parser.add_argument("--device-type", default="OPTIX", choices=["OPTIX", "CUDA", "CPU"])
    parser.add_argument("--test-frames", default="", help="Comma-separated slot indices (e.g. '22,52') for quick test.")
    return parser.parse_args(argv)


def natural_key(path: Path):
    return [int(tok) if tok.isdigit() else tok.lower() for tok in re.split(r"(\d+)", path.name)]


def compute_sample_indices(total_available: int, start_idx: int, end_idx: int, num_frames: int, gamma: float) -> list[int]:
    end_idx = min(end_idx, total_available - 1)
    start_idx = max(0, min(start_idx, end_idx))
    raw = []
    for k in range(num_frames):
        u = k / max(1, num_frames - 1)
        idx = int(round(start_idx + (end_idx - start_idx) * (u ** gamma)))
        raw.append(idx)
    out = []
    for k, val in enumerate(raw):
        if k == 0:
            out.append(val)
        else:
            prev = out[-1]
            rem = num_frames - 1 - k
            max_allowed = end_idx - rem
            if val <= prev and prev + 1 <= max_allowed:
                out.append(prev + 1)
            else:
                out.append(min(max(val, prev), end_idx))
    return out


def scan_sequence_bbox(vdb_files: list[Path], sample_indices: list[int]):
    """Compute exact world-space union bounding box across all sampled VDB frames."""
    g_min = np.array([1e18, 1e18, 1e18], dtype=np.float64)
    g_max = np.array([-1e18, -1e18, -1e18], dtype=np.float64)
    per_frame_bboxes = []

    if ovdb is not None:
        for idx in sample_indices:
            grids, _ = ovdb.readAll(str(vdb_files[idx]))
            f_min = np.array([1e18, 1e18, 1e18], dtype=np.float64)
            f_max = np.array([-1e18, -1e18, -1e18], dtype=np.float64)
            found = False
            for g in grids:
                if g.activeVoxelCount() == 0:
                    continue
                imin, imax = g.evalActiveVoxelBoundingBox()
                corners_idx = [
                    (x, y, z)
                    for x in (imin[0], imax[0])
                    for y in (imin[1], imax[1])
                    for z in (imin[2], imax[2])
                ]
                for c in corners_idx:
                    w = np.array(g.transform.indexToWorld(c), dtype=np.float64)
                    f_min = np.minimum(f_min, w)
                    f_max = np.maximum(f_max, w)
                    found = True
            if found:
                g_min = np.minimum(g_min, f_min)
                g_max = np.maximum(g_max, f_max)
                per_frame_bboxes.append((f_min, f_max))
            else:
                per_frame_bboxes.append((np.zeros(3), np.zeros(3)))
    else:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        vol_data = bpy.data.volumes.new(name="ScanVol")
        vol_obj = bpy.data.objects.new(name="ScanVolObj", object_data=vol_data)
        bpy.context.collection.objects.link(vol_obj)
        for idx in sample_indices:
            vol_data.filepath = str(vdb_files[idx].resolve())
            vol_data.grids.load()
            bpy.context.view_layer.update()
            depsgraph = bpy.context.evaluated_depsgraph_get()
            ev = vol_obj.evaluated_get(depsgraph)
            pts = np.array([list(v) for v in ev.bound_box], dtype=np.float64)
            f_min = pts.min(axis=0)
            f_max = pts.max(axis=0)
            g_min = np.minimum(g_min, f_min)
            g_max = np.maximum(g_max, f_max)
            per_frame_bboxes.append((f_min, f_max))

    return g_min, g_max, per_frame_bboxes


def configure_cycles(scene, tile_size: int, samples: int, device_type: str):
    scene.render.engine = "CYCLES"
    scene.render.resolution_x = tile_size
    scene.render.resolution_y = tile_size
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = True
    # Render intermediate passes to OpenEXR float32 so HDR values are never clipped prematurely!
    scene.render.image_settings.file_format = "OPEN_EXR"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.image_settings.color_depth = "32"
    scene.render.image_settings.exr_codec = "ZIP"

    scene.display_settings.display_device = "sRGB"
    scene.view_settings.view_transform = "Raw"
    scene.view_settings.look = "None"
    scene.view_settings.exposure = 0.0
    scene.view_settings.gamma = 1.0

    prefs = bpy.context.preferences.addons["cycles"].preferences
    if device_type in ("OPTIX", "CUDA"):
        try:
            prefs.compute_device_type = device_type
            prefs.refresh_devices()
            gpu_found = False
            for d in prefs.devices:
                if d.type == device_type:
                    d.use = True
                    gpu_found = True
                else:
                    d.use = False
            scene.cycles.device = "GPU" if gpu_found else "CPU"
        except Exception as exc:
            print(f"[WARN] GPU setup failed ({exc}), falling back to CPU")
            scene.cycles.device = "CPU"
    else:
        scene.cycles.device = "CPU"

    scene.cycles.samples = samples
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.adaptive_threshold = 0.025
    scene.cycles.use_denoising = True
    try:
        scene.cycles.denoiser = "OPENIMAGEDENOISE"
        scene.cycles.denoising_input_passes = "RGB"
    except Exception:
        pass

    scene.cycles.max_bounces = 4
    scene.cycles.diffuse_bounces = 1
    scene.cycles.glossy_bounces = 0
    scene.cycles.transmission_bounces = 0
    scene.cycles.transparent_max_bounces = 8
    scene.cycles.volume_bounces = 3
    scene.cycles.volume_step_rate = 1.0
    scene.cycles.volume_preview_step_rate = 1.0
    scene.cycles.volume_max_steps = 256
    scene.cycles.use_light_tree = False

    world = bpy.data.worlds.new("BakeWorld")
    scene.world = world
    if hasattr(world, "use_nodes") and not world.use_nodes:
        world.use_nodes = True
    nt = world.node_tree
    nt.nodes.clear()
    bg = nt.nodes.new("ShaderNodeBackground")
    bg.inputs["Color"].default_value = (0.0, 0.0, 0.0, 1.0)
    bg.inputs["Strength"].default_value = 0.0
    out = nt.nodes.new("ShaderNodeOutputWorld")
    nt.links.new(bg.outputs["Background"], out.inputs["Surface"])


def make_sun_lamp(name: str, light_from_dir: Vector, color_rgb: tuple, energy: float, angle_deg: float = 12.0):
    ldata = bpy.data.lights.new(name=name, type="SUN")
    ldata.color = color_rgb
    ldata.energy = energy
    ldata.angle = math.radians(angle_deg)
    lobj = bpy.data.objects.new(name=name, object_data=ldata)
    bpy.context.collection.objects.link(lobj)

    z_axis = light_from_dir.normalized()
    up_hint = Vector((0.0, 0.0, 1.0)) if abs(z_axis.z) < 0.95 else Vector((1.0, 0.0, 0.0))
    x_axis = up_hint.cross(z_axis).normalized()
    y_axis = z_axis.cross(x_axis).normalized()
    rot_mat = Matrix((x_axis, y_axis, z_axis)).transposed().to_4x4()
    lobj.matrix_world = rot_mat
    return lobj


def build_smoke_material(preset: dict) -> bpy.types.Material:
    mat = bpy.data.materials.new(name="Mat_6Way_Smoke")
    if hasattr(mat, "use_nodes") and not mat.use_nodes:
        mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    pv = nt.nodes.new("ShaderNodeVolumePrincipled")
    pv.inputs["Color"].default_value = (0.94, 0.94, 0.94, 1.0)
    pv.inputs["Anisotropy"].default_value = preset["anisotropy"]
    pv.inputs["Emission Strength"].default_value = 0.0
    pv.inputs["Blackbody Intensity"].default_value = 0.0

    attr_d = nt.nodes.new("ShaderNodeAttribute")
    attr_d.attribute_name = "density"

    attr_f = nt.nodes.new("ShaderNodeAttribute")
    attr_f.attribute_name = "flames"

    mul_f = nt.nodes.new("ShaderNodeMath")
    mul_f.operation = "MULTIPLY"
    mul_f.inputs[1].default_value = preset["fire_density_boost"]

    add_df = nt.nodes.new("ShaderNodeMath")
    add_df.operation = "ADD"

    mul_scale = nt.nodes.new("ShaderNodeMath")
    mul_scale.operation = "MULTIPLY"
    mul_scale.inputs[1].default_value = preset["density_scale"]

    nt.links.new(attr_f.outputs["Fac"], mul_f.inputs[0])
    nt.links.new(attr_d.outputs["Fac"], add_df.inputs[0])
    nt.links.new(mul_f.outputs["Value"], add_df.inputs[1])
    nt.links.new(add_df.outputs["Value"], mul_scale.inputs[0])
    nt.links.new(mul_scale.outputs["Value"], pv.inputs["Density"])
    nt.links.new(pv.outputs["Volume"], out.inputs["Volume"])
    return mat


def build_fire_material(preset: dict) -> bpy.types.Material:
    mat = bpy.data.materials.new(name="Mat_Fire_Alpha")
    if hasattr(mat, "use_nodes") and not mat.use_nodes:
        mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    pv = nt.nodes.new("ShaderNodeVolumePrincipled")
    pv.inputs["Color"].default_value = (0.015, 0.015, 0.015, 1.0)
    pv.inputs["Anisotropy"].default_value = 0.0
    pv.inputs["Blackbody Intensity"].default_value = 0.0

    attr_d = nt.nodes.new("ShaderNodeAttribute")
    attr_d.attribute_name = "density"

    attr_f = nt.nodes.new("ShaderNodeAttribute")
    attr_f.attribute_name = "flames"

    mul_fd = nt.nodes.new("ShaderNodeMath")
    mul_fd.operation = "MULTIPLY"
    mul_fd.inputs[1].default_value = preset["fire_density_boost"]

    add_df = nt.nodes.new("ShaderNodeMath")
    add_df.operation = "ADD"

    mul_scale = nt.nodes.new("ShaderNodeMath")
    mul_scale.operation = "MULTIPLY"
    mul_scale.inputs[1].default_value = preset["density_scale"]

    nt.links.new(attr_f.outputs["Fac"], mul_fd.inputs[0])
    nt.links.new(attr_d.outputs["Fac"], add_df.inputs[0])
    nt.links.new(mul_fd.outputs["Value"], add_df.inputs[1])
    nt.links.new(add_df.outputs["Value"], mul_scale.inputs[0])
    nt.links.new(mul_scale.outputs["Value"], pv.inputs["Density"])

    # Emission strength driven by flames (non-linear punch for bright core, dark smoke crevices)
    div_f = nt.nodes.new("ShaderNodeMath")
    div_f.operation = "DIVIDE"
    div_f.inputs[1].default_value = preset["fire_max_ref"]

    pow_f = nt.nodes.new("ShaderNodeMath")
    pow_f.operation = "POWER"
    pow_f.inputs[1].default_value = 1.45

    gain_f = nt.nodes.new("ShaderNodeMath")
    gain_f.operation = "MULTIPLY"
    gain_f.inputs[1].default_value = preset["fire_emission_gain"]

    nt.links.new(attr_f.outputs["Fac"], div_f.inputs[0])
    nt.links.new(div_f.outputs["Value"], pow_f.inputs[0])
    nt.links.new(pow_f.outputs["Value"], gain_f.inputs[0])
    nt.links.new(gain_f.outputs["Value"], pv.inputs["Emission Strength"])

    # Rich blackbody color ramp spanning deep crimson -> fiery orange -> golden yellow -> hot incandescent white
    bb = nt.nodes.new("ShaderNodeBlackbody")
    if preset["has_temperature_grid"]:
        attr_t = nt.nodes.new("ShaderNodeAttribute")
        attr_t.attribute_name = "temperature"
        map_norm = nt.nodes.new("ShaderNodeMapRange")
        map_norm.clamp = True
        map_norm.inputs["From Min"].default_value = 0.12
        map_norm.inputs["From Max"].default_value = preset["temp_max_ref"]
        map_norm.inputs["To Min"].default_value = 0.0
        map_norm.inputs["To Max"].default_value = 1.0

        pow_t = nt.nodes.new("ShaderNodeMath")
        pow_t.operation = "POWER"
        pow_t.inputs[1].default_value = 1.35

        map_k = nt.nodes.new("ShaderNodeMapRange")
        map_k.clamp = True
        map_k.inputs["From Min"].default_value = 0.0
        map_k.inputs["From Max"].default_value = 1.0
        map_k.inputs["To Min"].default_value = 1050.0
        map_k.inputs["To Max"].default_value = 4600.0

        nt.links.new(attr_t.outputs["Fac"], map_norm.inputs["Value"])
        nt.links.new(map_norm.outputs["Result"], pow_t.inputs[0])
        nt.links.new(pow_t.outputs["Value"], map_k.inputs["Value"])
        nt.links.new(map_k.outputs["Result"], bb.inputs["Temperature"])
    else:
        map_norm = nt.nodes.new("ShaderNodeMapRange")
        map_norm.clamp = True
        map_norm.inputs["From Min"].default_value = 0.15
        map_norm.inputs["From Max"].default_value = preset["fire_max_ref"]
        map_norm.inputs["To Min"].default_value = 0.0
        map_norm.inputs["To Max"].default_value = 1.0

        pow_t = nt.nodes.new("ShaderNodeMath")
        pow_t.operation = "POWER"
        pow_t.inputs[1].default_value = 1.15

        map_k = nt.nodes.new("ShaderNodeMapRange")
        map_k.clamp = True
        map_k.inputs["From Min"].default_value = 0.0
        map_k.inputs["From Max"].default_value = 1.0
        map_k.inputs["To Min"].default_value = 1050.0
        map_k.inputs["To Max"].default_value = 4400.0

        nt.links.new(attr_f.outputs["Fac"], map_norm.inputs["Value"])
        nt.links.new(map_norm.outputs["Result"], pow_t.inputs[0])
        nt.links.new(pow_t.outputs["Value"], map_k.inputs["Value"])
        nt.links.new(map_k.outputs["Result"], bb.inputs["Temperature"])

    nt.links.new(bb.outputs["Color"], pv.inputs["Emission Color"])
    nt.links.new(pv.outputs["Volume"], out.inputs["Volume"])
    return mat


def build_temp_material(preset: dict) -> bpy.types.Material:
    mat = bpy.data.materials.new(name="Mat_Temp_Field")
    if hasattr(mat, "use_nodes") and not mat.use_nodes:
        mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    pv = nt.nodes.new("ShaderNodeVolumePrincipled")
    pv.inputs["Color"].default_value = (0.0, 0.0, 0.0, 1.0)
    pv.inputs["Emission Color"].default_value = (1.0, 1.0, 1.0, 1.0)
    pv.inputs["Blackbody Intensity"].default_value = 0.0

    attr_d = nt.nodes.new("ShaderNodeAttribute")
    attr_d.attribute_name = "density"
    mul_d = nt.nodes.new("ShaderNodeMath")
    mul_d.operation = "MULTIPLY"
    mul_d.inputs[1].default_value = preset["density_scale"] * 0.72
    nt.links.new(attr_d.outputs["Fac"], mul_d.inputs[0])
    nt.links.new(mul_d.outputs["Value"], pv.inputs["Density"])

    attr_src = nt.nodes.new("ShaderNodeAttribute")
    attr_src.attribute_name = "temperature" if preset["has_temperature_grid"] else "flames"

    map_t = nt.nodes.new("ShaderNodeMapRange")
    map_t.clamp = True
    map_t.inputs["From Min"].default_value = 0.08
    map_t.inputs["From Max"].default_value = preset["temp_max_ref"]
    map_t.inputs["To Min"].default_value = 0.0
    map_t.inputs["To Max"].default_value = 1.0

    pow_t = nt.nodes.new("ShaderNodeMath")
    pow_t.operation = "POWER"
    pow_t.inputs[1].default_value = 1.15

    mul_gain = nt.nodes.new("ShaderNodeMath")
    mul_gain.operation = "MULTIPLY"
    mul_gain.inputs[1].default_value = preset["temp_emission_gain"]

    nt.links.new(attr_src.outputs["Fac"], map_t.inputs["Value"])
    nt.links.new(map_t.outputs["Result"], pow_t.inputs[0])
    nt.links.new(pow_t.outputs["Value"], mul_gain.inputs[0])
    nt.links.new(mul_gain.outputs["Value"], pv.inputs["Emission Strength"])
    nt.links.new(pv.outputs["Volume"], out.inputs["Volume"])
    return mat


def read_render_rgba_hdr(exr_path: Path, tile_size: int) -> np.ndarray:
    """Load Blender OpenEXR float32 RGBA into top-down float32 (H, W, 4)."""
    img = bpy.data.images.load(str(exr_path), check_existing=False)
    try:
        img.colorspace_settings.name = "Non-Color"
    except Exception:
        pass
    buf = np.empty(tile_size * tile_size * 4, dtype=np.float32)
    img.pixels.foreach_get(buf)
    bpy.data.images.remove(img)
    arr = buf.reshape((tile_size, tile_size, 4))
    arr = np.nan_to_num(arr, nan=0.0, posinf=0.0, neginf=0.0)
    return np.ascontiguousarray(arr[::-1, :, :])


def aces_filmic_tonemap(hdr_rgb: np.ndarray, exposure: float = 1.0) -> np.ndarray:
    """ACES Filmic curve with natural warm-to-white incandescent highlight desaturation."""
    x = np.maximum(hdr_rgb * exposure, 0.0)
    # Slight highlight desaturation (shift very bright orange toward creamy yellow-white)
    lum = 0.2126 * x[..., 0:1] + 0.7152 * x[..., 1:2] + 0.0722 * x[..., 2:3]
    desat = np.clip((lum - 0.6) / 3.5, 0.0, 0.58)
    x = x * (1.0 - desat) + lum * desat
    a, b, c, d, e = 2.51, 0.03, 2.43, 0.59, 0.14
    mapped = np.clip((x * (a * x + b)) / (x * (c * x + d) + e), 0.0, 1.0)
    return mapped ** (1.0 / 2.2)


def save_png_from_float(arr: np.ndarray, out_path: Path, is_rgba: bool = False):
    h, w = arr.shape[:2]
    arr_clamped = np.clip(arr, 0.0, 1.0).astype(np.float32)
    if arr_clamped.ndim == 2:
        rgba = np.ones((h, w, 4), dtype=np.float32)
        rgba[:, :, 0] = arr_clamped
        rgba[:, :, 1] = arr_clamped
        rgba[:, :, 2] = arr_clamped
    elif arr_clamped.shape[2] == 3:
        rgba = np.ones((h, w, 4), dtype=np.float32)
        rgba[:, :, :3] = arr_clamped
    else:
        rgba = arr_clamped

    rgba_bl = np.ascontiguousarray(rgba[::-1, :, :])
    img = bpy.data.images.new(name=f"Out_{out_path.stem}", width=w, height=h, alpha=is_rgba, float_buffer=False)
    try:
        img.colorspace_settings.name = "Non-Color"
    except Exception:
        pass
    img.pixels.foreach_set(rgba_bl.ravel())

    scene = bpy.context.scene
    old_fmt = scene.render.image_settings.file_format
    old_mode = scene.render.image_settings.color_mode
    old_depth = scene.render.image_settings.color_depth
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA" if is_rgba else "RGB"
    scene.render.image_settings.color_depth = "8"
    img.filepath_raw = str(out_path)
    img.file_format = "PNG"
    img.save_render(str(out_path), scene=scene)
    bpy.data.images.remove(img)

    scene.render.image_settings.file_format = old_fmt
    scene.render.image_settings.color_mode = old_mode
    scene.render.image_settings.color_depth = old_depth


def box_blur_2d(img: np.ndarray, radius: int = 2) -> np.ndarray:
    if radius <= 0:
        return img
    k = 2 * radius + 1
    pad = np.pad(img, ((radius, radius), (radius, radius)), mode="edge")
    cs = np.cumsum(np.pad(pad, ((0, 0), (1, 0)), mode="constant"), axis=1)
    tmp = (cs[:, k:] - cs[:, :-k]) / k
    cs2 = np.cumsum(np.pad(tmp, ((1, 0), (0, 0)), mode="constant"), axis=0)
    out = (cs2[k:, :] - cs2[:-k, :]) / k
    return out.astype(np.float32)


def gaussian_smooth(img: np.ndarray, radius: int = 2, passes: int = 2) -> np.ndarray:
    out = img.astype(np.float32)
    for _ in range(passes):
        out = box_blur_2d(out, radius)
    return out


def warp_image_bilinear(img: np.ndarray, u: np.ndarray, v: np.ndarray) -> np.ndarray:
    h, w = img.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    sx = np.clip(xx + u, 0.0, w - 1.001)
    sy = np.clip(yy + v, 0.0, h - 1.001)
    x0 = np.floor(sx).astype(np.int32)
    y0 = np.floor(sy).astype(np.int32)
    x1 = np.minimum(x0 + 1, w - 1)
    y1 = np.minimum(y0 + 1, h - 1)
    wx = sx - x0
    wy = sy - y0
    return (
        img[y0, x0] * (1.0 - wx) * (1.0 - wy)
        + img[y0, x1] * wx * (1.0 - wy)
        + img[y1, x0] * (1.0 - wx) * wy
        + img[y1, x1] * wx * wy
    ).astype(np.float32)


def downsample_2x(img: np.ndarray) -> np.ndarray:
    h, w = img.shape
    h2, w2 = h // 2, w // 2
    sm = gaussian_smooth(img, radius=1, passes=1)
    return (
        0.25
        * (
            sm[0 : 2 * h2 : 2, 0 : 2 * w2 : 2]
            + sm[1 : 2 * h2 : 2, 0 : 2 * w2 : 2]
            + sm[0 : 2 * h2 : 2, 1 : 2 * w2 : 2]
            + sm[1 : 2 * h2 : 2, 1 : 2 * w2 : 2]
        )
    ).astype(np.float32)


def upsample_2x(img: np.ndarray, target_h: int, target_w: int) -> np.ndarray:
    h, w = img.shape
    yy = np.linspace(0.0, h - 1.0, target_h, dtype=np.float32)
    xx = np.linspace(0.0, w - 1.0, target_w, dtype=np.float32)
    y0 = np.floor(yy).astype(np.int32)
    x0 = np.floor(xx).astype(np.int32)
    y1 = np.minimum(y0 + 1, h - 1)
    x1 = np.minimum(x0 + 1, w - 1)
    wy = (yy - y0)[:, None]
    wx = (xx - x0)[None, :]
    return (
        img[y0[:, None], x0[None, :]] * (1.0 - wx) * (1.0 - wy)
        + img[y0[:, None], x1[None, :]] * wx * (1.0 - wy)
        + img[y1[:, None], x0[None, :]] * (1.0 - wx) * wy
        + img[y1[:, None], x1[None, :]] * wx * wy
    ).astype(np.float32)


def compute_pyramidal_optical_flow(im0: np.ndarray, im1: np.ndarray, levels: int = 4, alpha_reg: float = 0.09) -> tuple[np.ndarray, np.ndarray]:
    p0 = [im0.astype(np.float32)]
    p1 = [im1.astype(np.float32)]
    for _ in range(levels - 1):
        p0.append(downsample_2x(p0[-1]))
        p1.append(downsample_2x(p1[-1]))

    u = np.zeros_like(p0[-1], dtype=np.float32)
    v = np.zeros_like(p0[-1], dtype=np.float32)

    for lvl in range(levels - 1, -1, -1):
        i0 = gaussian_smooth(p0[lvl], radius=1, passes=1)
        i1 = gaussian_smooth(p1[lvl], radius=1, passes=1)
        if lvl < levels - 1:
            u = upsample_2x(u, i0.shape[0], i0.shape[1]) * 2.0
            v = upsample_2x(v, i0.shape[0], i0.shape[1]) * 2.0

        n_warps = 3 if lvl > 0 else 2
        n_iters = 22 if lvl > 0 else 16
        for _ in range(n_warps):
            i1w = warp_image_bilinear(i1, u, v)
            ix = 0.25 * (
                np.roll(i0, -1, axis=1) - np.roll(i0, 1, axis=1)
                + np.roll(i1w, -1, axis=1) - np.roll(i1w, 1, axis=1)
            )
            iy = 0.25 * (
                np.roll(i0, -1, axis=0) - np.roll(i0, 1, axis=0)
                + np.roll(i1w, -1, axis=0) - np.roll(i1w, 1, axis=0)
            )
            it = i1w - i0
            denom = alpha_reg * alpha_reg + ix * ix + iy * iy + 1e-6

            du = np.zeros_like(u)
            dv = np.zeros_like(v)
            for _ in range(n_iters):
                du_avg = 0.25 * (
                    np.roll(du, 1, axis=0) + np.roll(du, -1, axis=0)
                    + np.roll(du, 1, axis=1) + np.roll(du, -1, axis=1)
                )
                dv_avg = 0.25 * (
                    np.roll(dv, 1, axis=0) + np.roll(dv, -1, axis=0)
                    + np.roll(dv, 1, axis=1) + np.roll(dv, -1, axis=1)
                )
                term = (ix * du_avg + iy * dv_avg + it) / denom
                du = du_avg - ix * term
                dv = dv_avg - iy * term
            u = np.clip(u + du, -32.0, 32.0)
            v = np.clip(v + dv, -32.0, 32.0)

        u = gaussian_smooth(u, radius=1, passes=1)
        v = gaussian_smooth(v, radius=1, passes=1)

    return u, v


def main():
    t0 = time.time()
    args = parse_args()
    preset = PACK_PRESETS[args.pack]
    vdb_dir = Path(args.vdb_dir).resolve()
    out_dir = Path(args.out_dir).resolve()
    out_dir.mkdir(parents=True, exist_ok=True)

    vdb_files = sorted(vdb_dir.glob("*.vdb"), key=natural_key)
    if not vdb_files:
        print(f"[ERROR] No VDB files found in {vdb_dir}", file=sys.stderr)
        sys.exit(1)

    num_frames = args.grid_dim * args.grid_dim
    sample_indices = compute_sample_indices(
        len(vdb_files), preset["start_frame"], preset["end_frame"], num_frames, preset["gamma"]
    )
    print(f"=== VFX-Forge 6-Way HDR Baker: {args.pack} ===")
    print(f"VDB dir      : {vdb_dir} ({len(vdb_files)} raw frames)")
    print(f"Sample range : {sample_indices[0]}..{sample_indices[-1]} ({len(set(sample_indices))} unique / {num_frames} slots)")

    t_scan = time.time()
    g_min, g_max, per_frame_bboxes = scan_sequence_bbox(vdb_files, sample_indices)
    span_raw = g_max - g_min
    max_raw_span = float(np.max(span_raw))
    norm_scale = 2.0 / max(max_raw_span, 1e-4)
    raw_center = 0.5 * (g_min + g_max)
    print(
        f"Union BBox   : min={np.round(g_min,2).tolist()} max={np.round(g_max,2).tolist()} "
        f"span={np.round(span_raw,2).tolist()} | norm_scale={norm_scale:.6f} ({time.time()-t_scan:.1f}s)"
    )

    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    configure_cycles(scene, args.tile_size, args.samples, args.device_type)

    vol_data = bpy.data.volumes.new(name="BakeVolume")
    vol_data.is_sequence = False
    vol_obj = bpy.data.objects.new(name="BakeVolumeObj", object_data=vol_data)
    bpy.context.collection.objects.link(vol_obj)
    vol_obj.scale = (norm_scale, norm_scale, norm_scale)
    vol_obj.location = tuple((-raw_center * norm_scale).tolist())

    cam_rot_euler = Euler((math.radians(90.0 - preset["pitch_deg"]), 0.0, 0.0), "XYZ")
    cam_mat = cam_rot_euler.to_matrix()
    cam_right = cam_mat @ Vector((1.0, 0.0, 0.0))
    cam_up = cam_mat @ Vector((0.0, 1.0, 0.0))
    cam_back_dir = cam_mat @ Vector((0.0, 0.0, -1.0))
    cam_front_dir = cam_mat @ Vector((0.0, 0.0, 1.0))

    u_min, u_max = 1e18, -1e18
    v_min, v_max = 1e18, -1e18
    for f_min, f_max in per_frame_bboxes:
        if np.all(f_min == 0) and np.all(f_max == 0):
            continue
        for x in (f_min[0], f_max[0]):
            for y in (f_min[1], f_max[1]):
                for z in (f_min[2], f_max[2]):
                    p = Vector(((x - raw_center[0]) * norm_scale, (y - raw_center[1]) * norm_scale, (z - raw_center[2]) * norm_scale))
                    u = p.dot(cam_right)
                    v = p.dot(cam_up)
                    u_min = min(u_min, u)
                    u_max = max(u_max, u)
                    v_min = min(v_min, v)
                    v_max = max(v_max, v)

    u_center = 0.5 * (u_min + u_max)
    v_center = 0.5 * (v_min + v_max)
    proj_span = max(u_max - u_min, v_max - v_min)
    bbox_margin = preset["bbox_margin_ratio"]
    ortho_scale = proj_span / max(0.1, 1.0 - 2.0 * bbox_margin)

    cam_data = bpy.data.cameras.new(name="OrthoCam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = ortho_scale
    cam_data.clip_start = 0.05
    cam_data.clip_end = 50.0
    cam_obj = bpy.data.objects.new(name="OrthoCamObj", object_data=cam_data)
    bpy.context.collection.objects.link(cam_obj)
    cam_target = cam_right * u_center + cam_up * v_center
    cam_obj.location = cam_target + cam_front_dir * 6.0
    cam_obj.rotation_euler = cam_rot_euler
    scene.camera = cam_obj
    print(f"Ortho framing: proj_span={proj_span:.4f}, ortho_scale={ortho_scale:.4f}, bbox_margin={bbox_margin*100:.1f}%")

    sun_rlt = [
        make_sun_lamp("Sun_Right_R", cam_right, (1.0, 0.0, 0.0), preset["rlt_sun_energy"]),
        make_sun_lamp("Sun_Left_G", -cam_right, (0.0, 1.0, 0.0), preset["rlt_sun_energy"]),
        make_sun_lamp("Sun_Top_B", cam_up, (0.0, 0.0, 1.0), preset["rlt_sun_energy"]),
    ]
    sun_bbf = [
        make_sun_lamp("Sun_Bottom_R", -cam_up, (1.0, 0.0, 0.0), preset["bbf_sun_energy_bottom"]),
        make_sun_lamp("Sun_Back_G", cam_back_dir, (0.0, 1.0, 0.0), preset["bbf_sun_energy_back"]),
        make_sun_lamp("Sun_Front_B", cam_front_dir, (0.0, 0.0, 1.0), preset["bbf_sun_energy_front"]),
    ]

    mat_smoke = build_smoke_material(preset)
    mat_fire = build_fire_material(preset)
    mat_temp = build_temp_material(preset)

    def set_lamps(rlt_on: bool, bbf_on: bool):
        for l in sun_rlt:
            l.hide_render = not rlt_on
        for l in sun_bbf:
            l.hide_render = not bbf_on

    def assign_mat(mat):
        vol_data.materials.clear()
        vol_data.materials.append(mat)

    tmp_exr = out_dir / "_tmp_pass.exr"

    def render_frame_4passes(slot_idx: int):
        vdb_idx = sample_indices[slot_idx]
        vol_data.filepath = str(vdb_files[vdb_idx].resolve())
        try:
            vol_data.grids.load()
        except Exception:
            pass
        bpy.context.view_layer.update()

        # Pass 1: RLT
        assign_mat(mat_smoke)
        set_lamps(True, False)
        scene.cycles.samples = args.samples
        scene.cycles.volume_bounces = 3
        scene.render.filepath = str(tmp_exr)
        bpy.ops.render.render(write_still=True)
        rlt_rgba = read_render_rgba_hdr(tmp_exr, args.tile_size)

        # Pass 2: BBF
        set_lamps(False, True)
        scene.render.filepath = str(tmp_exr)
        bpy.ops.render.render(write_still=True)
        bbf_rgba = read_render_rgba_hdr(tmp_exr, args.tile_size)

        # Pass 3: Fire + Alpha
        assign_mat(mat_fire)
        set_lamps(False, False)
        scene.cycles.samples = max(16, args.samples)
        scene.cycles.volume_bounces = 0
        scene.render.filepath = str(tmp_exr)
        bpy.ops.render.render(write_still=True)
        fire_rgba = read_render_rgba_hdr(tmp_exr, args.tile_size)

        # Pass 4: Temp Field
        assign_mat(mat_temp)
        set_lamps(False, False)
        scene.cycles.samples = args.temp_samples
        scene.cycles.volume_bounces = 0
        scene.render.filepath = str(tmp_exr)
        bpy.ops.render.render(write_still=True)
        temp_rgba = read_render_rgba_hdr(tmp_exr, args.tile_size)

        return rlt_rgba, bbf_rgba, fire_rgba, temp_rgba

    # Quick diagnostic mode for 1..N test frames
    if args.test_frames.strip():
        slots = [int(x.strip()) for x in args.test_frames.split(",") if x.strip()]
        ts = args.tile_size
        rows = []
        for tf in slots:
            tf0 = time.time()
            rlt, bbf, fire, temp = render_frame_4passes(tf)
            dt = time.time() - tf0
            a = np.maximum(rlt[:, :, 3], fire[:, :, 3])
            ys, xs = np.where(a > 0.01)
            ml = (xs.min() / ts) if len(xs) else 0.5
            mr = ((ts - 1 - xs.max()) / ts) if len(xs) else 0.5
            mt = (ys.min() / ts) if len(xs) else 0.5
            mb = ((ts - 1 - ys.max()) / ts) if len(xs) else 0.5
            print(
                f"[TEST slot={tf:2d} vdb={sample_indices[tf]:3d}] {dt:.2f}s | "
                f"margins=({ml*100:.1f}%,{mr*100:.1f}%,{mt*100:.1f}%,{mb*100:.1f}%) | "
                f"RLT_p99={np.percentile(rlt[:,:,:3],99.5):.2f} BBF_p99={np.percentile(bbf[:,:,:3],99.5):.2f} "
                f"FIRE_p99={np.percentile(fire[:,:,:3],99.5):.2f} TEMP_p99={np.percentile(temp[:,:,0],99.5):.2f}"
            )
            strip = np.zeros((ts, ts * 5, 3), dtype=np.float32)
            strip[:, 0:ts] = np.clip(rlt[:, :, :3] / (1.0 + 0.15 * rlt[:, :, :3]), 0, 1)
            strip[:, ts : 2 * ts] = np.clip(bbf[:, :, :3] / (1.0 + 0.15 * bbf[:, :, :3]), 0, 1)
            strip[:, 2 * ts : 3 * ts] = aces_filmic_tonemap(fire[:, :, :3], exposure=0.85)
            t_vis = np.clip(temp[:, :, 0:1] / max(float(np.percentile(temp[:, :, 0], 99.5)), 0.3), 0, 1)
            strip[:, 3 * ts : 4 * ts] = np.repeat(t_vis, 3, axis=2)
            strip[:, 4 * ts : 5 * ts] = np.repeat(np.clip(a[:, :, None], 0, 1), 3, axis=2)
            rows.append(strip)
        if tmp_exr.exists():
            tmp_exr.unlink()
        out_strip = np.concatenate(rows, axis=0)
        test_out = out_dir / "_test_diag.png"
        save_png_from_float(out_strip, test_out, is_rgba=False)
        print(f"[TEST] Saved diagnostic image: {test_out}")
        return

    # Full 64-frame bake
    ts = args.tile_size
    gd = args.grid_dim
    atlas_sz = ts * gd

    rlt_frames = np.zeros((num_frames, ts, ts, 3), dtype=np.float32)
    bbf_frames = np.zeros((num_frames, ts, ts, 3), dtype=np.float32)
    fire_frames = np.zeros((num_frames, ts, ts, 3), dtype=np.float32)
    alpha_frames = np.zeros((num_frames, ts, ts), dtype=np.float32)
    temp_frames = np.zeros((num_frames, ts, ts), dtype=np.float32)

    t_render_start = time.time()
    for slot in range(num_frames):
        tf0 = time.time()
        rlt, bbf, fire, temp = render_frame_4passes(slot)
        rlt_frames[slot] = np.maximum(rlt[:, :, :3], 0.0)
        bbf_frames[slot] = np.maximum(bbf[:, :, :3], 0.0)
        fire_frames[slot] = np.maximum(fire[:, :, :3], 0.0)
        alpha_frames[slot] = np.clip(np.maximum(rlt[:, :, 3], fire[:, :, 3]), 0.0, 1.0)
        temp_frames[slot] = np.maximum(temp[:, :, 0], 0.0)
        if (slot + 1) % 8 == 0 or slot == 0:
            elapsed = time.time() - t_render_start
            eta = elapsed / (slot + 1) * (num_frames - slot - 1)
            print(
                f"  [{slot+1:2d}/{num_frames}] vdb={sample_indices[slot]:3d} "
                f"({time.time()-tf0:.2f}s/f, elapsed={elapsed:.1f}s, ETA={eta:.1f}s) "
                f"a_max={alpha_frames[slot].max():.2f} rlt_max={rlt_frames[slot].max():.2f} fire_max={fire_frames[slot].max():.2f}"
            )

    if tmp_exr.exists():
        tmp_exr.unlink()

    render_elapsed = time.time() - t_render_start
    print(f"Render complete in {render_elapsed:.1f}s. Normalizing HDR channels & computing optical flow...")

    # Global sequence normalization on HDR lightmaps (preserves strict inter-channel & temporal linearity!)
    active_vox = alpha_frames > 0.05
    if np.any(active_vox):
        p995_rlt = float(np.percentile(rlt_frames[active_vox], 99.6))
        p995_bbf = float(np.percentile(bbf_frames[active_vox], 99.6))
    else:
        p995_rlt = p995_bbf = 1.0
    lm_ref = max(p995_rlt, p995_bbf, 0.5)
    lm_scale = 0.90 / lm_ref
    # Soft rolloff only above 0.92 so 0..0.92 stays 100% linear while stray hot spikes never harsh-clip
    def soft_linear_norm(x: np.ndarray) -> np.ndarray:
        y = x * lm_scale
        return np.where(y <= 0.85, y, 0.85 + 0.15 * np.tanh((y - 0.85) / 0.25))

    rlt_norm = np.clip(soft_linear_norm(rlt_frames), 0.0, 1.0)
    bbf_norm = np.clip(soft_linear_norm(bbf_frames), 0.0, 1.0)

    # Fire HDR -> ACES Filmic sRGB (rich incandescent white-gold core + fiery orange body + crimson edges)
    fire_active = fire_frames[fire_frames > 0.02]
    fire_p995 = float(np.percentile(fire_active, 99.5)) if len(fire_active) > 0 else 2.0
    fire_exposure = 3.2 / max(fire_p995, 0.5)
    fire_srgb = aces_filmic_tonemap(fire_frames, exposure=fire_exposure)
    fire_srgb = np.where(fire_srgb < 0.004, 0.0, fire_srgb)

    # Temperature field: smooth global HDR normalization -> [0, 1] linear grayscale
    temp_active = temp_frames[temp_frames > 0.02]
    temp_p995 = float(np.percentile(temp_active, 99.5)) if len(temp_active) > 0 else 1.0
    temp_norm = temp_frames / max(temp_p995, 0.3)
    temp_norm = np.clip(temp_norm / (1.0 + 0.15 * temp_norm) * 1.15, 0.0, 1.0)
    temp_norm = np.where(temp_norm < 0.006, 0.0, temp_norm)

    # Clean alpha edges & mildly denoise wispy translucent tails (OIDN only denoises RGB)
    alpha_clean = np.clip(alpha_frames, 0.0, 1.0)
    for s in range(num_frames):
        a_sm = box_blur_2d(alpha_clean[s], radius=1)
        # Blend smoothing only on translucent wisps (0 < alpha < 0.85) so crisp opaque cores keep full detail
        wisp_w = np.clip(1.0 - np.abs(alpha_clean[s] - 0.35) / 0.55, 0.0, 0.55)
        alpha_clean[s] = alpha_clean[s] * (1.0 - wisp_w) + a_sm * wisp_w
    alpha_clean = np.where(alpha_clean < 0.005, 0.0, alpha_clean)

    # Strict Zero-Border-Clipping & Margin Verification
    union_mask = np.max(alpha_clean, axis=0) > 0.01
    ys, xs = np.where(union_mask)
    if len(xs) > 0:
        margin_left = float(xs.min()) / ts
        margin_right = float(ts - 1 - xs.max()) / ts
        margin_top = float(ys.min()) / ts
        margin_bottom = float(ts - 1 - ys.max()) / ts
    else:
        margin_left = margin_right = margin_top = margin_bottom = 0.5
    border_max_alpha = float(
        max(
            alpha_clean[:, 0, :].max(),
            alpha_clean[:, -1, :].max(),
            alpha_clean[:, :, 0].max(),
            alpha_clean[:, :, -1].max(),
        )
    )
    active_frames = int(np.sum(np.max(alpha_clean, axis=(1, 2)) > 0.05))
    min_margin = min(margin_left, margin_right, margin_top, margin_bottom)
    print(
        f"Margin check : L={margin_left*100:.1f}% R={margin_right*100:.1f}% "
        f"T={margin_top*100:.1f}% B={margin_bottom*100:.1f}% (min={min_margin*100:.1f}%) | "
        f"border_max_alpha={border_max_alpha:.5f} | active={active_frames}/{num_frames}"
    )

    # Compute smooth dense pyramidal optical flow
    t_mv0 = time.time()
    flow_u = np.zeros((num_frames, ts, ts), dtype=np.float32)
    flow_v = np.zeros((num_frames, ts, ts), dtype=np.float32)

    lum_seq = np.zeros((num_frames, ts, ts), dtype=np.float32)
    for s in range(num_frames):
        smoke_l = (
            0.40 * bbf_norm[s, :, :, 2]
            + 0.25 * rlt_norm[s, :, :, 2]
            + 0.175 * rlt_norm[s, :, :, 0]
            + 0.175 * rlt_norm[s, :, :, 1]
        )
        fire_l = 0.299 * fire_srgb[s, :, :, 0] + 0.587 * fire_srgb[s, :, :, 1] + 0.114 * fire_srgb[s, :, :, 2]
        lum_seq[s] = np.clip(0.55 * smoke_l + 0.25 * alpha_clean[s] + 0.35 * fire_l, 0.0, 1.0)

    for s in range(num_frames - 1):
        u, v = compute_pyramidal_optical_flow(lum_seq[s], lum_seq[s + 1], levels=4, alpha_reg=0.09)
        active_m = np.maximum(alpha_clean[s], alpha_clean[s + 1])
        mask_soft = np.clip(gaussian_smooth((active_m > 0.015).astype(np.float32), radius=5, passes=2) * 1.4, 0.0, 1.0)
        flow_u[s] = u * mask_soft
        flow_v[s] = v * mask_soft
    flow_u[-1] = flow_u[-2] * 0.7
    flow_v[-1] = flow_v[-2] * 0.7

    mag = np.sqrt(flow_u * flow_u + flow_v * flow_v)
    valid_mag = mag[alpha_clean > 0.05]
    mv_scale_px = float(max(np.percentile(valid_mag, 99.2) if len(valid_mag) > 0 else 4.0, 3.0))
    mv_scale_uv = mv_scale_px / float(ts)
    print(f"Optical flow : computed in {time.time()-t_mv0:.1f}s | mv_scale_px={mv_scale_px:.3f}px ({mv_scale_uv:.5f} tile-UV)")

    # Pack 2048x2048 8x8 row-major atlases
    atlas_rlt = np.zeros((atlas_sz, atlas_sz, 3), dtype=np.float32)
    atlas_bbf = np.zeros((atlas_sz, atlas_sz, 3), dtype=np.float32)
    atlas_fire_alpha = np.zeros((atlas_sz, atlas_sz, 4), dtype=np.float32)
    atlas_temp = np.zeros((atlas_sz, atlas_sz, 3), dtype=np.float32)
    atlas_mv = np.zeros((atlas_sz, atlas_sz, 4), dtype=np.float32)
    atlas_mv[:, :, 0] = 0.5
    atlas_mv[:, :, 1] = 0.5
    atlas_mv[:, :, 2] = 0.0
    atlas_mv[:, :, 3] = 1.0

    for s in range(num_frames):
        row = s // gd
        col = s % gd
        y0, y1 = row * ts, (row + 1) * ts
        x0, x1 = col * ts, (col + 1) * ts

        atlas_rlt[y0:y1, x0:x1] = rlt_norm[s]
        atlas_bbf[y0:y1, x0:x1] = bbf_norm[s]
        atlas_fire_alpha[y0:y1, x0:x1, :3] = fire_srgb[s]
        atlas_fire_alpha[y0:y1, x0:x1, 3] = alpha_clean[s]
        atlas_temp[y0:y1, x0:x1, 0] = temp_norm[s]
        atlas_temp[y0:y1, x0:x1, 1] = temp_norm[s]
        atlas_temp[y0:y1, x0:x1, 2] = temp_norm[s]
        atlas_mv[y0:y1, x0:x1, 0] = np.clip(0.5 + 0.5 * (flow_u[s] / mv_scale_px), 0.0, 1.0)
        atlas_mv[y0:y1, x0:x1, 1] = np.clip(0.5 + 0.5 * (-flow_v[s] / mv_scale_px), 0.0, 1.0)

    prefix = args.pack
    p_rlt = out_dir / f"{prefix}_6way_rlt.png"
    p_bbf = out_dir / f"{prefix}_6way_bbf.png"
    p_fire = out_dir / f"{prefix}_fire_alpha.png"
    p_temp = out_dir / f"{prefix}_temp.png"
    p_mv = out_dir / f"{prefix}_mv.png"

    save_png_from_float(atlas_rlt, p_rlt, is_rgba=False)
    save_png_from_float(atlas_bbf, p_bbf, is_rgba=False)
    save_png_from_float(atlas_fire_alpha, p_fire, is_rgba=True)
    save_png_from_float(atlas_temp, p_temp, is_rgba=False)
    save_png_from_float(atlas_mv, p_mv, is_rgba=True)

    total_elapsed = time.time() - t0
    meta = {
        "pack_name": args.pack,
        "blender_version": bpy.app.version_string,
        "render_device": args.device_type,
        "samples_6way": args.samples,
        "samples_temp": args.temp_samples,
        "atlas_resolution": [atlas_sz, atlas_sz],
        "grid": [gd, gd],
        "frame_count": num_frames,
        "tile_resolution": [ts, ts],
        "layout": "row_major_top_left_to_bottom_right",
        "camera_type": "ORTHO",
        "camera_pitch_deg": preset["pitch_deg"],
        "camera_ortho_scale": round(ortho_scale, 5),
        "raw_vdb_count": len(vdb_files),
        "sample_indices": sample_indices,
        "unique_sampled_frames": len(set(sample_indices)),
        "active_frames": active_frames,
        "active_frame_ratio": round(active_frames / float(num_frames), 4),
        "union_bbox_raw_min": [round(float(x), 3) for x in g_min],
        "union_bbox_raw_max": [round(float(x), 3) for x in g_max],
        "margins_fraction": {
            "left": round(margin_left, 4),
            "right": round(margin_right, 4),
            "top": round(margin_top, 4),
            "bottom": round(margin_bottom, 4),
            "min_margin": round(min_margin, 4),
        },
        "border_clipping_max_alpha": round(border_max_alpha, 6),
        "border_clipping_zero": bool(border_max_alpha <= 0.005),
        "lightmap_normalization_scale": round(lm_scale, 4),
        "fire_aces_exposure": round(fire_exposure, 4),
        "mv_scale_px": round(mv_scale_px, 4),
        "mv_scale_uv": round(mv_scale_uv, 6),
        "mv_encoding": "R=0.5+0.5*(dx/mv_scale_px), G=0.5+0.5*(-dy/mv_scale_px), B=0, A=255 (zero=0.5, +G=Unity +V up)",
        "channel_contract": {
            "6way_rlt": "Linear RGB: R=+X(Right), G=-X(Left), B=+Y(Top)",
            "6way_bbf": "Linear RGB: R=-Y(Bottom), G=+Z_unity(Back), B=-Z_unity(Front)",
            "fire_alpha": "sRGB RGB=ACES-mapped Blackbody Fire Emission (smoke-occluded), Linear A=True Volume Opacity (1-Transmittance)",
            "temp": "Linear Grayscale RGB=Normalized Fire Temperature Core Field",
            "mv": "Linear RG=Optical Flow Motion Vector, B=0, A=255",
        },
        "files": {
            "6way_rlt": p_rlt.name,
            "6way_bbf": p_bbf.name,
            "fire_alpha": p_fire.name,
            "temp": p_temp.name,
            "mv": p_mv.name,
        },
        "bake_duration_sec": round(total_elapsed, 2),
        "render_duration_sec": round(render_elapsed, 2),
    }
    meta_path = out_dir / "metadata.json"
    meta_path.write_text(json.dumps(meta, indent=2, ensure_ascii=False), encoding="utf-8")
    print(f"[DONE] {args.pack} baked completely in {total_elapsed:.1f}s -> {out_dir}")


if __name__ == "__main__":
    main()
