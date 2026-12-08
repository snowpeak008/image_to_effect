"""Full End-to-End Automated Test Suite for VFX-Forge v2.0 (Wave 2B).

Covers:
  1. External VFX_FORGE_ASSET_ROOT resolution priority (--asset-root > env > config > default)
  2. 64-parameter 8-domain completeness, clamping, 10 styles (4 families), 5 quality presets,
     valid recipe PASS & invalid counterexample HARD REJECT
  3. Real subprocess `python -m vfx_forge.mcp_server` over BOTH NDJSON and Content-Length framing:
     initialize -> tools/list (10/10) -> resources/list (5/5) -> resources/read (5/5) -> tools/call (10/10)
  4. All 6 pure-Python zero-Unity export formats + tarfile unpacking & GUID/.meta/Linear-sRGB verification
     of generated .unitypackage + 0 Tier-B leakage audit
  5. All CLI subcommands via real subprocesses (both `python -m vfx_forge.cli` and `Tools/vfx_forge_cli.py`)
"""

from __future__ import annotations

import json
import os
import re
import subprocess
import sys
import tarfile
import tempfile
import unittest
from pathlib import Path
from typing import Any, Dict, List

FORGE_ROOT = Path(__file__).resolve().parent.parent
if str(FORGE_ROOT) not in sys.path:
    sys.path.insert(0, str(FORGE_ROOT))

from vfx_forge.assets import ingest_asset, search_assets
from vfx_forge.catalog import build_catalog_index
from vfx_forge.composer import compose_recipe, generate_integration_code
from vfx_forge.config import (
    DEFAULT_ASSET_ROOT,
    ENV_VAR_NAME,
    clear_runtime_asset_root_override,
    resolve_asset_root_with_source,
)
from vfx_forge.exporter import (
    FORBIDDEN_EXPORT_PATH_TOKENS,
    export_package,
)
from vfx_forge.params_schema import (
    PARAM_DOMAINS,
    PARAMETERS_64,
    clamp_parameter_value,
    describe_parameters,
    validate_parameter_value,
)
from vfx_forge.presets import (
    ARCHETYPES,
    BASE_RECIPE_TEMPLATES,
    LAYER7_GLOBAL_REDLINES,
    QUALITY_PRESET_SPECS,
    QUALITY_PRESETS,
    SHARED_COMPILER_ASSETS,
    STYLE_FAMILIES,
    STYLE_PRESETS,
)
from vfx_forge.validator import validate_recipe_dict, validate_recipe_file

EXPECTED_64_PARAM_IDS = [
    # Spatial & Surface (12)
    "uniformScale", "aoeRadiusMeters", "beamLengthMeters", "arcAngleDegrees",
    "heightScale", "yawOffsetDegrees", "pitchOffsetDegrees", "rollOffsetDegrees",
    "surfaceOffsetMeters", "flipbookOriginUvY", "billboardMode", "surfaceKind",
    # Timing & Choreography (10)
    "tempoScale", "startDelaySeconds", "startDuration", "loopDuration",
    "endDuration", "castDuration", "travelSpeedMetersPerSec", "impactDelaySeconds",
    "fadeInRatio", "deterministicSeed",
    # Visual & Color Grading (10)
    "primaryColorHdr", "secondaryColorHdr", "tertiaryAccentColorHdr", "smokeAlbedoTint",
    "smokeShadowTint", "emissionGain", "alphaScale", "hueShiftDegrees",
    "saturationScale", "contrastGamma",
    # Shader & Material Stylization (10)
    "erosionSharpness", "erosionSoftness", "distortionStrength", "lightingResponse",
    "ambientGiStrength", "softParticleFade", "fresnelPower", "flowScrollSpeedU",
    "flowScrollSpeedV", "noiseTilingScale",
    # Physics & Kinematics (6)
    "gravityMultiplier", "airDrag", "burstInitialSpeed", "angularSpinSpeed",
    "bounceElasticity", "turbulenceStrength",
    # Lighting & Post-FX Feedback (6)
    "enableDynamicLight", "lightIntensityScale", "lightRangeScale", "enableCameraShake",
    "cameraShakeAmplitude", "cameraShakeDuration",
    # Platform Quality & LOD (6)
    "qualityPreset", "lodTier", "particleRateMultiplier", "enableDistortionPass",
    "enableDebris", "enableDecal",
    # Gameplay & Audio Hooks (4)
    "decalLifetimeSeconds", "hitStopMs", "sfxCueId", "damageRadiusSyncRatio",
]

EXPECTED_10_MCP_TOOLS = {
    "vfx_health_check",
    "vfx_set_asset_root",
    "vfx_list_catalog",
    "vfx_describe_parameters",
    "vfx_search_assets",
    "vfx_compose_recipe",
    "vfx_validate_recipe",
    "vfx_export_package",
    "vfx_generate_integration_code",
    "vfx_ingest_asset",
}

EXPECTED_5_MCP_RESOURCES = {
    "vfxforge://catalog",
    "vfxforge://parameters",
    "vfxforge://schemas/recipe",
    "vfxforge://schemas/style",
    "vfxforge://guides/quickstart",
}

HEX32_RE = re.compile(r"^[0-9a-f]{32}$")


class TestConfigAndResolution(unittest.TestCase):
    def setUp(self) -> None:
        clear_runtime_asset_root_override()
        self._orig_env = os.environ.get(ENV_VAR_NAME)

    def tearDown(self) -> None:
        clear_runtime_asset_root_override()
        if self._orig_env is None:
            os.environ.pop(ENV_VAR_NAME, None)
        else:
            os.environ[ENV_VAR_NAME] = self._orig_env

    def test_asset_root_resolution_priority(self) -> None:
        with tempfile.TemporaryDirectory() as td:
            cfg_path = Path(td) / "vfx_forge.config.json"
            cfg_path.write_text(json.dumps({"assetRoot": r"C:\cfg_assets"}), encoding="utf-8")

            # 1. Explicit arg beats env and config
            os.environ[ENV_VAR_NAME] = r"C:\env_assets"
            p, src = resolve_asset_root_with_source(explicit_override=r"C:\cli_assets", config_path=cfg_path)
            self.assertEqual(str(p), r"C:\cli_assets")
            self.assertEqual(src, "explicit_arg")

            # 2. Env beats config
            p, src = resolve_asset_root_with_source(config_path=cfg_path)
            self.assertEqual(str(p), r"C:\env_assets")
            self.assertEqual(src, f"env:{ENV_VAR_NAME}")

            # 3. Config beats default fallback
            os.environ.pop(ENV_VAR_NAME, None)
            p, src = resolve_asset_root_with_source(config_path=cfg_path)
            self.assertEqual(str(p), r"C:\cfg_assets")
            self.assertTrue(src.startswith("config:"))

            # 4. Real repo config points to F:\workwork\tools\vfx-forge-assets
            p_real, _ = resolve_asset_root_with_source()
            self.assertEqual(p_real, DEFAULT_ASSET_ROOT)
            self.assertTrue(p_real.exists(), f"External asset root not found: {p_real}")


class TestParametersPresetsAndValidation(unittest.TestCase):
    def test_64_parameters_exact_ids_domains_and_clamping(self) -> None:
        self.assertEqual(len(PARAMETERS_64), 64)
        self.assertEqual(len(PARAM_DOMAINS), 8)
        actual_ids = [p.id for p in PARAMETERS_64]
        self.assertEqual(actual_ids, EXPECTED_64_PARAM_IDS)

        # Clamping checks
        self.assertEqual(clamp_parameter_value("uniformScale", 999.0), 10.0)
        self.assertEqual(clamp_parameter_value("uniformScale", -5.0), 0.1)
        self.assertEqual(clamp_parameter_value("hitStopMs", 500.0), 250.0)
        self.assertEqual(clamp_parameter_value("qualityPreset", 99), "WebGL_Lite")

        # Legacy v1 alias compatibility
        ok, err, norm = validate_parameter_value("visual.erosionSharpness", 1.2)
        self.assertTrue(ok, err)
        self.assertEqual(norm, 1.2)
        ok_bad, _, _ = validate_parameter_value("spatial.uniformScale", 25.0)
        self.assertFalse(ok_bad)

        # Describe filter
        shader_info = describe_parameters(category="Shader")
        self.assertEqual(shader_info["matchedCount"], 10)

        # Cross-verify 64/64 qualified IDs 1:1 against C# VfxParamId.cs (read-only)
        cs_path = FORGE_ROOT / "Packages" / "com.vfxforge.core" / "Runtime" / "Layer3_Style" / "VfxParamId.cs"
        if cs_path.exists():
            cs_text = cs_path.read_text(encoding="utf-8")
            cs_ids = re.findall(r'public\s+const\s+string\s+\w+\s*=\s*"([^"]+)"\s*;', cs_text)
            if len(cs_ids) == 64:
                py_qids = [p.qualified_id for p in PARAMETERS_64]
                self.assertEqual(py_qids, cs_ids, "Python 64 qualified IDs diverged from C# VfxParamId.cs!")

    def test_presets_and_validation_rules(self) -> None:
        # 6/6 archetypes, 14 styles across 5 families (including 4 OceanSurvival), 5 quality presets
        self.assertEqual(len(BASE_RECIPE_TEMPLATES), 6)
        self.assertEqual(len(STYLE_PRESETS), 14)
        self.assertEqual(len(QUALITY_PRESET_SPECS), 5)
        self.assertIs(QUALITY_PRESETS, QUALITY_PRESET_SPECS)

        covered_families = {s["styleFamily"] for s in STYLE_PRESETS.values()}
        self.assertEqual(covered_families, set(STYLE_FAMILIES))

        # Every built-in base template must PASS validation
        for rid, tmpl in BASE_RECIPE_TEMPLATES.items():
            res = validate_recipe_dict(tmpl)
            self.assertTrue(res["passed"], f"Built-in template '{rid}' failed: {res['errors']}")

        # Valid v1.0 example recipes must PASS (backward compatibility)
        for ex in ("ai_demo_void_nova_burst.json", "ai_demo_frost_cleave_slash.json"):
            res = validate_recipe_file(FORGE_ROOT / "Examples" / "Recipes" / ex)
            self.assertTrue(res["passed"], f"Example '{ex}' failed: {res['errors']}")

        # Intentional invalid counterexample must HARD REJECT with exact rule codes
        bad = validate_recipe_file(FORGE_ROOT / "Examples" / "Recipes" / "invalid_cross_family_reject.json")
        self.assertFalse(bad["passed"])
        codes = {e["ruleCode"] for e in bad["errors"]}
        self.assertIn("L4_STYLE_FAMILY_MISMATCH", codes)
        self.assertIn("L4_MODULE_STYLE_CONFLICT", codes)
        self.assertIn("L4_SPATIAL_LOCK_RATIO", codes)
        self.assertIn("M2_PARAM_RANGE", codes)

        # Tier-B asset leakage in recipe must HARD REJECT
        composed = compose_recipe("tierb_leak_test", archetype="Burst_Impact", style_preset="DarkARPG_Hellfire")
        self.assertTrue(composed["passed"])
        bad_rec = composed["recipe"]
        bad_rec["assetDependencies"]["textures"].append("OpenSourceVFXLibrary/repos/529324416_UnityShaderMagicBook/test.png")
        leak_res = validate_recipe_dict(bad_rec)
        self.assertFalse(leak_res["passed"])
        self.assertIn("V2_TIERB_LEAKAGE", {e["ruleCode"] for e in leak_res["errors"]})

    def test_external_asset_search_and_zero_tierb_commercial_filter(self) -> None:
        all_res = search_assets(limit=100)
        self.assertTrue(all_res["assetRootExists"])
        self.assertGreaterEqual(all_res["totalIndexed"], 20)

        comm_res = search_assets(commercial_only=True, limit=100)
        self.assertGreater(comm_res["matchedCount"], 0)
        for a in comm_res["assets"]:
            self.assertTrue(a["commercialSafe"], f"Non-commercial asset leaked in commercialOnly search: {a}")


class TestSixPurePythonExporters(unittest.TestCase):
    def _assert_zero_tierb(self, paths: List[str]) -> None:
        for p in paths:
            low = p.replace("\\", "/").lower()
            for tok in FORBIDDEN_EXPORT_PATH_TOKENS:
                self.assertNotIn(tok, low, f"Forbidden Tier-B token '{tok}' leaked into exported path: {p}")

    def test_all_six_export_formats_and_unitypackage_tar_inspection(self) -> None:
        with tempfile.TemporaryDirectory() as td:
            root = Path(td)

            # 1. unity6_urp17_upm
            r1 = export_package(
                recipes="burst_hellfire,slash_crimson_heavy",
                export_format="unity6_urp17_upm",
                quality_preset="PC_Ultra",
                out_dir=root / "u6_upm",
            )
            self.assertTrue(r1["passed"])
            self.assertEqual(r1["auditReport"]["tierBLeakageCount"], 0)
            pkg1 = json.loads((root / "u6_upm" / "package.json").read_text(encoding="utf-8"))
            self.assertEqual(pkg1["unity"], "6000.0")
            self.assertTrue((root / "u6_upm" / "THIRD_PARTY_NOTICES.md").exists())
            self.assertTrue((root / "u6_upm" / "Editor" / "Layer2_Authoring" / "VfxAutoMaterializer.cs").exists())
            self.assertGreater(len(list((root / "u6_upm" / "Shaders").glob("*.shader"))), 0)

            # 2. unity2022_urp14_upm
            r2 = export_package(
                recipes="burst_hellfire",
                export_format="unity2022_urp14_upm",
                quality_preset="Console_High",
                out_dir=root / "u2022_upm",
            )
            self.assertTrue(r2["passed"])
            pkg2 = json.loads((root / "u2022_upm" / "package.json").read_text(encoding="utf-8"))
            self.assertEqual(pkg2["unity"], "2022.3")
            self.assertGreater(len(list((root / "u2022_upm" / "Shaders" / "URP14").glob("*.shader"))), 0)

            # 3. unity_builtin_pack
            r3 = export_package(
                recipes="zone_arcane_ward",
                export_format="unity_builtin_pack",
                quality_preset="Mobile_Low",
                out_dir=root / "builtin_pack",
            )
            self.assertTrue(r3["passed"])
            pkg3 = json.loads((root / "builtin_pack" / "package.json").read_text(encoding="utf-8"))
            self.assertEqual(pkg3["dependencies"], {})
            self.assertGreater(len(list((root / "builtin_pack" / "Shaders" / "BuiltIn").glob("*.shader"))), 0)

            # 4. unitypackage (tar.gz pure Python) — test unpacking & GUID / .meta / Linear vs sRGB verification
            r4 = export_package(
                recipes="burst_hellfire,slash_crimson_heavy",
                export_format="unitypackage",
                unity_target="unity6_urp17",
                quality_preset="Mobile_Mid",
                out_dir=root / "upkg_dir",
            )
            self.assertTrue(r4["passed"])
            upkg_path = Path(r4["outputPath"])
            self.assertTrue(upkg_path.exists())
            self.assertEqual(upkg_path.suffix, ".unitypackage")

            with tarfile.open(upkg_path, "r:gz") as tf:
                names = tf.getnames()
                by_guid: Dict[str, Dict[str, bytes]] = {}
                for m in tf.getmembers():
                    parts = m.name.split("/", 1)
                    self.assertEqual(len(parts), 2, f"Malformed unitypackage entry: {m.name}")
                    guid, leaf = parts
                    self.assertRegex(guid, HEX32_RE, f"Invalid 32-hex GUID: {guid}")
                    fobj = tf.extractfile(m)
                    assert fobj is not None
                    by_guid.setdefault(guid, {})[leaf] = fobj.read()

            self.assertGreater(len(by_guid), 10)
            pathnames: List[str] = []
            saw_linear_tex = False
            saw_srgb_tex = False
            saw_model_importer = False
            saw_mono_importer = False
            saw_shader_importer = False

            for guid, parts in by_guid.items():
                self.assertIn("pathname", parts)
                self.assertIn("asset.meta", parts)
                pn = parts["pathname"].decode("utf-8")
                meta = parts["asset.meta"].decode("utf-8")
                pathnames.append(pn)
                self.assertIn(f"guid: {guid}", meta)
                if "folderAsset: yes" not in meta:
                    self.assertIn("asset", parts, f"Missing asset payload for {pn}")
                if pn.endswith("_6way_rlt.png"):
                    self.assertIn("TextureImporter:", meta)
                    self.assertIn("sRGBTexture: 0", meta)
                    self.assertIn("maxTextureSize: 1024", meta)
                    saw_linear_tex = True
                elif pn.endswith("_albedo_alpha_2k.png"):
                    self.assertIn("TextureImporter:", meta)
                    self.assertIn("sRGBTexture: 1", meta)
                    saw_srgb_tex = True
                elif pn.endswith(".obj"):
                    self.assertIn("ModelImporter:", meta)
                    saw_model_importer = True
                elif pn.endswith(".cs"):
                    self.assertIn("MonoImporter:", meta)
                    saw_mono_importer = True
                elif pn.endswith(".shader"):
                    self.assertIn("ShaderImporter:", meta)
                    saw_shader_importer = True

            self.assertTrue(saw_linear_tex, "Expected Linear 6-Way RLT TextureImporter with sRGBTexture: 0")
            self.assertTrue(saw_srgb_tex, "Expected sRGB Albedo TextureImporter with sRGBTexture: 1")
            self.assertTrue(saw_model_importer)
            self.assertTrue(saw_mono_importer)
            self.assertTrue(saw_shader_importer)
            self._assert_zero_tierb(pathnames)

            # 5. universal_bundle (Godot 4 / Unreal 5 / Three.js)
            r5 = export_package(
                recipes="all",
                export_format="universal_bundle",
                quality_preset="Mobile_Mid",
                out_dir=root / "universal",
            )
            self.assertTrue(r5["passed"])
            for rel in (
                "manifest.json",
                "parameters_64.json",
                "THIRD_PARTY_NOTICES.md",
                "textures/CHANNEL_CONTRACT.md",
                "integrations/godot4_vfx_loader.gd",
                "integrations/threejs_vfx_preset.json",
                "integrations/unreal_data_table.json",
            ):
                self.assertTrue((root / "universal" / rel).exists(), f"Missing universal_bundle file: {rel}")
            self.assertEqual(len(list((root / "universal" / "recipes").glob("*.json"))), 6)

            # 6. preset_matrix (5 styles x 3 qualities = 15 variants)
            r6 = export_package(
                recipes="burst_hellfire",
                export_format="preset_matrix",
                out_dir=root / "matrix",
            )
            self.assertTrue(r6["passed"])
            self.assertEqual(r6["variantCount"], 15)
            self.assertEqual(len(list((root / "matrix" / "recipes").glob("*.json"))), 15)
            self.assertEqual(len(list((root / "matrix" / "materials").glob("*.json"))), 15)
            comp = json.loads((root / "matrix" / "budget_comparison.json").read_text(encoding="utf-8"))
            self.assertEqual(len(comp), 15)
            self.assertTrue((root / "matrix" / "budget_comparison.md").exists())


class TestMcpStdioServerSubprocess(unittest.TestCase):
    def _send_ndjson(self, proc: subprocess.Popen[bytes], payload: Dict[str, Any]) -> None:
        assert proc.stdin is not None
        raw = (json.dumps(payload, separators=(",", ":")) + "\n").encode("utf-8")
        proc.stdin.write(raw)
        proc.stdin.flush()

    def _recv_ndjson(self, proc: subprocess.Popen[bytes]) -> Dict[str, Any]:
        assert proc.stdout is not None
        line = proc.stdout.readline()
        self.assertTrue(line, "EOF received unexpectedly from MCP server stdout")
        return json.loads(line.decode("utf-8"))

    def _send_content_length(self, proc: subprocess.Popen[bytes], payload: Dict[str, Any]) -> None:
        assert proc.stdin is not None
        body = json.dumps(payload, separators=(",", ":")).encode("utf-8")
        header = f"Content-Length: {len(body)}\r\n\r\n".encode("ascii")
        proc.stdin.write(header + body)
        proc.stdin.flush()

    def _recv_content_length(self, proc: subprocess.Popen[bytes]) -> Dict[str, Any]:
        assert proc.stdout is not None
        headers: Dict[str, str] = {}
        while True:
            line = proc.stdout.readline()
            self.assertTrue(line, "EOF while reading Content-Length headers")
            s = line.decode("ascii").strip()
            if not s:
                break
            k, v = s.split(":", 1)
            headers[k.strip().lower()] = v.strip()
        length = int(headers["content-length"])
        body = proc.stdout.read(length)
        return json.loads(body.decode("utf-8"))

    def test_mcp_server_ndjson_all_10_tools_and_5_resources(self) -> None:
        proc = subprocess.Popen(
            [sys.executable, "-m", "vfx_forge.mcp_server"],
            cwd=str(FORGE_ROOT),
            stdin=subprocess.PIPE,
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
        )
        try:
            with tempfile.TemporaryDirectory() as td:
                td_path = Path(td)

                # 1. initialize
                self._send_ndjson(proc, {
                    "jsonrpc": "2.0",
                    "id": 1,
                    "method": "initialize",
                    "params": {"protocolVersion": "2024-11-05", "capabilities": {}, "clientInfo": {"name": "e2e", "version": "1.0"}},
                })
                init_resp = self._recv_ndjson(proc)
                self.assertEqual(init_resp["result"]["protocolVersion"], "2024-11-05")
                self.assertEqual(init_resp["result"]["serverInfo"]["name"], "vfx-forge-mcp")

                # notification (no response expected)
                self._send_ndjson(proc, {"jsonrpc": "2.0", "method": "notifications/initialized"})

                # 2. tools/list -> 10/10
                self._send_ndjson(proc, {"jsonrpc": "2.0", "id": 2, "method": "tools/list"})
                tools_resp = self._recv_ndjson(proc)
                tool_names = {t["name"] for t in tools_resp["result"]["tools"]}
                self.assertEqual(tool_names, EXPECTED_10_MCP_TOOLS)

                # 3. resources/list -> 5/5
                self._send_ndjson(proc, {"jsonrpc": "2.0", "id": 3, "method": "resources/list"})
                res_list = self._recv_ndjson(proc)
                res_uris = {r["uri"] for r in res_list["result"]["resources"]}
                self.assertEqual(res_uris, EXPECTED_5_MCP_RESOURCES)

                # 4. resources/read -> all 5/5
                req_id = 10
                for uri in sorted(EXPECTED_5_MCP_RESOURCES):
                    req_id += 1
                    self._send_ndjson(proc, {"jsonrpc": "2.0", "id": req_id, "method": "resources/read", "params": {"uri": uri}})
                    rr = self._recv_ndjson(proc)
                    contents = rr["result"]["contents"]
                    self.assertEqual(len(contents), 1)
                    self.assertTrue(len(contents[0]["text"]) > 50)

                # 5. tools/call -> ALL 10/10 tools
                def call_tool(name: str, arguments: Dict[str, Any]) -> Dict[str, Any]:
                    nonlocal req_id
                    req_id += 1
                    self._send_ndjson(proc, {
                        "jsonrpc": "2.0",
                        "id": req_id,
                        "method": "tools/call",
                        "params": {"name": name, "arguments": arguments},
                    })
                    resp = self._recv_ndjson(proc)
                    self.assertNotIn("error", resp, f"Tool {name} returned JSON-RPC error: {resp}")
                    return resp["result"]["structuredContent"]

                # Tool 1: vfx_health_check
                h = call_tool("vfx_health_check", {})
                self.assertEqual(h["status"], "healthy")
                self.assertTrue(h["assetRoot"]["exists"])

                # Tool 2: vfx_set_asset_root (inspect current)
                sr = call_tool("vfx_set_asset_root", {})
                self.assertEqual(sr["status"], "ok")
                self.assertTrue(sr["exists"])

                # Tool 3: vfx_list_catalog
                cat = call_tool("vfx_list_catalog", {})
                self.assertEqual(cat["summary"]["archetypeCoverage"], "6/6")
                self.assertEqual(cat["summary"]["parameterCount"], 64)

                # Tool 4: vfx_describe_parameters
                pr = call_tool("vfx_describe_parameters", {"category": "Physics"})
                self.assertEqual(pr["totalParameters"], 64)
                self.assertEqual(pr["matchedCount"], 6)

                # Tool 5: vfx_search_assets
                sa = call_tool("vfx_search_assets", {"archetype": "Burst_Impact", "commercialOnly": True})
                self.assertGreater(sa["matchedCount"], 0)
                self.assertTrue(all(a["commercialSafe"] for a in sa["assets"]))

                # Tool 6: vfx_compose_recipe
                composed_path = td_path / "mcp_composed_void.json"
                comp = call_tool("vfx_compose_recipe", {
                    "recipeId": "mcp_void_burst",
                    "archetype": "Burst_Impact",
                    "stylePreset": "DarkARPG_ShadowVoid",
                    "qualityPreset": "Mobile_Mid",
                    "surfaceAnchor": "ImpactNormalBurst",
                    "parameterOverrides": {"aoeRadiusMeters": 3.0, "hitStopMs": 55.0},
                    "savePath": str(composed_path),
                })
                self.assertTrue(comp["passed"])
                self.assertTrue(composed_path.exists())

                # Tool 7: vfx_validate_recipe (pass + reject)
                v_ok = call_tool("vfx_validate_recipe", {"recipePath": str(composed_path)})
                self.assertTrue(v_ok["passed"])
                v_bad = call_tool("vfx_validate_recipe", {
                    "recipePath": str(FORGE_ROOT / "Examples" / "Recipes" / "invalid_cross_family_reject.json")
                })
                self.assertFalse(v_bad["passed"])

                # Tool 8: vfx_export_package
                exp = call_tool("vfx_export_package", {
                    "recipes": [str(composed_path)],
                    "exportFormat": "unitypackage",
                    "unityTarget": "unity2022_urp14",
                    "qualityPreset": "Mobile_Mid",
                    "outDir": str(td_path / "mcp_export"),
                })
                self.assertTrue(exp["passed"])
                self.assertEqual(exp["auditReport"]["tierBLeakageCount"], 0)
                self.assertTrue(Path(exp["outputPath"]).exists())

                # Tool 9: vfx_generate_integration_code
                cg = call_tool("vfx_generate_integration_code", {
                    "recipeId": "burst_hellfire",
                    "target": "unity_csharp",
                    "parameterOverrides": {"uniformScale": 1.35, "hitStopMs": 40.0},
                })
                self.assertIn("VfxForge.PlayAtSurface", cg["code"])
                self.assertIn("RaycastHit", cg["code"])

                # Tool 10: vfx_ingest_asset (dryRun valid CC0 flipbook + rejected NC license)
                sample_fb = DEFAULT_ASSET_ROOT / "AssetPool" / "02_Flipbooks_6Way" / "embergen_ground_exp" / "embergen_ground_exp_fire_alpha.png"
                ing_ok = call_tool("vfx_ingest_asset", {
                    "assetType": "flipbook",
                    "inputPath": str(sample_fb),
                    "assetName": "test_fb_dryrun",
                    "spdxLicense": "CC0-1.0",
                    "archetypes": ["Burst_Impact"],
                    "dryRun": True,
                })
                self.assertTrue(ing_ok["passed"])
                self.assertFalse(ing_ok["written"])
                self.assertIn("recommendedFlipbookOriginUvY", ing_ok["technicalReport"])

                ing_bad = call_tool("vfx_ingest_asset", {
                    "assetType": "flipbook",
                    "inputPath": str(sample_fb),
                    "assetName": "illegal_nc_asset",
                    "spdxLicense": "CC-BY-NC-4.0",
                    "archetypes": ["Burst_Impact"],
                    "dryRun": True,
                })
                self.assertFalse(ing_bad["passed"])
                self.assertEqual(ing_bad["ruleCode"], "INGEST_LICENSE_REJECTED")
        finally:
            if proc.stdin:
                proc.stdin.close()
            if proc.stdout:
                proc.stdout.close()
            if proc.stderr:
                proc.stderr.close()
            proc.wait(timeout=10)
            self.assertEqual(proc.returncode, 0)

    def test_mcp_server_content_length_framing(self) -> None:
        proc = subprocess.Popen(
            [sys.executable, "-m", "vfx_forge.mcp_server"],
            cwd=str(FORGE_ROOT),
            stdin=subprocess.PIPE,
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
        )
        try:
            self._send_content_length(proc, {
                "jsonrpc": "2.0",
                "id": 101,
                "method": "initialize",
                "params": {"protocolVersion": "2024-11-05"},
            })
            resp = self._recv_content_length(proc)
            self.assertEqual(resp["id"], 101)
            self.assertEqual(resp["result"]["protocolVersion"], "2024-11-05")

            self._send_content_length(proc, {"jsonrpc": "2.0", "id": 102, "method": "tools/list"})
            tresp = self._recv_content_length(proc)
            self.assertEqual(len(tresp["result"]["tools"]), 10)
        finally:
            if proc.stdin:
                proc.stdin.close()
            if proc.stdout:
                proc.stdout.close()
            if proc.stderr:
                proc.stderr.close()
            proc.wait(timeout=10)
            self.assertEqual(proc.returncode, 0)


class TestUnifiedCliSubprocesses(unittest.TestCase):
    def _run_cli(self, args: List[str], legacy_entry: bool = False) -> subprocess.CompletedProcess[str]:
        cmd = (
            [sys.executable, str(FORGE_ROOT / "Tools" / "vfx_forge_cli.py"), *args]
            if legacy_entry
            else [sys.executable, "-m", "vfx_forge.cli", *args]
        )
        return subprocess.run(cmd, cwd=str(FORGE_ROOT), capture_output=True, text=True, encoding="utf-8")

    def test_all_cli_subcommands_exit_codes(self) -> None:
        with tempfile.TemporaryDirectory() as td:
            td_path = Path(td)

            # health
            p = self._run_cli(["health", "--json"])
            self.assertEqual(p.returncode, 0, p.stderr)
            self.assertEqual(json.loads(p.stdout)["status"], "healthy")

            # config
            p = self._run_cli(["config", "--json"])
            self.assertEqual(p.returncode, 0, p.stderr)
            self.assertTrue(json.loads(p.stdout)["exists"])

            # catalog
            p = self._run_cli(["catalog", "--json"])
            self.assertEqual(p.returncode, 0, p.stderr)
            self.assertEqual(json.loads(p.stdout)["summary"]["parameterCount"], 64)

            # params
            p = self._run_cli(["params", "--category", "Gameplay", "--json"])
            self.assertEqual(p.returncode, 0, p.stderr)
            self.assertEqual(json.loads(p.stdout)["matchedCount"], 4)

            # search-assets
            p = self._run_cli(["search-assets", "--archetype", "Slash_Trail", "--commercial-only", "--json"])
            self.assertEqual(p.returncode, 0, p.stderr)
            self.assertGreater(json.loads(p.stdout)["matchedCount"], 0)

            # compose
            out_rec = td_path / "cli_composed.json"
            p = self._run_cli([
                "compose", "--recipe-id", "cli_holy_nova", "--archetype", "Burst_Impact",
                "--style", "DarkARPG_HolyGold", "--quality", "PC_Ultra",
                "--out", str(out_rec), "--json",
            ])
            self.assertEqual(p.returncode, 0, p.stderr)
            self.assertTrue(out_rec.exists())

            # validate (valid via legacy wrapper -> 0, invalid -> 1)
            p_ok = self._run_cli(["validate", "--recipe", str(out_rec), "--json"], legacy_entry=True)
            self.assertEqual(p_ok.returncode, 0, p_ok.stderr)
            p_bad = self._run_cli(
                ["validate", "--recipe", "Examples/Recipes/invalid_cross_family_reject.json", "--json"],
                legacy_entry=True,
            )
            self.assertEqual(p_bad.returncode, 1)

            # export
            p_exp = self._run_cli([
                "export", "--recipes", "burst_hellfire", "--format", "preset_matrix",
                "--out", str(td_path / "cli_matrix"), "--json",
            ])
            self.assertEqual(p_exp.returncode, 0, p_exp.stderr)
            self.assertEqual(json.loads(p_exp.stdout)["variantCount"], 15)

            # codegen
            p_cg = self._run_cli(["codegen", "--recipe", "slash_crimson_heavy", "--target", "godot_gdscript"])
            self.assertEqual(p_cg.returncode, 0, p_cg.stderr)
            self.assertIn("VfxForgeLoader", p_cg.stdout)

            # ingest (dry-run valid -> 0, non-commercial -> 1)
            sample_mesh = DEFAULT_ASSET_ROOT / "AssetPool" / "03_Meshes" / "vfx_mesh_shockwave_ring.obj"
            p_ing_ok = self._run_cli([
                "ingest", "--type", "mesh", "--input", str(sample_mesh),
                "--name", "ring_test", "--license", "CC0-1.0", "--archetypes", "Burst_Impact",
                "--dry-run", "--json",
            ])
            self.assertEqual(p_ing_ok.returncode, 0, p_ing_ok.stderr)
            self.assertGreater(json.loads(p_ing_ok.stdout)["technicalReport"]["triangleCount"], 0)

            p_ing_bad = self._run_cli([
                "ingest", "--type", "mesh", "--input", str(sample_mesh),
                "--name", "ring_gpl", "--license", "GPL-3.0", "--archetypes", "Burst_Impact",
                "--dry-run", "--json",
            ])
            self.assertEqual(p_ing_bad.returncode, 1)


class TestUpmClosureRoslynAndOceanSurvival(unittest.TestCase):
    """v2.0.1 Track 1B hard acceptance gates:
    1) Static zero-missing UPM closure check against every asset referenced by VfxRecipeJsonCompiler.cs
    2) Real Roslyn csc.dll compilation of generated Unity C# code linked against VFXForge.Core.dll (zero VFX Graph DLLs)
    3) OceanSurvival 4 style presets + 2 example recipes + 5-tier per-archetype particle & overdraw budgets + MCP E2E
    """

    UNITY_6000_DATA = Path(r"E:\workwork\steamgamework\unit\6000.3.24f1\Editor\Data")

    def _parse_compiler_referenced_pool_paths(self) -> List[str]:
        compiler_cs = (
            FORGE_ROOT
            / "Packages"
            / "com.vfxforge.core"
            / "Editor"
            / "Layer2_Authoring"
            / "VfxRecipeJsonCompiler.cs"
        )
        self.assertTrue(compiler_cs.exists(), f"Compiler source not found: {compiler_cs}")
        text = compiler_cs.read_text(encoding="utf-8")

        refs = set(re.findall(r'"((?:0[1-9]_[^"]+)\.(?:png|obj|fbx|tga))"', text))
        # Expand dynamic 6-Way prefix: "02_Flipbooks_6Way/embergen_ground_exp/embergen_ground_exp"
        dyn_prefixes = re.findall(r'string\s+p\s*=\s*"(02_Flipbooks_6Way/[^"]+)"\s*;', text)
        for prefix in dyn_prefixes:
            for suffix in ("_6way_rlt.png", "_6way_bbf.png", "_fire_alpha.png", "_temp.png", "_mv.png"):
                refs.add(f"{prefix}{suffix}")

        self.assertGreaterEqual(len(refs), 30, f"Expected >= 30 compiler asset refs, got {len(refs)}")
        return sorted(refs)

    def test_upm_export_compiler_closure_zero_missing_and_valid_metas(self) -> None:
        compiler_refs = self._parse_compiler_referenced_pool_paths()

        with tempfile.TemporaryDirectory() as td:
            out_dir = Path(td) / "u6_upm_ocean_closure"
            res = export_package(
                recipes="Examples/Recipes/ocean_sea_spray_impact.json",
                export_format="unity6_urp17_upm",
                quality_preset="Console_High",
                out_dir=out_dir,
            )
            self.assertTrue(res["passed"])
            self.assertEqual(res["auditReport"]["tierBLeakageCount"], 0)
            self.assertEqual(
                res["closureStats"]["missingAssets"],
                [],
                f"Expected zero missingAssets in UPM closure, got: {res['closureStats']['missingAssets']}",
            )

            # package.json version synced to 2.0.1 & no Samples~ hiding assets
            pkg = json.loads((out_dir / "package.json").read_text(encoding="utf-8"))
            self.assertEqual(pkg["version"], "2.0.1")
            self.assertFalse((out_dir / "Samples~").exists(), "Assets/Recipes must not be hidden inside Samples~/")
            self.assertTrue((out_dir / "PoolAssets").is_dir())
            self.assertTrue((out_dir / "PoolAssets.meta").is_file())
            self.assertTrue((out_dir / "Recipes").is_dir())
            self.assertTrue((out_dir / "Recipes.meta").is_file())
            self.assertTrue((out_dir / "Recipes" / "ocean_sea_spray_impact.json").is_file())
            self.assertTrue((out_dir / "Recipes" / "ocean_sea_spray_impact.json.meta").is_file())

            # Every single texture & mesh referenced by VfxRecipeJsonCompiler.cs MUST exist under PoolAssets/ + valid .meta
            required_explicit = [
                "01_RawCC0/kenney_particles/flare_01.png",
                "01_RawCC0/kenney_particles/spark_01.png",
                "01_RawCC0/kenney_particles/spark_05.png",
                "04_Textures/vfx_noise_domain_warp_1k.png",
                "04_Textures/vfx_noise_perlin_fbm_1k.png",
                "04_Textures/vfx_mask_soft_radial_glow_512.png",
                "04_Textures/vfx_mask_magic_ring_1k.png",
            ]
            all_expected = sorted(set(compiler_refs) | set(required_explicit))
            for rel in all_expected:
                asset_file = out_dir / "PoolAssets" / rel
                meta_file = Path(f"{asset_file}.meta")
                self.assertTrue(asset_file.is_file(), f"Missing compiler-referenced asset in UPM PoolAssets/: {rel}")
                self.assertGreater(asset_file.stat().st_size, 0, f"Empty exported asset: {rel}")
                self.assertTrue(meta_file.is_file(), f"Missing .meta for UPM PoolAssets asset: {rel}")
                meta_text = meta_file.read_text(encoding="utf-8")
                self.assertRegex(meta_text, r"guid:\s+[0-9a-f]{32}")
                if rel.endswith(".obj"):
                    self.assertIn("ModelImporter:", meta_text)
                elif rel.endswith(".png"):
                    self.assertIn("TextureImporter:", meta_text)
                    if any(tok in rel for tok in ("vfx_noise_", "_6way_rlt", "_6way_bbf", "_mv.png", "_temp.png", "_normal")):
                        self.assertIn("sRGBTexture: 0", meta_text, f"Expected Linear sRGBTexture: 0 for {rel}")
                    elif rel.endswith(("flare_01.png", "spark_01.png", "spark_05.png")):
                        self.assertIn("sRGBTexture: 1", meta_text, f"Expected sRGB sRGBTexture: 1 for {rel}")

            # Every folder under PoolAssets/ and Recipes/ must have a valid folderAsset .meta
            for base_name in ("PoolAssets", "Recipes"):
                base_dir = out_dir / base_name
                for sub_dir in [base_dir, *[p for p in base_dir.rglob("*") if p.is_dir()]]:
                    fmeta = Path(f"{sub_dir}.meta")
                    self.assertTrue(fmeta.is_file(), f"Missing folder .meta for {sub_dir}")
                    ftext = fmeta.read_text(encoding="utf-8")
                    self.assertIn("folderAsset: yes", ftext)
                    self.assertRegex(ftext, r"guid:\s+[0-9a-f]{32}")

            # Verify SHARED_COMPILER_ASSETS also guarantees zero missing in unitypackage format
            upkg_res = export_package(
                recipes="Examples/Recipes/ocean_loot_pickup_glint.json",
                export_format="unitypackage",
                unity_target="unity6_urp17",
                quality_preset="Mobile_Mid",
                out_dir=Path(td) / "upkg_ocean",
            )
            self.assertTrue(upkg_res["passed"])
            self.assertEqual(upkg_res["closureStats"]["missingAssets"], [])
            self.assertGreaterEqual(len(SHARED_COMPILER_ASSETS["textures"]), 20)
            self.assertGreaterEqual(len(SHARED_COMPILER_ASSETS["meshes"]), 10)

    def test_codegen_unity_csharp_roslyn_compile_zero_errors_zero_warnings(self) -> None:
        dotnet = self.UNITY_6000_DATA / "NetCoreRuntime" / "dotnet.exe"
        csc = self.UNITY_6000_DATA / "DotNetSdkRoslyn" / "csc.dll"
        managed_ue = self.UNITY_6000_DATA / "Managed" / "UnityEngine"
        netstandard_ref = self.UNITY_6000_DATA / "NetStandard" / "ref" / "2.1.0" / "netstandard.dll"
        urp_candidates = sorted(
            (self.UNITY_6000_DATA / "Resources" / "PackageManager" / "ProjectTemplates" / "libcache").glob(
                "com.unity.template.3d-cross-platform-*/ScriptAssemblies"
            )
        )
        self.assertTrue(dotnet.is_file(), f"Unity NetCoreRuntime dotnet.exe not found: {dotnet}")
        self.assertTrue(csc.is_file(), f"Unity Roslyn csc.dll not found: {csc}")
        self.assertTrue(netstandard_ref.is_file(), f"netstandard.dll not found: {netstandard_ref}")
        self.assertTrue(urp_candidates, "URP ScriptAssemblies not found under Unity 6000.3.24f1 libcache")
        urp_dir = urp_candidates[0]

        base_refs = [
            netstandard_ref,
            managed_ue / "UnityEngine.CoreModule.dll",
            managed_ue / "UnityEngine.PhysicsModule.dll",
            managed_ue / "UnityEngine.ParticleSystemModule.dll",
            managed_ue / "UnityEngine.JSONSerializeModule.dll",
            managed_ue / "UnityEngine.AnimationModule.dll",
            managed_ue / "UnityEngine.AudioModule.dll",
            urp_dir / "Unity.RenderPipelines.Core.Runtime.dll",
            urp_dir / "Unity.RenderPipelines.Universal.Runtime.dll",
        ]
        # Hard guard: NEVER pass any VFX Graph / VFXModule DLL!
        for ref_dll in base_refs:
            self.assertTrue(ref_dll.is_file(), f"Required Unity reference DLL missing: {ref_dll}")
            self.assertNotIn("visualeffect", ref_dll.name.lower())
            self.assertNotIn("vfxmodule", ref_dll.name.lower())

        runtime_cs = sorted(str(p) for p in (FORGE_ROOT / "Packages" / "com.vfxforge.core" / "Runtime").rglob("*.cs"))
        self.assertGreaterEqual(len(runtime_cs), 15)

        # Generate C# code covering ALL major runtime modes + Float/Int/Bool/Color/ColorHdr/Enum overrides
        sample_overrides = {
            "uniformScale": 1.25,
            "deterministicSeed": 4242,
            "enableDynamicLight": True,
            "primaryColorHdr": [0.42, 0.92, 1.08, 1.0],
            "smokeAlbedoTint": [0.84, 0.91, 0.94, 1.0],
            "qualityPreset": "Console_High",
            "surfaceKind": "Water",
            "emissionGain": 1.15,
            "hitStopMs": 35.0,
        }
        codegen_cases = [
            ("burst_hellfire", "raycast"),
            ("ocean_sea_spray_impact", "play"),
            ("projectile_storm_bolt", "projectile"),
            ("ocean_loot_pickup_glint", "attached"),
            ("slash_crimson_heavy", "all"),
        ]

        generated_sources: Dict[str, str] = {}
        for rid, mode in codegen_cases:
            res = generate_integration_code(
                recipe_or_id=rid,
                target="unity_csharp",
                parameter_overrides=sample_overrides,
                surface_mode=mode,
            )
            code = res["code"]
            # Hard regression assertions against previously broken signatures
            self.assertNotIn("VfxForge.Prewarm(vfxPrefab", code)
            self.assertNotIn("VfxForge.PlayAtSurface(vfxPrefab", code)
            self.assertNotIn("p.SetFloat(", code)
            self.assertNotIn("p.SetInt(", code)
            self.assertNotIn("p.SetBool(", code)
            self.assertNotIn("p.SetColor(", code)
            self.assertIn("VfxForge.RegisterRecipe(RecipeId, vfxPrefab", code)
            self.assertIn("VfxForge.Prewarm(RecipeId,", code)
            self.assertIn("p.TrySetFloat(", code)
            self.assertIn("p.TrySetInt(", code)
            self.assertIn("p.TrySetBool(", code)
            self.assertIn("p.TrySetColor(", code)
            if mode in ("raycast", "all"):
                self.assertIn("VfxForge.PlayAtSurface(RecipeId, hit,", code)
            if mode in ("play", "all"):
                self.assertIn("VfxForge.Play(RecipeId, in spawn, in p)", code)
            if mode in ("projectile", "all"):
                self.assertIn("VfxForge.PlayProjectile(RecipeId,", code)
                self.assertIn("handle.OnImpactTriggered(", code)
            if mode in ("attached", "all"):
                self.assertIn("VfxForge.PlayAttached(RecipeId,", code)
                self.assertIn(".StopLoop()", code)
            generated_sources[f"{rid}_{mode}.cs"] = code

        with tempfile.TemporaryDirectory() as td:
            td_path = Path(td)
            core_dll = td_path / "VFXForge.Core.dll"

            # Step 1: Compile Packages/com.vfxforge.core/Runtime/**/*.cs -> VFXForge.Core.dll (ZERO VFX Graph DLL!)
            cmd_core = [
                str(dotnet), str(csc),
                "-nologo",
                "-target:library",
                "-langversion:9.0",
                "-nostdlib+",
                *[f"-r:{r}" for r in base_refs],
                f"-out:{core_dll}",
                *runtime_cs,
            ]
            p_core = subprocess.run(cmd_core, capture_output=True, text=True, encoding="utf-8", errors="replace")
            self.assertEqual(
                p_core.returncode,
                0,
                f"Failed to compile VFXForge.Core.dll without VFX Graph DLL:\nSTDOUT:\n{p_core.stdout}\nSTDERR:\n{p_core.stderr}",
            )
            self.assertTrue(core_dll.is_file())

            # Step 2: Compile ALL generated C# files linked against VFXForge.Core.dll with -warnaserror+ (0 errors, 0 warnings)
            gen_cs_paths: List[str] = []
            for fname, src in generated_sources.items():
                fp = td_path / fname
                fp.write_text(src, encoding="utf-8")
                gen_cs_paths.append(str(fp))

            gen_dll = td_path / "VFXForge.GeneratedCodegenCheck.dll"
            cmd_gen = [
                str(dotnet), str(csc),
                "-nologo",
                "-target:library",
                "-langversion:9.0",
                "-nostdlib+",
                "-warnaserror+",
                *[f"-r:{r}" for r in base_refs],
                f"-r:{core_dll}",
                f"-out:{gen_dll}",
                *gen_cs_paths,
            ]
            p_gen = subprocess.run(cmd_gen, capture_output=True, text=True, encoding="utf-8", errors="replace")
            self.assertEqual(
                p_gen.returncode,
                0,
                f"Roslyn compilation of codegen C# failed (expected 0 errors, 0 warnings):\nSTDOUT:\n{p_gen.stdout}\nSTDERR:\n{p_gen.stderr}",
            )
            self.assertEqual(p_gen.stdout.strip(), "", f"Unexpected compiler warnings/diagnostics:\n{p_gen.stdout}")
            self.assertTrue(gen_dll.is_file())

    def test_ocean_survival_presets_recipes_archetype_budgets_and_mcp(self) -> None:
        # 1. Style family & 4 OceanSurvival presets
        self.assertIn("OceanSurvival", STYLE_FAMILIES)
        ocean_styles = [
            "OceanSurvival_SeaSprayFoam",
            "OceanSurvival_WoodDebrisImpact",
            "OceanSurvival_StoneChipImpact",
            "OceanSurvival_LootPickupGlint",
        ]
        for sk in ocean_styles:
            self.assertIn(sk, STYLE_PRESETS)
            sp = STYLE_PRESETS[sk]
            self.assertEqual(sp["styleFamily"], "OceanSurvival")
            # Natural sunlit ocean palette (no garish >2.0 neon/hellfire HDR primaries)
            self.assertLessEqual(max(sp["primaryColorHdr"][:3]), 2.0)

        # Compose & validate all 4 OceanSurvival presets across archetypes
        for idx, (sk, arch) in enumerate([
            ("OceanSurvival_SeaSprayFoam", "Burst_Impact"),
            ("OceanSurvival_WoodDebrisImpact", "Burst_Impact"),
            ("OceanSurvival_StoneChipImpact", "Burst_Impact"),
            ("OceanSurvival_LootPickupGlint", "Status_Interaction"),
        ]):
            comp = compose_recipe(
                recipe_id=f"ocean_test_{idx}",
                archetype=arch,
                style_preset=sk,
                quality_preset="Console_High",
            )
            self.assertTrue(comp["passed"], f"Compose failed for {sk}: {comp}")
            self.assertEqual(comp["recipe"]["styleFamily"], "OceanSurvival")

        # Compatible alias Stylized_Ocean must pass, while cross-family OceanSurvival vs DarkARPG_Realistic must REJECT
        comp_ok = compose_recipe("ocean_alias_test", archetype="Burst_Impact", style_preset="OceanSurvival_SeaSprayFoam")
        alias_rec = comp_ok["recipe"]
        alias_rec["styleFamily"] = "Stylized_Ocean"
        self.assertTrue(validate_recipe_dict(alias_rec)["passed"])

        bad_mix = comp_ok["recipe"]
        bad_mix["styleFamily"] = "OceanSurvival"
        bad_mix["styleProfile"]["styleFamily"] = "DarkARPG_Realistic"
        bad_val = validate_recipe_dict(bad_mix)
        self.assertFalse(bad_val["passed"])
        self.assertIn("L4_STYLE_FAMILY_MISMATCH", {e["ruleCode"] for e in bad_val["errors"]})

        # 2. Both new OceanSurvival example recipes must PASS validate & UPM export
        ocean_example_paths = [
            FORGE_ROOT / "Examples" / "Recipes" / "ocean_sea_spray_impact.json",
            FORGE_ROOT / "Examples" / "Recipes" / "ocean_loot_pickup_glint.json",
        ]
        for ep in ocean_example_paths:
            self.assertTrue(ep.is_file(), f"Missing OceanSurvival example recipe: {ep}")
            vr = validate_recipe_file(ep)
            self.assertTrue(vr["passed"], f"Ocean example recipe '{ep.name}' failed validation: {vr['errors']}")

        # 3. All 5 quality presets must include complete 6-archetype archetypeBudgets with overdraw limits
        required_budget_keys = {
            "maxParticles",
            "maxTris",
            "maxBatches",
            "maxOverdrawLayers",
            "maxVramMB",
            "recommendedTextureSize",
        }
        tier_order = ["PC_Ultra", "Console_High", "Mobile_Mid", "Mobile_Low", "WebGL_Lite"]
        for qname in tier_order:
            qspec = QUALITY_PRESETS[qname]
            self.assertIn("archetypeBudgets", qspec)
            ab = qspec["archetypeBudgets"]
            self.assertEqual(set(ab.keys()), set(ARCHETYPES))
            for arch in ARCHETYPES:
                entry = ab[arch]
                self.assertTrue(required_budget_keys.issubset(entry.keys()), f"Missing budget keys in {qname}.{arch}")
                tri_redline = (
                    LAYER7_GLOBAL_REDLINES["maxTrianglesBurst"]
                    if arch in ("Burst_Impact", "Continuous_Fluid_Env")
                    else LAYER7_GLOBAL_REDLINES["maxTrianglesCompact"]
                )
                self.assertLessEqual(entry["maxTris"], tri_redline)
                self.assertLessEqual(entry["maxParticles"], LAYER7_GLOBAL_REDLINES["maxActiveParticles"])
                self.assertLessEqual(entry["maxBatches"], LAYER7_GLOBAL_REDLINES["maxBatches"])
                self.assertLessEqual(entry["maxVramMB"], LAYER7_GLOBAL_REDLINES["maxTextureVramMB"])
                self.assertGreaterEqual(entry["maxOverdrawLayers"], 1.0)
                self.assertLessEqual(entry["maxOverdrawLayers"], 4.5)

        # Monotonic budget ordering PC_Ultra >= Console_High >= Mobile_Mid >= Mobile_Low >= WebGL_Lite
        for arch in ARCHETYPES:
            for idx in range(len(tier_order) - 1):
                hi = QUALITY_PRESETS[tier_order[idx]]["archetypeBudgets"][arch]
                lo = QUALITY_PRESETS[tier_order[idx + 1]]["archetypeBudgets"][arch]
                self.assertGreaterEqual(hi["maxParticles"], lo["maxParticles"])
                self.assertGreaterEqual(hi["maxOverdrawLayers"], lo["maxOverdrawLayers"])
                self.assertGreaterEqual(hi["maxTris"], lo["maxTris"])

        # Verify persisted Schemas/vfx_catalog_index.json reflects OceanSurvival + archetypeBudgets
        cat_disk = json.loads((FORGE_ROOT / "Schemas" / "vfx_catalog_index.json").read_text(encoding="utf-8"))
        self.assertIn("OceanSurvival", cat_disk["styleFamilies"])
        self.assertEqual(cat_disk["summary"]["styleProfileCount"], 14)
        self.assertGreaterEqual(cat_disk["summary"]["recipeCount"], 10)
        for qp in cat_disk["qualityPresets"]:
            self.assertIn("archetypeBudgets", qp)
            self.assertEqual(set(qp["archetypeBudgets"].keys()), set(ARCHETYPES))

        # 4. End-to-end MCP stdio verification for OceanSurvival + UPM export + codegen
        proc = subprocess.Popen(
            [sys.executable, "-m", "vfx_forge.mcp_server"],
            cwd=str(FORGE_ROOT),
            stdin=subprocess.PIPE,
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
        )
        try:
            assert proc.stdin is not None and proc.stdout is not None

            def rpc(req_id: int, method: str, params: Dict[str, Any]) -> Dict[str, Any]:
                proc.stdin.write((json.dumps({"jsonrpc": "2.0", "id": req_id, "method": method, "params": params}) + "\n").encode("utf-8"))
                proc.stdin.flush()
                line = proc.stdout.readline()
                self.assertTrue(line)
                resp = json.loads(line.decode("utf-8"))
                self.assertNotIn("error", resp, f"MCP error on {method}: {resp}")
                return resp["result"]

            rpc(1, "initialize", {"protocolVersion": "2024-11-05"})
            cat_ocean = rpc(2, "tools/call", {"name": "vfx_list_catalog", "arguments": {"styleFamily": "OceanSurvival"}})["structuredContent"]
            self.assertEqual(len(cat_ocean["styleProfiles"]), 4)
            self.assertGreaterEqual(len(cat_ocean["recipes"]), 2)

            with tempfile.TemporaryDirectory() as td:
                save_p = Path(td) / "mcp_wood_hit.json"
                comp_m = rpc(3, "tools/call", {
                    "name": "vfx_compose_recipe",
                    "arguments": {
                        "recipeId": "mcp_ocean_wood_hit",
                        "archetype": "Burst_Impact",
                        "stylePreset": "OceanSurvival_WoodDebrisImpact",
                        "qualityPreset": "Mobile_Mid",
                        "savePath": str(save_p),
                    },
                })["structuredContent"]
                self.assertTrue(comp_m["passed"])

                exp_m = rpc(4, "tools/call", {
                    "name": "vfx_export_package",
                    "arguments": {
                        "recipes": [str(save_p), str(ocean_example_paths[0]), str(ocean_example_paths[1])],
                        "exportFormat": "unity6_urp17_upm",
                        "qualityPreset": "Console_High",
                        "outDir": str(Path(td) / "mcp_ocean_upm"),
                    },
                })["structuredContent"]
                self.assertTrue(exp_m["passed"])
                self.assertEqual(exp_m["closureStats"]["missingAssets"], [])

                cg_m = rpc(5, "tools/call", {
                    "name": "vfx_generate_integration_code",
                    "arguments": {
                        "recipeId": "ocean_sea_spray_impact",
                        "target": "unity_csharp",
                        "surfaceMode": "projectile",
                    },
                })["structuredContent"]
                self.assertIn("VfxForge.PlayProjectile(RecipeId,", cg_m["code"])
                self.assertIn("VfxForge.RegisterRecipe(RecipeId, vfxPrefab", cg_m["code"])
        finally:
            if proc.stdin:
                proc.stdin.close()
            if proc.stdout:
                proc.stdout.close()
            if proc.stderr:
                proc.stderr.close()
            proc.wait(timeout=10)
            self.assertEqual(proc.returncode, 0)


if __name__ == "__main__":
    unittest.main(verbosity=2)
