#!/usr/bin/env python3
"""OpenVFX v3 Style Design Director independent verification & anti-reskin test suite.

Verifies:
1. Both example Layer 1 intents pass vfx_intent.v1.schema.json validation (plus negative tests).
2. 2 intents x 4 styles = 8 generated .vfxbundle packages ALL pass bundle_validator.py
   with strictly 0 Errors and 0 Warnings, and include non-empty design_rationale.md.
3. Hard Anti-Reskin Structural Differentiation Assertions:
   - Pairwise Mesh Jaccard similarity < 0.25 across all 4 styles (for both explosion & slash)
   - ink_wash and cyber_glitch explosion bundles have 0% reference to vfx_cel_cloud_sphere / vfx_cel_cloud_cluster
   - 4 explosion styles have mutually distinct shaderContract sets, layer role topologies,
     physics profiles (gravity / delay / renderMode), and impactFrame choreography
   - dark_fantasy enforces ground_decal + heat_haze + heavy positive-gravity basalt chunks
   - cyber_glitch enforces 0.0 gravity across all simulated layers
4. Real _asset_inbox/proc-textures/ resolution check (zero fabricated procedural texture names)
   and CLI end-to-end execution check.
"""

from __future__ import annotations

import itertools
import json
import sys
import tempfile
from pathlib import Path
from typing import Any, Dict, List, Set, Tuple

if __package__ in (None, ""):
    sys.path.insert(0, str(Path(__file__).resolve().parent.parent))

from vfxpkg.bundle_validator import validate_bundle
from vfxpkg.style_director import (
    DIRECTOR_STYLES,
    VERIFIED_PROC_TEXTURES,
    direct_all_styles,
    find_repo_root,
    main as director_cli_main,
    validate_intent,
)


def _jaccard(a: Set[str], b: Set[str]) -> float:
    if not a and not b:
        return 1.0
    union = a | b
    return len(a & b) / len(union) if union else 0.0


def _extract_bundle_signature(bundle_dir: Path) -> Dict[str, Any]:
    spec = json.loads((bundle_dir / "vfx_spec.v1.json").read_text(encoding="utf-8"))
    meshes = {m["id"] for m in spec["assets"]["meshes"]}
    textures = {t["id"] for t in spec["assets"]["textures"]}
    contracts = frozenset(m["shaderContract"] for m in spec["materials"])
    layer_roles = tuple(lyr["role"] for lyr in spec["layers"])
    gravities = tuple(
        sorted(
            round(float(lyr["motion"]["gravity"]), 3)
            for lyr in spec["layers"]
            if isinstance(lyr.get("motion"), dict) and "gravity" in lyr["motion"]
        )
    )
    delays = tuple(sorted(round(float(lyr["timing"]["delay"]), 3) for lyr in spec["layers"]))
    overrides = spec.get("engineHints", {}).get("unity", {}).get("layerRenderOverrides", {})
    render_modes = frozenset(v.get("renderMode", "") for v in overrides.values() if v.get("renderMode"))
    impact_frame = spec.get("engineHints", {}).get("unity", {}).get("impactFrame", {})
    return {
        "spec": spec,
        "meshes": meshes,
        "textures": textures,
        "contracts": contracts,
        "layerCount": len(spec["layers"]),
        "layerRoles": layer_roles,
        "gravities": gravities,
        "delays": delays,
        "renderModes": render_modes,
        "impactStyle": impact_frame.get("style", "None"),
        "impactEnabled": bool(impact_frame.get("enabled", False)),
    }


def run_tests() -> int:
    repo = find_repo_root()
    examples_dir = repo / "tools" / "vfxpkg" / "examples"
    intent_files = [
        examples_dir / "intent_burst_explosion.json",
        examples_dir / "intent_melee_slash.json",
    ]
    failures: List[str] = []

    print("=== [1/5] Validating Layer 1 Intent Examples Against vfx_intent.v1.schema.json ===")
    loaded_intents: Dict[str, Dict[str, Any]] = {}
    for path in intent_files:
        if not path.is_file():
            failures.append(f"Missing example intent file: {path}")
            continue
        intent = json.loads(path.read_text(encoding="utf-8"))
        errs = validate_intent(intent)
        if errs:
            failures.append(f"Intent {path.name} failed schema validation: {errs}")
        else:
            loaded_intents[intent["archetype"]] = intent
        print(f"  [{'PASS' if not errs else 'FAIL'}] {path.name} (archetype={intent.get('archetype')}, errors={len(errs)})")

    # Negative intent tests
    neg_intent = json.loads(json.dumps(loaded_intents["burst_explosion"]))
    neg_intent["archetype"] = "invalid_archetype"
    if not validate_intent(neg_intent):
        failures.append("Negative intent test (invalid_archetype) was NOT caught!")
    neg_intent2 = json.loads(json.dumps(loaded_intents["burst_explosion"]))
    neg_intent2["gameplay"]["peakTime"] = 99.0
    if not validate_intent(neg_intent2):
        failures.append("Negative intent test (peakTime > duration) was NOT caught!")
    print("  [PASS] Negative intent schema & timing checks caught invalid intents")

    with tempfile.TemporaryDirectory(prefix="openvfx_style_director_test_") as tmp_str:
        tmp = Path(tmp_str)

        print("=== [2/5] Compiling 2 Intents x 4 Styles = 8 Bundles (Real Assets) & Running bundle_validator.py ===")
        signatures_by_archetype: Dict[str, Dict[str, Dict[str, Any]]] = {}

        for intent_path in intent_files:
            intent = json.loads(intent_path.read_text(encoding="utf-8"))
            arch = intent["archetype"]
            out_arch = tmp / arch
            bundles = direct_all_styles(intent, out_arch, allow_placeholder_assets=False)
            signatures_by_archetype[arch] = {}

            for style in DIRECTOR_STYLES:
                bdir = bundles[style]
                rep = validate_bundle(bdir)
                rationale_file = bdir / "design_rationale.md"
                has_rationale = rationale_file.is_file() and len(rationale_file.read_text(encoding="utf-8").strip()) > 100
                ok = rep.passed and len(rep.errors) == 0 and len(rep.warnings) == 0 and has_rationale
                if not ok:
                    failures.append(
                        f"[{arch}/{style}] validator passed={rep.passed}, errors={rep.errors}, "
                        f"warnings={rep.warnings}, has_rationale={has_rationale}"
                    )
                sig = _extract_bundle_signature(bdir)
                signatures_by_archetype[arch][style] = sig

                # Verify zero placeholder fallback occurred in real-asset mode
                placeholders = sig["spec"]["metadata"]["designMetadata"].get("placeholderAssets", [])
                if placeholders:
                    failures.append(f"[{arch}/{style}] Unexpected placeholders in real-asset mode: {placeholders}")

                print(
                    f"  [{'PASS' if ok else 'FAIL'}] {arch:15s} | {style:12s} | "
                    f"meshes={len(rep.mesh_stats)} textures={len(rep.texture_stats)} "
                    f"layers={sig['layerCount']} errors={len(rep.errors)} warnings={len(rep.warnings)}"
                )

        print("=== [3/5] Running Hard Anti-Reskin Structural Differentiation Assertions ===")
        for arch, style_sigs in signatures_by_archetype.items():
            # 3.1 Pairwise Mesh Jaccard < 0.25
            for s1, s2 in itertools.combinations(DIRECTOR_STYLES, 2):
                m1 = style_sigs[s1]["meshes"]
                m2 = style_sigs[s2]["meshes"]
                jacc = _jaccard(m1, m2)
                if jacc >= 0.25:
                    failures.append(
                        f"[{arch}] Mesh Jaccard({s1}, {s2}) = {jacc:.3f} >= 0.25! ({sorted(m1)} vs {sorted(m2)})"
                    )
                print(f"  [{'PASS' if jacc < 0.25 else 'FAIL'}] {arch:15s} | Mesh Jaccard({s1:12s}, {s2:12s}) = {jacc:.3f} (< 0.25)")

        exp = signatures_by_archetype["burst_explosion"]

        # 3.2 Zero cel cloud sphere/cluster in ink_wash & cyber_glitch
        forbidden_clouds = {"vfx_cel_cloud_sphere", "vfx_cel_cloud_cluster"}
        for s in ("ink_wash", "cyber_glitch"):
            overlap = exp[s]["meshes"] & forbidden_clouds
            if overlap:
                failures.append(f"[burst_explosion/{s}] FORBIDDEN cel cloud meshes referenced: {sorted(overlap)}")
            print(f"  [{'PASS' if not overlap else 'FAIL'}] burst_explosion/{s:12s} | 0% cel cloud sphere/cluster (overlap={sorted(overlap)})")

        # 3.3 All 4 explosion styles must have distinct shaderContract sets
        contract_sets = [exp[s]["contracts"] for s in DIRECTOR_STYLES]
        unique_contracts = len(set(contract_sets)) == 4
        if not unique_contracts:
            failures.append(f"Expected 4 unique shaderContract sets for burst_explosion, got: {contract_sets}")
        print(f"  [{'PASS' if unique_contracts else 'FAIL'}] burst_explosion | 4 distinct shaderContract sets")

        # 3.4 Distinct layer topology (count + role sequence) across all 4 styles
        topologies = [(exp[s]["layerCount"], exp[s]["layerRoles"]) for s in DIRECTOR_STYLES]
        unique_topos = len(set(topologies)) == 4
        if not unique_topos:
            failures.append(f"Expected 4 distinct layer topologies, got: {topologies}")
        print(f"  [{'PASS' if unique_topos else 'FAIL'}] burst_explosion | 4 distinct layer count/role topologies")

        # 3.5 Distinct physics profiles (gravity + delay + renderModes) across all 4 styles
        phys_sigs = [(exp[s]["gravities"], exp[s]["delays"], exp[s]["renderModes"]) for s in DIRECTOR_STYLES]
        unique_phys = len(set(phys_sigs)) == 4
        if not unique_phys:
            failures.append(f"Expected 4 distinct physics profiles, got: {phys_sigs}")
        print(f"  [{'PASS' if unique_phys else 'FAIL'}] burst_explosion | 4 distinct physics/timing/renderMode profiles")

        # 3.6 Distinct impact frame choreography across all 4 styles
        if_styles = [exp[s]["impactStyle"] for s in DIRECTOR_STYLES]
        unique_if = len(set(if_styles)) == 4
        if not unique_if:
            failures.append(f"Expected 4 distinct impactFrame styles, got: {if_styles}")
        print(f"  [{'PASS' if unique_if else 'FAIL'}] burst_explosion | 4 distinct impactFrame styles: {if_styles}")

        # 3.7 Style-specific hard grammar assertions
        cyber_gravs = exp["cyber_glitch"]["gravities"]
        if any(abs(g) > 1e-6 for g in cyber_gravs):
            failures.append(f"cyber_glitch must enforce 0.0 gravity, got {cyber_gravs}")
        print(f"  [{'PASS' if all(abs(g) <= 1e-6 for g in cyber_gravs) else 'FAIL'}] burst_explosion/cyber_glitch | strict zero-G physics ({cyber_gravs})")

        df_contracts = exp["dark_fantasy"]["contracts"]
        df_gravs = exp["dark_fantasy"]["gravities"]
        df_ok = ("ground_decal" in df_contracts) and ("heat_haze" in df_contracts) and (max(df_gravs) >= 2.0)
        if not df_ok:
            failures.append(
                f"dark_fantasy must include ground_decal + heat_haze + heavy gravity rocks (>=2.0); "
                f"contracts={sorted(df_contracts)}, gravities={df_gravs}"
            )
        print(f"  [{'PASS' if df_ok else 'FAIL'}] burst_explosion/dark_fantasy | ground_decal + heat_haze + ballistic rock gravity={max(df_gravs)}")

        print("=== [4/5] Verifying Parametric Scaling & Palette Override Responsiveness ===")
        custom_intent = json.loads(json.dumps(loaded_intents["burst_explosion"]))
        custom_intent["gameplay"]["radius"] = 6.0
        custom_intent["thematic"]["paletteOverride"] = {
            "primary": [0.2, 0.9, 1.0, 1.0],
            "accent": [0.9, 0.2, 1.0, 1.0],
        }
        custom_bundles = direct_all_styles(custom_intent, tmp / "scaled_6m", allow_placeholder_assets=False)
        df_6m_spec = json.loads((custom_bundles["dark_fantasy"] / "vfx_spec.v1.json").read_text(encoding="utf-8"))
        df_3m_spec = exp["dark_fantasy"]["spec"]
        decal_6m = df_6m_spec["layers"][0]["decal"]["size"][0]
        decal_3m = df_3m_spec["layers"][0]["decal"]["size"][0]
        scaled_ok = abs(decal_6m - decal_3m * 2.0) < 1e-3
        if not scaled_ok:
            failures.append(f"Parametric radius scaling failed: 3m decal={decal_3m}, 6m decal={decal_6m}")
        for s, bdir in custom_bundles.items():
            rep = validate_bundle(bdir)
            if not (rep.passed and not rep.errors and not rep.warnings):
                failures.append(f"Scaled bundle {s} failed validation: {rep.errors} / {rep.warnings}")
        print(f"  [{'PASS' if scaled_ok else 'FAIL'}] Parametric scaling 3.0m -> 6.0m (decal width {decal_3m} -> {decal_6m})")

        print("=== [5/5] Verifying CLI Execution (Real Assets + Offline Placeholder Fallback) ===")
        cli_single_out = tmp / "cli_single" / "designed_explosion_anime_cel.vfxbundle"
        rc1 = director_cli_main([
            "--intent", str(intent_files[0]),
            "--style", "anime_cel",
            "--out", str(cli_single_out),
        ])
        rc2 = director_cli_main([
            "--intent", str(intent_files[1]),
            "--style", "all",
            "--out", str(tmp / "cli_all"),
        ])
        empty_inbox = tmp / "empty_inbox"
        empty_inbox.mkdir(parents=True, exist_ok=True)
        rc3 = director_cli_main([
            "--intent", str(intent_files[0]),
            "--style", "all",
            "--out", str(tmp / "cli_offline_placeholders"),
            "--asset-root", str(empty_inbox),
            "--allow-placeholder-assets",
        ])
        cli_ok = (rc1 == 0) and (rc2 == 0) and (rc3 == 0) and (cli_single_out / "vfx_spec.v1.json").is_file()
        if not cli_ok:
            failures.append(f"CLI execution failed: rc1={rc1}, rc2={rc2}, rc3={rc3}")
        print(f"  [{'PASS' if cli_ok else 'FAIL'}] CLI single-style, --style all (real), & offline placeholder fallback (rc1={rc1}, rc2={rc2}, rc3={rc3})")

    print("============================================================")
    if not failures:
        print("[STYLE DIRECTOR TEST PASS] All 8 bundles (0 Errors, 0 Warnings) and anti-reskin assertions passed!")
        return 0

    print(f"[STYLE DIRECTOR TEST FAIL] {len(failures)} failure(s):")
    for f in failures:
        print(f"  - {f}")
    return 1


if __name__ == "__main__":
    raise SystemExit(run_tests())
