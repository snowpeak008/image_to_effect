using System;
using UnityEngine;
using VFXForge.Core.Layer1;

namespace VFXForge.Core.Layer3
{
    /// <summary>
    /// Layer 3 Bounded Style Parameterization Profile.
    /// Strictly bound to a single VfxStyleFamily to prevent cross-style degradation.
    /// </summary>
    [CreateAssetMenu(fileName = "StyleProfile", menuName = "VFX-Forge/Layer 3/Bounded Style Profile")]
    public class BoundedStyleProfile : ScriptableObject
    {
        public string profileId = "dark_arpg_hellfire";
        public string displayName = "Dark ARPG - Hellfire";
        public VfxStyleFamily styleFamily = VfxStyleFamily.DarkARPG_Realistic;

        [Header("Palette & Blackbody Gradient")]
        public Gradient emissiveGradient = new Gradient();
        [ColorUsage(true, true)] public Color primaryHdrColor = new Color(2.4f, 0.85f, 0.22f, 1.0f);
        [ColorUsage(true, true)] public Color secondaryHdrColor = new Color(0.95f, 0.18f, 0.06f, 1.0f);
        [ColorUsage(true, true)] public Color coreHotHdrColor = new Color(3.2f, 2.5f, 1.8f, 1.0f);
        public Color smokeAlbedoTint = new Color(0.32f, 0.29f, 0.30f, 1.0f);
        public Color smokeShadowTint = new Color(0.05f, 0.045f, 0.055f, 1.0f);
        public Color decalAlbedoTint = new Color(0.35f, 0.30f, 0.28f, 1.0f);
        public Color transientLightColor = new Color(1.0f, 0.55f, 0.20f, 1.0f);
        public Color particleAccentColor = new Color(1.0f, 0.62f, 0.22f, 1.0f);

        [Header("Material & Rhythm Channels")]
        public bool forceTempRampOn6Way = false;
        public bool recolorParticles = true;
        [Range(0.01f, 0.5f)] public float erosionSoftness = 0.08f;
        [Range(0f, 0.5f)] public float distortionStrength = 0.08f;
        [Range(0f, 3f)] public float lightingResponse = 1.20f;
        [Range(0f, 12f)] public float heatEmissionIntensity = 1.75f;
        [Range(0.4f, 2.5f)] public float tempoScale = 1.0f;

        [NonSerialized] private Texture2D _cachedRampTexture;

        private static readonly int PrimaryColorId = Shader.PropertyToID("_PrimaryColor");
        private static readonly int SecondaryColorId = Shader.PropertyToID("_SecondaryColor");
        private static readonly int CoreHotColorId = Shader.PropertyToID("_CoreHotColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int EmissionIntensityId = Shader.PropertyToID("_EmissionIntensity");
        private static readonly int SmokeAlbedoId = Shader.PropertyToID("_SmokeAlbedo");
        private static readonly int ShadowTintId = Shader.PropertyToID("_ShadowTint");
        private static readonly int AlbedoTintId = Shader.PropertyToID("_AlbedoTint");
        private static readonly int LightingResponseId = Shader.PropertyToID("_LightingResponse");
        private static readonly int ErosionSoftnessId = Shader.PropertyToID("_ErosionSoftness");
        private static readonly int WarpStrengthId = Shader.PropertyToID("_WarpStrength");
        private static readonly int TempRampId = Shader.PropertyToID("_TempRamp");
        private static readonly int UseTempRampId = Shader.PropertyToID("_UseTempRamp");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int TintColorId = Shader.PropertyToID("_TintColor");
        private static readonly int BoltColorId = Shader.PropertyToID("_BoltColor");

        public Texture2D GetOrBakeRampTexture(bool forceRebuild = false)
        {
            if (_cachedRampTexture != null && !forceRebuild) return _cachedRampTexture;

            if (_cachedRampTexture != null)
            {
                UnityEngine.Object.DestroyImmediate(_cachedRampTexture);
            }

            const int width = 128;
            _cachedRampTexture = new Texture2D(width, 1, TextureFormat.RGBAHalf, false, true)
            {
                name = $"{profileId}_TempRamp",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color[width];
            for (int x = 0; x < width; x++)
            {
                float t = x / (float)(width - 1);
                pixels[x] = emissiveGradient != null
                    ? emissiveGradient.Evaluate(t)
                    : Color.Lerp(secondaryHdrColor, primaryHdrColor, t);
            }

            _cachedRampTexture.SetPixels(pixels);
            _cachedRampTexture.Apply(false, false);
            return _cachedRampTexture;
        }

        /// <summary>
        /// Applies bounded style parameters to compatible renderers, lights, and particle systems.
        /// Hard-rejects cross-family style application and returns a diagnostic warning.
        /// </summary>
        public bool ApplyTo(GameObject targetRoot, VfxStyleFamily expectedFamily, out string diagnosticWarning)
        {
            diagnosticWarning = string.Empty;
            if (targetRoot == null)
            {
                diagnosticWarning = "[Layer 3] Target GameObject is null.";
                return false;
            }

            if (styleFamily != expectedFamily)
            {
                diagnosticWarning =
                    $"[Layer 3 HARD REJECT] Cross-family style swap blocked: StyleProfile '{displayName}' ({styleFamily}) " +
                    $"cannot be applied to '{targetRoot.name}' ({expectedFamily}). Switch Layer 1 asset pool instead.";
                Debug.LogWarning(diagnosticWarning, targetRoot);
                return false;
            }

            var rampTex = GetOrBakeRampTexture(true);
            var mpb = new MaterialPropertyBlock();
            var renderers = targetRoot.GetComponentsInChildren<Renderer>(true);

            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || r.sharedMaterial == null) continue;
                var mat = r.sharedMaterial;

                // Do not recolor opaque debris rock mesh renderer or Nova distortion pass
                string shaderName = mat.shader != null ? mat.shader.name : string.Empty;
                if (shaderName.IndexOf("Distortion", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                bool isDebrisRock = r.gameObject.name.IndexOf("Debris", StringComparison.OrdinalIgnoreCase) >= 0;
                if (isDebrisRock)
                {
                    continue;
                }

                r.GetPropertyBlock(mpb);
                if (mat.HasProperty(PrimaryColorId)) mpb.SetColor(PrimaryColorId, primaryHdrColor);
                if (mat.HasProperty(SecondaryColorId)) mpb.SetColor(SecondaryColorId, secondaryHdrColor);
                if (mat.HasProperty(CoreHotColorId)) mpb.SetColor(CoreHotColorId, coreHotHdrColor);
                if (mat.HasProperty(EmissionColorId)) mpb.SetColor(EmissionColorId, primaryHdrColor);
                if (mat.HasProperty(EmissionIntensityId)) mpb.SetFloat(EmissionIntensityId, heatEmissionIntensity);
                if (mat.HasProperty(SmokeAlbedoId)) mpb.SetColor(SmokeAlbedoId, smokeAlbedoTint);
                if (mat.HasProperty(ShadowTintId)) mpb.SetColor(ShadowTintId, smokeShadowTint);
                if (mat.HasProperty(AlbedoTintId)) mpb.SetColor(AlbedoTintId, decalAlbedoTint);
                if (mat.HasProperty(LightingResponseId)) mpb.SetFloat(LightingResponseId, lightingResponse);
                if (mat.HasProperty(ErosionSoftnessId)) mpb.SetFloat(ErosionSoftnessId, erosionSoftness);
                if (mat.HasProperty(WarpStrengthId)) mpb.SetFloat(WarpStrengthId, distortionStrength);
                if (mat.HasProperty(BoltColorId)) mpb.SetColor(BoltColorId, primaryHdrColor);
                if (mat.HasProperty(TempRampId) && rampTex != null)
                {
                    mpb.SetTexture(TempRampId, rampTex);
                    if (mat.HasProperty(UseTempRampId))
                    {
                        mpb.SetFloat(UseTempRampId, forceTempRampOn6Way ? 1.0f : 0.0f);
                    }
                }
                if (mat.HasProperty(TintColorId) && !mat.HasProperty(PrimaryColorId))
                {
                    mpb.SetColor(TintColorId, primaryHdrColor);
                }
                if (mat.HasProperty(BaseColorId) &&
                    !mat.HasProperty(PrimaryColorId) &&
                    !mat.HasProperty(SmokeAlbedoId) &&
                    !mat.HasProperty(AlbedoTintId))
                {
                    mpb.SetColor(BaseColorId, particleAccentColor);
                }
                r.SetPropertyBlock(mpb);
            }

            var particleSystems = targetRoot.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < particleSystems.Length; i++)
            {
                var ps = particleSystems[i];
                if (ps == null) continue;
                var main = ps.main;
                main.simulationSpeed = Mathf.Clamp(tempoScale, 0.4f, 2.5f);
                if (recolorParticles && ps.gameObject.name.IndexOf("Debris", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    main.startColor = new ParticleSystem.MinMaxGradient(
                        Color.Lerp(particleAccentColor, Color.white, 0.25f),
                        secondaryHdrColor.linear.maxColorComponent > 0.01f
                            ? new Color(
                                Mathf.Clamp01(secondaryHdrColor.r),
                                Mathf.Clamp01(secondaryHdrColor.g),
                                Mathf.Clamp01(secondaryHdrColor.b),
                                1f)
                            : particleAccentColor);
                }
            }

            var lights = targetRoot.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].type == LightType.Point)
                {
                    lights[i].color = transientLightColor;
                }
            }

            return true;
        }
    }
}
