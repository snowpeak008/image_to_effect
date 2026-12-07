using System;
using System.Collections.Generic;
using UnityEngine;

namespace VFXForge.Core.Layer3
{
    /// <summary>
    /// Runtime value type for a self-describing VFX-Forge parameter.
    /// </summary>
    public enum VfxParamType
    {
        Float = 0,
        Int = 1,
        Bool = 2,
        Color = 3,
        ColorHdr = 4,
        Enum = 5
    }

    /// <summary>
    /// Physical surface classification passed from gameplay hit detection for material-aware VFX response.
    /// </summary>
    public enum VfxSurfaceKind
    {
        Default = 0,
        Stone = 1,
        Metal = 2,
        Wood = 3,
        Flesh = 4,
        Water = 5,
        Ground = 6,
        Energy = 7
    }

    /// <summary>
    /// Runtime performance LOD tier for particle density and secondary pass throttling.
    /// </summary>
    public enum VfxLodTier
    {
        High = 0,
        Medium = 1,
        Low = 2
    }

    /// <summary>
    /// Five-tier platform quality preset controlling default LOD, particle budget, dynamic lighting, and pass toggles.
    /// </summary>
    public enum VfxQualityPreset
    {
        PC_Ultra = 0,
        Console_High = 1,
        Mobile_Mid = 2,
        Mobile_Low = 3,
        WebGL_Lite = 4
    }

    /// <summary>
    /// Self-describing metadata record for a single VFX-Forge runtime parameter.
    /// Used by Editor inspectors, JSON schema exporters, MCP bridges, and AI coding assistants.
    /// </summary>
    [Serializable]
    public struct VfxParameterDescriptor
    {
        public string id;
        public VfxParamType type;
        public string category;
        public string description;
        public float minValue;
        public float maxValue;
        public float defaultValue;
        public string unit;

        public VfxParameterDescriptor(
            string id,
            VfxParamType type,
            string category,
            string description,
            float minValue,
            float maxValue,
            float defaultValue,
            string unit)
        {
            this.id = id;
            this.type = type;
            this.category = category;
            this.description = description;
            this.minValue = minValue;
            this.maxValue = maxValue;
            this.defaultValue = defaultValue;
            this.unit = unit;
        }
    }

    [Serializable]
    internal struct VfxParameterSchemaEnvelope
    {
        public string schemaVersion;
        public int parameterCount;
        public VfxParameterDescriptor[] parameters;
    }

    /// <summary>
    /// Authoritative static registry of all 64 self-describing VFX-Forge v2.0 runtime parameters across 8 domains.
    /// </summary>
    public static class VfxParameterSchemaRegistry
    {
        public const string SchemaVersion = "2.0.0";
        public const int ParameterCount = 64;

        public const string CategorySpatial = "Spatial & Surface";
        public const string CategoryTiming = "Timing & Choreography";
        public const string CategoryVisual = "Visual & Color Grading";
        public const string CategoryShader = "Shader & Material Stylization";
        public const string CategoryPhysics = "Physics & Kinematics";
        public const string CategoryFeedback = "Lighting & Post-FX Feedback";
        public const string CategoryQuality = "Platform Quality & LOD";
        public const string CategoryGameplay = "Gameplay & Audio Hooks";

        private static readonly string[] OrderedCategoryNames = new[]
        {
            CategorySpatial,
            CategoryTiming,
            CategoryVisual,
            CategoryShader,
            CategoryPhysics,
            CategoryFeedback,
            CategoryQuality,
            CategoryGameplay
        };

        private static readonly VfxParameterDescriptor[] AllDescriptors = new[]
        {
            // 1. Spatial & Surface (12)
            new VfxParameterDescriptor(
                VfxParamId.UniformScale, VfxParamType.Float, CategorySpatial,
                "Uniform root transform scale multiplier applied to the entire VFX instance.",
                0.1f, 10.0f, 1.0f, "ratio"),
            new VfxParameterDescriptor(
                VfxParamId.AoeRadiusMeters, VfxParamType.Float, CategorySpatial,
                "Target AoE / shockwave / shield radius in meters; keeps Ground Decal locked within Layer 4 1.0~1.3x ratio.",
                0.2f, 20.0f, 2.5f, "m"),
            new VfxParameterDescriptor(
                VfxParamId.BeamLengthMeters, VfxParamType.Float, CategorySpatial,
                "Projectile trajectory or continuous beam reach length in meters.",
                0.5f, 60.0f, 4.0f, "m"),
            new VfxParameterDescriptor(
                VfxParamId.ArcAngleDegrees, VfxParamType.Float, CategorySpatial,
                "Slash or radial sweep angular span in degrees.",
                30.0f, 360.0f, 240.0f, "deg"),
            new VfxParameterDescriptor(
                VfxParamId.HeightScale, VfxParamType.Float, CategorySpatial,
                "Vertical Y-axis height scale multiplier applied on top of uniformScale for pillars, plumes, and domes.",
                0.2f, 5.0f, 1.0f, "ratio"),
            new VfxParameterDescriptor(
                VfxParamId.YawOffsetDegrees, VfxParamType.Float, CategorySpatial,
                "Additional local yaw (Y-axis) rotation offset in degrees.",
                -180.0f, 180.0f, 0.0f, "deg"),
            new VfxParameterDescriptor(
                VfxParamId.PitchOffsetDegrees, VfxParamType.Float, CategorySpatial,
                "Additional local pitch (X-axis) rotation offset in degrees.",
                -90.0f, 90.0f, 0.0f, "deg"),
            new VfxParameterDescriptor(
                VfxParamId.RollOffsetDegrees, VfxParamType.Float, CategorySpatial,
                "Additional local roll (Z-axis) rotation offset in degrees for diagonal slashes and tilted vortices.",
                -180.0f, 180.0f, 0.0f, "deg"),
            new VfxParameterDescriptor(
                VfxParamId.SurfaceOffsetMeters, VfxParamType.Float, CategorySpatial,
                "Outward offset along HitNormal in meters to prevent Z-fighting on flush surface decals.",
                0.005f, 0.2f, 0.02f, "m"),
            new VfxParameterDescriptor(
                VfxParamId.FlipbookOriginUvY, VfxParamType.Float, CategorySpatial,
                "Normalized UV Y pivot coordinate of the flipbook eruption origin (0=bottom, 1=top).",
                0.0f, 1.0f, 0.21f, "uv"),
            new VfxParameterDescriptor(
                VfxParamId.BillboardMode, VfxParamType.Enum, CategorySpatial,
                "Volumetric billboard orientation policy: 0=CameraFacingWorldUp, 1=NormalAxisLocked, 2=SurfacePlaneAligned.",
                0.0f, 2.0f, 0.0f, "enum"),
            new VfxParameterDescriptor(
                VfxParamId.SurfaceKind, VfxParamType.Enum, CategorySpatial,
                "Struck surface material kind: 0=Default, 1=Stone, 2=Metal, 3=Wood, 4=Flesh, 5=Water, 6=Ground, 7=Energy.",
                0.0f, 7.0f, 0.0f, "enum"),

            // 2. Timing & Choreography (10)
            new VfxParameterDescriptor(
                VfxParamId.TempoScale, VfxParamType.Float, CategoryTiming,
                "Global playback speed multiplier affecting director timeline, cues, and particle simulation speed.",
                0.2f, 4.0f, 1.0f, "x"),
            new VfxParameterDescriptor(
                VfxParamId.StartDelaySeconds, VfxParamType.Float, CategoryTiming,
                "Pre-playback hold delay in seconds before the director enters its active timeline.",
                0.0f, 5.0f, 0.0f, "s"),
            new VfxParameterDescriptor(
                VfxParamId.StartDuration, VfxParamType.Float, CategoryTiming,
                "Start / emergence phase duration in seconds for StartLoopEnd lifecycles.",
                0.0f, 5.0f, 0.5f, "s"),
            new VfxParameterDescriptor(
                VfxParamId.LoopDuration, VfxParamType.Float, CategoryTiming,
                "Loop hold duration in seconds; set to 0 for infinite sustained loop until StopLoop() is called.",
                0.0f, 60.0f, 1.5f, "s"),
            new VfxParameterDescriptor(
                VfxParamId.EndDuration, VfxParamType.Float, CategoryTiming,
                "End / dissolve phase duration in seconds after Loop finishes or StopLoop() is invoked.",
                0.05f, 5.0f, 0.6f, "s"),
            new VfxParameterDescriptor(
                VfxParamId.CastDuration, VfxParamType.Float, CategoryTiming,
                "Cast / anticipation charge duration in seconds for CastTravelImpact lifecycles.",
                0.0f, 5.0f, 0.35f, "s"),
            new VfxParameterDescriptor(
                VfxParamId.TravelSpeedMetersPerSec, VfxParamType.Float, CategoryTiming,
                "Projectile flight speed in meters per second used to derive travel duration from span.",
                1.0f, 120.0f, 9.0f, "m/s"),
            new VfxParameterDescriptor(
                VfxParamId.ImpactDelaySeconds, VfxParamType.Float, CategoryTiming,
                "Additional delay in seconds before impact phase / impact cues trigger.",
                0.0f, 5.0f, 0.0f, "s"),
            new VfxParameterDescriptor(
                VfxParamId.FadeInRatio, VfxParamType.Float, CategoryTiming,
                "Normalized cue fade-in ramp fraction (0.01..0.8) for smooth alpha emergence.",
                0.01f, 0.8f, 0.15f, "ratio"),
            new VfxParameterDescriptor(
                VfxParamId.DeterministicSeed, VfxParamType.Int, CategoryTiming,
                "Deterministic PRNG seed assigned across all child ParticleSystems for reproducible playback.",
                0.0f, 999999.0f, 1337.0f, "seed"),

            // 3. Visual & Color Grading (10)
            new VfxParameterDescriptor(
                VfxParamId.PrimaryColorHdr, VfxParamType.ColorHdr, CategoryVisual,
                "Primary HDR emissive color applied via MaterialPropertyBlock (zero material instance leak).",
                0.0f, 16.0f, 1.0f, "hdr_rgba"),
            new VfxParameterDescriptor(
                VfxParamId.SecondaryColorHdr, VfxParamType.ColorHdr, CategoryVisual,
                "Secondary HDR rim / cooled ember color applied via MaterialPropertyBlock.",
                0.0f, 16.0f, 1.0f, "hdr_rgba"),
            new VfxParameterDescriptor(
                VfxParamId.TertiaryAccentColorHdr, VfxParamType.ColorHdr, CategoryVisual,
                "Tertiary accent / white-hot core HDR color applied via MaterialPropertyBlock (_CoreHotColor / _TertiaryColor).",
                0.0f, 16.0f, 1.0f, "hdr_rgba"),
            new VfxParameterDescriptor(
                VfxParamId.SmokeAlbedoTint, VfxParamType.Color, CategoryVisual,
                "6-Way lit smoke base albedo tint applied via MaterialPropertyBlock.",
                0.0f, 1.0f, 0.32f, "rgba"),
            new VfxParameterDescriptor(
                VfxParamId.SmokeShadowTint, VfxParamType.Color, CategoryVisual,
                "6-Way lit smoke shadow / underside dark tint applied via MaterialPropertyBlock (_ShadowTint).",
                0.0f, 1.0f, 0.06f, "rgba"),
            new VfxParameterDescriptor(
                VfxParamId.EmissionGain, VfxParamType.Float, CategoryVisual,
                "Multiplier applied to shader emission intensity (_EmissionIntensity / _EmissionGain).",
                0.0f, 8.0f, 1.0f, "x"),
            new VfxParameterDescriptor(
                VfxParamId.AlphaScale, VfxParamType.Float, CategoryVisual,
                "Global opacity / alpha multiplier applied across transparent renderers.",
                0.0f, 3.0f, 1.0f, "x"),
            new VfxParameterDescriptor(
                VfxParamId.HueShiftDegrees, VfxParamType.Float, CategoryVisual,
                "Runtime HSV hue rotation in degrees applied in shader color grading (_HueShiftDegrees).",
                -180.0f, 180.0f, 0.0f, "deg"),
            new VfxParameterDescriptor(
                VfxParamId.SaturationScale, VfxParamType.Float, CategoryVisual,
                "Runtime color saturation multiplier applied in shader color grading (_SaturationScale).",
                0.0f, 2.5f, 1.0f, "x"),
            new VfxParameterDescriptor(
                VfxParamId.ContrastGamma, VfxParamType.Float, CategoryVisual,
                "Runtime contrast gamma curve exponent applied in shader color grading (_ContrastGamma).",
                0.3f, 3.0f, 1.0f, "gamma"),

            // 4. Shader & Material Stylization (10)
            new VfxParameterDescriptor(
                VfxParamId.ErosionSharpness, VfxParamType.Float, CategoryShader,
                "Dissolve / erosion edge sharpness (higher values produce crisper alpha cutout edges).",
                0.05f, 2.0f, 0.35f, "ratio"),
            new VfxParameterDescriptor(
                VfxParamId.ErosionSoftness, VfxParamType.Float, CategoryShader,
                "Direct dissolve / erosion edge feather width written to _ErosionSoftness.",
                0.01f, 0.8f, 0.18f, "ratio"),
            new VfxParameterDescriptor(
                VfxParamId.DistortionStrength, VfxParamType.Float, CategoryShader,
                "Heat-haze / screen-space distortion and domain-warp strength multiplier.",
                0.0f, 2.0f, 1.0f, "x"),
            new VfxParameterDescriptor(
                VfxParamId.LightingResponse, VfxParamType.Float, CategoryShader,
                "6-Way directional and ambient light response intensity.",
                0.0f, 3.0f, 1.2f, "x"),
            new VfxParameterDescriptor(
                VfxParamId.AmbientGiStrength, VfxParamType.Float, CategoryShader,
                "Ambient GI / spherical harmonics fill strength for 6-Way smoke and surface decals (_AmbientStrength).",
                0.0f, 2.0f, 0.55f, "x"),
            new VfxParameterDescriptor(
                VfxParamId.SoftParticleFade, VfxParamType.Float, CategoryShader,
                "Depth-buffer soft particle intersection fade distance in meters.",
                0.01f, 3.0f, 0.35f, "m"),
            new VfxParameterDescriptor(
                VfxParamId.FresnelPower, VfxParamType.Float, CategoryShader,
                "Rim Fresnel exponent controlling edge falloff sharpness on shields, arcs, and volumes (_FresnelPower).",
                0.5f, 8.0f, 2.2f, "pow"),
            new VfxParameterDescriptor(
                VfxParamId.FlowScrollSpeedU, VfxParamType.Float, CategoryShader,
                "Horizontal UV flow scroll velocity (UV/s) driven via _FlowScrollSpeed.x.",
                -5.0f, 5.0f, 0.0f, "uv/s"),
            new VfxParameterDescriptor(
                VfxParamId.FlowScrollSpeedV, VfxParamType.Float, CategoryShader,
                "Vertical UV flow scroll velocity (UV/s) driven via _FlowScrollSpeed.y.",
                -5.0f, 5.0f, 0.45f, "uv/s"),
            new VfxParameterDescriptor(
                VfxParamId.NoiseTilingScale, VfxParamType.Float, CategoryShader,
                "Procedural / texture erosion noise tiling scale multiplier (_NoiseTilingScale).",
                0.2f, 8.0f, 1.0f, "x"),

            // 5. Physics & Kinematics (6)
            new VfxParameterDescriptor(
                VfxParamId.GravityMultiplier, VfxParamType.Float, CategoryPhysics,
                "Particle system gravity modifier multiplier (negative values create buoyant embers or upward lift).",
                -2.0f, 5.0f, 1.0f, "g"),
            new VfxParameterDescriptor(
                VfxParamId.AirDrag, VfxParamType.Float, CategoryPhysics,
                "Aerodynamic velocity damping applied to spark, debris, and smoke particle emitters.",
                0.0f, 10.0f, 0.4f, "1/s"),
            new VfxParameterDescriptor(
                VfxParamId.BurstInitialSpeed, VfxParamType.Float, CategoryPhysics,
                "Initial radial or directional burst speed for child particle systems in meters per second.",
                0.0f, 30.0f, 4.5f, "m/s"),
            new VfxParameterDescriptor(
                VfxParamId.AngularSpinSpeed, VfxParamType.Float, CategoryPhysics,
                "Angular spin velocity in degrees per second applied to debris shards and swirling particles.",
                -720.0f, 720.0f, 90.0f, "deg/s"),
            new VfxParameterDescriptor(
                VfxParamId.BounceElasticity, VfxParamType.Float, CategoryPhysics,
                "Collision bounce restitution coefficient for physical debris and ricocheting embers.",
                0.0f, 1.0f, 0.35f, "ratio"),
            new VfxParameterDescriptor(
                VfxParamId.TurbulenceStrength, VfxParamType.Float, CategoryPhysics,
                "Curl-noise turbulence field strength driving organic particle drift.",
                0.0f, 5.0f, 0.6f, "m/s"),

            // 6. Lighting & Post-FX Feedback (6)
            new VfxParameterDescriptor(
                VfxParamId.EnableDynamicLight, VfxParamType.Bool, CategoryFeedback,
                "Enables or disables the director's transient point light pulse.",
                0.0f, 1.0f, 1.0f, "bool"),
            new VfxParameterDescriptor(
                VfxParamId.LightIntensityScale, VfxParamType.Float, CategoryFeedback,
                "Multiplier applied to transient point light peak intensity.",
                0.0f, 4.0f, 1.0f, "x"),
            new VfxParameterDescriptor(
                VfxParamId.LightRangeScale, VfxParamType.Float, CategoryFeedback,
                "Multiplier applied to transient point light attenuation range.",
                0.2f, 4.0f, 1.0f, "x"),
            new VfxParameterDescriptor(
                VfxParamId.EnableCameraShake, VfxParamType.Bool, CategoryFeedback,
                "Enables or disables micro camera-shake offset output.",
                0.0f, 1.0f, 1.0f, "bool"),
            new VfxParameterDescriptor(
                VfxParamId.CameraShakeAmplitude, VfxParamType.Float, CategoryFeedback,
                "Peak camera micro-shake amplitude in meters.",
                0.0f, 0.5f, 0.06f, "m"),
            new VfxParameterDescriptor(
                VfxParamId.CameraShakeDuration, VfxParamType.Float, CategoryFeedback,
                "Duration of the camera micro-shake decay window in seconds.",
                0.0f, 1.0f, 0.16f, "s"),

            // 7. Platform Quality & LOD (6)
            new VfxParameterDescriptor(
                VfxParamId.QualityPreset, VfxParamType.Enum, CategoryQuality,
                "Target platform quality preset: 0=PC_Ultra, 1=Console_High, 2=Mobile_Mid, 3=Mobile_Low, 4=WebGL_Lite.",
                0.0f, 4.0f, 1.0f, "enum"),
            new VfxParameterDescriptor(
                VfxParamId.LodTier, VfxParamType.Enum, CategoryQuality,
                "Performance LOD tier: 0=High, 1=Medium, 2=Low (Low automatically caps particle rate and trims secondary passes).",
                0.0f, 2.0f, 0.0f, "enum"),
            new VfxParameterDescriptor(
                VfxParamId.ParticleRateMultiplier, VfxParamType.Float, CategoryQuality,
                "Global particle emission rate multiplier (automatically capped in Low LOD tier).",
                0.0f, 2.0f, 1.0f, "x"),
            new VfxParameterDescriptor(
                VfxParamId.EnableDistortionPass, VfxParamType.Bool, CategoryQuality,
                "Toggles heat-distortion / refraction renderer passes.",
                0.0f, 1.0f, 1.0f, "bool"),
            new VfxParameterDescriptor(
                VfxParamId.EnableDebris, VfxParamType.Bool, CategoryQuality,
                "Toggles physical debris / rock fragment sub-effects.",
                0.0f, 1.0f, 1.0f, "bool"),
            new VfxParameterDescriptor(
                VfxParamId.EnableDecal, VfxParamType.Bool, CategoryQuality,
                "Toggles ground crater / surface scorch decal sub-effects.",
                0.0f, 1.0f, 1.0f, "bool"),

            // 8. Gameplay & Audio Hooks (4)
            new VfxParameterDescriptor(
                VfxParamId.DecalLifetimeSeconds, VfxParamType.Float, CategoryGameplay,
                "Lifetime duration in seconds for surface scorch / crater decals.",
                0.2f, 30.0f, 3.0f, "s"),
            new VfxParameterDescriptor(
                VfxParamId.HitStopMs, VfxParamType.Float, CategoryGameplay,
                "Hit-stop freeze-frame duration in milliseconds emitted via VfxDirectorController.OnGameplayCue(\"hitStopMs\", value).",
                0.0f, 250.0f, 0.0f, "ms"),
            new VfxParameterDescriptor(
                VfxParamId.SfxCueId, VfxParamType.Int, CategoryGameplay,
                "Audio / SFX cue identifier emitted via VfxDirectorController.OnGameplayCue(\"sfx\", id) on playback or impact.",
                0.0f, 9999.0f, 0.0f, "id"),
            new VfxParameterDescriptor(
                VfxParamId.DamageRadiusSyncRatio, VfxParamType.Float, CategoryGameplay,
                "Multiplier synchronizing gameplay hit-volume radius against visual aoeRadiusMeters via OnGameplayCue(\"damageRadius\", meters).",
                0.5f, 2.0f, 1.0f, "ratio")
        };

        private static readonly IReadOnlyList<VfxParameterDescriptor> ReadOnlyDescriptors =
            Array.AsReadOnly(AllDescriptors);

        private static readonly IReadOnlyList<string> ReadOnlyCategories =
            Array.AsReadOnly(OrderedCategoryNames);

        private static readonly Dictionary<string, VfxParameterDescriptor> LookupById = BuildLookup();

        private static Dictionary<string, VfxParameterDescriptor> BuildLookup()
        {
            var dict = new Dictionary<string, VfxParameterDescriptor>(AllDescriptors.Length * 3, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < AllDescriptors.Length; i++)
            {
                var d = AllDescriptors[i];
                dict[d.id] = d;
                int dotIdx = d.id.IndexOf('.');
                if (dotIdx >= 0 && dotIdx + 1 < d.id.Length)
                {
                    string shortName = d.id.Substring(dotIdx + 1);
                    if (!dict.ContainsKey(shortName))
                    {
                        dict[shortName] = d;
                    }
                }
            }

            // Backward-compatible v1.0 legacy domain aliases
            RegisterLegacyAlias(dict, "visual.erosionSharpness", VfxParamId.ErosionSharpness);
            RegisterLegacyAlias(dict, "visual.distortionStrength", VfxParamId.DistortionStrength);
            RegisterLegacyAlias(dict, "visual.lightingResponse", VfxParamId.LightingResponse);
            RegisterLegacyAlias(dict, "visual.softParticleFade", VfxParamId.SoftParticleFade);
            RegisterLegacyAlias(dict, "quality.decalLifetimeSeconds", VfxParamId.DecalLifetimeSeconds);
            return dict;
        }

        private static void RegisterLegacyAlias(Dictionary<string, VfxParameterDescriptor> dict, string legacyId, string canonicalId)
        {
            if (dict.TryGetValue(canonicalId, out var desc) && !dict.ContainsKey(legacyId))
            {
                dict[legacyId] = desc;
            }
        }

        /// <summary>
        /// Returns all 8 ordered parameter domain category display names.
        /// </summary>
        public static IReadOnlyList<string> GetAllCategories()
        {
            return ReadOnlyCategories;
        }

        /// <summary>
        /// Returns the immutable catalog of all 64 self-describing VFX-Forge v2.0 runtime parameters.
        /// </summary>
        public static IReadOnlyList<VfxParameterDescriptor> GetAllDescriptors()
        {
            return ReadOnlyDescriptors;
        }

        /// <summary>
        /// Returns a fresh array copy of all 64 parameter descriptors (safe for external mutation or UI binding).
        /// </summary>
        public static VfxParameterDescriptor[] GetDescriptorsCopy()
        {
            var copy = new VfxParameterDescriptor[AllDescriptors.Length];
            Array.Copy(AllDescriptors, copy, AllDescriptors.Length);
            return copy;
        }

        /// <summary>
        /// Looks up a parameter descriptor by canonical ID (e.g. "shader.fresnelPower"), v1.0 legacy alias
        /// (e.g. "visual.erosionSharpness"), or short name ("fresnelPower").
        /// </summary>
        public static bool TryGetDescriptor(string paramId, out VfxParameterDescriptor descriptor)
        {
            if (string.IsNullOrWhiteSpace(paramId))
            {
                descriptor = default;
                return false;
            }
            string trimmed = paramId.Trim();
            if (LookupById.TryGetValue(trimmed, out descriptor))
            {
                return true;
            }

            // Fallback: strip domain prefix if present
            int dot = trimmed.LastIndexOf('.');
            if (dot >= 0 && dot + 1 < trimmed.Length)
            {
                return LookupById.TryGetValue(trimmed.Substring(dot + 1), out descriptor);
            }
            descriptor = default;
            return false;
        }

        /// <summary>
        /// Exports the complete 64-parameter self-describing schema as standard Unity JsonUtility JSON.
        /// Ideal for AI coding assistants, MCP servers, and external tooling discovery.
        /// </summary>
        public static string ToJsonSchema(bool prettyPrint = true)
        {
            var envelope = new VfxParameterSchemaEnvelope
            {
                schemaVersion = SchemaVersion,
                parameterCount = AllDescriptors.Length,
                parameters = AllDescriptors
            };
            return JsonUtility.ToJson(envelope, prettyPrint);
        }
    }
}
