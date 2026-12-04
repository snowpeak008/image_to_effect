using System;
using Local.VfxCore.Runtime.Gallery;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Local.VfxCore.Runtime
{
    /// <summary>
    /// Production-grade URP 17 post-processing impulse, multi-frequency damped camera shake,
    /// and dynamic blackbody blast point-light driver for high-impact explosions.
    ///
    /// - Dynamically manages a high-priority Global URP Volume (default priority = 120) driving
    ///   Bloom, ChromaticAberration, Vignette, and LensDistortion via configurable AnimationCurves,
    ///   and disables/releases all overrides cleanly when idle or destroyed (zero scene pollution).
    /// - Drives non-destructive multi-frequency camera shake through VfxOrbitCameraRig.ExternalShakeOffset
    ///   (or safe reversible local displacement on standalone/headless capture cameras).
    /// - Manages a dynamic warm-orange blast Point Light with blackbody cooling &amp; combustion flicker
    ///   to illuminate surrounding stone pillars, walls, and terrain in real-time combat arenas.
    /// - Implements IVfxReplayable for PlayMode gallery replay and exposes deterministic
    ///   StepSimulation(float elapsedTime, Camera targetCamera) for exact frame-by-frame capture.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VfxPostProcessImpulse : MonoBehaviour, IVfxReplayable
    {
        private const float ActiveEpsilon = 0.0005f;

        [Header("Master Playback & Gating")]
        [Tooltip("Seconds after VFX start/replay before post-process, shake, and blast light trigger.")]
        [SerializeField, Min(0f)] private float triggerDelay = 0.0f;

        [Tooltip("Automatically advance the impulse timeline in Update() after OnEnable / OnVfxReplay.")]
        [SerializeField] private bool playOnEnable = true;

        [Tooltip("Master gate for global screen effects (URP Volume & camera shake). Disable in multi-booth Grid overview while keeping Focus mode active.")]
        [SerializeField] private bool allowScreenEffects = true;

        [Header("URP Global Volume Impulse (Priority 120)")]
        [SerializeField] private bool enablePostProcessVolume = true;
        [SerializeField] private float volumePriority = 120f;

        [Tooltip("When enabled, samples existing lower-priority scene Global Volumes once so Bloom/Vignette impulses add cleanly on top of the scene baseline.")]
        [SerializeField] private bool inheritSceneBaseline = true;

        [Tooltip("Fallback Bloom base intensity when no scene Bloom Volume exists.")]
        [SerializeField, Min(0f)] private float fallbackBloomBaseIntensity = 0.25f;

        [Tooltip("Fallback Bloom base threshold when no scene Bloom Volume exists.")]
        [SerializeField, Min(0.05f)] private float fallbackBloomBaseThreshold = 1.0f;

        [Tooltip("Fallback Vignette base intensity when no scene Vignette Volume exists.")]
        [SerializeField, Range(0f, 1f)] private float fallbackVignetteBaseIntensity = 0.0f;

        [Tooltip("Additive Bloom intensity pulse curve (default: +0.65 at t=0.06s, returns to 0 at t=0.30s).")]
        [SerializeField] private AnimationCurve bloomIntensityCurve = CreateDefaultBloomIntensityCurve();

        [Tooltip("Signed Bloom threshold delta curve (negative dips threshold briefly during peak flash, returns to 0 at t=0.30s).")]
        [SerializeField] private AnimationCurve bloomThresholdDeltaCurve = CreateDefaultBloomThresholdDeltaCurve();

        [Tooltip("Chromatic Aberration intensity curve (default: 0.24 at t=0.05s, returns to 0 at t=0.18s).")]
        [SerializeField] private AnimationCurve chromaticAberrationCurve = CreateDefaultChromaticAberrationCurve();

        [Tooltip("Additive Vignette intensity curve (default: +0.14 at t=0.07s, relaxes to 0 at t=0.35s).")]
        [SerializeField] private AnimationCurve vignetteIntensityCurve = CreateDefaultVignetteIntensityCurve();

        [Tooltip("Signed Lens Distortion intensity curve (default: -0.12 wide shockwave breath at t=0.06s, rebounds to 0 at t=0.22s).")]
        [SerializeField] private AnimationCurve lensDistortionCurve = CreateDefaultLensDistortionCurve();

        [Header("Multi-Frequency Damped Camera Impulse")]
        [SerializeField] private bool enableCameraShake = true;

        [Tooltip("Peak camera shake world-space displacement amplitude.")]
        [SerializeField, Min(0f)] private float shakeAmplitude = 0.20f;

        [Tooltip("Total duration of the high-frequency impact + low-frequency rumble shake (default 0.35s).")]
        [SerializeField, Min(0f)] private float shakeDuration = 0.35f;

        [Tooltip("High-frequency sharp shock weight (decays quickly in 0.00~0.14s).")]
        [SerializeField, Range(0f, 1f)] private float highFreqWeight = 0.62f;

        [Tooltip("Low-frequency heavy earth-rumble weight (sustains across 0.00~0.35s).")]
        [SerializeField, Range(0f, 1f)] private float lowFreqWeight = 0.48f;

        [Header("Dynamic Blast Point Light")]
        [SerializeField] private bool enableDynamicPointLight = true;

        [Tooltip("Optional existing Point Light to drive instead of spawning a managed child Light.")]
        [SerializeField] private Light externalPointLight;

        [Tooltip("Local position offset for the managed blast Point Light (lifted slightly above ground to illuminate pillars & floor).")]
        [SerializeField] private Vector3 lightLocalOffset = new Vector3(0f, 1.25f, 0f);

        [Tooltip("Primary combustion blast color (#FF6A1E warm incandescent orange).")]
        [SerializeField] private Color blastLightColor = new Color(1.0f, 0.4156863f, 0.1176471f, 1.0f);

        [Tooltip("Brief white-hot detonation core tint blended at peak ignition.")]
        [SerializeField] private Color detonationHotColor = new Color(1.0f, 0.89f, 0.72f, 1.0f);

        [Tooltip("Deep cooling ember color blended as the blast subsides.")]
        [SerializeField] private Color coolingEmberColor = new Color(0.72f, 0.16f, 0.03f, 1.0f);

        [Tooltip("Peak point light intensity at detonation (default 22).")]
        [SerializeField, Min(0f)] private float peakLightIntensity = 22f;

        [Tooltip("Point light world range (default 14m).")]
        [SerializeField, Min(0.1f)] private float lightRange = 14f;

        [Tooltip("Total blast point light cooling duration in seconds.")]
        [SerializeField, Min(0.05f)] private float lightDuration = 1.35f;

        [Tooltip("Normalized light intensity curve over [0..1] of lightDuration (peaks sharply, then cools smoothly).")]
        [SerializeField] private AnimationCurve lightIntensityCurve = CreateDefaultLightIntensityCurve();

        [Tooltip("Subtle deterministic combustion flicker amplitude (0..0.35).")]
        [SerializeField, Range(0f, 0.35f)] private float lightFlickerAmount = 0.14f;

        [Tooltip("Deterministic flicker angular frequency in radians/sec.")]
        [SerializeField, Min(1f)] private float lightFlickerSpeed = 48f;

        // Simulation state
        private float elapsedTime;
        private bool isRunning;
        private bool isPaused;
        private bool isManuallyStepped;

        // Owned runtime URP Volume resources (strictly destroyed on OnDisable/OnDestroy)
        private GameObject runtimeVolumeObject;
        private Volume runtimeVolume;
        private VolumeProfile runtimeProfile;
        private Bloom bloomOverride;
        private ChromaticAberration chromaticOverride;
        private Vignette vignetteOverride;
        private LensDistortion lensDistortionOverride;

        // Cached scene baseline for seamless additive override without popping
        private bool baselineCaptured;
        private float sceneBloomBaseIntensity;
        private float sceneBloomBaseThreshold;
        private float sceneVignetteBaseIntensity;

        // Owned runtime Point Light
        private GameObject ownedLightObject;
        private Light ownedPointLight;

        // Camera & shake bookkeeping
        private Camera overrideCamera;
        private Camera lastShakenCamera;
        private VfxOrbitCameraRig lastShakenOrbitRig;
        private Vector3 appliedDirectCameraOffset;

        // Live telemetry for inspection/testing
        private Vector3 currentShakeOffset;
        private float currentLightIntensity;
        private float currentVolumeWeight;

        public float TriggerDelay
        {
            get => triggerDelay;
            set => triggerDelay = Mathf.Max(0f, value);
        }

        public bool AllowScreenEffects
        {
            get => allowScreenEffects;
            set
            {
                if (allowScreenEffects == value)
                {
                    return;
                }

                allowScreenEffects = value;
                if (!allowScreenEffects)
                {
                    DeactivateVolumeOverrides();
                    RestoreCameraShake();
                }
            }
        }

        public float VolumePriority
        {
            get => volumePriority;
            set
            {
                volumePriority = value;
                if (runtimeVolume != null)
                {
                    runtimeVolume.priority = volumePriority;
                }
            }
        }

        public float ShakeAmplitude
        {
            get => shakeAmplitude;
            set => shakeAmplitude = Mathf.Max(0f, value);
        }

        public float ShakeDuration
        {
            get => shakeDuration;
            set => shakeDuration = Mathf.Max(0f, value);
        }

        public float PeakLightIntensity
        {
            get => peakLightIntensity;
            set => peakLightIntensity = Mathf.Max(0f, value);
        }

        public float LightRange
        {
            get => lightRange;
            set => lightRange = Mathf.Max(0.1f, value);
        }

        public Light ExternalPointLight
        {
            get => externalPointLight;
            set
            {
                if (externalPointLight == value)
                {
                    return;
                }

                if (externalPointLight != null)
                {
                    externalPointLight.intensity = 0f;
                    externalPointLight.enabled = false;
                }

                externalPointLight = value;
            }
        }

        public Camera OverrideCamera
        {
            get => overrideCamera;
            set
            {
                if (overrideCamera != value)
                {
                    RestoreCameraShake();
                    overrideCamera = value;
                }
            }
        }

        public float ElapsedTime => elapsedTime;
        public bool IsPaused => isPaused;
        public Vector3 CurrentShakeOffset => currentShakeOffset;
        public float CurrentLightIntensity => currentLightIntensity;
        public float CurrentVolumeWeight => currentVolumeWeight;
        public bool IsPostProcessActive => currentVolumeWeight > ActiveEpsilon;
        public bool IsShakeActive => currentShakeOffset.sqrMagnitude > 0.0000001f;
        public bool IsLightActive => currentLightIntensity > 0.001f;

        /// <summary>
        /// Programmatically configures primary blast impulse timing, camera shake, and dynamic light parameters.
        /// </summary>
        public void Configure(
            float delaySeconds = 0f,
            float priority = 120f,
            float cameraShakeAmplitude = 0.20f,
            float cameraShakeDuration = 0.35f,
            float blastPeakLightIntensity = 22f,
            float blastLightRange = 14f,
            float blastLightDuration = 1.35f)
        {
            triggerDelay = Mathf.Max(0f, delaySeconds);
            volumePriority = priority;
            shakeAmplitude = Mathf.Max(0f, cameraShakeAmplitude);
            shakeDuration = Mathf.Max(0f, cameraShakeDuration);
            peakLightIntensity = Mathf.Max(0f, blastPeakLightIntensity);
            lightRange = Mathf.Max(0.1f, blastLightRange);
            lightDuration = Mathf.Max(0.05f, blastLightDuration);

            if (runtimeVolume != null)
            {
                runtimeVolume.priority = volumePriority;
            }
        }

        private void OnEnable()
        {
            EnsureCurvesInitialized();
            isManuallyStepped = false;
            elapsedTime = 0f;
            isRunning = playOnEnable;
            baselineCaptured = false;
            ClearRuntimeOutputs();
        }

        private void Update()
        {
            if (isManuallyStepped || isPaused || !isRunning)
            {
                return;
            }

            elapsedTime += Time.deltaTime;
        }

        private void LateUpdate()
        {
            if (isManuallyStepped || !isRunning)
            {
                return;
            }

            EvaluateAtElapsedTime(elapsedTime, ResolveTargetCamera());
        }

        private void OnDisable()
        {
            ClearRuntimeOutputs();
            DestroyRuntimeVolumeResources();
            DestroyOwnedPointLight();
        }

        private void OnDestroy()
        {
            ClearRuntimeOutputs();
            DestroyRuntimeVolumeResources();
            DestroyOwnedPointLight();
        }

        /// <summary>
        /// IVfxReplayable hook called when VfxLoopDriver restarts or loops this effect.
        /// </summary>
        public void OnVfxReplay()
        {
            ResetImpulse();
            isRunning = true;
            EvaluateAtElapsedTime(0f, ResolveTargetCamera());
        }

        /// <summary>
        /// IVfxReplayable hook called when VfxLoopDriver pauses or resumes playback.
        /// </summary>
        public void OnVfxPausedChanged(bool paused)
        {
            isPaused = paused;
        }

        /// <summary>
        /// Resets elapsed timeline, disables post-process overrides, restores camera shake, and extinguishes blast light.
        /// </summary>
        public void ResetImpulse()
        {
            elapsedTime = 0f;
            isManuallyStepped = false;
            baselineCaptured = false;
            ClearRuntimeOutputs();
        }

        /// <summary>
        /// Immediately starts the impulse timeline at triggerDelay.
        /// </summary>
        public void TriggerNow()
        {
            isManuallyStepped = false;
            isRunning = true;
            elapsedTime = triggerDelay;
            EvaluateAtElapsedTime(elapsedTime, ResolveTargetCamera());
        }

        /// <summary>
        /// Deterministic simulation step using the resolved active camera.
        /// </summary>
        public void StepSimulation(float simulatedElapsedTime)
        {
            StepSimulation(simulatedElapsedTime, null);
        }

        /// <summary>
        /// Deterministic simulation step for offline/PlayMode exact frame capture pipelines.
        /// Evaluates URP Volume post-process curves, multi-frequency camera shake, and dynamic point light
        /// at the exact timestamp <paramref name="simulatedElapsedTime"/>.
        /// </summary>
        public void StepSimulation(float simulatedElapsedTime, Camera targetCamera)
        {
            EnsureCurvesInitialized();

            if (targetCamera != null)
            {
                OverrideCamera = targetCamera;
            }

            isManuallyStepped = true;
            isRunning = true;
            elapsedTime = Mathf.Max(0f, simulatedElapsedTime);

            EvaluateAtElapsedTime(elapsedTime, ResolveTargetCamera());
        }

        /// <summary>
        /// Alias matching VfxGroundDecalDriver absolute-time capture convention.
        /// </summary>
        public void SetSimulationTime(float absoluteTimeSeconds, Camera targetCamera = null)
        {
            StepSimulation(absoluteTimeSeconds, targetCamera);
        }

        private void EvaluateAtElapsedTime(float timeSec, Camera targetCam)
        {
            float sinceTrigger = timeSec - triggerDelay;

            // 1. Dynamic Blast Point Light (world-space local effect; active even when screen effects are gated)
            EvaluateDynamicPointLight(sinceTrigger);

            // 2. Screen-space global effects (URP Volume & Camera Shake)
            if (!allowScreenEffects)
            {
                DeactivateVolumeOverrides();
                RestoreCameraShake();
                return;
            }

            EvaluatePostProcessVolume(sinceTrigger);
            EvaluateCameraShake(sinceTrigger, targetCam);
        }

        private void EvaluatePostProcessVolume(float sinceTrigger)
        {
            if (!enablePostProcessVolume || sinceTrigger < 0f)
            {
                DeactivateVolumeOverrides();
                return;
            }

            float bloomDelta = EvaluateCurveClamped(bloomIntensityCurve, sinceTrigger);
            float bloomThresholdDelta = EvaluateCurveClamped(bloomThresholdDeltaCurve, sinceTrigger);
            float chromaticVal = Mathf.Clamp01(EvaluateCurveClamped(chromaticAberrationCurve, sinceTrigger));
            float vignetteDelta = Mathf.Max(0f, EvaluateCurveClamped(vignetteIntensityCurve, sinceTrigger));
            float lensVal = Mathf.Clamp(EvaluateCurveClamped(lensDistortionCurve, sinceTrigger), -1f, 1f);

            bool bloomActive = Mathf.Abs(bloomDelta) > ActiveEpsilon || Mathf.Abs(bloomThresholdDelta) > ActiveEpsilon;
            bool chromaticActive = chromaticVal > ActiveEpsilon;
            bool vignetteActive = vignetteDelta > ActiveEpsilon;
            bool lensActive = Mathf.Abs(lensVal) > ActiveEpsilon;

            if (!bloomActive && !chromaticActive && !vignetteActive && !lensActive)
            {
                DeactivateVolumeOverrides();
                return;
            }

            if (!baselineCaptured)
            {
                CaptureSceneBaseline();
            }

            if (!EnsureRuntimeVolumeResources())
            {
                return;
            }

            if (bloomOverride != null)
            {
                bloomOverride.active = bloomActive;
                bloomOverride.intensity.overrideState = bloomActive;
                bloomOverride.threshold.overrideState = bloomActive;
                if (bloomActive)
                {
                    bloomOverride.intensity.value = Mathf.Max(0f, sceneBloomBaseIntensity + bloomDelta);
                    bloomOverride.threshold.value = Mathf.Max(0.05f, sceneBloomBaseThreshold + bloomThresholdDelta);
                }
            }

            if (chromaticOverride != null)
            {
                chromaticOverride.active = chromaticActive;
                chromaticOverride.intensity.overrideState = chromaticActive;
                if (chromaticActive)
                {
                    chromaticOverride.intensity.value = chromaticVal;
                }
            }

            if (vignetteOverride != null)
            {
                vignetteOverride.active = vignetteActive;
                vignetteOverride.intensity.overrideState = vignetteActive;
                if (vignetteActive)
                {
                    vignetteOverride.intensity.value = Mathf.Clamp01(sceneVignetteBaseIntensity + vignetteDelta);
                }
            }

            if (lensDistortionOverride != null)
            {
                lensDistortionOverride.active = lensActive;
                lensDistortionOverride.intensity.overrideState = lensActive;
                if (lensActive)
                {
                    lensDistortionOverride.intensity.value = lensVal;
                }
            }

            currentVolumeWeight = 1f;
            runtimeVolume.priority = volumePriority;
            runtimeVolume.weight = 1f;
            if (!runtimeVolume.enabled)
            {
                runtimeVolume.enabled = true;
            }
            if (!runtimeVolumeObject.activeSelf)
            {
                runtimeVolumeObject.SetActive(true);
            }
        }

        private void EvaluateCameraShake(float sinceTrigger, Camera targetCam)
        {
            if (!enableCameraShake
                || shakeAmplitude <= 0.0001f
                || shakeDuration <= 0.001f
                || sinceTrigger < 0f
                || sinceTrigger > shakeDuration
                || targetCam == null)
            {
                currentShakeOffset = Vector3.zero;
                RestoreCameraShake();
                return;
            }

            Vector3 offset = ComputeMultiFrequencyShakeOffset(sinceTrigger, targetCam);
            currentShakeOffset = offset;
            ApplyCameraShake(targetCam, offset);
        }

        private Vector3 ComputeMultiFrequencyShakeOffset(float tSec, Camera cam)
        {
            float safeDur = Mathf.Max(0.001f, shakeDuration);
            float u = Mathf.Clamp01(tSec / safeDur);

            // Fast-decaying high-frequency shockwave jolt (peaks immediately, settles within ~0.14s)
            float hiU = Mathf.Clamp01(tSec / Mathf.Max(0.04f, safeDur * 0.42f));
            float hiEnv = (1f - hiU) * (1f - hiU) * (1f - hiU);
            float hiX = Mathf.Sin(tSec * 96.0f + 0.35f) * 0.68f + Mathf.Cos(tSec * 149.0f) * 0.32f;
            float hiY = Mathf.Cos(tSec * 112.0f + 0.15f) * 0.66f + Mathf.Sin(tSec * 173.0f) * 0.34f;
            float hiZ = Mathf.Sin(tSec * 82.0f) * 0.25f;

            // Heavy low-frequency structural rumble across the full 0.00~0.35s window
            float lowEnv = (1f - u) * (1f - u);
            float tailSmooth = 1f - Mathf.SmoothStep(0.82f, 1.0f, u);
            float lowGain = lowEnv * tailSmooth;
            float lowX = Mathf.Sin(tSec * 24.5f) * 0.72f + Mathf.Cos(tSec * 37.0f + 0.8f) * 0.28f;
            float lowY = Mathf.Cos(tSec * 29.0f + 0.4f) * 0.78f + Mathf.Sin(tSec * 41.5f) * 0.22f;
            float lowZ = Mathf.Cos(tSec * 21.0f) * 0.18f;

            float totalX = hiX * hiEnv * highFreqWeight + lowX * lowGain * lowFreqWeight;
            float totalY = hiY * hiEnv * highFreqWeight + lowY * lowGain * lowFreqWeight;
            float totalZ = hiZ * hiEnv * highFreqWeight + lowZ * lowGain * lowFreqWeight;

            Transform camT = cam.transform;
            return (camT.right * totalX + camT.up * totalY + camT.forward * totalZ) * shakeAmplitude;
        }

        private void EvaluateDynamicPointLight(float sinceTrigger)
        {
            if (!enableDynamicPointLight || peakLightIntensity <= 0.001f || lightDuration <= 0.01f)
            {
                DisableManagedLight();
                return;
            }

            if (sinceTrigger < 0f || sinceTrigger >= lightDuration)
            {
                DisableManagedLight();
                return;
            }

            Light targetLight = EnsurePointLight();
            if (targetLight == null)
            {
                currentLightIntensity = 0f;
                return;
            }

            float u = Mathf.Clamp01(sinceTrigger / lightDuration);
            float baseCurve = Mathf.Max(0f, EvaluateCurveClamped(lightIntensityCurve, u));

            // Deterministic high-frequency combustion flicker that calms during late ember cooling
            float flickerDamp = 1f - Mathf.SmoothStep(0.35f, 0.92f, u);
            float flickerWave = Mathf.Sin(sinceTrigger * lightFlickerSpeed) * 0.62f
                              + Mathf.Cos(sinceTrigger * (lightFlickerSpeed * 1.63f) + 0.9f) * 0.38f;
            float flickerMult = 1f + flickerWave * lightFlickerAmount * flickerDamp;

            float intensity = Mathf.Max(0f, peakLightIntensity * baseCurve * flickerMult);
            currentLightIntensity = intensity;

            if (intensity <= 0.001f)
            {
                targetLight.intensity = 0f;
                targetLight.enabled = false;
                return;
            }

            // Blackbody temperature color progression: white-hot core flash -> #FF6A1E molten orange -> deep ember red
            Color color;
            if (u < 0.08f)
            {
                float hotT = 1f - (u / 0.08f);
                color = Color.Lerp(blastLightColor, detonationHotColor, hotT * 0.65f);
            }
            else
            {
                float coolT = Mathf.SmoothStep(0f, 1f, (u - 0.08f) / 0.92f);
                color = Color.Lerp(blastLightColor, coolingEmberColor, coolT);
            }

            // Gently expand range on blast wave, contract slightly as embers cool
            float rangeScale = Mathf.Lerp(1.05f, 0.65f, Mathf.SmoothStep(0.25f, 1.0f, u));

            targetLight.type = LightType.Point;
            targetLight.color = color;
            targetLight.intensity = intensity;
            targetLight.range = Mathf.Max(0.1f, lightRange * rangeScale);
            targetLight.enabled = true;

            if (ownedLightObject != null && targetLight == ownedPointLight)
            {
                ownedLightObject.transform.localPosition = lightLocalOffset;
                if (!ownedLightObject.activeSelf)
                {
                    ownedLightObject.SetActive(true);
                }
            }
        }

        private void ApplyCameraShake(Camera cam, Vector3 worldOffset)
        {
            if (cam == null)
            {
                return;
            }

            if (lastShakenCamera != null && lastShakenCamera != cam)
            {
                RestoreCameraShake();
            }

            VfxOrbitCameraRig rig = cam.GetComponent<VfxOrbitCameraRig>();
            if (rig != null)
            {
                if (appliedDirectCameraOffset.sqrMagnitude > 0f && lastShakenCamera != null)
                {
                    lastShakenCamera.transform.position -= appliedDirectCameraOffset;
                    appliedDirectCameraOffset = Vector3.zero;
                }

                lastShakenCamera = cam;
                lastShakenOrbitRig = rig;
                rig.ExternalShakeOffset = worldOffset;
                return;
            }

            if (lastShakenCamera == cam && appliedDirectCameraOffset.sqrMagnitude > 0f)
            {
                cam.transform.position -= appliedDirectCameraOffset;
            }

            cam.transform.position += worldOffset;
            lastShakenCamera = cam;
            lastShakenOrbitRig = null;
            appliedDirectCameraOffset = worldOffset;
        }

        private void RestoreCameraShake()
        {
            if (lastShakenOrbitRig != null)
            {
                lastShakenOrbitRig.ExternalShakeOffset = Vector3.zero;
                lastShakenOrbitRig = null;
            }

            if (lastShakenCamera != null && appliedDirectCameraOffset.sqrMagnitude > 0f)
            {
                lastShakenCamera.transform.position -= appliedDirectCameraOffset;
            }

            appliedDirectCameraOffset = Vector3.zero;
            lastShakenCamera = null;
            currentShakeOffset = Vector3.zero;
        }

        private void ClearRuntimeOutputs()
        {
            DeactivateVolumeOverrides();
            RestoreCameraShake();
            DisableManagedLight();
        }

        private void DeactivateVolumeOverrides()
        {
            currentVolumeWeight = 0f;

            if (bloomOverride != null)
            {
                bloomOverride.active = false;
                bloomOverride.intensity.overrideState = false;
                bloomOverride.threshold.overrideState = false;
            }

            if (chromaticOverride != null)
            {
                chromaticOverride.active = false;
                chromaticOverride.intensity.overrideState = false;
            }

            if (vignetteOverride != null)
            {
                vignetteOverride.active = false;
                vignetteOverride.intensity.overrideState = false;
            }

            if (lensDistortionOverride != null)
            {
                lensDistortionOverride.active = false;
                lensDistortionOverride.intensity.overrideState = false;
            }

            if (runtimeVolume != null)
            {
                runtimeVolume.weight = 0f;
                runtimeVolume.enabled = false;
            }

            if (runtimeVolumeObject != null && runtimeVolumeObject.activeSelf)
            {
                runtimeVolumeObject.SetActive(false);
            }
        }

        private void DisableManagedLight()
        {
            currentLightIntensity = 0f;

            Light activeLight = externalPointLight != null ? externalPointLight : ownedPointLight;
            if (activeLight != null)
            {
                activeLight.intensity = 0f;
                activeLight.enabled = false;
            }

            if (ownedLightObject != null && ownedLightObject.activeSelf)
            {
                ownedLightObject.SetActive(false);
            }
        }

        private void CaptureSceneBaseline()
        {
            baselineCaptured = true;
            sceneBloomBaseIntensity = fallbackBloomBaseIntensity;
            sceneBloomBaseThreshold = fallbackBloomBaseThreshold;
            sceneVignetteBaseIntensity = fallbackVignetteBaseIntensity;

            if (!inheritSceneBaseline)
            {
                return;
            }

            Volume[] sceneVolumes = FindObjectsByType<Volume>(FindObjectsSortMode.None);
            float bestBloomPriority = float.NegativeInfinity;
            float bestVignettePriority = float.NegativeInfinity;

            for (int i = 0; i < sceneVolumes.Length; i++)
            {
                Volume vol = sceneVolumes[i];
                if (vol == null || vol == runtimeVolume || !vol.isActiveAndEnabled || !vol.isGlobal || vol.weight <= 0.001f)
                {
                    continue;
                }

                if (vol.priority >= volumePriority)
                {
                    continue;
                }

                VolumeProfile prof = vol.sharedProfile;
                if (prof == null)
                {
                    continue;
                }

                if (vol.priority >= bestBloomPriority && prof.TryGet(out Bloom sceneBloom) && sceneBloom.active)
                {
                    bestBloomPriority = vol.priority;
                    if (sceneBloom.intensity.overrideState)
                    {
                        sceneBloomBaseIntensity = sceneBloom.intensity.value;
                    }
                    if (sceneBloom.threshold.overrideState)
                    {
                        sceneBloomBaseThreshold = sceneBloom.threshold.value;
                    }
                }

                if (vol.priority >= bestVignettePriority && prof.TryGet(out Vignette sceneVignette) && sceneVignette.active)
                {
                    bestVignettePriority = vol.priority;
                    if (sceneVignette.intensity.overrideState)
                    {
                        sceneVignetteBaseIntensity = sceneVignette.intensity.value;
                    }
                }
            }
        }

        private bool EnsureRuntimeVolumeResources()
        {
            if (runtimeVolumeObject != null && runtimeVolume != null && runtimeProfile != null)
            {
                return true;
            }

            DestroyRuntimeVolumeResources();

            runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            runtimeProfile.name = "VfxPostProcessImpulseProfile (Runtime)";
            runtimeProfile.hideFlags = HideFlags.DontSave;

            bloomOverride = runtimeProfile.Add<Bloom>(false);
            bloomOverride.hideFlags = HideFlags.DontSave;
            bloomOverride.active = false;

            chromaticOverride = runtimeProfile.Add<ChromaticAberration>(false);
            chromaticOverride.hideFlags = HideFlags.DontSave;
            chromaticOverride.active = false;

            vignetteOverride = runtimeProfile.Add<Vignette>(false);
            vignetteOverride.hideFlags = HideFlags.DontSave;
            vignetteOverride.active = false;

            lensDistortionOverride = runtimeProfile.Add<LensDistortion>(false);
            lensDistortionOverride.hideFlags = HideFlags.DontSave;
            lensDistortionOverride.active = false;

            // Create inactive first so priority=120 & sharedProfile are set BEFORE Volume.OnEnable registers with VolumeManager.
            runtimeVolumeObject = new GameObject("VfxPostProcessImpulseVolume")
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            runtimeVolumeObject.SetActive(false);

            runtimeVolume = runtimeVolumeObject.AddComponent<Volume>();
            runtimeVolume.isGlobal = true;
            runtimeVolume.priority = volumePriority;
            runtimeVolume.blendDistance = 0f;
            runtimeVolume.weight = 0f;
            runtimeVolume.sharedProfile = runtimeProfile;
            runtimeVolume.enabled = false;

            return true;
        }

        private void DestroyRuntimeVolumeResources()
        {
            if (runtimeVolume != null)
            {
                runtimeVolume.enabled = false;
                runtimeVolume.sharedProfile = null;
                runtimeVolume = null;
            }

            if (runtimeVolumeObject != null)
            {
                DestroyUnityObject(runtimeVolumeObject);
                runtimeVolumeObject = null;
            }

            if (runtimeProfile != null)
            {
                if (runtimeProfile.components != null)
                {
                    for (int i = 0; i < runtimeProfile.components.Count; i++)
                    {
                        VolumeComponent comp = runtimeProfile.components[i];
                        if (comp != null)
                        {
                            DestroyUnityObject(comp);
                        }
                    }
                    runtimeProfile.components.Clear();
                }

                DestroyUnityObject(runtimeProfile);
                runtimeProfile = null;
            }

            bloomOverride = null;
            chromaticOverride = null;
            vignetteOverride = null;
            lensDistortionOverride = null;
            currentVolumeWeight = 0f;
        }

        private Light EnsurePointLight()
        {
            if (externalPointLight != null)
            {
                return externalPointLight;
            }

            if (ownedPointLight != null)
            {
                return ownedPointLight;
            }

            ownedLightObject = new GameObject("VfxBlastDynamicPointLight")
            {
                hideFlags = HideFlags.DontSave
            };
            ownedLightObject.transform.SetParent(transform, false);
            ownedLightObject.transform.localPosition = lightLocalOffset;

            ownedPointLight = ownedLightObject.AddComponent<Light>();
            ownedPointLight.type = LightType.Point;
            ownedPointLight.color = blastLightColor;
            ownedPointLight.intensity = 0f;
            ownedPointLight.range = lightRange;
            ownedPointLight.shadows = LightShadows.None;
            ownedPointLight.renderMode = LightRenderMode.ForcePixel;
            ownedPointLight.enabled = false;

            return ownedPointLight;
        }

        private void DestroyOwnedPointLight()
        {
            if (externalPointLight != null)
            {
                externalPointLight.intensity = 0f;
                externalPointLight.enabled = false;
            }

            if (ownedLightObject != null)
            {
                DestroyUnityObject(ownedLightObject);
                ownedLightObject = null;
            }

            ownedPointLight = null;
            currentLightIntensity = 0f;
        }

        private Camera ResolveTargetCamera()
        {
            if (overrideCamera != null)
            {
                return overrideCamera;
            }

            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                return mainCam;
            }

            return FindFirstObjectByType<Camera>();
        }

        private void EnsureCurvesInitialized()
        {
            if (bloomIntensityCurve == null || bloomIntensityCurve.length == 0)
            {
                bloomIntensityCurve = CreateDefaultBloomIntensityCurve();
            }
            if (bloomThresholdDeltaCurve == null || bloomThresholdDeltaCurve.length == 0)
            {
                bloomThresholdDeltaCurve = CreateDefaultBloomThresholdDeltaCurve();
            }
            if (chromaticAberrationCurve == null || chromaticAberrationCurve.length == 0)
            {
                chromaticAberrationCurve = CreateDefaultChromaticAberrationCurve();
            }
            if (vignetteIntensityCurve == null || vignetteIntensityCurve.length == 0)
            {
                vignetteIntensityCurve = CreateDefaultVignetteIntensityCurve();
            }
            if (lensDistortionCurve == null || lensDistortionCurve.length == 0)
            {
                lensDistortionCurve = CreateDefaultLensDistortionCurve();
            }
            if (lightIntensityCurve == null || lightIntensityCurve.length == 0)
            {
                lightIntensityCurve = CreateDefaultLightIntensityCurve();
            }
        }

        private static float EvaluateCurveClamped(AnimationCurve curve, float time)
        {
            if (curve == null || curve.length == 0)
            {
                return 0f;
            }

            float firstTime = curve[0].time;
            float lastTime = curve[curve.length - 1].time;
            if (time < firstTime || time > lastTime)
            {
                return 0f;
            }

            return curve.Evaluate(time);
        }

        private static void DestroyUnityObject(UnityEngine.Object obj)
        {
            if (obj == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }
        }

        private static AnimationCurve CreateDefaultBloomIntensityCurve()
        {
            return new AnimationCurve(
                new Keyframe(0.00f, 0.00f, 0.0f, 18.0f),
                new Keyframe(0.06f, 0.65f, 0.0f, -2.2f),
                new Keyframe(0.16f, 0.24f, -2.4f, -1.8f),
                new Keyframe(0.30f, 0.00f, -0.5f, 0.0f));
        }

        private static AnimationCurve CreateDefaultBloomThresholdDeltaCurve()
        {
            return new AnimationCurve(
                new Keyframe(0.00f,  0.00f, 0.0f, -6.0f),
                new Keyframe(0.06f, -0.22f, 0.0f,  0.8f),
                new Keyframe(0.30f,  0.00f, 0.2f,  0.0f));
        }

        private static AnimationCurve CreateDefaultChromaticAberrationCurve()
        {
            return new AnimationCurve(
                new Keyframe(0.00f, 0.00f, 0.0f, 8.0f),
                new Keyframe(0.05f, 0.24f, 0.0f, -2.0f),
                new Keyframe(0.18f, 0.00f, -0.4f, 0.0f));
        }

        private static AnimationCurve CreateDefaultVignetteIntensityCurve()
        {
            return new AnimationCurve(
                new Keyframe(0.00f, 0.00f, 0.0f, 3.6f),
                new Keyframe(0.07f, 0.14f, 0.0f, -0.55f),
                new Keyframe(0.35f, 0.00f, -0.15f, 0.0f));
        }

        private static AnimationCurve CreateDefaultLensDistortionCurve()
        {
            return new AnimationCurve(
                new Keyframe(0.00f,  0.00f, 0.0f, -3.5f),
                new Keyframe(0.06f, -0.12f, 0.0f,  0.9f),
                new Keyframe(0.22f,  0.00f, 0.15f, 0.0f));
        }

        private static AnimationCurve CreateDefaultLightIntensityCurve()
        {
            // Normalized [0..1] over lightDuration (1.35s):
            // 0.00..0.05 (~0.06s): explosive detonation peak (1.0)
            // 0.05..0.32 (~0.43s): intense roaring combustion (1.0 -> 0.34)
            // 0.32..1.00 (~1.35s): slow warm ember glow cooling to 0.0
            return new AnimationCurve(
                new Keyframe(0.00f, 0.35f, 0.0f, 18.0f),
                new Keyframe(0.05f, 1.00f, 0.0f, -2.5f),
                new Keyframe(0.18f, 0.62f, -2.6f, -2.1f),
                new Keyframe(0.38f, 0.28f, -1.1f, -0.75f),
                new Keyframe(0.72f, 0.08f, -0.35f, -0.28f),
                new Keyframe(1.00f, 0.00f, -0.12f, 0.0f));
        }
    }
}
