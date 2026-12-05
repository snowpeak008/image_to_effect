using System;
using Local.VfxCore.Runtime.Gallery;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace Local.VfxCore.Runtime
{
    /// <summary>
    /// Deterministic runtime and headless capture driver for the Unity 6 URP 17 multi-lobe
    /// 3D volumetric explosion shader ("VFXCore/Production Volumetric Blast 3D").
    ///
    /// - Procedurally generates and statically caches a mathematically seamless 32^3 periodic
    ///   3D gradient + Worley billow noise Texture3D (zero GC, zero duplicate allocation, safe release).
    /// - Drives 5 asymmetric smooth-unioned blast lobes, upward convective 3D boiling turbulence,
    ///   6-stop blackbody-to-volcanic-soot cooling, and inside-out wispy dissipation exclusively via
    ///   MaterialPropertyBlock (zero material leaks, 100% EditMode/PlayMode deterministic).
    /// - Enforces strict frame_0000 silence (t = 0.00s) and clean loop closure (t &lt;= 2.24s)
    ///   while implementing IVfxReplayable for VfxLoopDriver / gallery replay synchronization.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class VfxVolumetricBlastDriver : MonoBehaviour, IVfxReplayable
    {
        private const int NoiseVolumeSize = 32;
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

        private static readonly int ThermalLowId = Shader.PropertyToID("_ThermalLow");
        private static readonly int ThermalHighId = Shader.PropertyToID("_ThermalHigh");
        private static readonly int ThermalScaleId = Shader.PropertyToID("_ThermalScale");
        private static readonly int ThermalBiasId = Shader.PropertyToID("_ThermalBias");
        private static readonly int CoreThermalWeightId = Shader.PropertyToID("_CoreThermalWeight");
        private static readonly int FireIntensityId = Shader.PropertyToID("_FireIntensity");
        private static readonly int FireEmissionBoostId = Shader.PropertyToID("_FireEmissionBoost");
        private static readonly int InnerGlowIntensityId = Shader.PropertyToID("_InnerGlowIntensity");
        private static readonly int OpacityId = Shader.PropertyToID("_Opacity");

        // 12 canonical unit-edge 3D gradient directions for periodic Perlin noise
        private static readonly Vector3[] PerlinGradients3D =
        {
            new Vector3( 1f,  1f,  0f), new Vector3(-1f,  1f,  0f),
            new Vector3( 1f, -1f,  0f), new Vector3(-1f, -1f,  0f),
            new Vector3( 1f,  0f,  1f), new Vector3(-1f,  0f,  1f),
            new Vector3( 1f,  0f, -1f), new Vector3(-1f,  0f, -1f),
            new Vector3( 0f,  1f,  1f), new Vector3( 0f, -1f,  1f),
            new Vector3( 0f,  1f, -1f), new Vector3( 0f, -1f, -1f)
        };

        private static Texture3D sharedNoiseVolume;
        private static bool quittingHookRegistered;

        [Header("Playback and Timing")]
        [SerializeField, Min(0f)] private float startDelay = 0.0f;
        [SerializeField, Range(0.8f, 4.0f)] private float totalDuration = 2.22f;
        [SerializeField] private bool playOnEnable = true;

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

        public float StartDelay => startDelay;
        public float TotalDuration => totalDuration;
        public float ElapsedTime => elapsedTime;
        public float CurrentOpacity => currentOpacity;
        public bool IsPaused => isPaused;
        public bool IsVisible => cachedRenderer != null && cachedRenderer.enabled;

        /// <summary>
        /// Returns the globally cached seamless 32^3 periodic 3D gradient + billow noise volume.
        /// Created lazily once on first access and reused across all blast instances.
        /// </summary>
        public static Texture3D SharedNoiseVolume => GetOrCreateSharedNoiseVolume();

        /// <summary>
        /// Programmatically configures core playback and volumetric tuning parameters.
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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticStateOnDomainReload()
        {
            ReleaseSharedNoiseVolume();
            quittingHookRegistered = false;
        }

        /// <summary>
        /// Safely destroys the statically cached procedural 3D noise volume if allocated.
        /// </summary>
        public static void ReleaseSharedNoiseVolume()
        {
            if (sharedNoiseVolume != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(sharedNoiseVolume);
                }
                else
                {
                    DestroyImmediate(sharedNoiseVolume);
                }

                sharedNoiseVolume = null;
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
            currentOpacity = 0f;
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
        /// Guarantees identical multi-lobe shape, turbulence scroll, blackbody temperature, and hollowing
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

        private void ApplyAtTime(float tSec)
        {
            if (cachedRenderer == null)
            {
                return;
            }

            float localT = tSec - startDelay;
            float safeDur = Mathf.Clamp(totalDuration, 0.8f, 4.0f);
            float shutoffTime = Mathf.Min(safeDur + 0.02f, 2.24f);

            // Strict t = 0.00s silence (frame_0000) and strict loop-end shutoff (t >= 2.24s -> frame_0047 == frame_0000)
            if (localT <= StartVisibilityThreshold || localT >= shutoffTime)
            {
                currentOpacity = 0f;
                cachedRenderer.GetPropertyBlock(propBlock);
                propBlock.SetFloat(OpacityId, 0f);
                propBlock.SetFloat(SimTimeId, 0f);
                propBlock.SetFloat(FireIntensityId, 0f);
                propBlock.SetFloat(InnerGlowIntensityId, 0f);
                propBlock.SetVector(Lobe0Id, Vector4.zero);
                propBlock.SetVector(Lobe1Id, Vector4.zero);
                propBlock.SetVector(Lobe2Id, Vector4.zero);
                propBlock.SetVector(Lobe3Id, Vector4.zero);
                propBlock.SetVector(Lobe4Id, Vector4.zero);
                cachedRenderer.SetPropertyBlock(propBlock);
                cachedRenderer.enabled = false;
                return;
            }

            // Normalize relative timeline to the 2.22s golden detonation cadence so custom durations scale cleanly
            float timeScale = 2.22f / safeDur;
            float t = localT * timeScale;

            // -----------------------------------------------------------------
            // 1. Multi-Phase Expansion + Aerodynamic Drag + Anchored Buoyant Drift
            //    Phase A (0.02 ~ 0.32s): Explosive rapid expansion with heavy air-drag deceleration
            //    Phase B (0.32 ~ 1.05s): Heavy anchored center of mass with gentle damped buoyant lift
            //    Phase C (1.05 ~ 2.20s): Controlled crown settling while inside-out hollowing tears the plume
            // -----------------------------------------------------------------
            float phaseAT = Mathf.Clamp01((t - 0.01f) / 0.31f);
            float expandFast = 1.0f - Mathf.Pow(1.0f - phaseAT, 3.6f);

            float postBlastT = Mathf.Max(0f, t - 0.32f);
            float buoyDrift = Mathf.Log(1.0f + postBlastT * 1.45f) / Mathf.Log(1.0f + 1.90f * 1.45f);
            buoyDrift = Mathf.Clamp01(buoyDrift);

            float lateDrift = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 1.05f) / 1.15f));

            // 5 asymmetric ground-hugging volcanic blast lobes in normalized volume space [-1, 1]^3
            // Horizontally balanced center of mass (zero sideways wind drift!) with rich asymmetric height & shoulders.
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

            // -----------------------------------------------------------------
            // 2. Continuous Deterministic 3D Upward Convective Boiling
            //    Pure upward convective roll with minimal horizontal drift -> rock-solid anchored center!
            // -----------------------------------------------------------------
            float initialSurge = 0.26f * (1.0f - Mathf.Exp(-t * 5.0f));
            float scrollY = upwardBoilSpeed * t + initialSurge;
            float scrollX = 0.035f * t;
            float scrollZ = -0.035f * t;
            Vector4 noiseScroll = new Vector4(scrollX, scrollY, scrollZ, 0f);

            // -----------------------------------------------------------------
            // 3. Deeply Carved Cauliflower Shell -> Rolling Volcanic Plume ->
            //    Turbulent Inside-Out Hollowing & Wispy Feathering (readable through 1.75s!)
            // -----------------------------------------------------------------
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

            // -----------------------------------------------------------------
            // 4. Extreme Pitch-Black Soot Domes x Blazing White-Hot/Gold/Orange Fissures:
            //    Outer protruding cauliflower domes turn pitch-black volcanic soot ALREADY at t=0.10..0.15s,
            //    while interconnected crevices blaze white-hot -> gold -> molten orange -> #513000 ember,
            //    and deep inner belly retains rich dying ember glow through t ~ 0.72s before pure charcoal!
            // -----------------------------------------------------------------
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

            // -----------------------------------------------------------------
            // 5. Master Opacity Envelope: Solid 1.0 Across Detonation, Boiling & Hollowing,
            //    Graceful Tail Closure Only During Final Wispy Feather-Out (t = 1.72 ~ 2.20s).
            // -----------------------------------------------------------------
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
            if (opacity <= 0.0005f)
            {
                cachedRenderer.GetPropertyBlock(propBlock);
                propBlock.SetFloat(OpacityId, 0f);
                cachedRenderer.SetPropertyBlock(propBlock);
                cachedRenderer.enabled = false;
                return;
            }

            Texture3D noiseTex = GetOrCreateSharedNoiseVolume();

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

            propBlock.SetFloat(ThermalLowId, 0.20f);
            propBlock.SetFloat(ThermalHighId, 0.86f);
            propBlock.SetFloat(ThermalScaleId, thermalScale);
            propBlock.SetFloat(ThermalBiasId, thermalBias);
            propBlock.SetFloat(CoreThermalWeightId, 0.14f);
            propBlock.SetFloat(FireIntensityId, fireIntensity);
            propBlock.SetFloat(FireEmissionBoostId, fireEmissionBoost);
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

        // =====================================================================
        // Pure C# Seamless 32^3 Periodic 3D Gradient + Worley Noise Generator
        // =====================================================================

        private static Texture3D GetOrCreateSharedNoiseVolume()
        {
            if (sharedNoiseVolume != null)
            {
                return sharedNoiseVolume;
            }

            if (!quittingHookRegistered)
            {
                Application.quitting += OnApplicationQuitting;
                quittingHookRegistered = true;
            }

            const int size = NoiseVolumeSize;
            Texture3D tex = new Texture3D(
                size,
                size,
                size,
                GraphicsFormat.R8G8B8A8_UNorm,
                TextureCreationFlags.None);
            tex.name = "VfxCore_PeriodicGradientNoise3D_32";
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 1;
            tex.hideFlags = HideFlags.HideAndDontSave;

            Color32[] pixels = new Color32[size * size * size];
            const float invSize = 1.0f / size;

            int index = 0;
            for (int z = 0; z < size; z++)
            {
                float fz = z * invSize;
                for (int y = 0; y < size; y++)
                {
                    float fy = y * invSize;
                    for (int x = 0; x < size; x++)
                    {
                        float fx = x * invSize;

                        // R: Period-4 periodic 3D Perlin gradient noise (broad cauliflower billows)
                        float rVal = SamplePeriodicPerlin3D(fx, fy, fz, 4, 101u);
                        // G: Period-8 periodic 3D Perlin gradient noise (mid turbulent folds)
                        float gVal = SamplePeriodicPerlin3D(fx, fy, fz, 8, 313u);
                        // B: Period-16 periodic 3D Perlin gradient noise (fine ember/soot grain)
                        float bVal = SamplePeriodicPerlin3D(fx, fy, fz, 16, 709u);
                        // A: Period-4 periodic 3D inverted Worley cellular domes (pressurized puffs)
                        float aVal = SamplePeriodicWorleyBillow3D(fx, fy, fz, 4, 919u);

                        pixels[index++] = new Color32(
                            ToByte01(rVal),
                            ToByte01(gVal),
                            ToByte01(bVal),
                            ToByte01(aVal));
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);

            sharedNoiseVolume = tex;
            return sharedNoiseVolume;
        }

        private static byte ToByte01(float v)
        {
            return (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(v) * 255f), 0, 255);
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

        private static float GradDot3D(int gx, int gy, int gz, float dx, float dy, float dz, uint seed)
        {
            uint hash = HashGrid3D(gx, gy, gz, seed);
            Vector3 g = PerlinGradients3D[hash % 12u];
            return (g.x * dx + g.y * dy + g.z * dz) * 0.70710678f;
        }

        private static int WrapPeriod(int coord, int period)
        {
            int m = coord % period;
            return m < 0 ? m + period : m;
        }

        /// <summary>
        /// Evaluates mathematically strict periodic 3D Perlin gradient noise on [0, 1)^3 with integer period.
        /// Guaranteed C^2 continuous and 100% seamless across X, Y, Z tile boundaries.
        /// </summary>
        private static float SamplePeriodicPerlin3D(float u, float v, float w, int period, uint seed)
        {
            float px = u * period;
            float py = v * period;
            float pz = w * period;

            int ix0 = Mathf.FloorToInt(px);
            int iy0 = Mathf.FloorToInt(py);
            int iz0 = Mathf.FloorToInt(pz);

            float fx = px - ix0;
            float fy = py - iy0;
            float fz = pz - iz0;

            int x0 = WrapPeriod(ix0, period);
            int y0 = WrapPeriod(iy0, period);
            int z0 = WrapPeriod(iz0, period);
            int x1 = WrapPeriod(x0 + 1, period);
            int y1 = WrapPeriod(y0 + 1, period);
            int z1 = WrapPeriod(z0 + 1, period);

            float sx = QuinticFade(fx);
            float sy = QuinticFade(fy);
            float sz = QuinticFade(fz);

            float n000 = GradDot3D(x0, y0, z0, fx,       fy,       fz,       seed);
            float n100 = GradDot3D(x1, y0, z0, fx - 1f,  fy,       fz,       seed);
            float n010 = GradDot3D(x0, y1, z0, fx,       fy - 1f,  fz,       seed);
            float n110 = GradDot3D(x1, y1, z0, fx - 1f,  fy - 1f,  fz,       seed);

            float n001 = GradDot3D(x0, y0, z1, fx,       fy,       fz - 1f,  seed);
            float n101 = GradDot3D(x1, y0, z1, fx - 1f,  fy,       fz - 1f,  seed);
            float n011 = GradDot3D(x0, y1, z1, fx,       fy - 1f,  fz - 1f,  seed);
            float n111 = GradDot3D(x1, y1, z1, fx - 1f,  fy - 1f,  fz - 1f,  seed);

            float nx00 = Mathf.Lerp(n000, n100, sx);
            float nx10 = Mathf.Lerp(n010, n110, sx);
            float nx01 = Mathf.Lerp(n001, n101, sx);
            float nx11 = Mathf.Lerp(n011, n111, sx);

            float nxy0 = Mathf.Lerp(nx00, nx10, sy);
            float nxy1 = Mathf.Lerp(nx01, nx11, sy);

            float val = Mathf.Lerp(nxy0, nxy1, sz);
            // Scale slightly to fill [0, 1] dynamic range cleanly without clipping
            return Mathf.Clamp01(0.5f + val * 0.72f);
        }

        /// <summary>
        /// Evaluates mathematically seamless periodic 3D inverted Worley cellular noise on [0, 1)^3.
        /// Produces rounded pressurized dome centers for billowing explosion clouds.
        /// </summary>
        private static float SamplePeriodicWorleyBillow3D(float u, float v, float w, int period, uint seed)
        {
            float px = u * period;
            float py = v * period;
            float pz = w * period;

            int cx = Mathf.FloorToInt(px);
            int cy = Mathf.FloorToInt(py);
            int cz = Mathf.FloorToInt(pz);

            float minDistSq = 10f;

            for (int dz = -1; dz <= 1; dz++)
            {
                int nz = WrapPeriod(cz + dz, period);
                for (int dy = -1; dy <= 1; dy++)
                {
                    int ny = WrapPeriod(cy + dy, period);
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = WrapPeriod(cx + dx, period);

                        uint hx = HashGrid3D(nx, ny, nz, seed);
                        uint hy = HashGrid3D(nx, ny, nz, seed + 17u);
                        uint hz = HashGrid3D(nx, ny, nz, seed + 53u);

                        float jx = (hx & 0xFFFFu) / 65535f;
                        float jy = (hy & 0xFFFFu) / 65535f;
                        float jz = (hz & 0xFFFFu) / 65535f;

                        float fx = (cx + dx + jx) - px;
                        float fy = (cy + dy + jy) - py;
                        float fz = (cz + dz + jz) - pz;

                        float dSq = fx * fx + fy * fy + fz * fz;
                        if (dSq < minDistSq)
                        {
                            minDistSq = dSq;
                        }
                    }
                }
            }

            float minDist = Mathf.Sqrt(minDistSq);
            return Mathf.Clamp01(1.0f - minDist * 0.92f);
        }
    }
}
