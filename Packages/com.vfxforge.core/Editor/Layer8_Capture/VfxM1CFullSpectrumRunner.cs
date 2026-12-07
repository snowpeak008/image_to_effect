using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using VFXForge.Core.Layer1;
using VFXForge.Core.Layer2;
using VFXForge.Core.Layer3;
using VFXForge.Core.Layer4;
using VFXForge.Core.Layer5;
using VFXForge.Core.Layer6;
using VFXForge.Core.Layer7;

namespace VFXForge.Editor.Layer8
{
    [Serializable]
    public class M1CCaseRecord
    {
        public string caseId;
        public string groupId;
        public string role; // "original" | "hero" | "style_transfer" | "api_sweep"
        public string displayTitle;
        public string archetype;
        public string lifecycleMode;
        public string lightingMode;
        public string cameraMode;
        public string styleProfileId;
        public string apiOverrideSummary;
        public int width;
        public int height;
        public int fps;
        public int frameCount;
        public float durationSeconds;
        public string framesDirectory;

        // Layer 4
        public bool layer4Validated;
        public bool layer4Passed;
        public string layer4Summary;

        // Layer 7 (strict worst-case across all frames + union lifetime textures)
        public string budgetVerdict;
        public int peakTriangles;
        public int triangleLimit;
        public int peakActiveParticles;
        public int peakEstimatedBatches;
        public int batchLimit;
        public float peakTextureVramMB;
        public float vramLimitMB;
        public int pinkMaterialCount;
        public int consoleErrorCount;
        public List<BudgetCheckItem> checks = new List<BudgetCheckItem>();
    }

    [Serializable]
    public class M1CFullSpectrumReport
    {
        public string unityVersion;
        public string renderPipeline;
        public string timestampUtc;
        public int totalMaterialsAudited;
        public int pinkMaterialsFound;
        public List<string> pinkMaterialPaths = new List<string>();
        public int totalShadersAudited;
        public int shaderErrorsFound;
        public List<ShaderAuditEntry> failingShaders = new List<ShaderAuditEntry>();
        public bool urpDepthOpaqueHdrVerified;
        public bool novaDistortionFeatureActive;
        public int consoleErrorsDuringRun;
        public int heroCasesPassedLayer4;
        public int heroCasesPassedLayer7;
        public int styleCasesPassedLayer4;
        public int styleCasesPassedLayer7;
        public int apiSweepCasesPassedLayer4;
        public int apiSweepCasesPassedLayer7;
        public bool allRequiredGatesPassed;
        public List<M1CCaseRecord> cases = new List<M1CCaseRecord>();
    }

    /// <summary>
    /// M1-C Milestone Final Convergence Runner.
    /// 1) Synchronizes all 51 PoolAssets (including M1-B 11 Archetypes 5 & 6 assets with BC7 + Linear/sRGB).
    /// 2) Builds & captures Type 5 (Continuous_Fluid_Env: Storm Tornado + Toxic Vortex) -> compare_07.
    /// 3) Builds & captures Type 6 (Status_Interaction: Arcane Portal + Legendary Pillar & 3-Channel Dissolve) -> compare_08.
    /// 4) Builds & captures Pure Runtime API Parameter Sweep (Default High-LOD vs Empowered Gold vs Mobile Low-LOD Emerald) -> compare_09.
    /// 5) Enforces strict per-frame worst-case Layer 4 + Layer 7 budgets and zero-error audits.
    /// </summary>
    public static class VfxM1CFullSpectrumRunner
    {
        private const string ProfilesDir = "Assets/VFXForge/StyleProfiles";
        private const string RecipesDir = "Assets/VFXForge/Recipes";
        private static int _consoleErrorCounter;

        private static void OnLogMessageReceived(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                _consoleErrorCounter++;
            }
        }

        [MenuItem("VFX-Forge/M1-C/Run Archetypes 5-6 & Runtime API Sweep Capture")]
        public static void RunM1CFullSpectrum()
        {
            _consoleErrorCounter = 0;
            Application.logMessageReceived += OnLogMessageReceived;

            try
            {
                // Step 1: Sync & BC7-compress all PoolAssets (including M1-B 11 new assets)
                VfxAssetPoolImporter.ImportAllPoolAssets();

                string outputDir = GetArgValue("-vfxOutputDir");
                if (string.IsNullOrEmpty(outputDir))
                {
                    string projectRoot = Directory.GetParent(Application.dataPath).FullName;
                    string forgeRoot = Directory.GetParent(projectRoot).FullName;
                    outputDir = Path.Combine(forgeRoot, "Reports", "m1c_fullspectrum");
                }
                Directory.CreateDirectory(outputDir);

                // Step 2: Persist Layer 3 StyleProfiles & Layer 2 Recipes for Archetypes 5 & 6 + API Sweep
                EnsureAssetFolder(ProfilesDir);
                EnsureAssetFolder(RecipesDir);
                var profiles = BuildM1CStyleProfiles();
                BuildM1CRecipes(profiles);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                string rFluid = $"{RecipesDir}/Recipe_Continuous_Fluid.asset";
                string rStatus = $"{RecipesDir}/Recipe_Status_Interaction.asset";
                string rZoneApi = $"{RecipesDir}/Recipe_Zone_ApiSweep.asset";

                string pStormTornado = $"{ProfilesDir}/Style_DarkARPG_StormTornado.asset";
                string pToxicVortex = $"{ProfilesDir}/Style_DarkARPG_ToxicVortex.asset";
                string pArcanePortal = $"{ProfilesDir}/Style_DarkARPG_ArcanePortal.asset";
                string pLegendaryPillar = $"{ProfilesDir}/Style_DarkARPG_LegendaryPillar.asset";
                string pArcaneWard = $"{ProfilesDir}/Style_DarkARPG_ArcaneWard.asset";

                var report = new M1CFullSpectrumReport
                {
                    unityVersion = Application.unityVersion,
                    renderPipeline = GraphicsSettings.currentRenderPipeline != null
                        ? GraphicsSettings.currentRenderPipeline.name
                        : "NONE",
                    timestampUtc = DateTime.UtcNow.ToString("O")
                };

                VerifyUrpSettings(report);
                AuditAllMaterialsAndShaders(report);

                const int width = 512;
                const int height = 512;
                const int fps = 20;

                // =========================================================================
                // TYPE 5: Continuous_Fluid_Env (Start 0..0.45s -> Loop 0.45..2.05s -> End 2.05..2.60s)
                // =========================================================================
                CaptureCase(report, outputDir, "orig_gaxil_looping_fire", "compare_07_continuous_fluid", "original",
                    "Original: Gaxil Static Loop Fire",
                    VfxArchetype.Continuous_Fluid_Env, VfxLifecycleMode.StartLoopEnd,
                    ArenaLightingMode.DarkGothicDungeon, ArenaCameraMode.ActionThirdPerson_3Quarter,
                    width, height, fps, 2.6f, 1.24f, null, null, null, string.Empty, false, false,
                    (arena, rec, prof) => BuildOrigGaxilLoopingFire(arena, 2.6f));

                CaptureCase(report, outputDir, "vfxforge_env_storm_tornado", "compare_07_continuous_fluid", "hero",
                    "VFX-Forge 8L: Storm Tornado",
                    VfxArchetype.Continuous_Fluid_Env, VfxLifecycleMode.StartLoopEnd,
                    ArenaLightingMode.DarkGothicDungeon, ArenaCameraMode.ActionThirdPerson_3Quarter,
                    width, height, fps, 2.6f, 1.24f, rFluid, pStormTornado, null, string.Empty, false, false,
                    (arena, rec, prof) => BuildVfxForgeTornado(arena, rec, prof, isToxicTransfer: false, duration: 2.6f));

                CaptureCase(report, outputDir, "vfxforge_env_toxic_vortex", "compare_07_continuous_fluid", "style_transfer",
                    "Style Transfer: Toxic Vortex",
                    VfxArchetype.Continuous_Fluid_Env, VfxLifecycleMode.StartLoopEnd,
                    ArenaLightingMode.DarkGothicDungeon, ArenaCameraMode.ActionThirdPerson_3Quarter,
                    width, height, fps, 2.6f, 1.24f, rFluid, pToxicVortex, null, string.Empty, false, false,
                    (arena, rec, prof) => BuildVfxForgeTornado(arena, rec, prof, isToxicTransfer: true, duration: 2.6f));

                // =========================================================================
                // TYPE 6: Status_Interaction (Start 0..0.50s -> Loop 0.50..2.05s -> End 2.05..2.60s)
                // =========================================================================
                CaptureCase(report, outputDir, "orig_nova_aura_pillar", "compare_08_status_interaction", "original",
                    "Original: NovaShader Static Aura",
                    VfxArchetype.Status_Interaction, VfxLifecycleMode.StartLoopEnd,
                    ArenaLightingMode.DarkGothicDungeon, ArenaCameraMode.ActionThirdPerson_3Quarter,
                    width, height, fps, 2.6f, 1.12f, null, null, null, string.Empty, false, false,
                    (arena, rec, prof) => BuildOrigPrefab(
                        "Assets/ThirdParty_MIT/NovaShader/Samples/Prefabs/pfb_eff_aura01.prefab",
                        new Vector3(0f, 0.20f, 0f), 2.6f));

                CaptureCase(report, outputDir, "vfxforge_status_arcane_portal", "compare_08_status_interaction", "hero",
                    "VFX-Forge 8L: Arcane Portal",
                    VfxArchetype.Status_Interaction, VfxLifecycleMode.StartLoopEnd,
                    ArenaLightingMode.DarkGothicDungeon, ArenaCameraMode.ActionThirdPerson_3Quarter,
                    width, height, fps, 2.6f, 1.12f, rStatus, pArcanePortal, null, string.Empty, false, false,
                    (arena, rec, prof) => BuildVfxForgeArcanePortal(arena, rec, prof, 2.6f));

                CaptureCase(report, outputDir, "vfxforge_status_pillar_dissolve", "compare_08_status_interaction", "style_transfer",
                    "Transfer: Pillar + 3Ch Dissolve",
                    VfxArchetype.Status_Interaction, VfxLifecycleMode.StartLoopEnd,
                    ArenaLightingMode.DarkGothicDungeon, ArenaCameraMode.ActionThirdPerson_3Quarter,
                    width, height, fps, 2.6f, 1.18f, rStatus, pLegendaryPillar, null, string.Empty, false, true,
                    (arena, rec, prof) => BuildVfxForgePillarAndDissolve(arena, rec, prof, 2.6f));

                // =========================================================================
                // RUNTIME API PARAMETER SWEEP (compare_09):
                // IDENTICAL Recipe + IDENTICAL Prefab Builder + ZERO Shader/Texture Edits!
                // Driven 100% via VfxParameterBlock + VfxDirectorController.ApplyParameterBlock(...)
                // =========================================================================
                var blockDefault = VfxParameterBlock.Empty
                    .WithUniformScale(1.0f)
                    .WithAoeRadius(2.5f)
                    .WithTempoScale(1.0f)
                    .WithEmissionGain(1.0f)
                    .WithLodTier(VfxLodTier.High);

                var blockEmpoweredGold = VfxParameterBlock.Empty
                    .WithAoeRadius(3.3f)
                    .WithTempoScale(1.35f)
                    .WithEmissionGain(1.85f)
                    .WithErosionSharpness(0.55f)
                    .WithPrimaryColorHdr(new Color(1.85f, 1.15f, 0.14f, 1f))
                    .WithSecondaryColorHdr(new Color(1.45f, 0.42f, 0.04f, 1f))
                    .WithLightIntensityScale(1.8f);

                var blockMobileLowEmerald = VfxParameterBlock.Empty
                    .WithLodTier(VfxLodTier.Low)
                    .WithParticleRateMultiplier(0.35f)
                    .WithDistortionPass(false)
                    .WithDebris(false)
                    .WithPrimaryColorHdr(new Color(0.28f, 2.35f, 1.48f, 1f))
                    .WithSecondaryColorHdr(new Color(0.08f, 0.92f, 0.58f, 1f));

                CaptureCase(report, outputDir, "api_sweep_01_default_high", "compare_09_runtime_param_api_sweep", "api_sweep",
                    "[Default High-LOD] scale=1.0 r=2.5m",
                    VfxArchetype.Zone_Shield_Aura, VfxLifecycleMode.StartLoopEnd,
                    ArenaLightingMode.DarkGothicDungeon, ArenaCameraMode.ActionThirdPerson_3Quarter,
                    width, height, fps, 2.6f, 1.32f, rZoneApi, pArcaneWard,
                    blockDefault, "scale=1.0 aoe=2.5m tempo=1.0 emit=1.0 LOD=High",
                    true, false,
                    (arena, rec, prof) => BuildVfxForgeApiSweepZone(arena, rec, prof, 2.6f));

                CaptureCase(report, outputDir, "api_sweep_02_empowered_gold", "compare_09_runtime_param_api_sweep", "api_sweep",
                    "[API Override] Empowered Gold",
                    VfxArchetype.Zone_Shield_Aura, VfxLifecycleMode.StartLoopEnd,
                    ArenaLightingMode.DarkGothicDungeon, ArenaCameraMode.ActionThirdPerson_3Quarter,
                    width, height, fps, 2.6f, 1.32f, rZoneApi, pArcaneWard,
                    blockEmpoweredGold, "aoe=3.3m tempo=1.35 emit=1.85 sharp=0.55 light=1.8x",
                    true, false,
                    (arena, rec, prof) => BuildVfxForgeApiSweepZone(arena, rec, prof, 2.6f));

                CaptureCase(report, outputDir, "api_sweep_03_mobile_low_emerald", "compare_09_runtime_param_api_sweep", "api_sweep",
                    "[API Override] Low-LOD Emerald",
                    VfxArchetype.Zone_Shield_Aura, VfxLifecycleMode.StartLoopEnd,
                    ArenaLightingMode.DarkGothicDungeon, ArenaCameraMode.ActionThirdPerson_3Quarter,
                    width, height, fps, 2.6f, 1.32f, rZoneApi, pArcaneWard,
                    blockMobileLowEmerald, "LOD=Low rate=0.35 distort=OFF debris=OFF",
                    true, false,
                    (arena, rec, prof) => BuildVfxForgeApiSweepZone(arena, rec, prof, 2.6f));

                // Tally pass counts strictly
                int heroL4 = 0, heroL7 = 0, styleL4 = 0, styleL7 = 0, apiL4 = 0, apiL7 = 0;
                for (int i = 0; i < report.cases.Count; i++)
                {
                    var c = report.cases[i];
                    if (c.role == "hero")
                    {
                        if (c.layer4Passed) heroL4++;
                        if (c.budgetVerdict == "PASS") heroL7++;
                    }
                    else if (c.role == "style_transfer")
                    {
                        if (c.layer4Passed) styleL4++;
                        if (c.budgetVerdict == "PASS") styleL7++;
                    }
                    else if (c.role == "api_sweep")
                    {
                        if (c.layer4Passed) apiL4++;
                        if (c.budgetVerdict == "PASS") apiL7++;
                    }
                }

                report.consoleErrorsDuringRun = _consoleErrorCounter;
                report.heroCasesPassedLayer4 = heroL4;
                report.heroCasesPassedLayer7 = heroL7;
                report.styleCasesPassedLayer4 = styleL4;
                report.styleCasesPassedLayer7 = styleL7;
                report.apiSweepCasesPassedLayer4 = apiL4;
                report.apiSweepCasesPassedLayer7 = apiL7;
                report.allRequiredGatesPassed =
                    report.pinkMaterialsFound == 0 &&
                    report.shaderErrorsFound == 0 &&
                    report.consoleErrorsDuringRun == 0 &&
                    report.urpDepthOpaqueHdrVerified &&
                    report.novaDistortionFeatureActive &&
                    heroL4 == 2 && heroL7 == 2 &&
                    styleL4 == 2 && styleL7 == 2 &&
                    apiL4 == 3 && apiL7 == 3;

                string reportJsonPath = Path.Combine(outputDir, "m1c_budget_report.json");
                File.WriteAllText(reportJsonPath, JsonUtility.ToJson(report, true));

                Debug.Log($"[VFXForge M1-C] Completed! Report={reportJsonPath}");
                Debug.Log($"[VFXForge M1-C] Hero L4={heroL4}/2 L7={heroL7}/2 | Style L4={styleL4}/2 L7={styleL7}/2 | ApiSweep L4={apiL4}/3 L7={apiL7}/3 | Pink={report.pinkMaterialsFound} | ShaderErr={report.shaderErrorsFound} | ConsoleErr={report.consoleErrorsDuringRun} | ALL_PASS={report.allRequiredGatesPassed}");
            }
            finally
            {
                Application.logMessageReceived -= OnLogMessageReceived;
            }
        }

        // =========================================================================
        // CORE CAPTURE & STRICT WORST-CASE PER-FRAME BUDGET EVALUATION
        // =========================================================================

        private static void CaptureCase(
            M1CFullSpectrumReport report,
            string outputDir,
            string caseId,
            string groupId,
            string role,
            string displayTitle,
            VfxArchetype archetype,
            VfxLifecycleMode lifecycleMode,
            ArenaLightingMode lightingMode,
            ArenaCameraMode cameraMode,
            int width,
            int height,
            int fps,
            float durationSeconds,
            float cameraDistMult,
            string recipeAssetPath,
            string styleProfileAssetPath,
            VfxParameterBlock? apiParameterOverride,
            string apiOverrideSummary,
            bool addShieldIntersectProp,
            bool addCharacterMannequinProp,
            Func<VfxShowcaseArenaRig, VfxRecipeAsset, BoundedStyleProfile, GameObject> builder)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var recipe = !string.IsNullOrEmpty(recipeAssetPath) ? AssetDatabase.LoadAssetAtPath<VfxRecipeAsset>(recipeAssetPath) : null;
            var styleProfile = !string.IsNullOrEmpty(styleProfileAssetPath) ? AssetDatabase.LoadAssetAtPath<BoundedStyleProfile>(styleProfileAssetPath) : null;
            var arena = VfxShowcaseArenaBuilder.BuildArena(lightingMode, cameraMode);

            if (addShieldIntersectProp)
            {
                var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
                var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                block.name = "Arena_ShieldIntersectStone";
                block.transform.SetParent(arena.transform, false);
                block.transform.position = new Vector3(1.58f, 0.55f, 0.72f);
                block.transform.rotation = Quaternion.Euler(0f, -24f, 0f);
                block.transform.localScale = new Vector3(0.75f, 1.10f, 0.75f);
                var blockMat = new Material(urpLit) { name = "VFXForge_IntersectStone_Mat" };
                blockMat.SetColor("_BaseColor", new Color(0.30f, 0.31f, 0.35f, 1f));
                blockMat.SetFloat("_Smoothness", 0.2f);
                block.GetComponent<Renderer>().sharedMaterial = blockMat;
            }

            if (addCharacterMannequinProp)
            {
                BuildDarkKnightMannequin(arena.transform);
            }

            arena.ApplyCamera(cameraMode, cameraDistMult);

            // Slight vertical framing lift for tall tornado / portal / pillar archetypes
            if (archetype == VfxArchetype.Continuous_Fluid_Env)
            {
                arena.mainCamera.transform.position = new Vector3(-2.85f, 2.85f, -7.15f);
                arena.mainCamera.transform.LookAt(new Vector3(0f, 1.55f, 0f), Vector3.up);
                arena.mainCamera.fieldOfView = 40f;
            }
            else if (caseId == "vfxforge_status_arcane_portal")
            {
                arena.mainCamera.transform.position = new Vector3(-1.60f, 2.15f, -6.10f);
                arena.mainCamera.transform.LookAt(new Vector3(0f, 1.50f, 0f), Vector3.up);
                arena.mainCamera.fieldOfView = 40f;
            }
            else if (caseId == "vfxforge_status_pillar_dissolve")
            {
                arena.mainCamera.transform.position = new Vector3(-2.15f, 2.25f, -6.15f);
                arena.mainCamera.transform.LookAt(new Vector3(0f, 1.55f, 0f), Vector3.up);
                arena.mainCamera.fieldOfView = 40f;
            }

            int consoleErrBefore = _consoleErrorCounter;
            var vfxRoot = builder(arena, recipe, styleProfile);
            var director = vfxRoot.GetComponent<VfxDirectorController>();
            if (director == null)
            {
                director = vfxRoot.AddComponent<VfxDirectorController>();
                director.oneShotDuration = durationSeconds;
            }
            director.billboardCamera = arena.mainCamera;
            director.RefreshCaches();

            // Layer 3 Style Application
            if (styleProfile != null)
            {
                if (!director.ApplyBoundedStyle(styleProfile, out string styleWarn))
                {
                    Debug.LogError($"[VFXForge M1-C] StyleProfile apply failed on {caseId}: {styleWarn}");
                }
            }

            // Runtime API Parameter Override (pure code, zero Prefab/Shader/Texture edits!)
            float tempoForCapture = 1.0f;
            if (apiParameterOverride.HasValue)
            {
                var pBlock = apiParameterOverride.Value;
                director.ApplyParameterBlock(in pBlock);
                if (pBlock.HasOverride(VfxParameterMask.TempoScale))
                {
                    tempoForCapture = pBlock.tempoScale;
                }
            }

            // Layer 4 Composition Validation
            bool l4Validated = false;
            bool l4Passed = true;
            string l4Summary = "N/A (Open-source original)";
            if (recipe != null)
            {
                var prevProfile = recipe.defaultStyleProfile;
                if (styleProfile != null) recipe.defaultStyleProfile = styleProfile;
                var l4Report = CompositionRuleValidator.Validate(recipe);
                recipe.defaultStyleProfile = prevProfile;

                l4Validated = true;
                l4Passed = l4Report.passed;
                l4Summary = l4Report.passed
                    ? $"PASS (0 errors, {l4Report.issues.Count} warnings/info)"
                    : $"FAIL ({l4Report.issues.Count} issues: {(l4Report.issues.Count > 0 ? l4Report.issues[0].message : "")})";
            }

            string framesDir = Path.Combine(outputDir, $"frames_{caseId}");
            Directory.CreateDirectory(framesDir);

            int totalFrames = Mathf.Max(1, Mathf.RoundToInt(durationSeconds * fps));
            var worstBudget = CaptureSequenceAndMeasureWorstBudget(
                arena.mainCamera, director, vfxRoot, archetype, framesDir, width, height, fps, totalFrames, tempoForCapture, consoleErrBefore);

            int triLimit = (archetype == VfxArchetype.Burst_Impact || archetype == VfxArchetype.Continuous_Fluid_Env)
                ? PerformanceBudgetGate.MaxTrianglesBurst
                : PerformanceBudgetGate.MaxTrianglesCompact;
            int batchLimit = PerformanceBudgetGate.MaxBatches;
            float vramLimit = PerformanceBudgetGate.MaxTextureVramMB;

            var finalChecks = new List<BudgetCheckItem>
            {
                new BudgetCheckItem { metric = "Triangles", actual = $"{worstBudget.totalTriangles}", limit = $"<= {triLimit}", passed = worstBudget.totalTriangles <= triLimit },
                new BudgetCheckItem { metric = "ActiveParticlesPeak", actual = $"{worstBudget.activeParticlesPeak}", limit = $"<= {PerformanceBudgetGate.MaxActiveParticles}", passed = worstBudget.activeParticlesPeak <= PerformanceBudgetGate.MaxActiveParticles },
                new BudgetCheckItem { metric = "EstimatedBatches", actual = $"{worstBudget.estimatedBatches}", limit = $"<= {batchLimit}", passed = worstBudget.estimatedBatches <= batchLimit },
                new BudgetCheckItem { metric = "TextureVRAM_MB", actual = $"{worstBudget.estimatedTextureVramMB:F2}", limit = $"<= {vramLimit:F1}", passed = worstBudget.estimatedTextureVramMB <= vramLimit },
                new BudgetCheckItem { metric = "PinkErrorMaterials", actual = $"{worstBudget.pinkErrorMaterialCount}", limit = "== 0", passed = worstBudget.pinkErrorMaterialCount == 0 },
                new BudgetCheckItem { metric = "ConsoleErrors", actual = $"{worstBudget.consoleErrorCount}", limit = "== 0", passed = worstBudget.consoleErrorCount == 0 },
            };

            bool allBudgetOk = true;
            for (int i = 0; i < finalChecks.Count; i++)
            {
                if (!finalChecks[i].passed) allBudgetOk = false;
            }

            report.cases.Add(new M1CCaseRecord
            {
                caseId = caseId,
                groupId = groupId,
                role = role,
                displayTitle = displayTitle,
                archetype = archetype.ToString(),
                lifecycleMode = lifecycleMode.ToString(),
                lightingMode = lightingMode.ToString(),
                cameraMode = cameraMode.ToString(),
                styleProfileId = styleProfile != null ? styleProfile.profileId : "original",
                apiOverrideSummary = apiOverrideSummary ?? string.Empty,
                width = width,
                height = height,
                fps = fps,
                frameCount = totalFrames,
                durationSeconds = durationSeconds,
                framesDirectory = framesDir,
                layer4Validated = l4Validated,
                layer4Passed = l4Passed,
                layer4Summary = l4Summary,
                budgetVerdict = allBudgetOk ? "PASS" : "FAIL",
                peakTriangles = worstBudget.totalTriangles,
                triangleLimit = triLimit,
                peakActiveParticles = worstBudget.activeParticlesPeak,
                peakEstimatedBatches = worstBudget.estimatedBatches,
                batchLimit = batchLimit,
                peakTextureVramMB = worstBudget.estimatedTextureVramMB,
                vramLimitMB = vramLimit,
                pinkMaterialCount = worstBudget.pinkErrorMaterialCount,
                consoleErrorCount = worstBudget.consoleErrorCount,
                checks = finalChecks
            });

            Debug.Log($"[M1-C Case] {caseId} | L4={(l4Validated ? (l4Passed ? "PASS" : "FAIL") : "N/A")} | L7={(allBudgetOk ? "PASS" : "FAIL")} | Tris={worstBudget.totalTriangles}/{triLimit} | Part={worstBudget.activeParticlesPeak} | Batch={worstBudget.estimatedBatches}/{batchLimit} | VRAM={worstBudget.estimatedTextureVramMB:F2}/{vramLimit:F1}MB");
        }

        private static PerformanceBudgetReport CaptureSequenceAndMeasureWorstBudget(
            Camera cam,
            VfxDirectorController director,
            GameObject vfxRoot,
            VfxArchetype archetype,
            string framesDir,
            int width,
            int height,
            int fps,
            int totalFrames,
            float tempoScale,
            int consoleErrBefore)
        {
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 1;
            rt.Create();

            var tex = new Texture2D(width, height, TextureFormat.RGB24, false, false);
            var particleSystems = vfxRoot.GetComponentsInChildren<ParticleSystem>(true);

            Vector3 baseCamPos = cam.transform.position;
            cam.targetTexture = rt;
            RenderTexture prevActive = RenderTexture.active;

            var worst = new PerformanceBudgetReport
            {
                targetName = vfxRoot.name,
                archetype = archetype.ToString()
            };

            var lifetimeTextures = new HashSet<Texture>();
            var lifetimeMaterials = new HashSet<Material>();

            try
            {
                float maxDuration = director.GetTotalDuration();
                for (int frame = 0; frame < totalFrames; frame++)
                {
                    float wallT = frame / (float)fps;
                    float evalT = Mathf.Abs(tempoScale - 1.0f) > 0.001f
                        ? Mathf.Min(maxDuration, wallT * tempoScale)
                        : wallT;

                    director.SimulateAt(evalT);

                    cam.transform.position = baseCamPos + cam.transform.right * director.CurrentCameraShakeOffset.x
                                                        + cam.transform.up * director.CurrentCameraShakeOffset.y;

                    int activeNow = 0;
                    for (int p = 0; p < particleSystems.Length; p++)
                    {
                        var ps = particleSystems[p];
                        if (ps != null && ps.gameObject.activeInHierarchy)
                        {
                            var psr = ps.GetComponent<ParticleSystemRenderer>();
                            if (psr == null || psr.enabled)
                            {
                                activeNow += ps.particleCount;
                            }
                        }
                    }

                    var frameEval = PerformanceBudgetGate.Evaluate(vfxRoot, archetype, activeNow, _consoleErrorCounter - consoleErrBefore);
                    worst.totalTriangles = Mathf.Max(worst.totalTriangles, frameEval.totalTriangles);
                    worst.activeParticlesPeak = Mathf.Max(worst.activeParticlesPeak, frameEval.activeParticlesPeak);
                    worst.estimatedBatches = Mathf.Max(worst.estimatedBatches, frameEval.estimatedBatches);
                    worst.estimatedTextureVramMB = Mathf.Max(worst.estimatedTextureVramMB, frameEval.estimatedTextureVramMB);
                    worst.pinkErrorMaterialCount = Mathf.Max(worst.pinkErrorMaterialCount, frameEval.pinkErrorMaterialCount);
                    worst.consoleErrorCount = Mathf.Max(worst.consoleErrorCount, frameEval.consoleErrorCount);

                    var renderers = vfxRoot.GetComponentsInChildren<Renderer>(true);
                    for (int r = 0; r < renderers.Length; r++)
                    {
                        var ren = renderers[r];
                        if (ren == null || !ren.enabled || !ren.gameObject.activeInHierarchy) continue;
                        foreach (var m in ren.sharedMaterials)
                        {
                            if (m == null || m.shader == null) continue;
                            lifetimeMaterials.Add(m);
                            foreach (var prop in m.GetTexturePropertyNames())
                            {
                                var tx = m.GetTexture(prop);
                                if (tx != null) lifetimeTextures.Add(tx);
                            }
                        }
                    }

                    cam.Render();

                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    tex.Apply();

                    File.WriteAllBytes(Path.Combine(framesDir, $"frame_{frame:D4}.png"), tex.EncodeToPNG());
                }

                long unionBytes = 0;
                foreach (var tx in lifetimeTextures)
                {
                    if (tx == null) continue;
                    long sz = UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(tx);
                    if (sz <= 0) sz = (long)tx.width * tx.height * 4L;
                    unionBytes += sz;
                }
                float unionMB = (float)Math.Round(unionBytes / (1024.0 * 1024.0), 3);
                worst.estimatedTextureVramMB = Mathf.Max(worst.estimatedTextureVramMB, unionMB);
                worst.uniqueMaterialCount = lifetimeMaterials.Count;
                worst.uniqueTextureCount = lifetimeTextures.Count;
            }
            finally
            {
                cam.transform.position = baseCamPos;
                cam.targetTexture = null;
                RenderTexture.active = prevActive;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(tex);
            }

            return worst;
        }

        // =========================================================================
        // TYPE 5: CONTINUOUS_FLUID_ENV (Original Gaxil Loop vs Storm Tornado vs Toxic Vortex)
        // =========================================================================

        private static GameObject BuildOrigGaxilLoopingFire(VfxShowcaseArenaRig arena, float duration)
        {
            var root = new GameObject("Orig_Gaxil_Looping_FireSmoke");
            root.transform.position = new Vector3(0f, 1.55f, 0f);

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Gaxil_StaticLoop_Quad";
            UnityEngine.Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(root.transform, false);
            quad.transform.localScale = new Vector3(1.90f, 3.25f, 1f);
            FaceCamera(quad.transform, arena.mainCamera);

            var shader = Shader.Find("VFXForge/URP17/6WayLitMV");
            var mat = new Material(shader) { name = "Orig_Gaxil_LoopFire_Mat" };
            var texRLT = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty_MIT/SixWaySpritesheets/Spritesheets/Looping fire and smoke/Looping_fire_smoke_six_point_1_tlr_.png");
            var texBBF = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty_MIT/SixWaySpritesheets/Spritesheets/Looping fire and smoke/Looping_fire_smoke_six_point_2_bbf_.png");
            var texMV = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty_MIT/SixWaySpritesheets/Spritesheets/Looping fire and smoke/Looping_fire_smoke_motion_vector.png");
            var texEmissive = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty_MIT/SixWaySpritesheets/Spritesheets/Looping fire and smoke/Looping_fire_smoke_emissive_and_scattering.png");
            var texAlpha = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty_MIT/SixWaySpritesheets/Spritesheets/Looping fire and smoke/Looping_fire_smoke_alpha.png");

            mat.SetTexture("_RLTMap", BuildPackedRltAlpha(texRLT, texAlpha) ?? texRLT);
            mat.SetTexture("_BBFMap", texBBF);
            mat.SetTexture("_MVMap", texMV);
            mat.SetTexture("_TempMap", texEmissive);
            mat.SetFloat("_UseFireAlphaMap", 0f);
            mat.SetVector("_FlipbookGrid", new Vector4(16f, 8f, 0f, 0f));
            mat.SetFloat("_MotionVectorStrength", 0.025f);
            mat.SetColor("_SmokeAlbedo", new Color(0.32f, 0.30f, 0.30f, 1f));
            mat.SetColor("_ShadowTint", new Color(0.06f, 0.05f, 0.06f, 1f));
            mat.SetColor("_EmissionColor", new Color(2.4f, 0.95f, 0.25f, 1f));
            mat.SetFloat("_EmissionIntensity", 2.8f);
            mat.SetFloat("_LightingResponse", 1.15f);
            mat.SetFloat("_SoftParticleFade", 0.45f);
            quad.GetComponent<Renderer>().sharedMaterial = mat;

            var dir = root.AddComponent<VfxDirectorController>();
            dir.lifecycleMode = VfxLifecycleMode.StartLoopEnd;
            dir.startDuration = 0.45f;
            dir.loopHoldDuration = 1.60f;
            dir.endDuration = 0.55f;
            dir.enableMicroShake = false;
            return root;
        }

        private static GameObject BuildVfxForgeTornado(
            VfxShowcaseArenaRig arena,
            VfxRecipeAsset recipe,
            BoundedStyleProfile style,
            bool isToxicTransfer,
            float duration)
        {
            var root = new GameObject($"VFXForge_ContinuousFluid_{style.profileId}");
            root.transform.position = Vector3.zero;

            var dir = root.AddComponent<VfxDirectorController>();
            dir.recipe = recipe;
            dir.SyncFromRecipe();
            dir.lifecycleMode = VfxLifecycleMode.StartLoopEnd;
            dir.startDuration = 0.45f;
            dir.loopHoldDuration = 1.60f;
            dir.endDuration = 0.55f;
            dir.enableMicroShake = false;

            float rotMult = isToxicTransfer ? 0.85f : 1.0f;
            var shader = Shader.Find("VFXForge/URP17/ArchetypeMeshErosion");
            var swirlTex = LoadPoolTex("04_Textures/archetypes_5_6/vfx_tornado_swirl_1k.png");
            var toxicTex = LoadPoolTex("04_Textures/archetypes_5_6/vfx_toxic_mist_loop_1k.png");
            var causticTex = LoadPoolTex("04_Textures/archetypes_5_6/vfx_water_caustic_ripple_1k.png");
            var fbmTex = LoadPoolTex("04_Textures/vfx_noise_perlin_fbm_1k.png");
            var warpTex = LoadPoolTex("04_Textures/vfx_noise_domain_warp_1k.png");

            // 1. Inner Core Vortex Cone (400 tris, Y=0..3.0m, fast upward spiral)
            var innerCone = CreatePoolMeshObject("Fluid_01_InnerTornadoCore", "03_Meshes/vfx_mesh_tornado_cone.obj", root.transform, Vector3.zero);
            var innerMat = new Material(shader) { name = "VFXForge_TornadoInnerCore_Mat" };
            innerMat.SetTexture("_MainTex", swirlTex);
            innerMat.SetTexture("_NoiseTex", fbmTex);
            innerMat.SetTexture("_DistortTex", warpTex);
            innerMat.SetFloat("_PillarBeamMode", 1.0f);
            innerMat.SetVector("_UVTilingOffset", new Vector4(2.0f, 1.0f, 0f, 0f));
            innerMat.SetVector("_MainScroll", new Vector4(1.45f * rotMult, -0.75f * rotMult, 2.35f * rotMult, -1.45f * rotMult));
            innerMat.SetVector("_NoiseScroll", new Vector4(2.2f, 2.2f, 0.8f, -1.2f));
            innerMat.SetVector("_DistortScroll", new Vector4(1.6f, 1.6f, -0.45f, -0.85f));
            innerMat.SetFloat("_WarpStrength", 0.055f);
            innerMat.SetFloat("_ErosionSoftness", 0.14f);
            innerMat.SetFloat("_EdgeGlowWidth", 0.14f);
            innerMat.SetFloat("_FresnelPower", 2.0f);
            innerMat.SetFloat("_FresnelIntensity", 1.35f);
            innerMat.SetFloat("_FresnelUnmasked", 0.0f);
            innerMat.SetFloat("_IntersectionDepth", 0.45f);
            innerMat.SetFloat("_IntersectionIntensity", 1.4f);
            innerMat.SetFloat("_RevealSoftness", 0.25f);
            innerMat.SetFloat("_UseManualTime", 1f);
            innerMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            innerMat.SetFloat("_DstBlend", (float)BlendMode.One); // Additive energetic core
            innerCone.GetComponent<Renderer>().sharedMaterial = innerMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "InnerTornadoCone",
                targetObject = innerCone,
                delayMs = 0f,
                durationSeconds = 2.58f,
                baseScale = new Vector3(0.86f, 1.04f, 0.86f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.18f, 1.0f), new Keyframe(0.50f, 1.06f), new Keyframe(0.78f, 0.98f), new Keyframe(1f, 0.55f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.22f), new Keyframe(0.18f, 1.0f), new Keyframe(0.78f, 1.02f), new Keyframe(1f, 0.72f)),
                nonUniformScaleZ = new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.18f, 1.0f), new Keyframe(0.50f, 1.06f), new Keyframe(0.78f, 0.98f), new Keyframe(1f, 0.55f)),
                animateLocalRotation = true,
                baseLocalEuler = Vector3.zero,
                rotationEulerPerSecond = new Vector3(0f, 215f * rotMult, 0f),
                driveShaderCurves = true,
                verticalRevealCurve = new AnimationCurve(new Keyframe(0f, 0.10f), new Keyframe(0.18f, 3.60f), new Keyframe(0.80f, 3.60f), new Keyframe(1f, 3.60f)),
                erosionCurve = new AnimationCurve(new Keyframe(0f, 0.72f), new Keyframe(0.17f, 0.24f), new Keyframe(0.78f, 0.26f), new Keyframe(1f, 0.98f)),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0.12f), new Keyframe(0.16f, 0.78f), new Keyframe(0.78f, 0.74f), new Keyframe(1f, 0f))
            });

            // 2. Outer Counter-Rotating Sheath Shell (360 tris, Y=0..3.25m, storm wind vs toxic mist!)
            var outerShell = CreatePoolMeshObject("Fluid_02_OuterVortexShell", "03_Meshes/archetypes_5_6/vfx_mesh_tornado_outer_shell.obj", root.transform, Vector3.zero);
            var outerMat = new Material(shader) { name = isToxicTransfer ? "VFXForge_ToxicOuterMist_Mat" : "VFXForge_TornadoOuterShell_Mat" };
            outerMat.SetTexture("_MainTex", isToxicTransfer ? toxicTex : swirlTex);
            outerMat.SetTexture("_NoiseTex", isToxicTransfer ? swirlTex : fbmTex);
            outerMat.SetTexture("_DistortTex", warpTex);
            outerMat.SetFloat("_PillarBeamMode", 1.0f);
            outerMat.SetVector("_UVTilingOffset", isToxicTransfer ? new Vector4(2.4f, 1.8f, 0f, 0f) : new Vector4(1.6f, 1.0f, 0f, 0f));
            outerMat.SetVector("_MainScroll", isToxicTransfer
                ? new Vector4(-0.55f, -0.58f, 0.45f, -0.88f)
                : new Vector4(-0.75f, -0.45f, -1.25f, -0.82f));
            outerMat.SetVector("_NoiseScroll", new Vector4(1.8f, 1.8f, -0.65f, -0.95f));
            outerMat.SetVector("_DistortScroll", new Vector4(1.4f, 1.4f, 0.40f, -0.65f));
            outerMat.SetFloat("_WarpStrength", isToxicTransfer ? 0.085f : 0.06f);
            outerMat.SetFloat("_ErosionSoftness", 0.18f);
            outerMat.SetFloat("_EdgeGlowWidth", 0.18f);
            outerMat.SetFloat("_FresnelPower", 2.2f);
            outerMat.SetFloat("_FresnelIntensity", isToxicTransfer ? 1.45f : 1.35f);
            outerMat.SetFloat("_FresnelUnmasked", 0.12f);
            outerMat.SetFloat("_IntersectionDepth", 0.55f);
            outerMat.SetFloat("_IntersectionIntensity", 1.55f);
            outerMat.SetFloat("_RevealSoftness", 0.30f);
            outerMat.SetFloat("_UseManualTime", 1f);
            outerMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            outerMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); // Volumetric translucent outer sheath
            outerShell.GetComponent<Renderer>().sharedMaterial = outerMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "OuterVortexShell",
                targetObject = outerShell,
                delayMs = 50f,
                durationSeconds = 2.53f,
                baseScale = new Vector3(1.00f, 1.02f, 1.00f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.38f), new Keyframe(0.20f, 1.0f), new Keyframe(0.52f, 1.08f), new Keyframe(0.79f, 0.98f), new Keyframe(1f, 0.85f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(0.20f, 1.0f), new Keyframe(0.79f, 1.02f), new Keyframe(1f, 0.80f)),
                nonUniformScaleZ = new AnimationCurve(new Keyframe(0f, 0.38f), new Keyframe(0.20f, 1.0f), new Keyframe(0.52f, 1.08f), new Keyframe(0.79f, 0.98f), new Keyframe(1f, 0.85f)),
                animateLocalRotation = true,
                baseLocalEuler = Vector3.zero,
                rotationEulerPerSecond = new Vector3(0f, -120f * rotMult, 0f),
                driveShaderCurves = true,
                verticalRevealCurve = new AnimationCurve(new Keyframe(0f, 0.15f), new Keyframe(0.20f, 3.80f), new Keyframe(0.80f, 3.80f), new Keyframe(1f, 3.80f)),
                erosionCurve = new AnimationCurve(new Keyframe(0f, 0.78f), new Keyframe(0.18f, 0.30f), new Keyframe(0.78f, 0.32f), new Keyframe(1f, 0.98f)),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0.0f), new Keyframe(0.16f, isToxicTransfer ? 0.68f : 0.56f), new Keyframe(0.78f, isToxicTransfer ? 0.64f : 0.52f), new Keyframe(1f, 0f))
            });

            // 3. Ground Expanding Caustic Dust/Miasma Wave Ring (2 tris, 1.18x spatial lock vs outer funnel)
            var groundRing = CreateNoColliderQuad("Fluid_03_GroundCausticRing", root.transform, new Vector3(0f, 0.035f, 0f));
            var ringMat = new Material(shader) { name = "VFXForge_FluidGroundCaustic_Mat" };
            ringMat.SetTexture("_MainTex", LoadPoolTex("04_Textures/vfx_mask_magic_ring_1k.png"));
            ringMat.SetTexture("_NoiseTex", causticTex);
            ringMat.SetTexture("_DistortTex", warpTex);
            ringMat.SetVector("_NoiseScroll", new Vector4(2.8f, 2.8f, 0.65f, -0.65f));
            ringMat.SetVector("_DistortScroll", new Vector4(1.8f, 1.8f, -0.45f, 0.55f));
            ringMat.SetFloat("_WarpStrength", 0.08f);
            ringMat.SetFloat("_ErosionSoftness", 0.16f);
            ringMat.SetFloat("_EdgeGlowWidth", 0.18f);
            ringMat.SetFloat("_FresnelIntensity", 0f);
            ringMat.SetFloat("_IntersectionIntensity", 0f);
            ringMat.SetFloat("_UseManualTime", 1f);
            ringMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            ringMat.SetFloat("_DstBlend", (float)BlendMode.One);
            groundRing.GetComponent<Renderer>().sharedMaterial = ringMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "GroundCausticWave",
                targetObject = groundRing,
                delayMs = 20f,
                durationSeconds = 2.55f,
                baseScale = new Vector3(4.15f, 4.15f, 1f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.18f, 1.0f), new Keyframe(0.55f, 1.08f), new Keyframe(0.80f, 1.02f), new Keyframe(1f, 1.18f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.18f, 1.0f), new Keyframe(0.55f, 1.08f), new Keyframe(0.80f, 1.02f), new Keyframe(1f, 1.18f)),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f),
                animateLocalRotation = true,
                baseLocalEuler = new Vector3(90f, 0f, 0f),
                rotationEulerPerSecond = new Vector3(0f, 0f, 95f * rotMult),
                driveShaderCurves = true,
                erosionCurve = new AnimationCurve(new Keyframe(0f, 0.65f), new Keyframe(0.18f, 0.12f), new Keyframe(0.78f, 0.14f), new Keyframe(1f, 0.96f)),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.15f, 1.15f), new Keyframe(0.78f, 1.05f), new Keyframe(1f, 0f))
            });

            // 4. Lightweight Nova Air Distortion Card over Funnel (2 tris)
            var distQuad = CreateNoColliderQuad("Fluid_04_NovaAirDistortion", root.transform, new Vector3(0f, 1.55f, 0f));
            FaceCamera(distQuad.transform, arena.mainCamera);
            distQuad.GetComponent<Renderer>().sharedMaterial = CreateNovaDistortionMaterial("VFXForge_TornadoDistort_Mat", 0.055f);
            dir.cues.Add(new VfxCueEntry
            {
                cueName = "NovaAirDistortion",
                targetObject = distQuad,
                delayMs = 180f,
                durationSeconds = 2.05f,
                baseScale = new Vector3(3.0f, 3.2f, 1f),
                nonUniformScaleX = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleY = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f)
            });

            // 5. Spiraling Basalt Debris Rocks (6 rocks -> ~1068 tris, well inside <= 2500 budget!)
            var debrisGo = CreateSpiralingVortexDebris(root.transform, 6);
            dir.cues.Add(new VfxCueEntry
            {
                cueName = "SpiralingDebris",
                targetObject = debrisGo,
                delayMs = 100f,
                durationSeconds = 2.40f,
                baseScale = Vector3.one,
                nonUniformScaleX = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleY = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f)
            });

            // 6. Spiraling Wind Sparks / Toxic Acid Bubbles (42 particles -> 84 tris)
            var sparkTex = isToxicTransfer
                ? LoadPoolTex("01_RawCC0/kenney_particles/circle_05.png")
                : LoadPoolTex("01_RawCC0/kenney_particles/spark_01.png");
            var swirlSparks = CreateSpiralingVortexSparks(root.transform, sparkTex, isToxicTransfer, 42);
            dir.cues.Add(new VfxCueEntry
            {
                cueName = "SpiralingVortexParticles",
                targetObject = swirlSparks,
                delayMs = 80f,
                durationSeconds = 2.45f,
                baseScale = Vector3.one,
                nonUniformScaleX = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleY = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f)
            });

            // 7. Breathing Storm / Toxic Point Light
            var ptLight = CreateTransientLight(root.transform, new Vector3(0f, 1.35f, -0.35f));
            dir.transientLight = ptLight;
            dir.lightColor = style.transientLightColor;
            dir.peakLightIntensity = 13.5f;
            dir.lightRange = 8.5f;
            dir.lightFlickerAmount = 0.16f;
            dir.lightPulseCurve = new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(0.18f, 0.95f),
                new Keyframe(0.50f, 1.0f),
                new Keyframe(0.78f, 0.90f),
                new Keyframe(1f, 0f)
            );

            return root;
        }

        // =========================================================================
        // TYPE 6: STATUS_INTERACTION (Original Nova Aura vs Arcane Portal vs Legendary Pillar + 3Ch Dissolve)
        // =========================================================================

        private static GameObject BuildVfxForgeArcanePortal(
            VfxShowcaseArenaRig arena,
            VfxRecipeAsset recipe,
            BoundedStyleProfile style,
            float duration)
        {
            var root = new GameObject($"VFXForge_StatusPortal_{style.profileId}");
            root.transform.position = Vector3.zero;

            var dir = root.AddComponent<VfxDirectorController>();
            dir.recipe = recipe;
            dir.SyncFromRecipe();
            dir.lifecycleMode = VfxLifecycleMode.StartLoopEnd;
            dir.startDuration = 0.50f;
            dir.loopHoldDuration = 1.55f;
            dir.endDuration = 0.55f;
            dir.enableMicroShake = false;

            var shader = Shader.Find("VFXForge/URP17/ArchetypeMeshErosion");
            var vortexTex = LoadPoolTex("04_Textures/archetypes_5_6/vfx_portal_vortex_2k.png");
            var rimRunesTex = LoadPoolTex("04_Textures/archetypes_5_6/vfx_portal_rim_runes_2k.png");
            var fbmTex = LoadPoolTex("04_Textures/vfx_noise_perlin_fbm_1k.png");
            var warpTex = LoadPoolTex("04_Textures/vfx_noise_domain_warp_1k.png");
            var voronoiTex = LoadPoolTex("04_Textures/vfx_noise_voronoi_caustics_1k.png");
            var glowTex = LoadPoolTex("04_Textures/vfx_mask_soft_radial_glow_512.png");

            Vector3 portalCenter = new Vector3(0f, 1.52f, 0f);
            // Slight yaw toward the 3/4 camera so portal reads clearly with 3D rim perspective!
            var portalPivot = new GameObject("Portal_FacingPivot");
            portalPivot.transform.SetParent(root.transform, false);
            portalPivot.transform.localPosition = portalCenter;
            portalPivot.transform.localRotation = Quaternion.Euler(0f, 16f, 0f);

            // 1. Deep Violet Void Horizon Backdrop (2 tris, clean soft radial AlphaBlend dark core via vertex color, zero black jagged border!)
            var voidQuad = CreateNoColliderQuad("Portal_01_VoidHorizonCore", portalPivot.transform, new Vector3(0f, 0f, 0.10f));
            TintMeshVertices(voidQuad.GetComponent<MeshFilter>(), new Color(0.05f, 0.012f, 0.14f, 1f));
            var voidMat = new Material(shader) { name = "VFXForge_PortalVoidHorizon_Mat" };
            voidMat.SetTexture("_MainTex", glowTex);
            voidMat.SetTexture("_NoiseTex", fbmTex);
            voidMat.SetTexture("_DistortTex", warpTex);
            voidMat.SetFloat("_WarpStrength", 0.015f);
            voidMat.SetFloat("_ErosionSoftness", 0.35f);
            voidMat.SetFloat("_FresnelIntensity", 0f);
            voidMat.SetFloat("_IntersectionIntensity", 0f);
            voidMat.SetFloat("_UseManualTime", 1f);
            voidMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            voidMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            voidMat.renderQueue = (int)RenderQueue.Transparent - 2;
            voidQuad.GetComponent<Renderer>().sharedMaterial = voidMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "VoidHorizonBackdrop",
                targetObject = voidQuad,
                delayMs = 0f,
                durationSeconds = 2.58f,
                baseScale = new Vector3(2.25f, 2.25f, 1f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.05f), new Keyframe(0.19f, 1.0f), new Keyframe(0.79f, 1.02f), new Keyframe(1f, 0.02f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.05f), new Keyframe(0.19f, 1.0f), new Keyframe(0.79f, 1.02f), new Keyframe(1f, 0.02f)),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f),
                driveShaderCurves = true,
                erosionCurve = AnimationCurve.Constant(0f, 1f, 0.06f),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.18f, 0.88f), new Keyframe(0.79f, 0.85f), new Keyframe(1f, 0f))
            });

            // 2. Core 2K Logarithmic Vortex Nebula (2 tris, clockwise spin, rich arcane violet nebula arms with dark event horizon center)
            var vortexQuad = CreateNoColliderQuad("Portal_02_VortexNebula2K", portalPivot.transform, new Vector3(0f, 0f, 0.03f));
            var vortexMat = new Material(shader) { name = "VFXForge_PortalVortex2K_Mat" };
            vortexMat.SetTexture("_MainTex", vortexTex);
            vortexMat.SetTexture("_NoiseTex", fbmTex);
            vortexMat.SetTexture("_DistortTex", warpTex);
            vortexMat.SetFloat("_UseMainAlphaOnly", 1f);
            vortexMat.SetFloat("_WarpStrength", 0.015f);
            vortexMat.SetFloat("_ErosionSoftness", 0.14f);
            vortexMat.SetFloat("_EdgeGlowWidth", 0.12f);
            vortexMat.SetFloat("_FresnelIntensity", 0f);
            vortexMat.SetFloat("_IntersectionIntensity", 0f);
            vortexMat.SetFloat("_UseManualTime", 1f);
            vortexMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            vortexMat.SetFloat("_DstBlend", (float)BlendMode.One);
            vortexQuad.GetComponent<Renderer>().sharedMaterial = vortexMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "PortalVortex2K",
                targetObject = vortexQuad,
                delayMs = 0f,
                durationSeconds = 2.58f,
                baseScale = new Vector3(2.58f, 2.58f, 1f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.06f), new Keyframe(0.19f, 1.0f), new Keyframe(0.50f, 1.04f), new Keyframe(0.79f, 1.0f), new Keyframe(1f, 0.04f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.06f), new Keyframe(0.19f, 1.0f), new Keyframe(0.50f, 1.04f), new Keyframe(0.79f, 1.0f), new Keyframe(1f, 0.04f)),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f),
                animateLocalRotation = true,
                baseLocalEuler = Vector3.zero,
                rotationEulerPerSecond = new Vector3(0f, 0f, -58f),
                driveShaderCurves = true,
                erosionCurve = new AnimationCurve(new Keyframe(0f, 0.65f), new Keyframe(0.18f, 0.16f), new Keyframe(0.79f, 0.16f), new Keyframe(1f, 0.92f)),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0.20f), new Keyframe(0.18f, 0.78f), new Keyframe(0.79f, 0.74f), new Keyframe(1f, 0f))
            });

            // 3. Outer 2K Counter-Rotating Rune Ring (2 tris, crisp cyan-ice rim runes via _UseMainAlphaOnly=2!)
            var runesQuad = CreateNoColliderQuad("Portal_03_RimRunes2K", portalPivot.transform, new Vector3(0f, 0f, -0.05f));
            var runesMat = new Material(shader) { name = "VFXForge_PortalRimRunes2K_Mat" };
            runesMat.SetTexture("_MainTex", rimRunesTex);
            runesMat.SetTexture("_NoiseTex", fbmTex);
            runesMat.SetTexture("_DistortTex", warpTex);
            runesMat.SetFloat("_UseMainAlphaOnly", 2f); // Uses SecondaryColor (Crisp Cyan) for dual-tone Violet Core + Cyan Runes!
            runesMat.SetFloat("_WarpStrength", 0.004f); // Ultra crisp 2K rune edges
            runesMat.SetFloat("_ErosionSoftness", 0.08f);
            runesMat.SetFloat("_EdgeGlowWidth", 0.08f);
            runesMat.SetFloat("_FresnelIntensity", 0f);
            runesMat.SetFloat("_IntersectionIntensity", 0f);
            runesMat.SetFloat("_UseManualTime", 1f);
            runesMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            runesMat.SetFloat("_DstBlend", (float)BlendMode.One);
            runesQuad.GetComponent<Renderer>().sharedMaterial = runesMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "PortalRimRunes2K",
                targetObject = runesQuad,
                delayMs = 40f,
                durationSeconds = 2.54f,
                baseScale = new Vector3(2.74f, 2.74f, 1f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.18f), new Keyframe(0.19f, 1.0f), new Keyframe(0.79f, 1.0f), new Keyframe(1f, 0.12f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.18f), new Keyframe(0.19f, 1.0f), new Keyframe(0.79f, 1.0f), new Keyframe(1f, 0.12f)),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f),
                animateLocalRotation = true,
                baseLocalEuler = Vector3.zero,
                rotationEulerPerSecond = new Vector3(0f, 0f, 34f),
                driveShaderCurves = true,
                erosionCurve = new AnimationCurve(new Keyframe(0f, 0.72f), new Keyframe(0.17f, 0.03f), new Keyframe(0.79f, 0.03f), new Keyframe(1f, 0.95f)),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.17f, 1.05f), new Keyframe(0.79f, 1.00f), new Keyframe(1f, 0f))
            });

            // 4. 3D Faceted Energy Portal Ring Mesh (320 tris, cyan-violet Fresnel rim + scrolling energy)
            var ringMeshGo = CreatePoolMeshObject("Portal_04_EnergyRing3D", "03_Meshes/archetypes_5_6/vfx_mesh_portal_ring.obj", portalPivot.transform, Vector3.zero);
            var ringMeshMat = new Material(shader) { name = "VFXForge_PortalRing3D_Mat" };
            ringMeshMat.SetTexture("_MainTex", voronoiTex);
            ringMeshMat.SetTexture("_NoiseTex", fbmTex);
            ringMeshMat.SetTexture("_DistortTex", warpTex);
            ringMeshMat.SetVector("_UVTilingOffset", new Vector4(4.0f, 1.5f, 0f, 0f));
            ringMeshMat.SetVector("_MainScroll", new Vector4(0.85f, 0.25f, 0f, 0f));
            ringMeshMat.SetVector("_NoiseScroll", new Vector4(3.0f, 1.5f, -0.8f, 0.4f));
            ringMeshMat.SetFloat("_WarpStrength", 0.045f);
            ringMeshMat.SetFloat("_ErosionSoftness", 0.14f);
            ringMeshMat.SetFloat("_EdgeGlowWidth", 0.16f);
            ringMeshMat.SetFloat("_FresnelPower", 1.95f);
            ringMeshMat.SetFloat("_FresnelIntensity", 2.05f);
            ringMeshMat.SetFloat("_FresnelUnmasked", 1.0f); // Strong cyan secondary Fresnel rim on 3D prism!
            ringMeshMat.SetFloat("_IntersectionIntensity", 0f);
            ringMeshMat.SetFloat("_UseManualTime", 1f);
            ringMeshMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            ringMeshMat.SetFloat("_DstBlend", (float)BlendMode.One);
            ringMeshGo.GetComponent<Renderer>().sharedMaterial = ringMeshMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "PortalEnergyRing3D",
                targetObject = ringMeshGo,
                delayMs = 60f,
                durationSeconds = 2.52f,
                baseScale = new Vector3(0.88f, 0.88f, 1.15f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.15f), new Keyframe(0.19f, 1.0f), new Keyframe(0.52f, 1.03f), new Keyframe(0.79f, 1.0f), new Keyframe(1f, 0.10f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.15f), new Keyframe(0.19f, 1.0f), new Keyframe(0.52f, 1.03f), new Keyframe(0.79f, 1.0f), new Keyframe(1f, 0.10f)),
                nonUniformScaleZ = new AnimationCurve(new Keyframe(0f, 0.20f), new Keyframe(0.19f, 1.0f), new Keyframe(0.79f, 1.0f), new Keyframe(1f, 0.15f)),
                animateLocalRotation = true,
                baseLocalEuler = Vector3.zero,
                rotationEulerPerSecond = new Vector3(0f, 0f, -24f),
                driveShaderCurves = true,
                erosionCurve = new AnimationCurve(new Keyframe(0f, 0.65f), new Keyframe(0.18f, 0.24f), new Keyframe(0.79f, 0.24f), new Keyframe(1f, 0.96f)),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.18f, 0.68f), new Keyframe(0.79f, 0.64f), new Keyframe(1f, 0f))
            });

            // 5. Nova Space Refraction Card over Portal Horizon (2 tris)
            var refQuad = CreateNoColliderQuad("Portal_05_NovaSpaceRefraction", portalPivot.transform, new Vector3(0f, 0f, -0.09f));
            refQuad.GetComponent<Renderer>().sharedMaterial = CreateNovaDistortionMaterial("VFXForge_PortalDistort_Mat", 0.06f);
            dir.cues.Add(new VfxCueEntry
            {
                cueName = "PortalSpaceRefraction",
                targetObject = refQuad,
                delayMs = 200f,
                durationSeconds = 2.00f,
                baseScale = new Vector3(2.85f, 2.85f, 1f),
                nonUniformScaleX = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleY = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f)
            });

            // 6. Ground Reflection Aura under Portal (2 tris, grounds floating vertical portal onto arena floor)
            var floorGlow = CreateNoColliderQuad("Portal_06_GroundReflection", root.transform, new Vector3(0f, 0.03f, 0f));
            var floorGlowMat = new Material(shader) { name = "VFXForge_PortalFloorGlow_Mat" };
            floorGlowMat.SetTexture("_MainTex", glowTex);
            floorGlowMat.SetTexture("_NoiseTex", fbmTex);
            floorGlowMat.SetTexture("_DistortTex", warpTex);
            floorGlowMat.SetFloat("_WarpStrength", 0.02f);
            floorGlowMat.SetFloat("_ErosionSoftness", 0.25f);
            floorGlowMat.SetFloat("_FresnelIntensity", 0f);
            floorGlowMat.SetFloat("_IntersectionIntensity", 0f);
            floorGlowMat.SetFloat("_UseManualTime", 1f);
            floorGlowMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            floorGlowMat.SetFloat("_DstBlend", (float)BlendMode.One);
            floorGlow.GetComponent<Renderer>().sharedMaterial = floorGlowMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "PortalGroundGlow",
                targetObject = floorGlow,
                delayMs = 60f,
                durationSeconds = 2.48f,
                baseScale = new Vector3(3.4f, 1.95f, 1f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(0.20f, 1.0f), new Keyframe(0.79f, 1.0f), new Keyframe(1f, 0.15f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(0.20f, 1.0f), new Keyframe(0.79f, 1.0f), new Keyframe(1f, 0.15f)),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f),
                animateLocalRotation = true,
                baseLocalEuler = new Vector3(90f, 16f, 0f),
                rotationEulerPerSecond = Vector3.zero,
                driveShaderCurves = true,
                erosionCurve = AnimationCurve.Constant(0f, 1f, 0.05f),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.20f, 0.85f), new Keyframe(0.79f, 0.80f), new Keyframe(1f, 0f))
            });

            // 7. Centripetal & Drifting Star Motes (36 particles -> 72 tris)
            var starMotes = CreatePortalStarMotes(portalPivot.transform, LoadPoolTex("01_RawCC0/kenney_particles/star_07.png"), 36);
            dir.cues.Add(new VfxCueEntry
            {
                cueName = "PortalStarMotes",
                targetObject = starMotes,
                delayMs = 120f,
                durationSeconds = 2.38f,
                baseScale = Vector3.one,
                nonUniformScaleX = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleY = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f)
            });

            // 8. Arcane Portal Breathing Point Light
            var ptLight = CreateTransientLight(root.transform, new Vector3(0f, 1.65f, -0.55f));
            dir.transientLight = ptLight;
            dir.lightColor = style.transientLightColor;
            dir.peakLightIntensity = 15.0f;
            dir.lightRange = 9.0f;
            dir.lightFlickerAmount = 0.10f;
            dir.lightPulseCurve = new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(0.20f, 1.0f),
                new Keyframe(0.50f, 0.86f),
                new Keyframe(0.79f, 0.96f),
                new Keyframe(1f, 0f)
            );

            return root;
        }

        private static GameObject BuildVfxForgePillarAndDissolve(
            VfxShowcaseArenaRig arena,
            VfxRecipeAsset recipe,
            BoundedStyleProfile style,
            float duration)
        {
            var root = new GameObject($"VFXForge_StatusPillarDissolve_{style.profileId}");
            root.transform.position = Vector3.zero;

            var dir = root.AddComponent<VfxDirectorController>();
            dir.recipe = recipe;
            dir.SyncFromRecipe();
            dir.lifecycleMode = VfxLifecycleMode.StartLoopEnd;
            dir.startDuration = 0.50f;
            dir.loopHoldDuration = 1.55f;
            dir.endDuration = 0.55f;
            dir.enableMicroShake = false;

            var shader = Shader.Find("VFXForge/URP17/ArchetypeMeshErosion");
            var pillarTex = LoadPoolTex("04_Textures/archetypes_5_6/vfx_pillar_beam_1k.png");
            var dissolveTex = LoadPoolTex("04_Textures/archetypes_5_6/vfx_status_dissolve_1k.png");
            var outerRunesTex = LoadPoolTex("04_Textures/magic_circle/vfx_circle_outer_runes_2k.png");
            var fbmTex = LoadPoolTex("04_Textures/vfx_noise_perlin_fbm_1k.png");
            var warpTex = LoadPoolTex("04_Textures/vfx_noise_domain_warp_1k.png");
            var glowTex = LoadPoolTex("04_Textures/vfx_mask_soft_radial_glow_512.png");

            // 1. Center Character Envelope Shell (320 tris, Y=0..2.0m): Live 3-Channel Status Dissolve (Frost G -> Burn R -> Shock B) + Fresnel Edge!
            var statusShell = CreatePoolMeshObject("Status_01_CharacterDissolveShell", "03_Meshes/archetypes_5_6/vfx_mesh_status_shell.obj", root.transform, new Vector3(0f, 0.04f, 0f));
            var shellMat = new Material(shader) { name = "VFXForge_Status3ChDissolve_Mat" };
            shellMat.SetTexture("_MainTex", dissolveTex);
            shellMat.SetTexture("_NoiseTex", fbmTex);
            shellMat.SetTexture("_DistortTex", warpTex);
            shellMat.SetFloat("_StatusDissolveMode", 4.0f); // Cycles G=Frost -> R=Burn -> B=Shock with crisp Fresnel & glowing melt edge!
            shellMat.SetVector("_UVTilingOffset", new Vector4(2.4f, 2.2f, 0f, 0f));
            shellMat.SetVector("_MainScroll", new Vector4(0.08f, -0.18f, 0f, 0f));
            shellMat.SetVector("_NoiseScroll", new Vector4(2.0f, 2.0f, 0.15f, -0.35f));
            shellMat.SetFloat("_WarpStrength", 0.03f);
            shellMat.SetFloat("_ErosionSoftness", 0.07f);
            shellMat.SetFloat("_EdgeGlowWidth", 0.14f);
            shellMat.SetFloat("_FresnelPower", 2.0f);
            shellMat.SetFloat("_FresnelIntensity", 2.65f);
            shellMat.SetFloat("_FresnelUnmasked", 0.65f);
            shellMat.SetFloat("_IntersectionDepth", 0.35f);
            shellMat.SetFloat("_IntersectionIntensity", 1.8f);
            shellMat.SetFloat("_RevealSoftness", 0.18f);
            shellMat.SetFloat("_UseManualTime", 1f);
            shellMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            shellMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            statusShell.GetComponent<Renderer>().sharedMaterial = shellMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "CharacterStatusDissolveShell",
                targetObject = statusShell,
                delayMs = 40f,
                durationSeconds = 2.54f,
                baseScale = new Vector3(1.12f, 1.00f, 1.12f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.92f), new Keyframe(0.18f, 1.0f), new Keyframe(0.79f, 1.02f), new Keyframe(1f, 1.06f)),
                nonUniformScaleY = AnimationCurve.Constant(0f, 1f, 1.0f),
                nonUniformScaleZ = new AnimationCurve(new Keyframe(0f, 0.92f), new Keyframe(0.18f, 1.0f), new Keyframe(0.79f, 1.02f), new Keyframe(1f, 1.06f)),
                driveShaderCurves = true,
                verticalRevealCurve = new AnimationCurve(new Keyframe(0f, 0.05f), new Keyframe(0.20f, 2.35f), new Keyframe(0.80f, 2.35f), new Keyframe(1f, 2.35f)),
                // Dynamic pulsing dissolve wave across all 3 channels: Frost crystallize -> Burn melt -> Shock shatter dissolve!
                erosionCurve = new AnimationCurve(
                    new Keyframe(0.00f, 0.82f),
                    new Keyframe(0.16f, 0.28f),
                    new Keyframe(0.35f, 0.62f),
                    new Keyframe(0.52f, 0.26f),
                    new Keyframe(0.68f, 0.60f),
                    new Keyframe(0.78f, 0.32f),
                    new Keyframe(1.00f, 0.98f)),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0.15f), new Keyframe(0.15f, 0.88f), new Keyframe(0.80f, 0.85f), new Keyframe(1f, 0f))
            });

            // 2. Flared Legendary Loot / Ascension Pillar (240 tris, Y=0..4.5m): Golden light beam + faster rising runes!
            var pillarGo = CreatePoolMeshObject("Status_02_LegendaryPillarFlared", "03_Meshes/archetypes_5_6/vfx_mesh_pillar_flared.obj", root.transform, Vector3.zero);
            var pillarMat = new Material(shader) { name = "VFXForge_LegendaryPillar_Mat" };
            pillarMat.SetTexture("_MainTex", pillarTex);
            pillarMat.SetTexture("_NoiseTex", fbmTex);
            pillarMat.SetTexture("_DistortTex", warpTex);
            pillarMat.SetFloat("_PillarBeamMode", 1.0f);
            pillarMat.SetVector("_UVTilingOffset", new Vector4(2.0f, 1.0f, 0f, 0f));
            pillarMat.SetVector("_MainScroll", new Vector4(0.06f, -0.52f, -0.04f, -1.18f)); // R beam rises steady, G runes ascend faster!
            pillarMat.SetVector("_NoiseScroll", new Vector4(2.0f, 1.5f, 0.12f, -0.85f));
            pillarMat.SetFloat("_WarpStrength", 0.025f);
            pillarMat.SetFloat("_ErosionSoftness", 0.16f);
            pillarMat.SetFloat("_EdgeGlowWidth", 0.16f);
            pillarMat.SetFloat("_FresnelPower", 2.2f);
            pillarMat.SetFloat("_FresnelIntensity", 1.35f);
            pillarMat.SetFloat("_FresnelUnmasked", 0.0f);
            pillarMat.SetFloat("_IntersectionDepth", 0.45f);
            pillarMat.SetFloat("_IntersectionIntensity", 2.2f);
            pillarMat.SetFloat("_RevealSoftness", 0.35f);
            pillarMat.SetFloat("_UseManualTime", 1f);
            pillarMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            pillarMat.SetFloat("_DstBlend", (float)BlendMode.One);
            pillarGo.GetComponent<Renderer>().sharedMaterial = pillarMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "LegendaryFlaredPillar",
                targetObject = pillarGo,
                delayMs = 0f,
                durationSeconds = 2.58f,
                baseScale = new Vector3(1.18f, 0.90f, 1.18f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.40f), new Keyframe(0.18f, 1.0f), new Keyframe(0.79f, 1.0f), new Keyframe(1f, 0.45f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.18f, 1.0f), new Keyframe(0.79f, 1.0f), new Keyframe(1f, 0.75f)),
                nonUniformScaleZ = new AnimationCurve(new Keyframe(0f, 0.40f), new Keyframe(0.18f, 1.0f), new Keyframe(0.79f, 1.0f), new Keyframe(1f, 0.45f)),
                animateLocalRotation = true,
                baseLocalEuler = Vector3.zero,
                rotationEulerPerSecond = new Vector3(0f, 22f, 0f),
                driveShaderCurves = true,
                verticalRevealCurve = new AnimationCurve(new Keyframe(0f, 0.20f), new Keyframe(0.20f, 4.90f), new Keyframe(0.80f, 4.90f), new Keyframe(1f, 4.90f)),
                erosionCurve = new AnimationCurve(new Keyframe(0f, 0.65f), new Keyframe(0.18f, 0.16f), new Keyframe(0.79f, 0.18f), new Keyframe(1f, 0.96f)),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0.10f), new Keyframe(0.18f, 0.62f), new Keyframe(0.79f, 0.58f), new Keyframe(1f, 0f))
            });

            // 3. Ground Golden Rune Base Ring (2 tris, 1.16x spatial lock vs flared base)
            var baseRune = CreateNoColliderQuad("Status_03_GroundGoldenRunes", root.transform, new Vector3(0f, 0.032f, 0f));
            var baseRuneMat = new Material(shader) { name = "VFXForge_PillarGroundRunes_Mat" };
            baseRuneMat.SetTexture("_MainTex", outerRunesTex);
            baseRuneMat.SetTexture("_NoiseTex", fbmTex);
            baseRuneMat.SetTexture("_DistortTex", warpTex);
            baseRuneMat.SetFloat("_UseMainAlphaOnly", 1f);
            baseRuneMat.SetFloat("_WarpStrength", 0.006f);
            baseRuneMat.SetFloat("_ErosionSoftness", 0.10f);
            baseRuneMat.SetFloat("_FresnelIntensity", 0f);
            baseRuneMat.SetFloat("_IntersectionIntensity", 0f);
            baseRuneMat.SetFloat("_UseManualTime", 1f);
            baseRuneMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            baseRuneMat.SetFloat("_DstBlend", (float)BlendMode.One);
            baseRune.GetComponent<Renderer>().sharedMaterial = baseRuneMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "PillarGroundRunes",
                targetObject = baseRune,
                delayMs = 0f,
                durationSeconds = 2.58f,
                baseScale = new Vector3(3.15f, 3.15f, 1f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.18f, 1.0f), new Keyframe(0.79f, 1.0f), new Keyframe(1f, 0.78f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.18f, 1.0f), new Keyframe(0.79f, 1.0f), new Keyframe(1f, 0.78f)),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f),
                animateLocalRotation = true,
                baseLocalEuler = new Vector3(90f, 0f, 0f),
                rotationEulerPerSecond = new Vector3(0f, 0f, 26f),
                driveShaderCurves = true,
                erosionCurve = new AnimationCurve(new Keyframe(0f, 0.68f), new Keyframe(0.16f, 0.04f), new Keyframe(0.79f, 0.04f), new Keyframe(1f, 0.96f)),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.16f, 1.20f), new Keyframe(0.79f, 1.15f), new Keyframe(1f, 0f))
            });

            // 4. Ground Core Pedestal Glow (2 tris)
            var baseGlow = CreateNoColliderQuad("Status_04_GroundCoreGlow", root.transform, new Vector3(0f, 0.024f, 0f));
            var baseGlowMat = new Material(shader) { name = "VFXForge_PillarBaseGlow_Mat" };
            baseGlowMat.SetTexture("_MainTex", glowTex);
            baseGlowMat.SetTexture("_NoiseTex", fbmTex);
            baseGlowMat.SetTexture("_DistortTex", warpTex);
            baseGlowMat.SetFloat("_WarpStrength", 0.02f);
            baseGlowMat.SetFloat("_ErosionSoftness", 0.25f);
            baseGlowMat.SetFloat("_FresnelIntensity", 0f);
            baseGlowMat.SetFloat("_IntersectionIntensity", 0f);
            baseGlowMat.SetFloat("_UseManualTime", 1f);
            baseGlowMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            baseGlowMat.SetFloat("_DstBlend", (float)BlendMode.One);
            baseGlow.GetComponent<Renderer>().sharedMaterial = baseGlowMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "PillarBaseGlow",
                targetObject = baseGlow,
                delayMs = 0f,
                durationSeconds = 2.55f,
                baseScale = new Vector3(2.45f, 2.45f, 1f),
                animateLocalRotation = true,
                baseLocalEuler = new Vector3(90f, 0f, 0f),
                rotationEulerPerSecond = Vector3.zero,
                driveShaderCurves = true,
                erosionCurve = AnimationCurve.Constant(0f, 1f, 0.05f),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.18f, 0.95f), new Keyframe(0.79f, 0.90f), new Keyframe(1f, 0f))
            });

            // 5. Rising Golden Star Motes along Pillar (36 particles -> 72 tris)
            var motesGo = CreateRisingPillarMotes(root.transform, LoadPoolTex("01_RawCC0/kenney_particles/star_07.png"), 0.85f, 36);
            dir.cues.Add(new VfxCueEntry
            {
                cueName = "PillarRisingMotes",
                targetObject = motesGo,
                delayMs = 100f,
                durationSeconds = 2.40f,
                baseScale = Vector3.one,
                nonUniformScaleX = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleY = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f)
            });

            // 6. Warm Golden Legendary Point Light
            var ptLight = CreateTransientLight(root.transform, new Vector3(0f, 1.35f, -0.45f));
            dir.transientLight = ptLight;
            dir.lightColor = style.transientLightColor;
            dir.peakLightIntensity = 14.5f;
            dir.lightRange = 8.5f;
            dir.lightFlickerAmount = 0.08f;
            dir.lightPulseCurve = new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(0.18f, 1.0f),
                new Keyframe(0.55f, 0.90f),
                new Keyframe(0.79f, 0.95f),
                new Keyframe(1f, 0f)
            );

            return root;
        }

        // =========================================================================
        // RUNTIME API SWEEP SHARED PREFAB BUILDER (compare_09)
        // Identical Zone_Shield_Aura + Orbiting Magic Debris Shards so ALL 39 API params + LOD toggles show real visual & metric deltas!
        // =========================================================================

        private static GameObject BuildVfxForgeApiSweepZone(
            VfxShowcaseArenaRig arena,
            VfxRecipeAsset recipe,
            BoundedStyleProfile style,
            float duration)
        {
            var root = new GameObject($"VFXForge_ZoneApiSweep_{style.profileId}");
            root.transform.position = Vector3.zero;

            var dir = root.AddComponent<VfxDirectorController>();
            dir.recipe = recipe;
            dir.SyncFromRecipe();
            dir.lifecycleMode = VfxLifecycleMode.StartLoopEnd;
            dir.startDuration = 0.50f;
            dir.loopHoldDuration = 1.50f;
            dir.endDuration = 0.60f;
            dir.enableMicroShake = false;

            var shader = Shader.Find("VFXForge/URP17/ArchetypeMeshErosion");
            var fbmTex = LoadPoolTex("04_Textures/vfx_noise_perlin_fbm_1k.png");
            var warpTex = LoadPoolTex("04_Textures/vfx_noise_domain_warp_1k.png");

            // 1. Base Energy Swirl Decal
            var swirlQuad = CreateNoColliderQuad("Zone_01_EnergySwirlDecal", root.transform, new Vector3(0f, 0.026f, 0f));
            var swirlMat = new Material(shader) { name = "VFXForge_ApiZoneSwirl_Mat" };
            swirlMat.SetTexture("_MainTex", LoadPoolTex("04_Textures/magic_circle/vfx_circle_energy_erosion_1k.png"));
            swirlMat.SetTexture("_NoiseTex", fbmTex);
            swirlMat.SetTexture("_DistortTex", warpTex);
            swirlMat.SetVector("_NoiseScroll", new Vector4(2.0f, 2.0f, 0.35f, -0.25f));
            swirlMat.SetFloat("_WarpStrength", 0.06f);
            swirlMat.SetFloat("_ErosionSoftness", 0.16f);
            swirlMat.SetFloat("_FresnelIntensity", 0f);
            swirlMat.SetFloat("_IntersectionIntensity", 0f);
            swirlMat.SetFloat("_UseManualTime", 1f);
            swirlMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            swirlMat.SetFloat("_DstBlend", (float)BlendMode.One);
            swirlQuad.GetComponent<Renderer>().sharedMaterial = swirlMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "EnergySwirlBase",
                targetObject = swirlQuad,
                delayMs = 40f,
                durationSeconds = 2.50f,
                baseScale = new Vector3(3.85f, 3.85f, 1f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(0.18f, 1.0f), new Keyframe(0.80f, 1.02f), new Keyframe(1f, 0.85f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(0.18f, 1.0f), new Keyframe(0.80f, 1.02f), new Keyframe(1f, 0.85f)),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f),
                animateLocalRotation = true,
                baseLocalEuler = new Vector3(90f, 0f, 0f),
                rotationEulerPerSecond = new Vector3(0f, 0f, 18f),
                driveShaderCurves = true,
                erosionCurve = new AnimationCurve(new Keyframe(0f, 0.65f), new Keyframe(0.18f, 0.14f), new Keyframe(0.76f, 0.14f), new Keyframe(1f, 0.92f)),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.15f, 0.55f), new Keyframe(0.76f, 0.55f), new Keyframe(1f, 0f))
            });

            // 2. Outer 2K Rune Ring (clockwise, linked to AoE radius!)
            var outerQuad = CreateNoColliderQuad("Zone_02_OuterRunes2K_Circle", root.transform, new Vector3(0f, 0.038f, 0f));
            var outerMat = new Material(shader) { name = "VFXForge_ApiZoneOuterRunes_Mat" };
            outerMat.SetTexture("_MainTex", LoadPoolTex("04_Textures/magic_circle/vfx_circle_outer_runes_2k.png"));
            outerMat.SetTexture("_NoiseTex", fbmTex);
            outerMat.SetTexture("_DistortTex", warpTex);
            outerMat.SetFloat("_UseMainAlphaOnly", 1f);
            outerMat.SetFloat("_WarpStrength", 0.008f);
            outerMat.SetFloat("_ErosionSoftness", 0.10f);
            outerMat.SetFloat("_FresnelIntensity", 0f);
            outerMat.SetFloat("_IntersectionIntensity", 0f);
            outerMat.SetFloat("_UseManualTime", 1f);
            outerMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            outerMat.SetFloat("_DstBlend", (float)BlendMode.One);
            outerQuad.GetComponent<Renderer>().sharedMaterial = outerMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "OuterRunesCircle",
                targetObject = outerQuad,
                delayMs = 0f,
                durationSeconds = 2.58f,
                baseScale = new Vector3(4.10f, 4.10f, 1f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.40f), new Keyframe(0.16f, 1.0f), new Keyframe(0.78f, 1.0f), new Keyframe(1f, 0.90f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.40f), new Keyframe(0.16f, 1.0f), new Keyframe(0.78f, 1.0f), new Keyframe(1f, 0.90f)),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f),
                animateLocalRotation = true,
                baseLocalEuler = new Vector3(90f, 0f, 0f),
                rotationEulerPerSecond = new Vector3(0f, 0f, 24f),
                driveShaderCurves = true,
                erosionCurve = new AnimationCurve(new Keyframe(0f, 0.72f), new Keyframe(0.15f, 0.05f), new Keyframe(0.77f, 0.05f), new Keyframe(1f, 0.96f)),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.14f, 1.25f), new Keyframe(0.77f, 1.20f), new Keyframe(1f, 0f))
            });

            // 3. Inner 2K Octagram Sigil (counter-clockwise, linked to AoE radius!)
            var innerQuad = CreateNoColliderQuad("Zone_03_InnerSigil2K_Circle", root.transform, new Vector3(0f, 0.048f, 0f));
            var innerMat = new Material(shader) { name = "VFXForge_ApiZoneInnerSigil_Mat" };
            innerMat.SetTexture("_MainTex", LoadPoolTex("04_Textures/magic_circle/vfx_circle_inner_sigil_2k.png"));
            innerMat.SetTexture("_NoiseTex", fbmTex);
            innerMat.SetTexture("_DistortTex", warpTex);
            innerMat.SetFloat("_UseMainAlphaOnly", 1f);
            innerMat.SetFloat("_WarpStrength", 0.008f);
            innerMat.SetFloat("_ErosionSoftness", 0.10f);
            innerMat.SetFloat("_FresnelIntensity", 0f);
            innerMat.SetFloat("_IntersectionIntensity", 0f);
            innerMat.SetFloat("_UseManualTime", 1f);
            innerMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            innerMat.SetFloat("_DstBlend", (float)BlendMode.One);
            innerQuad.GetComponent<Renderer>().sharedMaterial = innerMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "InnerSigilCircle",
                targetObject = innerQuad,
                delayMs = 100f,
                durationSeconds = 2.45f,
                baseScale = new Vector3(3.05f, 3.05f, 1f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.30f), new Keyframe(0.18f, 1.0f), new Keyframe(0.78f, 1.0f), new Keyframe(1f, 0.78f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.30f), new Keyframe(0.18f, 1.0f), new Keyframe(0.78f, 1.0f), new Keyframe(1f, 0.78f)),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f),
                animateLocalRotation = true,
                baseLocalEuler = new Vector3(90f, 0f, 0f),
                rotationEulerPerSecond = new Vector3(0f, 0f, -38f),
                driveShaderCurves = true,
                erosionCurve = new AnimationCurve(new Keyframe(0f, 0.78f), new Keyframe(0.16f, 0.05f), new Keyframe(0.77f, 0.05f), new Keyframe(1f, 0.96f)),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.15f, 1.25f), new Keyframe(0.77f, 1.15f), new Keyframe(1f, 0f))
            });

            // 4. Fresnel + Hex Lattice Shield Dome (480 tris, scales smoothly with aoeRadiusMeters!)
            var domeGo = CreatePoolMeshObject("Zone_04_ShieldDome_HexFresnel", "03_Meshes/vfx_mesh_shield_dome.obj", root.transform, Vector3.zero);
            var domeMat = new Material(shader) { name = "VFXForge_ApiZoneShieldDome_Mat" };
            domeMat.SetTexture("_MainTex", LoadPoolTex("04_Textures/vfx_mask_hex_shield_1k.png"));
            domeMat.SetTexture("_NoiseTex", fbmTex);
            domeMat.SetTexture("_DistortTex", warpTex);
            domeMat.SetVector("_UVTilingOffset", new Vector4(4.5f, 2.6f, 0f, 0f));
            domeMat.SetVector("_NoiseScroll", new Vector4(2.2f, 2.2f, 0.25f, -0.45f));
            domeMat.SetVector("_DistortScroll", new Vector4(1.6f, 1.6f, -0.2f, 0.3f));
            domeMat.SetFloat("_WarpStrength", 0.03f);
            domeMat.SetFloat("_ErosionSoftness", 0.12f);
            domeMat.SetFloat("_EdgeGlowWidth", 0.16f);
            domeMat.SetFloat("_FresnelPower", 2.5f);
            domeMat.SetFloat("_FresnelIntensity", 2.15f);
            domeMat.SetFloat("_FresnelUnmasked", 1.0f);
            domeMat.SetFloat("_IntersectionDepth", 0.45f);
            domeMat.SetFloat("_IntersectionIntensity", 2.9f);
            domeMat.SetFloat("_RevealSoftness", 0.10f);
            domeMat.SetFloat("_UseManualTime", 1f);
            domeMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            domeMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            domeGo.GetComponent<Renderer>().sharedMaterial = domeMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "ShieldDomeHexFresnel",
                targetObject = domeGo,
                delayMs = 120f,
                durationSeconds = 2.46f,
                baseScale = new Vector3(1.75f, 1.75f, 1.75f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.92f), new Keyframe(0.18f, 1.0f), new Keyframe(0.76f, 1.01f), new Keyframe(1f, 0.96f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.92f), new Keyframe(0.18f, 1.0f), new Keyframe(0.76f, 1.01f), new Keyframe(1f, 0.96f)),
                nonUniformScaleZ = new AnimationCurve(new Keyframe(0f, 0.92f), new Keyframe(0.18f, 1.0f), new Keyframe(0.76f, 1.01f), new Keyframe(1f, 0.96f)),
                driveShaderCurves = true,
                verticalRevealCurve = new AnimationCurve(new Keyframe(0f, 0.0f), new Keyframe(0.18f, 1.15f), new Keyframe(0.78f, 1.15f), new Keyframe(1f, 1.15f)),
                erosionCurve = new AnimationCurve(new Keyframe(0f, 0.30f), new Keyframe(0.18f, 0.28f), new Keyframe(0.76f, 0.28f), new Keyframe(1f, 0.98f)),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0.72f), new Keyframe(0.18f, 0.78f), new Keyframe(0.76f, 0.78f), new Keyframe(1f, 0f))
            });

            // 5. Lightweight Nova Space Refraction Card (2 tris, toggled OFF on Low-LOD or enableDistortionPass=false)
            var refQuad = CreateNoColliderQuad("Zone_05_NovaRefraction", root.transform, new Vector3(0f, 0.92f, 0f));
            FaceCamera(refQuad.transform, arena.mainCamera);
            refQuad.GetComponent<Renderer>().sharedMaterial = CreateNovaDistortionMaterial("VFXForge_ApiZoneDistort_Mat", 0.045f);
            dir.cues.Add(new VfxCueEntry
            {
                cueName = "NovaRefraction",
                targetObject = refQuad,
                delayMs = 240f,
                durationSeconds = 1.95f,
                baseScale = new Vector3(3.2f, 2.2f, 1f),
                nonUniformScaleX = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleY = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f)
            });

            // 6. Rising Arcane Motes (36 particles -> 72 tris, scaled down cleanly by particleRateMultiplier=0.35 on Low-LOD!)
            var motesGo = CreateRisingPillarMotes(root.transform, LoadPoolTex("01_RawCC0/kenney_particles/star_07.png"), 1.70f, 36);
            motesGo.name = "Zone_06_RisingArcaneMotes";
            dir.cues.Add(new VfxCueEntry
            {
                cueName = "RisingMotes",
                targetObject = motesGo,
                delayMs = 150f,
                durationSeconds = 2.40f,
                baseScale = Vector3.one,
                nonUniformScaleX = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleY = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f)
            });

            // 7. Orbiting Levitating Runic Crystal Debris Shards (14 low-poly 8-tri shards -> 112 tris, 1 batch; auto-disabled when enableDebris=false / Low-LOD!)
            var debrisGo = CreateOrbitingZoneDebris(root.transform, 14);
            dir.cues.Add(new VfxCueEntry
            {
                cueName = "OrbitingZoneDebris",
                targetObject = debrisGo,
                delayMs = 160f,
                durationSeconds = 2.38f,
                baseScale = Vector3.one,
                nonUniformScaleX = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleY = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f)
            });

            // 8. Ambient Breathing Point Light (scaled by lightIntensityScale & tinted by primaryColorHdr!)
            var ptLight = CreateTransientLight(root.transform, new Vector3(0f, 0.90f, 0f));
            dir.transientLight = ptLight;
            dir.lightColor = style.transientLightColor;
            dir.peakLightIntensity = 11.5f;
            dir.lightRange = 7.5f;
            dir.lightFlickerAmount = 0.08f;
            dir.lightPulseCurve = new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(0.18f, 0.95f),
                new Keyframe(0.50f, 0.80f),
                new Keyframe(0.76f, 0.92f),
                new Keyframe(1f, 0f)
            );

            return root;
        }

        // =========================================================================
        // STYLE PROFILES & RECIPES FOR ARCHETYPES 5 & 6 + API SWEEP
        // =========================================================================

        private static Dictionary<string, BoundedStyleProfile> BuildM1CStyleProfiles()
        {
            var dict = new Dictionary<string, BoundedStyleProfile>();

            dict["storm_tornado"] = SaveOrUpdateStyleProfile("Style_DarkARPG_StormTornado", p =>
            {
                p.profileId = "dark_arpg_storm_tornado";
                p.displayName = "Dark ARPG - Storm Tempest Tornado";
                p.styleFamily = VfxStyleFamily.DarkARPG_Realistic;
                p.primaryHdrColor = new Color(0.24f, 1.12f, 2.30f, 1f);
                p.secondaryHdrColor = new Color(0.06f, 0.22f, 0.56f, 1f);
                p.coreHotHdrColor = new Color(1.35f, 2.25f, 2.90f, 1f);
                p.transientLightColor = new Color(0.35f, 0.78f, 1.0f, 1f);
                p.particleAccentColor = new Color(0.55f, 0.90f, 1.0f, 1f);
                p.heatEmissionIntensity = 1.65f;
                p.erosionSoftness = 0.16f;
                p.distortionStrength = 0.055f;
                p.tempoScale = 1.0f;
            });

            dict["toxic_vortex"] = SaveOrUpdateStyleProfile("Style_DarkARPG_ToxicVortex", p =>
            {
                p.profileId = "dark_arpg_toxic_vortex";
                p.displayName = "Dark ARPG - Toxic Swamp Vortex";
                p.styleFamily = VfxStyleFamily.DarkARPG_Realistic;
                p.primaryHdrColor = new Color(0.22f, 1.75f, 0.16f, 1f);
                p.secondaryHdrColor = new Color(0.04f, 0.34f, 0.08f, 1f);
                p.coreHotHdrColor = new Color(0.85f, 2.45f, 0.32f, 1f);
                p.transientLightColor = new Color(0.28f, 1.0f, 0.18f, 1f);
                p.particleAccentColor = new Color(0.42f, 1.0f, 0.24f, 1f);
                p.heatEmissionIntensity = 1.75f;
                p.erosionSoftness = 0.16f;
                p.distortionStrength = 0.075f;
                p.tempoScale = 0.90f;
            });

            dict["arcane_portal"] = SaveOrUpdateStyleProfile("Style_DarkARPG_ArcanePortal", p =>
            {
                p.profileId = "dark_arpg_arcane_portal";
                p.displayName = "Dark ARPG - Arcane Void Portal";
                p.styleFamily = VfxStyleFamily.DarkARPG_Realistic;
                p.primaryHdrColor = new Color(1.05f, 0.24f, 2.25f, 1f);
                p.secondaryHdrColor = new Color(0.18f, 1.55f, 2.55f, 1f);
                p.coreHotHdrColor = new Color(2.10f, 1.85f, 2.85f, 1f);
                p.transientLightColor = new Color(0.48f, 0.36f, 1.0f, 1f);
                p.particleAccentColor = new Color(0.45f, 0.85f, 1.0f, 1f);
                p.heatEmissionIntensity = 1.85f;
                p.erosionSoftness = 0.12f;
                p.distortionStrength = 0.015f;
                p.tempoScale = 1.0f;
            });

            dict["legendary_pillar"] = SaveOrUpdateStyleProfile("Style_DarkARPG_LegendaryPillar", p =>
            {
                p.profileId = "dark_arpg_legendary_pillar";
                p.displayName = "Dark ARPG - Legendary Pillar & Status Dissolve";
                p.styleFamily = VfxStyleFamily.DarkARPG_Realistic;
                p.primaryHdrColor = new Color(2.15f, 1.32f, 0.20f, 1f);
                p.secondaryHdrColor = new Color(1.05f, 0.40f, 0.06f, 1f);
                p.coreHotHdrColor = new Color(2.75f, 2.25f, 0.95f, 1f);
                p.transientLightColor = new Color(1.0f, 0.68f, 0.20f, 1f);
                p.particleAccentColor = new Color(1.0f, 0.78f, 0.28f, 1f);
                p.heatEmissionIntensity = 1.85f;
                p.erosionSoftness = 0.12f;
                p.distortionStrength = 0.025f;
                p.tempoScale = 1.0f;
            });

            return dict;
        }

        private static void BuildM1CRecipes(Dictionary<string, BoundedStyleProfile> profiles)
        {
            SaveOrUpdateRecipe("Recipe_Continuous_Fluid", r =>
            {
                r.recipeId = "vfxforge_recipe_continuous_fluid";
                r.displayName = "VFX-Forge Continuous Fluid Vortex (Dual-Shell + Ground Caustic + Debris)";
                r.archetype = VfxArchetype.Continuous_Fluid_Env;
                r.lifecycleMode = VfxLifecycleMode.StartLoopEnd;
                r.styleFamily = VfxStyleFamily.DarkARPG_Realistic;
                r.startPhaseDuration = 0.45f;
                r.loopPreviewDuration = 1.60f;
                r.endPhaseDuration = 0.55f;
                r.defaultStyleProfile = profiles["storm_tornado"];
                r.modules = new List<VfxSubEffectModule>
                {
                    new VfxSubEffectModule { moduleId = "tornado_dual_shell", category = VfxModuleCategory.Mesh_Erosion_Scroll, carrier = VfxCarrierType.Mesh_Erosion_Scroll, massRole = VfxMassRole.Primary, styleFamily = VfxStyleFamily.DarkARPG_Realistic, mountSlot = VfxMountSlot.GroundSurface, nominalRadius = 1.70f, participatesInLoop = true, delaySeconds = 0.0f, durationSeconds = 2.58f },
                    new VfxSubEffectModule { moduleId = "ground_caustic_ring", category = VfxModuleCategory.Ground_Decal_Overlay, carrier = VfxCarrierType.Mesh_Erosion_Scroll, massRole = VfxMassRole.Secondary, styleFamily = VfxStyleFamily.DarkARPG_Realistic, mountSlot = VfxMountSlot.GroundSurface, nominalRadius = 2.05f, participatesInLoop = true, delaySeconds = 0.02f, durationSeconds = 2.55f },
                    new VfxSubEffectModule { moduleId = "swirl_debris_sparks", category = VfxModuleCategory.Debris_Embers_Swarm, carrier = VfxCarrierType.Decal_Particle_Swarm, massRole = VfxMassRole.Accent, styleFamily = VfxStyleFamily.DarkARPG_Realistic, nominalRadius = 1.65f, participatesInLoop = true, delaySeconds = 0.08f, durationSeconds = 2.45f }
                };
            });

            SaveOrUpdateRecipe("Recipe_Status_Interaction", r =>
            {
                r.recipeId = "vfxforge_recipe_status_interaction";
                r.displayName = "VFX-Forge Status Interaction (Arcane Portal / Legendary Pillar & Dissolve)";
                r.archetype = VfxArchetype.Status_Interaction;
                r.lifecycleMode = VfxLifecycleMode.StartLoopEnd;
                r.styleFamily = VfxStyleFamily.DarkARPG_Realistic;
                r.startPhaseDuration = 0.50f;
                r.loopPreviewDuration = 1.55f;
                r.endPhaseDuration = 0.55f;
                r.defaultStyleProfile = profiles["arcane_portal"];
                r.modules = new List<VfxSubEffectModule>
                {
                    new VfxSubEffectModule { moduleId = "portal_or_pillar_body", category = VfxModuleCategory.Mesh_Erosion_Scroll, carrier = VfxCarrierType.Mesh_Erosion_Scroll, massRole = VfxMassRole.Primary, styleFamily = VfxStyleFamily.DarkARPG_Realistic, mountSlot = VfxMountSlot.CharacterCenter, nominalRadius = 1.55f, participatesInLoop = true, delaySeconds = 0.0f, durationSeconds = 2.58f },
                    new VfxSubEffectModule { moduleId = "ground_anchor_aura", category = VfxModuleCategory.Ground_Decal_Overlay, carrier = VfxCarrierType.Mesh_Erosion_Scroll, massRole = VfxMassRole.Secondary, styleFamily = VfxStyleFamily.DarkARPG_Realistic, mountSlot = VfxMountSlot.GroundSurface, nominalRadius = 1.80f, participatesInLoop = true, delaySeconds = 0.0f, durationSeconds = 2.58f },
                    new VfxSubEffectModule { moduleId = "status_star_motes", category = VfxModuleCategory.Debris_Embers_Swarm, carrier = VfxCarrierType.Decal_Particle_Swarm, massRole = VfxMassRole.Accent, styleFamily = VfxStyleFamily.DarkARPG_Realistic, nominalRadius = 1.45f, participatesInLoop = true, delaySeconds = 0.10f, durationSeconds = 2.40f }
                };
            });

            var arcaneWardProfile = AssetDatabase.LoadAssetAtPath<BoundedStyleProfile>($"{ProfilesDir}/Style_DarkARPG_ArcaneWard.asset");
            SaveOrUpdateRecipe("Recipe_Zone_ApiSweep", r =>
            {
                r.recipeId = "vfxforge_recipe_zone_apisweep";
                r.displayName = "VFX-Forge Runtime API Sweep Zone Shield";
                r.archetype = VfxArchetype.Zone_Shield_Aura;
                r.lifecycleMode = VfxLifecycleMode.StartLoopEnd;
                r.styleFamily = VfxStyleFamily.DarkARPG_Realistic;
                r.startPhaseDuration = 0.50f;
                r.loopPreviewDuration = 1.50f;
                r.endPhaseDuration = 0.60f;
                r.defaultStyleProfile = arcaneWardProfile;
                r.modules = new List<VfxSubEffectModule>
                {
                    new VfxSubEffectModule { moduleId = "shield_dome_api", category = VfxModuleCategory.Mesh_Erosion_Scroll, carrier = VfxCarrierType.Mesh_Erosion_Scroll, massRole = VfxMassRole.Primary, styleFamily = VfxStyleFamily.DarkARPG_Realistic, mountSlot = VfxMountSlot.CharacterCenter, nominalRadius = 2.50f, participatesInLoop = true, delaySeconds = 0.12f, durationSeconds = 2.46f },
                    new VfxSubEffectModule { moduleId = "magic_circle_api", category = VfxModuleCategory.Ground_Decal_Overlay, carrier = VfxCarrierType.Mesh_Erosion_Scroll, massRole = VfxMassRole.Secondary, styleFamily = VfxStyleFamily.DarkARPG_Realistic, mountSlot = VfxMountSlot.GroundSurface, nominalRadius = 2.875f, participatesInLoop = true, delaySeconds = 0.0f, durationSeconds = 2.58f }, // 1.15x spatial lock PASS
                    new VfxSubEffectModule { moduleId = "motes_debris_api", category = VfxModuleCategory.Debris_Embers_Swarm, carrier = VfxCarrierType.Decal_Particle_Swarm, massRole = VfxMassRole.Accent, styleFamily = VfxStyleFamily.DarkARPG_Realistic, nominalRadius = 2.10f, participatesInLoop = true, delaySeconds = 0.15f, durationSeconds = 2.40f }
                };
            });
        }

        // =========================================================================
        // HELPERS: PARTICLES, PROPS, MATERIALS, ORIGINALS, AUDITS
        // =========================================================================

        private static GameObject BuildOrigPrefab(string prefabPath, Vector3 spawnPos, float duration)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            GameObject root;
            if (prefab != null)
            {
                root = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                root.transform.position = spawnPos;
            }
            else
            {
                root = new GameObject($"MissingPrefab_{Path.GetFileNameWithoutExtension(prefabPath)}");
                Debug.LogError($"[VfxM1C] Missing prefab: {prefabPath}");
            }

            var dir = root.GetComponent<VfxDirectorController>() ?? root.AddComponent<VfxDirectorController>();
            dir.lifecycleMode = VfxLifecycleMode.StartLoopEnd;
            dir.startDuration = 0.50f;
            dir.loopHoldDuration = 1.55f;
            dir.endDuration = 0.55f;
            dir.enableMicroShake = false;
            return root;
        }

        private static void BuildDarkKnightMannequin(Transform arenaParent)
        {
            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            var bodyMat = new Material(urpLit) { name = "VFXForge_CharacterSilhouette_Mat" };
            bodyMat.SetColor("_BaseColor", new Color(0.17f, 0.18f, 0.22f, 1f));
            bodyMat.SetFloat("_Smoothness", 0.35f);
            bodyMat.SetFloat("_Metallic", 0.35f);

            var root = new GameObject("Arena_CharacterSilhouette_1_85m");
            root.transform.SetParent(arenaParent, false);
            root.transform.position = Vector3.zero;

            var torso = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            torso.name = "Mannequin_Torso";
            UnityEngine.Object.DestroyImmediate(torso.GetComponent<Collider>());
            torso.transform.SetParent(root.transform, false);
            torso.transform.localPosition = new Vector3(0f, 0.90f, 0f);
            torso.transform.localScale = new Vector3(0.56f, 0.72f, 0.42f);
            torso.GetComponent<Renderer>().sharedMaterial = bodyMat;

            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Mannequin_Head";
            UnityEngine.Object.DestroyImmediate(head.GetComponent<Collider>());
            head.transform.SetParent(root.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.72f, 0f);
            head.transform.localScale = new Vector3(0.32f, 0.34f, 0.32f);
            head.GetComponent<Renderer>().sharedMaterial = bodyMat;

            var shoulders = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shoulders.name = "Mannequin_Shoulders";
            UnityEngine.Object.DestroyImmediate(shoulders.GetComponent<Collider>());
            shoulders.transform.SetParent(root.transform, false);
            shoulders.transform.localPosition = new Vector3(0f, 1.38f, 0f);
            shoulders.transform.localScale = new Vector3(0.84f, 0.22f, 0.34f);
            shoulders.GetComponent<Renderer>().sharedMaterial = bodyMat;
        }

        private static GameObject CreateSpiralingVortexDebris(Transform parent, int maxCount)
        {
            var go = new GameObject("Fluid_05_SpiralingDebris");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.15f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 2.0f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.35f, 2.15f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.20f);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.maxParticles = maxCount;

            var em = ps.emission;
            em.rateOverTime = 9f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.85f;
            shape.radiusThickness = 0.45f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.orbitalY = new ParticleSystem.MinMaxCurve(5.2f);
            vel.radial = new ParticleSystem.MinMaxCurve(0.45f);

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.separateAxes = true;
            rot.x = new ParticleSystem.MinMaxCurve(-5f, 5f);
            rot.y = new ParticleSystem.MinMaxCurve(-5f, 5f);
            rot.z = new ParticleSystem.MinMaxCurve(-5f, 5f);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.3f), new Keyframe(0.18f, 1f), new Keyframe(0.82f, 0.9f), new Keyframe(1f, 0f)));

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Mesh;
            psr.SetMeshes(new[]
            {
                LoadPoolMesh("03_Meshes/debris/vfx_debris_basalt_01.obj"),
                LoadPoolMesh("03_Meshes/debris/vfx_debris_basalt_02.obj"),
                LoadPoolMesh("03_Meshes/debris/vfx_debris_basalt_03.obj"),
                LoadPoolMesh("03_Meshes/debris/vfx_debris_basalt_04.obj")
            });

            var rockMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "VFXForge_VortexDebris_Mat" };
            rockMat.SetColor("_BaseColor", new Color(0.24f, 0.25f, 0.27f, 1f));
            rockMat.SetFloat("_Smoothness", 0.20f);
            psr.sharedMaterial = rockMat;
            return go;
        }

        private static GameObject CreateSpiralingVortexSparks(Transform parent, Texture2D tex, bool isToxicBubbles, int maxParticles)
        {
            var go = new GameObject(isToxicBubbles ? "Fluid_06_ToxicAcidBubbles" : "Fluid_06_StormWindSparks");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.15f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 2.0f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.95f, 1.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 2.35f);
            main.startSize = isToxicBubbles
                ? new ParticleSystem.MinMaxCurve(0.14f, 0.28f)
                : new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.maxParticles = maxParticles;

            var em = ps.emission;
            em.rateOverTime = 26f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.95f;
            shape.radiusThickness = 0.55f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.orbitalY = new ParticleSystem.MinMaxCurve(isToxicBubbles ? 3.2f : 6.2f);
            vel.radial = new ParticleSystem.MinMaxCurve(0.55f);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0f), new Keyframe(0.18f, 1f), new Keyframe(0.80f, 0.85f), new Keyframe(1f, 0f)));

            var psr = go.GetComponent<ParticleSystemRenderer>();
            if (isToxicBubbles)
            {
                psr.renderMode = ParticleSystemRenderMode.Billboard;
            }
            else
            {
                psr.renderMode = ParticleSystemRenderMode.Stretch;
                psr.lengthScale = 2.4f;
                psr.velocityScale = 0.10f;
            }
            psr.sharedMaterial = CreateAdditiveParticleMaterial("VFXForge_VortexSparks_Mat", tex);
            return go;
        }

        private static GameObject CreatePortalStarMotes(Transform parent, Texture2D tex, int maxParticles)
        {
            var go = new GameObject("Portal_07_StarMotes");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 2.0f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.30f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.20f);
            main.maxParticles = maxParticles;

            var em = ps.emission;
            em.rateOverTime = 24f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.65f;
            shape.radiusThickness = 0.45f;
            shape.rotation = Vector3.zero; // XY plane aligned with vertical portal

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(-2.6f);
            vel.radial = new ParticleSystem.MinMaxCurve(-1.15f); // Drawn into vortex center

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0f), new Keyframe(0.22f, 1f), new Keyframe(0.78f, 0.75f), new Keyframe(1f, 0f)));

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = CreateAdditiveParticleMaterial("VFXForge_PortalMotes_Mat", tex);
            return go;
        }

        private static GameObject CreateRisingPillarMotes(Transform parent, Texture2D tex, float radius, int maxParticles)
        {
            var go = new GameObject("Status_05_RisingMotes");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.14f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 2.0f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.95f, 1.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.15f, 1.95f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.19f);
            main.maxParticles = maxParticles;

            var em = ps.emission;
            em.rateOverTime = 24f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius;
            shape.radiusThickness = 0.45f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.orbitalY = new ParticleSystem.MinMaxCurve(1.15f);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0f), new Keyframe(0.20f, 1f), new Keyframe(0.78f, 0.85f), new Keyframe(1f, 0f)));

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = CreateAdditiveParticleMaterial("VFXForge_RisingMotes_Mat", tex);
            return go;
        }

        private static GameObject CreateOrbitingZoneDebris(Transform parent, int maxCount)
        {
            var go = new GameObject("Zone_07_OrbitingDebrisShards");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.65f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 2.0f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.65f, 2.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.13f, 0.21f);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.maxParticles = maxCount;

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)maxCount) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.95f;
            shape.radiusThickness = 0.20f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.orbitalY = new ParticleSystem.MinMaxCurve(1.85f);

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.separateAxes = true;
            rot.x = new ParticleSystem.MinMaxCurve(-2.5f, 2.5f);
            rot.y = new ParticleSystem.MinMaxCurve(-2.5f, 2.5f);
            rot.z = new ParticleSystem.MinMaxCurve(-2.5f, 2.5f);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0f), new Keyframe(0.15f, 1f), new Keyframe(0.82f, 1f), new Keyframe(1f, 0f)));

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Mesh;
            psr.mesh = CreateCrystalShardMesh(); // 8-tri faceted arcane crystal shard -> 14 shards = 112 tris (fits <= 800 tris budget cleanly!)

            var rockMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "VFXForge_ZoneDebrisShards_Mat" };
            rockMat.SetColor("_BaseColor", new Color(0.32f, 0.36f, 0.46f, 1f));
            rockMat.SetFloat("_Smoothness", 0.55f);
            rockMat.SetFloat("_Metallic", 0.35f);
            psr.sharedMaterial = rockMat;
            return go;
        }

        private static Mesh CreateCrystalShardMesh()
        {
            var mesh = new Mesh { name = "VFXForge_CrystalShard_8Tri" };
            mesh.vertices = new[]
            {
                new Vector3(0f,  0.65f,  0f),
                new Vector3(0.32f, 0f,   0f),
                new Vector3(0f,    0f,   0.32f),
                new Vector3(-0.32f, 0f,  0f),
                new Vector3(0f,    0f,  -0.32f),
                new Vector3(0f, -0.65f,  0f)
            };
            mesh.triangles = new[]
            {
                0, 2, 1,  0, 3, 2,  0, 4, 3,  0, 1, 4,
                5, 1, 2,  5, 2, 3,  5, 3, 4,  5, 4, 1
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void TintMeshVertices(MeshFilter mf, Color color)
        {
            if (mf == null || mf.sharedMesh == null) return;
            var copy = UnityEngine.Object.Instantiate(mf.sharedMesh);
            copy.name = $"{mf.sharedMesh.name}_Tinted";
            var cols = new Color[copy.vertexCount];
            for (int i = 0; i < cols.Length; i++) cols[i] = color;
            copy.colors = cols;
            mf.sharedMesh = copy;
        }

        private static Material CreateNovaDistortionMaterial(string matName, float intensity)
        {
            var shader = Shader.Find("Nova/Particles/Distortion");
            var mat = new Material(shader) { name = matName };
            mat.SetTexture("_BaseMap", LoadPoolTex("04_Textures/vfx_noise_domain_warp_1k.png"));
            mat.SetFloat("_Cull", 0f);
            mat.SetFloat("_DistortionIntensity", intensity);
            return mat;
        }

        private static Material CreateAdditiveParticleMaterial(string matName, Texture2D tex)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("VFXForge/URP17/ArchetypeMeshErosion");
            var mat = new Material(shader) { name = matName };
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.EnableKeyword("_BLENDMODE_ADD");
            return mat;
        }

        private static GameObject CreateNoColliderQuad(string name, Transform parent, Vector3 localPos)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(parent, false);
            q.transform.localPosition = localPos;
            return q;
        }

        private static GameObject CreatePoolMeshObject(string name, string relativePoolPath, Transform parent, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = LoadPoolMesh(relativePoolPath);
            go.AddComponent<MeshRenderer>();
            return go;
        }

        private static Light CreateTransientLight(Transform parent, Vector3 localPos)
        {
            var go = new GameObject("TransientPointLight");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.shadows = LightShadows.None;
            return l;
        }

        private static void FaceCamera(Transform t, Camera cam)
        {
            if (cam == null) return;
            t.LookAt(cam.transform.position, Vector3.up);
            t.Rotate(0f, 180f, 0f);
        }

        private static Texture2D LoadPoolTex(string relativePath)
        {
            string assetPath = VfxAssetPoolImporter.GetAssetPath(relativePath);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (tex == null) Debug.LogError($"[VfxM1C] Texture not found: {assetPath}");
            return tex;
        }

        private static Mesh LoadPoolMesh(string relativePath)
        {
            string assetPath = VfxAssetPoolImporter.GetAssetPath(relativePath);
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (mesh == null)
            {
                var all = AssetDatabase.LoadAllAssetsAtPath(assetPath);
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] is Mesh m) return m;
                }
                Debug.LogError($"[VfxM1C] Mesh not found: {assetPath}");
            }
            return mesh;
        }

        private static BoundedStyleProfile SaveOrUpdateStyleProfile(string assetName, Action<BoundedStyleProfile> configure)
        {
            string path = $"{ProfilesDir}/{assetName}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<BoundedStyleProfile>(path);
            if (existing == null)
            {
                existing = ScriptableObject.CreateInstance<BoundedStyleProfile>();
                configure(existing);
                AssetDatabase.CreateAsset(existing, path);
            }
            else
            {
                configure(existing);
                EditorUtility.SetDirty(existing);
            }
            return existing;
        }

        private static VfxRecipeAsset SaveOrUpdateRecipe(string assetName, Action<VfxRecipeAsset> configure)
        {
            string path = $"{RecipesDir}/{assetName}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<VfxRecipeAsset>(path);
            if (existing == null)
            {
                existing = ScriptableObject.CreateInstance<VfxRecipeAsset>();
                configure(existing);
                AssetDatabase.CreateAsset(existing, path);
            }
            else
            {
                configure(existing);
                EditorUtility.SetDirty(existing);
            }
            return existing;
        }

        private static void EnsureAssetFolder(string assetPath)
        {
            string[] parts = assetPath.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{cur}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(cur, parts[i]);
                }
                cur = next;
            }
        }

        private static void VerifyUrpSettings(M1CFullSpectrumReport report)
        {
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset
                      ?? QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            if (urp != null)
            {
                report.urpDepthOpaqueHdrVerified = urp.supportsCameraDepthTexture && urp.supportsCameraOpaqueTexture && urp.supportsHDR;
                var renAsset = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>("Assets/VFXForge/Settings/VFXForge_Renderer.asset");
                if (renAsset != null && renAsset.rendererFeatures != null)
                {
                    foreach (var feat in renAsset.rendererFeatures)
                    {
                        if (feat != null && feat.isActive &&
                            feat.GetType().Name.IndexOf("ScreenSpaceDistortion", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            report.novaDistortionFeatureActive = true;
                            break;
                        }
                    }
                }
            }
        }

        private static void AuditAllMaterialsAndShaders(M1CFullSpectrumReport report)
        {
            string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { "Assets" });
            report.totalMaterialsAudited = matGuids.Length;
            for (int i = 0; i < matGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(matGuids[i]);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (PerformanceBudgetGate.IsPinkOrErrorMaterial(mat, out string reason))
                {
                    report.pinkMaterialsFound++;
                    report.pinkMaterialPaths.Add($"{path} :: {reason}");
                }
            }

            string[] shaderGuids = AssetDatabase.FindAssets("t:Shader", new[] { "Assets", "Packages/com.vfxforge.core" });
            report.totalShadersAudited = shaderGuids.Length;
            for (int i = 0; i < shaderGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(shaderGuids[i]);
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
                if (shader == null) continue;
                bool hasErr = ShaderUtil.ShaderHasError(shader);
                int errCount = 0;
                string firstErr = string.Empty;
                int msgCount = ShaderUtil.GetShaderMessageCount(shader);
                if (msgCount > 0)
                {
                    var msgs = ShaderUtil.GetShaderMessages(shader);
                    for (int m = 0; m < msgs.Length; m++)
                    {
                        if (msgs[m].severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                        {
                            errCount++;
                            if (string.IsNullOrEmpty(firstErr)) firstErr = $"L{msgs[m].line}: {msgs[m].message}";
                        }
                    }
                }
                if (hasErr || errCount > 0 || !shader.isSupported)
                {
                    report.shaderErrorsFound++;
                    report.failingShaders.Add(new ShaderAuditEntry
                    {
                        shaderName = shader.name,
                        assetPath = path,
                        isSupported = shader.isSupported,
                        hasError = hasErr || errCount > 0,
                        errorCount = errCount,
                        firstError = firstErr
                    });
                }
            }
        }

        private static Texture2D BuildPackedRltAlpha(Texture2D rltTex, Texture2D alphaTex)
        {
            if (rltTex == null) return null;
            if (alphaTex == null) return rltTex;
            int w = rltTex.width;
            int h = rltTex.height;
            var rltReadable = CopyTextureReadable(rltTex, w, h);
            var alphaReadable = CopyTextureReadable(alphaTex, w, h);
            var rltPixels = rltReadable.GetPixels32();
            var alphaPixels = alphaReadable.GetPixels32();
            for (int i = 0; i < rltPixels.Length && i < alphaPixels.Length; i++)
            {
                rltPixels[i].a = alphaPixels[i].r;
            }
            var packed = new Texture2D(w, h, TextureFormat.RGBA32, false, true)
            {
                name = "OrigGaxil_LoopRLT_PackedAlpha",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            packed.SetPixels32(rltPixels);
            packed.Apply(false, false);
            UnityEngine.Object.DestroyImmediate(rltReadable);
            UnityEngine.Object.DestroyImmediate(alphaReadable);
            return packed;
        }

        private static Texture2D CopyTextureReadable(Texture2D source, int w, int h)
        {
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var prev = RenderTexture.active;
            Graphics.Blit(source, rt);
            RenderTexture.active = rt;
            var copy = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
            copy.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            copy.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            return copy;
        }

        private static string GetArgValue(string argName)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], argName, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }
            return null;
        }
    }
}
