#!/usr/bin/env python3
"""
v5 Blender Headless Environment Probe & Mantaflow 6-Way / Motion-Vector Smoke Test.

Self-contained dual-mode script:
- Run via normal Python (orchestrator mode):
    python tools/vfx_bake/probe_blender.py [--blender <path>] [--out _asset_inbox/v5_blender_probe]
  Spawns Blender in headless mode, runs Mantaflow bake + 6-Way / Emission / Alpha /
  Cycles Vector Pass / VDB Velocity Pass renders, then runs Python dense optical flow
  comparison and stitches annotated verification contact sheets.
- Run directly inside Blender (worker mode):
    blender --background --factory-startup --python tools/vfx_bake/probe_blender.py -- --out <dir>
"""

from __future__ import annotations

import argparse
import json
import math
import os
import shutil
import subprocess
import sys
import tempfile
import time
from pathlib import Path

IN_BLENDER = False
try:
    import bpy  # type: ignore
    import mathutils  # type: ignore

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
# PART 1: BLENDER HEADLESS WORKER
# =============================================================================


def _blender_set_cycles_device(scene, backend: str) -> list[str]:
    """Configure Cycles compute backend ('OPTIX', 'CUDA', 'CPU') and return active device names."""
    scene.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    if backend == "CPU":
        scene.cycles.device = "CPU"
        return ["CPU"]

    prefs.compute_device_type = backend
    prefs.get_devices()
    active = []
    for dev in prefs.devices:
        use = dev.type == backend
        dev.use = use
        if use:
            active.append(f"{dev.name} ({dev.type})")
    if not active:
        scene.cycles.device = "CPU"
        return ["CPU (fallback)"]
    scene.cycles.device = "GPU"
    return active


def _blender_clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def _blender_create_camera(scene, ortho_scale: float = 2.55):
    cam_data = bpy.data.cameras.new("ProbeCam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = ortho_scale
    cam_data.clip_start = 0.1
    cam_data.clip_end = 50.0
    cam_obj = bpy.data.objects.new("ProbeCam", cam_data)
    scene.collection.objects.link(cam_obj)
    # Camera on -Y looking toward +Y, centered on explosive puff (0, 0, -0.15)
    cam_obj.location = (0.0, -6.0, -0.15)
    direction = mathutils.Vector((0.0, 1.0, 0.0))
    cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam_obj
    return cam_obj


def _blender_setup_world_black(scene):
    world = bpy.data.worlds.new("BlackWorld")
    scene.world = world
    if world.node_tree is None:
        world.use_nodes = True
    nt = world.node_tree
    nt.nodes.clear()
    bg = nt.nodes.new("ShaderNodeBackground")
    bg.inputs["Color"].default_value = (0.0, 0.0, 0.0, 1.0)
    bg.inputs["Strength"].default_value = 0.0
    out = nt.nodes.new("ShaderNodeOutputWorld")
    nt.links.new(bg.outputs["Background"], out.inputs["Surface"])
    return world


def _blender_setup_mantaflow(scene, cache_dir: Path, res: int = 48, frame_end: int = 8):
    """Build Mantaflow explosive fire+smoke domain and inflow emitter + turbulence."""
    scene.frame_start = 1
    scene.frame_end = frame_end
    scene.frame_set(1)

    # 1. Domain cube
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.0, 0.0, 0.35))
    domain = bpy.context.active_object
    domain.name = "MantaDomain"
    domain.scale = (2.6, 2.6, 3.0)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)

    dom_mod = domain.modifiers.new(name="Fluid", type="FLUID")
    dom_mod.fluid_type = "DOMAIN"
    ds = dom_mod.domain_settings
    ds.domain_type = "GAS"
    ds.resolution_max = res
    ds.use_adaptive_domain = False
    ds.time_scale = 1.35
    ds.vorticity = 2.6
    ds.alpha = 0.08  # density weight
    ds.beta = 1.6  # heat buoyancy
    ds.flame_smoke = 2.4
    ds.flame_vorticity = 1.5
    ds.burning_rate = 0.65
    ds.flame_max_temp = 3.5
    ds.flame_ignition = 1.2
    ds.use_dissolve_smoke = False
    ds.use_noise = True
    ds.noise_scale = 2
    ds.noise_strength = 1.4
    ds.noise_pos_scale = 2.2
    ds.noise_time_anim = 0.35

    ds.cache_type = "ALL"
    ds.cache_data_format = "OPENVDB"
    ds.cache_directory = str(cache_dir)
    ds.cache_frame_start = 1
    ds.cache_frame_end = frame_end

    # 2. Primary explosive inflow sphere (bottom-center)
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=3, radius=0.42, location=(0.0, 0.0, -0.55))
    emitter = bpy.context.active_object
    emitter.name = "MantaFlowMain"
    emitter.hide_render = True
    em_mod = emitter.modifiers.new(name="Fluid", type="FLUID")
    em_mod.fluid_type = "FLOW"
    fs = em_mod.flow_settings
    fs.flow_type = "BOTH"
    fs.flow_behavior = "INFLOW"
    fs.flow_source = "MESH"
    fs.surface_distance = 1.2
    fs.volume_density = 1.0
    fs.density = 1.5
    fs.fuel_amount = 2.4
    fs.temperature = 2.2
    fs.smoke_color = (1.0, 1.0, 1.0)
    fs.use_initial_velocity = True
    fs.velocity_normal = 2.8
    fs.velocity_coord = (0.25, 0.0, 3.6)

    # Keyframe inflow: burst frames 1..4, cutoff frames 5..8 for billowing mushroom cloud
    fs.use_inflow = True
    fs.keyframe_insert(data_path="use_inflow", frame=1)
    fs.keyframe_insert(data_path="use_inflow", frame=4)
    fs.use_inflow = False
    fs.keyframe_insert(data_path="use_inflow", frame=5)

    # 3. Secondary off-axis puff emitter for richer 3D asymmetry in 6-Way test
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=0.28, location=(-0.38, -0.15, -0.30))
    emitter2 = bpy.context.active_object
    emitter2.name = "MantaFlowSide"
    emitter2.hide_render = True
    em2 = emitter2.modifiers.new(name="Fluid", type="FLUID")
    em2.fluid_type = "FLOW"
    fs2 = em2.flow_settings
    fs2.flow_type = "BOTH"
    fs2.flow_behavior = "INFLOW"
    fs2.density = 1.3
    fs2.fuel_amount = 1.6
    fs2.temperature = 1.8
    fs2.use_initial_velocity = True
    fs2.velocity_normal = 2.0
    fs2.velocity_coord = (-2.2, -0.5, 2.4)
    fs2.use_inflow = True
    fs2.keyframe_insert(data_path="use_inflow", frame=1)
    fs2.keyframe_insert(data_path="use_inflow", frame=3)
    fs2.use_inflow = False
    fs2.keyframe_insert(data_path="use_inflow", frame=4)

    # 4. Turbulence force field for curling billows
    bpy.ops.object.effector_add(type="TURBULENCE", location=(0.0, 0.0, 0.2))
    turb = bpy.context.active_object
    turb.name = "MantaTurbulence"
    turb.field.strength = 6.5
    turb.field.size = 0.65
    turb.field.flow = 0.4

    # Bake Mantaflow
    bpy.context.view_layer.objects.active = domain
    domain.select_set(True)
    t0 = time.perf_counter()
    with bpy.context.temp_override(active_object=domain, object=domain):
        bpy.ops.fluid.bake_all()
    bake_sec = time.perf_counter() - t0
    return domain, bake_sec


def _build_mat_6way_smoke():
    """Pure white diffuse smoke material for 6-Way axial lightmap baking."""
    mat = bpy.data.materials.new("Mat_6Way_Smoke")
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    pv = nt.nodes.new("ShaderNodeVolumePrincipled")
    attr_d = nt.nodes.new("ShaderNodeAttribute")
    attr_d.attribute_name = "density"

    mul_d = nt.nodes.new("ShaderNodeMath")
    mul_d.operation = "MULTIPLY"
    mul_d.inputs[1].default_value = 9.0

    pv.inputs["Color"].default_value = (1.0, 1.0, 1.0, 1.0)
    pv.inputs["Anisotropy"].default_value = 0.2
    pv.inputs["Emission Strength"].default_value = 0.0
    pv.inputs["Blackbody Intensity"].default_value = 0.0

    nt.links.new(attr_d.outputs["Fac"], mul_d.inputs[0])
    nt.links.new(mul_d.outputs["Value"], pv.inputs["Density"])
    nt.links.new(pv.outputs["Volume"], out.inputs["Volume"])
    return mat


def _build_mat_emission_and_alpha():
    """Blackbody + flame emission with realistic smoke self-absorption (no external lights)."""
    mat = bpy.data.materials.new("Mat_Emission_Fire")
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    pv = nt.nodes.new("ShaderNodeVolumePrincipled")

    attr_d = nt.nodes.new("ShaderNodeAttribute")
    attr_d.attribute_name = "density"
    mul_d = nt.nodes.new("ShaderNodeMath")
    mul_d.operation = "MULTIPLY"
    mul_d.inputs[1].default_value = 9.0

    attr_f = nt.nodes.new("ShaderNodeAttribute")
    attr_f.attribute_name = "flame"

    ramp = nt.nodes.new("ShaderNodeValToRGB")
    elts = ramp.color_ramp.elements
    elts[0].position = 0.18
    elts[0].color = (0.0, 0.0, 0.0, 1.0)
    elts[1].position = 0.92
    elts[1].color = (1.0, 0.88, 0.45, 1.0)
    mid1 = ramp.color_ramp.elements.new(0.45)
    mid1.color = (0.85, 0.12, 0.01, 1.0)
    mid2 = ramp.color_ramp.elements.new(0.72)
    mid2.color = (1.0, 0.42, 0.04, 1.0)

    mul_e = nt.nodes.new("ShaderNodeMath")
    mul_e.operation = "MULTIPLY"
    mul_e.inputs[1].default_value = 4.2

    # Zero diffuse color so smoke absorbs & provides alpha without picking up ambient
    pv.inputs["Color"].default_value = (0.0, 0.0, 0.0, 1.0)
    pv.inputs["Blackbody Intensity"].default_value = 0.0

    nt.links.new(attr_d.outputs["Fac"], mul_d.inputs[0])
    nt.links.new(mul_d.outputs["Value"], pv.inputs["Density"])
    nt.links.new(attr_f.outputs["Fac"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], pv.inputs["Emission Color"])
    nt.links.new(attr_f.outputs["Fac"], mul_e.inputs[0])
    nt.links.new(mul_e.outputs["Value"], pv.inputs["Emission Strength"])
    nt.links.new(pv.outputs["Volume"], out.inputs["Volume"])
    return mat


def _build_mat_beauty_fire():
    """Combined smoke + fire beauty preview material."""
    mat = bpy.data.materials.new("Mat_Beauty_Fire")
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    pv = nt.nodes.new("ShaderNodeVolumePrincipled")

    attr_d = nt.nodes.new("ShaderNodeAttribute")
    attr_d.attribute_name = "density"
    mul_d = nt.nodes.new("ShaderNodeMath")
    mul_d.operation = "MULTIPLY"
    mul_d.inputs[1].default_value = 9.0

    attr_f = nt.nodes.new("ShaderNodeAttribute")
    attr_f.attribute_name = "flame"

    ramp = nt.nodes.new("ShaderNodeValToRGB")
    elts = ramp.color_ramp.elements
    elts[0].position = 0.18
    elts[0].color = (0.0, 0.0, 0.0, 1.0)
    elts[1].position = 0.92
    elts[1].color = (1.0, 0.88, 0.48, 1.0)
    mid1 = ramp.color_ramp.elements.new(0.45)
    mid1.color = (0.85, 0.14, 0.01, 1.0)
    mid2 = ramp.color_ramp.elements.new(0.72)
    mid2.color = (1.0, 0.45, 0.05, 1.0)

    mul_e = nt.nodes.new("ShaderNodeMath")
    mul_e.operation = "MULTIPLY"
    mul_e.inputs[1].default_value = 4.2

    pv.inputs["Color"].default_value = (0.38, 0.36, 0.35, 1.0)
    pv.inputs["Anisotropy"].default_value = 0.25
    pv.inputs["Blackbody Intensity"].default_value = 0.0

    nt.links.new(attr_d.outputs["Fac"], mul_d.inputs[0])
    nt.links.new(mul_d.outputs["Value"], pv.inputs["Density"])
    nt.links.new(attr_f.outputs["Fac"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], pv.inputs["Emission Color"])
    nt.links.new(attr_f.outputs["Fac"], mul_e.inputs[0])
    nt.links.new(mul_e.outputs["Value"], pv.inputs["Emission Strength"])
    nt.links.new(pv.outputs["Volume"], out.inputs["Volume"])
    return mat


def _build_mat_vdb_velocity_screen(vel_max: float = 5.0):
    """
    Encode Mantaflow physical 3D 'velocity' grid projected onto camera screen space (+X right, +Z up)
    into RG channels [0..1] (0.5 = zero velocity), weighted by volume density.
    Uses pure absorption + emission so front billows naturally occlude rear billows!
    """
    mat = bpy.data.materials.new("Mat_VDB_Velocity")
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    pv = nt.nodes.new("ShaderNodeVolumePrincipled")

    attr_d = nt.nodes.new("ShaderNodeAttribute")
    attr_d.attribute_name = "density"
    mul_d = nt.nodes.new("ShaderNodeMath")
    mul_d.operation = "MULTIPLY"
    mul_d.inputs[1].default_value = 12.0

    attr_v = nt.nodes.new("ShaderNodeAttribute")
    attr_v.attribute_name = "velocity"
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(attr_v.outputs["Vector"], sep.inputs["Vector"])

    # Camera is on -Y looking toward +Y -> screen U = +X, screen V = +Z
    def _norm_channel(sock):
        mr = nt.nodes.new("ShaderNodeMapRange")
        mr.clamp = True
        mr.inputs["From Min"].default_value = -vel_max
        mr.inputs["From Max"].default_value = vel_max
        mr.inputs["To Min"].default_value = 0.0
        mr.inputs["To Max"].default_value = 1.0
        nt.links.new(sock, mr.inputs["Value"])
        return mr.outputs["Result"]

    u_norm = _norm_channel(sep.outputs["X"])
    v_norm = _norm_channel(sep.outputs["Z"])

    comb = nt.nodes.new("ShaderNodeCombineColor")
    comb.inputs["Blue"].default_value = 0.5
    nt.links.new(u_norm, comb.inputs["Red"])
    nt.links.new(v_norm, comb.inputs["Green"])

    # Emit proportional to density so integrated emission / alpha == density-weighted average velocity!
    pv.inputs["Color"].default_value = (0.0, 0.0, 0.0, 1.0)
    pv.inputs["Absorption Color"].default_value = (0.0, 0.0, 0.0, 1.0)
    pv.inputs["Blackbody Intensity"].default_value = 0.0

    nt.links.new(attr_d.outputs["Fac"], mul_d.inputs[0])
    nt.links.new(mul_d.outputs["Value"], pv.inputs["Density"])
    nt.links.new(comb.outputs["Color"], pv.inputs["Emission Color"])
    nt.links.new(mul_d.outputs["Value"], pv.inputs["Emission Strength"])
    nt.links.new(pv.outputs["Volume"], out.inputs["Volume"])
    return mat


def _clear_lights(scene):
    for obj in list(scene.objects):
        if obj.type == "LIGHT":
            bpy.data.objects.remove(obj, do_unlink=True)


def _add_sun(scene, name: str, light_from_dir: tuple[float, float, float], color: tuple[float, float, float], energy: float):
    """
    Add a directional SUN light shining FROM `light_from_dir` toward the origin.
    E.g., light_from_dir=(+1, 0, 0) illuminates the +X (Right) side of the volume.
    """
    ldata = bpy.data.lights.new(name=name, type="SUN")
    ldata.color = color
    ldata.energy = energy
    ldata.angle = math.radians(4.0)
    lobj = bpy.data.objects.new(name=name, object_data=ldata)
    scene.collection.objects.link(lobj)
    ray_dir = mathutils.Vector((-light_from_dir[0], -light_from_dir[1], -light_from_dir[2])).normalized()
    lobj.rotation_euler = ray_dir.to_track_quat("-Z", "Y").to_euler()
    return lobj


def _assign_material(obj, mat):
    if obj.data.materials:
        obj.data.materials[0] = mat
    else:
        obj.data.materials.append(mat)


def _configure_render_common(scene, res_x: int, res_y: int, samples: int, use_raw: bool = False):
    scene.render.resolution_x = res_x
    scene.render.resolution_y = res_y
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = True
    scene.render.use_motion_blur = False
    scene.render.image_settings.media_type = "IMAGE"
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.image_settings.color_depth = "8"

    scene.cycles.samples = samples
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.adaptive_threshold = 0.02
    scene.cycles.volume_bounces = 2
    scene.cycles.max_bounces = 4
    scene.cycles.volume_step_rate = 0.5
    scene.cycles.volume_max_steps = 256
    scene.cycles.use_denoising = True
    try:
        scene.cycles.denoiser = "OPENIMAGEDENOISE"
        scene.cycles.denoising_use_gpu = True
    except Exception:
        pass

    scene.view_settings.view_transform = "Raw" if use_raw else "Standard"
    scene.view_settings.look = "None"
    scene.view_settings.exposure = 0.0


def _test_cycles_vector_pass(scene, domain, mat_smoke, out_dir: Path, frame: int = 6) -> dict:
    """
    Explicitly verify whether Cycles native ViewLayer `use_pass_vector` outputs
    any non-zero motion vectors on a Mantaflow Volume domain.
    """
    import numpy as np

    scene.frame_set(frame)
    _assign_material(domain, mat_smoke)
    _clear_lights(scene)
    _add_sun(scene, "VecKey", (0.5, -1.0, 0.7), (1.0, 1.0, 1.0), 4.0)

    vl = bpy.context.view_layer
    vl.use_pass_vector = True
    scene.render.use_motion_blur = False  # Required so Blender populates Vector pass

    # Set up Blender 5.3 Compositor node group to save Vector pass directly to an EXR
    ng = bpy.data.node_groups.new("ProbeVecComp", "CompositorNodeTree")
    scene.compositing_node_group = ng
    rl = ng.nodes.new("CompositorNodeRLayers")
    fout = ng.nodes.new("CompositorNodeOutputFile")
    fout.directory = str(out_dir)
    fout.file_name = "cycles_vector_pass_"
    fout.format.media_type = "IMAGE"
    fout.format.file_format = "OPEN_EXR"
    fout.format.color_mode = "RGBA"
    fout.format.color_depth = "32"
    # Blender 5.3 uses file_output_items
    fout.file_output_items.clear()
    fout.file_output_items.new("VECTOR", "vec")
    vec_in = fout.inputs[0]

    # Link Vector output socket from Render Layers
    vec_out = rl.outputs.get("Vector")
    if vec_out is None:
        return {"supported_socket": False, "error": "No Vector socket on CompositorNodeRLayers"}
    ng.links.new(vec_out, vec_in)

    # Also add Group Output so compositor executes cleanly
    gout = ng.nodes.new("NodeGroupOutput")
    try:
        ng.interface.new_socket(name="Image", in_out="OUTPUT", socket_type="NodeSocketColor")
        ng.links.new(rl.outputs["Image"], gout.inputs[0])
    except Exception:
        pass

    _configure_render_common(scene, 256, 256, samples=16, use_raw=False)
    scene.cycles.use_denoising = False
    scene.render.filepath = str(out_dir / "_tmp_vec_combined.png")

    t0 = time.perf_counter()
    bpy.ops.render.render(write_still=True)
    render_ms = (time.perf_counter() - t0) * 1000.0

    # Find saved EXR
    exr_files = sorted(out_dir.glob("cycles_vector_pass_*.exr"))
    result = {
        "supported_socket": True,
        "render_ms": round(render_ms, 1),
        "exr_found": [p.name for p in exr_files],
    }

    if exr_files:
        exr_path = exr_files[-1]
        img = bpy.data.images.load(str(exr_path))
        arr = np.empty(len(img.pixels), dtype=np.float32)
        img.pixels.foreach_get(arr)
        arr = arr.reshape((img.size[1], img.size[0], 4))
        vec_xyz = arr[:, :, :3]
        abs_max_xyz = float(np.max(np.abs(vec_xyz)))
        nonzero_xyz = int(np.count_nonzero(np.abs(vec_xyz) > 1e-6))
        result.update(
            {
                "shape": list(arr.shape),
                "min_rgba": [round(float(x), 6) for x in arr.min(axis=(0, 1))],
                "max_rgba": [round(float(x), 6) for x in arr.max(axis=(0, 1))],
                "abs_max_xyz": round(abs_max_xyz, 6),
                "nonzero_xyz_values": nonzero_xyz,
                "is_empty_for_volume": nonzero_xyz == 0,
            }
        )
        bpy.data.images.remove(img)
        # Clean up temporary combined png & raw exr
        try:
            exr_path.unlink(missing_ok=True)
        except Exception:
            pass
    else:
        result["error"] = "CompositorNodeOutputFile did not write EXR"

    try:
        (out_dir / "_tmp_vec_combined.png").unlink(missing_ok=True)
    except Exception:
        pass

    # Detach compositor so subsequent renders are unaffected
    scene.compositing_node_group = None
    bpy.data.node_groups.remove(ng)
    vl.use_pass_vector = False
    return result


def run_blender_worker(out_dir: Path, res: int = 48, frame_end: int = 8, target_frame: int = 6):
    out_dir.mkdir(parents=True, exist_ok=True)
    cache_dir = Path(tempfile.mkdtemp(prefix="v5_manta_probe_"))

    metrics: dict = {
        "blender_version": bpy.app.version_string,
        "blender_binary": bpy.app.binary_path,
        "domain_resolution": res,
        "frame_range": [1, frame_end],
        "target_frame": target_frame,
    }

    try:
        _blender_clear_scene()
        scene = bpy.context.scene
        _blender_setup_world_black(scene)
        _blender_create_camera(scene, ortho_scale=2.55)

        print(f"[probe] Setting up & baking Mantaflow (res={res}, frames 1..{frame_end})...")
        domain, bake_sec = _blender_setup_mantaflow(scene, cache_dir, res=res, frame_end=frame_end)
        metrics["mantaflow_bake_sec"] = round(bake_sec, 3)
        vdb_files = list(cache_dir.rglob("*.vdb"))
        metrics["vdb_file_count"] = len(vdb_files)
        metrics["vdb_sample_files"] = [p.name for p in sorted(vdb_files)[:6]]
        print(f"[probe] Mantaflow bake done in {bake_sec:.2f}s ({len(vdb_files)} VDB files).")

        # Build materials
        mat_6way = _build_mat_6way_smoke()
        mat_emit = _build_mat_emission_and_alpha()
        mat_beauty = _build_mat_beauty_fire()
        mat_vel = _build_mat_vdb_velocity_screen(vel_max=5.0)

        # ------------------------------------------------------------------
        # 1. Volume Render Backend Benchmark at 256x256 (standard 8x8 2K cell)
        # ------------------------------------------------------------------
        scene.frame_set(target_frame)
        _assign_material(domain, mat_6way)
        _clear_lights(scene)
        _add_sun(scene, "BenchX", (1.0, 0.0, 0.0), (1.0, 0.0, 0.0), 4.5)
        _add_sun(scene, "BenchY", (0.0, 1.0, 0.0), (0.0, 1.0, 0.0), 4.5)
        _add_sun(scene, "BenchZ", (0.0, 0.0, 1.0), (0.0, 0.0, 1.0), 4.5)

        bench_out = str(cache_dir / "bench.png")
        bench_results = {}

        # EEVEE benchmark
        scene.render.engine = "BLENDER_EEVEE"
        scene.render.resolution_x = 256
        scene.render.resolution_y = 256
        scene.render.film_transparent = True
        scene.render.filepath = bench_out
        t0 = time.perf_counter()
        bpy.ops.render.render(write_still=True)
        eevee_cold = (time.perf_counter() - t0) * 1000.0
        t0 = time.perf_counter()
        bpy.ops.render.render(write_still=True)
        eevee_warm = (time.perf_counter() - t0) * 1000.0
        bench_results["BLENDER_EEVEE_256"] = {
            "cold_ms": round(eevee_cold, 1),
            "warm_ms": round(eevee_warm, 1),
        }

        # Cycles OPTIX / CUDA / CPU benchmarks (256x256, 32 spp, vol_bounces=2)
        _configure_render_common(scene, 256, 256, samples=32, use_raw=False)
        scene.render.filepath = bench_out
        for backend in ["OPTIX", "CUDA", "CPU"]:
            devs = _blender_set_cycles_device(scene, backend)
            t0 = time.perf_counter()
            bpy.ops.render.render(write_still=True)
            t_cold = (time.perf_counter() - t0) * 1000.0
            t0 = time.perf_counter()
            bpy.ops.render.render(write_still=True)
            t_warm = (time.perf_counter() - t0) * 1000.0
            bench_results[f"CYCLES_{backend}_256_32spp"] = {
                "devices": devs,
                "cold_ms": round(t_cold, 1),
                "warm_ms": round(t_warm, 1),
            }
            print(f"[bench] CYCLES {backend} (256x256, 32spp, volume): cold={t_cold:.1f}ms, warm={t_warm:.1f}ms")

        metrics["volume_benchmarks"] = bench_results

        # Pick fastest GPU backend (OPTIX preferred on RTX, fallback CUDA)
        optix_ms = bench_results["CYCLES_OPTIX_256_32spp"]["warm_ms"]
        cuda_ms = bench_results["CYCLES_CUDA_256_32spp"]["warm_ms"]
        best_backend = "OPTIX" if optix_ms <= cuda_ms else "CUDA"
        _blender_set_cycles_device(scene, best_backend)
        metrics["selected_gpu_backend"] = best_backend

        # ------------------------------------------------------------------
        # 2. Render 6-Way Lightmap Passes (Frame 6, 512x512 for visual inspection)
        #    Pass A: +X=Red, +Y=Green, +Z=Blue (Right / Back / Top)
        #    Pass B: -X=Red, -Y=Green, -Z=Blue (Left  / Front / Bottom)
        # ------------------------------------------------------------------
        _configure_render_common(scene, 512, 512, samples=48, use_raw=False)
        scene.frame_set(target_frame)
        _assign_material(domain, mat_6way)

        # Pass A (+X, +Y, +Z)
        _clear_lights(scene)
        _add_sun(scene, "Light_PosX_R", (1.0, 0.0, 0.0), (1.0, 0.0, 0.0), 4.8)
        _add_sun(scene, "Light_PosY_G", (0.0, 1.0, 0.0), (0.0, 1.0, 0.0), 4.8)
        _add_sun(scene, "Light_PosZ_B", (0.0, 0.0, 1.0), (0.0, 0.0, 1.0), 4.8)
        scene.render.filepath = str(out_dir / "f06_6way_passA_posXYZ.png")
        t0 = time.perf_counter()
        bpy.ops.render.render(write_still=True)
        pass_a_ms = (time.perf_counter() - t0) * 1000.0

        # Pass B (-X, -Y, -Z)
        _clear_lights(scene)
        _add_sun(scene, "Light_NegX_R", (-1.0, 0.0, 0.0), (1.0, 0.0, 0.0), 4.8)
        _add_sun(scene, "Light_NegY_G", (0.0, -1.0, 0.0), (0.0, 1.0, 0.0), 4.8)
        _add_sun(scene, "Light_NegZ_B", (0.0, 0.0, -1.0), (0.0, 0.0, 1.0), 4.8)
        scene.render.filepath = str(out_dir / "f06_6way_passB_negXYZ.png")
        t0 = time.perf_counter()
        bpy.ops.render.render(write_still=True)
        pass_b_ms = (time.perf_counter() - t0) * 1000.0

        # ------------------------------------------------------------------
        # 3. Render Emission / Blackbody Fire Core + Alpha Pass (Frame 6)
        # ------------------------------------------------------------------
        _clear_lights(scene)
        _assign_material(domain, mat_emit)
        scene.render.filepath = str(out_dir / "f06_emission_fire_rgba.png")
        t0 = time.perf_counter()
        bpy.ops.render.render(write_still=True)
        emit_ms = (time.perf_counter() - t0) * 1000.0

        # ------------------------------------------------------------------
        # 4. Render Beauty Fire + Smoke Preview (Frame 6)
        # ------------------------------------------------------------------
        _assign_material(domain, mat_beauty)
        _clear_lights(scene)
        _add_sun(scene, "KeyLight", (0.7, -0.8, 1.0), (1.0, 0.96, 0.90), 5.0)
        _add_sun(scene, "RimLight", (-0.8, 0.7, 0.4), (0.65, 0.80, 1.0), 2.5)
        try:
            scene.view_settings.view_transform = "AgX"
        except Exception:
            pass
        scene.render.filepath = str(out_dir / "f06_beauty_preview.png")
        t0 = time.perf_counter()
        bpy.ops.render.render(write_still=True)
        beauty_ms = (time.perf_counter() - t0) * 1000.0
        scene.view_settings.view_transform = "Standard"

        metrics["render_512_ms"] = {
            "6way_passA_posXYZ": round(pass_a_ms, 1),
            "6way_passB_negXYZ": round(pass_b_ms, 1),
            "emission_fire_rgba": round(emit_ms, 1),
            "beauty_preview": round(beauty_ms, 1),
        }

        # ------------------------------------------------------------------
        # 5. Motion Vector Tests (Frame 5 -> Frame 6)
        #    A) Cycles native Vector Pass
        #    B) Mantaflow native 3D velocity grid -> camera-space shader pass
        #    C) Adjacent frame smoke renders (f05 & f06) for Python Optical Flow
        # ------------------------------------------------------------------
        print("[probe] Testing Cycles native Vector Pass on Mantaflow Volume...")
        cycles_vec_res = _test_cycles_vector_pass(scene, domain, mat_6way, out_dir, frame=target_frame)
        metrics["motion_vector_cycles_native"] = cycles_vec_res
        print(f"[probe] Cycles Vector Pass result: {cycles_vec_res}")

        # B) Mantaflow VDB Velocity Shader Pass (Frame 5 and Frame 6, 256x256 Raw Linear)
        _configure_render_common(scene, 256, 256, samples=24, use_raw=True)
        scene.cycles.volume_bounces = 0
        scene.cycles.use_denoising = False
        _clear_lights(scene)
        _assign_material(domain, mat_vel)
        scene.frame_set(target_frame)
        scene.render.filepath = str(out_dir / "f06_vdb_velocity_raw.png")
        t0 = time.perf_counter()
        bpy.ops.render.render(write_still=True)
        vdb_vel_ms = (time.perf_counter() - t0) * 1000.0
        metrics["motion_vector_vdb_shader_ms"] = round(vdb_vel_ms, 1)

        # C) Render Frame 5 and Frame 6 clean front-lit smoke density for Optical Flow test (256x256)
        _configure_render_common(scene, 256, 256, samples=32, use_raw=False)
        _assign_material(domain, mat_6way)
        _clear_lights(scene)
        _add_sun(scene, "FlowFront", (0.25, -1.0, 0.55), (1.0, 1.0, 1.0), 4.8)
        _add_sun(scene, "FlowFill", (-0.6, -0.5, -0.3), (0.35, 0.35, 0.35), 2.0)

        for fr in (target_frame - 1, target_frame):
            scene.frame_set(fr)
            scene.render.filepath = str(out_dir / f"f{fr:02d}_smoke_for_optflow.png")
            bpy.ops.render.render(write_still=True)

        # Save metrics
        with open(out_dir / "blender_metrics.json", "w", encoding="utf-8") as f:
            json.dump(metrics, f, indent=2, ensure_ascii=False)
        print("[probe] Blender worker completed successfully.")

    finally:
        shutil.rmtree(cache_dir, ignore_errors=True)


# =============================================================================
# PART 2: PYTHON POST-PROCESS (PURE-NUMPY PYRAMIDAL OPTICAL FLOW + CONTACT SHEETS)
# =============================================================================


def _gaussian_blur_2d(img, sigma: float = 1.2):
    import numpy as np

    radius = max(1, int(math.ceil(3.0 * sigma)))
    x = np.arange(-radius, radius + 1, dtype=np.float32)
    k = np.exp(-0.5 * (x / sigma) ** 2)
    k /= k.sum()
    # Separable convolution
    pad = np.pad(img, ((0, 0), (radius, radius)), mode="edge")
    tmp = np.zeros_like(img, dtype=np.float32)
    for i, w in enumerate(k):
        tmp += w * pad[:, i : i + img.shape[1]]
    pad2 = np.pad(tmp, ((radius, radius), (0, 0)), mode="edge")
    out = np.zeros_like(img, dtype=np.float32)
    for i, w in enumerate(k):
        out += w * pad2[i : i + img.shape[0], :]
    return out


def _bilinear_warp(img, u, v):
    """Warp img by displacement (u, v): out[y, x] = img[y + v, x + u]."""
    import numpy as np

    h, w = img.shape
    yy, xx = np.meshgrid(np.arange(h, dtype=np.float32), np.arange(w, dtype=np.float32), indexing="ij")
    sx = np.clip(xx + u, 0.0, w - 1.001)
    sy = np.clip(yy + v, 0.0, h - 1.001)
    x0 = np.floor(sx).astype(np.int32)
    y0 = np.floor(sy).astype(np.int32)
    x1 = x0 + 1
    y1 = y0 + 1
    fx = sx - x0
    fy = sy - y0
    return (
        (1.0 - fy) * ((1.0 - fx) * img[y0, x0] + fx * img[y0, x1])
        + fy * ((1.0 - fx) * img[y1, x0] + fx * img[y1, x1])
    )


def _compute_pyramidal_horn_schunck(i0, i1, levels: int = 4, iters_per_level: int = 24, alpha_reg: float = 0.08):
    """
    Pure-NumPy coarse-to-fine pyramidal Horn-Schunck dense optical flow.
    Zero OpenCV dependency; returns (u, v) in pixels from i0 -> i1.
    """
    import numpy as np
    from PIL import Image

    def resize_f32(arr, size_wh):
        return np.asarray(Image.fromarray(arr).resize(size_wh, Image.Resampling.BILINEAR), dtype=np.float32)

    h0, w0 = i0.shape
    pyr0 = [i0.astype(np.float32)]
    pyr1 = [i1.astype(np.float32)]
    for _ in range(1, levels):
        nh = max(16, pyr0[-1].shape[0] // 2)
        nw = max(16, pyr0[-1].shape[1] // 2)
        pyr0.append(resize_f32(_gaussian_blur_2d(pyr0[-1], 1.0), (nw, nh)))
        pyr1.append(resize_f32(_gaussian_blur_2d(pyr1[-1], 1.0), (nw, nh)))

    u = np.zeros_like(pyr0[-1], dtype=np.float32)
    v = np.zeros_like(pyr0[-1], dtype=np.float32)

    for lvl in range(levels - 1, -1, -1):
        a = pyr0[lvl]
        b = pyr1[lvl]
        h, w = a.shape
        if lvl < levels - 1:
            u = resize_f32(u, (w, h)) * 2.0
            v = resize_f32(v, (w, h)) * 2.0

        # Smooth slightly to stabilize derivatives
        a_s = _gaussian_blur_2d(a, 0.9)
        b_s = _gaussian_blur_2d(b, 0.9)

        # Warp b toward a using current flow estimate
        for _outer in range(2):
            b_w = _bilinear_warp(b_s, u, v)
            ix = 0.5 * (
                (np.roll(a_s, -1, axis=1) - np.roll(a_s, 1, axis=1)) * 0.5
                + (np.roll(b_w, -1, axis=1) - np.roll(b_w, 1, axis=1)) * 0.5
            )
            iy = 0.5 * (
                (np.roll(a_s, -1, axis=0) - np.roll(a_s, 1, axis=0)) * 0.5
                + (np.roll(b_w, -1, axis=0) - np.roll(b_w, 1, axis=0)) * 0.5
            )
            it = b_w - a_s

            du = np.zeros_like(u)
            dv = np.zeros_like(v)
            denom = alpha_reg * alpha_reg + ix * ix + iy * iy + 1e-6

            for _ in range(iters_per_level):
                du_avg = 0.25 * (
                    np.roll(du, 1, axis=0)
                    + np.roll(du, -1, axis=0)
                    + np.roll(du, 1, axis=1)
                    + np.roll(du, -1, axis=1)
                )
                dv_avg = 0.25 * (
                    np.roll(dv, 1, axis=0)
                    + np.roll(dv, -1, axis=0)
                    + np.roll(dv, 1, axis=1)
                    + np.roll(dv, -1, axis=1)
                )
                factor = (ix * du_avg + iy * dv_avg + it) / denom
                du = du_avg - ix * factor
                dv = dv_avg - iy * factor

            u = np.clip(u + du, -32.0, 32.0)
            v = np.clip(v + dv, -32.0, 32.0)

    return u, v


def _run_python_analysis_and_sheets(out_dir: Path):
    import numpy as np
    from PIL import Image, ImageDraw

    # 1. Load Blender metrics
    metrics_path = out_dir / "blender_metrics.json"
    with open(metrics_path, "r", encoding="utf-8") as f:
        metrics = json.load(f)

    # 2. Extract Alpha from emission_fire_rgba & verify 6-Way stats
    pass_a = np.asarray(Image.open(out_dir / "f06_6way_passA_posXYZ.png").convert("RGBA"), dtype=np.float32) / 255.0
    pass_b = np.asarray(Image.open(out_dir / "f06_6way_passB_negXYZ.png").convert("RGBA"), dtype=np.float32) / 255.0
    emit_rgba = np.asarray(Image.open(out_dir / "f06_emission_fire_rgba.png").convert("RGBA"), dtype=np.float32) / 255.0
    beauty_rgba = np.asarray(Image.open(out_dir / "f06_beauty_preview.png").convert("RGBA"), dtype=np.float32) / 255.0

    alpha_u8 = np.clip(pass_a[:, :, 3] * 255.0, 0, 255).astype(np.uint8)
    Image.fromarray(alpha_u8, mode="L").save(out_dir / "f06_smoke_alpha.png")

    mask = pass_a[:, :, 3] > 0.05
    metrics["image_stats_f06"] = {
        "smoke_coverage_pct": round(float(mask.mean() * 100.0), 2),
        "passA_rgb_max": [round(float(pass_a[:, :, c].max()), 4) for c in range(3)],
        "passB_rgb_max": [round(float(pass_b[:, :, c].max()), 4) for c in range(3)],
        "emission_rgb_max": [round(float(emit_rgba[:, :, c].max()), 4) for c in range(3)],
        "alpha_max": round(float(pass_a[:, :, 3].max()), 4),
    }

    # 3. Inspect VDB velocity shader pass (unpremultiply by alpha!)
    vdb_vel_rgba = np.asarray(Image.open(out_dir / "f06_vdb_velocity_raw.png").convert("RGBA"), dtype=np.float32) / 255.0
    vdb_a = vdb_vel_rgba[:, :, 3:4]
    vdb_unpremul = np.where(vdb_a > 0.03, np.clip(vdb_vel_rgba[:, :, :3] / np.maximum(vdb_a, 1e-4), 0.0, 1.0), 0.5)
    # In Unity/VFX RG motion vector convention, empty background is neutral (0.5, 0.5, 0.5)
    vdb_vis = np.zeros_like(vdb_unpremul)
    vdb_vis[:, :, 0] = vdb_unpremul[:, :, 0]
    vdb_vis[:, :, 1] = vdb_unpremul[:, :, 1]
    vdb_vis[:, :, 2] = 0.5
    Image.fromarray(np.clip(vdb_vis * 255.0, 0, 255).astype(np.uint8)).save(out_dir / "f06_motion_vector_vdb_rg.png")

    vdb_mask = vdb_vel_rgba[:, :, 3] > 0.05
    vdb_u = (vdb_unpremul[:, :, 0] - 0.5) * 2.0  # normalized [-1, 1]
    vdb_v = (vdb_unpremul[:, :, 1] - 0.5) * 2.0
    metrics["motion_vector_vdb_stats"] = {
        "valid_pixel_pct": round(float(vdb_mask.mean() * 100.0), 2),
        "u_min_max": [round(float(vdb_u[vdb_mask].min()), 4), round(float(vdb_u[vdb_mask].max()), 4)] if vdb_mask.any() else [0, 0],
        "v_min_max": [round(float(vdb_v[vdb_mask].min()), 4), round(float(vdb_v[vdb_mask].max()), 4)] if vdb_mask.any() else [0, 0],
        "v_mean_upward": round(float(vdb_v[vdb_mask].mean()), 4) if vdb_mask.any() else 0.0,
    }

    # 4. Compute Pure-NumPy Pyramidal Dense Optical Flow (f05 -> f06)
    f05 = np.asarray(Image.open(out_dir / "f05_smoke_for_optflow.png").convert("RGBA"), dtype=np.float32) / 255.0
    f06 = np.asarray(Image.open(out_dir / "f06_smoke_for_optflow.png").convert("RGBA"), dtype=np.float32) / 255.0
    # Use luminance * alpha + alpha blend for crisp structural features
    g05 = 0.7 * (0.299 * f05[:, :, 0] + 0.587 * f05[:, :, 1] + 0.114 * f05[:, :, 2]) + 0.3 * f05[:, :, 3]
    g06 = 0.7 * (0.299 * f06[:, :, 0] + 0.587 * f06[:, :, 1] + 0.114 * f06[:, :, 2]) + 0.3 * f06[:, :, 3]

    t0 = time.perf_counter()
    of_u, of_v = _compute_pyramidal_horn_schunck(g05, g06, levels=4, iters_per_level=24, alpha_reg=0.06)
    of_ms = (time.perf_counter() - t0) * 1000.0

    # Evaluate warp reconstruction quality (backward warp g06 -> g05)
    g06_warped = _bilinear_warp(g06, of_u, of_v)
    active = (f05[:, :, 3] > 0.05) | (f06[:, :, 3] > 0.05)
    mae_before = float(np.mean(np.abs(g06[active] - g05[active]))) if active.any() else 0.0
    mae_after = float(np.mean(np.abs(g06_warped[active] - g05[active]))) if active.any() else 0.0
    reduction_pct = (1.0 - mae_after / max(mae_before, 1e-6)) * 100.0

    # Encode Optical Flow into RG [0..1] (0.5 neutral; invert image-Y so +G = upward, matching Unity UV)
    max_disp = max(float(np.percentile(np.hypot(of_u[active], of_v[active]), 98)) if active.any() else 1.0, 4.0)
    of_rg = np.full((g05.shape[0], g05.shape[1], 3), 0.5, dtype=np.float32)
    of_mask = active.astype(np.float32)
    of_rg[:, :, 0] = 0.5 + np.clip(of_u / (2.0 * max_disp), -0.5, 0.5) * of_mask
    of_rg[:, :, 1] = 0.5 + np.clip(-of_v / (2.0 * max_disp), -0.5, 0.5) * of_mask
    Image.fromarray(np.clip(of_rg * 255.0, 0, 255).astype(np.uint8)).save(out_dir / "f06_motion_vector_optflow_rg.png")

    # Compare direction cosine similarity between VDB velocity and Optical Flow inside shared smoke mask
    shared = vdb_mask & active
    if shared.any():
        vx1, vy1 = vdb_u[shared], vdb_v[shared]
        vx2, vy2 = of_u[shared], -of_v[shared]  # flip Y to upward
        n1 = np.hypot(vx1, vy1)
        n2 = np.hypot(vx2, vy2)
        strong = (n1 > 0.08) & (n2 > 0.5)
        cos_sim = float(np.mean((vx1[strong] * vx2[strong] + vy1[strong] * vy2[strong]) / (n1[strong] * n2[strong]))) if strong.any() else 0.0
    else:
        cos_sim = 0.0

    metrics["motion_vector_optflow_numpy"] = {
        "resolution": [g05.shape[1], g05.shape[0]],
        "compute_ms": round(of_ms, 1),
        "max_disp_p98_px": round(max_disp, 2),
        "mae_unwarped": round(mae_before, 4),
        "mae_warped": round(mae_after, 4),
        "mae_reduction_pct": round(reduction_pct, 1),
        "mean_upward_px": round(float((-of_v[active]).mean()), 2) if active.any() else 0.0,
        "cosine_sim_with_vdb_velocity": round(cos_sim, 3),
    }

    # 5. Build Contact Sheet 1: 6-Way & Fire Overview (2x4 grid, each tile 256x256)
    def composite_on_dark(rgba_f32):
        bg = np.array([0.07, 0.08, 0.10], dtype=np.float32)
        a = rgba_f32[:, :, 3:4]
        rgb = rgba_f32[:, :, :3] * a + bg * (1.0 - a)
        return Image.fromarray(np.clip(rgb * 255.0, 0, 255).astype(np.uint8))

    def gray_tile(arr_f32):
        u8 = np.clip(arr_f32 * 255.0, 0, 255).astype(np.uint8)
        return Image.fromarray(np.stack([u8, u8, u8], axis=-1))

    tiles_1 = [
        ("Beauty Fire+Smoke (f06)", composite_on_dark(beauty_rgba)),
        ("6-Way Pass A (+X=R,+Y=G,+Z=B)", composite_on_dark(pass_a)),
        ("6-Way Pass B (-X=R,-Y=G,-Z=B)", composite_on_dark(pass_b)),
        ("Emission Fire Core (No Lights)", composite_on_dark(emit_rgba)),
        ("6-Way +X (Right) & -X (Left)", Image.fromarray(np.clip(np.stack([pass_a[:, :, 0], pass_b[:, :, 0], np.zeros_like(pass_a[:, :, 0])], axis=-1) * 255, 0, 255).astype(np.uint8))),
        ("6-Way +Z (Top) Light", gray_tile(pass_a[:, :, 2])),
        ("6-Way -Z (Bottom) Light", gray_tile(pass_b[:, :, 2])),
        ("Smoke Density Alpha", gray_tile(pass_a[:, :, 3])),
    ]

    tile_sz = 256
    hdr = 26
    sheet1 = Image.new("RGB", (tile_sz * 4, (tile_sz + hdr) * 2), (18, 20, 24))
    draw1 = ImageDraw.Draw(sheet1)
    for idx, (label, im) in enumerate(tiles_1):
        r, c = divmod(idx, 4)
        x0, y0 = c * tile_sz, r * (tile_sz + hdr)
        draw1.rectangle([x0, y0, x0 + tile_sz, y0 + hdr], fill=(28, 32, 40))
        draw1.text((x0 + 8, y0 + 6), label, fill=(235, 240, 248))
        sheet1.paste(im.resize((tile_sz, tile_sz), Image.Resampling.LANCZOS), (x0, y0 + hdr))
    sheet1.save(out_dir / "preview_6way_and_fire.png")

    # 6. Build Contact Sheet 2: Motion Vector Comparison (1x4 grid, 256x256)
    diff_before = np.clip(np.abs(g06 - g05) * 3.0, 0.0, 1.0)
    diff_after = np.clip(np.abs(g06_warped - g05) * 3.0, 0.0, 1.0)
    tiles_2 = [
        ("Frame 05 -> Frame 06 Diff (x3)", gray_tile(diff_before)),
        ("VDB Physical Velocity (RG)", Image.fromarray(np.clip(vdb_vis * 255.0, 0, 255).astype(np.uint8))),
        ("NumPy Pyramidal OptFlow (RG)", Image.fromarray(np.clip(of_rg * 255.0, 0, 255).astype(np.uint8))),
        (f"Warped Residual (-{reduction_pct:.0f}% MAE)", gray_tile(diff_after)),
    ]
    sheet2 = Image.new("RGB", (tile_sz * 4, tile_sz + hdr), (18, 20, 24))
    draw2 = ImageDraw.Draw(sheet2)
    for idx, (label, im) in enumerate(tiles_2):
        x0, y0 = idx * tile_sz, 0
        draw2.rectangle([x0, y0, x0 + tile_sz, y0 + hdr], fill=(28, 32, 40))
        draw2.text((x0 + 8, y0 + 6), label, fill=(235, 240, 248))
        sheet2.paste(im.resize((tile_sz, tile_sz), Image.Resampling.LANCZOS), (x0, y0 + hdr))
    sheet2.save(out_dir / "preview_motion_vectors.png")

    # Save enriched metrics
    with open(out_dir / "probe_summary.json", "w", encoding="utf-8") as f:
        json.dump(metrics, f, indent=2, ensure_ascii=False)

    print(json.dumps(metrics, indent=2, ensure_ascii=False))


# =============================================================================
# PART 3: ORCHESTRATOR ENTRYPOINT
# =============================================================================


def _find_blender(explicit: str | None) -> str:
    if explicit and Path(explicit).is_file():
        return explicit
    for cand in DEFAULT_BLENDER_CANDIDATES:
        if Path(cand).is_file():
            return cand
    which = shutil.which("blender")
    if which:
        return which
    raise FileNotFoundError("Could not locate Steam Blender executable. Pass --blender <path>.")


def main():
    # When invoked inside Blender, arguments after '--' belong to this script
    argv = sys.argv
    if IN_BLENDER:
        argv = argv[argv.index("--") + 1 :] if "--" in argv else []
    else:
        argv = argv[1:]

    parser = argparse.ArgumentParser(description="v5 Blender headless Mantaflow 6-Way & Motion-Vector probe")
    parser.add_argument("--blender", default=None, help="Path to blender.exe")
    parser.add_argument("--out", default="_asset_inbox/v5_blender_probe", help="Output directory")
    parser.add_argument("--res", type=int, default=48, help="Mantaflow domain max resolution")
    parser.add_argument("--frames", type=int, default=8, help="Number of frames to bake")
    parser.add_argument("--target-frame", type=int, default=6, help="Frame index to render 6-Way & MV tests")
    args = parser.parse_args(argv)

    out_dir = Path(args.out).resolve()

    if IN_BLENDER:
        run_blender_worker(out_dir, res=args.res, frame_end=args.frames, target_frame=args.target_frame)
        return

    blender_exe = _find_blender(args.blender)
    script_path = Path(__file__).resolve()
    cmd = [
        blender_exe,
        "--background",
        "--factory-startup",
        "--python-exit-code",
        "1",
        "--python",
        str(script_path),
        "--",
        "--out",
        str(out_dir),
        "--res",
        str(args.res),
        "--frames",
        str(args.frames),
        "--target-frame",
        str(args.target_frame),
    ]
    print(f"[orchestrator] Launching Blender headless:\n  {' '.join(cmd)}")
    t0 = time.perf_counter()
    proc = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace")
    elapsed = time.perf_counter() - t0
    print(f"[orchestrator] Blender exited with code {proc.returncode} in {elapsed:.2f}s")
    if proc.returncode != 0:
        print("=== STDOUT ===\n", proc.stdout[-4000:])
        print("=== STDERR ===\n", proc.stderr[-4000:])
        sys.exit(proc.returncode)

    # Print key probe lines
    for line in proc.stdout.splitlines():
        if line.startswith("[probe]") or line.startswith("[bench]"):
            print(line)

    _run_python_analysis_and_sheets(out_dir)


if __name__ == "__main__":
    main()
