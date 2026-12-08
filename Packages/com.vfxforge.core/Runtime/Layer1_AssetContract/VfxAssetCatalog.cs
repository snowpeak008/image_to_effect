using System;
using System.Collections.Generic;
using UnityEngine;

namespace VFXForge.Core.Layer1
{
    /// <summary>
    /// Six core game VFX archetypes defined in ARCHITECTURE_8LAYER_SPEC v2.0.
    /// </summary>
    public enum VfxArchetype
    {
        Burst_Impact = 0,
        Slash_Trail = 1,
        Projectile_Beam = 2,
        Zone_Shield_Aura = 3,
        Continuous_Fluid_Env = 4,
        Status_Interaction = 5
    }

    /// <summary>
    /// Three universal lifecycle state machines.
    /// </summary>
    public enum VfxLifecycleMode
    {
        OneShot = 0,
        StartLoopEnd = 1,
        CastTravelImpact = 2
    }

    /// <summary>
    /// Four core URP 17 render carriers.
    /// </summary>
    public enum VfxCarrierType
    {
        Flipbook_6Way = 0,
        Mesh_Erosion_Scroll = 1,
        Ribbon_Beam_Trail = 2,
        Decal_Particle_Swarm = 3
    }

    /// <summary>
    /// Layer 1 asset quality admission tier.
    /// </summary>
    public enum VfxQualityTier
    {
        S = 0,
        A = 1,
        B = 2,
        Reject = 3
    }

    /// <summary>
    /// Art style family boundary for Layer 3 bounded parameterization.
    /// Cross-family swaps are strictly prohibited.
    /// </summary>
    public enum VfxStyleFamily
    {
        DarkARPG_Realistic = 0,
        Stylized_Painted = 1,
        SciFi_HardSurface = 2,
        Anime_Cel = 3,
        OceanSurvival = 4
    }

    [Serializable]
    public class VfxAssetEntry
    {
        public string assetId;
        public string displayName;
        public string spdxLicense = "MIT";
        public string relativePath;
        public VfxQualityTier tier = VfxQualityTier.A;
        public VfxStyleFamily styleFamily = VfxStyleFamily.DarkARPG_Realistic;
        public List<VfxArchetype> archetypes = new List<VfxArchetype>();
        public List<VfxCarrierType> carriers = new List<VfxCarrierType>();
        public List<VfxLifecycleMode> lifecycles = new List<VfxLifecycleMode>();
        public int triangleCount;
        public Vector2Int textureResolution;
        public string gate1Status = "Pending";
        public UnityEngine.Object assetReference;
    }

    [CreateAssetMenu(fileName = "VfxAssetCatalog", menuName = "VFX-Forge/Layer 1/Asset Catalog")]
    public class VfxAssetCatalog : ScriptableObject
    {
        public string catalogVersion = "2.0.0";
        public string manifestRelativePath = "../AssetPool/asset_pool_manifest.json";
        public List<VfxAssetEntry> entries = new List<VfxAssetEntry>();

        public VfxAssetEntry FindById(string assetId)
        {
            if (string.IsNullOrEmpty(assetId)) return null;
            for (int i = 0; i < entries.Count; i++)
            {
                if (string.Equals(entries[i].assetId, assetId, StringComparison.OrdinalIgnoreCase))
                {
                    return entries[i];
                }
            }
            return null;
        }

        public List<VfxAssetEntry> Query(VfxArchetype archetype, VfxCarrierType? carrier = null, VfxQualityTier maxTier = VfxQualityTier.B)
        {
            var results = new List<VfxAssetEntry>();
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry == null || entry.tier == VfxQualityTier.Reject || entry.tier > maxTier)
                {
                    continue;
                }
                if (entry.archetypes != null && !entry.archetypes.Contains(archetype))
                {
                    continue;
                }
                if (carrier.HasValue && (entry.carriers == null || !entry.carriers.Contains(carrier.Value)))
                {
                    continue;
                }
                results.Add(entry);
            }
            return results;
        }
    }
}
