using System;
using Local.VfxCore.Runtime.Gallery;
using UnityEngine;
using UnityEngine.Rendering;

namespace Local.VfxCore.Runtime.Impact
{
    /// <summary>
    /// Stylized 1~2 frame impact flash aesthetic presets for burst/finisher VFX.
    /// </summary>
    public enum VfxImpactStyle
    {
        /// <summary>
        /// High-contrast 2-beat monochrome anime hit-stop flash (brief dark negative snap -> crisp white radial burst).
        /// </summary>
        InvertedMonoFlash = 0,

        /// <summary>
        /// Sumi-e / Guofeng rice-paper negative-space flash with calligraphic ink-wash corner streaks.
        /// </summary>
        WhiteInkFlash = 1,

        /// <summary>
        /// Cyberpunk/sci-fi RGB chromatic split radial flash with electric cyan &amp; magenta edge fringes.
        /// </summary>
        ChromaticTintFlash = 2
    }

    /// <summary>
    /// Rendering backend for the fullscreen impact overlay.
    /// </summary>
    public enum VfxImpactOverlayMode
    {
        /// <summary>
        /// Renders a lightweight camera-space fullscreen quad directly in front of the active camera
        /// (works in both PlayMode and headless CLI Camera.Render captures), falling back to OnGUI only if no shader is available.
        /// </summary>
        CameraSpaceQuad = 0,

        /// <summary>
        /// Renders via OnGUI fullscreen texture pass (PlayMode Game View only; not captured by headless Camera.Render).
        /// </summary>
        OnGuiOverlay = 1,

        /// <summary>
        /// Uses CameraSpaceQuad when a camera is bound, and mirrors to OnGUI if the quad cannot be created.
        /// </summary>
        DualTrackFallback = 2
    }

    /// <summary>
    /// Zero-dependency, URP 17 compatible modern action-VFX Impact Frame driver.
    /// Triggers a restrained 1~2 frame stylized fullscreen impact flash (radial speed-lines / ink / chromatic split)
    /// and optional deterministic camera micro-shake at the exact hit/explosion timestamp.
    /// Implements <see cref="IVfxReplayable"/> for automatic gallery replay synchronization and exposes
    /// <see cref="StepSimulation(float)"/> for exact headless CLI frame-capture reproduction.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VfxImpactFrameDriver : MonoBehaviour, IVfxReplayable
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");

        private const int ImpactTextureSize = 256;

        [Header("Impact Timing")]
        [Tooltip("Seconds after VFX start/replay before the impact frame triggers (e.g. 0.06s slash hit, 0.45s meteor impact).")]
        [SerializeField, Min(0f)] private float triggerDelay = 0.06f;

        [Tooltip("Duration of the 1~2 frame impact flash in seconds (recommended 0.05s ~ 0.09s).")]
        [SerializeField, Range(0.016f, 0.25f)] private float flashDuration = 0.07f;

        [Header("Impact Visual Style")]
        [Tooltip("Stylized impact frame visual preset.")]
        [SerializeField] private VfxImpactStyle style = VfxImpactStyle.InvertedMonoFlash;

        [Tooltip("Overall opacity/strength multiplier (0..1). Keep restrained to avoid harsh eye fatigue.")]
        [SerializeField, Range(0f, 1f)] private float flashIntensity = 0.72f;

        [Tooltip("Primary fringe color used by ChromaticTintFlash.")]
        [SerializeField] private Color chromaticTintA = new Color(0.08f, 0.92f, 1.0f, 1.0f);

        [Tooltip("Secondary fringe color used by ChromaticTintFlash.")]
        [SerializeField] private Color chromaticTintB = new Color(1.0f, 0.14f, 0.58f, 1.0f);

        [Header("Camera Micro-Shake")]
        [Tooltip("Peak world-space micro-shake displacement applied to the active camera (0 disables shake).")]
        [SerializeField, Min(0f)] private float shakeAmplitude = 0.08f;

        [Tooltip("Duration of the damped camera micro-shake in seconds.")]
        [SerializeField, Min(0f)] private float shakeDuration = 0.14f;

        [Header("Playback & Rendering")]
        [Tooltip("Automatically advance the impact timer in Update() after OnEnable / OnVfxReplay.")]
        [SerializeField] private bool playOnEnable = true;

        [Tooltip("Master gate controlling whether this driver renders fullscreen flash and camera shake. VfxGalleryController toggles this so Grid overview stays calm while Focus mode triggers full impact.")]
        [SerializeField] private bool allowScreenEffects = true;

        [Tooltip("Fullscreen overlay rendering mode. CameraSpaceQuad works in both PlayMode and headless CLI Camera.Render captures.")]
        [SerializeField] private VfxImpactOverlayMode overlayMode = VfxImpactOverlayMode.CameraSpaceQuad;

        // Runtime simulation state
        private float elapsedTime;
        private bool isRunning;
        private bool isPaused;
        private bool isManuallyStepped;

        // Evaluated frame output
        private float currentFlashAlpha;
        private Color currentOverlayColor = Color.clear;
        private Texture2D currentOverlayTexture;
        private Vector3 currentShakeOffset;

        // Camera & shake bookkeeping
        private Camera overrideCamera;
        private Camera lastShakenCamera;
        private VfxOrbitCameraRig lastShakenOrbitRig;
        private Vector3 appliedDirectCameraOffset;

        // Owned camera-space overlay quad resources
        private GameObject overlayQuadObject;
        private Mesh overlayQuadMesh;
        private MeshRenderer overlayQuadRenderer;
        private Material overlayQuadMaterial;
        private bool overlayQuadUsesUrpUnlit;
        private bool overlayQuadCreationFailed;

        // Owned procedural impact textures (1..4 small 256x256 textures, created lazily on demand)
        private Texture2D texMonoDark;
        private Texture2D texMonoLight;
        private Texture2D texWhiteInk;
        private Texture2D texChromatic;
        private Color cachedChromaticA;
        private Color cachedChromaticB;

        public float TriggerDelay
        {
            get => triggerDelay;
            set => triggerDelay = Mathf.Max(0f, value);
        }

        public float FlashDuration
        {
            get => flashDuration;
            set => flashDuration = Mathf.Clamp(value, 0.016f, 0.25f);
        }

        public VfxImpactStyle Style
        {
            get => style;
            set => style = value;
        }

        public float FlashIntensity
        {
            get => flashIntensity;
            set => flashIntensity = Mathf.Clamp01(value);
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

        public VfxImpactOverlayMode OverlayMode
        {
            get => overlayMode;
            set
            {
                overlayMode = value;
                if (overlayMode == VfxImpactOverlayMode.OnGuiOverlay)
                {
                    SetOverlayQuadVisible(false);
                }
            }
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
                    ClearActiveVisualsAndShake();
                }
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
        public bool IsFlashActive => currentFlashAlpha > 0.001f;
        public bool IsShakeActive => currentShakeOffset.sqrMagnitude > 0.0000001f;
        public float CurrentFlashAlpha => currentFlashAlpha;
        public Vector3 CurrentShakeOffset => currentShakeOffset;

        /// <summary>
        /// Programmatically configures all core impact frame parameters in one call.
        /// </summary>
        public void Configure(
            float delay,
            float duration,
            VfxImpactStyle impactStyle,
            float intensity = 0.72f,
            float shakeAmp = 0.08f,
            float shakeDur = 0.14f)
        {
            triggerDelay = Mathf.Max(0f, delay);
            flashDuration = Mathf.Clamp(duration, 0.016f, 0.25f);
            style = impactStyle;
            flashIntensity = Mathf.Clamp01(intensity);
            shakeAmplitude = Mathf.Max(0f, shakeAmp);
            shakeDuration = Mathf.Max(0f, shakeDur);
        }

        private void OnEnable()
        {
            isManuallyStepped = false;
            elapsedTime = 0f;
            isRunning = playOnEnable;
            ClearActiveVisualsAndShake();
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
            if (isManuallyStepped)
            {
                // Keep camera-space overlay aligned if the camera moved between StepSimulation calls.
                if (IsFlashActive && ShouldUseCameraSpaceQuad())
                {
                    Camera cam = ResolveTargetCamera();
                    if (cam != null)
                    {
                        UpdateCameraSpaceQuad(cam, currentOverlayTexture, currentOverlayColor);
                    }
                }
                return;
            }

            if (!isRunning)
            {
                return;
            }

            EvaluateAtElapsedTime(elapsedTime, ResolveTargetCamera());
        }

        private void OnDisable()
        {
            ClearActiveVisualsAndShake();
        }

        private void OnDestroy()
        {
            ClearActiveVisualsAndShake();
            DestroyOverlayQuadResources();
            DestroyProceduralTextures();
        }

        private void OnGUI()
        {
            if (!allowScreenEffects || !IsFlashActive || currentOverlayTexture == null)
            {
                return;
            }

            bool drawGui = overlayMode == VfxImpactOverlayMode.OnGuiOverlay
                || (overlayMode == VfxImpactOverlayMode.DualTrackFallback && (!ShouldUseCameraSpaceQuad() || overlayQuadCreationFailed || overlayQuadRenderer == null || !overlayQuadRenderer.enabled))
                || (overlayMode == VfxImpactOverlayMode.CameraSpaceQuad && overlayQuadCreationFailed);

            if (!drawGui)
            {
                return;
            }

            if (Event.current == null || Event.current.type != EventType.Repaint)
            {
                return;
            }

            Color prevColor = GUI.color;
            GUI.color = currentOverlayColor;
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), currentOverlayTexture, ScaleMode.StretchToFill, true);
            GUI.color = prevColor;
        }

        /// <summary>
        /// <see cref="IVfxReplayable.OnVfxReplay"/> hook invoked by <see cref="VfxLoopDriver"/>
        /// whenever a burst effect restarts or loops in the gallery.
        /// </summary>
        public void OnVfxReplay()
        {
            ResetImpact();
            isRunning = true;
        }

        /// <summary>
        /// <see cref="IVfxReplayable.OnVfxPausedChanged"/> hook invoked by <see cref="VfxLoopDriver"/>.
        /// </summary>
        public void OnVfxPausedChanged(bool paused)
        {
            isPaused = paused;
        }

        /// <summary>
        /// Resets the impact timer, hides any active flash quad, and restores camera shake cleanly.
        /// </summary>
        public void ResetImpact()
        {
            elapsedTime = 0f;
            isManuallyStepped = false;
            ClearActiveVisualsAndShake();
        }

        /// <summary>
        /// Immediately jumps the timer to <see cref="TriggerDelay"/> so the impact frame fires now.
        /// </summary>
        public void TriggerNow()
        {
            isManuallyStepped = false;
            isRunning = true;
            elapsedTime = triggerDelay;
            EvaluateAtElapsedTime(elapsedTime, ResolveTargetCamera());
        }

        /// <summary>
        /// Deterministic simulation step for headless CLI frame capture pipelines (e.g. u6_cli).
        /// Evaluates the exact impact flash frame and camera micro-shake at <paramref name="simulatedElapsedTime"/>
        /// seconds from VFX start and updates the camera-space quad immediately before Camera.Render().
        /// </summary>
        public void StepSimulation(float simulatedElapsedTime)
        {
            StepSimulation(simulatedElapsedTime, null);
        }

        /// <summary>
        /// Deterministic simulation step with an explicit capture <see cref="Camera"/> override.
        /// </summary>
        public void StepSimulation(float simulatedElapsedTime, Camera targetCamera)
        {
            if (targetCamera != null)
            {
                OverrideCamera = targetCamera;
            }

            isManuallyStepped = true;
            isRunning = true;
            elapsedTime = Mathf.Max(0f, simulatedElapsedTime);

            EvaluateAtElapsedTime(elapsedTime, ResolveTargetCamera());
        }

        private void EvaluateAtElapsedTime(float timeSec, Camera targetCam)
        {
            if (!allowScreenEffects)
            {
                ClearActiveVisualsAndShake();
                return;
            }

            float sinceTrigger = timeSec - triggerDelay;

            // 1. Evaluate deterministic camera micro-shake FIRST so the camera-space flash quad
            //    locks squarely onto the post-shake camera frustum with zero corner drift.
            if (shakeAmplitude > 0.0001f && shakeDuration > 0.001f && sinceTrigger >= 0f && sinceTrigger <= shakeDuration && targetCam != null)
            {
                Vector3 offset = ComputeDeterministicShakeOffset(sinceTrigger, shakeDuration, shakeAmplitude, targetCam);
                currentShakeOffset = offset;
                ApplyCameraShake(targetCam, offset);
            }
            else
            {
                currentShakeOffset = Vector3.zero;
                RestoreCameraShake();
            }

            // 2. Evaluate 1~2 frame impact flash after camera pose is finalized
            if (flashIntensity > 0.001f && flashDuration > 0.001f && sinceTrigger >= 0f && sinceTrigger <= flashDuration)
            {
                float u = Mathf.Clamp01(sinceTrigger / flashDuration);
                EvaluateFlashVisual(u, out Texture2D tex, out Color tint, out float alpha);

                currentOverlayTexture = tex;
                currentFlashAlpha = alpha;
                currentOverlayColor = new Color(tint.r, tint.g, tint.b, alpha);

                if (ShouldUseCameraSpaceQuad() && targetCam != null)
                {
                    UpdateCameraSpaceQuad(targetCam, currentOverlayTexture, currentOverlayColor);
                }
                else
                {
                    SetOverlayQuadVisible(false);
                }
            }
            else
            {
                currentFlashAlpha = 0f;
                currentOverlayColor = Color.clear;
                currentOverlayTexture = null;
                SetOverlayQuadVisible(false);
            }
        }

        private void EvaluateFlashVisual(float normalizedTime, out Texture2D texture, out Color tint, out float alpha)
        {
            float clampedIntensity = Mathf.Clamp01(flashIntensity);

            switch (style)
            {
                case VfxImpactStyle.WhiteInkFlash:
                {
                    texture = GetOrCreateWhiteInkTexture();
                    // Razor-sharp manga/guofeng impact snap: full punch on peak frame (t=0.09s), crisp fast release
                    float envelope = normalizedTime < 0.38f
                        ? 1.0f
                        : Mathf.Pow(1.0f - (normalizedTime - 0.38f) / 0.62f, 1.45f);
                    tint = Color.white;
                    alpha = Mathf.Clamp01(envelope * Mathf.Min(1.0f, clampedIntensity * 1.18f));
                    return;
                }

                case VfxImpactStyle.ChromaticTintFlash:
                {
                    texture = GetOrCreateChromaticTexture();
                    float envelope = normalizedTime < 0.28f
                        ? 1.0f
                        : Mathf.Pow(1.0f - (normalizedTime - 0.28f) / 0.72f, 1.25f);
                    tint = Color.white;
                    alpha = Mathf.Clamp01(envelope * clampedIntensity * 0.82f);
                    return;
                }

                case VfxImpactStyle.InvertedMonoFlash:
                default:
                {
                    // Classic 2-beat impact frame:
                    // Beat 1 (0.00 .. 0.44): High-contrast dark negative snap with sharp white speed-lines
                    // Beat 2 (0.44 .. 1.00): Crisp chalk-white flash with ink-black radial speed-lines decaying cleanly
                    if (normalizedTime < 0.44f)
                    {
                        texture = GetOrCreateMonoDarkTexture();
                        tint = Color.white;
                        alpha = Mathf.Clamp01(clampedIntensity * 0.86f);
                    }
                    else
                    {
                        texture = GetOrCreateMonoLightTexture();
                        float beatT = (normalizedTime - 0.44f) / 0.56f;
                        float decay = Mathf.Pow(1.0f - Mathf.Clamp01(beatT), 1.3f);
                        tint = Color.white;
                        alpha = Mathf.Clamp01(decay * clampedIntensity * 0.82f);
                    }
                    return;
                }
            }
        }

        private static Vector3 ComputeDeterministicShakeOffset(float shakeElapsed, float duration, float amplitude, Camera cam)
        {
            float t = Mathf.Clamp01(shakeElapsed / Mathf.Max(0.001f, duration));
            float damping = (1.0f - t) * (1.0f - t);

            // High-frequency orthogonal punch waves (deterministic across PlayMode & CLI StepSimulation)
            float waveX = Mathf.Sin(shakeElapsed * 92.0f) * 0.75f + Mathf.Cos(shakeElapsed * 157.0f) * 0.25f;
            float waveY = Mathf.Cos(shakeElapsed * 108.0f) * 0.72f + Mathf.Sin(shakeElapsed * 179.0f) * 0.28f;
            float waveZ = Mathf.Sin(shakeElapsed * 74.0f) * 0.20f;

            Transform camT = cam.transform;
            return (camT.right * waveX + camT.up * waveY + camT.forward * waveZ) * (amplitude * damping);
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
                // Non-destructive handoff to VfxOrbitCameraRig so orbit state never drifts.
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

            // Direct camera shake for standalone scenes or headless CLI capture cameras:
            // remove previous frame's offset before adding the new deterministic offset.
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
        }

        private void ClearActiveVisualsAndShake()
        {
            currentFlashAlpha = 0f;
            currentOverlayColor = Color.clear;
            currentOverlayTexture = null;
            currentShakeOffset = Vector3.zero;
            SetOverlayQuadVisible(false);
            RestoreCameraShake();
        }

        private bool ShouldUseCameraSpaceQuad()
        {
            return overlayMode == VfxImpactOverlayMode.CameraSpaceQuad
                || overlayMode == VfxImpactOverlayMode.DualTrackFallback;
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

        private void UpdateCameraSpaceQuad(Camera cam, Texture2D texture, Color color)
        {
            if (cam == null || texture == null || color.a <= 0.001f)
            {
                SetOverlayQuadVisible(false);
                return;
            }

            if (!EnsureOverlayQuadResources())
            {
                return;
            }

            // Place quad comfortably past nearClipPlane and overscan 16% to cover full frustum seamlessly.
            float minDist = Mathf.Max(cam.nearClipPlane + 0.14f, cam.nearClipPlane * 2.2f);
            float maxDist = Mathf.Max(minDist, cam.farClipPlane * 0.5f);
            float dist = Mathf.Clamp(minDist, 0.12f, maxDist);

            float quadHeight;
            if (cam.orthographic)
            {
                quadHeight = cam.orthographicSize * 2.0f * 1.16f;
            }
            else
            {
                quadHeight = 2.0f * dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.16f;
            }

            float aspect = cam.aspect > 0.05f ? cam.aspect : (16f / 9f);
            float quadWidth = quadHeight * aspect;

            Transform quadT = overlayQuadObject.transform;
            quadT.position = cam.transform.position + cam.transform.forward * dist;
            quadT.rotation = cam.transform.rotation;
            quadT.localScale = new Vector3(quadWidth, quadHeight, 1f);

            if (overlayQuadUsesUrpUnlit)
            {
                if (overlayQuadMaterial.HasProperty(BaseMapId))
                {
                    overlayQuadMaterial.SetTexture(BaseMapId, texture);
                }
                if (overlayQuadMaterial.HasProperty(BaseColorId))
                {
                    overlayQuadMaterial.SetColor(BaseColorId, color);
                }
            }

            if (overlayQuadMaterial.HasProperty(MainTexId))
            {
                overlayQuadMaterial.SetTexture(MainTexId, texture);
            }
            if (overlayQuadMaterial.HasProperty(ColorId))
            {
                overlayQuadMaterial.SetColor(ColorId, color);
            }

            if (!overlayQuadObject.activeSelf)
            {
                overlayQuadObject.SetActive(true);
            }
            overlayQuadRenderer.enabled = true;
        }

        private void SetOverlayQuadVisible(bool visible)
        {
            if (overlayQuadRenderer != null)
            {
                overlayQuadRenderer.enabled = visible;
            }

            if (overlayQuadObject != null && overlayQuadObject.activeSelf != visible)
            {
                overlayQuadObject.SetActive(visible);
            }
        }

        private bool EnsureOverlayQuadResources()
        {
            if (overlayQuadObject != null && overlayQuadRenderer != null && overlayQuadMaterial != null)
            {
                return true;
            }

            if (overlayQuadCreationFailed)
            {
                return false;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            bool isUrpUnlit = shader != null;
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Transparent");
            }

            if (shader == null)
            {
                overlayQuadCreationFailed = true;
                return false;
            }

            overlayQuadUsesUrpUnlit = isUrpUnlit;
            overlayQuadMaterial = new Material(shader)
            {
                name = "VfxImpactFrameOverlayMat",
                hideFlags = HideFlags.DontSave
            };

            if (isUrpUnlit)
            {
                if (overlayQuadMaterial.HasProperty("_Surface"))
                {
                    overlayQuadMaterial.SetFloat("_Surface", 1f);
                }
                if (overlayQuadMaterial.HasProperty("_Blend"))
                {
                    overlayQuadMaterial.SetFloat("_Blend", 0f);
                }
                if (overlayQuadMaterial.HasProperty("_AlphaClip"))
                {
                    overlayQuadMaterial.SetFloat("_AlphaClip", 0f);
                }
                if (overlayQuadMaterial.HasProperty("_SrcBlend"))
                {
                    overlayQuadMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                }
                if (overlayQuadMaterial.HasProperty("_DstBlend"))
                {
                    overlayQuadMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                }
                if (overlayQuadMaterial.HasProperty("_SrcBlendAlpha"))
                {
                    overlayQuadMaterial.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                }
                if (overlayQuadMaterial.HasProperty("_DstBlendAlpha"))
                {
                    overlayQuadMaterial.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                }
                if (overlayQuadMaterial.HasProperty("_ZWrite"))
                {
                    overlayQuadMaterial.SetFloat("_ZWrite", 0f);
                }
                if (overlayQuadMaterial.HasProperty("_Cull"))
                {
                    overlayQuadMaterial.SetFloat("_Cull", (float)CullMode.Off);
                }

                overlayQuadMaterial.SetOverrideTag("RenderType", "Transparent");
                overlayQuadMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }

            overlayQuadMaterial.renderQueue = (int)RenderQueue.Transparent + 500;

            overlayQuadMesh = BuildFullscreenQuadMesh();

            overlayQuadObject = new GameObject("VfxImpactFrameQuad")
            {
                hideFlags = HideFlags.HideAndDontSave
            };

            MeshFilter mf = overlayQuadObject.AddComponent<MeshFilter>();
            mf.sharedMesh = overlayQuadMesh;

            overlayQuadRenderer = overlayQuadObject.AddComponent<MeshRenderer>();
            overlayQuadRenderer.sharedMaterial = overlayQuadMaterial;
            overlayQuadRenderer.shadowCastingMode = ShadowCastingMode.Off;
            overlayQuadRenderer.receiveShadows = false;
            overlayQuadRenderer.lightProbeUsage = LightProbeUsage.Off;
            overlayQuadRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            overlayQuadRenderer.enabled = false;
            overlayQuadObject.SetActive(false);

            return true;
        }

        private static Mesh BuildFullscreenQuadMesh()
        {
            Mesh mesh = new Mesh
            {
                name = "VfxImpactFullscreenQuad",
                hideFlags = HideFlags.DontSave
            };

            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f)
            };

            mesh.normals = new[]
            {
                -Vector3.forward,
                -Vector3.forward,
                -Vector3.forward,
                -Vector3.forward
            };

            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };

            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            return mesh;
        }

        private Texture2D GetOrCreateMonoDarkTexture()
        {
            if (texMonoDark == null)
            {
                texMonoDark = BuildInvertedMonoTexture(darkBeat: true);
            }

            return texMonoDark;
        }

        private Texture2D GetOrCreateMonoLightTexture()
        {
            if (texMonoLight == null)
            {
                texMonoLight = BuildInvertedMonoTexture(darkBeat: false);
            }

            return texMonoLight;
        }

        private Texture2D GetOrCreateWhiteInkTexture()
        {
            if (texWhiteInk == null)
            {
                texWhiteInk = BuildWhiteInkTexture();
            }

            return texWhiteInk;
        }

        private Texture2D GetOrCreateChromaticTexture()
        {
            if (texChromatic == null || cachedChromaticA != chromaticTintA || cachedChromaticB != chromaticTintB)
            {
                DestroyObjectSafe(texChromatic);
                cachedChromaticA = chromaticTintA;
                cachedChromaticB = chromaticTintB;
                texChromatic = BuildChromaticTexture(chromaticTintA, chromaticTintB);
            }

            return texChromatic;
        }

        private static Texture2D BuildInvertedMonoTexture(bool darkBeat)
        {
            int size = ImpactTextureSize;
            Texture2D tex = CreateImpactTexture(darkBeat ? "ImpactMonoDarkTex" : "ImpactMonoLightTex", size);
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float angle = Mathf.Atan2(ny, nx);

                    float rays = SampleRadialSpeedLines(angle, r, rayCount: 44f, seed: darkBeat ? 1.3f : 4.7f);
                    float centerRing = Mathf.Exp(-Mathf.Pow((r - 0.34f) * 6.5f, 2f));
                    float centerFlash = Mathf.Exp(-r * r * 7.5f);
                    float outerMask = Mathf.SmoothStep(0.32f, 1.05f, r);

                    if (darkBeat)
                    {
                        // Deep ink-black frame with razor-sharp white radial speed-lines & shock ring
                        float highlight = Mathf.Clamp01(rays * outerMask * 1.15f + centerRing * 0.72f);
                        float lum = Mathf.Lerp(0.03f, 0.98f, highlight);
                        float alpha = Mathf.Clamp01(0.68f + outerMask * 0.28f + highlight * 0.16f - centerFlash * 0.26f);
                        pixels[y * size + x] = new Color(lum, lum, lum, alpha);
                    }
                    else
                    {
                        // Crisp chalk-white burst with sharp dark radial anime speed-lines around perimeter
                        float darkStreaks = Mathf.Clamp01(rays * outerMask * 1.1f);
                        float lum = Mathf.Lerp(0.98f, 0.08f, darkStreaks * 0.88f);
                        float alpha = Mathf.Clamp01(0.55f + centerFlash * 0.38f + outerMask * 0.32f);
                        pixels[y * size + x] = new Color(lum, lum, lum, alpha);
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static float SmoothStep01(float edge0, float edge1, float x)
        {
            float denom = edge1 - edge0;
            if (Mathf.Abs(denom) < 1e-6f) return x >= edge1 ? 1f : 0f;
            float t = Mathf.Clamp01((x - edge0) / denom);
            return t * t * (3f - 2f * t);
        }

        private static Texture2D BuildWhiteInkTexture()
        {
            int size = ImpactTextureSize;
            Texture2D tex = CreateImpactTexture("ImpactWhiteInkTex", size);
            Color[] pixels = new Color[size * size];

            // Diagonal slash alignment (-16 deg) to echo hero sumi-e crescent strike
            float slashRad = -16f * Mathf.Deg2Rad;
            float cosS = Mathf.Cos(slashRad);
            float sinS = Mathf.Sin(slashRad);

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float angle = Mathf.Atan2(ny, nx);

                    // 1. Razor-sharp manga/guofeng radial speed-lines (100% transparent open mid-field, zero gray veil!)
                    float spikeWave = Mathf.Sin(angle * 26f + 0.7f) * 0.55f
                                    + Mathf.Sin(angle * 41f - 1.9f) * 0.30f
                                    + Mathf.Cos(angle * 15f + 2.4f) * 0.15f;
                    float spikeSharp = SmoothStep01(0.28f, 0.72f, spikeWave * 0.5f + 0.5f);

                    float whiteRayWave = Mathf.Sin(angle * 48f + 3.1f) * 0.50f
                                       + Mathf.Cos(angle * 73f - 0.8f) * 0.35f
                                       + Mathf.Sin(angle * 21f + 4.2f) * 0.15f;
                    float whiteRaySharp = SmoothStep01(0.54f, 0.84f, whiteRayWave * 0.5f + 0.5f);

                    // Bold calligraphic ink blade spikes stabbing inward from screen perimeter (fierce in Daylight!)
                    float spikeStartR = Mathf.Lerp(1.06f, 0.42f, spikeSharp);
                    float inkSpikeMask = SmoothStep01(spikeStartR, spikeStartR + 0.08f, r) * (0.45f + 0.55f * spikeSharp);
                    float outerInkFrame = SmoothStep01(1.02f, 1.32f, r);
                    float inkMask = Mathf.Clamp01(Mathf.Max(inkSpikeMask, outerInkFrame * 0.96f));

                    // High-contrast pure-white radial speed-lines slashing inward (blazing crisp in Darkroom!)
                    float whiteRayStartR = Mathf.Lerp(1.02f, 0.36f, whiteRaySharp);
                    float whiteRayMask = SmoothStep01(whiteRayStartR, whiteRayStartR + 0.06f, r) * whiteRaySharp;

                    // 2. Center high-contrast diagonal slash fissure + sharp cross starburst
                    float sx = nx * cosS - ny * sinS;
                    float sy = nx * sinS + ny * cosS;

                    // Long razor-sharp diagonal cut across the strike focal center
                    float slashLenMask = Mathf.Exp(-sx * sx * 1.15f);
                    float slashHalfThick = 0.010f + 0.042f * Mathf.Exp(-sx * sx * 4.2f);
                    float diagCore = (1.0f - SmoothStep01(slashHalfThick * 0.30f, slashHalfThick, Mathf.Abs(sy))) * slashLenMask;
                    float diagInkBorder = (1.0f - SmoothStep01(slashHalfThick * 0.90f, slashHalfThick * 2.60f, Mathf.Abs(sy)))
                                        * slashLenMask * (1.0f - diagCore);

                    // Crisp orthogonal glint spike + tight center star flash
                    float crossLenMask = Mathf.Exp(-sy * sy * 5.2f);
                    float crossThick = 0.008f + 0.026f * Mathf.Exp(-sy * sy * 11f);
                    float crossCore = (1.0f - SmoothStep01(crossThick * 0.25f, crossThick, Mathf.Abs(sx))) * crossLenMask;
                    float centerStar = Mathf.Exp(-r * r * 38f);

                    float whiteFlashMask = Mathf.Clamp01(Mathf.Max(
                        Mathf.Max(diagCore, crossCore * 0.95f),
                        Mathf.Max(centerStar * 0.98f, whiteRayMask * 0.96f)));

                    // Crisp cinnabar glint tucked along the edge of the center diagonal slash
                    float cinnabarGlint = diagInkBorder * Mathf.Exp(-sx * sx * 2.8f) * 0.78f;

                    // Compose strictly crisp high-contrast black ink + pure white slash (0 alpha in clean open space!)
                    float totalInk = Mathf.Clamp01(Mathf.Max(inkMask, diagInkBorder * 0.92f));
                    float outAlpha = Mathf.Clamp01(Mathf.Max(whiteFlashMask, totalInk));

                    Color inkCol = new Color(0.012f, 0.015f, 0.022f, 1.0f);
                    Color pureWhite = new Color(1.00f, 0.99f, 0.97f, 1.0f);
                    Color cinnabarCol = new Color(1.00f, 0.18f, 0.05f, 1.0f);

                    Color rgb = Color.Lerp(inkCol, cinnabarCol, cinnabarGlint);
                    float whitePriority = Mathf.Clamp01(whiteFlashMask / Mathf.Max(0.001f, outAlpha));
                    rgb = Color.Lerp(rgb, pureWhite, SmoothStep01(0.22f, 0.65f, whitePriority));

                    pixels[y * size + x] = new Color(rgb.r, rgb.g, rgb.b, outAlpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D BuildChromaticTexture(Color tintA, Color tintB)
        {
            int size = ImpactTextureSize;
            Texture2D tex = CreateImpactTexture("ImpactChromaticTex", size);
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                float scanline = 0.94f + 0.06f * Mathf.Sin(y * 1.15f);

                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float angle = Mathf.Atan2(ny, nx);

                    // Offset radial samples left/right for crisp RGB chromatic fringe
                    float rLeft = Mathf.Sqrt((nx + 0.07f) * (nx + 0.07f) + ny * ny);
                    float rRight = Mathf.Sqrt((nx - 0.07f) * (nx - 0.07f) + ny * ny);

                    float raysA = SampleRadialSpeedLines(angle + 0.04f, rLeft, rayCount: 38f, seed: 3.3f);
                    float raysB = SampleRadialSpeedLines(angle - 0.04f, rRight, rayCount: 38f, seed: 3.3f);

                    float outerA = Mathf.SmoothStep(0.30f, 1.12f, rLeft);
                    float outerB = Mathf.SmoothStep(0.30f, 1.12f, rRight);
                    float coreFlash = Mathf.Exp(-r * r * 5.0f);

                    float weightA = Mathf.Clamp01(outerA * (0.35f + raysA * 0.95f));
                    float weightB = Mathf.Clamp01(outerB * (0.35f + raysB * 0.95f));

                    Color col = tintA * weightA + tintB * weightB + new Color(0.95f, 0.98f, 1.0f, 1.0f) * (coreFlash * 0.95f);
                    col.r = Mathf.Clamp01(col.r * scanline);
                    col.g = Mathf.Clamp01(col.g * scanline);
                    col.b = Mathf.Clamp01(col.b * scanline);

                    float alpha = Mathf.Clamp01(Mathf.Max(coreFlash * 0.85f, Mathf.Max(weightA, weightB) * 0.88f));
                    pixels[y * size + x] = new Color(col.r, col.g, col.b, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static float SampleRadialSpeedLines(float angle, float radius, float rayCount, float seed)
        {
            float a = angle * rayCount;
            float wave1 = Mathf.Sin(a + seed);
            float wave2 = Mathf.Sin(a * 1.73f - seed * 2.1f + radius * 1.4f);
            float wave3 = Mathf.Cos(a * 0.53f + seed * 3.7f);
            float combined = (wave1 * 0.5f + wave2 * 0.35f + wave3 * 0.15f) * 0.5f + 0.5f;
            return Mathf.SmoothStep(0.62f, 0.92f, combined);
        }

        private static Texture2D CreateImpactTexture(string texName, int size)
        {
            return new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = texName,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
        }

        private void DestroyOverlayQuadResources()
        {
            DestroyObjectSafe(overlayQuadObject);
            DestroyObjectSafe(overlayQuadMaterial);
            DestroyObjectSafe(overlayQuadMesh);
            overlayQuadObject = null;
            overlayQuadRenderer = null;
            overlayQuadMaterial = null;
            overlayQuadMesh = null;
            overlayQuadCreationFailed = false;
        }

        private void DestroyProceduralTextures()
        {
            DestroyObjectSafe(texMonoDark);
            DestroyObjectSafe(texMonoLight);
            DestroyObjectSafe(texWhiteInk);
            DestroyObjectSafe(texChromatic);
            texMonoDark = null;
            texMonoLight = null;
            texWhiteInk = null;
            texChromatic = null;
        }

        private static void DestroyObjectSafe(UnityEngine.Object obj)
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
    }
}
