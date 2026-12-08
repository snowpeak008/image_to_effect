"""Sub-millisecond offline VFX Recipe Validator (v2.0.0).

Enforces:
  - JSON Schema structural & typing requirements
  - All 64 canonical VfxParamId bounds (backward-compatible with v1.0 qualified keys)
  - Layer 3 bounded same-family style transfer boundary (hard reject cross-family)
  - Layer 4 composition rules (Primary mass requirement, 1.0~1.3x ground-decal lock,
    mutually exclusive module tags)
  - Layer 7 global performance redlines (Burst/Fluid<=2500, Compact<=800,
    Particles<=180, Batches<=8, VRAM<=24MB)
  - Zero Tier-B / non-commercial asset leakage checks
"""

from __future__ import annotations

import json
import re
import time
from pathlib import Path
from typing import Any, Dict, List, Optional

from .params_schema import (
    BILLBOARD_MODES,
    resolve_param,
    validate_parameter_value,
)
from .presets import (
    ANCHOR_POLICIES,
    ARCHETYPES,
    CARRIERS,
    LAYER7_GLOBAL_REDLINES,
    LIFECYCLE_MODES,
    MASS_ROLES,
    MODULE_CATEGORIES,
    MOUNT_SLOTS,
    STYLE_FAMILIES,
    canonicalize_style_family,
)

SLUG_RE = re.compile(r"^[a-z0-9][a-z0-9_-]{1,63}$")
MODULE_ID_RE = re.compile(r"^[a-zA-Z0-9][a-zA-Z0-9_-]{1,63}$")
SEMVER_RE = re.compile(r"^[0-9]+\.[0-9]+\.[0-9]+$")

FORBIDDEN_ASSET_TOKENS = (
    "opensourcevfxlibrary",
    "tierb",
    "tier_b",
    "unlicensed",
    "non-commercial",
    "noncommercial",
    "cc-by-nc",
    "gpl",
    "agpl",
    "proprietary",
)


def _find_line_number(raw_text: Optional[str], key_hint: str, value_hint: Optional[str] = None) -> int:
    if not raw_text:
        return 0
    lines = raw_text.splitlines()
    quoted_key = f'"{key_hint}"'
    for idx, line in enumerate(lines, start=1):
        if quoted_key in line:
            if value_hint is None or str(value_hint) in line:
                return idx
    for idx, line in enumerate(lines, start=1):
        if quoted_key in line:
            return idx
    return 0


def validate_recipe_dict(
    recipe: Dict[str, Any],
    raw_text: Optional[str] = None,
    source_path: Optional[str] = None,
) -> Dict[str, Any]:
    """Validate an in-memory recipe dictionary and return a structured report."""
    t0 = time.perf_counter()
    errors: List[Dict[str, Any]] = []
    warnings: List[Dict[str, Any]] = []

    def add_err(code: str, field: str, msg: str, key_hint: str = "", val_hint: Optional[str] = None) -> None:
        errors.append(
            {
                "ruleCode": code,
                "field": field,
                "line": _find_line_number(raw_text, key_hint or field.split(".")[-1], val_hint),
                "message": msg,
            }
        )

    def add_warn(code: str, field: str, msg: str) -> None:
        warnings.append({"ruleCode": code, "field": field, "message": msg})

    if not isinstance(recipe, dict):
        add_err("V2_SCHEMA_ROOT", "$", "Recipe root must be a JSON object.")
        return {
            "passed": False,
            "sourcePath": source_path,
            "elapsedMs": round((time.perf_counter() - t0) * 1000.0, 3),
            "errorCount": len(errors),
            "warningCount": len(warnings),
            "errors": errors,
            "warnings": warnings,
        }

    # 1. Required root fields
    for req in ("schemaVersion", "recipeId", "displayName", "archetype", "lifecycleMode", "styleFamily"):
        if req not in recipe or recipe[req] in (None, ""):
            add_err("V2_REQUIRED_FIELD", req, f"Missing required field '{req}'.", req)

    schema_ver = str(recipe.get("schemaVersion") or "")
    if schema_ver and not SEMVER_RE.match(schema_ver):
        add_err("V2_SCHEMA_VERSION", "schemaVersion", f"Invalid SemVer '{schema_ver}'.", "schemaVersion", schema_ver)

    recipe_id = str(recipe.get("recipeId") or "")
    if recipe_id and not SLUG_RE.match(recipe_id):
        add_err(
            "V2_INVALID_RECIPE_ID",
            "recipeId",
            f"recipeId '{recipe_id}' must match ^[a-z0-9][a-z0-9_-]{{1,63}}$.",
            "recipeId",
            recipe_id,
        )

    archetype = str(recipe.get("archetype") or "")
    if archetype and archetype not in ARCHETYPES:
        add_err("V2_INVALID_ARCHETYPE", "archetype", f"Unknown archetype '{archetype}'. Allowed: {list(ARCHETYPES)}.", "archetype", archetype)

    lifecycle = str(recipe.get("lifecycleMode") or "")
    if lifecycle and lifecycle not in LIFECYCLE_MODES:
        add_err("V2_INVALID_LIFECYCLE", "lifecycleMode", f"Unknown lifecycleMode '{lifecycle}'.", "lifecycleMode", lifecycle)

    style_family_raw = str(recipe.get("styleFamily") or "")
    style_family = canonicalize_style_family(style_family_raw)
    if style_family_raw and style_family not in STYLE_FAMILIES:
        add_err("V2_INVALID_STYLE_FAMILY", "styleFamily", f"Unknown styleFamily '{style_family_raw}'.", "styleFamily", style_family_raw)

    # 2. Inline StyleProfile (Layer 3 same-family boundary)
    sp = recipe.get("styleProfile")
    if sp is not None:
        if not isinstance(sp, dict):
            add_err("V2_STYLE_PROFILE_TYPE", "styleProfile", "styleProfile must be an object.", "styleProfile")
        else:
            sp_fam_raw = str(sp.get("styleFamily") or "")
            sp_fam = canonicalize_style_family(sp_fam_raw)
            if not sp_fam_raw:
                add_err("V2_STYLE_FAMILY_MISSING", "styleProfile.styleFamily", "styleProfile.styleFamily is required.", "styleFamily")
            elif sp_fam not in STYLE_FAMILIES:
                add_err("V2_INVALID_STYLE_FAMILY", "styleProfile.styleFamily", f"Unknown styleProfile.styleFamily '{sp_fam_raw}'.", "styleFamily", sp_fam_raw)
            elif style_family and sp_fam != style_family:
                add_err(
                    "L4_STYLE_FAMILY_MISMATCH",
                    "styleProfile.styleFamily",
                    f"Cross-family style mix hard-rejected: recipe.styleFamily='{style_family}' != styleProfile.styleFamily='{sp_fam}'.",
                    "styleFamily",
                    sp_fam_raw,
                )

            sp_id = str(sp.get("styleId") or "")
            if not sp_id or not SLUG_RE.match(sp_id):
                add_err("V2_INVALID_STYLE_ID", "styleProfile.styleId", f"Invalid styleId '{sp_id}'.", "styleId", sp_id)

            sp_license = str(sp.get("license") or "").lower()
            if any(tok in sp_license for tok in FORBIDDEN_ASSET_TOKENS):
                add_err("V2_LICENSE_VIOLATION", "styleProfile.license", f"Forbidden non-commercial license '{sp_license}'.", "license")

    # 3. Modules & Layer 4 composition rules
    modules = recipe.get("modules")
    base_template_id = recipe.get("baseTemplateId")
    if modules is None and not base_template_id:
        add_err("V2_MODULES_REQUIRED", "modules", "Either 'modules' array or 'baseTemplateId' must be provided.", "modules")

    if modules is not None:
        if not isinstance(modules, list) or len(modules) == 0:
            add_err("V2_MODULES_EMPTY", "modules", "'modules' must be a non-empty array.", "modules")
        else:
            if len(modules) > 16:
                add_err("V2_MODULES_LIMIT", "modules", f"Too many modules ({len(modules)} > 16).", "modules")

            seen_ids = set()
            seen_excl_tags = set()
            primary_radii: List[float] = []
            decal_radii: List[tuple[str, float]] = []

            for idx, mod in enumerate(modules):
                mpath = f"modules[{idx}]"
                if not isinstance(mod, dict):
                    add_err("V2_MODULE_TYPE", mpath, "Each module must be an object.")
                    continue
                mid = str(mod.get("moduleId") or "")
                if not mid or not MODULE_ID_RE.match(mid):
                    add_err("V2_MODULE_ID", f"{mpath}.moduleId", f"Invalid moduleId '{mid}'.", "moduleId", mid)
                elif mid in seen_ids:
                    add_err("V2_DUPLICATE_MODULE_ID", f"{mpath}.moduleId", f"Duplicate moduleId '{mid}'.", "moduleId", mid)
                else:
                    seen_ids.add(mid)

                carrier = str(mod.get("carrier") or "")
                if carrier not in CARRIERS:
                    add_err("V2_INVALID_CARRIER", f"{mpath}.carrier", f"Unknown carrier '{carrier}'.", "carrier", carrier)

                cat = mod.get("category")
                if cat is not None and cat not in MODULE_CATEGORIES:
                    add_err("V2_INVALID_CATEGORY", f"{mpath}.category", f"Unknown category '{cat}'.", "category", str(cat))

                mass_role = str(mod.get("massRole") or "Primary")
                if mass_role not in MASS_ROLES:
                    add_err("V2_INVALID_MASS_ROLE", f"{mpath}.massRole", f"Unknown massRole '{mass_role}'.", "massRole", mass_role)

                mslot = mod.get("mountSlot")
                if mslot is not None and mslot not in MOUNT_SLOTS:
                    add_err("V2_INVALID_MOUNT_SLOT", f"{mpath}.mountSlot", f"Unknown mountSlot '{mslot}'.", "mountSlot", str(mslot))

                apolicy = mod.get("anchorPolicy")
                if apolicy is not None and apolicy not in ANCHOR_POLICIES:
                    add_err("V2_INVALID_ANCHOR_POLICY", f"{mpath}.anchorPolicy", f"Unknown anchorPolicy '{apolicy}'.", "anchorPolicy", str(apolicy))

                bmode = mod.get("billboardMode")
                if bmode is not None and bmode not in BILLBOARD_MODES:
                    add_err("V2_INVALID_BILLBOARD_MODE", f"{mpath}.billboardMode", f"Unknown billboardMode '{bmode}'.", "billboardMode", str(bmode))

                m_fam_raw = mod.get("styleFamily")
                if m_fam_raw is not None:
                    m_fam = canonicalize_style_family(str(m_fam_raw))
                    if m_fam not in STYLE_FAMILIES:
                        add_err("V2_INVALID_STYLE_FAMILY", f"{mpath}.styleFamily", f"Unknown module styleFamily '{m_fam_raw}'.", "styleFamily", str(m_fam_raw))
                    elif style_family and m_fam != style_family:
                        add_err(
                            "L4_MODULE_STYLE_CONFLICT",
                            f"{mpath}.styleFamily",
                            f"Module '{mid}' styleFamily='{m_fam}' conflicts with recipe.styleFamily='{style_family}'.",
                            "styleFamily",
                            str(m_fam_raw),
                        )

                delay_sec = mod.get("delaySec")
                dur_sec = mod.get("durationSec")
                if delay_sec is None or not isinstance(delay_sec, (int, float)) or delay_sec < 0.0 or delay_sec > 30.0:
                    add_err("V2_MODULE_DELAY", f"{mpath}.delaySec", f"delaySec must be in [0, 30], got {delay_sec}.", "delaySec")
                if dur_sec is None or not isinstance(dur_sec, (int, float)) or dur_sec < 0.05 or dur_sec > 60.0:
                    add_err("V2_MODULE_DURATION", f"{mpath}.durationSec", f"durationSec must be in [0.05, 60], got {dur_sec}.", "durationSec")

                nom_rad = float(mod.get("nominalRadius", 1.5))
                if nom_rad < 0.05 or nom_rad > 25.0:
                    add_err("V2_MODULE_RADIUS", f"{mpath}.nominalRadius", f"nominalRadius={nom_rad} out of [0.05, 25.0].", "nominalRadius")

                if mass_role == "Primary":
                    primary_radii.append(nom_rad)
                if cat == "Ground_Decal_Overlay":
                    decal_radii.append((mid, nom_rad))

                excl = str(mod.get("exclusiveGroupTag") or "").strip()
                if excl:
                    if excl in seen_excl_tags:
                        add_err(
                            "L4_MODULE_EXCLUSIVE_CONFLICT",
                            f"{mpath}.exclusiveGroupTag",
                            f"Duplicate exclusiveGroupTag '{excl}' in module '{mid}'.",
                            "exclusiveGroupTag",
                            excl,
                        )
                    seen_excl_tags.add(excl)

            if not primary_radii:
                add_err("L4_NO_PRIMARY_MODULE", "modules", "Layer 4 requires at least one module with massRole='Primary'.", "modules")

            # Layer 4 spatial lock: Burst_Impact & Zone_Shield_Aura Ground_Decal_Overlay / Primary in [1.0, 1.3]
            if archetype in ("Burst_Impact", "Zone_Shield_Aura") and primary_radii and decal_radii:
                primary_r = max(primary_radii)
                lo = LAYER7_GLOBAL_REDLINES["spatialLockMinRatio"]
                hi = LAYER7_GLOBAL_REDLINES["spatialLockMaxRatio"]
                for d_mid, d_rad in decal_radii:
                    ratio = d_rad / primary_r if primary_r > 0 else 999.0
                    if ratio < lo - 1e-4 or ratio > hi + 1e-4:
                        add_err(
                            "L4_SPATIAL_LOCK_RATIO",
                            f"modules[{d_mid}].nominalRadius",
                            f"Ground decal '{d_mid}' radius ratio {ratio:.2f}x ({d_rad}/{primary_r}) violates Layer 4 spatial lock [{lo:.2f}x, {hi:.2f}x].",
                            "nominalRadius",
                            str(d_rad),
                        )

    # 4. 64-parameter defaultParameters & exposedParameters validation
    def_params = recipe.get("defaultParameters")
    if def_params is not None:
        if not isinstance(def_params, dict):
            add_err("V2_PARAMS_TYPE", "defaultParameters", "defaultParameters must be an object.", "defaultParameters")
        else:
            for k, v in def_params.items():
                spec = resolve_param(k)
                if spec is None:
                    add_err("M2_UNKNOWN_PARAM", f"defaultParameters.{k}", f"Unknown VfxParamId '{k}'.", k)
                    continue
                ok, emsg, _ = validate_parameter_value(k, v)
                if not ok:
                    add_err("M2_PARAM_RANGE", f"defaultParameters.{k}", emsg or "Invalid value.", k)

    exposed = recipe.get("exposedParameters")
    if exposed is not None:
        if not isinstance(exposed, list):
            add_err("V2_EXPOSED_TYPE", "exposedParameters", "exposedParameters must be an array.", "exposedParameters")
        else:
            seen_exp = set()
            for item in exposed:
                spec = resolve_param(str(item))
                if spec is None:
                    add_err("M2_UNKNOWN_PARAM", "exposedParameters", f"Unknown exposed parameter '{item}'.", str(item))
                elif spec.id in seen_exp:
                    add_warn("V2_DUPLICATE_EXPOSED", "exposedParameters", f"Duplicate exposed parameter '{item}'.")
                else:
                    seen_exp.add(spec.id)

    # 5. Layer 7 budget redlines
    budget = recipe.get("budgetLimits")
    if budget is not None:
        if not isinstance(budget, dict):
            add_err("V2_BUDGET_TYPE", "budgetLimits", "budgetLimits must be an object.", "budgetLimits")
        else:
            tri_limit = (
                LAYER7_GLOBAL_REDLINES["maxTrianglesBurst"]
                if archetype in ("Burst_Impact", "Continuous_Fluid_Env")
                else LAYER7_GLOBAL_REDLINES["maxTrianglesCompact"]
            )
            mt = budget.get("maxTriangles")
            if mt is not None and (not isinstance(mt, int) or mt < 1 or mt > tri_limit):
                add_err(
                    "M2_BUDGET_REDLINE",
                    "budgetLimits.maxTriangles",
                    f"maxTriangles={mt} exceeds Layer 7 redline for {archetype} (<= {tri_limit}).",
                    "maxTriangles",
                    str(mt),
                )
            mp = budget.get("maxActiveParticles")
            if mp is not None and (not isinstance(mp, int) or mp < 0 or mp > LAYER7_GLOBAL_REDLINES["maxActiveParticles"]):
                add_err(
                    "M2_BUDGET_REDLINE",
                    "budgetLimits.maxActiveParticles",
                    f"maxActiveParticles={mp} exceeds Layer 7 redline (<= {LAYER7_GLOBAL_REDLINES['maxActiveParticles']}).",
                    "maxActiveParticles",
                    str(mp),
                )
            mb = budget.get("maxBatches")
            if mb is not None and (not isinstance(mb, int) or mb < 1 or mb > LAYER7_GLOBAL_REDLINES["maxBatches"]):
                add_err(
                    "M2_BUDGET_REDLINE",
                    "budgetLimits.maxBatches",
                    f"maxBatches={mb} exceeds Layer 7 redline (<= {LAYER7_GLOBAL_REDLINES['maxBatches']}).",
                    "maxBatches",
                    str(mb),
                )
            mv = budget.get("maxTextureVramMB")
            if mv is not None and (not isinstance(mv, (int, float)) or mv <= 0 or float(mv) > LAYER7_GLOBAL_REDLINES["maxTextureVramMB"]):
                add_err(
                    "M2_BUDGET_REDLINE",
                    "budgetLimits.maxTextureVramMB",
                    f"maxTextureVramMB={mv} exceeds Layer 7 redline (<= {LAYER7_GLOBAL_REDLINES['maxTextureVramMB']}).",
                    "maxTextureVramMB",
                    str(mv),
                )

    # 6. Commercial license / zero Tier-B asset leakage check on assetDependencies
    deps = recipe.get("assetDependencies")
    if isinstance(deps, dict):
        for group in ("textures", "meshes", "shaders"):
            entries = deps.get(group) or []
            if isinstance(entries, list):
                for entry in entries:
                    low = str(entry).lower()
                    for tok in FORBIDDEN_ASSET_TOKENS:
                        if tok in low:
                            add_err(
                                "V2_TIERB_LEAKAGE",
                                f"assetDependencies.{group}",
                                f"Forbidden non-commercial/Tier-B asset path '{entry}' (matched '{tok}').",
                                group,
                                str(entry),
                            )
                            break

    elapsed_ms = round((time.perf_counter() - t0) * 1000.0, 3)
    return {
        "passed": len(errors) == 0,
        "recipeId": recipe_id or None,
        "archetype": archetype or None,
        "styleFamily": style_family or None,
        "sourcePath": source_path,
        "elapsedMs": elapsed_ms,
        "errorCount": len(errors),
        "warningCount": len(warnings),
        "errors": errors,
        "warnings": warnings,
    }


def validate_recipe_file(path: str | Path) -> Dict[str, Any]:
    p = Path(path)
    if not p.exists():
        return {
            "passed": False,
            "sourcePath": str(p),
            "elapsedMs": 0.0,
            "errorCount": 1,
            "warningCount": 0,
            "errors": [{"ruleCode": "V2_FILE_NOT_FOUND", "field": "$", "line": 0, "message": f"Recipe file not found: {p}"}],
            "warnings": [],
        }
    raw = p.read_text(encoding="utf-8")
    try:
        data = json.loads(raw)
    except json.JSONDecodeError as exc:
        return {
            "passed": False,
            "sourcePath": str(p),
            "elapsedMs": 0.0,
            "errorCount": 1,
            "warningCount": 0,
            "errors": [
                {
                    "ruleCode": "V2_JSON_SYNTAX",
                    "field": "$",
                    "line": exc.lineno,
                    "message": f"JSON syntax error at L{exc.lineno}:C{exc.colno}: {exc.msg}",
                }
            ],
            "warnings": [],
        }
    return validate_recipe_dict(data, raw_text=raw, source_path=str(p))
