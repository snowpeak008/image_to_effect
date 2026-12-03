using System;
using System.Collections.Generic;
using UnityEngine;

namespace Local.VfxCore.Runtime.Gallery
{
    /// <summary>
    /// Metadata and showcase framing settings for a single VFX entry displayed in the interactive gallery.
    /// </summary>
    [Serializable]
    public sealed class VfxGalleryEntry
    {
        [Tooltip("Unique identifier for tooling, scripting, and lookup.")]
        public string id = string.Empty;

        [Tooltip("Clean English display name shown in the gallery HUD and booth label.")]
        public string displayName = string.Empty;

        [Tooltip("Effect category, e.g. Projectile / Burst / Slash / Shield / AoE.")]
        public string category = "VFX";

        [Tooltip("Short technical feature tags, e.g. No Flipbook | URP 17 | Flow+Dissolve+LUT.")]
        public string techTags = "No Flipbook | URP 17";

        [Tooltip("VFX prefab instantiated on the showcase booth.")]
        public GameObject prefab;

        [Tooltip("If enabled, the effect is treated as a burst/one-shot and automatically replays every loopInterval seconds.")]
        public bool isBurst;

        [Tooltip("Automatic replay interval in seconds for burst effects.")]
        [Min(0.2f)]
        public float loopInterval = 2.4f;

        [Tooltip("Local position offset applied when spawning the prefab on its booth pad.")]
        public Vector3 previewOffset = Vector3.zero;

        [Tooltip("Uniform scale multiplier applied to the spawned VFX instance.")]
        [Min(0.05f)]
        public float previewScale = 1.0f;

        [Tooltip("Default camera orbit distance when focusing on this booth.")]
        [Min(1.0f)]
        public float focusDistance = 4.5f;

        [Tooltip("Local offset from the booth center used as the camera orbit pivot when focused.")]
        public Vector3 focusTargetOffset = new Vector3(0f, 0.8f, 0f);

        [Tooltip("Whether one-click element LUT swapping should be applied to this effect.")]
        public bool supportsLutSwap = true;

        public string GetDisplayLabel()
        {
            if (!string.IsNullOrWhiteSpace(displayName))
            {
                return displayName.Trim();
            }

            if (!string.IsNullOrWhiteSpace(id))
            {
                return id.Trim();
            }

            if (prefab != null)
            {
                return prefab.name;
            }

            return "Untitled VFX";
        }

        public float GetClampedLoopInterval()
        {
            return Mathf.Max(0.2f, loopInterval);
        }

        public float GetClampedPreviewScale()
        {
            return Mathf.Max(0.05f, previewScale);
        }

        public float GetClampedFocusDistance()
        {
            return Mathf.Clamp(focusDistance, 1.0f, 25.0f);
        }
    }

    /// <summary>
    /// Element LUT color-remapping preset for one-click palette swapping in the VFX gallery.
    /// </summary>
    [Serializable]
    public sealed class VfxLutPreset
    {
        [Tooltip("Short English element label shown on the HUD LUT bar, e.g. Fire / Ice / Lightning.")]
        public string name = "Element";

        [Tooltip("256x4 or 256x1 LUT Texture2D assigned to _LutTex on supporting VFXCore shaders.")]
        public Texture2D lutTexture;

        [Tooltip("Optional LUT row index (-1 preserves each material's existing _LutRow value).")]
        public int lutRow = -1;

        [Tooltip("If enabled, tints local Point/Spot lights and burn/intersection edge colors with lightTint.")]
        public bool overrideLightTint = true;

        [Tooltip("Element light tint color applied to scene lights and accent edges during LUT swap.")]
        public Color lightTint = Color.white;

        [Tooltip("Optional HUD accent bar color (defaults to lightTint when alpha is 0).")]
        public Color uiAccentColor = Color.clear;

        public Color GetUiAccentColor()
        {
            return uiAccentColor.a > 0.01f ? uiAccentColor : lightTint;
        }
    }

    /// <summary>
    /// ScriptableObject catalog holding all showcase VFX entries and optional element LUT presets.
    /// </summary>
    [CreateAssetMenu(fileName = "VfxGalleryCatalog", menuName = "VFXCore/Gallery Catalog", order = 100)]
    public sealed class VfxGalleryCatalog : ScriptableObject
    {
        [Header("Gallery Presentation")]
        public string galleryTitle = "VFX SHOWCASE GALLERY (Unity 6 | No Flipbook)";

        [Header("Showcase Entries")]
        public List<VfxGalleryEntry> entries = new List<VfxGalleryEntry>();

        [Header("Element LUT Presets (One-Click Color Swap)")]
        public VfxLutPreset[] lutPresets = Array.Empty<VfxLutPreset>();

        public int EntryCount => entries != null ? entries.Count : 0;

        public int LutPresetCount => lutPresets != null ? lutPresets.Length : 0;

        public VfxGalleryEntry GetEntry(int index)
        {
            if (entries == null || index < 0 || index >= entries.Count)
            {
                return null;
            }

            return entries[index];
        }

        public VfxLutPreset GetLutPreset(int index)
        {
            if (lutPresets == null || index < 0 || index >= lutPresets.Length)
            {
                return null;
            }

            return lutPresets[index];
        }

        public void SetEntries(IEnumerable<VfxGalleryEntry> newEntries)
        {
            if (entries == null)
            {
                entries = new List<VfxGalleryEntry>();
            }
            else
            {
                entries.Clear();
            }

            if (newEntries == null)
            {
                return;
            }

            foreach (VfxGalleryEntry entry in newEntries)
            {
                if (entry != null)
                {
                    entries.Add(entry);
                }
            }
        }

        public void SetLutPresets(IEnumerable<VfxLutPreset> newPresets)
        {
            if (newPresets == null)
            {
                lutPresets = Array.Empty<VfxLutPreset>();
                return;
            }

            List<VfxLutPreset> list = new List<VfxLutPreset>();
            foreach (VfxLutPreset preset in newPresets)
            {
                if (preset != null)
                {
                    list.Add(preset);
                }
            }

            lutPresets = list.ToArray();
        }
    }
}
