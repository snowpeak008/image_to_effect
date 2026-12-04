#!/usr/bin/env python3
"""OpenVFX v3 Style Design Director (Layer 1 Intent -> Layer 2 Style-Native .vfxbundle).

Translates a style-neutral Layer 1 semantic design intent (`vfx_intent.v1.json`)
into structurally redesigned, art-style-native Layer 2 OpenVFX v1.0 `.vfxbundle`
packages (`vfx_spec.v1.json` + meshes/*.obj + textures/*.png + design_rationale.md).

Anti-Reskinning Principle:
Each target art style (`anime_cel`, `ink_wash`, `cyber_glitch`, `dark_fantasy`)
is built by an independent structural builder with its own silhouette meshes,
shader contract topology, timing beats, physics parameters, render modes,
hero textures, and impact frame choreography — never by recoloring a single
shared template.

Zero heavy dependencies: Python standard library + NumPy only.
"""

from __future__ import annotations

import argparse
import json
import math
import shutil
import struct
import sys
import zlib
from pathlib import Path
from typing import Any, Callable, Dict, List, Optional, Sequence, Tuple

import numpy as np

if __package__ in (None, ""):
    sys.path.insert(0, str(Path(__file__).resolve().parent.parent))

from vfxpkg.bundle_validator import validate_against_schema, validate_bundle

INTENT_SCHEMA_VERSION = "openvfx.intent.v1"
SPEC_SCHEMA_VERSION = "openvfx.spec/1.0"
DEFAULT_INTENT_SCHEMA_REL = Path("docs") / "schemas" / "vfx_intent.v1.schema.json"

DIRECTOR_STYLES: Tuple[str, ...] = (
    "anime_cel",
    "ink_wash",
    "cyber_glitch",
    "dark_fantasy",
)

STYLE_ALIASES: Dict[str, str] = {
    "anime_cel": "anime_cel",
    "ink_wash": "ink_wash",
    "cyber_glitch": "cyber_glitch",
    "dark_fantasy": "dark_fantasy",
    "stylized_pbr": "dark_fantasy",
}

STYLE_TO_SPEC_PROFILE: Dict[str, str] = {
    "anime_cel": "anime_cel",
    "ink_wash": "ink_wash",
    "cyber_glitch": "cyber_glitch",
    "dark_fantasy": "stylized_pbr",
}

ELEMENT_TO_LUT: Dict[str, str] = {
    "fire": "lut_fire.png",
    "ice": "lut_ice.png",
    "lightning": "lut_lightning.png",
    "cyber": "lut_lightning.png",
    "ink": "lut_shadow.png",
    "arcane": "lut_shadow.png",
    "earth": "lut_fire.png",
}

ARCHETYPE_TO_CATEGORY: Dict[str, str] = {
    "burst_explosion": "burst",
    "melee_slash": "slash",
    "aura_field": "aura",
    "projectile": "projectile",
    "ground_impact": "impact",
}

# Locked asset catalog (aligned with parallel mesh & hero-texture pipelines + verified proc-textures)
LOCKED_NEW_MESHES = {
    "vfx_cyber_octa_cage.obj",
    "vfx_cyber_voxel_shard.obj",
    "vfx_cyber_laser_beam.obj",
    "vfx_cyber_hex_ring.obj",
    "vfx_ink_splash_fan.obj",
    "vfx_ink_brush_wave.obj",
    "vfx_cel_impact_spikes.obj",
    "vfx_fantasy_blast_crown.obj",
}

EXISTING_MESHES = {
    "vfx_cel_cloud_sphere.obj",
    "vfx_cel_cloud_cluster.obj",
    "vfx_ink_swept_ribbon.obj",
    "vfx_spiral_vortex_shell.obj",
    "vfx_shattered_rock_chunk.obj",
    "vfx_polar_shock_disc.obj",
}

LOCKED_HERO_TEXTURES = {
    "style_ink_splatter_burst.png",
    "style_cel_comic_spikes.png",
    "style_ink_brush_slash.png",
    "style_cel_burst_ring.png",
    "style_ground_cracks_decal.png",
    "style_cyber_hex_grid.png",
}

# Exact verified filenames inside _asset_inbox/proc-textures/ (luts/, masks/, seamless/)
VERIFIED_PROC_TEXTURES = {
    "lut_fire.png",
    "lut_holy.png",
    "lut_ice.png",
    "lut_lightning.png",
    "lut_poison.png",
    "lut_shadow.png",
    "dissolve_crystalline_ice.png",
    "dissolve_organic_fire.png",
    "mask_radial_sharp_core.png",
    "mask_radial_soft_glow.png",
    "mask_shockwave_ring.png",
    "mask_trail_taper.png",
    "distort_rg_turbulence.png",
    "noise_curl_turbulence.png",
    "noise_fbm_cloud.png",
    "noise_streak_vertical.png",
    "noise_voronoi_cells.png",
    "noise_voronoi_cracks.png",
    "noise_warped_flame.png",
}


def find_repo_root() -> Path:
    return Path(__file__).resolve().parent.parent.parent


def find_default_intent_schema() -> Path:
    return find_repo_root() / DEFAULT_INTENT_SCHEMA_REL


def normalize_style(style: str) -> str:
    key = style.strip().lower()
    if key not in STYLE_ALIASES:
        raise ValueError(
            f"Unsupported style {style!r}. Expected one of {DIRECTOR_STYLES} (or 'stylized_pbr' alias)."
        )
    return STYLE_ALIASES[key]


def _round_num(val: float, digits: int = 4) -> float:
    return round(float(val), digits)


def _clamp(val: float, lo: float, hi: float) -> float:
    return max(lo, min(hi, float(val)))


def _stem_id(filename: str) -> str:
    return Path(filename).stem


def validate_intent(
    intent: Dict[str, Any],
    schema_path: Optional[Path] = None,
) -> List[str]:
    """Validate a Layer 1 intent dict against vfx_intent.v1.schema.json + semantic rules."""
    s_path = Path(schema_path).resolve() if schema_path else find_default_intent_schema()
    schema = json.loads(s_path.read_text(encoding="utf-8"))
    errors = validate_against_schema(intent, schema)
    if not isinstance(intent, dict):
        return errors

    gp = intent.get("gameplay", {})
    beats = intent.get("beats", {})
    if isinstance(gp, dict):
        dur = gp.get("duration")
        peak = gp.get("peakTime")
        if isinstance(dur, (int, float)) and isinstance(peak, (int, float)) and peak > dur:
            errors.append(f"$.gameplay.peakTime ({peak}) exceeds gameplay.duration ({dur})")
        if isinstance(beats, dict):
            imp = beats.get("impact", {})
            if isinstance(imp, dict):
                imp_t = imp.get("time")
                if isinstance(dur, (int, float)) and isinstance(imp_t, (int, float)) and imp_t > dur:
                    errors.append(f"$.beats.impact.time ({imp_t}) exceeds gameplay.duration ({dur})")
    return errors


# ---------------------------------------------------------------------------
# Helpers for building schema-valid OpenVFX v1.0 structures
# ---------------------------------------------------------------------------

def _mesh_entry(
    filename: str,
    *,
    uv_convention: str = "standard",
    has_vertex_color_fade: bool = True,
    notes: str = "",
) -> Dict[str, Any]:
    entry: Dict[str, Any] = {
        "id": _stem_id(filename),
        "path": f"meshes/{filename}",
        "format": "obj",
        "coordSpace": "rhs_y_up",
        "uvConvention": uv_convention,
        "hasVertexColorFade": has_vertex_color_fade,
    }
    if notes:
        entry["notes"] = notes
    return entry


def _tex_entry(
    filename: str,
    role: str,
    *,
    color_space: Optional[str] = None,
    wrap: Optional[str] = None,
    mipmaps: Optional[bool] = None,
    alpha_is_transparency: Optional[bool] = None,
    lut_row_count: Optional[int] = None,
    notes: str = "",
) -> Dict[str, Any]:
    if color_space is None:
        color_space = "linear" if role in ("noise", "flow", "dissolve", "distort", "mask", "normal") else "sRGB"
    if wrap is None:
        wrap = "clamp" if role in ("lut", "mask", "decal", "sprite") else "repeat"
    entry: Dict[str, Any] = {
        "id": _stem_id(filename),
        "path": f"textures/{filename}",
        "role": role,
        "colorSpace": color_space,
        "wrap": wrap,
    }
    if role == "lut":
        entry["mipmaps"] = False if mipmaps is None else mipmaps
        entry["lutRowCount"] = 4 if lut_row_count is None else lut_row_count
    elif mipmaps is not None:
        entry["mipmaps"] = mipmaps
    if alpha_is_transparency is not None:
        entry["alphaIsTransparency"] = alpha_is_transparency
    if notes:
        entry["notes"] = notes
    return entry


def _palette_pick(
    intent: Dict[str, Any],
    slot: str,
    default: List[float],
) -> List[float]:
    override = intent.get("thematic", {}).get("paletteOverride")
    if isinstance(override, dict) and slot in override:
        return [float(c) for c in override[slot]]
    return list(default)


def _lighting_modes(target_env: str) -> List[str]:
    if target_env == "daylight":
        return ["daylight", "neutral_gray"]
    if target_env == "darkroom":
        return ["dark_studio", "neutral_gray"]
    return ["daylight", "neutral_gray", "dark_studio"]


def _build_rationale_markdown(
    spec: Dict[str, Any],
    intent: Dict[str, Any],
    style: str,
    rationale: Dict[str, Any],
) -> str:
    mesh_ids = [m["id"] for m in spec["assets"]["meshes"]]
    tex_ids = [t["id"] for t in spec["assets"]["textures"]]
    contracts = sorted({m["shaderContract"] for m in spec["materials"]})
    layer_lines = []
    unity_overrides = spec.get("engineHints", {}).get("unity", {}).get("layerRenderOverrides", {})
    for lyr in spec["layers"]:
        lid = lyr["id"]
        role = lyr["role"]
        mesh = lyr.get("meshId", "-")
        mat = lyr.get("materialId", "-")
        delay = lyr["timing"]["delay"]
        grav = lyr.get("motion", {}).get("gravity", "-")
        rmode = unity_overrides.get(lid, {}).get("renderMode", role)
        layer_lines.append(
            f"| `{lid}` | `{role}` | `{rmode}` | `{mesh}` | `{mat}` | `{delay}`s | `{grav}` |"
        )

    impact_cfg = spec.get("engineHints", {}).get("unity", {}).get("impactFrame", {})
    anti_patterns = "\n".join(f"- {item}" for item in rationale.get("forbiddenAntiPatterns", []))
    why_not_reskin = "\n".join(f"- {item}" for item in rationale.get("whyNotReskin", []))

    return (
        f"# OpenVFX Style Design Rationale: `{spec['id']}`\n\n"
        f"- **Source Layer 1 Intent**: `{intent['intentId']}` (`archetype={intent['archetype']}`, "
        f"`radius={intent['gameplay']['radius']}m`, `duration={intent['gameplay']['duration']}s`, "
        f"`peakTime={intent['gameplay']['peakTime']}s`, `element={intent['thematic']['element']}`)\n"
        f"- **Target Art Style**: `{style}` (compiled OpenVFX v1.0 `styleProfile`: `{spec['styleProfile']}`)\n"
        f"- **Design Thesis**: {rationale.get('thesis', '')}\n\n"
        f"## Why This Is Structural Redesign (Not Re-skinning)\n\n"
        f"{why_not_reskin}\n\n"
        f"## Structural Topology & Layer Breakdown ({len(spec['layers'])} Layers)\n\n"
        f"| Layer ID | OpenVFX Role | Render Mode | Mesh | Material | Start Delay | Gravity |\n"
        f"| :--- | :--- | :--- | :--- | :--- | :---: | :---: |\n"
        + "\n".join(layer_lines)
        + "\n\n"
        f"## Locked Asset & Shader Contract Signature\n\n"
        f"- **Meshes ({len(mesh_ids)})**: {', '.join(f'`{m}`' for m in mesh_ids)}\n"
        f"- **Shader Contracts ({len(contracts)})**: {', '.join(f'`{c}`' for c in contracts)}\n"
        f"- **Textures ({len(tex_ids)})**: {', '.join(f'`{t}`' for t in tex_ids)}\n"
        f"- **Impact Frame Choreography**: `{json.dumps(impact_cfg, ensure_ascii=False)}`\n\n"
        f"## Enforced Anti-Patterns (Strictly Forbidden)\n\n"
        f"{anti_patterns}\n"
    )


def _assemble_spec(
    *,
    intent: Dict[str, Any],
    style: str,
    display_suffix: str,
    duration: float,
    peak_time: float,
    meshes: List[Dict[str, Any]],
    textures: List[Dict[str, Any]],
    materials: List[Dict[str, Any]],
    layers: List[Dict[str, Any]],
    impact_frame: Dict[str, Any],
    layer_render_overrides: Dict[str, Dict[str, Any]],
    rationale: Dict[str, Any],
    unreal_template: str,
    godot_node: str,
) -> Tuple[Dict[str, Any], str]:
    spec_profile = STYLE_TO_SPEC_PROFILE[style]
    archetype = intent["archetype"]
    intent_id = intent["intentId"]
    radius = float(intent["gameplay"]["radius"])
    height = float(intent["gameplay"]["height"])
    target_env = intent["targetEnvironment"]
    dim_upper = "2D" if intent["dimension"] == "2d" else "3D"
    effect_id = f"designed_{archetype}_{style}"

    mesh_ids = [m["id"] for m in meshes]
    shader_contracts = sorted({m["shaderContract"] for m in materials})
    gravities = sorted(
        {
            _round_num(lyr["motion"]["gravity"], 3)
            for lyr in layers
            if isinstance(lyr.get("motion"), dict) and "gravity" in lyr["motion"]
        }
    )
    delays = sorted({_round_num(lyr["timing"]["delay"], 3) for lyr in layers})
    render_modes = sorted({v.get("renderMode", "") for v in layer_render_overrides.values() if v.get("renderMode")})

    peak_clamped = _round_num(min(peak_time, duration), 4)
    cam_dist = _round_num(max(5.5, radius * 2.4), 3)
    cam_height = _round_num(max(2.2, height * 0.95), 3)

    spec: Dict[str, Any] = {
        "schemaVersion": SPEC_SCHEMA_VERSION,
        "id": effect_id,
        "displayName": f"{intent['displayName']} [{display_suffix}]",
        "dimension": dim_upper,
        "category": ARCHETYPE_TO_CATEGORY[archetype],
        "styleProfile": spec_profile,
        "supportedStyles": [spec_profile],
        "timing": {
            "duration": _round_num(duration, 4),
            "loop": bool(intent["gameplay"]["looping"]),
            "warmup": 0.0,
            "peakTime": peak_clamped,
        },
        "assets": {
            "meshes": meshes,
            "textures": textures,
        },
        "materials": materials,
        "layers": layers,
        "engineHints": {
            "unity": {
                "renderPipeline": "URP17",
                "shaderMapOverride": {},
                "useVfxGraph": False,
                "impactFrame": impact_frame,
                "layerRenderOverrides": layer_render_overrides,
            },
            "unreal": {
                "niagaraTemplate": unreal_template,
                "materialDomain": "Surface",
                "shadingModel": "Unlit",
            },
            "godot": {
                "nodeType": godot_node,
                "shaderType": "spatial",
            },
        },
        "pipeline": {
            "assetGenerators": [
                "tools/vfxpkg/style_director.py",
                "tools/vfxpkg/mesh_sculptor.py",
                "tools/texgen/",
            ],
            "capture": {
                "times": [
                    _round_num(max(0.0, peak_clamped * 0.4), 3),
                    peak_clamped,
                    _round_num(min(duration, peak_clamped + duration * 0.22), 3),
                    _round_num(min(duration, duration * 0.65), 3),
                ],
                "cameraPos": [0.0, cam_height, cam_dist],
                "cameraTarget": [0.0, _round_num(height * 0.35, 3), 0.0],
                "lightingModes": _lighting_modes(target_env),
            },
            "qaChecklist": [
                "0 Errors and 0 Warnings in tools/vfxpkg/bundle_validator.py",
                f"Enforce {style} design grammar and anti-reskin topology rules",
                f"Verify silhouette legibility under targetEnvironment={target_env}",
            ],
        },
        "metadata": {
            "author": "OpenVFX Style Design Director",
            "license": "CC0-1.0",
            "tags": [archetype, style, spec_profile, intent["thematic"]["element"], "style_directed"],
            "notes": rationale.get("thesis", ""),
            "designMetadata": {
                "intentId": intent_id,
                "intentSchemaVersion": INTENT_SCHEMA_VERSION,
                "archetype": archetype,
                "targetStyle": style,
                "compiledStyleProfile": spec_profile,
                "gameplayRadius": radius,
                "gameplayHeight": height,
                "element": intent["thematic"]["element"],
                "aggression": float(intent["thematic"]["aggression"]),
                "antiReskinSignature": {
                    "meshIds": sorted(mesh_ids),
                    "shaderContracts": shader_contracts,
                    "layerCount": len(layers),
                    "layerRoles": [lyr["role"] for lyr in layers],
                    "gravityProfile": gravities,
                    "delayProfile": delays,
                    "renderModes": render_modes,
                    "impactFrameStyle": impact_frame.get("style", "None"),
                },
            },
            "designRationale": rationale,
        },
    }
    rationale_md = _build_rationale_markdown(spec, intent, style, rationale)
    return spec, rationale_md


# ===========================================================================
# ARCHETYPE 1: burst_explosion — 4 Independent Style Builders
# ===========================================================================

def build_burst_explosion_anime_cel(intent: Dict[str, Any]) -> Tuple[Dict[str, Any], str]:
    """Anime Cel Burst Explosion: pinch anticipation -> 3D manga spikes + thick-outlined cel cloud clusters + comic burst ring."""
    gp = intent["gameplay"]
    beats = intent["beats"]
    radius = float(gp["radius"])
    height = float(gp["height"])
    dur = max(1.1, float(gp["duration"]))
    r_scale = radius / 3.0
    h_scale = height / 2.8
    agg = float(intent["thematic"]["aggression"])
    lut_file = ELEMENT_TO_LUT.get(intent["thematic"]["element"], "lut_fire.png")

    anticipation_dur = _clamp(beats["anticipation"]["duration"], 0.04, 0.08)
    impact_t = _round_num(max(anticipation_dur, float(beats["impact"]["time"]) * 0.65), 4)
    allow_if = bool(beats["impact"]["allowImpactFrame"])
    imp_intensity = float(beats["impact"]["intensity"])

    hi_col = _palette_pick(intent, "primary", [2.40, 1.90, 0.58, 1.0])
    mid_col = _palette_pick(intent, "secondary", [2.10, 0.34, 0.04, 1.0])
    acc_col = _palette_pick(intent, "accent", [1.0, 0.64, 0.08, 1.0])
    outline_col = _palette_pick(intent, "darkOutline", [0.05, 0.012, 0.042, 1.0])

    meshes = [
        _mesh_entry("vfx_cel_impact_spikes.obj", uv_convention="spherical", notes="3D manga star impact spikes"),
        _mesh_entry("vfx_cel_cloud_cluster.obj", uv_convention="spherical", notes="Primary hard-edged cel volume cloud cluster"),
        _mesh_entry("vfx_cel_cloud_sphere.obj", uv_convention="spherical", notes="Secondary cel smoke puff spheres"),
        _mesh_entry("vfx_polar_shock_disc.obj", uv_convention="polar", notes="Hard-edged comic shockwave ring disc"),
    ]
    textures = [
        _tex_entry("style_cel_comic_spikes.png", "main", color_space="sRGB", wrap="clamp", alpha_is_transparency=True),
        _tex_entry("style_cel_burst_ring.png", "main", color_space="sRGB", wrap="clamp", alpha_is_transparency=True),
        _tex_entry("noise_fbm_cloud.png", "noise", color_space="linear", wrap="repeat"),
        _tex_entry("noise_warped_flame.png", "noise", color_space="linear", wrap="repeat"),
        _tex_entry("dissolve_organic_fire.png", "dissolve", color_space="linear", wrap="repeat"),
        _tex_entry("mask_radial_sharp_core.png", "mask", color_space="linear", wrap="clamp"),
    ]

    materials = [
        {
            "id": "mat_cel_impact_spikes",
            "shaderContract": "cel_mesh_explosion",
            "blendMode": "alpha",
            "cullMode": "back",
            "colorTint": acc_col,
            "emissionIntensity": _round_num(1.35 + agg * 0.25, 3),
            "useCustomStreams": True,
            "textures": {
                "main": "noise_warped_flame",
                "dissolve": "noise_fbm_cloud",
            },
            "params": {
                "celBands": 3,
                "bandSharpness": 0.016,
                "shadowThreshold": 0.28,
                "highlightThreshold": 0.62,
                "lightToViewBlend": 0.45,
                "mainLightTint": 0.12,
                "highlightColor": hi_col,
                "midColor": [2.2, 0.92, 0.14, 1.0],
                "shadowColor": [0.55, 0.12, 0.14, 1.0],
                "rimOutlineColor": outline_col,
                "rimPower": 2.3,
                "rimThreshold": 0.56,
                "rimSharpness": 0.022,
                "rimStrength": 0.96,
                "useVertexDisp": False,
                "dissolveSoftness": 0.015,
                "edgeWidth": 0.07,
                "edgeColor": [3.4, 1.85, 0.35, 1.0],
                "dissolveTilingOffset": [0.75, 0.75, 0.0, 0.0],
                "zWrite": True,
                "renderQueue": 3012,
            },
        },
        {
            "id": "mat_cel_cloud_body",
            "shaderContract": "cel_mesh_explosion",
            "blendMode": "alpha",
            "cullMode": "back",
            "colorTint": mid_col,
            "emissionIntensity": _round_num(1.12 + agg * 0.12, 3),
            "useCustomStreams": True,
            "textures": {
                "main": "noise_fbm_cloud",
                "disp": "noise_fbm_cloud",
                "dissolve": "noise_fbm_cloud",
            },
            "params": {
                "celBands": 3,
                "bandSharpness": 0.018,
                "shadowThreshold": 0.38,
                "highlightThreshold": 0.78,
                "lightToViewBlend": 0.36,
                "mainLightTint": 0.14,
                "highlightColor": hi_col,
                "midColor": mid_col,
                "shadowColor": [0.34, 0.04, 0.12, 1.0],
                "detailShadeStrength": 0.24,
                "dispShadeInfluence": 0.28,
                "rimOutlineColor": outline_col,
                "rimPower": 2.35,
                "rimThreshold": 0.54,
                "rimSharpness": 0.022,
                "rimStrength": 0.98,
                "useVertexDisp": True,
                "vertexDispAmp": 0.12,
                "vertexDispFreq": 4.2,
                "vertexDispSpeed": 3.2,
                "dissolveSoftness": 0.015,
                "edgeWidth": 0.085,
                "edgeColor": [3.6, 1.25, 0.15, 1.0],
                "dissolveTilingOffset": [0.65, 0.65, 0.0, 0.0],
                "zWrite": True,
                "renderQueue": 3010,
            },
        },
        {
            "id": "mat_cel_smoke_puffs",
            "shaderContract": "cel_mesh_explosion",
            "blendMode": "alpha_clip",
            "cullMode": "back",
            "colorTint": [0.62, 0.64, 0.72, 1.0],
            "emissionIntensity": 0.96,
            "useCustomStreams": True,
            "textures": {
                "main": "noise_fbm_cloud",
                "disp": "noise_fbm_cloud",
                "dissolve": "noise_fbm_cloud",
            },
            "params": {
                "celBands": 3,
                "bandSharpness": 0.018,
                "shadowThreshold": 0.42,
                "highlightThreshold": 0.76,
                "lightToViewBlend": 0.20,
                "mainLightTint": 0.20,
                "highlightColor": [0.96, 0.92, 0.86, 1.0],
                "midColor": [0.56, 0.58, 0.66, 1.0],
                "shadowColor": [0.19, 0.20, 0.28, 1.0],
                "detailShadeStrength": 0.16,
                "dispShadeInfluence": 0.20,
                "rimOutlineColor": [0.06, 0.065, 0.12, 1.0],
                "rimPower": 2.4,
                "rimThreshold": 0.56,
                "rimSharpness": 0.022,
                "rimStrength": 0.95,
                "useVertexDisp": True,
                "vertexDispAmp": 0.14,
                "vertexDispFreq": 3.4,
                "vertexDispSpeed": 1.8,
                "dissolveSoftness": 0.014,
                "edgeWidth": 0.0,
                "alphaClip": True,
                "alphaCutoff": 0.45,
                "dissolveTilingOffset": [0.58, 0.58, 0.0, 0.0],
                "zWrite": True,
                "renderQueue": 3005,
            },
        },
        {
            "id": "mat_cel_burst_ring",
            "shaderContract": "flow_dissolve",
            "blendMode": "alpha",
            "cullMode": "off",
            "colorTint": [1.0, 0.44, 0.04, 1.0],
            "emissionIntensity": 1.38,
            "useCustomStreams": True,
            "textures": {
                "main": "style_cel_burst_ring",
                "dissolve": "dissolve_organic_fire",
            },
            "params": {
                "useMainRAsAlpha": 0.0,
                "dissolveSoftness": 0.018,
                "edgeWidth": 0.065,
                "edgeColor": outline_col,
                "mainScroll": [0.0, 0.0, 0.0, 0.0],
                "dissolveScroll": [0.0, 0.0, 0.0, 0.0],
                "renderQueue": 3008,
            },
        },
        {
            "id": "mat_cel_comic_sparks",
            "shaderContract": "flow_dissolve",
            "blendMode": "alpha",
            "cullMode": "off",
            "colorTint": [1.0, 0.78, 0.14, 1.0],
            "emissionIntensity": 2.2,
            "useCustomStreams": True,
            "textures": {
                "main": "style_cel_comic_spikes",
                "dissolve": "mask_radial_sharp_core",
            },
            "params": {
                "useMainRAsAlpha": 0.0,
                "mainScroll": [0.0, 0.0, 0.0, 0.0],
                "dissolveScroll": [0.0, 0.0, 0.0, 0.0],
                "dissolveSoftness": 0.015,
                "edgeWidth": 0.05,
                "edgeColor": outline_col,
                "renderQueue": 3016,
            },
        },
    ]

    layers = [
        {
            "id": "cel_anticipation_pinch",
            "role": "mesh_emitter",
            "meshId": "vfx_cel_impact_spikes",
            "materialId": "mat_cel_impact_spikes",
            "transform": {"position": [0.0, _round_num(0.95 * h_scale), 0.0], "rotationEuler": [0.0, 0.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": 0.0, "lifetime": anticipation_dur, "duration": _round_num(anticipation_dur + 0.04)},
            "emission": {"burstCount": 1, "rateOverTime": 0.0, "maxParticles": 4},
            "motion": {
                "speed": 0.0,
                "gravity": 0.0,
                "angularVelocity": 240.0,
                "startSize": _round_num(0.95 * r_scale),
                "shape": "point",
                "simulationSpace": "local",
                "alignment": "local",
            },
            "curves": {
                "scaleOverLifetime": [[0.0, 1.15], [0.72, 0.28], [1.0, 0.05]],
                "dissolveOverLifetime": [[0.0, 0.0], [1.0, 0.05]],
            },
        },
        {
            "id": "cel_impact_star_core",
            "role": "mesh_emitter",
            "meshId": "vfx_cel_impact_spikes",
            "materialId": "mat_cel_impact_spikes",
            "transform": {"position": [0.0, _round_num(1.05 * h_scale), 0.0], "rotationEuler": [12.0, 22.0, -8.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": impact_t, "lifetime": _round_num(dur * 0.36), "duration": _round_num(dur * 0.50)},
            "emission": {"burstCount": 2, "rateOverTime": 0.0, "maxParticles": 6},
            "motion": {
                "speed": 0.0,
                "gravity": 0.0,
                "angularVelocity": [-75.0, 75.0],
                "startSize": [_round_num(1.52 * r_scale), _round_num(1.78 * r_scale)],
                "startRotation": [0.0, 180.0],
                "shape": "point",
                "simulationSpace": "local",
                "alignment": "local",
            },
            "curves": {
                "scaleOverLifetime": [[0.0, 0.16], [0.16, 1.32], [0.42, 1.08], [0.82, 0.96], [1.0, 0.0]],
                "dissolveOverLifetime": [[0.0, 0.0], [0.58, 0.04], [1.0, 1.0]],
            },
        },
        {
            "id": "cel_cloud_cluster_body",
            "role": "mesh_emitter",
            "meshId": "vfx_cel_cloud_cluster",
            "materialId": "mat_cel_cloud_body",
            "transform": {"position": [0.0, _round_num(0.88 * h_scale), 0.0], "rotationEuler": [0.0, 0.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": impact_t, "lifetime": [_round_num(dur * 0.56), _round_num(dur * 0.78)], "duration": dur},
            "emission": {"burstCount": 7, "rateOverTime": 0.0, "maxParticles": 16},
            "motion": {
                "speed": [_round_num(1.6 * r_scale), _round_num(3.1 * r_scale)],
                "gravity": -0.22,
                "drag": 4.2,
                "angularVelocity": [-65.0, 65.0],
                "startSize": [_round_num(0.56 * r_scale), _round_num(0.84 * r_scale)],
                "startRotation": [0.0, 360.0],
                "shape": "hemisphere",
                "shapeRadius": _round_num(0.26 * r_scale),
                "simulationSpace": "local",
                "alignment": "local",
            },
            "curves": {
                "scaleOverLifetime": [[0.0, 0.18], [0.14, 1.24], [0.28, 1.05], [0.76, 0.98], [1.0, 0.38]],
                "dissolveOverLifetime": [[0.0, 0.0], [0.48, 0.04], [0.76, 0.48], [1.0, 1.0]],
            },
        },
        {
            "id": "cel_outer_puffs",
            "role": "mesh_emitter",
            "meshId": "vfx_cel_cloud_sphere",
            "materialId": "mat_cel_smoke_puffs",
            "transform": {"position": [0.0, _round_num(0.65 * h_scale), 0.0], "rotationEuler": [0.0, 0.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": _round_num(impact_t + 0.03), "lifetime": [_round_num(dur * 0.72), _round_num(dur * 0.96)], "duration": dur},
            "emission": {"burstCount": 11, "rateOverTime": 0.0, "maxParticles": 24},
            "motion": {
                "speed": [_round_num(2.4 * r_scale), _round_num(4.4 * r_scale)],
                "gravity": -0.18,
                "drag": 4.4,
                "angularVelocity": [-85.0, 85.0],
                "startSize": [_round_num(0.36 * r_scale), _round_num(0.58 * r_scale)],
                "startRotation": [0.0, 360.0],
                "shape": "hemisphere",
                "shapeRadius": _round_num(0.45 * r_scale),
                "simulationSpace": "local",
                "alignment": "local",
            },
            "curves": {
                "scaleOverLifetime": [[0.0, 0.22], [0.16, 1.18], [0.70, 0.95], [1.0, 0.30]],
                "dissolveOverLifetime": [[0.0, 0.0], [0.48, 0.12], [0.80, 0.56], [1.0, 1.0]],
            },
        },
        {
            "id": "cel_comic_burst_ring",
            "role": "mesh_emitter",
            "meshId": "vfx_polar_shock_disc",
            "materialId": "mat_cel_burst_ring",
            "transform": {"position": [0.0, 0.08, 0.0], "rotationEuler": [0.0, 0.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": impact_t, "lifetime": _round_num(dur * 0.42), "duration": _round_num(dur * 0.55)},
            "emission": {"burstCount": 1, "rateOverTime": 0.0, "maxParticles": 4},
            "motion": {
                "speed": 0.0,
                "gravity": 0.0,
                "angularVelocity": 28.0,
                "startSize": _round_num(1.24 * r_scale),
                "shape": "point",
                "simulationSpace": "local",
                "alignment": "local",
            },
            "curves": {
                "scaleOverLifetime": [[0.0, 0.28], [0.18, 1.08], [0.65, 1.24], [1.0, 1.32]],
                "dissolveOverLifetime": [[0.0, 0.0], [0.52, 0.10], [1.0, 1.0]],
            },
        },
        {
            "id": "cel_speedline_sparks",
            "role": "billboard_emitter",
            "materialId": "mat_cel_comic_sparks",
            "transform": {"position": [0.0, _round_num(0.95 * h_scale), 0.0], "rotationEuler": [0.0, 0.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": impact_t, "lifetime": [_round_num(dur * 0.28), _round_num(dur * 0.48)], "duration": _round_num(dur * 0.60)},
            "emission": {"burstCount": 18, "rateOverTime": 0.0, "maxParticles": 36},
            "motion": {
                "speed": [_round_num(4.8 * r_scale), _round_num(8.5 * r_scale)],
                "gravity": -0.08,
                "drag": 3.4,
                "startSize": [_round_num(0.22 * r_scale), _round_num(0.42 * r_scale)],
                "shape": "sphere",
                "shapeRadius": _round_num(0.32 * r_scale),
                "simulationSpace": "local",
                "alignment": "velocity",
            },
            "curves": {
                "scaleOverLifetime": [[0.0, 1.15], [0.40, 0.95], [1.0, 0.0]],
                "alphaOverLifetime": [[0.0, 1.0], [0.72, 1.0], [1.0, 0.0]],
            },
        },
        {
            "id": "cel_flash_light",
            "role": "point_light",
            "transform": {"position": [0.0, _round_num(1.1 * h_scale), 0.0], "rotationEuler": [0.0, 0.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": impact_t, "lifetime": 0.28},
            "light": {
                "color": acc_col,
                "intensity": _round_num(5.5 * imp_intensity, 3),
                "range": _round_num(radius * 2.8, 3),
                "intensityOverLifetime": [[0.0, 1.0], [0.22, 0.85], [1.0, 0.0]],
            },
        },
    ]

    impact_frame = {
        "enabled": allow_if,
        "style": "InvertedMonoFlash",
        "triggerDelay": impact_t,
        "flashDuration": 0.07,
        "flashIntensity": _round_num(0.78 * imp_intensity, 3),
        "shakeAmplitude": _round_num(0.08 * imp_intensity, 3),
        "shakeDuration": 0.14,
    }
    layer_overrides = {
        "cel_anticipation_pinch": {"renderMode": "mesh", "renderAlignment": "local", "rotationAxes": "y", "startDelay": 0.0, "gravityModifier": 0.0},
        "cel_impact_star_core": {"renderMode": "mesh", "renderAlignment": "local", "rotationAxes": "y", "startDelay": impact_t, "gravityModifier": 0.0},
        "cel_cloud_cluster_body": {"renderMode": "mesh", "renderAlignment": "local", "rotationAxes": "xyz", "startDelay": impact_t, "gravityModifier": -0.22},
        "cel_outer_puffs": {"renderMode": "mesh", "renderAlignment": "local", "rotationAxes": "xyz", "startDelay": _round_num(impact_t + 0.03), "gravityModifier": -0.18},
        "cel_comic_burst_ring": {"renderMode": "mesh", "renderAlignment": "local", "rotationAxes": "y", "startDelay": impact_t, "gravityModifier": 0.0},
        "cel_speedline_sparks": {"renderMode": "stretched_billboard", "renderAlignment": "velocity", "stretchedLengthScale": 2.4, "stretchedVelocityScale": 0.14, "startDelay": impact_t, "gravityModifier": -0.08},
    }
    rationale = {
        "thesis": "Anime cel-shaded explosion designed around manga pinch-anticipation, 3D star-spike hit frame, hard-outlined stepped volume cloud clusters, and snap-overshoot circular erosion.",
        "whyNotReskin": [
            "Dedicated 0.00~0.06s anticipation pinch layer (vfx_cel_impact_spikes) compresses before detonation, unlike realistic or cyber instant triggers.",
            "3-band stepped cel_mesh_explosion shader with 0.068~0.072 dark ink-violet rim outline ensures razor-sharp daytime readability without soft smoky gradients.",
            "High drag (3.2~3.6) + slight upward buoyancy (-0.35) freezes cel cloud volumes in mid-air like hand-drawn sakuga keyframes.",
            "InvertedMonoFlash 2-beat monochrome impact frame accentuates manga graphic punch.",
        ],
        "forbiddenAntiPatterns": [
            "No soft low-contrast translucent smoke plumes (dissolveSoftness strictly <= 0.025).",
            "No slow linear expansion/fade curves (must snap-overshoot to 1.32x and hard-cut erode).",
            "No realistic ground crater decal or cyber scanlines.",
        ],
    }

    return _assemble_spec(
        intent=intent,
        style="anime_cel",
        display_suffix="Anime Cel",
        duration=dur,
        peak_time=max(impact_t + 0.04, float(gp["peakTime"])),
        meshes=meshes,
        textures=textures,
        materials=materials,
        layers=layers,
        impact_frame=impact_frame,
        layer_render_overrides=layer_overrides,
        rationale=rationale,
        unreal_template="NS_OpenVFX_AnimeCelBurst",
        godot_node="GPUParticles3D",
    )


def build_burst_explosion_ink_wash(intent: Dict[str, Any]) -> Tuple[Dict[str, Any], str]:
    """Guofeng Ink Wash Burst Explosion: ZERO cloud spheres! Asymmetric splash fans + ground brush waves + rice-paper wash + vermilion/gold focal stroke."""
    gp = intent["gameplay"]
    beats = intent["beats"]
    radius = float(gp["radius"])
    height = float(gp["height"])
    dur = max(1.3, float(gp["duration"]))
    r_scale = radius / 3.0
    h_scale = height / 2.8
    allow_if = bool(beats["impact"]["allowImpactFrame"])
    imp_intensity = float(beats["impact"]["intensity"])

    gather_dur = _clamp(max(0.075, float(beats["anticipation"]["duration"]) * 1.25), 0.06, 0.12)
    burst_t = _round_num(gather_dur, 4)

    ink_black = _palette_pick(intent, "darkOutline", [0.02, 0.025, 0.04, 1.0])
    vermilion = _palette_pick(intent, "accent", [4.2, 0.24, 0.08, 1.0])
    gilded = _palette_pick(intent, "primary", [2.8, 1.85, 0.35, 1.0])
    silver_rim = [1.45, 1.42, 1.34, 1.0]

    meshes = [
        _mesh_entry("vfx_ink_splash_fan.obj", uv_convention="ribbon_u_length", notes="Asymmetric layered calligraphic ink splash fan (NO sphere)"),
        _mesh_entry("vfx_ink_brush_wave.obj", uv_convention="ribbon_u_length", notes="Ground-hugging sweeping ink brush wave arc"),
        _mesh_entry("vfx_ink_swept_ribbon.obj", uv_convention="ribbon_u_length", notes="Restrained vermilion/gold focal breaking stroke"),
    ]
    textures = [
        _tex_entry("style_ink_splatter_burst.png", "main", color_space="sRGB", wrap="clamp", alpha_is_transparency=True),
        _tex_entry("noise_streak_vertical.png", "noise", color_space="linear", wrap="repeat"),
        _tex_entry("noise_curl_turbulence.png", "flow", color_space="linear", wrap="repeat"),
        _tex_entry("dissolve_organic_fire.png", "dissolve", color_space="linear", wrap="repeat"),
        _tex_entry("mask_trail_taper.png", "mask", color_space="linear", wrap="clamp"),
        _tex_entry("mask_radial_sharp_core.png", "mask", color_space="linear", wrap="clamp"),
    ]

    materials = [
        {
            "id": "mat_ink_splash_fan",
            "shaderContract": "ink_slash",
            "blendMode": "alpha",
            "cullMode": "off",
            "colorTint": ink_black,
            "emissionIntensity": 1.8,
            "useCustomStreams": True,
            "textures": {
                "main": "noise_curl_turbulence",
                "streak": "noise_streak_vertical",
                "dissolve": "dissolve_organic_fire",
            },
            "params": {
                "inkColor": [0.014, 0.016, 0.026, 1.0],
                "useMainRAsAlpha": 0.0,
                "mainScroll": [0.0, 0.0, 0.0, 0.0],
                "streakScroll": [-0.30, 0.0, 0.0, 0.0],
                "dissolveScroll": [0.0, 0.0, 0.0, 0.0],
                "inkSharpness": 0.028,
                "edgeCutoff": 0.14,
                "headFade": 0.03,
                "tailFade": 0.14,
                "cutoffThreshold": 0.26,
                "streakStrength": 0.42,
                "tailDryBrush": 0.65,
                "inkRimGlowColor": [1.85, 1.82, 1.72, 1.0],
                "inkRimGlow": 1.75,
                "outlineWidth": 0.24,
                "accentColor": [4.2, 0.22, 0.06, 1.0],
                "accentIntensity": 1.05,
                "accentSpinePos": 0.52,
                "accentSpineWidth": 0.07,
                "accentEdgeWeight": 0.32,
                "accentThreshold": 0.72,
                "dissolveSoftness": 0.032,
                "edgeWidth": 0.06,
                "renderQueue": 3015,
            },
        },
        {
            "id": "mat_ink_brush_wave",
            "shaderContract": "ink_slash",
            "blendMode": "alpha",
            "cullMode": "off",
            "colorTint": [0.018, 0.022, 0.035, 1.0],
            "emissionIntensity": 1.65,
            "useCustomStreams": True,
            "textures": {
                "main": "noise_curl_turbulence",
                "streak": "noise_streak_vertical",
                "dissolve": "dissolve_organic_fire",
            },
            "params": {
                "inkColor": [0.018, 0.022, 0.035, 1.0],
                "useMainRAsAlpha": 0.0,
                "mainScroll": [0.0, 0.0, 0.0, 0.0],
                "streakScroll": [-0.35, 0.0, 0.0, 0.0],
                "dissolveScroll": [0.0, 0.0, 0.0, 0.0],
                "inkSharpness": 0.026,
                "edgeCutoff": 0.12,
                "headFade": 0.02,
                "tailFade": 0.14,
                "cutoffThreshold": 0.24,
                "streakStrength": 0.45,
                "tailDryBrush": 0.70,
                "inkRimGlowColor": [1.85, 1.82, 1.72, 1.0],
                "inkRimGlow": 1.65,
                "outlineWidth": 0.22,
                "accentColor": gilded,
                "accentIntensity": 0.95,
                "accentSpinePos": 0.48,
                "accentSpineWidth": 0.07,
                "accentEdgeWeight": 0.30,
                "accentThreshold": 0.72,
                "dissolveSoftness": 0.035,
                "edgeWidth": 0.06,
                "renderQueue": 3010,
            },
        },
        {
            "id": "mat_ink_vermilion_focal",
            "shaderContract": "ribbon_trail",
            "blendMode": "alpha",
            "cullMode": "off",
            "colorTint": [1.0, 0.14, 0.04, 1.0],
            "emissionIntensity": 3.8,
            "useCustomStreams": True,
            "textures": {
                "main": "mask_trail_taper",
                "dissolve": "noise_streak_vertical",
            },
            "params": {
                "useMainRAsAlpha": 1.0,
                "mainScroll": [0.0, 0.0, 0.0, 0.0],
                "dissolveScroll": [-0.35, 0.0, 0.0, 0.0],
                "headFade": 0.03,
                "tailFade": 0.12,
                "edgeFade": 0.06,
                "tailDissolveStrength": 0.28,
                "dissolveSoftness": 0.035,
                "edgeWidth": 0.12,
                "edgeColor": gilded,
                "renderQueue": 3018,
            },
        },
        {
            "id": "mat_ink_ricepaper_wash",
            "shaderContract": "flow_dissolve",
            "blendMode": "alpha",
            "cullMode": "off",
            "colorTint": [0.025, 0.032, 0.048, 0.98],
            "emissionIntensity": 0.55,
            "useCustomStreams": True,
            "textures": {
                "main": "style_ink_splatter_burst",
                "dissolve": "noise_curl_turbulence",
            },
            "params": {
                "useMainRAsAlpha": 0.0,
                "mainScroll": [0.0, 0.0, 0.0, 0.0],
                "dissolveScroll": [0.03, -0.02, 0.0, 0.0],
                "dissolveSoftness": 0.08,
                "edgeWidth": 0.12,
                "edgeColor": [1.25, 1.28, 1.35, 0.88],
                "useSoftParticles": False,
                "renderQueue": 3004,
            },
        },
        {
            "id": "mat_ink_droplets",
            "shaderContract": "flow_dissolve",
            "blendMode": "alpha",
            "cullMode": "off",
            "colorTint": [0.025, 0.03, 0.05, 1.0],
            "emissionIntensity": 0.85,
            "useCustomStreams": True,
            "textures": {
                "main": "mask_radial_sharp_core",
                "dissolve": "noise_streak_vertical",
            },
            "params": {
                "useMainRAsAlpha": 1.0,
                "mainScroll": [0.0, 0.0, 0.0, 0.0],
                "dissolveSoftness": 0.03,
                "edgeWidth": 0.06,
                "edgeColor": silver_rim,
                "renderQueue": 3020,
            },
        },
    ]

    layers = [
        {
            "id": "ink_gathering_drop",
            "role": "billboard_emitter",
            "materialId": "mat_ink_droplets",
            "transform": {"position": [0.0, _round_num(0.85 * h_scale), 0.0], "rotationEuler": [0.0, 0.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": 0.0, "lifetime": gather_dur, "duration": _round_num(gather_dur + 0.02)},
            "emission": {"burstCount": 1, "rateOverTime": 0.0, "maxParticles": 2},
            "motion": {
                "speed": 0.0,
                "gravity": 0.0,
                "startSize": _round_num(0.55 * r_scale),
                "shape": "point",
                "simulationSpace": "local",
                "alignment": "view",
            },
            "curves": {
                "scaleOverLifetime": [[0.0, 0.85], [0.75, 0.22], [1.0, 0.08]],
                "alphaOverLifetime": [[0.0, 0.9], [0.85, 1.0], [1.0, 0.0]],
            },
        },
        {
            "id": "ink_splash_fan_primary",
            "role": "mesh_emitter",
            "meshId": "vfx_ink_splash_fan",
            "materialId": "mat_ink_splash_fan",
            "transform": {"position": [0.0, 0.14, 0.0], "rotationEuler": [0.0, 18.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": burst_t, "lifetime": [_round_num(dur * 0.80), _round_num(dur * 0.98)], "duration": dur},
            "emission": {"burstCount": 3, "rateOverTime": 0.0, "maxParticles": 10},
            "motion": {
                "speed": [_round_num(0.30 * r_scale), _round_num(0.65 * r_scale)],
                "gravity": 0.06,
                "drag": 2.8,
                "angularVelocity": [18.0, 42.0],
                "startSize": [_round_num(1.22 * r_scale), _round_num(1.52 * r_scale)],
                "startRotation": [0.0, 360.0],
                "shape": "circle",
                "shapeRadius": _round_num(0.20 * r_scale),
                "simulationSpace": "local",
                "alignment": "local",
            },
            "curves": {
                "scaleOverLifetime": [[0.0, 0.25], [0.14, 1.06], [0.55, 1.20], [1.0, 1.28]],
                "dissolveOverLifetime": [[0.0, 0.0], [0.34, 0.04], [0.74, 0.42], [1.0, 1.0]],
            },
        },
        {
            "id": "ink_ground_brush_wave",
            "role": "mesh_emitter",
            "meshId": "vfx_ink_brush_wave",
            "materialId": "mat_ink_brush_wave",
            "transform": {"position": [0.0, 0.06, 0.0], "rotationEuler": [0.0, -28.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": _round_num(burst_t + 0.015), "lifetime": _round_num(dur * 0.88), "duration": dur},
            "emission": {"burstCount": 3, "rateOverTime": 0.0, "maxParticles": 6},
            "motion": {
                "speed": 0.0,
                "gravity": 0.0,
                "angularVelocity": [58.0, 96.0],
                "startSize": [_round_num(1.25 * r_scale), _round_num(1.48 * r_scale)],
                "startRotation": [0.0, 240.0],
                "shape": "point",
                "simulationSpace": "local",
                "alignment": "local",
            },
            "curves": {
                "scaleOverLifetime": [[0.0, 0.34], [0.16, 1.06], [0.72, 1.24], [1.0, 1.30]],
                "dissolveOverLifetime": [[0.0, 0.0], [0.40, 0.08], [1.0, 1.0]],
            },
        },
        {
            "id": "ink_vermilion_gold_accent",
            "role": "ribbon_trail",
            "meshId": "vfx_ink_swept_ribbon",
            "materialId": "mat_ink_vermilion_focal",
            "transform": {"position": [0.0, _round_num(0.82 * h_scale), 0.0], "rotationEuler": [-14.0, 24.0, -16.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": _round_num(burst_t + 0.005), "lifetime": _round_num(dur * 0.60), "duration": _round_num(dur * 0.70)},
            "emission": {"burstCount": 1, "rateOverTime": 0.0, "maxParticles": 2},
            "motion": {
                "speed": 0.0,
                "gravity": 0.0,
                "angularVelocity": 105.0,
                "startSize": _round_num(1.18 * r_scale),
                "shape": "point",
                "simulationSpace": "local",
                "alignment": "local",
            },
            "curves": {
                "scaleOverLifetime": [[0.0, 0.44], [0.18, 1.10], [0.72, 1.14], [1.0, 0.92]],
                "dissolveOverLifetime": [[0.0, 0.0], [0.48, 0.14], [1.0, 1.0]],
            },
        },
        {
            "id": "ink_splatter_wash_sheet",
            "role": "billboard_emitter",
            "materialId": "mat_ink_ricepaper_wash",
            "transform": {"position": [0.0, 0.06, 0.0], "rotationEuler": [0.0, 0.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": _round_num(burst_t + 0.02), "lifetime": _round_num(dur * 0.98), "duration": dur},
            "emission": {"burstCount": 3, "rateOverTime": 0.0, "maxParticles": 6},
            "motion": {
                "speed": 0.0,
                "gravity": 0.0,
                "angularVelocity": [-8.0, 8.0],
                "startSize": [_round_num(3.65 * r_scale), _round_num(4.25 * r_scale)],
                "startRotation": [0.0, 180.0],
                "shape": "point",
                "simulationSpace": "local",
                "alignment": "world",
            },
            "curves": {
                "scaleOverLifetime": [[0.0, 0.48], [0.16, 1.02], [0.68, 1.14], [1.0, 1.22]],
                "dissolveOverLifetime": [[0.0, 0.0], [0.58, 0.04], [1.0, 1.0]],
                "alphaOverLifetime": [[0.0, 0.96], [0.68, 0.80], [1.0, 0.0]],
            },
        },
        {
            "id": "ink_flying_droplets",
            "role": "billboard_emitter",
            "materialId": "mat_ink_droplets",
            "transform": {"position": [0.0, _round_num(0.45 * h_scale), 0.0], "rotationEuler": [0.0, 0.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": burst_t, "lifetime": [_round_num(dur * 0.38), _round_num(dur * 0.68)], "duration": _round_num(dur * 0.80)},
            "emission": {"burstCount": 32, "rateOverTime": 0.0, "maxParticles": 48},
            "motion": {
                "speed": [_round_num(3.4 * r_scale), _round_num(6.8 * r_scale)],
                "gravity": 0.95,
                "drag": 2.0,
                "startSize": [_round_num(0.11 * r_scale), _round_num(0.25 * r_scale)],
                "shape": "cone",
                "shapeRadius": _round_num(0.28 * r_scale),
                "shapeAngle": 56.0,
                "simulationSpace": "local",
                "alignment": "velocity",
            },
            "curves": {
                "scaleOverLifetime": [[0.0, 1.1], [0.5, 0.85], [1.0, 0.15]],
                "alphaOverLifetime": [[0.0, 1.0], [0.75, 0.85], [1.0, 0.0]],
            },
        },
    ]

    impact_frame = {
        "enabled": allow_if,
        "style": "WhiteInkFlash",
        "triggerDelay": burst_t,
        "flashDuration": 0.075,
        "flashIntensity": _round_num(0.76 * imp_intensity, 3),
        "shakeAmplitude": _round_num(0.06 * imp_intensity, 3),
        "shakeDuration": 0.13,
    }
    layer_overrides = {
        "ink_gathering_drop": {"renderMode": "billboard", "renderAlignment": "view", "startDelay": 0.0, "gravityModifier": 0.0},
        "ink_splash_fan_primary": {"renderMode": "mesh", "renderAlignment": "local", "rotationAxes": "y", "startDelay": burst_t, "gravityModifier": 0.06},
        "ink_ground_brush_wave": {"renderMode": "mesh", "renderAlignment": "local", "rotationAxes": "y", "startDelay": _round_num(burst_t + 0.015), "gravityModifier": 0.0},
        "ink_vermilion_gold_accent": {"renderMode": "mesh", "renderAlignment": "local", "rotationAxes": "y", "startDelay": _round_num(burst_t + 0.005), "gravityModifier": 0.0},
        "ink_splatter_wash_sheet": {"renderMode": "horizontal_billboard", "renderAlignment": "world", "startDelay": _round_num(burst_t + 0.025), "gravityModifier": 0.0},
        "ink_flying_droplets": {"renderMode": "stretched_billboard", "renderAlignment": "velocity", "stretchedLengthScale": 2.6, "stretchedVelocityScale": 0.12, "startDelay": burst_t, "gravityModifier": 0.95},
    }
    rationale = {
        "thesis": "Sumi-e / Guofeng ink-wash explosion rejecting spherical smoke clouds in favor of restrained ink-gathering negative space, asymmetric calligraphic splash fans, ground-sweeping brush waves, slow rice-paper bleed, and a single vermilion/gold accent stroke.",
        "whyNotReskin": [
            "Zero spherical cloud meshes (0% vfx_cel_cloud_sphere / vfx_cel_cloud_cluster): primary silhouette is sculpted from asymmetric vfx_ink_splash_fan and ground-hugging vfx_ink_brush_wave.",
            "Rhythm follows oriental calligraphy: 0.00~0.08s stillness/gathering dot -> WhiteInkFlash negative-space snap -> slow lateral rice-paper bleeding and dry-brush fiber dissolve.",
            "Color discipline reserves 85% of silhouette for deep sumi ink (#06080C) with silver rim glow for darkroom legibility, using a single 10% vermilion/gold swept ribbon as visual punctuation.",
            "Ink droplets use directional cone spray with gravity=0.65 and 3.2x velocity stretch to emulate liquid ink flung off a brush.",
        ],
        "forbiddenAntiPatterns": [
            "Strictly 0% usage of vfx_cel_cloud_sphere or vfx_cel_cloud_cluster.",
            "No rigid modern geometric frames, hex grids, or symmetric radial puff balls.",
            "No oversaturated rainbow/neon fill destroying negative space.",
        ],
    }

    return _assemble_spec(
        intent=intent,
        style="ink_wash",
        display_suffix="Ink Wash",
        duration=dur,
        peak_time=max(burst_t + 0.02, float(gp["peakTime"])),
        meshes=meshes,
        textures=textures,
        materials=materials,
        layers=layers,
        impact_frame=impact_frame,
        layer_render_overrides=layer_overrides,
        rationale=rationale,
        unreal_template="NS_OpenVFX_InkWashSplash",
        godot_node="GPUParticles3D",
    )


def build_burst_explosion_cyber_glitch(intent: Dict[str, Any]) -> Tuple[Dict[str, Any], str]:
    """Hardcore Cyber Glitch Burst Explosion: ZERO organic smoke/spheres! Dual octahedron prism cage + true hex radar ring + vertical laser cross + zero-G voxel data disintegration."""
    gp = intent["gameplay"]
    beats = intent["beats"]
    radius = float(gp["radius"])
    height = float(gp["height"])
    dur = max(1.2, float(gp["duration"]))
    r_scale = radius / 3.0
    h_scale = height / 2.8
    allow_if = bool(beats["impact"]["allowImpactFrame"])
    imp_intensity = float(beats["impact"]["intensity"])
    agg = float(intent["thematic"]["aggression"])

    lock_t = _round_num(_clamp(float(beats["anticipation"]["duration"]) * 0.85, 0.03, 0.06), 4)
    cyan = _palette_pick(intent, "primary", [0.02, 0.95, 1.0, 1.0])
    magenta = _palette_pick(intent, "accent", [1.0, 0.10, 0.58, 1.0])
    backplate = _palette_pick(intent, "darkOutline", [0.015, 0.025, 0.085, 1.0])

    meshes = [
        _mesh_entry("vfx_cyber_octa_cage.obj", uv_convention="standard", notes="Dual counter-rotating faceted octahedron prism core"),
        _mesh_entry("vfx_cyber_hex_ring.obj", uv_convention="polar", notes="True hexagonal hard-edge radar scan ring"),
        _mesh_entry("vfx_cyber_laser_beam.obj", uv_convention="ribbon_u_length", notes="Vertical & orthogonal intersecting laser cut pillars"),
        _mesh_entry("vfx_cyber_voxel_shard.obj", uv_convention="standard", notes="Hard-edged 3D voxel data cubes ejected zero-G"),
    ]
    textures = [
        _tex_entry("style_cyber_hex_grid.png", "main", color_space="sRGB", wrap="repeat", alpha_is_transparency=True),
        _tex_entry("noise_voronoi_cells.png", "noise", color_space="linear", wrap="repeat"),
        _tex_entry("dissolve_crystalline_ice.png", "dissolve", color_space="linear", wrap="repeat"),
        _tex_entry("noise_streak_vertical.png", "flow", color_space="linear", wrap="repeat"),
    ]

    materials = [
        {
            "id": "mat_cyber_octa_wireframe",
            "shaderContract": "fresnel_shield",
            "blendMode": "alpha",
            "cullMode": "off",
            "colorTint": [0.02, 1.85, 2.55, 1.0],
            "emissionIntensity": _round_num(1.38 + agg * 0.18, 3),
            "useCustomStreams": True,
            "textures": {
                "flow": "style_cyber_hex_grid",
                "dissolve": "dissolve_crystalline_ice",
            },
            "params": {
                "coreColor": [0.012, 0.026, 0.095, 0.92],
                "fresnelPower": 2.8,
                "fresnelBias": 0.06,
                "flowIntensity": 0.65,
                "flowScroll": [0.0, 0.85, 0.15, -0.45],
                "flowColor": [0.04, 1.45, 2.15, 1.0],
                "useDepthIntersection": False,
                "dissolveSoftness": 0.012,
                "edgeWidth": 0.08,
                "edgeColor": [2.8, 0.14, 1.65, 1.0],
                "renderQueue": 3014,
            },
        },
        {
            "id": "mat_cyber_hex_radar",
            "shaderContract": "cyber_polar",
            "blendMode": "alpha",
            "cullMode": "off",
            "colorTint": [0.0, 0.95, 1.0, 1.0],
            "emissionIntensity": 1.95,
            "useCustomStreams": True,
            "textures": {
                "main": "style_cyber_hex_grid",
                "dissolve": "dissolve_crystalline_ice",
            },
            "params": {
                "useMainRAsAlpha": 0.0,
                "mainScroll": [0.0, 0.0, 0.0, 0.0],
                "usePolarUv": False,
                "backplateColor": [0.010, 0.018, 0.075, 1.0],
                "backplateStrength": 0.98,
                "useScanlines": True,
                "scanlineFreq": 52.0,
                "scanlineSpeed": 4.5,
                "scanlineIntensity": 0.45,
                "scanlineRadialMode": 1.0,
                "useGlitch": True,
                "chromaticOffset": 0.014,
                "glitchStrength": 0.34,
                "glitchFrequency": 22.0,
                "dissolveSoftness": 0.01,
                "edgeWidth": 0.07,
                "edgeColor": [2.8, 0.12, 1.65, 1.0],
                "useSoftParticles": False,
                "renderQueue": 3008,
            },
        },
        {
            "id": "mat_cyber_laser_beam",
            "shaderContract": "cyber_polar",
            "blendMode": "alpha",
            "cullMode": "off",
            "colorTint": magenta,
            "emissionIntensity": 3.2,
            "useCustomStreams": True,
            "textures": {
                "main": "noise_streak_vertical",
                "dissolve": "dissolve_crystalline_ice",
            },
            "params": {
                "useMainRAsAlpha": 1.0,
                "mainScroll": [0.0, -2.2, 0.0, 0.0],
                "usePolarUv": False,
                "backplateColor": [0.04, 0.012, 0.11, 1.0],
                "backplateStrength": 0.90,
                "useScanlines": True,
                "scanlineFreq": 72.0,
                "scanlineSpeed": 8.0,
                "scanlineIntensity": 0.55,
                "useGlitch": True,
                "chromaticOffset": 0.018,
                "glitchStrength": 0.42,
                "dissolveSoftness": 0.01,
                "edgeWidth": 0.08,
                "edgeColor": [0.10, 2.4, 3.0, 1.0],
                "useSoftParticles": False,
                "renderQueue": 3016,
            },
        },
        {
            "id": "mat_cyber_voxel_shard",
            "shaderContract": "cyber_polar",
            "blendMode": "alpha_clip",
            "cullMode": "back",
            "colorTint": cyan,
            "emissionIntensity": 2.4,
            "useCustomStreams": True,
            "textures": {
                "main": "noise_voronoi_cells",
                "dissolve": "dissolve_crystalline_ice",
            },
            "params": {
                "useMainRAsAlpha": 1.0,
                "mainScroll": [0.0, 0.0, 0.0, 0.0],
                "usePolarUv": False,
                "backplateColor": backplate,
                "backplateStrength": 0.94,
                "useScanlines": True,
                "scanlineFreq": 48.0,
                "scanlineIntensity": 0.42,
                "useGlitch": True,
                "chromaticOffset": 0.014,
                "glitchStrength": 0.32,
                "dissolveSoftness": 0.008,
                "edgeWidth": 0.07,
                "edgeColor": [2.8, 0.12, 1.65, 1.0],
                "useSoftParticles": False,
                "renderQueue": 3018,
            },
        },
    ]

    layers = [
        {
            "id": "cyber_octa_core_outer",
            "role": "mesh_emitter",
            "meshId": "vfx_cyber_octa_cage",
            "materialId": "mat_cyber_octa_wireframe",
            "transform": {"position": [0.0, _round_num(1.08 * h_scale), 0.0], "rotationEuler": [0.0, 0.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": 0.0, "lifetime": _round_num(dur * 0.68), "duration": dur},
            "emission": {"burstCount": 1, "rateOverTime": 0.0, "maxParticles": 2},
            "motion": {
                "speed": 0.0,
                "gravity": 0.0,
                "angularVelocity": 95.0,
                "startSize": _round_num(1.22 * r_scale),
                "shape": "point",
                "simulationSpace": "local",
                "alignment": "local",
            },
            "curves": {
                "scaleOverLifetime": [[0.0, 0.14], [0.07, 1.14], [0.16, 0.92], [0.24, 1.10], [0.55, 1.00], [0.80, 1.06], [1.0, 0.0]],
                "dissolveOverLifetime": [[0.0, 0.0], [0.64, 0.04], [0.82, 0.48], [1.0, 1.0]],
            },
        },
        {
            "id": "cyber_octa_core_inner",
            "role": "mesh_emitter",
            "meshId": "vfx_cyber_octa_cage",
            "materialId": "mat_cyber_laser_beam",
            "transform": {"position": [0.0, _round_num(1.08 * h_scale), 0.0], "rotationEuler": [45.0, 45.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": _round_num(lock_t * 0.5), "lifetime": _round_num(dur * 0.56), "duration": dur},
            "emission": {"burstCount": 1, "rateOverTime": 0.0, "maxParticles": 2},
            "motion": {
                "speed": 0.0,
                "gravity": 0.0,
                "angularVelocity": -165.0,
                "startSize": _round_num(0.68 * r_scale),
                "shape": "point",
                "simulationSpace": "local",
                "alignment": "local",
            },
            "curves": {
                "scaleOverLifetime": [[0.0, 0.10], [0.10, 1.20], [0.26, 0.88], [0.52, 1.08], [1.0, 0.0]],
                "dissolveOverLifetime": [[0.0, 0.0], [0.58, 0.10], [1.0, 1.0]],
            },
        },
        {
            "id": "cyber_hex_radar_ring",
            "role": "mesh_emitter",
            "meshId": "vfx_cyber_hex_ring",
            "materialId": "mat_cyber_hex_radar",
            "transform": {"position": [0.0, 0.08, 0.0], "rotationEuler": [0.0, 0.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": lock_t, "lifetime": _round_num(dur * 0.72), "duration": dur},
            "emission": {
                "rateOverTime": 0.0,
                "maxParticles": 6,
                "bursts": [
                    {"time": 0.0, "count": 1},
                    {"time": 0.14, "count": 1},
                ],
            },
            "motion": {
                "speed": 0.0,
                "gravity": 0.0,
                "angularVelocity": 32.0,
                "startSize": _round_num(1.06 * r_scale),
                "shape": "point",
                "simulationSpace": "local",
                "alignment": "local",
            },
            "curves": {
                "scaleOverLifetime": [[0.0, 0.24], [0.12, 0.94], [0.30, 0.94], [0.46, 1.18], [0.76, 1.18], [1.0, 1.32]],
                "dissolveOverLifetime": [[0.0, 0.0], [0.62, 0.06], [1.0, 1.0]],
            },
        },
        {
            "id": "cyber_laser_cross_pillars",
            "role": "static_mesh",
            "meshId": "vfx_cyber_laser_beam",
            "materialId": "mat_cyber_laser_beam",
            "transform": {
                "position": [0.0, 0.02, 0.0],
                "rotationEuler": [0.0, 0.0, 0.0],
                "scale": [_round_num(1.45 * r_scale), _round_num(0.95 * h_scale), _round_num(1.45 * r_scale)],
            },
            "timing": {"delay": lock_t, "lifetime": _round_num(dur * 0.56)},
            "curves": {
                "scaleOverLifetime": [[0.0, 0.15], [0.08, 1.15], [0.35, 0.82], [0.58, 1.02], [1.0, 0.0]],
                "dissolveOverLifetime": [[0.0, 0.0], [0.55, 0.12], [1.0, 1.0]],
            },
        },
        {
            "id": "cyber_voxel_data_shards",
            "role": "mesh_emitter",
            "meshId": "vfx_cyber_voxel_shard",
            "materialId": "mat_cyber_voxel_shard",
            "transform": {"position": [0.0, _round_num(1.05 * h_scale), 0.0], "rotationEuler": [0.0, 0.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": _round_num(lock_t + 0.015), "lifetime": [_round_num(dur * 0.78), _round_num(dur * 1.08)], "duration": dur},
            "emission": {"burstCount": 24, "rateOverTime": 0.0, "maxParticles": 64},
            "motion": {
                "speed": [_round_num(2.8 * r_scale), _round_num(5.4 * r_scale)],
                "gravity": 0.0,
                "drag": 3.8,
                "angularVelocity": [-140.0, 140.0],
                "startSize": [_round_num(0.42 * r_scale), _round_num(0.82 * r_scale)],
                "startRotation": [0.0, 360.0],
                "shape": "sphere",
                "shapeRadius": _round_num(0.62 * r_scale),
                "simulationSpace": "local",
                "alignment": "local",
            },
            "curves": {
                "scaleOverLifetime": [[0.0, 0.25], [0.08, 1.12], [0.68, 1.0], [0.86, 0.65], [1.0, 0.0]],
                "dissolveOverLifetime": [[0.0, 0.0], [0.62, 0.04], [0.86, 0.55], [1.0, 1.0]],
            },
        },
        {
            "id": "cyber_hologram_light",
            "role": "point_light",
            "transform": {"position": [0.0, _round_num(1.25 * h_scale), 0.0], "rotationEuler": [0.0, 0.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": lock_t, "lifetime": _round_num(dur * 0.45)},
            "light": {
                "color": cyan,
                "intensity": _round_num(5.2 * imp_intensity, 3),
                "range": _round_num(radius * 3.0, 3),
                "intensityOverLifetime": [[0.0, 1.0], [0.18, 0.45], [0.32, 0.92], [0.65, 0.30], [1.0, 0.0]],
            },
        },
    ]

    impact_frame = {
        "enabled": allow_if,
        "style": "ChromaticTintFlash",
        "triggerDelay": lock_t,
        "flashDuration": 0.055,
        "flashIntensity": _round_num(0.58 * imp_intensity, 3),
        "shakeAmplitude": _round_num(0.06 * imp_intensity, 3),
        "shakeDuration": 0.11,
    }
    layer_overrides = {
        "cyber_octa_core_outer": {"renderMode": "mesh", "renderAlignment": "local", "rotationAxes": "y", "startDelay": 0.0, "gravityModifier": 0.0},
        "cyber_octa_core_inner": {"renderMode": "mesh", "renderAlignment": "local", "rotationAxes": "y", "startDelay": _round_num(lock_t * 0.5), "gravityModifier": 0.0},
        "cyber_hex_radar_ring": {"renderMode": "mesh", "renderAlignment": "local", "rotationAxes": "y", "startDelay": lock_t, "gravityModifier": 0.0},
        "cyber_laser_cross_pillars": {"renderMode": "mesh", "renderAlignment": "local", "rotationAxes": "y", "startDelay": lock_t, "gravityModifier": 0.0},
        "cyber_voxel_data_shards": {"renderMode": "mesh", "renderAlignment": "local", "rotationAxes": "xyz", "startDelay": _round_num(lock_t + 0.015), "gravityModifier": 0.0},
    }
    rationale = {
        "thesis": "Hardcore cyberpunk electronic data-disintegration explosion built exclusively from geometric primitives: counter-rotating octahedron prism cages, true hexagonal radar scan rings, intersecting laser pillars, and zero-gravity voxel data shards.",
        "whyNotReskin": [
            "Zero organic smoke, flames, or spherical clouds (0% vfx_cel_cloud_sphere / vfx_cel_cloud_cluster): 100% hard-faceted holographic geometry.",
            "Stepped square-wave scale curves simulate frame-quantized digital lock-on and glitch pulses rather than organic ballooning.",
            "Strict zero gravity (gravity=0.0) across every emitter with high linear brake drag (4.2) leaves ejected voxel shards suspended before scanline-erasing away.",
            "ChromaticTintFlash impact frame pairs with 3-tap RGB dispersion, 56~82Hz scanlines, and dark holographic backplate (0.55~0.72) for daylight legibility.",
        ],
        "forbiddenAntiPatterns": [
            "Strictly 0% organic clouds, soft flame plumes, or round shock discs.",
            "No natural downward gravity debris or soft feathering (dissolveSoftness <= 0.012).",
            "No calligraphic ink brush strokes or manga dark ink outlines.",
        ],
    }

    return _assemble_spec(
        intent=intent,
        style="cyber_glitch",
        display_suffix="Cyber Glitch",
        duration=dur,
        peak_time=max(lock_t + 0.03, float(gp["peakTime"])),
        meshes=meshes,
        textures=textures,
        materials=materials,
        layers=layers,
        impact_frame=impact_frame,
        layer_render_overrides=layer_overrides,
        rationale=rationale,
        unreal_template="NS_OpenVFX_CyberDataBurst",
        godot_node="GPUParticles3D",
    )


def build_burst_explosion_dark_fantasy(intent: Dict[str, Any]) -> Tuple[Dict[str, Any], str]:
    """Dark Fantasy Heavy Stylized-PBR Burst Explosion: URP depth ground crater decal + tearing blast crown + heavy gravity parabolic basalt rocks + heat-haze shell + ash smoke + rising embers."""
    gp = intent["gameplay"]
    beats = intent["beats"]
    radius = float(gp["radius"])
    height = float(gp["height"])
    dur = max(1.6, float(gp["duration"]) * 1.12)
    r_scale = radius / 3.0
    h_scale = height / 2.8
    imp_intensity = float(beats["impact"]["intensity"])
    linger_ground = bool(beats["decay"]["lingerGroundMark"])
    lut_file = ELEMENT_TO_LUT.get(intent["thematic"]["element"], "lut_fire.png")

    molten_core = _palette_pick(intent, "primary", [1.0, 0.88, 0.55, 1.0])
    lava_orange = _palette_pick(intent, "secondary", [1.0, 0.34, 0.06, 1.0])
    ember_red = _palette_pick(intent, "accent", [0.95, 0.18, 0.04, 1.0])
    basalt_dark = _palette_pick(intent, "darkOutline", [0.025, 0.020, 0.022, 1.0])

    meshes = [
        _mesh_entry("vfx_fantasy_blast_crown.obj", uv_convention="spherical", notes="Tearing jagged fire impact crown shell"),
        _mesh_entry("vfx_shattered_rock_chunk.obj", uv_convention="standard", notes="Heavy charred basalt rock fragments on parabolic arcs"),
        _mesh_entry("vfx_spiral_vortex_shell.obj", uv_convention="spherical", notes="Superheated air refraction heat-haze distortion shell"),
    ]
    textures = [
        _tex_entry("style_ground_cracks_decal.png", "decal", color_space="sRGB", wrap="clamp", alpha_is_transparency=True),
        _tex_entry("noise_warped_flame.png", "noise", color_space="linear", wrap="repeat"),
        _tex_entry("noise_voronoi_cracks.png", "noise", color_space="linear", wrap="repeat"),
        _tex_entry("noise_curl_turbulence.png", "flow", color_space="linear", wrap="repeat"),
        _tex_entry("distort_rg_turbulence.png", "distort", color_space="linear", wrap="repeat"),
        _tex_entry("dissolve_organic_fire.png", "dissolve", color_space="linear", wrap="repeat"),
        _tex_entry("mask_radial_soft_glow.png", "mask", color_space="linear", wrap="clamp"),
        _tex_entry("mask_radial_sharp_core.png", "mask", color_space="linear", wrap="clamp"),
    ]

    materials = [
        {
            "id": "mat_fantasy_ground_crater",
            "shaderContract": "ground_decal",
            "blendMode": "alpha",
            "cullMode": "front",
            "colorTint": basalt_dark,
            "emissionIntensity": 3.5,
            "useCustomStreams": False,
            "textures": {
                "main": "mask_radial_soft_glow",
                "crack": "style_ground_cracks_decal",
                "dissolve": "dissolve_organic_fire",
            },
            "params": {
                "craterTint": [0.015, 0.012, 0.016, 1.0],
                "craterContrast": 0.28,
                "useMainRAsAlpha": 1.0,
                "emissiveColor": [4.4, 0.62, 0.06, 1.0],
                "crackThreshold": 0.14,
                "crackSoftness": 0.045,
                "pulseSpeed": 4.2,
                "pulseAmplitude": 0.22,
                "coolDownProgress": 0.0,
                "radialRadius": 0.94,
                "radialSoftness": 0.22,
                "verticalFade": 0.16,
                "useSlopeFade": True,
                "slopeCutoff": 0.30,
                "edgeColor": [3.2, 0.65, 0.10, 1.0],
                "edgeWidth": 0.07,
            },
        },
        {
            "id": "mat_fantasy_blast_crown",
            "shaderContract": "flow_dissolve",
            "blendMode": "alpha",
            "cullMode": "off",
            "colorTint": [1.0, 0.24, 0.03, 1.0],
            "emissionIntensity": 2.85,
            "useCustomStreams": True,
            "textures": {
                "main": "noise_warped_flame",
                "distort": "distort_rg_turbulence",
                "dissolve": "dissolve_organic_fire",
            },
            "params": {
                "useMainRAsAlpha": 1.0,
                "mainScroll": [0.0, -1.4, 0.0, 0.0],
                "distortStrength": 0.12,
                "dissolveSoftness": 0.12,
                "edgeWidth": 0.14,
                "edgeColor": [3.6, 0.85, 0.12, 1.0],
                "useSoftParticles": True,
                "softParticleFade": 0.55,
                "renderQueue": 3010,
            },
        },
        {
            "id": "mat_fantasy_basalt_rocks",
            "shaderContract": "fresnel_shield",
            "blendMode": "opaque",
            "cullMode": "back",
            "colorTint": [3.2, 0.42, 0.05, 1.0],
            "emissionIntensity": 0.95,
            "useCustomStreams": False,
            "textures": {
                "flow": "noise_voronoi_cracks",
            },
            "params": {
                "coreColor": [0.035, 0.028, 0.034, 1.0],
                "fresnelPower": 3.4,
                "fresnelBias": 0.01,
                "flowIntensity": 0.18,
                "flowScroll": [0.0, 0.0, 0.0, 0.0],
                "flowColor": [1.8, 0.22, 0.03, 1.0],
                "useDepthIntersection": False,
                "zWrite": True,
                "renderQueue": 2005,
            },
        },
        {
            "id": "mat_fantasy_heat_haze",
            "shaderContract": "heat_haze",
            "blendMode": "alpha",
            "cullMode": "off",
            "colorTint": [1.0, 0.85, 0.72, 1.0],
            "useCustomStreams": True,
            "textures": {
                "distort": "distort_rg_turbulence",
                "mask": "mask_radial_soft_glow",
            },
            "params": {
                "distortScroll": [0.2, -0.85, 0.0, 0.0],
                "distortStrength": 0.042,
                "chromaticOffset": 0.005,
                "useRadialMask": True,
                "radialSoftness": 0.35,
                "depthAwareDistortion": True,
                "softParticleFade": 0.5,
                "tintAmount": 0.06,
            },
        },
        {
            "id": "mat_fantasy_ash_smoke",
            "shaderContract": "flow_dissolve",
            "blendMode": "alpha",
            "cullMode": "off",
            "colorTint": [0.11, 0.10, 0.11, 0.86],
            "emissionIntensity": 0.65,
            "useCustomStreams": True,
            "textures": {
                "main": "mask_radial_soft_glow",
                "distort": "distort_rg_turbulence",
                "dissolve": "noise_curl_turbulence",
            },
            "params": {
                "useMainRAsAlpha": 1.0,
                "mainScroll": [0.0, 0.0, 0.0, 0.0],
                "distortStrength": 0.09,
                "dissolveScroll": [0.04, -0.18, 0.0, 0.0],
                "dissolveSoftness": 0.20,
                "edgeWidth": 0.075,
                "edgeColor": [1.8, 0.36, 0.06, 1.0],
                "useSoftParticles": True,
                "softParticleFade": 0.65,
                "renderQueue": 3008,
            },
        },
        {
            "id": "mat_fantasy_embers",
            "shaderContract": "flow_dissolve",
            "blendMode": "additive",
            "cullMode": "off",
            "colorTint": molten_core,
            "emissionIntensity": 4.2,
            "useCustomStreams": True,
            "textures": {
                "main": "mask_radial_sharp_core",
            },
            "params": {
                "useMainRAsAlpha": 1.0,
                "mainScroll": [0.0, 0.0, 0.0, 0.0],
                "dissolveSoftness": 0.08,
                "useSoftParticles": True,
                "softParticleFade": 0.3,
                "renderQueue": 3022,
            },
        },
    ]

    decal_size = [_round_num(radius * 1.18), 1.6, _round_num(radius * 1.18)]
    layers: List[Dict[str, Any]] = [
        {
            "id": "fantasy_ground_crater_decal",
            "role": "decal_projector",
            "materialId": "mat_fantasy_ground_crater",
            "transform": {"position": [0.0, 0.0, 0.0], "rotationEuler": [0.0, 0.0, 0.0], "scale": decal_size},
            "timing": {"delay": 0.0, "lifetime": _round_num(dur * (1.25 if linger_ground else 0.75))},
            "decal": {
                "size": decal_size,
                "fadeDuration": _round_num(dur * 0.42),
                "projectionMode": "depth_volume",
            },
            "curves": {
                "alphaOverLifetime": [[0.0, 1.0], [0.68, 0.94], [1.0, 0.0]],
            },
        },
        {
            "id": "fantasy_blast_crown",
            "role": "mesh_emitter",
            "meshId": "vfx_fantasy_blast_crown",
            "materialId": "mat_fantasy_blast_crown",
            "transform": {"position": [0.0, 0.06, 0.0], "rotationEuler": [0.0, 0.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": 0.0, "lifetime": _round_num(dur * 0.48), "duration": dur},
            "emission": {"burstCount": 2, "rateOverTime": 0.0, "maxParticles": 4},
            "motion": {
                "speed": 0.0,
                "gravity": 0.05,
                "angularVelocity": [-16.0, 16.0],
                "startSize": [_round_num(1.04 * r_scale), _round_num(1.22 * r_scale)],
                "startRotation": [0.0, 180.0],
                "shape": "point",
                "simulationSpace": "local",
                "alignment": "local",
            },
            "curves": {
                "scaleOverLifetime": [[0.0, 0.30], [0.16, 1.04], [0.55, 1.18], [1.0, 1.28]],
                "dissolveOverLifetime": [[0.0, 0.0], [0.25, 0.08], [0.75, 0.62], [1.0, 1.0]],
            },
        },
        {
            "id": "fantasy_basalt_rock_debris",
            "role": "mesh_emitter",
            "meshId": "vfx_shattered_rock_chunk",
            "materialId": "mat_fantasy_basalt_rocks",
            "transform": {"position": [0.0, 0.16, 0.0], "rotationEuler": [0.0, 0.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": 0.035, "lifetime": [_round_num(dur * 0.50), _round_num(dur * 0.78)], "duration": dur},
            "emission": {"burstCount": 20, "rateOverTime": 0.0, "maxParticles": 36},
            "motion": {
                "speed": [_round_num(5.2 * r_scale), _round_num(8.6 * r_scale)],
                "gravity": 2.6,
                "drag": 0.25,
                "angularVelocity": [-280.0, 280.0],
                "startSize": [_round_num(0.09 * r_scale), _round_num(0.20 * r_scale)],
                "startRotation": [0.0, 360.0],
                "shape": "cone",
                "shapeRadius": _round_num(0.42 * r_scale),
                "shapeAngle": 34.0,
                "simulationSpace": "world",
                "alignment": "local",
            },
            "curves": {
                "scaleOverLifetime": [[0.0, 1.0], [0.78, 0.92], [1.0, 0.0]],
            },
        },
        {
            "id": "fantasy_heat_haze_shell",
            "role": "distortion_shell",
            "meshId": "vfx_spiral_vortex_shell",
            "materialId": "mat_fantasy_heat_haze",
            "transform": {"position": [0.0, _round_num(0.35 * h_scale), 0.0], "rotationEuler": [0.0, 0.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": 0.045, "lifetime": _round_num(dur * 0.55), "duration": dur},
            "emission": {"burstCount": 1, "rateOverTime": 0.0, "maxParticles": 2},
            "motion": {
                "speed": 0.0,
                "gravity": 0.0,
                "startSize": _round_num(1.25 * r_scale),
                "shape": "point",
                "simulationSpace": "local",
                "alignment": "local",
            },
            "curves": {
                "scaleOverLifetime": [[0.0, 0.35], [0.32, 1.15], [1.0, 1.48]],
                "custom1X": [[0.0, 0.0], [0.18, 1.0], [0.75, 0.45], [1.0, 0.0]],
            },
        },
        {
            "id": "fantasy_heavy_ash_smoke",
            "role": "billboard_emitter",
            "materialId": "mat_fantasy_ash_smoke",
            "transform": {"position": [0.0, _round_num(0.38 * h_scale), 0.0], "rotationEuler": [0.0, 0.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": 0.10, "lifetime": [_round_num(dur * 0.70), _round_num(dur * 1.02)], "duration": dur},
            "emission": {"burstCount": 18, "rateOverTime": 0.0, "maxParticles": 32},
            "motion": {
                "speed": [_round_num(1.1 * r_scale), _round_num(2.3 * r_scale)],
                "gravity": -0.22,
                "drag": 1.8,
                "angularVelocity": [-32.0, 32.0],
                "startSize": [_round_num(0.85 * r_scale), _round_num(1.45 * r_scale)],
                "startRotation": [0.0, 360.0],
                "noiseStrength": 0.36,
                "noiseFrequency": 0.75,
                "shape": "hemisphere",
                "shapeRadius": _round_num(0.58 * r_scale),
                "simulationSpace": "world",
                "alignment": "view",
            },
            "curves": {
                "scaleOverLifetime": [[0.0, 0.45], [0.35, 1.12], [1.0, 1.48]],
                "dissolveOverLifetime": [[0.0, 0.0], [0.45, 0.22], [1.0, 1.0]],
                "alphaOverLifetime": [[0.0, 0.0], [0.15, 0.88], [0.75, 0.52], [1.0, 0.0]],
            },
        },
        {
            "id": "fantasy_rising_embers",
            "role": "billboard_emitter",
            "materialId": "mat_fantasy_embers",
            "transform": {"position": [0.0, 0.18, 0.0], "rotationEuler": [0.0, 0.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": 0.08, "lifetime": [_round_num(dur * 0.65), _round_num(dur * 0.98)], "duration": dur},
            "emission": {"burstCount": 42, "rateOverTime": 10.0, "maxParticles": 96},
            "motion": {
                "speed": [_round_num(1.8 * r_scale), _round_num(4.2 * r_scale)],
                "gravity": -0.55,
                "drag": 1.4,
                "startSize": [_round_num(0.06 * r_scale), _round_num(0.15 * r_scale)],
                "noiseStrength": 0.75,
                "noiseFrequency": 1.4,
                "shape": "circle",
                "shapeRadius": _round_num(1.05 * r_scale),
                "simulationSpace": "world",
                "alignment": "velocity",
            },
            "curves": {
                "scaleOverLifetime": [[0.0, 1.0], [0.65, 0.75], [1.0, 0.0]],
                "alphaOverLifetime": [[0.0, 1.0], [0.75, 0.85], [1.0, 0.0]],
            },
        },
        {
            "id": "fantasy_molten_point_light",
            "role": "point_light",
            "transform": {"position": [0.0, _round_num(0.9 * h_scale), 0.0], "rotationEuler": [0.0, 0.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": 0.0, "lifetime": _round_num(dur * 0.78)},
            "light": {
                "color": lava_orange,
                "intensity": _round_num(6.2 * imp_intensity, 3),
                "range": _round_num(radius * 3.4, 3),
                "intensityOverLifetime": [[0.0, 1.0], [0.18, 0.88], [0.55, 0.36], [1.0, 0.0]],
            },
        },
    ]

    impact_frame = {
        "enabled": False,
        "style": "None",
        "triggerDelay": 0.0,
        "flashDuration": 0.0,
        "flashIntensity": 0.0,
        "shakeAmplitude": _round_num(0.11 * imp_intensity, 3),
        "shakeDuration": 0.22,
    }
    layer_overrides = {
        "fantasy_ground_crater_decal": {"renderMode": "decal_volume", "renderAlignment": "world", "startDelay": 0.0, "decalScale": decal_size},
        "fantasy_blast_crown": {"renderMode": "mesh", "renderAlignment": "local", "rotationAxes": "y", "startDelay": 0.0, "gravityModifier": 0.05},
        "fantasy_basalt_rock_debris": {"renderMode": "mesh", "renderAlignment": "local", "rotationAxes": "xyz", "startDelay": 0.035, "gravityModifier": 2.6},
        "fantasy_heat_haze_shell": {"renderMode": "mesh", "renderAlignment": "local", "rotationAxes": "y", "startDelay": 0.045, "gravityModifier": 0.0},
        "fantasy_heavy_ash_smoke": {"renderMode": "billboard", "renderAlignment": "view", "startDelay": 0.10, "gravityModifier": -0.22},
        "fantasy_rising_embers": {"renderMode": "stretched_billboard", "renderAlignment": "velocity", "stretchedLengthScale": 2.2, "stretchedVelocityScale": 0.12, "startDelay": 0.08, "gravityModifier": -0.55},
    }
    rationale = {
        "thesis": "Heavy dark-fantasy stylized-PBR detonation anchored to the terrain by a URP depth-projected molten crater decal, erupting a tearing jagged flame crown, throwing ballistic basalt chunks under strong gravity, warping air with a heat-haze shell, and cooling into heavy ash smoke and buoyant embers.",
        "whyNotReskin": [
            "Introduces ground_decal (decal_projector) + heat_haze (distortion_shell) architectural layers absent in cel/ink/cyber styles.",
            "Physics enforces mass and thermal convection: basalt chunks obey strong positive gravity (+2.6) in world space while embers rise thermally (-0.55) with curl turbulence.",
            "Eliminates comic fullscreen impact flash in favor of grounded physical weight, slow molten-to-charcoal blackbody cooling, and persistent ground scorch.",
            "Zero cel outlines or holographic scanlines; soft organic flame erosion (dissolveSoftness=0.14~0.22) and deep ash contrast hold under both daylight and darkroom lighting.",
        ],
        "forbiddenAntiPatterns": [
            "No cel-shaded dark ink outlines or 3-band toon step shading.",
            "No holographic scanlines, hex grids, or RGB glitch.",
            "No weightless floating rock debris (gravity strictly > 2.0 on basalt chunks).",
        ],
    }

    return _assemble_spec(
        intent=intent,
        style="dark_fantasy",
        display_suffix="Dark Fantasy",
        duration=dur,
        peak_time=max(0.08, float(gp["peakTime"])),
        meshes=meshes,
        textures=textures,
        materials=materials,
        layers=layers,
        impact_frame=impact_frame,
        layer_render_overrides=layer_overrides,
        rationale=rationale,
        unreal_template="NS_OpenVFX_DarkFantasyCraterBurst",
        godot_node="GPUParticles3D",
    )


# ===========================================================================
# ARCHETYPE 2: melee_slash — 4 Independent Style Builders
# ===========================================================================

def build_melee_slash_anime_cel(intent: Dict[str, Any]) -> Tuple[Dict[str, Any], str]:
    """Anime Cel Melee Slash: hard-edged cel arc burst disc + manga impact spikes + graphic puff & speedline sparks."""
    gp = intent["gameplay"]
    beats = intent["beats"]
    radius = float(gp["radius"])
    dur = max(0.65, float(gp["duration"]))
    r_scale = radius / 2.6
    allow_if = bool(beats["impact"]["allowImpactFrame"])
    imp_intensity = float(beats["impact"]["intensity"])
    hit_t = _round_num(max(0.03, float(beats["anticipation"]["duration"])), 4)
    lut_file = ELEMENT_TO_LUT.get(intent["thematic"]["element"], "lut_shadow.png")

    hi_col = _palette_pick(intent, "primary", [1.0, 0.98, 0.85, 1.0])
    mid_col = _palette_pick(intent, "secondary", [0.95, 0.24, 0.58, 1.0])
    outline_col = _palette_pick(intent, "darkOutline", [0.09, 0.04, 0.14, 1.0])

    meshes = [
        _mesh_entry("vfx_polar_shock_disc.obj", uv_convention="polar", notes="Sweeping hard-edged cel cleave arc disc"),
        _mesh_entry("vfx_cel_impact_spikes.obj", uv_convention="spherical", notes="Manga radial star hit burst at slash apex"),
        _mesh_entry("vfx_cel_cloud_sphere.obj", uv_convention="spherical", notes="Small hard-outlined graphic air-break puffs"),
    ]
    textures = [
        _tex_entry("style_cel_burst_ring.png", "main", color_space="sRGB", wrap="clamp", alpha_is_transparency=True),
        _tex_entry("style_cel_comic_spikes.png", "main", color_space="sRGB", wrap="clamp", alpha_is_transparency=True),
        _tex_entry("dissolve_organic_fire.png", "dissolve", color_space="linear", wrap="repeat"),
        _tex_entry("mask_radial_sharp_core.png", "mask", color_space="linear", wrap="clamp"),
        _tex_entry(lut_file, "lut", color_space="sRGB", wrap="clamp", mipmaps=False),
    ]
    materials = [
        {
            "id": "mat_cel_slash_arc",
            "shaderContract": "cel_mesh_explosion",
            "blendMode": "alpha",
            "cullMode": "off",
            "colorTint": mid_col,
            "emissionIntensity": 2.9,
            "useCustomStreams": True,
            "textures": {"main": "style_cel_burst_ring", "dissolve": "dissolve_organic_fire", "lut": _stem_id(lut_file)},
            "params": {
                "celBands": 3,
                "bandSharpness": 0.96,
                "highlightColor": hi_col,
                "midColor": mid_col,
                "shadowColor": [0.22, 0.06, 0.28, 1.0],
                "rimOutlineColor": outline_col,
                "outlineWidth": 0.065,
                "dissolveSoftness": 0.02,
            },
        },
        {
            "id": "mat_cel_slash_sparks",
            "shaderContract": "flow_dissolve",
            "blendMode": "additive",
            "cullMode": "off",
            "colorTint": hi_col,
            "emissionIntensity": 3.6,
            "useCustomStreams": True,
            "textures": {"main": "style_cel_comic_spikes", "dissolve": "mask_radial_sharp_core"},
            "params": {"dissolveSoftness": 0.015, "edgeColor": mid_col, "edgeWidth": 0.04},
        },
    ]
    layers = [
        {
            "id": "cel_slash_main_arc",
            "role": "mesh_emitter",
            "meshId": "vfx_polar_shock_disc",
            "materialId": "mat_cel_slash_arc",
            "transform": {"position": [0.0, 1.15, 0.0], "rotationEuler": [8.0, 0.0, -18.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": hit_t, "lifetime": _round_num(dur * 0.48), "duration": dur},
            "emission": {"burstCount": 1, "rateOverTime": 0.0, "maxParticles": 2},
            "motion": {"speed": 0.0, "gravity": 0.0, "angularVelocity": 420.0, "startSize": _round_num(2.5 * r_scale), "shape": "point", "simulationSpace": "local", "alignment": "local"},
            "curves": {
                "scaleOverLifetime": [[0.0, 0.32], [0.15, 1.28], [0.65, 1.12], [1.0, 0.85]],
                "dissolveOverLifetime": [[0.0, 0.0], [0.42, 0.12], [1.0, 1.0]],
            },
        },
        {
            "id": "cel_slash_apex_spikes",
            "role": "mesh_emitter",
            "meshId": "vfx_cel_impact_spikes",
            "materialId": "mat_cel_slash_arc",
            "transform": {"position": [0.0, 1.2, _round_num(1.4 * r_scale)], "rotationEuler": [0.0, 0.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": _round_num(hit_t + 0.03), "lifetime": _round_num(dur * 0.34), "duration": dur},
            "emission": {"burstCount": 1, "rateOverTime": 0.0, "maxParticles": 2},
            "motion": {"speed": 0.0, "gravity": 0.0, "angularVelocity": -180.0, "startSize": _round_num(1.15 * r_scale), "shape": "point", "simulationSpace": "local", "alignment": "local"},
            "curves": {
                "scaleOverLifetime": [[0.0, 0.12], [0.22, 1.32], [1.0, 0.0]],
                "dissolveOverLifetime": [[0.0, 0.0], [0.55, 0.1], [1.0, 1.0]],
            },
        },
        {
            "id": "cel_slash_air_puffs",
            "role": "mesh_emitter",
            "meshId": "vfx_cel_cloud_sphere",
            "materialId": "mat_cel_slash_arc",
            "transform": {"position": [0.0, 1.05, _round_num(0.9 * r_scale)], "rotationEuler": [0.0, 0.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": _round_num(hit_t + 0.04), "lifetime": [_round_num(dur * 0.42), _round_num(dur * 0.68)], "duration": dur},
            "emission": {"burstCount": 8, "rateOverTime": 0.0, "maxParticles": 16},
            "motion": {"speed": [2.2, 4.8], "gravity": -0.25, "drag": 3.4, "startSize": [0.35, 0.62], "shape": "circle", "shapeRadius": _round_num(1.2 * r_scale), "simulationSpace": "local", "alignment": "local"},
            "curves": {
                "scaleOverLifetime": [[0.0, 0.25], [0.2, 1.18], [1.0, 0.1]],
                "dissolveOverLifetime": [[0.0, 0.0], [0.5, 0.2], [1.0, 1.0]],
            },
        },
        {
            "id": "cel_slash_speed_sparks",
            "role": "billboard_emitter",
            "materialId": "mat_cel_slash_sparks",
            "transform": {"position": [0.0, 1.15, _round_num(1.2 * r_scale)], "rotationEuler": [0.0, 0.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": _round_num(hit_t + 0.025), "lifetime": [0.2, 0.38], "duration": dur},
            "emission": {"burstCount": 18, "rateOverTime": 0.0, "maxParticles": 32},
            "motion": {"speed": [7.5, 13.5], "gravity": -0.05, "drag": 2.4, "startSize": [0.2, 0.44], "shape": "cone", "shapeAngle": 42.0, "simulationSpace": "local", "alignment": "velocity"},
            "curves": {"scaleOverLifetime": [[0.0, 1.2], [1.0, 0.0]]},
        },
    ]
    impact_frame = {
        "enabled": allow_if,
        "style": "InvertedMonoFlash",
        "triggerDelay": _round_num(hit_t + 0.025),
        "flashDuration": 0.06,
        "flashIntensity": _round_num(0.75 * imp_intensity, 3),
        "shakeAmplitude": _round_num(0.07 * imp_intensity, 3),
        "shakeDuration": 0.11,
    }
    overrides = {
        "cel_slash_main_arc": {"renderMode": "mesh", "renderAlignment": "local", "startDelay": hit_t, "gravityModifier": 0.0},
        "cel_slash_apex_spikes": {"renderMode": "mesh", "renderAlignment": "local", "startDelay": _round_num(hit_t + 0.03), "gravityModifier": 0.0},
        "cel_slash_air_puffs": {"renderMode": "mesh", "renderAlignment": "local", "startDelay": _round_num(hit_t + 0.04), "gravityModifier": -0.25},
        "cel_slash_speed_sparks": {"renderMode": "stretched_billboard", "renderAlignment": "velocity", "stretchedLengthScale": 3.0, "startDelay": _round_num(hit_t + 0.025), "gravityModifier": -0.05},
    }
    rationale = {
        "thesis": "Anime cel-shaded melee cleave pairing a high-velocity 3-band outlined slash disc, apex manga star impact spikes, and speedline spark streaks.",
        "whyNotReskin": [
            "Dedicated manga star-spike hit burst (vfx_cel_impact_spikes) punctuates the exact contact apex.",
            "3-band toon shading + 0.065 dark outline maintains anime graphic flatness.",
            "InvertedMonoFlash 1-2 frame impact hit-stop synchronizes with blade contact.",
        ],
        "forbiddenAntiPatterns": ["No smoky soft trails", "No realistic ground fissures or cyber scanlines"],
    }
    return _assemble_spec(
        intent=intent,
        style="anime_cel",
        display_suffix="Anime Cel",
        duration=dur,
        peak_time=float(gp["peakTime"]),
        meshes=meshes,
        textures=textures,
        materials=materials,
        layers=layers,
        impact_frame=impact_frame,
        layer_render_overrides=overrides,
        rationale=rationale,
        unreal_template="NS_OpenVFX_AnimeCelSlash",
        godot_node="GPUParticles3D",
    )


def build_melee_slash_ink_wash(intent: Dict[str, Any]) -> Tuple[Dict[str, Any], str]:
    """Ink Wash Melee Slash: 250-deg calligraphic swept ribbon + ground brush echo + dry-brush ink droplets."""
    gp = intent["gameplay"]
    beats = intent["beats"]
    radius = float(gp["radius"])
    dur = max(0.75, float(gp["duration"]))
    r_scale = radius / 2.6
    allow_if = bool(beats["impact"]["allowImpactFrame"])
    imp_intensity = float(beats["impact"]["intensity"])
    sweep_t = _round_num(max(0.04, float(beats["anticipation"]["duration"])), 4)

    ink_black = _palette_pick(intent, "darkOutline", [0.03, 0.04, 0.06, 1.0])
    vermilion = _palette_pick(intent, "accent", [0.96, 0.16, 0.12, 1.0])
    gilded = _palette_pick(intent, "primary", [0.98, 0.78, 0.24, 1.0])

    meshes = [
        _mesh_entry("vfx_ink_swept_ribbon.obj", uv_convention="ribbon_u_length", notes="Primary 250-deg calligraphic swept ink blade ribbon"),
        _mesh_entry("vfx_ink_brush_wave.obj", uv_convention="ribbon_u_length", notes="Ground brush-stroke follow-through wave"),
        _mesh_entry("vfx_ink_splash_fan.obj", uv_convention="ribbon_u_length", notes="Follow-through dry-brush flick fan"),
    ]
    textures = [
        _tex_entry("style_ink_brush_slash.png", "main", color_space="sRGB", wrap="clamp", alpha_is_transparency=True),
        _tex_entry("style_ink_splatter_burst.png", "main", color_space="sRGB", wrap="clamp", alpha_is_transparency=True),
        _tex_entry("noise_streak_vertical.png", "noise", color_space="linear", wrap="repeat"),
        _tex_entry("dissolve_organic_fire.png", "dissolve", color_space="linear", wrap="repeat"),
        _tex_entry("mask_trail_taper.png", "mask", color_space="linear", wrap="clamp"),
    ]
    materials = [
        {
            "id": "mat_ink_blade_ribbon",
            "shaderContract": "ink_slash",
            "blendMode": "alpha",
            "cullMode": "off",
            "colorTint": ink_black,
            "emissionIntensity": 3.5,
            "useCustomStreams": True,
            "textures": {"main": "style_ink_brush_slash", "streak": "noise_streak_vertical", "dissolve": "dissolve_organic_fire"},
            "params": {
                "inkColor": ink_black,
                "inkSharpness": 0.92,
                "edgeCutoff": 0.30,
                "streakStrength": 0.88,
                "tailDryBrush": 0.94,
                "inkRimGlow": 0.42,
                "inkRimGlowColor": [0.82, 0.88, 0.94, 1.0],
                "accentColor": vermilion,
                "accentIntensity": 3.4,
                "accentSpinePos": 0.68,
                "accentSpineWidth": 0.14,
            },
        },
        {
            "id": "mat_ink_gold_spine",
            "shaderContract": "ribbon_trail",
            "blendMode": "alpha",
            "cullMode": "off",
            "colorTint": gilded,
            "emissionIntensity": 3.8,
            "useCustomStreams": True,
            "textures": {"main": "mask_trail_taper", "dissolve": "noise_streak_vertical"},
            "params": {"headFade": 0.04, "tailFade": 0.28, "edgeFade": 0.12, "dissolveSoftness": 0.04},
        },
        {
            "id": "mat_ink_flick_drops",
            "shaderContract": "flow_dissolve",
            "blendMode": "alpha",
            "cullMode": "off",
            "colorTint": ink_black,
            "emissionIntensity": 0.35,
            "useCustomStreams": True,
            "textures": {"main": "style_ink_splatter_burst", "dissolve": "noise_streak_vertical"},
            "params": {"dissolveSoftness": 0.035, "edgeColor": [0.8, 0.85, 0.9, 1.0], "edgeWidth": 0.04},
        },
    ]
    layers = [
        {
            "id": "ink_slash_swept_blade",
            "role": "ribbon_trail",
            "meshId": "vfx_ink_swept_ribbon",
            "materialId": "mat_ink_blade_ribbon",
            "transform": {"position": [0.0, 1.15, 0.0], "rotationEuler": [12.0, -25.0, -14.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": sweep_t, "lifetime": _round_num(dur * 0.68), "duration": dur},
            "emission": {"burstCount": 1, "rateOverTime": 0.0, "maxParticles": 2},
            "motion": {"speed": 0.0, "gravity": 0.0, "angularVelocity": 260.0, "startSize": _round_num(2.6 * r_scale), "shape": "point", "simulationSpace": "local", "alignment": "local"},
            "curves": {
                "scaleOverLifetime": [[0.0, 0.45], [0.16, 1.18], [0.75, 1.24], [1.0, 1.18]],
                "dissolveOverLifetime": [[0.0, 0.0], [0.30, 0.08], [1.0, 1.0]],
            },
        },
        {
            "id": "ink_slash_gold_edge_line",
            "role": "ribbon_trail",
            "meshId": "vfx_ink_swept_ribbon",
            "materialId": "mat_ink_gold_spine",
            "transform": {"position": [0.0, 1.18, 0.0], "rotationEuler": [12.0, -25.0, -14.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": sweep_t, "lifetime": _round_num(dur * 0.42), "duration": dur},
            "emission": {"burstCount": 1, "rateOverTime": 0.0, "maxParticles": 2},
            "motion": {"speed": 0.0, "gravity": 0.0, "angularVelocity": 290.0, "startSize": _round_num(2.72 * r_scale), "shape": "point", "simulationSpace": "local", "alignment": "local"},
            "curves": {"dissolveOverLifetime": [[0.0, 0.0], [0.45, 0.2], [1.0, 1.0]]},
        },
        {
            "id": "ink_slash_ground_echo",
            "role": "mesh_emitter",
            "meshId": "vfx_ink_brush_wave",
            "materialId": "mat_ink_blade_ribbon",
            "transform": {"position": [0.0, 0.1, 0.0], "rotationEuler": [0.0, 10.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": _round_num(sweep_t + 0.03), "lifetime": _round_num(dur * 0.82), "duration": dur},
            "emission": {"burstCount": 1, "rateOverTime": 0.0, "maxParticles": 2},
            "motion": {"speed": 0.0, "gravity": 0.0, "angularVelocity": 110.0, "startSize": _round_num(2.3 * r_scale), "shape": "point", "simulationSpace": "local", "alignment": "local"},
            "curves": {
                "scaleOverLifetime": [[0.0, 0.5], [0.22, 1.15], [1.0, 1.38]],
                "dissolveOverLifetime": [[0.0, 0.0], [0.35, 0.14], [1.0, 1.0]],
            },
        },
        {
            "id": "ink_slash_flick_fan",
            "role": "mesh_emitter",
            "meshId": "vfx_ink_splash_fan",
            "materialId": "mat_ink_flick_drops",
            "transform": {"position": [0.0, 1.1, _round_num(1.1 * r_scale)], "rotationEuler": [0.0, 20.0, -18.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": _round_num(sweep_t + 0.045), "lifetime": _round_num(dur * 0.72), "duration": dur},
            "emission": {"burstCount": 2, "rateOverTime": 0.0, "maxParticles": 4},
            "motion": {"speed": [1.8, 3.2], "gravity": 0.12, "drag": 2.2, "startSize": _round_num(1.3 * r_scale), "shape": "point", "simulationSpace": "local", "alignment": "local"},
            "curves": {"dissolveOverLifetime": [[0.0, 0.0], [0.4, 0.25], [1.0, 1.0]]},
        },
        {
            "id": "ink_slash_flung_droplets",
            "role": "billboard_emitter",
            "materialId": "mat_ink_flick_drops",
            "transform": {"position": [0.0, 1.15, _round_num(0.8 * r_scale)], "rotationEuler": [0.0, 0.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": _round_num(sweep_t + 0.02), "lifetime": [0.35, 0.65], "duration": dur},
            "emission": {"burstCount": 22, "rateOverTime": 0.0, "maxParticles": 40},
            "motion": {"speed": [5.0, 9.6], "gravity": 0.72, "drag": 1.6, "startSize": [0.14, 0.34], "shape": "cone", "shapeAngle": 55.0, "simulationSpace": "local", "alignment": "velocity"},
            "curves": {"alphaOverLifetime": [[0.0, 1.0], [0.75, 0.8], [1.0, 0.0]]},
        },
    ]
    impact_frame = {
        "enabled": allow_if,
        "style": "WhiteInkFlash",
        "triggerDelay": _round_num(sweep_t + 0.03),
        "flashDuration": 0.068,
        "flashIntensity": _round_num(0.74 * imp_intensity, 3),
        "shakeAmplitude": _round_num(0.06 * imp_intensity, 3),
        "shakeDuration": 0.12,
    }
    overrides = {
        "ink_slash_swept_blade": {"renderMode": "mesh", "renderAlignment": "local", "startDelay": sweep_t, "gravityModifier": 0.0},
        "ink_slash_gold_edge_line": {"renderMode": "mesh", "renderAlignment": "local", "startDelay": sweep_t, "gravityModifier": 0.0},
        "ink_slash_ground_echo": {"renderMode": "mesh", "renderAlignment": "local", "startDelay": _round_num(sweep_t + 0.03), "gravityModifier": 0.0},
        "ink_slash_flick_fan": {"renderMode": "mesh", "renderAlignment": "local", "startDelay": _round_num(sweep_t + 0.045), "gravityModifier": 0.12},
        "ink_slash_flung_droplets": {"renderMode": "stretched_billboard", "renderAlignment": "velocity", "stretchedLengthScale": 3.4, "startDelay": _round_num(sweep_t + 0.02), "gravityModifier": 0.72},
    }
    rationale = {
        "thesis": "Guofeng calligraphic ink sword cleave using a 250-degree swept ink ribbon with dry-brush fiber trails, vermilion/gold spine accent, ground ink wave echo, and flung liquid ink droplets.",
        "whyNotReskin": [
            "Built around vfx_ink_swept_ribbon + vfx_ink_brush_wave + vfx_ink_splash_fan with dry-brush fiber dissolve.",
            "WhiteInkFlash negative-space impact frame mimics rice-paper calligraphy drama.",
            "85% deep sumi ink body + restrained gilded spine preserves oriental visual hierarchy.",
        ],
        "forbiddenAntiPatterns": ["No cel spheres/clouds", "No cyber scanlines or hard geometric hex frames"],
    }
    return _assemble_spec(
        intent=intent,
        style="ink_wash",
        display_suffix="Ink Wash",
        duration=dur,
        peak_time=float(gp["peakTime"]),
        meshes=meshes,
        textures=textures,
        materials=materials,
        layers=layers,
        impact_frame=impact_frame,
        layer_render_overrides=overrides,
        rationale=rationale,
        unreal_template="NS_OpenVFX_InkWashSlash",
        godot_node="GPUParticles3D",
    )


def build_melee_slash_cyber_glitch(intent: Dict[str, Any]) -> Tuple[Dict[str, Any], str]:
    """Cyber Glitch Melee Slash: holographic hex cutter ring + laser bisect edge + zero-G sliced voxel wake."""
    gp = intent["gameplay"]
    beats = intent["beats"]
    radius = float(gp["radius"])
    dur = max(0.7, float(gp["duration"]))
    r_scale = radius / 2.6
    allow_if = bool(beats["impact"]["allowImpactFrame"])
    imp_intensity = float(beats["impact"]["intensity"])
    cut_t = _round_num(max(0.025, float(beats["anticipation"]["duration"]) * 0.75), 4)

    cyan = _palette_pick(intent, "primary", [0.05, 0.94, 1.0, 1.0])
    magenta = _palette_pick(intent, "accent", [1.0, 0.14, 0.58, 1.0])
    backplate = _palette_pick(intent, "darkOutline", [0.04, 0.06, 0.13, 1.0])

    meshes = [
        _mesh_entry("vfx_cyber_hex_ring.obj", uv_convention="polar", notes="Holographic hex plasma cutter arc"),
        _mesh_entry("vfx_cyber_laser_beam.obj", uv_convention="ribbon_u_length", notes="Razor laser bisect cut line"),
        _mesh_entry("vfx_cyber_voxel_shard.obj", uv_convention="standard", notes="Zero-G sliced data blocks drifting in wake"),
    ]
    textures = [
        _tex_entry("style_cyber_hex_grid.png", "main", color_space="sRGB", wrap="repeat", alpha_is_transparency=True),
        _tex_entry("noise_voronoi_cells.png", "noise", color_space="linear", wrap="repeat"),
        _tex_entry("dissolve_crystalline_ice.png", "dissolve", color_space="linear", wrap="repeat"),
        _tex_entry("lut_lightning.png", "lut", color_space="sRGB", wrap="clamp", mipmaps=False),
    ]
    materials = [
        {
            "id": "mat_cyber_cutter_arc",
            "shaderContract": "cyber_polar",
            "blendMode": "alpha",
            "cullMode": "off",
            "colorTint": cyan,
            "emissionIntensity": 4.0,
            "useCustomStreams": True,
            "textures": {"main": "style_cyber_hex_grid", "dissolve": "dissolve_crystalline_ice", "lut": "lut_lightning"},
            "params": {
                "usePolarUv": True,
                "polarRadialScale": 2.4,
                "polarAngularScale": 6.0,
                "backplateColor": backplate,
                "backplateStrength": 0.62,
                "useScanlines": True,
                "scanlineFreq": 68.0,
                "useGlitch": True,
                "chromaticOffset": 0.018,
                "glitchStrength": 0.45,
                "dissolveSoftness": 0.01,
            },
        },
        {
            "id": "mat_cyber_laser_edge",
            "shaderContract": "fresnel_shield",
            "blendMode": "alpha",
            "cullMode": "off",
            "colorTint": magenta,
            "emissionIntensity": 4.4,
            "useCustomStreams": True,
            "textures": {"flow": "noise_voronoi_cells", "dissolve": "dissolve_crystalline_ice"},
            "params": {"coreColor": backplate, "fresnelPower": 2.0, "flowColor": magenta, "dissolveSoftness": 0.01},
        },
    ]
    layers = [
        {
            "id": "cyber_slash_hex_arc",
            "role": "mesh_emitter",
            "meshId": "vfx_cyber_hex_ring",
            "materialId": "mat_cyber_cutter_arc",
            "transform": {"position": [0.0, 1.15, 0.0], "rotationEuler": [6.0, 0.0, -16.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": cut_t, "lifetime": _round_num(dur * 0.55), "duration": dur},
            "emission": {"burstCount": 2, "rateOverTime": 0.0, "maxParticles": 4},
            "motion": {"speed": 0.0, "gravity": 0.0, "angularVelocity": 360.0, "startSize": _round_num(2.6 * r_scale), "shape": "point", "simulationSpace": "local", "alignment": "local"},
            "curves": {
                "scaleOverLifetime": [[0.0, 0.2], [0.10, 1.18], [0.28, 0.96], [0.46, 1.12], [1.0, 1.05]],
                "dissolveOverLifetime": [[0.0, 0.0], [0.55, 0.08], [1.0, 1.0]],
            },
        },
        {
            "id": "cyber_slash_laser_bisect",
            "role": "static_mesh",
            "meshId": "vfx_cyber_laser_beam",
            "materialId": "mat_cyber_laser_edge",
            "transform": {"position": [0.0, 1.18, _round_num(1.1 * r_scale)], "rotationEuler": [0.0, 0.0, 74.0], "scale": [0.28, _round_num(2.6 * r_scale), 0.28]},
            "timing": {"delay": cut_t, "lifetime": _round_num(dur * 0.36)},
            "curves": {"scaleOverLifetime": [[0.0, 0.1], [0.12, 1.2], [0.6, 0.8], [1.0, 0.0]]},
        },
        {
            "id": "cyber_slash_voxel_wake",
            "role": "mesh_emitter",
            "meshId": "vfx_cyber_voxel_shard",
            "materialId": "mat_cyber_cutter_arc",
            "transform": {"position": [0.0, 1.15, _round_num(0.9 * r_scale)], "rotationEuler": [0.0, 0.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": _round_num(cut_t + 0.02), "lifetime": [_round_num(dur * 0.55), _round_num(dur * 0.92)], "duration": dur},
            "emission": {"burstCount": 26, "rateOverTime": 0.0, "maxParticles": 48},
            "motion": {"speed": [3.5, 7.2], "gravity": 0.0, "drag": 4.5, "angularVelocity": [-180.0, 180.0], "startSize": [0.14, 0.32], "shape": "circle", "shapeRadius": _round_num(1.3 * r_scale), "simulationSpace": "local", "alignment": "local"},
            "curves": {"dissolveOverLifetime": [[0.0, 0.0], [0.55, 0.1], [1.0, 1.0]]},
        },
    ]
    impact_frame = {
        "enabled": allow_if,
        "style": "ChromaticTintFlash",
        "triggerDelay": _round_num(cut_t + 0.02),
        "flashDuration": 0.055,
        "flashIntensity": _round_num(0.72 * imp_intensity, 3),
        "shakeAmplitude": _round_num(0.05 * imp_intensity, 3),
        "shakeDuration": 0.10,
    }
    overrides = {
        "cyber_slash_hex_arc": {"renderMode": "mesh", "renderAlignment": "local", "startDelay": cut_t, "gravityModifier": 0.0},
        "cyber_slash_laser_bisect": {"renderMode": "mesh", "renderAlignment": "local", "startDelay": cut_t, "gravityModifier": 0.0},
        "cyber_slash_voxel_wake": {"renderMode": "mesh", "renderAlignment": "local", "startDelay": _round_num(cut_t + 0.02), "gravityModifier": 0.0},
    }
    rationale = {
        "thesis": "Cyberpunk data-blade slash using a hexagonal holographic plasma cutter, instantaneous laser bisect plane, RGB glitch pulse, and zero-gravity voxel wake.",
        "whyNotReskin": [
            "100% geometric meshes (vfx_cyber_hex_ring, vfx_cyber_laser_beam, vfx_cyber_voxel_shard) with zero organic ribbons or smoke.",
            "Zero gravity + 4.5 drag suspends sliced voxel bits before scanline dissolve.",
            "ChromaticTintFlash impact frame reinforces RGB dispersion identity.",
        ],
        "forbiddenAntiPatterns": ["No organic clouds or brush strokes", "No downward gravity debris"],
    }
    return _assemble_spec(
        intent=intent,
        style="cyber_glitch",
        display_suffix="Cyber Glitch",
        duration=dur,
        peak_time=float(gp["peakTime"]),
        meshes=meshes,
        textures=textures,
        materials=materials,
        layers=layers,
        impact_frame=impact_frame,
        layer_render_overrides=overrides,
        rationale=rationale,
        unreal_template="NS_OpenVFX_CyberLaserSlash",
        godot_node="GPUParticles3D",
    )


def build_melee_slash_dark_fantasy(intent: Dict[str, Any]) -> Tuple[Dict[str, Any], str]:
    """Dark Fantasy Melee Slash: tearing molten flame crown wake + gouged ground crack decal + air-shear heat haze + flying rock splinters."""
    gp = intent["gameplay"]
    beats = intent["beats"]
    radius = float(gp["radius"])
    dur = max(0.95, float(gp["duration"]) * 1.15)
    r_scale = radius / 2.6
    imp_intensity = float(beats["impact"]["intensity"])
    lut_file = ELEMENT_TO_LUT.get(intent["thematic"]["element"], "lut_fire.png")

    lava_orange = _palette_pick(intent, "secondary", [1.0, 0.34, 0.08, 1.0])
    molten_core = _palette_pick(intent, "primary", [1.0, 0.90, 0.65, 1.0])
    basalt_dark = _palette_pick(intent, "darkOutline", [0.12, 0.09, 0.09, 1.0])

    meshes = [
        _mesh_entry("vfx_fantasy_blast_crown.obj", uv_convention="spherical", notes="Jagged molten flame wake tearing along heavy cleave"),
        _mesh_entry("vfx_shattered_rock_chunk.obj", uv_convention="standard", notes="Gouged stone splinters launched with real gravity"),
        _mesh_entry("vfx_spiral_vortex_shell.obj", uv_convention="spherical", notes="Air-shearing heat haze shockwave"),
    ]
    textures = [
        _tex_entry("style_ground_cracks_decal.png", "decal", color_space="sRGB", wrap="clamp", alpha_is_transparency=True),
        _tex_entry("noise_warped_flame.png", "noise", color_space="linear", wrap="repeat"),
        _tex_entry("noise_voronoi_cracks.png", "noise", color_space="linear", wrap="repeat"),
        _tex_entry("distort_rg_turbulence.png", "distort", color_space="linear", wrap="repeat"),
        _tex_entry("dissolve_organic_fire.png", "dissolve", color_space="linear", wrap="repeat"),
        _tex_entry("mask_radial_soft_glow.png", "mask", color_space="linear", wrap="clamp"),
        _tex_entry("mask_radial_sharp_core.png", "mask", color_space="linear", wrap="clamp"),
        _tex_entry(lut_file, "lut", color_space="sRGB", wrap="clamp", mipmaps=False),
    ]
    materials = [
        {
            "id": "mat_fantasy_slash_fissure",
            "shaderContract": "ground_decal",
            "blendMode": "alpha",
            "cullMode": "front",
            "colorTint": basalt_dark,
            "emissionIntensity": 3.2,
            "textures": {"main": "style_ground_cracks_decal", "crack": "noise_voronoi_cracks", "dissolve": "dissolve_organic_fire"},
            "params": {"craterTint": basalt_dark, "emissiveColor": lava_orange, "crackThreshold": 0.38, "coolDownProgress": 0.30},
        },
        {
            "id": "mat_fantasy_slash_flame",
            "shaderContract": "flow_dissolve",
            "blendMode": "alpha",
            "cullMode": "off",
            "colorTint": lava_orange,
            "emissionIntensity": 3.3,
            "useCustomStreams": True,
            "textures": {"main": "noise_warped_flame", "distort": "distort_rg_turbulence", "dissolve": "dissolve_organic_fire", "lut": _stem_id(lut_file)},
            "params": {"distortStrength": 0.14, "dissolveSoftness": 0.14, "edgeWidth": 0.12, "edgeColor": molten_core},
        },
        {
            "id": "mat_fantasy_slash_haze",
            "shaderContract": "heat_haze",
            "blendMode": "alpha",
            "cullMode": "off",
            "colorTint": [1.0, 0.85, 0.72, 1.0],
            "useCustomStreams": True,
            "textures": {"distort": "distort_rg_turbulence", "mask": "mask_radial_soft_glow"},
            "params": {"distortStrength": 0.042, "chromaticOffset": 0.005, "depthAwareDistortion": True},
        },
        {
            "id": "mat_fantasy_slash_rocks",
            "shaderContract": "fresnel_shield",
            "blendMode": "opaque",
            "cullMode": "back",
            "colorTint": lava_orange,
            "emissionIntensity": 1.6,
            "textures": {"flow": "noise_voronoi_cracks"},
            "params": {"coreColor": basalt_dark, "fresnelPower": 3.0, "flowColor": lava_orange},
        },
    ]
    decal_size = [_round_num(radius * 1.9), 1.4, _round_num(radius * 1.2)]
    layers = [
        {
            "id": "fantasy_slash_ground_fissure",
            "role": "decal_projector",
            "materialId": "mat_fantasy_slash_fissure",
            "transform": {"position": [0.0, 0.0, _round_num(0.9 * r_scale)], "rotationEuler": [0.0, 0.0, 0.0], "scale": decal_size},
            "timing": {"delay": 0.03, "lifetime": dur},
            "decal": {"size": decal_size, "fadeDuration": _round_num(dur * 0.45), "projectionMode": "depth_volume"},
            "curves": {"alphaOverLifetime": [[0.0, 1.0], [0.65, 0.9], [1.0, 0.0]]},
        },
        {
            "id": "fantasy_slash_flame_wake",
            "role": "mesh_emitter",
            "meshId": "vfx_fantasy_blast_crown",
            "materialId": "mat_fantasy_slash_flame",
            "transform": {"position": [0.0, 1.05, _round_num(0.6 * r_scale)], "rotationEuler": [78.0, 0.0, -18.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": 0.02, "lifetime": _round_num(dur * 0.48), "duration": dur},
            "emission": {"burstCount": 1, "rateOverTime": 0.0, "maxParticles": 2},
            "motion": {"speed": 0.0, "gravity": 0.08, "angularVelocity": 180.0, "startSize": _round_num(2.1 * r_scale), "shape": "point", "simulationSpace": "local", "alignment": "local"},
            "curves": {
                "scaleOverLifetime": [[0.0, 0.35], [0.22, 1.25], [1.0, 1.45]],
                "dissolveOverLifetime": [[0.0, 0.0], [0.3, 0.15], [1.0, 1.0]],
            },
        },
        {
            "id": "fantasy_slash_air_haze",
            "role": "distortion_shell",
            "meshId": "vfx_spiral_vortex_shell",
            "materialId": "mat_fantasy_slash_haze",
            "transform": {"position": [0.0, 1.1, _round_num(0.8 * r_scale)], "rotationEuler": [0.0, 0.0, -18.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": 0.03, "lifetime": _round_num(dur * 0.44), "duration": dur},
            "emission": {"burstCount": 1, "rateOverTime": 0.0, "maxParticles": 2},
            "motion": {"speed": 0.0, "gravity": 0.0, "startSize": _round_num(2.2 * r_scale), "shape": "point", "simulationSpace": "local", "alignment": "local"},
            "curves": {
                "scaleOverLifetime": [[0.0, 0.4], [0.35, 1.3], [1.0, 1.8]],
                "custom1X": [[0.0, 0.0], [0.2, 1.0], [1.0, 0.0]],
            },
        },
        {
            "id": "fantasy_slash_rock_splinters",
            "role": "mesh_emitter",
            "meshId": "vfx_shattered_rock_chunk",
            "materialId": "mat_fantasy_slash_rocks",
            "transform": {"position": [0.0, 0.22, _round_num(1.1 * r_scale)], "rotationEuler": [0.0, 0.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": 0.04, "lifetime": [_round_num(dur * 0.48), _round_num(dur * 0.8)], "duration": dur},
            "emission": {"burstCount": 16, "rateOverTime": 0.0, "maxParticles": 32},
            "motion": {"speed": [5.5, 10.2], "gravity": 2.4, "drag": 0.35, "angularVelocity": [-300.0, 300.0], "startSize": [0.18, 0.42], "shape": "cone", "shapeAngle": 45.0, "simulationSpace": "world", "alignment": "local"},
            "curves": {"scaleOverLifetime": [[0.0, 1.0], [0.8, 0.9], [1.0, 0.0]]},
        },
        {
            "id": "fantasy_slash_embers",
            "role": "billboard_emitter",
            "materialId": "mat_fantasy_slash_flame",
            "transform": {"position": [0.0, 0.9, _round_num(0.9 * r_scale)], "rotationEuler": [0.0, 0.0, 0.0], "scale": [1.0, 1.0, 1.0]},
            "timing": {"delay": 0.05, "lifetime": [_round_num(dur * 0.55), _round_num(dur * 0.95)], "duration": dur},
            "emission": {"burstCount": 28, "rateOverTime": 0.0, "maxParticles": 48},
            "motion": {"speed": [2.4, 5.2], "gravity": -0.5, "noiseStrength": 0.75, "startSize": [0.1, 0.24], "shape": "circle", "shapeRadius": _round_num(1.2 * r_scale), "simulationSpace": "world", "alignment": "velocity"},
            "curves": {"alphaOverLifetime": [[0.0, 1.0], [0.75, 0.8], [1.0, 0.0]]},
        },
    ]
    impact_frame = {
        "enabled": False,
        "style": "None",
        "triggerDelay": 0.0,
        "flashDuration": 0.0,
        "flashIntensity": 0.0,
        "shakeAmplitude": _round_num(0.09 * imp_intensity, 3),
        "shakeDuration": 0.18,
    }
    overrides = {
        "fantasy_slash_ground_fissure": {"renderMode": "decal_volume", "renderAlignment": "world", "startDelay": 0.03, "decalScale": decal_size},
        "fantasy_slash_flame_wake": {"renderMode": "mesh", "renderAlignment": "local", "startDelay": 0.02, "gravityModifier": 0.08},
        "fantasy_slash_air_haze": {"renderMode": "mesh", "renderAlignment": "local", "startDelay": 0.03, "gravityModifier": 0.0},
        "fantasy_slash_rock_splinters": {"renderMode": "mesh", "renderAlignment": "local", "startDelay": 0.04, "gravityModifier": 2.4},
        "fantasy_slash_embers": {"renderMode": "stretched_billboard", "renderAlignment": "velocity", "stretchedLengthScale": 2.0, "startDelay": 0.05, "gravityModifier": -0.5},
    }
    rationale = {
        "thesis": "Dark-fantasy heavy greatsword cleave gouging a molten ground fissure decal, tearing a jagged flame wake, shearing air with heat haze, and launching real-gravity basalt splinters.",
        "whyNotReskin": [
            "Combines ground_decal + heat_haze + ballistic rock chunks (+2.4 gravity) + rising embers (-0.5 gravity).",
            "Heavy physical impact replaces cartoon fullscreen flash with damped camera weight.",
        ],
        "forbiddenAntiPatterns": ["No cel dark outlines", "No cyber scanlines", "No zero-gravity rocks"],
    }
    return _assemble_spec(
        intent=intent,
        style="dark_fantasy",
        display_suffix="Dark Fantasy",
        duration=dur,
        peak_time=float(gp["peakTime"]),
        meshes=meshes,
        textures=textures,
        materials=materials,
        layers=layers,
        impact_frame=impact_frame,
        layer_render_overrides=overrides,
        rationale=rationale,
        unreal_template="NS_OpenVFX_DarkFantasyCleave",
        godot_node="GPUParticles3D",
    )


# ---------------------------------------------------------------------------
# Builder dispatch registry
# ---------------------------------------------------------------------------

BuilderFn = Callable[[Dict[str, Any]], Tuple[Dict[str, Any], str]]

STYLE_BUILDERS: Dict[Tuple[str, str], BuilderFn] = {
    ("burst_explosion", "anime_cel"): build_burst_explosion_anime_cel,
    ("burst_explosion", "ink_wash"): build_burst_explosion_ink_wash,
    ("burst_explosion", "cyber_glitch"): build_burst_explosion_cyber_glitch,
    ("burst_explosion", "dark_fantasy"): build_burst_explosion_dark_fantasy,
    ("melee_slash", "anime_cel"): build_melee_slash_anime_cel,
    ("melee_slash", "ink_wash"): build_melee_slash_ink_wash,
    ("melee_slash", "cyber_glitch"): build_melee_slash_cyber_glitch,
    ("melee_slash", "dark_fantasy"): build_melee_slash_dark_fantasy,
}


def compile_intent_to_spec(intent: Dict[str, Any], style: str) -> Tuple[Dict[str, Any], str]:
    """Compile a validated Layer 1 intent dictionary into a style-native Layer 2 spec & rationale."""
    canon_style = normalize_style(style)
    errs = validate_intent(intent)
    if errs:
        raise ValueError("Invalid Layer 1 intent:\n  - " + "\n  - ".join(errs))

    archetype = intent["archetype"]
    key = (archetype, canon_style)
    if key not in STYLE_BUILDERS:
        supported = sorted({a for a, _ in STYLE_BUILDERS})
        raise NotImplementedError(
            f"No dedicated Style Director builder registered for archetype={archetype!r}, style={canon_style!r}. "
            f"Currently implemented archetypes: {supported}."
        )
    return STYLE_BUILDERS[key](intent)


# ---------------------------------------------------------------------------
# Asset resolution & compliant procedural placeholders (offline self-test mode)
# ---------------------------------------------------------------------------

def _write_obj(path: Path, positions: np.ndarray, uvs: np.ndarray, indices: np.ndarray, comment: str) -> None:
    """Write a guaranteed valid, unit-normalized, UV-mapped Wavefront .obj."""
    pos = np.asarray(positions, dtype=np.float64)
    uv = np.asarray(uvs, dtype=np.float64)
    idx = np.asarray(indices, dtype=np.int64)

    # Compute smooth vertex normals from triangle cross products
    nrm = np.zeros_like(pos)
    v0 = pos[idx[:, 0]]
    v1 = pos[idx[:, 1]]
    v2 = pos[idx[:, 2]]
    fn = np.cross(v1 - v0, v2 - v0)
    for k in range(3):
        np.add.at(nrm, idx[:, k], fn)
    lens = np.linalg.norm(nrm, axis=1, keepdims=True)
    bad = lens[:, 0] < 1e-8
    if np.any(bad):
        nrm[bad] = np.array([0.0, 1.0, 0.0])
        lens = np.linalg.norm(nrm, axis=1, keepdims=True)
    nrm = nrm / lens

    lines = [f"# OpenVFX Style Director procedural placeholder: {comment}"]
    for p in pos:
        lines.append(f"v {p[0]:.6f} {p[1]:.6f} {p[2]:.6f}")
    for t in uv:
        lines.append(f"vt {t[0]:.6f} {t[1]:.6f}")
    for n in nrm:
        lines.append(f"vn {n[0]:.6f} {n[1]:.6f} {n[2]:.6f}")
    for tri in idx:
        a, b, c = int(tri[0]) + 1, int(tri[1]) + 1, int(tri[2]) + 1
        lines.append(f"f {a}/{a}/{a} {b}/{b}/{b} {c}/{c}/{c}")

    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def _generate_placeholder_obj(mesh_filename: str, dst: Path) -> None:
    """Generate a silhouette-distinct, validator-compliant procedural OBJ placeholder."""
    stem = Path(mesh_filename).stem
    verts: List[Tuple[float, float, float]] = []
    uvs: List[Tuple[float, float]] = []
    tris: List[Tuple[int, int, int]] = []

    if stem == "vfx_cyber_octa_cage":
        verts = [(0, 1, 0), (1, 0, 0), (0, 0, 1), (-1, 0, 0), (0, 0, -1), (0, -1, 0)]
        uvs = [(0.5, 1.0), (0.0, 0.5), (0.25, 0.5), (0.5, 0.5), (0.75, 0.5), (0.5, 0.0)]
        tris = [(0, 2, 1), (0, 3, 2), (0, 4, 3), (0, 1, 4), (5, 1, 2), (5, 2, 3), (5, 3, 4), (5, 4, 1)]
    elif stem == "vfx_cyber_voxel_shard":
        s = 0.5
        verts = [
            (-s, -s, s), (s, -s, s), (s, s, s), (-s, s, s),
            (-s, -s, -s), (s, -s, -s), (s, s, -s), (-s, s, -s),
        ]
        uvs = [(0, 0), (1, 0), (1, 1), (0, 1), (0, 0), (1, 0), (1, 1), (0, 1)]
        tris = [
            (0, 1, 2), (0, 2, 3), (5, 4, 7), (5, 7, 6),
            (4, 0, 3), (4, 3, 7), (1, 5, 6), (1, 6, 2),
            (3, 2, 6), (3, 6, 7), (4, 5, 1), (4, 1, 0),
        ]
    elif stem == "vfx_cyber_hex_ring":
        sides = 6
        for i in range(sides + 1):
            ang = 2.0 * math.pi * (i % sides) / sides
            ca, sa = math.cos(ang), math.sin(ang)
            u = i / sides
            verts.append((0.68 * ca, 0.04, 0.68 * sa))
            uvs.append((u, 0.0))
            verts.append((1.0 * ca, 0.0, 1.0 * sa))
            uvs.append((u, 1.0))
        for i in range(sides):
            b = i * 2
            tris.append((b, b + 1, b + 3))
            tris.append((b, b + 3, b + 2))
    elif stem == "vfx_cyber_laser_beam":
        sides = 6
        for i in range(sides + 1):
            ang = 2.0 * math.pi * (i % sides) / sides
            ca, sa = math.cos(ang) * 0.22, math.sin(ang) * 0.22
            u = i / sides
            verts.append((ca, -1.0, sa))
            uvs.append((u, 0.0))
            verts.append((ca, 1.0, sa))
            uvs.append((u, 1.0))
        for i in range(sides):
            b = i * 2
            tris.append((b, b + 2, b + 3))
            tris.append((b, b + 3, b + 1))
    elif stem in ("vfx_ink_splash_fan", "vfx_ink_brush_wave"):
        segs = 12
        arc = math.radians(150.0 if stem == "vfx_ink_splash_fan" else 220.0)
        r_in = 0.22 if stem == "vfx_ink_splash_fan" else 0.55
        r_out = 1.05
        for i in range(segs + 1):
            t = i / segs
            ang = -0.5 * arc + t * arc
            ca, sa = math.cos(ang), math.sin(ang)
            lift = 0.25 * math.sin(t * math.pi) if stem == "vfx_ink_splash_fan" else 0.08 * math.sin(t * 2.0 * math.pi)
            verts.append((r_in * ca, 0.0, r_in * sa))
            uvs.append((t, 0.0))
            verts.append((r_out * ca, lift, r_out * sa))
            uvs.append((t, 1.0))
        for i in range(segs):
            b = i * 2
            tris.append((b, b + 1, b + 3))
            tris.append((b, b + 3, b + 2))
    elif stem == "vfx_cel_impact_spikes":
        # 8 radial 3D comic spikes around a compact core
        rays = 8
        verts.append((0.0, 0.35, 0.0))
        uvs.append((0.5, 1.0))
        verts.append((0.0, -0.35, 0.0))
        uvs.append((0.5, 0.0))
        for i in range(rays * 2):
            ang = math.pi * i / rays
            rad = 1.15 if i % 2 == 0 else 0.32
            y = 0.12 if i % 4 == 0 else (-0.12 if i % 2 == 0 else 0.0)
            verts.append((rad * math.cos(ang), y, rad * math.sin(ang)))
            uvs.append((i / (rays * 2), 0.5))
        ring_n = rays * 2
        for i in range(ring_n):
            a = 2 + i
            b = 2 + ((i + 1) % ring_n)
            tris.append((0, b, a))
            tris.append((1, a, b))
    else:
        # vfx_fantasy_blast_crown (jagged flared flame crown) or generic fallback
        segs = 16
        for i in range(segs + 1):
            t = i / segs
            ang = 2.0 * math.pi * (i % segs) / segs
            ca, sa = math.cos(ang), math.sin(ang)
            jagged = 1.15 if (i % 2 == 0) else 0.62
            verts.append((0.55 * ca, 0.0, 0.55 * sa))
            uvs.append((t, 0.0))
            verts.append((1.05 * ca, jagged, 1.05 * sa))
            uvs.append((t, 1.0))
        for i in range(segs):
            b = i * 2
            tris.append((b, b + 2, b + 3))
            tris.append((b, b + 3, b + 1))

    _write_obj(dst, np.array(verts), np.array(uvs), np.array(tris), stem)


def _generate_placeholder_png(tex_filename: str, dst: Path, size: int = 64) -> None:
    """Generate a valid CRC32-verified RGBA PNG placeholder using pure stdlib + NumPy."""
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float64)
    u = (xx + 0.5) / size * 2.0 - 1.0
    v = (yy + 0.5) / size * 2.0 - 1.0
    r = np.sqrt(u * u + v * v)
    ang = np.arctan2(v, u)

    stem = Path(tex_filename).stem
    if "ink" in stem:
        lobes = 0.55 + 0.28 * np.sin(ang * 5.0 + 0.4) + 0.12 * np.cos(ang * 11.0)
        alpha = np.clip((lobes - r) * 6.0, 0.0, 1.0)
        rgb = np.full((size, size, 3), 14, dtype=np.uint8)
    elif "cel" in stem:
        spikes = 0.48 + 0.36 * np.abs(np.cos(ang * 6.0))
        alpha = np.clip((spikes - r) * 9.0, 0.0, 1.0)
        rgb = np.zeros((size, size, 3), dtype=np.uint8)
        rgb[..., 0] = 255
        rgb[..., 1] = 210
        rgb[..., 2] = 64
    else:
        alpha = np.clip((0.88 - r) * 4.0, 0.0, 1.0)
        rgb = np.full((size, size, 3), 200, dtype=np.uint8)

    # Zero-out 1px border to satisfy transparent border hygiene
    alpha[0, :] = alpha[-1, :] = alpha[:, 0] = alpha[:, -1] = 0.0
    rgba = np.dstack([rgb, (alpha * 255.0).astype(np.uint8)])

    rows = [b"\x00" + rgba[y].tobytes() for y in range(size)]
    raw = b"".join(rows)

    def chunk(ctype: bytes, data: bytes) -> bytes:
        crc = zlib.crc32(ctype + data) & 0xFFFFFFFF
        return struct.pack(">I", len(data)) + ctype + data + struct.pack(">I", crc)

    ihdr = struct.pack(">IIBBBBB", size, size, 8, 6, 0, 0, 0)
    idat = zlib.compress(raw, level=6)
    blob = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", ihdr) + chunk(b"IDAT", idat) + chunk(b"IEND", b"")
    dst.parent.mkdir(parents=True, exist_ok=True)
    dst.write_bytes(blob)


def _index_asset_files(asset_root: Path) -> Tuple[Dict[str, Path], Dict[str, Path]]:
    """Index available .obj meshes and .png textures under _asset_inbox/ (read-only)."""
    mesh_index: Dict[str, Path] = {}
    tex_index: Dict[str, Path] = {}

    mesh_dir = asset_root / "vfx-meshes-glb"
    if mesh_dir.is_dir():
        for p in sorted(mesh_dir.rglob("*.obj")):
            mesh_index[p.name] = p

    # Priority order: stylized-hero-textures -> proc-textures
    for sub in ("stylized-hero-textures", "proc-textures"):
        t_dir = asset_root / sub
        if t_dir.is_dir():
            for p in sorted(t_dir.rglob("*.png")):
                tex_index.setdefault(p.name, p)

    return mesh_index, tex_index


def direct_bundle(
    intent_or_path: Any,
    style: str,
    out_dir: Path,
    *,
    asset_root: Optional[Path] = None,
    allow_placeholder_assets: bool = False,
) -> Path:
    """Compile a Layer 1 intent into a self-contained Layer 2 .vfxbundle directory."""
    if isinstance(intent_or_path, (str, Path)):
        intent = json.loads(Path(intent_or_path).read_text(encoding="utf-8"))
    elif isinstance(intent_or_path, dict):
        intent = intent_or_path
    else:
        raise TypeError("intent_or_path must be a dict or path to intent JSON")

    canon_style = normalize_style(style)
    spec, rationale_md = compile_intent_to_spec(intent, canon_style)

    bundle_dir = Path(out_dir).resolve()
    meshes_dir = bundle_dir / "meshes"
    textures_dir = bundle_dir / "textures"
    meshes_dir.mkdir(parents=True, exist_ok=True)
    textures_dir.mkdir(parents=True, exist_ok=True)

    inbox = Path(asset_root).resolve() if asset_root else (find_repo_root() / "_asset_inbox")
    mesh_index, tex_index = _index_asset_files(inbox)

    missing_assets: List[str] = []
    placeholders_used: List[str] = []

    for m in spec["assets"]["meshes"]:
        fname = Path(m["path"]).name
        dst = bundle_dir / m["path"]
        if fname in mesh_index:
            shutil.copy2(mesh_index[fname], dst)
        elif allow_placeholder_assets:
            _generate_placeholder_obj(fname, dst)
            placeholders_used.append(m["path"])
        else:
            missing_assets.append(f"mesh:{fname} (expected in {inbox / 'vfx-meshes-glb'})")

    for t in spec["assets"]["textures"]:
        fname = Path(t["path"]).name
        dst = bundle_dir / t["path"]
        if fname in tex_index:
            shutil.copy2(tex_index[fname], dst)
        elif allow_placeholder_assets:
            _generate_placeholder_png(fname, dst)
            placeholders_used.append(t["path"])
        else:
            missing_assets.append(
                f"texture:{fname} (expected in {inbox / 'stylized-hero-textures'} or {inbox / 'proc-textures'})"
            )

    if missing_assets:
        raise FileNotFoundError(
            "Missing required assets for bundle compilation (pass --allow-placeholder-assets for offline self-test):\n  - "
            + "\n  - ".join(missing_assets)
        )

    if placeholders_used:
        spec["metadata"]["designMetadata"]["placeholderAssets"] = placeholders_used
        rationale_md += (
            "\n## Asset Resolution Note\n\n"
            "Generated offline placeholder assets (to be replaced automatically once parallel asset files land in `_asset_inbox/`):\n"
            + "\n".join(f"- `{p}`" for p in placeholders_used)
            + "\n"
        )

    (bundle_dir / "vfx_spec.v1.json").write_text(
        json.dumps(spec, indent=2, ensure_ascii=False) + "\n",
        encoding="utf-8",
    )
    (bundle_dir / "design_rationale.md").write_text(rationale_md, encoding="utf-8")
    return bundle_dir


def direct_all_styles(
    intent_or_path: Any,
    out_root: Path,
    *,
    asset_root: Optional[Path] = None,
    allow_placeholder_assets: bool = False,
) -> Dict[str, Path]:
    """Compile a single Layer 1 intent into all 4 structurally distinct art styles."""
    if isinstance(intent_or_path, (str, Path)):
        intent = json.loads(Path(intent_or_path).read_text(encoding="utf-8"))
    else:
        intent = intent_or_path

    archetype = intent.get("archetype", "effect")
    out_path = Path(out_root)
    results: Dict[str, Path] = {}

    for style in DIRECTOR_STYLES:
        if out_path.suffix == ".vfxbundle":
            target = out_path.parent / f"{out_path.stem}_{style}.vfxbundle"
        else:
            target = out_path / f"designed_{archetype}_{style}.vfxbundle"
        results[style] = direct_bundle(
            intent,
            style,
            target,
            asset_root=asset_root,
            allow_placeholder_assets=allow_placeholder_assets,
        )
    return results


def main(argv: Optional[Sequence[str]] = None) -> int:
    parser = argparse.ArgumentParser(
        description="OpenVFX v3 Style Design Director: compile Layer 1 intent JSON into style-native Layer 2 .vfxbundle(s)."
    )
    parser.add_argument("--intent", type=Path, required=True, help="Path to Layer 1 vfx_intent.v1.json")
    parser.add_argument(
        "--style",
        type=str,
        required=True,
        help="Target style: anime_cel | ink_wash | cyber_glitch | dark_fantasy | all",
    )
    parser.add_argument(
        "--out",
        type=Path,
        required=True,
        help="Output .vfxbundle path (single style) or parent directory (when --style all)",
    )
    parser.add_argument(
        "--asset-root",
        type=Path,
        default=None,
        help="Optional override for _asset_inbox root directory",
    )
    parser.add_argument(
        "--allow-placeholder-assets",
        action="store_true",
        help="Generate schema/validator-compliant placeholder .obj/.png when locked parallel assets are not yet on disk",
    )
    parser.add_argument(
        "--no-validate",
        action="store_true",
        help="Skip automatic bundle_validator.py post-check",
    )
    args = parser.parse_args(argv)

    if args.style.strip().lower() == "all":
        bundles = direct_all_styles(
            args.intent,
            args.out,
            asset_root=args.asset_root,
            allow_placeholder_assets=args.allow_placeholder_assets,
        )
    else:
        canon = normalize_style(args.style)
        bundles = {
            canon: direct_bundle(
                args.intent,
                canon,
                args.out,
                asset_root=args.asset_root,
                allow_placeholder_assets=args.allow_placeholder_assets,
            )
        }

    all_ok = True
    for style_name, bdir in bundles.items():
        if args.no_validate:
            print(f"[StyleDirector] BUILT {style_name:12s} -> {bdir}")
            continue
        rep = validate_bundle(bdir)
        ok = rep.passed and len(rep.errors) == 0 and len(rep.warnings) == 0
        tag = "PASS" if ok else "FAIL"
        print(
            f"[StyleDirector] {tag} | {style_name:12s} | meshes={len(rep.mesh_stats)} "
            f"textures={len(rep.texture_stats)} errors={len(rep.errors)} warnings={len(rep.warnings)} -> {bdir}"
        )
        for w in rep.warnings:
            print(f"  [WARN] {w}")
        for e in rep.errors:
            print(f"  [FAIL] {e}")
        if not ok:
            all_ok = False

    return 0 if all_ok else 1


if __name__ == "__main__":
    raise SystemExit(main())
