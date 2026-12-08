"""VFX-Forge v2.0 Unified Production CLI.

Subcommands:
  health         - Inspect repo, external asset root, Pillow/Blender & shaders
  config         - View or set VFX_FORGE_ASSET_ROOT (optionally --persist)
  catalog        - Show or offline-regenerate Schemas/vfx_catalog_index.json (zero Unity)
  params         - Query all 64 self-describing parameters across 8 domains
  search-assets  - Search external VFX_FORGE_ASSET_ROOT with multi-facet filters
  compose        - Compose & validate a v2.0 recipe JSON from high-level intent
  validate       - Sub-millisecond offline recipe validator
  export         - Pure Python 6-format multi-version / multi-engine exporter
  codegen        - Generate Unity C# / Godot GDScript / Unreal JSON / CLI snippet
  ingest         - Validate & ingest commercial-safe CC0/MIT assets into external AssetPool
  mcp            - Launch the standard JSON-RPC 2.0 MCP stdio server
"""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path
from typing import Any, Dict, List, Optional, Sequence

from . import __version__
from .assets import ingest_asset, search_assets
from .catalog import build_catalog_index, write_all_schemas_and_catalog
from .composer import compose_recipe, generate_integration_code
from .config import check_health, set_asset_root
from .exporter import SUPPORTED_EXPORT_FORMATS, SUPPORTED_UNITY_TARGETS, export_package
from .mcp_server import serve_stdio
from .params_schema import describe_parameters
from .validator import validate_recipe_file


def _emit(payload: Any, as_json: bool, human_lines: Optional[List[str]] = None) -> None:
    if as_json or not human_lines:
        print(json.dumps(payload, indent=2, ensure_ascii=False))
    else:
        print("\n".join(human_lines))


def _add_common_flags(p: argparse.ArgumentParser, is_root: bool = False) -> None:
    p.add_argument(
        "--asset-root",
        dest="asset_root",
        default=None if is_root else argparse.SUPPRESS,
        help="Override external VFX_FORGE_ASSET_ROOT path.",
    )
    p.add_argument(
        "--json",
        dest="as_json",
        action="store_true",
        default=False if is_root else argparse.SUPPRESS,
        help="Emit machine-readable JSON output.",
    )


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        prog="vfx-forge",
        description=f"VFX-Forge v{__version__} — Pure-Output Cross-Engine VFX Platform, MCP Server & Exporter CLI",
    )
    parser.add_argument("--version", action="version", version=f"vfx-forge {__version__}")
    _add_common_flags(parser, is_root=True)

    sub = parser.add_subparsers(dest="command", required=True)

    # 1. health
    p_health = sub.add_parser("health", help="Check repo integrity, external asset root, and tool availability.")
    _add_common_flags(p_health)

    # 2. config
    p_cfg = sub.add_parser("config", help="View or update external VFX_FORGE_ASSET_ROOT configuration.")
    p_cfg.add_argument("--set-asset-root", dest="new_asset_root", default=None, help="Set new external asset root path.")
    p_cfg.add_argument("--persist", action="store_true", help="Persist updated asset root to vfx_forge.config.json.")
    _add_common_flags(p_cfg)

    # 3. catalog
    p_cat = sub.add_parser("catalog", help="List or offline-regenerate the v2.0 full-spectrum catalog & schemas.")
    p_cat.add_argument("--refresh", action="store_true", help="Regenerate Schemas/*.schema.json & vfx_catalog_index.json offline.")
    p_cat.add_argument("--archetype", default=None, help="Filter catalog recipes by archetype.")
    p_cat.add_argument("--style-family", dest="style_family", default=None, help="Filter by Layer 3 style family.")
    _add_common_flags(p_cat)

    # 4. params
    p_params = sub.add_parser("params", help="Inspect all 64 self-describing VFX-Forge parameters.")
    p_params.add_argument("--category", default=None, help="Filter by domain/category (e.g. Spatial, Timing, Shader).")
    p_params.add_argument("--query", default=None, help="Keyword search across parameter IDs and descriptions.")
    _add_common_flags(p_params)

    # 5. search-assets
    p_search = sub.add_parser("search-assets", help="Search external VFX_FORGE_ASSET_ROOT asset library.")
    p_search.add_argument("--archetype", default=None)
    p_search.add_argument("--carrier", default=None)
    p_search.add_argument("--license", default=None)
    p_search.add_argument("--keyword", default=None)
    p_search.add_argument("--source", choices=["AssetPool", "ThirdParty_MIT", "OpenSourceVFXLibrary"], default=None)
    p_search.add_argument("--commercial-only", dest="commercial_only", action="store_true")
    p_search.add_argument("--limit", type=int, default=50)
    _add_common_flags(p_search)

    # 6. compose
    p_comp = sub.add_parser("compose", help="Compose and validate a declarative v2.0 recipe JSON.")
    p_comp.add_argument("--recipe-id", dest="recipe_id", required=True)
    p_comp.add_argument("--archetype", default=None)
    p_comp.add_argument("--base-template", dest="base_template", default=None)
    p_comp.add_argument("--style", dest="style_preset", default=None)
    p_comp.add_argument("--quality", dest="quality_preset", default="Console_High")
    p_comp.add_argument("--surface-anchor", dest="surface_anchor", default=None)
    p_comp.add_argument("--display-name", dest="display_name", default=None)
    p_comp.add_argument("--params", dest="params_json", default=None, help="JSON object of parameter overrides.")
    p_comp.add_argument("--clamp", action="store_true", help="Clamp out-of-range overrides instead of rejecting.")
    p_comp.add_argument("--out", dest="save_path", default=None, help="Optional output file path for recipe JSON.")
    _add_common_flags(p_comp)

    # 7. validate
    p_val = sub.add_parser("validate", help="Sub-millisecond offline validation of a VFX recipe JSON file.")
    p_val.add_argument("--recipe", required=True, help="Path to recipe JSON file.")
    _add_common_flags(p_val)

    # 8. export
    p_exp = sub.add_parser("export", help="Pure-Python 6-format multi-version / multi-engine exporter.")
    p_exp.add_argument("--recipes", default="all", help="Comma-separated recipe IDs, file paths, or 'all'.")
    p_exp.add_argument("--format", dest="export_format", required=True, choices=list(SUPPORTED_EXPORT_FORMATS))
    p_exp.add_argument("--unity-target", dest="unity_target", default="unity6_urp17", choices=list(SUPPORTED_UNITY_TARGETS))
    p_exp.add_argument("--quality", dest="quality_preset", default="Console_High")
    p_exp.add_argument("--styles", default=None, help="Comma-separated style preset keys for preset_matrix.")
    p_exp.add_argument("--qualities", default=None, help="Comma-separated quality presets for preset_matrix.")
    p_exp.add_argument("--package-name", dest="package_name", default=None)
    p_exp.add_argument("--out", dest="out_dir", default=None, help="Destination output directory.")
    _add_common_flags(p_exp)

    # 9. codegen
    p_cg = sub.add_parser("codegen", help="Generate engine integration code snippet for a recipe.")
    p_cg.add_argument("--recipe", required=True, help="Recipe ID or path to recipe JSON file.")
    p_cg.add_argument("--target", required=True, choices=["unity_csharp", "godot_gdscript", "unreal_json", "cli_command"])
    p_cg.add_argument("--params", dest="params_json", default=None, help="Optional JSON object of parameter overrides.")
    p_cg.add_argument(
        "--surface-mode",
        dest="surface_mode",
        default="raycast",
        choices=["raycast", "surface", "play", "projectile", "attached", "all"],
        help="Playback invocation pattern for unity_csharp codegen.",
    )
    _add_common_flags(p_cg)

    # 10. ingest
    p_ing = sub.add_parser("ingest", help="Validate & ingest a commercial-safe asset into external AssetPool.")
    p_ing.add_argument("--type", dest="asset_type", required=True, choices=["flipbook", "texture", "mesh", "vdb"])
    p_ing.add_argument("--input", dest="input_path", required=True)
    p_ing.add_argument("--name", dest="asset_name", required=True)
    p_ing.add_argument("--license", dest="spdx_license", required=True)
    p_ing.add_argument("--archetypes", required=True, help="Comma-separated archetype names.")
    p_ing.add_argument("--cols", type=int, default=8)
    p_ing.add_argument("--rows", type=int, default=8)
    p_ing.add_argument("--dry-run", dest="dry_run", action="store_true", help="Validate without copying files.")
    _add_common_flags(p_ing)

    # 11. mcp
    p_mcp = sub.add_parser("mcp", help="Start the standard JSON-RPC 2.0 MCP stdio server.")
    _add_common_flags(p_mcp)

    return parser


def main(argv: Optional[Sequence[str]] = None) -> int:
    parser = build_parser()
    # Allow global --json / --asset-root before OR after subcommand
    args = parser.parse_args(argv)
    as_json = bool(getattr(args, "as_json", False))
    asset_root = getattr(args, "asset_root", None)
    cmd = args.command

    if cmd == "mcp":
        if asset_root:
            set_asset_root(asset_root, persist=False)
        return serve_stdio()

    if cmd == "health":
        res = check_health(asset_root=asset_root)
        lines = [
            f"VFX-Forge v{res['version']} Health: {res['status'].upper()}",
            f"  Forge Root   : {res['forgeRoot']}",
            f"  Asset Root   : {res['assetRoot']['path']} ({res['assetRoot']['resolutionSource']}, exists={res['assetRoot']['exists']})",
            f"  AssetPool    : {res['assetRoot']['assetPoolEntryCount']} entries | ThirdParty_MIT: {res['assetRoot']['thirdPartyMitCount']} packs",
            f"  Runtime      : Python {res['runtime']['pythonVersion']} | Pillow={res['runtime']['pillow']['available']} | UnityRequired=False",
        ]
        _emit(res, as_json, lines)
        return 0 if res["status"] == "healthy" else 1

    if cmd == "config":
        res = set_asset_root(new_path=args.new_asset_root, persist=bool(args.persist))
        lines = [
            f"Asset Root ({res['action']}): {res['assetRoot']}",
            f"  Source   : {res['source']}",
            f"  Exists   : {res['exists']}",
            f"  Persisted: {res['persisted']}",
        ]
        _emit(res, as_json, lines)
        return 0

    if cmd == "catalog":
        if args.refresh:
            res = write_all_schemas_and_catalog(asset_root=asset_root)
            s = res["summary"]
            lines = [
                f"Refreshed VFX-Forge Schemas v{res['schemaVersion']} offline (zero Unity):",
                f"  Archetypes: {s['archetypeCoverage']} | Params: {s['parameterCount']} | Styles: {s['styleProfileCount']} | Qualities: {s['qualityPresetCount']} | Recipes: {s['recipeCount']}",
            ]
            _emit(res, as_json, lines)
            return 0
        cat = build_catalog_index(
            asset_root=asset_root,
            archetype_filter=args.archetype,
            style_family_filter=args.style_family,
        )
        s = cat["summary"]
        lines = [
            f"VFX-Forge Catalog v{cat['catalogVersion']} (Schema v{cat['schemaVersion']})",
            f"  Coverage  : {s['archetypeCoverage']} archetypes | {s['parameterCount']} params | {s['styleProfileCount']} styles | {s['qualityPresetCount']} qualities",
            f"  Recipes   : {s['recipeCount']}",
        ]
        for r in cat["recipes"]:
            lines.append(f"    - {r['recipeId']} [{r['archetype']} / {r['lifecycleMode']} / {r['styleFamily']}]")
        _emit(cat, as_json, lines)
        return 0

    if cmd == "params":
        res = describe_parameters(category=args.category, query=args.query)
        lines = [f"VFX-Forge Parameters: {res['matchedCount']}/{res['totalParameters']} matched"]
        for p in res["parameters"]:
            lines.append(f"  - {p['id']} ({p['qualifiedId']}) [{p['domain']} | {p['type']} | {p['minValue']}..{p['maxValue']} | def={p['defaultValue']}]")
        _emit(res, as_json, lines)
        return 0

    if cmd == "search-assets":
        res = search_assets(
            archetype=args.archetype,
            carrier=args.carrier,
            license=args.license,
            keyword=args.keyword,
            source=args.source,
            commercial_only=bool(args.commercial_only),
            limit=int(args.limit),
            asset_root=asset_root,
        )
        lines = [f"Asset Search ({res['assetRoot']}): {res['matchedCount']} matched (showing {res['returnedCount']})"]
        for a in res["assets"]:
            tag = "COMMERCIAL" if a["commercialSafe"] else "TIER-B/LEARNING"
            lines.append(f"  - [{a['source']}] {a['id']} ({a['spdxLicense']} | {tag}) -> {a['localPath']}")
        _emit(res, as_json, lines)
        return 0

    if cmd == "compose":
        overrides = json.loads(args.params_json) if args.params_json else None
        res = compose_recipe(
            recipe_id=args.recipe_id,
            archetype=args.archetype,
            base_template_id=args.base_template,
            style_preset=args.style_preset,
            quality_preset=args.quality_preset,
            parameter_overrides=overrides,
            surface_anchor=args.surface_anchor,
            display_name=args.display_name,
            save_path=args.save_path,
            clamp_out_of_range=bool(args.clamp),
        )
        lines = [
            f"Compose '{args.recipe_id}': {'PASS' if res['passed'] else 'FAIL'}",
            f"  Style={res.get('appliedStylePreset')} | Quality={res.get('appliedQualityPreset')} | Saved={res.get('savedPath')}",
        ]
        _emit(res, as_json, lines)
        return 0 if res["passed"] else 1

    if cmd == "validate":
        res = validate_recipe_file(args.recipe)
        lines = [
            f"Validate '{args.recipe}': {'PASS' if res['passed'] else 'FAIL'} ({res['elapsedMs']} ms, {res['errorCount']} errors)",
        ]
        for err in res["errors"]:
            lines.append(f"  [ERROR] {err['ruleCode']} @ L{err['line']} ({err['field']}): {err['message']}")
        _emit(res, as_json, lines)
        return 0 if res["passed"] else 1

    if cmd == "export":
        styles = [s.strip() for s in args.styles.split(",") if s.strip()] if args.styles else None
        qualities = [q.strip() for q in args.qualities.split(",") if q.strip()] if args.qualities else None
        try:
            res = export_package(
                recipes=args.recipes,
                export_format=args.export_format,
                out_dir=args.out_dir,
                unity_target=args.unity_target,
                quality_preset=args.quality_preset,
                styles=styles,
                qualities=qualities,
                asset_root=asset_root,
                package_name=args.package_name,
            )
        except Exception as exc:
            err = {"passed": False, "error": str(exc)}
            _emit(err, as_json, [f"Export FAILED: {exc}"])
            return 1
        lines = [
            f"Export [{res['exportFormat']}] PASS -> {res['outputPath']}",
            f"  Files={res['fileCount']} | Size={res['totalSizeBytes']} bytes | Tier-B Leakage={res['auditReport']['tierBLeakageCount']}",
        ]
        _emit(res, as_json, lines)
        return 0

    if cmd == "codegen":
        overrides = json.loads(args.params_json) if args.params_json else None
        rp = Path(args.recipe)
        recipe_input: Any = json.loads(rp.read_text(encoding="utf-8")) if rp.exists() and rp.is_file() else args.recipe
        res = generate_integration_code(
            recipe_or_id=recipe_input,
            target=args.target,
            parameter_overrides=overrides,
            surface_mode=args.surface_mode,
        )
        if "error" in res:
            _emit(res, as_json, [f"Codegen ERROR: {res['error']}"])
            return 1
        _emit(res, as_json, [res["code"]])
        return 0

    if cmd == "ingest":
        archs = [a.strip() for a in args.archetypes.split(",") if a.strip()]
        res = ingest_asset(
            asset_type=args.asset_type,
            input_path=args.input_path,
            asset_name=args.asset_name,
            spdx_license=args.spdx_license,
            archetypes=archs,
            cols=int(args.cols),
            rows=int(args.rows),
            dry_run=bool(args.dry_run),
            asset_root=asset_root,
        )
        lines = [
            f"Ingest '{args.asset_name}' ({args.asset_type}): {'PASS' if res['passed'] else 'REJECTED'} (dryRun={res['dryRun']})",
            f"  {res.get('licenseVerdict') or res.get('message')}",
        ]
        _emit(res, as_json, lines)
        return 0 if res["passed"] else 1

    parser.print_help()
    return 1


if __name__ == "__main__":
    raise SystemExit(main())
