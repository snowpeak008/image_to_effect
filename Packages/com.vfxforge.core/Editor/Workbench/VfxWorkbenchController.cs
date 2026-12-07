using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using VFXForge.Core.Layer1;
using VFXForge.Core.Layer2;
using VFXForge.Core.Layer3;
using VFXForge.Core.Layer4;
using VFXForge.Core.Layer5;
using VFXForge.Core.Layer6;
using VFXForge.Core.Layer7;
using VFXForge.Editor.Layer2;

namespace VFXForge.Editor.Workbench
{
    public enum VfxWorkbenchScenePreset
    {
        DarkGothicDungeon_Iso50 = 0,
        BrightCombatCourtyard_Action3Quarter = 1
    }

    public enum VfxSurfaceTestMode
    {
        GroundPlusY = 0,
        WallMinusX = 1,
        Slope45Deg = 2
    }

    public sealed class VfxWorkbenchRecipeEntry
    {
        public VfxRecipeAsset recipe;
        public string assetPath;
        public string prefabPath;
        public bool layer4Passed;
    }

    public sealed class VfxWorkbenchStyleEntry
    {
        public BoundedStyleProfile profile;
        public string assetPath;
        public bool isCompatible;
    }

    /// <summary>
    /// Pure business-logic controller for the VFX-Forge Studio Workbench Editor window.
    /// Handles 6-archetype catalog scanning, same-family Layer 3 style filtering, 39-parameter live editing,
    /// deterministic timeline/surface preview simulation, Layer 4 &amp; Layer 7 live diagnostics,
    /// zero-GC C# snippet generation, JSON export, and deterministic 20fps frame export.
    /// Kept cleanly decoupled from IMGUI so NUnit EditMode tests can verify every workflow deterministically.
    /// </summary>
    public sealed class VfxWorkbenchController : IDisposable
    {
        private readonly List<VfxWorkbenchRecipeEntry> _allRecipes = new List<VfxWorkbenchRecipeEntry>();
        private readonly List<VfxWorkbenchStyleEntry> _allStyles = new List<VfxWorkbenchStyleEntry>();
        private readonly List<Material> _transientPreviewMaterials = new List<Material>();

        private VfxParameterBlock _workingParameters = VfxParameterBlock.CreateDefault();
        private VfxShowcaseArenaRig _previewArena;
        private GameObject _previewSurfacePropRoot;
        private GameObject _previewInstance;
        private VfxDirectorController _previewDirector;
        private RenderTexture _previewRenderTexture;
        private int _observedParticlePeak;

        public IReadOnlyList<VfxWorkbenchRecipeEntry> AllRecipes => _allRecipes;
        public IReadOnlyList<VfxWorkbenchStyleEntry> AllStyles => _allStyles;

        public VfxWorkbenchRecipeEntry SelectedRecipeEntry { get; private set; }
        public VfxRecipeAsset SelectedRecipe => SelectedRecipeEntry != null ? SelectedRecipeEntry.recipe : null;
        public BoundedStyleProfile SelectedStyleProfile { get; private set; }

        public VfxWorkbenchScenePreset ActiveScenePreset { get; private set; } = VfxWorkbenchScenePreset.DarkGothicDungeon_Iso50;
        public VfxSurfaceTestMode ActiveSurfaceMode { get; private set; } = VfxSurfaceTestMode.GroundPlusY;
        public float PreviewTimeSeconds { get; private set; }
        public float PreviewDurationSeconds => SelectedRecipe != null ? Mathf.Max(0.25f, SelectedRecipe.GetRecommendedCaptureDuration()) : 1.6f;

        public VfxParameterBlock WorkingParameters => _workingParameters;
        public GameObject PreviewInstance => _previewInstance;
        public VfxDirectorController PreviewDirector => _previewDirector;
        public RenderTexture PreviewRenderTexture => _previewRenderTexture;
        public int ObservedParticlePeak => _observedParticlePeak;

        public CompositionValidationReport LastLayer4Report { get; private set; }
        public PerformanceBudgetReport LastLayer7Report { get; private set; }
        public string LastStatusMessage { get; private set; } = "Ready";

        /// <summary>
        /// Scans Assets/VFXForge/Recipes and Assets/VFXForge/Generated for all VfxRecipeAsset &amp; BoundedStyleProfile assets.
        /// </summary>
        public void RefreshCatalog()
        {
            _allRecipes.Clear();
            _allStyles.Clear();

            string[] searchRoots = ResolveSearchFolders();
            string[] recipeGuids = AssetDatabase.FindAssets("t:VfxRecipeAsset", searchRoots);
            for (int i = 0; i < recipeGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(recipeGuids[i]);
                var rec = AssetDatabase.LoadAssetAtPath<VfxRecipeAsset>(path);
                if (rec == null) continue;

                string candidatePrefab = $"Assets/VFXForge/Generated/{rec.recipeId}/PF_{rec.recipeId}.prefab";
                string prefabPath = AssetDatabase.LoadAssetAtPath<GameObject>(candidatePrefab) != null ? candidatePrefab : string.Empty;
                var l4 = CompositionRuleValidator.Validate(rec);

                _allRecipes.Add(new VfxWorkbenchRecipeEntry
                {
                    recipe = rec,
                    assetPath = path,
                    prefabPath = prefabPath,
                    layer4Passed = l4.passed
                });
            }
            _allRecipes.Sort((a, b) =>
            {
                int archCmp = ((int)a.recipe.archetype).CompareTo((int)b.recipe.archetype);
                if (archCmp != 0) return archCmp;
                return string.Compare(a.recipe.recipeId, b.recipe.recipeId, StringComparison.OrdinalIgnoreCase);
            });

            string[] styleGuids = AssetDatabase.FindAssets("t:BoundedStyleProfile", searchRoots);
            for (int i = 0; i < styleGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(styleGuids[i]);
                var prof = AssetDatabase.LoadAssetAtPath<BoundedStyleProfile>(path);
                if (prof == null) continue;
                _allStyles.Add(new VfxWorkbenchStyleEntry
                {
                    profile = prof,
                    assetPath = path,
                    isCompatible = true
                });
            }
            _allStyles.Sort((a, b) => string.Compare(a.profile.profileId, b.profile.profileId, StringComparison.OrdinalIgnoreCase));

            if (SelectedRecipeEntry == null && _allRecipes.Count > 0)
            {
                SelectRecipe(_allRecipes[0], rebuildPreview: false);
            }
            else
            {
                UpdateStyleCompatibilityFlags();
            }
        }

        public List<VfxWorkbenchRecipeEntry> GetRecipesForArchetype(VfxArchetype archetype, string searchQuery = "")
        {
            var list = new List<VfxWorkbenchRecipeEntry>();
            string q = string.IsNullOrWhiteSpace(searchQuery) ? string.Empty : searchQuery.Trim();

            for (int i = 0; i < _allRecipes.Count; i++)
            {
                var entry = _allRecipes[i];
                if (entry.recipe == null || entry.recipe.archetype != archetype) continue;
                if (!MatchesQuery(entry.recipe, q)) continue;
                list.Add(entry);
            }
            return list;
        }

        public List<VfxWorkbenchStyleEntry> GetStylesForRecipe(VfxRecipeAsset recipe, bool compatibleOnly = false)
        {
            var result = new List<VfxWorkbenchStyleEntry>(_allStyles.Count);
            for (int i = 0; i < _allStyles.Count; i++)
            {
                var s = _allStyles[i];
                if (s.profile == null) continue;
                bool compat = recipe == null || s.profile.styleFamily == recipe.styleFamily;
                if (compatibleOnly && !compat) continue;
                result.Add(new VfxWorkbenchStyleEntry
                {
                    profile = s.profile,
                    assetPath = s.assetPath,
                    isCompatible = compat
                });
            }
            return result;
        }

        public void SelectRecipe(VfxWorkbenchRecipeEntry entry, bool rebuildPreview = true)
        {
            SelectedRecipeEntry = entry;
            if (entry == null || entry.recipe == null)
            {
                SelectedStyleProfile = null;
                _workingParameters = VfxParameterBlock.CreateDefault();
                LastLayer4Report = null;
                LastLayer7Report = null;
                return;
            }

            SelectedStyleProfile = entry.recipe.defaultStyleProfile;
            if (SelectedStyleProfile == null)
            {
                var compatible = GetStylesForRecipe(entry.recipe, compatibleOnly: true);
                if (compatible.Count > 0) SelectedStyleProfile = compatible[0].profile;
            }

            UpdateStyleCompatibilityFlags();
            ResetParametersToRecipeDefaults(applyToPreview: false);
            PreviewTimeSeconds = Mathf.Min(0.45f, PreviewDurationSeconds * 0.35f);
            ValidateCurrentRecipe();

            if (rebuildPreview)
            {
                RebuildPreviewInstance();
            }
        }

        public void SelectRecipeAsset(VfxRecipeAsset recipe, bool rebuildPreview = false)
        {
            for (int i = 0; i < _allRecipes.Count; i++)
            {
                if (_allRecipes[i].recipe == recipe)
                {
                    SelectRecipe(_allRecipes[i], rebuildPreview);
                    return;
                }
            }
            if (recipe != null)
            {
                var adHoc = new VfxWorkbenchRecipeEntry
                {
                    recipe = recipe,
                    assetPath = AssetDatabase.GetAssetPath(recipe),
                    prefabPath = string.Empty,
                    layer4Passed = CompositionRuleValidator.Validate(recipe).passed
                };
                SelectRecipe(adHoc, rebuildPreview);
            }
        }

        /// <summary>
        /// Attempts to bind a BoundedStyleProfile. Enforces Layer 3 same-family hard boundary.
        /// </summary>
        public bool TrySelectStyleProfile(BoundedStyleProfile profile, out string rejectionReason, bool rebuildPreview = true)
        {
            rejectionReason = string.Empty;
            if (profile == null)
            {
                rejectionReason = "[Layer 3] StyleProfile is null.";
                return false;
            }

            if (SelectedRecipe != null && profile.styleFamily != SelectedRecipe.styleFamily)
            {
                rejectionReason =
                    $"[Layer 3 HARD REJECT] Cannot apply '{profile.displayName}' ({profile.styleFamily}) " +
                    $"to recipe '{SelectedRecipe.recipeId}' ({SelectedRecipe.styleFamily}). Cross-family style swap is forbidden.";
                LastStatusMessage = rejectionReason;
                return false;
            }

            SelectedStyleProfile = profile;
            LastStatusMessage = $"Style switched to '{profile.displayName}' ({profile.styleFamily})";
            ValidateCurrentRecipe();
            if (rebuildPreview && _previewInstance != null)
            {
                RebuildPreviewInstance();
            }
            return true;
        }

        public void ResetParametersToRecipeDefaults(bool applyToPreview = true)
        {
            if (SelectedRecipe != null)
            {
                _workingParameters = SelectedRecipe.defaultParameters;
                _workingParameters.Sanitize();
            }
            else
            {
                _workingParameters = VfxParameterBlock.CreateDefault();
            }

            if (applyToPreview && _previewDirector != null)
            {
                _previewDirector.ResetForPool();
                ApplyWorkingStateToPreview();
                SimulatePreviewAt(PreviewTimeSeconds);
            }
            LastStatusMessage = "Parameters reset to recipe defaults.";
        }

        public void ClearSingleOverride(string paramId, bool applyToPreview = true)
        {
            if (!VfxParameterBlock.TryGetParamBit(paramId, out VfxParamBit bit)) return;

            var def = SelectedRecipe != null ? SelectedRecipe.defaultParameters : VfxParameterBlock.CreateDefault();
            _workingParameters.ClearOverride(bit);

            // Restore default value for display clarity
            if (VfxParameterSchemaRegistry.TryGetDescriptor(paramId, out var desc))
            {
                switch (desc.type)
                {
                    case VfxParamType.Bool:
                        if (def.TryGetBool(paramId, out bool b)) _workingParameters.TrySetBool(paramId, b);
                        break;
                    case VfxParamType.Int:
                    case VfxParamType.Enum:
                        if (def.TryGetInt(paramId, out int iv)) _workingParameters.TrySetInt(paramId, iv);
                        break;
                    case VfxParamType.Color:
                    case VfxParamType.ColorHdr:
                        if (def.TryGetColor(paramId, out Color c)) _workingParameters.TrySetColor(paramId, c);
                        break;
                    default:
                        if (def.TryGetFloat(paramId, out float f)) _workingParameters.TrySetFloat(paramId, f);
                        break;
                }
                _workingParameters.ClearOverride(bit);
            }

            if (applyToPreview && _previewDirector != null)
            {
                _previewDirector.ResetForPool();
                ApplyWorkingStateToPreview();
                SimulatePreviewAt(PreviewTimeSeconds);
            }
        }

        public bool SetFloatParameter(string paramId, float value, bool applyToPreview = true)
        {
            if (!_workingParameters.TrySetFloat(paramId, value)) return false;
            _workingParameters.Sanitize();
            if (applyToPreview) SyncParameterOverrideToPreview();
            return true;
        }

        public bool SetIntParameter(string paramId, int value, bool applyToPreview = true)
        {
            if (!_workingParameters.TrySetInt(paramId, value)) return false;
            _workingParameters.Sanitize();
            if (applyToPreview) SyncParameterOverrideToPreview();
            return true;
        }

        public bool SetBoolParameter(string paramId, bool value, bool applyToPreview = true)
        {
            if (!_workingParameters.TrySetBool(paramId, value)) return false;
            _workingParameters.Sanitize();
            if (applyToPreview) SyncParameterOverrideToPreview();
            return true;
        }

        public bool SetColorParameter(string paramId, Color value, bool applyToPreview = true)
        {
            if (!_workingParameters.TrySetColor(paramId, value)) return false;
            _workingParameters.Sanitize();
            if (applyToPreview) SyncParameterOverrideToPreview();
            return true;
        }

        public void SetScenePreset(VfxWorkbenchScenePreset preset)
        {
            ActiveScenePreset = preset;
            ApplyArenaLightingAndCamera();
            RenderPreviewFrame();
        }

        public void SetSurfaceTestMode(VfxSurfaceTestMode mode)
        {
            ActiveSurfaceMode = mode;
            UpdatePreviewSurfaceProps();
            if (_previewDirector != null)
            {
                _previewDirector.ResetForPool();
                ApplyWorkingStateToPreview();
                SimulatePreviewAt(PreviewTimeSeconds);
            }
            LastStatusMessage = $"Surface test mode -> {mode}";
        }

        /// <summary>
        /// Runs Layer 4 CompositionRuleValidator on the currently selected recipe (respecting SelectedStyleProfile).
        /// </summary>
        public CompositionValidationReport ValidateCurrentRecipe()
        {
            if (SelectedRecipe == null)
            {
                LastLayer4Report = new CompositionValidationReport { recipeId = "none", passed = false };
                LastLayer4Report.AddIssue("L4_NULL_RECIPE", ValidationSeverity.Error, "No recipe selected.");
                return LastLayer4Report;
            }

            var originalStyle = SelectedRecipe.defaultStyleProfile;
            try
            {
                if (SelectedStyleProfile != null)
                {
                    SelectedRecipe.defaultStyleProfile = SelectedStyleProfile;
                }
                LastLayer4Report = CompositionRuleValidator.Validate(SelectedRecipe);
            }
            finally
            {
                SelectedRecipe.defaultStyleProfile = originalStyle;
            }
            return LastLayer4Report;
        }

        /// <summary>
        /// Runs Layer 7 PerformanceBudgetGate against the live preview instance (or returns null if no preview is active).
        /// </summary>
        public PerformanceBudgetReport EvaluateCurrentBudget()
        {
            if (SelectedRecipe == null || _previewInstance == null)
            {
                LastLayer7Report = null;
                return null;
            }

            LastLayer7Report = PerformanceBudgetGate.Evaluate(
                _previewInstance,
                SelectedRecipe.archetype,
                _observedParticlePeak,
                consoleErrorCount: 0);
            return LastLayer7Report;
        }

        /// <summary>
        /// Generates copy-paste-ready, zero-GC C# gameplay code invoking VfxForge.Play / PlayAtSurface / PlayProjectile / PlayAttached
        /// with every currently overridden VfxParamId and exact value.
        /// </summary>
        public string GenerateCSharpSnippet()
        {
            string recipeId = SelectedRecipe != null ? SelectedRecipe.recipeId : "vfx_recipe_default";
            VfxArchetype arch = SelectedRecipe != null ? SelectedRecipe.archetype : VfxArchetype.Burst_Impact;

            var sb = new StringBuilder(1024);
            sb.AppendLine("using UnityEngine;");
            sb.AppendLine("using VFXForge.Core.Layer2;");
            sb.AppendLine("using VFXForge.Core.Layer3;");
            sb.AppendLine("using VFXForge.Core.Layer5;");
            sb.AppendLine();
            sb.AppendLine("// Auto-generated by VFX-Forge Studio Workbench (Zero-GC Runtime API)");
            sb.AppendLine("var overrides = VfxParameterBlock.Empty;");

            var descriptors = VfxParameterSchemaRegistry.GetAllDescriptors();
            int overrideCount = 0;
            for (int i = 0; i < descriptors.Count; i++)
            {
                var d = descriptors[i];
                if (!_workingParameters.HasOverride(d.id)) continue;

                overrideCount++;
                string constName = MapParamIdToConstExpr(d.id);
                switch (d.type)
                {
                    case VfxParamType.Float:
                        if (_workingParameters.TryGetFloat(d.id, out float fv))
                        {
                            sb.AppendLine($"overrides.TrySetFloat({constName}, {FormatFloat(fv)});");
                        }
                        break;
                    case VfxParamType.Int:
                        if (_workingParameters.TryGetInt(d.id, out int iv))
                        {
                            sb.AppendLine($"overrides.TrySetInt({constName}, {iv.ToString(CultureInfo.InvariantCulture)});");
                        }
                        break;
                    case VfxParamType.Bool:
                        if (_workingParameters.TryGetBool(d.id, out bool bv))
                        {
                            sb.AppendLine($"overrides.TrySetBool({constName}, {(bv ? "true" : "false")});");
                        }
                        break;
                    case VfxParamType.Color:
                    case VfxParamType.ColorHdr:
                        if (_workingParameters.TryGetColor(d.id, out Color cv))
                        {
                            sb.AppendLine(
                                $"overrides.TrySetColor({constName}, new Color({FormatFloat(cv.r)}, {FormatFloat(cv.g)}, {FormatFloat(cv.b)}, {FormatFloat(cv.a)}));");
                        }
                        break;
                    case VfxParamType.Enum:
                        if (_workingParameters.TryGetInt(d.id, out int ev))
                        {
                            string enumExpr = FormatEnumCast(d.id, ev);
                            sb.AppendLine($"overrides.TrySetInt({constName}, (int){enumExpr});");
                        }
                        break;
                }
            }

            if (overrideCount == 0)
            {
                sb.AppendLine("// Using recipe authored defaults (no sparse runtime overrides active).");
            }

            sb.AppendLine();
            if (ActiveSurfaceMode == VfxSurfaceTestMode.WallMinusX || ActiveSurfaceMode == VfxSurfaceTestMode.Slope45Deg)
            {
                string normalExpr = ActiveSurfaceMode == VfxSurfaceTestMode.WallMinusX
                    ? "Vector3.left"
                    : "new Vector3(-0.7071f, 0.7071f, 0f)";
                string incomingExpr = ActiveSurfaceMode == VfxSurfaceTestMode.WallMinusX
                    ? "Vector3.right"
                    : "new Vector3(0.7071f, -0.7071f, 0f)";
                sb.AppendLine($"var impact = VfxImpactContext.Create(hitPoint, {normalExpr}, {incomingExpr});");
                if (arch == VfxArchetype.Projectile_Beam)
                {
                    sb.AppendLine($"VfxHandle handle = VfxForge.PlayProjectile(\"{recipeId}\", muzzleOrigin, in impact, in overrides);");
                }
                else
                {
                    sb.AppendLine($"VfxHandle handle = VfxForge.PlayAtSurface(\"{recipeId}\", in impact, in overrides);");
                }
            }
            else if (arch == VfxArchetype.Projectile_Beam)
            {
                sb.AppendLine("var impact = VfxImpactContext.Create(targetPoint, Vector3.up, (targetPoint - muzzleOrigin).normalized);");
                sb.AppendLine($"VfxHandle handle = VfxForge.PlayProjectile(\"{recipeId}\", muzzleOrigin, in impact, in overrides);");
            }
            else if (arch == VfxArchetype.Slash_Trail)
            {
                sb.AppendLine($"VfxHandle handle = VfxForge.PlayAttached(\"{recipeId}\", weaponOrCharacterSocket, in overrides);");
            }
            else
            {
                sb.AppendLine("var spawn = VfxSpawnContext.FromOrigin(spawnPosition, spawnForward);");
                sb.AppendLine($"VfxHandle handle = VfxForge.Play(\"{recipeId}\", in spawn, in overrides);");
            }

            return sb.ToString();
        }

        /// <summary>
        /// Exports the currently selected recipe (including active working parameter overrides and selected style profile)
        /// into standard vfx_recipe.schema.json format via VfxRecipeJsonCompiler.ExportRecipeToJson.
        /// </summary>
        public string ExportCurrentRecipeToJson(string outputFilePath, out string exportedJson)
        {
            if (SelectedRecipe == null)
            {
                throw new InvalidOperationException("No recipe selected to export.");
            }

            // Export non-destructively using a temporary ScriptableObject clone so the source asset is not mutated unexpectedly
            var clone = UnityEngine.Object.Instantiate(SelectedRecipe);
            try
            {
                clone.defaultParameters = _workingParameters;
                clone.defaultStyleProfile = SelectedStyleProfile != null ? SelectedStyleProfile : SelectedRecipe.defaultStyleProfile;
                exportedJson = VfxRecipeJsonCompiler.ExportRecipeToJson(clone, clone.defaultStyleProfile, prettyPrint: true);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(clone);
            }

            if (string.IsNullOrWhiteSpace(outputFilePath))
            {
                string forgeRoot = GetForgeRoot();
                string examplesDir = Path.Combine(forgeRoot, "Examples", "Recipes");
                Directory.CreateDirectory(examplesDir);
                outputFilePath = Path.Combine(examplesDir, $"{SelectedRecipe.recipeId}_workbench.json");
            }
            else
            {
                string dir = Path.GetDirectoryName(outputFilePath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            }

            File.WriteAllText(outputFilePath, exportedJson, new UTF8Encoding(false));
            LastStatusMessage = $"Exported JSON -> {outputFilePath}";
            return outputFilePath;
        }

        // =========================================================================
        // LIVE PREVIEW RIG & DETERMINISTIC 20FPS CAPTURE
        // =========================================================================

        public void EnsurePreviewRig()
        {
            if (_previewArena == null)
            {
                _previewArena = VfxShowcaseArenaBuilder.BuildArena(
                    ArenaLightingMode.DarkGothicDungeon,
                    ArenaCameraMode.IsometricARPG_50Deg);
                _previewArena.gameObject.name = "[VFXForge_WorkbenchPreviewArena]";
                _previewArena.gameObject.hideFlags = HideFlags.HideAndDontSave;

                if (_previewArena.mainCamera != null)
                {
                    _previewArena.mainCamera.enabled = false;
                }

                BuildPreviewSurfaceProps();
                ApplyArenaLightingAndCamera();
            }

            if (_previewRenderTexture == null)
            {
                _previewRenderTexture = new RenderTexture(640, 420, 24, RenderTextureFormat.ARGB32)
                {
                    name = "VFXForge_WorkbenchPreviewRT",
                    hideFlags = HideFlags.HideAndDontSave
                };
                _previewRenderTexture.Create();
            }
        }

        public void RebuildPreviewInstance()
        {
            EnsurePreviewRig();
            DestroyPreviewInstanceOnly();
            _observedParticlePeak = 0;

            if (SelectedRecipe == null) return;

            var style = SelectedStyleProfile != null ? SelectedStyleProfile : SelectedRecipe.defaultStyleProfile;
            if (!string.IsNullOrEmpty(SelectedRecipeEntry?.prefabPath) &&
                style == SelectedRecipe.defaultStyleProfile)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SelectedRecipeEntry.prefabPath);
                if (prefab != null)
                {
                    _previewInstance = UnityEngine.Object.Instantiate(prefab);
                }
            }

            if (_previewInstance == null)
            {
                _previewInstance = VfxRecipeJsonCompiler.BuildRuntimeHierarchyTransient(
                    SelectedRecipe,
                    style,
                    out var createdMats);
                _transientPreviewMaterials.AddRange(createdMats);
            }

            if (_previewInstance == null) return;

            _previewInstance.name = $"[WorkbenchPreview]_{SelectedRecipe.recipeId}";
            _previewInstance.hideFlags = HideFlags.HideAndDontSave;
            _previewDirector = _previewInstance.GetComponent<VfxDirectorController>();
            if (_previewDirector != null)
            {
                _previewDirector.autoPlayOnStart = false;
                _previewDirector.billboardCamera = _previewArena != null ? _previewArena.mainCamera : null;
                _previewDirector.RefreshCaches();
                ApplyWorkingStateToPreview();
                SimulatePreviewAt(PreviewTimeSeconds);
            }
        }

        public void SimulatePreviewAt(float timeSeconds)
        {
            float dur = PreviewDurationSeconds;
            PreviewTimeSeconds = Mathf.Clamp(timeSeconds, 0f, dur);

            if (_previewDirector != null)
            {
                if (_previewArena != null && _previewArena.mainCamera != null)
                {
                    _previewDirector.billboardCamera = _previewArena.mainCamera;
                }
                _previewDirector.SimulateAt(PreviewTimeSeconds);

                int currentParticles = 0;
                var systems = _previewInstance.GetComponentsInChildren<ParticleSystem>(true);
                for (int i = 0; i < systems.Length; i++)
                {
                    if (systems[i] != null) currentParticles += systems[i].particleCount;
                }
                if (currentParticles > _observedParticlePeak) _observedParticlePeak = currentParticles;

                EvaluateCurrentBudget();
            }

            RenderPreviewFrame();
        }

        public void RenderPreviewFrame()
        {
            if (_previewArena == null || _previewArena.mainCamera == null || _previewRenderTexture == null) return;
            var cam = _previewArena.mainCamera;
            var prevTarget = cam.targetTexture;
            cam.targetTexture = _previewRenderTexture;
            cam.Render();
            cam.targetTexture = prevTarget;
        }

        /// <summary>
        /// Captures deterministic 20fps PNG frames of the current Workbench recipe/style/parameter state
        /// into the target output directory (ready for review or ffmpeg MP4 encoding).
        /// </summary>
        public int ExportPreview20FpsFrames(string outputDir, int width = 768, int height = 512, int fps = 20)
        {
            if (SelectedRecipe == null) return 0;
            EnsurePreviewRig();
            if (_previewInstance == null) RebuildPreviewInstance();

            string framesDir = Path.Combine(outputDir, "frames");
            Directory.CreateDirectory(framesDir);

            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            var cam = _previewArena.mainCamera;
            var prevTarget = cam.targetTexture;
            float dur = PreviewDurationSeconds;
            int totalFrames = Mathf.Max(2, Mathf.RoundToInt(dur * fps));

            try
            {
                cam.targetTexture = rt;
                RenderTexture.active = rt;
                for (int f = 0; f < totalFrames; f++)
                {
                    float t = (f / (float)Mathf.Max(1, totalFrames - 1)) * dur;
                    if (_previewDirector != null)
                    {
                        _previewDirector.billboardCamera = cam;
                        _previewDirector.SimulateAt(t);
                    }
                    cam.Render();
                    tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    tex.Apply(false, false);
                    File.WriteAllBytes(Path.Combine(framesDir, $"frame_{f:D4}.png"), tex.EncodeToPNG());
                }
            }
            finally
            {
                RenderTexture.active = null;
                cam.targetTexture = prevTarget;
                UnityEngine.Object.DestroyImmediate(tex);
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }

            LastStatusMessage = $"Exported {totalFrames} frames (20fps) -> {framesDir}";
            return totalFrames;
        }

        public void Dispose()
        {
            DestroyPreviewInstanceOnly();
            if (_previewSurfacePropRoot != null)
            {
                UnityEngine.Object.DestroyImmediate(_previewSurfacePropRoot);
                _previewSurfacePropRoot = null;
            }
            if (_previewArena != null)
            {
                UnityEngine.Object.DestroyImmediate(_previewArena.gameObject);
                _previewArena = null;
            }
            if (_previewRenderTexture != null)
            {
                _previewRenderTexture.Release();
                UnityEngine.Object.DestroyImmediate(_previewRenderTexture);
                _previewRenderTexture = null;
            }
        }

        private void SyncParameterOverrideToPreview()
        {
            if (_previewDirector == null) return;
            _previewDirector.ApplyParameterBlock(in _workingParameters);
            SimulatePreviewAt(PreviewTimeSeconds);
        }

        private void ApplyWorkingStateToPreview()
        {
            if (_previewDirector == null || SelectedRecipe == null) return;

            VfxSpawnContext spawn = BuildSurfaceSpawnContext();
            _previewInstance.transform.position = spawn.OriginPoint;
            _previewInstance.transform.rotation = Quaternion.identity;
            _previewDirector.RefreshCaches();
            if (_workingParameters.HasAnyOverride)
            {
                _previewDirector.ApplyParameterBlock(in _workingParameters);
            }
            _previewDirector.ApplySpawnContext(in spawn);
            if (SelectedStyleProfile != null)
            {
                SelectedStyleProfile.ApplyTo(_previewInstance, SelectedRecipe.styleFamily, out _);
            }
            _previewDirector.Play();
        }

        private VfxSpawnContext BuildSurfaceSpawnContext()
        {
            float offset = _workingParameters.HasOverride(VfxParameterMask.SurfaceOffsetMeters)
                ? _workingParameters.surfaceOffsetMeters
                : 0.02f;

            switch (ActiveSurfaceMode)
            {
                case VfxSurfaceTestMode.WallMinusX:
                {
                    var impact = VfxImpactContext.Create(
                        new Vector3(1.5f, 1.35f, 0f),
                        Vector3.left,
                        Vector3.right,
                        offset);
                    return SelectedRecipe != null && SelectedRecipe.archetype == VfxArchetype.Projectile_Beam
                        ? VfxSpawnContext.FromProjectileImpact(new Vector3(-2.5f, 1.35f, 0f), in impact)
                        : VfxSpawnContext.FromSurfaceImpact(in impact);
                }
                case VfxSurfaceTestMode.Slope45Deg:
                {
                    Vector3 n = new Vector3(-0.70710678f, 0.70710678f, 0f);
                    Vector3 inc = new Vector3(0.70710678f, -0.70710678f, 0f);
                    var impact = VfxImpactContext.Create(
                        new Vector3(0.75f, 0.95f, 0f),
                        n,
                        inc,
                        offset);
                    return SelectedRecipe != null && SelectedRecipe.archetype == VfxArchetype.Projectile_Beam
                        ? VfxSpawnContext.FromProjectileImpact(new Vector3(-2.2f, 2.2f, 0f), in impact)
                        : VfxSpawnContext.FromSurfaceImpact(in impact);
                }
                default:
                {
                    var impact = VfxImpactContext.Create(Vector3.zero, Vector3.up, Vector3.down, offset);
                    return SelectedRecipe != null && SelectedRecipe.archetype == VfxArchetype.Projectile_Beam
                        ? VfxSpawnContext.FromProjectileImpact(new Vector3(-2.5f, 1.4f, 0f), in impact)
                        : VfxSpawnContext.FromOrigin(Vector3.zero, Vector3.forward);
                }
            }
        }

        private void BuildPreviewSurfaceProps()
        {
            if (_previewArena == null) return;
            _previewSurfacePropRoot = new GameObject("Workbench_SurfaceTestProps");
            _previewSurfacePropRoot.transform.SetParent(_previewArena.transform, false);
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            var propMat = new Material(urpLit) { name = "Workbench_TestSurface_Mat" };
            propMat.SetColor("_BaseColor", new Color(0.42f, 0.44f, 0.48f, 1f));
            propMat.SetFloat("_Smoothness", 0.2f);
            _transientPreviewMaterials.Add(propMat);

            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "TestWall_MinusX";
            wall.transform.SetParent(_previewSurfacePropRoot.transform, false);
            wall.transform.position = new Vector3(1.75f, 1.5f, 0f);
            wall.transform.localScale = new Vector3(0.5f, 3.0f, 3.6f);
            wall.GetComponent<Renderer>().sharedMaterial = propMat;

            var slope = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slope.name = "TestSlope_45Deg";
            slope.transform.SetParent(_previewSurfacePropRoot.transform, false);
            slope.transform.position = new Vector3(1.05f, 0.65f, 0f);
            slope.transform.rotation = Quaternion.Euler(0f, 0f, 45f);
            slope.transform.localScale = new Vector3(0.4f, 2.8f, 3.4f);
            slope.GetComponent<Renderer>().sharedMaterial = propMat;

            UpdatePreviewSurfaceProps();
        }

        private void UpdatePreviewSurfaceProps()
        {
            if (_previewSurfacePropRoot == null) return;
            var wall = _previewSurfacePropRoot.transform.Find("TestWall_MinusX");
            var slope = _previewSurfacePropRoot.transform.Find("TestSlope_45Deg");
            if (wall != null) wall.gameObject.SetActive(ActiveSurfaceMode == VfxSurfaceTestMode.WallMinusX);
            if (slope != null) slope.gameObject.SetActive(ActiveSurfaceMode == VfxSurfaceTestMode.Slope45Deg);
        }

        private void ApplyArenaLightingAndCamera()
        {
            if (_previewArena == null) return;
            if (ActiveScenePreset == VfxWorkbenchScenePreset.DarkGothicDungeon_Iso50)
            {
                _previewArena.ApplyLighting(ArenaLightingMode.DarkGothicDungeon);
                _previewArena.ApplyCamera(ArenaCameraMode.IsometricARPG_50Deg, 1.05f);
            }
            else
            {
                _previewArena.ApplyLighting(ArenaLightingMode.BrightCombatCourtyard);
                _previewArena.ApplyCamera(ArenaCameraMode.ActionThirdPerson_3Quarter, 1.15f);
            }
        }

        private void DestroyPreviewInstanceOnly()
        {
            if (_previewInstance != null)
            {
                UnityEngine.Object.DestroyImmediate(_previewInstance);
                _previewInstance = null;
                _previewDirector = null;
            }
            for (int i = 0; i < _transientPreviewMaterials.Count; i++)
            {
                if (_transientPreviewMaterials[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_transientPreviewMaterials[i]);
                }
            }
            _transientPreviewMaterials.Clear();
        }

        private void UpdateStyleCompatibilityFlags()
        {
            for (int i = 0; i < _allStyles.Count; i++)
            {
                var entry = _allStyles[i];
                entry.isCompatible = SelectedRecipe == null ||
                                     (entry.profile != null && entry.profile.styleFamily == SelectedRecipe.styleFamily);
            }
        }

        private static bool MatchesQuery(VfxRecipeAsset recipe, string query)
        {
            if (string.IsNullOrEmpty(query)) return true;
            return (!string.IsNullOrEmpty(recipe.recipeId) && recipe.recipeId.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) ||
                   (!string.IsNullOrEmpty(recipe.displayName) && recipe.displayName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) ||
                   recipe.archetype.ToString().IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   recipe.styleFamily.ToString().IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string[] ResolveSearchFolders()
        {
            var folders = new List<string>();
            if (AssetDatabase.IsValidFolder("Assets/VFXForge"))
            {
                folders.Add("Assets/VFXForge");
            }
            else
            {
                folders.Add("Assets");
            }
            return folders.ToArray();
        }

        public static VfxParameterMask MapParamIdToMask(string paramId)
        {
            if (string.IsNullOrWhiteSpace(paramId)) return VfxParameterMask.None;
            switch (paramId)
            {
                case VfxParamId.UniformScale: return VfxParameterMask.UniformScale;
                case VfxParamId.AoeRadiusMeters: return VfxParameterMask.AoeRadiusMeters;
                case VfxParamId.BeamLengthMeters: return VfxParameterMask.BeamLengthMeters;
                case VfxParamId.ArcAngleDegrees: return VfxParameterMask.ArcAngleDegrees;
                case VfxParamId.YawOffsetDegrees: return VfxParameterMask.YawOffsetDegrees;
                case VfxParamId.PitchOffsetDegrees: return VfxParameterMask.PitchOffsetDegrees;
                case VfxParamId.SurfaceOffsetMeters: return VfxParameterMask.SurfaceOffsetMeters;
                case VfxParamId.FlipbookOriginUvY: return VfxParameterMask.FlipbookOriginUvY;
                case VfxParamId.BillboardMode: return VfxParameterMask.BillboardMode;
                case VfxParamId.SurfaceKind: return VfxParameterMask.SurfaceKind;

                case VfxParamId.TempoScale: return VfxParameterMask.TempoScale;
                case VfxParamId.StartDuration: return VfxParameterMask.StartDuration;
                case VfxParamId.LoopDuration: return VfxParameterMask.LoopDuration;
                case VfxParamId.EndDuration: return VfxParameterMask.EndDuration;
                case VfxParamId.CastDuration: return VfxParameterMask.CastDuration;
                case VfxParamId.TravelSpeedMetersPerSec: return VfxParameterMask.TravelSpeedMetersPerSec;
                case VfxParamId.ImpactDelaySeconds: return VfxParameterMask.ImpactDelaySeconds;
                case VfxParamId.DeterministicSeed: return VfxParameterMask.DeterministicSeed;

                case VfxParamId.PrimaryColorHdr: return VfxParameterMask.PrimaryColorHdr;
                case VfxParamId.SecondaryColorHdr: return VfxParameterMask.SecondaryColorHdr;
                case VfxParamId.SmokeAlbedoTint: return VfxParameterMask.SmokeAlbedoTint;
                case VfxParamId.EmissionGain: return VfxParameterMask.EmissionGain;
                case VfxParamId.AlphaScale: return VfxParameterMask.AlphaScale;
                case VfxParamId.ErosionSharpness: return VfxParameterMask.ErosionSharpness;
                case VfxParamId.DistortionStrength: return VfxParameterMask.DistortionStrength;
                case VfxParamId.LightingResponse: return VfxParameterMask.LightingResponse;
                case VfxParamId.SoftParticleFade: return VfxParameterMask.SoftParticleFade;

                case VfxParamId.EnableDynamicLight: return VfxParameterMask.EnableDynamicLight;
                case VfxParamId.LightIntensityScale: return VfxParameterMask.LightIntensityScale;
                case VfxParamId.LightRangeScale: return VfxParameterMask.LightRangeScale;
                case VfxParamId.EnableCameraShake: return VfxParameterMask.EnableCameraShake;
                case VfxParamId.CameraShakeAmplitude: return VfxParameterMask.CameraShakeAmplitude;
                case VfxParamId.CameraShakeDuration: return VfxParameterMask.CameraShakeDuration;

                case VfxParamId.LodTier: return VfxParameterMask.LodTier;
                case VfxParamId.ParticleRateMultiplier: return VfxParameterMask.ParticleRateMultiplier;
                case VfxParamId.EnableDistortionPass: return VfxParameterMask.EnableDistortionPass;
                case VfxParamId.EnableDebris: return VfxParameterMask.EnableDebris;
                case VfxParamId.EnableDecal: return VfxParameterMask.EnableDecal;
                case VfxParamId.DecalLifetimeSeconds: return VfxParameterMask.DecalLifetimeSeconds;
                default: return VfxParameterMask.None;
            }
        }

        public static string MapParamIdToConstExpr(string paramId)
        {
            switch (paramId)
            {
                // 1. Spatial & Surface (12)
                case VfxParamId.UniformScale: return "VfxParamId.UniformScale";
                case VfxParamId.AoeRadiusMeters: return "VfxParamId.AoeRadiusMeters";
                case VfxParamId.BeamLengthMeters: return "VfxParamId.BeamLengthMeters";
                case VfxParamId.ArcAngleDegrees: return "VfxParamId.ArcAngleDegrees";
                case VfxParamId.HeightScale: return "VfxParamId.HeightScale";
                case VfxParamId.YawOffsetDegrees: return "VfxParamId.YawOffsetDegrees";
                case VfxParamId.PitchOffsetDegrees: return "VfxParamId.PitchOffsetDegrees";
                case VfxParamId.RollOffsetDegrees: return "VfxParamId.RollOffsetDegrees";
                case VfxParamId.SurfaceOffsetMeters: return "VfxParamId.SurfaceOffsetMeters";
                case VfxParamId.FlipbookOriginUvY: return "VfxParamId.FlipbookOriginUvY";
                case VfxParamId.BillboardMode: return "VfxParamId.BillboardMode";
                case VfxParamId.SurfaceKind: return "VfxParamId.SurfaceKind";

                // 2. Timing & Choreography (10)
                case VfxParamId.TempoScale: return "VfxParamId.TempoScale";
                case VfxParamId.StartDelaySeconds: return "VfxParamId.StartDelaySeconds";
                case VfxParamId.StartDuration: return "VfxParamId.StartDuration";
                case VfxParamId.LoopDuration: return "VfxParamId.LoopDuration";
                case VfxParamId.EndDuration: return "VfxParamId.EndDuration";
                case VfxParamId.CastDuration: return "VfxParamId.CastDuration";
                case VfxParamId.TravelSpeedMetersPerSec: return "VfxParamId.TravelSpeedMetersPerSec";
                case VfxParamId.ImpactDelaySeconds: return "VfxParamId.ImpactDelaySeconds";
                case VfxParamId.FadeInRatio: return "VfxParamId.FadeInRatio";
                case VfxParamId.DeterministicSeed: return "VfxParamId.DeterministicSeed";

                // 3. Visual & Color Grading (10)
                case VfxParamId.PrimaryColorHdr: return "VfxParamId.PrimaryColorHdr";
                case VfxParamId.SecondaryColorHdr: return "VfxParamId.SecondaryColorHdr";
                case VfxParamId.TertiaryAccentColorHdr: return "VfxParamId.TertiaryAccentColorHdr";
                case VfxParamId.SmokeAlbedoTint: return "VfxParamId.SmokeAlbedoTint";
                case VfxParamId.SmokeShadowTint: return "VfxParamId.SmokeShadowTint";
                case VfxParamId.EmissionGain: return "VfxParamId.EmissionGain";
                case VfxParamId.AlphaScale: return "VfxParamId.AlphaScale";
                case VfxParamId.HueShiftDegrees: return "VfxParamId.HueShiftDegrees";
                case VfxParamId.SaturationScale: return "VfxParamId.SaturationScale";
                case VfxParamId.ContrastGamma: return "VfxParamId.ContrastGamma";

                // 4. Shader & Material Stylization (10)
                case VfxParamId.ErosionSharpness: return "VfxParamId.ErosionSharpness";
                case VfxParamId.ErosionSoftness: return "VfxParamId.ErosionSoftness";
                case VfxParamId.DistortionStrength: return "VfxParamId.DistortionStrength";
                case VfxParamId.LightingResponse: return "VfxParamId.LightingResponse";
                case VfxParamId.AmbientGiStrength: return "VfxParamId.AmbientGiStrength";
                case VfxParamId.SoftParticleFade: return "VfxParamId.SoftParticleFade";
                case VfxParamId.FresnelPower: return "VfxParamId.FresnelPower";
                case VfxParamId.FlowScrollSpeedU: return "VfxParamId.FlowScrollSpeedU";
                case VfxParamId.FlowScrollSpeedV: return "VfxParamId.FlowScrollSpeedV";
                case VfxParamId.NoiseTilingScale: return "VfxParamId.NoiseTilingScale";

                // 5. Physics & Kinematics (6)
                case VfxParamId.GravityMultiplier: return "VfxParamId.GravityMultiplier";
                case VfxParamId.AirDrag: return "VfxParamId.AirDrag";
                case VfxParamId.BurstInitialSpeed: return "VfxParamId.BurstInitialSpeed";
                case VfxParamId.AngularSpinSpeed: return "VfxParamId.AngularSpinSpeed";
                case VfxParamId.BounceElasticity: return "VfxParamId.BounceElasticity";
                case VfxParamId.TurbulenceStrength: return "VfxParamId.TurbulenceStrength";

                // 6. Lighting & Post-FX Feedback (6)
                case VfxParamId.EnableDynamicLight: return "VfxParamId.EnableDynamicLight";
                case VfxParamId.LightIntensityScale: return "VfxParamId.LightIntensityScale";
                case VfxParamId.LightRangeScale: return "VfxParamId.LightRangeScale";
                case VfxParamId.EnableCameraShake: return "VfxParamId.EnableCameraShake";
                case VfxParamId.CameraShakeAmplitude: return "VfxParamId.CameraShakeAmplitude";
                case VfxParamId.CameraShakeDuration: return "VfxParamId.CameraShakeDuration";

                // 7. Platform Quality & LOD (6)
                case VfxParamId.QualityPreset: return "VfxParamId.QualityPreset";
                case VfxParamId.LodTier: return "VfxParamId.LodTier";
                case VfxParamId.ParticleRateMultiplier: return "VfxParamId.ParticleRateMultiplier";
                case VfxParamId.EnableDistortionPass: return "VfxParamId.EnableDistortionPass";
                case VfxParamId.EnableDebris: return "VfxParamId.EnableDebris";
                case VfxParamId.EnableDecal: return "VfxParamId.EnableDecal";

                // 8. Gameplay & Audio Hooks (4)
                case VfxParamId.DecalLifetimeSeconds: return "VfxParamId.DecalLifetimeSeconds";
                case VfxParamId.HitStopMs: return "VfxParamId.HitStopMs";
                case VfxParamId.SfxCueId: return "VfxParamId.SfxCueId";
                case VfxParamId.DamageRadiusSyncRatio: return "VfxParamId.DamageRadiusSyncRatio";
                default: return $"\"{paramId}\"";
            }
        }

        private static string FormatEnumCast(string paramId, int enumVal)
        {
            if (paramId == VfxParamId.BillboardMode) return $"VfxBillboardMode.{(VfxBillboardMode)enumVal}";
            if (paramId == VfxParamId.SurfaceKind) return $"VfxSurfaceKind.{(VfxSurfaceKind)enumVal}";
            if (paramId == VfxParamId.QualityPreset) return $"VfxQualityPreset.{(VfxQualityPreset)enumVal}";
            if (paramId == VfxParamId.LodTier) return $"VfxLodTier.{(VfxLodTier)enumVal}";
            return enumVal.ToString(CultureInfo.InvariantCulture);
        }

        private static string FormatFloat(float v)
        {
            return v.ToString("0.###", CultureInfo.InvariantCulture) + "f";
        }

        public static string GetForgeRoot()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return Directory.GetParent(projectRoot).FullName;
        }
    }
}
