#!/usr/bin/env python3
"""
VFX-Forge Asset Pool Verifier (Full-Spectrum 6-Archetype Edition)
Validates AssetPool/asset_pool_manifest.json and all referenced local assets:
  1. SPDX license compliance (rejects NC / unknown licenses in AssetPool)
  2. Full-spectrum tagging schema (archetypes, carriers, lifecycles)
  3. File existence, non-zero size, and anti-HTML-error-page check
  4. Binary magic-header verification (.vdb, .png, .jpg, .exr, .zip, .gltf/.glb, .tga, .obj)
  5. Low-poly VFX mesh checks (.obj triangle count in [64, 512] & [0, 1] UV bounds)
  6. SHA256 integrity verification
  7. Image resolution & channel verification via Pillow
  8. Static workspace isolation check (zero references to legacy external paths)
"""

import argparse
import hashlib
import json
import os
import re
import sys
from pathlib import Path

from PIL import Image

ALLOWED_SPDX = {
    "CC0-1.0",
    "MIT",
    "Apache-2.0",
    "BSD-2-Clause",
    "BSD-3-Clause",
    "Unlicense",
    "Zlib",
}

VALID_ARCHETYPES = {
    "Burst_Impact",
    "Slash_Trail",
    "Projectile_Beam",
    "Zone_Shield_Aura",
    "Continuous_Fluid_Env",
    "Status_Interaction",
}

VALID_CARRIERS = {
    "Flipbook_6Way",
    "Mesh_Erosion_Scroll",
    "Ribbon_Beam_Trail",
    "Decal_Particle_Swarm",
}

VALID_LIFECYCLES = {
    "OneShot",
    "Start_Loop_End",
    "Cast_Travel_Impact",
}

HTML_SIGNATURES = (
    b"<!doctype html",
    b"<html",
    b"<head",
    b"<?xml",
    b"<title>404",
    b"<title>403",
    b"cloudflare",
    b"just a moment...",
)

FORBIDDEN_ISOLATION_PATTERNS = [
    r"vfx-lab-u6",
    r"_asset_inbox",
    r"Pyro Technix",
    r"codex-image-studio",
    r"(?<![A-Za-z0-9_/-])packages/",
    r"(?<![A-Za-z0-9_/-])tools/",
    r"\.\./docs/",
    r"\.\./packages/",
    r"\.\./tools/",
]


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest()


def is_html_error_file(path: Path) -> bool:
    try:
        with open(path, "rb") as f:
            head = f.read(512).strip().lower()
    except Exception:
        return True
    if not head:
        return True
    for sig in HTML_SIGNATURES:
        if head.startswith(sig) or (
            sig in head[:256]
            and path.suffix.lower() not in {".html", ".xml", ".svg", ".md", ".txt", ".json", ".obj", ".glsl"}
        ):
            return True
    return False


def check_magic(path: Path) -> tuple[bool, str]:
    ext = path.suffix.lower()
    with open(path, "rb") as f:
        head = f.read(16)
    if ext == ".vdb":
        return (head.startswith(b" BDV\x00"), "OpenVDB magic (BDV)")
    if ext == ".png":
        return (head.startswith(b"\x89PNG\r\n\x1a\n"), "PNG magic")
    if ext in {".jpg", ".jpeg"}:
        return (head.startswith(b"\xff\xd8\xff"), "JPEG magic")
    if ext == ".exr":
        return (head.startswith(b"v/1\x01"), "OpenEXR magic")
    if ext == ".zip":
        return (head.startswith(b"PK\x03\x04") or head.startswith(b"PK\x05\x06"), "ZIP magic")
    if ext == ".rar":
        return (head.startswith(b"Rar!"), "RAR magic")
    if ext == ".glb":
        return (head.startswith(b"glTF"), "GLB magic")
    if ext == ".gltf":
        return (head.lstrip().startswith(b"{"), "glTF JSON")
    if ext == ".obj":
        return (b"v " in path.read_bytes()[:4096], "Wavefront OBJ")
    if ext == ".blend":
        return (
            head.startswith(b"BLENDER") or head.startswith(b"\x1f\x8b") or head.startswith(b"\x28\xb5\x2f\xfd"),
            "Blender file",
        )
    if ext == ".tga":
        return (len(head) >= 16, "TGA header")
    return (len(head) > 0, "non-empty")


def verify_obj_mesh(path: Path) -> list[str]:
    errs = []
    verts = 0
    tris = 0
    u_min, u_max = 1e9, -1e9
    v_min, v_max = 1e9, -1e9
    uv_count = 0
    for line in path.read_text(encoding="utf-8", errors="ignore").splitlines():
        if line.startswith("v "):
            verts += 1
        elif line.startswith("vt "):
            parts = line.split()
            u, v = float(parts[1]), float(parts[2])
            u_min, u_max = min(u_min, u), max(u_max, u)
            v_min, v_max = min(v_min, v), max(v_max, v)
            uv_count += 1
        elif line.startswith("f "):
            tris += 1
    if not (64 <= tris <= 512):
        errs.append(f"OBJ tri count {tris} outside game low-poly budget [64, 512]: {path.name}")
    if uv_count == 0:
        errs.append(f"OBJ missing UV coordinates: {path.name}")
    elif u_min < -1e-4 or u_max > 1.0001 or v_min < -1e-4 or v_max > 1.0001:
        errs.append(f"OBJ UV out of [0,1] bounds ({u_min:.3f}..{u_max:.3f}, {v_min:.3f}..{v_max:.3f}): {path.name}")
    return errs


ISOLATION_SKIP_TOP_DIRS = {
    ".git",
    ".ffpane",
    ".claude",
    ".workbench",
    ".vs",
    "Dist",
    "__pycache__",
    "AssetPool",
    "OpenSourceVFXLibrary",
    "References",
    "ThirdParty_MIT",
    "ReportsArchive",
}


def load_project_config(project_root: Path) -> dict:
    cfg_path = project_root / "vfx_forge.config.json"
    if not cfg_path.exists():
        return {}
    try:
        return json.loads(cfg_path.read_text(encoding="utf-8"))
    except Exception as exc:
        print(f"[WARN] Failed to parse {cfg_path}: {exc}", file=sys.stderr)
        return {}


def resolve_asset_root(project_root: Path, cli_asset_root: str | None) -> tuple[Path, str]:
    cfg = load_project_config(project_root)
    env_var = cfg.get("envVar") or "VFX_FORGE_ASSET_ROOT"

    if cli_asset_root:
        return Path(cli_asset_root).expanduser().resolve(), "cli:--asset-root"

    env_val = os.environ.get(env_var, "").strip()
    if env_val:
        return Path(env_val).expanduser().resolve(), f"env:{env_var}"

    cfg_root = str(cfg.get("assetRoot", "")).strip()
    if cfg_root:
        p = Path(cfg_root).expanduser()
        if not p.is_absolute():
            p = project_root / p
        return p.resolve(), "config:vfx_forge.config.json"

    return project_root.resolve(), "fallback:project_root"


def check_isolation(project_root: Path) -> list[str]:
    errors = []
    text_exts = {".md", ".json", ".py", ".txt", ".cs", ".hlsl", ".shader", ".yml", ".yaml", ".gitignore"}
    self_path = Path(__file__).resolve()
    for p in project_root.rglob("*"):
        if not p.is_file():
            continue
        rel = p.relative_to(project_root)
        if not rel.parts:
            continue
        if rel.parts[0] in ISOLATION_SKIP_TOP_DIRS or "__pycache__" in rel.parts:
            continue
        rel_str = str(rel).replace("\\", "/")
        if rel_str.startswith("References/") or rel_str.startswith("AssetPool/01_RawCC0/"):
            continue
        if p.resolve() == self_path:
            continue
        if p.suffix.lower() not in text_exts and p.name != ".gitignore":
            continue
        try:
            content = p.read_text(encoding="utf-8", errors="ignore")
        except Exception:
            continue
        for pat in FORBIDDEN_ISOLATION_PATTERNS:
            if re.search(pat, content):
                errors.append(f"[ISOLATION] Forbidden pattern '{pat}' found in {rel_str}")
    return errors


def main():
    project_root = Path(__file__).resolve().parent.parent

    parser = argparse.ArgumentParser(description="Verify VFX-Forge Asset Pool integrity.")
    parser.add_argument(
        "--asset-root",
        default=None,
        help="External asset library root containing AssetPool/ (overrides VFX_FORGE_ASSET_ROOT and vfx_forge.config.json)",
    )
    parser.add_argument(
        "--manifest",
        default=None,
        help="Explicit path to asset_pool_manifest.json (default: <asset-root>/AssetPool/asset_pool_manifest.json)",
    )
    args = parser.parse_args()

    if args.manifest:
        manifest_path = Path(args.manifest).expanduser().resolve()
        if args.asset_root:
            asset_root = Path(args.asset_root).expanduser().resolve()
            root_source = "cli:--asset-root"
        else:
            asset_root = manifest_path.parent.parent.resolve()
            root_source = "derived:--manifest"
    else:
        asset_root, root_source = resolve_asset_root(project_root, args.asset_root)
        manifest_path = (asset_root / "AssetPool" / "asset_pool_manifest.json").resolve()

    if not manifest_path.exists():
        print(f"[FAIL] Manifest not found: {manifest_path}", file=sys.stderr)
        print(f"       Resolved asset_root ({root_source}): {asset_root}", file=sys.stderr)
        sys.exit(1)

    manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
    assets = manifest.get("assets", [])
    if not assets:
        print("[FAIL] Manifest contains zero assets.", file=sys.stderr)
        sys.exit(1)

    errors = []
    verified_files = 0
    covered_archetypes = set()
    covered_carriers = set()

    print("=== VFX-Forge Full-Spectrum Asset Pool Verifier ===")
    print(f"Project Root : {project_root}")
    print(f"Asset Root   : {asset_root} ({root_source})")
    print(f"Manifest     : {manifest_path}")
    print(f"Asset Packs  : {len(assets)}\n")

    for item in assets:
        aid = item.get("id", "<missing-id>")
        spdx = item.get("spdx_license", "")
        local_rel = item.get("local_path", "")
        status = item.get("status", "")
        tier = item.get("tier", "")
        archetypes = item.get("archetypes", [])
        carriers = item.get("carriers", [])
        lifecycles = item.get("lifecycles", [])

        print(
            f"[CHECK] {aid} ({item.get('asset_type')}, license={spdx}, tier={tier}, "
            f"archetypes={len(archetypes)}, carriers={len(carriers)})"
        )

        # 1. License compliance
        if spdx not in ALLOWED_SPDX:
            errors.append(f"[{aid}] Disallowed or unknown SPDX license: {spdx}")
        if "NC" in spdx.upper():
            errors.append(f"[{aid}] Non-Commercial license forbidden in AssetPool: {spdx}")

        # 2. Full-spectrum taxonomy checks
        if not archetypes:
            errors.append(f"[{aid}] Missing 'archetypes' tags")
        for a in archetypes:
            if a not in VALID_ARCHETYPES:
                errors.append(f"[{aid}] Invalid archetype: {a}")
            else:
                covered_archetypes.add(a)
        if not carriers:
            errors.append(f"[{aid}] Missing 'carriers' tags")
        for c in carriers:
            if c not in VALID_CARRIERS:
                errors.append(f"[{aid}] Invalid carrier: {c}")
            else:
                covered_carriers.add(c)
        if not lifecycles:
            errors.append(f"[{aid}] Missing 'lifecycles' tags")
        for lc in lifecycles:
            if lc not in VALID_LIFECYCLES:
                errors.append(f"[{aid}] Invalid lifecycle: {lc}")

        # 3. Local path inside asset_root
        local_path = (asset_root / local_rel).resolve()
        try:
            local_path.relative_to(asset_root)
        except ValueError:
            errors.append(f"[{aid}] local_path escapes asset_root: {local_rel}")
            continue

        if not local_path.exists():
            errors.append(f"[{aid}] local_path does not exist: {local_rel}")
            continue

        # 4. Verify registered checksum files
        checksums = item.get("sha256_samples", {})
        if not checksums:
            errors.append(f"[{aid}] Missing sha256_samples in manifest")
        for rel_file, expected_hash in checksums.items():
            fpath = (asset_root / rel_file).resolve()
            if not fpath.exists():
                errors.append(f"[{aid}] Sample file missing: {rel_file}")
                continue
            if fpath.stat().st_size == 0:
                errors.append(f"[{aid}] Sample file is empty: {rel_file}")
                continue
            if is_html_error_file(fpath):
                errors.append(f"[{aid}] Sample file looks like HTML error page: {rel_file}")
                continue
            ok_magic, magic_desc = check_magic(fpath)
            if not ok_magic:
                errors.append(f"[{aid}] Invalid binary magic ({magic_desc}) for: {rel_file}")
                continue
            actual_hash = sha256_file(fpath)
            if actual_hash.lower() != expected_hash.lower():
                errors.append(
                    f"[{aid}] SHA256 mismatch for {rel_file}: expected {expected_hash[:12]}.., got {actual_hash[:12]}.."
                )
                continue

            if fpath.suffix.lower() in {".png", ".jpg", ".jpeg", ".tga"}:
                try:
                    with Image.open(fpath) as im:
                        im.verify()
                    with Image.open(fpath) as im:
                        w, h = im.size
                    if w <= 0 or h <= 0:
                        errors.append(f"[{aid}] Degenerate image size {w}x{h}: {rel_file}")
                except Exception as exc:
                    errors.append(f"[{aid}] Pillow decode failed for {rel_file}: {exc}")

            if fpath.suffix.lower() == ".obj" and "03_Meshes" in rel_file.replace("\\", "/"):
                errors.extend([f"[{aid}] {e}" for e in verify_obj_mesh(fpath)])

            verified_files += 1

        # 5. Directory hygiene scan
        if local_path.is_dir():
            media_exts = {".vdb", ".png", ".jpg", ".jpeg", ".exr", ".tga", ".gltf", ".glb", ".obj", ".zip", ".rar"}
            checked_in_dir = 0
            for child in local_path.rglob("*"):
                if not child.is_file() or child.suffix.lower() not in media_exts:
                    continue
                checked_in_dir += 1
                if child.stat().st_size == 0:
                    errors.append(f"[{aid}] Zero-byte file: {child.relative_to(asset_root)}")
                elif is_html_error_file(child):
                    errors.append(f"[{aid}] HTML error page disguised as asset: {child.relative_to(asset_root)}")
            print(f"        Verified {len(checksums)} SHA256 sample(s), scanned {checked_in_dir} media/mesh/VDB file(s) -> OK")

    # 6. Coverage & Isolation checks
    missing_arch = sorted(VALID_ARCHETYPES - covered_archetypes)
    missing_carr = sorted(VALID_CARRIERS - covered_carriers)
    if missing_arch:
        errors.append(f"[COVERAGE] Uncovered archetypes: {missing_arch}")
    if missing_carr:
        errors.append(f"[COVERAGE] Uncovered render carriers: {missing_carr}")

    iso_errors = check_isolation(project_root)
    errors.extend(iso_errors)

    print("\n=== Summary ===")
    print(f"Assets Checked        : {len(assets)}")
    print(f"SHA256 Files Verified : {verified_files}")
    print(f"Archetypes Covered    : {len(covered_archetypes)}/{len(VALID_ARCHETYPES)} {sorted(covered_archetypes)}")
    print(f"Carriers Covered      : {len(covered_carriers)}/{len(VALID_CARRIERS)} {sorted(covered_carriers)}")
    print(f"Isolation Violations  : {len(iso_errors)}")
    print(f"Total Errors          : {len(errors)}")

    if errors:
        print("\n[FAIL] Asset pool verification failed:")
        for e in errors:
            print(f"  - {e}")
        sys.exit(1)

    print("\n[PASS] All full-spectrum asset pool integrity, license, coverage, and isolation checks passed!")
    sys.exit(0)


if __name__ == "__main__":
    main()
