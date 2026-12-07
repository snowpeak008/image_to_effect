"""External Asset Library Search & Commercial-Safe Asset Ingestion (v2.0).

Reads directly from external VFX_FORGE_ASSET_ROOT (default F:\\workwork\\tools\\vfx-forge-assets):
  - AssetPool/asset_pool_manifest.json (Tier-S / Tier-A commercial CC0/MIT assets)
  - ThirdParty_MIT/ (cherry-picked Tier-A MIT / Unlicense shaders & textures)
  - OpenSourceVFXLibrary/library_manifest.json (curated index, explicitly tagging Tier-B learning-only repos)
"""

from __future__ import annotations

import hashlib
import json
import re
import shutil
from datetime import datetime, timezone
from pathlib import Path
from typing import Any, Dict, List, Optional, Sequence, Tuple

from .config import resolve_asset_root
from .presets import ARCHETYPES, CARRIERS

ALLOWED_COMMERCIAL_SPDX = {
    "CC0-1.0",
    "MIT",
    "Unlicense",
    "BSD-3-Clause",
    "Apache-2.0",
}

FORBIDDEN_LICENSE_TOKENS = (
    "nc",
    "non-commercial",
    "noncommercial",
    "unlicensed",
    "proprietary",
    "all-rights-reserved",
    "gpl",
    "agpl",
    "unknown",
    "仅限学习",
    "仅学习参考",
)

CN_TO_EN_ARCHETYPE = {
    "爆发/冲击": "Burst_Impact",
    "刀光/拖尾": "Slash_Trail",
    "弹道/射线/闪电": "Projectile_Beam",
    "法阵/护盾/光环": "Zone_Shield_Aura",
    "持续流体/环境": "Continuous_Fluid_Env",
    "状态/溶解/后处理": "Status_Interaction",
}


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        while True:
            chunk = f.read(1 << 16)
            if not chunk:
                break
            h.update(chunk)
    return h.hexdigest()


def is_commercial_license(spdx: str) -> Tuple[bool, str]:
    raw = (spdx or "").strip()
    if not raw:
        return False, "License SPDX string is empty."
    low = raw.lower()
    for tok in FORBIDDEN_LICENSE_TOKENS:
        if re.search(rf"(?<![a-z0-9]){re.escape(tok)}(?![a-z0-9])", low) or tok in ("仅限学习", "仅学习参考"):
            if tok in low:
                return False, f"License '{raw}' rejected by commercial hard gate (matched forbidden token '{tok}')."
    for allowed in ALLOWED_COMMERCIAL_SPDX:
        if raw.lower() == allowed.lower() or allowed.lower() in low:
            return True, f"Commercial-safe SPDX '{raw}' verified."
    return False, f"License '{raw}' is not in commercial allowlist {sorted(ALLOWED_COMMERCIAL_SPDX)}."


def load_external_asset_index(asset_root: Optional[str | Path] = None) -> Dict[str, Any]:
    """Load unified read-only asset records from external VFX_FORGE_ASSET_ROOT."""
    root = resolve_asset_root(asset_root)
    records: List[Dict[str, Any]] = []

    # 1. AssetPool/asset_pool_manifest.json
    ap_manifest = root / "AssetPool" / "asset_pool_manifest.json"
    if ap_manifest.exists():
        try:
            data = json.loads(ap_manifest.read_text(encoding="utf-8"))
            for item in data.get("assets", []):
                spdx = str(item.get("spdx_license") or "CC0-1.0")
                ok_comm, _ = is_commercial_license(spdx)
                rel_path = str(item.get("local_path") or "")
                abs_path = (root / rel_path) if rel_path else root
                records.append(
                    {
                        "id": str(item.get("id") or ""),
                        "name": str(item.get("name") or item.get("id") or ""),
                        "source": "AssetPool",
                        "assetType": str(item.get("asset_type") or "unknown"),
                        "spdxLicense": spdx,
                        "commercialSafe": ok_comm,
                        "tier": str(item.get("tier") or "A"),
                        "archetypes": list(item.get("archetypes") or []),
                        "carriers": list(item.get("carriers") or []),
                        "localPath": rel_path,
                        "existsOnDisk": abs_path.exists(),
                        "sourceUrl": str(item.get("source_url") or ""),
                    }
                )
        except Exception:
            pass

    # 2. ThirdParty_MIT/
    tp_dir = root / "ThirdParty_MIT"
    if tp_dir.exists():
        tp_meta = {
            "NovaShader": ("MIT", ["Burst_Impact", "Slash_Trail", "Projectile_Beam", "Zone_Shield_Aura", "Status_Interaction"], ["Mesh_Erosion_Scroll", "Ribbon_Beam_Trail", "Decal_Particle_Swarm"]),
            "SixWaySpritesheets": ("MIT", ["Burst_Impact", "Continuous_Fluid_Env"], ["Flipbook_6Way"]),
            "WeaponSlash": ("MIT", ["Slash_Trail"], ["Mesh_Erosion_Scroll", "Ribbon_Beam_Trail"]),
            "Forcefield": ("MIT", ["Zone_Shield_Aura"], ["Mesh_Erosion_Scroll"]),
            "UnityLightning": ("MIT", ["Projectile_Beam"], ["Ribbon_Beam_Trail"]),
            "Portal": ("MIT", ["Status_Interaction", "Zone_Shield_Aura"], ["Mesh_Erosion_Scroll"]),
            "VfxGraphAssets": ("Unlicense", ["Burst_Impact", "Status_Interaction"], ["Mesh_Erosion_Scroll", "Decal_Particle_Swarm"]),
        }
        for sub in sorted(tp_dir.iterdir()):
            if not sub.is_dir():
                continue
            spdx, archs, carrs = tp_meta.get(sub.name, ("MIT", [], []))
            records.append(
                {
                    "id": f"thirdparty_{sub.name.lower()}",
                    "name": f"ThirdParty MIT Pack: {sub.name}",
                    "source": "ThirdParty_MIT",
                    "assetType": "third_party_pack",
                    "spdxLicense": spdx,
                    "commercialSafe": True,
                    "tier": "A",
                    "archetypes": archs,
                    "carriers": carrs,
                    "localPath": f"ThirdParty_MIT/{sub.name}",
                    "existsOnDisk": True,
                    "sourceUrl": "",
                }
            )

    # 3. OpenSourceVFXLibrary/library_manifest.json
    os_manifest = root / "OpenSourceVFXLibrary" / "library_manifest.json"
    if os_manifest.exists():
        try:
            data = json.loads(os_manifest.read_text(encoding="utf-8"))
            for repo in data.get("repos", []):
                lic = repo.get("license") or {}
                spdx = str(lic.get("spdx") or "Unknown")
                tier_str = str(lic.get("commercial_tier") or "")
                ok_comm, _ = is_commercial_license(spdx)
                if "学习" in tier_str or "learning" in tier_str.lower():
                    ok_comm = False
                cn_tax = repo.get("taxonomies") or []
                mapped_archs = [CN_TO_EN_ARCHETYPE[t] for t in cn_tax if t in CN_TO_EN_ARCHETYPE]
                repo_dir = str(repo.get("repo_dir") or "")
                records.append(
                    {
                        "id": f"oslib_{repo_dir.lower()}",
                        "name": repo_dir,
                        "source": "OpenSourceVFXLibrary",
                        "assetType": "reference_repo",
                        "spdxLicense": spdx,
                        "commercialSafe": ok_comm,
                        "tier": "A_Reference" if ok_comm else "B_LearningOnly",
                        "archetypes": mapped_archs,
                        "carriers": [],
                        "localPath": f"OpenSourceVFXLibrary/repos/{repo_dir}",
                        "existsOnDisk": (root / "OpenSourceVFXLibrary" / "repos" / repo_dir).exists(),
                        "sourceUrl": str(repo.get("upstream_url") or repo.get("remote_url") or ""),
                        "notes": str(repo.get("notes") or ""),
                    }
                )
        except Exception:
            pass

    return {
        "assetRoot": str(root),
        "assetRootExists": root.exists(),
        "totalCount": len(records),
        "commercialSafeCount": sum(1 for r in records if r["commercialSafe"]),
        "tierBLearningOnlyCount": sum(1 for r in records if not r["commercialSafe"]),
        "records": records,
    }


def search_assets(
    archetype: Optional[str] = None,
    carrier: Optional[str] = None,
    license: Optional[str] = None,
    keyword: Optional[str] = None,
    source: Optional[str] = None,
    commercial_only: bool = False,
    limit: int = 50,
    asset_root: Optional[str | Path] = None,
) -> Dict[str, Any]:
    """Search external VFX_FORGE_ASSET_ROOT with multi-facet filtering."""
    idx = load_external_asset_index(asset_root=asset_root)
    arch_q = (archetype or "").strip().lower()
    carr_q = (carrier or "").strip().lower()
    lic_q = (license or "").strip().lower()
    kw_q = (keyword or "").strip().lower()
    src_q = (source or "").strip().lower()

    results: List[Dict[str, Any]] = []
    for rec in idx["records"]:
        if commercial_only and not rec["commercialSafe"]:
            continue
        if src_q and src_q not in rec["source"].lower():
            continue
        if arch_q and not any(arch_q in a.lower() for a in rec["archetypes"]):
            continue
        if carr_q and not any(carr_q in c.lower() for c in rec["carriers"]):
            continue
        if lic_q and lic_q not in rec["spdxLicense"].lower():
            continue
        if kw_q:
            hay = " ".join(
                [
                    rec["id"],
                    rec["name"],
                    rec["assetType"],
                    rec["localPath"],
                    rec["spdxLicense"],
                    rec.get("notes", ""),
                    " ".join(rec["archetypes"]),
                    " ".join(rec["carriers"]),
                ]
            ).lower()
            if kw_q not in hay:
                continue
        results.append(rec)

    limited = results[: max(1, int(limit))]
    return {
        "assetRoot": idx["assetRoot"],
        "assetRootExists": idx["assetRootExists"],
        "totalIndexed": idx["totalCount"],
        "matchedCount": len(results),
        "returnedCount": len(limited),
        "filters": {
            "archetype": archetype,
            "carrier": carrier,
            "license": license,
            "keyword": keyword,
            "source": source,
            "commercialOnly": commercial_only,
        },
        "assets": limited,
    }


def _measure_flipbook(image_path: Path, cols: int = 8, rows: int = 8) -> Dict[str, Any]:
    """Measure Flipbook centroid origin UV Y, alpha coverage, and edge-clipping alerts using Pillow."""
    from PIL import Image  # lazy import

    with Image.open(image_path) as img:
        rgba = img.convert("RGBA")
        w, h = rgba.size
        cell_w = max(1, w // max(1, cols))
        cell_h = max(1, h // max(1, rows))
        pix = rgba.load()

        total_w = 0.0
        sum_x = 0.0
        sum_y_bottom_up = 0.0
        active_frames = 0
        clipped_frames = 0

        # Sample step to keep measurement fast even on 4K flipbooks
        step_x = max(1, cell_w // 32)
        step_y = max(1, cell_h // 32)

        for r in range(rows):
            for c in range(cols):
                x0 = c * cell_w
                y0 = r * cell_h
                f_w = 0.0
                edge_hit = False
                for ly in range(0, cell_h, step_y):
                    for lx in range(0, cell_w, step_x):
                        alpha = pix[x0 + lx, y0 + ly][3] / 255.0
                        if alpha > 0.05:
                            f_w += alpha
                            sum_x += (lx / float(cell_w)) * alpha
                            # UV Y: 0 at bottom of cell, 1 at top of cell
                            uv_y = 1.0 - (ly / float(cell_h))
                            sum_y_bottom_up += uv_y * alpha
                            if lx == 0 or ly == 0 or lx + step_x >= cell_w or ly + step_y >= cell_h:
                                if alpha > 0.25:
                                    edge_hit = True
                if f_w > 1.0:
                    active_frames += 1
                    total_w += f_w
                if edge_hit:
                    clipped_frames += 1

        origin_uv_x = round(sum_x / total_w, 4) if total_w > 0 else 0.5
        origin_uv_y = round(sum_y_bottom_up / total_w, 4) if total_w > 0 else 0.5

        return {
            "width": w,
            "height": h,
            "cols": cols,
            "rows": rows,
            "frameCount": cols * rows,
            "activeFrames": active_frames,
            "centroidUvX": origin_uv_x,
            "recommendedFlipbookOriginUvY": origin_uv_y,
            "edgeClippedFrames": clipped_frames,
            "edgeClippingWarning": clipped_frames > max(2, (cols * rows) // 8),
        }


def _inspect_texture(image_path: Path) -> Dict[str, Any]:
    from PIL import Image

    with Image.open(image_path) as img:
        w, h = img.size
        mode = img.mode
        pot_w = (w & (w - 1) == 0) and w > 0
        pot_h = (h & (h - 1) == 0) and h > 0
        return {
            "width": w,
            "height": h,
            "mode": mode,
            "isPowerOfTwo": pot_w and pot_h,
            "sizeBytes": image_path.stat().st_size,
        }


def _inspect_obj_mesh(mesh_path: Path) -> Dict[str, Any]:
    verts = 0
    uvs = 0
    faces = 0
    tris = 0
    uv_min_u, uv_max_u = 1e9, -1e9
    uv_min_v, uv_max_v = 1e9, -1e9

    for line in mesh_path.read_text(encoding="utf-8", errors="replace").splitlines():
        s = line.strip()
        if s.startswith("v "):
            verts += 1
        elif s.startswith("vt "):
            parts = s.split()
            if len(parts) >= 3:
                u, v = float(parts[1]), float(parts[2])
                uvs += 1
                uv_min_u = min(uv_min_u, u)
                uv_max_u = max(uv_max_u, u)
                uv_min_v = min(uv_min_v, v)
                uv_max_v = max(uv_max_v, v)
        elif s.startswith("f "):
            parts = s.split()[1:]
            faces += 1
            if len(parts) >= 3:
                tris += len(parts) - 2

    uv_in_unit = (uvs > 0) and (uv_min_u >= -0.05 and uv_max_u <= 1.05 and uv_min_v >= -0.05 and uv_max_v <= 1.05)
    return {
        "vertexCount": verts,
        "uvCount": uvs,
        "faceCount": faces,
        "triangleCount": tris,
        "uvBounds": [round(uv_min_u, 4), round(uv_max_u, 4), round(uv_min_v, 4), round(uv_max_v, 4)] if uvs else None,
        "uvStrictlyInUnitRange": uv_in_unit,
        "sizeBytes": mesh_path.stat().st_size,
    }


def _inspect_vdb(vdb_path: Path) -> Dict[str, Any]:
    files = sorted(vdb_path.glob("*.vdb")) if vdb_path.is_dir() else [vdb_path]
    if not files:
        return {"valid": False, "error": "No .vdb files found"}
    head = files[0].read_bytes()[:8]
    magic_ok = head.startswith(b" BDV") or head.startswith(b"\x20BDV") or b"BDV" in head
    return {
        "valid": magic_ok,
        "frameCount": len(files),
        "firstFile": files[0].name,
        "magicHeaderOk": magic_ok,
        "totalSizeBytes": sum(f.stat().st_size for f in files),
    }


def ingest_asset(
    asset_type: str,
    input_path: str | Path,
    asset_name: str,
    spdx_license: str,
    archetypes: Sequence[str],
    cols: int = 8,
    rows: int = 8,
    dry_run: bool = True,
    asset_root: Optional[str | Path] = None,
) -> Dict[str, Any]:
    """Validate commercial license & technical quality, and optionally ingest into external AssetPool."""
    ok_lic, lic_msg = is_commercial_license(spdx_license)
    if not ok_lic:
        return {
            "passed": False,
            "dryRun": dry_run,
            "ruleCode": "INGEST_LICENSE_REJECTED",
            "message": lic_msg,
        }

    src = Path(input_path)
    if not src.exists():
        return {
            "passed": False,
            "dryRun": dry_run,
            "ruleCode": "INGEST_INPUT_NOT_FOUND",
            "message": f"Input path does not exist: {src}",
        }

    clean_archs = [a.strip() for a in archetypes if a and a.strip()]
    invalid_archs = [a for a in clean_archs if a not in ARCHETYPES]
    if invalid_archs or not clean_archs:
        return {
            "passed": False,
            "dryRun": dry_run,
            "ruleCode": "INGEST_INVALID_ARCHETYPES",
            "message": f"Invalid or empty archetypes {invalid_archs}. Allowed: {list(ARCHETYPES)}.",
        }

    atype = asset_type.strip().lower()
    if atype not in ("flipbook", "texture", "mesh", "vdb"):
        return {
            "passed": False,
            "dryRun": dry_run,
            "ruleCode": "INGEST_INVALID_TYPE",
            "message": f"Unsupported asset type '{atype}'. Allowed: flipbook, texture, mesh, vdb.",
        }

    tech_report: Dict[str, Any] = {}
    if atype == "flipbook":
        tech_report = _measure_flipbook(src, cols=cols, rows=rows)
        dest_subdir = Path("AssetPool") / "02_Flipbooks_6Way" / asset_name
    elif atype == "texture":
        tech_report = _inspect_texture(src)
        dest_subdir = Path("AssetPool") / "04_Textures" / "ingested"
    elif atype == "mesh":
        if src.suffix.lower() != ".obj":
            tech_report = {"format": src.suffix.lower(), "sizeBytes": src.stat().st_size, "note": "Non-OBJ mesh verified by existence."}
        else:
            tech_report = _inspect_obj_mesh(src)
            if tech_report["triangleCount"] <= 0:
                return {
                    "passed": False,
                    "dryRun": dry_run,
                    "ruleCode": "INGEST_EMPTY_MESH",
                    "message": "OBJ mesh contains zero triangles.",
                }
        dest_subdir = Path("AssetPool") / "03_Meshes" / "ingested"
    else:
        tech_report = _inspect_vdb(src)
        if not tech_report.get("valid", False):
            return {
                "passed": False,
                "dryRun": dry_run,
                "ruleCode": "INGEST_INVALID_VDB",
                "message": "OpenVDB magic header validation failed.",
                "technicalReport": tech_report,
            }
        dest_subdir = Path("AssetPool") / "01_RawCC0" / "ingested_vdb" / asset_name

    digest = sha256_file(src) if src.is_file() else None
    root = resolve_asset_root(asset_root)
    planned_dest = root / dest_subdir / (src.name if src.is_file() else "")

    ingested_written = False
    if not dry_run:
        planned_dest.parent.mkdir(parents=True, exist_ok=True)
        if src.is_file():
            shutil.copy2(src, planned_dest)
        else:
            if planned_dest.exists():
                shutil.rmtree(planned_dest)
            shutil.copytree(src, planned_dest)
        ingested_written = True

    return {
        "passed": True,
        "dryRun": dry_run,
        "written": ingested_written,
        "assetId": asset_name,
        "assetType": atype,
        "spdxLicense": spdx_license,
        "licenseVerdict": lic_msg,
        "archetypes": clean_archs,
        "sha256": digest,
        "plannedDestination": str(planned_dest),
        "technicalReport": tech_report,
        "timestampUtc": datetime.now(timezone.utc).isoformat(),
    }
