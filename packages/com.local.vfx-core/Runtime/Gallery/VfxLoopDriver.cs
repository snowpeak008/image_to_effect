using System;
using System.Collections.Generic;
using UnityEngine;

namespace Local.VfxCore.Runtime.Gallery
{
    /// <summary>
    /// Optional interface for custom VFX animation/dissolve MonoBehaviours so VfxLoopDriver
    /// can cleanly reset and pause custom timelines alongside ParticleSystems.
    /// </summary>
    public interface IVfxReplayable
    {
        void OnVfxReplay();
        void OnVfxPausedChanged(bool paused);
    }

    /// <summary>
    /// Drives continuous playback, automatic burst looping, pause/resume, particle counting,
    /// and non-destructive runtime LUT / light-tint swapping for a single VFX showcase booth instance.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VfxLoopDriver : MonoBehaviour
    {
        private const string UseLutKeyword = "_USE_LUT";

        private static readonly int UseLutId = Shader.PropertyToID("_UseLut");
        private static readonly int LutTexId = Shader.PropertyToID("_LutTex");
        private static readonly int LutRowId = Shader.PropertyToID("_LutRow");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int TintColorId = Shader.PropertyToID("_TintColor");
        private static readonly int EdgeColorId = Shader.PropertyToID("_EdgeColor");
        private static readonly int FresnelColorId = Shader.PropertyToID("_FresnelColor");
        private static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
        private static readonly int FlowColorId = Shader.PropertyToID("_FlowColor");
        private static readonly int IntersectionColorId = Shader.PropertyToID("_IntersectionColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int DissolveAmountId = Shader.PropertyToID("_DissolveAmount");
        private static readonly int StartTimeId = Shader.PropertyToID("_StartTime");
        private static readonly int BurstStartTimeId = Shader.PropertyToID("_BurstStartTime");
        private static readonly int EffectStartTimeId = Shader.PropertyToID("_EffectStartTime");

        private static readonly int[] GenericTintPropertyIds =
        {
            BaseColorId,
            ColorId,
            TintColorId,
            EdgeColorId,
            FresnelColorId,
            CoreColorId,
            FlowColorId,
            IntersectionColorId,
            EmissionColorId
        };

        private static readonly int[] ReplayTimePropertyIds =
        {
            StartTimeId,
            BurstStartTimeId,
            EffectStartTimeId
        };

        [Header("Loop Settings")]
        [SerializeField] private bool isBurst;
        [SerializeField, Min(0.2f)] private float loopInterval = 2.4f;
        [SerializeField] private bool supportsLutSwap = true;
        [SerializeField] private bool autoPlayOnEnable = true;

        private ParticleSystem[] cachedParticleSystems = Array.Empty<ParticleSystem>();
        private TrailRenderer[] cachedTrailRenderers = Array.Empty<TrailRenderer>();
        private Renderer[] cachedRenderers = Array.Empty<Renderer>();
        private Light[] cachedLights = Array.Empty<Light>();
        private Animator[] cachedAnimators = Array.Empty<Animator>();
        private float[] cachedAnimatorSpeeds = Array.Empty<float>();
        private Color[] cachedLightColors = Array.Empty<Color>();
        private readonly List<IVfxReplayable> cachedReplayables = new List<IVfxReplayable>();

        private readonly List<RendererMaterialSlot> materialSlots = new List<RendererMaterialSlot>();
        private readonly List<Material> ownedRuntimeMaterials = new List<Material>();
        private MaterialPropertyBlock replayPropertyBlock;

        private bool hierarchyCached;
        private bool materialClonesInitialized;
        private bool isPaused;
        private float burstTimer;
        private float continuousWatchdogTimer;

        public bool IsBurst => isBurst;
        public float LoopInterval => Mathf.Max(0.2f, loopInterval);
        public bool SupportsLutSwap => supportsLutSwap;
        public bool IsPaused => isPaused;
        public float LoopProgress => isBurst ? Mathf.Clamp01(burstTimer / LoopInterval) : 0f;

        private sealed class RendererMaterialSlot
        {
            public Renderer targetRenderer;
            public int slotIndex;
            public Material originalSharedMaterial;
            public Material runtimeInstance;

            public bool hasUseLut;
            public float originalUseLut;
            public bool originalLutKeyword;
            public bool hasLutTex;
            public Texture originalLutTex;
            public bool hasLutRow;
            public float originalLutRow;
            public bool hasDissolveAmount;
            public float originalDissolveAmount;
            public bool hasReplayTimeProp;

            public readonly List<ColorPropertySnapshot> colorSnapshots = new List<ColorPropertySnapshot>(4);
        }

        private struct ColorPropertySnapshot
        {
            public int propertyId;
            public Color originalColor;
        }

        private void Awake()
        {
            replayPropertyBlock = new MaterialPropertyBlock();
            RefreshHierarchyCache();
        }

        private void OnEnable()
        {
            if (!hierarchyCached)
            {
                RefreshHierarchyCache();
            }

            if (autoPlayOnEnable && !isPaused)
            {
                RestartNow();
            }
        }

        private void Update()
        {
            if (isPaused)
            {
                return;
            }

            if (isBurst)
            {
                burstTimer += Time.deltaTime;
                if (burstTimer >= LoopInterval)
                {
                    RestartNow();
                }
            }
            else
            {
                // Keep continuous effects alive if any root system finished unexpectedly.
                continuousWatchdogTimer += Time.deltaTime;
                if (continuousWatchdogTimer >= 0.5f)
                {
                    continuousWatchdogTimer = 0f;
                    EnsureContinuousPlaying();
                }
            }
        }

        private void OnDestroy()
        {
            ReleaseOwnedRuntimeMaterials();
        }

        /// <summary>
        /// Configures this driver from a catalog entry and re-scans child components.
        /// </summary>
        public void Configure(VfxGalleryEntry entry)
        {
            if (entry != null)
            {
                isBurst = entry.isBurst;
                loopInterval = entry.GetClampedLoopInterval();
                supportsLutSwap = entry.supportsLutSwap;
            }

            RefreshHierarchyCache();
            burstTimer = 0f;
            continuousWatchdogTimer = 0f;
        }

        /// <summary>
        /// Configures loop behavior directly without requiring a catalog entry.
        /// </summary>
        public void Configure(bool burst, float interval, bool allowLutSwap = true)
        {
            isBurst = burst;
            loopInterval = Mathf.Max(0.2f, interval);
            supportsLutSwap = allowLutSwap;

            RefreshHierarchyCache();
            burstTimer = 0f;
            continuousWatchdogTimer = 0f;
        }

        /// <summary>
        /// Re-scans all child ParticleSystems, Renderers, TrailRenderers, Lights, Animators, and IVfxReplayables.
        /// </summary>
        public void RefreshHierarchyCache()
        {
            ReleaseOwnedRuntimeMaterials();
            materialSlots.Clear();
            materialClonesInitialized = false;

            cachedParticleSystems = GetComponentsInChildren<ParticleSystem>(true);
            cachedTrailRenderers = GetComponentsInChildren<TrailRenderer>(true);
            cachedRenderers = GetComponentsInChildren<Renderer>(true);
            cachedLights = GetComponentsInChildren<Light>(true);
            cachedAnimators = GetComponentsInChildren<Animator>(true);

            cachedLightColors = new Color[cachedLights.Length];
            for (int i = 0; i < cachedLights.Length; i++)
            {
                cachedLightColors[i] = cachedLights[i] != null ? cachedLights[i].color : Color.white;
            }

            cachedAnimatorSpeeds = new float[cachedAnimators.Length];
            for (int i = 0; i < cachedAnimators.Length; i++)
            {
                cachedAnimatorSpeeds[i] = cachedAnimators[i] != null ? cachedAnimators[i].speed : 1f;
            }

            cachedReplayables.Clear();
            MonoBehaviour[] behaviours = GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] is IVfxReplayable replayable)
                {
                    cachedReplayables.Add(replayable);
                }
            }

            CaptureMaterialSnapshots();
            hierarchyCached = true;
        }

        /// <summary>
        /// Cleanly stops, clears, and replays all particle systems, trails, animators, and custom replayables.
        /// </summary>
        public void RestartNow()
        {
            if (!hierarchyCached)
            {
                RefreshHierarchyCache();
            }

            burstTimer = 0f;
            continuousWatchdogTimer = 0f;

            for (int i = 0; i < cachedTrailRenderers.Length; i++)
            {
                if (cachedTrailRenderers[i] != null)
                {
                    cachedTrailRenderers[i].Clear();
                }
            }

            for (int i = 0; i < cachedParticleSystems.Length; i++)
            {
                ParticleSystem ps = cachedParticleSystems[i];
                if (ps == null)
                {
                    continue;
                }

                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ps.Clear(true);
                ps.Play(true);
            }

            for (int i = 0; i < cachedAnimators.Length; i++)
            {
                Animator anim = cachedAnimators[i];
                if (anim != null && anim.runtimeAnimatorController != null && anim.isActiveAndEnabled)
                {
                    anim.Rebind();
                    anim.Update(0f);
                }
            }

            ResetShaderReplayProperties();

            for (int i = 0; i < cachedReplayables.Count; i++)
            {
                cachedReplayables[i].OnVfxReplay();
            }

            if (isPaused)
            {
                ApplyPausedStateToComponents(true);
            }
        }

        /// <summary>
        /// Pauses or resumes all ParticleSystems, Animators, and custom replayables under this booth.
        /// </summary>
        public void SetPaused(bool paused)
        {
            if (!hierarchyCached)
            {
                RefreshHierarchyCache();
            }

            isPaused = paused;
            ApplyPausedStateToComponents(paused);
        }

        /// <summary>
        /// Returns the live particle count across all ParticleSystems under this booth.
        /// </summary>
        public int GetActiveParticleCount()
        {
            if (!hierarchyCached)
            {
                RefreshHierarchyCache();
            }

            int total = 0;
            for (int i = 0; i < cachedParticleSystems.Length; i++)
            {
                ParticleSystem ps = cachedParticleSystems[i];
                if (ps != null)
                {
                    total += ps.particleCount;
                }
            }

            return total;
        }

        /// <summary>
        /// Applies a non-destructive runtime LUT and optional light/accent tint swap.
        /// Pass (null, null) to restore original material textures, colors, keywords, and light colors.
        /// </summary>
        public void ApplyLutSwap(Texture2D lut, Color? lightTint)
        {
            ApplyLutSwap(lut, lightTint, -1);
        }

        /// <summary>
        /// Applies a non-destructive runtime LUT swap with an optional 256x4 LUT row override.
        /// Never modifies shared .mat assets on disk.
        /// </summary>
        public void ApplyLutSwap(Texture2D lut, Color? lightTint, int lutRow)
        {
            if (!hierarchyCached)
            {
                RefreshHierarchyCache();
            }

            bool isRestore = lut == null && !lightTint.HasValue;
            if (!isRestore && !supportsLutSwap)
            {
                return;
            }

            if (isRestore)
            {
                RestoreOriginalMaterialsAndLights();
                return;
            }

            EnsureRuntimeMaterialClones();

            for (int i = 0; i < materialSlots.Count; i++)
            {
                RendererMaterialSlot slot = materialSlots[i];
                Material mat = slot.runtimeInstance;
                if (mat == null)
                {
                    continue;
                }

                // Always start from original snapshot before applying the newly chosen element preset.
                RestoreSlotToOriginal(slot);

                if (slot.hasLutTex && lut != null)
                {
                    mat.SetTexture(LutTexId, lut);
                    if (slot.hasUseLut)
                    {
                        mat.SetFloat(UseLutId, 1f);
                    }
                    mat.EnableKeyword(UseLutKeyword);

                    if (lutRow >= 0 && slot.hasLutRow)
                    {
                        mat.SetFloat(LutRowId, lutRow);
                    }

                    // If the source material did not originally enable _USE_LUT, its color was baked into _BaseColor.
                    // Neutralize _BaseColor hue while keeping its HDR luminance and alpha so the LUT palette reads cleanly.
                    if (!slot.originalLutKeyword && TryGetSnapshotColor(slot, BaseColorId, out Color origBase))
                    {
                        float hdrIntensity = GetHdrIntensity(origBase);
                        Color neutral = new Color(hdrIntensity, hdrIntensity, hdrIntensity, origBase.a);
                        mat.SetColor(BaseColorId, neutral);
                    }

                    // Tint burn edges & ground intersection highlights to match the swapped element.
                    if (lightTint.HasValue)
                    {
                        ApplyTintToPropertyIfPresent(slot, mat, EdgeColorId, lightTint.Value);
                        ApplyTintToPropertyIfPresent(slot, mat, IntersectionColorId, lightTint.Value);
                    }
                }
                else if (lightTint.HasValue)
                {
                    // Fallback for non-LUT materials (e.g. standard URP particle/mesh shaders).
                    for (int c = 0; c < slot.colorSnapshots.Count; c++)
                    {
                        ColorPropertySnapshot snap = slot.colorSnapshots[c];
                        Color tinted = TintPreservingHdrIntensity(snap.originalColor, lightTint.Value);
                        mat.SetColor(snap.propertyId, tinted);
                    }
                }
            }

            for (int i = 0; i < cachedLights.Length; i++)
            {
                Light sceneLight = cachedLights[i];
                if (sceneLight == null)
                {
                    continue;
                }

                sceneLight.color = lightTint.HasValue ? lightTint.Value : cachedLightColors[i];
            }
        }

        private void ApplyPausedStateToComponents(bool paused)
        {
            for (int i = 0; i < cachedParticleSystems.Length; i++)
            {
                ParticleSystem ps = cachedParticleSystems[i];
                if (ps == null)
                {
                    continue;
                }

                if (paused)
                {
                    ps.Pause(true);
                }
                else
                {
                    ps.Play(true);
                }
            }

            for (int i = 0; i < cachedAnimators.Length; i++)
            {
                Animator anim = cachedAnimators[i];
                if (anim != null)
                {
                    anim.speed = paused ? 0f : cachedAnimatorSpeeds[i];
                }
            }

            for (int i = 0; i < cachedReplayables.Count; i++)
            {
                cachedReplayables[i].OnVfxPausedChanged(paused);
            }
        }

        private void EnsureContinuousPlaying()
        {
            if (cachedParticleSystems.Length == 0)
            {
                return;
            }

            bool anyAlive = false;
            for (int i = 0; i < cachedParticleSystems.Length; i++)
            {
                ParticleSystem ps = cachedParticleSystems[i];
                if (ps != null && ps.IsAlive(true))
                {
                    anyAlive = true;
                    break;
                }
            }

            if (!anyAlive)
            {
                for (int i = 0; i < cachedParticleSystems.Length; i++)
                {
                    ParticleSystem ps = cachedParticleSystems[i];
                    if (ps != null)
                    {
                        ps.Play(true);
                    }
                }
            }
        }

        private void ResetShaderReplayProperties()
        {
            if (replayPropertyBlock == null)
            {
                replayPropertyBlock = new MaterialPropertyBlock();
            }

            float now = Time.time;

            for (int i = 0; i < materialSlots.Count; i++)
            {
                RendererMaterialSlot slot = materialSlots[i];
                if (slot.targetRenderer == null)
                {
                    continue;
                }

                if (slot.hasReplayTimeProp)
                {
                    slot.targetRenderer.GetPropertyBlock(replayPropertyBlock, slot.slotIndex);
                    Material referenceMat = slot.runtimeInstance != null ? slot.runtimeInstance : slot.originalSharedMaterial;
                    if (referenceMat != null)
                    {
                        for (int p = 0; p < ReplayTimePropertyIds.Length; p++)
                        {
                            int propId = ReplayTimePropertyIds[p];
                            if (referenceMat.HasProperty(propId))
                            {
                                replayPropertyBlock.SetFloat(propId, now);
                            }
                        }

                        if (slot.hasDissolveAmount)
                        {
                            replayPropertyBlock.SetFloat(DissolveAmountId, slot.originalDissolveAmount);
                        }
                    }

                    slot.targetRenderer.SetPropertyBlock(replayPropertyBlock, slot.slotIndex);
                }
                else if (slot.runtimeInstance != null && slot.hasDissolveAmount)
                {
                    slot.runtimeInstance.SetFloat(DissolveAmountId, slot.originalDissolveAmount);
                }
            }
        }

        private void CaptureMaterialSnapshots()
        {
            materialSlots.Clear();

            for (int r = 0; r < cachedRenderers.Length; r++)
            {
                Renderer rend = cachedRenderers[r];
                if (rend == null)
                {
                    continue;
                }

                Material[] sharedMats = rend.sharedMaterials;
                if (sharedMats == null)
                {
                    continue;
                }

                for (int m = 0; m < sharedMats.Length; m++)
                {
                    Material shared = sharedMats[m];
                    if (shared == null)
                    {
                        continue;
                    }

                    RendererMaterialSlot slot = new RendererMaterialSlot
                    {
                        targetRenderer = rend,
                        slotIndex = m,
                        originalSharedMaterial = shared,
                        hasUseLut = shared.HasProperty(UseLutId),
                        originalUseLut = shared.HasProperty(UseLutId) ? shared.GetFloat(UseLutId) : 0f,
                        originalLutKeyword = shared.IsKeywordEnabled(UseLutKeyword),
                        hasLutTex = shared.HasProperty(LutTexId),
                        originalLutTex = shared.HasProperty(LutTexId) ? shared.GetTexture(LutTexId) : null,
                        hasLutRow = shared.HasProperty(LutRowId),
                        originalLutRow = shared.HasProperty(LutRowId) ? shared.GetFloat(LutRowId) : 0f,
                        hasDissolveAmount = shared.HasProperty(DissolveAmountId),
                        originalDissolveAmount = shared.HasProperty(DissolveAmountId) ? shared.GetFloat(DissolveAmountId) : 0f
                    };

                    for (int p = 0; p < ReplayTimePropertyIds.Length; p++)
                    {
                        if (shared.HasProperty(ReplayTimePropertyIds[p]))
                        {
                            slot.hasReplayTimeProp = true;
                            break;
                        }
                    }

                    for (int c = 0; c < GenericTintPropertyIds.Length; c++)
                    {
                        int propId = GenericTintPropertyIds[c];
                        if (shared.HasProperty(propId))
                        {
                            slot.colorSnapshots.Add(new ColorPropertySnapshot
                            {
                                propertyId = propId,
                                originalColor = shared.GetColor(propId)
                            });
                        }
                    }

                    materialSlots.Add(slot);
                }
            }
        }

        private void EnsureRuntimeMaterialClones()
        {
            if (materialClonesInitialized)
            {
                return;
            }

            materialClonesInitialized = true;

            // Group material slots by renderer so sharedMaterials is assigned once per renderer.
            Dictionary<Renderer, Material[]> rendererArrays = new Dictionary<Renderer, Material[]>();

            for (int i = 0; i < materialSlots.Count; i++)
            {
                RendererMaterialSlot slot = materialSlots[i];
                if (slot.targetRenderer == null || slot.originalSharedMaterial == null)
                {
                    continue;
                }

                if (!rendererArrays.TryGetValue(slot.targetRenderer, out Material[] matArray))
                {
                    Material[] existing = slot.targetRenderer.sharedMaterials;
                    matArray = new Material[existing.Length];
                    Array.Copy(existing, matArray, existing.Length);
                    rendererArrays[slot.targetRenderer] = matArray;
                }

                Material clone = new Material(slot.originalSharedMaterial)
                {
                    name = slot.originalSharedMaterial.name + " (GalleryRuntime)",
                    hideFlags = HideFlags.DontSave
                };

                slot.runtimeInstance = clone;
                ownedRuntimeMaterials.Add(clone);

                if (slot.slotIndex >= 0 && slot.slotIndex < matArray.Length)
                {
                    matArray[slot.slotIndex] = clone;
                }
            }

            foreach (KeyValuePair<Renderer, Material[]> kvp in rendererArrays)
            {
                if (kvp.Key != null)
                {
                    kvp.Key.sharedMaterials = kvp.Value;
                }
            }
        }

        private void RestoreOriginalMaterialsAndLights()
        {
            if (materialClonesInitialized)
            {
                for (int i = 0; i < materialSlots.Count; i++)
                {
                    RestoreSlotToOriginal(materialSlots[i]);
                }
            }

            for (int i = 0; i < cachedLights.Length; i++)
            {
                if (cachedLights[i] != null)
                {
                    cachedLights[i].color = cachedLightColors[i];
                }
            }
        }

        private static void RestoreSlotToOriginal(RendererMaterialSlot slot)
        {
            Material mat = slot.runtimeInstance;
            if (mat == null)
            {
                return;
            }

            if (slot.hasLutTex)
            {
                mat.SetTexture(LutTexId, slot.originalLutTex);
            }

            if (slot.hasUseLut)
            {
                mat.SetFloat(UseLutId, slot.originalUseLut);
            }

            if (slot.originalLutKeyword)
            {
                mat.EnableKeyword(UseLutKeyword);
            }
            else
            {
                mat.DisableKeyword(UseLutKeyword);
            }

            if (slot.hasLutRow)
            {
                mat.SetFloat(LutRowId, slot.originalLutRow);
            }

            for (int c = 0; c < slot.colorSnapshots.Count; c++)
            {
                ColorPropertySnapshot snap = slot.colorSnapshots[c];
                mat.SetColor(snap.propertyId, snap.originalColor);
            }
        }

        private static bool TryGetSnapshotColor(RendererMaterialSlot slot, int propertyId, out Color color)
        {
            for (int i = 0; i < slot.colorSnapshots.Count; i++)
            {
                if (slot.colorSnapshots[i].propertyId == propertyId)
                {
                    color = slot.colorSnapshots[i].originalColor;
                    return true;
                }
            }

            color = Color.white;
            return false;
        }

        private static void ApplyTintToPropertyIfPresent(RendererMaterialSlot slot, Material mat, int propertyId, Color tint)
        {
            if (TryGetSnapshotColor(slot, propertyId, out Color origColor))
            {
                mat.SetColor(propertyId, TintPreservingHdrIntensity(origColor, tint));
            }
        }

        private static float GetHdrIntensity(Color color)
        {
            return Mathf.Max(color.r, Mathf.Max(color.g, color.b));
        }

        private static Color TintPreservingHdrIntensity(Color original, Color tint)
        {
            float origIntensity = GetHdrIntensity(original);
            float tintMax = Mathf.Max(0.001f, GetHdrIntensity(tint));
            float scale = origIntensity / tintMax;
            return new Color(tint.r * scale, tint.g * scale, tint.b * scale, original.a);
        }

        private void ReleaseOwnedRuntimeMaterials()
        {
            for (int i = 0; i < ownedRuntimeMaterials.Count; i++)
            {
                Material mat = ownedRuntimeMaterials[i];
                if (mat == null)
                {
                    continue;
                }

                if (Application.isPlaying)
                {
                    Destroy(mat);
                }
                else
                {
                    DestroyImmediate(mat);
                }
            }

            ownedRuntimeMaterials.Clear();
            materialClonesInitialized = false;
        }
    }
}
