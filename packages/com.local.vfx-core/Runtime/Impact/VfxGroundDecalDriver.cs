using Local.VfxCore.Runtime.Gallery;
using UnityEngine;

namespace Local.VfxCore.Runtime
{
    /// <summary>
    /// Deterministic runtime + headless CLI driver for URP Depth-Reconstructed Ground Decals
    /// compiled from OpenVFX bundles (role="decal_projector", shaderContract="ground_decal").
    /// Animates molten crack cooldown (_CoolDownProgress), emissive intensity decay (_EmissiveIntensity),
    /// and final crater dissolve (_FadeAmount) via MaterialPropertyBlock without mutating shared material assets.
    /// Implements IVfxReplayable for VfxGalleryController / VfxLoopDriver synchronization and exposes
    /// SetSimulationTime(float) / StepSimulation(float) for headless VfxLabCli captures.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class VfxGroundDecalDriver : MonoBehaviour, IVfxReplayable
    {
        private static readonly int CoolDownId = Shader.PropertyToID("_CoolDownProgress");
        private static readonly int FadeAmountId = Shader.PropertyToID("_FadeAmount");
        private static readonly int EmissiveIntensityId = Shader.PropertyToID("_EmissiveIntensity");

        [SerializeField, Min(0f)] private float startDelay = 0.0f;
        [SerializeField, Min(0.2f)] private float duration = 2.4f;
        [SerializeField, Min(0.05f)] private float fadeDuration = 0.72f;
        [SerializeField, Min(0f)] private float peakEmissiveIntensity = 3.4f;
        [SerializeField, Min(0f)] private float cooledEmissiveIntensity = 0.50f;
        [SerializeField] private bool playOnEnable = true;

        private MeshRenderer cachedRenderer;
        private MaterialPropertyBlock propBlock;
        private float elapsedTime;
        private bool isRunning;
        private bool isPaused;
        private bool isManuallyStepped;

        public float StartDelay => startDelay;
        public float Duration => duration;
        public float FadeDuration => fadeDuration;
        public float PeakEmissiveIntensity => peakEmissiveIntensity;
        public float CooledEmissiveIntensity => cooledEmissiveIntensity;
        public float ElapsedTime => elapsedTime;

        /// <summary>
        /// Programmatically configures all serialized decal animation parameters (invoked by OpenVfxBundleCompiler).
        /// </summary>
        public void Configure(
            float lifetimeSeconds,
            float peakEmissive = 3.4f,
            float cooledEmissive = 0.50f,
            float delaySeconds = 0f,
            float fadeSeconds = -1f)
        {
            startDelay = Mathf.Max(0f, delaySeconds);
            duration = Mathf.Max(0.2f, lifetimeSeconds);
            peakEmissiveIntensity = Mathf.Max(0f, peakEmissive);
            cooledEmissiveIntensity = Mathf.Clamp(cooledEmissive, 0f, peakEmissiveIntensity);
            fadeDuration = fadeSeconds > 0.01f
                ? Mathf.Clamp(fadeSeconds, 0.05f, duration * 0.85f)
                : Mathf.Max(0.15f, duration * 0.25f);
        }

        private void Awake()
        {
            EnsureInit();
        }

        private void OnEnable()
        {
            EnsureInit();
            isManuallyStepped = false;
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

        public void OnVfxReplay()
        {
            EnsureInit();
            isManuallyStepped = false;
            elapsedTime = 0f;
            isRunning = true;
            ApplyAtTime(0f);
        }

        public void OnVfxPausedChanged(bool paused)
        {
            isPaused = paused;
        }

        /// <summary>
        /// Incremental simulation step hook discovered by VfxLabCli.RecordSequence.
        /// </summary>
        public void StepSimulation(float dt)
        {
            EnsureInit();
            isManuallyStepped = true;
            elapsedTime = Mathf.Max(0f, elapsedTime + dt);
            ApplyAtTime(elapsedTime);
        }

        /// <summary>
        /// Absolute timestamp evaluation hook invoked by VfxLabCli.CapturePrefabDirect and VfxGallerySceneBuilder.
        /// </summary>
        public void SetSimulationTime(float absoluteTimeSeconds)
        {
            EnsureInit();
            isManuallyStepped = true;
            elapsedTime = Mathf.Max(0f, absoluteTimeSeconds);
            ApplyAtTime(elapsedTime);
        }

        private void EnsureInit()
        {
            if (cachedRenderer == null)
            {
                cachedRenderer = GetComponent<MeshRenderer>();
            }
            if (propBlock == null)
            {
                propBlock = new MaterialPropertyBlock();
            }
        }

        private void ApplyAtTime(float tSec)
        {
            if (cachedRenderer == null)
            {
                return;
            }

            float localT = tSec - startDelay;
            if (localT < 0f)
            {
                cachedRenderer.enabled = false;
                return;
            }

            float safeDur = Mathf.Max(0.2f, duration);
            float u = Mathf.Clamp01(localT / safeDur);

            if (localT >= safeDur + 0.02f)
            {
                cachedRenderer.enabled = false;
                return;
            }

            cachedRenderer.enabled = true;

            // Molten cooldown curve: stays incandescent early, cools smoothly to charred volcanic ash
            float cooldown = Mathf.SmoothStep(0.0f, 0.88f, Mathf.Clamp01((u - 0.12f) / 0.64f));

            // Emissive peaks hard on initial impact, then decays smoothly along cooldown
            float emissive = Mathf.Lerp(peakEmissiveIntensity, cooledEmissiveIntensity, cooldown);
            if (u < 0.09f)
            {
                emissive *= Mathf.Lerp(1.32f, 1.0f, u / 0.09f);
            }

            // Hold crater solid on ground until final fade window, then dissolve cleanly
            float fadeStartSec = Mathf.Max(safeDur * 0.55f, safeDur - Mathf.Clamp(fadeDuration, 0.05f, safeDur * 0.45f));
            float fade = localT <= fadeStartSec
                ? 0.0f
                : Mathf.SmoothStep(0.0f, 1.0f, (localT - fadeStartSec) / Mathf.Max(0.05f, safeDur - fadeStartSec));

            cachedRenderer.GetPropertyBlock(propBlock);
            propBlock.SetFloat(CoolDownId, cooldown);
            propBlock.SetFloat(FadeAmountId, fade);
            propBlock.SetFloat(EmissiveIntensityId, emissive);
            cachedRenderer.SetPropertyBlock(propBlock);
        }
    }
}
