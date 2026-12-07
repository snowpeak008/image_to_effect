using System;
using System.Collections.Generic;
using UnityEngine;
using VFXForge.Core.Layer2;

namespace VFXForge.Core.Layer3
{
    /// <summary>
    /// Backward-compatible v1.0 64-bit bitmask identifying the original 39 overridden fields inside <see cref="VfxParameterBlock"/>.
    /// For full v2.0 64-parameter coverage (and future 128-parameter headroom), use <see cref="VfxParamBit"/> and <see cref="VfxParameterMask128"/>.
    /// </summary>
    [Flags]
    public enum VfxParameterMask : ulong
    {
        None = 0UL,

        // 1. Spatial & Geometry (v1.0 bits 0..9)
        UniformScale = 1UL << 0,
        AoeRadiusMeters = 1UL << 1,
        BeamLengthMeters = 1UL << 2,
        ArcAngleDegrees = 1UL << 3,
        YawOffsetDegrees = 1UL << 4,
        PitchOffsetDegrees = 1UL << 5,
        SurfaceOffsetMeters = 1UL << 6,
        FlipbookOriginUvY = 1UL << 7,
        BillboardMode = 1UL << 8,
        SurfaceKind = 1UL << 9,

        // 2. Timing & Director (v1.0 bits 10..17)
        TempoScale = 1UL << 10,
        StartDuration = 1UL << 11,
        LoopDuration = 1UL << 12,
        EndDuration = 1UL << 13,
        CastDuration = 1UL << 14,
        TravelSpeedMetersPerSec = 1UL << 15,
        ImpactDelaySeconds = 1UL << 16,
        DeterministicSeed = 1UL << 17,

        // 3. Visual & Shader Overrides (v1.0 bits 18..26)
        PrimaryColorHdr = 1UL << 18,
        SecondaryColorHdr = 1UL << 19,
        SmokeAlbedoTint = 1UL << 20,
        EmissionGain = 1UL << 21,
        AlphaScale = 1UL << 22,
        ErosionSharpness = 1UL << 23,
        DistortionStrength = 1UL << 24,
        LightingResponse = 1UL << 25,
        SoftParticleFade = 1UL << 26,

        // 4. Lighting & Camera Feedback (v1.0 bits 27..32)
        EnableDynamicLight = 1UL << 27,
        LightIntensityScale = 1UL << 28,
        LightRangeScale = 1UL << 29,
        EnableCameraShake = 1UL << 30,
        CameraShakeAmplitude = 1UL << 31,
        CameraShakeDuration = 1UL << 32,

        // 5. Quality & Feature Toggles (v1.0 bits 33..38)
        LodTier = 1UL << 33,
        ParticleRateMultiplier = 1UL << 34,
        EnableDistortionPass = 1UL << 35,
        EnableDebris = 1UL << 36,
        EnableDecal = 1UL << 37,
        DecalLifetimeSeconds = 1UL << 38,

        All = (1UL << 39) - 1UL
    }

    /// <summary>
    /// 128-bit bit index enum covering all 64 VFX-Forge v2.0 standard parameters with zero ambiguity.
    /// Bits 0..38 reside in _overrideMaskLo (1:1 aligned with v1.0 <see cref="VfxParameterMask"/>);
    /// Bits 64..88 reside in _overrideMaskHi (all 25 new v2.0 parameters across the 8 domains).
    /// </summary>
    public enum VfxParamBit : int
    {
        None = -1,

        // Lo word (bits 0..38) - 1:1 aligned with legacy VfxParameterMask
        UniformScale = 0,
        AoeRadiusMeters = 1,
        BeamLengthMeters = 2,
        ArcAngleDegrees = 3,
        YawOffsetDegrees = 4,
        PitchOffsetDegrees = 5,
        SurfaceOffsetMeters = 6,
        FlipbookOriginUvY = 7,
        BillboardMode = 8,
        SurfaceKind = 9,

        TempoScale = 10,
        StartDuration = 11,
        LoopDuration = 12,
        EndDuration = 13,
        CastDuration = 14,
        TravelSpeedMetersPerSec = 15,
        ImpactDelaySeconds = 16,
        DeterministicSeed = 17,

        PrimaryColorHdr = 18,
        SecondaryColorHdr = 19,
        SmokeAlbedoTint = 20,
        EmissionGain = 21,
        AlphaScale = 22,
        ErosionSharpness = 23,
        DistortionStrength = 24,
        LightingResponse = 25,
        SoftParticleFade = 26,

        EnableDynamicLight = 27,
        LightIntensityScale = 28,
        LightRangeScale = 29,
        EnableCameraShake = 30,
        CameraShakeAmplitude = 31,
        CameraShakeDuration = 32,

        LodTier = 33,
        ParticleRateMultiplier = 34,
        EnableDistortionPass = 35,
        EnableDebris = 36,
        EnableDecal = 37,
        DecalLifetimeSeconds = 38,

        // Hi word (bits 64..88) - 25 new v2.0 parameters
        HeightScale = 64,
        RollOffsetDegrees = 65,

        StartDelaySeconds = 66,
        FadeInRatio = 67,

        TertiaryAccentColorHdr = 68,
        SmokeShadowTint = 69,
        HueShiftDegrees = 70,
        SaturationScale = 71,
        ContrastGamma = 72,

        ErosionSoftness = 73,
        AmbientGiStrength = 74,
        FresnelPower = 75,
        FlowScrollSpeedU = 76,
        FlowScrollSpeedV = 77,
        NoiseTilingScale = 78,

        GravityMultiplier = 79,
        AirDrag = 80,
        BurstInitialSpeed = 81,
        AngularSpinSpeed = 82,
        BounceElasticity = 83,
        TurbulenceStrength = 84,

        QualityPreset = 85,

        HitStopMs = 86,
        SfxCueId = 87,
        DamageRadiusSyncRatio = 88
    }

    /// <summary>
    /// Zero-GC 128-bit sparse override bitmask backed by two Unity-serializable <c>ulong</c> words.
    /// </summary>
    [Serializable]
    public struct VfxParameterMask128 : IEquatable<VfxParameterMask128>
    {
        public ulong lo;
        public ulong hi;

        public static VfxParameterMask128 None => default;
        public static VfxParameterMask128 All64 => new VfxParameterMask128((1UL << 39) - 1UL, (1UL << 25) - 1UL);

        public VfxParameterMask128(ulong lo, ulong hi)
        {
            this.lo = lo;
            this.hi = hi;
        }

        public readonly bool IsEmpty => lo == 0UL && hi == 0UL;

        public readonly int PopCount => CountBits(lo) + CountBits(hi);

        public readonly bool HasBit(VfxParamBit bit)
        {
            int idx = (int)bit;
            if (idx < 0 || idx >= 128) return false;
            return idx < 64
                ? (lo & (1UL << idx)) != 0UL
                : (hi & (1UL << (idx - 64))) != 0UL;
        }

        public void SetBit(VfxParamBit bit)
        {
            int idx = (int)bit;
            if (idx < 0 || idx >= 128) return;
            if (idx < 64) lo |= 1UL << idx;
            else hi |= 1UL << (idx - 64);
        }

        public void ClearBit(VfxParamBit bit)
        {
            int idx = (int)bit;
            if (idx < 0 || idx >= 128) return;
            if (idx < 64) lo &= ~(1UL << idx);
            else hi &= ~(1UL << (idx - 64));
        }

        public readonly string ToHexString()
        {
            return $"0x{hi:X16}_{lo:X16}";
        }

        public readonly bool Equals(VfxParameterMask128 other) => lo == other.lo && hi == other.hi;
        public override readonly bool Equals(object obj) => obj is VfxParameterMask128 other && Equals(other);
        public override readonly int GetHashCode() => unchecked((lo.GetHashCode() * 397) ^ hi.GetHashCode());

        public static bool operator ==(VfxParameterMask128 a, VfxParameterMask128 b) => a.Equals(b);
        public static bool operator !=(VfxParameterMask128 a, VfxParameterMask128 b) => !a.Equals(b);
        public static VfxParameterMask128 operator |(VfxParameterMask128 a, VfxParameterMask128 b) => new VfxParameterMask128(a.lo | b.lo, a.hi | b.hi);
        public static VfxParameterMask128 operator &(VfxParameterMask128 a, VfxParameterMask128 b) => new VfxParameterMask128(a.lo & b.lo, a.hi & b.hi);

        private static int CountBits(ulong v)
        {
            int count = 0;
            while (v != 0UL)
            {
                v &= v - 1UL;
                count++;
            }
            return count;
        }
    }

    /// <summary>
    /// Zero-GC, 128-bit bitmask-driven runtime parameter block covering all 64 VFX-Forge v2.0 parameters across 8 domains.
    /// Supports partial sparse overrides via dual-ulong <see cref="OverrideMask128"/> (with 100% v1.0 <see cref="OverrideMask"/> compatibility),
    /// hard range clamping via <see cref="Sanitize"/>, string key/value bridging for AI/JSON/MCP tooling, and standard <see cref="JsonUtility"/> summary export.
    /// </summary>
    [Serializable]
    public struct VfxParameterBlock
    {
        public const float LowLodMaxParticleRateMultiplier = 0.5f;
        public const float MediumLodMaxParticleRateMultiplier = 0.8f;
        public const int MaxDeterministicSeed = 999999;

        /// <summary>Unity-serializable low 64-bit word of the 128-bit sparse override mask (bits 0..63; bits 0..38 map 1:1 to v1.0 VfxParameterMask).</summary>
        [SerializeField] private ulong _overrideMaskLo;

        /// <summary>Unity-serializable high 64-bit word of the 128-bit sparse override mask (bits 64..127; bits 64..88 hold v2.0 parameters).</summary>
        [SerializeField] private ulong _overrideMaskHi;

        /// <summary>Low 64-bit sparse override mask backing word.</summary>
        public readonly ulong OverrideMaskLo => _overrideMaskLo;

        /// <summary>High 64-bit sparse override mask backing word.</summary>
        public readonly ulong OverrideMaskHi => _overrideMaskHi;

        /// <summary>Full 128-bit sparse override mask covering all 64 v2.0 parameters and future extensions.</summary>
        public VfxParameterMask128 OverrideMask128
        {
            readonly get => new VfxParameterMask128(_overrideMaskLo, _overrideMaskHi);
            set
            {
                _overrideMaskLo = value.lo;
                _overrideMaskHi = value.hi;
            }
        }

        /// <summary>Backward-compatible v1.0 bitmask view over the original 39 parameters (bits 0..38 of _overrideMaskLo).</summary>
        public VfxParameterMask OverrideMask
        {
            readonly get => (VfxParameterMask)(_overrideMaskLo & (ulong)VfxParameterMask.All);
            set
            {
                if (value == VfxParameterMask.None)
                {
                    _overrideMaskLo = 0UL;
                }
                else
                {
                    _overrideMaskLo = (_overrideMaskLo & ~(ulong)VfxParameterMask.All) | ((ulong)value & (ulong)VfxParameterMask.All);
                }
            }
        }

        // -----------------------------------------------------------------
        // 1. Spatial & Surface (12)
        // -----------------------------------------------------------------
        public float uniformScale;
        public float aoeRadiusMeters;
        public float beamLengthMeters;
        public float arcAngleDegrees;
        public float heightScale;
        public float yawOffsetDegrees;
        public float pitchOffsetDegrees;
        public float rollOffsetDegrees;
        public float surfaceOffsetMeters;
        public float flipbookOriginUvY;
        public VfxBillboardMode billboardMode;
        public VfxSurfaceKind surfaceKind;

        // -----------------------------------------------------------------
        // 2. Timing & Choreography (10)
        // -----------------------------------------------------------------
        public float tempoScale;
        public float startDelaySeconds;
        public float startDuration;
        public float loopDuration;
        public float endDuration;
        public float castDuration;
        public float travelSpeedMetersPerSec;
        public float impactDelaySeconds;
        public float fadeInRatio;
        public int deterministicSeed;

        // -----------------------------------------------------------------
        // 3. Visual & Color Grading (10)
        // -----------------------------------------------------------------
        [ColorUsage(true, true)] public Color primaryColorHdr;
        [ColorUsage(true, true)] public Color secondaryColorHdr;
        [ColorUsage(true, true)] public Color tertiaryAccentColorHdr;
        public Color smokeAlbedoTint;
        public Color smokeShadowTint;
        public float emissionGain;
        public float alphaScale;
        public float hueShiftDegrees;
        public float saturationScale;
        public float contrastGamma;

        // -----------------------------------------------------------------
        // 4. Shader & Material Stylization (10)
        // -----------------------------------------------------------------
        public float erosionSharpness;
        public float erosionSoftness;
        public float distortionStrength;
        public float lightingResponse;
        public float ambientGiStrength;
        public float softParticleFade;
        public float fresnelPower;
        public float flowScrollSpeedU;
        public float flowScrollSpeedV;
        public float noiseTilingScale;

        // -----------------------------------------------------------------
        // 5. Physics & Kinematics (6)
        // -----------------------------------------------------------------
        public float gravityMultiplier;
        public float airDrag;
        public float burstInitialSpeed;
        public float angularSpinSpeed;
        public float bounceElasticity;
        public float turbulenceStrength;

        // -----------------------------------------------------------------
        // 6. Lighting & Post-FX Feedback (6)
        // -----------------------------------------------------------------
        public bool enableDynamicLight;
        public float lightIntensityScale;
        public float lightRangeScale;
        public bool enableCameraShake;
        public float cameraShakeAmplitude;
        public float cameraShakeDuration;

        // -----------------------------------------------------------------
        // 7. Platform Quality & LOD (6)
        // -----------------------------------------------------------------
        public VfxQualityPreset qualityPreset;
        public VfxLodTier lodTier;
        public float particleRateMultiplier;
        public bool enableDistortionPass;
        public bool enableDebris;
        public bool enableDecal;

        // -----------------------------------------------------------------
        // 8. Gameplay & Audio Hooks (4)
        // -----------------------------------------------------------------
        public float decalLifetimeSeconds;
        public float hitStopMs;
        public int sfxCueId;
        public float damageRadiusSyncRatio;

        /// <summary>
        /// Empty sparse override block with both 64-bit mask words set to 0 (ready for chained With* or TrySet* calls).
        /// </summary>
        public static VfxParameterBlock Empty => CreateDefault();

        /// <summary>
        /// Creates a fully populated parameter block with production v2.0 defaults and empty 128-bit override mask.
        /// </summary>
        public static VfxParameterBlock CreateDefault()
        {
            return new VfxParameterBlock
            {
                _overrideMaskLo = 0UL,
                _overrideMaskHi = 0UL,

                // 1. Spatial & Surface (12)
                uniformScale = 1.0f,
                aoeRadiusMeters = 2.5f,
                beamLengthMeters = 4.0f,
                arcAngleDegrees = 240.0f,
                heightScale = 1.0f,
                yawOffsetDegrees = 0.0f,
                pitchOffsetDegrees = 0.0f,
                rollOffsetDegrees = 0.0f,
                surfaceOffsetMeters = 0.02f,
                flipbookOriginUvY = 0.21f,
                billboardMode = VfxBillboardMode.CameraFacingWorldUp,
                surfaceKind = VfxSurfaceKind.Default,

                // 2. Timing & Choreography (10)
                tempoScale = 1.0f,
                startDelaySeconds = 0.0f,
                startDuration = 0.5f,
                loopDuration = 1.5f,
                endDuration = 0.6f,
                castDuration = 0.35f,
                travelSpeedMetersPerSec = 9.0f,
                impactDelaySeconds = 0.0f,
                fadeInRatio = 0.15f,
                deterministicSeed = 1337,

                // 3. Visual & Color Grading (10)
                primaryColorHdr = new Color(2.4f, 0.85f, 0.22f, 1.0f),
                secondaryColorHdr = new Color(0.95f, 0.18f, 0.06f, 1.0f),
                tertiaryAccentColorHdr = new Color(3.2f, 2.6f, 1.9f, 1.0f),
                smokeAlbedoTint = new Color(0.32f, 0.29f, 0.30f, 1.0f),
                smokeShadowTint = new Color(0.06f, 0.05f, 0.07f, 1.0f),
                emissionGain = 1.0f,
                alphaScale = 1.0f,
                hueShiftDegrees = 0.0f,
                saturationScale = 1.0f,
                contrastGamma = 1.0f,

                // 4. Shader & Material Stylization (10)
                erosionSharpness = 0.35f,
                erosionSoftness = 0.18f,
                distortionStrength = 1.0f,
                lightingResponse = 1.2f,
                ambientGiStrength = 0.55f,
                softParticleFade = 0.35f,
                fresnelPower = 2.2f,
                flowScrollSpeedU = 0.0f,
                flowScrollSpeedV = 0.45f,
                noiseTilingScale = 1.0f,

                // 5. Physics & Kinematics (6)
                gravityMultiplier = 1.0f,
                airDrag = 0.4f,
                burstInitialSpeed = 4.5f,
                angularSpinSpeed = 90.0f,
                bounceElasticity = 0.35f,
                turbulenceStrength = 0.6f,

                // 6. Lighting & Post-FX Feedback (6)
                enableDynamicLight = true,
                lightIntensityScale = 1.0f,
                lightRangeScale = 1.0f,
                enableCameraShake = true,
                cameraShakeAmplitude = 0.06f,
                cameraShakeDuration = 0.16f,

                // 7. Platform Quality & LOD (6)
                qualityPreset = VfxQualityPreset.Console_High,
                lodTier = VfxLodTier.High,
                particleRateMultiplier = 1.0f,
                enableDistortionPass = true,
                enableDebris = true,
                enableDecal = true,

                // 8. Gameplay & Audio Hooks (4)
                decalLifetimeSeconds = 3.0f,
                hitStopMs = 0.0f,
                sfxCueId = 0,
                damageRadiusSyncRatio = 1.0f
            };
        }

        // -----------------------------------------------------------------
        // 128-bit & Backward-Compatible Mask Queries
        // -----------------------------------------------------------------

        public readonly bool HasOverride(VfxParameterMask flag)
        {
            return flag != VfxParameterMask.None && (_overrideMaskLo & (ulong)flag) == (ulong)flag;
        }

        public readonly bool HasOverride(VfxParamBit bit)
        {
            int idx = (int)bit;
            if (idx < 0 || idx >= 128) return false;
            return idx < 64
                ? (_overrideMaskLo & (1UL << idx)) != 0UL
                : (_overrideMaskHi & (1UL << (idx - 64))) != 0UL;
        }

        public readonly bool HasOverride(string paramId)
        {
            return TryGetParamBit(paramId, out VfxParamBit bit) && HasOverride(bit);
        }

        public readonly bool HasAnyOverride => _overrideMaskLo != 0UL || _overrideMaskHi != 0UL;

        public readonly int OverriddenCount => OverrideMask128.PopCount;

        public void SetOverrideBit(VfxParamBit bit)
        {
            int idx = (int)bit;
            if (idx < 0 || idx >= 128) return;
            if (idx < 64) _overrideMaskLo |= 1UL << idx;
            else _overrideMaskHi |= 1UL << (idx - 64);
        }

        public void ClearOverride(VfxParameterMask flag)
        {
            _overrideMaskLo &= ~(ulong)flag;
        }

        public void ClearOverride(VfxParamBit bit)
        {
            int idx = (int)bit;
            if (idx < 0 || idx >= 128) return;
            if (idx < 64) _overrideMaskLo &= ~(1UL << idx);
            else _overrideMaskHi &= ~(1UL << (idx - 64));
        }

        public void ClearOverride(string paramId)
        {
            if (TryGetParamBit(paramId, out VfxParamBit bit))
            {
                ClearOverride(bit);
            }
        }

        public void ClearAllOverrides()
        {
            _overrideMaskLo = 0UL;
            _overrideMaskHi = 0UL;
        }

        /// <summary>
        /// Maps any canonical v2.0 parameter ID, v1.0 legacy alias, or short field name to its 128-bit <see cref="VfxParamBit"/>.
        /// </summary>
        public static bool TryGetParamBit(string paramId, out VfxParamBit bit)
        {
            bit = VfxParamBit.None;
            if (string.IsNullOrWhiteSpace(paramId)) return false;
            string key = NormalizeKey(paramId);

            switch (key)
            {
                // 1. Spatial & Surface (12)
                case "uniformscale": bit = VfxParamBit.UniformScale; return true;
                case "aoeradiusmeters": bit = VfxParamBit.AoeRadiusMeters; return true;
                case "beamlengthmeters": bit = VfxParamBit.BeamLengthMeters; return true;
                case "arcangledegrees": bit = VfxParamBit.ArcAngleDegrees; return true;
                case "heightscale": bit = VfxParamBit.HeightScale; return true;
                case "yawoffsetdegrees": bit = VfxParamBit.YawOffsetDegrees; return true;
                case "pitchoffsetdegrees": bit = VfxParamBit.PitchOffsetDegrees; return true;
                case "rolloffsetdegrees": bit = VfxParamBit.RollOffsetDegrees; return true;
                case "surfaceoffsetmeters": bit = VfxParamBit.SurfaceOffsetMeters; return true;
                case "flipbookoriginuvy": bit = VfxParamBit.FlipbookOriginUvY; return true;
                case "billboardmode": bit = VfxParamBit.BillboardMode; return true;
                case "surfacekind": bit = VfxParamBit.SurfaceKind; return true;

                // 2. Timing & Choreography (10)
                case "temposcale": bit = VfxParamBit.TempoScale; return true;
                case "startdelayseconds": bit = VfxParamBit.StartDelaySeconds; return true;
                case "startduration": bit = VfxParamBit.StartDuration; return true;
                case "loopduration": bit = VfxParamBit.LoopDuration; return true;
                case "endduration": bit = VfxParamBit.EndDuration; return true;
                case "castduration": bit = VfxParamBit.CastDuration; return true;
                case "travelspeedmeterspersec": bit = VfxParamBit.TravelSpeedMetersPerSec; return true;
                case "impactdelayseconds": bit = VfxParamBit.ImpactDelaySeconds; return true;
                case "fadeinratio": bit = VfxParamBit.FadeInRatio; return true;
                case "deterministicseed": bit = VfxParamBit.DeterministicSeed; return true;

                // 3. Visual & Color Grading (10)
                case "primarycolorhdr": bit = VfxParamBit.PrimaryColorHdr; return true;
                case "secondarycolorhdr": bit = VfxParamBit.SecondaryColorHdr; return true;
                case "tertiaryaccentcolorhdr": bit = VfxParamBit.TertiaryAccentColorHdr; return true;
                case "smokealbedotint": bit = VfxParamBit.SmokeAlbedoTint; return true;
                case "smokeshadowtint": bit = VfxParamBit.SmokeShadowTint; return true;
                case "emissiongain": bit = VfxParamBit.EmissionGain; return true;
                case "alphascale": bit = VfxParamBit.AlphaScale; return true;
                case "hueshiftdegrees": bit = VfxParamBit.HueShiftDegrees; return true;
                case "saturationscale": bit = VfxParamBit.SaturationScale; return true;
                case "contrastgamma": bit = VfxParamBit.ContrastGamma; return true;

                // 4. Shader & Material Stylization (10)
                case "erosionsharpness": bit = VfxParamBit.ErosionSharpness; return true;
                case "erosionsoftness": bit = VfxParamBit.ErosionSoftness; return true;
                case "distortionstrength": bit = VfxParamBit.DistortionStrength; return true;
                case "lightingresponse": bit = VfxParamBit.LightingResponse; return true;
                case "ambientgistrength": bit = VfxParamBit.AmbientGiStrength; return true;
                case "softparticlefade": bit = VfxParamBit.SoftParticleFade; return true;
                case "fresnelpower": bit = VfxParamBit.FresnelPower; return true;
                case "flowscrollspeedu": bit = VfxParamBit.FlowScrollSpeedU; return true;
                case "flowscrollspeedv": bit = VfxParamBit.FlowScrollSpeedV; return true;
                case "noisetilingscale": bit = VfxParamBit.NoiseTilingScale; return true;

                // 5. Physics & Kinematics (6)
                case "gravitymultiplier": bit = VfxParamBit.GravityMultiplier; return true;
                case "airdrag": bit = VfxParamBit.AirDrag; return true;
                case "burstinitialspeed": bit = VfxParamBit.BurstInitialSpeed; return true;
                case "angularspinspeed": bit = VfxParamBit.AngularSpinSpeed; return true;
                case "bounceelasticity": bit = VfxParamBit.BounceElasticity; return true;
                case "turbulencestrength": bit = VfxParamBit.TurbulenceStrength; return true;

                // 6. Lighting & Post-FX Feedback (6)
                case "enabledynamiclight": bit = VfxParamBit.EnableDynamicLight; return true;
                case "lightintensityscale": bit = VfxParamBit.LightIntensityScale; return true;
                case "lightrangescale": bit = VfxParamBit.LightRangeScale; return true;
                case "enablecamerashake": bit = VfxParamBit.EnableCameraShake; return true;
                case "camerashakeamplitude": bit = VfxParamBit.CameraShakeAmplitude; return true;
                case "camerashakeduration": bit = VfxParamBit.CameraShakeDuration; return true;

                // 7. Platform Quality & LOD (6)
                case "qualitypreset": bit = VfxParamBit.QualityPreset; return true;
                case "lodtier": bit = VfxParamBit.LodTier; return true;
                case "particleratemultiplier": bit = VfxParamBit.ParticleRateMultiplier; return true;
                case "enabledistortionpass": bit = VfxParamBit.EnableDistortionPass; return true;
                case "enabledebris": bit = VfxParamBit.EnableDebris; return true;
                case "enabledecal": bit = VfxParamBit.EnableDecal; return true;

                // 8. Gameplay & Audio Hooks (4)
                case "decallifetimeseconds": bit = VfxParamBit.DecalLifetimeSeconds; return true;
                case "hitstopms": bit = VfxParamBit.HitStopMs; return true;
                case "sfxcueid": bit = VfxParamBit.SfxCueId; return true;
                case "damageradiussyncratio": bit = VfxParamBit.DamageRadiusSyncRatio; return true;

                default:
                    return false;
            }
        }

        // -----------------------------------------------------------------
        // Fluent Zero-GC Builders (64 Parameters)
        // -----------------------------------------------------------------

        // 1. Spatial & Surface (12)
        public VfxParameterBlock WithUniformScale(float v) { uniformScale = ClampSafe(v, 0.1f, 10.0f, 1.0f); SetOverrideBit(VfxParamBit.UniformScale); return this; }
        public VfxParameterBlock WithAoeRadius(float meters) { aoeRadiusMeters = ClampSafe(meters, 0.2f, 20.0f, 2.5f); SetOverrideBit(VfxParamBit.AoeRadiusMeters); return this; }
        public VfxParameterBlock WithBeamLength(float meters) { beamLengthMeters = ClampSafe(meters, 0.5f, 60.0f, 4.0f); SetOverrideBit(VfxParamBit.BeamLengthMeters); return this; }
        public VfxParameterBlock WithArcAngle(float degrees) { arcAngleDegrees = ClampSafe(degrees, 30.0f, 360.0f, 240.0f); SetOverrideBit(VfxParamBit.ArcAngleDegrees); return this; }
        public VfxParameterBlock WithHeightScale(float v) { heightScale = ClampSafe(v, 0.2f, 5.0f, 1.0f); SetOverrideBit(VfxParamBit.HeightScale); return this; }
        public VfxParameterBlock WithYawOffset(float degrees) { yawOffsetDegrees = ClampSafe(degrees, -180.0f, 180.0f, 0.0f); SetOverrideBit(VfxParamBit.YawOffsetDegrees); return this; }
        public VfxParameterBlock WithPitchOffset(float degrees) { pitchOffsetDegrees = ClampSafe(degrees, -90.0f, 90.0f, 0.0f); SetOverrideBit(VfxParamBit.PitchOffsetDegrees); return this; }
        public VfxParameterBlock WithRollOffset(float degrees) { rollOffsetDegrees = ClampSafe(degrees, -180.0f, 180.0f, 0.0f); SetOverrideBit(VfxParamBit.RollOffsetDegrees); return this; }
        public VfxParameterBlock WithSurfaceOffset(float meters) { surfaceOffsetMeters = ClampSafe(meters, 0.005f, 0.2f, 0.02f); SetOverrideBit(VfxParamBit.SurfaceOffsetMeters); return this; }
        public VfxParameterBlock WithFlipbookOriginUvY(float uvY) { flipbookOriginUvY = ClampSafe(uvY, 0.0f, 1.0f, 0.21f); SetOverrideBit(VfxParamBit.FlipbookOriginUvY); return this; }
        public VfxParameterBlock WithBillboardMode(VfxBillboardMode mode) { billboardMode = SanitizeEnum(mode, VfxBillboardMode.CameraFacingWorldUp, VfxBillboardMode.SurfacePlaneAligned); SetOverrideBit(VfxParamBit.BillboardMode); return this; }
        public VfxParameterBlock WithSurfaceKind(VfxSurfaceKind kind) { surfaceKind = SanitizeEnum(kind, VfxSurfaceKind.Default, VfxSurfaceKind.Energy); SetOverrideBit(VfxParamBit.SurfaceKind); return this; }

        // 2. Timing & Choreography (10)
        public VfxParameterBlock WithTempoScale(float v) { tempoScale = ClampSafe(v, 0.2f, 4.0f, 1.0f); SetOverrideBit(VfxParamBit.TempoScale); return this; }
        public VfxParameterBlock WithStartDelay(float sec) { startDelaySeconds = ClampSafe(sec, 0.0f, 5.0f, 0.0f); SetOverrideBit(VfxParamBit.StartDelaySeconds); return this; }
        public VfxParameterBlock WithStartDuration(float sec) { startDuration = ClampSafe(sec, 0.0f, 5.0f, 0.5f); SetOverrideBit(VfxParamBit.StartDuration); return this; }
        public VfxParameterBlock WithLoopDuration(float sec) { loopDuration = ClampSafe(sec, 0.0f, 60.0f, 1.5f); SetOverrideBit(VfxParamBit.LoopDuration); return this; }
        public VfxParameterBlock WithInfiniteLoop() { loopDuration = 0.0f; SetOverrideBit(VfxParamBit.LoopDuration); return this; }
        public VfxParameterBlock WithEndDuration(float sec) { endDuration = ClampSafe(sec, 0.05f, 5.0f, 0.6f); SetOverrideBit(VfxParamBit.EndDuration); return this; }
        public VfxParameterBlock WithCastDuration(float sec) { castDuration = ClampSafe(sec, 0.0f, 5.0f, 0.35f); SetOverrideBit(VfxParamBit.CastDuration); return this; }
        public VfxParameterBlock WithTravelSpeed(float mps) { travelSpeedMetersPerSec = ClampSafe(mps, 1.0f, 120.0f, 9.0f); SetOverrideBit(VfxParamBit.TravelSpeedMetersPerSec); return this; }
        public VfxParameterBlock WithImpactDelay(float sec) { impactDelaySeconds = ClampSafe(sec, 0.0f, 5.0f, 0.0f); SetOverrideBit(VfxParamBit.ImpactDelaySeconds); return this; }
        public VfxParameterBlock WithFadeInRatio(float ratio) { fadeInRatio = ClampSafe(ratio, 0.01f, 0.8f, 0.15f); SetOverrideBit(VfxParamBit.FadeInRatio); return this; }
        public VfxParameterBlock WithDeterministicSeed(int seed) { deterministicSeed = Mathf.Clamp(seed, 0, MaxDeterministicSeed); SetOverrideBit(VfxParamBit.DeterministicSeed); return this; }

        // 3. Visual & Color Grading (10)
        public VfxParameterBlock WithPrimaryColorHdr(Color c) { primaryColorHdr = SanitizeHdrColor(c); SetOverrideBit(VfxParamBit.PrimaryColorHdr); return this; }
        public VfxParameterBlock WithSecondaryColorHdr(Color c) { secondaryColorHdr = SanitizeHdrColor(c); SetOverrideBit(VfxParamBit.SecondaryColorHdr); return this; }
        public VfxParameterBlock WithTertiaryAccentColorHdr(Color c) { tertiaryAccentColorHdr = SanitizeHdrColor(c); SetOverrideBit(VfxParamBit.TertiaryAccentColorHdr); return this; }
        public VfxParameterBlock WithSmokeAlbedoTint(Color c) { smokeAlbedoTint = SanitizeLdrColor(c, 0.32f, 0.29f, 0.30f); SetOverrideBit(VfxParamBit.SmokeAlbedoTint); return this; }
        public VfxParameterBlock WithSmokeShadowTint(Color c) { smokeShadowTint = SanitizeLdrColor(c, 0.06f, 0.05f, 0.07f); SetOverrideBit(VfxParamBit.SmokeShadowTint); return this; }
        public VfxParameterBlock WithEmissionGain(float v) { emissionGain = ClampSafe(v, 0.0f, 8.0f, 1.0f); SetOverrideBit(VfxParamBit.EmissionGain); return this; }
        public VfxParameterBlock WithAlphaScale(float v) { alphaScale = ClampSafe(v, 0.0f, 3.0f, 1.0f); SetOverrideBit(VfxParamBit.AlphaScale); return this; }
        public VfxParameterBlock WithHueShiftDegrees(float deg) { hueShiftDegrees = ClampSafe(deg, -180.0f, 180.0f, 0.0f); SetOverrideBit(VfxParamBit.HueShiftDegrees); return this; }
        public VfxParameterBlock WithSaturationScale(float v) { saturationScale = ClampSafe(v, 0.0f, 2.5f, 1.0f); SetOverrideBit(VfxParamBit.SaturationScale); return this; }
        public VfxParameterBlock WithContrastGamma(float v) { contrastGamma = ClampSafe(v, 0.3f, 3.0f, 1.0f); SetOverrideBit(VfxParamBit.ContrastGamma); return this; }

        // 4. Shader & Material Stylization (10)
        public VfxParameterBlock WithErosionSharpness(float v) { erosionSharpness = ClampSafe(v, 0.05f, 2.0f, 0.35f); SetOverrideBit(VfxParamBit.ErosionSharpness); return this; }
        public VfxParameterBlock WithErosionSoftness(float v) { erosionSoftness = ClampSafe(v, 0.01f, 0.8f, 0.18f); SetOverrideBit(VfxParamBit.ErosionSoftness); return this; }
        public VfxParameterBlock WithDistortionStrength(float v) { distortionStrength = ClampSafe(v, 0.0f, 2.0f, 1.0f); SetOverrideBit(VfxParamBit.DistortionStrength); return this; }
        public VfxParameterBlock WithLightingResponse(float v) { lightingResponse = ClampSafe(v, 0.0f, 3.0f, 1.2f); SetOverrideBit(VfxParamBit.LightingResponse); return this; }
        public VfxParameterBlock WithAmbientGiStrength(float v) { ambientGiStrength = ClampSafe(v, 0.0f, 2.0f, 0.55f); SetOverrideBit(VfxParamBit.AmbientGiStrength); return this; }
        public VfxParameterBlock WithSoftParticleFade(float meters) { softParticleFade = ClampSafe(meters, 0.01f, 3.0f, 0.35f); SetOverrideBit(VfxParamBit.SoftParticleFade); return this; }
        public VfxParameterBlock WithFresnelPower(float v) { fresnelPower = ClampSafe(v, 0.5f, 8.0f, 2.2f); SetOverrideBit(VfxParamBit.FresnelPower); return this; }
        public VfxParameterBlock WithFlowScrollSpeedU(float v) { flowScrollSpeedU = ClampSafe(v, -5.0f, 5.0f, 0.0f); SetOverrideBit(VfxParamBit.FlowScrollSpeedU); return this; }
        public VfxParameterBlock WithFlowScrollSpeedV(float v) { flowScrollSpeedV = ClampSafe(v, -5.0f, 5.0f, 0.45f); SetOverrideBit(VfxParamBit.FlowScrollSpeedV); return this; }
        public VfxParameterBlock WithNoiseTilingScale(float v) { noiseTilingScale = ClampSafe(v, 0.2f, 8.0f, 1.0f); SetOverrideBit(VfxParamBit.NoiseTilingScale); return this; }

        // 5. Physics & Kinematics (6)
        public VfxParameterBlock WithGravityMultiplier(float v) { gravityMultiplier = ClampSafe(v, -2.0f, 5.0f, 1.0f); SetOverrideBit(VfxParamBit.GravityMultiplier); return this; }
        public VfxParameterBlock WithAirDrag(float v) { airDrag = ClampSafe(v, 0.0f, 10.0f, 0.4f); SetOverrideBit(VfxParamBit.AirDrag); return this; }
        public VfxParameterBlock WithBurstInitialSpeed(float v) { burstInitialSpeed = ClampSafe(v, 0.0f, 30.0f, 4.5f); SetOverrideBit(VfxParamBit.BurstInitialSpeed); return this; }
        public VfxParameterBlock WithAngularSpinSpeed(float degPerSec) { angularSpinSpeed = ClampSafe(degPerSec, -720.0f, 720.0f, 90.0f); SetOverrideBit(VfxParamBit.AngularSpinSpeed); return this; }
        public VfxParameterBlock WithBounceElasticity(float v) { bounceElasticity = ClampSafe(v, 0.0f, 1.0f, 0.35f); SetOverrideBit(VfxParamBit.BounceElasticity); return this; }
        public VfxParameterBlock WithTurbulenceStrength(float v) { turbulenceStrength = ClampSafe(v, 0.0f, 5.0f, 0.6f); SetOverrideBit(VfxParamBit.TurbulenceStrength); return this; }

        // 6. Lighting & Post-FX Feedback (6)
        public VfxParameterBlock WithDynamicLight(bool enabled) { enableDynamicLight = enabled; SetOverrideBit(VfxParamBit.EnableDynamicLight); return this; }
        public VfxParameterBlock WithLightIntensityScale(float v) { lightIntensityScale = ClampSafe(v, 0.0f, 4.0f, 1.0f); SetOverrideBit(VfxParamBit.LightIntensityScale); return this; }
        public VfxParameterBlock WithLightRangeScale(float v) { lightRangeScale = ClampSafe(v, 0.2f, 4.0f, 1.0f); SetOverrideBit(VfxParamBit.LightRangeScale); return this; }
        public VfxParameterBlock WithCameraShake(bool enabled) { enableCameraShake = enabled; SetOverrideBit(VfxParamBit.EnableCameraShake); return this; }
        public VfxParameterBlock WithCameraShakeAmplitude(float meters) { cameraShakeAmplitude = ClampSafe(meters, 0.0f, 0.5f, 0.06f); SetOverrideBit(VfxParamBit.CameraShakeAmplitude); return this; }
        public VfxParameterBlock WithCameraShakeDuration(float sec) { cameraShakeDuration = ClampSafe(sec, 0.0f, 1.0f, 0.16f); SetOverrideBit(VfxParamBit.CameraShakeDuration); return this; }

        // 7. Platform Quality & LOD (6)
        public VfxParameterBlock WithQualityPreset(VfxQualityPreset preset) { qualityPreset = SanitizeEnum(preset, VfxQualityPreset.PC_Ultra, VfxQualityPreset.WebGL_Lite); SetOverrideBit(VfxParamBit.QualityPreset); return this; }
        public VfxParameterBlock WithLodTier(VfxLodTier tier) { lodTier = SanitizeEnum(tier, VfxLodTier.High, VfxLodTier.Low); SetOverrideBit(VfxParamBit.LodTier); return this; }
        public VfxParameterBlock WithParticleRateMultiplier(float v) { particleRateMultiplier = ClampSafe(v, 0.0f, 2.0f, 1.0f); SetOverrideBit(VfxParamBit.ParticleRateMultiplier); return this; }
        public VfxParameterBlock WithDistortionPass(bool enabled) { enableDistortionPass = enabled; SetOverrideBit(VfxParamBit.EnableDistortionPass); return this; }
        public VfxParameterBlock WithDebris(bool enabled) { enableDebris = enabled; SetOverrideBit(VfxParamBit.EnableDebris); return this; }
        public VfxParameterBlock WithDecal(bool enabled) { enableDecal = enabled; SetOverrideBit(VfxParamBit.EnableDecal); return this; }

        // 8. Gameplay & Audio Hooks (4)
        public VfxParameterBlock WithDecalLifetime(float sec) { decalLifetimeSeconds = ClampSafe(sec, 0.2f, 30.0f, 3.0f); SetOverrideBit(VfxParamBit.DecalLifetimeSeconds); return this; }
        public VfxParameterBlock WithHitStopMs(float ms) { hitStopMs = ClampSafe(ms, 0.0f, 250.0f, 0.0f); SetOverrideBit(VfxParamBit.HitStopMs); return this; }
        public VfxParameterBlock WithSfxCueId(int cueId) { sfxCueId = Mathf.Clamp(cueId, 0, 9999); SetOverrideBit(VfxParamBit.SfxCueId); return this; }
        public VfxParameterBlock WithDamageRadiusSyncRatio(float ratio) { damageRadiusSyncRatio = ClampSafe(ratio, 0.5f, 2.0f, 1.0f); SetOverrideBit(VfxParamBit.DamageRadiusSyncRatio); return this; }

        /// <summary>
        /// Clamps all 64 parameters to their documented safe production ranges, replaces NaN/Infinity with defaults,
        /// and automatically throttles particleRateMultiplier when <see cref="lodTier"/> is <see cref="VfxLodTier.Low"/>.
        /// Preserves the 128-bit override mask.
        /// </summary>
        public void Sanitize()
        {
            // 1. Spatial & Surface
            uniformScale = ClampSafe(uniformScale, 0.1f, 10.0f, 1.0f);
            aoeRadiusMeters = ClampSafe(aoeRadiusMeters, 0.2f, 20.0f, 2.5f);
            beamLengthMeters = ClampSafe(beamLengthMeters, 0.5f, 60.0f, 4.0f);
            arcAngleDegrees = ClampSafe(arcAngleDegrees, 30.0f, 360.0f, 240.0f);
            heightScale = ClampSafe(heightScale, 0.2f, 5.0f, 1.0f);
            yawOffsetDegrees = ClampSafe(yawOffsetDegrees, -180.0f, 180.0f, 0.0f);
            pitchOffsetDegrees = ClampSafe(pitchOffsetDegrees, -90.0f, 90.0f, 0.0f);
            rollOffsetDegrees = ClampSafe(rollOffsetDegrees, -180.0f, 180.0f, 0.0f);
            surfaceOffsetMeters = ClampSafe(surfaceOffsetMeters, 0.005f, 0.2f, 0.02f);
            flipbookOriginUvY = ClampSafe(flipbookOriginUvY, 0.0f, 1.0f, 0.21f);
            billboardMode = SanitizeEnum(billboardMode, VfxBillboardMode.CameraFacingWorldUp, VfxBillboardMode.SurfacePlaneAligned);
            surfaceKind = SanitizeEnum(surfaceKind, VfxSurfaceKind.Default, VfxSurfaceKind.Energy);

            // 2. Timing & Choreography
            tempoScale = ClampSafe(tempoScale, 0.2f, 4.0f, 1.0f);
            startDelaySeconds = ClampSafe(startDelaySeconds, 0.0f, 5.0f, 0.0f);
            startDuration = ClampSafe(startDuration, 0.0f, 5.0f, 0.5f);
            loopDuration = ClampSafe(loopDuration, 0.0f, 60.0f, 1.5f);
            endDuration = ClampSafe(endDuration, 0.05f, 5.0f, 0.6f);
            castDuration = ClampSafe(castDuration, 0.0f, 5.0f, 0.35f);
            travelSpeedMetersPerSec = ClampSafe(travelSpeedMetersPerSec, 1.0f, 120.0f, 9.0f);
            impactDelaySeconds = ClampSafe(impactDelaySeconds, 0.0f, 5.0f, 0.0f);
            fadeInRatio = ClampSafe(fadeInRatio, 0.01f, 0.8f, 0.15f);
            deterministicSeed = Mathf.Clamp(deterministicSeed, 0, MaxDeterministicSeed);

            // 3. Visual & Color Grading
            primaryColorHdr = SanitizeHdrColor(primaryColorHdr);
            secondaryColorHdr = SanitizeHdrColor(secondaryColorHdr);
            tertiaryAccentColorHdr = SanitizeHdrColor(tertiaryAccentColorHdr);
            smokeAlbedoTint = SanitizeLdrColor(smokeAlbedoTint, 0.32f, 0.29f, 0.30f);
            smokeShadowTint = SanitizeLdrColor(smokeShadowTint, 0.06f, 0.05f, 0.07f);
            emissionGain = ClampSafe(emissionGain, 0.0f, 8.0f, 1.0f);
            alphaScale = ClampSafe(alphaScale, 0.0f, 3.0f, 1.0f);
            hueShiftDegrees = ClampSafe(hueShiftDegrees, -180.0f, 180.0f, 0.0f);
            saturationScale = ClampSafe(saturationScale, 0.0f, 2.5f, 1.0f);
            contrastGamma = ClampSafe(contrastGamma, 0.3f, 3.0f, 1.0f);

            // 4. Shader & Material Stylization
            erosionSharpness = ClampSafe(erosionSharpness, 0.05f, 2.0f, 0.35f);
            erosionSoftness = ClampSafe(erosionSoftness, 0.01f, 0.8f, 0.18f);
            distortionStrength = ClampSafe(distortionStrength, 0.0f, 2.0f, 1.0f);
            lightingResponse = ClampSafe(lightingResponse, 0.0f, 3.0f, 1.2f);
            ambientGiStrength = ClampSafe(ambientGiStrength, 0.0f, 2.0f, 0.55f);
            softParticleFade = ClampSafe(softParticleFade, 0.01f, 3.0f, 0.35f);
            fresnelPower = ClampSafe(fresnelPower, 0.5f, 8.0f, 2.2f);
            flowScrollSpeedU = ClampSafe(flowScrollSpeedU, -5.0f, 5.0f, 0.0f);
            flowScrollSpeedV = ClampSafe(flowScrollSpeedV, -5.0f, 5.0f, 0.45f);
            noiseTilingScale = ClampSafe(noiseTilingScale, 0.2f, 8.0f, 1.0f);

            // 5. Physics & Kinematics
            gravityMultiplier = ClampSafe(gravityMultiplier, -2.0f, 5.0f, 1.0f);
            airDrag = ClampSafe(airDrag, 0.0f, 10.0f, 0.4f);
            burstInitialSpeed = ClampSafe(burstInitialSpeed, 0.0f, 30.0f, 4.5f);
            angularSpinSpeed = ClampSafe(angularSpinSpeed, -720.0f, 720.0f, 90.0f);
            bounceElasticity = ClampSafe(bounceElasticity, 0.0f, 1.0f, 0.35f);
            turbulenceStrength = ClampSafe(turbulenceStrength, 0.0f, 5.0f, 0.6f);

            // 6. Lighting & Post-FX Feedback
            lightIntensityScale = ClampSafe(lightIntensityScale, 0.0f, 4.0f, 1.0f);
            lightRangeScale = ClampSafe(lightRangeScale, 0.2f, 4.0f, 1.0f);
            cameraShakeAmplitude = ClampSafe(cameraShakeAmplitude, 0.0f, 0.5f, 0.06f);
            cameraShakeDuration = ClampSafe(cameraShakeDuration, 0.0f, 1.0f, 0.16f);

            // 7. Platform Quality & LOD
            qualityPreset = SanitizeEnum(qualityPreset, VfxQualityPreset.PC_Ultra, VfxQualityPreset.WebGL_Lite);
            lodTier = SanitizeEnum(lodTier, VfxLodTier.High, VfxLodTier.Low);
            particleRateMultiplier = ClampSafe(particleRateMultiplier, 0.0f, 2.0f, 1.0f);
            if (lodTier == VfxLodTier.Low)
            {
                particleRateMultiplier = Mathf.Min(particleRateMultiplier, LowLodMaxParticleRateMultiplier);
            }

            // 8. Gameplay & Audio Hooks
            decalLifetimeSeconds = ClampSafe(decalLifetimeSeconds, 0.2f, 30.0f, 3.0f);
            hitStopMs = ClampSafe(hitStopMs, 0.0f, 250.0f, 0.0f);
            sfxCueId = Mathf.Clamp(sfxCueId, 0, 9999);
            damageRadiusSyncRatio = ClampSafe(damageRadiusSyncRatio, 0.5f, 2.0f, 1.0f);
        }

        /// <summary>
        /// Merges overridden fields from <paramref name="overrides"/> according to its 128-bit override mask.
        /// Fields not flagged in <c>overrides.OverrideMask128</c> are left completely untouched.
        /// </summary>
        public void ApplyFrom(in VfxParameterBlock overrides)
        {
            if (!overrides.HasAnyOverride) return;

            ulong lo = overrides._overrideMaskLo;
            ulong hi = overrides._overrideMaskHi;

            // Lo word (original 39 bits)
            if (lo != 0UL)
            {
                if ((lo & (1UL << (int)VfxParamBit.UniformScale)) != 0UL) uniformScale = overrides.uniformScale;
                if ((lo & (1UL << (int)VfxParamBit.AoeRadiusMeters)) != 0UL) aoeRadiusMeters = overrides.aoeRadiusMeters;
                if ((lo & (1UL << (int)VfxParamBit.BeamLengthMeters)) != 0UL) beamLengthMeters = overrides.beamLengthMeters;
                if ((lo & (1UL << (int)VfxParamBit.ArcAngleDegrees)) != 0UL) arcAngleDegrees = overrides.arcAngleDegrees;
                if ((lo & (1UL << (int)VfxParamBit.YawOffsetDegrees)) != 0UL) yawOffsetDegrees = overrides.yawOffsetDegrees;
                if ((lo & (1UL << (int)VfxParamBit.PitchOffsetDegrees)) != 0UL) pitchOffsetDegrees = overrides.pitchOffsetDegrees;
                if ((lo & (1UL << (int)VfxParamBit.SurfaceOffsetMeters)) != 0UL) surfaceOffsetMeters = overrides.surfaceOffsetMeters;
                if ((lo & (1UL << (int)VfxParamBit.FlipbookOriginUvY)) != 0UL) flipbookOriginUvY = overrides.flipbookOriginUvY;
                if ((lo & (1UL << (int)VfxParamBit.BillboardMode)) != 0UL) billboardMode = overrides.billboardMode;
                if ((lo & (1UL << (int)VfxParamBit.SurfaceKind)) != 0UL) surfaceKind = overrides.surfaceKind;

                if ((lo & (1UL << (int)VfxParamBit.TempoScale)) != 0UL) tempoScale = overrides.tempoScale;
                if ((lo & (1UL << (int)VfxParamBit.StartDuration)) != 0UL) startDuration = overrides.startDuration;
                if ((lo & (1UL << (int)VfxParamBit.LoopDuration)) != 0UL) loopDuration = overrides.loopDuration;
                if ((lo & (1UL << (int)VfxParamBit.EndDuration)) != 0UL) endDuration = overrides.endDuration;
                if ((lo & (1UL << (int)VfxParamBit.CastDuration)) != 0UL) castDuration = overrides.castDuration;
                if ((lo & (1UL << (int)VfxParamBit.TravelSpeedMetersPerSec)) != 0UL) travelSpeedMetersPerSec = overrides.travelSpeedMetersPerSec;
                if ((lo & (1UL << (int)VfxParamBit.ImpactDelaySeconds)) != 0UL) impactDelaySeconds = overrides.impactDelaySeconds;
                if ((lo & (1UL << (int)VfxParamBit.DeterministicSeed)) != 0UL) deterministicSeed = overrides.deterministicSeed;

                if ((lo & (1UL << (int)VfxParamBit.PrimaryColorHdr)) != 0UL) primaryColorHdr = overrides.primaryColorHdr;
                if ((lo & (1UL << (int)VfxParamBit.SecondaryColorHdr)) != 0UL) secondaryColorHdr = overrides.secondaryColorHdr;
                if ((lo & (1UL << (int)VfxParamBit.SmokeAlbedoTint)) != 0UL) smokeAlbedoTint = overrides.smokeAlbedoTint;
                if ((lo & (1UL << (int)VfxParamBit.EmissionGain)) != 0UL) emissionGain = overrides.emissionGain;
                if ((lo & (1UL << (int)VfxParamBit.AlphaScale)) != 0UL) alphaScale = overrides.alphaScale;
                if ((lo & (1UL << (int)VfxParamBit.ErosionSharpness)) != 0UL) erosionSharpness = overrides.erosionSharpness;
                if ((lo & (1UL << (int)VfxParamBit.DistortionStrength)) != 0UL) distortionStrength = overrides.distortionStrength;
                if ((lo & (1UL << (int)VfxParamBit.LightingResponse)) != 0UL) lightingResponse = overrides.lightingResponse;
                if ((lo & (1UL << (int)VfxParamBit.SoftParticleFade)) != 0UL) softParticleFade = overrides.softParticleFade;

                if ((lo & (1UL << (int)VfxParamBit.EnableDynamicLight)) != 0UL) enableDynamicLight = overrides.enableDynamicLight;
                if ((lo & (1UL << (int)VfxParamBit.LightIntensityScale)) != 0UL) lightIntensityScale = overrides.lightIntensityScale;
                if ((lo & (1UL << (int)VfxParamBit.LightRangeScale)) != 0UL) lightRangeScale = overrides.lightRangeScale;
                if ((lo & (1UL << (int)VfxParamBit.EnableCameraShake)) != 0UL) enableCameraShake = overrides.enableCameraShake;
                if ((lo & (1UL << (int)VfxParamBit.CameraShakeAmplitude)) != 0UL) cameraShakeAmplitude = overrides.cameraShakeAmplitude;
                if ((lo & (1UL << (int)VfxParamBit.CameraShakeDuration)) != 0UL) cameraShakeDuration = overrides.cameraShakeDuration;

                if ((lo & (1UL << (int)VfxParamBit.LodTier)) != 0UL) lodTier = overrides.lodTier;
                if ((lo & (1UL << (int)VfxParamBit.ParticleRateMultiplier)) != 0UL) particleRateMultiplier = overrides.particleRateMultiplier;
                if ((lo & (1UL << (int)VfxParamBit.EnableDistortionPass)) != 0UL) enableDistortionPass = overrides.enableDistortionPass;
                if ((lo & (1UL << (int)VfxParamBit.EnableDebris)) != 0UL) enableDebris = overrides.enableDebris;
                if ((lo & (1UL << (int)VfxParamBit.EnableDecal)) != 0UL) enableDecal = overrides.enableDecal;
                if ((lo & (1UL << (int)VfxParamBit.DecalLifetimeSeconds)) != 0UL) decalLifetimeSeconds = overrides.decalLifetimeSeconds;
            }

            // Hi word (25 new v2.0 bits)
            if (hi != 0UL)
            {
                if ((hi & (1UL << ((int)VfxParamBit.HeightScale - 64))) != 0UL) heightScale = overrides.heightScale;
                if ((hi & (1UL << ((int)VfxParamBit.RollOffsetDegrees - 64))) != 0UL) rollOffsetDegrees = overrides.rollOffsetDegrees;

                if ((hi & (1UL << ((int)VfxParamBit.StartDelaySeconds - 64))) != 0UL) startDelaySeconds = overrides.startDelaySeconds;
                if ((hi & (1UL << ((int)VfxParamBit.FadeInRatio - 64))) != 0UL) fadeInRatio = overrides.fadeInRatio;

                if ((hi & (1UL << ((int)VfxParamBit.TertiaryAccentColorHdr - 64))) != 0UL) tertiaryAccentColorHdr = overrides.tertiaryAccentColorHdr;
                if ((hi & (1UL << ((int)VfxParamBit.SmokeShadowTint - 64))) != 0UL) smokeShadowTint = overrides.smokeShadowTint;
                if ((hi & (1UL << ((int)VfxParamBit.HueShiftDegrees - 64))) != 0UL) hueShiftDegrees = overrides.hueShiftDegrees;
                if ((hi & (1UL << ((int)VfxParamBit.SaturationScale - 64))) != 0UL) saturationScale = overrides.saturationScale;
                if ((hi & (1UL << ((int)VfxParamBit.ContrastGamma - 64))) != 0UL) contrastGamma = overrides.contrastGamma;

                if ((hi & (1UL << ((int)VfxParamBit.ErosionSoftness - 64))) != 0UL) erosionSoftness = overrides.erosionSoftness;
                if ((hi & (1UL << ((int)VfxParamBit.AmbientGiStrength - 64))) != 0UL) ambientGiStrength = overrides.ambientGiStrength;
                if ((hi & (1UL << ((int)VfxParamBit.FresnelPower - 64))) != 0UL) fresnelPower = overrides.fresnelPower;
                if ((hi & (1UL << ((int)VfxParamBit.FlowScrollSpeedU - 64))) != 0UL) flowScrollSpeedU = overrides.flowScrollSpeedU;
                if ((hi & (1UL << ((int)VfxParamBit.FlowScrollSpeedV - 64))) != 0UL) flowScrollSpeedV = overrides.flowScrollSpeedV;
                if ((hi & (1UL << ((int)VfxParamBit.NoiseTilingScale - 64))) != 0UL) noiseTilingScale = overrides.noiseTilingScale;

                if ((hi & (1UL << ((int)VfxParamBit.GravityMultiplier - 64))) != 0UL) gravityMultiplier = overrides.gravityMultiplier;
                if ((hi & (1UL << ((int)VfxParamBit.AirDrag - 64))) != 0UL) airDrag = overrides.airDrag;
                if ((hi & (1UL << ((int)VfxParamBit.BurstInitialSpeed - 64))) != 0UL) burstInitialSpeed = overrides.burstInitialSpeed;
                if ((hi & (1UL << ((int)VfxParamBit.AngularSpinSpeed - 64))) != 0UL) angularSpinSpeed = overrides.angularSpinSpeed;
                if ((hi & (1UL << ((int)VfxParamBit.BounceElasticity - 64))) != 0UL) bounceElasticity = overrides.bounceElasticity;
                if ((hi & (1UL << ((int)VfxParamBit.TurbulenceStrength - 64))) != 0UL) turbulenceStrength = overrides.turbulenceStrength;

                if ((hi & (1UL << ((int)VfxParamBit.QualityPreset - 64))) != 0UL) qualityPreset = overrides.qualityPreset;

                if ((hi & (1UL << ((int)VfxParamBit.HitStopMs - 64))) != 0UL) hitStopMs = overrides.hitStopMs;
                if ((hi & (1UL << ((int)VfxParamBit.SfxCueId - 64))) != 0UL) sfxCueId = overrides.sfxCueId;
                if ((hi & (1UL << ((int)VfxParamBit.DamageRadiusSyncRatio - 64))) != 0UL) damageRadiusSyncRatio = overrides.damageRadiusSyncRatio;
            }

            _overrideMaskLo |= lo;
            _overrideMaskHi |= hi;
            Sanitize();
        }

        // -----------------------------------------------------------------
        // String Key/Value Bridge (All 64 Parameters: Canonical, Legacy & Short)
        // -----------------------------------------------------------------

        public bool TrySetFloat(string paramId, float value)
        {
            if (string.IsNullOrWhiteSpace(paramId)) return false;
            string key = NormalizeKey(paramId);

            switch (key)
            {
                // 1. Spatial & Surface
                case "uniformscale":
                    uniformScale = ClampSafe(value, 0.1f, 10.0f, 1.0f);
                    SetOverrideBit(VfxParamBit.UniformScale);
                    return true;
                case "aoeradiusmeters":
                    aoeRadiusMeters = ClampSafe(value, 0.2f, 20.0f, 2.5f);
                    SetOverrideBit(VfxParamBit.AoeRadiusMeters);
                    return true;
                case "beamlengthmeters":
                    beamLengthMeters = ClampSafe(value, 0.5f, 60.0f, 4.0f);
                    SetOverrideBit(VfxParamBit.BeamLengthMeters);
                    return true;
                case "arcangledegrees":
                    arcAngleDegrees = ClampSafe(value, 30.0f, 360.0f, 240.0f);
                    SetOverrideBit(VfxParamBit.ArcAngleDegrees);
                    return true;
                case "heightscale":
                    heightScale = ClampSafe(value, 0.2f, 5.0f, 1.0f);
                    SetOverrideBit(VfxParamBit.HeightScale);
                    return true;
                case "yawoffsetdegrees":
                    yawOffsetDegrees = ClampSafe(value, -180.0f, 180.0f, 0.0f);
                    SetOverrideBit(VfxParamBit.YawOffsetDegrees);
                    return true;
                case "pitchoffsetdegrees":
                    pitchOffsetDegrees = ClampSafe(value, -90.0f, 90.0f, 0.0f);
                    SetOverrideBit(VfxParamBit.PitchOffsetDegrees);
                    return true;
                case "rolloffsetdegrees":
                    rollOffsetDegrees = ClampSafe(value, -180.0f, 180.0f, 0.0f);
                    SetOverrideBit(VfxParamBit.RollOffsetDegrees);
                    return true;
                case "surfaceoffsetmeters":
                    surfaceOffsetMeters = ClampSafe(value, 0.005f, 0.2f, 0.02f);
                    SetOverrideBit(VfxParamBit.SurfaceOffsetMeters);
                    return true;
                case "flipbookoriginuvy":
                    flipbookOriginUvY = ClampSafe(value, 0.0f, 1.0f, 0.21f);
                    SetOverrideBit(VfxParamBit.FlipbookOriginUvY);
                    return true;
                case "billboardmode":
                    billboardMode = SanitizeEnum((VfxBillboardMode)Mathf.RoundToInt(ClampSafe(value, 0f, 2f, 0f)), VfxBillboardMode.CameraFacingWorldUp, VfxBillboardMode.SurfacePlaneAligned);
                    SetOverrideBit(VfxParamBit.BillboardMode);
                    return true;
                case "surfacekind":
                    surfaceKind = SanitizeEnum((VfxSurfaceKind)Mathf.RoundToInt(ClampSafe(value, 0f, 7f, 0f)), VfxSurfaceKind.Default, VfxSurfaceKind.Energy);
                    SetOverrideBit(VfxParamBit.SurfaceKind);
                    return true;

                // 2. Timing & Choreography
                case "temposcale":
                    tempoScale = ClampSafe(value, 0.2f, 4.0f, 1.0f);
                    SetOverrideBit(VfxParamBit.TempoScale);
                    return true;
                case "startdelayseconds":
                    startDelaySeconds = ClampSafe(value, 0.0f, 5.0f, 0.0f);
                    SetOverrideBit(VfxParamBit.StartDelaySeconds);
                    return true;
                case "startduration":
                    startDuration = ClampSafe(value, 0.0f, 5.0f, 0.5f);
                    SetOverrideBit(VfxParamBit.StartDuration);
                    return true;
                case "loopduration":
                    loopDuration = ClampSafe(value, 0.0f, 60.0f, 1.5f);
                    SetOverrideBit(VfxParamBit.LoopDuration);
                    return true;
                case "endduration":
                    endDuration = ClampSafe(value, 0.05f, 5.0f, 0.6f);
                    SetOverrideBit(VfxParamBit.EndDuration);
                    return true;
                case "castduration":
                    castDuration = ClampSafe(value, 0.0f, 5.0f, 0.35f);
                    SetOverrideBit(VfxParamBit.CastDuration);
                    return true;
                case "travelspeedmeterspersec":
                    travelSpeedMetersPerSec = ClampSafe(value, 1.0f, 120.0f, 9.0f);
                    SetOverrideBit(VfxParamBit.TravelSpeedMetersPerSec);
                    return true;
                case "impactdelayseconds":
                    impactDelaySeconds = ClampSafe(value, 0.0f, 5.0f, 0.0f);
                    SetOverrideBit(VfxParamBit.ImpactDelaySeconds);
                    return true;
                case "fadeinratio":
                    fadeInRatio = ClampSafe(value, 0.01f, 0.8f, 0.15f);
                    SetOverrideBit(VfxParamBit.FadeInRatio);
                    return true;
                case "deterministicseed":
                    deterministicSeed = Mathf.Clamp(Mathf.RoundToInt(float.IsNaN(value) || float.IsInfinity(value) ? 1337f : value), 0, MaxDeterministicSeed);
                    SetOverrideBit(VfxParamBit.DeterministicSeed);
                    return true;

                // 3. Visual & Color Grading
                case "emissiongain":
                    emissionGain = ClampSafe(value, 0.0f, 8.0f, 1.0f);
                    SetOverrideBit(VfxParamBit.EmissionGain);
                    return true;
                case "alphascale":
                    alphaScale = ClampSafe(value, 0.0f, 3.0f, 1.0f);
                    SetOverrideBit(VfxParamBit.AlphaScale);
                    return true;
                case "hueshiftdegrees":
                    hueShiftDegrees = ClampSafe(value, -180.0f, 180.0f, 0.0f);
                    SetOverrideBit(VfxParamBit.HueShiftDegrees);
                    return true;
                case "saturationscale":
                    saturationScale = ClampSafe(value, 0.0f, 2.5f, 1.0f);
                    SetOverrideBit(VfxParamBit.SaturationScale);
                    return true;
                case "contrastgamma":
                    contrastGamma = ClampSafe(value, 0.3f, 3.0f, 1.0f);
                    SetOverrideBit(VfxParamBit.ContrastGamma);
                    return true;

                // 4. Shader & Material Stylization
                case "erosionsharpness":
                    erosionSharpness = ClampSafe(value, 0.05f, 2.0f, 0.35f);
                    SetOverrideBit(VfxParamBit.ErosionSharpness);
                    return true;
                case "erosionsoftness":
                    erosionSoftness = ClampSafe(value, 0.01f, 0.8f, 0.18f);
                    SetOverrideBit(VfxParamBit.ErosionSoftness);
                    return true;
                case "distortionstrength":
                    distortionStrength = ClampSafe(value, 0.0f, 2.0f, 1.0f);
                    SetOverrideBit(VfxParamBit.DistortionStrength);
                    return true;
                case "lightingresponse":
                    lightingResponse = ClampSafe(value, 0.0f, 3.0f, 1.2f);
                    SetOverrideBit(VfxParamBit.LightingResponse);
                    return true;
                case "ambientgistrength":
                    ambientGiStrength = ClampSafe(value, 0.0f, 2.0f, 0.55f);
                    SetOverrideBit(VfxParamBit.AmbientGiStrength);
                    return true;
                case "softparticlefade":
                    softParticleFade = ClampSafe(value, 0.01f, 3.0f, 0.35f);
                    SetOverrideBit(VfxParamBit.SoftParticleFade);
                    return true;
                case "fresnelpower":
                    fresnelPower = ClampSafe(value, 0.5f, 8.0f, 2.2f);
                    SetOverrideBit(VfxParamBit.FresnelPower);
                    return true;
                case "flowscrollspeedu":
                    flowScrollSpeedU = ClampSafe(value, -5.0f, 5.0f, 0.0f);
                    SetOverrideBit(VfxParamBit.FlowScrollSpeedU);
                    return true;
                case "flowscrollspeedv":
                    flowScrollSpeedV = ClampSafe(value, -5.0f, 5.0f, 0.45f);
                    SetOverrideBit(VfxParamBit.FlowScrollSpeedV);
                    return true;
                case "noisetilingscale":
                    noiseTilingScale = ClampSafe(value, 0.2f, 8.0f, 1.0f);
                    SetOverrideBit(VfxParamBit.NoiseTilingScale);
                    return true;

                // 5. Physics & Kinematics
                case "gravitymultiplier":
                    gravityMultiplier = ClampSafe(value, -2.0f, 5.0f, 1.0f);
                    SetOverrideBit(VfxParamBit.GravityMultiplier);
                    return true;
                case "airdrag":
                    airDrag = ClampSafe(value, 0.0f, 10.0f, 0.4f);
                    SetOverrideBit(VfxParamBit.AirDrag);
                    return true;
                case "burstinitialspeed":
                    burstInitialSpeed = ClampSafe(value, 0.0f, 30.0f, 4.5f);
                    SetOverrideBit(VfxParamBit.BurstInitialSpeed);
                    return true;
                case "angularspinspeed":
                    angularSpinSpeed = ClampSafe(value, -720.0f, 720.0f, 90.0f);
                    SetOverrideBit(VfxParamBit.AngularSpinSpeed);
                    return true;
                case "bounceelasticity":
                    bounceElasticity = ClampSafe(value, 0.0f, 1.0f, 0.35f);
                    SetOverrideBit(VfxParamBit.BounceElasticity);
                    return true;
                case "turbulencestrength":
                    turbulenceStrength = ClampSafe(value, 0.0f, 5.0f, 0.6f);
                    SetOverrideBit(VfxParamBit.TurbulenceStrength);
                    return true;

                // 6. Lighting & Post-FX Feedback
                case "enabledynamiclight":
                    enableDynamicLight = value >= 0.5f;
                    SetOverrideBit(VfxParamBit.EnableDynamicLight);
                    return true;
                case "lightintensityscale":
                    lightIntensityScale = ClampSafe(value, 0.0f, 4.0f, 1.0f);
                    SetOverrideBit(VfxParamBit.LightIntensityScale);
                    return true;
                case "lightrangescale":
                    lightRangeScale = ClampSafe(value, 0.2f, 4.0f, 1.0f);
                    SetOverrideBit(VfxParamBit.LightRangeScale);
                    return true;
                case "enablecamerashake":
                    enableCameraShake = value >= 0.5f;
                    SetOverrideBit(VfxParamBit.EnableCameraShake);
                    return true;
                case "camerashakeamplitude":
                    cameraShakeAmplitude = ClampSafe(value, 0.0f, 0.5f, 0.06f);
                    SetOverrideBit(VfxParamBit.CameraShakeAmplitude);
                    return true;
                case "camerashakeduration":
                    cameraShakeDuration = ClampSafe(value, 0.0f, 1.0f, 0.16f);
                    SetOverrideBit(VfxParamBit.CameraShakeDuration);
                    return true;

                // 7. Platform Quality & LOD
                case "qualitypreset":
                    qualityPreset = SanitizeEnum((VfxQualityPreset)Mathf.RoundToInt(ClampSafe(value, 0f, 4f, 1f)), VfxQualityPreset.PC_Ultra, VfxQualityPreset.WebGL_Lite);
                    SetOverrideBit(VfxParamBit.QualityPreset);
                    return true;
                case "lodtier":
                    lodTier = SanitizeEnum((VfxLodTier)Mathf.RoundToInt(ClampSafe(value, 0f, 2f, 0f)), VfxLodTier.High, VfxLodTier.Low);
                    SetOverrideBit(VfxParamBit.LodTier);
                    if (lodTier == VfxLodTier.Low)
                    {
                        particleRateMultiplier = Mathf.Min(particleRateMultiplier, LowLodMaxParticleRateMultiplier);
                    }
                    return true;
                case "particleratemultiplier":
                    particleRateMultiplier = ClampSafe(value, 0.0f, 2.0f, 1.0f);
                    if (lodTier == VfxLodTier.Low)
                    {
                        particleRateMultiplier = Mathf.Min(particleRateMultiplier, LowLodMaxParticleRateMultiplier);
                    }
                    SetOverrideBit(VfxParamBit.ParticleRateMultiplier);
                    return true;
                case "enabledistortionpass":
                    enableDistortionPass = value >= 0.5f;
                    SetOverrideBit(VfxParamBit.EnableDistortionPass);
                    return true;
                case "enabledebris":
                    enableDebris = value >= 0.5f;
                    SetOverrideBit(VfxParamBit.EnableDebris);
                    return true;
                case "enabledecal":
                    enableDecal = value >= 0.5f;
                    SetOverrideBit(VfxParamBit.EnableDecal);
                    return true;

                // 8. Gameplay & Audio Hooks
                case "decallifetimeseconds":
                    decalLifetimeSeconds = ClampSafe(value, 0.2f, 30.0f, 3.0f);
                    SetOverrideBit(VfxParamBit.DecalLifetimeSeconds);
                    return true;
                case "hitstopms":
                    hitStopMs = ClampSafe(value, 0.0f, 250.0f, 0.0f);
                    SetOverrideBit(VfxParamBit.HitStopMs);
                    return true;
                case "sfxcueid":
                    sfxCueId = Mathf.Clamp(Mathf.RoundToInt(float.IsNaN(value) || float.IsInfinity(value) ? 0f : value), 0, 9999);
                    SetOverrideBit(VfxParamBit.SfxCueId);
                    return true;
                case "damageradiussyncratio":
                    damageRadiusSyncRatio = ClampSafe(value, 0.5f, 2.0f, 1.0f);
                    SetOverrideBit(VfxParamBit.DamageRadiusSyncRatio);
                    return true;

                default:
                    return false;
            }
        }

        public readonly bool TryGetFloat(string paramId, out float value)
        {
            value = 0f;
            if (string.IsNullOrWhiteSpace(paramId)) return false;
            string key = NormalizeKey(paramId);

            switch (key)
            {
                // 1. Spatial & Surface
                case "uniformscale": value = uniformScale; return true;
                case "aoeradiusmeters": value = aoeRadiusMeters; return true;
                case "beamlengthmeters": value = beamLengthMeters; return true;
                case "arcangledegrees": value = arcAngleDegrees; return true;
                case "heightscale": value = heightScale; return true;
                case "yawoffsetdegrees": value = yawOffsetDegrees; return true;
                case "pitchoffsetdegrees": value = pitchOffsetDegrees; return true;
                case "rolloffsetdegrees": value = rollOffsetDegrees; return true;
                case "surfaceoffsetmeters": value = surfaceOffsetMeters; return true;
                case "flipbookoriginuvy": value = flipbookOriginUvY; return true;
                case "billboardmode": value = (int)billboardMode; return true;
                case "surfacekind": value = (int)surfaceKind; return true;

                // 2. Timing & Choreography
                case "temposcale": value = tempoScale; return true;
                case "startdelayseconds": value = startDelaySeconds; return true;
                case "startduration": value = startDuration; return true;
                case "loopduration": value = loopDuration; return true;
                case "endduration": value = endDuration; return true;
                case "castduration": value = castDuration; return true;
                case "travelspeedmeterspersec": value = travelSpeedMetersPerSec; return true;
                case "impactdelayseconds": value = impactDelaySeconds; return true;
                case "fadeinratio": value = fadeInRatio; return true;
                case "deterministicseed": value = deterministicSeed; return true;

                // 3. Visual & Color Grading
                case "emissiongain": value = emissionGain; return true;
                case "alphascale": value = alphaScale; return true;
                case "hueshiftdegrees": value = hueShiftDegrees; return true;
                case "saturationscale": value = saturationScale; return true;
                case "contrastgamma": value = contrastGamma; return true;

                // 4. Shader & Material Stylization
                case "erosionsharpness": value = erosionSharpness; return true;
                case "erosionsoftness": value = erosionSoftness; return true;
                case "distortionstrength": value = distortionStrength; return true;
                case "lightingresponse": value = lightingResponse; return true;
                case "ambientgistrength": value = ambientGiStrength; return true;
                case "softparticlefade": value = softParticleFade; return true;
                case "fresnelpower": value = fresnelPower; return true;
                case "flowscrollspeedu": value = flowScrollSpeedU; return true;
                case "flowscrollspeedv": value = flowScrollSpeedV; return true;
                case "noisetilingscale": value = noiseTilingScale; return true;

                // 5. Physics & Kinematics
                case "gravitymultiplier": value = gravityMultiplier; return true;
                case "airdrag": value = airDrag; return true;
                case "burstinitialspeed": value = burstInitialSpeed; return true;
                case "angularspinspeed": value = angularSpinSpeed; return true;
                case "bounceelasticity": value = bounceElasticity; return true;
                case "turbulencestrength": value = turbulenceStrength; return true;

                // 6. Lighting & Post-FX Feedback
                case "enabledynamiclight": value = enableDynamicLight ? 1f : 0f; return true;
                case "lightintensityscale": value = lightIntensityScale; return true;
                case "lightrangescale": value = lightRangeScale; return true;
                case "enablecamerashake": value = enableCameraShake ? 1f : 0f; return true;
                case "camerashakeamplitude": value = cameraShakeAmplitude; return true;
                case "camerashakeduration": value = cameraShakeDuration; return true;

                // 7. Platform Quality & LOD
                case "qualitypreset": value = (int)qualityPreset; return true;
                case "lodtier": value = (int)lodTier; return true;
                case "particleratemultiplier": value = particleRateMultiplier; return true;
                case "enabledistortionpass": value = enableDistortionPass ? 1f : 0f; return true;
                case "enabledebris": value = enableDebris ? 1f : 0f; return true;
                case "enabledecal": value = enableDecal ? 1f : 0f; return true;

                // 8. Gameplay & Audio Hooks
                case "decallifetimeseconds": value = decalLifetimeSeconds; return true;
                case "hitstopms": value = hitStopMs; return true;
                case "sfxcueid": value = sfxCueId; return true;
                case "damageradiussyncratio": value = damageRadiusSyncRatio; return true;

                default:
                    return false;
            }
        }

        public bool TrySetInt(string paramId, int value)
        {
            if (string.IsNullOrWhiteSpace(paramId)) return false;
            string key = NormalizeKey(paramId);

            switch (key)
            {
                case "deterministicseed":
                    deterministicSeed = Mathf.Clamp(value, 0, MaxDeterministicSeed);
                    SetOverrideBit(VfxParamBit.DeterministicSeed);
                    return true;
                case "sfxcueid":
                    sfxCueId = Mathf.Clamp(value, 0, 9999);
                    SetOverrideBit(VfxParamBit.SfxCueId);
                    return true;
                case "billboardmode":
                    billboardMode = SanitizeEnum((VfxBillboardMode)value, VfxBillboardMode.CameraFacingWorldUp, VfxBillboardMode.SurfacePlaneAligned);
                    SetOverrideBit(VfxParamBit.BillboardMode);
                    return true;
                case "surfacekind":
                    surfaceKind = SanitizeEnum((VfxSurfaceKind)value, VfxSurfaceKind.Default, VfxSurfaceKind.Energy);
                    SetOverrideBit(VfxParamBit.SurfaceKind);
                    return true;
                case "qualitypreset":
                    qualityPreset = SanitizeEnum((VfxQualityPreset)value, VfxQualityPreset.PC_Ultra, VfxQualityPreset.WebGL_Lite);
                    SetOverrideBit(VfxParamBit.QualityPreset);
                    return true;
                case "lodtier":
                    lodTier = SanitizeEnum((VfxLodTier)value, VfxLodTier.High, VfxLodTier.Low);
                    SetOverrideBit(VfxParamBit.LodTier);
                    if (lodTier == VfxLodTier.Low)
                    {
                        particleRateMultiplier = Mathf.Min(particleRateMultiplier, LowLodMaxParticleRateMultiplier);
                    }
                    return true;
                default:
                    return TrySetFloat(paramId, value);
            }
        }

        public readonly bool TryGetInt(string paramId, out int value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(paramId)) return false;
            string key = NormalizeKey(paramId);

            switch (key)
            {
                case "deterministicseed": value = deterministicSeed; return true;
                case "sfxcueid": value = sfxCueId; return true;
                case "billboardmode": value = (int)billboardMode; return true;
                case "surfacekind": value = (int)surfaceKind; return true;
                case "qualitypreset": value = (int)qualityPreset; return true;
                case "lodtier": value = (int)lodTier; return true;
                default:
                    if (TryGetFloat(paramId, out float f))
                    {
                        value = Mathf.RoundToInt(f);
                        return true;
                    }
                    return false;
            }
        }

        public bool TrySetBool(string paramId, bool value)
        {
            if (string.IsNullOrWhiteSpace(paramId)) return false;
            string key = NormalizeKey(paramId);

            switch (key)
            {
                case "enabledynamiclight":
                    enableDynamicLight = value;
                    SetOverrideBit(VfxParamBit.EnableDynamicLight);
                    return true;
                case "enablecamerashake":
                    enableCameraShake = value;
                    SetOverrideBit(VfxParamBit.EnableCameraShake);
                    return true;
                case "enabledistortionpass":
                    enableDistortionPass = value;
                    SetOverrideBit(VfxParamBit.EnableDistortionPass);
                    return true;
                case "enabledebris":
                    enableDebris = value;
                    SetOverrideBit(VfxParamBit.EnableDebris);
                    return true;
                case "enabledecal":
                    enableDecal = value;
                    SetOverrideBit(VfxParamBit.EnableDecal);
                    return true;
                default:
                    return false;
            }
        }

        public readonly bool TryGetBool(string paramId, out bool value)
        {
            value = false;
            if (string.IsNullOrWhiteSpace(paramId)) return false;
            string key = NormalizeKey(paramId);

            switch (key)
            {
                case "enabledynamiclight": value = enableDynamicLight; return true;
                case "enablecamerashake": value = enableCameraShake; return true;
                case "enabledistortionpass": value = enableDistortionPass; return true;
                case "enabledebris": value = enableDebris; return true;
                case "enabledecal": value = enableDecal; return true;
                default:
                    return false;
            }
        }

        public bool TrySetColor(string paramId, Color value)
        {
            if (string.IsNullOrWhiteSpace(paramId)) return false;
            string key = NormalizeKey(paramId);

            switch (key)
            {
                case "primarycolorhdr":
                    primaryColorHdr = SanitizeHdrColor(value);
                    SetOverrideBit(VfxParamBit.PrimaryColorHdr);
                    return true;
                case "secondarycolorhdr":
                    secondaryColorHdr = SanitizeHdrColor(value);
                    SetOverrideBit(VfxParamBit.SecondaryColorHdr);
                    return true;
                case "tertiaryaccentcolorhdr":
                    tertiaryAccentColorHdr = SanitizeHdrColor(value);
                    SetOverrideBit(VfxParamBit.TertiaryAccentColorHdr);
                    return true;
                case "smokealbedotint":
                    smokeAlbedoTint = SanitizeLdrColor(value, 0.32f, 0.29f, 0.30f);
                    SetOverrideBit(VfxParamBit.SmokeAlbedoTint);
                    return true;
                case "smokeshadowtint":
                    smokeShadowTint = SanitizeLdrColor(value, 0.06f, 0.05f, 0.07f);
                    SetOverrideBit(VfxParamBit.SmokeShadowTint);
                    return true;
                default:
                    return false;
            }
        }

        public readonly bool TryGetColor(string paramId, out Color value)
        {
            value = Color.clear;
            if (string.IsNullOrWhiteSpace(paramId)) return false;
            string key = NormalizeKey(paramId);

            switch (key)
            {
                case "primarycolorhdr": value = primaryColorHdr; return true;
                case "secondarycolorhdr": value = secondaryColorHdr; return true;
                case "tertiaryaccentcolorhdr": value = tertiaryAccentColorHdr; return true;
                case "smokealbedotint": value = smokeAlbedoTint; return true;
                case "smokeshadowtint": value = smokeShadowTint; return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Exports all 64 active parameters and 128-bit override metadata using standard Unity <see cref="JsonUtility"/>
        /// (zero third-party dependencies) for AI debugging, telemetry, and runtime inspection.
        /// </summary>
        public readonly string ToJsonSummary(bool prettyPrint = true)
        {
            var overridden = new List<string>(16);
            var descriptors = VfxParameterSchemaRegistry.GetAllDescriptors();
            for (int i = 0; i < descriptors.Count; i++)
            {
                if (HasOverride(descriptors[i].id))
                {
                    overridden.Add(descriptors[i].id);
                }
            }

            var snapshot = new VfxParameterJsonSummary
            {
                schemaVersion = VfxParameterSchemaRegistry.SchemaVersion,
                overrideMaskHex = OverrideMask128.ToHexString(),
                overrideMaskLo = _overrideMaskLo,
                overrideMaskHi = _overrideMaskHi,
                overriddenParamIds = overridden.ToArray(),

                // 1. Spatial & Surface
                uniformScale = uniformScale,
                aoeRadiusMeters = aoeRadiusMeters,
                beamLengthMeters = beamLengthMeters,
                arcAngleDegrees = arcAngleDegrees,
                heightScale = heightScale,
                yawOffsetDegrees = yawOffsetDegrees,
                pitchOffsetDegrees = pitchOffsetDegrees,
                rollOffsetDegrees = rollOffsetDegrees,
                surfaceOffsetMeters = surfaceOffsetMeters,
                flipbookOriginUvY = flipbookOriginUvY,
                billboardMode = billboardMode.ToString(),
                surfaceKind = surfaceKind.ToString(),

                // 2. Timing & Choreography
                tempoScale = tempoScale,
                startDelaySeconds = startDelaySeconds,
                startDuration = startDuration,
                loopDuration = loopDuration,
                endDuration = endDuration,
                castDuration = castDuration,
                travelSpeedMetersPerSec = travelSpeedMetersPerSec,
                impactDelaySeconds = impactDelaySeconds,
                fadeInRatio = fadeInRatio,
                deterministicSeed = deterministicSeed,

                // 3. Visual & Color Grading
                primaryColorHdr = primaryColorHdr,
                secondaryColorHdr = secondaryColorHdr,
                tertiaryAccentColorHdr = tertiaryAccentColorHdr,
                smokeAlbedoTint = smokeAlbedoTint,
                smokeShadowTint = smokeShadowTint,
                emissionGain = emissionGain,
                alphaScale = alphaScale,
                hueShiftDegrees = hueShiftDegrees,
                saturationScale = saturationScale,
                contrastGamma = contrastGamma,

                // 4. Shader & Material Stylization
                erosionSharpness = erosionSharpness,
                erosionSoftness = erosionSoftness,
                distortionStrength = distortionStrength,
                lightingResponse = lightingResponse,
                ambientGiStrength = ambientGiStrength,
                softParticleFade = softParticleFade,
                fresnelPower = fresnelPower,
                flowScrollSpeedU = flowScrollSpeedU,
                flowScrollSpeedV = flowScrollSpeedV,
                noiseTilingScale = noiseTilingScale,

                // 5. Physics & Kinematics
                gravityMultiplier = gravityMultiplier,
                airDrag = airDrag,
                burstInitialSpeed = burstInitialSpeed,
                angularSpinSpeed = angularSpinSpeed,
                bounceElasticity = bounceElasticity,
                turbulenceStrength = turbulenceStrength,

                // 6. Lighting & Post-FX Feedback
                enableDynamicLight = enableDynamicLight,
                lightIntensityScale = lightIntensityScale,
                lightRangeScale = lightRangeScale,
                enableCameraShake = enableCameraShake,
                cameraShakeAmplitude = cameraShakeAmplitude,
                cameraShakeDuration = cameraShakeDuration,

                // 7. Platform Quality & LOD
                qualityPreset = qualityPreset.ToString(),
                lodTier = lodTier.ToString(),
                particleRateMultiplier = particleRateMultiplier,
                enableDistortionPass = enableDistortionPass,
                enableDebris = enableDebris,
                enableDecal = enableDecal,

                // 8. Gameplay & Audio Hooks
                decalLifetimeSeconds = decalLifetimeSeconds,
                hitStopMs = hitStopMs,
                sfxCueId = sfxCueId,
                damageRadiusSyncRatio = damageRadiusSyncRatio
            };

            return JsonUtility.ToJson(snapshot, prettyPrint);
        }

        [Serializable]
        private struct VfxParameterJsonSummary
        {
            public string schemaVersion;
            public string overrideMaskHex;
            public ulong overrideMaskLo;
            public ulong overrideMaskHi;
            public string[] overriddenParamIds;

            public float uniformScale;
            public float aoeRadiusMeters;
            public float beamLengthMeters;
            public float arcAngleDegrees;
            public float heightScale;
            public float yawOffsetDegrees;
            public float pitchOffsetDegrees;
            public float rollOffsetDegrees;
            public float surfaceOffsetMeters;
            public float flipbookOriginUvY;
            public string billboardMode;
            public string surfaceKind;

            public float tempoScale;
            public float startDelaySeconds;
            public float startDuration;
            public float loopDuration;
            public float endDuration;
            public float castDuration;
            public float travelSpeedMetersPerSec;
            public float impactDelaySeconds;
            public float fadeInRatio;
            public int deterministicSeed;

            public Color primaryColorHdr;
            public Color secondaryColorHdr;
            public Color tertiaryAccentColorHdr;
            public Color smokeAlbedoTint;
            public Color smokeShadowTint;
            public float emissionGain;
            public float alphaScale;
            public float hueShiftDegrees;
            public float saturationScale;
            public float contrastGamma;

            public float erosionSharpness;
            public float erosionSoftness;
            public float distortionStrength;
            public float lightingResponse;
            public float ambientGiStrength;
            public float softParticleFade;
            public float fresnelPower;
            public float flowScrollSpeedU;
            public float flowScrollSpeedV;
            public float noiseTilingScale;

            public float gravityMultiplier;
            public float airDrag;
            public float burstInitialSpeed;
            public float angularSpinSpeed;
            public float bounceElasticity;
            public float turbulenceStrength;

            public bool enableDynamicLight;
            public float lightIntensityScale;
            public float lightRangeScale;
            public bool enableCameraShake;
            public float cameraShakeAmplitude;
            public float cameraShakeDuration;

            public string qualityPreset;
            public string lodTier;
            public float particleRateMultiplier;
            public bool enableDistortionPass;
            public bool enableDebris;
            public bool enableDecal;

            public float decalLifetimeSeconds;
            public float hitStopMs;
            public int sfxCueId;
            public float damageRadiusSyncRatio;
        }

        private static string NormalizeKey(string paramId)
        {
            string trimmed = paramId.Trim();
            int dot = trimmed.LastIndexOf('.');
            if (dot >= 0 && dot + 1 < trimmed.Length)
            {
                trimmed = trimmed.Substring(dot + 1);
            }
            return trimmed.ToLowerInvariant();
        }

        private static float ClampSafe(float value, float min, float max, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return fallback;
            }
            return Mathf.Clamp(value, min, max);
        }

        private static Color SanitizeHdrColor(Color c)
        {
            return new Color(
                ClampSafe(c.r, 0f, 32f, 1f),
                ClampSafe(c.g, 0f, 32f, 1f),
                ClampSafe(c.b, 0f, 32f, 1f),
                ClampSafe(c.a, 0f, 1f, 1f));
        }

        private static Color SanitizeLdrColor(Color c, float defR, float defG, float defB)
        {
            return new Color(
                ClampSafe(c.r, 0f, 1f, defR),
                ClampSafe(c.g, 0f, 1f, defG),
                ClampSafe(c.b, 0f, 1f, defB),
                ClampSafe(c.a, 0f, 1f, 1f));
        }

        private static TEnum SanitizeEnum<TEnum>(TEnum value, TEnum min, TEnum max) where TEnum : struct, Enum
        {
            int iv = Convert.ToInt32(value);
            int imin = Convert.ToInt32(min);
            int imax = Convert.ToInt32(max);
            if (iv < imin || iv > imax) return min;
            return value;
        }
    }
}
