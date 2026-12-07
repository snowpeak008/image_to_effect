using UnityEngine;

namespace VFXForge.Core.Layer6
{
    public enum ArenaLightingMode
    {
        DarkGothicDungeon = 0,
        BrightCombatCourtyard = 1
    }

    public enum ArenaCameraMode
    {
        IsometricARPG_50Deg = 0,
        ActionThirdPerson_3Quarter = 1
    }

    /// <summary>
    /// Layer 6 Render Adapter Preset governing URP 17 lighting, ACES/Bloom, and camera framing.
    /// </summary>
    [CreateAssetMenu(fileName = "RenderAdapterPreset", menuName = "VFX-Forge/Layer 6/Render Adapter Preset")]
    public class RenderAdapterPreset : ScriptableObject
    {
        public ArenaLightingMode lightingMode = ArenaLightingMode.DarkGothicDungeon;
        public ArenaCameraMode cameraMode = ArenaCameraMode.IsometricARPG_50Deg;

        [Header("Lighting")]
        public Color directionalColor = new Color(0.75f, 0.80f, 1.0f, 1f);
        public float directionalIntensity = 0.85f;
        public Vector3 directionalEuler = new Vector3(52f, -38f, 0f);
        public Color ambientSkyColor = new Color(0.08f, 0.09f, 0.13f, 1f);
        public Color ambientEquatorColor = new Color(0.05f, 0.05f, 0.07f, 1f);
        public Color ambientGroundColor = new Color(0.03f, 0.03f, 0.04f, 1f);
        public Color cameraBackgroundColor = new Color(0.035f, 0.04f, 0.055f, 1f);

        [Header("Post-Processing (URP 17 ACES + Controlled Bloom)")]
        public bool enableACES = true;
        [Range(0.8f, 2.0f)] public float bloomThreshold = 1.15f;
        [Range(0.0f, 0.6f)] public float bloomIntensity = 0.30f;
        [Range(0.3f, 0.85f)] public float bloomScatter = 0.65f;
        public float postExposure = 0.0f;

        [Header("Camera Framing")]
        public float fieldOfView = 38f;
        public Vector3 targetOffset = new Vector3(0f, 0.9f, 0f);
        public float cameraDistance = 7.2f;

        public static RenderAdapterPreset CreateRuntimePreset(ArenaLightingMode lighting, ArenaCameraMode camera)
        {
            var preset = CreateInstance<RenderAdapterPreset>();
            preset.lightingMode = lighting;
            preset.cameraMode = camera;

            if (lighting == ArenaLightingMode.DarkGothicDungeon)
            {
                preset.directionalColor = new Color(0.68f, 0.76f, 0.98f, 1f);
                preset.directionalIntensity = 0.75f;
                preset.directionalEuler = new Vector3(52f, -35f, 0f);
                preset.ambientSkyColor = new Color(0.07f, 0.08f, 0.12f, 1f);
                preset.ambientEquatorColor = new Color(0.045f, 0.045f, 0.065f, 1f);
                preset.ambientGroundColor = new Color(0.025f, 0.025f, 0.035f, 1f);
                preset.cameraBackgroundColor = new Color(0.03f, 0.035f, 0.05f, 1f);
                preset.bloomThreshold = 1.15f;
                preset.bloomIntensity = 0.30f;
            }
            else
            {
                preset.directionalColor = new Color(1.0f, 0.96f, 0.88f, 1f);
                preset.directionalIntensity = 2.6f;
                preset.directionalEuler = new Vector3(48f, -32f, 0f);
                preset.ambientSkyColor = new Color(0.45f, 0.56f, 0.72f, 1f);
                preset.ambientEquatorColor = new Color(0.34f, 0.36f, 0.38f, 1f);
                preset.ambientGroundColor = new Color(0.20f, 0.19f, 0.18f, 1f);
                preset.cameraBackgroundColor = new Color(0.42f, 0.52f, 0.65f, 1f);
                preset.bloomThreshold = 1.20f;
                preset.bloomIntensity = 0.22f;
            }

            if (camera == ArenaCameraMode.IsometricARPG_50Deg)
            {
                preset.fieldOfView = 36f;
                preset.cameraDistance = 7.8f;
                preset.targetOffset = new Vector3(0f, 0.85f, 0f);
            }
            else
            {
                preset.fieldOfView = 42f;
                preset.cameraDistance = 5.4f;
                preset.targetOffset = new Vector3(0f, 1.05f, 0f);
            }

            return preset;
        }
    }
}
