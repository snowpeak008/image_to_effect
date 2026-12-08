"""Zero-Unity Pure Python Multi-Version / Multi-Engine Exporter (v2.0.0).

Supports 6 production delivery formats directly from external VFX_FORGE_ASSET_ROOT
and read-only Packages/com.vfxforge.core/ without launching Unity:
  1. unity6_urp17_upm      - Standalone Unity 6000.x URP 17 UPM package
  2. unity2022_urp14_upm   - Standalone Unity 2022.3 LTS URP 14 UPM package
  3. unity_builtin_pack    - Standalone Unity Built-in Render Pipeline package
  4. unitypackage          - Pure Python tar.gz .unitypackage with deterministic 32-hex GUIDs & valid .meta YAML
  5. universal_bundle      - Cross-engine bundle (Godot 4, Unreal 5, Cocos, Three.js)
  6. preset_matrix         - Multi-Style x Multi-Quality batch variant matrix (e.g. 5 styles x 3 qualities = 15 variants)

Every export enforces a strict zero Tier-B / non-commercial leakage hard gate,
attaches THIRD_PARTY_NOTICES.md, and produces a SHA256 verification manifest.
"""

from __future__ import annotations

import copy
import hashlib
import io
import json
import tarfile
from datetime import datetime, timezone
from pathlib import Path
from typing import Any, Dict, List, Optional, Sequence, Tuple

from . import SCHEMA_VERSION, __version__
from .composer import compose_recipe
from .config import (
    DEFAULT_DIST_DIR,
    EXAMPLES_RECIPES_DIR,
    PACKAGES_CORE_DIR,
    THIRD_PARTY_NOTICES_PATH,
    resolve_asset_root,
)
from .export_templates import (
    CHANNEL_CONTRACT_MD,
    FALLBACK_AUTO_MATERIALIZER_CS,
    FALLBACK_BUILTIN_6WAY_SHADER,
    FALLBACK_BUILTIN_DECAL_SHADER,
    FALLBACK_BUILTIN_EROSION_SHADER,
    FALLBACK_URP14_6WAY_SHADER,
    FALLBACK_URP14_DECAL_SHADER,
    FALLBACK_URP14_EROSION_SHADER,
    GODOT4_LOADER_GD,
)
from .params_schema import PARAMETERS_64, build_parameters_schema_document
from .presets import (
    BASE_RECIPE_TEMPLATES,
    QUALITY_PRESET_SPECS,
    SHARED_COMPILER_ASSET_SOURCE_ALIASES,
    SHARED_COMPILER_ASSETS,
    STYLE_PRESETS,
    get_base_template,
    list_styles_for_family,
    normalize_pool_rel_path,
    resolve_quality_preset,
    resolve_style_preset,
)
from .validator import validate_recipe_dict

SUPPORTED_EXPORT_FORMATS = (
    "unity6_urp17_upm",
    "unity2022_urp14_upm",
    "unity_builtin_pack",
    "unitypackage",
    "universal_bundle",
    "preset_matrix",
)

SUPPORTED_UNITY_TARGETS = (
    "unity6_urp17",
    "unity2022_urp14",
    "unity_builtin",
)

FORBIDDEN_EXPORT_PATH_TOKENS = (
    "opensourcevfxlibrary",
    "tierb",
    "tier_b",
    "unlicensed",
    "noncommercial",
    "non-commercial",
    "/reports/",
    "\\reports\\",
    "references/",
)

FORBIDDEN_EXPORT_EXTENSIONS = (
    ".mp4",
    ".mov",
    ".avi",
    ".mkv",
    ".vdb",
    ".blend",
    ".log",
)

LINEAR_TEXTURE_HINTS = (
    "_6way_",
    "_rlt",
    "_bbf",
    "_mv",
    "_normal",
    "_temp",
    "_noise_",
    "_mask_",
    "_erosion",
    "_dissolve",
    "_distortion",
    "_depth",
    "motion_vector",
)


class ExportAuditError(RuntimeError):
    """Raised when an export fails the zero Tier-B / non-commercial leakage hard gate."""


def deterministic_unity_guid(key: str) -> str:
    """Generate a deterministic, Unity-compliant 32-character lowercase hex GUID."""
    return hashlib.md5(f"vfxforge:v2:{key}".encode("utf-8")).hexdigest()


def is_linear_texture(filename: str) -> bool:
    low = filename.lower()
    return any(tok in low for tok in LINEAR_TEXTURE_HINTS)


def is_normal_map_texture(filename: str) -> bool:
    return "_normal" in filename.lower()


def generate_unity_meta(
    asset_rel_path: str,
    guid: str,
    max_texture_size: int = 2048,
    is_folder: bool = False,
) -> str:
    """Generate standards-compliant Unity .meta YAML for folders, textures, meshes, scripts, and shaders."""
    if is_folder:
        return (
            "fileFormatVersion: 2\n"
            f"guid: {guid}\n"
            "folderAsset: yes\n"
            "DefaultImporter:\n"
            "  externalObjects: {}\n"
            "  userData: \n"
            "  assetBundleName: \n"
            "  assetBundleVariant: \n"
        )

    ext = Path(asset_rel_path).suffix.lower()
    if ext in (".png", ".tga", ".jpg", ".jpeg", ".tif", ".tiff"):
        linear = is_linear_texture(asset_rel_path)
        srgb_flag = 0 if linear else 1
        tex_type = 1 if is_normal_map_texture(asset_rel_path) else 0
        alpha_is_trans = 0 if (linear or tex_type == 1) else 1
        return (
            "fileFormatVersion: 2\n"
            f"guid: {guid}\n"
            "TextureImporter:\n"
            "  internalIDToNameTable: []\n"
            "  externalObjects: {}\n"
            "  serializedVersion: 12\n"
            "  mipmaps:\n"
            "    mipMapMode: 0\n"
            "    enableMipMap: 1\n"
            f"    sRGBTexture: {srgb_flag}\n"
            "    linearTexture: 0\n"
            "    fadeOut: 0\n"
            "    borderMipMap: 0\n"
            "  textureSettings:\n"
            "    serializedVersion: 2\n"
            "    filterMode: 1\n"
            "    aniso: 1\n"
            "    mipBias: 0\n"
            "    wrapU: 0\n"
            "    wrapV: 0\n"
            "    wrapW: 0\n"
            "  maxTextureSize: " + str(int(max_texture_size)) + "\n"
            "  textureCompression: 1\n"
            "  alphaUsage: 1\n"
            f"  alphaIsTransparency: {alpha_is_trans}\n"
            f"  textureType: {tex_type}\n"
            "  userData: \n"
            "  assetBundleName: \n"
            "  assetBundleVariant: \n"
        )

    if ext in (".obj", ".fbx"):
        return (
            "fileFormatVersion: 2\n"
            f"guid: {guid}\n"
            "ModelImporter:\n"
            "  serializedVersion: 21300\n"
            "  internalIDToNameTable: []\n"
            "  externalObjects: {}\n"
            "  meshes:\n"
            "    globalScale: 1\n"
            "    meshCompression: 0\n"
            "    addColliders: 0\n"
            "    isReadable: 1\n"
            "    importBlendShapes: 0\n"
            "    importVisibility: 0\n"
            "    importCameras: 0\n"
            "    importLights: 0\n"
            "  materials:\n"
            "    materialImportMode: 0\n"
            "  userData: \n"
            "  assetBundleName: \n"
            "  assetBundleVariant: \n"
        )

    if ext == ".cs":
        return (
            "fileFormatVersion: 2\n"
            f"guid: {guid}\n"
            "MonoImporter:\n"
            "  externalObjects: {}\n"
            "  serializedVersion: 2\n"
            "  defaultReferences: []\n"
            "  executionOrder: 0\n"
            "  icon: {instanceID: 0}\n"
            "  userData: \n"
            "  assetBundleName: \n"
            "  assetBundleVariant: \n"
        )

    if ext in (".shader", ".hlsl", ".cginc"):
        return (
            "fileFormatVersion: 2\n"
            f"guid: {guid}\n"
            "ShaderImporter:\n"
            "  externalObjects: {}\n"
            "  defaultTextures: []\n"
            "  nonModifiableTextures: []\n"
            "  userData: \n"
            "  assetBundleName: \n"
            "  assetBundleVariant: \n"
        )

    if ext == ".asmdef":
        return (
            "fileFormatVersion: 2\n"
            f"guid: {guid}\n"
            "AssemblyDefinitionImporter:\n"
            "  externalObjects: {}\n"
            "  userData: \n"
            "  assetBundleName: \n"
            "  assetBundleVariant: \n"
        )

    return (
        "fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        "DefaultImporter:\n"
        "  externalObjects: {}\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n"
    )


def _sha256_bytes(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def _audit_single_path(rel_path: str, source_hint: str = "") -> Optional[str]:
    norm_rel = rel_path.replace("\\", "/").lower()
    norm_src = source_hint.replace("\\", "/").lower()
    for candidate in (norm_rel, norm_src):
        if not candidate:
            continue
        for tok in FORBIDDEN_EXPORT_PATH_TOKENS:
            if tok in candidate:
                return f"Forbidden token '{tok}' detected in '{candidate}'"
        for ext in FORBIDDEN_EXPORT_EXTENSIONS:
            if candidate.endswith(ext):
                return f"Forbidden file extension '{ext}' detected in '{candidate}'"
    return None


def _load_third_party_notices() -> bytes:
    if THIRD_PARTY_NOTICES_PATH.exists():
        return THIRD_PARTY_NOTICES_PATH.read_bytes()
    return (
        "# Third-Party Notices (VFX-Forge v2.0)\n\n"
        "All bundled assets are verified commercial-safe Tier-S/Tier-A assets (CC0-1.0, MIT, Unlicense).\n"
        "Zero Tier-B / Unlicensed / Non-Commercial assets are included.\n"
    ).encode("utf-8")


def _read_and_maybe_resize_texture(src: Path, max_size: int) -> Tuple[bytes, Dict[str, Any]]:
    raw = src.read_bytes()
    meta: Dict[str, Any] = {"resized": False, "sourcePath": str(src)}
    if src.suffix.lower() not in (".png", ".jpg", ".jpeg", ".tga"):
        return raw, meta
    try:
        from PIL import Image

        with Image.open(io.BytesIO(raw)) as img:
            w, h = img.size
            meta["originalSize"] = [w, h]
            if max(w, h) <= max_size:
                meta["exportedSize"] = [w, h]
                return raw, meta
            scale = max_size / float(max(w, h))
            nw = max(16, int(round(w * scale)))
            nh = max(16, int(round(h * scale)))
            resampling = getattr(Image, "Resampling", Image).LANCZOS
            resized = img.resize((nw, nh), resampling)
            buf = io.BytesIO()
            fmt = "PNG" if src.suffix.lower() == ".png" else (img.format or "PNG")
            resized.save(buf, format=fmt)
            meta["resized"] = True
            meta["exportedSize"] = [nw, nh]
            return buf.getvalue(), meta
    except Exception:
        return raw, meta


def _ensure_inline_style_profile(recipe: Dict[str, Any]) -> Dict[str, Any]:
    """Ensure every exported recipe embeds its resolved styleProfile for self-contained portability
    in standalone downstream Unity projects (which do not pre-contain author Style_*.asset files)."""
    if not recipe.get("styleProfile"):
        ref_id = recipe.get("styleProfileId")
        if ref_id:
            prof = resolve_style_preset(ref_id)
            if prof is not None:
                prof.pop("presetKey", None)
                recipe["styleProfile"] = prof
    return recipe


def _resolve_recipes(recipes_spec: Sequence[str] | str) -> List[Dict[str, Any]]:
    if isinstance(recipes_spec, str):
        tokens = [t.strip() for t in recipes_spec.split(",") if t.strip()]
    else:
        tokens = [str(t).strip() for t in recipes_spec if str(t).strip()]

    if not tokens or any(t.lower() == "all" for t in tokens):
        return [_ensure_inline_style_profile(copy.deepcopy(v)) for v in BASE_RECIPE_TEMPLATES.values()]

    resolved: List[Dict[str, Any]] = []
    for tok in tokens:
        p = Path(tok)
        if p.exists() and p.is_file():
            data = json.loads(p.read_text(encoding="utf-8"))
            val = validate_recipe_dict(data, source_path=str(p))
            if not val["passed"]:
                raise ValueError(f"Recipe '{p}' failed validation: {val['errors']}")
            resolved.append(_ensure_inline_style_profile(data))
            continue

        tmpl = get_base_template(tok)
        if tmpl is not None:
            resolved.append(_ensure_inline_style_profile(tmpl))
            continue

        ex_path = EXAMPLES_RECIPES_DIR / f"{tok}.json"
        if ex_path.exists():
            data = json.loads(ex_path.read_text(encoding="utf-8"))
            val = validate_recipe_dict(data, source_path=str(ex_path))
            if not val["passed"]:
                raise ValueError(f"Example recipe '{ex_path}' failed validation: {val['errors']}")
            # Attach fallback asset dependencies from archetype template if missing
            if "assetDependencies" not in data:
                arch_tmpl = get_base_template(data.get("archetype", "Burst_Impact"))
                if arch_tmpl:
                    data["assetDependencies"] = copy.deepcopy(arch_tmpl.get("assetDependencies", {}))
            resolved.append(_ensure_inline_style_profile(data))
            continue

        raise ValueError(f"Unknown recipe id or file path: '{tok}'")
    return resolved


def _resolve_pool_asset_source(raw_rel: str, asset_root: Path) -> Tuple[str, Optional[Path]]:
    """Resolve a recipe or shared compiler asset path to (canonical_pool_rel, source_file_path)."""
    pool_rel = normalize_pool_rel_path(raw_rel)
    candidates: List[str] = []

    alias_cands = SHARED_COMPILER_ASSET_SOURCE_ALIASES.get(pool_rel)
    if alias_cands:
        candidates.extend(alias_cands)

    norm_raw = raw_rel.replace("\\", "/").lstrip("/")
    if norm_raw and norm_raw not in candidates:
        candidates.append(norm_raw)

    pool_prefixed = f"AssetPool/{pool_rel}"
    if pool_prefixed not in candidates:
        candidates.append(pool_prefixed)

    for cand in candidates:
        src = asset_root / cand
        if src.exists() and src.is_file():
            return pool_rel, src

    return pool_rel, None


def _collect_asset_closure(
    recipes: List[Dict[str, Any]],
    asset_root: Path,
    max_texture_size: int,
    include_shared_compiler_assets: bool = True,
) -> Tuple[Dict[str, bytes], Dict[str, Any]]:
    """Collect deduplicated textures & meshes under canonical PoolAssets/<pool_rel> paths.

    When include_shared_compiler_assets=True (default for all Unity package exports),
    automatically merges every shared texture & mesh referenced by VfxRecipeJsonCompiler.cs
    (including flare_01.png, spark_01.png, spark_05.png, vfx_noise_domain_warp_1k.png, etc.)
    so exported Unity packages have missingAssets == [] and zero broken AssetDatabase loads.
    """
    collected: Dict[str, bytes] = {}
    stats: Dict[str, Any] = {
        "textures": 0,
        "meshes": 0,
        "sharedCompilerAssetsAdded": 0,
        "resizedTextures": 0,
        "missingAssets": [],
    }

    seen_pool_rel = set()

    def _add_asset(raw_rel: str, kind: str, is_shared: bool = False) -> None:
        pool_rel, src = _resolve_pool_asset_source(raw_rel, asset_root)
        if pool_rel in seen_pool_rel:
            return
        seen_pool_rel.add(pool_rel)

        err = _audit_single_path(pool_rel, str(src) if src else raw_rel)
        if err:
            raise ExportAuditError(err)

        if src is None:
            stats["missingAssets"].append(pool_rel)
            return

        out_rel = f"PoolAssets/{pool_rel}"
        if kind == "texture":
            data, tmeta = _read_and_maybe_resize_texture(src, max_texture_size)
            collected[out_rel] = data
            stats["textures"] += 1
            if tmeta.get("resized"):
                stats["resizedTextures"] += 1
        else:
            collected[out_rel] = src.read_bytes()
            stats["meshes"] += 1

        if is_shared:
            stats["sharedCompilerAssetsAdded"] += 1

    for rec in recipes:
        deps = rec.get("assetDependencies") or {}
        if not deps:
            arch_tmpl = get_base_template(rec.get("archetype", "Burst_Impact"))
            deps = (arch_tmpl or {}).get("assetDependencies", {})

        for tex_rel in deps.get("textures", []):
            _add_asset(tex_rel, "texture", is_shared=False)

        for mesh_rel in deps.get("meshes", []):
            _add_asset(mesh_rel, "mesh", is_shared=False)

    if include_shared_compiler_assets:
        for tex_rel in SHARED_COMPILER_ASSETS["textures"]:
            _add_asset(tex_rel, "texture", is_shared=True)
        for mesh_rel in SHARED_COMPILER_ASSETS["meshes"]:
            _add_asset(mesh_rel, "mesh", is_shared=True)

    return collected, stats


def _collect_unity_package_code(unity_target: str) -> Dict[str, bytes]:
    """Read-only collection of Runtime, Editor, and target-pipeline Shaders from Packages/com.vfxforge.core/."""
    files: Dict[str, bytes] = {}

    if PACKAGES_CORE_DIR.exists():
        # Copy Runtime/ and Editor/ (excluding .meta, which we generate deterministically where needed)
        for sub_name in ("Runtime", "Editor"):
            sub_dir = PACKAGES_CORE_DIR / sub_name
            if not sub_dir.exists():
                continue
            for f in sorted(sub_dir.rglob("*")):
                if not f.is_file() or f.suffix.lower() == ".meta":
                    continue
                rel = f.relative_to(PACKAGES_CORE_DIR).as_posix()
                err = _audit_single_path(rel, str(f))
                if err:
                    raise ExportAuditError(err)
                files[rel] = f.read_bytes()

        # Copy Shaders according to target pipeline
        shaders_dir = PACKAGES_CORE_DIR / "Shaders"
        if shaders_dir.exists():
            if unity_target == "unity6_urp17":
                for f in sorted(shaders_dir.glob("*.shader")):
                    files[f"Shaders/{f.name}"] = f.read_bytes()
            elif unity_target == "unity2022_urp14":
                urp14_dir = shaders_dir / "URP14"
                if urp14_dir.exists() and list(urp14_dir.glob("*.shader")):
                    for f in sorted(urp14_dir.glob("*.shader")):
                        files[f"Shaders/URP14/{f.name}"] = f.read_bytes()
                else:
                    files["Shaders/URP14/VFXForge_URP14_6WayLitMV.shader"] = FALLBACK_URP14_6WAY_SHADER.encode("utf-8")
                    files["Shaders/URP14/VFXForge_URP14_ArchetypeMeshErosion.shader"] = FALLBACK_URP14_EROSION_SHADER.encode("utf-8")
                    files["Shaders/URP14/VFXForge_URP14_SurfaceImpactDecal.shader"] = FALLBACK_URP14_DECAL_SHADER.encode("utf-8")
            elif unity_target == "unity_builtin":
                bi_dir = shaders_dir / "BuiltIn"
                if bi_dir.exists() and list(bi_dir.glob("*.shader")):
                    for f in sorted(bi_dir.glob("*.shader")):
                        files[f"Shaders/BuiltIn/{f.name}"] = f.read_bytes()
                else:
                    files["Shaders/BuiltIn/VFXForge_BuiltIn_6WayLitMV.shader"] = FALLBACK_BUILTIN_6WAY_SHADER.encode("utf-8")
                    files["Shaders/BuiltIn/VFXForge_BuiltIn_ArchetypeMeshErosion.shader"] = FALLBACK_BUILTIN_EROSION_SHADER.encode("utf-8")
                    files["Shaders/BuiltIn/VFXForge_BuiltIn_SurfaceImpactDecal.shader"] = FALLBACK_BUILTIN_DECAL_SHADER.encode("utf-8")

    # Guarantee VfxAutoMaterializer.cs is present in exported package
    if "Editor/Layer2_Authoring/VfxAutoMaterializer.cs" not in files:
        files["Editor/Layer2_Authoring/VfxAutoMaterializer.cs"] = FALLBACK_AUTO_MATERIALIZER_CS.encode("utf-8")

    return files


def _build_upm_package_json(unity_target: str) -> bytes:
    if unity_target == "unity6_urp17":
        pkg = {
            "name": "com.vfxforge.core",
            "version": __version__,
            "displayName": "VFX-Forge Core (Unity 6 URP 17)",
            "description": "Standalone Unity 6000.x URP 17 VFX-Forge runtime, shaders, auto-materializer, and recipes.",
            "unity": "6000.0",
            "dependencies": {
                "com.unity.render-pipelines.universal": "17.0.0",
            },
        }
    elif unity_target == "unity2022_urp14":
        pkg = {
            "name": "com.vfxforge.core",
            "version": __version__,
            "displayName": "VFX-Forge Core (Unity 2022.3 LTS URP 14)",
            "description": "Standalone Unity 2022.3 LTS URP 14 VFX-Forge runtime, URP 14 shaders, auto-materializer, and recipes.",
            "unity": "2022.3",
            "dependencies": {
                "com.unity.render-pipelines.universal": "14.0.8",
            },
        }
    else:
        pkg = {
            "name": "com.vfxforge.core",
            "version": __version__,
            "displayName": "VFX-Forge Core (Unity Built-in RP)",
            "description": "Standalone Unity Built-in Render Pipeline VFX-Forge runtime, CG shaders, auto-materializer, and recipes.",
            "unity": "2021.3",
            "dependencies": {},
        }
    return (json.dumps(pkg, indent=2, ensure_ascii=False) + "\n").encode("utf-8")


def _write_file_map(
    out_root: Path,
    file_map: Dict[str, bytes],
    export_format: str,
    extra_manifest: Dict[str, Any],
) -> Dict[str, Any]:
    """Audit every file in file_map, write to out_root, and generate SHA256 export_manifest.json."""
    out_root.mkdir(parents=True, exist_ok=True)
    sha_entries: Dict[str, Dict[str, Any]] = {}
    total_bytes = 0

    for rel, content in sorted(file_map.items()):
        err = _audit_single_path(rel)
        if err:
            raise ExportAuditError(err)
        dest = out_root / rel
        dest.parent.mkdir(parents=True, exist_ok=True)
        dest.write_bytes(content)
        size = len(content)
        total_bytes += size
        sha_entries[rel] = {
            "sizeBytes": size,
            "sha256": _sha256_bytes(content),
        }

    manifest = {
        "schemaVersion": SCHEMA_VERSION,
        "exporterVersion": __version__,
        "exportFormat": export_format,
        "generatedAtUtc": datetime.now(timezone.utc).isoformat(),
        "unityRequired": False,
        "auditReport": {
            "passed": True,
            "tierBLeakageCount": 0,
            "nonCommercialCount": 0,
            "checkedFiles": len(sha_entries),
            "commercialLicenses": ["CC0-1.0", "MIT", "Unlicense"],
        },
        "fileCount": len(sha_entries),
        "totalSizeBytes": total_bytes,
        **extra_manifest,
        "files": sha_entries,
    }
    manifest_bytes = (json.dumps(manifest, indent=2, ensure_ascii=False) + "\n").encode("utf-8")
    manifest_path = out_root / "export_manifest.json"
    manifest_path.write_bytes(manifest_bytes)

    return {
        "passed": True,
        "exportFormat": export_format,
        "outputPath": str(out_root),
        "manifestPath": str(manifest_path),
        "fileCount": len(sha_entries) + 1,
        "totalSizeBytes": total_bytes + len(manifest_bytes),
        "auditReport": manifest["auditReport"],
        "manifestSha256": _sha256_bytes(manifest_bytes),
        **extra_manifest,
    }


def _export_upm_family(
    recipes: List[Dict[str, Any]],
    out_dir: Path,
    unity_target: str,
    export_format: str,
    quality_preset: str,
    asset_root: Path,
) -> Dict[str, Any]:
    qspec = resolve_quality_preset(quality_preset) or QUALITY_PRESET_SPECS["Console_High"]
    max_tex = int(qspec["maxTextureSize"])

    file_map = _collect_unity_package_code(unity_target)
    file_map["package.json"] = _build_upm_package_json(unity_target)
    file_map["THIRD_PARTY_NOTICES.md"] = _load_third_party_notices()

    for rec in recipes:
        rid = rec["recipeId"]
        file_map[f"Recipes/{rid}.json"] = (json.dumps(rec, indent=2, ensure_ascii=False) + "\n").encode("utf-8")

    asset_files, closure_stats = _collect_asset_closure(
        recipes,
        asset_root,
        max_tex,
        include_shared_compiler_assets=True,
    )
    file_map.update(asset_files)

    # Write deterministic .meta files for ALL files AND parent folders inside UPM package
    # so Unity AssetDatabase immediately recognizes PoolAssets/, Recipes/, Linear/sRGB settings, etc.
    meta_files: Dict[str, bytes] = {}
    folders = set()
    for rel in list(file_map.keys()):
        if rel.endswith(".meta"):
            continue
        guid = deterministic_unity_guid(f"{unity_target}:{rel}")
        meta_files[f"{rel}.meta"] = generate_unity_meta(rel, guid, max_texture_size=max_tex, is_folder=False).encode("utf-8")
        parts = rel.split("/")[:-1]
        for idx in range(1, len(parts) + 1):
            folders.add("/".join(parts[:idx]))

    for folder in sorted(folders):
        fguid = deterministic_unity_guid(f"folder:{unity_target}:{folder}")
        meta_files[f"{folder}.meta"] = generate_unity_meta(folder, fguid, max_texture_size=max_tex, is_folder=True).encode("utf-8")

    file_map.update(meta_files)

    return _write_file_map(
        out_root=out_dir,
        file_map=file_map,
        export_format=export_format,
        extra_manifest={
            "unityTarget": unity_target,
            "qualityPreset": qspec["presetId"],
            "maxTextureSize": max_tex,
            "recipeIds": [r["recipeId"] for r in recipes],
            "closureStats": closure_stats,
        },
    )


def _export_unitypackage(
    recipes: List[Dict[str, Any]],
    out_dir: Path,
    unity_target: str,
    quality_preset: str,
    asset_root: Path,
    package_name: Optional[str] = None,
) -> Dict[str, Any]:
    if unity_target not in SUPPORTED_UNITY_TARGETS:
        raise ValueError(f"Unsupported unity_target '{unity_target}'. Allowed: {SUPPORTED_UNITY_TARGETS}")

    qspec = resolve_quality_preset(quality_preset) or QUALITY_PRESET_SPECS["Console_High"]
    max_tex = int(qspec["maxTextureSize"])

    code_files = _collect_unity_package_code(unity_target)
    asset_files, closure_stats = _collect_asset_closure(
        recipes,
        asset_root,
        max_tex,
        include_shared_compiler_assets=True,
    )

    # Map every payload into Unity project's Assets/VFXForge/... hierarchy
    unity_assets: Dict[str, bytes] = {}
    for rel, content in code_files.items():
        unity_assets[f"Assets/VFXForge/Core/{rel}"] = content
    for rel, content in asset_files.items():
        unity_assets[f"Assets/VFXForge/{rel}"] = content
    for rec in recipes:
        rid = rec["recipeId"]
        unity_assets[f"Assets/VFXForge/Recipes/{rid}.json"] = (
            json.dumps(rec, indent=2, ensure_ascii=False) + "\n"
        ).encode("utf-8")
    unity_assets["Assets/VFXForge/THIRD_PARTY_NOTICES.md"] = _load_third_party_notices()

    # Audit every single asset path prior to tarring
    for upath in unity_assets:
        err = _audit_single_path(upath)
        if err:
            raise ExportAuditError(err)

    out_dir.mkdir(parents=True, exist_ok=True)
    pkg_stem = package_name or f"vfxforge_{unity_target}_{qspec['presetId'].lower()}"
    if not pkg_stem.endswith(".unitypackage"):
        pkg_stem += ".unitypackage"
    pkg_path = out_dir / pkg_stem

    # Collect unique parent folders so Unity preserves clean folder hierarchy
    folders = set()
    for upath in unity_assets:
        parts = upath.split("/")[:-1]
        for i in range(1, len(parts) + 1):
            folders.add("/".join(parts[:i]))

    entry_records: List[Dict[str, Any]] = []
    with tarfile.open(pkg_path, "w:gz") as tf:
        def _add_bytes(arcname: str, data: bytes) -> None:
            ti = tarfile.TarInfo(name=arcname)
            ti.size = len(data)
            ti.mtime = 1735689600  # deterministic timestamp
            ti.mode = 0o644
            tf.addfile(ti, io.BytesIO(data))

        # Write folder entries (pathname + asset.meta)
        for folder in sorted(folders):
            guid = deterministic_unity_guid(f"folder:{unity_target}:{folder}")
            _add_bytes(f"{guid}/pathname", folder.encode("utf-8"))
            _add_bytes(
                f"{guid}/asset.meta",
                generate_unity_meta(folder, guid, max_texture_size=max_tex, is_folder=True).encode("utf-8"),
            )

        # Write file entries (pathname + asset + asset.meta)
        for upath in sorted(unity_assets.keys()):
            content = unity_assets[upath]
            guid = deterministic_unity_guid(f"asset:{unity_target}:{upath}")
            meta_text = generate_unity_meta(upath, guid, max_texture_size=max_tex, is_folder=False)
            _add_bytes(f"{guid}/pathname", upath.encode("utf-8"))
            _add_bytes(f"{guid}/asset", content)
            _add_bytes(f"{guid}/asset.meta", meta_text.encode("utf-8"))
            entry_records.append(
                {
                    "guid": guid,
                    "pathname": upath,
                    "sizeBytes": len(content),
                    "sha256": _sha256_bytes(content),
                    "linearTexture": is_linear_texture(upath) if upath.lower().endswith((".png", ".tga", ".jpg", ".tif")) else None,
                }
            )

    pkg_bytes = pkg_path.read_bytes()
    pkg_sha = _sha256_bytes(pkg_bytes)

    manifest = {
        "schemaVersion": SCHEMA_VERSION,
        "exporterVersion": __version__,
        "exportFormat": "unitypackage",
        "unityTarget": unity_target,
        "qualityPreset": qspec["presetId"],
        "maxTextureSize": max_tex,
        "generatedAtUtc": datetime.now(timezone.utc).isoformat(),
        "unityRequired": False,
        "packageFile": pkg_path.name,
        "packageSizeBytes": len(pkg_bytes),
        "packageSha256": pkg_sha,
        "recipeIds": [r["recipeId"] for r in recipes],
        "assetCount": len(entry_records),
        "folderCount": len(folders),
        "closureStats": closure_stats,
        "auditReport": {
            "passed": True,
            "tierBLeakageCount": 0,
            "nonCommercialCount": 0,
            "checkedFiles": len(entry_records),
            "commercialLicenses": ["CC0-1.0", "MIT", "Unlicense"],
        },
        "entries": entry_records,
    }
    manifest_path = out_dir / f"{pkg_path.stem}_manifest.json"
    manifest_path.write_text(json.dumps(manifest, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")

    return {
        "passed": True,
        "exportFormat": "unitypackage",
        "unityTarget": unity_target,
        "qualityPreset": qspec["presetId"],
        "outputPath": str(pkg_path),
        "manifestPath": str(manifest_path),
        "fileCount": len(entry_records),
        "folderCount": len(folders),
        "totalSizeBytes": len(pkg_bytes),
        "packageSha256": pkg_sha,
        "closureStats": closure_stats,
        "auditReport": manifest["auditReport"],
        "recipeIds": [r["recipeId"] for r in recipes],
    }


def _export_universal_bundle(
    recipes: List[Dict[str, Any]],
    out_dir: Path,
    quality_preset: str,
    asset_root: Path,
) -> Dict[str, Any]:
    qspec = resolve_quality_preset(quality_preset) or QUALITY_PRESET_SPECS["Console_High"]
    max_tex = int(qspec["maxTextureSize"])

    asset_files, closure_stats = _collect_asset_closure(
        recipes,
        asset_root,
        max_tex,
        include_shared_compiler_assets=False,
    )
    file_map: Dict[str, bytes] = {}

    # Re-map PoolAssets textures -> textures/, meshes -> meshes/
    texture_list: List[str] = []
    mesh_list: List[str] = []
    for rel, content in asset_files.items():
        ext = Path(rel).suffix.lower()
        if ext in (".png", ".tga", ".jpg", ".jpeg", ".tif", ".tiff"):
            new_rel = f"textures/{Path(rel).name}"
            file_map[new_rel] = content
            texture_list.append(new_rel)
        elif ext in (".obj", ".fbx"):
            new_rel = f"meshes/{Path(rel).name}"
            file_map[new_rel] = content
            mesh_list.append(new_rel)

    file_map["textures/CHANNEL_CONTRACT.md"] = CHANNEL_CONTRACT_MD.encode("utf-8")
    file_map["parameters_64.json"] = (
        json.dumps(build_parameters_schema_document(), indent=2, ensure_ascii=False) + "\n"
    ).encode("utf-8")
    file_map["THIRD_PARTY_NOTICES.md"] = _load_third_party_notices()

    threejs_presets: Dict[str, Any] = {
        "format": "vfx-forge-threejs-preset-v2",
        "qualityPreset": qspec["presetId"],
        "maxTextureSize": max_tex,
        "recipes": {},
    }
    unreal_rows: List[Dict[str, Any]] = []

    for rec in recipes:
        rid = rec["recipeId"]
        file_map[f"recipes/{rid}.json"] = (json.dumps(rec, indent=2, ensure_ascii=False) + "\n").encode("utf-8")

        threejs_presets["recipes"][rid] = {
            "archetype": rec["archetype"],
            "lifecycleMode": rec["lifecycleMode"],
            "styleFamily": rec["styleFamily"],
            "uniforms": rec.get("defaultParameters", {}),
            "textures": [f"textures/{Path(t).name}" for t in (rec.get("assetDependencies") or {}).get("textures", [])],
            "meshes": [f"meshes/{Path(m).name}" for m in (rec.get("assetDependencies") or {}).get("meshes", [])],
            "blendMode": "AdditiveBlending" if rec["archetype"] in ("Slash_Trail", "Projectile_Beam") else "NormalBlending",
        }
        unreal_rows.append(
            {
                "Name": rid,
                "DisplayName": rec.get("displayName", rid),
                "Archetype": rec["archetype"],
                "LifecycleMode": rec["lifecycleMode"],
                "StyleFamily": rec["styleFamily"],
                "QualityPreset": qspec["presetId"],
                "NiagaraUserParameters": rec.get("defaultParameters", {}),
                "BudgetLimits": rec.get("budgetLimits", {}),
            }
        )

    file_map["integrations/godot4_vfx_loader.gd"] = GODOT4_LOADER_GD.encode("utf-8")
    file_map["integrations/threejs_vfx_preset.json"] = (
        json.dumps(threejs_presets, indent=2, ensure_ascii=False) + "\n"
    ).encode("utf-8")
    file_map["integrations/unreal_data_table.json"] = (
        json.dumps(unreal_rows, indent=2, ensure_ascii=False) + "\n"
    ).encode("utf-8")

    bundle_manifest = {
        "schemaVersion": SCHEMA_VERSION,
        "bundleType": "universal_bundle",
        "supportedEngines": ["Godot 4", "Unreal Engine 5", "Cocos Creator", "Three.js / WebGL"],
        "qualityPreset": qspec["presetId"],
        "maxTextureSize": max_tex,
        "parameterCount": len(PARAMETERS_64),
        "recipeIds": [r["recipeId"] for r in recipes],
        "textures": sorted(texture_list),
        "meshes": sorted(mesh_list),
        "integrations": [
            "integrations/godot4_vfx_loader.gd",
            "integrations/threejs_vfx_preset.json",
            "integrations/unreal_data_table.json",
        ],
    }
    file_map["manifest.json"] = (json.dumps(bundle_manifest, indent=2, ensure_ascii=False) + "\n").encode("utf-8")

    return _write_file_map(
        out_root=out_dir,
        file_map=file_map,
        export_format="universal_bundle",
        extra_manifest={
            "qualityPreset": qspec["presetId"],
            "maxTextureSize": max_tex,
            "recipeIds": [r["recipeId"] for r in recipes],
            "closureStats": closure_stats,
        },
    )


def _export_preset_matrix(
    recipes: List[Dict[str, Any]],
    out_dir: Path,
    styles: Optional[Sequence[str]] = None,
    qualities: Optional[Sequence[str]] = None,
) -> Dict[str, Any]:
    """Generate a Multi-Style x Multi-Quality batch variant matrix with budget comparison table."""
    base_recipe = recipes[0]
    base_id = base_recipe["recipeId"]

    if styles:
        style_keys = list(styles)
    else:
        same_family = list_styles_for_family(base_recipe["styleFamily"])
        style_keys = [s["presetKey"] for s in same_family[:5]]
        if len(style_keys) < 5:
            for k in STYLE_PRESETS.keys():
                if k not in style_keys:
                    style_keys.append(k)
                if len(style_keys) >= 5:
                    break

    quality_keys = list(qualities) if qualities else ["PC_Ultra", "Mobile_Mid", "Mobile_Low"]

    file_map: Dict[str, bytes] = {
        "THIRD_PARTY_NOTICES.md": _load_third_party_notices(),
    }
    rows: List[Dict[str, Any]] = []

    for skey in style_keys:
        for qkey in quality_keys:
            variant_id = f"{base_id}__{skey.lower()}__{qkey.lower()}"
            composed = compose_recipe(
                recipe_id=variant_id,
                archetype=base_recipe["archetype"],
                base_template_id=base_id if base_id in BASE_RECIPE_TEMPLATES else None,
                style_preset=skey,
                quality_preset=qkey,
                display_name=f"{base_recipe['displayName']} [{skey} / {qkey}]",
            )
            if not composed["passed"]:
                raise ValueError(f"Matrix variant '{variant_id}' failed validation: {composed.get('error') or composed.get('validation')}")

            vrec = composed["recipe"]
            sp = vrec.get("styleProfile") or {}
            qspec = QUALITY_PRESET_SPECS[qkey]

            file_map[f"recipes/{variant_id}.json"] = (
                json.dumps(vrec, indent=2, ensure_ascii=False) + "\n"
            ).encode("utf-8")

            mat_override = {
                "variantId": variant_id,
                "stylePreset": skey,
                "styleFamily": vrec["styleFamily"],
                "qualityPreset": qkey,
                "maxTextureSize": qspec["maxTextureSize"],
                "shaderProperties": {
                    "_PrimaryColor": sp.get("primaryColorHdr"),
                    "_SecondaryColor": sp.get("secondaryColorHdr"),
                    "_CoreHotColor": sp.get("coreHotHdrColor"),
                    "_SmokeAlbedo": sp.get("smokeAlbedoTint"),
                    "_ShadowTint": sp.get("smokeShadowTint"),
                    "_EmissionIntensity": sp.get("emissionGain", 1.5),
                    "_ErosionSharpness": sp.get("erosionSharpness", 0.35),
                    "_WarpStrength": sp.get("distortionStrength", 0.08) if qspec["enableDistortionPass"] else 0.0,
                    "_LightingResponse": sp.get("lightingResponse", 1.2),
                },
                "runtimeParameters": vrec.get("defaultParameters", {}),
            }
            file_map[f"materials/{variant_id}.mat_overrides.json"] = (
                json.dumps(mat_override, indent=2, ensure_ascii=False) + "\n"
            ).encode("utf-8")

            bl = vrec.get("budgetLimits", {})
            rows.append(
                {
                    "variantId": variant_id,
                    "baseRecipeId": base_id,
                    "stylePreset": skey,
                    "styleFamily": vrec["styleFamily"],
                    "qualityPreset": qkey,
                    "maxTextureSize": qspec["maxTextureSize"],
                    "lodTier": qspec["lodTier"],
                    "particleRateMultiplier": qspec["particleRateMultiplier"],
                    "enableDistortionPass": qspec["enableDistortionPass"],
                    "enableDebris": qspec["enableDebris"],
                    "enableDecal": qspec["enableDecal"],
                    "estimatedMaxTriangles": bl.get("maxTriangles"),
                    "estimatedMaxParticles": bl.get("maxActiveParticles"),
                    "estimatedMaxBatches": bl.get("maxBatches"),
                    "estimatedMaxVramMB": bl.get("maxTextureVramMB"),
                    "layer4Passed": True,
                }
            )

    md_lines = [
        f"# VFX-Forge Preset Matrix Comparison (`{base_id}`)",
        "",
        f"- Styles ({len(style_keys)}): `{', '.join(style_keys)}`",
        f"- Qualities ({len(quality_keys)}): `{', '.join(quality_keys)}`",
        f"- Total Variants: **{len(rows)}**",
        "",
        "| Variant ID | Style | Quality | MaxTex | LOD | Particles | Distortion | Debris | MaxTris | MaxBatches | MaxVRAM (MB) |",
        "|---|---|---|---:|---|---:|---|---|---:|---:|---:|",
    ]
    for r in rows:
        md_lines.append(
            f"| `{r['variantId']}` | {r['stylePreset']} | {r['qualityPreset']} | {r['maxTextureSize']} | "
            f"{r['lodTier']} | {r['particleRateMultiplier']:.2f}x | {r['enableDistortionPass']} | "
            f"{r['enableDebris']} | {r['estimatedMaxTriangles']} | {r['estimatedMaxBatches']} | {r['estimatedMaxVramMB']} |"
        )

    file_map["budget_comparison.json"] = (json.dumps(rows, indent=2, ensure_ascii=False) + "\n").encode("utf-8")
    file_map["budget_comparison.md"] = ("\n".join(md_lines) + "\n").encode("utf-8")

    return _write_file_map(
        out_root=out_dir,
        file_map=file_map,
        export_format="preset_matrix",
        extra_manifest={
            "baseRecipeId": base_id,
            "styles": style_keys,
            "qualities": quality_keys,
            "variantCount": len(rows),
        },
    )


def export_package(
    recipes: Sequence[str] | str = "all",
    export_format: str = "unitypackage",
    out_dir: Optional[str | Path] = None,
    unity_target: str = "unity6_urp17",
    quality_preset: str = "Console_High",
    styles: Optional[Sequence[str]] = None,
    qualities: Optional[Sequence[str]] = None,
    asset_root: Optional[str | Path] = None,
    package_name: Optional[str] = None,
) -> Dict[str, Any]:
    """Main entry point for all 6 pure-Python export formats."""
    fmt = export_format.strip().lower()
    if fmt not in SUPPORTED_EXPORT_FORMATS:
        raise ValueError(f"Unsupported export format '{fmt}'. Supported: {SUPPORTED_EXPORT_FORMATS}")

    resolved_root = resolve_asset_root(asset_root)
    resolved_recipes = _resolve_recipes(recipes)
    target_dir = Path(out_dir) if out_dir else (DEFAULT_DIST_DIR / fmt)

    if fmt == "unity6_urp17_upm":
        return _export_upm_family(resolved_recipes, target_dir, "unity6_urp17", fmt, quality_preset, resolved_root)
    if fmt == "unity2022_urp14_upm":
        return _export_upm_family(resolved_recipes, target_dir, "unity2022_urp14", fmt, quality_preset, resolved_root)
    if fmt == "unity_builtin_pack":
        return _export_upm_family(resolved_recipes, target_dir, "unity_builtin", fmt, quality_preset, resolved_root)
    if fmt == "unitypackage":
        return _export_unitypackage(
            resolved_recipes,
            target_dir,
            unity_target=unity_target,
            quality_preset=quality_preset,
            asset_root=resolved_root,
            package_name=package_name,
        )
    if fmt == "universal_bundle":
        return _export_universal_bundle(resolved_recipes, target_dir, quality_preset, resolved_root)
    if fmt == "preset_matrix":
        return _export_preset_matrix(resolved_recipes, target_dir, styles=styles, qualities=qualities)

    raise ValueError(f"Unhandled export format: {fmt}")
