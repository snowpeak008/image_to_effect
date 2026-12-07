using System;
using UnityEngine;
using VFXForge.Core.Layer1;

namespace VFXForge.Core.Layer2
{
    public enum VfxModuleCategory
    {
        Anticipation_FlashCore = 0,
        Fluid_Volume_6Way = 1,
        Mesh_Erosion_Scroll = 2,
        Ribbon_Trail_Arc = 3,
        Ground_Decal_Overlay = 4,
        Debris_Embers_Swarm = 5
    }

    public enum VfxMassRole
    {
        Primary = 0,    // 60%~70% visual mass
        Secondary = 1,  // 20%~25% visual mass
        Accent = 2      // 10%~15% high-frequency scale cues
    }

    public enum VfxMountSlot
    {
        RootOrigin = 0,
        GroundSurface = 1,
        WeaponBlade = 2,
        MuzzlePoint = 3,
        ProjectileBody = 4,
        ImpactPoint = 5,
        CharacterCenter = 6
    }

    /// <summary>
    /// Declarative spatial anchor policy for a sub-effect module or runtime cue.
    /// Eliminates hardcoded ground/angle assumptions by binding transforms dynamically to runtime impact/spawn contexts.
    /// </summary>
    public enum VfxAnchorPolicy
    {
        /// <summary>Default: anchored at spawn origin, world upright (+Y).</summary>
        OriginWorldUp = 0,
        /// <summary>Flush with the hit surface (wall/slope/ground/ceiling): local +Y aligned to HitNormal, local XZ on surface.</summary>
        ImpactSurfaceAligned = 1,
        /// <summary>Outward volumetric burst (6-Way smoke / core flash) offset along HitNormal so it never clips into walls or drops to the floor.</summary>
        ImpactNormalBurst = 2,
        /// <summary>Outward hemisphere spray (sparks/embers/debris) aligned to normalize(HitNormal * 0.72 + Reflect(IncomingDir, HitNormal) * 0.28).</summary>
        ImpactReflectHemisphere = 3,
        /// <summary>Projectile body/trail traveling dynamically from OriginPoint to TargetPoint along travel axis.</summary>
        TravelAxisAligned = 4,
        /// <summary>Attached to an external character/weapon socket Transform.</summary>
        AttachSocket = 5
    }

    /// <summary>
    /// Declarative billboard orientation policy for volumetric cards, 6-Way flipbooks, and impact flashes.
    /// </summary>
    public enum VfxBillboardMode
    {
        /// <summary>Full camera-facing billboard with world +Y upright (best for ground explosions and radial flashes).</summary>
        CameraFacingWorldUp = 0,
        /// <summary>Cylindrical normal-axis-locked billboard: local +Y is 100% locked to HitNormal while facing camera around HitNormal.</summary>
        NormalAxisLocked = 1,
        /// <summary>Flush with the struck surface plane: Quad front face normal aligned strictly outward along HitNormal.</summary>
        SurfacePlaneAligned = 2
    }

    [Serializable]
    public class VfxSubEffectModule
    {
        public string moduleId = "mod_primary";
        public string displayName = "Primary Module";
        public VfxModuleCategory category = VfxModuleCategory.Fluid_Volume_6Way;
        public VfxCarrierType carrier = VfxCarrierType.Flipbook_6Way;
        public VfxMassRole massRole = VfxMassRole.Primary;
        public VfxStyleFamily styleFamily = VfxStyleFamily.DarkARPG_Realistic;

        [Header("Prefab & Spatial Mount")]
        public GameObject modulePrefab;
        public VfxMountSlot mountSlot = VfxMountSlot.RootOrigin;
        public VfxAnchorPolicy anchorPolicy = VfxAnchorPolicy.OriginWorldUp;
        public VfxBillboardMode billboardMode = VfxBillboardMode.CameraFacingWorldUp;
        [Range(0f, 1f)] public float flipbookOriginUvY = 0.5f;
        public float normalPivotBias = 0.04f;
        public float lateThermalUpdraft = 0.14f;
        public float normalOffset = 0.02f;
        public Vector3 localPositionOffset = Vector3.zero;
        public Vector3 localEulerOffset = Vector3.zero;
        public Vector3 baseScale = Vector3.one;
        [Min(0.05f)] public float nominalRadius = 1.0f;

        [Header("Timing & Lifecycle")]
        [Min(0f)] public float delaySeconds = 0.0f;
        [Min(0.05f)] public float durationSeconds = 1.2f;
        public bool participatesInLoop = false;
        public bool triggerOnlyOnImpact = false;

        [Header("Style Channel Binding")]
        public string styleChannelSlot = "Primary";
        public bool acceptsBoundedStyleOverride = true;
        public string exclusiveGroupTag = "";
    }
}
