"""Runtime configuration and external asset-root resolution for VFX-Forge v2.0.

Resolution priority (strictly deterministic):
  1. Explicit override (CLI --asset-root / MCP argument / runtime setter)
  2. Environment variable VFX_FORGE_ASSET_ROOT
  3. Repo-root vfx_forge.config.json -> "assetRoot"
  4. Default fallback F:\\workwork\\tools\\vfx-forge-assets
"""

from __future__ import annotations

import json
import os
import platform
import shutil
import sys
from pathlib import Path
from typing import Any, Dict, Optional, Tuple

FORGE_ROOT = Path(__file__).resolve().parent.parent
CONFIG_FILE_NAME = "vfx_forge.config.json"
CONFIG_FILE_PATH = FORGE_ROOT / CONFIG_FILE_NAME
ENV_VAR_NAME = "VFX_FORGE_ASSET_ROOT"
DEFAULT_ASSET_ROOT = Path(r"F:\workwork\tools\vfx-forge-assets")
DEFAULT_DIST_DIR = FORGE_ROOT / "Dist"
PACKAGES_CORE_DIR = FORGE_ROOT / "Packages" / "com.vfxforge.core"
SCHEMAS_DIR = FORGE_ROOT / "Schemas"
EXAMPLES_RECIPES_DIR = FORGE_ROOT / "Examples" / "Recipes"
DOCS_DIR = FORGE_ROOT / "docs"
THIRD_PARTY_NOTICES_PATH = DOCS_DIR / "THIRD_PARTY_NOTICES.md"

_RUNTIME_ASSET_ROOT_OVERRIDE: Optional[Path] = None


def load_config(config_path: Optional[Path] = None) -> Dict[str, Any]:
    path = config_path or CONFIG_FILE_PATH
    if not path.exists():
        return {
            "schemaVersion": "2.0.0",
            "projectName": "vfx-forge",
            "assetRoot": str(DEFAULT_ASSET_ROOT),
            "envVar": ENV_VAR_NAME,
            "defaultExportDir": "Dist",
        }
    try:
        return json.loads(path.read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError):
        return {
            "schemaVersion": "2.0.0",
            "projectName": "vfx-forge",
            "assetRoot": str(DEFAULT_ASSET_ROOT),
            "envVar": ENV_VAR_NAME,
            "defaultExportDir": "Dist",
        }


def resolve_asset_root_with_source(
    explicit_override: Optional[str | Path] = None,
    config_path: Optional[Path] = None,
) -> Tuple[Path, str]:
    """Return (resolved_path, resolution_source)."""
    if explicit_override is not None and str(explicit_override).strip():
        return Path(str(explicit_override).strip()).expanduser(), "explicit_arg"

    if _RUNTIME_ASSET_ROOT_OVERRIDE is not None:
        return _RUNTIME_ASSET_ROOT_OVERRIDE, "runtime_override"

    env_val = os.environ.get(ENV_VAR_NAME, "").strip()
    if env_val:
        return Path(env_val).expanduser(), f"env:{ENV_VAR_NAME}"

    cfg = load_config(config_path=config_path)
    cfg_val = str(cfg.get("assetRoot") or "").strip()
    if cfg_val:
        return Path(cfg_val).expanduser(), f"config:{CONFIG_FILE_NAME}"

    return DEFAULT_ASSET_ROOT, "default_fallback"


def resolve_asset_root(
    explicit_override: Optional[str | Path] = None,
    config_path: Optional[Path] = None,
) -> Path:
    path, _ = resolve_asset_root_with_source(
        explicit_override=explicit_override,
        config_path=config_path,
    )
    return path


def clear_runtime_asset_root_override() -> None:
    global _RUNTIME_ASSET_ROOT_OVERRIDE
    _RUNTIME_ASSET_ROOT_OVERRIDE = None


def set_asset_root(
    new_path: Optional[str | Path] = None,
    persist: bool = False,
    config_path: Optional[Path] = None,
) -> Dict[str, Any]:
    """Inspect or dynamically update the external VFX_FORGE_ASSET_ROOT."""
    global _RUNTIME_ASSET_ROOT_OVERRIDE

    target_cfg_path = config_path or CONFIG_FILE_PATH
    if new_path is None or not str(new_path).strip():
        current, source = resolve_asset_root_with_source(config_path=target_cfg_path)
        return {
            "status": "ok",
            "action": "get",
            "assetRoot": str(current),
            "source": source,
            "exists": current.exists(),
            "persisted": False,
            "configPath": str(target_cfg_path),
        }

    resolved = Path(str(new_path).strip()).expanduser()
    _RUNTIME_ASSET_ROOT_OVERRIDE = resolved

    persisted = False
    if persist:
        cfg = load_config(config_path=target_cfg_path)
        cfg["schemaVersion"] = "2.0.0"
        cfg["assetRoot"] = str(resolved)
        cfg.setdefault("projectName", "vfx-forge")
        cfg.setdefault("envVar", ENV_VAR_NAME)
        cfg.setdefault("defaultExportDir", "Dist")
        target_cfg_path.write_text(
            json.dumps(cfg, indent=2, ensure_ascii=False) + "\n",
            encoding="utf-8",
        )
        persisted = True

    return {
        "status": "ok",
        "action": "set",
        "assetRoot": str(resolved),
        "source": "runtime_override" if not persisted else f"persisted:{target_cfg_path.name}",
        "exists": resolved.exists(),
        "hasAssetPool": (resolved / "AssetPool").exists(),
        "hasThirdPartyMit": (resolved / "ThirdParty_MIT").exists(),
        "hasOpenSourceLibrary": (resolved / "OpenSourceVFXLibrary").exists(),
        "persisted": persisted,
        "configPath": str(target_cfg_path),
    }


def _detect_pillow() -> Dict[str, Any]:
    try:
        import PIL  # type: ignore

        return {"available": True, "version": getattr(PIL, "__version__", "unknown")}
    except Exception:
        return {"available": False, "version": None}


def _detect_blender() -> Dict[str, Any]:
    candidates = [
        shutil.which("blender"),
        r"F:\SteamLibrary\steamapps\common\Blender\blender.exe",
        r"C:\Program Files\Blender Foundation\Blender 4.3\blender.exe",
        r"C:\Program Files\Blender Foundation\Blender 4.2\blender.exe",
    ]
    for cand in candidates:
        if cand and Path(cand).exists():
            return {"available": True, "path": str(Path(cand))}
    return {"available": False, "path": None}


def check_health(asset_root: Optional[str | Path] = None) -> Dict[str, Any]:
    """Comprehensive environment, repo, external asset-root, and pipeline health check."""
    root_path, source = resolve_asset_root_with_source(explicit_override=asset_root)
    asset_pool_dir = root_path / "AssetPool"
    asset_pool_manifest = asset_pool_dir / "asset_pool_manifest.json"
    third_party_dir = root_path / "ThirdParty_MIT"
    os_lib_dir = root_path / "OpenSourceVFXLibrary"
    os_lib_manifest = os_lib_dir / "library_manifest.json"

    asset_pool_count = 0
    if asset_pool_manifest.exists():
        try:
            data = json.loads(asset_pool_manifest.read_text(encoding="utf-8"))
            asset_pool_count = len(data.get("assets", []))
        except Exception:
            asset_pool_count = 0

    third_party_packs = []
    if third_party_dir.exists():
        third_party_packs = sorted(p.name for p in third_party_dir.iterdir() if p.is_dir())

    os_lib_summary: Dict[str, Any] = {"repoCount": 0, "commercialReadyCount": 0, "learningOnlyCount": 0}
    if os_lib_manifest.exists():
        try:
            data = json.loads(os_lib_manifest.read_text(encoding="utf-8"))
            repos = data.get("repos", [])
            summary = data.get("summary", {})
            os_lib_summary = {
                "repoCount": len(repos),
                "commercialReadyCount": int(summary.get("commercial_ready_count", 0)),
                "learningOnlyCount": int(summary.get("learning_only_count", 0)),
            }
        except Exception:
            pass

    shaders_dir = PACKAGES_CORE_DIR / "Shaders"
    urp17_shaders = sorted(p.name for p in shaders_dir.glob("*.shader")) if shaders_dir.exists() else []
    urp14_shaders = (
        sorted(p.name for p in (shaders_dir / "URP14").glob("*.shader"))
        if (shaders_dir / "URP14").exists()
        else []
    )
    builtin_shaders = (
        sorted(p.name for p in (shaders_dir / "BuiltIn").glob("*.shader"))
        if (shaders_dir / "BuiltIn").exists()
        else []
    )

    pillow_info = _detect_pillow()
    blender_info = _detect_blender()

    issues = []
    if not PACKAGES_CORE_DIR.exists():
        issues.append("Packages/com.vfxforge.core not found in workspace")
    if not root_path.exists():
        issues.append(f"External asset root not found: {root_path}")
    elif not asset_pool_manifest.exists():
        issues.append(f"AssetPool manifest missing under {root_path}")

    return {
        "status": "healthy" if not issues else "degraded",
        "version": "2.0.0",
        "forgeRoot": str(FORGE_ROOT),
        "assetRoot": {
            "path": str(root_path),
            "resolutionSource": source,
            "exists": root_path.exists(),
            "assetPoolExists": asset_pool_dir.exists(),
            "assetPoolManifestExists": asset_pool_manifest.exists(),
            "assetPoolEntryCount": asset_pool_count,
            "thirdPartyMitCount": len(third_party_packs),
            "thirdPartyMitPacks": third_party_packs,
            "openSourceLibrary": os_lib_summary,
        },
        "packagesCore": {
            "path": str(PACKAGES_CORE_DIR),
            "exists": PACKAGES_CORE_DIR.exists(),
            "urp17ShaderCount": len(urp17_shaders),
            "urp14ShaderCount": len(urp14_shaders),
            "builtinShaderCount": len(builtin_shaders),
        },
        "runtime": {
            "pythonVersion": sys.version.split()[0],
            "platform": platform.platform(),
            "pillow": pillow_info,
            "blender": blender_info,
            "unityRequired": False,
        },
        "issues": issues,
    }
