"""High-level VFX Recipe Composer & Cross-Engine Integration Code Generator (v2.0)."""

from __future__ import annotations

import copy
import json
import re
from pathlib import Path
from typing import Any, Dict, List, Optional

from .params_schema import clamp_parameter_value, resolve_param
from .presets import (
    ANCHOR_POLICIES,
    ARCHETYPE_META,
    BASE_RECIPE_TEMPLATES,
    QUALITY_PRESET_SPECS,
    STYLE_PRESETS,
    get_base_template,
    resolve_quality_preset,
    resolve_style_preset,
)
from .validator import validate_recipe_dict

_SLUG_CLEAN_RE = re.compile(r"[^a-z0-9_-]+")


def _slugify(value: str) -> str:
    s = _SLUG_CLEAN_RE.sub("_", value.strip().lower()).strip("_-")
    if len(s) < 2:
        s = f"vfx_{s or 'custom'}"
    return s[:64]


def compose_recipe(
    recipe_id: str,
    archetype: Optional[str] = None,
    base_template_id: Optional[str] = None,
    style_preset: Optional[str] = None,
    quality_preset: str = "Console_High",
    parameter_overrides: Optional[Dict[str, Any]] = None,
    surface_anchor: Optional[str] = None,
    display_name: Optional[str] = None,
    description: Optional[str] = None,
    save_path: Optional[str | Path] = None,
    clamp_out_of_range: bool = False,
) -> Dict[str, Any]:
    """Compose a full v2.0 declarative VFX recipe from high-level intent and validate it."""
    template = None
    if base_template_id:
        template = get_base_template(base_template_id)
    if template is None and archetype:
        meta = ARCHETYPE_META.get(archetype)
        if meta:
            template = get_base_template(meta["defaultTemplateId"])
    if template is None:
        template = get_base_template("burst_hellfire")
    assert template is not None

    recipe = copy.deepcopy(template)
    clean_id = _slugify(recipe_id)
    recipe["schemaVersion"] = "2.0.0"
    recipe["recipeId"] = clean_id
    recipe["displayName"] = display_name or f"{template['displayName']} ({style_preset or 'Custom'})"
    if description:
        recipe["description"] = description
    if archetype and archetype in ARCHETYPE_META:
        recipe["archetype"] = archetype

    # Apply Style Preset (harmonizes styleFamily across recipe, styleProfile, and modules)
    applied_style_name = None
    if style_preset:
        prof = resolve_style_preset(style_preset)
        if prof is None:
            return {
                "passed": False,
                "error": f"Unknown stylePreset '{style_preset}'. Available: {list(STYLE_PRESETS.keys())}",
                "recipe": None,
            }
        applied_style_name = prof.pop("presetKey", style_preset)
        fam = prof["styleFamily"]
        recipe["styleFamily"] = fam
        recipe["styleProfileId"] = prof["styleId"]
        recipe["styleProfile"] = prof
        for mod in recipe.get("modules", []):
            mod["styleFamily"] = fam
    else:
        # Embed default style profile for self-contained portability
        def_sp = resolve_style_preset(recipe.get("styleProfileId") or "DarkARPG_Hellfire")
        if def_sp:
            applied_style_name = def_sp.pop("presetKey", None)
            recipe["styleProfile"] = def_sp

    # Apply Quality Preset
    qspec = resolve_quality_preset(quality_preset)
    if qspec is None:
        return {
            "passed": False,
            "error": f"Unknown qualityPreset '{quality_preset}'. Available: {list(QUALITY_PRESET_SPECS.keys())}",
            "recipe": None,
        }

    def_params = dict(recipe.get("defaultParameters") or {})
    for pk, pv in qspec["parameterOverrides"].items():
        def_params[pk] = pv

    # Sync budget limits with quality preset while staying under Layer 7 global redlines
    is_burst = recipe["archetype"] in ("Burst_Impact", "Continuous_Fluid_Env")
    q_budget = qspec["budgetLimits"]
    recipe["budgetLimits"] = {
        "maxTriangles": min(
            int(recipe.get("budgetLimits", {}).get("maxTriangles", q_budget["maxTrianglesBurst" if is_burst else "maxTrianglesCompact"])),
            int(q_budget["maxTrianglesBurst" if is_burst else "maxTrianglesCompact"]),
        ),
        "maxActiveParticles": min(
            int(recipe.get("budgetLimits", {}).get("maxActiveParticles", q_budget["maxActiveParticles"])),
            int(q_budget["maxActiveParticles"]),
        ),
        "maxBatches": min(
            int(recipe.get("budgetLimits", {}).get("maxBatches", q_budget["maxBatches"])),
            int(q_budget["maxBatches"]),
        ),
        "maxTextureVramMB": min(
            float(recipe.get("budgetLimits", {}).get("maxTextureVramMB", q_budget["maxTextureVramMB"])),
            float(q_budget["maxTextureVramMB"]),
        ),
    }

    # Apply Surface Anchor override
    if surface_anchor:
        if surface_anchor not in ANCHOR_POLICIES:
            return {
                "passed": False,
                "error": f"Invalid surfaceAnchor '{surface_anchor}'. Allowed: {list(ANCHOR_POLICIES)}",
                "recipe": None,
            }
        for mod in recipe.get("modules", []):
            if mod.get("category") == "Ground_Decal_Overlay":
                mod["anchorPolicy"] = "ImpactSurfaceAligned"
            elif mod.get("massRole") == "Primary":
                mod["anchorPolicy"] = surface_anchor

    # Apply Parameter Overrides
    if parameter_overrides:
        for raw_k, raw_v in parameter_overrides.items():
            spec = resolve_param(raw_k)
            if spec is not None:
                val = clamp_parameter_value(spec.id, raw_v) if clamp_out_of_range else raw_v
                def_params[spec.id] = val
                # Keep Layer 4 1.15x spatial lock synced when user overrides aoeRadiusMeters
                if spec.id == "aoeRadiusMeters" and isinstance(val, (int, float)):
                    for mod in recipe.get("modules", []):
                        if mod.get("massRole") == "Primary":
                            mod["nominalRadius"] = round(float(val), 3)
                        elif mod.get("category") == "Ground_Decal_Overlay":
                            mod["nominalRadius"] = round(float(val) * 1.15, 3)
            else:
                # Preserve invalid key so validator reports it cleanly
                def_params[raw_k] = raw_v

    recipe["defaultParameters"] = def_params
    recipe["qualityPreset"] = qspec["presetId"]

    validation = validate_recipe_dict(recipe)
    saved_to: Optional[str] = None
    if save_path and validation["passed"]:
        out = Path(save_path)
        out.parent.mkdir(parents=True, exist_ok=True)
        out.write_text(json.dumps(recipe, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
        saved_to = str(out)

    return {
        "passed": validation["passed"],
        "recipeId": clean_id,
        "appliedStylePreset": applied_style_name,
        "appliedQualityPreset": qspec["presetId"],
        "savedPath": saved_to,
        "validation": validation,
        "recipe": recipe,
    }


def _to_csharp_param_const(param_id: str) -> str:
    # e.g. uniformScale -> UniformScale
    return param_id[0].upper() + param_id[1:]


def generate_integration_code(
    recipe_or_id: str | Dict[str, Any],
    target: str = "unity_csharp",
    parameter_overrides: Optional[Dict[str, Any]] = None,
    surface_mode: str = "raycast",
) -> Dict[str, Any]:
    """Generate ready-to-paste integration code for Unity C#, Godot 4, Unreal 5 JSON, or CLI."""
    if isinstance(recipe_or_id, dict):
        recipe = recipe_or_id
    else:
        tmpl = get_base_template(recipe_or_id)
        recipe = tmpl if tmpl else copy.deepcopy(BASE_RECIPE_TEMPLATES["burst_hellfire"])
        if not tmpl:
            recipe["recipeId"] = _slugify(recipe_or_id)

    recipe_id = recipe.get("recipeId", "burst_hellfire")
    archetype = recipe.get("archetype", "Burst_Impact")
    quality = recipe.get("qualityPreset", recipe.get("defaultParameters", {}).get("qualityPreset", "Console_High"))
    merged_params = dict(recipe.get("defaultParameters") or {})
    if parameter_overrides:
        for k, v in parameter_overrides.items():
            spec = resolve_param(k)
            merged_params[spec.id if spec else k] = v

    target_norm = target.strip().lower()
    if target_norm == "unity_csharp":
        lines = [
            "using UnityEngine;",
            "using VFXForge.Core.Layer1;",
            "using VFXForge.Core.Layer3;",
            "using VFXForge.Core.Layer5;",
            "using VFXForge.Core.Layer6;",
            "",
            f"// VFX-Forge v2.0 Zero-GC Runtime Playback for '{recipe_id}' ({archetype})",
            "public sealed class VfxSkillInvoker : MonoBehaviour",
            "{",
            "    [SerializeField] private GameObject vfxPrefab;",
            "    [SerializeField] private LayerMask surfaceMask = ~0;",
            "",
            "    private void Start()",
            "    {",
            "        // Prewarm object pool during scene load (zero runtime GC spikes)",
            "        VfxForge.Prewarm(vfxPrefab, count: 6);",
            "    }",
            "",
            "    public VfxHandle CastAtSurface(Ray castRay, float maxDistance = 40f)",
            "    {",
            "        var p = VfxParameterBlock.CreateDefault();",
        ]
        for k, v in list(merged_params.items())[:14]:
            spec = resolve_param(k)
            if not spec:
                continue
            cname = f"VfxParamId.{_to_csharp_param_const(spec.id)}"
            if spec.param_type == "Float":
                lines.append(f"        p.SetFloat({cname}, {float(v):.3f}f);")
            elif spec.param_type == "Int":
                lines.append(f"        p.SetInt({cname}, {int(v)});")
            elif spec.param_type == "Bool":
                lines.append(f"        p.SetBool({cname}, {'true' if v else 'false'});")
            elif spec.param_type in ("Color", "ColorHdr") and isinstance(v, list) and len(v) >= 3:
                a = v[3] if len(v) > 3 else 1.0
                lines.append(f"        p.SetColor({cname}, new Color({v[0]:.2f}f, {v[1]:.2f}f, {v[2]:.2f}f, {a:.2f}f));")
            elif spec.param_type == "Enum":
                if isinstance(v, str) and v in spec.enum_values:
                    idx = spec.enum_values.index(v)
                else:
                    idx = int(v)
                lines.append(f"        p.SetInt({cname}, {idx}); // {spec.enum_values[idx]}")
        lines.extend(
            [
                "",
                "        // Dynamic Ground / Vertical Wall / 45-deg Slope orthogonal alignment",
                "        if (Physics.Raycast(castRay, out RaycastHit hit, maxDistance, surfaceMask))",
                "        {",
                "            return VfxForge.PlayAtSurface(vfxPrefab, hit.point, hit.normal, in p);",
                "        }",
                "        return VfxForge.Play(vfxPrefab, transform.position, transform.rotation, in p);",
                "    }",
                "}",
            ]
        )
        return {
            "target": "unity_csharp",
            "language": "csharp",
            "recipeId": recipe_id,
            "code": "\n".join(lines),
        }

    if target_norm == "godot_gdscript":
        params_json = json.dumps(merged_params, indent=4)
        code = f'''extends Node3D
# VFX-Forge v2.0 Godot 4 Integration Loader for "{recipe_id}" ({archetype})

const VfxForgeLoader = preload("res://vfx_forge/integrations/godot4_vfx_loader.gd")
@export var recipe_path: String = "res://vfx_forge/recipes/{recipe_id}.json"

func spawn_on_surface(origin: Vector3, direction: Vector3, max_dist: float = 40.0) -> Node3D:
\tvar space := get_world_3d().direct_space_state
\tvar query := PhysicsRayQueryParameters3D.create(origin, origin + direction.normalized() * max_dist)
\tvar hit := space.intersect_ray(query)
\tvar pos: Vector3 = hit.get("position", origin)
\tvar normal: Vector3 = hit.get("normal", Vector3.UP)
\tvar overrides := {params_json}
\treturn VfxForgeLoader.spawn_recipe(self, recipe_path, pos, normal, overrides)
'''
        return {
            "target": "godot_gdscript",
            "language": "gdscript",
            "recipeId": recipe_id,
            "code": code,
        }

    if target_norm == "unreal_json":
        ue_row = {
            "Name": recipe_id,
            "Archetype": archetype,
            "LifecycleMode": recipe.get("lifecycleMode", "OneShot"),
            "StyleFamily": recipe.get("styleFamily", "DarkARPG_Realistic"),
            "QualityPreset": quality,
            "NiagaraUserParameters": merged_params,
            "AssetDependencies": recipe.get("assetDependencies", {}),
            "BudgetLimits": recipe.get("budgetLimits", {}),
        }
        return {
            "target": "unreal_json",
            "language": "json",
            "recipeId": recipe_id,
            "code": json.dumps([ue_row], indent=2, ensure_ascii=False),
        }

    if target_norm == "cli_command":
        ov_json = json.dumps(parameter_overrides or {"uniformScale": 1.25}, separators=(",", ":"))
        style_hint = recipe.get("styleProfileId") or "DarkARPG_Hellfire"
        cmd = (
            f"vfx-forge compose --recipe-id {recipe_id} --archetype {archetype} "
            f"--style {style_hint} --quality {quality} --params '{ov_json}' --out Dist/{recipe_id}.json\n"
            f"vfx-forge export --recipes {recipe_id} --format unitypackage "
            f"--unity-target unity6_urp17 --quality {quality} --out Dist/export_{recipe_id}"
        )
        return {
            "target": "cli_command",
            "language": "bash",
            "recipeId": recipe_id,
            "code": cmd,
        }

    return {
        "target": target_norm,
        "error": f"Unsupported target '{target}'. Supported: unity_csharp, godot_gdscript, unreal_json, cli_command.",
    }
