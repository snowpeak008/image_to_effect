using UnityEngine;

namespace Local.VfxCore.Runtime.Gallery
{
    /// <summary>
    /// Three practical lighting & backdrop presets for validating VFX readability across darkroom,
    /// neutral studio gray, and bright daylight gameplay environments.
    /// </summary>
    public enum VfxGalleryEnvironmentMode
    {
        /// <summary>
        /// Borderless darkroom (#05070B sky/fog, dark floor pad, no harsh sunlight) for inspecting HDR bloom and glow hierarchy.
        /// </summary>
        Darkroom = 0,

        /// <summary>
        /// Practical mid-gray studio (#4A505C sky/fog, #58606E matte grid floor, neutral 1.1 directional light).
        /// </summary>
        NeutralGray = 1,

        /// <summary>
        /// Bright daylight arena (#B8CDE0 sky, #C8D8E6 fog, #B6BDC4 sand-gray floor, warm-white 1.85 sun)
        /// for stress-testing cel-shaded, ink, and dark-outline VFX readability in bright scenes.
        /// </summary>
        Daylight = 2
    }

    /// <summary>
    /// Complete lighting, fog, stage surface, pedestal ring, and HUD contrast configuration
    /// for a single <see cref="VfxGalleryEnvironmentMode"/>.
    /// </summary>
    public readonly struct VfxGalleryEnvironmentPreset
    {
        public readonly VfxGalleryEnvironmentMode Mode;
        public readonly string ShortLabel;
        public readonly string DisplayName;

        // Camera & Fog
        public readonly Color CameraBackgroundColor;
        public readonly bool EnableFog;
        public readonly Color FogColor;
        public readonly float FogStartDistance;
        public readonly float FogEndDistance;

        // Controlled Directional & Ambient Lighting
        public readonly bool EnableDirectionalLight;
        public readonly float DirectionalLightIntensity;
        public readonly Color DirectionalLightColor;
        public readonly Vector3 DirectionalLightEuler;
        public readonly Color AmbientLightColor;

        // Stage Materials
        public readonly Color FloorBaseColor;
        public readonly float FloorSmoothness;
        public readonly float FloorMetallic;
        public readonly bool UseFloorGridTexture;
        public readonly float FloorGridLineStrength;
        public readonly Color BackdropColor;
        public readonly Color RingIdleColor;
        public readonly Color RingFocusColor;

        // HUD Contrast Theme (keeps white/cyan HUD legible from darkroom through bright daylight)
        public readonly Color HudPanelBgColor;
        public readonly Color HudCardBgColor;
        public readonly Color HudBadgeBgColor;
        public readonly Color HudBorderColor;
        public readonly Color HudButtonNormalColor;
        public readonly Color HudButtonHoverColor;
        public readonly Color HudButtonActiveColor;
        public readonly Color HudAccentColor;

        public VfxGalleryEnvironmentPreset(
            VfxGalleryEnvironmentMode mode,
            string shortLabel,
            string displayName,
            Color cameraBackgroundColor,
            bool enableFog,
            Color fogColor,
            float fogStartDistance,
            float fogEndDistance,
            bool enableDirectionalLight,
            float directionalLightIntensity,
            Color directionalLightColor,
            Vector3 directionalLightEuler,
            Color ambientLightColor,
            Color floorBaseColor,
            float floorSmoothness,
            float floorMetallic,
            bool useFloorGridTexture,
            float floorGridLineStrength,
            Color backdropColor,
            Color ringIdleColor,
            Color ringFocusColor,
            Color hudPanelBgColor,
            Color hudCardBgColor,
            Color hudBadgeBgColor,
            Color hudBorderColor,
            Color hudButtonNormalColor,
            Color hudButtonHoverColor,
            Color hudButtonActiveColor,
            Color hudAccentColor)
        {
            Mode = mode;
            ShortLabel = shortLabel;
            DisplayName = displayName;
            CameraBackgroundColor = cameraBackgroundColor;
            EnableFog = enableFog;
            FogColor = fogColor;
            FogStartDistance = fogStartDistance;
            FogEndDistance = fogEndDistance;
            EnableDirectionalLight = enableDirectionalLight;
            DirectionalLightIntensity = directionalLightIntensity;
            DirectionalLightColor = directionalLightColor;
            DirectionalLightEuler = directionalLightEuler;
            AmbientLightColor = ambientLightColor;
            FloorBaseColor = floorBaseColor;
            FloorSmoothness = floorSmoothness;
            FloorMetallic = floorMetallic;
            UseFloorGridTexture = useFloorGridTexture;
            FloorGridLineStrength = floorGridLineStrength;
            BackdropColor = backdropColor;
            RingIdleColor = ringIdleColor;
            RingFocusColor = ringFocusColor;
            HudPanelBgColor = hudPanelBgColor;
            HudCardBgColor = hudCardBgColor;
            HudBadgeBgColor = hudBadgeBgColor;
            HudBorderColor = hudBorderColor;
            HudButtonNormalColor = hudButtonNormalColor;
            HudButtonHoverColor = hudButtonHoverColor;
            HudButtonActiveColor = hudButtonActiveColor;
            HudAccentColor = hudAccentColor;
        }
    }

    /// <summary>
    /// Built-in preset definitions and procedural matte studio grid texture generator
    /// for <see cref="VfxGalleryController"/> environment switching.
    /// </summary>
    public static class VfxGalleryEnvironmentPresets
    {
        public static readonly VfxGalleryEnvironmentPreset Darkroom = new VfxGalleryEnvironmentPreset(
            mode: VfxGalleryEnvironmentMode.Darkroom,
            shortLabel: "Dark",
            displayName: "Darkroom",
            cameraBackgroundColor: Hex(0x05, 0x07, 0x0B),
            enableFog: true,
            fogColor: Hex(0x05, 0x07, 0x0B),
            fogStartDistance: 26f,
            fogEndDistance: 95f,
            enableDirectionalLight: true,
            directionalLightIntensity: 0.35f,
            directionalLightColor: new Color(0.82f, 0.88f, 0.98f, 1.0f),
            directionalLightEuler: new Vector3(48f, -35f, 0f),
            ambientLightColor: new Color(0.08f, 0.09f, 0.12f, 1.0f),
            floorBaseColor: new Color(0.095f, 0.105f, 0.125f, 1.0f),
            floorSmoothness: 0.36f,
            floorMetallic: 0.08f,
            useFloorGridTexture: false,
            floorGridLineStrength: 0.0f,
            backdropColor: new Color(0.052f, 0.058f, 0.075f, 1.0f),
            ringIdleColor: new Color(0.16f, 0.25f, 0.34f, 0.72f),
            ringFocusColor: new Color(0.32f, 0.82f, 1.0f, 1.0f),
            hudPanelBgColor: new Color(0.06f, 0.08f, 0.12f, 0.88f),
            hudCardBgColor: new Color(0.06f, 0.08f, 0.13f, 0.90f),
            hudBadgeBgColor: new Color(0.05f, 0.07f, 0.11f, 0.82f),
            hudBorderColor: new Color(0.24f, 0.34f, 0.46f, 0.48f),
            hudButtonNormalColor: new Color(0.13f, 0.17f, 0.24f, 0.92f),
            hudButtonHoverColor: new Color(0.19f, 0.25f, 0.35f, 0.96f),
            hudButtonActiveColor: new Color(0.12f, 0.40f, 0.56f, 0.96f),
            hudAccentColor: new Color(0.28f, 0.80f, 1.0f, 1.0f));

        public static readonly VfxGalleryEnvironmentPreset NeutralGray = new VfxGalleryEnvironmentPreset(
            mode: VfxGalleryEnvironmentMode.NeutralGray,
            shortLabel: "Gray",
            displayName: "Neutral Gray",
            cameraBackgroundColor: Hex(0x4A, 0x50, 0x5C),
            enableFog: true,
            fogColor: Hex(0x4A, 0x50, 0x5C),
            fogStartDistance: 28f,
            fogEndDistance: 100f,
            enableDirectionalLight: true,
            directionalLightIntensity: 1.10f,
            directionalLightColor: new Color(0.98f, 0.99f, 1.0f, 1.0f),
            directionalLightEuler: new Vector3(46f, -32f, 0f),
            ambientLightColor: new Color(0.30f, 0.33f, 0.38f, 1.0f),
            floorBaseColor: Hex(0x58, 0x60, 0x6E),
            floorSmoothness: 0.18f,
            floorMetallic: 0.02f,
            useFloorGridTexture: true,
            floorGridLineStrength: 0.20f,
            backdropColor: Hex(0x42, 0x48, 0x54),
            ringIdleColor: new Color(0.15f, 0.31f, 0.44f, 0.88f),
            ringFocusColor: new Color(0.10f, 0.72f, 0.96f, 1.0f),
            hudPanelBgColor: new Color(0.05f, 0.07f, 0.11f, 0.93f),
            hudCardBgColor: new Color(0.05f, 0.07f, 0.11f, 0.94f),
            hudBadgeBgColor: new Color(0.05f, 0.07f, 0.11f, 0.90f),
            hudBorderColor: new Color(0.22f, 0.32f, 0.44f, 0.68f),
            hudButtonNormalColor: new Color(0.12f, 0.16f, 0.23f, 0.95f),
            hudButtonHoverColor: new Color(0.18f, 0.25f, 0.35f, 0.98f),
            hudButtonActiveColor: new Color(0.10f, 0.44f, 0.62f, 0.98f),
            hudAccentColor: new Color(0.24f, 0.78f, 1.0f, 1.0f));

        public static readonly VfxGalleryEnvironmentPreset Daylight = new VfxGalleryEnvironmentPreset(
            mode: VfxGalleryEnvironmentMode.Daylight,
            shortLabel: "Day",
            displayName: "Daylight",
            cameraBackgroundColor: Hex(0xB8, 0xCD, 0xE0),
            enableFog: true,
            fogColor: Hex(0xC8, 0xD8, 0xE6),
            fogStartDistance: 30f,
            fogEndDistance: 112f,
            enableDirectionalLight: true,
            directionalLightIntensity: 1.85f,
            directionalLightColor: new Color(1.0f, 0.97f, 0.91f, 1.0f),
            directionalLightEuler: new Vector3(50f, -38f, 0f),
            ambientLightColor: new Color(0.62f, 0.68f, 0.76f, 1.0f),
            floorBaseColor: Hex(0xB6, 0xBD, 0xC4),
            floorSmoothness: 0.14f,
            floorMetallic: 0.0f,
            useFloorGridTexture: true,
            floorGridLineStrength: 0.14f,
            backdropColor: Hex(0xA6, 0xB3, 0xC0),
            ringIdleColor: new Color(0.16f, 0.31f, 0.48f, 0.95f),
            ringFocusColor: new Color(0.02f, 0.42f, 0.78f, 1.0f),
            hudPanelBgColor: new Color(0.04f, 0.06f, 0.10f, 0.96f),
            hudCardBgColor: new Color(0.04f, 0.06f, 0.10f, 0.96f),
            hudBadgeBgColor: new Color(0.04f, 0.06f, 0.10f, 0.94f),
            hudBorderColor: new Color(0.16f, 0.26f, 0.38f, 0.85f),
            hudButtonNormalColor: new Color(0.11f, 0.15f, 0.22f, 0.98f),
            hudButtonHoverColor: new Color(0.17f, 0.24f, 0.35f, 1.0f),
            hudButtonActiveColor: new Color(0.07f, 0.45f, 0.68f, 1.0f),
            hudAccentColor: new Color(0.20f, 0.76f, 1.0f, 1.0f));

        public static VfxGalleryEnvironmentPreset Get(VfxGalleryEnvironmentMode mode)
        {
            switch (mode)
            {
                case VfxGalleryEnvironmentMode.NeutralGray:
                    return NeutralGray;
                case VfxGalleryEnvironmentMode.Daylight:
                    return Daylight;
                case VfxGalleryEnvironmentMode.Darkroom:
                default:
                    return Darkroom;
            }
        }

        public static VfxGalleryEnvironmentMode GetNext(VfxGalleryEnvironmentMode current)
        {
            switch (current)
            {
                case VfxGalleryEnvironmentMode.Darkroom:
                    return VfxGalleryEnvironmentMode.NeutralGray;
                case VfxGalleryEnvironmentMode.NeutralGray:
                    return VfxGalleryEnvironmentMode.Daylight;
                case VfxGalleryEnvironmentMode.Daylight:
                default:
                    return VfxGalleryEnvironmentMode.Darkroom;
            }
        }

        /// <summary>
        /// Creates a clean tileable white-base matte studio grid Texture2D so material _BaseColor
        /// controls the exact floor albedo while rendering crisp 1m scale markings.
        /// </summary>
        public static Texture2D CreateMatteGridTexture(int resolution = 256, float lineDarken = 0.18f)
        {
            int size = Mathf.Clamp(resolution, 64, 512);
            float strength = Mathf.Clamp(lineDarken, 0.02f, 0.5f);

            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "GalleryStudioGridTex",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
                hideFlags = HideFlags.DontSave
            };

            Color[] pixels = new Color[size * size];
            int half = size / 2;
            float majorVal = 1.0f - strength;
            float minorVal = 1.0f - strength * 0.42f;

            for (int y = 0; y < size; y++)
            {
                bool isMajorY = y < 3 || y >= size - 2;
                bool isMinorY = Mathf.Abs(y - half) <= 1;

                for (int x = 0; x < size; x++)
                {
                    bool isMajorX = x < 3 || x >= size - 2;
                    bool isMinorX = Mathf.Abs(x - half) <= 1;

                    float v = 1.0f;
                    if (isMajorX || isMajorY)
                    {
                        v = majorVal;
                    }
                    else if (isMinorX || isMinorY)
                    {
                        v = minorVal;
                    }

                    // Slight micro-grain variation (deterministic) so matte surfaces never look plasticky.
                    int hash = ((x * 73856093) ^ (y * 19349663)) & 255;
                    float grain = (hash / 255f - 0.5f) * 0.018f;
                    float c = Mathf.Clamp01(v + grain);

                    pixels[y * size + x] = new Color(c, c, c, 1.0f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: true, makeNoLongerReadable: false);
            return tex;
        }

        private static Color Hex(byte r, byte g, byte b)
        {
            return new Color(r / 255f, g / 255f, b / 255f, 1.0f);
        }
    }
}
