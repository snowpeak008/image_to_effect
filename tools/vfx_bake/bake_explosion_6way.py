#!/usr/bin/env python3
"""
v5 Production 64-Frame 8x8 2K Dark-Fantasy Volumetric Explosion Baker (Blender 5.3 Headless).

Bakes a cinematic billowing dark-fantasy explosion (Mantaflow res=96 + Noise Upres scale=2,
64 frames, Cycles CUDA + OIDN GPU denoising) into 4 production 2048x2048 8x8 atlases strictly
aligned with Unity 6 URP `VFX_Production_6WayMotionVector.shader`:

  1. atlas_6way_pos.png    (2048x2048, Linear RGBA PNG)
       R = +X_cam (Right light)
       G = +Y_cam (Top light)
       B = +Z_cam (Front light from camera toward volume)
       A = Exact Smoke Density Alpha (clean zero margins on all 4 cell borders)
  2. atlas_6way_neg.png    (2048x2048, Linear RGBA PNG)
       R = -X_cam (Left light)
       G = -Y_cam (Bottom light - lava/ground bounce)
       B = -Z_cam (Back rim / translucent transmission light)
       A = Normalized Internal Fire Core Temperature / Thickness Mask
  3. atlas_emission.png    (2048x2048, sRGB RGBA PNG)
       RGB = Pure physical blackbody fire core with smoke self-absorption (zero external lights)
       A   = Fire core intensity / opacity
  4. atlas_motion_vec.png  (2048x2048, Linear RGBA PNG)
       4-level coarse-to-fine pyramidal dense optical flow (frame[i] -> frame[i+1]):
       R = dU rightward (+X_cam), encoded 0.5 + dU / (2 * maxDispCellUv)
       G = dV upward   (+Y_cam, matches Unity UV.y up!), encoded 0.5 + dV / (2 * maxDispCellUv)
       B = 0.5, A = 1.0
       Frame 64 smoothly decays frame 63's vector field.

Also writes `bake_manifest.json`, `preview_16f_beauty_grid.png`, and `preview_6way_diagnostic.png`,
and automatically cleans all temporary `.vdb` caches and single-frame renders on exit.

Usage:
  # Fast framing & silhouette test (~45s):
  python tools/vfx_bake/bake_explosion_6way.py --out _asset_inbox/v5_blender_bakes/dark_fantasy_explosion --fast-check

  # Full production 64-frame 8x8 2K bake (res=96, noise_scale=2):
  python tools/vfx_bake/bake_explosion_6way.py --out _asset_inbox/v5_blender_bakes/dark_fantasy_explosion
"""

from __future__ import annotations

import argparse
import json
import math
import random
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

# 16 evenly representative frames from 1..64 for the 4x4 beauty contact sheet
PREVIEW_16_FRAMES = [1, 3, 5, 8, 11, 14, 18, 22, 27, 32, 37, 42, 48, 54, 59, 64]
DIAGNOSTIC_FRAME = 16
VALID_PRESETS = ("hero_fireball", "billow_smoke")
DEFAULT_SEED_BY_PRESET = {
    "hero_fireball": 0,
    "billow_smoke": 202612,
}


# =============================================================================
# PART 1: BLENDER 5.3 HEADLESS WORKER (MANTAFLOW SIM + AUTO-FRAME + 6-WAY RENDER)
# =============================================================================


def _set_cycles_device(scene, preferred: str = "CUDA") -> list[str]:
    scene.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    for backend in (preferred, "OPTIX", "CUDA"):
        try:
            prefs.compute_device_type = backend
            prefs.get_devices()
            active = []
            for dev in prefs.devices:
                use = dev.type == backend
                dev.use = use
                if use:
                    active.append(f"{dev.name} ({dev.type})")
            if active:
                scene.cycles.device = "GPU"
                return active
        except Exception:
            continue
    scene.cycles.device = "CPU"
    return ["CPU (fallback)"]


def _setup_world_black(scene):
    world = bpy.data.worlds.new("BakeBlackWorld")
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


def _create_ortho_camera(scene, center_xz: tuple[float, float], ortho_scale: float):
    cam_data = bpy.data.cameras.new("ExplosionBakeCam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = ortho_scale
    cam_data.clip_start = 0.1
    cam_data.clip_end = 60.0
    cam_obj = bpy.data.objects.new("ExplosionBakeCam", cam_data)
    scene.collection.objects.link(cam_obj)
    # Camera sits on -Y looking toward +Y:
    #   Screen Right (+X_cam) = World +X
    #   Screen Up    (+Y_cam) = World +Z
    #   Camera Front (+Z_cam) = World -Y (direction FROM origin TOWARD camera)
    cam_obj.location = (center_xz[0], -10.0, center_xz[1])
    cam_obj.rotation_euler = mathutils.Vector((0.0, 1.0, 0.0)).to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam_obj
    return cam_obj


def _clear_lights(scene):
    for obj in list(scene.objects):
        if obj.type == "LIGHT":
            bpy.data.objects.remove(obj, do_unlink=True)


def _add_sun(scene, name: str, light_from_dir: tuple[float, float, float], color: tuple[float, float, float], energy: float):
    """Add directional SUN light shining FROM `light_from_dir` toward the origin."""
    ldata = bpy.data.lights.new(name=name, type="SUN")
    ldata.color = color
    ldata.energy = energy
    ldata.angle = math.radians(5.0)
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


def _create_organic_emitter_mesh(
    name: str,
    radius: float,
    location: tuple[float, float, float],
    seed: int,
    scale_xyz: tuple[float, float, float] = (1.0, 1.0, 1.0),
    rot_euler: tuple[float, float, float] = (0.0, 0.0, 0.0),
    noise_amp1: float = 0.32,
    noise_amp2: float = 0.14,
):
    """Create a displaced organic rocky-blob emitter so flow NEVER produces a sterile round sphere."""
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=3, radius=radius, location=location)
    obj = bpy.context.active_object
    obj.name = name
    obj.hide_render = True
    rng = random.Random(seed)
    offset = mathutils.Vector((rng.uniform(-40, 40), rng.uniform(-40, 40), rng.uniform(-40, 40)))
    for v in obj.data.vertices:
        n = mathutils.noise.noise(v.co * 2.4 + offset)
        n2 = mathutils.noise.noise(v.co * 5.2 - offset)
        v.co *= 1.0 + noise_amp1 * n + noise_amp2 * n2
    if scale_xyz != (1.0, 1.0, 1.0) or rot_euler != (0.0, 0.0, 0.0):
        obj.scale = scale_xyz
        obj.rotation_euler = rot_euler
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    obj.data.update()
    return obj


def _setup_and_bake_mantaflow(
    scene,
    cache_dir: Path,
    res: int = 96,
    frame_end: int = 64,
    preset: str = "hero_fireball",
    seed: int = 0,
):
    """
    Build cinematic dark-fantasy volumetric Mantaflow simulation:
      - preset='hero_fireball' (default): multi-lobe asymmetric blast fireball -> rolling mushroom cloud.
      - preset='billow_smoke': wider, strongly asymmetric rolling charcoal smoke + low ground-hugging
        dust wave with stronger vorticity/turbulence, denser soot, and restrained early lower-crack embers.
    """
    scene.frame_start = 1
    scene.frame_end = frame_end
    scene.frame_set(1)

    if preset == "billow_smoke":
        return _setup_and_bake_mantaflow_billow_smoke(scene, cache_dir, res=res, frame_end=frame_end, seed=seed)

    # ------------------------------------------------------------------
    # PRESET: hero_fireball (100% backward-compatible with v5 baseline)
    # ------------------------------------------------------------------
    # Generous fixed domain with wide safety buffer around the entire 64f expansion envelope
    # so smoke NEVER touches or flattens against any of the 6 walls (X,Y in [-3.4,3.4], Z in [-3.0,4.6])
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.0, 0.0, 0.80))
    domain = bpy.context.active_object
    domain.name = "MantaExplosionDomain"
    domain.scale = (6.8, 6.8, 7.6)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)

    dom_mod = domain.modifiers.new(name="Fluid", type="FLUID")
    dom_mod.fluid_type = "DOMAIN"
    ds = dom_mod.domain_settings
    ds.domain_type = "GAS"
    ds.resolution_max = res
    ds.use_adaptive_domain = False

    # Cinematic 64-frame explosion pacing (slow-motion rich billowing without scattering out of frame!)
    ds.time_scale = 0.56
    ds.vorticity = 2.40
    ds.alpha = 0.02
    ds.beta = 1.08
    ds.flame_smoke = 2.85
    ds.flame_vorticity = 1.80
    ds.burning_rate = 0.54
    ds.flame_max_temp = 4.5
    ds.flame_ignition = 0.95

    # Keep smoke crisp & thick (no muddy global dissolve haze; crisp edges handled via density threshold)
    ds.use_dissolve_smoke = False

    # Noise Upres scale=2 => 192 effective fine sculpted cauliflower folds (chunky billows, not fuzzy grit!)
    ds.use_noise = True
    ds.noise_scale = 2
    ds.noise_strength = 1.15
    ds.noise_pos_scale = 1.65
    ds.noise_time_anim = 0.16

    ds.cache_type = "ALL"
    ds.cache_data_format = "OPENVDB"
    ds.cache_directory = str(cache_dir)
    ds.cache_frame_start = 1
    ds.cache_frame_end = frame_end

    # Multi-lobe asymmetric blast emitters centered far above floor (emit_z0=-0.35 vs floor z=-3.0)
    emit_z0 = -0.35
    emitter_configs = [
        # (name, radius, loc, seed, fuel, temp, density, vel_norm, vel_coord, cutoff_frame)
        ("BlastCore",   0.60, ( 0.00,  0.00, emit_z0),        101, 3.60, 3.80, 1.90, 3.0, ( 0.00,  0.00, 2.35), 11),
        ("BlastLobeNE", 0.44, ( 0.46, -0.15, emit_z0 + 0.16), 202, 3.05, 3.20, 1.70, 2.6, ( 1.95, -0.45, 1.85), 9),
        ("BlastLobeNW", 0.46, (-0.48,  0.14, emit_z0 + 0.10), 303, 3.10, 3.25, 1.75, 2.5, (-2.00,  0.40, 1.70), 10),
        ("BlastLobeF",  0.40, ( 0.14, -0.44, emit_z0 + 0.24), 404, 2.85, 3.05, 1.65, 2.3, ( 0.40, -1.55, 1.50), 8),
        ("BlastLobeB",  0.42, (-0.18,  0.40, emit_z0 + 0.20), 505, 2.85, 3.05, 1.65, 2.3, (-0.45,  1.50, 1.75), 9),
        ("BlastCrown",  0.38, ( 0.06, -0.06, emit_z0 + 0.48), 606, 3.20, 3.50, 1.55, 2.2, (-0.12, -0.08, 2.85), 7),
    ]

    for name, rad, loc, em_seed, fuel, temp, dens, vnorm, vcoord, cutoff in emitter_configs:
        eff_seed = em_seed if seed == 0 else (em_seed + seed * 31)
        em = _create_organic_emitter_mesh(name, rad, loc, eff_seed)
        mod = em.modifiers.new(name="Fluid", type="FLUID")
        mod.fluid_type = "FLOW"
        fs = mod.flow_settings
        fs.flow_type = "BOTH"
        fs.flow_behavior = "INFLOW"
        fs.flow_source = "MESH"
        fs.surface_distance = 1.15
        fs.volume_density = 1.0
        fs.density = dens
        fs.fuel_amount = fuel
        fs.temperature = temp
        fs.smoke_color = (1.0, 1.0, 1.0)
        fs.use_initial_velocity = True
        fs.velocity_normal = vnorm
        fs.velocity_coord = vcoord

        # Burst on frames 1..cutoff, hard shutoff on cutoff+1..64
        fs.use_inflow = True
        fs.keyframe_insert(data_path="use_inflow", frame=1)
        fs.keyframe_insert(data_path="use_inflow", frame=cutoff)
        fs.use_inflow = False
        fs.keyframe_insert(data_path="use_inflow", frame=cutoff + 1)

        fs.fuel_amount = fuel
        fs.keyframe_insert(data_path="fuel_amount", frame=1)
        fs.fuel_amount = fuel * 0.42
        fs.keyframe_insert(data_path="fuel_amount", frame=cutoff)

    # 1. Crisp short radial shock impulse (frames 1..7) for explosive punch without blowing smoke into walls
    bpy.ops.object.effector_add(type="FORCE", location=(0.0, 0.0, emit_z0 + 0.05))
    rad_force = bpy.context.active_object
    rad_force.name = "BlastRadialPulse"
    rad_force.field.shape = "POINT"
    rad_force.field.falloff_power = 2.0
    rad_force.field.use_max_distance = True
    rad_force.field.distance_max = 2.2
    rad_force.field.strength = 14.5
    rad_force.field.keyframe_insert(data_path="strength", frame=1)
    rad_force.field.strength = 9.5
    rad_force.field.keyframe_insert(data_path="strength", frame=4)
    rad_force.field.strength = 0.0
    rad_force.field.keyframe_insert(data_path="strength", frame=9)

    # 2. Large-scale smooth curl turbulence for chunky, cinematic cauliflower billows
    bpy.ops.object.effector_add(type="TURBULENCE", location=(0.0, 0.0, 0.45))
    turb = bpy.context.active_object
    turb.name = "BlastTurbulence"
    turb.field.size = 1.35
    turb.field.flow = 0.65
    turb.field.noise = 0.12
    if seed != 0 and hasattr(turb.field, "seed"):
        turb.field.seed = abs(seed) % 10000
    turb.field.strength = 3.8
    turb.field.keyframe_insert(data_path="strength", frame=1)
    turb.field.strength = 2.6
    turb.field.keyframe_insert(data_path="strength", frame=24)
    turb.field.strength = 1.4
    turb.field.keyframe_insert(data_path="strength", frame=64)

    # 3. Progressive aerodynamic drag so shockwave decelerates cleanly into a rich rolling cloud
    bpy.ops.object.effector_add(type="DRAG", location=(0.0, 0.0, 0.55))
    drag = bpy.context.active_object
    drag.name = "BlastAeroDrag"
    drag.field.linear_drag = 0.05
    drag.field.quadratic_drag = 0.08
    drag.field.keyframe_insert(data_path="linear_drag", frame=1)
    drag.field.linear_drag = 0.35
    drag.field.keyframe_insert(data_path="linear_drag", frame=18)
    drag.field.linear_drag = 0.68
    drag.field.keyframe_insert(data_path="linear_drag", frame=64)

    # Bake Mantaflow OpenVDB
    bpy.context.view_layer.objects.active = domain
    domain.select_set(True)
    print(f"[bake] Baking Mantaflow preset={preset} seed={seed} res={res} (noise_scale=2 -> {res * 2} eff), frames 1..{frame_end}...")
    t0 = time.perf_counter()
    with bpy.context.temp_override(active_object=domain, object=domain):
        bpy.ops.fluid.bake_all()
    bake_sec = time.perf_counter() - t0
    vdb_count = len(list(cache_dir.rglob("*.vdb")))
    print(f"[bake] Mantaflow bake finished in {bake_sec:.2f}s ({vdb_count} OpenVDB files).")
    return domain, bake_sec, vdb_count


def _setup_and_bake_mantaflow_billow_smoke(
    scene,
    cache_dir: Path,
    res: int = 96,
    frame_end: int = 64,
    seed: int = 202612,
):
    """
    Preset `billow_smoke`:
      - Wide, strongly asymmetric billowing dark-charcoal smoke cloud + rolling lateral dust wave
      - Higher vorticity, curl turbulence, and tilted vortex roll for tearing non-spherical cauliflower silhouettes
      - Thick soot density with restrained early lower-crack embers that cool rapidly into pure heavy charcoal smoke
      - Driven deterministically by `seed` so geometry, emitters, turbulence, and vortex roll differ completely from hero_fireball.
    """
    rng = random.Random(seed)

    # Generous fixed domain for wide lateral billowing surge without ever touching any wall:
    # X in [-4.4, 4.4], Y in [-4.0, 4.0], Z in [-3.45, 4.55]
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.0, 0.0, 0.55))
    domain = bpy.context.active_object
    domain.name = "MantaBillowSmokeDomain"
    domain.scale = (8.8, 8.0, 8.0)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)

    dom_mod = domain.modifiers.new(name="Fluid", type="FLUID")
    dom_mod.fluid_type = "DOMAIN"
    ds = dom_mod.domain_settings
    ds.domain_type = "GAS"
    ds.resolution_max = res
    ds.use_adaptive_domain = False

    # Sculptural dark-charcoal billowing smoke physics: chunky rolling vorticity + buoyant lateral billow
    ds.time_scale = 0.60
    ds.vorticity = 2.65
    ds.alpha = 0.015
    ds.beta = 0.92
    ds.flame_smoke = 3.65
    ds.flame_vorticity = 1.90
    ds.burning_rate = 0.56
    ds.flame_max_temp = 3.40
    ds.flame_ignition = 0.98
    ds.use_dissolve_smoke = False

    # Plump, velvety sculptural cauliflower upres folds (avoid porous sponge carving!)
    ds.use_noise = True
    ds.noise_scale = 2
    ds.noise_strength = 0.92
    ds.noise_pos_scale = round(1.55 + rng.uniform(-0.06, 0.06), 3)
    ds.noise_time_anim = 0.16

    ds.cache_type = "ALL"
    ds.cache_data_format = "OPENVDB"
    ds.cache_directory = str(cache_dir)
    ds.cache_frame_start = 1
    ds.cache_frame_end = frame_end

    # Wide asymmetric multi-lobe billowing emitters (elongated rocky blobs, staggered heights & speeds)
    # Skewed diagonal-wide (low sweeping dust skirt on Left-Lower -> heavy billowing crest on Right-Upper)
    # to strongly contrast against hero_fireball's compact upper-left silhouette!
    emit_z0 = -0.35
    # (name, radius, base_loc, scale_xyz, fuel, temp, density, vel_norm, vel_coord, cutoff, fuel_cutoff)
    base_emitters = [
        ("SmokeCoreEmber",   0.52, ( 0.06,  0.04, emit_z0 + 0.00), (1.30, 1.04, 0.82), 2.35, 2.95, 3.05, 2.4, ( 0.15, -0.18, 1.25), 10, 9),
        ("SmokeDustWaveL",   0.54, (-1.02, -0.14, emit_z0 - 0.18), (1.48, 1.05, 0.72), 1.35, 2.10, 3.20, 2.5, (-2.65, -0.35, 0.78), 10, 8),
        ("SmokeSurgeR",      0.56, ( 0.94,  0.12, emit_z0 + 0.20), (1.38, 1.06, 0.88), 1.45, 2.25, 3.20, 2.5, ( 2.45,  0.30, 1.62), 11, 9),
        ("SmokeTornCrestUR", 0.44, ( 0.62,  0.22, emit_z0 + 0.70), (1.22, 0.96, 0.94), 0.00, 1.20, 2.85, 2.2, ( 1.45,  0.38, 2.05),  8, 1),
        ("SmokeCurlUL",      0.40, (-0.56, -0.30, emit_z0 + 0.40), (1.26, 1.02, 0.80), 0.65, 1.60, 2.80, 2.2, (-1.65, -0.60, 1.55),  9, 7),
        ("SmokeFrontShelf",  0.48, (-0.22, -0.54, emit_z0 - 0.08), (1.40, 0.94, 0.76), 1.00, 1.85, 3.10, 2.1, (-0.85, -1.38, 0.92),  8, 7),
        ("SmokeRearPlume",   0.44, ( 0.34,  0.52, emit_z0 + 0.24), (1.28, 1.00, 0.84), 0.00, 1.15, 2.95, 2.1, ( 1.05,  1.28, 1.48),  8, 1),
    ]

    for idx, (name, rad, loc, sc, fuel, temp, dens, vnorm, vcoord, cutoff, fuel_cutoff) in enumerate(base_emitters):
        jloc = (
            loc[0] + rng.uniform(-0.12, 0.12),
            loc[1] + rng.uniform(-0.10, 0.10),
            loc[2] + rng.uniform(-0.08, 0.08),
        )
        jrad = rad * rng.uniform(0.93, 1.07)
        jrot = (
            rng.uniform(-0.30, 0.30),
            rng.uniform(-0.40, 0.40),
            rng.uniform(-0.60, 0.60),
        )
        jvcoord = (
            vcoord[0] + rng.uniform(-0.22, 0.22),
            vcoord[1] + rng.uniform(-0.18, 0.18),
            vcoord[2] + rng.uniform(-0.15, 0.15),
        )
        em_seed = seed + (idx + 1) * 1009
        em = _create_organic_emitter_mesh(
            name,
            jrad,
            jloc,
            em_seed,
            scale_xyz=sc,
            rot_euler=jrot,
            noise_amp1=0.38,
            noise_amp2=0.16,
        )
        mod = em.modifiers.new(name="Fluid", type="FLUID")
        mod.fluid_type = "FLOW"
        fs = mod.flow_settings
        fs.flow_type = "BOTH" if fuel > 0.0 else "SMOKE"
        fs.flow_behavior = "INFLOW"
        fs.flow_source = "MESH"
        fs.surface_distance = 1.20
        fs.volume_density = 1.0
        fs.density = dens
        fs.fuel_amount = fuel
        fs.temperature = temp
        fs.smoke_color = (1.0, 1.0, 1.0)
        fs.use_initial_velocity = True
        fs.velocity_normal = vnorm
        fs.velocity_coord = jvcoord

        fs.use_inflow = True
        fs.keyframe_insert(data_path="use_inflow", frame=1)
        fs.keyframe_insert(data_path="use_inflow", frame=cutoff)
        fs.use_inflow = False
        fs.keyframe_insert(data_path="use_inflow", frame=cutoff + 1)

        if fuel > 0.0:
            fs.fuel_amount = fuel
            fs.keyframe_insert(data_path="fuel_amount", frame=1)
            fs.fuel_amount = fuel * 0.32
            fs.keyframe_insert(data_path="fuel_amount", frame=max(2, fuel_cutoff - 1))
            fs.fuel_amount = 0.0
            fs.keyframe_insert(data_path="fuel_amount", frame=fuel_cutoff + 1)

    # 1. Short asymmetric lateral shock push (frames 1..8) for crisp billowing punch without wall hit
    bpy.ops.object.effector_add(
        type="FORCE",
        location=(rng.uniform(-0.18, 0.18), rng.uniform(-0.12, 0.12), emit_z0 - 0.05),
    )
    rad_force = bpy.context.active_object
    rad_force.name = "SmokeLateralPulse"
    rad_force.field.shape = "POINT"
    rad_force.field.falloff_power = 2.0
    rad_force.field.use_max_distance = True
    rad_force.field.distance_max = 2.2
    rad_force.field.strength = 10.5
    rad_force.field.keyframe_insert(data_path="strength", frame=1)
    rad_force.field.strength = 5.5
    rad_force.field.keyframe_insert(data_path="strength", frame=4)
    rad_force.field.strength = 0.0
    rad_force.field.keyframe_insert(data_path="strength", frame=8)

    # 2. Gentle cohesive tilted vortex roll (positive inflow keeps billows cohesive & rolling, never flinging speckles!)
    bpy.ops.object.effector_add(
        type="VORTEX",
        location=(rng.uniform(-0.20, 0.20), rng.uniform(-0.12, 0.12), emit_z0 + 0.30),
    )
    vortex = bpy.context.active_object
    vortex.name = "SmokeVortexRoll"
    vortex.rotation_euler = (
        math.radians(58.0 + rng.uniform(-10.0, 10.0)),
        math.radians(-22.0 + rng.uniform(-10.0, 10.0)),
        math.radians(rng.uniform(-25.0, 25.0)),
    )
    vortex.field.inflow = 0.04
    vortex.field.use_max_distance = True
    vortex.field.distance_max = 2.6
    if hasattr(vortex.field, "seed"):
        vortex.field.seed = abs(seed * 7 + 13) % 10000
    vortex.field.strength = 1.25
    vortex.field.keyframe_insert(data_path="strength", frame=1)
    vortex.field.strength = 0.75
    vortex.field.keyframe_insert(data_path="strength", frame=24)
    vortex.field.strength = 0.20
    vortex.field.keyframe_insert(data_path="strength", frame=64)

    # 3. Large-scale smooth curl turbulence (seed-driven) for bold sculptural cauliflower billows
    bpy.ops.object.effector_add(
        type="TURBULENCE",
        location=(rng.uniform(-0.30, 0.30), rng.uniform(-0.30, 0.30), 0.35 + rng.uniform(-0.18, 0.18)),
    )
    turb = bpy.context.active_object
    turb.name = "SmokeCurlTurbulence"
    turb.field.size = 1.55
    turb.field.flow = 0.72
    turb.field.noise = 0.08
    if hasattr(turb.field, "seed"):
        turb.field.seed = abs(seed) % 10000
    turb.field.strength = 3.5
    turb.field.keyframe_insert(data_path="strength", frame=1)
    turb.field.strength = 2.3
    turb.field.keyframe_insert(data_path="strength", frame=24)
    turb.field.strength = 1.1
    turb.field.keyframe_insert(data_path="strength", frame=64)

    # 4. Progressive aerodynamic drag to keep rolling billows dynamic & safely bounded well inside domain walls
    bpy.ops.object.effector_add(type="DRAG", location=(0.0, 0.0, 0.30))
    drag = bpy.context.active_object
    drag.name = "SmokeAeroDrag"
    drag.field.linear_drag = 0.04
    drag.field.quadratic_drag = 0.07
    drag.field.keyframe_insert(data_path="linear_drag", frame=1)
    drag.field.linear_drag = 0.24
    drag.field.keyframe_insert(data_path="linear_drag", frame=18)
    drag.field.linear_drag = 0.48
    drag.field.keyframe_insert(data_path="linear_drag", frame=64)

    bpy.context.view_layer.objects.active = domain
    domain.select_set(True)
    print(f"[bake] Baking Mantaflow preset=billow_smoke seed={seed} res={res} (noise_scale=2 -> {res * 2} eff), frames 1..{frame_end}...")
    t0 = time.perf_counter()
    with bpy.context.temp_override(active_object=domain, object=domain):
        bpy.ops.fluid.bake_all()
    bake_sec = time.perf_counter() - t0
    vdb_count = len(list(cache_dir.rglob("*.vdb")))
    print(f"[bake] Mantaflow bake finished in {bake_sec:.2f}s ({vdb_count} OpenVDB files).")
    return domain, bake_sec, vdb_count


def _add_crisp_density_chain(nt, density_mul: float, cutoff_min: float = 0.075, cutoff_max: float = 0.72):
    """
    Trim low-density numerical diffusion haze (`< cutoff_min`) with a smooth step so every smoke
    billow retains crisp, sculpted cauliflower ridges from frame 1 through frame 64!
    """
    attr_d = nt.nodes.new("ShaderNodeAttribute")
    attr_d.attribute_name = "density"

    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.interpolation_type = "SMOOTHSTEP"
    mr.clamp = True
    mr.inputs["From Min"].default_value = cutoff_min
    mr.inputs["From Max"].default_value = cutoff_max
    mr.inputs["To Min"].default_value = 0.0
    mr.inputs["To Max"].default_value = 1.0

    mul_d = nt.nodes.new("ShaderNodeMath")
    mul_d.operation = "MULTIPLY"
    mul_d.inputs[1].default_value = density_mul

    nt.links.new(attr_d.outputs["Fac"], mr.inputs["Value"])
    nt.links.new(mr.outputs["Result"], mul_d.inputs[0])
    return mul_d.outputs["Value"]


def _build_mat_6way_smoke(
    density_mul: float = 12.0,
    anisotropy: float = 0.24,
    cutoff_min: float = 0.075,
    cutoff_max: float = 0.68,
):
    """Pure white diffuse smoke for exact 6-Way directional lightmap baking (Linear)."""
    mat = bpy.data.materials.new("Mat_V5_6Way_Smoke")
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    pv = nt.nodes.new("ShaderNodeVolumePrincipled")
    dens_sock = _add_crisp_density_chain(nt, density_mul=density_mul, cutoff_min=cutoff_min, cutoff_max=cutoff_max)

    pv.inputs["Color"].default_value = (1.0, 1.0, 1.0, 1.0)
    pv.inputs["Anisotropy"].default_value = anisotropy
    pv.inputs["Emission Strength"].default_value = 0.0
    pv.inputs["Blackbody Intensity"].default_value = 0.0

    nt.links.new(dens_sock, pv.inputs["Density"])
    nt.links.new(pv.outputs["Volume"], out.inputs["Volume"])
    return mat


def _build_mat_emission_blackbody(density_mul: float = 7.5, preset: str = "hero_fireball"):
    """
    Zero-external-light physical blackbody fire core with realistic smoke self-absorption.
    - hero_fireball: Rich incandescent white-gold -> fiery orange -> deep volcanic blood-red.
    - billow_smoke:  Heavier charcoal smoke absorption + restrained dark ember cracks (early smolder, fades out).
    """
    mat = bpy.data.materials.new("Mat_V5_Emission_Fire")
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    pv = nt.nodes.new("ShaderNodeVolumePrincipled")
    is_billow = preset == "billow_smoke"
    dens_sock = _add_crisp_density_chain(
        nt,
        density_mul=density_mul,
        cutoff_min=0.055 if is_billow else 0.075,
        cutoff_max=0.62 if is_billow else 0.68,
    )

    attr_f = nt.nodes.new("ShaderNodeAttribute")
    attr_f.attribute_name = "flame"

    mr_f = nt.nodes.new("ShaderNodeMapRange")
    mr_f.interpolation_type = "LINEAR"
    mr_f.clamp = True
    mr_f.inputs["From Min"].default_value = 0.05 if is_billow else 0.06
    mr_f.inputs["From Max"].default_value = 0.92
    mr_f.inputs["To Min"].default_value = 0.0
    mr_f.inputs["To Max"].default_value = 1.0

    ramp = nt.nodes.new("ShaderNodeValToRGB")
    elts = ramp.color_ramp.elements
    if is_billow:
        elts[0].position = 0.06
        elts[0].color = (0.0, 0.0, 0.0, 1.0)
        elts[1].position = 0.96
        elts[1].color = (1.0, 0.42, 0.03, 1.0)     # restrained warm ember core (no blinding white-gold)
        e1 = ramp.color_ramp.elements.new(0.28)
        e1.color = (0.45, 0.014, 0.001, 1.0)       # deep smoldering charcoal crimson
        e2 = ramp.color_ramp.elements.new(0.58)
        e2.color = (0.88, 0.12, 0.004, 1.0)        # dark volcanic orange fissure
    else:
        elts[0].position = 0.04
        elts[0].color = (0.0, 0.0, 0.0, 1.0)
        elts[1].position = 0.96
        elts[1].color = (1.0, 0.95, 0.72, 1.0)     # incandescent white-gold core
        e1 = ramp.color_ramp.elements.new(0.22)
        e1.color = (0.62, 0.025, 0.002, 1.0)       # deep blood crimson ember
        e2 = ramp.color_ramp.elements.new(0.46)
        e2.color = (0.98, 0.18, 0.006, 1.0)        # intense volcanic orange-red
        e3 = ramp.color_ramp.elements.new(0.74)
        e3.color = (1.0, 0.58, 0.06, 1.0)          # blazing golden orange

    mul_e = nt.nodes.new("ShaderNodeMath")
    mul_e.operation = "MULTIPLY"
    mul_e.inputs[1].default_value = 2.6 if is_billow else 4.6

    # Pure dark absorbing smoke so billowing folds carve glowing volcanic fissures
    pv.inputs["Color"].default_value = (0.0, 0.0, 0.0, 1.0)
    pv.inputs["Absorption Color"].default_value = (0.0, 0.0, 0.0, 1.0)
    pv.inputs["Blackbody Intensity"].default_value = 0.0

    nt.links.new(dens_sock, pv.inputs["Density"])
    nt.links.new(attr_f.outputs["Fac"], mr_f.inputs["Value"])
    nt.links.new(mr_f.outputs["Result"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], pv.inputs["Emission Color"])
    nt.links.new(mr_f.outputs["Result"], mul_e.inputs[0])
    nt.links.new(mul_e.outputs["Value"], pv.inputs["Emission Strength"])
    nt.links.new(pv.outputs["Volume"], out.inputs["Volume"])
    return mat


def _build_mat_beauty_dark_fantasy(density_mul: float = 12.0, preset: str = "hero_fireball"):
    """Dark-fantasy soot smoke + blackbody fire preview material (Diablo 4 / Black Myth feel)."""
    mat = bpy.data.materials.new("Mat_V5_Beauty_Explosion")
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    pv = nt.nodes.new("ShaderNodeVolumePrincipled")
    is_billow = preset == "billow_smoke"
    dens_sock = _add_crisp_density_chain(
        nt,
        density_mul=density_mul,
        cutoff_min=0.055 if is_billow else 0.075,
        cutoff_max=0.62 if is_billow else 0.68,
    )

    attr_f = nt.nodes.new("ShaderNodeAttribute")
    attr_f.attribute_name = "flame"

    mr_f = nt.nodes.new("ShaderNodeMapRange")
    mr_f.interpolation_type = "LINEAR"
    mr_f.clamp = True
    mr_f.inputs["From Min"].default_value = 0.05 if is_billow else 0.06
    mr_f.inputs["From Max"].default_value = 0.92
    mr_f.inputs["To Min"].default_value = 0.0
    mr_f.inputs["To Max"].default_value = 1.0

    ramp = nt.nodes.new("ShaderNodeValToRGB")
    elts = ramp.color_ramp.elements
    if is_billow:
        elts[0].position = 0.06
        elts[0].color = (0.0, 0.0, 0.0, 1.0)
        elts[1].position = 0.96
        elts[1].color = (1.0, 0.45, 0.04, 1.0)
        e1 = ramp.color_ramp.elements.new(0.28)
        e1.color = (0.48, 0.015, 0.001, 1.0)
        e2 = ramp.color_ramp.elements.new(0.58)
        e2.color = (0.90, 0.14, 0.005, 1.0)
    else:
        elts[0].position = 0.04
        elts[0].color = (0.0, 0.0, 0.0, 1.0)
        elts[1].position = 0.96
        elts[1].color = (1.0, 0.96, 0.76, 1.0)
        e1 = ramp.color_ramp.elements.new(0.22)
        e1.color = (0.64, 0.028, 0.002, 1.0)
        e2 = ramp.color_ramp.elements.new(0.46)
        e2.color = (0.98, 0.20, 0.008, 1.0)
        e3 = ramp.color_ramp.elements.new(0.74)
        e3.color = (1.0, 0.60, 0.07, 1.0)

    mul_e = nt.nodes.new("ShaderNodeMath")
    mul_e.operation = "MULTIPLY"
    mul_e.inputs[1].default_value = 6.2 if is_billow else 11.5

    pv.inputs["Color"].default_value = (0.20, 0.19, 0.19, 1.0) if is_billow else (0.26, 0.24, 0.23, 1.0)
    pv.inputs["Anisotropy"].default_value = 0.22 if is_billow else 0.28
    pv.inputs["Blackbody Intensity"].default_value = 0.0

    nt.links.new(dens_sock, pv.inputs["Density"])
    nt.links.new(attr_f.outputs["Fac"], mr_f.inputs["Value"])
    nt.links.new(mr_f.outputs["Result"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], pv.inputs["Emission Color"])
    nt.links.new(mr_f.outputs["Result"], mul_e.inputs[0])
    nt.links.new(mul_e.outputs["Value"], pv.inputs["Emission Strength"])
    nt.links.new(pv.outputs["Volume"], out.inputs["Volume"])
    return mat


def _configure_render(scene, size: int, samples: int, view_transform: str, volume_bounces: int = 2, denoise: bool = True):
    scene.render.resolution_x = size
    scene.render.resolution_y = size
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = True
    scene.render.use_motion_blur = False
    scene.render.image_settings.media_type = "IMAGE"
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.image_settings.color_depth = "8"

    scene.cycles.samples = samples
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.adaptive_threshold = 0.025
    scene.cycles.volume_bounces = volume_bounces
    scene.cycles.max_bounces = 4
    scene.cycles.volume_step_rate = 0.65
    scene.cycles.volume_max_steps = 256
    scene.cycles.use_denoising = denoise
    if denoise:
        try:
            scene.cycles.denoiser = "OPENIMAGEDENOISE"
            scene.cycles.denoising_use_gpu = True
        except Exception:
            pass

    scene.view_settings.view_transform = view_transform
    scene.view_settings.look = "None"
    scene.view_settings.exposure = 0.0


def _auto_frame_camera_for_safety_margin(
    scene,
    domain,
    mat_6way,
    cam_obj,
    tmp_dir: Path,
    frame_end: int,
    target_margin_frac: float = 0.085,
) -> dict:
    """
    Fast Cycles CUDA 128x128 @ 8spp silhouette probe across representative frames
    to measure exact Cycles-matched world XZ union bounding box of the smoke and lock
    ortho camera center + scale so ALL 64 frames sit cleanly inside with >= 8% transparent margin.
    """
    import numpy as np

    probe_center = (float(domain.location.x), float(domain.location.z))
    probe_scale = max(8.2, float(max(domain.dimensions.x, domain.dimensions.z)) * 1.15)
    cam_obj.location = (probe_center[0], -10.0, probe_center[1])
    cam_obj.data.ortho_scale = probe_scale

    _set_cycles_device(scene, preferred="CUDA")
    _configure_render(scene, 128, samples=8, view_transform="Raw", volume_bounces=0, denoise=False)
    _assign_material(domain, mat_6way)
    _clear_lights(scene)
    _add_sun(scene, "ProbeFront", (0.0, -1.0, 0.3), (1.0, 1.0, 1.0), 4.0)

    probe_frames = sorted(set(list(range(1, frame_end + 1, 4)) + [frame_end]))
    probe_frames = [f for f in probe_frames if 1 <= f <= frame_end]

    min_x_w, max_x_w = 1e9, -1e9
    min_z_w, max_z_w = 1e9, -1e9
    probe_png = tmp_dir / "_autoframe_probe.png"

    for fr in probe_frames:
        scene.frame_set(fr)
        scene.render.filepath = str(probe_png)
        bpy.ops.render.render(write_still=True)

        img = bpy.data.images.load(str(probe_png))
        arr = np.empty(len(img.pixels), dtype=np.float32)
        img.pixels.foreach_get(arr)
        arr = arr.reshape((img.size[1], img.size[0], 4))  # bottom-to-top in Blender
        bpy.data.images.remove(img)

        alpha = arr[:, :, 3]
        ys, xs = np.where(alpha > 0.015)
        if len(xs) == 0:
            continue
        # Convert pixel coords to world X (left->right) and Z (bottom->top in Blender image!)
        h, w = alpha.shape
        x_lo = probe_center[0] + ((xs.min() / float(w)) - 0.5) * probe_scale
        x_hi = probe_center[0] + ((xs.max() / float(w)) - 0.5) * probe_scale
        z_lo = probe_center[1] + ((ys.min() / float(h)) - 0.5) * probe_scale
        z_hi = probe_center[1] + ((ys.max() / float(h)) - 0.5) * probe_scale
        min_x_w = min(min_x_w, x_lo)
        max_x_w = max(max_x_w, x_hi)
        min_z_w = min(min_z_w, z_lo)
        max_z_w = max(max_z_w, z_hi)

    probe_png.unlink(missing_ok=True)

    if min_x_w > max_x_w:
        # Fallback if empty
        final_cx, final_cz, final_scale = 0.0, 0.5, 5.2
    else:
        final_cx = 0.5 * (min_x_w + max_x_w)
        final_cz = 0.5 * (min_z_w + max_z_w)
        span_x = max_x_w - min_x_w
        span_z = max_z_w - min_z_w
        max_span = max(span_x, span_z, 1.5)
        # Ensure at least target_margin_frac transparent safety margin on EACH side
        usable = max(0.5, 1.0 - 2.0 * target_margin_frac)
        final_scale = max_span / usable

    cam_obj.location = (final_cx, -10.0, final_cz)
    cam_obj.data.ortho_scale = final_scale
    info = {
        "world_x_bounds": [round(float(min_x_w), 3), round(float(max_x_w), 3)],
        "world_z_bounds": [round(float(min_z_w), 3), round(float(max_z_w), 3)],
        "camera_center_xz": [round(float(final_cx), 3), round(float(final_cz), 3)],
        "camera_ortho_scale": round(float(final_scale), 3),
        "target_margin_pct": round(target_margin_frac * 100.0, 1),
    }
    print(f"[bake] Auto-framed ortho camera: {info}")
    return info


def run_blender_worker(
    out_dir: Path,
    work_dir: Path,
    res: int,
    frame_end: int,
    cell_size: int,
    samples_6way: int,
    samples_emit: int,
    fast_check: bool,
    preset: str = "hero_fireball",
    seed: int = 0,
):
    cache_dir = Path(tempfile.mkdtemp(prefix=f"v5_manta_{preset}_"))
    t_total = time.perf_counter()

    try:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        scene = bpy.context.scene
        _setup_world_black(scene)
        cam_obj = _create_ortho_camera(scene, (0.0, 0.6), 5.6)

        # 1. Mantaflow Simulation Bake
        domain, manta_sec, vdb_count = _setup_and_bake_mantaflow(
            scene, cache_dir, res=res, frame_end=frame_end, preset=preset, seed=seed
        )

        # 2. Build Materials (preset-tuned density & emission restraint)
        if preset == "billow_smoke":
            mat_6way = _build_mat_6way_smoke(density_mul=16.0, anisotropy=0.18, cutoff_min=0.055, cutoff_max=0.62)
            mat_emit = _build_mat_emission_blackbody(density_mul=8.5, preset=preset)
            mat_beauty = _build_mat_beauty_dark_fantasy(density_mul=16.0, preset=preset)
            target_margin = 0.125
        else:
            mat_6way = _build_mat_6way_smoke(density_mul=12.0, anisotropy=0.24, cutoff_min=0.075, cutoff_max=0.68)
            mat_emit = _build_mat_emission_blackbody(density_mul=7.5, preset=preset)
            mat_beauty = _build_mat_beauty_dark_fantasy(density_mul=12.0, preset=preset)
            target_margin = 0.090

        # 3. Auto-frame camera so ALL frames sit safely inside with >= 8-9% margins
        frame_info = _auto_frame_camera_for_safety_margin(
            scene, domain, mat_6way, cam_obj, work_dir, frame_end=frame_end, target_margin_frac=target_margin
        )

        # Switch to Cycles CUDA GPU
        gpu_devices = _set_cycles_device(scene, preferred="CUDA")
        print(f"[bake] Cycles active devices: {gpu_devices}")

        frames_to_render = [DIAGNOSTIC_FRAME] if fast_check else list(range(1, frame_end + 1))

        pos_dir = work_dir / "pos"
        neg_dir = work_dir / "neg"
        emit_dir = work_dir / "emit"
        beauty_dir = work_dir / "beauty"
        for d in (pos_dir, neg_dir, emit_dir, beauty_dir):
            d.mkdir(parents=True, exist_ok=True)

        # ------------------------------------------------------------------
        # PASS 1: 6-Way Positive Axes (Linear Raw)
        #   Camera on -Y looking +Y:
        #     R = +X_cam (Right)  -> light_from (+1,  0,  0)
        #     G = +Y_cam (Top)    -> light_from ( 0,  0, +1)
        #     B = +Z_cam (Front)  -> light_from ( 0, -1,  0)
        #     A = Smoke Density Alpha
        # ------------------------------------------------------------------
        _configure_render(scene, cell_size, samples=samples_6way, view_transform="Raw", volume_bounces=2, denoise=True)
        _assign_material(domain, mat_6way)
        _clear_lights(scene)
        _add_sun(scene, "L_PosX_Right_R", (1.0, 0.0, 0.0), (1.0, 0.0, 0.0), 3.6)
        _add_sun(scene, "L_PosY_Top_G",   (0.0, 0.0, 1.0), (0.0, 1.0, 0.0), 3.6)
        _add_sun(scene, "L_PosZ_Front_B", (0.0, -1.0, 0.0), (0.0, 0.0, 1.0), 3.6)

        t0 = time.perf_counter()
        for idx, fr in enumerate(frames_to_render, 1):
            scene.frame_set(fr)
            scene.render.filepath = str(pos_dir / f"f{fr:03d}.png")
            bpy.ops.render.render(write_still=True)
            if idx % 16 == 0 or idx == len(frames_to_render):
                print(f"[bake] Pass 1 (6way_pos) {idx}/{len(frames_to_render)} done ({time.perf_counter() - t0:.1f}s)")
        t_pos = time.perf_counter() - t0

        # ------------------------------------------------------------------
        # PASS 2: 6-Way Negative Axes (Linear Raw)
        #     R = -X_cam (Left)   -> light_from (-1,  0,  0)
        #     G = -Y_cam (Bottom) -> light_from ( 0,  0, -1)
        #     B = -Z_cam (Back)   -> light_from ( 0, +1,  0)  (boosted slightly for translucent back-scatter)
        # ------------------------------------------------------------------
        _clear_lights(scene)
        _add_sun(scene, "L_NegX_Left_R",   (-1.0, 0.0, 0.0), (1.0, 0.0, 0.0), 3.6)
        _add_sun(scene, "L_NegY_Bottom_G", (0.0, 0.0, -1.0), (0.0, 1.0, 0.0), 3.6)
        _add_sun(scene, "L_NegZ_Back_B",   (0.0, 1.0, 0.0),  (0.0, 0.0, 1.0), 4.6)

        t0 = time.perf_counter()
        for idx, fr in enumerate(frames_to_render, 1):
            scene.frame_set(fr)
            scene.render.filepath = str(neg_dir / f"f{fr:03d}.png")
            bpy.ops.render.render(write_still=True)
            if idx % 16 == 0 or idx == len(frames_to_render):
                print(f"[bake] Pass 2 (6way_neg) {idx}/{len(frames_to_render)} done ({time.perf_counter() - t0:.1f}s)")
        t_neg = time.perf_counter() - t0

        # ------------------------------------------------------------------
        # PASS 3: Emission Blackbody Fire Core (Zero External Lights, sRGB Standard)
        # ------------------------------------------------------------------
        _configure_render(scene, cell_size, samples=samples_emit, view_transform="Standard", volume_bounces=0, denoise=True)
        _clear_lights(scene)
        _assign_material(domain, mat_emit)

        t0 = time.perf_counter()
        for idx, fr in enumerate(frames_to_render, 1):
            scene.frame_set(fr)
            scene.render.filepath = str(emit_dir / f"f{fr:03d}.png")
            bpy.ops.render.render(write_still=True)
            if idx % 16 == 0 or idx == len(frames_to_render):
                print(f"[bake] Pass 3 (emission) {idx}/{len(frames_to_render)} done ({time.perf_counter() - t0:.1f}s)")
        t_emit = time.perf_counter() - t0

        # ------------------------------------------------------------------
        # PASS 4: 16-Frame Cinematic Beauty Preview (AgX Studio Lighting)
        # ------------------------------------------------------------------
        _configure_render(scene, cell_size, samples=28, view_transform="AgX", volume_bounces=2, denoise=True)
        _assign_material(domain, mat_beauty)
        _clear_lights(scene)
        _add_sun(scene, "BeautyKey",   (0.65, -0.75, 0.90), (1.00, 0.95, 0.88), 4.2)
        _add_sun(scene, "BeautyLava",  (0.00, -0.40, -1.0), (1.00, 0.36, 0.08), 3.4)
        _add_sun(scene, "BeautyRim",   (-0.80, 0.65, 0.35), (0.62, 0.78, 1.00), 2.4)

        t0 = time.perf_counter()
        beauty_frames = sorted(set([f for f in PREVIEW_16_FRAMES if f <= frame_end] + ([DIAGNOSTIC_FRAME] if DIAGNOSTIC_FRAME <= frame_end else [])))
        for fr in beauty_frames:
            scene.frame_set(fr)
            scene.render.filepath = str(beauty_dir / f"f{fr:03d}.png")
            bpy.ops.render.render(write_still=True)
        t_beauty = time.perf_counter() - t0
        print(f"[bake] Pass 4 (beauty preview {len(beauty_frames)}f) done in {t_beauty:.1f}s")

        # Save worker telemetry
        meta = {
            "preset": preset,
            "seed": seed,
            "blender_version": bpy.app.version_string,
            "gpu_devices": gpu_devices,
            "domain_resolution": res,
            "noise_scale": 2,
            "effective_resolution": res * 2,
            "frame_count": frame_end,
            "cell_size": cell_size,
            "fast_check": fast_check,
            "vdb_files_baked_and_cleaned": vdb_count,
            "auto_framing": frame_info,
            "timings_sec": {
                "mantaflow_bake": round(manta_sec, 2),
                "render_6way_pos": round(t_pos, 2),
                "render_6way_neg": round(t_neg, 2),
                "render_emission": round(t_emit, 2),
                "render_beauty_16f": round(t_beauty, 2),
                "blender_total": round(time.perf_counter() - t_total, 2),
            },
        }
        with open(work_dir / "blender_meta.json", "w", encoding="utf-8") as f:
            json.dump(meta, f, indent=2, ensure_ascii=False)

    finally:
        # Always clean up temporary OpenVDB cache directory immediately to free disk space
        shutil.rmtree(cache_dir, ignore_errors=True)
        print(f"[bake] Cleaned temporary OpenVDB cache: {cache_dir}")


# =============================================================================
# PART 2: PYTHON POST-PROCESS (PYRAMIDAL OPTICAL FLOW + 2K ATLAS PACK + QA)
# =============================================================================


def _gaussian_blur_2d(img, sigma: float = 1.2):
    import numpy as np

    radius = max(1, int(math.ceil(3.0 * sigma)))
    x = np.arange(-radius, radius + 1, dtype=np.float32)
    k = np.exp(-0.5 * (x / sigma) ** 2)
    k /= k.sum()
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


def _compute_pyramidal_horn_schunck(i0, i1, levels: int = 4, iters_per_level: int = 32, alpha_reg: float = 0.028):
    """
    4-level coarse-to-fine pyramidal Horn-Schunck dense optical flow (zero OpenCV dependency).
    Returns pixel displacements (u_img, v_img) such that:
        i1[y + v_img, x + u_img] ~= i0[y, x]
    Therefore, for a feature moving from i0 -> i1:
        dx_right = +u_img  (positive = moving right, +X_cam / +U)
        dy_up    = -v_img  (positive = moving up,    +Y_cam / +V in Unity UV space!)
    """
    import numpy as np
    from PIL import Image

    def resize_f32(arr, size_wh):
        return np.asarray(Image.fromarray(arr).resize(size_wh, Image.Resampling.BILINEAR), dtype=np.float32)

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

        a_s = _gaussian_blur_2d(a, 0.9)
        b_s = _gaussian_blur_2d(b, 0.9)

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

            u = np.clip(u + du, -36.0, 36.0)
            v = np.clip(v + dv, -36.0, 36.0)

    return u, v


def _load_rgba_f32(path: Path):
    import numpy as np
    from PIL import Image

    return np.asarray(Image.open(path).convert("RGBA"), dtype=np.float32) / 255.0


def _build_border_zero_mask(h: int, w: int, feather_px: int = 3):
    """Guarantee strict 0 alpha on the outermost border pixels to prevent atlas bleed."""
    import numpy as np

    y = np.arange(h, dtype=np.float32)
    x = np.arange(w, dtype=np.float32)
    dy = np.minimum(y, (h - 1) - y)
    dx = np.minimum(x, (w - 1) - x)
    d = np.minimum(dy[:, None], dx[None, :])
    return np.clip(d / float(max(1, feather_px)), 0.0, 1.0)


def _srgb_to_linear(arr):
    import numpy as np

    return np.where(arr <= 0.04045, arr / 12.92, np.power((arr + 0.055) / 1.055, 2.4))


def _postprocess_and_pack(out_dir: Path, work_dir: Path, cols: int = 8, rows: int = 8, fast_check: bool = False):
    import numpy as np
    from PIL import Image, ImageDraw

    with open(work_dir / "blender_meta.json", "r", encoding="utf-8") as f:
        meta = json.load(f)

    cell = int(meta["cell_size"])
    frame_count = int(meta["frame_count"])
    preset = str(meta.get("preset", "hero_fireball"))
    seed = int(meta.get("seed", 0))
    is_billow = preset == "billow_smoke"
    preview_16f_name = "preview_16f_smoke_alt_grid.png" if is_billow else "preview_16f_beauty_grid.png"
    preview_diag_name = "preview_6way_smoke_alt_diagnostic.png" if is_billow else "preview_6way_diagnostic.png"
    pos_dir = work_dir / "pos"
    neg_dir = work_dir / "neg"
    emit_dir = work_dir / "emit"
    beauty_dir = work_dir / "beauty"

    # ------------------------------------------------------------------
    # 1. Build 4x4 Beauty Evolution Preview
    # ------------------------------------------------------------------
    def composite_on_dark(rgba):
        bg = np.array([0.055, 0.06, 0.075], dtype=np.float32)
        a = rgba[:, :, 3:4]
        rgb = rgba[:, :, :3] * a + bg * (1.0 - a)
        return Image.fromarray(np.clip(rgb * 255.0, 0, 255).astype(np.uint8))

    hdr_h = 24
    tile_sz = cell
    sheet_beauty = Image.new("RGB", (tile_sz * 4, (tile_sz + hdr_h) * 4 + 34), (16, 18, 22))
    draw_b = ImageDraw.Draw(sheet_beauty)
    draw_b.rectangle([0, 0, tile_sz * 4, 34], fill=(24, 28, 36))
    mode_tag = "FAST-CHECK" if fast_check else f"PRODUCTION res={meta['domain_resolution']}x2={meta['effective_resolution']}"
    title_prefix = (
        f"v5.5 Billow Smoke Alt (preset={preset}, seed={seed})"
        if is_billow
        else "v5 Dark-Fantasy Explosion 16-Frame Evolution"
    )
    draw_b.text(
        (12, 9),
        f"{title_prefix} ({mode_tag}, Ortho Scale={meta['auto_framing']['camera_ortho_scale']})",
        fill=(242, 245, 250),
    )

    # Also measure safety margins on available frames
    margin_stats = []
    for idx, fr in enumerate(PREVIEW_16_FRAMES):
        b_path = beauty_dir / f"f{fr:03d}.png"
        p_path = pos_dir / f"f{fr:03d}.png"
        if not b_path.is_file():
            continue
        b_rgba = _load_rgba_f32(b_path)
        p_rgba = _load_rgba_f32(p_path) if p_path.is_file() else b_rgba
        ys, xs = np.where(p_rgba[:, :, 3] > 0.02)
        if len(xs) > 0:
            m_l = xs.min() / float(cell) * 100.0
            m_r = (cell - 1 - xs.max()) / float(cell) * 100.0
            m_t = ys.min() / float(cell) * 100.0
            m_b = (cell - 1 - ys.max()) / float(cell) * 100.0
            min_m = min(m_l, m_r, m_t, m_b)
        else:
            min_m = 50.0
        margin_stats.append((fr, min_m))

        r_idx, c_idx = divmod(idx, 4)
        x0 = c_idx * tile_sz
        y0 = 34 + r_idx * (tile_sz + hdr_h)
        draw_b.rectangle([x0, y0, x0 + tile_sz, y0 + hdr_h], fill=(28, 32, 42))
        draw_b.text((x0 + 8, y0 + 5), f"Frame {fr:02d}/64  (margin {min_m:.1f}%)", fill=(230, 236, 245))
        sheet_beauty.paste(composite_on_dark(b_rgba), (x0, y0 + hdr_h))

    if margin_stats:
        sheet_beauty.save(out_dir / preview_16f_name)
        print(f"[post] Saved {preview_16f_name} (min margin across 16f = {min(m for _, m in margin_stats):.2f}%)")

    if fast_check:
        # In fast-check mode, skip 64-frame atlas packing & print quick check summary
        print(f"[post] Fast-check mode complete. Inspect {preview_16f_name} before running full 64f bake.")
        return

    # ------------------------------------------------------------------
    # 2. Load All 64 Frames, Verify Safety Margins & Compute Neutral Optical Flow Guide
    # ------------------------------------------------------------------
    border_mask = _build_border_zero_mask(cell, cell, feather_px=3)
    pos_frames = []
    neg_frames = []
    emit_frames = []
    guide_frames = []

    min_margins_all = {"left": 100.0, "right": 100.0, "top": 100.0, "bottom": 100.0}
    max_border_alpha_before_feather = 0.0
    emit_luma_p99_samples = []

    for fr in range(1, frame_count + 1):
        p = _load_rgba_f32(pos_dir / f"f{fr:03d}.png")
        n = _load_rgba_f32(neg_dir / f"f{fr:03d}.png")
        e = _load_rgba_f32(emit_dir / f"f{fr:03d}.png")

        # Measure raw border alpha and safety margins BEFORE border feathering
        a_raw = p[:, :, 3]
        b_alpha = float(max(a_raw[0, :].max(), a_raw[-1, :].max(), a_raw[:, 0].max(), a_raw[:, -1].max()))
        max_border_alpha_before_feather = max(max_border_alpha_before_feather, b_alpha)

        ys, xs = np.where(a_raw > 0.02)
        if len(xs) > 0:
            min_margins_all["left"] = min(min_margins_all["left"], xs.min() / float(cell) * 100.0)
            min_margins_all["right"] = min(min_margins_all["right"], (cell - 1 - xs.max()) / float(cell) * 100.0)
            min_margins_all["top"] = min(min_margins_all["top"], ys.min() / float(cell) * 100.0)
            min_margins_all["bottom"] = min(min_margins_all["bottom"], (cell - 1 - ys.max()) / float(cell) * 100.0)

        # Clean OIDN/straight-alpha stray RGB speckles where smoke alpha == 0
        # Prevents bilinear halo artifacts during Unity Motion-Vector UV warping
        alpha_clean = np.clip((a_raw - 0.004) / 0.018, 0.0, 1.0) * border_mask

        # Enforce zero border alpha so atlas cells NEVER bleed across seams
        p[:, :, 3] *= border_mask
        p[:, :, :3] *= alpha_clean[:, :, None]
        n[:, :, :3] *= alpha_clean[:, :, None]
        e[:, :, :3] *= alpha_clean[:, :, None]

        # Compute linear luminance of emission for normalized Fire Core Temperature / Thickness Mask
        e_lin = _srgb_to_linear(e[:, :, :3])
        e_luma = 0.2126 * e_lin[:, :, 0] + 0.7152 * e_lin[:, :, 1] + 0.0722 * e_lin[:, :, 2]
        if e_luma.max() > 0.01:
            emit_luma_p99_samples.append(float(np.percentile(e_luma[e_luma > 0.005], 98)))

        # High-contrast neutral front+top+side lit smoke guide directly synthesized from 6-Way linear channels
        # (100% pixel-aligned with 6-Way atlas and zero extra Cycles render pass!)
        neutral = (
            0.48 * p[:, :, 2]  # +Z_cam front
            + 0.28 * p[:, :, 1]  # +Y_cam top
            + 0.18 * p[:, :, 0]  # +X_cam right
            + 0.12 * n[:, :, 0]  # -X_cam left
            + 0.08 * n[:, :, 1]  # -Y_cam bottom
        )
        # Compress slightly to boost midtone billow fold contrast for optical flow tracking
        guide = 0.72 * np.power(np.clip(neutral, 0.0, 1.0), 0.65) + 0.28 * p[:, :, 3]

        pos_frames.append(p)
        neg_frames.append(n)
        emit_frames.append(e)
        guide_frames.append(guide.astype(np.float32))

    # Global emission normalization reference for neg.A (Fire Core Temperature/Thickness Mask)
    emit_ref = max(float(np.percentile(emit_luma_p99_samples, 90)) if emit_luma_p99_samples else 1.0, 0.25)

    for fr_idx in range(frame_count):
        e = emit_frames[fr_idx]
        e_lin = _srgb_to_linear(e[:, :, :3])
        e_luma = 0.2126 * e_lin[:, :, 0] + 0.7152 * e_lin[:, :, 1] + 0.0722 * e_lin[:, :, 2]
        # Smooth perceptual temperature mask [0..1] in neg.A
        temp_mask = np.clip(np.power(np.clip(e_luma / emit_ref, 0.0, 1.0), 0.72), 0.0, 1.0) * border_mask
        neg_frames[fr_idx][:, :, 3] = temp_mask

        # Fire core opacity / intensity in emission.A
        fire_strength = np.clip(np.max(e[:, :, :3], axis=2) * 1.15, 0.0, 1.0) * border_mask
        emit_frames[fr_idx][:, :, 3] = fire_strength

    # ------------------------------------------------------------------
    # 3. 4-Level Pyramidal Dense Optical Flow across all 64 frames
    #    Explicit Unity UV.y (+V = Upward) sign convention & verification!
    # ------------------------------------------------------------------
    print(f"[post] Computing 4-level pyramidal dense optical flow for {frame_count - 1} frame pairs...")
    t_of = time.perf_counter()
    flows_dx_right = []  # +X_cam (pixels, rightward positive)
    flows_dy_up = []     # +Y_cam (pixels, upward positive -> matches Unity UV.y!)
    mae_before_list = []
    mae_after_list = []

    for i in range(frame_count - 1):
        g0 = guide_frames[i]
        g1 = guide_frames[i + 1]
        a0 = pos_frames[i][:, :, 3]
        a1 = pos_frames[i + 1][:, :, 3]
        active = (a0 > 0.03) | (a1 > 0.03)

        u_img, v_img = _compute_pyramidal_horn_schunck(g0, g1, levels=4, iters_per_level=32, alpha_reg=0.028)

        # Evaluate warp MAE before & after
        g1_warped = _bilinear_warp(g1, u_img, v_img)
        if active.any():
            mae_b = float(np.mean(np.abs(g1[active] - g0[active])))
            mae_a = float(np.mean(np.abs(g1_warped[active] - g0[active])))
            mae_before_list.append(mae_b)
            mae_after_list.append(mae_a)

        # Gently smooth vector field & mask outside smoke to zero displacement
        soft_mask = _gaussian_blur_2d(active.astype(np.float32), sigma=1.5)
        soft_mask = np.clip(soft_mask * 1.4, 0.0, 1.0)
        u_s = _gaussian_blur_2d(u_img, sigma=0.75) * soft_mask
        v_s = _gaussian_blur_2d(v_img, sigma=0.75) * soft_mask

        # SIGN CONVERSION TO UNITY UV SPACE:
        #   - Image X goes Left->Right  => dU_right = +u_s (Rightward > 0 => R > 0.5)
        #   - Image Y goes Top->Bottom, whereas Unity UV.y goes Bottom->Top!
        #     Therefore Upward motion (v_s < 0 in image coords) => dV_up = -v_s > 0 => G > 0.5!
        #   In Unity Shader:
        #     uv0Warped = uv0 - mvA * blend        (looks back toward frame i)
        #     uv1Warped = uv1 + mvB * (1 - blend)  (looks forward toward frame i+1)
        flows_dx_right.append(u_s)
        flows_dy_up.append(-v_s)

    # Frame 64 smoothly decays Frame 63's flow so loop/tail never pops
    flows_dx_right.append(flows_dx_right[-1] * 0.72)
    flows_dy_up.append(flows_dy_up[-1] * 0.72)
    t_of_sec = time.perf_counter() - t_of

    # Global max displacement normalization (p99.5 across active smoke pixels, min floor 2.0 px for full 8-bit precision)
    mags = []
    for i in range(frame_count - 1):
        act = pos_frames[i][:, :, 3] > 0.05
        if act.any():
            mags.append(np.hypot(flows_dx_right[i][act], flows_dy_up[i][act]))
    all_mags = np.concatenate(mags) if mags else np.array([2.5], dtype=np.float32)
    max_disp_px = max(float(np.percentile(all_mags, 99.5)), 2.0)
    max_disp_cell_uv = max_disp_px / float(cell)

    avg_mae_before = float(np.mean(mae_before_list)) if mae_before_list else 0.0
    avg_mae_after = float(np.mean(mae_after_list)) if mae_after_list else 0.0
    mae_reduction_pct = (1.0 - avg_mae_after / max(avg_mae_before, 1e-6)) * 100.0

    # Motion Vector Sign Self-Check during early buoyant expansion (frames 4..24)
    up_vals = []
    right_side_du = []
    left_side_du = []
    mid_x = cell // 2
    for i in range(3, min(24, frame_count - 1)):
        act = pos_frames[i][:, :, 3] > 0.08
        if act.any():
            up_vals.append(float(flows_dy_up[i][act].mean()))
            r_act = act[:, mid_x:]
            l_act = act[:, :mid_x]
            if r_act.any():
                right_side_du.append(float(flows_dx_right[i][:, mid_x:][r_act].mean()))
            if l_act.any():
                left_side_du.append(float(flows_dx_right[i][:, :mid_x][l_act].mean()))

    mv_sign_check = {
        "expansion_mean_dV_up_px": round(float(np.mean(up_vals)) if up_vals else 0.0, 3),
        "expansion_right_half_mean_dU_px": round(float(np.mean(right_side_du)) if right_side_du else 0.0, 3),
        "expansion_left_half_mean_dU_px": round(float(np.mean(left_side_du)) if left_side_du else 0.0, 3),
        "upward_positive_verified": bool((np.mean(up_vals) if up_vals else 0.0) > 0.0),
        "radial_horizontal_verified": bool(
            (np.mean(right_side_du) if right_side_du else 0.0) > (np.mean(left_side_du) if left_side_du else 0.0)
        ),
    }
    print(
        f"[post] Optical flow done in {t_of_sec:.2f}s | maxDispPx={max_disp_px:.2f} "
        f"(cellUv={max_disp_cell_uv:.5f}) | MAE {avg_mae_before:.4f} -> {avg_mae_after:.4f} (-{mae_reduction_pct:.1f}%)"
    )
    print(f"[post] MV sign check: {mv_sign_check}")

    # Encode Motion Vector frames: R = 0.5 + dU/(2*maxDispCellUv), G = 0.5 + dV/(2*maxDispCellUv), B=0.5, A=1.0
    mv_frames = []
    for i in range(frame_count):
        du_uv = flows_dx_right[i] / float(cell)
        dv_uv = flows_dy_up[i] / float(cell)
        mv = np.empty((cell, cell, 4), dtype=np.float32)
        mv[:, :, 0] = 0.5 + np.clip(du_uv / (2.0 * max_disp_cell_uv), -0.5, 0.5)
        mv[:, :, 1] = 0.5 + np.clip(dv_uv / (2.0 * max_disp_cell_uv), -0.5, 0.5)
        mv[:, :, 2] = 0.5
        mv[:, :, 3] = 1.0
        mv_frames.append(mv)

    # ------------------------------------------------------------------
    # 4. Pack 4 x 2048x2048 8x8 RGBA PNG Atlases (Row-Major Top-Left Frame 0 -> Bottom-Right Frame 63)
    # ------------------------------------------------------------------
    atlas_w = cols * cell
    atlas_h = rows * cell

    def pack_atlas(frame_list, filename: str):
        canvas = np.zeros((atlas_h, atlas_w, 4), dtype=np.uint8)
        for idx, arr in enumerate(frame_list):
            r, c = divmod(idx, cols)
            y0, x0 = r * cell, c * cell
            canvas[y0 : y0 + cell, x0 : x0 + cell, :] = np.clip(np.rint(arr * 255.0), 0, 255).astype(np.uint8)
        Image.fromarray(canvas, mode="RGBA").save(out_dir / filename, optimize=False)
        print(f"[post] Saved {filename} ({atlas_w}x{atlas_h} RGBA)")

    pack_atlas(pos_frames, "atlas_6way_pos.png")
    pack_atlas(neg_frames, "atlas_6way_neg.png")
    pack_atlas(emit_frames, "atlas_emission.png")
    pack_atlas(mv_frames, "atlas_motion_vec.png")

    # ------------------------------------------------------------------
    # 5. Quantitative 6-Way Direction Verification & Diagnostic Contact Sheet (Frame 16)
    # ------------------------------------------------------------------
    d_idx = min(DIAGNOSTIC_FRAME - 1, frame_count - 1)
    dp = pos_frames[d_idx]
    dn = neg_frames[d_idx]
    de = emit_frames[d_idx]
    dm = mv_frames[d_idx]

    alpha_d = dp[:, :, 3]
    mask_d = alpha_d > 0.10
    ys_d, xs_d = np.where(mask_d)
    cx_d = int(np.mean(xs_d)) if len(xs_d) > 0 else cell // 2
    cy_d = int(np.mean(ys_d)) if len(ys_d) > 0 else cell // 2

    def _mean_in(ch, m):
        return float(ch[m].mean()) if m.any() else 0.0

    m_right = mask_d & (np.arange(cell)[None, :] >= cx_d)
    m_left = mask_d & (np.arange(cell)[None, :] < cx_d)
    m_top = mask_d & (np.arange(cell)[:, None] < cy_d)
    m_bot = mask_d & (np.arange(cell)[:, None] >= cy_d)

    dir_verify = {
        "frame": DIAGNOSTIC_FRAME,
        "posX_right_vs_left": [round(_mean_in(dp[:, :, 0], m_right), 4), round(_mean_in(dp[:, :, 0], m_left), 4)],
        "negX_left_vs_right": [round(_mean_in(dn[:, :, 0], m_left), 4), round(_mean_in(dn[:, :, 0], m_right), 4)],
        "posY_top_vs_bottom": [round(_mean_in(dp[:, :, 1], m_top), 4), round(_mean_in(dp[:, :, 1], m_bot), 4)],
        "negY_bottom_vs_top": [round(_mean_in(dn[:, :, 1], m_bot), 4), round(_mean_in(dn[:, :, 1], m_top), 4)],
        "posZ_front_mean": round(_mean_in(dp[:, :, 2], mask_d), 4),
        "negZ_back_mean": round(_mean_in(dn[:, :, 2], mask_d), 4),
    }
    dir_verify["all_6_axes_oriented_correctly"] = bool(
        dir_verify["posX_right_vs_left"][0] > dir_verify["posX_right_vs_left"][1]
        and dir_verify["negX_left_vs_right"][0] > dir_verify["negX_left_vs_right"][1]
        and dir_verify["posY_top_vs_bottom"][0] > dir_verify["posY_top_vs_bottom"][1]
        and dir_verify["negY_bottom_vs_top"][0] > dir_verify["negY_bottom_vs_top"][1]
        and dir_verify["posZ_front_mean"] > 0.10
        and dir_verify["negZ_back_mean"] > 0.03
    )
    print(f"[post] 6-Way orientation verification (f{DIAGNOSTIC_FRAME}): {dir_verify}")

    # Simulate exact Unity Shader 6-Way Lighting reconstruction for visual cross-check!
    # Light direction in cam space: top-right-front normalize(0.45, 0.78, 0.42) + lava bounce from bottom (0, -0.8, 0.5)
    L = np.array([0.45, 0.78, 0.42], dtype=np.float32)
    L /= np.linalg.norm(L)
    dir_lit = (
        dp[:, :, 0] * max(0.0, L[0])
        + dn[:, :, 0] * max(0.0, -L[0])
        + dp[:, :, 1] * max(0.0, L[1])
        + dn[:, :, 1] * max(0.0, -L[1])
        + dp[:, :, 2] * max(0.0, L[2])
        + dn[:, :, 2] * max(0.0, -L[2])
    )
    amb_lit = dp[:, :, 1][:, :, None] * np.array([0.22, 0.26, 0.34]) + dn[:, :, 1][:, :, None] * np.array([0.38, 0.14, 0.05])
    inner_bounce = dn[:, :, 1][:, :, None] * (dn[:, :, 3][:, :, None] ** 0.7) * np.array([1.25, 0.35, 0.06])
    smoke_albedo = np.array([0.16, 0.15, 0.15], dtype=np.float32) if is_billow else np.array([0.24, 0.22, 0.21], dtype=np.float32)
    emit_lin_d = _srgb_to_linear(de[:, :, :3])
    emit_scale = 0.95 if is_billow else 1.15
    recon_lin = smoke_albedo * (dir_lit[:, :, None] * np.array([1.25, 1.18, 1.08]) + amb_lit + inner_bounce) + emit_lin_d * emit_scale
    # Simple tonemap to sRGB for preview
    recon_tm = recon_lin / (1.0 + recon_lin * 0.55)
    recon_srgb = np.power(np.clip(recon_tm, 0.0, 1.0), 1.0 / 2.2)
    recon_rgba = np.concatenate([recon_srgb, dp[:, :, 3:4]], axis=-1)

    def gray_vis(ch, gamma: float = 1.0 / 2.2):
        vis = np.power(np.clip(ch, 0.0, 1.0), gamma)
        u8 = np.clip(vis * 255.0, 0, 255).astype(np.uint8)
        return Image.fromarray(np.stack([u8, u8, u8], axis=-1))

    # Build 3x4 Diagnostic Sheet
    mv_vis = Image.fromarray(np.clip(dm[:, :, :3] * 255.0, 0, 255).astype(np.uint8))
    diag_tiles = [
        ("pos.R: +X_cam (Right Light)", gray_vis(dp[:, :, 0])),
        ("neg.R: -X_cam (Left Light)", gray_vis(dn[:, :, 0])),
        ("pos.G: +Y_cam (Top Light)", gray_vis(dp[:, :, 1])),
        ("neg.G: -Y_cam (Bottom Light)", gray_vis(dn[:, :, 1])),
        ("pos.B: +Z_cam (Front Light)", gray_vis(dp[:, :, 2])),
        ("neg.B: -Z_cam (Back Rim/Trans)", gray_vis(dn[:, :, 2])),
        ("pos.A: Smoke Density Alpha", gray_vis(dp[:, :, 3], gamma=1.0)),
        ("neg.A: Fire Core Temp Mask", gray_vis(dn[:, :, 3], gamma=1.0)),
        ("atlas_emission (sRGB Fire Core)", composite_on_dark(de)),
        ("atlas_motion_vec (R=+X, G=+Y Up)", mv_vis),
        ("Unity Shader 6-Way Sim Recon", composite_on_dark(recon_rgba)),
        ("Blender AgX Beauty Ref (f16)", composite_on_dark(_load_rgba_f32(beauty_dir / f"f{DIAGNOSTIC_FRAME:03d}.png")) if (beauty_dir / f"f{DIAGNOSTIC_FRAME:03d}.png").is_file() else composite_on_dark(de)),
    ]

    diag_sheet = Image.new("RGB", (tile_sz * 4, (tile_sz + hdr_h) * 3 + 38), (16, 18, 22))
    draw_d = ImageDraw.Draw(diag_sheet)
    draw_d.rectangle([0, 0, tile_sz * 4, 38], fill=(24, 28, 36))
    diag_prefix = f"v5.5 Billow Smoke Alt ({preset}, seed={seed})" if is_billow else "v5 6-Way Camera-Space & Motion Vector Diagnostic"
    draw_d.text(
        (12, 10),
        f"{diag_prefix} (Frame {DIAGNOSTIC_FRAME:02d}/64) | 6-Axis Check={'PASS' if dir_verify['all_6_axes_oriented_correctly'] else 'FAIL'} | OptFlow MAE -{mae_reduction_pct:.1f}%",
        fill=(242, 245, 250),
    )
    for idx, (label, im) in enumerate(diag_tiles):
        r_idx, c_idx = divmod(idx, 4)
        x0 = c_idx * tile_sz
        y0 = 38 + r_idx * (tile_sz + hdr_h)
        draw_d.rectangle([x0, y0, x0 + tile_sz, y0 + hdr_h], fill=(28, 32, 42))
        draw_d.text((x0 + 8, y0 + 5), label, fill=(230, 236, 245))
        diag_sheet.paste(im.resize((tile_sz, tile_sz), Image.Resampling.LANCZOS), (x0, y0 + hdr_h))
    diag_sheet.save(out_dir / preview_diag_name)
    print(f"[post] Saved {preview_diag_name}")

    # ------------------------------------------------------------------
    # 6. Write `bake_manifest.json`
    # ------------------------------------------------------------------
    asset_name = out_dir.name if is_billow else "dark_fantasy_explosion"
    manifest = {
        "asset": asset_name,
        "preset": preset,
        "seed": seed,
        "cols": cols,
        "rows": rows,
        "frameCount": frame_count,
        "cellSize": cell,
        "atlasSize": [atlas_w, atlas_h],
        "frameOrder": "row_major_top_left_to_bottom_right_unity_shuriken",
        "previews": [preview_16f_name, preview_diag_name],
        "maxDispPx": round(max_disp_px, 4),
        "maxDispCellUv": round(max_disp_cell_uv, 6),
        "recommendedUnityMotionStrength": round(max_disp_cell_uv, 6),
        "opticalFlow": {
            "method": "4_level_pyramidal_horn_schunck_numpy",
            "computeSec": round(t_of_sec, 2),
            "avgMaeBefore": round(avg_mae_before, 5),
            "avgMaeAfter": round(avg_mae_after, 5),
            "avgMaeReductionPct": round(mae_reduction_pct, 2),
            "signConvention": {
                "R": "0.5 + dU / (2 * maxDispCellUv), +dU = rightward (+X_cam)",
                "G": "0.5 + dV / (2 * maxDispCellUv), +dV = upward (+Y_cam / Unity UV.y)",
                "B": 0.5,
                "A": 1.0,
                "shaderFormula": "uv0Warped = uv0 - mvA * blend; uv1Warped = uv1 + mvB * (1 - blend)",
            },
            "signSelfCheck": mv_sign_check,
        },
        "textures": {
            "atlas_6way_pos.png": {
                "colorSpace": "Linear",
                "channels": {
                    "R": "+X_cam (Right light)",
                    "G": "+Y_cam (Top light)",
                    "B": "+Z_cam (Front camera light)",
                    "A": "Smoke Density Alpha",
                },
            },
            "atlas_6way_neg.png": {
                "colorSpace": "Linear",
                "channels": {
                    "R": "-X_cam (Left light)",
                    "G": "-Y_cam (Bottom light)",
                    "B": "-Z_cam (Back rim / transmission light)",
                    "A": "Normalized Internal Fire Core Temperature / Thickness Mask",
                },
            },
            "atlas_emission.png": {
                "colorSpace": "sRGB",
                "channels": {
                    "RGB": "Physical Blackbody Fire Core (zero external lights)",
                    "A": "Fire Core Opacity / Intensity",
                },
            },
            "atlas_motion_vec.png": {
                "colorSpace": "Linear",
                "channels": {
                    "R": "dU Rightward [0..1] (0.5 neutral)",
                    "G": "dV Upward [0..1] (0.5 neutral, Unity UV.y aligned)",
                    "B": "0.5",
                    "A": "1.0",
                },
            },
        },
        "safetyMarginsPct": {k: round(v, 2) for k, v in min_margins_all.items()},
        "minSafetyMarginPct": round(min(min_margins_all.values()), 2),
        "maxRawBorderAlpha": round(max_border_alpha_before_feather, 5),
        "sixWayOrientationCheck": dir_verify,
        "blenderBake": meta,
    }
    with open(out_dir / "bake_manifest.json", "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2, ensure_ascii=False)
    print("[post] Saved bake_manifest.json")
    print(json.dumps({
        "minSafetyMarginPct": manifest["minSafetyMarginPct"],
        "safetyMarginsPct": manifest["safetyMarginsPct"],
        "maxRawBorderAlpha": manifest["maxRawBorderAlpha"],
        "sixWayPass": dir_verify["all_6_axes_oriented_correctly"],
        "optFlowMaeReductionPct": manifest["opticalFlow"]["avgMaeReductionPct"],
        "maxDispPx": manifest["maxDispPx"],
        "maxDispCellUv": manifest["maxDispCellUv"],
        "mvSignCheck": mv_sign_check,
    }, indent=2, ensure_ascii=False))


# =============================================================================
# PART 3: ORCHESTRATOR ENTRYPOINT
# =============================================================================


def _reconstruct_6way_beauty(dp, dn, de):
    """Reconstruct cinematic dark-fantasy 6-Way + Blackbody Emission render matching Unity URP shader math."""
    import numpy as np

    L = np.array([0.48, 0.78, 0.39], dtype=np.float32)
    L /= np.linalg.norm(L)
    dir_lit = (
        dp[:, :, 0] * max(0.0, L[0])
        + dn[:, :, 0] * max(0.0, -L[0])
        + dp[:, :, 1] * max(0.0, L[1])
        + dn[:, :, 1] * max(0.0, -L[1])
        + dp[:, :, 2] * max(0.0, L[2])
        + dn[:, :, 2] * max(0.0, -L[2])
    )
    amb_lit = (
        dp[:, :, 1][:, :, None] * np.array([0.20, 0.24, 0.32], dtype=np.float32)
        + dn[:, :, 1][:, :, None] * np.array([0.36, 0.13, 0.04], dtype=np.float32)
        + dn[:, :, 2][:, :, None] * np.array([0.26, 0.32, 0.42], dtype=np.float32)
    )
    inner_bounce = (
        (dn[:, :, 1] * 0.75 + dp[:, :, 2] * 0.25)[:, :, None]
        * np.power(np.clip(dn[:, :, 3], 0.0, 1.0), 0.75)[:, :, None]
        * np.array([1.65, 0.44, 0.06], dtype=np.float32)
    )
    smoke_albedo = np.array([0.22, 0.20, 0.19], dtype=np.float32)
    emit_lin = _srgb_to_linear(de[:, :, :3])
    recon_lin = (
        smoke_albedo * (dir_lit[:, :, None] * np.array([1.35, 1.26, 1.15], dtype=np.float32) + amb_lit + inner_bounce)
        + emit_lin * 1.65
    )
    # Filmic ACES-like gentle shoulder tonemap to sRGB
    recon_tm = recon_lin / (1.0 + recon_lin * 0.65)
    recon_srgb = np.power(np.clip(recon_tm, 0.0, 1.0), 1.0 / 2.2)
    return np.concatenate([recon_srgb, dp[:, :, 3:4]], axis=-1)


def _refine_from_existing_atlases(out_dir: Path):
    """Unpack existing 2K atlases into a temp work_dir and re-run speckle cleanup + optical flow + diagnostics."""
    import numpy as np
    from PIL import Image, ImageDraw

    manifest_path = out_dir / "bake_manifest.json"
    with open(manifest_path, "r", encoding="utf-8") as f:
        old_manifest = json.load(f)

    cols = int(old_manifest["cols"])
    rows = int(old_manifest["rows"])
    cell = int(old_manifest["cellSize"])
    frame_count = int(old_manifest["frameCount"])
    blender_meta = old_manifest["blenderBake"]

    work_dir = Path(tempfile.mkdtemp(prefix="v5_expl_refine_"))
    try:
        pos_dir = work_dir / "pos"
        neg_dir = work_dir / "neg"
        emit_dir = work_dir / "emit"
        beauty_dir = work_dir / "beauty"
        for d in (pos_dir, neg_dir, emit_dir, beauty_dir):
            d.mkdir(parents=True, exist_ok=True)

        with open(work_dir / "blender_meta.json", "w", encoding="utf-8") as f:
            json.dump(blender_meta, f, indent=2)

        for atlas_name, dst_dir in [
            ("atlas_6way_pos.png", pos_dir),
            ("atlas_6way_neg.png", neg_dir),
            ("atlas_emission.png", emit_dir),
        ]:
            arr = np.asarray(Image.open(out_dir / atlas_name).convert("RGBA"))
            for idx in range(frame_count):
                r, c = divmod(idx, cols)
                tile = arr[r * cell : (r + 1) * cell, c * cell : (c + 1) * cell, :]
                Image.fromarray(tile, mode="RGBA").save(dst_dir / f"f{idx + 1:03d}.png")

        # Synthesize 6-Way + Emission beauty frames for 16 preview frames + diagnostic frame
        for fr in sorted(set(PREVIEW_16_FRAMES + [DIAGNOSTIC_FRAME])):
            dp = _load_rgba_f32(pos_dir / f"f{fr:03d}.png")
            dn = _load_rgba_f32(neg_dir / f"f{fr:03d}.png")
            de = _load_rgba_f32(emit_dir / f"f{fr:03d}.png")
            b_rgba = _reconstruct_6way_beauty(dp, dn, de)
            Image.fromarray(np.clip(b_rgba * 255.0, 0, 255).astype(np.uint8), mode="RGBA").save(
                beauty_dir / f"f{fr:03d}.png"
            )

        _postprocess_and_pack(out_dir, work_dir, cols=cols, rows=rows, fast_check=False)
    finally:
        shutil.rmtree(work_dir, ignore_errors=True)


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

    parser = argparse.ArgumentParser(description="v5 Production 64f 8x8 2K 6-Way Explosion / Billow Smoke Baker")
    parser.add_argument("--blender", default=None, help="Path to blender.exe")
    parser.add_argument(
        "--preset",
        choices=VALID_PRESETS,
        default="hero_fireball",
        help="Simulation & shading preset: 'hero_fireball' (default) or 'billow_smoke'",
    )
    parser.add_argument(
        "--seed",
        type=int,
        default=None,
        help="Random seed driving Mantaflow emitters, turbulence & vortex fields (default: 0 for hero_fireball, 202612 for billow_smoke)",
    )
    parser.add_argument(
        "--out",
        default="_asset_inbox/v5_blender_bakes/dark_fantasy_explosion",
        help="Output directory",
    )
    parser.add_argument("--work-dir", default=None, help="Internal temp frame directory (passed to Blender worker)")
    parser.add_argument("--res", type=int, default=96, help="Mantaflow domain max resolution (default 96, noise x2 = 192)")
    parser.add_argument("--frames", type=int, default=64, help="Total frames (default 64 for 8x8)")
    parser.add_argument("--cell-size", type=int, default=256, help="Single cell size in px (default 256 -> 2048x2048)")
    parser.add_argument("--samples-6way", type=int, default=24, help="Cycles spp for 6-Way passes (with OIDN GPU)")
    parser.add_argument("--samples-emit", type=int, default=16, help="Cycles spp for Emission pass (no lights)")
    parser.add_argument("--fast-check", action="store_true", help="Quick 16f silhouette & framing test (res=56)")
    parser.add_argument(
        "--refine-existing-atlases",
        action="store_true",
        help="Re-run alpha speckle cleanup, optical flow, diagnostic sheet & manifest from existing 2K atlases",
    )
    args = parser.parse_args(argv)
    seed = DEFAULT_SEED_BY_PRESET[args.preset] if args.seed is None else int(args.seed)

    out_dir = Path(args.out).resolve()
    out_dir.mkdir(parents=True, exist_ok=True)

    if args.refine_existing_atlases and not IN_BLENDER:
        _refine_from_existing_atlases(out_dir)
        return

    if IN_BLENDER:
        work_dir = Path(args.work_dir).resolve()
        run_blender_worker(
            out_dir=out_dir,
            work_dir=work_dir,
            res=args.res,
            frame_end=args.frames,
            cell_size=args.cell_size,
            samples_6way=args.samples_6way,
            samples_emit=args.samples_emit,
            fast_check=args.fast_check,
            preset=args.preset,
            seed=seed,
        )
        return

    res = 56 if args.fast_check and args.res == 96 else args.res
    work_dir = Path(tempfile.mkdtemp(prefix=f"v5_{args.preset}_frames_"))
    blender_exe = _find_blender(args.blender)

    try:
        cmd = [
            blender_exe,
            "--background",
            "--factory-startup",
            "--python-exit-code",
            "1",
            "--python",
            str(Path(__file__).resolve()),
            "--",
            "--preset",
            str(args.preset),
            "--seed",
            str(seed),
            "--out",
            str(out_dir),
            "--work-dir",
            str(work_dir),
            "--res",
            str(res),
            "--frames",
            str(args.frames),
            "--cell-size",
            str(args.cell_size),
            "--samples-6way",
            str(args.samples_6way),
            "--samples-emit",
            str(args.samples_emit),
        ]
        if args.fast_check:
            cmd.append("--fast-check")

        print(
            f"[orchestrator] Launching Blender 5.3 headless "
            f"({'FAST-CHECK' if args.fast_check else 'PRODUCTION'} preset={args.preset} seed={seed} res={res}):"
        )
        print("  " + " ".join(cmd))
        t0 = time.perf_counter()
        proc = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace")
        elapsed = time.perf_counter() - t0
        print(f"[orchestrator] Blender finished (exit={proc.returncode}) in {elapsed:.1f}s")
        for line in proc.stdout.splitlines():
            if line.startswith("[bake]"):
                print(line)
        if proc.returncode != 0:
            print("=== STDOUT (tail) ===\n", proc.stdout[-4000:])
            print("=== STDERR (tail) ===\n", proc.stderr[-4000:])
            sys.exit(proc.returncode)

        _postprocess_and_pack(out_dir, work_dir, cols=8, rows=8, fast_check=args.fast_check)
    finally:
        # Always clean temporary per-frame renders so only final atlases + previews remain
        shutil.rmtree(work_dir, ignore_errors=True)
        print(f"[orchestrator] Cleaned temporary single-frame directory: {work_dir}")


if __name__ == "__main__":
    main()
