using System;

namespace VFXForge.Core.Layer3
{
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
