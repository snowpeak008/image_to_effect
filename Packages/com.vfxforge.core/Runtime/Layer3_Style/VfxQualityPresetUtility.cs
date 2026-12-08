using System;
using VFXForge.Core.Layer1;

namespace VFXForge.Core.Layer3
{
    /// <summary>
    /// Per-archetype production budget reference (particle ceiling, triangle budget, draw batches,
    /// estimated max screen overdraw layers, and texture VRAM ceiling) for a given <see cref="VfxQualityPreset"/>
    /// and <see cref="VfxArchetype"/>.
    /// </summary>
    [Serializable]
    public struct VfxArchetypeBudgetReference
    {
        public VfxQualityPreset Preset;
        public VfxArchetype Archetype;
        public int MaxParticles;
        public int MaxTriangles;
        public int MaxBatches;
        public float MaxOverdrawLayers;
        public float MaxTextureVramMB;
    }

    /// <summary>
    /// Platform-specific performance budget redlines paired with each <see cref="VfxQualityPreset"/>.
    /// All presets strictly remain at or below Layer 7 global redlines (never relaxing safety ceilings).
    /// </summary>
    [Serializable]
    public struct VfxQualityBudgetRedline
    {
        public VfxQualityPreset preset;
        public VfxLodTier recommendedLodTier;
        public int maxTrianglesBurst;
        public int maxTrianglesCompact;
        public int maxActiveParticles;
        public int maxBatches;
        public float maxTextureVramMB;
        public float defaultParticleRateMultiplier;
        public bool allowDynamicLight;
        public bool allowDistortionPass;
        public bool allowDebris;
        public bool allowDecal;
    }

    /// <summary>
    /// One-stop factory that generates production-tuned <see cref="VfxParameterBlock"/> defaults
    /// and Layer 7 budget redlines for all 5 platform quality presets
    /// (<see cref="VfxQualityPreset.PC_Ultra"/> through <see cref="VfxQualityPreset.WebGL_Lite"/>).
    /// </summary>
    public static class VfxQualityPresetUtility
    {
        public static VfxQualityBudgetRedline GetBudgetRedline(VfxQualityPreset preset)
        {
            switch (preset)
            {
                case VfxQualityPreset.PC_Ultra:
                    return new VfxQualityBudgetRedline
                    {
                        preset = VfxQualityPreset.PC_Ultra,
                        recommendedLodTier = VfxLodTier.High,
                        maxTrianglesBurst = 2500,
                        maxTrianglesCompact = 800,
                        maxActiveParticles = 180,
                        maxBatches = 8,
                        maxTextureVramMB = 24.0f,
                        defaultParticleRateMultiplier = 1.25f,
                        allowDynamicLight = true,
                        allowDistortionPass = true,
                        allowDebris = true,
                        allowDecal = true
                    };

                case VfxQualityPreset.Console_High:
                    return new VfxQualityBudgetRedline
                    {
                        preset = VfxQualityPreset.Console_High,
                        recommendedLodTier = VfxLodTier.High,
                        maxTrianglesBurst = 2000,
                        maxTrianglesCompact = 700,
                        maxActiveParticles = 150,
                        maxBatches = 7,
                        maxTextureVramMB = 20.0f,
                        defaultParticleRateMultiplier = 1.0f,
                        allowDynamicLight = true,
                        allowDistortionPass = true,
                        allowDebris = true,
                        allowDecal = true
                    };

                case VfxQualityPreset.Mobile_Mid:
                    return new VfxQualityBudgetRedline
                    {
                        preset = VfxQualityPreset.Mobile_Mid,
                        recommendedLodTier = VfxLodTier.Medium,
                        maxTrianglesBurst = 1200,
                        maxTrianglesCompact = 500,
                        maxActiveParticles = 90,
                        maxBatches = 5,
                        maxTextureVramMB = 12.0f,
                        defaultParticleRateMultiplier = 0.75f,
                        allowDynamicLight = true,
                        allowDistortionPass = false,
                        allowDebris = true,
                        allowDecal = true
                    };

                case VfxQualityPreset.Mobile_Low:
                    return new VfxQualityBudgetRedline
                    {
                        preset = VfxQualityPreset.Mobile_Low,
                        recommendedLodTier = VfxLodTier.Low,
                        maxTrianglesBurst = 600,
                        maxTrianglesCompact = 300,
                        maxActiveParticles = 48,
                        maxBatches = 4,
                        maxTextureVramMB = 8.0f,
                        defaultParticleRateMultiplier = 0.45f,
                        allowDynamicLight = false,
                        allowDistortionPass = false,
                        allowDebris = false,
                        allowDecal = true
                    };

                case VfxQualityPreset.WebGL_Lite:
                    return new VfxQualityBudgetRedline
                    {
                        preset = VfxQualityPreset.WebGL_Lite,
                        recommendedLodTier = VfxLodTier.Low,
                        maxTrianglesBurst = 500,
                        maxTrianglesCompact = 250,
                        maxActiveParticles = 36,
                        maxBatches = 3,
                        maxTextureVramMB = 6.0f,
                        defaultParticleRateMultiplier = 0.35f,
                        allowDynamicLight = false,
                        allowDistortionPass = false,
                        allowDebris = false,
                        allowDecal = false
                    };

                default:
                    return GetBudgetRedline(VfxQualityPreset.Console_High);
            }
        }

        /// <summary>
        /// Builds a sparse <see cref="VfxParameterBlock"/> pre-configured with quality, LOD, lighting,
        /// distortion, debris, decal, and shader fidelity defaults for the requested platform tier.
        /// </summary>
        public static VfxParameterBlock CreateParameterBlock(VfxQualityPreset preset)
        {
            VfxQualityBudgetRedline redline = GetBudgetRedline(preset);
            VfxParameterBlock block = VfxParameterBlock.Empty
                .WithQualityPreset(redline.preset)
                .WithLodTier(redline.recommendedLodTier)
                .WithParticleRateMultiplier(redline.defaultParticleRateMultiplier)
                .WithDynamicLight(redline.allowDynamicLight)
                .WithDistortionPass(redline.allowDistortionPass)
                .WithDebris(redline.allowDebris)
                .WithDecal(redline.allowDecal);

            switch (redline.preset)
            {
                case VfxQualityPreset.PC_Ultra:
                    block = block
                        .WithLightingResponse(1.35f)
                        .WithAmbientGiStrength(0.65f)
                        .WithSoftParticleFade(0.45f)
                        .WithDistortionStrength(1.15f);
                    break;

                case VfxQualityPreset.Console_High:
                    block = block
                        .WithLightingResponse(1.2f)
                        .WithAmbientGiStrength(0.55f)
                        .WithSoftParticleFade(0.35f)
                        .WithDistortionStrength(1.0f);
                    break;

                case VfxQualityPreset.Mobile_Mid:
                    block = block
                        .WithLightingResponse(1.0f)
                        .WithAmbientGiStrength(0.50f)
                        .WithSoftParticleFade(0.25f)
                        .WithDistortionStrength(0.0f);
                    break;

                case VfxQualityPreset.Mobile_Low:
                    block = block
                        .WithLightingResponse(0.85f)
                        .WithAmbientGiStrength(0.45f)
                        .WithSoftParticleFade(0.15f)
                        .WithDistortionStrength(0.0f)
                        .WithCameraShake(false);
                    break;

                case VfxQualityPreset.WebGL_Lite:
                    block = block
                        .WithLightingResponse(0.75f)
                        .WithAmbientGiStrength(0.40f)
                        .WithSoftParticleFade(0.10f)
                        .WithDistortionStrength(0.0f)
                        .WithCameraShake(false);
                    break;
            }

            block.Sanitize();
            return block;
        }

        /// <summary>
        /// Returns production-tuned per-archetype particle, triangle, batch, screen overdraw, and texture VRAM
        /// reference budgets across all 5 quality presets x 6 VFX archetypes.
        /// Every entry remains strictly at or below <see cref="GetBudgetRedline"/> ceilings.
        /// </summary>
        public static VfxArchetypeBudgetReference GetArchetypeBudget(VfxQualityPreset preset, VfxArchetype archetype)
        {
            switch (archetype)
            {
                case VfxArchetype.Burst_Impact:
                    switch (preset)
                    {
                        case VfxQualityPreset.PC_Ultra:
                            return MakeArchetypeBudget(preset, archetype, 180, 2500, 8, 6.0f, 24.0f);
                        case VfxQualityPreset.Console_High:
                            return MakeArchetypeBudget(preset, archetype, 140, 2000, 7, 5.0f, 20.0f);
                        case VfxQualityPreset.Mobile_Mid:
                            return MakeArchetypeBudget(preset, archetype, 80, 1200, 5, 3.5f, 12.0f);
                        case VfxQualityPreset.Mobile_Low:
                            return MakeArchetypeBudget(preset, archetype, 44, 600, 4, 2.5f, 8.0f);
                        case VfxQualityPreset.WebGL_Lite:
                            return MakeArchetypeBudget(preset, archetype, 32, 500, 3, 2.0f, 6.0f);
                        default:
                            return GetArchetypeBudget(VfxQualityPreset.Console_High, archetype);
                    }

                case VfxArchetype.Slash_Trail:
                    switch (preset)
                    {
                        case VfxQualityPreset.PC_Ultra:
                            return MakeArchetypeBudget(preset, archetype, 80, 800, 5, 4.0f, 12.0f);
                        case VfxQualityPreset.Console_High:
                            return MakeArchetypeBudget(preset, archetype, 64, 700, 4, 3.5f, 10.0f);
                        case VfxQualityPreset.Mobile_Mid:
                            return MakeArchetypeBudget(preset, archetype, 40, 480, 3, 2.5f, 6.0f);
                        case VfxQualityPreset.Mobile_Low:
                            return MakeArchetypeBudget(preset, archetype, 24, 280, 3, 2.0f, 4.0f);
                        case VfxQualityPreset.WebGL_Lite:
                            return MakeArchetypeBudget(preset, archetype, 18, 220, 2, 1.5f, 3.0f);
                        default:
                            return GetArchetypeBudget(VfxQualityPreset.Console_High, archetype);
                    }

                case VfxArchetype.Projectile_Beam:
                    switch (preset)
                    {
                        case VfxQualityPreset.PC_Ultra:
                            return MakeArchetypeBudget(preset, archetype, 120, 800, 6, 4.5f, 14.0f);
                        case VfxQualityPreset.Console_High:
                            return MakeArchetypeBudget(preset, archetype, 96, 700, 5, 4.0f, 12.0f);
                        case VfxQualityPreset.Mobile_Mid:
                            return MakeArchetypeBudget(preset, archetype, 56, 480, 4, 3.0f, 8.0f);
                        case VfxQualityPreset.Mobile_Low:
                            return MakeArchetypeBudget(preset, archetype, 32, 280, 3, 2.0f, 5.0f);
                        case VfxQualityPreset.WebGL_Lite:
                            return MakeArchetypeBudget(preset, archetype, 24, 240, 3, 1.8f, 4.0f);
                        default:
                            return GetArchetypeBudget(VfxQualityPreset.Console_High, archetype);
                    }

                case VfxArchetype.Zone_Shield_Aura:
                    switch (preset)
                    {
                        case VfxQualityPreset.PC_Ultra:
                            return MakeArchetypeBudget(preset, archetype, 110, 800, 6, 5.0f, 16.0f);
                        case VfxQualityPreset.Console_High:
                            return MakeArchetypeBudget(preset, archetype, 90, 700, 5, 4.0f, 14.0f);
                        case VfxQualityPreset.Mobile_Mid:
                            return MakeArchetypeBudget(preset, archetype, 52, 500, 4, 3.0f, 9.0f);
                        case VfxQualityPreset.Mobile_Low:
                            return MakeArchetypeBudget(preset, archetype, 30, 300, 3, 2.0f, 6.0f);
                        case VfxQualityPreset.WebGL_Lite:
                            return MakeArchetypeBudget(preset, archetype, 20, 240, 2, 1.5f, 4.0f);
                        default:
                            return GetArchetypeBudget(VfxQualityPreset.Console_High, archetype);
                    }

                case VfxArchetype.Continuous_Fluid_Env:
                    switch (preset)
                    {
                        case VfxQualityPreset.PC_Ultra:
                            return MakeArchetypeBudget(preset, archetype, 160, 2400, 7, 5.5f, 22.0f);
                        case VfxQualityPreset.Console_High:
                            return MakeArchetypeBudget(preset, archetype, 128, 1800, 6, 4.5f, 18.0f);
                        case VfxQualityPreset.Mobile_Mid:
                            return MakeArchetypeBudget(preset, archetype, 72, 1100, 5, 3.0f, 11.0f);
                        case VfxQualityPreset.Mobile_Low:
                            return MakeArchetypeBudget(preset, archetype, 40, 550, 4, 2.2f, 7.0f);
                        case VfxQualityPreset.WebGL_Lite:
                            return MakeArchetypeBudget(preset, archetype, 28, 450, 3, 1.8f, 5.0f);
                        default:
                            return GetArchetypeBudget(VfxQualityPreset.Console_High, archetype);
                    }

                case VfxArchetype.Status_Interaction:
                default:
                    switch (preset)
                    {
                        case VfxQualityPreset.PC_Ultra:
                            return MakeArchetypeBudget(preset, archetype, 72, 640, 5, 3.5f, 10.0f);
                        case VfxQualityPreset.Console_High:
                            return MakeArchetypeBudget(preset, archetype, 56, 560, 4, 3.0f, 8.0f);
                        case VfxQualityPreset.Mobile_Mid:
                            return MakeArchetypeBudget(preset, archetype, 36, 400, 3, 2.2f, 6.0f);
                        case VfxQualityPreset.Mobile_Low:
                            return MakeArchetypeBudget(preset, archetype, 20, 240, 2, 1.6f, 4.0f);
                        case VfxQualityPreset.WebGL_Lite:
                            return MakeArchetypeBudget(preset, archetype, 16, 200, 2, 1.2f, 3.0f);
                        default:
                            return GetArchetypeBudget(VfxQualityPreset.Console_High, archetype);
                    }
            }
        }

        /// <summary>
        /// Returns all 6 archetype budget references for the given quality preset in canonical enum order.
        /// </summary>
        public static VfxArchetypeBudgetReference[] GetAllArchetypeBudgets(VfxQualityPreset preset)
        {
            return new[]
            {
                GetArchetypeBudget(preset, VfxArchetype.Burst_Impact),
                GetArchetypeBudget(preset, VfxArchetype.Slash_Trail),
                GetArchetypeBudget(preset, VfxArchetype.Projectile_Beam),
                GetArchetypeBudget(preset, VfxArchetype.Zone_Shield_Aura),
                GetArchetypeBudget(preset, VfxArchetype.Continuous_Fluid_Env),
                GetArchetypeBudget(preset, VfxArchetype.Status_Interaction)
            };
        }

        private static VfxArchetypeBudgetReference MakeArchetypeBudget(
            VfxQualityPreset preset,
            VfxArchetype archetype,
            int maxParticles,
            int maxTriangles,
            int maxBatches,
            float maxOverdrawLayers,
            float maxTextureVramMB)
        {
            return new VfxArchetypeBudgetReference
            {
                Preset = preset,
                Archetype = archetype,
                MaxParticles = maxParticles,
                MaxTriangles = maxTriangles,
                MaxBatches = maxBatches,
                MaxOverdrawLayers = maxOverdrawLayers,
                MaxTextureVramMB = maxTextureVramMB
            };
        }

        /// <summary>
        /// Applies a quality preset's defaults onto an existing <see cref="VfxParameterBlock"/>
        /// without erasing unrelated spatial, timing, color, or gameplay overrides.
        /// </summary>
        public static void ApplyPresetTo(ref VfxParameterBlock target, VfxQualityPreset preset)
        {
            VfxParameterBlock presetBlock = CreateParameterBlock(preset);
            target.ApplyFrom(in presetBlock);
        }
    }
}
