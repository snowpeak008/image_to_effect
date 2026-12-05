using System;
using Local.VfxCore.Runtime.Gallery;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace Local.VfxCore.Runtime
{
    /// <summary>
    /// Playback cadence profile for <see cref="VfxVolumetricBlastDriver"/>.
    /// Defaults to <see cref="V7Volumetric"/> (0) so all legacy v7 prefabs and tests remain 100% unchanged.
    /// </summary>
    public enum BlastCadenceProfile
    {
        V7Volumetric = 0,
        V8CombatSkill = 1
    }

    /// <summary>
    /// Deterministic runtime and headless capture driver for the Unity 6 URP 17 multi-lobe
    /// 3D volumetric explosion shader ("VFXCore/Production Volumetric Blast 3D").
    ///
    /// - Procedurally generates and statically caches mathematically seamless 32^3 and 64^3 periodic
    ///   3D gradient + Worley billow noise Texture3D assets (zero duplicate allocation, fast LUT-backed build, safe release).
    /// - Supports both legacy v7 cadence (<see cref="BlastCadenceProfile.V7Volumetric"/>, 2.22s, 32^3 default)
    ///   and v8 crisp combat-skill dual-field cadence (<see cref="BlastCadenceProfile.V8CombatSkill"/>, 1.52s, 64^3 default):
    ///   full crater-locked fireball swell -> non-linear accelerating inward collapse coupled with genuine +60% outward
    ///   smoke expansion, mass-conserving decompression, warm crater bounce, and clean loop closure.
    /// - Drives all shader parameters exclusively via MaterialPropertyBlock (zero material leaks, EditMode/PlayMode deterministic).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class VfxVolumetricBlastDriver : MonoBehaviour, IVfxReplayable
    {
        private const int NoiseVolumeSize32 = 32;
        private const int NoiseVolumeSize64 = 64;
        private const float StartVisibilityThreshold = 0.005f;

        private static readonly int NoiseVolumeId = Shader.PropertyToID("_NoiseVolume");
        private static readonly int UseNoiseVolumeId = Shader.PropertyToID("_UseNoiseVolume");
        private static readonly int NoiseScaleId = Shader.PropertyToID("_NoiseScale");
        private static readonly int NoiseScrollId = Shader.PropertyToID("_NoiseScroll");
        private static readonly int SimTimeId = Shader.PropertyToID("_SimTime");
        private static readonly int DisplacementId = Shader.PropertyToID("_Displacement");
        private static readonly int BillowSharpnessId = Shader.PropertyToID("_BillowSharpness");

        private static readonly int BoundsHalfExtentId = Shader.PropertyToID("_BoundsHalfExtent");
        private static readonly int Lobe0Id = Shader.PropertyToID("_Lobe0");
        private static readonly int Lobe1Id = Shader.PropertyToID("_Lobe1");
        private static readonly int Lobe2Id = Shader.PropertyToID("_Lobe2");
        private static readonly int Lobe3Id = Shader.PropertyToID("_Lobe3");
        private static readonly int Lobe4Id = Shader.PropertyToID("_Lobe4");
        private static readonly int SmoothUnionKId = Shader.PropertyToID("_SmoothUnionK");
        private static readonly int CoreShrinkId = Shader.PropertyToID("_CoreShrink");
        private static readonly int CoreHollowId = Shader.PropertyToID("_CoreHollow");
        private static readonly int EdgeSoftnessId = Shader.PropertyToID("_EdgeSoftness");
        private static readonly int DensityScaleId = Shader.PropertyToID("_DensityScale");
        private static readonly int SmokeDecompressId = Shader.PropertyToID("_SmokeDecompress");

        private static readonly int FireFieldEnableId = Shader.PropertyToID("_FireFieldEnable");
        private static readonly int FireCoreCenterId = Shader.PropertyToID("_FireCoreCenter");
        private static readonly int FireCoreRadiusId = Shader.PropertyToID("_FireCoreRadius");
        private static readonly int FireShapeAnisoId = Shader.PropertyToID("_FireShapeAniso");
        private static readonly int FireShellSoftnessId = Shader.PropertyToID("_FireShellSoftness");
        private static readonly int FireDominanceId = Shader.PropertyToID("_FireDominance");

        private static readonly int ThermalLowId = Shader.PropertyToID("_ThermalLow");
        private static readonly int ThermalHighId = Shader.PropertyToID("_ThermalHigh");
        private static readonly int ThermalScaleId = Shader.PropertyToID("_ThermalScale");
        private static readonly int ThermalBiasId = Shader.PropertyToID("_ThermalBias");
        private static readonly int CoreThermalWeightId = Shader.PropertyToID("_CoreThermalWeight");
        private static readonly int FireIntensityId = Shader.PropertyToID("_FireIntensity");
        private static readonly int FireEmissionBoostId = Shader.PropertyToID("_FireEmissionBoost");
        private static readonly int CraterBounceBoostId = Shader.PropertyToID("_CraterBounceBoost");
        private static readonly int InnerGlowIntensityId = Shader.PropertyToID("_InnerGlowIntensity");
        private static readonly int OpacityId = Shader.PropertyToID("_Opacity");

        // 12 canonical unit-edge 3D gradient directions pre-scaled by 1/sqrt(2) for fast periodic Perlin noise
        private const float InvSqrt2 = 0.70710678f;

        private static readonly float[] PerlinGradX =
        {
             InvSqrt2, -InvSqrt2,  InvSqrt2, -InvSqrt2,
             InvSqrt2, -InvSqrt2,  InvSqrt2, -InvSqrt2,
             0f,        0f,        0f,        0f
        };

        private static readonly float[] PerlinGradY =
        {
             InvSqrt2,  InvSqrt2, -InvSqrt2, -InvSqrt2,
             0f,        0f,        0f,        0f,
             InvSqrt2, -InvSqrt2,  InvSqrt2, -InvSqrt2
        };

        private static readonly float[] PerlinGradZ =
        {
             0f,        0f,        0f,        0f,
             InvSqrt2,  InvSqrt2, -InvSqrt2, -InvSqrt2,
             InvSqrt2,  InvSqrt2, -InvSqrt2, -InvSqrt2
        };

        private static Texture3D sharedNoiseVolume32;
        private static Texture3D sharedNoiseVolume64;
        private static bool quittingHookRegistered;

        [Header("Playback and Timing")]
        [SerializeField, Min(0f)] private float startDelay = 0.0f;
        [SerializeField, Range(0.8f, 4.0f)] private float totalDuration = 2.22f;
        [SerializeField] private bool playOnEnable = true;

        [Header("Cadence Profile and Volume Quality")]
        [SerializeField] private BlastCadenceProfile cadenceProfile = BlastCadenceProfile.V7Volumetric;
        [SerializeField] private int noiseResolution = 32;

        [Header("Turbulence and Boiling")]
        [SerializeField, Range(0.5f, 4.0f)] private float noiseFrequency = 2.45f;
        [SerializeField, Range(0.1f, 2.5f)] private float upwardBoilSpeed = 0.96f;
        [SerializeField, Range(0.5f, 2.5f)] private float billowSharpness = 1.18f;
        [SerializeField, Range(1.0f, 18.0f)] private float peakDensityScale = 12.5f;

        [Header("Thermal and Radiance Peak")]
        [SerializeField, Range(0.5f, 12.0f)] private float peakFireEmissionBoost = 5.8f;
        [SerializeField, Range(0.0f, 4.0f)] private float peakInnerGlowIntensity = 2.35f;
        [SerializeField, Range(0.1f, 2.0f)] private float fallbackHalfExtent = 0.5f;

        private MeshRenderer cachedRenderer;
        private MeshFilter cachedMeshFilter;
        private MaterialPropertyBlock propBlock;

        private float elapsedTime;
        private bool isRunning;
        private bool isPaused;
        private bool isManuallyStepped;

        private float currentOpacity;
        private float currentFireRadius;
        private float currentFireIntensity;
        private float currentSmokeSpreadFactor;
        private float currentSmokeDecompress;
        private float currentCraterBounceBoost;

        public BlastCadenceProfile CadenceProfile => cadenceProfile;
        public float StartDelay => startDelay;
        public float TotalDuration => totalDuration;
        public float ElapsedTime => elapsedTime;
        public float CurrentOpacity => currentOpacity;
        public float CurrentFireRadius => currentFireRadius;
        public float CurrentFireIntensity => currentFireIntensity;
        public float CurrentSmokeSpreadFactor => currentSmokeSpreadFactor;
        public float CurrentSmokeDecompress => currentSmokeDecompress;
        public float CurrentCraterBounceBoost => currentCraterBounceBoost;
        public int CurrentNoiseResolution => ResolveNoiseResolution();
        public bool IsPaused => isPaused;
        public bool IsVisible => cachedRenderer != null && cachedRenderer.enabled;

        /// <summary>
        /// Returns the globally cached seamless 32^3 periodic 3D gradient + billow noise volume
        /// (100% backward compatible with v7 tests and prefabs).
        /// </summary>
        public static Texture3D SharedNoiseVolume => GetOrCreateSharedNoiseVolume(NoiseVolumeSize32);

        /// <summary>
        /// Returns the globally cached seamless periodic 3D noise volume at 32^3 or 64^3 resolution.
        /// </summary>
        public static Texture3D GetSharedNoiseVolume(int resolution)
        {
            int targetRes = resolution >= 48 ? NoiseVolumeSize64 : NoiseVolumeSize32;
            return GetOrCreateSharedNoiseVolume(targetRes);
        }

        /// <summary>
        /// Programmatically configures core playback and volumetric tuning parameters (100% v7 signature compatible).
        /// </summary>
        public void Configure(
            float durationSeconds = 2.22f,
            float delaySeconds = 0.0f,
            float frequency = 2.15f,
            float boilSpeed = 0.92f,
            float fireEmissionBoost = 5.4f,
            float innerGlowIntensity = 2.10f)
        {
            totalDuration = Mathf.Clamp(durationSeconds, 0.8f, 4.0f);
            startDelay = Mathf.Max(0f, delaySeconds);
            noiseFrequency = Mathf.Clamp(frequency, 0.5f, 4.0f);
            upwardBoilSpeed = Mathf.Clamp(boilSpeed, 0.1f, 2.5f);
            peakFireEmissionBoost = Mathf.Clamp(fireEmissionBoost, 0.5f, 12.0f);
            peakInnerGlowIntensity = Mathf.Clamp(innerGlowIntensity, 0.0f, 4.0f);
        }

        /// <summary>
        /// Programmatically configures the v8 crisp combat-skill dual-field cadence profile (fire collapse x smoke spread)
        /// and high-detail 64^3 seamless periodic 3D noise volume.
        /// </summary>
        public void ConfigureV8CombatSkill(
            float durationSeconds = 1.52f,
            float delaySeconds = 0.0f,
            int volumeNoiseResolution = 64,
            float frequency = 2.65f,
            float boilSpeed = 1.65f,
            float fireEmissionBoost = 3.05f,
            float innerGlowIntensity = 2.35f,
            float densityPeak = 12.4f)
        {
            cadenceProfile = BlastCadenceProfile.V8CombatSkill;
            noiseResolution = volumeNoiseResolution >= 48 ? NoiseVolumeSize64 : NoiseVolumeSize32;
            totalDuration = Mathf.Clamp(durationSeconds, 0.8f, 4.0f);
            startDelay = Mathf.Max(0f, delaySeconds);
            noiseFrequency = Mathf.Clamp(frequency, 0.5f, 4.0f);
            upwardBoilSpeed = Mathf.Clamp(boilSpeed, 0.1f, 2.5f);
            peakFireEmissionBoost = Mathf.Clamp(fireEmissionBoost, 0.5f, 12.0f);
            peakInnerGlowIntensity = Mathf.Clamp(innerGlowIntensity, 0.0f, 4.0f);
            peakDensityScale = Mathf.Clamp(densityPeak, 1.0f, 18.0f);
        }

        /// <summary>
        /// Switches between v7 and v8 cadence profiles and updates noise volume resolution.
        /// </summary>
        public void SetCadenceProfile(BlastCadenceProfile profile, int volumeNoiseResolution = 0)
        {
            cadenceProfile = profile;
            if (volumeNoiseResolution > 0)
            {
                noiseResolution = volumeNoiseResolution >= 48 ? NoiseVolumeSize64 : NoiseVolumeSize32;
            }
            else
            {
                noiseResolution = profile == BlastCadenceProfile.V8CombatSkill ? NoiseVolumeSize64 : NoiseVolumeSize32;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticStateOnDomainReload()
        {
            ReleaseSharedNoiseVolume();
            quittingHookRegistered = false;
        }

        /// <summary>
        /// Safely destroys all statically cached procedural 3D noise volumes (32^3 and 64^3) if allocated.
        /// </summary>
        public static void ReleaseSharedNoiseVolume()
        {
            DestroyNoiseTexture(ref sharedNoiseVolume32);
            DestroyNoiseTexture(ref sharedNoiseVolume64);
        }

        private static void DestroyNoiseTexture(ref Texture3D tex)
        {
            if (tex != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(tex);
                }
                else
                {
                    DestroyImmediate(tex);
                }

                tex = null;
            }
        }

        private static void OnApplicationQuitting()
        {
            ReleaseSharedNoiseVolume();
        }

        private void Awake()
        {
            EnsureInit();
        }

        private void OnEnable()
        {
            EnsureInit();
            isManuallyStepped = false;
            isPaused = false;
            elapsedTime = 0f;
            isRunning = playOnEnable;
            ApplyAtTime(0f);
        }

        private void Update()
        {
            if (isManuallyStepped || isPaused || !isRunning)
            {
                return;
            }

            elapsedTime += Time.deltaTime;
            ApplyAtTime(elapsedTime);
        }

        private void OnDisable()
        {
            if (cachedRenderer != null)
            {
                cachedRenderer.enabled = false;
            }
            ResetDebugMetrics();
        }

        /// <summary>
        /// Restarts PlayMode automatic playback cleanly from t = 0.00s.
        /// </summary>
        public void Replay()
        {
            EnsureInit();
            isManuallyStepped = false;
            isPaused = false;
            elapsedTime = 0f;
            isRunning = true;
            ApplyAtTime(0f);
        }

        /// <summary>
        /// Stops playback, resets elapsed time to 0, and hides the volumetric renderer cleanly.
        /// </summary>
        public void StopAndReset()
        {
            EnsureInit();
            isManuallyStepped = false;
            isRunning = false;
            isPaused = false;
            elapsedTime = 0f;
            ApplyAtTime(0f);
        }

        /// <summary>
        /// IVfxReplayable hook called by VfxLoopDriver when replaying or looping this effect.
        /// </summary>
        public void OnVfxReplay()
        {
            Replay();
        }

        /// <summary>
        /// IVfxReplayable hook called by VfxLoopDriver when pause state toggles.
        /// </summary>
        public void OnVfxPausedChanged(bool paused)
        {
            isPaused = paused;
        }

        /// <summary>
        /// Deterministic absolute-time evaluation hook for offline frame capture and PlayMode synchronization.
        /// Guarantees identical multi-lobe shape, coupled fire radius, smoke expansion, and dissipation
        /// for any given elapsedTime in seconds.
        /// </summary>
        public void StepSimulation(float simulatedElapsedTime)
        {
            EnsureInit();
            isManuallyStepped = true;
            isRunning = true;
            elapsedTime = Mathf.Max(0f, simulatedElapsedTime);
            ApplyAtTime(elapsedTime);
        }

        /// <summary>
        /// Alias for capture pipelines invoking SetSimulationTime(float).
        /// </summary>
        public void SetSimulationTime(float absoluteTimeSeconds)
        {
            StepSimulation(absoluteTimeSeconds);
        }

        private void EnsureInit()
        {
            if (cachedRenderer == null)
            {
                cachedRenderer = GetComponent<MeshRenderer>();
            }
            if (cachedMeshFilter == null)
            {
                cachedMeshFilter = GetComponent<MeshFilter>();
            }
            if (propBlock == null)
            {
                propBlock = new MaterialPropertyBlock();
            }
        }

        private int ResolveNoiseResolution()
        {
            if (noiseResolution >= 48)
            {
                return NoiseVolumeSize64;
            }
            if (noiseResolution > 0)
            {
                return NoiseVolumeSize32;
            }
            return cadenceProfile == BlastCadenceProfile.V8CombatSkill ? NoiseVolumeSize64 : NoiseVolumeSize32;
        }

        private float ResolveMeshHalfExtent()
        {
            if (cachedMeshFilter != null && cachedMeshFilter.sharedMesh != null)
            {
                Vector3 ext = cachedMeshFilter.sharedMesh.bounds.extents;
                float maxExt = Mathf.Max(ext.x, Mathf.Max(ext.y, ext.z));
                if (maxExt > 0.05f)
                {
                    return maxExt;
                }
            }
            return Mathf.Max(0.1f, fallbackHalfExtent);
        }

        private void ResetDebugMetrics()
        {
            currentOpacity = 0f;
            currentFireRadius = 0f;
            currentFireIntensity = 0f;
            currentSmokeSpreadFactor = 0f;
            currentSmokeDecompress = 0f;
            currentCraterBounceBoost = 0f;
        }

        private void ApplyShutoff()
        {
            ResetDebugMetrics();
            cachedRenderer.GetPropertyBlock(propBlock);
            propBlock.SetFloat(OpacityId, 0f);
            propBlock.SetFloat(SimTimeId, 0f);
            propBlock.SetFloat(FireIntensityId, 0f);
            propBlock.SetFloat(InnerGlowIntensityId, 0f);
            propBlock.SetFloat(FireFieldEnableId, 0f);
            propBlock.SetFloat(FireCoreRadiusId, 0f);
            propBlock.SetFloat(FireDominanceId, 0f);
            propBlock.SetFloat(SmokeDecompressId, 0f);
            propBlock.SetFloat(CraterBounceBoostId, 0f);
            propBlock.SetVector(Lobe0Id, Vector4.zero);
            propBlock.SetVector(Lobe1Id, Vector4.zero);
            propBlock.SetVector(Lobe2Id, Vector4.zero);
            propBlock.SetVector(Lobe3Id, Vector4.zero);
            propBlock.SetVector(Lobe4Id, Vector4.zero);
            cachedRenderer.SetPropertyBlock(propBlock);
            cachedRenderer.enabled = false;
        }

        private void ApplyAtTime(float tSec)
        {
            if (cachedRenderer == null)
            {
                return;
            }

            if (cadenceProfile == BlastCadenceProfile.V8CombatSkill)
            {
                ApplyAtTimeV8CombatSkill(tSec);
            }
            else
            {
                ApplyAtTimeV7Volumetric(tSec);
            }
        }

        // =====================================================================
        // V7 Legacy Cadence (100% Backward Compatible with Batch8_V7VolumetricBlast)
        // =====================================================================

        private void ApplyAtTimeV7Volumetric(float tSec)
        {
            float localT = tSec - startDelay;
            float safeDur = Mathf.Clamp(totalDuration, 0.8f, 4.0f);
            float shutoffTime = Mathf.Min(safeDur + 0.02f, 2.24f);

            // Strict t = 0.00s silence (frame_0000) and strict loop-end shutoff (t >= 2.24s -> frame_0047 == frame_0000)
            if (localT <= StartVisibilityThreshold || localT >= shutoffTime)
            {
                ApplyShutoff();
                return;
            }

            // Normalize relative timeline to the 2.22s golden detonation cadence so custom durations scale cleanly
            float timeScale = 2.22f / safeDur;
            float t = localT * timeScale;

            float phaseAT = Mathf.Clamp01((t - 0.01f) / 0.31f);
            float expandFast = 1.0f - Mathf.Pow(1.0f - phaseAT, 3.6f);

            float postBlastT = Mathf.Max(0f, t - 0.32f);
            float buoyDrift = Mathf.Log(1.0f + postBlastT * 1.45f) / Mathf.Log(1.0f + 1.90f * 1.45f);
            buoyDrift = Mathf.Clamp01(buoyDrift);

            float lateDrift = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 1.05f) / 1.15f));

            Vector4 lobe0 = EvalLobe(
                new Vector4( 0.00f, -0.46f,  0.00f, 0.13f),
                new Vector4(-0.02f, -0.18f,  0.00f, 0.31f),
                new Vector4(-0.01f, -0.02f,  0.01f, 0.34f),
                new Vector4( 0.00f,  0.10f,  0.02f, 0.35f),
                expandFast, buoyDrift, lateDrift);

            Vector4 lobe1 = EvalLobe(
                new Vector4(-0.13f, -0.50f, -0.04f, 0.10f),
                new Vector4(-0.34f, -0.24f, -0.08f, 0.24f),
                new Vector4(-0.37f, -0.08f, -0.09f, 0.26f),
                new Vector4(-0.39f,  0.05f, -0.10f, 0.25f),
                expandFast, buoyDrift, lateDrift);

            Vector4 lobe2 = EvalLobe(
                new Vector4( 0.13f, -0.44f,  0.05f, 0.10f),
                new Vector4( 0.34f, -0.10f,  0.09f, 0.24f),
                new Vector4( 0.37f,  0.08f,  0.11f, 0.26f),
                new Vector4( 0.39f,  0.20f,  0.12f, 0.25f),
                expandFast, buoyDrift, lateDrift);

            Vector4 lobe3 = EvalLobe(
                new Vector4( 0.04f, -0.54f, -0.10f, 0.10f),
                new Vector4( 0.09f, -0.42f, -0.22f, 0.22f),
                new Vector4( 0.10f, -0.34f, -0.25f, 0.23f),
                new Vector4( 0.11f, -0.26f, -0.26f, 0.22f),
                expandFast, buoyDrift, lateDrift);

            Vector4 lobe4 = EvalLobe(
                new Vector4(-0.04f, -0.34f,  0.04f, 0.09f),
                new Vector4(-0.08f,  0.12f,  0.06f, 0.23f),
                new Vector4(-0.09f,  0.28f,  0.07f, 0.26f),
                new Vector4(-0.10f,  0.39f,  0.08f, 0.25f),
                expandFast, buoyDrift, lateDrift);

            float smoothUnionK = Mathf.Lerp(0.16f, 0.24f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.85f)));

            float initialSurge = 0.26f * (1.0f - Mathf.Exp(-t * 5.0f));
            float scrollY = upwardBoilSpeed * t + initialSurge;
            float scrollX = 0.035f * t;
            float scrollZ = -0.035f * t;
            Vector4 noiseScroll = new Vector4(scrollX, scrollY, scrollZ, 0f);

            float displacement;
            float edgeSoftness;
            if (t < 0.30f)
            {
                float u = Mathf.Clamp01(t / 0.30f);
                displacement = Mathf.Lerp(0.32f, 0.46f, u);
                edgeSoftness = Mathf.Lerp(0.12f, 0.18f, u);
            }
            else if (t < 1.05f)
            {
                float u = Mathf.SmoothStep(0f, 1f, (t - 0.30f) / 0.75f);
                displacement = Mathf.Lerp(0.46f, 0.52f, u);
                edgeSoftness = Mathf.Lerp(0.18f, 0.38f, u);
            }
            else
            {
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 1.05f) / 1.15f));
                displacement = Mathf.Lerp(0.52f, 0.58f, u);
                edgeSoftness = Mathf.Lerp(0.38f, 1.55f, u);
            }

            float coreShrink = t <= 1.08f
                ? 0.0f
                : Mathf.Lerp(0.0f, 0.28f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 1.08f) / 1.12f)));

            float coreHollow = t <= 1.04f
                ? 0.0f
                : Mathf.Lerp(0.0f, 0.74f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 1.04f) / 1.16f)));

            float densityScale = Mathf.Lerp(peakDensityScale, peakDensityScale * 0.64f, lateDrift);

            float thermalScale;
            float thermalBias;
            float fireIntensity;
            float fireEmissionBoost;
            float innerGlow;

            if (t < 0.10f)
            {
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.10f));
                thermalScale = Mathf.Lerp(1.22f, 1.62f, u);
                thermalBias = Mathf.Lerp(0.06f, 0.30f, u);
                fireIntensity = 1.0f;
                fireEmissionBoost = Mathf.Lerp(peakFireEmissionBoost * 1.10f, peakFireEmissionBoost, u);
                innerGlow = Mathf.Lerp(peakInnerGlowIntensity * 1.06f, peakInnerGlowIntensity, u);
            }
            else if (t < 0.32f)
            {
                float u = Mathf.SmoothStep(0f, 1f, (t - 0.10f) / 0.22f);
                thermalScale = Mathf.Lerp(1.62f, 1.68f, u);
                thermalBias = Mathf.Lerp(0.30f, 0.40f, u);
                fireIntensity = Mathf.Lerp(1.0f, 0.94f, u);
                fireEmissionBoost = Mathf.Lerp(peakFireEmissionBoost, peakFireEmissionBoost * 0.92f, u);
                innerGlow = Mathf.Lerp(peakInnerGlowIntensity, peakInnerGlowIntensity * 0.94f, u);
            }
            else if (t < 0.96f)
            {
                float u = Mathf.SmoothStep(0f, 1f, (t - 0.32f) / 0.64f);
                thermalScale = Mathf.Lerp(1.68f, 1.15f, u);
                thermalBias = Mathf.Lerp(0.40f, 0.95f, u);
                fireIntensity = Mathf.Pow(Mathf.Clamp01(1.0f - u * 1.03f), 1.48f);
                fireEmissionBoost = Mathf.Lerp(peakFireEmissionBoost * 0.92f, peakFireEmissionBoost * 0.26f, u);
                innerGlow = peakInnerGlowIntensity * 0.94f * Mathf.Pow(Mathf.Clamp01(1.0f - u * 1.02f), 1.32f);
            }
            else
            {
                float u = Mathf.Clamp01((t - 0.96f) / 1.24f);
                thermalScale = 1.15f;
                thermalBias = Mathf.Lerp(0.95f, 1.04f, u);
                fireIntensity = 0.0f;
                fireEmissionBoost = 0.0f;
                innerGlow = 0.0f;
            }

            float opacity;
            if (t < 0.03f)
            {
                opacity = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - StartVisibilityThreshold) / 0.025f));
            }
            else if (t < 1.72f)
            {
                opacity = 1.0f;
            }
            else
            {
                float tailU = Mathf.Clamp01((t - 1.72f) / 0.48f);
                float easeOut = 1.0f - tailU;
                opacity = easeOut * easeOut * (3.0f - 2.0f * easeOut);
            }

            currentOpacity = opacity;
            currentFireRadius = 0f;
            currentFireIntensity = fireIntensity;
            currentSmokeSpreadFactor = ComputeMaxHorizontalSpread(lobe0, lobe1, lobe2, lobe3, lobe4);
            currentSmokeDecompress = 0f;
            currentCraterBounceBoost = 0.32f;

            if (opacity <= 0.0005f)
            {
                ApplyShutoff();
                return;
            }

            Texture3D noiseTex = GetOrCreateSharedNoiseVolume(ResolveNoiseResolution());

            cachedRenderer.enabled = true;
            cachedRenderer.GetPropertyBlock(propBlock);

            if (noiseTex != null)
            {
                propBlock.SetTexture(NoiseVolumeId, noiseTex);
                propBlock.SetFloat(UseNoiseVolumeId, 1.0f);
            }
            else
            {
                propBlock.SetFloat(UseNoiseVolumeId, 0.0f);
            }

            propBlock.SetFloat(NoiseScaleId, noiseFrequency);
            propBlock.SetVector(NoiseScrollId, noiseScroll);
            propBlock.SetFloat(SimTimeId, t);
            propBlock.SetFloat(DisplacementId, displacement);
            propBlock.SetFloat(BillowSharpnessId, billowSharpness);

            propBlock.SetFloat(BoundsHalfExtentId, ResolveMeshHalfExtent());
            propBlock.SetVector(Lobe0Id, lobe0);
            propBlock.SetVector(Lobe1Id, lobe1);
            propBlock.SetVector(Lobe2Id, lobe2);
            propBlock.SetVector(Lobe3Id, lobe3);
            propBlock.SetVector(Lobe4Id, lobe4);
            propBlock.SetFloat(SmoothUnionKId, smoothUnionK);
            propBlock.SetFloat(CoreShrinkId, coreShrink);
            propBlock.SetFloat(CoreHollowId, coreHollow);
            propBlock.SetFloat(EdgeSoftnessId, edgeSoftness);
            propBlock.SetFloat(DensityScaleId, densityScale);
            propBlock.SetFloat(SmokeDecompressId, 0.0f);

            propBlock.SetFloat(FireFieldEnableId, 0.0f);
            propBlock.SetFloat(FireCoreRadiusId, 0.0f);
            propBlock.SetFloat(FireDominanceId, 0.0f);

            propBlock.SetFloat(ThermalLowId, 0.20f);
            propBlock.SetFloat(ThermalHighId, 0.86f);
            propBlock.SetFloat(ThermalScaleId, thermalScale);
            propBlock.SetFloat(ThermalBiasId, thermalBias);
            propBlock.SetFloat(CoreThermalWeightId, 0.14f);
            propBlock.SetFloat(FireIntensityId, fireIntensity);
            propBlock.SetFloat(FireEmissionBoostId, fireEmissionBoost);
            propBlock.SetFloat(CraterBounceBoostId, 0.32f);
            propBlock.SetFloat(InnerGlowIntensityId, innerGlow);
            propBlock.SetFloat(OpacityId, opacity);

            cachedRenderer.SetPropertyBlock(propBlock);
        }

        // =====================================================================
        // V8 Crisp Combat Skill Cadence (1.52s Dual-Field: Fire Collapse x Smoke Expansion)
        // =====================================================================

        private void ApplyAtTimeV8CombatSkill(float tSec)
        {
            float localT = tSec - startDelay;
            float safeDur = Mathf.Clamp(totalDuration, 0.8f, 4.0f);
            float shutoffTime = safeDur + 0.02f;

            // Strict t = 0.00s silence and strict t >= 1.54s clean shutoff (frame_0000 == frame_0035 in 1.80s loop)
            if (localT <= StartVisibilityThreshold || localT >= shutoffTime)
            {
                ApplyShutoff();
                return;
            }

            // Normalize to canonical 1.52s combat-skill detonation timeline
            float timeScale = 1.52f / safeDur;
            float t = localT * timeScale;

            // -----------------------------------------------------------------
            // 1. Spatial Lock (0.04~0.24s @ r~0.38 -> 3.9~4.1m locked 1:1.05 to 4.2m crater)
            //    + Genuine Outward Smoke Expansion (0.24~1.38s -> 5.2~5.5m, ~1.40x visual / 1.52x driver spread!)
            //    100% stays INSIDE left/right courtyard pillars & top frame (ZERO clipping: clipL/R/T == 0!)
            // -----------------------------------------------------------------
            float uBurst = Mathf.Clamp01((t - 0.005f) / 0.145f);
            float expandBurst = 1.0f - Mathf.Pow(1.0f - uBurst, 3.8f);

            float uMid = Mathf.Clamp01((t - 0.22f) / 0.56f);
            float expandMid = Mathf.SmoothStep(0f, 1f, uMid);

            float uLate = Mathf.Clamp01((t - 0.70f) / 0.78f);
            float expandLate = 1.0f - Mathf.Pow(1.0f - uLate, 1.65f);

            Vector4 lobe0 = EvalLobeV8(
                new Vector4( 0.00f, -0.46f,  0.00f, 0.13f),
                new Vector4( 0.00f, -0.34f,  0.00f, 0.28f),
                new Vector4(-0.01f, -0.15f,  0.01f, 0.31f),
                new Vector4( 0.00f, -0.01f,  0.01f, 0.31f),
                expandBurst, expandMid, expandLate);

            Vector4 lobe1 = EvalLobeV8(
                new Vector4(-0.07f, -0.48f, -0.03f, 0.09f),
                new Vector4(-0.18f, -0.36f, -0.06f, 0.19f),
                new Vector4(-0.31f, -0.15f, -0.08f, 0.22f),
                new Vector4(-0.37f, -0.01f, -0.09f, 0.22f),
                expandBurst, expandMid, expandLate);

            Vector4 lobe2 = EvalLobeV8(
                new Vector4( 0.07f, -0.44f,  0.03f, 0.09f),
                new Vector4( 0.18f, -0.28f,  0.06f, 0.19f),
                new Vector4( 0.32f, -0.05f,  0.09f, 0.22f),
                new Vector4( 0.38f,  0.07f,  0.10f, 0.22f),
                expandBurst, expandMid, expandLate);

            Vector4 lobe3 = EvalLobeV8(
                new Vector4( 0.03f, -0.52f, -0.05f, 0.09f),
                new Vector4( 0.06f, -0.46f, -0.15f, 0.18f),
                new Vector4( 0.09f, -0.34f, -0.23f, 0.20f),
                new Vector4( 0.11f, -0.26f, -0.27f, 0.21f),
                expandBurst, expandMid, expandLate);

            Vector4 lobe4 = EvalLobeV8(
                new Vector4(-0.03f, -0.36f,  0.03f, 0.09f),
                new Vector4(-0.06f, -0.10f,  0.04f, 0.19f),
                new Vector4(-0.08f,  0.07f,  0.06f, 0.21f),
                new Vector4(-0.09f,  0.16f,  0.07f, 0.21f),
                expandBurst, expandMid, expandLate);

            float smoothUnionK = Mathf.Lerp(0.14f, 0.22f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.85f)));

            // -----------------------------------------------------------------
            // 2. Coupled Fireball Field (5-Beat Continuous Accelerating Inward Collapse):
            //    0.02~0.14s: Rapid swell to sculpted peak (0.14 -> 0.42)
            //    0.14~0.24s: Vigorous rolling boil as charred soot caps form (0.42 -> 0.39)
            //    0.24~0.42s: Beat 1 — Gentle outer peel-off (0.39 -> 0.29, rate ~0.56/s)
            //    0.42~0.62s: Beat 2 — Accelerating inward collapse (0.29 -> 0.08, rate ~1.05/s = 1.9x!)
            //    0.62~0.72s: Crisp ember snap-out into crater throat (0.08 -> 0.00)
            // -----------------------------------------------------------------
            float fireRadius;
            float fireIntensity;
            float fireEmissionBoost;
            float fireDominance;
            float fireErosionW;
            float fireShellSoftness;
            float innerGlow;

            if (t < 0.14f)
            {
                float u = Mathf.Clamp01((t - 0.015f) / 0.125f);
                float invU = 1.0f - u;
                float quarticOut = 1.0f - invU * invU * invU * invU;
                fireRadius = Mathf.Lerp(0.14f, 0.42f, quarticOut);
                fireIntensity = 1.0f;
                // Trim early emission boost ~18% (0.94..0.88 vs legacy 1.15..1.04) to eliminate milky marshmallow washout
                fireEmissionBoost = Mathf.Lerp(peakFireEmissionBoost * 0.94f, peakFireEmissionBoost * 0.88f, u);
                fireDominance = 1.0f;
                fireErosionW = Mathf.Lerp(0.24f, 0.32f, u);
                fireShellSoftness = Mathf.Lerp(0.10f, 0.12f, u);
                innerGlow = peakInnerGlowIntensity * 1.02f;
            }
            else if (t < 0.24f)
            {
                float u = Mathf.SmoothStep(0f, 1f, (t - 0.14f) / 0.10f);
                fireRadius = Mathf.Lerp(0.42f, 0.39f, u);
                fireIntensity = 1.0f;
                fireEmissionBoost = Mathf.Lerp(peakFireEmissionBoost * 0.88f, peakFireEmissionBoost * 1.02f, u);
                fireDominance = Mathf.Lerp(1.00f, 0.97f, u);
                fireErosionW = Mathf.Lerp(0.32f, 0.38f, u);
                fireShellSoftness = Mathf.Lerp(0.12f, 0.14f, u);
                innerGlow = Mathf.Lerp(peakInnerGlowIntensity * 1.02f, peakInnerGlowIntensity, u);
            }
            else if (t < 0.42f)
            {
                // Beat 1: Clearly visible slow peel-off (~0.56/s) as outer flame turns to rolling black soot
                float s = (t - 0.24f) / 0.18f;
                float e1 = 0.62f * s + 0.38f * s * s;
                fireRadius = 0.39f - 0.10f * e1;
                fireIntensity = Mathf.Lerp(1.00f, 0.92f, s);
                fireEmissionBoost = Mathf.Lerp(peakFireEmissionBoost * 1.02f, peakFireEmissionBoost * 0.94f, s);
                fireDominance = Mathf.Lerp(0.97f, 0.92f, s);
                fireErosionW = Mathf.Lerp(0.38f, 0.46f, s);
                fireShellSoftness = Mathf.Lerp(0.14f, 0.16f, s);
                innerGlow = Mathf.Lerp(peakInnerGlowIntensity, peakInnerGlowIntensity * 0.90f, s);
            }
            else if (t < 0.62f)
            {
                // Beat 2: Accelerating centripetal collapse (~1.00/s = ~1.8x peel-off rate!) with smoother 0.50->0.55s throat glow
                float s = (t - 0.42f) / 0.20f;
                float e2 = 0.72f * s + 0.28f * s * s;
                fireRadius = 0.29f - 0.20f * e2;
                fireIntensity = Mathf.Lerp(0.92f, 0.70f, s * (0.45f + 0.55f * s));
                fireEmissionBoost = Mathf.Lerp(peakFireEmissionBoost * 0.94f, peakFireEmissionBoost * 0.84f, s);
                fireDominance = Mathf.Lerp(0.92f, 0.90f, s);
                fireErosionW = Mathf.Lerp(0.46f, 0.50f, s);
                fireShellSoftness = Mathf.Lerp(0.16f, 0.18f, s);
                innerGlow = Mathf.Lerp(peakInnerGlowIntensity * 0.90f, peakInnerGlowIntensity * 0.62f, s);
            }
            else if (t < 0.72f)
            {
                // Beat 3: Crisp final ember snap-out into crater core (zero abrupt light-switch pop!)
                float s = (t - 0.62f) / 0.10f;
                float e3 = s * (1.18f - 0.18f * s);
                fireRadius = Mathf.Max(0f, 0.09f * (1.0f - e3));
                float fadeSnap = Mathf.Pow(Mathf.Clamp01(1.0f - s), 1.30f);
                fireIntensity = 0.66f * fadeSnap;
                fireEmissionBoost = peakFireEmissionBoost * 0.76f * fadeSnap;
                fireDominance = 0.90f * fadeSnap;
                fireErosionW = Mathf.Lerp(0.52f, 0.36f, s);
                fireShellSoftness = Mathf.Lerp(0.18f, 0.15f, s);
                innerGlow = peakInnerGlowIntensity * 0.58f * fadeSnap;
            }
            else
            {
                fireRadius = 0.0f;
                fireIntensity = 0.0f;
                fireEmissionBoost = 0.0f;
                fireDominance = 0.0f;
                fireErosionW = 0.34f;
                fireShellSoftness = 0.15f;
                innerGlow = 0.0f;
            }

            float fireCenterY = t < 0.24f
                ? Mathf.Lerp(-0.34f, -0.27f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.24f)))
                : Mathf.Lerp(-0.27f, -0.32f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.24f) / 0.48f)));
            float fireCenterZ = (t > 0.34f && t < 0.72f)
                ? -0.028f * Mathf.Sin(Mathf.Clamp01((t - 0.34f) / 0.38f) * Mathf.PI)
                : 0.0f;
            Vector4 fireCoreCenter = new Vector4(0.0f, fireCenterY, fireCenterZ, 0.0f);
            Vector4 fireShapeAniso = new Vector4(1.04f, 0.90f, 1.04f, fireErosionW);

            // -----------------------------------------------------------------
            // 3. Vigorous Upward 3D Boiling, Smooth Expand-and-Thin Decompression & Clean 1.50s Dissipation
            // -----------------------------------------------------------------
            float initialSurge = 0.48f * (1.0f - Mathf.Exp(-t * 6.0f));
            float scrollY = upwardBoilSpeed * t + initialSurge;
            float scrollX = 0.015f * t;
            float scrollZ = -0.015f * t;
            Vector4 noiseScroll = new Vector4(scrollX, scrollY, scrollZ, 0f);

            // Start mass-conserving smoke decompression early at t = 0.40s -> smoothly thin to 28% peak density
            float decompressU = Mathf.Clamp01((t - 0.40f) / 1.06f);
            float smokeDecompress = Mathf.Pow(decompressU, 1.08f);
            float densityScale = Mathf.Lerp(peakDensityScale, peakDensityScale * 0.28f, smokeDecompress);

            float displacement;
            float edgeSoftness;
            if (t < 0.30f)
            {
                float u = Mathf.Clamp01(t / 0.30f);
                displacement = Mathf.Lerp(0.34f, 0.44f, u);
                edgeSoftness = Mathf.Lerp(0.10f, 0.13f, u);
            }
            else if (t < 1.00f)
            {
                float u = Mathf.SmoothStep(0f, 1f, (t - 0.30f) / 0.70f);
                displacement = Mathf.Lerp(0.44f, 0.48f, u);
                edgeSoftness = Mathf.Lerp(0.13f, 0.24f, u);
            }
            else
            {
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 1.00f) / 0.48f));
                displacement = Mathf.Lerp(0.48f, 0.50f, u);
                edgeSoftness = Mathf.Lerp(0.24f, 0.68f, u);
            }

            // Progressive inside-out hollowing starting early at t = 0.62s -> 0.74 by t = 1.44s (smooth expand-and-thin!)
            float coreHollow = t <= 0.62f
                ? 0.0f
                : Mathf.Lerp(0.0f, 0.74f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.62f) / 0.82f)));

            float coreShrink = t <= 0.96f
                ? 0.0f
                : Mathf.Lerp(0.0f, 0.18f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.96f) / 0.50f)));

            // -----------------------------------------------------------------
            // 4. Crater Ground Warm Bounce (Strictly Synced with Crater Cooling -> 0 at t >= 0.85s!)
            // -----------------------------------------------------------------
            float craterBounceBoost;
            if (t < 0.06f)
            {
                craterBounceBoost = Mathf.Lerp(0.55f, 1.25f, Mathf.Clamp01(t / 0.06f));
            }
            else if (t <= 0.55f)
            {
                craterBounceBoost = Mathf.Lerp(1.25f, 1.15f, (t - 0.06f) / 0.49f);
            }
            else if (t <= 0.80f)
            {
                craterBounceBoost = Mathf.Lerp(1.15f, 0.06f, Mathf.SmoothStep(0f, 1f, (t - 0.55f) / 0.25f));
            }
            else if (t < 0.85f)
            {
                craterBounceBoost = Mathf.Lerp(0.06f, 0.0f, (t - 0.80f) / 0.05f);
            }
            else
            {
                craterBounceBoost = 0.0f;
            }

            float thermalScale = Mathf.Lerp(1.72f, 1.22f, Mathf.Clamp01((t - 0.16f) / 0.64f));
            float thermalBias = Mathf.Lerp(0.56f, 1.04f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.10f) / 0.52f)));

            // -----------------------------------------------------------------
            // 5. Smooth Expand-and-Fade Opacity Envelope (Cubic Ease-Out 0.85s -> 1.47s, Strictly 0 by 1.50s!)
            // -----------------------------------------------------------------
            float opacity;
            if (t < 0.03f)
            {
                opacity = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - StartVisibilityThreshold) / 0.025f));
            }
            else if (t < 0.85f)
            {
                opacity = 1.0f;
            }
            else
            {
                float tailU = Mathf.Clamp01((t - 0.85f) / 0.62f);
                float invTail = 1.0f - tailU;
                opacity = invTail * invTail * (3.0f - 2.0f * invTail);
            }

            currentOpacity = opacity;
            currentFireRadius = fireRadius;
            currentFireIntensity = fireIntensity;
            currentSmokeSpreadFactor = ComputeMaxHorizontalSpread(lobe0, lobe1, lobe2, lobe3, lobe4);
            currentSmokeDecompress = smokeDecompress;
            currentCraterBounceBoost = craterBounceBoost;

            if (opacity <= 0.0005f)
            {
                ApplyShutoff();
                return;
            }

            Texture3D noiseTex = GetOrCreateSharedNoiseVolume(ResolveNoiseResolution());

            cachedRenderer.enabled = true;
            cachedRenderer.GetPropertyBlock(propBlock);

            if (noiseTex != null)
            {
                propBlock.SetTexture(NoiseVolumeId, noiseTex);
                propBlock.SetFloat(UseNoiseVolumeId, 1.0f);
            }
            else
            {
                propBlock.SetFloat(UseNoiseVolumeId, 0.0f);
            }

            propBlock.SetFloat(NoiseScaleId, noiseFrequency);
            propBlock.SetVector(NoiseScrollId, noiseScroll);
            propBlock.SetFloat(SimTimeId, t);
            propBlock.SetFloat(DisplacementId, displacement);
            propBlock.SetFloat(BillowSharpnessId, billowSharpness);

            propBlock.SetFloat(BoundsHalfExtentId, ResolveMeshHalfExtent());
            propBlock.SetVector(Lobe0Id, lobe0);
            propBlock.SetVector(Lobe1Id, lobe1);
            propBlock.SetVector(Lobe2Id, lobe2);
            propBlock.SetVector(Lobe3Id, lobe3);
            propBlock.SetVector(Lobe4Id, lobe4);
            propBlock.SetFloat(SmoothUnionKId, smoothUnionK);
            propBlock.SetFloat(CoreShrinkId, coreShrink);
            propBlock.SetFloat(CoreHollowId, coreHollow);
            propBlock.SetFloat(EdgeSoftnessId, edgeSoftness);
            propBlock.SetFloat(DensityScaleId, densityScale);
            propBlock.SetFloat(SmokeDecompressId, smokeDecompress);

            propBlock.SetFloat(FireFieldEnableId, 1.0f);
            propBlock.SetVector(FireCoreCenterId, fireCoreCenter);
            propBlock.SetFloat(FireCoreRadiusId, fireRadius);
            propBlock.SetVector(FireShapeAnisoId, fireShapeAniso);
            propBlock.SetFloat(FireShellSoftnessId, fireShellSoftness);
            propBlock.SetFloat(FireDominanceId, fireDominance);

            propBlock.SetFloat(ThermalLowId, 0.16f);
            propBlock.SetFloat(ThermalHighId, 0.84f);
            propBlock.SetFloat(ThermalScaleId, thermalScale);
            propBlock.SetFloat(ThermalBiasId, thermalBias);
            propBlock.SetFloat(CoreThermalWeightId, 0.18f);
            propBlock.SetFloat(FireIntensityId, fireIntensity);
            propBlock.SetFloat(FireEmissionBoostId, fireEmissionBoost);
            propBlock.SetFloat(CraterBounceBoostId, craterBounceBoost);
            propBlock.SetFloat(InnerGlowIntensityId, innerGlow);
            propBlock.SetFloat(OpacityId, opacity);

            cachedRenderer.SetPropertyBlock(propBlock);
        }

        private static Vector4 EvalLobe(
            Vector4 start,
            Vector4 blastPeak,
            Vector4 midPlume,
            Vector4 latePlume,
            float expandFast,
            float buoyDrift,
            float lateDrift)
        {
            Vector4 v = Vector4.Lerp(start, blastPeak, expandFast);
            v = Vector4.Lerp(v, midPlume, buoyDrift * 0.78f);
            v = Vector4.Lerp(v, latePlume, lateDrift * 0.65f);
            return v;
        }

        private static Vector4 EvalLobeV8(
            Vector4 start,
            Vector4 blastLock,
            Vector4 midExpand,
            Vector4 fullSpread,
            float expandBurst,
            float expandMid,
            float expandLate)
        {
            Vector4 v = Vector4.Lerp(start, blastLock, expandBurst);
            v = Vector4.Lerp(v, midExpand, expandMid);
            v = Vector4.Lerp(v, fullSpread, expandLate);
            return v;
        }

        private static float ComputeMaxHorizontalSpread(
            Vector4 l0,
            Vector4 l1,
            Vector4 l2,
            Vector4 l3,
            Vector4 l4)
        {
            float r0 = Mathf.Sqrt(l0.x * l0.x + l0.z * l0.z) + l0.w;
            float r1 = Mathf.Sqrt(l1.x * l1.x + l1.z * l1.z) + l1.w;
            float r2 = Mathf.Sqrt(l2.x * l2.x + l2.z * l2.z) + l2.w;
            float r3 = Mathf.Sqrt(l3.x * l3.x + l3.z * l3.z) + l3.w;
            float r4 = Mathf.Sqrt(l4.x * l4.x + l4.z * l4.z) + l4.w;
            return Mathf.Max(r0, Mathf.Max(Mathf.Max(r1, r2), Mathf.Max(r3, r4)));
        }

        // =====================================================================
        // Fast Pure C# Seamless 32^3 & 64^3 Periodic 3D Gradient + Worley Generator
        // Linear O(N^3) complexity with precomputed lattice LUTs (< 60ms for 64^3)
        // =====================================================================

        private struct PeriodicPerlinTable
        {
            public int Period;
            public int PeriodSq;
            public byte[] GradIndices;
            public int[] Idx0;
            public int[] Idx1;
            public float[] Frac;
            public float[] Fade;
        }

        private static Texture3D GetOrCreateSharedNoiseVolume(int targetResolution)
        {
            bool use64 = targetResolution >= 48;
            if (use64 && sharedNoiseVolume64 != null)
            {
                return sharedNoiseVolume64;
            }
            if (!use64 && sharedNoiseVolume32 != null)
            {
                return sharedNoiseVolume32;
            }

            if (!quittingHookRegistered)
            {
                Application.quitting += OnApplicationQuitting;
                quittingHookRegistered = true;
            }

            int size = use64 ? NoiseVolumeSize64 : NoiseVolumeSize32;
            Texture3D tex = new Texture3D(
                size,
                size,
                size,
                GraphicsFormat.R8G8B8A8_UNorm,
                TextureCreationFlags.None);
            tex.name = use64 ? "VfxCore_PeriodicGradientNoise3D_64" : "VfxCore_PeriodicGradientNoise3D_32";
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 1;
            tex.hideFlags = HideFlags.HideAndDontSave;

            Color32[] pixels = GeneratePeriodicNoiseVolumePixels(size);
            tex.SetPixels32(pixels);
            tex.Apply(false, true);

            if (use64)
            {
                sharedNoiseVolume64 = tex;
            }
            else
            {
                sharedNoiseVolume32 = tex;
            }

            return tex;
        }

        /// <summary>
        /// Generates a seamless periodic RGBA 3D noise volume buffer of size^3 voxels in linear O(N^3) time.
        /// R: period-4 Perlin, G: period-8 Perlin, B: period-16 Perlin, A: period-4 inverted Worley domes.
        /// </summary>
        private static Color32[] GeneratePeriodicNoiseVolumePixels(int size)
        {
            PeriodicPerlinTable perlinR = BuildPerlinTable(size, 4, 101u);
            PeriodicPerlinTable perlinG = BuildPerlinTable(size, 8, 313u);
            PeriodicPerlinTable perlinB = BuildPerlinTable(size, 16, 709u);

            // Precompute period-4 Worley feature points (4^3 = 64 cells) + wrapped neighbor indices
            const int worleyPeriod = 4;
            const int worleyPeriodSq = worleyPeriod * worleyPeriod;
            const int worleyCount = worleyPeriod * worleyPeriod * worleyPeriod;
            float[] cellJitterX = new float[worleyCount];
            float[] cellJitterY = new float[worleyCount];
            float[] cellJitterZ = new float[worleyCount];

            for (int cz = 0; cz < worleyPeriod; cz++)
            {
                for (int cy = 0; cy < worleyPeriod; cy++)
                {
                    for (int cx = 0; cx < worleyPeriod; cx++)
                    {
                        int cIdx = (cz * worleyPeriodSq) + (cy * worleyPeriod) + cx;
                        uint hx = HashGrid3D(cx, cy, cz, 919u);
                        uint hy = HashGrid3D(cx, cy, cz, 919u + 17u);
                        uint hz = HashGrid3D(cx, cy, cz, 919u + 53u);
                        cellJitterX[cIdx] = (hx & 0xFFFFu) * (1.0f / 65535f);
                        cellJitterY[cIdx] = (hy & 0xFFFFu) * (1.0f / 65535f);
                        cellJitterZ[cIdx] = (hz & 0xFFFFu) * (1.0f / 65535f);
                    }
                }
            }

            float invSize = 1.0f / size;
            float[] worleyCoord = new float[size];
            int[] worleyCell = new int[size];
            for (int i = 0; i < size; i++)
            {
                float p = (i * invSize) * worleyPeriod;
                worleyCoord[i] = p;
                worleyCell[i] = (int)p;
            }

            Color32[] pixels = new Color32[size * size * size];
            int index = 0;

            for (int z = 0; z < size; z++)
            {
                float pz = worleyCoord[z];
                int cz = worleyCell[z];

                for (int y = 0; y < size; y++)
                {
                    float py = worleyCoord[y];
                    int cy = worleyCell[y];

                    for (int x = 0; x < size; x++)
                    {
                        float rVal = EvalPerlinFromTable(in perlinR, x, y, z);
                        float gVal = EvalPerlinFromTable(in perlinG, x, y, z);
                        float bVal = EvalPerlinFromTable(in perlinB, x, y, z);

                        // Fast 3x3x3 periodic Worley dome distance using precomputed cell feature table
                        float px = worleyCoord[x];
                        int cx = worleyCell[x];
                        float minDistSq = 10f;

                        for (int dz = -1; dz <= 1; dz++)
                        {
                            int nz = (cz + dz + worleyPeriod) & 3;
                            int zBase = nz * worleyPeriodSq;
                            float baseDz = (cz + dz) - pz;

                            for (int dy = -1; dy <= 1; dy++)
                            {
                                int ny = (cy + dy + worleyPeriod) & 3;
                                int yzBase = zBase + ny * worleyPeriod;
                                float baseDy = (cy + dy) - py;

                                for (int dx = -1; dx <= 1; dx++)
                                {
                                    int nx = (cx + dx + worleyPeriod) & 3;
                                    int cIdx = yzBase + nx;

                                    float fx = ((cx + dx) - px) + cellJitterX[cIdx];
                                    float fy = baseDy + cellJitterY[cIdx];
                                    float fz = baseDz + cellJitterZ[cIdx];

                                    float dSq = fx * fx + fy * fy + fz * fz;
                                    if (dSq < minDistSq)
                                    {
                                        minDistSq = dSq;
                                    }
                                }
                            }
                        }

                        float aVal = Mathf.Clamp01(1.0f - Mathf.Sqrt(minDistSq) * 0.92f);

                        pixels[index++] = new Color32(
                            ToByte01(rVal),
                            ToByte01(gVal),
                            ToByte01(bVal),
                            ToByte01(aVal));
                    }
                }
            }

            return pixels;
        }

        private static PeriodicPerlinTable BuildPerlinTable(int size, int period, uint seed)
        {
            int periodSq = period * period;
            byte[] gradIndices = new byte[period * periodSq];

            for (int gz = 0; gz < period; gz++)
            {
                int zBase = gz * periodSq;
                for (int gy = 0; gy < period; gy++)
                {
                    int yzBase = zBase + gy * period;
                    for (int gx = 0; gx < period; gx++)
                    {
                        gradIndices[yzBase + gx] = (byte)(HashGrid3D(gx, gy, gz, seed) % 12u);
                    }
                }
            }

            int[] idx0 = new int[size];
            int[] idx1 = new int[size];
            float[] frac = new float[size];
            float[] fade = new float[size];
            float invSize = 1.0f / size;

            for (int i = 0; i < size; i++)
            {
                float p = (i * invSize) * period;
                int i0 = (int)p;
                float f = p - i0;
                int w0 = WrapPeriod(i0, period);
                idx0[i] = w0;
                idx1[i] = WrapPeriod(w0 + 1, period);
                frac[i] = f;
                fade[i] = QuinticFade(f);
            }

            return new PeriodicPerlinTable
            {
                Period = period,
                PeriodSq = periodSq,
                GradIndices = gradIndices,
                Idx0 = idx0,
                Idx1 = idx1,
                Frac = frac,
                Fade = fade
            };
        }

        private static float EvalPerlinFromTable(in PeriodicPerlinTable tbl, int x, int y, int z)
        {
            int x0 = tbl.Idx0[x];
            int x1 = tbl.Idx1[x];
            int y0 = tbl.Idx0[y] * tbl.Period;
            int y1 = tbl.Idx1[y] * tbl.Period;
            int z0 = tbl.Idx0[z] * tbl.PeriodSq;
            int z1 = tbl.Idx1[z] * tbl.PeriodSq;

            float fx = tbl.Frac[x];
            float fy = tbl.Frac[y];
            float fz = tbl.Frac[z];
            float fx1 = fx - 1f;
            float fy1 = fy - 1f;
            float fz1 = fz - 1f;

            float sx = tbl.Fade[x];
            float sy = tbl.Fade[y];
            float sz = tbl.Fade[z];

            byte[] gIdx = tbl.GradIndices;

            int g000 = gIdx[z0 + y0 + x0];
            int g100 = gIdx[z0 + y0 + x1];
            int g010 = gIdx[z0 + y1 + x0];
            int g110 = gIdx[z0 + y1 + x1];

            int g001 = gIdx[z1 + y0 + x0];
            int g101 = gIdx[z1 + y0 + x1];
            int g011 = gIdx[z1 + y1 + x0];
            int g111 = gIdx[z1 + y1 + x1];

            float n000 = PerlinGradX[g000] * fx  + PerlinGradY[g000] * fy  + PerlinGradZ[g000] * fz;
            float n100 = PerlinGradX[g100] * fx1 + PerlinGradY[g100] * fy  + PerlinGradZ[g100] * fz;
            float n010 = PerlinGradX[g010] * fx  + PerlinGradY[g010] * fy1 + PerlinGradZ[g010] * fz;
            float n110 = PerlinGradX[g110] * fx1 + PerlinGradY[g110] * fy1 + PerlinGradZ[g110] * fz;

            float n001 = PerlinGradX[g001] * fx  + PerlinGradY[g001] * fy  + PerlinGradZ[g001] * fz1;
            float n101 = PerlinGradX[g101] * fx1 + PerlinGradY[g101] * fy  + PerlinGradZ[g101] * fz1;
            float n011 = PerlinGradX[g011] * fx  + PerlinGradY[g011] * fy1 + PerlinGradZ[g011] * fz1;
            float n111 = PerlinGradX[g111] * fx1 + PerlinGradY[g111] * fy1 + PerlinGradZ[g111] * fz1;

            float nx00 = n000 + (n100 - n000) * sx;
            float nx10 = n010 + (n110 - n010) * sx;
            float nx01 = n001 + (n101 - n001) * sx;
            float nx11 = n011 + (n111 - n011) * sx;

            float nxy0 = nx00 + (nx10 - nx00) * sy;
            float nxy1 = nx01 + (nx11 - nx01) * sy;

            float val = nxy0 + (nxy1 - nxy0) * sz;
            return Mathf.Clamp01(0.5f + val * 0.72f);
        }

        private static byte ToByte01(float v)
        {
            int scaled = (int)(Mathf.Clamp01(v) * 255f + 0.5f);
            return (byte)(scaled > 255 ? 255 : (scaled < 0 ? 0 : scaled));
        }

        private static float QuinticFade(float t)
        {
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        private static uint HashGrid3D(int x, int y, int z, uint seed)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)z * 2147483647u + seed * 1597334677u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return h ^ (h >> 16);
            }
        }

        private static int WrapPeriod(int coord, int period)
        {
            int m = coord % period;
            return m < 0 ? m + period : m;
        }
    }
}
