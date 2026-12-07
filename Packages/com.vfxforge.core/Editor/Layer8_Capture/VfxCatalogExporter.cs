using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using VFXForge.Core.Layer1;
using VFXForge.Core.Layer2;
using VFXForge.Core.Layer3;
using VFXForge.Core.Layer4;
using VFXForge.Core.Layer7;
using VFXForge.Editor.Layer2;

namespace VFXForge.Editor.Layer8
{
    /// <summary>
    /// Milestone M2 Machine-Readable Full-Spectrum Catalog Exporter.
    /// Scans all 39 self-describing VfxParameterSchemaRegistry descriptors, all persisted 6/6 archetype
    /// VfxRecipeAssets &amp; BoundedStyleProfiles, and real measured budgets from phase2b_fullspectrum_budget.json
    /// and m1c_budget_report.json to generate vfx-forge/Schemas/vfx_catalog_index.json.
    /// </summary>
    public static class VfxCatalogExporter
    {
        public const string CatalogVersion = "2.0.0";
        public const string SchemaVersion = "2.0.0";

        [MenuItem("VFX-Forge/M2/Export Catalog Index JSON")]
        public static void ExportCatalogIndexMenu()
        {
            string outPath = ExportCatalogIndex();
            Debug.Log($"[VfxCatalogExporter] Exported machine-readable catalog index to: {outPath}");
        }

        public static void ExportCatalogIndexBatch()
        {
            string customOut = GetArgValue("-vfxCatalogOut");
            string outPath = ExportCatalogIndex(string.IsNullOrWhiteSpace(customOut) ? null : customOut);
            Debug.Log($"[VfxCatalogExporter] Batch exported catalog index: {outPath}");
        }

        public static string ExportCatalogIndex(string outputPath = null)
        {
            string forgeRoot = GetForgeRoot();
            if (string.IsNullOrWhiteSpace(outputPath))
            {
                outputPath = Path.Combine(forgeRoot, "Schemas", "vfx_catalog_index.json");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? forgeRoot);

            // 1. Collect all 39 self-describing runtime parameters
            var descriptors = VfxParameterSchemaRegistry.GetAllDescriptors();
            var parametersOut = new List<object>(descriptors.Count);
            for (int i = 0; i < descriptors.Count; i++)
            {
                var d = descriptors[i];
                var pDict = new Dictionary<string, object>
                {
                    ["id"] = d.id,
                    ["type"] = d.type.ToString(),
                    ["category"] = d.category,
                    ["description"] = d.description,
                    ["minValue"] = d.minValue,
                    ["maxValue"] = d.maxValue,
                    ["defaultValue"] = d.defaultValue,
                    ["unit"] = d.unit
                };
                if (d.type == VfxParamType.Enum)
                {
                    pDict["enumValues"] = GetEnumNamesForParam(d.id);
                }
                parametersOut.Add(pDict);
            }

            // 2. Collect all persisted BoundedStyleProfiles
            var styleGuids = AssetDatabase.FindAssets("t:BoundedStyleProfile", new[] { "Assets/VFXForge" });
            var styleProfiles = new List<(string path, BoundedStyleProfile asset)>();
            for (int i = 0; i < styleGuids.Length; i++)
            {
                string p = AssetDatabase.GUIDToAssetPath(styleGuids[i]);
                var s = AssetDatabase.LoadAssetAtPath<BoundedStyleProfile>(p);
                if (s != null) styleProfiles.Add((p, s));
            }
            styleProfiles.Sort((a, b) => string.Compare(a.asset.profileId, b.asset.profileId, StringComparison.OrdinalIgnoreCase));

            var stylesOut = new List<object>(styleProfiles.Count);
            foreach (var item in styleProfiles)
            {
                var s = item.asset;
                float sharpness = Mathf.Clamp(0.08f * 0.35f / Mathf.Max(0.01f, s.erosionSoftness), 0.05f, 2.0f);
                stylesOut.Add(new Dictionary<string, object>
                {
                    ["styleId"] = s.profileId,
                    ["displayName"] = s.displayName,
                    ["styleFamily"] = s.styleFamily.ToString(),
                    ["assetPath"] = item.path,
                    ["primaryColorHdr"] = ColorToList(s.primaryHdrColor),
                    ["secondaryColorHdr"] = ColorToList(s.secondaryHdrColor),
                    ["smokeAlbedoTint"] = ColorToList(s.smokeAlbedoTint),
                    ["emissionGain"] = s.heatEmissionIntensity,
                    ["erosionSharpness"] = sharpness,
                    ["distortionStrength"] = s.distortionStrength,
                    ["lightingResponse"] = s.lightingResponse,
                    ["tempoScale"] = s.tempoScale,
                    ["forceTempRampOn6Way"] = s.forceTempRampOn6Way
                });
            }

            // 3. Load real measured budgets from Phase 2B & M1-C reports (excluding OpenSource 'original' baselines)
            var measuredBudgets = new List<Dictionary<string, object>>();
            LoadMeasuredBudgetsFromReport(
                Path.Combine(forgeRoot, "Reports", "phase2b_fullspectrum", "phase2b_fullspectrum_budget.json"),
                "phase2b_fullspectrum_budget.json",
                measuredBudgets);
            LoadMeasuredBudgetsFromReport(
                Path.Combine(forgeRoot, "Reports", "m1c_fullspectrum", "m1c_budget_report.json"),
                "m1c_budget_report.json",
                measuredBudgets);

            // Also scan any verified M2 CLI builds under Reports/m2_cli_builds/*/build_report.json
            string m2BuildsDir = Path.Combine(forgeRoot, "Reports", "m2_cli_builds");
            if (Directory.Exists(m2BuildsDir))
            {
                foreach (var subDir in Directory.GetDirectories(m2BuildsDir))
                {
                    string buildRep = Path.Combine(subDir, "build_report.json");
                    if (File.Exists(buildRep))
                    {
                        LoadMeasuredBudgetFromM2Build(buildRep, measuredBudgets);
                    }
                }
            }

            // 4. Collect all persisted VfxRecipeAssets across all 6/6 archetypes
            var recipeGuids = AssetDatabase.FindAssets("t:VfxRecipeAsset", new[] { "Assets/VFXForge" });
            var recipes = new List<(string path, VfxRecipeAsset asset)>();
            for (int i = 0; i < recipeGuids.Length; i++)
            {
                string p = AssetDatabase.GUIDToAssetPath(recipeGuids[i]);
                var r = AssetDatabase.LoadAssetAtPath<VfxRecipeAsset>(p);
                if (r != null) recipes.Add((p, r));
            }
            recipes.Sort((a, b) => string.Compare(a.asset.recipeId, b.asset.recipeId, StringComparison.OrdinalIgnoreCase));

            var archetypeRecipeCounts = new Dictionary<VfxArchetype, int>();
            foreach (VfxArchetype arch in Enum.GetValues(typeof(VfxArchetype)))
            {
                archetypeRecipeCounts[arch] = 0;
            }

            var recipesOut = new List<object>(recipes.Count);
            foreach (var item in recipes)
            {
                var r = item.asset;
                archetypeRecipeCounts[r.archetype] = archetypeRecipeCounts[r.archetype] + 1;

                var l4 = CompositionRuleValidator.Validate(r);
                string defaultStyleId = r.defaultStyleProfile != null ? r.defaultStyleProfile.profileId : string.Empty;

                // Resolve matching Prefab if one exists in Generated/<recipeId>/PF_<recipeId>.prefab
                string candidatePrefab = $"Assets/VFXForge/Generated/{r.recipeId}/PF_{r.recipeId}.prefab";
                string prefabPath = AssetDatabase.LoadAssetAtPath<GameObject>(candidatePrefab) != null ? candidatePrefab : string.Empty;

                var modsOut = new List<object>();
                if (r.modules != null)
                {
                    foreach (var m in r.modules)
                    {
                        if (m == null) continue;
                        modsOut.Add(new Dictionary<string, object>
                        {
                            ["moduleId"] = m.moduleId,
                            ["category"] = m.category.ToString(),
                            ["carrier"] = m.carrier.ToString(),
                            ["massRole"] = m.massRole.ToString(),
                            ["anchorPolicy"] = m.anchorPolicy.ToString(),
                            ["billboardMode"] = m.billboardMode.ToString(),
                            ["nominalRadius"] = m.nominalRadius,
                            ["delaySec"] = m.delaySeconds,
                            ["durationSec"] = m.durationSeconds
                        });
                    }
                }

                var exposedOut = new List<object>();
                if (r.exposedParameters != null && r.exposedParameters.Count > 0)
                {
                    foreach (var ep in r.exposedParameters) exposedOut.Add(ep);
                }
                else
                {
                    foreach (var ep in GetRecommendedExposedParams(r.archetype)) exposedOut.Add(ep);
                }

                Dictionary<string, object> matchedBudget = MatchMeasuredBudget(r, defaultStyleId, measuredBudgets);

                recipesOut.Add(new Dictionary<string, object>
                {
                    ["recipeId"] = r.recipeId,
                    ["displayName"] = r.displayName,
                    ["archetype"] = r.archetype.ToString(),
                    ["lifecycleMode"] = r.lifecycleMode.ToString(),
                    ["styleFamily"] = r.styleFamily.ToString(),
                    ["recommendedDurationSec"] = r.GetRecommendedCaptureDuration(),
                    ["defaultStyleProfileId"] = defaultStyleId,
                    ["assetPath"] = item.path,
                    ["prefabPath"] = prefabPath,
                    ["moduleCount"] = modsOut.Count,
                    ["modules"] = modsOut,
                    ["exposedParameters"] = exposedOut,
                    ["layer4Passed"] = l4.passed,
                    ["measuredBudget"] = matchedBudget
                });
            }

            // 5. Build Archetypes summary (verifying 6/6 coverage)
            var archetypesOut = new List<object>();
            int coveredCount = 0;
            foreach (VfxArchetype arch in Enum.GetValues(typeof(VfxArchetype)))
            {
                int cnt = archetypeRecipeCounts[arch];
                if (cnt > 0) coveredCount++;
                int triLimit = (arch == VfxArchetype.Burst_Impact || arch == VfxArchetype.Continuous_Fluid_Env)
                    ? PerformanceBudgetGate.MaxTrianglesBurst
                    : PerformanceBudgetGate.MaxTrianglesCompact;
                archetypesOut.Add(new Dictionary<string, object>
                {
                    ["name"] = arch.ToString(),
                    ["recommendedLifecycle"] = GetRecommendedLifecycle(arch).ToString(),
                    ["triangleLimit"] = triLimit,
                    ["recipeCount"] = cnt
                });
            }

            var lifecyclesOut = new List<object>();
            foreach (VfxLifecycleMode lm in Enum.GetValues(typeof(VfxLifecycleMode)))
                lifecyclesOut.Add(lm.ToString());

            var familiesOut = new List<object>();
            foreach (VfxStyleFamily sf in Enum.GetValues(typeof(VfxStyleFamily)))
                familiesOut.Add(sf.ToString());

            var measuredOut = new List<object>(measuredBudgets.Count);
            foreach (var mb in measuredBudgets) measuredOut.Add(mb);

            var catalog = new Dictionary<string, object>
            {
                ["$schema"] = "./vfx_catalog_index.schema.json",
                ["schemaVersion"] = SchemaVersion,
                ["catalogVersion"] = CatalogVersion,
                ["unityVersion"] = Application.unityVersion,
                ["generatedAtUtc"] = DateTime.UtcNow.ToString("O"),
                ["summary"] = new Dictionary<string, object>
                {
                    ["archetypeCoverage"] = $"{coveredCount}/{archetypesOut.Count}",
                    ["totalArchetypes"] = archetypesOut.Count,
                    ["coveredArchetypes"] = coveredCount,
                    ["parameterCount"] = descriptors.Count,
                    ["recipeCount"] = recipes.Count,
                    ["styleProfileCount"] = styleProfiles.Count,
                    ["measuredCaseCount"] = measuredBudgets.Count,
                    ["layer7Redlines"] = new Dictionary<string, object>
                    {
                        ["maxTrianglesBurst"] = PerformanceBudgetGate.MaxTrianglesBurst,
                        ["maxTrianglesCompact"] = PerformanceBudgetGate.MaxTrianglesCompact,
                        ["maxActiveParticles"] = PerformanceBudgetGate.MaxActiveParticles,
                        ["maxBatches"] = PerformanceBudgetGate.MaxBatches,
                        ["maxTextureVramMB"] = PerformanceBudgetGate.MaxTextureVramMB,
                        ["spatialLockMinRatio"] = CompositionRuleValidator.MinDecalToPrimaryRatio,
                        ["spatialLockMaxRatio"] = CompositionRuleValidator.MaxDecalToPrimaryRatio
                    }
                },
                ["archetypes"] = archetypesOut,
                ["lifecycleModes"] = lifecyclesOut,
                ["styleFamilies"] = familiesOut,
                ["parameters"] = parametersOut,
                ["styleProfiles"] = stylesOut,
                ["recipes"] = recipesOut,
                ["measuredBudgets"] = measuredOut
            };

            string json = VfxMiniJson.Serialize(catalog, true);
            File.WriteAllText(outputPath, json, new UTF8Encoding(false));
            return outputPath;
        }

        private static void LoadMeasuredBudgetsFromReport(string reportPath, string sourceName, List<Dictionary<string, object>> collector)
        {
            if (!File.Exists(reportPath)) return;
            try
            {
                var parsed = VfxMiniJson.Deserialize(File.ReadAllText(reportPath, Encoding.UTF8)) as Dictionary<string, object>;
                if (parsed == null || !parsed.TryGetValue("cases", out object casesObj) || !(casesObj is List<object> casesList))
                    return;

                foreach (var cObj in casesList)
                {
                    if (!(cObj is Dictionary<string, object> c)) continue;
                    string role = GetStr(c, "role");
                    if (string.Equals(role, "original", StringComparison.OrdinalIgnoreCase)) continue; // Exclude open-source baselines

                    collector.Add(new Dictionary<string, object>
                    {
                        ["caseId"] = GetStr(c, "caseId"),
                        ["sourceReport"] = sourceName,
                        ["role"] = role,
                        ["displayTitle"] = GetStr(c, "displayTitle"),
                        ["archetype"] = GetStr(c, "archetype"),
                        ["lifecycleMode"] = GetStr(c, "lifecycleMode"),
                        ["styleProfileId"] = GetStr(c, "styleProfileId"),
                        ["layer4Passed"] = GetBool(c, "layer4Passed"),
                        ["budgetVerdict"] = GetStr(c, "budgetVerdict"),
                        ["peakTriangles"] = GetInt(c, "peakTriangles"),
                        ["triangleLimit"] = GetInt(c, "triangleLimit"),
                        ["peakActiveParticles"] = GetInt(c, "peakActiveParticles"),
                        ["peakEstimatedBatches"] = GetInt(c, "peakEstimatedBatches"),
                        ["batchLimit"] = GetInt(c, "batchLimit"),
                        ["peakTextureVramMB"] = GetFloat(c, "peakTextureVramMB"),
                        ["vramLimitMB"] = GetFloat(c, "vramLimitMB")
                    });
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[VfxCatalogExporter] Failed parsing budget report '{reportPath}': {ex.Message}");
            }
        }

        private static void LoadMeasuredBudgetFromM2Build(string reportPath, List<Dictionary<string, object>> collector)
        {
            try
            {
                var c = VfxMiniJson.Deserialize(File.ReadAllText(reportPath, Encoding.UTF8)) as Dictionary<string, object>;
                if (c == null || !GetBool(c, "verifyExecuted")) return;

                string recipeId = GetStr(c, "recipeId");
                collector.Add(new Dictionary<string, object>
                {
                    ["caseId"] = recipeId,
                    ["sourceReport"] = $"m2_cli_builds/{recipeId}/build_report.json",
                    ["role"] = "ai_json_compiled",
                    ["displayTitle"] = GetStr(c, "displayName"),
                    ["archetype"] = GetStr(c, "archetype"),
                    ["lifecycleMode"] = GetStr(c, "lifecycleMode"),
                    ["styleProfileId"] = $"style_{recipeId}",
                    ["layer4Passed"] = GetBool(c, "layer4Passed"),
                    ["budgetVerdict"] = GetBool(c, "layer7Passed") ? "PASS" : "FAIL",
                    ["peakTriangles"] = GetInt(c, "peakTriangles"),
                    ["triangleLimit"] = GetInt(c, "triangleLimit"),
                    ["peakActiveParticles"] = GetInt(c, "peakActiveParticles"),
                    ["peakEstimatedBatches"] = GetInt(c, "peakEstimatedBatches"),
                    ["batchLimit"] = GetInt(c, "batchLimit"),
                    ["peakTextureVramMB"] = GetFloat(c, "peakTextureVramMB"),
                    ["vramLimitMB"] = GetFloat(c, "vramLimitMB")
                });
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[VfxCatalogExporter] Failed parsing M2 build report '{reportPath}': {ex.Message}");
            }
        }

        private static Dictionary<string, object> MatchMeasuredBudget(
            VfxRecipeAsset recipe,
            string defaultStyleId,
            List<Dictionary<string, object>> measuredBudgets)
        {
            Dictionary<string, object> best = null;
            string archStr = recipe.archetype.ToString();

            for (int i = 0; i < measuredBudgets.Count; i++)
            {
                var mb = measuredBudgets[i];
                string cid = GetStr(mb, "caseId");
                string mArch = GetStr(mb, "archetype");
                string mStyle = GetStr(mb, "styleProfileId");
                string mRole = GetStr(mb, "role");

                if (string.Equals(cid, recipe.recipeId, StringComparison.OrdinalIgnoreCase))
                {
                    best = mb;
                    break;
                }
                if (string.Equals(mArch, archStr, StringComparison.OrdinalIgnoreCase) &&
                    !string.IsNullOrEmpty(defaultStyleId) &&
                    string.Equals(mStyle, defaultStyleId, StringComparison.OrdinalIgnoreCase) &&
                    (best == null || string.Equals(mRole, "hero", StringComparison.OrdinalIgnoreCase)))
                {
                    best = mb;
                }
            }

            if (best == null)
            {
                for (int i = 0; i < measuredBudgets.Count; i++)
                {
                    var mb = measuredBudgets[i];
                    if (string.Equals(GetStr(mb, "archetype"), archStr, StringComparison.OrdinalIgnoreCase))
                    {
                        best = mb;
                        break;
                    }
                }
            }

            if (best == null) return null;
            return new Dictionary<string, object>
            {
                ["sourceCaseId"] = GetStr(best, "caseId"),
                ["budgetVerdict"] = GetStr(best, "budgetVerdict"),
                ["peakTriangles"] = GetInt(best, "peakTriangles"),
                ["triangleLimit"] = GetInt(best, "triangleLimit"),
                ["peakActiveParticles"] = GetInt(best, "peakActiveParticles"),
                ["peakEstimatedBatches"] = GetInt(best, "peakEstimatedBatches"),
                ["batchLimit"] = GetInt(best, "batchLimit"),
                ["peakTextureVramMB"] = GetFloat(best, "peakTextureVramMB"),
                ["vramLimitMB"] = GetFloat(best, "vramLimitMB")
            };
        }

        private static List<object> GetEnumNamesForParam(string paramId)
        {
            var list = new List<object>();
            if (string.Equals(paramId, VfxParamId.BillboardMode, StringComparison.OrdinalIgnoreCase))
            {
                foreach (var n in Enum.GetNames(typeof(VfxBillboardMode))) list.Add(n);
            }
            else if (string.Equals(paramId, VfxParamId.SurfaceKind, StringComparison.OrdinalIgnoreCase))
            {
                foreach (var n in Enum.GetNames(typeof(VfxSurfaceKind))) list.Add(n);
            }
            else if (string.Equals(paramId, VfxParamId.QualityPreset, StringComparison.OrdinalIgnoreCase))
            {
                foreach (var n in Enum.GetNames(typeof(VfxQualityPreset))) list.Add(n);
            }
            else if (string.Equals(paramId, VfxParamId.LodTier, StringComparison.OrdinalIgnoreCase))
            {
                foreach (var n in Enum.GetNames(typeof(VfxLodTier))) list.Add(n);
            }
            return list;
        }

        private static string[] GetRecommendedExposedParams(VfxArchetype arch)
        {
            switch (arch)
            {
                case VfxArchetype.Slash_Trail:
                    return new[] { VfxParamId.ArcAngleDegrees, VfxParamId.YawOffsetDegrees, VfxParamId.TempoScale, VfxParamId.PrimaryColorHdr, VfxParamId.EmissionGain, VfxParamId.ErosionSharpness, VfxParamId.LodTier };
                case VfxArchetype.Projectile_Beam:
                    return new[] { VfxParamId.BeamLengthMeters, VfxParamId.TravelSpeedMetersPerSec, VfxParamId.SurfaceOffsetMeters, VfxParamId.SurfaceKind, VfxParamId.PrimaryColorHdr, VfxParamId.EmissionGain, VfxParamId.LodTier };
                case VfxArchetype.Zone_Shield_Aura:
                    return new[] { VfxParamId.AoeRadiusMeters, VfxParamId.StartDuration, VfxParamId.LoopDuration, VfxParamId.EndDuration, VfxParamId.PrimaryColorHdr, VfxParamId.EmissionGain, VfxParamId.LodTier };
                case VfxArchetype.Continuous_Fluid_Env:
                    return new[] { VfxParamId.UniformScale, VfxParamId.LoopDuration, VfxParamId.TempoScale, VfxParamId.PrimaryColorHdr, VfxParamId.ParticleRateMultiplier, VfxParamId.LodTier };
                case VfxArchetype.Status_Interaction:
                    return new[] { VfxParamId.UniformScale, VfxParamId.StartDuration, VfxParamId.LoopDuration, VfxParamId.EndDuration, VfxParamId.PrimaryColorHdr, VfxParamId.ErosionSharpness, VfxParamId.LodTier };
                default:
                    return new[] { VfxParamId.AoeRadiusMeters, VfxParamId.UniformScale, VfxParamId.TempoScale, VfxParamId.PrimaryColorHdr, VfxParamId.EmissionGain, VfxParamId.EnableDebris, VfxParamId.EnableDecal, VfxParamId.LodTier };
            }
        }

        private static VfxLifecycleMode GetRecommendedLifecycle(VfxArchetype arch)
        {
            switch (arch)
            {
                case VfxArchetype.Projectile_Beam: return VfxLifecycleMode.CastTravelImpact;
                case VfxArchetype.Zone_Shield_Aura:
                case VfxArchetype.Continuous_Fluid_Env:
                case VfxArchetype.Status_Interaction: return VfxLifecycleMode.StartLoopEnd;
                default: return VfxLifecycleMode.OneShot;
            }
        }

        private static List<object> ColorToList(Color c) => new List<object> { c.r, c.g, c.b, c.a };
        private static string GetStr(Dictionary<string, object> d, string k) => d.TryGetValue(k, out object v) && v != null ? v.ToString() : string.Empty;
        private static bool GetBool(Dictionary<string, object> d, string k) => d.TryGetValue(k, out object v) && v is bool b && b;
        private static int GetInt(Dictionary<string, object> d, string k)
        {
            if (!d.TryGetValue(k, out object v) || v == null) return 0;
            if (v is long l) return (int)l;
            if (v is int i) return i;
            if (v is double dv) return Mathf.RoundToInt((float)dv);
            return 0;
        }
        private static float GetFloat(Dictionary<string, object> d, string k)
        {
            if (!d.TryGetValue(k, out object v) || v == null) return 0f;
            if (v is float fv) return fv;
            if (v is double dv) return (float)dv;
            if (v is long l) return l;
            if (v is int i) return i;
            return 0f;
        }

        private static string GetForgeRoot()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return Directory.GetParent(projectRoot).FullName;
        }

        private static string GetArgValue(string flag)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return string.Empty;
        }
    }
}
