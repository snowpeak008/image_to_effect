using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace VFXForge.Core.Layer6
{
    public class VfxShowcaseArenaRig : MonoBehaviour
    {
        public Camera mainCamera;
        public Light keyLight;
        public Light rimLight;
        public Volume postProcessVolume;
        public Renderer floorRenderer;
        public Renderer[] propRenderers;
        public Transform vfxAnchor;

        public ArenaLightingMode ActiveLightingMode { get; private set; }
        public ArenaCameraMode ActiveCameraMode { get; private set; }

        public void ApplyLighting(ArenaLightingMode mode)
        {
            ActiveLightingMode = mode;
            var preset = RenderAdapterPreset.CreateRuntimePreset(mode, ActiveCameraMode);

            if (keyLight != null)
            {
                keyLight.color = preset.directionalColor;
                keyLight.intensity = preset.directionalIntensity;
                keyLight.transform.rotation = Quaternion.Euler(preset.directionalEuler);
                keyLight.shadows = LightShadows.Soft;
            }

            if (rimLight != null)
            {
                rimLight.color = mode == ArenaLightingMode.DarkGothicDungeon
                    ? new Color(0.45f, 0.58f, 0.85f, 1f)
                    : new Color(0.75f, 0.85f, 1.0f, 1f);
                rimLight.intensity = mode == ArenaLightingMode.DarkGothicDungeon ? 0.35f : 0.65f;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = preset.ambientSkyColor;
            RenderSettings.ambientEquatorColor = preset.ambientEquatorColor;
            RenderSettings.ambientGroundColor = preset.ambientGroundColor;
            RenderSettings.fog = false;

            if (mainCamera != null)
            {
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = preset.cameraBackgroundColor;
            }

            if (floorRenderer != null && floorRenderer.sharedMaterial != null)
            {
                Color floorTint = mode == ArenaLightingMode.DarkGothicDungeon
                    ? new Color(0.28f, 0.29f, 0.33f, 1f)
                    : new Color(0.66f, 0.64f, 0.60f, 1f);
                floorRenderer.sharedMaterial.SetColor("_BaseColor", floorTint);
            }

            if (propRenderers != null)
            {
                Color propTint = mode == ArenaLightingMode.DarkGothicDungeon
                    ? new Color(0.32f, 0.33f, 0.36f, 1f)
                    : new Color(0.62f, 0.60f, 0.56f, 1f);
                for (int i = 0; i < propRenderers.Length; i++)
                {
                    if (propRenderers[i] != null && propRenderers[i].sharedMaterial != null)
                    {
                        propRenderers[i].sharedMaterial.SetColor("_BaseColor", propTint);
                    }
                }
            }

            if (postProcessVolume != null && postProcessVolume.sharedProfile != null)
            {
                if (postProcessVolume.sharedProfile.TryGet<Tonemapping>(out var tonemapping))
                {
                    tonemapping.active = true;
                    tonemapping.mode.Override(preset.enableACES ? TonemappingMode.ACES : TonemappingMode.Neutral);
                }
                if (postProcessVolume.sharedProfile.TryGet<Bloom>(out var bloom))
                {
                    bloom.active = true;
                    bloom.threshold.Override(preset.bloomThreshold);
                    bloom.intensity.Override(preset.bloomIntensity);
                    bloom.scatter.Override(preset.bloomScatter);
                }
            }

            Object.DestroyImmediate(preset);
        }

        public void ApplyCamera(ArenaCameraMode mode, float distanceMultiplier = 1.0f)
        {
            ActiveCameraMode = mode;
            if (mainCamera == null) return;

            var preset = RenderAdapterPreset.CreateRuntimePreset(ActiveLightingMode, mode);
            mainCamera.fieldOfView = preset.fieldOfView;
            Vector3 target = (vfxAnchor != null ? vfxAnchor.position : Vector3.zero) + preset.targetOffset;
            float dist = preset.cameraDistance * Mathf.Max(0.3f, distanceMultiplier);

            if (mode == ArenaCameraMode.IsometricARPG_50Deg)
            {
                // 50-degree downward pitch isometric ARPG combat camera
                Quaternion rot = Quaternion.Euler(50f, 35f, 0f);
                mainCamera.transform.position = target - (rot * Vector3.forward) * dist;
                mainCamera.transform.LookAt(target, Vector3.up);
            }
            else
            {
                // 3/4 action over-shoulder combat camera
                Quaternion rot = Quaternion.Euler(19f, 26f, 0f);
                mainCamera.transform.position = target - (rot * Vector3.forward) * dist;
                mainCamera.transform.LookAt(target, Vector3.up);
            }

            Object.DestroyImmediate(preset);
        }
    }

    /// <summary>
    /// Layer 6 One-Click Dual-Lighting Showcase Arena Builder.
    /// Generates a tactical 1m grid combat arena with a 1.8m character scale reference pillar,
    /// depth-intersection cover blocks, URP 17 ACES+Bloom Volume, and dual lighting/camera presets.
    /// </summary>
    public static class VfxShowcaseArenaBuilder
    {
        public static VfxShowcaseArenaRig BuildArena(
            ArenaLightingMode lightingMode = ArenaLightingMode.DarkGothicDungeon,
            ArenaCameraMode cameraMode = ArenaCameraMode.IsometricARPG_50Deg)
        {
            var root = new GameObject("VFXForge_ShowcaseArena");
            var rig = root.AddComponent<VfxShowcaseArenaRig>();

            // 1. VFX Anchor at world origin
            var anchorGo = new GameObject("VFX_Anchor");
            anchorGo.transform.SetParent(root.transform, false);
            anchorGo.transform.position = Vector3.zero;
            rig.vfxAnchor = anchorGo.transform;

            // 2. Main Camera with URP Additional Camera Data (PostProcessing + Depth + Opaque)
            var camGo = new GameObject("Arena_MainCamera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(root.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.allowHDR = true;
            cam.allowMSAA = false;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 120f;
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            urpCam.requiresColorTexture = true;
            urpCam.requiresDepthTexture = true;
            rig.mainCamera = cam;

            // 3. Key & Rim Directional Lights
            var keyLightGo = new GameObject("Arena_KeyLight");
            keyLightGo.transform.SetParent(root.transform, false);
            var keyLight = keyLightGo.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            rig.keyLight = keyLight;

            var rimLightGo = new GameObject("Arena_RimLight");
            rimLightGo.transform.SetParent(root.transform, false);
            var rimLight = rimLightGo.AddComponent<Light>();
            rimLight.type = LightType.Directional;
            rimLight.transform.rotation = Quaternion.Euler(28f, 145f, 0f);
            rimLight.shadows = LightShadows.None;
            rig.rimLight = rimLight;

            // 4. Global Post-Processing Volume (ACES + Controlled Bloom)
            var volGo = new GameObject("Arena_PostProcessVolume");
            volGo.transform.SetParent(root.transform, false);
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "VFXForge_ArenaVolumeProfile";
            var tm = profile.Add<Tonemapping>(true);
            tm.mode.Override(TonemappingMode.ACES);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.15f);
            bloom.intensity.Override(0.30f);
            bloom.scatter.Override(0.65f);
            vol.sharedProfile = profile;
            rig.postProcessVolume = vol;

            // 5. Tactical 1m Grid Ground Plane (24m x 24m)
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            var floorGo = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floorGo.name = "Arena_TacticalFloor_1mGrid";
            floorGo.transform.SetParent(root.transform, false);
            floorGo.transform.position = Vector3.zero;
            floorGo.transform.localScale = new Vector3(2.4f, 1f, 2.4f); // 24m x 24m

            var floorMat = new Material(urpLit) { name = "VFXForge_ArenaFloor_Mat" };
            var gridTex = GenerateTacticalGridTexture(512);
            floorMat.SetTexture("_BaseMap", gridTex);
            floorMat.SetTextureScale("_BaseMap", new Vector2(24f, 24f)); // Exact 1.0m per tile
            floorMat.SetFloat("_Smoothness", 0.22f);
            floorMat.SetFloat("_Metallic", 0.05f);
            var floorRen = floorGo.GetComponent<Renderer>();
            floorRen.sharedMaterial = floorMat;
            rig.floorRenderer = floorRen;

            // 6. Character Scale Reference Pillar (1.8m height, 0.55m diameter, offset so VFX center is unobstructed)
            var propMat = new Material(urpLit) { name = "VFXForge_ArenaProp_Mat" };
            var scaleTex = GenerateScalePillarTexture(256);
            propMat.SetTexture("_BaseMap", scaleTex);
            propMat.SetFloat("_Smoothness", 0.28f);

            var pillarGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pillarGo.name = "ScaleRef_HumanPillar_1_8m";
            pillarGo.transform.SetParent(root.transform, false);
            pillarGo.transform.position = new Vector3(-2.4f, 0.9f, 1.4f);
            pillarGo.transform.localScale = new Vector3(0.55f, 0.9f, 0.55f); // height = 1.8m
            pillarGo.GetComponent<Renderer>().sharedMaterial = propMat;

            // Low tactical cover walls in background for depth intersection & spatial depth cue
            var wallMat = new Material(urpLit) { name = "VFXForge_ArenaWall_Mat" };
            wallMat.SetFloat("_Smoothness", 0.18f);

            var wallA = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wallA.name = "Arena_CoverBlock_A";
            wallA.transform.SetParent(root.transform, false);
            wallA.transform.position = new Vector3(2.8f, 0.65f, 2.4f);
            wallA.transform.rotation = Quaternion.Euler(0f, -22f, 0f);
            wallA.transform.localScale = new Vector3(2.2f, 1.3f, 0.55f);
            wallA.GetComponent<Renderer>().sharedMaterial = wallMat;

            var wallB = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wallB.name = "Arena_CoverBlock_B";
            wallB.transform.SetParent(root.transform, false);
            wallB.transform.position = new Vector3(-3.2f, 0.5f, -2.5f);
            wallB.transform.rotation = Quaternion.Euler(0f, 30f, 0f);
            wallB.transform.localScale = new Vector3(1.8f, 1.0f, 0.55f);
            wallB.GetComponent<Renderer>().sharedMaterial = wallMat;

            rig.propRenderers = new[]
            {
                pillarGo.GetComponent<Renderer>(),
                wallA.GetComponent<Renderer>(),
                wallB.GetComponent<Renderer>()
            };

            rig.ApplyLighting(lightingMode);
            rig.ApplyCamera(cameraMode);
            return rig;
        }

        private static Texture2D GenerateTacticalGridTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false)
            {
                name = "VFXForge_TacticalGrid1m",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8
            };

            var pixels = new Color32[size * size];
            int borderPx = Mathf.Max(2, size / 64);
            int subBorderPx = Mathf.Max(1, size / 128);
            int half = size / 2;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool majorLine = x < borderPx || y < borderPx || x >= size - borderPx || y >= size - borderPx;
                    bool minorLine = Mathf.Abs(x - half) < subBorderPx || Mathf.Abs(y - half) < subBorderPx;

                    // Subtle stone tile grain
                    float n = Mathf.PerlinNoise(x * 0.045f, y * 0.045f) * 0.10f +
                              Mathf.PerlinNoise(x * 0.18f, y * 0.18f) * 0.05f;
                    byte baseVal = (byte)Mathf.Clamp(Mathf.RoundToInt((0.62f + n) * 255f), 0, 255);

                    if (majorLine)
                    {
                        pixels[y * size + x] = new Color32(215, 220, 232, 255);
                    }
                    else if (minorLine)
                    {
                        pixels[y * size + x] = new Color32(130, 134, 144, 255);
                    }
                    else
                    {
                        pixels[y * size + x] = new Color32(baseVal, baseVal, (byte)Mathf.Min(255, baseVal + 4), 255);
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(true, false);
            return tex;
        }

        private static Texture2D GenerateScalePillarTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false)
            {
                name = "VFXForge_ScalePillar1_8m",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                // Height tick bands at ~0.5m (0.28), 1.0m (0.55), 1.5m (0.83)
                bool band = Mathf.Abs(v - 0.28f) < 0.018f || Mathf.Abs(v - 0.55f) < 0.022f || Mathf.Abs(v - 0.83f) < 0.018f;
                Color32 c = band ? new Color32(235, 195, 95, 255) : new Color32(145, 148, 156, 255);
                for (int x = 0; x < size; x++)
                {
                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(true, false);
            return tex;
        }
    }
}
