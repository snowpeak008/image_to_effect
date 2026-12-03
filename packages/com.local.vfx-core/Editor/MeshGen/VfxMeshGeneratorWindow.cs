using System.Text;
using UnityEditor;
using UnityEngine;

namespace Local.VfxCore.Editor.MeshGen
{
    /// <summary>
    /// Editor menu items and interactive parameter tuning window for the 8 standard VFX 3D meshes.
    /// </summary>
    public sealed class VfxMeshGeneratorWindow : EditorWindow
    {
        private string _outputDirectory = VfxMeshGenerator.DefaultOutputDirectory;
        private VfxMeshGenerationConfig _config = new VfxMeshGenerationConfig();
        private Vector2 _scrollPos;
        private readonly bool[] _foldouts = new bool[8];
        private string _lastStatus = string.Empty;

        [MenuItem("VFX Core/Generate Standard VFX Meshes", priority = 10)]
        public static void GenerateStandardMeshesMenu()
        {
            var result = VfxMeshGenerator.GenerateAll(VfxMeshGenerator.DefaultOutputDirectory);
            LogBatchSummary(result);
        }

        [MenuItem("VFX Core/Mesh Generator Window", priority = 11)]
        public static void ShowWindow()
        {
            var window = GetWindow<VfxMeshGeneratorWindow>("VFX Mesh Generator");
            window.minSize = new Vector2(420f, 520f);
            window.Show();
        }

        private void OnEnable()
        {
            if (_config == null)
            {
                _config = new VfxMeshGenerationConfig();
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Standard 3D VFX Mesh Generator (Unity 6)", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Generates clean-UV, unit-normal, tangent-validated 3D VFX meshes with vertex-alpha fades. Existing assets are updated in-place to preserve GUIDs.",
                MessageType.Info);

            EditorGUILayout.BeginHorizontal();
            _outputDirectory = EditorGUILayout.TextField("Output Directory", _outputDirectory);
            if (GUILayout.Button("Reset", GUILayout.Width(60f)))
            {
                _outputDirectory = VfxMeshGenerator.DefaultOutputDirectory;
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Generate All 8 Standard Meshes", GUILayout.Height(28f)))
            {
                var result = VfxMeshGenerator.GenerateAll(_outputDirectory, _config);
                _lastStatus = BuildBatchSummary(result);
                LogBatchSummary(result);
            }

            if (GUILayout.Button("Reset Defaults", GUILayout.Height(28f), GUILayout.Width(110f)))
            {
                _config = new VfxMeshGenerationConfig();
                _lastStatus = "Parameters reset to industrial defaults.";
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(6f);
            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            DrawMeshSection(0, VfxMeshType.FlameDome, "1. FlameDome (Open-Bottom Flame Shell)", () =>
            {
                var p = _config.flameDome;
                p.radialSegments = EditorGUILayout.IntSlider("Radial Segments", p.radialSegments, 8, 96);
                p.heightSegments = EditorGUILayout.IntSlider("Height Segments", p.heightSegments, 4, 64);
                p.radius = EditorGUILayout.FloatField("Radius", p.radius);
                p.height = EditorGUILayout.FloatField("Height", p.height);
                p.bulge = EditorGUILayout.Slider("Bulge", p.bulge, 0.5f, 2.0f);
                p.bottomOpenRatio = EditorGUILayout.Slider("Bottom Open Ratio", p.bottomOpenRatio, 0.15f, 1.0f);
                p.tipSharpness = EditorGUILayout.Slider("Tip Sharpness", p.tipSharpness, 0.5f, 3.0f);
                p.bottomFade = EditorGUILayout.Slider("Bottom Alpha Fade", p.bottomFade, 0f, 0.5f);
                p.topFade = EditorGUILayout.Slider("Top Alpha Fade", p.topFade, 0f, 0.5f);
            });

            DrawMeshSection(1, VfxMeshType.TaperedCone, "2. TaperedCone (Jet / Comet Tail)", () =>
            {
                var p = _config.taperedCone;
                p.radialSegments = EditorGUILayout.IntSlider("Radial Segments", p.radialSegments, 8, 96);
                p.lengthSegments = EditorGUILayout.IntSlider("Length Segments", p.lengthSegments, 1, 64);
                p.bottomRadius = EditorGUILayout.FloatField("Bottom Radius", p.bottomRadius);
                p.topRadius = EditorGUILayout.FloatField("Top Radius", p.topRadius);
                p.length = EditorGUILayout.FloatField("Length", p.length);
                p.midBulge = EditorGUILayout.Slider("Mid Bulge", p.midBulge, -0.3f, 0.5f);
                p.bottomFade = EditorGUILayout.Slider("Bottom Alpha Fade", p.bottomFade, 0f, 0.5f);
                p.topFade = EditorGUILayout.Slider("Top Alpha Fade", p.topFade, 0f, 0.5f);
            });

            DrawMeshSection(2, VfxMeshType.CylinderBeam, "3. CylinderBeam (Beam / Tornado Column)", () =>
            {
                var p = _config.cylinderBeam;
                p.radialSegments = EditorGUILayout.IntSlider("Radial Segments", p.radialSegments, 8, 96);
                p.heightSegments = EditorGUILayout.IntSlider("Height Segments", p.heightSegments, 1, 64);
                p.bottomRadius = EditorGUILayout.FloatField("Bottom Radius", p.bottomRadius);
                p.topRadius = EditorGUILayout.FloatField("Top Radius", p.topRadius);
                p.height = EditorGUILayout.FloatField("Height", p.height);
                p.centered = EditorGUILayout.Toggle("Center Vertically", p.centered);
                p.bottomFade = EditorGUILayout.Slider("Bottom Alpha Fade", p.bottomFade, 0f, 0.5f);
                p.topFade = EditorGUILayout.Slider("Top Alpha Fade", p.topFade, 0f, 0.5f);
            });

            DrawMeshSection(3, VfxMeshType.ArcSlash, "4. ArcSlash (Curved Weapon Slash Ribbon)", () =>
            {
                var p = _config.arcSlash;
                p.arcSegments = EditorGUILayout.IntSlider("Arc Segments", p.arcSegments, 8, 128);
                p.radialSegments = EditorGUILayout.IntSlider("Radial Segments", p.radialSegments, 1, 16);
                p.arcAngleDegrees = EditorGUILayout.Slider("Arc Angle (deg)", p.arcAngleDegrees, 30f, 360f);
                p.innerRadius = EditorGUILayout.FloatField("Inner Radius", p.innerRadius);
                p.outerRadius = EditorGUILayout.FloatField("Outer Radius", p.outerRadius);
                p.outerEdgeLift = EditorGUILayout.Slider("Outer Edge Lift", p.outerEdgeLift, -0.5f, 0.8f);
                p.midArchHeight = EditorGUILayout.Slider("Mid Arch Height", p.midArchHeight, -0.3f, 0.5f);
                p.tailFade = EditorGUILayout.Slider("Tail Alpha Fade", p.tailFade, 0f, 0.5f);
                p.headFade = EditorGUILayout.Slider("Head Alpha Fade", p.headFade, 0f, 0.5f);
                p.innerEdgeFade = EditorGUILayout.Slider("Inner Edge Fade", p.innerEdgeFade, 0f, 0.5f);
            });

            DrawMeshSection(4, VfxMeshType.ShockwaveRing, "5. ShockwaveRing (360 Shockwave Ring)", () =>
            {
                var p = _config.shockwaveRing;
                p.radialSegments = EditorGUILayout.IntSlider("Radial Segments", p.radialSegments, 12, 128);
                p.ringSegments = EditorGUILayout.IntSlider("Ring Segments", p.ringSegments, 1, 24);
                p.innerRadius = EditorGUILayout.FloatField("Inner Radius", p.innerRadius);
                p.outerRadius = EditorGUILayout.FloatField("Outer Radius", p.outerRadius);
                p.outerLift = EditorGUILayout.Slider("Outer Lift", p.outerLift, -0.5f, 0.8f);
                p.archHeight = EditorGUILayout.Slider("Arch Height", p.archHeight, -0.3f, 0.5f);
                p.innerFade = EditorGUILayout.Slider("Inner Alpha Fade", p.innerFade, 0f, 0.5f);
                p.outerFade = EditorGUILayout.Slider("Outer Alpha Fade", p.outerFade, 0f, 0.5f);
            });

            DrawMeshSection(5, VfxMeshType.TwistedRibbon, "6. TwistedRibbon (Helical Energy Ribbon)", () =>
            {
                var p = _config.twistedRibbon;
                p.lengthSegments = EditorGUILayout.IntSlider("Length Segments", p.lengthSegments, 12, 192);
                p.widthSegments = EditorGUILayout.IntSlider("Width Segments", p.widthSegments, 1, 12);
                p.height = EditorGUILayout.FloatField("Height", p.height);
                p.bottomRadius = EditorGUILayout.FloatField("Bottom Radius", p.bottomRadius);
                p.topRadius = EditorGUILayout.FloatField("Top Radius", p.topRadius);
                p.turns = EditorGUILayout.Slider("Helix Turns", p.turns, 0.25f, 6.0f);
                p.ribbonWidth = EditorGUILayout.FloatField("Ribbon Width", p.ribbonWidth);
                p.ribbonTwistDegrees = EditorGUILayout.Slider("Ribbon Twist (deg)", p.ribbonTwistDegrees, -720f, 720f);
                p.startFade = EditorGUILayout.Slider("Start Alpha Fade", p.startFade, 0f, 0.5f);
                p.endFade = EditorGUILayout.Slider("End Alpha Fade", p.endFade, 0f, 0.5f);
                p.edgeFade = EditorGUILayout.Slider("Edge Alpha Fade", p.edgeFade, 0f, 0.5f);
            });

            DrawMeshSection(6, VfxMeshType.IceSpikeCrystal, "7. IceSpikeCrystal (Hard-Edge Crystal Spike)", () =>
            {
                var p = _config.iceSpikeCrystal;
                p.sides = EditorGUILayout.IntSlider("Facet Sides", p.sides, 3, 12);
                p.tiers = EditorGUILayout.IntSlider("Tiers", p.tiers, 1, 8);
                p.baseRadius = EditorGUILayout.FloatField("Base Radius", p.baseRadius);
                p.height = EditorGUILayout.FloatField("Height", p.height);
                p.irregularity = EditorGUILayout.Slider("Irregularity", p.irregularity, 0f, 0.45f);
                p.tipTaper = EditorGUILayout.Slider("Tip Taper", p.tipTaper, 0.1f, 0.8f);
                p.seed = EditorGUILayout.IntField("Random Seed", p.seed);
                p.capBottom = EditorGUILayout.Toggle("Cap Bottom", p.capBottom);
                p.bottomFade = EditorGUILayout.Slider("Bottom Alpha Fade", p.bottomFade, 0f, 0.5f);
            });

            DrawMeshSection(7, VfxMeshType.HemisphereShield, "8. HemisphereShield (Energy Shield Dome)", () =>
            {
                var p = _config.hemisphereShield;
                p.longitudeSegments = EditorGUILayout.IntSlider("Longitude Segments", p.longitudeSegments, 8, 96);
                p.latitudeSegments = EditorGUILayout.IntSlider("Latitude Segments", p.latitudeSegments, 3, 48);
                p.radius = EditorGUILayout.FloatField("Radius", p.radius);
                p.uvMode = (HemisphereUvMode)EditorGUILayout.EnumPopup("UV Projection", p.uvMode);
                p.bottomFade = EditorGUILayout.Slider("Bottom Rim Fade", p.bottomFade, 0f, 0.5f);
            });

            EditorGUILayout.EndScrollView();

            if (!string.IsNullOrEmpty(_lastStatus))
            {
                EditorGUILayout.Space(6f);
                EditorGUILayout.HelpBox(_lastStatus, MessageType.None);
            }
        }

        private void DrawMeshSection(int index, VfxMeshType type, string title, System.Action drawBody)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            _foldouts[index] = EditorGUILayout.Foldout(_foldouts[index], title, true);
            if (GUILayout.Button("Generate", GUILayout.Width(80f)))
            {
                var item = VfxMeshGenerator.GenerateSingle(type, _outputDirectory, _config);
                _lastStatus = item.Succeeded
                    ? $"Generated {item.AssetPath} ({item.Validation.VertexCount} verts, {item.Validation.TriangleCount} tris)."
                    : $"Failed {type}: {string.Join("; ", item.Validation.Errors)}";
                Debug.Log($"[VfxMeshGenerator] {_lastStatus}");
            }
            EditorGUILayout.EndHorizontal();

            if (_foldouts[index])
            {
                EditorGUI.indentLevel++;
                drawBody();
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.EndVertical();
        }

        private static string BuildBatchSummary(VfxMeshGenerationBatchResult batch)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Output: {batch.OutputDirectory} (AllSucceeded={batch.AllSucceeded})");
            foreach (var item in batch.Items)
            {
                string status = item.Succeeded ? "OK" : "FAIL";
                int verts = item.Validation?.VertexCount ?? 0;
                int tris = item.Validation?.TriangleCount ?? 0;
                sb.AppendLine($"- {item.MeshType}: {status} | {verts} verts, {tris} tris -> {item.AssetPath}");
            }

            return sb.ToString().TrimEnd();
        }

        private static void LogBatchSummary(VfxMeshGenerationBatchResult batch)
        {
            string msg = BuildBatchSummary(batch);
            if (batch.AllSucceeded)
            {
                Debug.Log($"[VfxMeshGenerator]\n{msg}");
            }
            else
            {
                Debug.LogError($"[VfxMeshGenerator]\n{msg}");
            }
        }
    }
}
