using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using VFXForge.Core.Layer1;
using VFXForge.Core.Layer2;
using VFXForge.Core.Layer3;
using VFXForge.Core.Layer4;
using VFXForge.Core.Layer7;

namespace VFXForge.Editor.Workbench
{
    /// <summary>
    /// VFX-Forge Studio Workbench (Window &gt; VFX-Forge &gt; Studio Workbench).
    /// Three-pane production visual editor:
    ///   Left Pane   : 6-Archetype Recipe Browser + Keyword Search + Same-Family Layer 3 Style Switcher
    ///   Center Pane : Live Dual-Lighting &amp; 3-Surface Preview Viewport + Timeline Scrubber + All 39 Parameter Controls
    ///   Right Pane  : Real-time Layer 4 Validator + Layer 7 Performance Budget Dashboard + C# / JSON / 20fps Video Tools
    /// </summary>
    public sealed class VfxStudioWorkbenchWindow : EditorWindow
    {
        private VfxWorkbenchController _controller;

        private string _searchQuery = string.Empty;
        private Vector2 _leftScroll;
        private Vector2 _centerScroll;
        private Vector2 _rightScroll;
        private Vector2 _snippetScroll;

        private bool _isPlayingPreview;
        private double _lastEditorTime;

        private readonly Dictionary<VfxArchetype, bool> _archetypeFoldouts = new Dictionary<VfxArchetype, bool>();
        private readonly Dictionary<string, bool> _paramCategoryFoldouts = new Dictionary<string, bool>
        {
            [VfxParameterSchemaRegistry.CategorySpatial] = true,
            [VfxParameterSchemaRegistry.CategoryTiming] = true,
            [VfxParameterSchemaRegistry.CategoryVisual] = true,
            [VfxParameterSchemaRegistry.CategoryShader] = true,
            [VfxParameterSchemaRegistry.CategoryPhysics] = false,
            [VfxParameterSchemaRegistry.CategoryFeedback] = false,
            [VfxParameterSchemaRegistry.CategoryQuality] = true,
            [VfxParameterSchemaRegistry.CategoryGameplay] = false
        };

        private static readonly string[] OrderedCategories =
        {
            VfxParameterSchemaRegistry.CategorySpatial,
            VfxParameterSchemaRegistry.CategoryTiming,
            VfxParameterSchemaRegistry.CategoryVisual,
            VfxParameterSchemaRegistry.CategoryShader,
            VfxParameterSchemaRegistry.CategoryPhysics,
            VfxParameterSchemaRegistry.CategoryFeedback,
            VfxParameterSchemaRegistry.CategoryQuality,
            VfxParameterSchemaRegistry.CategoryGameplay
        };

        [MenuItem("Window/VFX-Forge/Studio Workbench")]
        public static void OpenWindow()
        {
            var win = GetWindow<VfxStudioWorkbenchWindow>("VFX-Forge Studio Workbench");
            win.minSize = new Vector2(1180f, 680f);
            win.Show();
        }

        private void OnEnable()
        {
            foreach (VfxArchetype arch in Enum.GetValues(typeof(VfxArchetype)))
            {
                if (!_archetypeFoldouts.ContainsKey(arch)) _archetypeFoldouts[arch] = true;
            }

            _controller = new VfxWorkbenchController();
            _controller.RefreshCatalog();
            if (_controller.SelectedRecipeEntry != null)
            {
                _controller.RebuildPreviewInstance();
            }

            _lastEditorTime = EditorApplication.timeSinceStartup;
            EditorApplication.update += OnEditorUpdate;
        }

        private void OnDisable()
        {
            EditorApplication.update -= OnEditorUpdate;
            _isPlayingPreview = false;
            if (_controller != null)
            {
                _controller.Dispose();
                _controller = null;
            }
        }

        private void OnEditorUpdate()
        {
            if (!_isPlayingPreview || _controller == null || _controller.SelectedRecipe == null) return;
            double now = EditorApplication.timeSinceStartup;
            float dt = Mathf.Clamp((float)(now - _lastEditorTime), 0f, 0.1f);
            _lastEditorTime = now;

            float nextT = _controller.PreviewTimeSeconds + dt;
            if (nextT > _controller.PreviewDurationSeconds) nextT = 0f;
            _controller.SimulatePreviewAt(nextT);
            Repaint();
        }

        private void OnGUI()
        {
            if (_controller == null)
            {
                _controller = new VfxWorkbenchController();
                _controller.RefreshCatalog();
            }

            DrawTopToolbar();

            EditorGUILayout.BeginHorizontal();
            DrawLeftPane();
            DrawCenterPane();
            DrawRightPane();
            EditorGUILayout.EndHorizontal();

            DrawStatusBar();
        }

        private void DrawTopToolbar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Label("VFX-Forge Studio Workbench v1.0", EditorStyles.boldLabel, GUILayout.Width(220f));

            if (GUILayout.Button("Refresh Catalog", EditorStyles.toolbarButton, GUILayout.Width(110f)))
            {
                _controller.RefreshCatalog();
                if (_controller.SelectedRecipeEntry != null) _controller.RebuildPreviewInstance();
            }

            GUILayout.FlexibleSpace();
            int recipeCount = _controller.AllRecipes.Count;
            int styleCount = _controller.AllStyles.Count;
            int paramCount = VfxParameterSchemaRegistry.GetAllDescriptors().Count;
            GUILayout.Label($"6 Archetypes | {recipeCount} Recipes | {styleCount} Styles | {paramCount} Runtime Params", EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();
        }

        // =========================================================================
        // LEFT PANE: 6-ARCHETYPE RECIPE BROWSER + SAME-FAMILY STYLE SWITCHER
        // =========================================================================

        private void DrawLeftPane()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.Width(275f), GUILayout.ExpandHeight(true));
            GUILayout.Label("1. Full-Spectrum Recipes (6 Archetypes)", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();
            _searchQuery = EditorGUILayout.TextField(_searchQuery, EditorStyles.toolbarSearchField);
            if (GUILayout.Button("X", EditorStyles.toolbarButton, GUILayout.Width(22f)))
            {
                _searchQuery = string.Empty;
                GUI.FocusControl(null);
            }
            EditorGUILayout.EndHorizontal();

            _leftScroll = EditorGUILayout.BeginScrollView(_leftScroll, GUILayout.ExpandHeight(true));

            foreach (VfxArchetype arch in Enum.GetValues(typeof(VfxArchetype)))
            {
                var entries = _controller.GetRecipesForArchetype(arch, _searchQuery);
                bool open = _archetypeFoldouts.TryGetValue(arch, out bool cur) && cur;
                open = EditorGUILayout.Foldout(open, $"{arch} ({entries.Count})", true, EditorStyles.foldoutHeader);
                _archetypeFoldouts[arch] = open;

                if (!open) continue;
                EditorGUI.indentLevel++;
                for (int i = 0; i < entries.Count; i++)
                {
                    var e = entries[i];
                    bool isSelected = _controller.SelectedRecipeEntry == e;
                    Color prevBg = GUI.backgroundColor;
                    if (isSelected) GUI.backgroundColor = new Color(0.32f, 0.62f, 0.95f, 1f);

                    string badge = e.layer4Passed ? "[L4 OK]" : "[L4 ERR]";
                    if (GUILayout.Button($"{e.recipe.displayName}\n{e.recipe.recipeId} {badge}",
                            EditorStyles.miniButtonLeft, GUILayout.Height(34f)))
                    {
                        _controller.SelectRecipe(e, rebuildPreview: true);
                    }
                    GUI.backgroundColor = prevBg;
                }
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.Space(8f);
            GUILayout.Label("Same-Family Style Profiles (Layer 3)", EditorStyles.boldLabel);
            if (_controller.SelectedRecipe != null)
            {
                EditorGUILayout.LabelField($"Locked Family: {_controller.SelectedRecipe.styleFamily}", EditorStyles.miniLabel);
            }

            var styles = _controller.GetStylesForRecipe(_controller.SelectedRecipe, compatibleOnly: false);
            for (int i = 0; i < styles.Count; i++)
            {
                var st = styles[i];
                bool isCurrent = _controller.SelectedStyleProfile == st.profile;
                using (new EditorGUI.DisabledScope(!st.isCompatible))
                {
                    Color prevBg = GUI.backgroundColor;
                    if (isCurrent) GUI.backgroundColor = new Color(0.28f, 0.78f, 0.45f, 1f);
                    string label = st.isCompatible
                        ? $"{st.profile.displayName} ({st.profile.profileId})"
                        : $"[Locked: {st.profile.styleFamily}] {st.profile.displayName}";
                    if (GUILayout.Button(label, EditorStyles.miniButton))
                    {
                        if (!_controller.TrySelectStyleProfile(st.profile, out string reason, rebuildPreview: true))
                        {
                            EditorUtility.DisplayDialog("Layer 3 Style Family Guard", reason, "OK");
                        }
                    }
                    GUI.backgroundColor = prevBg;
                }
            }

            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        // =========================================================================
        // CENTER PANE: LIVE PREVIEW CONTROLLER + ALL 39 PARAMETER CONTROLS
        // =========================================================================

        private void DrawCenterPane()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));

            // 1. Live Preview Controls (Dual Lighting + 3 Surfaces + Timeline)
            GUILayout.Label("2. Live Preview & 39-Parameter Workbench", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("Scene:", GUILayout.Width(46f));
            if (GUILayout.Toggle(_controller.ActiveScenePreset == VfxWorkbenchScenePreset.DarkGothicDungeon_Iso50,
                    "DarkGothicDungeon (50° Iso)", EditorStyles.miniButtonLeft))
            {
                if (_controller.ActiveScenePreset != VfxWorkbenchScenePreset.DarkGothicDungeon_Iso50)
                    _controller.SetScenePreset(VfxWorkbenchScenePreset.DarkGothicDungeon_Iso50);
            }
            if (GUILayout.Toggle(_controller.ActiveScenePreset == VfxWorkbenchScenePreset.BrightCombatCourtyard_Action3Quarter,
                    "BrightCombatCourtyard (3/4 Action)", EditorStyles.miniButtonRight))
            {
                if (_controller.ActiveScenePreset != VfxWorkbenchScenePreset.BrightCombatCourtyard_Action3Quarter)
                    _controller.SetScenePreset(VfxWorkbenchScenePreset.BrightCombatCourtyard_Action3Quarter);
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("Surface:", GUILayout.Width(52f));
            if (GUILayout.Button("Test Wall (-X)", EditorStyles.miniButtonLeft))
                _controller.SetSurfaceTestMode(VfxSurfaceTestMode.WallMinusX);
            if (GUILayout.Button("Test 45° Slope", EditorStyles.miniButtonMid))
                _controller.SetSurfaceTestMode(VfxSurfaceTestMode.Slope45Deg);
            if (GUILayout.Button("Test Ground (+Y)", EditorStyles.miniButtonRight))
                _controller.SetSurfaceTestMode(VfxSurfaceTestMode.GroundPlusY);
            EditorGUILayout.EndHorizontal();

            // Live Viewport RenderTexture
            Rect previewRect = GUILayoutUtility.GetRect(360f, 220f, GUILayout.ExpandWidth(true));
            if (_controller.PreviewRenderTexture != null)
            {
                EditorGUI.DrawPreviewTexture(previewRect, _controller.PreviewRenderTexture, null, ScaleMode.ScaleToFit);
            }
            else
            {
                EditorGUI.DrawRect(previewRect, new Color(0.10f, 0.11f, 0.14f, 1f));
                GUI.Label(previewRect, "Select a recipe to initialize live URP 17 preview.", EditorStyles.centeredGreyMiniLabel);
            }

            // Deterministic Timeline Scrubber + Play/Pause
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(_isPlayingPreview ? "Pause" : "Play", GUILayout.Width(64f)))
            {
                _isPlayingPreview = !_isPlayingPreview;
                _lastEditorTime = EditorApplication.timeSinceStartup;
            }
            float dur = _controller.PreviewDurationSeconds;
            float newT = EditorGUILayout.Slider($"Timeline t (0..{dur:F2}s)", _controller.PreviewTimeSeconds, 0f, dur);
            if (!Mathf.Approximately(newT, _controller.PreviewTimeSeconds))
            {
                _isPlayingPreview = false;
                _controller.SimulatePreviewAt(newT);
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("64 Exposed Runtime Parameters (8 Domains, Safe Clamped)", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Reset All to Defaults", GUILayout.Width(150f)))
            {
                _controller.ResetParametersToRecipeDefaults(applyToPreview: true);
            }
            EditorGUILayout.EndHorizontal();

            // 2. Dynamic 64-Parameter Inspector grouped into 8 Categories
            _centerScroll = EditorGUILayout.BeginScrollView(_centerScroll, GUILayout.ExpandHeight(true));
            var allDescriptors = VfxParameterSchemaRegistry.GetAllDescriptors();
            var block = _controller.WorkingParameters;

            for (int c = 0; c < OrderedCategories.Length; c++)
            {
                string cat = OrderedCategories[c];
                bool open = !_paramCategoryFoldouts.TryGetValue(cat, out bool v) || v;
                open = EditorGUILayout.Foldout(open, cat, true, EditorStyles.foldoutHeader);
                _paramCategoryFoldouts[cat] = open;
                if (!open) continue;

                for (int i = 0; i < allDescriptors.Count; i++)
                {
                    var d = allDescriptors[i];
                    if (!string.Equals(d.category, cat, StringComparison.Ordinal)) continue;
                    DrawSingleParameterControl(d, in block);
                }
            }

            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        private void DrawSingleParameterControl(VfxParameterDescriptor d, in VfxParameterBlock block)
        {
            bool overridden = block.HasOverride(d.id);

            EditorGUILayout.BeginHorizontal();
            GUIContent label = new GUIContent(
                (overridden ? "* " : "  ") + d.id,
                $"{d.description}\nRange: [{d.minValue}, {d.maxValue}] ({d.unit})");

            switch (d.type)
            {
                case VfxParamType.Float:
                {
                    block.TryGetFloat(d.id, out float cur);
                    float next = EditorGUILayout.Slider(label, cur, d.minValue, d.maxValue);
                    if (!Mathf.Approximately(next, cur))
                    {
                        _controller.SetFloatParameter(d.id, next, applyToPreview: true);
                    }
                    break;
                }
                case VfxParamType.Int:
                {
                    block.TryGetInt(d.id, out int cur);
                    int next = EditorGUILayout.IntField(label, cur);
                    next = Mathf.Clamp(next, (int)d.minValue, (int)Mathf.Min(int.MaxValue, d.maxValue));
                    if (next != cur)
                    {
                        _controller.SetIntParameter(d.id, next, applyToPreview: true);
                    }
                    break;
                }
                case VfxParamType.Bool:
                {
                    block.TryGetBool(d.id, out bool cur);
                    bool next = EditorGUILayout.Toggle(label, cur);
                    if (next != cur)
                    {
                        _controller.SetBoolParameter(d.id, next, applyToPreview: true);
                    }
                    break;
                }
                case VfxParamType.Color:
                case VfxParamType.ColorHdr:
                {
                    block.TryGetColor(d.id, out Color cur);
                    bool hdr = d.type == VfxParamType.ColorHdr;
                    Color next = EditorGUILayout.ColorField(label, cur, showEyedropper: true, showAlpha: true, hdr: hdr);
                    if (next != cur)
                    {
                        _controller.SetColorParameter(d.id, next, applyToPreview: true);
                    }
                    break;
                }
                case VfxParamType.Enum:
                {
                    block.TryGetInt(d.id, out int cur);
                    Enum enumVal = d.id == VfxParamId.BillboardMode
                        ? (Enum)(VfxBillboardMode)cur
                        : (d.id == VfxParamId.SurfaceKind
                            ? (Enum)(VfxSurfaceKind)cur
                            : (d.id == VfxParamId.QualityPreset
                                ? (Enum)(VfxQualityPreset)cur
                                : (Enum)(VfxLodTier)cur));
                    Enum nextEnum = EditorGUILayout.EnumPopup(label, enumVal);
                    int nextInt = Convert.ToInt32(nextEnum);
                    if (nextInt != cur)
                    {
                        _controller.SetIntParameter(d.id, nextInt, applyToPreview: true);
                    }
                    break;
                }
            }

            using (new EditorGUI.DisabledScope(!overridden))
            {
                if (GUILayout.Button("R", EditorStyles.miniButton, GUILayout.Width(22f)))
                {
                    _controller.ClearSingleOverride(d.id, applyToPreview: true);
                }
            }
            EditorGUILayout.EndHorizontal();
        }

        // =========================================================================
        // RIGHT PANE: LAYER 4 + LAYER 7 DASHBOARD + C# / JSON / VIDEO TOOLS
        // =========================================================================

        private void DrawRightPane()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.Width(340f), GUILayout.ExpandHeight(true));
            _rightScroll = EditorGUILayout.BeginScrollView(_rightScroll, GUILayout.ExpandHeight(true));

            GUILayout.Label("3. Hard Gates & Code/AI Interop", EditorStyles.boldLabel);

            // Layer 4 CompositionRuleValidator
            DrawLayer4Dashboard();
            EditorGUILayout.Space(8f);

            // Layer 7 PerformanceBudgetGate
            DrawLayer7Dashboard();
            EditorGUILayout.Space(8f);

            // C# Zero-GC Snippet + Copy + JSON + 20fps Video
            GUILayout.Label("Programmer & AI Interop", EditorStyles.boldLabel);
            string snippet = _controller.GenerateCSharpSnippet();

            _snippetScroll = EditorGUILayout.BeginScrollView(_snippetScroll, GUILayout.Height(175f));
            EditorGUILayout.TextArea(snippet, EditorStyles.textArea, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();

            if (GUILayout.Button("Copy C# Play(...) Snippet", GUILayout.Height(26f)))
            {
                EditorGUIUtility.systemCopyBuffer = snippet;
                Debug.Log("[VFX-Forge Studio Workbench] Copied C# snippet to clipboard.");
            }

            if (GUILayout.Button("Export Standard Recipe JSON -> Examples/Recipes/", GUILayout.Height(26f)))
            {
                if (_controller.SelectedRecipe != null)
                {
                    string outPath = _controller.ExportCurrentRecipeToJson(null, out _);
                    Debug.Log($"[VFX-Forge Studio Workbench] Exported JSON: {outPath}");
                }
            }

            if (GUILayout.Button("Export 20fps Review Video Frames", GUILayout.Height(26f)))
            {
                if (_controller.SelectedRecipe != null)
                {
                    string outDir = Path.Combine(
                        VfxWorkbenchController.GetForgeRoot(),
                        "Reports",
                        "workbench_captures",
                        _controller.SelectedRecipe.recipeId);
                    int frames = _controller.ExportPreview20FpsFrames(outDir);
                    Debug.Log($"[VFX-Forge Studio Workbench] Captured {frames} frames at 20fps -> {outDir}");
                    EditorUtility.RevealInFinder(outDir);
                }
            }

            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        private void DrawLayer4Dashboard()
        {
            var l4 = _controller.LastLayer4Report ?? _controller.ValidateCurrentRecipe();
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("Layer 4 CompositionRuleValidator", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            DrawBadge(l4 != null && l4.passed ? "PASS" : "FAIL", l4 != null && l4.passed);
            EditorGUILayout.EndHorizontal();

            if (l4 != null && l4.issues != null && l4.issues.Count > 0)
            {
                for (int i = 0; i < l4.issues.Count; i++)
                {
                    var iss = l4.issues[i];
                    MessageType mt = iss.severity == ValidationSeverity.Error
                        ? MessageType.Error
                        : (iss.severity == ValidationSeverity.Warning ? MessageType.Warning : MessageType.Info);
                    EditorGUILayout.HelpBox($"[{iss.ruleCode}] {iss.message}", mt);
                }
            }
            else
            {
                EditorGUILayout.LabelField("All spatial lock (1.0~1.3x), style-family & mass hierarchy rules passed.", EditorStyles.wordWrappedMiniLabel);
            }
            EditorGUILayout.EndVertical();
        }

        private void DrawLayer7Dashboard()
        {
            var l7 = _controller.LastLayer7Report ?? _controller.EvaluateCurrentBudget();
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("Layer 7 PerformanceBudgetGate", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            bool passed = l7 != null && string.Equals(l7.verdict, "PASS", StringComparison.OrdinalIgnoreCase);
            DrawBadge(l7 != null ? l7.verdict : "N/A", passed);
            EditorGUILayout.EndHorizontal();

            if (l7 == null)
            {
                EditorGUILayout.LabelField("No live preview instance active.", EditorStyles.miniLabel);
            }
            else
            {
                int triLimit = (_controller.SelectedRecipe != null &&
                                (_controller.SelectedRecipe.archetype == VfxArchetype.Burst_Impact ||
                                 _controller.SelectedRecipe.archetype == VfxArchetype.Continuous_Fluid_Env))
                    ? PerformanceBudgetGate.MaxTrianglesBurst
                    : PerformanceBudgetGate.MaxTrianglesCompact;

                DrawMetricBar("Triangles", l7.totalTriangles, triLimit, $"{l7.totalTriangles} / {triLimit}");
                DrawMetricBar("Est. Batches", l7.estimatedBatches, PerformanceBudgetGate.MaxBatches, $"{l7.estimatedBatches} / {PerformanceBudgetGate.MaxBatches}");
                DrawMetricBar("Active Particles", l7.activeParticlesPeak, PerformanceBudgetGate.MaxActiveParticles, $"{l7.activeParticlesPeak} / {PerformanceBudgetGate.MaxActiveParticles}");
                DrawMetricBar("Texture VRAM (MB)", l7.estimatedTextureVramMB, PerformanceBudgetGate.MaxTextureVramMB, $"{l7.estimatedTextureVramMB:F2} / {PerformanceBudgetGate.MaxTextureVramMB:F1} MB");
                EditorGUILayout.LabelField($"Pink Materials: {l7.pinkErrorMaterialCount} | Unique Textures: {l7.uniqueTextureCount}", EditorStyles.miniLabel);
            }
            EditorGUILayout.EndVertical();
        }

        private static void DrawMetricBar(string title, float actual, float limit, string text)
        {
            float ratio = limit > 0f ? Mathf.Clamp01(actual / limit) : 0f;
            Rect r = GUILayoutUtility.GetRect(18f, 18f, GUILayout.ExpandWidth(true));
            EditorGUI.ProgressBar(r, ratio, $"{title}: {text}");
        }

        private static void DrawBadge(string text, bool isPass)
        {
            Color prev = GUI.backgroundColor;
            GUI.backgroundColor = isPass ? new Color(0.18f, 0.72f, 0.34f, 1f) : new Color(0.84f, 0.22f, 0.22f, 1f);
            GUILayout.Box(text, EditorStyles.miniButton, GUILayout.Width(54f));
            GUI.backgroundColor = prev;
        }

        private void DrawStatusBar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Label($"Status: {_controller.LastStatusMessage}", EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();
        }
    }
}
