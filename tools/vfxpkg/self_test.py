#!/usr/bin/env python3
"""OpenVFX v1.0 end-to-end self-test suite.

Tests:
1. Generates all registered stylized 3D VFX meshes (.obj + .glb) via mesh_sculptor.py
2. Deep-validates every .obj and glTF 2.0 .glb (header, JSON/BIN chunks, zero NaN,
   unit normals, valid triangle indices, non-degenerate faces, outward/upward orientation)
3. Runs bundle_validator.py on:
   - Full 3D cel explosion .vfxbundle (referencing both .obj and .glb + real PNGs)
   - Forward-reserved 2D sprite .vfxbundle (dimension == '2D' with canvas2d)
   - Negative test cases (bad shaderContract, bad styleProfile, missing asset, bad curve)
4. Writes verification_summary.json alongside generated meshes (when --write-summary is enabled)
"""

from __future__ import annotations

import argparse
import json
import shutil
import struct
import sys
import tempfile
import zlib
from pathlib import Path
from typing import Dict, List, Optional

import numpy as np

if __package__ in (None, ""):
    sys.path.insert(0, str(Path(__file__).resolve().parent.parent))

from vfxpkg.bundle_validator import (
    validate_bundle,
    validate_glb_file,
    validate_obj_file,
    validate_png_file,
)
from vfxpkg.mesh_sculptor import MESH_BUILDERS, generate_all_meshes


def _write_minimal_png(path: Path, width: int, height: int, rgba: tuple[int, int, int, int]) -> None:
    """Create a valid RGBA PNG using only Python stdlib (struct + zlib)."""
    path.parent.mkdir(parents=True, exist_ok=True)
    row = bytes([0]) + bytes(rgba) * width
    raw = row * height

    def png_chunk(ctype: bytes, data: bytes) -> bytes:
        crc = zlib.crc32(ctype + data) & 0xFFFFFFFF
        return struct.pack(">I", len(data)) + ctype + data + struct.pack(">I", crc)

    ihdr = struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0)
    idat = zlib.compress(raw, level=6)
    blob = (
        b"\x89PNG\r\n\x1a\n"
        + png_chunk(b"IHDR", ihdr)
        + png_chunk(b"IDAT", idat)
        + png_chunk(b"IEND", b"")
    )
    path.write_bytes(blob)


def _check_mesh_geometry_orientation(mesh_name: str) -> List[str]:
    """Verify outward/upward normal alignment and absence of NaN or fully degenerate triangles."""
    errs: List[str] = []
    mesh = MESH_BUILDERS[mesh_name]()
    pos = mesh.positions.astype(np.float64)
    nrm = mesh.normals.astype(np.float64)
    idx = mesh.indices

    v0 = pos[idx[:, 0]]
    v1 = pos[idx[:, 1]]
    v2 = pos[idx[:, 2]]
    areas = 0.5 * np.linalg.norm(np.cross(v1 - v0, v2 - v0), axis=1)
    degen_count = int(np.sum(areas < 1e-10))
    if degen_count > 0:
        errs.append(f"{mesh_name}: found {degen_count} degenerate near-zero-area triangles")

    if mesh_name in ("vfx_cel_cloud_sphere", "vfx_shattered_rock_chunk"):
        centroid = pos.mean(axis=0)
        dots = np.sum((pos - centroid) * nrm, axis=1)
        outward_ratio = float(np.mean(dots > 0.0))
        if outward_ratio < 0.90:
            errs.append(f"{mesh_name}: outward normal ratio too low ({outward_ratio:.2%})")

    if mesh_name == "vfx_polar_shock_disc":
        mean_ny = float(nrm[:, 1].mean())
        if mean_ny < 0.70:
            errs.append(f"{mesh_name}: expected upward +Y normals, got mean ny={mean_ny:.3f}")

    return errs


def run_self_test(mesh_out_dir: Path, write_summary: bool = True) -> int:
    failures: List[str] = []
    mesh_out_dir = Path(mesh_out_dir).resolve()

    expected_mesh_count = len(MESH_BUILDERS)
    print(f"=== [1/4] Generating {expected_mesh_count} Stylized 3D VFX Meshes (.obj + .glb) ===")
    mesh_summary = generate_all_meshes(mesh_out_dir)
    if expected_mesh_count < 6 or len(mesh_summary) != expected_mesh_count:
        failures.append(
            f"Expected {expected_mesh_count} meshes (>= 6), generated {len(mesh_summary)}"
        )

    manifest_path = mesh_out_dir / "mesh_manifest.json"
    manifest_path.write_text(
        json.dumps(
            {
                "generator": "tools/vfxpkg/mesh_sculptor.py",
                "schemaVersion": "openvfx.spec/1.0",
                "coordSpace": "rhs_y_up",
                "meshCount": len(mesh_summary),
                "meshes": mesh_summary,
            },
            indent=2,
            ensure_ascii=False,
        )
        + "\n",
        encoding="utf-8",
    )

    print(f"=== [2/4] Deep-Validating All {len(mesh_summary)} .obj + {len(mesh_summary)} .glb Assets ===")
    asset_checks: Dict[str, Dict[str, object]] = {}
    for item in mesh_summary:
        name = str(item["name"])
        obj_path = mesh_out_dir / f"{name}.obj"
        glb_path = mesh_out_dir / f"{name}.glb"

        obj_errs, obj_warns, obj_stats = validate_obj_file(obj_path)
        glb_errs, glb_warns, glb_stats = validate_glb_file(glb_path)
        geom_errs = _check_mesh_geometry_orientation(name)

        all_errs = obj_errs + glb_errs + geom_errs
        for e in all_errs:
            failures.append(f"[mesh:{name}] {e}")

        passed = len(all_errs) == 0
        asset_checks[name] = {
            "passed": passed,
            "obj": obj_stats,
            "glb": glb_stats,
            "warnings": obj_warns + glb_warns,
            "errors": all_errs,
        }
        tag = "PASS" if passed else "FAIL"
        print(
            f"  [{tag}] {name:26s} | verts={glb_stats.get('vertices', 0):4d} "
            f"tris={glb_stats.get('triangles', 0):4d} | COLOR_0={glb_stats.get('hasVertexColor')} "
            f"| obj={obj_stats.get('bytes', 0):6d}B glb={glb_stats.get('bytes', 0):6d}B"
        )

    print("=== [3/4] Running End-to-End Bundle Validator Tests (3D + 2D) ===")
    bundle_test_results: Dict[str, Dict[str, object]] = {}

    with tempfile.TemporaryDirectory(prefix="openvfx_selftest_") as tmp_str:
        tmp = Path(tmp_str)

        # --- Positive Test A: 3D Cel Explosion Bundle (OBJ + GLB + PNGs) ---
        b3d = tmp / "fx_cel_explosion.vfxbundle"
        (b3d / "meshes").mkdir(parents=True)
        (b3d / "textures").mkdir(parents=True)

        shutil.copy2(mesh_out_dir / "vfx_cel_cloud_cluster.obj", b3d / "meshes" / "cloud_cluster.obj")
        shutil.copy2(mesh_out_dir / "vfx_polar_shock_disc.glb", b3d / "meshes" / "shock_disc.glb")
        _write_minimal_png(b3d / "textures" / "noise_warped_flame.png", 32, 32, (180, 180, 180, 255))
        _write_minimal_png(b3d / "textures" / "dissolve_organic_fire.png", 32, 32, (128, 128, 128, 255))
        _write_minimal_png(b3d / "textures" / "lut_fire.png", 256, 4, (255, 200, 64, 255))

        png_errs, _, _ = validate_png_file(b3d / "textures" / "lut_fire.png")
        if png_errs:
            failures.extend(png_errs)

        spec_3d = {
            "schemaVersion": "openvfx.spec/1.0",
            "id": "fx_cel_explosion",
            "displayName": "Cel Cartoon Explosion",
            "dimension": "3D",
            "category": "burst",
            "styleProfile": "anime_cel",
            "supportedStyles": ["anime_cel", "ink_wash", "cyber_glitch", "stylized_pbr"],
            "timing": {"duration": 2.2, "loop": False, "warmup": 0.0, "peakTime": 0.25},
            "assets": {
                "meshes": [
                    {
                        "id": "cloud_cluster",
                        "path": "meshes/cloud_cluster.obj",
                        "format": "obj",
                        "coordSpace": "rhs_y_up",
                    },
                    {
                        "id": "shock_disc",
                        "path": "meshes/shock_disc.glb",
                        "format": "glb",
                        "coordSpace": "rhs_y_up",
                        "uvConvention": "polar",
                        "hasVertexColorFade": True,
                    },
                ],
                "textures": [
                    {
                        "id": "noise_warped_flame",
                        "path": "textures/noise_warped_flame.png",
                        "role": "noise",
                        "colorSpace": "linear",
                        "wrap": "repeat",
                    },
                    {
                        "id": "dissolve_organic_fire",
                        "path": "textures/dissolve_organic_fire.png",
                        "role": "dissolve",
                        "colorSpace": "linear",
                        "wrap": "repeat",
                    },
                    {
                        "id": "lut_fire",
                        "path": "textures/lut_fire.png",
                        "role": "lut",
                        "colorSpace": "sRGB",
                        "wrap": "clamp",
                    },
                ],
            },
            "materials": [
                {
                    "id": "mat_cel_fire",
                    "shaderContract": "cel_mesh_explosion",
                    "blendMode": "alpha",
                    "cullMode": "back",
                    "colorTint": [1.0, 0.85, 0.25, 1.0],
                    "emissionIntensity": 2.4,
                    "textures": {
                        "main": "noise_warped_flame",
                        "dissolve": "dissolve_organic_fire",
                        "lut": "lut_fire",
                    },
                    "params": {
                        "celBands": 3,
                        "cutoff": 0.45,
                        "outlineWidth": 0.06,
                        "vertexDispAmp": 0.14,
                    },
                },
                {
                    "id": "mat_shock_polar",
                    "shaderContract": "cyber_polar",
                    "blendMode": "alpha",
                    "cullMode": "off",
                    "colorTint": [1.0, 0.55, 0.15, 1.0],
                    "emissionIntensity": 2.8,
                    "textures": {
                        "main": "noise_warped_flame",
                        "lut": "lut_fire",
                    },
                    "params": {
                        "usePolarUV": True,
                        "polarRadialScale": 1.6,
                        "scanlineFreq": 32.0,
                    },
                },
            ],
            "layers": [
                {
                    "id": "core_fireballs",
                    "role": "mesh_emitter",
                    "meshId": "cloud_cluster",
                    "materialId": "mat_cel_fire",
                    "transform": {"position": [0, 0.4, 0], "rotationEuler": [0, 0, 0], "scale": [1, 1, 1]},
                    "timing": {"delay": 0.0, "lifetime": [0.45, 0.75]},
                    "emission": {"burstCount": 14, "rateOverTime": 0},
                    "motion": {"speed": [1.5, 4.2], "gravity": -0.3, "angularVelocity": [-90, 90]},
                    "curves": {
                        "scaleOverLifetime": [[0.0, 0.2], [0.18, 1.15], [1.0, 0.6]],
                        "dissolveOverLifetime": [[0.0, 0.0], [0.55, 0.25], [1.0, 1.0]],
                    },
                },
                {
                    "id": "ground_shock",
                    "role": "static_mesh",
                    "meshId": "shock_disc",
                    "materialId": "mat_shock_polar",
                    "transform": {"position": [0, 0.05, 0], "rotationEuler": [0, 0, 0], "scale": [1.5, 1, 1.5]},
                    "timing": {"delay": 0.02, "lifetime": 0.55},
                    "curves": {
                        "scaleOverLifetime": [[0.0, 0.25], [0.35, 1.4], [1.0, 1.9]],
                    },
                },
            ],
            "engineHints": {
                "unity": {"renderPipeline": "URP17", "shaderMapOverride": {}},
                "unreal": {"niagaraTemplate": "NS_OpenVFX_MeshBurst", "materialDomain": "Surface"},
                "godot": {"nodeType": "GPUParticles3D", "shaderType": "spatial"},
            },
        }
        (b3d / "vfx_spec.v1.json").write_text(json.dumps(spec_3d, indent=2), encoding="utf-8")

        rep_3d = validate_bundle(b3d)
        bundle_test_results["3d_cel_explosion_valid"] = rep_3d.to_dict()
        if not rep_3d.passed:
            failures.append(f"3D sample bundle failed validation: {rep_3d.errors}")
        print(f"  [{'PASS' if rep_3d.passed else 'FAIL'}] 3D cel explosion bundle (OBJ + GLB + 3 PNGs)")

        # --- Positive Test B: Forward-reserved 2D Pipeline Bundle ---
        b2d = tmp / "fx_ui_ink_slash_2d.vfxbundle"
        (b2d / "textures").mkdir(parents=True)
        _write_minimal_png(b2d / "textures" / "ink_stroke.png", 64, 64, (12, 14, 18, 255))
        spec_2d = {
            "schemaVersion": "openvfx.spec/1.0",
            "id": "fx_ui_ink_slash_2d",
            "displayName": "2D Ink Slash Reserve Sample",
            "dimension": "2D",
            "category": "slash",
            "styleProfile": "ink_wash",
            "supportedStyles": ["ink_wash", "anime_cel"],
            "timing": {"duration": 0.6, "loop": False, "warmup": 0.0, "peakTime": 0.12},
            "assets": {
                "meshes": [],
                "textures": [
                    {
                        "id": "ink_stroke",
                        "path": "textures/ink_stroke.png",
                        "role": "sprite",
                        "colorSpace": "sRGB",
                        "wrap": "clamp",
                    }
                ],
            },
            "materials": [
                {
                    "id": "mat_ink_2d",
                    "shaderContract": "ink_slash",
                    "blendMode": "alpha",
                    "cullMode": "off",
                    "textures": {"main": "ink_stroke"},
                    "params": {"inkSharpness": 0.9, "edgeCutoff": 0.35},
                }
            ],
            "layers": [
                {
                    "id": "slash_sprite",
                    "role": "sprite_2d",
                    "materialId": "mat_ink_2d",
                    "transform": {"position": [0, 0, 0], "rotationEuler": [0, 0, -15], "scale": [1, 1, 1]},
                    "timing": {"delay": 0.0, "lifetime": 0.45},
                    "canvas2d": {
                        "renderSpace": "world_2d",
                        "sortingLayer": "VFX_Foreground",
                        "sortingOrder": 120,
                        "zPlane": 0.0,
                        "pixelsPerUnit": 100.0,
                        "anchor": [0.5, 0.5],
                        "pivot": [0.5, 0.5],
                        "spriteShaderMode": "sprite_unlit",
                    },
                }
            ],
        }
        (b2d / "vfx_spec.v1.json").write_text(json.dumps(spec_2d, indent=2), encoding="utf-8")
        rep_2d = validate_bundle(b2d)
        bundle_test_results["2d_reserved_valid"] = rep_2d.to_dict()
        if not rep_2d.passed:
            failures.append(f"2D reserved sample bundle failed validation: {rep_2d.errors}")
        print(f"  [{'PASS' if rep_2d.passed else 'FAIL'}] 2D forward-reserved sprite bundle")

        # --- Negative Tests: Validator must catch errors ---
        print("=== [4/4] Running Negative Regression Tests ===")
        neg_cases = [
            ("unknown_shader_contract", lambda s: s["materials"][0].update({"shaderContract": "legacy_flipbook"})),
            ("unknown_style_profile", lambda s: s.update({"styleProfile": "retro_8bit"})),
            ("missing_texture_ref", lambda s: s["materials"][0]["textures"].update({"main": "nonexistent_tex"})),
            (
                "non_monotonic_curve",
                lambda s: s["layers"][0]["curves"].update({"scaleOverLifetime": [[0.0, 0.2], [0.8, 1.0], [0.5, 0.4]]}),
            ),
        ]
        for case_name, mutator in neg_cases:
            bad_spec = json.loads(json.dumps(spec_3d))
            mutator(bad_spec)
            (b3d / "vfx_spec.v1.json").write_text(json.dumps(bad_spec, indent=2), encoding="utf-8")
            bad_rep = validate_bundle(b3d)
            caught = (not bad_rep.passed) and len(bad_rep.errors) > 0
            bundle_test_results[f"neg_{case_name}"] = {
                "caught": caught,
                "errorCount": len(bad_rep.errors),
                "firstError": bad_rep.errors[0] if bad_rep.errors else None,
            }
            if not caught:
                failures.append(f"Negative test '{case_name}' was NOT caught by validator!")
            print(f"  [{'PASS' if caught else 'FAIL'}] negative/{case_name} -> caught={caught}")

    overall_pass = len(failures) == 0

    if write_summary:
        summary_path = mesh_out_dir / "verification_summary.json"
        summary_path.write_text(
            json.dumps(
                {
                    "passed": overall_pass,
                    "meshCount": len(mesh_summary),
                    "failureCount": len(failures),
                    "failures": failures,
                    "meshes": asset_checks,
                    "bundleValidatorTests": {
                        "3d_cel_explosion_valid": bundle_test_results["3d_cel_explosion_valid"]["passed"],
                        "2d_reserved_valid": bundle_test_results["2d_reserved_valid"]["passed"],
                        "negativeCasesCaught": {
                            k: v["caught"]
                            for k, v in bundle_test_results.items()
                            if k.startswith("neg_")
                        },
                    },
                },
                indent=2,
                ensure_ascii=False,
            )
            + "\n",
            encoding="utf-8",
        )

    print("============================================================")
    if overall_pass:
        print(
            f"[SELF-TEST PASS] All {len(mesh_summary)} stylized 3D meshes (.obj/.glb) and validator tests passed!"
        )
        return 0
    print(f"[SELF-TEST FAIL] {len(failures)} failure(s):")
    for f in failures:
        print(f"  - {f}")
    return 1


def main(argv: Optional[List[str]] = None) -> int:
    parser = argparse.ArgumentParser(description="Run OpenVFX v1.0 mesh sculptor and bundle validator self-tests.")
    parser.add_argument(
        "--out",
        type=Path,
        default=Path("_asset_inbox/vfx-meshes-glb"),
        help="Output directory for generated stylized 3D meshes and verification summary",
    )
    parser.add_argument(
        "--no-summary",
        action="store_true",
        help="Skip writing verification_summary.json",
    )
    args = parser.parse_args(argv)
    return run_self_test(args.out, write_summary=not args.no_summary)


if __name__ == "__main__":
    raise SystemExit(main())
