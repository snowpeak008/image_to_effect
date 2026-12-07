namespace VFXForge.Core.Layer3
{
    /// <summary>
    /// Strongly-typed parameter identifier constants for VFX-Forge v2.0 runtime parameterization (8 domains, 64 parameters).
    /// Eliminates magic string typos across gameplay scripts, Editor inspectors, JSON schemas, MCP tools, and AI assistants.
    /// </summary>
    public static class VfxParamId
    {
        // 1. Spatial & Surface (12)
        public const string UniformScale = "spatial.uniformScale";
        public const string AoeRadiusMeters = "spatial.aoeRadiusMeters";
        public const string BeamLengthMeters = "spatial.beamLengthMeters";
        public const string ArcAngleDegrees = "spatial.arcAngleDegrees";
        public const string HeightScale = "spatial.heightScale";
        public const string YawOffsetDegrees = "spatial.yawOffsetDegrees";
        public const string PitchOffsetDegrees = "spatial.pitchOffsetDegrees";
        public const string RollOffsetDegrees = "spatial.rollOffsetDegrees";
        public const string SurfaceOffsetMeters = "spatial.surfaceOffsetMeters";
        public const string FlipbookOriginUvY = "spatial.flipbookOriginUvY";
        public const string BillboardMode = "spatial.billboardMode";
        public const string SurfaceKind = "spatial.surfaceKind";

        // 2. Timing & Choreography (10)
        public const string TempoScale = "timing.tempoScale";
        public const string StartDelaySeconds = "timing.startDelaySeconds";
        public const string StartDuration = "timing.startDuration";
        public const string LoopDuration = "timing.loopDuration";
        public const string EndDuration = "timing.endDuration";
        public const string CastDuration = "timing.castDuration";
        public const string TravelSpeedMetersPerSec = "timing.travelSpeedMetersPerSec";
        public const string ImpactDelaySeconds = "timing.impactDelaySeconds";
        public const string FadeInRatio = "timing.fadeInRatio";
        public const string DeterministicSeed = "timing.deterministicSeed";

        // 3. Visual & Color Grading (10)
        public const string PrimaryColorHdr = "visual.primaryColorHdr";
        public const string SecondaryColorHdr = "visual.secondaryColorHdr";
        public const string TertiaryAccentColorHdr = "visual.tertiaryAccentColorHdr";
        public const string SmokeAlbedoTint = "visual.smokeAlbedoTint";
        public const string SmokeShadowTint = "visual.smokeShadowTint";
        public const string EmissionGain = "visual.emissionGain";
        public const string AlphaScale = "visual.alphaScale";
        public const string HueShiftDegrees = "visual.hueShiftDegrees";
        public const string SaturationScale = "visual.saturationScale";
        public const string ContrastGamma = "visual.contrastGamma";

        // 4. Shader & Material Stylization (10)
        public const string ErosionSharpness = "shader.erosionSharpness";
        public const string ErosionSoftness = "shader.erosionSoftness";
        public const string DistortionStrength = "shader.distortionStrength";
        public const string LightingResponse = "shader.lightingResponse";
        public const string AmbientGiStrength = "shader.ambientGiStrength";
        public const string SoftParticleFade = "shader.softParticleFade";
        public const string FresnelPower = "shader.fresnelPower";
        public const string FlowScrollSpeedU = "shader.flowScrollSpeedU";
        public const string FlowScrollSpeedV = "shader.flowScrollSpeedV";
        public const string NoiseTilingScale = "shader.noiseTilingScale";

        // 5. Physics & Kinematics (6)
        public const string GravityMultiplier = "physics.gravityMultiplier";
        public const string AirDrag = "physics.airDrag";
        public const string BurstInitialSpeed = "physics.burstInitialSpeed";
        public const string AngularSpinSpeed = "physics.angularSpinSpeed";
        public const string BounceElasticity = "physics.bounceElasticity";
        public const string TurbulenceStrength = "physics.turbulenceStrength";

        // 6. Lighting & Post-FX Feedback (6)
        public const string EnableDynamicLight = "feedback.enableDynamicLight";
        public const string LightIntensityScale = "feedback.lightIntensityScale";
        public const string LightRangeScale = "feedback.lightRangeScale";
        public const string EnableCameraShake = "feedback.enableCameraShake";
        public const string CameraShakeAmplitude = "feedback.cameraShakeAmplitude";
        public const string CameraShakeDuration = "feedback.cameraShakeDuration";

        // 7. Platform Quality & LOD (6)
        public const string QualityPreset = "quality.qualityPreset";
        public const string LodTier = "quality.lodTier";
        public const string ParticleRateMultiplier = "quality.particleRateMultiplier";
        public const string EnableDistortionPass = "quality.enableDistortionPass";
        public const string EnableDebris = "quality.enableDebris";
        public const string EnableDecal = "quality.enableDecal";

        // 8. Gameplay & Audio Hooks (4)
        public const string DecalLifetimeSeconds = "gameplay.decalLifetimeSeconds";
        public const string HitStopMs = "gameplay.hitStopMs";
        public const string SfxCueId = "gameplay.sfxCueId";
        public const string DamageRadiusSyncRatio = "gameplay.damageRadiusSyncRatio";
    }
}
