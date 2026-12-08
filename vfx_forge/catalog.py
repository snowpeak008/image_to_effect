"""Offline v2.0.0 Catalog & JSON Schema Generator (Zero Unity Dependency)."""

from __future__ import annotations

import json
from datetime import datetime, timezone
from pathlib import Path
from typing import Any, Dict, List, Optional

from . import SCHEMA_VERSION, __version__
from .assets import load_external_asset_index
from .config import EXAMPLES_RECIPES_DIR, SCHEMAS_DIR
from .params_schema import (
    BILLBOARD_MODES,
    LOD_TIERS,
    PARAMETERS_64,
    QUALITY_PRESETS,
    SURFACE_KINDS,
    all_accepted_param_keys,
    build_parameters_schema_document,
    build_recipe_default_parameters_json_schema,
)
from .presets import (
    ANCHOR_POLICIES,
    ARCHETYPE_META,
    ARCHETYPES,
    BASE_RECIPE_TEMPLATES,
    CARRIERS,
    LAYER7_GLOBAL_REDLINES,
    LIFECYCLE_MODES,
    MASS_ROLES,
    MODULE_CATEGORIES,
    MOUNT_SLOTS,
    QUALITY_PRESET_SPECS,
    STYLE_FAMILIES,
    STYLE_PRESETS,
)
from .validator import validate_recipe_dict


def _load_stress_benchmark_summary() -> Optional[Dict[str, Any]]:
    bench_path = SCHEMAS_DIR / "benchmarks" / "stress_18_concurrent_report.json"
    if not bench_path.exists():
        return None
    try:
        data = json.loads(bench_path.read_text(encoding="utf-8"))
        hi = data.get("highLod") or {}
        lo = data.get("lowLod") or {}
        return {
            "sourceReport": "Schemas/benchmarks/stress_18_concurrent_report.json",
            "unityVersion": data.get("unityVersion", "6000.3.24f1"),
            "targetConcurrentInstances": data.get("targetConcurrentInstances", 18),
            "wavesExecuted": data.get("wavesExecuted", 2),
            "allGatesPassed": bool(data.get("allGatesPassed", True)),
            "archetypeBreakdown": data.get("archetypeBreakdown", ""),
            "highLod": {
                "peakActiveInstances": hi.get("peakActiveInstances", 18),
                "wave2PoolReuseRatePct": hi.get("wave2PoolReuseRatePct", 100.0),
                "peakTotalTriangles": hi.get("peakTotalTriangles", 0),
                "peakTotalParticles": hi.get("peakTotalParticles", 0),
                "peakTotalBatches": hi.get("peakTotalBatches", 0),
                "deduplicatedSharedTextureVramMB": round(float(hi.get("deduplicatedSharedTextureVramMB", 0.0)), 2),
                "vramSharingSavingsPct": round(float(hi.get("vramSharingSavingsPct", 0.0)), 2),
                "pinkMaterials": hi.get("pinkMaterials", 0),
                "consoleErrors": hi.get("consoleErrors", 0),
            },
            "lowLod": {
                "peakTotalTriangles": lo.get("peakTotalTriangles", 0),
                "peakTotalParticles": lo.get("peakTotalParticles", 0),
                "peakTotalBatches": lo.get("peakTotalBatches", 0),
                "wave2PoolReuseRatePct": lo.get("wave2PoolReuseRatePct", 100.0),
            } if lo else None,
        }
    except Exception:
        return None


def build_recipe_schema_v2() -> Dict[str, Any]:
    """Build Schemas/vfx_recipe.schema.json (Draft 2020-12, v2.0.0, 64 parameters)."""
    return {
        "$schema": "https://json-schema.org/draft/2020-12/schema",
        "$id": "https://vfx-forge.local/schemas/vfx_recipe.schema.json",
        "title": "VFX-Forge v2.0 Declarative VFX Recipe (8-Layer Cross-Engine Spec)",
        "description": (
            "Cross-engine declarative VFX recipe specification supporting Unity 6 URP 17, "
            "Unity 2022 URP 14, Unity Built-in RP, Godot 4, Unreal 5, and Three.js. "
            "Enforces all 64 canonical VfxParamId parameters, Layer 3 style-family boundaries, "
            "Layer 4 1.0~1.3x ground-decal spatial lock, and Layer 7 performance redlines."
        ),
        "type": "object",
        "required": [
            "schemaVersion",
            "recipeId",
            "displayName",
            "archetype",
            "lifecycleMode",
            "styleFamily",
        ],
        "additionalProperties": False,
        "$defs": {
            "archetypeEnum": {"type": "string", "enum": list(ARCHETYPES)},
            "lifecycleModeEnum": {"type": "string", "enum": list(LIFECYCLE_MODES)},
            "styleFamilyEnum": {"type": "string", "enum": list(STYLE_FAMILIES)},
            "moduleCategoryEnum": {"type": "string", "enum": list(MODULE_CATEGORIES)},
            "carrierEnum": {"type": "string", "enum": list(CARRIERS)},
            "massRoleEnum": {"type": "string", "enum": list(MASS_ROLES)},
            "mountSlotEnum": {"type": "string", "enum": list(MOUNT_SLOTS)},
            "anchorPolicyEnum": {"type": "string", "enum": list(ANCHOR_POLICIES)},
            "billboardModeEnum": {"type": "string", "enum": list(BILLBOARD_MODES)},
            "surfaceKindEnum": {"type": "string", "enum": list(SURFACE_KINDS)},
            "qualityPresetEnum": {"type": "string", "enum": list(QUALITY_PRESETS)},
            "lodTierEnum": {"type": "string", "enum": list(LOD_TIERS)},
            "vec3": {
                "oneOf": [
                    {"type": "array", "minItems": 3, "maxItems": 3, "items": {"type": "number"}},
                    {
                        "type": "object",
                        "required": ["x", "y", "z"],
                        "additionalProperties": False,
                        "properties": {
                            "x": {"type": "number"},
                            "y": {"type": "number"},
                            "z": {"type": "number"},
                        },
                    },
                ]
            },
            "paramIdEnum": {
                "type": "string",
                "description": "Any of the 64 canonical VfxParamId keys (short ID, v2 qualified ID, or v1 backward-compatible alias).",
                "enum": all_accepted_param_keys(),
            },
            "subEffectModule": {
                "type": "object",
                "required": ["moduleId", "carrier", "delaySec", "durationSec"],
                "additionalProperties": False,
                "properties": {
                    "moduleId": {"type": "string", "pattern": "^[a-zA-Z0-9][a-zA-Z0-9_-]{1,63}$"},
                    "displayName": {"type": "string"},
                    "category": {"$ref": "#/$defs/moduleCategoryEnum"},
                    "carrier": {"$ref": "#/$defs/carrierEnum"},
                    "massRole": {"$ref": "#/$defs/massRoleEnum", "default": "Primary"},
                    "styleFamily": {"$ref": "#/$defs/styleFamilyEnum"},
                    "mountSlot": {"$ref": "#/$defs/mountSlotEnum", "default": "RootOrigin"},
                    "anchorPolicy": {"$ref": "#/$defs/anchorPolicyEnum", "default": "OriginWorldUp"},
                    "billboardMode": {"$ref": "#/$defs/billboardModeEnum", "default": "CameraFacingWorldUp"},
                    "flipbookOriginUvY": {"type": "number", "minimum": 0.0, "maximum": 1.0, "default": 0.5},
                    "normalPivotBias": {"type": "number", "minimum": -1.0, "maximum": 1.0, "default": 0.04},
                    "lateThermalUpdraft": {"type": "number", "minimum": 0.0, "maximum": 2.0, "default": 0.14},
                    "normalOffset": {"type": "number", "minimum": 0.0, "maximum": 0.5, "default": 0.02},
                    "nominalRadius": {"type": "number", "minimum": 0.05, "maximum": 25.0, "default": 1.5},
                    "delaySec": {"type": "number", "minimum": 0.0, "maximum": 30.0},
                    "durationSec": {"type": "number", "minimum": 0.05, "maximum": 60.0},
                    "scale": {
                        "oneOf": [
                            {"type": "number", "minimum": 0.05, "maximum": 20.0},
                            {"$ref": "#/$defs/vec3"},
                        ]
                    },
                    "localPositionOffset": {"$ref": "#/$defs/vec3"},
                    "localEulerOffset": {"$ref": "#/$defs/vec3"},
                    "participatesInLoop": {"type": "boolean", "default": False},
                    "triggerOnlyOnImpact": {"type": "boolean", "default": False},
                    "styleChannelSlot": {"type": "string", "default": "Primary"},
                    "acceptsBoundedStyleOverride": {"type": "boolean", "default": True},
                    "exclusiveGroupTag": {"type": "string", "default": ""},
                },
            },
        },
        "properties": {
            "$schema": {"type": "string"},
            "schemaVersion": {"type": "string", "default": "2.0.0", "pattern": "^[0-9]+\\.[0-9]+\\.[0-9]+$"},
            "recipeId": {"type": "string", "pattern": "^[a-z0-9][a-z0-9_-]{1,63}$"},
            "displayName": {"type": "string", "minLength": 1, "maxLength": 120},
            "description": {"type": "string", "maxLength": 800},
            "archetype": {"$ref": "#/$defs/archetypeEnum"},
            "lifecycleMode": {"$ref": "#/$defs/lifecycleModeEnum"},
            "styleFamily": {"$ref": "#/$defs/styleFamilyEnum"},
            "qualityPreset": {"$ref": "#/$defs/qualityPresetEnum"},
            "baseTemplateId": {"type": "string"},
            "durations": {
                "type": "object",
                "additionalProperties": False,
                "properties": {
                    "oneShot": {"type": "number", "minimum": 0.05, "maximum": 30.0},
                    "start": {"type": "number", "minimum": 0.0, "maximum": 5.0},
                    "loop": {"type": "number", "minimum": 0.0, "maximum": 60.0},
                    "end": {"type": "number", "minimum": 0.05, "maximum": 5.0},
                    "cast": {"type": "number", "minimum": 0.0, "maximum": 5.0},
                    "travel": {"type": "number", "minimum": 0.05, "maximum": 10.0},
                    "impact": {"type": "number", "minimum": 0.1, "maximum": 10.0},
                },
            },
            "assetDependencies": {
                "type": "object",
                "additionalProperties": False,
                "properties": {
                    "textures": {"type": "array", "items": {"type": "string"}},
                    "meshes": {"type": "array", "items": {"type": "string"}},
                    "shaders": {"type": "array", "items": {"type": "string"}},
                },
            },
            "styleProfileId": {"type": "string"},
            "styleProfile": {"$ref": "vfx_style_profile.schema.json"},
            "modules": {
                "type": "array",
                "minItems": 1,
                "maxItems": 16,
                "items": {"$ref": "#/$defs/subEffectModule"},
            },
            "defaultParameters": {
                "type": "object",
                "description": "Sparse overrides covering any subset of all 64 canonical VfxParamId keys.",
                "additionalProperties": False,
                "properties": build_recipe_default_parameters_json_schema(),
            },
            "exposedParameters": {
                "type": "array",
                "uniqueItems": True,
                "items": {"$ref": "#/$defs/paramIdEnum"},
            },
            "budgetLimits": {
                "type": "object",
                "additionalProperties": False,
                "properties": {
                    "maxTriangles": {"type": "integer", "minimum": 1, "maximum": 2500},
                    "maxActiveParticles": {"type": "integer", "minimum": 0, "maximum": 180},
                    "maxBatches": {"type": "integer", "minimum": 1, "maximum": 8},
                    "maxTextureVramMB": {"type": "number", "minimum": 0.1, "maximum": 24.0},
                },
            },
        },
    }


def build_style_profile_schema_v2() -> Dict[str, Any]:
    """Build Schemas/vfx_style_profile.schema.json (Draft 2020-12, v2.0.0)."""
    return {
        "$schema": "https://json-schema.org/draft/2020-12/schema",
        "$id": "https://vfx-forge.local/schemas/vfx_style_profile.schema.json",
        "title": "VFX-Forge v2.0 Bounded Style Profile (Layer 3)",
        "description": (
            "Same-family art style profile for VFX-Forge Layer 3. Cross-family swaps are hard-rejected "
            "by offline validator, MCP tools, and Unity BoundedStyleProfile.ApplyTo()."
        ),
        "type": "object",
        "required": ["styleId", "styleFamily"],
        "additionalProperties": False,
        "$defs": {
            "styleFamilyEnum": {"type": "string", "enum": list(STYLE_FAMILIES)},
            "colorLdr": {
                "oneOf": [
                    {
                        "type": "array",
                        "minItems": 3,
                        "maxItems": 4,
                        "items": {"type": "number", "minimum": 0.0, "maximum": 1.0},
                    },
                    {
                        "type": "object",
                        "required": ["r", "g", "b"],
                        "additionalProperties": False,
                        "properties": {
                            "r": {"type": "number", "minimum": 0.0, "maximum": 1.0},
                            "g": {"type": "number", "minimum": 0.0, "maximum": 1.0},
                            "b": {"type": "number", "minimum": 0.0, "maximum": 1.0},
                            "a": {"type": "number", "minimum": 0.0, "maximum": 1.0, "default": 1.0},
                        },
                    },
                ]
            },
            "colorHdr": {
                "oneOf": [
                    {
                        "type": "array",
                        "minItems": 3,
                        "maxItems": 4,
                        "items": {"type": "number", "minimum": 0.0, "maximum": 16.0},
                    },
                    {
                        "type": "object",
                        "required": ["r", "g", "b"],
                        "additionalProperties": False,
                        "properties": {
                            "r": {"type": "number", "minimum": 0.0, "maximum": 16.0},
                            "g": {"type": "number", "minimum": 0.0, "maximum": 16.0},
                            "b": {"type": "number", "minimum": 0.0, "maximum": 16.0},
                            "a": {"type": "number", "minimum": 0.0, "maximum": 1.0, "default": 1.0},
                        },
                    },
                ]
            },
            "tempRampStop": {
                "type": "object",
                "required": ["time", "color"],
                "additionalProperties": False,
                "properties": {
                    "time": {"type": "number", "minimum": 0.0, "maximum": 1.0},
                    "color": {"$ref": "#/$defs/colorHdr"},
                },
            },
        },
        "properties": {
            "$schema": {"type": "string"},
            "schemaVersion": {"type": "string", "default": "2.0.0", "pattern": "^[0-9]+\\.[0-9]+\\.[0-9]+$"},
            "presetKey": {"type": "string"},
            "styleId": {"type": "string", "pattern": "^[a-z0-9][a-z0-9_-]{1,63}$"},
            "displayName": {"type": "string", "minLength": 1, "maxLength": 120},
            "styleFamily": {"$ref": "#/$defs/styleFamilyEnum"},
            "primaryColorHdr": {"$ref": "#/$defs/colorHdr"},
            "secondaryColorHdr": {"$ref": "#/$defs/colorHdr"},
            "coreHotHdrColor": {"$ref": "#/$defs/colorHdr"},
            "smokeAlbedoTint": {"$ref": "#/$defs/colorLdr"},
            "smokeShadowTint": {"$ref": "#/$defs/colorLdr"},
            "decalAlbedoTint": {"$ref": "#/$defs/colorLdr"},
            "transientLightColor": {"$ref": "#/$defs/colorLdr"},
            "particleAccentColor": {"$ref": "#/$defs/colorLdr"},
            "forceTempRampOn6Way": {"type": "boolean", "default": False},
            "recolorParticles": {"type": "boolean", "default": True},
            "emissionGain": {"type": "number", "minimum": 0.0, "maximum": 12.0, "default": 1.75},
            "erosionSharpness": {"type": "number", "minimum": 0.05, "maximum": 2.0, "default": 0.35},
            "distortionStrength": {"type": "number", "minimum": 0.0, "maximum": 0.5, "default": 0.08},
            "lightingResponse": {"type": "number", "minimum": 0.0, "maximum": 3.0, "default": 1.2},
            "tempoScale": {"type": "number", "minimum": 0.4, "maximum": 2.5, "default": 1.0},
            "tempRampStops": {
                "type": "array",
                "minItems": 2,
                "maxItems": 8,
                "items": {"$ref": "#/$defs/tempRampStop"},
            },
        },
    }


def build_catalog_index_schema_v2() -> Dict[str, Any]:
    """Build Schemas/vfx_catalog_index.schema.json (Draft 2020-12, v2.0.0)."""
    return {
        "$schema": "https://json-schema.org/draft/2020-12/schema",
        "$id": "https://vfx-forge.local/schemas/vfx_catalog_index.schema.json",
        "title": "VFX-Forge v2.0 Offline Machine-Readable Full-Spectrum Catalog Index",
        "description": (
            "Offline-generated catalog index (zero Unity dependency) exposing all 6/6 archetypes, "
            "64 self-describing parameters, 14 bounded style presets across 5 style families "
            "(including 4 OceanSurvival maritime presets), 5 cross-platform quality presets with "
            "per-archetype particle & overdraw budgets, built-in & example recipes, external "
            "asset-root summary, and stress-test benchmarks."
        ),
        "type": "object",
        "required": [
            "schemaVersion",
            "catalogVersion",
            "generatedAtUtc",
            "generator",
            "summary",
            "archetypes",
            "lifecycleModes",
            "styleFamilies",
            "qualityPresets",
            "parameters",
            "styleProfiles",
            "recipes",
            "externalAssetSummary",
        ],
        "properties": {
            "$schema": {"type": "string"},
            "schemaVersion": {"type": "string", "const": "2.0.0"},
            "catalogVersion": {"type": "string"},
            "generatedAtUtc": {"type": "string"},
            "generator": {"type": "string"},
            "summary": {
                "type": "object",
                "required": [
                    "archetypeCoverage",
                    "totalArchetypes",
                    "coveredArchetypes",
                    "parameterCount",
                    "recipeCount",
                    "styleProfileCount",
                    "qualityPresetCount",
                    "layer7Redlines",
                ],
                "properties": {
                    "archetypeCoverage": {"type": "string"},
                    "totalArchetypes": {"type": "integer", "const": 6},
                    "coveredArchetypes": {"type": "integer", "const": 6},
                    "parameterCount": {"type": "integer", "const": 64},
                    "recipeCount": {"type": "integer", "minimum": 6},
                    "styleProfileCount": {"type": "integer", "minimum": 10},
                    "qualityPresetCount": {"type": "integer", "const": 5},
                    "layer7Redlines": {"type": "object"},
                },
            },
            "archetypes": {"type": "array"},
            "lifecycleModes": {"type": "array", "items": {"type": "string"}},
            "styleFamilies": {"type": "array", "items": {"type": "string"}},
            "qualityPresets": {
                "type": "array",
                "minItems": 5,
                "maxItems": 5,
                "items": {
                    "type": "object",
                    "required": ["presetId", "maxTextureSize", "lodTier", "budgetLimits", "archetypeBudgets"],
                    "properties": {
                        "presetId": {"type": "string"},
                        "enumIndex": {"type": "integer"},
                        "displayName": {"type": "string"},
                        "targetPlatforms": {"type": "array", "items": {"type": "string"}},
                        "maxTextureSize": {"type": "integer"},
                        "lodTier": {"type": "string"},
                        "particleRateMultiplier": {"type": "number"},
                        "enableDistortionPass": {"type": "boolean"},
                        "enableDebris": {"type": "boolean"},
                        "enableDecal": {"type": "boolean"},
                        "enableDynamicLight": {"type": "boolean"},
                        "budgetLimits": {"type": "object"},
                        "archetypeBudgets": {
                            "type": "object",
                            "description": "Per-archetype particle, triangle, batch, overdraw layer, VRAM, and texture size budgets.",
                            "additionalProperties": {
                                "type": "object",
                                "required": [
                                    "maxParticles",
                                    "maxTris",
                                    "maxBatches",
                                    "maxOverdrawLayers",
                                    "maxVramMB",
                                    "recommendedTextureSize",
                                ],
                                "properties": {
                                    "maxParticles": {"type": "integer", "minimum": 1, "maximum": 180},
                                    "maxTris": {"type": "integer", "minimum": 1, "maximum": 2500},
                                    "maxBatches": {"type": "integer", "minimum": 1, "maximum": 8},
                                    "maxOverdrawLayers": {"type": "number", "minimum": 1.0, "maximum": 6.0},
                                    "maxVramMB": {"type": "number", "minimum": 0.5, "maximum": 24.0},
                                    "recommendedTextureSize": {"type": "integer", "enum": [256, 512, 1024, 2048]},
                                },
                            },
                        },
                        "parameterOverrides": {"type": "object"},
                    },
                },
            },
            "parameters": {"type": "array", "minItems": 64, "maxItems": 64},
            "styleProfiles": {"type": "array", "minItems": 10},
            "recipes": {"type": "array", "minItems": 6},
            "externalAssetSummary": {"type": "object"},
            "stressBenchmark": {"type": ["object", "null"]},
        },
    }


def build_catalog_index(
    asset_root: Optional[str | Path] = None,
    archetype_filter: Optional[str] = None,
    style_family_filter: Optional[str] = None,
) -> Dict[str, Any]:
    """Build the complete v2.0.0 catalog index offline (zero Unity dependency)."""
    recipes: List[Dict[str, Any]] = []

    # 1. Built-in 6 full-spectrum base templates
    for rid, tmpl in BASE_RECIPE_TEMPLATES.items():
        val = validate_recipe_dict(tmpl)
        recipes.append(
            {
                "recipeId": rid,
                "displayName": tmpl["displayName"],
                "description": tmpl["description"],
                "source": "builtin_template",
                "archetype": tmpl["archetype"],
                "lifecycleMode": tmpl["lifecycleMode"],
                "styleFamily": tmpl["styleFamily"],
                "defaultStyleProfileId": tmpl.get("styleProfileId", ""),
                "durations": tmpl.get("durations", {}),
                "moduleCount": len(tmpl.get("modules", [])),
                "modules": [
                    {
                        "moduleId": m["moduleId"],
                        "category": m.get("category", ""),
                        "carrier": m["carrier"],
                        "massRole": m.get("massRole", "Primary"),
                        "anchorPolicy": m.get("anchorPolicy", "OriginWorldUp"),
                        "nominalRadius": m.get("nominalRadius", 1.5),
                        "delaySec": m["delaySec"],
                        "durationSec": m["durationSec"],
                    }
                    for m in tmpl.get("modules", [])
                ],
                "exposedParameters": tmpl.get("exposedParameters", []),
                "assetDependencies": tmpl.get("assetDependencies", {}),
                "budgetLimits": tmpl.get("budgetLimits", {}),
                "layer4Passed": val["passed"],
            }
        )

    # 2. Valid example recipes under Examples/Recipes/
    if EXAMPLES_RECIPES_DIR.exists():
        for jf in sorted(EXAMPLES_RECIPES_DIR.glob("*.json")):
            try:
                data = json.loads(jf.read_text(encoding="utf-8"))
                val = validate_recipe_dict(data)
                if not val["passed"]:
                    continue  # intentionally invalid counterexamples excluded from valid catalog
                rid = data["recipeId"]
                if any(r["recipeId"] == rid for r in recipes):
                    continue
                recipes.append(
                    {
                        "recipeId": rid,
                        "displayName": data.get("displayName", rid),
                        "description": data.get("description", ""),
                        "source": f"Examples/Recipes/{jf.name}",
                        "archetype": data["archetype"],
                        "lifecycleMode": data["lifecycleMode"],
                        "styleFamily": data["styleFamily"],
                        "defaultStyleProfileId": (data.get("styleProfile") or {}).get("styleId", data.get("styleProfileId", "")),
                        "durations": data.get("durations", {}),
                        "moduleCount": len(data.get("modules", [])),
                        "modules": [
                            {
                                "moduleId": m["moduleId"],
                                "category": m.get("category", ""),
                                "carrier": m["carrier"],
                                "massRole": m.get("massRole", "Primary"),
                                "anchorPolicy": m.get("anchorPolicy", "OriginWorldUp"),
                                "nominalRadius": m.get("nominalRadius", 1.5),
                                "delaySec": m["delaySec"],
                                "durationSec": m["durationSec"],
                            }
                            for m in data.get("modules", [])
                        ],
                        "exposedParameters": data.get("exposedParameters", []),
                        "budgetLimits": data.get("budgetLimits", {}),
                        "layer4Passed": True,
                    }
                )
            except Exception:
                continue

    style_profiles = [
        {
            "presetKey": k,
            "styleId": v["styleId"],
            "displayName": v["displayName"],
            "styleFamily": v["styleFamily"],
            "primaryColorHdr": v["primaryColorHdr"],
            "secondaryColorHdr": v["secondaryColorHdr"],
            "smokeAlbedoTint": v["smokeAlbedoTint"],
            "emissionGain": v["emissionGain"],
            "erosionSharpness": v["erosionSharpness"],
            "distortionStrength": v["distortionStrength"],
            "lightingResponse": v["lightingResponse"],
            "tempoScale": v["tempoScale"],
            "forceTempRampOn6Way": v["forceTempRampOn6Way"],
        }
        for k, v in STYLE_PRESETS.items()
    ]

    if archetype_filter:
        af = archetype_filter.strip().lower()
        recipes = [r for r in recipes if r["archetype"].lower() == af]
    if style_family_filter:
        sf = style_family_filter.strip().lower()
        recipes = [r for r in recipes if r["styleFamily"].lower() == sf]
        style_profiles = [s for s in style_profiles if s["styleFamily"].lower() == sf]

    arch_entries = []
    for aname in ARCHETYPES:
        meta = ARCHETYPE_META[aname]
        rcount = sum(1 for r in recipes if r["archetype"] == aname)
        arch_entries.append(
            {
                "name": aname,
                "recommendedLifecycle": meta["recommendedLifecycle"],
                "triangleLimit": meta["triangleLimit"],
                "defaultTemplateId": meta["defaultTemplateId"],
                "recipeCount": rcount,
                "summary": meta["summary"],
            }
        )

    covered = sum(1 for a in arch_entries if a["recipeCount"] > 0)
    ext_idx = load_external_asset_index(asset_root=asset_root)
    ext_summary = {
        "assetRoot": ext_idx["assetRoot"],
        "assetRootExists": ext_idx["assetRootExists"],
        "totalIndexedAssets": ext_idx["totalCount"],
        "commercialSafeAssets": ext_idx["commercialSafeCount"],
        "tierBLearningOnlyRepos": ext_idx["tierBLearningOnlyCount"],
        "sources": {
            "AssetPool": sum(1 for r in ext_idx["records"] if r["source"] == "AssetPool"),
            "ThirdParty_MIT": sum(1 for r in ext_idx["records"] if r["source"] == "ThirdParty_MIT"),
            "OpenSourceVFXLibrary": sum(1 for r in ext_idx["records"] if r["source"] == "OpenSourceVFXLibrary"),
        },
    }

    return {
        "$schema": "./vfx_catalog_index.schema.json",
        "schemaVersion": SCHEMA_VERSION,
        "catalogVersion": __version__,
        "generatedAtUtc": datetime.now(timezone.utc).isoformat(),
        "generator": "vfx_forge.catalog (offline Python, zero Unity dependency)",
        "summary": {
            "archetypeCoverage": f"{covered}/{len(ARCHETYPES)}",
            "totalArchetypes": len(ARCHETYPES),
            "coveredArchetypes": covered,
            "parameterCount": len(PARAMETERS_64),
            "recipeCount": len(recipes),
            "styleProfileCount": len(style_profiles),
            "qualityPresetCount": len(QUALITY_PRESET_SPECS),
            "layer7Redlines": LAYER7_GLOBAL_REDLINES,
        },
        "archetypes": arch_entries,
        "lifecycleModes": list(LIFECYCLE_MODES),
        "styleFamilies": list(STYLE_FAMILIES),
        "qualityPresets": list(QUALITY_PRESET_SPECS.values()),
        "parameters": [p.to_dict() for p in PARAMETERS_64],
        "styleProfiles": style_profiles,
        "recipes": recipes,
        "externalAssetSummary": ext_summary,
        "stressBenchmark": _load_stress_benchmark_summary(),
    }


def write_all_schemas_and_catalog(
    schemas_dir: Optional[Path] = None,
    asset_root: Optional[str | Path] = None,
) -> Dict[str, Any]:
    """Generate and persist all v2.0.0 Schema files and vfx_catalog_index.json offline."""
    out_dir = schemas_dir or SCHEMAS_DIR
    out_dir.mkdir(parents=True, exist_ok=True)

    files = {
        "vfx_parameters.schema.json": build_parameters_schema_document(),
        "vfx_recipe.schema.json": build_recipe_schema_v2(),
        "vfx_style_profile.schema.json": build_style_profile_schema_v2(),
        "vfx_catalog_index.schema.json": build_catalog_index_schema_v2(),
        "vfx_catalog_index.json": build_catalog_index(asset_root=asset_root),
    }

    written: Dict[str, str] = {}
    for fname, payload in files.items():
        fpath = out_dir / fname
        fpath.write_text(json.dumps(payload, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
        written[fname] = str(fpath)

    return {
        "schemaVersion": SCHEMA_VERSION,
        "schemasDir": str(out_dir),
        "writtenFiles": written,
        "summary": files["vfx_catalog_index.json"]["summary"],
    }
