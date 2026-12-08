"""Zero-Dependency Standard JSON-RPC 2.0 MCP stdio Server for VFX-Forge v2.0.

Protocol highlights:
  - Protocol Version: 2024-11-05
  - Transport: stdio with automatic dual-framing compatibility:
      * Content-Length HTTP-style framing (LSP / spec style)
      * Newline-delimited JSON (NDJSON, used by Claude Desktop / Cursor / Codex / AGY / VS Code)
  - Strictly NEVER prints non-protocol output to stdout; all diagnostics go to stderr.
  - Exposes 10 MCP Tools and 5 MCP Resources.
"""

from __future__ import annotations

import json
import sys
import traceback
from pathlib import Path
from typing import Any, BinaryIO, Dict, List, Optional, Tuple

from . import __version__
from .assets import ingest_asset, search_assets
from .catalog import (
    build_catalog_index,
    build_recipe_schema_v2,
    build_style_profile_schema_v2,
)
from .composer import compose_recipe, generate_integration_code
from .config import SCHEMAS_DIR, check_health, set_asset_root
from .exporter import SUPPORTED_EXPORT_FORMATS, SUPPORTED_UNITY_TARGETS, export_package
from .params_schema import build_parameters_schema_document, describe_parameters
from .presets import ARCHETYPES, QUALITY_PRESET_SPECS, STYLE_FAMILIES, STYLE_PRESETS
from .validator import validate_recipe_dict, validate_recipe_file

MCP_PROTOCOL_VERSION = "2024-11-05"
SERVER_INFO = {
    "name": "vfx-forge-mcp",
    "version": __version__,
}

QUICKSTART_GUIDE_MD = """# VFX-Forge v2.0 Quickstart Guide (MCP & CLI)

VFX-Forge v2.0 is a pure-output, zero-Unity-dependency VFX authoring and multi-engine export platform.

## Recommended 4-Step AI Agent Workflow
1. **Inspect health & catalog**: Call `vfx_health_check`, `vfx_list_catalog`, and `vfx_describe_parameters` (64 params across 8 domains).
2. **Search external assets**: Call `vfx_search_assets` to query commercial-safe CC0/MIT assets in `VFX_FORGE_ASSET_ROOT`.
3. **Compose & validate**: Call `vfx_compose_recipe` with `archetype`, `stylePreset` (14 presets across 5 families including `OceanSurvival`), `qualityPreset` (5 platform tiers with per-archetype particle & overdraw budgets), and `parameterOverrides`, then verify via `vfx_validate_recipe` (<1ms).
4. **Export & integrate**: Call `vfx_export_package` (`unity6_urp17_upm`, `unity2022_urp14_upm`, `unity_builtin_pack`, `unitypackage`, `universal_bundle`, or `preset_matrix`) and `vfx_generate_integration_code` (`unity_csharp`, `godot_gdscript`, `unreal_json`, `cli_command`).
"""


def _build_tool_definitions() -> List[Dict[str, Any]]:
    return [
        {
            "name": "vfx_health_check",
            "description": (
                "Check VFX-Forge v2.0 repo integrity, external VFX_FORGE_ASSET_ROOT connectivity, "
                "Python/Pillow/Blender availability, shader pipelines, and external asset pack counts."
            ),
            "inputSchema": {
                "type": "object",
                "properties": {
                    "assetRoot": {
                        "type": "string",
                        "description": "Optional explicit override path for external VFX_FORGE_ASSET_ROOT.",
                    }
                },
                "additionalProperties": False,
            },
        },
        {
            "name": "vfx_set_asset_root",
            "description": (
                "Inspect or dynamically switch the external VFX_FORGE_ASSET_ROOT path. "
                "Set persist=true to save the path back to vfx_forge.config.json."
            ),
            "inputSchema": {
                "type": "object",
                "properties": {
                    "path": {
                        "type": "string",
                        "description": "New external asset root directory. Omit to inspect the current resolved path.",
                    },
                    "persist": {
                        "type": "boolean",
                        "default": False,
                        "description": "When true, persist the new path into vfx_forge.config.json.",
                    },
                },
                "additionalProperties": False,
            },
        },
        {
            "name": "vfx_list_catalog",
            "description": (
                "List built-in full-spectrum recipes (6/6 archetypes), 14 bounded style presets "
                "(5 style families including OceanSurvival), 5 cross-platform quality presets with "
                "per-archetype particle & overdraw budgets, Layer 7 redlines, and stress-test benchmarks."
            ),
            "inputSchema": {
                "type": "object",
                "properties": {
                    "archetype": {
                        "type": "string",
                        "enum": list(ARCHETYPES),
                        "description": "Optional filter by VFX archetype.",
                    },
                    "styleFamily": {
                        "type": "string",
                        "enum": list(STYLE_FAMILIES),
                        "description": "Optional filter by Layer 3 art style family.",
                    },
                    "includeParameters": {
                        "type": "boolean",
                        "default": False,
                        "description": "Include all 64 full parameter descriptors in the response (compact by default).",
                    },
                    "assetRoot": {"type": "string"},
                },
                "additionalProperties": False,
            },
        },
        {
            "name": "vfx_describe_parameters",
            "description": (
                "Query all 64 self-describing VFX-Forge v2.0 parameters across 8 domains "
                "(IDs, qualified IDs, types, ranges, defaults, units, and enum values)."
            ),
            "inputSchema": {
                "type": "object",
                "properties": {
                    "category": {
                        "type": "string",
                        "description": "Optional domain/category filter (e.g. 'Spatial', 'Timing', 'Visual', 'Shader', 'Physics', 'Lighting', 'Quality', 'Gameplay').",
                    },
                    "query": {
                        "type": "string",
                        "description": "Optional keyword search across parameter IDs and descriptions.",
                    },
                },
                "additionalProperties": False,
            },
        },
        {
            "name": "vfx_search_assets",
            "description": (
                "Search the external VFX_FORGE_ASSET_ROOT library (AssetPool, ThirdParty_MIT, OpenSourceVFXLibrary) "
                "by archetype, carrier, SPDX license, keyword, or source, with commercial-safety flags."
            ),
            "inputSchema": {
                "type": "object",
                "properties": {
                    "archetype": {"type": "string", "description": "Filter by archetype (e.g. Burst_Impact, Slash_Trail)."},
                    "carrier": {"type": "string", "description": "Filter by carrier (e.g. Flipbook_6Way, Mesh_Erosion_Scroll)."},
                    "license": {"type": "string", "description": "Filter by SPDX license (e.g. CC0-1.0, MIT, Unlicense)."},
                    "keyword": {"type": "string", "description": "Free-text keyword search."},
                    "source": {
                        "type": "string",
                        "enum": ["AssetPool", "ThirdParty_MIT", "OpenSourceVFXLibrary"],
                        "description": "Filter by asset library source.",
                    },
                    "commercialOnly": {
                        "type": "boolean",
                        "default": False,
                        "description": "When true, exclude Tier-B learning-only repositories.",
                    },
                    "limit": {"type": "integer", "minimum": 1, "maximum": 200, "default": 50},
                    "assetRoot": {"type": "string"},
                },
                "additionalProperties": False,
            },
        },
        {
            "name": "vfx_compose_recipe",
            "description": (
                "Compose and validate a complete v2.0 declarative VFX recipe JSON from high-level intent "
                "(recipeId, archetype, stylePreset, qualityPreset, parameterOverrides, surfaceAnchor, optional savePath)."
            ),
            "inputSchema": {
                "type": "object",
                "required": ["recipeId"],
                "properties": {
                    "recipeId": {"type": "string", "description": "Lowercase slug identifier for the recipe."},
                    "archetype": {"type": "string", "enum": list(ARCHETYPES)},
                    "baseTemplateId": {"type": "string", "description": "Optional base template ID to inherit from."},
                    "stylePreset": {"type": "string", "enum": list(STYLE_PRESETS.keys())},
                    "qualityPreset": {
                        "type": "string",
                        "enum": list(QUALITY_PRESET_SPECS.keys()),
                        "default": "Console_High",
                    },
                    "parameterOverrides": {
                        "type": "object",
                        "description": "Map of any subset of the 64 VfxParamId keys to override values.",
                    },
                    "surfaceAnchor": {
                        "type": "string",
                        "enum": [
                            "OriginWorldUp",
                            "ImpactSurfaceAligned",
                            "ImpactNormalBurst",
                            "ImpactReflectHemisphere",
                            "TravelAxisAligned",
                            "AttachSocket",
                        ],
                    },
                    "displayName": {"type": "string"},
                    "description": {"type": "string"},
                    "savePath": {"type": "string", "description": "Optional file path to save the validated recipe JSON."},
                    "clampOutOfRange": {"type": "boolean", "default": False},
                },
                "additionalProperties": False,
            },
        },
        {
            "name": "vfx_validate_recipe",
            "description": (
                "Sub-millisecond offline validation of any VFX recipe JSON object or file path against "
                "64-parameter bounds, Layer 3 same-family boundary, Layer 4 1.0~1.3x decal spatial lock, "
                "Layer 7 budget redlines, and commercial-license isolation."
            ),
            "inputSchema": {
                "type": "object",
                "properties": {
                    "recipe": {"type": "object", "description": "Inline VFX recipe JSON object to validate."},
                    "recipePath": {"type": "string", "description": "Path to a VFX recipe JSON file on disk."},
                },
                "additionalProperties": False,
            },
        },
        {
            "name": "vfx_export_package",
            "description": (
                "Pure-Python, zero-Unity multi-version/multi-engine exporter supporting all 6 delivery formats: "
                "unity6_urp17_upm, unity2022_urp14_upm, unity_builtin_pack, unitypackage (.unitypackage tar.gz), "
                "universal_bundle (Godot/Unreal/Three.js), and preset_matrix (Multi-Style x Multi-Quality)."
            ),
            "inputSchema": {
                "type": "object",
                "required": ["exportFormat", "outDir"],
                "properties": {
                    "recipes": {
                        "description": "Comma-separated recipe IDs, 'all', or array of recipe IDs / JSON file paths.",
                        "oneOf": [
                            {"type": "string"},
                            {"type": "array", "items": {"type": "string"}},
                        ],
                        "default": "all",
                    },
                    "exportFormat": {
                        "type": "string",
                        "enum": list(SUPPORTED_EXPORT_FORMATS),
                    },
                    "outDir": {"type": "string", "description": "Destination output directory."},
                    "unityTarget": {
                        "type": "string",
                        "enum": list(SUPPORTED_UNITY_TARGETS),
                        "default": "unity6_urp17",
                        "description": "Target Unity render pipeline when exportFormat='unitypackage'.",
                    },
                    "qualityPreset": {
                        "type": "string",
                        "enum": list(QUALITY_PRESET_SPECS.keys()),
                        "default": "Console_High",
                    },
                    "styles": {
                        "type": "array",
                        "items": {"type": "string"},
                        "description": "Optional list of style preset keys for preset_matrix export.",
                    },
                    "qualities": {
                        "type": "array",
                        "items": {"type": "string"},
                        "description": "Optional list of quality preset keys for preset_matrix export.",
                    },
                    "packageName": {"type": "string"},
                    "assetRoot": {"type": "string"},
                },
                "additionalProperties": False,
            },
        },
        {
            "name": "vfx_generate_integration_code",
            "description": (
                "Generate ready-to-paste gameplay integration code for any recipe & parameter overrides: "
                "unity_csharp (with dynamic RaycastHit wall/slope/ground alignment), godot_gdscript, unreal_json, or cli_command."
            ),
            "inputSchema": {
                "type": "object",
                "required": ["recipeId", "target"],
                "properties": {
                    "recipeId": {"type": "string", "description": "Recipe ID or template name."},
                    "recipe": {"type": "object", "description": "Optional inline recipe object."},
                    "target": {
                        "type": "string",
                        "enum": ["unity_csharp", "godot_gdscript", "unreal_json", "cli_command"],
                    },
                    "parameterOverrides": {"type": "object"},
                    "surfaceMode": {
                        "type": "string",
                        "enum": ["raycast", "surface", "play", "projectile", "attached", "all"],
                        "default": "raycast",
                        "description": "Unity C# runtime invocation mode: raycast/surface (PlayAtSurface), play (Play), projectile (PlayProjectile), attached (PlayAttached+StopLoop), or all.",
                    },
                },
                "additionalProperties": False,
            },
        },
        {
            "name": "vfx_ingest_asset",
            "description": (
                "Validate and optionally ingest a commercial-safe CC0/MIT/Unlicense asset into external "
                "VFX_FORGE_ASSET_ROOT (hard license gate, Flipbook centroid UV measurement, Mesh/Texture/VDB verification)."
            ),
            "inputSchema": {
                "type": "object",
                "required": ["assetType", "inputPath", "assetName", "spdxLicense", "archetypes"],
                "properties": {
                    "assetType": {"type": "string", "enum": ["flipbook", "texture", "mesh", "vdb"]},
                    "inputPath": {"type": "string"},
                    "assetName": {"type": "string"},
                    "spdxLicense": {"type": "string"},
                    "archetypes": {"type": "array", "items": {"type": "string"}},
                    "cols": {"type": "integer", "default": 8},
                    "rows": {"type": "integer", "default": 8},
                    "dryRun": {"type": "boolean", "default": True},
                    "assetRoot": {"type": "string"},
                },
                "additionalProperties": False,
            },
        },
    ]


def _build_resource_definitions() -> List[Dict[str, Any]]:
    return [
        {
            "uri": "vfxforge://catalog",
            "name": "VFX-Forge v2.0 Full-Spectrum Catalog",
            "description": "Machine-readable catalog index (6/6 archetypes, 64 parameters, 14 styles across 5 families, 5 qualities with archetypeBudgets, asset summary).",
            "mimeType": "application/json",
        },
        {
            "uri": "vfxforge://parameters",
            "name": "VFX-Forge 64-Parameter Registry",
            "description": "Authoritative 8-domain 64-parameter self-describing metadata schema.",
            "mimeType": "application/json",
        },
        {
            "uri": "vfxforge://schemas/recipe",
            "name": "VFX Recipe JSON Schema (Draft 2020-12)",
            "description": "Authoritative v2.0.0 JSON Schema for declarative VFX recipes.",
            "mimeType": "application/json",
        },
        {
            "uri": "vfxforge://schemas/style",
            "name": "VFX Bounded Style Profile JSON Schema",
            "description": "Authoritative v2.0.0 JSON Schema for Layer 3 bounded same-family style profiles.",
            "mimeType": "application/json",
        },
        {
            "uri": "vfxforge://guides/quickstart",
            "name": "VFX-Forge v2.0 AI & CLI Quickstart Guide",
            "description": "Concise 4-step workflow guide for MCP clients and AI coding agents.",
            "mimeType": "text/markdown",
        },
    ]


TOOLS = _build_tool_definitions()
RESOURCES = _build_resource_definitions()


def _dispatch_tool(name: str, args: Dict[str, Any]) -> Dict[str, Any]:
    if name == "vfx_health_check":
        return check_health(asset_root=args.get("assetRoot"))

    if name == "vfx_set_asset_root":
        return set_asset_root(new_path=args.get("path"), persist=bool(args.get("persist", False)))

    if name == "vfx_list_catalog":
        cat = build_catalog_index(
            asset_root=args.get("assetRoot"),
            archetype_filter=args.get("archetype"),
            style_family_filter=args.get("styleFamily"),
        )
        if not args.get("includeParameters", False):
            cat["parametersSummary"] = {
                "totalParameters": len(cat["parameters"]),
                "hint": "Call vfx_describe_parameters or read vfxforge://parameters for full 64-parameter definitions.",
            }
            del cat["parameters"]
        return cat

    if name == "vfx_describe_parameters":
        return describe_parameters(category=args.get("category"), query=args.get("query"))

    if name == "vfx_search_assets":
        return search_assets(
            archetype=args.get("archetype"),
            carrier=args.get("carrier"),
            license=args.get("license"),
            keyword=args.get("keyword"),
            source=args.get("source"),
            commercial_only=bool(args.get("commercialOnly", False)),
            limit=int(args.get("limit", 50)),
            asset_root=args.get("assetRoot"),
        )

    if name == "vfx_compose_recipe":
        return compose_recipe(
            recipe_id=str(args["recipeId"]),
            archetype=args.get("archetype"),
            base_template_id=args.get("baseTemplateId"),
            style_preset=args.get("stylePreset"),
            quality_preset=str(args.get("qualityPreset") or "Console_High"),
            parameter_overrides=args.get("parameterOverrides"),
            surface_anchor=args.get("surfaceAnchor"),
            display_name=args.get("displayName"),
            description=args.get("description"),
            save_path=args.get("savePath"),
            clamp_out_of_range=bool(args.get("clampOutOfRange", False)),
        )

    if name == "vfx_validate_recipe":
        if "recipe" in args and args["recipe"] is not None:
            return validate_recipe_dict(args["recipe"])
        if "recipePath" in args and args["recipePath"]:
            return validate_recipe_file(args["recipePath"])
        return {"passed": False, "error": "Provide either 'recipe' object or 'recipePath' string."}

    if name == "vfx_export_package":
        return export_package(
            recipes=args.get("recipes", "all"),
            export_format=str(args["exportFormat"]),
            out_dir=str(args["outDir"]),
            unity_target=str(args.get("unityTarget") or "unity6_urp17"),
            quality_preset=str(args.get("qualityPreset") or "Console_High"),
            styles=args.get("styles"),
            qualities=args.get("qualities"),
            asset_root=args.get("assetRoot"),
            package_name=args.get("packageName"),
        )

    if name == "vfx_generate_integration_code":
        target_recipe = args.get("recipe") if isinstance(args.get("recipe"), dict) else str(args["recipeId"])
        return generate_integration_code(
            recipe_or_id=target_recipe,
            target=str(args["target"]),
            parameter_overrides=args.get("parameterOverrides"),
            surface_mode=str(args.get("surfaceMode") or "raycast"),
        )

    if name == "vfx_ingest_asset":
        return ingest_asset(
            asset_type=str(args["assetType"]),
            input_path=str(args["inputPath"]),
            asset_name=str(args["assetName"]),
            spdx_license=str(args["spdxLicense"]),
            archetypes=list(args["archetypes"]),
            cols=int(args.get("cols", 8)),
            rows=int(args.get("rows", 8)),
            dry_run=bool(args.get("dryRun", True)),
            asset_root=args.get("assetRoot"),
        )

    raise KeyError(f"Unknown tool: {name}")


def _read_resource(uri: str) -> Dict[str, Any]:
    if uri == "vfxforge://catalog":
        cat_file = SCHEMAS_DIR / "vfx_catalog_index.json"
        text = cat_file.read_text(encoding="utf-8") if cat_file.exists() else json.dumps(build_catalog_index(), indent=2)
        return {"contents": [{"uri": uri, "mimeType": "application/json", "text": text}]}

    if uri == "vfxforge://parameters":
        p_file = SCHEMAS_DIR / "vfx_parameters.schema.json"
        text = p_file.read_text(encoding="utf-8") if p_file.exists() else json.dumps(build_parameters_schema_document(), indent=2)
        return {"contents": [{"uri": uri, "mimeType": "application/json", "text": text}]}

    if uri == "vfxforge://schemas/recipe":
        r_file = SCHEMAS_DIR / "vfx_recipe.schema.json"
        text = r_file.read_text(encoding="utf-8") if r_file.exists() else json.dumps(build_recipe_schema_v2(), indent=2)
        return {"contents": [{"uri": uri, "mimeType": "application/json", "text": text}]}

    if uri == "vfxforge://schemas/style":
        s_file = SCHEMAS_DIR / "vfx_style_profile.schema.json"
        text = s_file.read_text(encoding="utf-8") if s_file.exists() else json.dumps(build_style_profile_schema_v2(), indent=2)
        return {"contents": [{"uri": uri, "mimeType": "application/json", "text": text}]}

    if uri == "vfxforge://guides/quickstart":
        return {"contents": [{"uri": uri, "mimeType": "text/markdown", "text": QUICKSTART_GUIDE_MD}]}

    raise KeyError(f"Unknown resource URI: {uri}")


def handle_jsonrpc_request(req: Dict[str, Any]) -> Optional[Dict[str, Any]]:
    """Process a single JSON-RPC 2.0 request and return the response dict (None for notifications)."""
    if not isinstance(req, dict) or req.get("jsonrpc") != "2.0":
        return {
            "jsonrpc": "2.0",
            "id": req.get("id") if isinstance(req, dict) else None,
            "error": {"code": -32600, "message": "Invalid Request: expected JSON-RPC 2.0 object."},
        }

    req_id = req.get("id")
    method = str(req.get("method") or "")
    params = req.get("params") or {}
    is_notification = "id" not in req

    if method == "notifications/initialized" or method.startswith("notifications/"):
        return None

    try:
        if method == "initialize":
            result = {
                "protocolVersion": MCP_PROTOCOL_VERSION,
                "capabilities": {
                    "tools": {"listChanged": False},
                    "resources": {"subscribe": False, "listChanged": False},
                },
                "serverInfo": SERVER_INFO,
            }
        elif method == "ping":
            result = {}
        elif method == "tools/list":
            result = {"tools": TOOLS}
        elif method == "tools/call":
            tname = str(params.get("name") or "")
            targs = params.get("arguments") or {}
            if not isinstance(targs, dict):
                raise ValueError("tools/call arguments must be an object.")
            payload = _dispatch_tool(tname, targs)
            result = {
                "content": [
                    {
                        "type": "text",
                        "text": json.dumps(payload, indent=2, ensure_ascii=False),
                    }
                ],
                "structuredContent": payload,
                "isError": False,
            }
        elif method == "resources/list":
            result = {"resources": RESOURCES}
        elif method == "resources/read":
            uri = str(params.get("uri") or "")
            result = _read_resource(uri)
        elif method == "shutdown":
            result = {}
        else:
            if is_notification:
                return None
            return {
                "jsonrpc": "2.0",
                "id": req_id,
                "error": {"code": -32601, "message": f"Method not found: {method}"},
            }

        if is_notification:
            return None
        return {"jsonrpc": "2.0", "id": req_id, "result": result}

    except KeyError as exc:
        if is_notification:
            return None
        return {
            "jsonrpc": "2.0",
            "id": req_id,
            "error": {"code": -32602, "message": str(exc)},
        }
    except Exception as exc:
        sys.stderr.write(f"[vfx-forge-mcp] Error handling {method}: {exc}\n{traceback.format_exc()}\n")
        sys.stderr.flush()
        if is_notification:
            return None
        return {
            "jsonrpc": "2.0",
            "id": req_id,
            "error": {"code": -32603, "message": f"Internal error: {exc}"},
        }


def _read_framed_message(stream: BinaryIO) -> Tuple[Optional[Dict[str, Any]], str]:
    """Read one MCP JSON-RPC message, auto-detecting Content-Length framing vs NDJSON."""
    while True:
        first_line = stream.readline()
        if not first_line:
            return None, "eof"
        stripped = first_line.strip()
        if not stripped:
            continue

        # NDJSON framing (single line starting with '{' or '[')
        if stripped.startswith(b"{") or stripped.startswith(b"["):
            return json.loads(stripped.decode("utf-8")), "ndjson"

        # Content-Length header framing
        headers: Dict[str, str] = {}
        line_bytes = first_line
        while True:
            text = line_bytes.decode("ascii", errors="replace").strip()
            if not text:
                break
            if ":" in text:
                k, v = text.split(":", 1)
                headers[k.strip().lower()] = v.strip()
            line_bytes = stream.readline()
            if not line_bytes:
                return None, "eof"

        length_str = headers.get("content-length")
        if not length_str:
            raise ValueError(f"Missing Content-Length header in framed MCP message: {headers}")
        length = int(length_str)
        body = stream.read(length)
        if len(body) < length:
            return None, "eof"
        return json.loads(body.decode("utf-8")), "content-length"


def _write_framed_message(stream: BinaryIO, payload: Dict[str, Any], framing: str) -> None:
    raw = json.dumps(payload, ensure_ascii=False, separators=(",", ":")).encode("utf-8")
    if framing == "content-length":
        header = f"Content-Length: {len(raw)}\r\n\r\n".encode("ascii")
        stream.write(header + raw)
    else:
        stream.write(raw + b"\n")
    stream.flush()


def serve_stdio(
    in_stream: Optional[BinaryIO] = None,
    out_stream: Optional[BinaryIO] = None,
) -> int:
    """Run the MCP stdio JSON-RPC 2.0 loop until EOF."""
    stdin = in_stream or sys.stdin.buffer
    stdout = out_stream or sys.stdout.buffer

    sys.stderr.write(f"[vfx-forge-mcp] Started v{__version__} (protocol {MCP_PROTOCOL_VERSION}, dual Content-Length/NDJSON)\n")
    sys.stderr.flush()

    while True:
        try:
            msg, framing = _read_framed_message(stdin)
        except json.JSONDecodeError as exc:
            err_resp = {
                "jsonrpc": "2.0",
                "id": None,
                "error": {"code": -32700, "message": f"Parse error: {exc}"},
            }
            _write_framed_message(stdout, err_resp, "ndjson")
            continue
        except Exception as exc:
            sys.stderr.write(f"[vfx-forge-mcp] Transport read error: {exc}\n")
            sys.stderr.flush()
            break

        if msg is None or framing == "eof":
            break

        resp = handle_jsonrpc_request(msg)
        if resp is not None:
            _write_framed_message(stdout, resp, framing)

    return 0


def main() -> int:
    return serve_stdio()


if __name__ == "__main__":
    raise SystemExit(main())
