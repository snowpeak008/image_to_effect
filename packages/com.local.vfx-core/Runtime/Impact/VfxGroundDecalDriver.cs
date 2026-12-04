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
        private static readonly int RadialRadiusId = Shader.PropertyToID("_RadialRadius");
        private static readonly int RadialCooldownStrengthId = Shader.PropertyToID("_RadialCooldownStrength");

        [SerializeField, Min(0f)] private float startDelay = 0.0f;
        [SerializeField, Min(0.2f)] private float duration = 2.4f;
        [SerializeField, Min(0.05f)] private float fadeDuration = 0.72f;
        [SerializeField, Min(0f)] private float peakEmissiveIntensity = 3.4f;
        [SerializeField, Min(0f)] private float cooledEmissiveIntensity = 0.50f;
        [SerializeField, Min(0f)] private float revealDuration = 0.0f;
        [SerializeField, Range(0.02f, 1.0f)] private float minRadialRadius = 0.08f;
        [SerializeField, Range(0.10f, 1.0f)] private float maxRadialRadius = 0.94f;
        [SerializeField, Range(-1.0f, 1.5f)] private float radialCooldownStrength = -1.0f;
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
        public float RevealDuration => revealDuration;
        public float MinRadialRadius => minRadialRadius;
        public float MaxRadialRadius => maxRadialRadius;
        public float RadialCooldownStrength => radialCooldownStrength;
        public float ElapsedTime => elapsedTime;
        public bool IsVisible => cachedRenderer != null && cachedRenderer.enabled;

        /// <summary>
        /// Optional override for _RadialCooldownStrength on the ground impact decal shader.
        /// Pass a negative value (default -1) to inherit the material asset value without overriding.
        /// </summary>
        public void ConfigureRadialCooldown(float strength)
        {
            radialCooldownStrength = strength < 0f ? -1f : Mathf.Clamp(strength, 0f, 1.5f);
        }

        /// <summary>
        /// Programmatically configures all serialized decal animation parameters (invoked by OpenVfxBundleCompiler).
        /// Optional radial tear-out reveal parameters default to disabled (revealSeconds=0) for 100% backward compatibility.
        /// </summary>
        public void Configure(
            float lifetimeSeconds,
            float peakEmissive = 3.4f,
            float cooledEmissive = 0.50f,
            float delaySeconds = 0f,
            float fadeSeconds = -1f,
            float revealSeconds = 0f,
            float startRadialRadius = 0.08f,
            float endRadialRadius = 0.94f)
        {
            startDelay = Mathf.Max(0f, delaySeconds);
            duration = Mathf.Max(0.2f, lifetimeSeconds);
            peakEmissiveIntensity = Mathf.Max(0f, peakEmissive);
            cooledEmissiveIntensity = Mathf.Clamp(cooledEmissive, 0f, peakEmissiveIntensity);
            fadeDuration = fadeSeconds > 0.01f
                ? Mathf.Clamp(fadeSeconds, 0.05f, duration * 0.85f)
                : Mathf.Max(0.15f, duration * 0.25f);
            revealDuration = Mathf.Max(0f, revealSeconds);
            minRadialRadius = Mathf.Clamp(startRadialRadius, 0.02f, 1.0f);
            maxRadialRadius = Mathf.Clamp(endRadialRadius, minRadialRadius, 1.0f);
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
            float safeDur = Mathf.Max(0.2f, duration);
            if (localT < 0f || localT >= safeDur + 0.02f)
            {
                cachedRenderer.GetPropertyBlock(propBlock);
                propBlock.SetFloat(CoolDownId, 1.0f);
                propBlock.SetFloat(FadeAmountId, 1.0f);
                propBlock.SetFloat(EmissiveIntensityId, 0.0f);
                if (radialCooldownStrength >= 0f)
                {
                    propBlock.SetFloat(RadialCooldownStrengthId, radialCooldownStrength);
                }
                if (revealDuration > 0.001f)
                {
                    propBlock.SetFloat(RadialRadiusId, minRadialRadius);
                }
                cachedRenderer.SetPropertyBlock(propBlock);
                cachedRenderer.enabled = false;
                return;
            }

            float u = Mathf.Clamp01(localT / safeDur);
            cachedRenderer.enabled = true;

            // Molten cooldown curve: stays incandescent early, cools smoothly to charred volcanic ash
            float cooldown = Mathf.SmoothStep(0.0f, 0.92f, Mathf.Clamp01((u - 0.12f) / 0.66f));

            // Emissive peaks hard on initial impact, then decays smoothly along cooldown
            float emissive = Mathf.Lerp(peakEmissiveIntensity, cooledEmissiveIntensity, cooldown);
            if (u < 0.09f)
            {
                emissive *= Mathf.Lerp(1.32f, 1.0f, u / 0.09f);
            }

            // Hold crater solid on ground until final fade window, then dissolve cleanly
            float fadeStartSec = Mathf.Max(safeDur * 0.50f, safeDur - Mathf.Clamp(fadeDuration, 0.05f, safeDur * 0.50f));
            float fade = localT <= fadeStartSec
                ? 0.0f
                : Mathf.SmoothStep(0.0f, 1.0f, (localT - fadeStartSec) / Mathf.Max(0.05f, safeDur - fadeStartSec));

            // Smoothly finish residual pit cooldown during the dissolve tail so radial cooldown reaches full ash cleanly
            if (fade > 0.001f)
            {
                cooldown = Mathf.Lerp(cooldown, 1.0f, fade * 0.85f);
            }

            // Fade emissive down to 0 during the dissolve tail so cracks never linger bright at loop end
            emissive *= (1.0f - fade * 0.88f);

            cachedRenderer.GetPropertyBlock(propBlock);
            propBlock.SetFloat(CoolDownId, cooldown);
            propBlock.SetFloat(FadeAmountId, fade);
            propBlock.SetFloat(EmissiveIntensityId, emissive);
            if (radialCooldownStrength >= 0f)
            {
                propBlock.SetFloat(RadialCooldownStrengthId, radialCooldownStrength);
            }

            if (revealDuration > 0.001f)
            {
                float revealT = Mathf.Clamp01(localT / revealDuration);
                float revealEaseOut = 1.0f - Mathf.Pow(1.0f - revealT, 3.0f);
                float radialRadius = Mathf.Lerp(minRadialRadius, maxRadialRadius, revealEaseOut);
                if (fade > 0.001f)
                {
                    radialRadius = Mathf.Lerp(radialRadius, Mathf.Max(minRadialRadius, maxRadialRadius * 0.72f), fade * 0.65f);
                }
                propBlock.SetFloat(RadialRadiusId, radialRadius);
            }

            cachedRenderer.SetPropertyBlock(propBlock);
        }
    }
}
