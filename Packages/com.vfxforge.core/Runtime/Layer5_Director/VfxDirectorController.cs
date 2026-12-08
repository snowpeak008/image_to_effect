using System;
using System.Collections.Generic;
using UnityEngine;
#if VFXFORGE_HAS_VFXGRAPH
using UnityEngine.VFX;
#endif
using VFXForge.Core.Layer1;
using VFXForge.Core.Layer2;
using VFXForge.Core.Layer3;

namespace VFXForge.Core.Layer5
{
    public enum VfxLifecycleState
    {
        Idle = 0,
        Start = 1,
        Loop = 2,
        End = 3,
        Cast = 4,
        Travel = 5,
        Impact = 6,
        Completed = 7
    }

    /// <summary>
    /// Public lifecycle phase enum emitted by <see cref="VfxDirectorController.OnPhaseChanged"/>
    /// and exposed via <see cref="VfxHandle.CurrentPhase"/>.
    /// Values match <see cref="VfxLifecycleState"/> 1:1 for full backward compatibility.
    /// </summary>
    public enum VfxLifecyclePhase
    {
        Idle = 0,
        Start = 1,
        Loop = 2,
        End = 3,
        Cast = 4,
        Travel = 5,
        Impact = 6,
        Completed = 7
    }

    public interface IDeterministicVfxSubDriver
    {
        void EvaluateAt(float globalTime, float localTime, float normalizedLocalTime, bool isActive);
    }

    [Serializable]
    public class VfxCueEntry
    {
        public string cueName = "PrimaryCue";
        public GameObject targetObject;
        [Min(0f)] public float delayMs = 0f;
        [Min(0.05f)] public float durationSeconds = 1.2f;
        public Vector3 baseScale = Vector3.one;
        public AnimationCurve nonUniformScaleX = AnimationCurve.EaseInOut(0f, 0.25f, 1f, 1.0f);
        public AnimationCurve nonUniformScaleY = AnimationCurve.EaseInOut(0f, 0.25f, 1f, 1.0f);
        public AnimationCurve nonUniformScaleZ = AnimationCurve.EaseInOut(0f, 0.25f, 1f, 1.0f);
        public AnimationCurve intensityCurve = new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.08f, 1.0f),
            new Keyframe(0.35f, 0.65f),
            new Keyframe(1f, 0f)
        );

        [Header("Optional Deterministic Transform Motion")]
        public bool animateLocalRotation = false;
        public Vector3 baseLocalEuler = Vector3.zero;
        public Vector3 rotationEulerPerSecond = Vector3.zero;

        public bool animateLocalPosition = false;
        public Vector3 startLocalPosition = Vector3.zero;
        public Vector3 endLocalPosition = Vector3.zero;
        public AnimationCurve positionCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

        [Header("Optional Deterministic Shader Curves")]
        public bool driveShaderCurves = false;
        public bool driveFlipbookProgress = false;
        public AnimationCurve flipbookProgressCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
        public AnimationCurve opacityCurve = null;
        public AnimationCurve erosionCurve = null;
        public AnimationCurve heatDecayCurve = null;
        public AnimationCurve sweepHeadCurve = null;
        public AnimationCurve sweepTailCurve = null;
        public AnimationCurve verticalRevealCurve = null;

        [Header("Optional 4x1 Lightning Strip Flip")]
        public bool driveSpriteStrip4x1 = false;
        public float stripFlipFps = 16f;

        [Header("Spatial Anchor Policy (Phase 2C / 2C-2)")]
        public VfxAnchorPolicy anchorPolicy = VfxAnchorPolicy.OriginWorldUp;
        public VfxBillboardMode billboardMode = VfxBillboardMode.CameraFacingWorldUp;
        [Range(0f, 1f)] public float flipbookOriginUvY = 0.5f;
        public float normalPivotBias = 0.04f;
        public float lateThermalUpdraft = 0.14f;
        public float normalOffset = 0.02f;
        public bool bindToSpawnOrigin = false;
        public bool alignQuadNormalToSurface = false;
        public bool alignRotationToTravelAxis = false;
        public bool keepBillboardFacingCamera = false;
        public float impactBurstDriftMeters = 0f;
        public float impactUpdraftMeters = 0f;
    }

    /// <summary>
    /// Layer 5 Director &amp; Timing Controller (v2.0).
    /// Drives OneShot, Start-&gt;Loop-&gt;End (including infinite loop with StopLoop), and Cast-&gt;Travel-&gt;Impact
    /// lifecycles with deterministic SimulateAt(float t), full 64-parameter VfxParameterBlock overrides
    /// (zero material instantiation leak via MaterialPropertyBlock), gameplay/audio cue callbacks, and pool reuse reset.
    /// </summary>
    public class VfxDirectorController : MonoBehaviour
    {
        [Header("Recipe & Lifecycle")]
        public VfxRecipeAsset recipe;
        public VfxLifecycleMode lifecycleMode = VfxLifecycleMode.OneShot;
        public VfxStyleFamily styleFamily = VfxStyleFamily.DarkARPG_Realistic;
        public BoundedStyleProfile activeStyleProfile;

        [Header("Phase Durations (Seconds)")]
        [Min(0.05f)] public float oneShotDuration = 1.6f;
        [Min(0.0f)] public float startDuration = 0.25f;
        [Min(0.0f)] public float loopHoldDuration = 1.5f;
        [Min(0.05f)] public float endDuration = 0.4f;
        [Min(0.0f)] public float castDuration = 0.2f;
        [Min(0.05f)] public float travelDuration = 0.6f;
        [Min(0.1f)] public float impactDuration = 1.0f;

        [Header("Cue Sheet")]
        public List<VfxCueEntry> cues = new List<VfxCueEntry>();

        [Header("Dynamic Point Light Pulse")]
        public Light transientLight;
        [ColorUsage(false, true)] public Color lightColor = new Color(1.0f, 0.55f, 0.22f, 1f);
        [Min(0f)] public float peakLightIntensity = 12.0f;
        [Min(0.5f)] public float lightRange = 8.0f;
        [Range(0f, 0.35f)] public float lightFlickerAmount = 0.12f;
        public AnimationCurve lightPulseCurve = new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.04f, 1.0f),
            new Keyframe(0.22f, 0.45f),
            new Keyframe(0.65f, 0.1f),
            new Keyframe(1f, 0f)
        );
        public Transform lightFollowTarget;

        [Header("Optional Micro-Shake (Peak 0.00~0.18s)")]
        public bool enableMicroShake = true;
        [Range(0f, 0.5f)] public float microShakeAmplitude = 0.06f;
        [Range(0.0f, 1.0f)] public float microShakeWindowSeconds = 0.18f;
        [Min(0f)] public float microShakeStartSeconds = 0.0f;

        [Header("Determinism")]
        public uint randomSeed = 202607u;
        public bool autoPlayOnStart = false;
        public Camera billboardCamera;

        [Header("Authored Default Parameters (Prefab/JSON M2)")]
        public VfxParameterBlock defaultParameters = VfxParameterBlock.CreateDefault();

        // -----------------------------------------------------------------
        // Standard C# Lifecycle Events
        // -----------------------------------------------------------------
        public event Action<VfxDirectorController> OnStarted;
        public event Action<VfxDirectorController, VfxLifecyclePhase> OnPhaseChanged;
        public event Action<VfxDirectorController, VfxImpactContext> OnImpactTriggered;
        public event Action<VfxDirectorController> OnCompleted;

        /// <summary>
        /// Gameplay &amp; audio hook emitted when sfxCueId, hitStopMs, or damageRadiusSyncRatio triggers.
        /// Parameters: (controller, cueType, value). Standard cueTypes: "sfx", "hitStopMs", "damageRadius".
        /// </summary>
        public event Action<VfxDirectorController, string, float> OnGameplayCue;

        /// <summary>
        /// Internal pool auto-release hook maintained by <see cref="VfxPoolManager"/> (preserved across ResetForPool).
        /// </summary>
        internal Action<VfxDirectorController> InternalOnCompletedForPool;

        public VfxLifecycleState CurrentState { get; private set; } = VfxLifecycleState.Idle;
        public VfxLifecyclePhase CurrentPhase => (VfxLifecyclePhase)(int)CurrentState;
        public bool IsPlaying => _isPlaying;
        public float ElapsedSeconds { get; private set; }
        public Vector3 CurrentCameraShakeOffset { get; private set; }
        public VfxSpawnContext ActiveSpawnContext { get; private set; }
        public VfxImpactContext ActiveImpactContext { get; private set; }
        public bool HasSpawnContext { get; private set; }
        public bool HasImpactContext { get; private set; }

        /// <summary>
        /// Monotonic generation token incremented on every pool reset to invalidate stale <see cref="VfxHandle"/> references.
        /// </summary>
        public uint PoolGeneration { get; private set; } = 1u;

        /// <summary>
        /// True when StartLoopEnd is configured with loopDuration &lt;= 0 (holds in Loop until <see cref="StopLoop"/>).
        /// </summary>
        public bool IsInfiniteLoopMode => lifecycleMode == VfxLifecycleMode.StartLoopEnd && EffectiveLoopDuration <= 0.0001f;

        private bool _isPlaying;
        private bool _stopRequested;
        private bool _completedDispatched;
        private bool _impactEventDispatched;
        private bool _dynamicImpactTriggered;
        private bool _sfxCueDispatched;
        private bool _hitStopCueDispatched;
        private bool _damageRadiusCueDispatched;
        private float _endStartElapsed = -1f;
        private float _impactStartElapsed = -1f;

        private VfxParameterBlock _activeParameters = VfxParameterBlock.CreateDefault();
        private bool _baselineCaptured;
        private Vector3 _baselineRootScale = Vector3.one;
        private Quaternion _baselineRootRotation = Quaternion.identity;
        private Quaternion _spawnBaseLocalRotation = Quaternion.identity;
        private uint _baselineRandomSeed = 202607u;
        private float _baselineStartDuration;
        private float _baselineLoopHoldDuration;
        private float _baselineEndDuration;
        private float _baselineCastDuration;
        private float _baselineTravelDuration;
        private float _baselineImpactDuration;
        private Color _baselineLightColor;
        private float _baselinePeakLightIntensity;
        private float _baselineLightRange;
        private bool _baselineEnableMicroShake;
        private float _baselineMicroShakeAmplitude;
        private float _baselineMicroShakeWindow;

        private struct CueBaseline
        {
            public Vector3 baseScale;
            public float durationSeconds;
            public float delayMs;
            public float normalOffset;
            public float flipbookOriginUvY;
            public VfxBillboardMode billboardMode;
            public bool initialActive;
            public bool isDecal;
            public bool isDebris;
            public bool isDistortion;
            public bool isAoeLinked;
            public bool isSlash;
            public bool isBeam;
        }

        private struct ParticleBaseline
        {
            public float rateOverTimeMultiplier;
            public float simulationSpeed;
            public float gravityModifierMultiplier;
            public float startSpeedMultiplier;
            public bool limitVelEnabled;
            public float dragMultiplier;
            public bool rotOverLifeEnabled;
            public float rotOverLifeZMultiplier;
            public bool collisionEnabled;
            public float bounceMultiplier;
            public bool noiseEnabled;
            public float noiseStrengthMultiplier;
            public short[] burstCounts;
        }

        private struct RendererBaseline
        {
            public bool enabled;
            public bool isDistortion;
            public bool isDebris;
            public bool isDecal;
            public float baseEmissionIntensity;
            public float baseOpacity;
            public float baseAlphaScale;
            public float baseWarpStrength;
            public float baseLightingResponse;
            public float baseSoftParticleFade;
            public float baseErosionSoftness;
        }

        private readonly List<CueBaseline> _cueBaselines = new List<CueBaseline>();
        private readonly Dictionary<ParticleSystem, ParticleBaseline> _particleBaselines = new Dictionary<ParticleSystem, ParticleBaseline>();
        private readonly Dictionary<Renderer, RendererBaseline> _rendererBaselines = new Dictionary<Renderer, RendererBaseline>();

        private ParticleSystem[] _cachedParticles;
#if VFXFORGE_HAS_VFXGRAPH
        private VisualEffect[] _cachedVfxGraphs;
#endif
        private Renderer[] _cachedRenderers;
        private MaterialPropertyBlock _mpb;
        private readonly HashSet<Renderer> _cueDrivenFlipbookRenderers = new HashSet<Renderer>();
        private readonly HashSet<Renderer> _cueDrivenOpacityRenderers = new HashSet<Renderer>();
        private readonly Dictionary<ParticleSystem, float> _cueParticleDelays = new Dictionary<ParticleSystem, float>();

        // Shader property IDs (all driven via MaterialPropertyBlock -> zero material leak)
        private static readonly int VfxTimeId = Shader.PropertyToID("_VfxTime");
        private static readonly int UseManualTimeId = Shader.PropertyToID("_UseManualTime");
        private static readonly int FrameProgressId = Shader.PropertyToID("_FrameProgress");
        private static readonly int OpacityId = Shader.PropertyToID("_Opacity");
        private static readonly int AlphaScaleId = Shader.PropertyToID("_AlphaScale");
        private static readonly int ErosionProgressId = Shader.PropertyToID("_ErosionProgress");
        private static readonly int AlphaErosionId = Shader.PropertyToID("_AlphaErosion");
        private static readonly int ErosionSoftnessId = Shader.PropertyToID("_ErosionSoftness");
        private static readonly int FireDecayId = Shader.PropertyToID("_FireDecay");
        private static readonly int HeatDecayId = Shader.PropertyToID("_HeatDecay");
        private static readonly int SweepHeadId = Shader.PropertyToID("_SweepHead");
        private static readonly int SweepTailId = Shader.PropertyToID("_SweepTail");
        private static readonly int VerticalRevealId = Shader.PropertyToID("_VerticalReveal");
        private static readonly int UvTilingOffsetId = Shader.PropertyToID("_UVTilingOffset");
        private static readonly int PrimaryColorId = Shader.PropertyToID("_PrimaryColor");
        private static readonly int SecondaryColorId = Shader.PropertyToID("_SecondaryColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int EmissionIntensityId = Shader.PropertyToID("_EmissionIntensity");
        private static readonly int EmissionGainId = Shader.PropertyToID("_EmissionGain");
        private static readonly int SmokeAlbedoId = Shader.PropertyToID("_SmokeAlbedo");
        private static readonly int AlbedoTintId = Shader.PropertyToID("_AlbedoTint");
        private static readonly int TintColorId = Shader.PropertyToID("_TintColor");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int BoltColorId = Shader.PropertyToID("_BoltColor");
        private static readonly int WarpStrengthId = Shader.PropertyToID("_WarpStrength");
        private static readonly int DistortionStrengthId = Shader.PropertyToID("_DistortionStrength");
        private static readonly int LightingResponseId = Shader.PropertyToID("_LightingResponse");
        private static readonly int SoftParticleFadeId = Shader.PropertyToID("_SoftParticleFade");
        private static readonly int ArcAngleDegreesId = Shader.PropertyToID("_ArcAngleDegrees");
        private static readonly int SurfaceKindId = Shader.PropertyToID("_SurfaceKind");
        private static readonly int CoreHotColorId = Shader.PropertyToID("_CoreHotColor");
        private static readonly int TertiaryColorId = Shader.PropertyToID("_TertiaryColor");
        private static readonly int ShadowTintId = Shader.PropertyToID("_ShadowTint");
        private static readonly int HueShiftDegreesId = Shader.PropertyToID("_HueShiftDegrees");
        private static readonly int SaturationScaleId = Shader.PropertyToID("_SaturationScale");
        private static readonly int ContrastGammaId = Shader.PropertyToID("_ContrastGamma");
        private static readonly int AmbientStrengthId = Shader.PropertyToID("_AmbientStrength");
        private static readonly int FresnelPowerId = Shader.PropertyToID("_FresnelPower");
        private static readonly int FlowScrollSpeedId = Shader.PropertyToID("_FlowScrollSpeed");
        private static readonly int NoiseTilingScaleId = Shader.PropertyToID("_NoiseTilingScale");

        // -----------------------------------------------------------------
        // Effective Parameter Accessors (Honor VfxParameterBlock overrides while preserving legacy fields)
        // -----------------------------------------------------------------
        private float EffectiveTempoScale =>
            _activeParameters.HasOverride(VfxParameterMask.TempoScale) ? _activeParameters.tempoScale : 1.0f;

        private float EffectiveStartDelay =>
            _activeParameters.HasOverride(VfxParamBit.StartDelaySeconds) ? _activeParameters.startDelaySeconds : 0.0f;

        private float EffectiveFadeInRatio =>
            _activeParameters.HasOverride(VfxParamBit.FadeInRatio) ? _activeParameters.fadeInRatio : 0.15f;

        public float EffectiveDamageRadiusMeters
        {
            get
            {
                float baseRadius = _activeParameters.HasOverride(VfxParameterMask.AoeRadiusMeters)
                    ? _activeParameters.aoeRadiusMeters
                    : 2.5f;
                float syncRatio = _activeParameters.HasOverride(VfxParamBit.DamageRadiusSyncRatio)
                    ? _activeParameters.damageRadiusSyncRatio
                    : 1.0f;
                return baseRadius * syncRatio;
            }
        }

        private VfxLodTier EffectiveLodTier
        {
            get
            {
                if (_activeParameters.HasOverride(VfxParameterMask.LodTier))
                {
                    return _activeParameters.lodTier;
                }
                if (_activeParameters.HasOverride(VfxParamBit.QualityPreset))
                {
                    return VfxQualityPresetUtility.GetBudgetRedline(_activeParameters.qualityPreset).recommendedLodTier;
                }
                return VfxLodTier.High;
            }
        }

        private float EffectiveStartDuration =>
            _activeParameters.HasOverride(VfxParameterMask.StartDuration) ? _activeParameters.startDuration : startDuration;

        private float EffectiveLoopDuration =>
            _activeParameters.HasOverride(VfxParameterMask.LoopDuration) ? _activeParameters.loopDuration : loopHoldDuration;

        private float EffectiveEndDuration =>
            _activeParameters.HasOverride(VfxParameterMask.EndDuration) ? _activeParameters.endDuration : endDuration;

        private float EffectiveCastDuration =>
            _activeParameters.HasOverride(VfxParameterMask.CastDuration) ? _activeParameters.castDuration : castDuration;

        private float EffectiveImpactDelay =>
            _activeParameters.HasOverride(VfxParameterMask.ImpactDelaySeconds) ? _activeParameters.impactDelaySeconds : 0.0f;

        private float EffectiveTravelDuration
        {
            get
            {
                if (_activeParameters.HasOverride(VfxParameterMask.TravelSpeedMetersPerSec))
                {
                    float span = _activeParameters.HasOverride(VfxParameterMask.BeamLengthMeters)
                        ? _activeParameters.beamLengthMeters
                        : (HasSpawnContext
                            ? Mathf.Max(0.25f, Vector3.Distance(ActiveSpawnContext.OriginPoint, ActiveSpawnContext.TargetPoint))
                            : Mathf.Max(0.25f, travelDuration * 9.0f));
                    return Mathf.Max(0.05f, span / Mathf.Max(1.0f, _activeParameters.travelSpeedMetersPerSec));
                }
                return travelDuration;
            }
        }

        private bool EffectiveEnableDynamicLight
        {
            get
            {
                if (_activeParameters.HasOverride(VfxParameterMask.EnableDynamicLight))
                    return _activeParameters.enableDynamicLight;
                if (_activeParameters.HasOverride(VfxParamBit.QualityPreset))
                    return VfxQualityPresetUtility.GetBudgetRedline(_activeParameters.qualityPreset).allowDynamicLight;
                return true;
            }
        }

        private float EffectiveLightIntensityScale =>
            _activeParameters.HasOverride(VfxParameterMask.LightIntensityScale) ? _activeParameters.lightIntensityScale : 1.0f;

        private float EffectiveLightRangeScale =>
            _activeParameters.HasOverride(VfxParameterMask.LightRangeScale) ? _activeParameters.lightRangeScale : 1.0f;

        private bool EffectiveEnableCameraShake =>
            _activeParameters.HasOverride(VfxParameterMask.EnableCameraShake) ? _activeParameters.enableCameraShake : enableMicroShake;

        private float EffectiveShakeAmplitude =>
            _activeParameters.HasOverride(VfxParameterMask.CameraShakeAmplitude) ? _activeParameters.cameraShakeAmplitude : microShakeAmplitude;

        private float EffectiveShakeWindow =>
            _activeParameters.HasOverride(VfxParameterMask.CameraShakeDuration) ? _activeParameters.cameraShakeDuration : microShakeWindowSeconds;

        private bool EffectiveEnableDistortionPass
        {
            get
            {
                bool allowed = _activeParameters.HasOverride(VfxParameterMask.EnableDistortionPass)
                    ? _activeParameters.enableDistortionPass
                    : (!_activeParameters.HasOverride(VfxParamBit.QualityPreset) ||
                       VfxQualityPresetUtility.GetBudgetRedline(_activeParameters.qualityPreset).allowDistortionPass);
                if (EffectiveLodTier == VfxLodTier.Low)
                {
                    return false;
                }
                return allowed;
            }
        }

        private bool EffectiveEnableDebris
        {
            get
            {
                bool allowed = _activeParameters.HasOverride(VfxParameterMask.EnableDebris)
                    ? _activeParameters.enableDebris
                    : (!_activeParameters.HasOverride(VfxParamBit.QualityPreset) ||
                       VfxQualityPresetUtility.GetBudgetRedline(_activeParameters.qualityPreset).allowDebris);
                if (EffectiveLodTier == VfxLodTier.Low && !_activeParameters.HasOverride(VfxParameterMask.EnableDebris))
                {
                    return false;
                }
                return allowed;
            }
        }

        private bool EffectiveEnableDecal
        {
            get
            {
                if (_activeParameters.HasOverride(VfxParameterMask.EnableDecal))
                    return _activeParameters.enableDecal;
                if (_activeParameters.HasOverride(VfxParamBit.QualityPreset))
                    return VfxQualityPresetUtility.GetBudgetRedline(_activeParameters.qualityPreset).allowDecal;
                return true;
            }
        }

        private float EffectiveParticleRateMultiplier
        {
            get
            {
                float rate = _activeParameters.HasOverride(VfxParameterMask.ParticleRateMultiplier)
                    ? _activeParameters.particleRateMultiplier
                    : (_activeParameters.HasOverride(VfxParamBit.QualityPreset)
                        ? VfxQualityPresetUtility.GetBudgetRedline(_activeParameters.qualityPreset).defaultParticleRateMultiplier
                        : 1.0f);

                VfxLodTier tier = EffectiveLodTier;
                if (_activeParameters.HasOverride(VfxParameterMask.LodTier) || _activeParameters.HasOverride(VfxParamBit.QualityPreset))
                {
                    switch (tier)
                    {
                        case VfxLodTier.Medium:
                            rate = Mathf.Min(rate, VfxParameterBlock.MediumLodMaxParticleRateMultiplier);
                            break;
                        case VfxLodTier.Low:
                            rate = Mathf.Min(rate, VfxParameterBlock.LowLodMaxParticleRateMultiplier);
                            break;
                    }
                }
                return Mathf.Clamp(rate, 0.0f, 2.0f);
            }
        }

        private void Awake()
        {
            RefreshCaches();
            SyncFromRecipe();
            CaptureBaselineIfNeeded();
        }

        private void Start()
        {
            if (autoPlayOnStart)
            {
                Play();
            }
        }

        public void RefreshCaches()
        {
            _cachedParticles = GetComponentsInChildren<ParticleSystem>(true);
#if VFXFORGE_HAS_VFXGRAPH
            _cachedVfxGraphs = GetComponentsInChildren<VisualEffect>(true);
#endif
            _cachedRenderers = GetComponentsInChildren<Renderer>(true);
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            CaptureBaselineIfNeeded();
            SyncComponentBaselines();
        }

        private void CaptureBaselineIfNeeded()
        {
            if (_baselineCaptured) return;
            _baselineCaptured = true;
            _baselineRootScale = transform.localScale;
            _baselineRootRotation = transform.localRotation;
            _spawnBaseLocalRotation = _baselineRootRotation;
            _baselineRandomSeed = randomSeed;
            _baselineStartDuration = startDuration;
            _baselineLoopHoldDuration = loopHoldDuration;
            _baselineEndDuration = endDuration;
            _baselineCastDuration = castDuration;
            _baselineTravelDuration = travelDuration;
            _baselineImpactDuration = impactDuration;
            _baselineLightColor = lightColor;
            _baselinePeakLightIntensity = peakLightIntensity;
            _baselineLightRange = lightRange;
            _baselineEnableMicroShake = enableMicroShake;
            _baselineMicroShakeAmplitude = microShakeAmplitude;
            _baselineMicroShakeWindow = microShakeWindowSeconds;
        }

        private void SyncComponentBaselines()
        {
            // Ensure cue baselines match cue list length
            while (_cueBaselines.Count < cues.Count)
            {
                int idx = _cueBaselines.Count;
                var cue = cues[idx];
                string n = cue != null ? ((cue.cueName ?? string.Empty) + " " + (cue.targetObject != null ? cue.targetObject.name : string.Empty)) : string.Empty;
                bool isDecal = cue != null && (cue.anchorPolicy == VfxAnchorPolicy.ImpactSurfaceAligned || ContainsAny(n, "decal", "crater", "scorch"));
                bool isDebris = ContainsAny(n, "debris", "rock", "fragment");
                bool isDistortion = ContainsAny(n, "distort", "refract", "heatwave");
                bool isSlash = ContainsAny(n, "slash", "arc", "blade", "sweep");
                bool isBeam = cue != null && (cue.anchorPolicy == VfxAnchorPolicy.TravelAxisAligned || ContainsAny(n, "beam", "bolt", "ray", "trail"));
                bool isAoe = isDecal || ContainsAny(n, "shockwave", "ring", "shield", "dome", "zone", "aura", "circle", "burst", "plume", "explosion");

                _cueBaselines.Add(new CueBaseline
                {
                    baseScale = cue != null ? cue.baseScale : Vector3.one,
                    durationSeconds = cue != null ? cue.durationSeconds : 1.2f,
                    delayMs = cue != null ? cue.delayMs : 0f,
                    normalOffset = cue != null ? cue.normalOffset : 0.02f,
                    flipbookOriginUvY = cue != null ? cue.flipbookOriginUvY : 0.5f,
                    billboardMode = cue != null ? cue.billboardMode : VfxBillboardMode.CameraFacingWorldUp,
                    initialActive = cue == null || cue.targetObject == null || cue.targetObject.activeSelf,
                    isDecal = isDecal,
                    isDebris = isDebris,
                    isDistortion = isDistortion,
                    isAoeLinked = isAoe,
                    isSlash = isSlash,
                    isBeam = isBeam
                });
            }

            if (_cachedParticles != null)
            {
                for (int i = 0; i < _cachedParticles.Length; i++)
                {
                    var ps = _cachedParticles[i];
                    if (ps == null || _particleBaselines.ContainsKey(ps)) continue;
                    var em = ps.emission;
                    var bursts = new ParticleSystem.Burst[em.burstCount];
                    em.GetBursts(bursts);
                    var counts = new short[bursts.Length];
                    for (int b = 0; b < bursts.Length; b++)
                    {
                        counts[b] = (short)Mathf.Max(0, bursts[b].maxCount);
                    }
                    var mainMod = ps.main;
                    var limitVel = ps.limitVelocityOverLifetime;
                    var rotOverLife = ps.rotationOverLifetime;
                    var colMod = ps.collision;
                    var noiseMod = ps.noise;
                    _particleBaselines[ps] = new ParticleBaseline
                    {
                        rateOverTimeMultiplier = em.rateOverTimeMultiplier,
                        simulationSpeed = mainMod.simulationSpeed,
                        gravityModifierMultiplier = mainMod.gravityModifierMultiplier,
                        startSpeedMultiplier = mainMod.startSpeedMultiplier,
                        limitVelEnabled = limitVel.enabled,
                        dragMultiplier = limitVel.dragMultiplier,
                        rotOverLifeEnabled = rotOverLife.enabled,
                        rotOverLifeZMultiplier = rotOverLife.zMultiplier,
                        collisionEnabled = colMod.enabled,
                        bounceMultiplier = colMod.bounceMultiplier,
                        noiseEnabled = noiseMod.enabled,
                        noiseStrengthMultiplier = noiseMod.strengthMultiplier,
                        burstCounts = counts
                    };
                }
            }

            if (_cachedRenderers != null)
            {
                for (int i = 0; i < _cachedRenderers.Length; i++)
                {
                    var r = _cachedRenderers[i];
                    if (r == null || _rendererBaselines.ContainsKey(r)) continue;
                    var mat = r.sharedMaterial;
                    string shaderName = mat != null && mat.shader != null ? mat.shader.name : string.Empty;
                    string goName = r.gameObject.name ?? string.Empty;

                    _rendererBaselines[r] = new RendererBaseline
                    {
                        enabled = r.enabled,
                        isDistortion = ContainsAny(shaderName, "distortion", "refract") || ContainsAny(goName, "distort", "refract"),
                        isDebris = ContainsAny(goName, "debris", "rock", "fragment"),
                        isDecal = ContainsAny(shaderName, "decal", "crater") || ContainsAny(goName, "decal", "crater", "scorch"),
                        baseEmissionIntensity = (mat != null && mat.HasProperty(EmissionIntensityId)) ? mat.GetFloat(EmissionIntensityId) : 1.0f,
                        baseOpacity = (mat != null && mat.HasProperty(OpacityId)) ? mat.GetFloat(OpacityId) : 1.0f,
                        baseAlphaScale = (mat != null && mat.HasProperty(AlphaScaleId)) ? mat.GetFloat(AlphaScaleId) : 1.0f,
                        baseWarpStrength = (mat != null && mat.HasProperty(WarpStrengthId)) ? mat.GetFloat(WarpStrengthId) : 0.08f,
                        baseLightingResponse = (mat != null && mat.HasProperty(LightingResponseId)) ? mat.GetFloat(LightingResponseId) : 1.2f,
                        baseSoftParticleFade = (mat != null && mat.HasProperty(SoftParticleFadeId)) ? mat.GetFloat(SoftParticleFadeId) : 0.35f,
                        baseErosionSoftness = (mat != null && mat.HasProperty(ErosionSoftnessId)) ? mat.GetFloat(ErosionSoftnessId) : 0.08f
                    };
                }
            }
        }

        public void SyncFromRecipe()
        {
            if (recipe == null) return;
            lifecycleMode = recipe.lifecycleMode;
            styleFamily = recipe.styleFamily;
            oneShotDuration = recipe.totalOneShotDuration;
            startDuration = recipe.startPhaseDuration;
            loopHoldDuration = recipe.loopPreviewDuration;
            endDuration = recipe.endPhaseDuration;
            castDuration = recipe.castPhaseDuration;
            travelDuration = recipe.travelPhaseDuration;
            impactDuration = recipe.impactPhaseDuration;
            if (activeStyleProfile == null && recipe.defaultStyleProfile != null)
            {
                activeStyleProfile = recipe.defaultStyleProfile;
            }
            if (!defaultParameters.HasAnyOverride && recipe.defaultParameters.HasAnyOverride)
            {
                defaultParameters = recipe.defaultParameters;
            }
        }

        public bool ApplyBoundedStyle(BoundedStyleProfile profile, out string warning)
        {
            warning = string.Empty;
            if (profile == null)
            {
                warning = "[Layer 5] StyleProfile is null.";
                return false;
            }
            bool ok = profile.ApplyTo(gameObject, styleFamily, out warning);
            if (ok)
            {
                activeStyleProfile = profile;
                lightColor = profile.transientLightColor;
            }
            return ok;
        }

        // -----------------------------------------------------------------
        // Full Runtime VfxParameterBlock API
        // -----------------------------------------------------------------

        /// <summary>
        /// Merges sparse overridden parameters from <paramref name="block"/> into the controller's active parameter state
        /// and immediately applies them to transforms, cues, particle systems, lights, and MaterialPropertyBlocks.
        /// </summary>
        public void ApplyParameterBlock(in VfxParameterBlock block)
        {
            RefreshCaches();
            if (!block.HasAnyOverride)
            {
                return;
            }

            _activeParameters.ApplyFrom(in block);
            ApplyActiveParametersToRuntime();
        }

        public bool SetFloat(string paramId, float value)
        {
            RefreshCaches();
            if (!_activeParameters.TrySetFloat(paramId, value)) return false;
            _activeParameters.Sanitize();
            ApplyActiveParametersToRuntime();
            return true;
        }

        public bool SetInt(string paramId, int value)
        {
            RefreshCaches();
            if (!_activeParameters.TrySetInt(paramId, value)) return false;
            _activeParameters.Sanitize();
            ApplyActiveParametersToRuntime();
            return true;
        }

        public bool SetColor(string paramId, Color color)
        {
            RefreshCaches();
            if (!_activeParameters.TrySetColor(paramId, color)) return false;
            _activeParameters.Sanitize();
            ApplyActiveParametersToRuntime();
            return true;
        }

        public bool SetBool(string paramId, bool value)
        {
            RefreshCaches();
            if (!_activeParameters.TrySetBool(paramId, value)) return false;
            _activeParameters.Sanitize();
            ApplyActiveParametersToRuntime();
            return true;
        }

        public VfxParameterBlock GetActiveParameters()
        {
            return _activeParameters;
        }

        /// <summary>
        /// Emits a structured gameplay or audio cue callback (e.g., "sfx", "hitStopMs", "damageRadius").
        /// </summary>
        public void EmitGameplayCue(string cueType, float value)
        {
            if (string.IsNullOrWhiteSpace(cueType)) return;
            OnGameplayCue?.Invoke(this, cueType, value);
        }

        /// <summary>
        /// Dynamically updates the world target position for active projectiles/beams.
        /// </summary>
        public void SetTargetPosition(Vector3 targetWorldPosition)
        {
            VfxSpawnContext updated = HasSpawnContext
                ? ActiveSpawnContext
                : VfxSpawnContext.FromOrigin(transform.position, targetWorldPosition - transform.position);
            updated.TargetPoint = targetWorldPosition;
            Vector3 delta = targetWorldPosition - updated.OriginPoint;
            if (delta.sqrMagnitude > 1e-6f)
            {
                updated.ForwardDirection = delta.normalized;
            }
            ActiveSpawnContext = updated;
            HasSpawnContext = true;

            for (int i = 0; i < cues.Count; i++)
            {
                var cue = cues[i];
                if (cue != null && cue.anchorPolicy == VfxAnchorPolicy.TravelAxisAligned)
                {
                    cue.endLocalPosition = transform.InverseTransformPoint(targetWorldPosition);
                }
            }

            var receivers = GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < receivers.Length; i++)
            {
                if (receivers[i] is ISpawnContextReceiver spawnReceiver)
                {
                    spawnReceiver.ApplySpawnContext(in updated);
                }
            }
        }

        internal void CaptureSpawnBaseRotation()
        {
            CaptureBaselineIfNeeded();
            _spawnBaseLocalRotation = transform.localRotation;
        }

        private void ApplyActiveParametersToRuntime()
        {
            if (!_activeParameters.HasAnyOverride) return;

            // 1. Root scale (uniformScale + heightScale) & yaw/pitch/roll offsets
            if (_activeParameters.HasOverride(VfxParameterMask.UniformScale) ||
                _activeParameters.HasOverride(VfxParamBit.HeightScale))
            {
                float uScale = _activeParameters.HasOverride(VfxParameterMask.UniformScale) ? _activeParameters.uniformScale : 1.0f;
                float hScale = _activeParameters.HasOverride(VfxParamBit.HeightScale) ? _activeParameters.heightScale : 1.0f;
                transform.localScale = new Vector3(
                    _baselineRootScale.x * uScale,
                    _baselineRootScale.y * uScale * hScale,
                    _baselineRootScale.z * uScale);
            }

            if (_activeParameters.HasOverride(VfxParameterMask.YawOffsetDegrees) ||
                _activeParameters.HasOverride(VfxParameterMask.PitchOffsetDegrees) ||
                _activeParameters.HasOverride(VfxParamBit.RollOffsetDegrees))
            {
                float yaw = _activeParameters.HasOverride(VfxParameterMask.YawOffsetDegrees) ? _activeParameters.yawOffsetDegrees : 0f;
                float pitch = _activeParameters.HasOverride(VfxParameterMask.PitchOffsetDegrees) ? _activeParameters.pitchOffsetDegrees : 0f;
                float roll = _activeParameters.HasOverride(VfxParamBit.RollOffsetDegrees) ? _activeParameters.rollOffsetDegrees : 0f;
                transform.localRotation = _spawnBaseLocalRotation * Quaternion.Euler(pitch, yaw, roll);
            }

            // 2. Seed override
            if (_activeParameters.HasOverride(VfxParameterMask.DeterministicSeed))
            {
                randomSeed = (uint)Mathf.Max(0, _activeParameters.deterministicSeed);
            }

            // 3. Surface offset / flipbook pivot / billboard mode / beam length / decal lifetime / AoE spatial lock
            if (HasImpactContext && _activeParameters.HasOverride(VfxParameterMask.SurfaceOffsetMeters))
            {
                var imp = ActiveImpactContext;
                imp.SurfaceOffset = _activeParameters.surfaceOffsetMeters;
                ActiveImpactContext = imp;
            }

            float aoeRatio = ComputeAoeScaleRatio();
            float primaryMaxRadius = 0f;
            if (_activeParameters.HasOverride(VfxParameterMask.AoeRadiusMeters))
            {
                primaryMaxRadius = _activeParameters.aoeRadiusMeters;
            }

            for (int i = 0; i < cues.Count && i < _cueBaselines.Count; i++)
            {
                var cue = cues[i];
                var baseCue = _cueBaselines[i];
                if (cue == null) continue;

                if (_activeParameters.HasOverride(VfxParameterMask.SurfaceOffsetMeters) &&
                    (cue.anchorPolicy == VfxAnchorPolicy.ImpactSurfaceAligned || baseCue.isDecal))
                {
                    cue.normalOffset = _activeParameters.surfaceOffsetMeters;
                }

                if (_activeParameters.HasOverride(VfxParameterMask.FlipbookOriginUvY) &&
                    cue.anchorPolicy == VfxAnchorPolicy.ImpactNormalBurst)
                {
                    cue.flipbookOriginUvY = _activeParameters.flipbookOriginUvY;
                }

                if (_activeParameters.HasOverride(VfxParameterMask.BillboardMode) &&
                    cue.anchorPolicy == VfxAnchorPolicy.ImpactNormalBurst)
                {
                    cue.billboardMode = _activeParameters.billboardMode;
                }

                if (_activeParameters.HasOverride(VfxParameterMask.DecalLifetimeSeconds) && baseCue.isDecal)
                {
                    cue.durationSeconds = _activeParameters.decalLifetimeSeconds;
                }

                // AoE Radius & Layer 4 1.0~1.3x spatial lock between Ground Decal and Primary volume
                if (_activeParameters.HasOverride(VfxParameterMask.AoeRadiusMeters) && baseCue.isAoeLinked)
                {
                    Vector3 scaled = baseCue.baseScale;
                    if (baseCue.isDecal)
                    {
                        float targetDecalDiam = primaryMaxRadius * 2.0f * 1.15f; // Locked inside 1.0~1.3x spatial lock
                        float basePlanar = Mathf.Max(0.1f, Mathf.Max(baseCue.baseScale.x, baseCue.baseScale.y));
                        float decalFactor = targetDecalDiam / basePlanar;
                        scaled = new Vector3(
                            baseCue.baseScale.x * decalFactor,
                            baseCue.baseScale.y * decalFactor,
                            baseCue.baseScale.z);
                    }
                    else
                    {
                        scaled = baseCue.baseScale * aoeRatio;
                    }
                    cue.baseScale = scaled;
                }
                else if (_activeParameters.HasOverride(VfxParameterMask.BeamLengthMeters) && baseCue.isBeam)
                {
                    float beamFactor = _activeParameters.beamLengthMeters / 4.0f;
                    cue.baseScale = new Vector3(baseCue.baseScale.x, baseCue.baseScale.y, baseCue.baseScale.z * beamFactor);
                    if (cue.anchorPolicy == VfxAnchorPolicy.TravelAxisAligned && HasSpawnContext)
                    {
                        Vector3 newTarget = ActiveSpawnContext.OriginPoint + ActiveSpawnContext.GetSafeForward() * _activeParameters.beamLengthMeters;
                        cue.endLocalPosition = transform.InverseTransformPoint(newTarget);
                    }
                }
            }

            // Sync beam length & flipbook/billboard overrides to deterministic sub-drivers
            var subDrivers = GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < subDrivers.Length; i++)
            {
                if (subDrivers[i] is VfxDeterministicNormalBurstDriver burstDriver)
                {
                    if (_activeParameters.HasOverride(VfxParameterMask.BillboardMode))
                        burstDriver.billboardMode = _activeParameters.billboardMode;
                    if (_activeParameters.HasOverride(VfxParameterMask.FlipbookOriginUvY))
                        burstDriver.flipbookOriginUvY = _activeParameters.flipbookOriginUvY;
                }
                else if (subDrivers[i] is VfxDeterministicTrailDriver trailDriver &&
                         _activeParameters.HasOverride(VfxParameterMask.BeamLengthMeters))
                {
                    Vector3 dir = (trailDriver.endWorldPos - trailDriver.startWorldPos);
                    dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward;
                    trailDriver.endWorldPos = trailDriver.startWorldPos + dir * _activeParameters.beamLengthMeters;
                }
                else if (subDrivers[i] is VfxDeterministicStripArcDriver stripDriver &&
                         _activeParameters.HasOverride(VfxParameterMask.BeamLengthMeters))
                {
                    stripDriver.maxArcSpan = _activeParameters.beamLengthMeters;
                }
                else if (subDrivers[i] is VfxDeterministicLightningDriver boltDriver &&
                         _activeParameters.HasOverride(VfxParameterMask.BeamLengthMeters))
                {
                    Vector3 dir = boltDriver.fixedEndWorld - boltDriver.fixedStartWorld;
                    dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward;
                    boltDriver.fixedEndWorld = boltDriver.fixedStartWorld + dir * _activeParameters.beamLengthMeters;
                }
            }

            // 4. ParticleSystem rate & tempo multipliers (LOD aware)
            ApplyParticleParameterOverrides();

            // 5. Renderer feature toggles & MaterialPropertyBlock shader overrides
            ApplyRendererParameterOverrides(false);

            // 6. Dynamic Light immediate sync when inactive or mid-frame
            if (transientLight != null && !EffectiveEnableDynamicLight)
            {
                transientLight.intensity = 0f;
                transientLight.enabled = false;
            }
        }

        private float ComputeAoeScaleRatio()
        {
            float refRadius = 2.5f;
            if (recipe != null && recipe.modules != null)
            {
                for (int i = 0; i < recipe.modules.Count; i++)
                {
                    var m = recipe.modules[i];
                    if (m != null && m.massRole == VfxMassRole.Primary && m.nominalRadius > 0.05f)
                    {
                        refRadius = m.nominalRadius;
                        break;
                    }
                }
            }
            return Mathf.Clamp(_activeParameters.aoeRadiusMeters / Mathf.Max(0.1f, refRadius), 0.1f, 10.0f);
        }

        private void ApplyParticleParameterOverrides()
        {
            if (_cachedParticles == null) return;
            bool hasRateOverride = _activeParameters.HasOverride(VfxParameterMask.ParticleRateMultiplier) ||
                                   _activeParameters.HasOverride(VfxParameterMask.LodTier) ||
                                   _activeParameters.HasOverride(VfxParamBit.QualityPreset);
            bool hasTempoOverride = _activeParameters.HasOverride(VfxParameterMask.TempoScale);
            bool hasGravity = _activeParameters.HasOverride(VfxParamBit.GravityMultiplier);
            bool hasAirDrag = _activeParameters.HasOverride(VfxParamBit.AirDrag);
            bool hasInitialSpeed = _activeParameters.HasOverride(VfxParamBit.BurstInitialSpeed);
            bool hasSpin = _activeParameters.HasOverride(VfxParamBit.AngularSpinSpeed);
            bool hasBounce = _activeParameters.HasOverride(VfxParamBit.BounceElasticity);
            bool hasTurbulence = _activeParameters.HasOverride(VfxParamBit.TurbulenceStrength);

            if (!hasRateOverride && !hasTempoOverride && !hasGravity && !hasAirDrag &&
                !hasInitialSpeed && !hasSpin && !hasBounce && !hasTurbulence)
            {
                return;
            }

            float rateMult = EffectiveParticleRateMultiplier;
            float tempo = EffectiveTempoScale;

            for (int i = 0; i < _cachedParticles.Length; i++)
            {
                var ps = _cachedParticles[i];
                if (ps == null) continue;
                if (!_particleBaselines.TryGetValue(ps, out var basePs)) continue;

                if (hasTempoOverride || hasGravity || hasInitialSpeed)
                {
                    var main = ps.main;
                    if (hasTempoOverride)
                    {
                        main.simulationSpeed = Mathf.Clamp(basePs.simulationSpeed * tempo, 0.05f, 10.0f);
                    }
                    if (hasGravity)
                    {
                        float gBase = Mathf.Abs(basePs.gravityModifierMultiplier) > 0.001f ? basePs.gravityModifierMultiplier : 1.0f;
                        main.gravityModifierMultiplier = gBase * _activeParameters.gravityMultiplier;
                    }
                    if (hasInitialSpeed)
                    {
                        main.startSpeedMultiplier = Mathf.Max(0f, _activeParameters.burstInitialSpeed);
                    }
                }

                if (hasAirDrag)
                {
                    var limitVel = ps.limitVelocityOverLifetime;
                    limitVel.enabled = _activeParameters.airDrag > 0.001f || basePs.limitVelEnabled;
                    limitVel.dragMultiplier = _activeParameters.airDrag;
                }

                if (hasSpin)
                {
                    var rot = ps.rotationOverLifetime;
                    rot.enabled = Mathf.Abs(_activeParameters.angularSpinSpeed) > 0.01f || basePs.rotOverLifeEnabled;
                    rot.zMultiplier = _activeParameters.angularSpinSpeed * Mathf.Deg2Rad;
                }

                if (hasBounce)
                {
                    var col = ps.collision;
                    if (col.enabled)
                    {
                        col.bounceMultiplier = _activeParameters.bounceElasticity;
                    }
                }

                if (hasTurbulence)
                {
                    var noise = ps.noise;
                    noise.enabled = _activeParameters.turbulenceStrength > 0.001f || basePs.noiseEnabled;
                    noise.strengthMultiplier = _activeParameters.turbulenceStrength;
                }

                if (hasRateOverride)
                {
                    var em = ps.emission;
                    em.rateOverTimeMultiplier = basePs.rateOverTimeMultiplier * rateMult;

                    if (basePs.burstCounts != null && basePs.burstCounts.Length > 0 && em.burstCount == basePs.burstCounts.Length)
                    {
                        var bursts = new ParticleSystem.Burst[em.burstCount];
                        em.GetBursts(bursts);
                        for (int b = 0; b < bursts.Length; b++)
                        {
                            short scaled = (short)Mathf.RoundToInt(basePs.burstCounts[b] * rateMult);
                            if (rateMult > 0f && basePs.burstCounts[b] > 0 && scaled == 0) scaled = 1;
                            bursts[b].minCount = scaled;
                            bursts[b].maxCount = scaled;
                        }
                        em.SetBursts(bursts);
                    }
                }
            }
        }

        private void ApplyRendererParameterOverrides(bool insideSimulateAt)
        {
            if (_cachedRenderers == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();

            bool enableDistort = EffectiveEnableDistortionPass;
            bool enableDebris = EffectiveEnableDebris;
            bool enableDecal = EffectiveEnableDecal;

            bool hasPrimaryColor = _activeParameters.HasOverride(VfxParameterMask.PrimaryColorHdr);
            bool hasSecondaryColor = _activeParameters.HasOverride(VfxParameterMask.SecondaryColorHdr);
            bool hasTertiaryColor = _activeParameters.HasOverride(VfxParamBit.TertiaryAccentColorHdr);
            bool hasSmokeAlbedo = _activeParameters.HasOverride(VfxParameterMask.SmokeAlbedoTint);
            bool hasSmokeShadow = _activeParameters.HasOverride(VfxParamBit.SmokeShadowTint);
            bool hasEmissionGain = _activeParameters.HasOverride(VfxParameterMask.EmissionGain);
            bool hasAlphaScale = _activeParameters.HasOverride(VfxParameterMask.AlphaScale);
            bool hasHueShift = _activeParameters.HasOverride(VfxParamBit.HueShiftDegrees);
            bool hasSaturation = _activeParameters.HasOverride(VfxParamBit.SaturationScale);
            bool hasContrastGamma = _activeParameters.HasOverride(VfxParamBit.ContrastGamma);
            bool hasErosionSharpness = _activeParameters.HasOverride(VfxParameterMask.ErosionSharpness);
            bool hasErosionSoftness = _activeParameters.HasOverride(VfxParamBit.ErosionSoftness);
            bool hasDistortionStrength = _activeParameters.HasOverride(VfxParameterMask.DistortionStrength);
            bool hasLightingResponse = _activeParameters.HasOverride(VfxParameterMask.LightingResponse);
            bool hasAmbientGi = _activeParameters.HasOverride(VfxParamBit.AmbientGiStrength);
            bool hasSoftParticleFade = _activeParameters.HasOverride(VfxParameterMask.SoftParticleFade);
            bool hasFresnelPower = _activeParameters.HasOverride(VfxParamBit.FresnelPower);
            bool hasFlowScroll = _activeParameters.HasOverride(VfxParamBit.FlowScrollSpeedU) ||
                                 _activeParameters.HasOverride(VfxParamBit.FlowScrollSpeedV);
            bool hasNoiseTiling = _activeParameters.HasOverride(VfxParamBit.NoiseTilingScale);
            bool hasArcAngle = _activeParameters.HasOverride(VfxParameterMask.ArcAngleDegrees);
            bool hasSurfaceKind = _activeParameters.HasOverride(VfxParameterMask.SurfaceKind);

            bool anyToggleOverride =
                _activeParameters.HasOverride(VfxParameterMask.EnableDistortionPass) ||
                _activeParameters.HasOverride(VfxParameterMask.EnableDebris) ||
                _activeParameters.HasOverride(VfxParameterMask.EnableDecal) ||
                _activeParameters.HasOverride(VfxParameterMask.LodTier) ||
                _activeParameters.HasOverride(VfxParamBit.QualityPreset);

            bool anyShaderOverride =
                hasPrimaryColor || hasSecondaryColor || hasTertiaryColor || hasSmokeAlbedo || hasSmokeShadow ||
                hasEmissionGain || hasAlphaScale || hasHueShift || hasSaturation || hasContrastGamma ||
                hasErosionSharpness || hasErosionSoftness || hasDistortionStrength ||
                hasLightingResponse || hasAmbientGi || hasSoftParticleFade || hasFresnelPower ||
                hasFlowScroll || hasNoiseTiling || hasArcAngle || hasSurfaceKind;

            if (!anyToggleOverride && !anyShaderOverride) return;

            for (int i = 0; i < _cachedRenderers.Length; i++)
            {
                var r = _cachedRenderers[i];
                if (r == null) continue;

                _rendererBaselines.TryGetValue(r, out var baseRen);

                if (anyToggleOverride)
                {
                    bool shouldEnable = baseRen.enabled;
                    if (baseRen.isDistortion && !enableDistort) shouldEnable = false;
                    if (baseRen.isDebris && !enableDebris) shouldEnable = false;
                    if (baseRen.isDecal && !enableDecal) shouldEnable = false;
                    r.enabled = shouldEnable;
                }

                if (!anyShaderOverride || r.sharedMaterial == null) continue;
                var mat = r.sharedMaterial;

                // Keep opaque rock debris untinted by HDR fire color
                bool skipColorTint = baseRen.isDebris || baseRen.isDistortion;

                r.GetPropertyBlock(_mpb);
                bool touched = false;

                if (!skipColorTint)
                {
                    if (hasPrimaryColor)
                    {
                        if (mat.HasProperty(PrimaryColorId)) { _mpb.SetColor(PrimaryColorId, _activeParameters.primaryColorHdr); touched = true; }
                        if (mat.HasProperty(EmissionColorId)) { _mpb.SetColor(EmissionColorId, _activeParameters.primaryColorHdr); touched = true; }
                        if (mat.HasProperty(BoltColorId)) { _mpb.SetColor(BoltColorId, _activeParameters.primaryColorHdr); touched = true; }
                        if (mat.HasProperty(TintColorId) && !mat.HasProperty(PrimaryColorId)) { _mpb.SetColor(TintColorId, _activeParameters.primaryColorHdr); touched = true; }
                        if (r is ParticleSystemRenderer && mat.HasProperty(BaseColorId) && !mat.HasProperty(PrimaryColorId))
                        {
                            Color clamped = new Color(
                                Mathf.Clamp(_activeParameters.primaryColorHdr.r, 0f, 3.0f),
                                Mathf.Clamp(_activeParameters.primaryColorHdr.g, 0f, 3.0f),
                                Mathf.Clamp(_activeParameters.primaryColorHdr.b, 0f, 3.0f),
                                1f);
                            _mpb.SetColor(BaseColorId, clamped);
                            touched = true;
                        }
                    }
                    if (hasSecondaryColor && mat.HasProperty(SecondaryColorId))
                    {
                        _mpb.SetColor(SecondaryColorId, _activeParameters.secondaryColorHdr);
                        touched = true;
                    }
                    if (hasTertiaryColor)
                    {
                        if (mat.HasProperty(CoreHotColorId)) { _mpb.SetColor(CoreHotColorId, _activeParameters.tertiaryAccentColorHdr); touched = true; }
                        if (mat.HasProperty(TertiaryColorId)) { _mpb.SetColor(TertiaryColorId, _activeParameters.tertiaryAccentColorHdr); touched = true; }
                    }
                    if (hasSmokeAlbedo)
                    {
                        if (mat.HasProperty(SmokeAlbedoId)) { _mpb.SetColor(SmokeAlbedoId, _activeParameters.smokeAlbedoTint); touched = true; }
                        if (mat.HasProperty(AlbedoTintId)) { _mpb.SetColor(AlbedoTintId, _activeParameters.smokeAlbedoTint); touched = true; }
                    }
                    if (hasSmokeShadow && mat.HasProperty(ShadowTintId))
                    {
                        _mpb.SetColor(ShadowTintId, _activeParameters.smokeShadowTint);
                        touched = true;
                    }
                }

                if (hasHueShift && mat.HasProperty(HueShiftDegreesId))
                {
                    _mpb.SetFloat(HueShiftDegreesId, _activeParameters.hueShiftDegrees);
                    touched = true;
                }
                if (hasSaturation && mat.HasProperty(SaturationScaleId))
                {
                    _mpb.SetFloat(SaturationScaleId, _activeParameters.saturationScale);
                    touched = true;
                }
                if (hasContrastGamma && mat.HasProperty(ContrastGammaId))
                {
                    _mpb.SetFloat(ContrastGammaId, _activeParameters.contrastGamma);
                    touched = true;
                }

                if (hasEmissionGain)
                {
                    if (mat.HasProperty(EmissionIntensityId))
                    {
                        _mpb.SetFloat(EmissionIntensityId, Mathf.Max(0f, baseRen.baseEmissionIntensity * _activeParameters.emissionGain));
                        touched = true;
                    }
                    if (mat.HasProperty(EmissionGainId))
                    {
                        _mpb.SetFloat(EmissionGainId, _activeParameters.emissionGain);
                        touched = true;
                    }
                }

                if (hasAlphaScale && (!insideSimulateAt || !_cueDrivenOpacityRenderers.Contains(r)))
                {
                    if (mat.HasProperty(OpacityId))
                    {
                        _mpb.SetFloat(OpacityId, Mathf.Max(0f, baseRen.baseOpacity * _activeParameters.alphaScale));
                        touched = true;
                    }
                    if (mat.HasProperty(AlphaScaleId))
                    {
                        _mpb.SetFloat(AlphaScaleId, Mathf.Max(0f, baseRen.baseAlphaScale * _activeParameters.alphaScale));
                        touched = true;
                    }
                }

                if (hasErosionSoftness && mat.HasProperty(ErosionSoftnessId))
                {
                    _mpb.SetFloat(ErosionSoftnessId, Mathf.Clamp(_activeParameters.erosionSoftness, 0.01f, 0.8f));
                    touched = true;
                }
                else if (hasErosionSharpness && mat.HasProperty(ErosionSoftnessId))
                {
                    // Higher sharpness -> smaller softness band
                    float softness = Mathf.Clamp(0.08f * (0.35f / Mathf.Max(0.05f, _activeParameters.erosionSharpness)), 0.01f, 0.5f);
                    _mpb.SetFloat(ErosionSoftnessId, softness);
                    touched = true;
                }

                if (hasDistortionStrength)
                {
                    if (mat.HasProperty(WarpStrengthId))
                    {
                        _mpb.SetFloat(WarpStrengthId, Mathf.Clamp(baseRen.baseWarpStrength * _activeParameters.distortionStrength, 0f, 0.5f));
                        touched = true;
                    }
                    if (mat.HasProperty(DistortionStrengthId))
                    {
                        _mpb.SetFloat(DistortionStrengthId, _activeParameters.distortionStrength);
                        touched = true;
                    }
                }

                if (hasLightingResponse && mat.HasProperty(LightingResponseId))
                {
                    _mpb.SetFloat(LightingResponseId, _activeParameters.lightingResponse);
                    touched = true;
                }

                if (hasAmbientGi && mat.HasProperty(AmbientStrengthId))
                {
                    _mpb.SetFloat(AmbientStrengthId, _activeParameters.ambientGiStrength);
                    touched = true;
                }

                if (hasSoftParticleFade && mat.HasProperty(SoftParticleFadeId))
                {
                    _mpb.SetFloat(SoftParticleFadeId, _activeParameters.softParticleFade);
                    touched = true;
                }

                if (hasFresnelPower && mat.HasProperty(FresnelPowerId))
                {
                    _mpb.SetFloat(FresnelPowerId, _activeParameters.fresnelPower);
                    touched = true;
                }

                if (hasFlowScroll && mat.HasProperty(FlowScrollSpeedId))
                {
                    float uSpeed = _activeParameters.HasOverride(VfxParamBit.FlowScrollSpeedU) ? _activeParameters.flowScrollSpeedU : 0.0f;
                    float vSpeed = _activeParameters.HasOverride(VfxParamBit.FlowScrollSpeedV) ? _activeParameters.flowScrollSpeedV : 0.45f;
                    _mpb.SetVector(FlowScrollSpeedId, new Vector4(uSpeed, vSpeed, 0f, 0f));
                    touched = true;
                }

                if (hasNoiseTiling && mat.HasProperty(NoiseTilingScaleId))
                {
                    _mpb.SetFloat(NoiseTilingScaleId, _activeParameters.noiseTilingScale);
                    touched = true;
                }

                if (hasArcAngle && mat.HasProperty(ArcAngleDegreesId))
                {
                    _mpb.SetFloat(ArcAngleDegreesId, _activeParameters.arcAngleDegrees);
                    touched = true;
                }

                if (hasSurfaceKind && mat.HasProperty(SurfaceKindId))
                {
                    _mpb.SetFloat(SurfaceKindId, (float)(int)_activeParameters.surfaceKind);
                    touched = true;
                }

                if (touched)
                {
                    r.SetPropertyBlock(_mpb);
                }
            }
        }

        // -----------------------------------------------------------------
        // Playback, Loop Control, Pool Reset & Lifecycle Callbacks
        // -----------------------------------------------------------------

        public void Play()
        {
            RefreshCaches();
            ElapsedSeconds = 0f;
            _isPlaying = true;
            _stopRequested = false;
            _completedDispatched = false;
            _impactEventDispatched = false;
            _dynamicImpactTriggered = false;
            _sfxCueDispatched = false;
            _hitStopCueDispatched = false;
            _damageRadiusCueDispatched = false;
            _endStartElapsed = -1f;
            _impactStartElapsed = -1f;

            if (defaultParameters.HasAnyOverride)
            {
                VfxParameterBlock merged = defaultParameters;
                merged.Sanitize();
                if (_activeParameters.HasAnyOverride)
                {
                    merged.ApplyFrom(in _activeParameters);
                }
                _activeParameters = merged;
            }

            ApplyActiveParametersToRuntime();

            VfxLifecycleState initialState = ResolveState(0f);
            CurrentState = initialState;

            OnStarted?.Invoke(this);
            OnPhaseChanged?.Invoke(this, CurrentPhase);

            DispatchStartGameplayCues();

            SeedAllParticles();
            SimulateAtInternal(0f, dispatchPhaseEvents: true);
        }

        private void DispatchStartGameplayCues()
        {
            if (!_sfxCueDispatched && _activeParameters.HasOverride(VfxParamBit.SfxCueId) && _activeParameters.sfxCueId > 0)
            {
                _sfxCueDispatched = true;
                OnGameplayCue?.Invoke(this, "sfx", _activeParameters.sfxCueId);
            }

            if (lifecycleMode != VfxLifecycleMode.CastTravelImpact)
            {
                DispatchImpactGameplayCues();
            }
        }

        private void DispatchImpactGameplayCues()
        {
            if (!_hitStopCueDispatched && _activeParameters.HasOverride(VfxParamBit.HitStopMs) && _activeParameters.hitStopMs > 0f)
            {
                _hitStopCueDispatched = true;
                OnGameplayCue?.Invoke(this, "hitStopMs", _activeParameters.hitStopMs);
            }

            if (!_damageRadiusCueDispatched && _activeParameters.HasOverride(VfxParamBit.DamageRadiusSyncRatio))
            {
                _damageRadiusCueDispatched = true;
                OnGameplayCue?.Invoke(this, "damageRadius", EffectiveDamageRadiusMeters);
            }
        }

        /// <summary>
        /// Smoothly transitions a sustained <see cref="VfxLifecycleMode.StartLoopEnd"/> effect out of Loop into its End dissolve phase.
        /// Essential for infinite loop mode (<c>loopDuration &lt;= 0</c>).
        /// </summary>
        public void StopLoop()
        {
            if (_stopRequested) return;
            _stopRequested = true;

            if (lifecycleMode == VfxLifecycleMode.StartLoopEnd)
            {
                float startDur = EffectiveStartDuration;
                _endStartElapsed = Mathf.Max(ElapsedSeconds, startDur);

                if (_isPlaying && CurrentState == VfxLifecycleState.Loop)
                {
                    TransitionStateIfNeeded(VfxLifecycleState.End, dispatchEvents: true);
                }
            }
        }

        /// <summary>
        /// Legacy alias for <see cref="StopLoop"/>. Preserved for 100% backward compatibility.
        /// </summary>
        public void RequestEndLoop()
        {
            StopLoop();
        }

        /// <summary>
        /// Advances runtime playback by <paramref name="deltaTime"/> seconds (scaled by <c>tempoScale</c>).
        /// Called automatically by Unity's <c>Update()</c>, and callable directly in EditMode tests for deterministic stepping.
        /// </summary>
        public void Step(float deltaTime)
        {
            if (!_isPlaying) return;
            if (deltaTime < 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime)) return;

            float scaledDt = deltaTime * EffectiveTempoScale;
            ElapsedSeconds += scaledDt;
            SimulateAtInternal(ElapsedSeconds, dispatchPhaseEvents: true);
        }

        /// <summary>
        /// Completely resets timeline, state machine, cues, particles, lights, MaterialPropertyBlocks,
        /// parameter overrides, and external event subscribers so the instance can be reused 100+ times from an object pool with zero dirty state.
        /// Increments <see cref="PoolGeneration"/> to invalidate stale <see cref="VfxHandle"/> instances.
        /// </summary>
        public void ResetForPool()
        {
            RefreshCaches();

            PoolGeneration = unchecked(PoolGeneration + 1u);
            if (PoolGeneration == 0u) PoolGeneration = 1u;

            _isPlaying = false;
            _stopRequested = false;
            _completedDispatched = false;
            _impactEventDispatched = false;
            _dynamicImpactTriggered = false;
            _sfxCueDispatched = false;
            _hitStopCueDispatched = false;
            _damageRadiusCueDispatched = false;
            _endStartElapsed = -1f;
            _impactStartElapsed = -1f;

            ElapsedSeconds = 0f;
            CurrentState = VfxLifecycleState.Idle;
            CurrentCameraShakeOffset = Vector3.zero;
            ActiveSpawnContext = default;
            ActiveImpactContext = default;
            HasSpawnContext = false;
            HasImpactContext = false;

            // Clear external callbacks (keep InternalOnCompletedForPool owned by VfxPoolManager)
            OnStarted = null;
            OnPhaseChanged = null;
            OnImpactTriggered = null;
            OnCompleted = null;
            OnGameplayCue = null;

            // Reset parameter overrides
            _activeParameters = VfxParameterBlock.CreateDefault();

            // Restore baseline transform & director fields
            if (_baselineCaptured)
            {
                transform.localScale = _baselineRootScale;
                transform.localRotation = _baselineRootRotation;
                _spawnBaseLocalRotation = _baselineRootRotation;
                randomSeed = _baselineRandomSeed;
                startDuration = _baselineStartDuration;
                loopHoldDuration = _baselineLoopHoldDuration;
                endDuration = _baselineEndDuration;
                castDuration = _baselineCastDuration;
                travelDuration = _baselineTravelDuration;
                impactDuration = _baselineImpactDuration;
                lightColor = _baselineLightColor;
                peakLightIntensity = _baselinePeakLightIntensity;
                lightRange = _baselineLightRange;
                enableMicroShake = _baselineEnableMicroShake;
                microShakeAmplitude = _baselineMicroShakeAmplitude;
                microShakeWindowSeconds = _baselineMicroShakeWindow;
            }

            // Restore cue baselines
            for (int i = 0; i < cues.Count && i < _cueBaselines.Count; i++)
            {
                var cue = cues[i];
                var b = _cueBaselines[i];
                if (cue == null) continue;
                cue.baseScale = b.baseScale;
                cue.durationSeconds = b.durationSeconds;
                cue.delayMs = b.delayMs;
                cue.normalOffset = b.normalOffset;
                cue.flipbookOriginUvY = b.flipbookOriginUvY;
                cue.billboardMode = b.billboardMode;
                if (cue.targetObject != null)
                {
                    cue.targetObject.transform.localScale = b.baseScale;
                    cue.targetObject.SetActive(b.initialActive);
                }
            }

            // Reset all ParticleSystems
            if (_cachedParticles != null)
            {
                for (int i = 0; i < _cachedParticles.Length; i++)
                {
                    var ps = _cachedParticles[i];
                    if (ps == null) continue;
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    ps.Clear(true);
                    if (_particleBaselines.TryGetValue(ps, out var bp))
                    {
                        var main = ps.main;
                        main.simulationSpeed = bp.simulationSpeed;
                        main.gravityModifierMultiplier = bp.gravityModifierMultiplier;
                        main.startSpeedMultiplier = bp.startSpeedMultiplier;
                        var limitVel = ps.limitVelocityOverLifetime;
                        limitVel.enabled = bp.limitVelEnabled;
                        limitVel.dragMultiplier = bp.dragMultiplier;
                        var rot = ps.rotationOverLifetime;
                        rot.enabled = bp.rotOverLifeEnabled;
                        rot.zMultiplier = bp.rotOverLifeZMultiplier;
                        var col = ps.collision;
                        col.enabled = bp.collisionEnabled;
                        col.bounceMultiplier = bp.bounceMultiplier;
                        var noise = ps.noise;
                        noise.enabled = bp.noiseEnabled;
                        noise.strengthMultiplier = bp.noiseStrengthMultiplier;
                        var em = ps.emission;
                        em.rateOverTimeMultiplier = bp.rateOverTimeMultiplier;
                        if (bp.burstCounts != null && em.burstCount == bp.burstCounts.Length)
                        {
                            var bursts = new ParticleSystem.Burst[em.burstCount];
                            em.GetBursts(bursts);
                            for (int bIdx = 0; bIdx < bursts.Length; bIdx++)
                            {
                                bursts[bIdx].minCount = bp.burstCounts[bIdx];
                                bursts[bIdx].maxCount = bp.burstCounts[bIdx];
                            }
                            em.SetBursts(bursts);
                        }
                    }
                }
            }

#if VFXFORGE_HAS_VFXGRAPH
            // Reset VFX Graphs
            if (_cachedVfxGraphs != null)
            {
                for (int i = 0; i < _cachedVfxGraphs.Length; i++)
                {
                    if (_cachedVfxGraphs[i] != null)
                    {
                        _cachedVfxGraphs[i].Reinit();
                    }
                }
            }
#endif

            // Clear MaterialPropertyBlocks & restore Renderer states (zero material leak)
            if (_cachedRenderers != null)
            {
                for (int i = 0; i < _cachedRenderers.Length; i++)
                {
                    var r = _cachedRenderers[i];
                    if (r == null) continue;
                    r.SetPropertyBlock(null);
                    if (_rendererBaselines.TryGetValue(r, out var br))
                    {
                        r.enabled = br.enabled;
                    }
                }
            }

            // Reset dynamic light
            if (transientLight != null)
            {
                transientLight.intensity = 0f;
                transientLight.range = lightRange;
                transientLight.color = lightColor;
                transientLight.enabled = false;
            }
        }

        /// <summary>
        /// Zero-GC runtime spatial spawn binding. Configures origin, travel axis, socket attachment,
        /// and optional pre-resolved impact context across all cues and deterministic sub-drivers.
        /// </summary>
        public void ApplySpawnContext(in VfxSpawnContext context)
        {
            ActiveSpawnContext = context;
            HasSpawnContext = true;

            Vector3 travelForward = context.GetSafeForward();
            Vector3 upRef = Mathf.Abs(Vector3.Dot(travelForward, Vector3.up)) > 0.99f ? Vector3.forward : Vector3.up;
            Quaternion travelRot = Quaternion.LookRotation(travelForward, upRef);

            for (int i = 0; i < cues.Count; i++)
            {
                var cue = cues[i];
                if (cue == null || cue.targetObject == null) continue;

                switch (cue.anchorPolicy)
                {
                    case VfxAnchorPolicy.OriginWorldUp:
                        if (cue.bindToSpawnOrigin)
                        {
                            cue.targetObject.transform.position = context.OriginPoint;
                            if (cue.keepBillboardFacingCamera)
                            {
                                AlignBillboardToCamera(cue.targetObject.transform);
                            }
                        }
                        break;

                    case VfxAnchorPolicy.TravelAxisAligned:
                    {
                        Vector3 endWorld = context.TargetPoint;
                        if (context.HasImpact && cue.normalOffset > 0.0001f)
                        {
                            endWorld = context.Impact.GetOffsetPoint(cue.normalOffset);
                        }
                        cue.animateLocalPosition = true;
                        cue.startLocalPosition = transform.InverseTransformPoint(context.OriginPoint);
                        cue.endLocalPosition = transform.InverseTransformPoint(endWorld);
                        if (cue.alignRotationToTravelAxis)
                        {
                            cue.targetObject.transform.rotation = travelRot;
                        }
                        break;
                    }

                    case VfxAnchorPolicy.AttachSocket:
                        if (context.AttachSocket != null)
                        {
                            cue.targetObject.transform.SetPositionAndRotation(
                                context.AttachSocket.position,
                                context.AttachSocket.rotation);
                        }
                        break;
                }
            }

            var receivers = GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < receivers.Length; i++)
            {
                if (receivers[i] is ISpawnContextReceiver spawnReceiver)
                {
                    spawnReceiver.ApplySpawnContext(in context);
                }
            }

            if (context.HasImpact)
            {
                BindImpactInternal(in context.Impact, isDynamicLiveTrigger: false);
            }
        }

        /// <summary>
        /// Zero-GC runtime impact binding. Aligns ImpactSurfaceAligned decals, ImpactNormalBurst 6-Way smoke,
        /// and ImpactReflectHemisphere sparks dynamically to HitPoint, HitNormal, and IncomingDirection.
        /// When invoked live during Cast or Travel phase, immediately transitions to Impact and fires <see cref="OnImpactTriggered"/>.
        /// </summary>
        public void TriggerImpact(in VfxImpactContext impactContext)
        {
            BindImpactInternal(in impactContext, isDynamicLiveTrigger: true);
        }

        private void BindImpactInternal(in VfxImpactContext impactContext, bool isDynamicLiveTrigger)
        {
            VfxImpactContext resolved = impactContext;
            if (_activeParameters.HasOverride(VfxParameterMask.SurfaceOffsetMeters))
            {
                resolved.SurfaceOffset = _activeParameters.surfaceOffsetMeters;
            }

            ActiveImpactContext = resolved;
            HasImpactContext = true;

            for (int i = 0; i < cues.Count; i++)
            {
                var cue = cues[i];
                if (cue == null || cue.targetObject == null) continue;

                if (cue.anchorPolicy == VfxAnchorPolicy.TravelAxisAligned && cue.normalOffset > 0.0001f)
                {
                    cue.endLocalPosition = transform.InverseTransformPoint(resolved.GetOffsetPoint(cue.normalOffset));
                }
                else
                {
                    ApplyCueSpatialAnchor(cue, 0f);
                }
            }

            var receivers = GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < receivers.Length; i++)
            {
                if (receivers[i] is IImpactContextReceiver impactReceiver)
                {
                    impactReceiver.ApplyImpactContext(in resolved);
                }
            }

            if (isDynamicLiveTrigger)
            {
                if (_isPlaying &&
                    lifecycleMode == VfxLifecycleMode.CastTravelImpact &&
                    (CurrentState == VfxLifecycleState.Cast || CurrentState == VfxLifecycleState.Travel))
                {
                    _dynamicImpactTriggered = true;
                    _impactStartElapsed = ElapsedSeconds;
                    TransitionStateIfNeeded(VfxLifecycleState.Impact, dispatchEvents: true);
                }

                if (!_impactEventDispatched)
                {
                    _impactEventDispatched = true;
                    OnImpactTriggered?.Invoke(this, resolved);
                    DispatchImpactGameplayCues();
                }
            }
        }

        private void ApplyCueSpatialAnchor(VfxCueEntry cue, float normalizedLocalTime)
        {
            if (cue == null || cue.targetObject == null) return;
            Transform t = cue.targetObject.transform;

            switch (cue.anchorPolicy)
            {
                case VfxAnchorPolicy.OriginWorldUp:
                    if (HasSpawnContext && cue.bindToSpawnOrigin)
                    {
                        t.position = ActiveSpawnContext.OriginPoint;
                    }
                    if (cue.keepBillboardFacingCamera)
                    {
                        AlignBillboardToCamera(t);
                    }
                    break;

                case VfxAnchorPolicy.AttachSocket:
                    if (HasSpawnContext && ActiveSpawnContext.AttachSocket != null)
                    {
                        t.SetPositionAndRotation(
                            ActiveSpawnContext.AttachSocket.position,
                            ActiveSpawnContext.AttachSocket.rotation);
                    }
                    break;

                case VfxAnchorPolicy.TravelAxisAligned:
                    if (HasSpawnContext && cue.alignRotationToTravelAxis)
                    {
                        Vector3 fwd = ActiveSpawnContext.GetSafeForward();
                        Vector3 upRef = Mathf.Abs(Vector3.Dot(fwd, Vector3.up)) > 0.99f ? Vector3.forward : Vector3.up;
                        t.rotation = Quaternion.LookRotation(fwd, upRef);
                    }
                    break;

                case VfxAnchorPolicy.ImpactSurfaceAligned:
                    if (HasImpactContext)
                    {
                        float offset = Mathf.Max(cue.normalOffset, ActiveImpactContext.SurfaceOffset);
                        Vector3 worldPos = ActiveImpactContext.GetOffsetPoint(offset);
                        Quaternion worldRot = cue.alignQuadNormalToSurface
                            ? ActiveImpactContext.GetQuadSurfaceRotation()
                            : ActiveImpactContext.GetSurfaceRotation();
                        t.SetPositionAndRotation(worldPos, worldRot);
                    }
                    break;

                case VfxAnchorPolicy.ImpactNormalBurst:
                    if (HasImpactContext)
                    {
                        var impact = ActiveImpactContext;
                        VfxDeterministicNormalBurstDriver.ApplyNormalBurstTransform(
                            t,
                            in impact,
                            normalizedLocalTime,
                            cue.billboardMode,
                            cue.flipbookOriginUvY,
                            cue.normalPivotBias,
                            cue.normalOffset,
                            cue.impactBurstDriftMeters,
                            cue.lateThermalUpdraft,
                            cue.impactUpdraftMeters,
                            cue.keepBillboardFacingCamera,
                            billboardCamera);
                    }
                    break;

                case VfxAnchorPolicy.ImpactReflectHemisphere:
                    if (HasImpactContext)
                    {
                        float offset = Mathf.Max(0.06f, cue.normalOffset);
                        t.SetPositionAndRotation(
                            ActiveImpactContext.GetOffsetPoint(offset),
                            ActiveImpactContext.GetHemisphereBurstRotation());
                    }
                    break;
            }
        }

        private void AlignBillboardToCamera(Transform target)
        {
            Camera cam = billboardCamera != null ? billboardCamera : Camera.main;
            if (cam == null || target == null) return;
            target.LookAt(cam.transform.position, Vector3.up);
            target.Rotate(0f, 180f, 0f);
        }

        private void Update()
        {
            if (!_isPlaying) return;
            Step(Time.deltaTime);
        }

        public float GetTotalDuration()
        {
            float delay = EffectiveStartDelay;
            switch (lifecycleMode)
            {
                case VfxLifecycleMode.StartLoopEnd:
                    if (IsInfiniteLoopMode)
                    {
                        if (_stopRequested && _endStartElapsed >= 0f)
                        {
                            return _endStartElapsed + EffectiveEndDuration;
                        }
                        return delay + EffectiveStartDuration + 1.5f + EffectiveEndDuration;
                    }
                    if (_stopRequested && _endStartElapsed >= 0f)
                    {
                        return _endStartElapsed + EffectiveEndDuration;
                    }
                    return delay + EffectiveStartDuration + EffectiveLoopDuration + EffectiveEndDuration;

                case VfxLifecycleMode.CastTravelImpact:
                    if (_dynamicImpactTriggered && _impactStartElapsed >= 0f)
                    {
                        return _impactStartElapsed + impactDuration;
                    }
                    return delay + EffectiveCastDuration + EffectiveTravelDuration + EffectiveImpactDelay + impactDuration;

                default:
                    return delay + oneShotDuration;
            }
        }

        public VfxLifecycleState ResolveState(float t)
        {
            float delay = EffectiveStartDelay;
            if (t < 0f) return VfxLifecycleState.Idle;
            if (delay > 0.0001f && t < delay) return VfxLifecycleState.Idle;
            float localT = t - delay;

            switch (lifecycleMode)
            {
                case VfxLifecycleMode.StartLoopEnd:
                {
                    float startDur = EffectiveStartDuration;
                    float loopDur = EffectiveLoopDuration;
                    float endDur = EffectiveEndDuration;

                    if (localT < startDur) return VfxLifecycleState.Start;

                    if (loopDur <= 0.0001f)
                    {
                        // Infinite loop mode: hold Loop until StopLoop() is called
                        if (!_stopRequested || _endStartElapsed < 0f)
                        {
                            return VfxLifecycleState.Loop;
                        }
                        if (t < _endStartElapsed) return VfxLifecycleState.Loop;
                        if (t < _endStartElapsed + endDur) return VfxLifecycleState.End;
                        return VfxLifecycleState.Completed;
                    }

                    if (_stopRequested && _endStartElapsed >= 0f)
                    {
                        if (t < _endStartElapsed) return VfxLifecycleState.Loop;
                        if (t < _endStartElapsed + endDur) return VfxLifecycleState.End;
                        return VfxLifecycleState.Completed;
                    }

                    if (localT < startDur + loopDur) return VfxLifecycleState.Loop;
                    if (localT < startDur + loopDur + endDur) return VfxLifecycleState.End;
                    return VfxLifecycleState.Completed;
                }

                case VfxLifecycleMode.CastTravelImpact:
                {
                    if (_dynamicImpactTriggered && _impactStartElapsed >= 0f)
                    {
                        if (t < _impactStartElapsed + impactDuration) return VfxLifecycleState.Impact;
                        return VfxLifecycleState.Completed;
                    }

                    float castDur = EffectiveCastDuration;
                    float travelDur = EffectiveTravelDuration + EffectiveImpactDelay;
                    if (localT < castDur) return VfxLifecycleState.Cast;
                    if (localT < castDur + travelDur) return VfxLifecycleState.Travel;
                    if (localT < castDur + travelDur + impactDuration) return VfxLifecycleState.Impact;
                    return VfxLifecycleState.Completed;
                }

                default:
                    return localT < oneShotDuration ? VfxLifecycleState.Start : VfxLifecycleState.Completed;
            }
        }

        private void TransitionStateIfNeeded(VfxLifecycleState newState, bool dispatchEvents)
        {
            if (newState == CurrentState) return;
            CurrentState = newState;

            if (!dispatchEvents) return;

            OnPhaseChanged?.Invoke(this, CurrentPhase);

            if (newState == VfxLifecycleState.Impact)
            {
                if (HasImpactContext && !_impactEventDispatched)
                {
                    _impactEventDispatched = true;
                    OnImpactTriggered?.Invoke(this, ActiveImpactContext);
                }
                DispatchImpactGameplayCues();
            }
        }

        private void SeedAllParticles()
        {
            if (_cachedParticles == null) RefreshCaches();
            for (int i = 0; i < _cachedParticles.Length; i++)
            {
                var ps = _cachedParticles[i];
                if (ps == null) continue;
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ps.useAutoRandomSeed = false;
                ps.randomSeed = unchecked(randomSeed + (uint)(i * 7919));
            }
        }

        /// <summary>
        /// Deterministic evaluation at exact timestamp t (seconds).
        /// Safe to call from Editor batchmode capture loops with zero frame-time drift.
        /// </summary>
        public void SimulateAt(float t)
        {
            SimulateAtInternal(t, dispatchPhaseEvents: true);
        }

        private void SimulateAtInternal(float t, bool dispatchPhaseEvents)
        {
            if (_cachedParticles == null || _cachedRenderers == null)
            {
                RefreshCaches();
            }

            float clampedT = Mathf.Max(0f, t);
            ElapsedSeconds = clampedT;

            VfxLifecycleState resolvedState = ResolveState(clampedT);
            TransitionStateIfNeeded(resolvedState, dispatchPhaseEvents);

            float startDelay = EffectiveStartDelay;
            bool inStartDelay = startDelay > 0.0001f && clampedT < startDelay;
            float effectiveTime = Mathf.Max(0f, clampedT - startDelay);

            // In infinite loop mode while looping, fold evaluation time smoothly inside the loop window
            float evalT = effectiveTime;
            if (lifecycleMode == VfxLifecycleMode.StartLoopEnd &&
                IsInfiniteLoopMode &&
                !_stopRequested &&
                effectiveTime > EffectiveStartDuration)
            {
                float startDur = EffectiveStartDuration;
                float cycleLen = Mathf.Max(0.25f, loopHoldDuration > 0.05f ? loopHoldDuration : 1.5f);
                evalT = startDur + Mathf.Repeat(effectiveTime - startDur, cycleLen);
            }

            float activeDuration = Mathf.Max(0.05f, GetTotalDuration() - startDelay);
            float normalizedT = inStartDelay ? 0f : Mathf.Clamp01(evalT / activeDuration);
            float fadeInRatio = EffectiveFadeInRatio;
            bool hasFadeInOverride = _activeParameters.HasOverride(VfxParamBit.FadeInRatio);

            float alphaScaleMult = _activeParameters.HasOverride(VfxParameterMask.AlphaScale)
                ? _activeParameters.alphaScale
                : 1.0f;
            float arcScaleFactor = _activeParameters.HasOverride(VfxParameterMask.ArcAngleDegrees)
                ? Mathf.Clamp(_activeParameters.arcAngleDegrees / 240.0f, 0.125f, 1.5f)
                : 1.0f;
            bool enableDebris = EffectiveEnableDebris;
            bool enableDecal = EffectiveEnableDecal;
            bool enableDistort = EffectiveEnableDistortionPass;

            _cueDrivenFlipbookRenderers.Clear();
            _cueDrivenOpacityRenderers.Clear();
            _cueParticleDelays.Clear();

            // 1. Evaluate ms Cue Sheet (non-uniform scale, rotation, translation, and shader curves)
            for (int i = 0; i < cues.Count; i++)
            {
                var cue = cues[i];
                if (cue == null || cue.targetObject == null) continue;

                CueBaseline baseCue = i < _cueBaselines.Count ? _cueBaselines[i] : default;
                bool blockedByToggle = (baseCue.isDebris && !enableDebris) ||
                                       (baseCue.isDecal && !enableDecal) ||
                                       (baseCue.isDistortion && !enableDistort);

                float startSec = cue.delayMs * 0.001f;
                if (_activeParameters.HasOverride(VfxParameterMask.ImpactDelaySeconds) &&
                    (cue.anchorPolicy == VfxAnchorPolicy.ImpactSurfaceAligned ||
                     cue.anchorPolicy == VfxAnchorPolicy.ImpactNormalBurst ||
                     cue.anchorPolicy == VfxAnchorPolicy.ImpactReflectHemisphere))
                {
                    startSec += _activeParameters.impactDelaySeconds;
                }

                float localT = evalT - startSec;
                bool active = !inStartDelay && !blockedByToggle && localT >= 0f && localT <= cue.durationSeconds;

                if (cue.targetObject.activeSelf != active)
                {
                    cue.targetObject.SetActive(active);
                }

                // Register particle delay for any ParticleSystems inside this cue
                var cuePs = cue.targetObject.GetComponentsInChildren<ParticleSystem>(true);
                for (int p = 0; p < cuePs.Length; p++)
                {
                    if (cuePs[p] != null)
                    {
                        _cueParticleDelays[cuePs[p]] = startSec;
                    }
                }

                float u = active ? Mathf.Clamp01(localT / Mathf.Max(0.001f, cue.durationSeconds)) : 0f;

                // Evaluate live scale BEFORE spatial anchoring & sub-drivers so NormalAxisLocked flipbook pivot anchoring
                // always reads the exact current timestamp's Quad height (lossyScale.y)!
                if (active)
                {
                    Vector3 s = cue.baseScale;
                    s.x *= cue.nonUniformScaleX != null ? cue.nonUniformScaleX.Evaluate(u) : 1f;
                    s.y *= cue.nonUniformScaleY != null ? cue.nonUniformScaleY.Evaluate(u) : 1f;
                    s.z *= cue.nonUniformScaleZ != null ? cue.nonUniformScaleZ.Evaluate(u) : 1f;
                    cue.targetObject.transform.localScale = s;

                    // Apply declarative Phase 2C / 2C-2 spatial anchor policy
                    ApplyCueSpatialAnchor(cue, u);
                }

                // Evaluate custom deterministic sub-drivers even when transitioning active state
                var subDrivers = cue.targetObject.GetComponentsInChildren<MonoBehaviour>(true);
                for (int d = 0; d < subDrivers.Length; d++)
                {
                    if (subDrivers[d] is IDeterministicVfxSubDriver driver)
                    {
                        driver.EvaluateAt(evalT, Mathf.Max(0f, localT), u, active);
                    }
                }

                if (!active) continue;

                if (cue.animateLocalRotation)
                {
                    cue.targetObject.transform.localRotation = Quaternion.Euler(cue.baseLocalEuler + cue.rotationEulerPerSecond * localT);
                }

                if (cue.animateLocalPosition)
                {
                    float pu = cue.positionCurve != null ? cue.positionCurve.Evaluate(u) : u;
                    cue.targetObject.transform.localPosition = Vector3.LerpUnclamped(cue.startLocalPosition, cue.endLocalPosition, pu);
                }

                if (cue.driveShaderCurves || cue.driveFlipbookProgress || cue.driveSpriteStrip4x1)
                {
                    var cueRenderers = cue.targetObject.GetComponentsInChildren<Renderer>(true);
                    for (int rIdx = 0; rIdx < cueRenderers.Length; rIdx++)
                    {
                        var r = cueRenderers[rIdx];
                        if (r == null || r.sharedMaterial == null) continue;
                        var mat = r.sharedMaterial;
                        bool touched = false;
                        r.GetPropertyBlock(_mpb);

                        if (cue.driveFlipbookProgress && mat.HasProperty(FrameProgressId))
                        {
                            float fp = cue.flipbookProgressCurve != null ? cue.flipbookProgressCurve.Evaluate(u) : u;
                            _mpb.SetFloat(FrameProgressId, Mathf.Clamp01(fp));
                            _cueDrivenFlipbookRenderers.Add(r);
                            touched = true;
                        }

                        if (cue.driveShaderCurves)
                        {
                            if (cue.opacityCurve != null && cue.opacityCurve.length > 0)
                            {
                                float fadeMult = hasFadeInOverride && fadeInRatio > 0.001f ? Mathf.Clamp01(u / fadeInRatio) : 1.0f;
                                float op = cue.opacityCurve.Evaluate(u) * alphaScaleMult * fadeMult;
                                if (mat.HasProperty(OpacityId)) { _mpb.SetFloat(OpacityId, op); touched = true; }
                                if (mat.HasProperty(AlphaScaleId)) { _mpb.SetFloat(AlphaScaleId, op); touched = true; }
                                _cueDrivenOpacityRenderers.Add(r);
                            }
                            else if (hasFadeInOverride && fadeInRatio > 0.001f)
                            {
                                float fadeMult = Mathf.Clamp01(u / fadeInRatio) * alphaScaleMult;
                                if (mat.HasProperty(OpacityId)) { _mpb.SetFloat(OpacityId, fadeMult); touched = true; }
                                if (mat.HasProperty(AlphaScaleId)) { _mpb.SetFloat(AlphaScaleId, fadeMult); touched = true; }
                                _cueDrivenOpacityRenderers.Add(r);
                            }
                            if (cue.erosionCurve != null && cue.erosionCurve.length > 0)
                            {
                                float er = cue.erosionCurve.Evaluate(u);
                                if (mat.HasProperty(ErosionProgressId)) { _mpb.SetFloat(ErosionProgressId, er); touched = true; }
                                if (mat.HasProperty(AlphaErosionId)) { _mpb.SetFloat(AlphaErosionId, er); touched = true; }
                            }
                            if (cue.heatDecayCurve != null && cue.heatDecayCurve.length > 0)
                            {
                                float hd = cue.heatDecayCurve.Evaluate(u);
                                if (mat.HasProperty(FireDecayId)) { _mpb.SetFloat(FireDecayId, hd); touched = true; }
                                if (mat.HasProperty(HeatDecayId)) { _mpb.SetFloat(HeatDecayId, hd); touched = true; }
                            }
                            if (cue.sweepHeadCurve != null && cue.sweepHeadCurve.length > 0 && mat.HasProperty(SweepHeadId))
                            {
                                float sh = cue.sweepHeadCurve.Evaluate(u) * (baseCue.isSlash ? arcScaleFactor : 1.0f);
                                _mpb.SetFloat(SweepHeadId, sh);
                                touched = true;
                            }
                            if (cue.sweepTailCurve != null && cue.sweepTailCurve.length > 0 && mat.HasProperty(SweepTailId))
                            {
                                float st = cue.sweepTailCurve.Evaluate(u) * (baseCue.isSlash ? arcScaleFactor : 1.0f);
                                _mpb.SetFloat(SweepTailId, st);
                                touched = true;
                            }
                            if (cue.verticalRevealCurve != null && cue.verticalRevealCurve.length > 0 && mat.HasProperty(VerticalRevealId))
                            {
                                _mpb.SetFloat(VerticalRevealId, cue.verticalRevealCurve.Evaluate(u));
                                touched = true;
                            }
                        }

                        if (cue.driveSpriteStrip4x1 && mat.HasProperty(UvTilingOffsetId))
                        {
                            int rowIdx = Mathf.FloorToInt(localT * Mathf.Max(1f, cue.stripFlipFps)) % 4;
                            _mpb.SetVector(UvTilingOffsetId, new Vector4(1f, 0.25f, 0f, rowIdx * 0.25f));
                            touched = true;
                        }

                        if (touched)
                        {
                            r.SetPropertyBlock(_mpb);
                        }
                    }
                }
            }

            // 2. Deterministic ParticleSystem simulation (uses cue-local time if owned by a cue)
            for (int i = 0; i < _cachedParticles.Length; i++)
            {
                var ps = _cachedParticles[i];
                if (ps == null || !ps.gameObject.activeInHierarchy) continue;

                float delay = 0f;
                _cueParticleDelays.TryGetValue(ps, out delay);
                float psTime = Mathf.Max(0f, evalT - delay);

                if (ps.useAutoRandomSeed)
                {
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    ps.useAutoRandomSeed = false;
                    ps.randomSeed = unchecked(randomSeed + (uint)(i * 7919));
                }

                ps.Simulate(0f, false, true, true);
                if (psTime > 0.0001f)
                {
                    const float maxStep = 0.025f;
                    float remaining = psTime;
                    while (remaining > 0.0001f)
                    {
                        float dt = Mathf.Min(maxStep, remaining);
                        ps.Simulate(dt, false, false, true);
                        remaining -= dt;
                    }
                }
            }

#if VFXFORGE_HAS_VFXGRAPH
            // 3. Deterministic VFX Graph simulation
            if (_cachedVfxGraphs != null)
            {
                for (int i = 0; i < _cachedVfxGraphs.Length; i++)
                {
                    var vfx = _cachedVfxGraphs[i];
                    if (vfx == null || !vfx.gameObject.activeInHierarchy) continue;
                    vfx.Reinit();
                    if (evalT > 0.0001f)
                    {
                        const float step = 1f / 60f;
                        int steps = Mathf.CeilToInt(evalT / step);
                        float dt = evalT / Mathf.Max(1, steps);
                        vfx.Simulate(dt, (uint)Mathf.Max(1, steps));
                    }
                }
            }
#endif

            // 4. Deterministic Shader time / flipbook progress override (zero _Time jitter)
            for (int i = 0; i < _cachedRenderers.Length; i++)
            {
                var r = _cachedRenderers[i];
                if (r == null || r.sharedMaterial == null) continue;
                var mat = r.sharedMaterial;
                bool touched = false;
                r.GetPropertyBlock(_mpb);
                if (mat.HasProperty(UseManualTimeId) && mat.HasProperty(VfxTimeId))
                {
                    _mpb.SetFloat(UseManualTimeId, 1f);
                    _mpb.SetFloat(VfxTimeId, evalT);
                    touched = true;
                }
                if (mat.HasProperty(FrameProgressId) && !_cueDrivenFlipbookRenderers.Contains(r))
                {
                    _mpb.SetFloat(FrameProgressId, normalizedT);
                    touched = true;
                }
                if (touched)
                {
                    r.SetPropertyBlock(_mpb);
                }
            }

            // 4b. Apply active VfxParameterBlock visual & feature-toggle overrides via MPB (zero material leak)
            ApplyRendererParameterOverrides(insideSimulateAt: true);

            // 5. Dynamic transient point light pulse with high-frequency flicker
            if (transientLight != null)
            {
                if (!EffectiveEnableDynamicLight)
                {
                    transientLight.intensity = 0f;
                    transientLight.enabled = false;
                }
                else
                {
                    if (lightFollowTarget != null && lightFollowTarget.gameObject.activeInHierarchy)
                    {
                        transientLight.transform.position = lightFollowTarget.position;
                    }
                    float curveVal = lightPulseCurve != null ? lightPulseCurve.Evaluate(normalizedT) : 0f;
                    float flicker = 1f + Mathf.Sin(evalT * 47.0f) * lightFlickerAmount * curveVal;
                    Color activeLightColor = _activeParameters.HasOverride(VfxParameterMask.PrimaryColorHdr)
                        ? new Color(
                            Mathf.Clamp01(_activeParameters.primaryColorHdr.r),
                            Mathf.Clamp01(_activeParameters.primaryColorHdr.g),
                            Mathf.Clamp01(_activeParameters.primaryColorHdr.b),
                            1f)
                        : lightColor;
                    transientLight.color = activeLightColor;
                    transientLight.range = Mathf.Max(0.1f, lightRange * EffectiveLightRangeScale);
                    transientLight.intensity = Mathf.Max(0f, peakLightIntensity * EffectiveLightIntensityScale * curveVal * flicker);
                    transientLight.enabled = transientLight.intensity > 0.01f;
                }
            }

            // 6. Peak micro-shake offset (configurable start window for OneShot or Impact)
            float shakeWindow = EffectiveShakeWindow;
            float shakeAmp = EffectiveShakeAmplitude;
            float shakeLocalT = evalT - microShakeStartSeconds;
            if (EffectiveEnableCameraShake && shakeWindow > 0.0001f && shakeAmp > 0.0001f && shakeLocalT >= 0f && shakeLocalT <= shakeWindow)
            {
                float decay = 1f - (shakeLocalT / Mathf.Max(0.01f, shakeWindow));
                float amp = shakeAmp * decay * decay;
                CurrentCameraShakeOffset = new Vector3(
                    Mathf.Sin(shakeLocalT * 95.0f) * amp,
                    Mathf.Cos(shakeLocalT * 123.0f) * amp * 0.75f,
                    0f
                );
            }
            else
            {
                CurrentCameraShakeOffset = Vector3.zero;
            }

            // 7. Dispatch OnCompleted once upon reaching Completed phase
            if (CurrentState == VfxLifecycleState.Completed && !_completedDispatched)
            {
                _completedDispatched = true;
                _isPlaying = false;
                if (dispatchPhaseEvents)
                {
                    OnCompleted?.Invoke(this);
                    InternalOnCompletedForPool?.Invoke(this);
                }
            }
        }

        private static bool ContainsAny(string source, params string[] keywords)
        {
            if (string.IsNullOrEmpty(source)) return false;
            for (int i = 0; i < keywords.Length; i++)
            {
                if (source.IndexOf(keywords[i], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
