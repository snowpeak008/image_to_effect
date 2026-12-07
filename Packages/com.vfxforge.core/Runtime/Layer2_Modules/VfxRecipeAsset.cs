using System.Collections.Generic;
using UnityEngine;
using VFXForge.Core.Layer1;
using VFXForge.Core.Layer3;

namespace VFXForge.Core.Layer2
{
    [CreateAssetMenu(fileName = "VfxRecipe", menuName = "VFX-Forge/Layer 2/VFX Recipe Asset")]
    public class VfxRecipeAsset : ScriptableObject
    {
        public string recipeId = "vfx_recipe_default";
        public string displayName = "Untitled VFX Recipe";
        public VfxArchetype archetype = VfxArchetype.Burst_Impact;
        public VfxLifecycleMode lifecycleMode = VfxLifecycleMode.OneShot;
        public VfxStyleFamily styleFamily = VfxStyleFamily.DarkARPG_Realistic;

        [Header("Lifecycle Durations (Seconds)")]
        [Min(0.05f)] public float totalOneShotDuration = 1.6f;
        [Min(0.05f)] public float startPhaseDuration = 0.25f;
        [Min(0.1f)] public float loopPreviewDuration = 1.5f;
        [Min(0.05f)] public float endPhaseDuration = 0.4f;
        [Min(0.05f)] public float castPhaseDuration = 0.2f;
        [Min(0.1f)] public float travelPhaseDuration = 0.6f;
        [Min(0.1f)] public float impactPhaseDuration = 1.0f;

        [Header("Bounded Style & Modules")]
        public BoundedStyleProfile defaultStyleProfile;
        public List<VfxSubEffectModule> modules = new List<VfxSubEffectModule>();

        [Header("Authored Default Parameters & Exposed Whitelist (M2)")]
        public VfxParameterBlock defaultParameters = VfxParameterBlock.CreateDefault();
        public List<string> exposedParameters = new List<string>();

        public float GetRecommendedCaptureDuration()
        {
            switch (lifecycleMode)
            {
                case VfxLifecycleMode.StartLoopEnd:
                    return startPhaseDuration + loopPreviewDuration + endPhaseDuration;
                case VfxLifecycleMode.CastTravelImpact:
                    return castPhaseDuration + travelPhaseDuration + impactPhaseDuration;
                default:
                    return totalOneShotDuration;
            }
        }
    }
}
