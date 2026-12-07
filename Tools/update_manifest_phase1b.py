#!/usr/bin/env python3
"""
VFX-Forge Phase 1B Manifest Updater
Appends/updates Phase 1B baked 6-Way flipbooks, decimated debris rocks,
multi-archetype textures, and 2K scorched crater decals in AssetPool/asset_pool_manifest.json
with exact SHA256 hashes and updates raw source gate1_status fields.
"""

import datetime
import hashlib
import json
from pathlib import Path


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest()


def dir_size_mb(path: Path) -> float:
    total = sum(p.stat().st_size for p in path.rglob("*") if p.is_file())
    return round(total / (1024 * 1024), 2)


def main():
    forge_root = Path(__file__).resolve().parent.parent
    manifest_path = forge_root / "AssetPool" / "asset_pool_manifest.json"
    manifest = json.loads(manifest_path.read_text(encoding="utf-8"))

    # Update gate1_status on Phase 1A raw sources that have now been processed in Phase 1B
    raw_status_updates = {
        "jangafx_ground_explosion_vdb": "baked_phase1b_ready_for_gate1_eye",
        "jangafx_gasoline_explosion_vdb": "baked_phase1b_ready_for_gate1_eye",
        "polyhaven_rock_models_cc0": "decimated_phase1b_ready_for_gate1_eye",
    }
    for item in manifest.get("assets", []):
        if item.get("id") in raw_status_updates:
            item["gate1_status"] = raw_status_updates[item["id"]]

    # Build Phase 1B production asset pack entries
    new_entries = []

    # 1 & 2. Two 2K 64-frame 6-Way + Fire/Alpha + Temp + MV Flipbook Packs
    fb_specs = [
        (
            "vfxforge_embergen_ground_exp_6way",
            "EmberGen GroundExplosionVDB 2K 8x8 (64f) 6-Way + Blackbody Fire + Temp + MV Flipbook",
            "AssetPool/02_Flipbooks_6Way/embergen_ground_exp",
            "embergen_ground_exp",
            ["Burst_Impact"],
        ),
        (
            "vfxforge_embergen_gasoline_exp_6way",
            "EmberGen GasolineExplosion01 2K 8x8 (64f) 6-Way + Native Temp Fire + Temp + MV Flipbook",
            "AssetPool/02_Flipbooks_6Way/embergen_gasoline_exp",
            "embergen_gasoline_exp",
            ["Burst_Impact", "Continuous_Fluid_Env"],
        ),
    ]
    for aid, name, rel_dir, prefix, archs in fb_specs:
        pdir = forge_root / rel_dir
        meta = json.loads((pdir / "metadata.json").read_text(encoding="utf-8"))
        file_list = [
            f"{rel_dir}/{prefix}_6way_rlt.png",
            f"{rel_dir}/{prefix}_6way_bbf.png",
            f"{rel_dir}/{prefix}_fire_alpha.png",
            f"{rel_dir}/{prefix}_temp.png",
            f"{rel_dir}/{prefix}_mv.png",
        ]
        hashes = {rf: sha256_file(forge_root / rf) for rf in file_list}
        new_entries.append(
            {
                "id": aid,
                "name": name,
                "source_url": "internal://Tools/bake_vdb_6way.py",
                "spdx_license": "CC0-1.0",
                "asset_type": "flipbook_6way_pack",
                "local_path": rel_dir,
                "extracted_size_mb": dir_size_mb(pdir),
                "tier": "S",
                "status": "verified_production_ready",
                "gate1_status": "gate1_preview_generated",
                "archetypes": archs,
                "carriers": ["Flipbook_6Way"],
                "lifecycles": ["OneShot"],
                "technical_meta": {
                    "atlas_resolution": "2048x2048",
                    "grid": "8x8 (64f)",
                    "tile_resolution": "256x256",
                    "camera_pitch_deg": meta["camera_pitch_deg"],
                    "margins_fraction": meta["margins_fraction"],
                    "border_clipping_max_alpha": meta["border_clipping_max_alpha"],
                    "border_clipping_zero": meta["border_clipping_zero"],
                    "active_frame_ratio": meta["active_frame_ratio"],
                    "mv_scale_px": meta["mv_scale_px"],
                    "mv_scale_uv": meta["mv_scale_uv"],
                    "bake_duration_sec": meta["bake_duration_sec"],
                    "gate1_preview_video": f"Reports/gate1_seed_assets/gate1_{prefix}_relight_20fps.mp4",
                },
                "sha256_samples": hashes,
            }
        )

    # 3. 4 Decimated Debris Rock Low-Poly OBJs
    debris_rel = "AssetPool/03_Meshes/debris"
    debris_dir = forge_root / debris_rel
    debris_meta = json.loads((debris_dir / "debris_metadata.json").read_text(encoding="utf-8"))
    debris_hashes = {
        f"{debris_rel}/{m['file']}": sha256_file(debris_dir / m["file"]) for m in debris_meta["meshes"]
    }
    new_entries.append(
        {
            "id": "vfxforge_debris_rocks_cc0",
            "name": "VFX-Forge Decimated CC0 Basalt Debris Rock Low-Poly Pack (4 OBJs, 165-210 tris)",
            "source_url": "internal://Tools/decimate_debris_rocks.py",
            "spdx_license": "CC0-1.0",
            "asset_type": "vfx_debris_mesh_pack",
            "local_path": debris_rel,
            "extracted_size_mb": dir_size_mb(debris_dir),
            "tier": "S",
            "status": "verified_production_ready",
            "gate1_status": "gate1_preview_generated",
            "archetypes": ["Burst_Impact", "Status_Interaction"],
            "carriers": ["Decal_Particle_Swarm", "Mesh_Erosion_Scroll"],
            "lifecycles": ["OneShot"],
            "technical_meta": debris_meta,
            "sha256_samples": debris_hashes,
        }
    )

    # 4. 3-Layer Gothic/Arcane Magic Circle Pack
    mc_rel = "AssetPool/04_Textures/magic_circle"
    mc_dir = forge_root / mc_rel
    mc_files = [
        f"{mc_rel}/vfx_circle_outer_runes_2k.png",
        f"{mc_rel}/vfx_circle_inner_sigil_2k.png",
        f"{mc_rel}/vfx_circle_energy_erosion_1k.png",
    ]
    new_entries.append(
        {
            "id": "vfxforge_magic_circle_3layer_cc0",
            "name": "VFX-Forge 3-Layer Counter-Rotating Gothic/Arcane Magic Circle Texture Pack (2K/1K)",
            "source_url": "internal://Tools/generate_phase1b_textures_decals.py",
            "spdx_license": "CC0-1.0",
            "asset_type": "vfx_magic_circle_pack",
            "local_path": mc_rel,
            "extracted_size_mb": dir_size_mb(mc_dir),
            "tier": "S",
            "status": "verified_production_ready",
            "gate1_status": "gate1_preview_generated",
            "archetypes": ["Zone_Shield_Aura", "Status_Interaction"],
            "carriers": ["Mesh_Erosion_Scroll", "Decal_Particle_Swarm"],
            "lifecycles": ["Start_Loop_End", "OneShot"],
            "technical_meta": {
                "layer_count": 3,
                "outer_runes": "2048x2048 RGBA",
                "inner_sigil": "2048x2048 RGBA",
                "energy_erosion": "1024x1024 L (seamless polar swirl)",
            },
            "sha256_samples": {rf: sha256_file(forge_root / rf) for rf in mc_files},
        }
    )

    # 5. Archetype Lightning 4x1 + Dual-Layer Slash Erosion
    arch_rel = "AssetPool/04_Textures/archetypes"
    arch_dir = forge_root / arch_rel
    arch_files = [
        f"{arch_rel}/vfx_lightning_strip_4x1_1k.png",
        f"{arch_rel}/vfx_slash_gradient_erosion_1k.png",
    ]
    new_entries.append(
        {
            "id": "vfxforge_archetype_lightning_slash_cc0",
            "name": "VFX-Forge Archetype Texture Pack (4x1 Branching Lightning Strip + Dual-Layer Action Slash Erosion)",
            "source_url": "internal://Tools/generate_phase1b_textures_decals.py",
            "spdx_license": "CC0-1.0",
            "asset_type": "vfx_archetype_texture_pack",
            "local_path": arch_rel,
            "extracted_size_mb": dir_size_mb(arch_dir),
            "tier": "S",
            "status": "verified_production_ready",
            "gate1_status": "gate1_preview_generated",
            "archetypes": ["Slash_Trail", "Projectile_Beam", "Burst_Impact"],
            "carriers": ["Ribbon_Beam_Trail", "Mesh_Erosion_Scroll"],
            "lifecycles": ["OneShot", "Cast_Travel_Impact", "Start_Loop_End"],
            "technical_meta": {
                "lightning_strip": "1024x1024 L (4 isolated horizontal plasma arc strips)",
                "slash_erosion": "1024x1024 RGBA (R=BladeCore, G=TrailingWake, B=ErosionNoise, A=Mask)",
            },
            "sha256_samples": {rf: sha256_file(forge_root / rf) for rf in arch_files},
        }
    )

    # 6. 2K Organic Scorched Crater Decal PBR Set
    dec_rel = "AssetPool/05_Decals"
    dec_dir = forge_root / dec_rel
    dec_files = [
        f"{dec_rel}/vfx_decal_crater_albedo_alpha_2k.png",
        f"{dec_rel}/vfx_decal_crater_emissive_2k.png",
        f"{dec_rel}/vfx_decal_crater_normal_2k.png",
    ]
    new_entries.append(
        {
            "id": "vfxforge_crater_decal_2k_cc0",
            "name": "VFX-Forge 2K Organic Scorched Crater & Molten Magma Fissure Decal PBR Set",
            "source_url": "internal://Tools/generate_phase1b_textures_decals.py",
            "spdx_license": "CC0-1.0",
            "asset_type": "vfx_decal_pbr_pack",
            "local_path": dec_rel,
            "extracted_size_mb": dir_size_mb(dec_dir),
            "tier": "S",
            "status": "verified_production_ready",
            "gate1_status": "gate1_preview_generated",
            "archetypes": ["Burst_Impact", "Zone_Shield_Aura", "Status_Interaction"],
            "carriers": ["Decal_Particle_Swarm"],
            "lifecycles": ["OneShot", "Start_Loop_End"],
            "technical_meta": {
                "resolution": "2048x2048",
                "source_cc0_maps": ["AmbientCG Lava004_2K", "Poly Haven burned_ground_01_2k"],
                "border_max_alpha": 0.0,
                "maps": ["Albedo+OrganicAlpha RGBA", "MoltenEmissive RGB", "OpenGLNormal RGB"],
            },
            "sha256_samples": {rf: sha256_file(forge_root / rf) for rf in dec_files},
        }
    )

    # Upsert entries by id (idempotent)
    existing = manifest.get("assets", [])
    new_ids = {e["id"] for e in new_entries}
    filtered = [a for a in existing if a.get("id") not in new_ids]
    filtered.extend(new_entries)
    manifest["assets"] = filtered
    manifest["generated_at_utc"] = datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")

    manifest_path.write_text(json.dumps(manifest, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(f"[OK] Updated {manifest_path} -> total asset packs: {len(filtered)}")


if __name__ == "__main__":
    main()
