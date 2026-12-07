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
    public class Phase2BCaseRecord
    {
        public string caseId;
        public string groupId;
        public string role; // "original" | "hero" | "style_transfer" | "dual_lighting"
        public string displayTitle;
        public string archetype;
        public string lifecycleMode;
        public string lightingMode;
        public string cameraMode;
        public string styleProfileId;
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

        // Layer 7 (strict worst-case across all frames)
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

        // Phase 2C Dynamic Surface Impact Telemetry
        public bool hasImpactTelemetry;
        public string impactSurfaceLabel;
        public string impactPointStr;
        public string impactNormalStr;
    }

    public enum SurfaceImpactScenario
    {
        None = 0,
        VerticalWall = 1,
        RampSlope45 = 2,
        FlatGround = 3
    }

    [Serializable]
    public class Phase2BFullSpectrumReport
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
        public int heroRecipesPassedLayer4;
        public int heroRecipesPassedLayer7;
        public int styleRecipesPassedLayer4;
        public int styleRecipesPassedLayer7;
        public int surfaceCasesPassedLayer4;
        public int surfaceCasesPassedLayer7;
        public bool allRequiredGatesPassed;
        public List<Phase2BCaseRecord> cases = new List<Phase2BCaseRecord>();
    }

    /// <summary>
    /// Phase 2B Full-Spectrum 4-Archetype Comparison Runner.
    /// Imports Phase 1B CC0/EmberGen assets with BC7/BC5 + Linear/sRGB compression,
    /// constructs all 4 archetypes (Original vs VFX-Forge 8-Layer Hero vs Same-Family Style Transfer)
    /// plus Dual-Lighting/Dual-Camera verification, enforces strict per-frame worst-case Layer 4 + Layer 7 gates,
    /// and captures deterministic 20fps PNG sequences for human review composition.
    /// </summary>
    public static class VfxPhase2BFullSpectrumRunner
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

        [MenuItem("VFX-Forge/Phase 2B/Run Full-Spectrum 4-Archetype Capture")]
        public static void RunPhase2BFullSpectrum()
        {
            _consoleErrorCounter = 0;
            Application.logMessageReceived += OnLogMessageReceived;

            try
            {
                // Step 1: Sync & BC7-compress all Phase 1B AssetPool seeds into Assets/VFXForge/PoolAssets/
                VfxAssetPoolImporter.ImportAllPoolAssets();

                string outputDir = GetArgValue("-vfxOutputDir");
                if (string.IsNullOrEmpty(outputDir))
                {
                    string projectRoot = Directory.GetParent(Application.dataPath).FullName;
                    string forgeRoot = Directory.GetParent(projectRoot).FullName;
                    outputDir = Path.Combine(forgeRoot, "Reports", "phase2b_fullspectrum");
                }
                Directory.CreateDirectory(outputDir);

                // Step 2: Create/Update persistent Layer 3 Style Profiles & Layer 2 Recipes
                EnsureAssetFolder(ProfilesDir);
                EnsureAssetFolder(RecipesDir);
                var profiles = BuildAllStyleProfiles();
                BuildAllRecipes(profiles);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                string rBurst = $"{RecipesDir}/Recipe_Burst_Impact.asset";
                string rSlash = $"{RecipesDir}/Recipe_Slash_Trail.asset";
                string rZone = $"{RecipesDir}/Recipe_Zone_Shield_Aura.asset";
                string rProj = $"{RecipesDir}/Recipe_Projectile_Beam.asset";

                string pHellfire = $"{ProfilesDir}/Style_DarkARPG_Hellfire.asset";
                string pFrost = $"{ProfilesDir}/Style_DarkARPG_FrostArcane.asset";
                string pCrimson = $"{ProfilesDir}/Style_DarkARPG_CrimsonSlash.asset";
                string pStormSlash = $"{ProfilesDir}/Style_DarkARPG_StormSlash.asset";
                string pArcane = $"{ProfilesDir}/Style_DarkARPG_ArcaneWard.asset";
                string pHellCurse = $"{ProfilesDir}/Style_DarkARPG_HellCurse.asset";
                string pStormBolt = $"{ProfilesDir}/Style_DarkARPG_StormBolt.asset";
                string pHellOrb = $"{ProfilesDir}/Style_DarkARPG_HellfireOrb.asset";

                var report = new Phase2BFullSpectrumReport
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
                // TYPE 1: Burst_Impact (OneShot, 1.6s, 32 frames)
                // =========================================================================
                CaptureCase(report, outputDir, "orig_gaxil_explosion", "compare_01_burst_fluid", "original",
                    "Original: Gaxil 6-Way Single Layer",
                    VfxArchetype.Burst_Impact, VfxLifecycleMode.OneShot,
                    ArenaLightingMode.DarkGothicDungeon, ArenaCameraMode.IsometricARPG_50Deg,
                    width, height, fps, 1.6f, 0.92f, null, null, false,
                    (arena, rec, prof) => BuildOrigGaxilExplosion(arena, 1.6f));

                CaptureCase(report, outputDir, "vfxforge_burst_d4_hellfire", "compare_01_burst_fluid", "hero",
                    "VFX-Forge 8L: D4 Hellfire Burst",
                    VfxArchetype.Burst_Impact, VfxLifecycleMode.OneShot,
                    ArenaLightingMode.DarkGothicDungeon, ArenaCameraMode.IsometricARPG_50Deg,
                    width, height, fps, 1.6f, 0.92f, rBurst, pHellfire, false,
                    (arena, rec, prof) => BuildVfxForgeBurst(arena, rec, prof, 1.6f));

                CaptureCase(report, outputDir, "vfxforge_burst_frost_arcane", "compare_01_burst_fluid", "style_transfer",
                    "Style Transfer: Frost Arcane Burst",
                    VfxArchetype.Burst_Impact, VfxLifecycleMode.OneShot,
                    ArenaLightingMode.DarkGothicDungeon, ArenaCameraMode.IsometricARPG_50Deg,
                    width, height, fps, 1.6f, 0.92f, rBurst, pFrost, false,
                    (arena, rec, prof) => BuildVfxForgeBurst(arena, rec, prof, 1.6f));

                // Dual-Lighting + Dual-Camera verification for Hero Burst (Bright Combat Courtyard 3/4 Action)
                CaptureCase(report, outputDir, "vfxforge_burst_bright_3quarter", "compare_05_dual_lighting_camera", "dual_lighting",
                    "Bright Courtyard (3/4 Action Cam)",
                    VfxArchetype.Burst_Impact, VfxLifecycleMode.OneShot,
                    ArenaLightingMode.BrightCombatCourtyard, ArenaCameraMode.ActionThirdPerson_3Quarter,
                    width, height, fps, 1.6f, 0.96f, rBurst, pHellfire, false,
                    (arena, rec, prof) => BuildVfxForgeBurst(arena, rec, prof, 1.6f));

                // =========================================================================
                // TYPE 2: Slash_Trail (OneShot, 1.0s, 20 frames)
                // =========================================================================
                CaptureCase(report, outputDir, "orig_nova_slash", "compare_02_slash_trail", "original",
                    "Original: NovaShader pfb_eff_slash01",
                    VfxArchetype.Slash_Trail, VfxLifecycleMode.OneShot,
                    ArenaLightingMode.DarkGothicDungeon, ArenaCameraMode.IsometricARPG_50Deg,
                    width, height, fps, 1.0f, 1.08f, null, null, false,
                    (arena, rec, prof) => BuildOrigPrefab(
                        "Assets/ThirdParty_MIT/NovaShader/Samples/Prefabs/pfb_eff_slash01.prefab",
                        new Vector3(0f, 1.0f, 0f), 1.0f));

                CaptureCase(report, outputDir, "vfxforge_slash_crimson_heavy", "compare_02_slash_trail", "hero",
                    "VFX-Forge 8L: Crimson Heavy Slash",
                    VfxArchetype.Slash_Trail, VfxLifecycleMode.OneShot,
                    ArenaLightingMode.DarkGothicDungeon, ArenaCameraMode.IsometricARPG_50Deg,
                    width, height, fps, 1.0f, 1.08f, rSlash, pCrimson, false,
                    (arena, rec, prof) => BuildVfxForgeSlash(arena, rec, prof, false, 1.0f));

                CaptureCase(report, outputDir, "vfxforge_slash_storm_lightning", "compare_02_slash_trail", "style_transfer",
                    "Style Transfer: Storm Lightning Slash",
                    VfxArchetype.Slash_Trail, VfxLifecycleMode.OneShot,
                    ArenaLightingMode.DarkGothicDungeon, ArenaCameraMode.IsometricARPG_50Deg,
                    width, height, fps, 1.0f, 1.08f, rSlash, pStormSlash, false,
                    (arena, rec, prof) => BuildVfxForgeSlash(arena, rec, prof, true, 1.0f));

                // =========================================================================
                // TYPE 3: Zone_Shield_Aura (Start -> Loop -> End, 2.6s, 52 frames)
                // =========================================================================
                CaptureCase(report, outputDir, "orig_nova_barrier", "compare_03_zone_shield", "original",
                    "Original: NovaShader pfb_eff_barrier01",
                    VfxArchetype.Zone_Shield_Aura, VfxLifecycleMode.StartLoopEnd,
                    ArenaLightingMode.DarkGothicDungeon, ArenaCameraMode.ActionThirdPerson_3Quarter,
                    width, height, fps, 2.6f, 1.05f, null, null, true,
                    (arena, rec, prof) => BuildOrigPrefab(
                        "Assets/ThirdParty_MIT/NovaShader/Samples/Prefabs/pfb_eff_barrier01.prefab",
                        new Vector3(0f, 1.0f, 0f), 2.6f));

                CaptureCase(report, outputDir, "vfxforge_zone_arcane_ward", "compare_03_zone_shield", "hero",
                    "VFX-Forge 8L: Arcane Ward Shield",
                    VfxArchetype.Zone_Shield_Aura, VfxLifecycleMode.StartLoopEnd,
                    ArenaLightingMode.DarkGothicDungeon, ArenaCameraMode.ActionThirdPerson_3Quarter,
                    width, height, fps, 2.6f, 1.05f, rZone, pArcane, true,
                    (arena, rec, prof) => BuildVfxForgeZoneShield(arena, rec, prof, 2.6f));

                CaptureCase(report, outputDir, "vfxforge_zone_hell_curse", "compare_03_zone_shield", "style_transfer",
                    "Style Transfer: Hell Curse Barrier",
                    VfxArchetype.Zone_Shield_Aura, VfxLifecycleMode.StartLoopEnd,
                    ArenaLightingMode.DarkGothicDungeon, ArenaCameraMode.ActionThirdPerson_3Quarter,
                    width, height, fps, 2.6f, 1.05f, rZone, pHellCurse, true,
                    (arena, rec, prof) => BuildVfxForgeZoneShield(arena, rec, prof, 2.6f));

                // =========================================================================
                // TYPE 4: Projectile_Beam (Cast -> Travel -> Impact, 1.6s, 32 frames)
                // Phase 2C: Driven by real Physics.Raycast -> VfxForgeRuntime.BindProjectileRay!
                // =========================================================================
                CaptureCase(report, outputDir, "orig_unity_lightning", "compare_04_projectile_lightning", "original",
                    "Original: nullsoftware UnityLightning",
                    VfxArchetype.Projectile_Beam, VfxLifecycleMode.CastTravelImpact,
                    ArenaLightingMode.DarkGothicDungeon, ArenaCameraMode.IsometricARPG_50Deg,
                    width, height, fps, 1.6f, 1.12f, null, null, false,
                    (arena, rec, prof) => BuildOrigUnityLightning(arena, 1.6f),
                    SurfaceImpactScenario.VerticalWall);

                CaptureCase(report, outputDir, "vfxforge_proj_storm_bolt", "compare_04_projectile_lightning", "hero",
                    "VFX-Forge 8L: Storm Bolt 3-Stage",
                    VfxArchetype.Projectile_Beam, VfxLifecycleMode.CastTravelImpact,
                    ArenaLightingMode.DarkGothicDungeon, ArenaCameraMode.IsometricARPG_50Deg,
                    width, height, fps, 1.6f, 1.12f, rProj, pStormBolt, false,
                    (arena, rec, prof) => BuildVfxForgeProjectile(arena, rec, prof, 1.6f),
                    SurfaceImpactScenario.VerticalWall);

                CaptureCase(report, outputDir, "vfxforge_proj_hellfire_orb", "compare_04_projectile_lightning", "style_transfer",
                    "Style Transfer: Hellfire Orb 3-Stage",
                    VfxArchetype.Projectile_Beam, VfxLifecycleMode.CastTravelImpact,
                    ArenaLightingMode.DarkGothicDungeon, ArenaCameraMode.IsometricARPG_50Deg,
                    width, height, fps, 1.6f, 1.12f, rProj, pHellOrb, false,
                    (arena, rec, prof) => BuildVfxForgeProjectile(arena, rec, prof, 1.6f),
                    SurfaceImpactScenario.VerticalWall);

                // =========================================================================
                // PHASE 2C: SAME RECIPE, ZERO VFX CHANGES -> 3 SURFACES VIA REAL PHYSICS.RAYCAST
                // [Left] Vertical Wall (-X) | [Center] 45deg Ramp Slope | [Right] Flat Ground (+Y)
                // =========================================================================
                CaptureCase(report, outputDir, "vfxforge_surface_wall_hit", "compare_06_dynamic_impact_surfaces", "surface_validation",
                    "Vertical Wall Hit (Normal = -X)",
                    VfxArchetype.Projectile_Beam, VfxLifecycleMode.CastTravelImpact,
                    ArenaLightingMode.DarkGothicDungeon, ArenaCameraMode.IsometricARPG_50Deg,
                    width, height, fps, 1.6f, 1.12f, rProj, pHellOrb, false,
                    (arena, rec, prof) => BuildVfxForgeProjectile(arena, rec, prof, 1.6f),
                    SurfaceImpactScenario.VerticalWall);

                CaptureCase(report, outputDir, "vfxforge_surface_slope_hit", "compare_06_dynamic_impact_surfaces", "surface_validation",
                    "45deg Ramp Slope Hit",
                    VfxArchetype.Projectile_Beam, VfxLifecycleMode.CastTravelImpact,
                    ArenaLightingMode.DarkGothicDungeon, ArenaCameraMode.IsometricARPG_50Deg,
                    width, height, fps, 1.6f, 1.12f, rProj, pHellOrb, false,
                    (arena, rec, prof) => BuildVfxForgeProjectile(arena, rec, prof, 1.6f),
                    SurfaceImpactScenario.RampSlope45);

                CaptureCase(report, outputDir, "vfxforge_surface_ground_hit", "compare_06_dynamic_impact_surfaces", "surface_validation",
                    "Flat Ground Hit (Normal = +Y)",
                    VfxArchetype.Projectile_Beam, VfxLifecycleMode.CastTravelImpact,
                    ArenaLightingMode.DarkGothicDungeon, ArenaCameraMode.IsometricARPG_50Deg,
                    width, height, fps, 1.6f, 1.12f, rProj, pHellOrb, false,
                    (arena, rec, prof) => BuildVfxForgeProjectile(arena, rec, prof, 1.6f),
                    SurfaceImpactScenario.FlatGround);

                // Tally pass counts strictly
                int heroL4 = 0, heroL7 = 0, styleL4 = 0, styleL7 = 0, surfL4 = 0, surfL7 = 0;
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
                    else if (c.role == "surface_validation")
                    {
                        if (c.layer4Passed) surfL4++;
                        if (c.budgetVerdict == "PASS") surfL7++;
                    }
                }

                report.consoleErrorsDuringRun = _consoleErrorCounter;
                report.heroRecipesPassedLayer4 = heroL4;
                report.heroRecipesPassedLayer7 = heroL7;
                report.styleRecipesPassedLayer4 = styleL4;
                report.styleRecipesPassedLayer7 = styleL7;
                report.surfaceCasesPassedLayer4 = surfL4;
                report.surfaceCasesPassedLayer7 = surfL7;
                report.allRequiredGatesPassed =
                    report.pinkMaterialsFound == 0 &&
                    report.shaderErrorsFound == 0 &&
                    report.consoleErrorsDuringRun == 0 &&
                    report.urpDepthOpaqueHdrVerified &&
                    report.novaDistortionFeatureActive &&
                    heroL4 == 4 && heroL7 == 4 &&
                    styleL4 == 4 && styleL7 == 4 &&
                    surfL4 == 3 && surfL7 == 3;

                string reportJsonPath = Path.Combine(outputDir, "phase2b_fullspectrum_budget.json");
                File.WriteAllText(reportJsonPath, JsonUtility.ToJson(report, true));

                Debug.Log($"[VFXForge Phase2B+2C] Completed! Report={reportJsonPath}");
                Debug.Log($"[VFXForge Phase2B+2C] Hero L4={heroL4}/4 L7={heroL7}/4 | Style L4={styleL4}/4 L7={styleL7}/4 | Surface L4={surfL4}/3 L7={surfL7}/3 | Pink={report.pinkMaterialsFound} | ShaderErr={report.shaderErrorsFound} | ConsoleErr={report.consoleErrorsDuringRun} | ALL_PASS={report.allRequiredGatesPassed}");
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
            Phase2BFullSpectrumReport report,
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
            bool addShieldIntersectProp,
            Func<VfxShowcaseArenaRig, VfxRecipeAsset, BoundedStyleProfile, GameObject> builder,
            SurfaceImpactScenario surfaceScenario = SurfaceImpactScenario.None)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var recipe = !string.IsNullOrEmpty(recipeAssetPath) ? AssetDatabase.LoadAssetAtPath<VfxRecipeAsset>(recipeAssetPath) : null;
            var styleProfile = !string.IsNullOrEmpty(styleProfileAssetPath) ? AssetDatabase.LoadAssetAtPath<BoundedStyleProfile>(styleProfileAssetPath) : null;
            var arena = VfxShowcaseArenaBuilder.BuildArena(lightingMode, cameraMode);

            // For Zone/Shield showcase, place an intersection stone block right at the shield dome perimeter (r=1.75m)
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
                blockMat.SetColor("_BaseColor", lightingMode == ArenaLightingMode.DarkGothicDungeon
                    ? new Color(0.30f, 0.31f, 0.35f, 1f)
                    : new Color(0.60f, 0.58f, 0.54f, 1f));
                blockMat.SetFloat("_Smoothness", 0.2f);
                block.GetComponent<Renderer>().sharedMaterial = blockMat;
            }

            // Phase 2C: Set up surface impact arena (VerticalWall / RampSlope45 / FlatGround) & run REAL Physics.Raycast
            bool hasSurfaceHit = false;
            Vector3 rayOrigin = Vector3.zero;
            RaycastHit surfaceRayHit = default;
            string surfaceLabel = string.Empty;

            if (surfaceScenario != SurfaceImpactScenario.None)
            {
                hasSurfaceHit = SetupSurfaceImpactArena(
                    arena, lightingMode, surfaceScenario, out rayOrigin, out surfaceRayHit, out surfaceLabel);
            }
            else if (archetype == VfxArchetype.Projectile_Beam)
            {
                hasSurfaceHit = SetupSurfaceImpactArena(
                    arena, lightingMode, SurfaceImpactScenario.VerticalWall, out rayOrigin, out surfaceRayHit, out surfaceLabel);
            }
            else
            {
                arena.ApplyCamera(cameraMode, cameraDistMult);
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

            // Bind real Physics.Raycast impact into VFX-Forge runtime API (zero hardcoded angles/heights!)
            if (hasSurfaceHit)
            {
                VfxForgeRuntime.BindProjectileRay(director, rayOrigin, surfaceRayHit, 0.025f);
            }

            // Layer 3 Style Application (using BoundedStyleProfile when provided)
            if (styleProfile != null)
            {
                if (!director.ApplyBoundedStyle(styleProfile, out string styleWarn))
                {
                    Debug.LogError($"[VFXForge Phase2B] StyleProfile apply failed on {caseId}: {styleWarn}");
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
                arena.mainCamera, director, vfxRoot, archetype, framesDir, width, height, fps, totalFrames, consoleErrBefore);

            // Enforce Slash_Trail extra tight redlines from Phase 2B brief (Tris<=600, Batches<=6, VRAM<=12MB)
            int triLimit = archetype == VfxArchetype.Burst_Impact
                ? PerformanceBudgetGate.MaxTrianglesBurst
                : (archetype == VfxArchetype.Slash_Trail ? 600 : PerformanceBudgetGate.MaxTrianglesCompact);
            int batchLimit = archetype == VfxArchetype.Slash_Trail ? 6 : PerformanceBudgetGate.MaxBatches;
            float vramLimit = archetype == VfxArchetype.Slash_Trail ? 12.0f : PerformanceBudgetGate.MaxTextureVramMB;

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

            report.cases.Add(new Phase2BCaseRecord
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
                checks = finalChecks,
                hasImpactTelemetry = hasSurfaceHit,
                impactSurfaceLabel = surfaceLabel,
                impactPointStr = hasSurfaceHit
                    ? $"({surfaceRayHit.point.x:F2}, {surfaceRayHit.point.y:F2}, {surfaceRayHit.point.z:F2})"
                    : string.Empty,
                impactNormalStr = hasSurfaceHit
                    ? $"({surfaceRayHit.normal.x:F2}, {surfaceRayHit.normal.y:F2}, {surfaceRayHit.normal.z:F2})"
                    : string.Empty
            });

            Debug.Log($"[Phase2B Case] {caseId} | L4={(l4Validated ? (l4Passed ? "PASS" : "FAIL") : "N/A")} | L7={(allBudgetOk ? "PASS" : "FAIL")} | Tris={worstBudget.totalTriangles}/{triLimit} | Part={worstBudget.activeParticlesPeak} | Batch={worstBudget.estimatedBatches}/{batchLimit} | VRAM={worstBudget.estimatedTextureVramMB:F2}/{vramLimit:F1}MB");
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

            // Also track union of all unique textures used anywhere in the prefab across its lifetime for honest total VRAM
            var lifetimeTextures = new HashSet<Texture>();
            var lifetimeMaterials = new HashSet<Material>();

            try
            {
                for (int frame = 0; frame < totalFrames; frame++)
                {
                    float t = frame / (float)fps;
                    director.SimulateAt(t);

                    // Apply Layer 5 micro-shake offset cleanly around camera base position
                    cam.transform.position = baseCamPos + cam.transform.right * director.CurrentCameraShakeOffset.x
                                                        + cam.transform.up * director.CurrentCameraShakeOffset.y;

                    int activeNow = 0;
                    for (int p = 0; p < particleSystems.Length; p++)
                    {
                        if (particleSystems[p] != null && particleSystems[p].gameObject.activeInHierarchy)
                        {
                            activeNow += particleSystems[p].particleCount;
                        }
                    }

                    var frameEval = PerformanceBudgetGate.Evaluate(vfxRoot, archetype, activeNow, _consoleErrorCounter - consoleErrBefore);
                    worst.totalTriangles = Mathf.Max(worst.totalTriangles, frameEval.totalTriangles);
                    worst.activeParticlesPeak = Mathf.Max(worst.activeParticlesPeak, frameEval.activeParticlesPeak);
                    worst.estimatedBatches = Mathf.Max(worst.estimatedBatches, frameEval.estimatedBatches);
                    worst.estimatedTextureVramMB = Mathf.Max(worst.estimatedTextureVramMB, frameEval.estimatedTextureVramMB);
                    worst.pinkErrorMaterialCount = Mathf.Max(worst.pinkErrorMaterialCount, frameEval.pinkErrorMaterialCount);
                    worst.consoleErrorCount = Mathf.Max(worst.consoleErrorCount, frameEval.consoleErrorCount);

                    // Accumulate union textures for full-skill memory footprint accounting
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

                // Compute union VRAM across all textures ever touched by this VFX during playback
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
        // TYPE 1: BURST_IMPACT BUILDERS (Original vs Hero Hellfire vs Frost Arcane)
        // =========================================================================

        private static GameObject BuildOrigGaxilExplosion(VfxShowcaseArenaRig arena, float duration)
        {
            var root = new GameObject("Orig_Gaxil_6Way_Explosion");
            root.transform.position = new Vector3(0f, 1.40f, 0f);

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Gaxil_SingleLayer_Quad";
            UnityEngine.Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(root.transform, false);
            quad.transform.localScale = new Vector3(3.3f, 3.3f, 1f);
            FaceCamera(quad.transform, arena.mainCamera);

            var shader = Shader.Find("VFXForge/URP17/6WayLitMV");
            var mat = new Material(shader) { name = "Orig_Gaxil_6Way_Mat" };
            var texRLT = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty_MIT/SixWaySpritesheets/Spritesheets/Explosion/explosion_six_point_1_tlr_.png");
            var texBBF = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty_MIT/SixWaySpritesheets/Spritesheets/Explosion/explosion_six_point_2_bbf_.png");
            var texMV = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty_MIT/SixWaySpritesheets/Spritesheets/Explosion/explosion_motion_vector.png");
            var texEmissive = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty_MIT/SixWaySpritesheets/Spritesheets/Explosion/explosion_emissive_and_scattering.png");
            var texAlpha = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty_MIT/SixWaySpritesheets/Spritesheets/Explosion/explosion_alpha.png");

            mat.SetTexture("_RLTMap", BuildPackedRltAlpha(texRLT, texAlpha) ?? texRLT);
            mat.SetTexture("_BBFMap", texBBF);
            mat.SetTexture("_MVMap", texMV);
            mat.SetTexture("_TempMap", texEmissive);
            mat.SetFloat("_UseFireAlphaMap", 0f);
            mat.SetVector("_FlipbookGrid", new Vector4(8f, 8f, 0f, 0f));
            mat.SetFloat("_MotionVectorStrength", 0.03f);
            mat.SetColor("_SmokeAlbedo", new Color(0.32f, 0.30f, 0.30f, 1f));
            mat.SetColor("_ShadowTint", new Color(0.06f, 0.05f, 0.06f, 1f));
            mat.SetColor("_EmissionColor", new Color(2.6f, 1.0f, 0.25f, 1f));
            mat.SetFloat("_EmissionIntensity", 3.2f);
            mat.SetFloat("_LightingResponse", 1.2f);
            mat.SetFloat("_SoftParticleFade", 0.45f);
            quad.GetComponent<Renderer>().sharedMaterial = mat;

            var dir = root.AddComponent<VfxDirectorController>();
            dir.oneShotDuration = duration;
            dir.enableMicroShake = false;
            return root;
        }

        private static GameObject BuildVfxForgeBurst(VfxShowcaseArenaRig arena, VfxRecipeAsset recipe, BoundedStyleProfile style, float duration)
        {
            var root = new GameObject($"VFXForge_Burst_{style.profileId}");
            root.transform.position = Vector3.zero;

            var dir = root.AddComponent<VfxDirectorController>();
            dir.recipe = recipe;
            dir.SyncFromRecipe();
            dir.oneShotDuration = duration;
            dir.enableMicroShake = true;
            dir.microShakeAmplitude = 0.055f;
            dir.microShakeStartSeconds = 0.0f;
            dir.microShakeWindowSeconds = 0.16f;

            // 1. 0.00s Core Flash Billboard (warm gold-white spike, exponential brake)
            var flashQuad = CreateNoColliderQuad("Burst_00_FlashCore", root.transform, new Vector3(0f, 0.85f, 0f));
            FaceCamera(flashQuad.transform, arena.mainCamera);
            var flashMat = new Material(Shader.Find("VFXForge/URP17/ArchetypeMeshErosion")) { name = "VFXForge_BurstFlash_Mat" };
            flashMat.SetTexture("_MainTex", LoadPoolTex("01_RawCC0/kenney_particles/flare_01.png"));
            flashMat.SetTexture("_NoiseTex", LoadPoolTex("04_Textures/vfx_noise_perlin_fbm_1k.png"));
            flashMat.SetTexture("_DistortTex", LoadPoolTex("04_Textures/vfx_noise_domain_warp_1k.png"));
            flashMat.SetFloat("_UseMainAlphaOnly", 1f);
            flashMat.SetFloat("_UseManualTime", 1f);
            flashMat.SetFloat("_WarpStrength", 0.02f);
            flashMat.SetFloat("_ErosionProgress", 0.02f);
            flashMat.SetFloat("_ErosionSoftness", 0.22f);
            flashMat.SetFloat("_FresnelIntensity", 0f);
            flashMat.SetFloat("_IntersectionIntensity", 0f);
            flashMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            flashMat.SetFloat("_DstBlend", (float)BlendMode.One); // Additive
            flashQuad.GetComponent<Renderer>().sharedMaterial = flashMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "CoreFlash",
                targetObject = flashQuad,
                delayMs = 0f,
                durationSeconds = 0.28f,
                baseScale = new Vector3(2.8f, 2.8f, 1f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.18f, 1.15f), new Keyframe(1f, 0.45f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.18f, 1.15f), new Keyframe(1f, 0.45f)),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f),
                driveShaderCurves = true,
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0.9f), new Keyframe(0.15f, 1.35f), new Keyframe(0.50f, 0.35f), new Keyframe(1f, 0f))
            });

            // 2. 0.02s 2K Organic Ground Crater Decal (Spatial Lock 1.15x vs primary body, cools hot->dark ember)
            var craterQuad = CreateNoColliderQuad("Burst_01_GroundCraterDecal", root.transform, new Vector3(0f, 0.025f, 0f));
            craterQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var craterMat = new Material(Shader.Find("VFXForge/URP17/GroundCraterDecal")) { name = "VFXForge_BurstCrater_Mat" };
            craterMat.SetTexture("_BaseMap", LoadPoolTex("05_Decals/vfx_decal_crater_albedo_alpha_2k.png"));
            craterMat.SetTexture("_EmissiveMap", LoadPoolTex("05_Decals/vfx_decal_crater_emissive_2k.png"));
            craterMat.SetTexture("_NormalMap", LoadPoolTex("05_Decals/vfx_decal_crater_normal_2k.png"));
            craterMat.SetFloat("_NormalStrength", 1.1f);
            craterMat.SetFloat("_EmissionIntensity", 2.1f);
            craterMat.SetFloat("_RadialFade", 0.90f);
            craterQuad.GetComponent<Renderer>().sharedMaterial = craterMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "GroundCraterDecal",
                targetObject = craterQuad,
                delayMs = 20f,
                durationSeconds = 1.56f,
                baseScale = new Vector3(3.45f, 3.45f, 1f), // radius = 1.725m vs 1.50m primary -> 1.15x PASS
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(0.08f, 1.0f), new Keyframe(1f, 1.0f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(0.08f, 1.0f), new Keyframe(1f, 1.0f)),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f),
                driveShaderCurves = true,
                heatDecayCurve = new AnimationCurve(new Keyframe(0f, 1.25f), new Keyframe(0.18f, 0.95f), new Keyframe(0.55f, 0.35f), new Keyframe(1f, 0.08f)),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.05f, 0.95f), new Keyframe(0.72f, 0.85f), new Keyframe(1f, 0f))
            });

            // 3. 0.02s Soft 360-deg Organic Eroding Ground Shockwave (full circle wispy blast wave, ZERO crescent or flat ring!)
            var shockGo = CreateNoColliderQuad("Burst_02_GroundShockwave", root.transform, new Vector3(0f, 0.045f, 0f));
            shockGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var shockMat = new Material(Shader.Find("VFXForge/URP17/ArchetypeMeshErosion")) { name = "VFXForge_BurstShockwave_Mat" };
            shockMat.SetTexture("_MainTex", LoadPoolTex("04_Textures/vfx_mask_magic_ring_1k.png"));
            shockMat.SetTexture("_NoiseTex", LoadPoolTex("04_Textures/vfx_noise_perlin_fbm_1k.png"));
            shockMat.SetTexture("_DistortTex", LoadPoolTex("04_Textures/vfx_noise_domain_warp_1k.png"));
            shockMat.SetVector("_NoiseScroll", new Vector4(2.8f, 2.8f, 0.45f, -0.55f));
            shockMat.SetVector("_DistortScroll", new Vector4(2.2f, 2.2f, -0.35f, 0.45f));
            shockMat.SetFloat("_WarpStrength", 0.14f);
            shockMat.SetFloat("_ErosionSoftness", 0.26f);
            shockMat.SetFloat("_EdgeGlowWidth", 0.16f);
            shockMat.SetFloat("_FresnelIntensity", 0.0f);
            shockMat.SetFloat("_IntersectionIntensity", 0.0f);
            shockMat.SetFloat("_UseManualTime", 1f);
            shockMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            shockMat.SetFloat("_DstBlend", (float)BlendMode.One);
            shockGo.GetComponent<Renderer>().sharedMaterial = shockMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "GroundShockwave",
                targetObject = shockGo,
                delayMs = 20f,
                durationSeconds = 0.42f,
                baseScale = new Vector3(4.25f, 4.25f, 1f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.30f), new Keyframe(0.40f, 0.88f), new Keyframe(1f, 1.18f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.30f), new Keyframe(0.40f, 0.88f), new Keyframe(1f, 1.18f)),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f),
                driveShaderCurves = true,
                erosionCurve = new AnimationCurve(new Keyframe(0f, 0.22f), new Keyframe(0.45f, 0.46f), new Keyframe(1f, 0.90f)),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0.52f), new Keyframe(0.32f, 0.38f), new Keyframe(1f, 0f))
            });

            // 4. 0.02s Lightweight Nova Heat Distortion Quad
            var distQuad = CreateNoColliderQuad("Burst_03_NovaHeatDistortion", root.transform, new Vector3(0f, 1.05f, 0f));
            FaceCamera(distQuad.transform, arena.mainCamera);
            var distMat = CreateNovaDistortionMaterial("VFXForge_BurstDistortion_Mat", 0.065f);
            distQuad.GetComponent<Renderer>().sharedMaterial = distMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "HeatDistortion",
                targetObject = distQuad,
                delayMs = 20f,
                durationSeconds = 0.42f,
                baseScale = new Vector3(3.4f, 3.4f, 1f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.45f, 1.0f), new Keyframe(1f, 1.2f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.45f, 1.0f), new Keyframe(1f, 1.2f)),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f)
            });

            // 5. 0.03s Primary True EmberGen 2K 6-Way + Optical Flow Explosion (anchored right out of crater -> rises smoothly)
            var expQuad = CreateNoColliderQuad("Burst_04_EmberGen6Way_Hero", root.transform, new Vector3(0f, 1.18f, 0f));
            FaceCamera(expQuad.transform, arena.mainCamera);
            var expMat = CreateEmberGen6WayMaterial("VFXForge_EmberGenGroundExp_Mat", "embergen_ground_exp", 0.040f);
            expQuad.GetComponent<Renderer>().sharedMaterial = expMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "EmberGen6WayHero",
                targetObject = expQuad,
                delayMs = 30f,
                durationSeconds = 1.54f,
                baseScale = new Vector3(4.35f, 4.35f, 1f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.78f), new Keyframe(0.16f, 1.02f), new Keyframe(0.65f, 1.14f), new Keyframe(1f, 1.22f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.74f), new Keyframe(0.16f, 1.02f), new Keyframe(0.65f, 1.16f), new Keyframe(1f, 1.24f)),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f),
                animateLocalPosition = true,
                startLocalPosition = new Vector3(0f, 1.16f, 0f),
                endLocalPosition = new Vector3(0f, 1.62f, 0f),
                positionCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f),
                driveFlipbookProgress = true,
                flipbookProgressCurve = new AnimationCurve(
                    new Keyframe(0f, 0.03f),
                    new Keyframe(0.22f, 0.28f),
                    new Keyframe(0.62f, 0.68f),
                    new Keyframe(1f, 0.99f)
                ),
                driveShaderCurves = true,
                heatDecayCurve = new AnimationCurve(
                    new Keyframe(0f, 1.12f),
                    new Keyframe(0.16f, 1.05f),
                    new Keyframe(0.36f, 0.58f),
                    new Keyframe(0.60f, 0.16f),
                    new Keyframe(1f, 0.0f)
                ),
                opacityCurve = new AnimationCurve(
                    new Keyframe(0f, 1.22f),
                    new Keyframe(0.68f, 1.18f),
                    new Keyframe(0.88f, 0.55f),
                    new Keyframe(1f, 0.0f)
                )
            });

            // 6. 0.04s Physical Basalt Debris Rocks (4 CC0 meshes via SetMeshes, 9 chunks = ~1650 tris, ground bounce!)
            var debrisGo = CreateBasaltDebrisParticles(root.transform, new Vector3(0f, 0.25f, 0f), 9);
            dir.cues.Add(new VfxCueEntry
            {
                cueName = "BasaltDebris",
                targetObject = debrisGo,
                delayMs = 40f,
                durationSeconds = 1.45f,
                baseScale = Vector3.one,
                nonUniformScaleX = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleY = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f)
            });

            // 7. 0.04s High-Contrast Flying Sparks / Embers (52 stretched billboards)
            var sparksGo = CreateSparkParticles("Burst_06_EmberSparks", root.transform, new Vector3(0f, 0.35f, 0f),
                LoadPoolTex("01_RawCC0/kenney_particles/spark_01.png"), 52, 4.2f, 8.2f, 0.85f, 1.45f, 0.11f);
            dir.cues.Add(new VfxCueEntry
            {
                cueName = "EmberSparks",
                targetObject = sparksGo,
                delayMs = 40f,
                durationSeconds = 1.35f,
                baseScale = Vector3.one,
                nonUniformScaleX = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleY = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f)
            });

            // 8. Transient Dynamic Point Light (0->0.05s spike, 0.05->0.35s exponential brake)
            var ptLight = CreateTransientLight(root.transform, new Vector3(0f, 1.25f, 0f));
            dir.transientLight = ptLight;
            dir.lightColor = style.transientLightColor;
            dir.peakLightIntensity = 18.0f;
            dir.lightRange = 10.5f;
            dir.lightFlickerAmount = 0.14f;
            dir.lightPulseCurve = new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(0.035f, 1.0f),
                new Keyframe(0.22f, 0.25f),
                new Keyframe(0.50f, 0.06f),
                new Keyframe(1f, 0f)
            );

            return root;
        }

        // =========================================================================
        // TYPE 2: SLASH_TRAIL BUILDERS (Original vs Crimson Heavy vs Storm Lightning)
        // =========================================================================

        private static GameObject BuildOrigPrefab(string prefabPath, Vector3 worldPos, float duration)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                Debug.LogError($"[Phase2B] Missing original prefab: {prefabPath}");
                return new GameObject("MissingOriginalPrefab");
            }
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.transform.position = worldPos;
            var dir = inst.GetComponent<VfxDirectorController>() ?? inst.AddComponent<VfxDirectorController>();
            dir.oneShotDuration = duration;
            dir.enableMicroShake = false;
            return inst;
        }

        private static GameObject BuildVfxForgeSlash(
            VfxShowcaseArenaRig arena,
            VfxRecipeAsset recipe,
            BoundedStyleProfile style,
            bool useLightningArcLayer,
            float duration)
        {
            var root = new GameObject($"VFXForge_Slash_{style.profileId}");
            root.transform.position = new Vector3(0f, 1.05f, 0f);
            // Dramatic diagonal heavy weapon cleave visible crisply in 50deg Isometric ARPG view
            root.transform.rotation = Quaternion.Euler(-16f, -35f, -14f);

            var dir = root.AddComponent<VfxDirectorController>();
            dir.recipe = recipe;
            dir.SyncFromRecipe();
            dir.oneShotDuration = duration;
            dir.enableMicroShake = true;
            dir.microShakeAmplitude = 0.04f;
            dir.microShakeStartSeconds = 0.04f;
            dir.microShakeWindowSeconds = 0.12f;

            // 1. Primary 240-deg Heavy Blade Arc (192 tris, Dual-Layer Slash RGBA + Domain Warp Fire Erosion)
            var mainSlashGo = CreatePoolMeshObject("Slash_01_MainArc240", "03_Meshes/vfx_mesh_slash_arc_240.obj", root.transform, Vector3.zero);
            var slashMat = new Material(Shader.Find("VFXForge/URP17/ArchetypeMeshErosion")) { name = "VFXForge_SlashMain_Mat" };
            slashMat.SetTexture("_MainTex", LoadPoolTex("04_Textures/archetypes/vfx_slash_gradient_erosion_1k.png"));
            slashMat.SetTexture("_NoiseTex", LoadPoolTex("04_Textures/vfx_noise_perlin_fbm_1k.png"));
            slashMat.SetTexture("_DistortTex", LoadPoolTex("04_Textures/vfx_noise_domain_warp_1k.png"));
            slashMat.SetFloat("_UseSlashRGBA", 1f);
            slashMat.SetFloat("_UseManualTime", 1f);
            slashMat.SetVector("_NoiseScroll", new Vector4(3.0f, 1.5f, -2.4f, 0.35f));
            slashMat.SetVector("_DistortScroll", new Vector4(2.2f, 1.8f, -1.8f, -0.4f));
            slashMat.SetFloat("_WarpStrength", 0.075f);
            slashMat.SetFloat("_ErosionSoftness", 0.10f);
            slashMat.SetFloat("_EdgeGlowWidth", 0.18f);
            slashMat.SetFloat("_FresnelIntensity", 0.25f);
            slashMat.SetFloat("_IntersectionIntensity", 0.0f);
            slashMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            slashMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mainSlashGo.GetComponent<Renderer>().sharedMaterial = slashMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "MainSlashArc240",
                targetObject = mainSlashGo,
                delayMs = 0f,
                durationSeconds = 0.84f,
                baseScale = new Vector3(2.05f, 1.75f, 2.05f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.84f), new Keyframe(0.18f, 1.02f), new Keyframe(1f, 1.10f)),
                nonUniformScaleY = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleZ = new AnimationCurve(new Keyframe(0f, 0.84f), new Keyframe(0.18f, 1.02f), new Keyframe(1f, 1.10f)),
                animateLocalRotation = true,
                baseLocalEuler = new Vector3(0f, -20f, 0f),
                rotationEulerPerSecond = new Vector3(0f, 52f, 0f),
                driveShaderCurves = true,
                sweepHeadCurve = new AnimationCurve(new Keyframe(0f, 0.08f), new Keyframe(0.20f, 1.22f), new Keyframe(1f, 1.25f)),
                sweepTailCurve = new AnimationCurve(new Keyframe(0f, -0.18f), new Keyframe(0.22f, -0.10f), new Keyframe(0.86f, 1.02f), new Keyframe(1f, 1.22f)),
                erosionCurve = new AnimationCurve(new Keyframe(0f, 0.04f), new Keyframe(0.25f, 0.08f), new Keyframe(0.68f, 0.42f), new Keyframe(1f, 0.95f)),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0.95f), new Keyframe(0.15f, 1.35f), new Keyframe(0.68f, 0.92f), new Keyframe(1f, 0f))
            });

            // 2. Secondary Additive Energy / Lightning Arc Layer (144 tris: flame core glow OR 4x1 crackling lightning strip!)
            var accentArcGo = CreatePoolMeshObject("Slash_02_AccentArc180", "03_Meshes/vfx_mesh_slash_arc_180.obj", root.transform, new Vector3(0f, 0.05f, 0f));
            var accentMat = new Material(Shader.Find("VFXForge/URP17/ArchetypeMeshErosion")) { name = "VFXForge_SlashAccent_Mat" };
            if (useLightningArcLayer)
            {
                accentMat.SetTexture("_MainTex", LoadPoolTex("04_Textures/archetypes/vfx_lightning_strip_4x1_1k.png"));
                accentMat.SetFloat("_UseSlashRGBA", 0f);
                accentMat.SetFloat("_UseMainAlphaOnly", 0f);
            }
            else
            {
                accentMat.SetTexture("_MainTex", LoadPoolTex("04_Textures/archetypes/vfx_slash_gradient_erosion_1k.png"));
                accentMat.SetFloat("_UseSlashRGBA", 1f);
            }
            accentMat.SetTexture("_NoiseTex", LoadPoolTex("04_Textures/vfx_noise_voronoi_caustics_1k.png"));
            accentMat.SetTexture("_DistortTex", LoadPoolTex("04_Textures/vfx_noise_domain_warp_1k.png"));
            accentMat.SetVector("_NoiseScroll", new Vector4(3.5f, 2.0f, -3.0f, 0.5f));
            accentMat.SetFloat("_WarpStrength", useLightningArcLayer ? 0.02f : 0.06f);
            accentMat.SetFloat("_ErosionSoftness", 0.08f);
            accentMat.SetFloat("_FresnelIntensity", 0f);
            accentMat.SetFloat("_IntersectionIntensity", 0f);
            accentMat.SetFloat("_UseManualTime", 1f);
            accentMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            accentMat.SetFloat("_DstBlend", (float)BlendMode.One); // Additive punch!
            accentArcGo.GetComponent<Renderer>().sharedMaterial = accentMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "AccentSlashArc180",
                targetObject = accentArcGo,
                delayMs = 20f,
                durationSeconds = 0.72f,
                baseScale = new Vector3(2.15f, 1.5f, 2.15f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.85f), new Keyframe(0.25f, 1.06f), new Keyframe(1f, 1.14f)),
                nonUniformScaleY = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleZ = new AnimationCurve(new Keyframe(0f, 0.85f), new Keyframe(0.25f, 1.06f), new Keyframe(1f, 1.14f)),
                animateLocalRotation = true,
                baseLocalEuler = new Vector3(0f, -12f, 0f),
                rotationEulerPerSecond = new Vector3(0f, 62f, 0f),
                driveSpriteStrip4x1 = useLightningArcLayer,
                stripFlipFps = 20f,
                driveShaderCurves = true,
                sweepHeadCurve = new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(0.22f, 1.25f), new Keyframe(1f, 1.25f)),
                sweepTailCurve = new AnimationCurve(new Keyframe(0f, -0.15f), new Keyframe(0.25f, 0.05f), new Keyframe(1f, 1.20f)),
                erosionCurve = new AnimationCurve(new Keyframe(0f, 0.03f), new Keyframe(0.45f, 0.22f), new Keyframe(1f, 0.90f)),
                opacityCurve = new AnimationCurve(new Keyframe(0f, useLightningArcLayer ? 1.55f : 1.15f), new Keyframe(0.38f, useLightningArcLayer ? 1.35f : 0.95f), new Keyframe(1f, 0f))
            });

            // 3. Nova Air-Slicing Heat Distortion Arc (144 tris, 180-deg mesh so total Tris stays <= 560!)
            var distArcGo = CreatePoolMeshObject("Slash_03_NovaAirDistortion", "03_Meshes/vfx_mesh_slash_arc_180.obj", root.transform, new Vector3(0f, -0.02f, 0f));
            distArcGo.GetComponent<Renderer>().sharedMaterial = CreateNovaDistortionMaterial("VFXForge_SlashDistortion_Mat", 0.08f);
            dir.cues.Add(new VfxCueEntry
            {
                cueName = "AirDistortionArc",
                targetObject = distArcGo,
                delayMs = 20f,
                durationSeconds = 0.42f,
                baseScale = new Vector3(2.22f, 1.5f, 2.22f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.88f), new Keyframe(1f, 1.12f)),
                nonUniformScaleY = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleZ = new AnimationCurve(new Keyframe(0f, 0.88f), new Keyframe(1f, 1.12f)),
                animateLocalRotation = true,
                baseLocalEuler = new Vector3(0f, -15f, 0f),
                rotationEulerPerSecond = new Vector3(0f, 58f, 0f)
            });

            // 4. Tangential Arc Sparks (36 particles = 72 tris -> Total Slash Tris = 192+144+144+72 = 552 <= 600!)
            var slashSparks = CreateArcSlashSparks(root.transform, LoadPoolTex("01_RawCC0/kenney_particles/spark_05.png"), 36);
            dir.cues.Add(new VfxCueEntry
            {
                cueName = "SlashArcSparks",
                targetObject = slashSparks,
                delayMs = 30f,
                durationSeconds = 0.88f,
                baseScale = Vector3.one,
                nonUniformScaleX = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleY = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f)
            });

            // 5. Sweeping Transient Point Light
            var lightAnchor = new GameObject("Slash_LightSweepTarget");
            lightAnchor.transform.SetParent(root.transform, false);
            dir.cues.Add(new VfxCueEntry
            {
                cueName = "LightSweepAnchor",
                targetObject = lightAnchor,
                delayMs = 0f,
                durationSeconds = 0.55f,
                baseScale = Vector3.one,
                animateLocalPosition = true,
                startLocalPosition = new Vector3(-1.4f, 0.1f, -1.2f),
                endLocalPosition = new Vector3(1.6f, 0.2f, 1.1f),
                positionCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f)
            });

            var ptLight = CreateTransientLight(root.transform, Vector3.zero);
            dir.transientLight = ptLight;
            dir.lightFollowTarget = lightAnchor.transform;
            dir.lightColor = style.transientLightColor;
            dir.peakLightIntensity = 15.0f;
            dir.lightRange = 8.5f;
            dir.lightPulseCurve = new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.14f, 1.0f), new Keyframe(0.55f, 0.25f), new Keyframe(1f, 0f));

            return root;
        }

        // =========================================================================
        // TYPE 3: ZONE_SHIELD_AURA BUILDERS (Start 0..0.5s -> Loop 0.5..2.0s -> End 2.0..2.6s)
        // =========================================================================

        private static GameObject BuildVfxForgeZoneShield(
            VfxShowcaseArenaRig arena,
            VfxRecipeAsset recipe,
            BoundedStyleProfile style,
            float duration)
        {
            var root = new GameObject($"VFXForge_Zone_{style.profileId}");
            root.transform.position = Vector3.zero;

            var dir = root.AddComponent<VfxDirectorController>();
            dir.recipe = recipe;
            dir.SyncFromRecipe();
            dir.lifecycleMode = VfxLifecycleMode.StartLoopEnd;
            dir.startDuration = 0.50f;
            dir.loopHoldDuration = 1.50f;
            dir.endDuration = 0.60f;
            dir.enableMicroShake = false;

            float rotMult = style.tempoScale;

            // 1. Ground Energy Swirl Mask (polar/swirl aura base, y=0.025)
            var swirlQuad = CreateNoColliderQuad("Zone_01_EnergySwirlBase", root.transform, new Vector3(0f, 0.025f, 0f));
            swirlQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var swirlMat = new Material(Shader.Find("VFXForge/URP17/ArchetypeMeshErosion")) { name = "VFXForge_ZoneSwirl_Mat" };
            swirlMat.SetTexture("_MainTex", LoadPoolTex("04_Textures/magic_circle/vfx_circle_energy_erosion_1k.png"));
            swirlMat.SetTexture("_NoiseTex", LoadPoolTex("04_Textures/vfx_noise_perlin_fbm_1k.png"));
            swirlMat.SetTexture("_DistortTex", LoadPoolTex("04_Textures/vfx_noise_domain_warp_1k.png"));
            swirlMat.SetFloat("_UseMainAlphaOnly", 0f);
            swirlMat.SetFloat("_WarpStrength", 0.045f);
            swirlMat.SetFloat("_ErosionSoftness", 0.14f);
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
                rotationEulerPerSecond = new Vector3(0f, 0f, 18f * rotMult),
                driveShaderCurves = true,
                erosionCurve = new AnimationCurve(new Keyframe(0f, 0.65f), new Keyframe(0.18f, 0.14f), new Keyframe(0.76f, 0.14f), new Keyframe(1f, 0.92f)),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.15f, 0.55f), new Keyframe(0.76f, 0.55f), new Keyframe(1f, 0f))
            });

            // 2. Outer 2K Rune Ring (clockwise rotation, radius 2.05m -> 1.17x spatial lock vs 1.75m dome!)
            var outerQuad = CreateNoColliderQuad("Zone_02_OuterRunes2K", root.transform, new Vector3(0f, 0.038f, 0f));
            outerQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var outerMat = new Material(Shader.Find("VFXForge/URP17/ArchetypeMeshErosion")) { name = "VFXForge_ZoneOuterRunes_Mat" };
            outerMat.SetTexture("_MainTex", LoadPoolTex("04_Textures/magic_circle/vfx_circle_outer_runes_2k.png"));
            outerMat.SetTexture("_NoiseTex", LoadPoolTex("04_Textures/vfx_noise_perlin_fbm_1k.png"));
            outerMat.SetTexture("_DistortTex", LoadPoolTex("04_Textures/vfx_noise_domain_warp_1k.png"));
            outerMat.SetFloat("_UseMainAlphaOnly", 1f);
            outerMat.SetFloat("_WarpStrength", 0.008f); // Keep crisp rune readability!
            outerMat.SetFloat("_ErosionSoftness", 0.10f);
            outerMat.SetFloat("_FresnelIntensity", 0f);
            outerMat.SetFloat("_IntersectionIntensity", 0f);
            outerMat.SetFloat("_UseManualTime", 1f);
            outerMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            outerMat.SetFloat("_DstBlend", (float)BlendMode.One);
            outerQuad.GetComponent<Renderer>().sharedMaterial = outerMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "OuterRunes2K",
                targetObject = outerQuad,
                delayMs = 0f,
                durationSeconds = 2.58f,
                baseScale = new Vector3(4.10f, 4.10f, 1f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.40f), new Keyframe(0.16f, 1.0f), new Keyframe(0.78f, 1.0f), new Keyframe(1f, 0.90f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.40f), new Keyframe(0.16f, 1.0f), new Keyframe(0.78f, 1.0f), new Keyframe(1f, 0.90f)),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f),
                animateLocalRotation = true,
                baseLocalEuler = new Vector3(90f, 0f, 0f),
                rotationEulerPerSecond = new Vector3(0f, 0f, 24f * rotMult),
                driveShaderCurves = true,
                erosionCurve = new AnimationCurve(new Keyframe(0f, 0.72f), new Keyframe(0.15f, 0.05f), new Keyframe(0.77f, 0.05f), new Keyframe(1f, 0.96f)),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.14f, 1.25f), new Keyframe(0.77f, 1.20f), new Keyframe(1f, 0f))
            });

            // 3. Inner 2K Octagram Sigil (counter-clockwise rotation!)
            var innerQuad = CreateNoColliderQuad("Zone_03_InnerSigil2K", root.transform, new Vector3(0f, 0.048f, 0f));
            innerQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var innerMat = new Material(Shader.Find("VFXForge/URP17/ArchetypeMeshErosion")) { name = "VFXForge_ZoneInnerSigil_Mat" };
            innerMat.SetTexture("_MainTex", LoadPoolTex("04_Textures/magic_circle/vfx_circle_inner_sigil_2k.png"));
            innerMat.SetTexture("_NoiseTex", LoadPoolTex("04_Textures/vfx_noise_perlin_fbm_1k.png"));
            innerMat.SetTexture("_DistortTex", LoadPoolTex("04_Textures/vfx_noise_domain_warp_1k.png"));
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
                cueName = "InnerSigil2K",
                targetObject = innerQuad,
                delayMs = 100f,
                durationSeconds = 2.45f,
                baseScale = new Vector3(3.05f, 3.05f, 1f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.30f), new Keyframe(0.18f, 1.0f), new Keyframe(0.78f, 1.0f), new Keyframe(1f, 0.78f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.30f), new Keyframe(0.18f, 1.0f), new Keyframe(0.78f, 1.0f), new Keyframe(1f, 0.78f)),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f),
                animateLocalRotation = true,
                baseLocalEuler = new Vector3(90f, 0f, 0f),
                rotationEulerPerSecond = new Vector3(0f, 0f, -38f * rotMult),
                driveShaderCurves = true,
                erosionCurve = new AnimationCurve(new Keyframe(0f, 0.78f), new Keyframe(0.16f, 0.05f), new Keyframe(0.77f, 0.05f), new Keyframe(1f, 0.96f)),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.15f, 1.25f), new Keyframe(0.77f, 1.15f), new Keyframe(1f, 0f))
            });

            // 4. Fresnel + Hex Lattice + Depth-Intersection Shield Dome (480 tris, rises bottom-to-top in Start, holds in Loop, dissolves in End!)
            var domeGo = CreatePoolMeshObject("Zone_04_ShieldDome_HexFresnel", "03_Meshes/vfx_mesh_shield_dome.obj", root.transform, Vector3.zero);
            var domeMat = new Material(Shader.Find("VFXForge/URP17/ArchetypeMeshErosion")) { name = "VFXForge_ZoneShieldDome_Mat" };
            domeMat.SetTexture("_MainTex", LoadPoolTex("04_Textures/vfx_mask_hex_shield_1k.png"));
            domeMat.SetTexture("_NoiseTex", LoadPoolTex("04_Textures/vfx_noise_perlin_fbm_1k.png"));
            domeMat.SetTexture("_DistortTex", LoadPoolTex("04_Textures/vfx_noise_domain_warp_1k.png"));
            domeMat.SetVector("_UVTilingOffset", new Vector4(4.5f, 2.6f, 0f, 0f));
            domeMat.SetVector("_NoiseScroll", new Vector4(2.2f, 2.2f, 0.25f * rotMult, -0.45f * rotMult));
            domeMat.SetVector("_DistortScroll", new Vector4(1.6f, 1.6f, -0.2f * rotMult, 0.3f * rotMult));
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

            // 5. Lightweight Nova Space Refraction Card over Shield (2 tris!)
            var refQuad = CreateNoColliderQuad("Zone_05_NovaRefraction", root.transform, new Vector3(0f, 0.92f, 0f));
            FaceCamera(refQuad.transform, arena.mainCamera);
            refQuad.GetComponent<Renderer>().sharedMaterial = CreateNovaDistortionMaterial("VFXForge_ZoneDistortion_Mat", 0.045f);
            dir.cues.Add(new VfxCueEntry
            {
                cueName = "NovaRefraction",
                targetObject = refQuad,
                delayMs = 280f,
                durationSeconds = 1.85f,
                baseScale = new Vector3(3.2f, 2.2f, 1f),
                nonUniformScaleX = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleY = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f)
            });

            // 6. Rising Arcane Motes / Hell Embers (32 particles max -> 64 tris)
            var motesGo = CreateRisingAuraMotes(root.transform, LoadPoolTex("01_RawCC0/kenney_particles/star_07.png"), 1.65f, 34);
            dir.cues.Add(new VfxCueEntry
            {
                cueName = "RisingMotes",
                targetObject = motesGo,
                delayMs = 200f,
                durationSeconds = 2.35f,
                baseScale = Vector3.one,
                nonUniformScaleX = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleY = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f)
            });

            // 7. Ambient Breathing Point Light
            var ptLight = CreateTransientLight(root.transform, new Vector3(0f, 0.85f, 0f));
            dir.transientLight = ptLight;
            dir.lightColor = style.transientLightColor;
            dir.peakLightIntensity = 11.0f;
            dir.lightRange = 7.5f;
            dir.lightFlickerAmount = style.tempoScale > 1.1f ? 0.22f : 0.08f;
            dir.lightPulseCurve = new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(0.18f, 0.95f),
                new Keyframe(0.50f, 0.78f),
                new Keyframe(0.76f, 0.92f),
                new Keyframe(1f, 0f)
            );

            return root;
        }

        // =========================================================================
        // TYPE 4: PROJECTILE_BEAM BUILDERS (Cast 0..0.35s -> Travel 0.35..0.85s -> Impact 0.85..1.60s)
        // =========================================================================

        private static GameObject BuildOrigUnityLightning(VfxShowcaseArenaRig arena, float duration)
        {
            var root = new GameObject("Orig_NullSoftware_UnityLightning");
            root.transform.position = Vector3.zero;

            var dir = root.AddComponent<VfxDirectorController>();
            dir.lifecycleMode = VfxLifecycleMode.CastTravelImpact;
            dir.castDuration = 0.35f;
            dir.travelDuration = 0.50f;
            dir.impactDuration = 0.75f;
            dir.enableMicroShake = false;

            var boltCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            boltCube.name = "Orig_UnityLightning_Volume";
            UnityEngine.Object.DestroyImmediate(boltCube.GetComponent<Collider>());
            boltCube.transform.SetParent(root.transform, false);

            var origMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/ThirdParty_MIT/UnityLightning/Materials/Lightning.mat");
            var instMat = origMat != null ? new Material(origMat) : new Material(Shader.Find("NullSoftware/URP/Lightning"));
            instMat.name = "Orig_UnityLightning_RuntimeMat";
            boltCube.GetComponent<Renderer>().sharedMaterial = instMat;

            var driver = boltCube.AddComponent<VfxDeterministicLightningDriver>();
            driver.fixedStartWorld = new Vector3(-2.2f, 1.1f, 0f);
            driver.fixedEndWorld = new Vector3(2.2f, 1.1f, 0f);
            driver.boltRadius = 0.014f;
            driver.glowRadius = 0.008f;
            driver.glowIntensity = 1.65f;
            driver.noiseScale = 0.85f;
            driver.noiseAmplitude = 0.32f;
            driver.noiseScrollSpeed = 8.0f;
            driver.staticOriginalMode = true;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "OrigLightningBolt",
                targetObject = boltCube,
                delayMs = 0f,
                durationSeconds = duration,
                baseScale = new Vector3(6.5f, 4.0f, 4.0f),
                nonUniformScaleX = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleY = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f)
            });

            return root;
        }

        private static GameObject BuildVfxForgeProjectile(
            VfxShowcaseArenaRig arena,
            VfxRecipeAsset recipe,
            BoundedStyleProfile style,
            float duration)
        {
            // Default fallback points (overridden dynamically at runtime by VfxForgeRuntime.BindProjectileRay / ApplySpawnContext!)
            Vector3 launchPos = new Vector3(-2.2f, 1.15f, 0f);
            Vector3 targetPos = new Vector3(1.65f, 1.15f, 0f);

            var root = new GameObject($"VFXForge_Projectile_{style.profileId}");
            root.transform.position = Vector3.zero;

            var dir = root.AddComponent<VfxDirectorController>();
            dir.recipe = recipe;
            dir.SyncFromRecipe();
            dir.lifecycleMode = VfxLifecycleMode.CastTravelImpact;
            dir.castDuration = 0.35f;
            dir.travelDuration = 0.50f;
            dir.impactDuration = 0.75f;
            dir.enableMicroShake = true;
            dir.microShakeStartSeconds = 0.85f; // Shake triggers right at Impact!
            dir.microShakeWindowSeconds = 0.16f;
            dir.microShakeAmplitude = 0.05f;
            dir.billboardCamera = arena.mainCamera;

            // Shared spark material so Cast Sparks + Impact Sparks share 1 batch!
            var sparkMat = CreateAdditiveParticleMaterial("VFXForge_ProjSparks_Mat", LoadPoolTex("01_RawCC0/kenney_particles/spark_01.png"));

            // --- PHASE 1: CAST (0.00 ~ 0.35s) dynamically anchored at OriginPoint ---
            var castRing = CreateNoColliderQuad("Proj_01_CastChargeRing", root.transform, launchPos);
            FaceCamera(castRing.transform, arena.mainCamera);
            var castMat = new Material(Shader.Find("VFXForge/URP17/ArchetypeMeshErosion")) { name = "VFXForge_ProjCastRing_Mat" };
            castMat.SetTexture("_MainTex", LoadPoolTex("04_Textures/vfx_mask_magic_ring_1k.png"));
            castMat.SetTexture("_NoiseTex", LoadPoolTex("04_Textures/vfx_noise_voronoi_caustics_1k.png"));
            castMat.SetTexture("_DistortTex", LoadPoolTex("04_Textures/vfx_noise_domain_warp_1k.png"));
            castMat.SetFloat("_WarpStrength", 0.04f);
            castMat.SetFloat("_ErosionSoftness", 0.14f);
            castMat.SetFloat("_FresnelIntensity", 0f);
            castMat.SetFloat("_IntersectionIntensity", 0f);
            castMat.SetFloat("_UseManualTime", 1f);
            castMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            castMat.SetFloat("_DstBlend", (float)BlendMode.One);
            castRing.GetComponent<Renderer>().sharedMaterial = castMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "CastChargeRing",
                targetObject = castRing,
                delayMs = 0f,
                durationSeconds = 0.40f,
                baseScale = new Vector3(1.55f, 1.55f, 1f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 1.25f), new Keyframe(0.70f, 0.55f), new Keyframe(1f, 0.15f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 1.25f), new Keyframe(0.70f, 0.55f), new Keyframe(1f, 0.15f)),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f),
                driveShaderCurves = true,
                erosionCurve = new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.45f, 0.08f), new Keyframe(1f, 0.70f)),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.55f, 1.35f), new Keyframe(1f, 0f)),
                anchorPolicy = VfxAnchorPolicy.OriginWorldUp,
                bindToSpawnOrigin = true,
                keepBillboardFacingCamera = true
            });

            var castSparks = CreateConvergingChargeSparks(root.transform, launchPos, sparkMat, 26);
            dir.cues.Add(new VfxCueEntry
            {
                cueName = "CastChargeSparks",
                targetObject = castSparks,
                delayMs = 0f,
                durationSeconds = 0.36f,
                baseScale = Vector3.one,
                nonUniformScaleX = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleY = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f),
                anchorPolicy = VfxAnchorPolicy.OriginWorldUp,
                bindToSpawnOrigin = true
            });

            // --- PHASE 2: TRAVEL (0.35 ~ 0.85s) dynamically aligned along OriginPoint -> HitPoint ---
            // Local +Z points strictly along 3D travel axis (works on horizontal wall, 45deg ramp, and downward ground shots!)
            var boltCoreGo = new GameObject("Proj_02_BoltCoreRoot");
            boltCoreGo.transform.SetParent(root.transform, false);
            boltCoreGo.transform.localPosition = launchPos;

            var sheathGo = CreatePoolMeshObject("Proj_02a_EnergySheath", "03_Meshes/vfx_mesh_beam_cylinder.obj", boltCoreGo.transform, new Vector3(0f, 0f, -0.48f));
            sheathGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            sheathGo.transform.localScale = new Vector3(0.28f, 0.24f, 0.28f); // sleek 0.96m energy sheath trailing along -Z
            var coreMat = new Material(Shader.Find("VFXForge/URP17/ArchetypeMeshErosion")) { name = "VFXForge_ProjCore_Mat" };
            coreMat.SetTexture("_MainTex", LoadPoolTex("04_Textures/vfx_noise_voronoi_caustics_1k.png"));
            coreMat.SetTexture("_NoiseTex", LoadPoolTex("04_Textures/vfx_noise_perlin_fbm_1k.png"));
            coreMat.SetTexture("_DistortTex", LoadPoolTex("04_Textures/vfx_noise_domain_warp_1k.png"));
            coreMat.SetVector("_UVTilingOffset", new Vector4(2.2f, 1.4f, 0f, 0f));
            coreMat.SetVector("_NoiseScroll", new Vector4(2.0f, 3.0f, 0f, -5.0f));
            coreMat.SetFloat("_WarpStrength", 0.09f);
            coreMat.SetFloat("_ErosionProgress", 0.24f);
            coreMat.SetFloat("_ErosionSoftness", 0.22f);
            coreMat.SetFloat("_FresnelPower", 1.8f);
            coreMat.SetFloat("_FresnelIntensity", 1.6f);
            coreMat.SetFloat("_FresnelUnmasked", 0.0f);
            coreMat.SetFloat("_IntersectionIntensity", 0f);
            coreMat.SetFloat("_UseManualTime", 1f);
            coreMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            coreMat.SetFloat("_DstBlend", (float)BlendMode.One);
            sheathGo.GetComponent<Renderer>().sharedMaterial = coreMat;

            // Bright radiant orb head at projectile nose (shares flare material with Impact flash!)
            var flareMat = new Material(Shader.Find("VFXForge/URP17/ArchetypeMeshErosion")) { name = "VFXForge_ProjOrbFlare_Mat" };
            flareMat.SetTexture("_MainTex", LoadPoolTex("01_RawCC0/kenney_particles/flare_01.png"));
            flareMat.SetTexture("_NoiseTex", LoadPoolTex("04_Textures/vfx_noise_perlin_fbm_1k.png"));
            flareMat.SetTexture("_DistortTex", LoadPoolTex("04_Textures/vfx_noise_domain_warp_1k.png"));
            flareMat.SetFloat("_UseMainAlphaOnly", 1f);
            flareMat.SetFloat("_WarpStrength", 0.02f);
            flareMat.SetFloat("_ErosionProgress", 0.02f);
            flareMat.SetFloat("_ErosionSoftness", 0.20f);
            flareMat.SetFloat("_FresnelIntensity", 0f);
            flareMat.SetFloat("_IntersectionIntensity", 0f);
            flareMat.SetFloat("_UseManualTime", 1f);
            flareMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            flareMat.SetFloat("_DstBlend", (float)BlendMode.One);

            var headOrb = CreateNoColliderQuad("Proj_02b_OrbHeadFlare", boltCoreGo.transform, new Vector3(0f, 0f, 0.05f));
            headOrb.transform.localScale = new Vector3(1.15f, 1.15f, 1f);
            headOrb.GetComponent<Renderer>().sharedMaterial = flareMat;
            var headBillboard = headOrb.AddComponent<VfxBillboardFacingDriver>();
            headBillboard.targetCamera = arena.mainCamera;

            var travelPosCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.18f, 0.14f), new Keyframe(1f, 1f));
            dir.cues.Add(new VfxCueEntry
            {
                cueName = "TravelBoltCore",
                targetObject = boltCoreGo,
                delayMs = 340f,
                durationSeconds = 0.52f,
                baseScale = Vector3.one,
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.18f, 1.0f), new Keyframe(1f, 1.08f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.18f, 1.0f), new Keyframe(1f, 1.08f)),
                nonUniformScaleZ = new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.18f, 1.0f), new Keyframe(1f, 1.08f)),
                animateLocalPosition = true,
                startLocalPosition = launchPos,
                endLocalPosition = targetPos,
                positionCurve = travelPosCurve,
                driveShaderCurves = true,
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0.85f), new Keyframe(0.15f, 1.40f), new Keyframe(0.92f, 1.40f), new Keyframe(1f, 0f)),
                anchorPolicy = VfxAnchorPolicy.TravelAxisAligned,
                alignRotationToTravelAxis = true
            });

            // Deterministic High-Contrast Ribbon Trail following bolt (ISpawnContextReceiver auto-binds Origin -> HitPoint)
            var trailGo = new GameObject("Proj_03_DeterministicRibbonTrail");
            trailGo.transform.SetParent(root.transform, false);
            var lr = trailGo.AddComponent<LineRenderer>();
            lr.textureMode = LineTextureMode.Stretch;
            lr.alignment = LineAlignment.View;
            lr.numCapVertices = 4;
            var trailMat = new Material(Shader.Find("VFXForge/URP17/ArchetypeMeshErosion")) { name = "VFXForge_ProjTrail_Mat" };
            trailMat.SetTexture("_MainTex", LoadPoolTex("04_Textures/vfx_mask_slash_streak_1k.png"));
            trailMat.SetTexture("_NoiseTex", LoadPoolTex("04_Textures/vfx_noise_perlin_fbm_1k.png"));
            trailMat.SetTexture("_DistortTex", LoadPoolTex("04_Textures/vfx_noise_domain_warp_1k.png"));
            trailMat.SetVector("_NoiseScroll", new Vector4(3.0f, 1.0f, -4.0f, 0f));
            trailMat.SetFloat("_WarpStrength", 0.05f);
            trailMat.SetFloat("_ErosionProgress", 0.05f);
            trailMat.SetFloat("_ErosionSoftness", 0.14f);
            trailMat.SetFloat("_FresnelIntensity", 0f);
            trailMat.SetFloat("_IntersectionIntensity", 0f);
            trailMat.SetFloat("_UseManualTime", 1f);
            trailMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            trailMat.SetFloat("_DstBlend", (float)BlendMode.One);
            lr.sharedMaterial = trailMat;

            var trailDriver = trailGo.AddComponent<VfxDeterministicTrailDriver>();
            trailDriver.startWorldPos = launchPos;
            trailDriver.endWorldPos = targetPos;
            trailDriver.trailLengthMeters = 2.45f;
            trailDriver.headWidth = 0.48f;
            trailDriver.tailWidth = 0.03f;
            trailDriver.waveAmplitude = 0.07f;
            trailDriver.travelCurve = travelPosCurve;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "TravelRibbonTrail",
                targetObject = trailGo,
                delayMs = 350f,
                durationSeconds = 0.56f,
                baseScale = Vector3.one,
                driveShaderCurves = true,
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0.9f), new Keyframe(0.75f, 1.25f), new Keyframe(1f, 0f))
            });

            // Dynamic Jumping Branching Lightning Arcs (4x1 plasma strip on 2 crossed quads = 4 tris, full 3D flight alignment!)
            var arcRoot = new GameObject("Proj_04_DynamicLightningArcs");
            arcRoot.transform.SetParent(root.transform, false);
            var arcMat = new Material(Shader.Find("VFXForge/URP17/ArchetypeMeshErosion")) { name = "VFXForge_ProjArcStrip_Mat" };
            arcMat.SetTexture("_MainTex", LoadPoolTex("04_Textures/archetypes/vfx_lightning_strip_4x1_1k.png"));
            arcMat.SetTexture("_NoiseTex", LoadPoolTex("04_Textures/vfx_noise_perlin_fbm_1k.png"));
            arcMat.SetTexture("_DistortTex", LoadPoolTex("04_Textures/vfx_noise_domain_warp_1k.png"));
            arcMat.SetFloat("_WarpStrength", 0.025f);
            arcMat.SetFloat("_ErosionProgress", 0.04f);
            arcMat.SetFloat("_ErosionSoftness", 0.12f);
            arcMat.SetFloat("_FresnelIntensity", 0f);
            arcMat.SetFloat("_IntersectionIntensity", 0f);
            arcMat.SetFloat("_UseManualTime", 1f);
            arcMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            arcMat.SetFloat("_DstBlend", (float)BlendMode.One);

            var arcQuadH = CreateNoColliderQuad("ArcQuad_Horizontal", arcRoot.transform, Vector3.zero);
            arcQuadH.transform.localRotation = Quaternion.Euler(75f, 0f, 0f);
            arcQuadH.GetComponent<Renderer>().sharedMaterial = arcMat;

            var arcQuadV = CreateNoColliderQuad("ArcQuad_Vertical", arcRoot.transform, Vector3.zero);
            arcQuadV.transform.localRotation = Quaternion.Euler(15f, 0f, 0f);
            arcQuadV.GetComponent<Renderer>().sharedMaterial = arcMat;

            var stripArcDriver = arcRoot.AddComponent<VfxDeterministicStripArcDriver>();
            stripArcDriver.fixedStartWorld = launchPos;
            stripArcDriver.dynamicEndTarget = boltCoreGo.transform;
            stripArcDriver.maxArcSpan = 2.9f;
            stripArcDriver.stripWidth = 0.85f;
            stripArcDriver.flipFps = 20f;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "DynamicLightningArc",
                targetObject = arcRoot,
                delayMs = 360f,
                durationSeconds = 0.54f,
                baseScale = Vector3.one,
                nonUniformScaleX = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleY = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f)
            });

            // --- PHASE 3: DYNAMIC SURFACE IMPACT (0.85 ~ 1.60s) ---
            // Zero hardcoded floor coordinates! All impact sub-modules adapt dynamically to (HitPoint, HitNormal, IncomingDir).

            // 3A. ImpactNormalBurst: Core Impact Flash blooming slightly outward along HitNormal (radial flash -> CameraFacingWorldUp)
            var impactFlashQuad = CreateNoColliderQuad("Proj_05a_ImpactFlash", root.transform, targetPos);
            FaceCamera(impactFlashQuad.transform, arena.mainCamera);
            impactFlashQuad.GetComponent<Renderer>().sharedMaterial = flareMat;
            var flashBurstDriver = impactFlashQuad.AddComponent<VfxDeterministicNormalBurstDriver>();
            flashBurstDriver.billboardMode = VfxBillboardMode.CameraFacingWorldUp;
            flashBurstDriver.baseNormalOffset = 0.16f;
            flashBurstDriver.outwardDriftMeters = 0.10f;
            flashBurstDriver.thermalUpdraftMeters = 0.02f;
            flashBurstDriver.faceCamera = true;
            flashBurstDriver.targetCamera = arena.mainCamera;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "ImpactFlashBurst",
                targetObject = impactFlashQuad,
                delayMs = 850f,
                durationSeconds = 0.24f,
                baseScale = new Vector3(2.8f, 2.8f, 1f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.25f, 1.25f), new Keyframe(1f, 0.45f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.25f, 1.25f), new Keyframe(1f, 0.45f)),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f),
                driveShaderCurves = true,
                opacityCurve = new AnimationCurve(new Keyframe(0f, 1.45f), new Keyframe(0.30f, 1.20f), new Keyframe(1f, 0f)),
                anchorPolicy = VfxAnchorPolicy.ImpactNormalBurst,
                billboardMode = VfxBillboardMode.CameraFacingWorldUp,
                normalOffset = 0.16f,
                impactBurstDriftMeters = 0.10f,
                impactUpdraftMeters = 0.02f,
                keepBillboardFacingCamera = true
            });

            // 3B. ImpactNormalBurst (Phase 2C-2 NormalAxisLocked):
            // Cylindrical billboard locks local +Y 100% onto HitNormal and pins flipbookOriginUvY (0.21f measured on embergen_gasoline_exp)
            // directly onto the scorch crater center so plumes blast horizontally (-X) off walls, 45deg off ramps, and +Y off ground!
            var impactSmokeQuad = CreateNoColliderQuad("Proj_05_Impact6WayBurst", root.transform, targetPos);
            FaceCamera(impactSmokeQuad.transform, arena.mainCamera);
            var impact6WayMat = CreateEmberGen6WayMaterial("VFXForge_ProjImpact6Way_Mat", "embergen_gasoline_exp", 0.041f);
            impact6WayMat.SetFloat("_SoftParticleFade", 0.16f); // Tight soft fade keeps smoke root anchored flush inside the wall/slope crater
            impactSmokeQuad.GetComponent<Renderer>().sharedMaterial = impact6WayMat;
            var smokeBurstDriver = impactSmokeQuad.AddComponent<VfxDeterministicNormalBurstDriver>();
            smokeBurstDriver.billboardMode = VfxBillboardMode.NormalAxisLocked;
            smokeBurstDriver.flipbookOriginUvY = 0.21f; // Measured embergen_gasoline_exp root v10=0.197, F00 cy=0.268, erupting strictly along +UV.y
            smokeBurstDriver.normalPivotBias = 0.04f;
            smokeBurstDriver.outwardDriftMeters = 0.16f;
            smokeBurstDriver.lateThermalUpdraft = 0.14f;
            smokeBurstDriver.faceCamera = true;
            smokeBurstDriver.targetCamera = arena.mainCamera;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "Impact6WayBurst",
                targetObject = impactSmokeQuad,
                delayMs = 850f,
                durationSeconds = 0.74f,
                baseScale = new Vector3(2.50f, 3.05f, 1f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.50f), new Keyframe(0.22f, 0.96f), new Keyframe(1f, 1.15f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.50f), new Keyframe(0.22f, 0.96f), new Keyframe(1f, 1.15f)),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f),
                driveFlipbookProgress = true,
                flipbookProgressCurve = new AnimationCurve(new Keyframe(0f, 0.02f), new Keyframe(0.35f, 0.45f), new Keyframe(1f, 0.99f)),
                driveShaderCurves = true,
                heatDecayCurve = new AnimationCurve(new Keyframe(0f, 1.25f), new Keyframe(0.35f, 0.75f), new Keyframe(0.75f, 0.18f), new Keyframe(1f, 0f)),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 1.2f), new Keyframe(0.65f, 1.05f), new Keyframe(1f, 0f)),
                anchorPolicy = VfxAnchorPolicy.ImpactNormalBurst,
                billboardMode = VfxBillboardMode.NormalAxisLocked,
                flipbookOriginUvY = 0.21f,
                normalPivotBias = 0.04f,
                lateThermalUpdraft = 0.14f,
                normalOffset = 0.04f,
                impactBurstDriftMeters = 0.16f,
                impactUpdraftMeters = 0.14f,
                keepBillboardFacingCamera = true
            });

            // 3B+. ImpactSurfaceAligned: High-contrast surface-hugging shockwave ring sweeping radially across wall/slope/ground crater!
            // Reuses castMat (0 extra VRAM, activates at 865ms after TravelBoltCore finishes -> peak batches remain <= 7/8!)
            var impactRingQuad = CreateNoColliderQuad("Proj_05b_ImpactSurfaceShockwave", root.transform, targetPos);
            impactRingQuad.GetComponent<Renderer>().sharedMaterial = castMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "ImpactSurfaceShockwave",
                targetObject = impactRingQuad,
                delayMs = 865f,
                durationSeconds = 0.28f,
                baseScale = new Vector3(2.65f, 2.65f, 1f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.22f), new Keyframe(0.45f, 0.88f), new Keyframe(1f, 1.20f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.22f), new Keyframe(0.45f, 0.88f), new Keyframe(1f, 1.20f)),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f),
                driveShaderCurves = true,
                erosionCurve = new AnimationCurve(new Keyframe(0f, 0.05f), new Keyframe(0.55f, 0.22f), new Keyframe(1f, 0.78f)),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 1.45f), new Keyframe(0.35f, 1.05f), new Keyframe(1f, 0f)),
                anchorPolicy = VfxAnchorPolicy.ImpactSurfaceAligned,
                normalOffset = 0.045f,
                alignQuadNormalToSurface = true
            });

            // 3C. ImpactReflectHemisphere: Sparks bouncing outward along normalize(HitNormal * 0.72 + Reflect * 0.28)
            var impactSparks = CreateSparkParticlesWithMaterial("Proj_06_ImpactSparks", root.transform, targetPos,
                sparkMat, 48, 4.2f, 8.2f, 0.45f, 0.72f, 0.13f);
            var sparksDriver = impactSparks.AddComponent<VfxDeterministicImpactSparksDriver>();
            sparksDriver.normalOffset = 0.08f;
            sparksDriver.coneAngleDegrees = 56f;
            sparksDriver.emitterRadius = 0.14f;
            sparksDriver.enableSurfaceBouncePlane = true;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "ImpactSparks",
                targetObject = impactSparks,
                delayMs = 850f,
                durationSeconds = 0.74f,
                baseScale = Vector3.one,
                nonUniformScaleX = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleY = AnimationCurve.Constant(0f, 1f, 1f),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f),
                anchorPolicy = VfxAnchorPolicy.ImpactReflectHemisphere,
                normalOffset = 0.08f
            });

            // 3D. ImpactSurfaceAligned: Surface-hugging Scorch Crater Decal (vertical wall / 45deg ramp / flat ground!)
            var scorchQuad = CreateNoColliderQuad("Proj_07_ImpactSurfaceScorch", root.transform, targetPos);
            var scorchMat = new Material(Shader.Find("VFXForge/URP17/GroundCraterDecal")) { name = "VFXForge_ProjScorch_Mat" };
            scorchMat.SetTexture("_BaseMap", LoadPoolTex("05_Decals/vfx_decal_crater_albedo_alpha_2k.png"));
            scorchMat.SetTexture("_EmissiveMap", LoadPoolTex("05_Decals/vfx_decal_crater_emissive_2k.png"));
            scorchMat.SetTexture("_NormalMap", LoadPoolTex("05_Decals/vfx_decal_crater_normal_2k.png"));
            scorchMat.SetFloat("_NormalStrength", 1.15f);
            scorchMat.SetFloat("_EmissionIntensity", 2.85f);
            scorchMat.SetFloat("_RadialFade", 0.88f);
            scorchMat.SetFloat("_Cull", 2f); // Cull Back -> exterior face strictly aligned with HitNormal!
            scorchQuad.GetComponent<Renderer>().sharedMaterial = scorchMat;

            dir.cues.Add(new VfxCueEntry
            {
                cueName = "ImpactSurfaceScorch",
                targetObject = scorchQuad,
                delayMs = 845f,
                durationSeconds = 0.75f,
                baseScale = new Vector3(2.15f, 2.15f, 1f),
                nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(0.14f, 1.0f), new Keyframe(1f, 1.0f)),
                nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(0.14f, 1.0f), new Keyframe(1f, 1.0f)),
                nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f),
                driveShaderCurves = true,
                heatDecayCurve = new AnimationCurve(new Keyframe(0f, 1.35f), new Keyframe(0.35f, 0.95f), new Keyframe(0.75f, 0.45f), new Keyframe(1f, 0.16f)),
                opacityCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.06f, 0.98f), new Keyframe(0.80f, 0.92f), new Keyframe(1f, 0.28f)),
                anchorPolicy = VfxAnchorPolicy.ImpactSurfaceAligned,
                normalOffset = 0.025f,
                alignQuadNormalToSurface = true
            });

            // Transient Light following Cast -> Travel -> Impact (+0.40m along HitNormal so exterior wall/slope face lights up!)
            var lightAnchor = new GameObject("Proj_LightFollowAnchor");
            lightAnchor.transform.SetParent(root.transform, false);
            dir.cues.Add(new VfxCueEntry
            {
                cueName = "ProjLightTrack",
                targetObject = lightAnchor,
                delayMs = 0f,
                durationSeconds = duration,
                baseScale = Vector3.one,
                animateLocalPosition = true,
                startLocalPosition = launchPos,
                endLocalPosition = targetPos,
                positionCurve = new AnimationCurve(
                    new Keyframe(0f, 0f),
                    new Keyframe(0.22f, 0f),      // Cast holds at launch
                    new Keyframe(0.53f, 1f),      // Travel reaches HitPoint + HitNormal * 0.40m at 0.85s
                    new Keyframe(1f, 1f)          // Impact holds in front of struck surface
                ),
                anchorPolicy = VfxAnchorPolicy.TravelAxisAligned,
                normalOffset = 0.40f
            });

            var ptLight = CreateTransientLight(root.transform, launchPos);
            dir.transientLight = ptLight;
            dir.lightFollowTarget = lightAnchor.transform;
            dir.lightColor = style.transientLightColor;
            dir.peakLightIntensity = 18.0f;
            dir.lightRange = 9.0f;
            dir.lightPulseCurve = new AnimationCurve(
                new Keyframe(0f, 0.15f),
                new Keyframe(0.20f, 0.55f),  // Cast charge peak
                new Keyframe(0.45f, 0.42f),  // Travel flight glow
                new Keyframe(0.55f, 1.00f),  // Impact flash peak!
                new Keyframe(0.75f, 0.36f),
                new Keyframe(1f, 0f)
            );

            return root;
        }

        // =========================================================================
        // STYLE PROFILES & RECIPES (LAYER 2 + LAYER 3 PERSISTENT ASSETS)
        // =========================================================================

        private static Dictionary<string, BoundedStyleProfile> BuildAllStyleProfiles()
        {
            var dict = new Dictionary<string, BoundedStyleProfile>();

            dict["hellfire"] = SaveOrUpdateStyleProfile("Style_DarkARPG_Hellfire", p =>
            {
                p.profileId = "dark_arpg_hellfire";
                p.displayName = "Dark ARPG - D4 Hellfire";
                p.styleFamily = VfxStyleFamily.DarkARPG_Realistic;
                p.primaryHdrColor = new Color(1.45f, 0.72f, 0.24f, 1f);
                p.secondaryHdrColor = new Color(0.95f, 0.16f, 0.04f, 1f);
                p.coreHotHdrColor = new Color(2.5f, 1.85f, 0.95f, 1f);
                p.smokeAlbedoTint = new Color(0.40f, 0.36f, 0.37f, 1f);
                p.smokeShadowTint = new Color(0.06f, 0.055f, 0.068f, 1f);
                p.decalAlbedoTint = new Color(0.42f, 0.34f, 0.29f, 1f);
                p.transientLightColor = new Color(1.0f, 0.52f, 0.16f, 1f);
                p.particleAccentColor = new Color(1.0f, 0.58f, 0.18f, 1f);
                p.forceTempRampOn6Way = false;
                p.heatEmissionIntensity = 1.68f;
                p.lightingResponse = 1.55f;
                p.erosionSoftness = 0.14f;
                p.distortionStrength = 0.10f;
                p.tempoScale = 1.0f;
                p.emissiveGradient = MakeGradient(
                    new Color(0.35f, 0.05f, 0.02f),
                    new Color(1.4f, 0.38f, 0.06f),
                    new Color(2.2f, 1.05f, 0.25f),
                    new Color(2.8f, 2.25f, 1.35f));
            });

            dict["frost_arcane"] = SaveOrUpdateStyleProfile("Style_DarkARPG_FrostArcane", p =>
            {
                p.profileId = "dark_arpg_frost_arcane";
                p.displayName = "Dark ARPG - Frost Arcane";
                p.styleFamily = VfxStyleFamily.DarkARPG_Realistic;
                p.primaryHdrColor = new Color(0.48f, 1.55f, 2.55f, 1f);
                p.secondaryHdrColor = new Color(0.10f, 0.38f, 1.25f, 1f);
                p.coreHotHdrColor = new Color(2.2f, 2.75f, 3.2f, 1f);
                p.smokeAlbedoTint = new Color(0.20f, 0.32f, 0.48f, 1f);
                p.smokeShadowTint = new Color(0.03f, 0.07f, 0.15f, 1f);
                p.decalAlbedoTint = new Color(0.24f, 0.34f, 0.48f, 1f);
                p.transientLightColor = new Color(0.32f, 0.78f, 1.0f, 1f);
                p.particleAccentColor = new Color(0.48f, 0.90f, 1.0f, 1f);
                p.forceTempRampOn6Way = true;
                p.heatEmissionIntensity = 2.05f;
                p.lightingResponse = 1.40f;
                p.erosionSoftness = 0.12f;
                p.distortionStrength = 0.08f;
                p.tempoScale = 1.0f;
                p.emissiveGradient = MakeGradient(
                    new Color(0.05f, 0.16f, 0.48f),
                    new Color(0.18f, 0.72f, 1.65f),
                    new Color(0.65f, 1.55f, 2.45f),
                    new Color(2.05f, 2.55f, 3.05f));
            });

            dict["crimson_slash"] = SaveOrUpdateStyleProfile("Style_DarkARPG_CrimsonSlash", p =>
            {
                p.profileId = "dark_arpg_crimson_slash";
                p.displayName = "Dark ARPG - Crimson Heavy Flame";
                p.styleFamily = VfxStyleFamily.DarkARPG_Realistic;
                p.primaryHdrColor = new Color(2.65f, 0.58f, 0.12f, 1f);
                p.secondaryHdrColor = new Color(0.75f, 0.08f, 0.04f, 1f);
                p.coreHotHdrColor = new Color(3.3f, 2.35f, 1.45f, 1f);
                p.transientLightColor = new Color(1.0f, 0.40f, 0.12f, 1f);
                p.particleAccentColor = new Color(1.0f, 0.56f, 0.16f, 1f);
                p.heatEmissionIntensity = 2.2f;
                p.erosionSoftness = 0.10f;
                p.distortionStrength = 0.075f;
                p.tempoScale = 1.0f;
            });

            dict["storm_slash"] = SaveOrUpdateStyleProfile("Style_DarkARPG_StormSlash", p =>
            {
                p.profileId = "dark_arpg_storm_slash";
                p.displayName = "Dark ARPG - Storm Lightning Cleave";
                p.styleFamily = VfxStyleFamily.DarkARPG_Realistic;
                p.primaryHdrColor = new Color(0.45f, 1.40f, 2.85f, 1f);
                p.secondaryHdrColor = new Color(0.48f, 0.18f, 1.45f, 1f);
                p.coreHotHdrColor = new Color(2.6f, 3.0f, 3.5f, 1f);
                p.transientLightColor = new Color(0.45f, 0.78f, 1.0f, 1f);
                p.particleAccentColor = new Color(0.55f, 0.88f, 1.0f, 1f);
                p.heatEmissionIntensity = 2.4f;
                p.erosionSoftness = 0.08f;
                p.distortionStrength = 0.055f;
                p.tempoScale = 1.08f;
            });

            dict["arcane_ward"] = SaveOrUpdateStyleProfile("Style_DarkARPG_ArcaneWard", p =>
            {
                p.profileId = "dark_arpg_arcane_ward";
                p.displayName = "Dark ARPG - Arcane Ward Shield";
                p.styleFamily = VfxStyleFamily.DarkARPG_Realistic;
                p.primaryHdrColor = new Color(0.35f, 1.48f, 2.55f, 1f);
                p.secondaryHdrColor = new Color(0.52f, 0.32f, 1.95f, 1f);
                p.coreHotHdrColor = new Color(1.9f, 2.6f, 3.2f, 1f);
                p.transientLightColor = new Color(0.35f, 0.74f, 1.0f, 1f);
                p.particleAccentColor = new Color(0.52f, 0.90f, 1.0f, 1f);
                p.heatEmissionIntensity = 2.0f;
                p.erosionSoftness = 0.11f;
                p.distortionStrength = 0.025f;
                p.tempoScale = 1.0f;
            });

            dict["hell_curse"] = SaveOrUpdateStyleProfile("Style_DarkARPG_HellCurse", p =>
            {
                p.profileId = "dark_arpg_hell_curse";
                p.displayName = "Dark ARPG - Blood Hell Curse";
                p.styleFamily = VfxStyleFamily.DarkARPG_Realistic;
                p.primaryHdrColor = new Color(2.35f, 0.45f, 0.12f, 1f);
                p.secondaryHdrColor = new Color(1.45f, 0.10f, 0.08f, 1f);
                p.coreHotHdrColor = new Color(2.9f, 1.75f, 0.55f, 1f);
                p.transientLightColor = new Color(1.0f, 0.24f, 0.08f, 1f);
                p.particleAccentColor = new Color(1.0f, 0.36f, 0.12f, 1f);
                p.heatEmissionIntensity = 2.2f;
                p.erosionSoftness = 0.11f;
                p.distortionStrength = 0.03f;
                p.tempoScale = 1.28f;
            });

            dict["storm_bolt"] = SaveOrUpdateStyleProfile("Style_DarkARPG_StormBolt", p =>
            {
                p.profileId = "dark_arpg_storm_bolt";
                p.displayName = "Dark ARPG - Storm Lightning Bolt";
                p.styleFamily = VfxStyleFamily.DarkARPG_Realistic;
                p.primaryHdrColor = new Color(0.45f, 1.55f, 2.95f, 1f);
                p.secondaryHdrColor = new Color(0.38f, 0.22f, 1.55f, 1f);
                p.coreHotHdrColor = new Color(2.5f, 3.05f, 3.55f, 1f);
                p.smokeAlbedoTint = new Color(0.24f, 0.32f, 0.44f, 1f);
                p.smokeShadowTint = new Color(0.04f, 0.07f, 0.14f, 1f);
                p.decalAlbedoTint = new Color(0.24f, 0.28f, 0.38f, 1f);
                p.transientLightColor = new Color(0.40f, 0.78f, 1.0f, 1f);
                p.particleAccentColor = new Color(0.58f, 0.90f, 1.0f, 1f);
                p.forceTempRampOn6Way = true;
                p.heatEmissionIntensity = 2.1f;
                p.lightingResponse = 1.35f;
                p.erosionSoftness = 0.12f;
                p.distortionStrength = 0.06f;
                p.tempoScale = 1.0f;
                p.emissiveGradient = MakeGradient(
                    new Color(0.08f, 0.18f, 0.55f),
                    new Color(0.28f, 0.85f, 1.95f),
                    new Color(0.85f, 1.75f, 2.75f),
                    new Color(2.2f, 2.7f, 3.2f));
            });

            dict["hellfire_orb"] = SaveOrUpdateStyleProfile("Style_DarkARPG_HellfireOrb", p =>
            {
                p.profileId = "dark_arpg_hellfire_orb";
                p.displayName = "Dark ARPG - Hellfire Orb Projectile";
                p.styleFamily = VfxStyleFamily.DarkARPG_Realistic;
                p.primaryHdrColor = new Color(2.40f, 0.78f, 0.18f, 1f);
                p.secondaryHdrColor = new Color(1.15f, 0.16f, 0.04f, 1f);
                p.coreHotHdrColor = new Color(3.2f, 2.3f, 1.15f, 1f);
                p.smokeAlbedoTint = new Color(0.32f, 0.27f, 0.26f, 1f);
                p.smokeShadowTint = new Color(0.05f, 0.04f, 0.05f, 1f);
                p.decalAlbedoTint = new Color(0.38f, 0.28f, 0.24f, 1f);
                p.transientLightColor = new Color(1.0f, 0.48f, 0.14f, 1f);
                p.particleAccentColor = new Color(1.0f, 0.58f, 0.16f, 1f);
                p.forceTempRampOn6Way = false;
                p.heatEmissionIntensity = 1.85f;
                p.lightingResponse = 1.35f;
                p.erosionSoftness = 0.12f;
                p.distortionStrength = 0.065f;
                p.tempoScale = 1.0f;
                p.emissiveGradient = MakeGradient(
                    new Color(0.45f, 0.06f, 0.02f),
                    new Color(1.55f, 0.42f, 0.08f),
                    new Color(2.35f, 1.15f, 0.28f),
                    new Color(3.0f, 2.35f, 1.35f));
            });

            return dict;
        }

        private static Dictionary<string, VfxRecipeAsset> BuildAllRecipes(Dictionary<string, BoundedStyleProfile> profiles)
        {
            var dict = new Dictionary<string, VfxRecipeAsset>();

            dict["burst"] = SaveOrUpdateRecipe("Recipe_Burst_Impact", r =>
            {
                r.recipeId = "vfxforge_recipe_burst_impact";
                r.displayName = "VFX-Forge Burst Impact (6-Way + Crater + Debris)";
                r.archetype = VfxArchetype.Burst_Impact;
                r.lifecycleMode = VfxLifecycleMode.OneShot;
                r.styleFamily = VfxStyleFamily.DarkARPG_Realistic;
                r.totalOneShotDuration = 1.6f;
                r.defaultStyleProfile = profiles["hellfire"];
                r.modules = new List<VfxSubEffectModule>
                {
                    new VfxSubEffectModule { moduleId = "flash_core", category = VfxModuleCategory.Anticipation_FlashCore, carrier = VfxCarrierType.Mesh_Erosion_Scroll, massRole = VfxMassRole.Accent, styleFamily = VfxStyleFamily.DarkARPG_Realistic, nominalRadius = 1.1f, delaySeconds = 0.0f, durationSeconds = 0.28f },
                    new VfxSubEffectModule { moduleId = "embergen_6way", category = VfxModuleCategory.Fluid_Volume_6Way, carrier = VfxCarrierType.Flipbook_6Way, massRole = VfxMassRole.Primary, styleFamily = VfxStyleFamily.DarkARPG_Realistic, nominalRadius = 1.50f, delaySeconds = 0.03f, durationSeconds = 1.54f },
                    new VfxSubEffectModule { moduleId = "ground_crater", category = VfxModuleCategory.Ground_Decal_Overlay, carrier = VfxCarrierType.Decal_Particle_Swarm, massRole = VfxMassRole.Secondary, styleFamily = VfxStyleFamily.DarkARPG_Realistic, mountSlot = VfxMountSlot.GroundSurface, nominalRadius = 1.725f, delaySeconds = 0.02f, durationSeconds = 1.56f }, // 1.15x PASS
                    new VfxSubEffectModule { moduleId = "shockwave_ring", category = VfxModuleCategory.Mesh_Erosion_Scroll, carrier = VfxCarrierType.Mesh_Erosion_Scroll, massRole = VfxMassRole.Secondary, styleFamily = VfxStyleFamily.DarkARPG_Realistic, mountSlot = VfxMountSlot.GroundSurface, nominalRadius = 1.85f, delaySeconds = 0.02f, durationSeconds = 0.42f },
                    new VfxSubEffectModule { moduleId = "debris_embers", category = VfxModuleCategory.Debris_Embers_Swarm, carrier = VfxCarrierType.Decal_Particle_Swarm, massRole = VfxMassRole.Accent, styleFamily = VfxStyleFamily.DarkARPG_Realistic, nominalRadius = 1.4f, delaySeconds = 0.04f, durationSeconds = 1.45f }
                };
            });

            dict["slash"] = SaveOrUpdateRecipe("Recipe_Slash_Trail", r =>
            {
                r.recipeId = "vfxforge_recipe_slash_trail";
                r.displayName = "VFX-Forge Heavy Weapon Slash Trail";
                r.archetype = VfxArchetype.Slash_Trail;
                r.lifecycleMode = VfxLifecycleMode.OneShot;
                r.styleFamily = VfxStyleFamily.DarkARPG_Realistic;
                r.totalOneShotDuration = 1.0f;
                r.defaultStyleProfile = profiles["crimson_slash"];
                r.modules = new List<VfxSubEffectModule>
                {
                    new VfxSubEffectModule { moduleId = "slash_arc_240", category = VfxModuleCategory.Mesh_Erosion_Scroll, carrier = VfxCarrierType.Mesh_Erosion_Scroll, massRole = VfxMassRole.Primary, styleFamily = VfxStyleFamily.DarkARPG_Realistic, mountSlot = VfxMountSlot.WeaponBlade, nominalRadius = 2.35f, delaySeconds = 0.0f, durationSeconds = 0.80f },
                    new VfxSubEffectModule { moduleId = "slash_accent_180", category = VfxModuleCategory.Ribbon_Trail_Arc, carrier = VfxCarrierType.Mesh_Erosion_Scroll, massRole = VfxMassRole.Secondary, styleFamily = VfxStyleFamily.DarkARPG_Realistic, mountSlot = VfxMountSlot.WeaponBlade, nominalRadius = 2.45f, delaySeconds = 0.02f, durationSeconds = 0.68f },
                    new VfxSubEffectModule { moduleId = "slash_sparks", category = VfxModuleCategory.Debris_Embers_Swarm, carrier = VfxCarrierType.Decal_Particle_Swarm, massRole = VfxMassRole.Accent, styleFamily = VfxStyleFamily.DarkARPG_Realistic, mountSlot = VfxMountSlot.WeaponBlade, nominalRadius = 2.1f, delaySeconds = 0.03f, durationSeconds = 0.88f }
                };
            });

            dict["zone"] = SaveOrUpdateRecipe("Recipe_Zone_Shield_Aura", r =>
            {
                r.recipeId = "vfxforge_recipe_zone_shield_aura";
                r.displayName = "VFX-Forge Summoning Circle + Fresnel Shield";
                r.archetype = VfxArchetype.Zone_Shield_Aura;
                r.lifecycleMode = VfxLifecycleMode.StartLoopEnd;
                r.styleFamily = VfxStyleFamily.DarkARPG_Realistic;
                r.startPhaseDuration = 0.50f;
                r.loopPreviewDuration = 1.50f;
                r.endPhaseDuration = 0.60f;
                r.defaultStyleProfile = profiles["arcane_ward"];
                r.modules = new List<VfxSubEffectModule>
                {
                    new VfxSubEffectModule { moduleId = "shield_dome", category = VfxModuleCategory.Mesh_Erosion_Scroll, carrier = VfxCarrierType.Mesh_Erosion_Scroll, massRole = VfxMassRole.Primary, styleFamily = VfxStyleFamily.DarkARPG_Realistic, mountSlot = VfxMountSlot.CharacterCenter, nominalRadius = 1.75f, participatesInLoop = true, delaySeconds = 0.12f, durationSeconds = 2.46f },
                    new VfxSubEffectModule { moduleId = "magic_circle_3layer", category = VfxModuleCategory.Ground_Decal_Overlay, carrier = VfxCarrierType.Mesh_Erosion_Scroll, massRole = VfxMassRole.Secondary, styleFamily = VfxStyleFamily.DarkARPG_Realistic, mountSlot = VfxMountSlot.GroundSurface, nominalRadius = 2.05f, participatesInLoop = true, delaySeconds = 0.0f, durationSeconds = 2.58f }, // 1.17x PASS
                    new VfxSubEffectModule { moduleId = "rising_motes", category = VfxModuleCategory.Debris_Embers_Swarm, carrier = VfxCarrierType.Decal_Particle_Swarm, massRole = VfxMassRole.Accent, styleFamily = VfxStyleFamily.DarkARPG_Realistic, nominalRadius = 1.65f, participatesInLoop = true, delaySeconds = 0.20f, durationSeconds = 2.35f }
                };
            });

            dict["projectile"] = SaveOrUpdateRecipe("Recipe_Projectile_Beam", r =>
            {
                r.recipeId = "vfxforge_recipe_projectile_beam";
                r.displayName = "VFX-Forge 3-Stage Cast/Travel/Impact Projectile";
                r.archetype = VfxArchetype.Projectile_Beam;
                r.lifecycleMode = VfxLifecycleMode.CastTravelImpact;
                r.styleFamily = VfxStyleFamily.DarkARPG_Realistic;
                r.castPhaseDuration = 0.35f;
                r.travelPhaseDuration = 0.50f;
                r.impactPhaseDuration = 0.75f;
                r.defaultStyleProfile = profiles["storm_bolt"];
                r.modules = new List<VfxSubEffectModule>
                {
                    new VfxSubEffectModule { moduleId = "cast_charge", category = VfxModuleCategory.Anticipation_FlashCore, carrier = VfxCarrierType.Mesh_Erosion_Scroll, massRole = VfxMassRole.Accent, styleFamily = VfxStyleFamily.DarkARPG_Realistic, mountSlot = VfxMountSlot.MuzzlePoint, anchorPolicy = VfxAnchorPolicy.OriginWorldUp, normalOffset = 0f, nominalRadius = 0.78f, delaySeconds = 0.0f, durationSeconds = 0.40f },
                    new VfxSubEffectModule { moduleId = "travel_bolt_core", category = VfxModuleCategory.Ribbon_Trail_Arc, carrier = VfxCarrierType.Ribbon_Beam_Trail, massRole = VfxMassRole.Primary, styleFamily = VfxStyleFamily.DarkARPG_Realistic, mountSlot = VfxMountSlot.ProjectileBody, anchorPolicy = VfxAnchorPolicy.TravelAxisAligned, normalOffset = 0f, nominalRadius = 1.10f, delaySeconds = 0.34f, durationSeconds = 0.56f },
                    new VfxSubEffectModule { moduleId = "impact_burst", category = VfxModuleCategory.Fluid_Volume_6Way, carrier = VfxCarrierType.Flipbook_6Way, massRole = VfxMassRole.Secondary, styleFamily = VfxStyleFamily.DarkARPG_Realistic, mountSlot = VfxMountSlot.ImpactPoint, anchorPolicy = VfxAnchorPolicy.ImpactNormalBurst, billboardMode = VfxBillboardMode.NormalAxisLocked, flipbookOriginUvY = 0.21f, normalPivotBias = 0.04f, lateThermalUpdraft = 0.14f, normalOffset = 0.04f, nominalRadius = 1.32f, triggerOnlyOnImpact = true, delaySeconds = 0.85f, durationSeconds = 0.74f },
                    new VfxSubEffectModule { moduleId = "impact_surface_scorch", category = VfxModuleCategory.Ground_Decal_Overlay, carrier = VfxCarrierType.Decal_Particle_Swarm, massRole = VfxMassRole.Secondary, styleFamily = VfxStyleFamily.DarkARPG_Realistic, mountSlot = VfxMountSlot.ImpactPoint, anchorPolicy = VfxAnchorPolicy.ImpactSurfaceAligned, normalOffset = 0.025f, nominalRadius = 1.08f, triggerOnlyOnImpact = true, delaySeconds = 0.845f, durationSeconds = 0.75f },
                    new VfxSubEffectModule { moduleId = "impact_reflect_sparks", category = VfxModuleCategory.Debris_Embers_Swarm, carrier = VfxCarrierType.Decal_Particle_Swarm, massRole = VfxMassRole.Accent, styleFamily = VfxStyleFamily.DarkARPG_Realistic, mountSlot = VfxMountSlot.ImpactPoint, anchorPolicy = VfxAnchorPolicy.ImpactReflectHemisphere, normalOffset = 0.08f, nominalRadius = 1.15f, triggerOnlyOnImpact = true, delaySeconds = 0.85f, durationSeconds = 0.74f }
                };
            });

            return dict;
        }

        // =========================================================================
        // HELPER FACTORIES (MATERIALS, MESHES, PARTICLES, ARENA PROPS)
        // =========================================================================

        private static Material CreateEmberGen6WayMaterial(string matName, string packName, float mvStrength)
        {
            var shader = Shader.Find("VFXForge/URP17/6WayLitMV");
            var mat = new Material(shader) { name = matName };
            string p = $"02_Flipbooks_6Way/{packName}/{packName}";
            mat.SetTexture("_RLTMap", LoadPoolTex($"{p}_6way_rlt.png"));
            mat.SetTexture("_BBFMap", LoadPoolTex($"{p}_6way_bbf.png"));
            mat.SetTexture("_FireAlphaMap", LoadPoolTex($"{p}_fire_alpha.png"));
            mat.SetTexture("_TempMap", LoadPoolTex($"{p}_temp.png"));
            mat.SetTexture("_MVMap", LoadPoolTex($"{p}_mv.png"));
            mat.SetFloat("_UseFireAlphaMap", 1f);
            mat.SetVector("_FlipbookGrid", new Vector4(8f, 8f, 0f, 0f));
            mat.SetFloat("_MotionVectorStrength", mvStrength);
            mat.SetFloat("_FlipMotionVectorY", 1f);
            mat.SetFloat("_AmbientStrength", 0.82f);
            mat.SetFloat("_LightingResponse", 1.55f);
            mat.SetFloat("_InternalScatter", 0.55f);
            mat.SetFloat("_TempThreshold", 0.08f);
            mat.SetFloat("_TempGamma", 1.35f);
            mat.SetFloat("_SoftParticleFade", 0.42f);
            mat.SetFloat("_EnableSoftParticles", 1f);
            return mat;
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
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.EnableKeyword("_BLENDMODE_ADD");
            return mat;
        }

        private static GameObject CreateBasaltDebrisParticles(Transform parent, Vector3 localPos, int count)
        {
            var go = new GameObject("Burst_05_BasaltDebrisRocks");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 1.5f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.05f, 1.40f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.4f, 6.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.26f);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.gravityModifier = 1.35f;
            main.maxParticles = count;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 52f;
            shape.radius = 0.45f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.separateAxes = true;
            rot.x = new ParticleSystem.MinMaxCurve(-6f, 6f);
            rot.y = new ParticleSystem.MinMaxCurve(-6f, 6f);
            rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);

            var col = ps.collision;
            col.enabled = true;
            col.type = ParticleSystemCollisionType.Planes;
            var groundPlaneGo = new GameObject("DebrisGroundPlane");
            groundPlaneGo.transform.SetParent(parent, false);
            groundPlaneGo.transform.position = new Vector3(0f, 0.08f, 0f);
            col.SetPlane(0, groundPlaneGo.transform);
            col.bounce = 0.32f;
            col.dampen = 0.48f;

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 1f), new Keyframe(0.80f, 1f), new Keyframe(1f, 0f)));

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Mesh;
            var rockMeshes = new[]
            {
                LoadPoolMesh("03_Meshes/debris/vfx_debris_basalt_01.obj"),
                LoadPoolMesh("03_Meshes/debris/vfx_debris_basalt_02.obj"),
                LoadPoolMesh("03_Meshes/debris/vfx_debris_basalt_03.obj"),
                LoadPoolMesh("03_Meshes/debris/vfx_debris_basalt_04.obj")
            };
            psr.SetMeshes(rockMeshes);

            var rockMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "VFXForge_BasaltDebris_Mat" };
            rockMat.SetColor("_BaseColor", new Color(0.22f, 0.20f, 0.19f, 1f));
            rockMat.SetFloat("_Smoothness", 0.18f);
            psr.sharedMaterial = rockMat;

            return go;
        }

        private static GameObject CreateSparkParticles(string name, Transform parent, Vector3 localPos, Texture2D tex,
            int count, float minSpeed, float maxSpeed, float minLife, float maxLife, float size)
        {
            var mat = CreateAdditiveParticleMaterial($"{name}_Mat", tex);
            return CreateSparkParticlesWithMaterial(name, parent, localPos, mat, count, minSpeed, maxSpeed, minLife, maxLife, size);
        }

        private static GameObject CreateSparkParticlesWithMaterial(string name, Transform parent, Vector3 localPos, Material sharedMat,
            int count, float minSpeed, float maxSpeed, float minLife, float maxLife, float size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = maxLife + 0.1f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(minLife, maxLife);
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.65f, size * 1.35f);
            main.gravityModifier = 0.65f;
            main.maxParticles = count;

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.35f;

            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.dampen = 0.14f;

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 1f), new Keyframe(0.70f, 0.65f), new Keyframe(1f, 0f)));

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.lengthScale = 2.6f;
            psr.velocityScale = 0.12f;
            psr.sharedMaterial = sharedMat;

            return go;
        }

        private static GameObject CreateArcSlashSparks(Transform parent, Texture2D tex, int count)
        {
            var go = new GameObject("Slash_04_TangentialSparks");
            go.transform.SetParent(parent, false);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 0.85f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.72f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.gravityModifier = 0.35f;
            main.maxParticles = count;

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(count / 2)), new ParticleSystem.Burst(0.08f, (short)(count - count / 2)) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 2.0f;
            shape.radiusThickness = 0.25f;
            shape.arc = 240f;
            shape.rotation = new Vector3(90f, 0f, 0f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.orbitalY = new ParticleSystem.MinMaxCurve(3.2f);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.lengthScale = 3.2f;
            psr.velocityScale = 0.14f;
            psr.sharedMaterial = CreateAdditiveParticleMaterial("VFXForge_SlashSparks_Mat", tex);
            return go;
        }

        private static GameObject CreateRisingAuraMotes(Transform parent, Texture2D tex, float radius, int maxParticles)
        {
            var go = new GameObject("Zone_06_RisingArcaneMotes");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.12f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 1.85f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.25f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.75f, 1.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.17f);
            main.maxParticles = maxParticles;

            var em = ps.emission;
            em.rateOverTime = 22f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius;
            shape.radiusThickness = 0.35f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.orbitalY = new ParticleSystem.MinMaxCurve(0.85f);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0f), new Keyframe(0.22f, 1f), new Keyframe(0.78f, 0.85f), new Keyframe(1f, 0f)));

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = CreateAdditiveParticleMaterial("VFXForge_ZoneMotes_Mat", tex);
            return go;
        }

        private static GameObject CreateConvergingChargeSparks(Transform parent, Vector3 localPos, Material sharedMat, int count)
        {
            var go = new GameObject("Proj_01b_CastChargeSparks");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 0.32f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.32f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.15f);
            main.maxParticles = count;

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.85f;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.radial = new ParticleSystem.MinMaxCurve(-3.2f); // Pull inward toward charge core!

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.5f, 1.1f), new Keyframe(1f, 0f)));

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.lengthScale = 2.4f;
            psr.sharedMaterial = sharedMat;
            return go;
        }

        private static bool SetupSurfaceImpactArena(
            VfxShowcaseArenaRig arena,
            ArenaLightingMode lightingMode,
            SurfaceImpactScenario scenario,
            out Vector3 originWorld,
            out RaycastHit hitResult,
            out string surfaceLabel)
        {
            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            Texture floorGridTex = arena.floorRenderer != null && arena.floorRenderer.sharedMaterial != null
                ? arena.floorRenderer.sharedMaterial.GetTexture("_BaseMap")
                : null;

            var surfaceMat = new Material(urpLit) { name = "VFXForge_SurfaceTargetStone_Mat" };
            if (floorGridTex != null)
            {
                surfaceMat.SetTexture("_BaseMap", floorGridTex);
                surfaceMat.SetTextureScale("_BaseMap", new Vector2(3f, 3f));
            }
            surfaceMat.SetColor("_BaseColor", lightingMode == ArenaLightingMode.DarkGothicDungeon
                ? new Color(0.38f, 0.40f, 0.47f, 1f)
                : new Color(0.66f, 0.64f, 0.60f, 1f));
            surfaceMat.SetFloat("_Smoothness", 0.24f);

            var plinthMat = new Material(urpLit) { name = "VFXForge_ProjMarker_Mat" };
            plinthMat.SetColor("_BaseColor", lightingMode == ArenaLightingMode.DarkGothicDungeon
                ? new Color(0.30f, 0.32f, 0.38f, 1f)
                : new Color(0.60f, 0.58f, 0.54f, 1f));
            plinthMat.SetFloat("_Smoothness", 0.22f);

            // Boost cool dungeon rim fill slightly so vertical wall & 45deg ramp masonry reads clearly before impact flash
            if (arena.rimLight != null && lightingMode == ArenaLightingMode.DarkGothicDungeon)
            {
                arena.rimLight.intensity = 0.62f;
                arena.rimLight.transform.rotation = Quaternion.Euler(26f, 128f, 0f);
            }

            Vector3 rayDir;
            switch (scenario)
            {
                case SurfaceImpactScenario.RampSlope45:
                {
                    surfaceLabel = "45deg Ramp Slope";
                    originWorld = new Vector3(-2.25f, 1.60f, 0.0f);
                    Vector3 aimPoint = new Vector3(1.25f, 1.05f, 0.0f);
                    rayDir = (aimPoint - originWorld).normalized;

                    // 45-degree sloped stone ramp: local +Y maps to (-0.7071, +0.7071, 0)
                    Vector3 rampNormal = new Vector3(-0.70710678f, 0.70710678f, 0f);
                    const float rampThickness = 0.60f;
                    var ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    ramp.name = "Arena_TargetRampSlope45";
                    ramp.transform.SetParent(arena.transform, false);
                    ramp.transform.position = aimPoint - rampNormal * (rampThickness * 0.5f);
                    ramp.transform.rotation = Quaternion.Euler(0f, 0f, 45f);
                    ramp.transform.localScale = new Vector3(3.60f, rampThickness, 3.20f);
                    ramp.GetComponent<Renderer>().sharedMaterial = surfaceMat;

                    // Solid stone abutment under the high end of the ramp (no collider so ray hits only the ramp face)
                    var support = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    support.name = "Arena_RampSupportBlock";
                    UnityEngine.Object.DestroyImmediate(support.GetComponent<Collider>());
                    support.transform.SetParent(arena.transform, false);
                    support.transform.position = new Vector3(2.45f, 0.85f, 0.0f);
                    support.transform.localScale = new Vector3(1.25f, 1.70f, 3.16f);
                    support.GetComponent<Renderer>().sharedMaterial = plinthMat;

                    // Caster plinth under (-2.25, 1.60, 0)
                    var casterPlinth = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    casterPlinth.name = "Arena_ProjectileCasterPlinth";
                    UnityEngine.Object.DestroyImmediate(casterPlinth.GetComponent<Collider>());
                    casterPlinth.transform.SetParent(arena.transform, false);
                    casterPlinth.transform.position = new Vector3(-2.40f, 0.62f, 0.0f);
                    casterPlinth.transform.localScale = new Vector3(0.46f, 0.62f, 0.46f);
                    casterPlinth.GetComponent<Renderer>().sharedMaterial = plinthMat;

                    // Oblique front-left camera viewing the 45-degree slope face directly
                    arena.mainCamera.transform.position = new Vector3(-4.45f, 3.85f, -6.25f);
                    arena.mainCamera.transform.LookAt(new Vector3(-0.18f, 1.05f, 0.0f), Vector3.up);
                    arena.mainCamera.fieldOfView = 39f;
                    break;
                }

                case SurfaceImpactScenario.FlatGround:
                {
                    surfaceLabel = "Flat Ground (+Y)";
                    originWorld = new Vector3(-2.15f, 2.55f, 0.0f);
                    Vector3 aimPoint = new Vector3(1.20f, 0.0f, 0.0f);
                    rayDir = (aimPoint - originWorld).normalized;

                    // Tall caster pillar for elevated diagonal downward cast
                    var casterPlinth = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    casterPlinth.name = "Arena_ProjectileCasterPillar";
                    UnityEngine.Object.DestroyImmediate(casterPlinth.GetComponent<Collider>());
                    casterPlinth.transform.SetParent(arena.transform, false);
                    casterPlinth.transform.position = new Vector3(-2.35f, 1.02f, 0.0f);
                    casterPlinth.transform.localScale = new Vector3(0.46f, 1.02f, 0.46f);
                    casterPlinth.GetComponent<Renderer>().sharedMaterial = plinthMat;

                    // High oblique camera showing elevated launch -> diagonal dive -> flat ground crater & vertical plume
                    arena.mainCamera.transform.position = new Vector3(-4.25f, 4.15f, -6.15f);
                    arena.mainCamera.transform.LookAt(new Vector3(-0.22f, 0.95f, 0.0f), Vector3.up);
                    arena.mainCamera.fieldOfView = 40f;
                    break;
                }

                default: // SurfaceImpactScenario.VerticalWall
                {
                    surfaceLabel = "Vertical Wall (-X)";
                    originWorld = new Vector3(-2.20f, 1.15f, 0.0f);
                    rayDir = Vector3.right;

                    // Solid vertical masonry wall whose front (-X) face lies strictly at x = +1.65m, y = 0..2.80m
                    var targetWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    targetWall.name = "Arena_TargetVerticalWall";
                    targetWall.transform.SetParent(arena.transform, false);
                    targetWall.transform.position = new Vector3(2.05f, 1.40f, 0.0f);
                    targetWall.transform.localScale = new Vector3(0.80f, 2.80f, 3.20f);
                    targetWall.GetComponent<Renderer>().sharedMaterial = surfaceMat;

                    // Decorative top stone cornice (no collider)
                    var cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    cap.name = "Arena_TargetWallCornice";
                    UnityEngine.Object.DestroyImmediate(cap.GetComponent<Collider>());
                    cap.transform.SetParent(arena.transform, false);
                    cap.transform.position = new Vector3(2.05f, 2.86f, 0.0f);
                    cap.transform.localScale = new Vector3(0.92f, 0.14f, 3.32f);
                    cap.GetComponent<Renderer>().sharedMaterial = plinthMat;

                    // Subtle caster plinth under launch point (-2.2, 1.15, 0)
                    var casterPlinth = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    casterPlinth.name = "Arena_ProjectileCasterPlinth";
                    UnityEngine.Object.DestroyImmediate(casterPlinth.GetComponent<Collider>());
                    casterPlinth.transform.SetParent(arena.transform, false);
                    casterPlinth.transform.position = new Vector3(-2.35f, 0.45f, 0.0f);
                    casterPlinth.transform.localScale = new Vector3(0.45f, 0.45f, 0.45f);
                    casterPlinth.GetComponent<Renderer>().sharedMaterial = plinthMat;

                    // Oblique ~45deg front-left camera so the vertical wall's -X face, wall scorch decal,
                    // outward 6-Way smoke, reflecting sparks, AND completely clean wall-base floor are unmistakable!
                    arena.mainCamera.transform.position = new Vector3(-4.55f, 3.55f, -6.35f);
                    arena.mainCamera.transform.LookAt(new Vector3(-0.12f, 1.15f, 0.0f), Vector3.up);
                    arena.mainCamera.fieldOfView = 39f;
                    break;
                }
            }

            // CRITICAL in EditMode batchmode: sync newly created Collider transforms into PhysX before Raycast!
            Physics.SyncTransforms();
            bool didHit = Physics.Raycast(originWorld, rayDir, out hitResult, 20f);
            if (!didHit)
            {
                Debug.LogError($"[VFXForge Phase2C] Physics.Raycast missed target surface in scenario '{scenario}' from {originWorld} dir {rayDir}!");
            }
            return didHit;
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
            if (tex == null) Debug.LogError($"[VfxPhase2B] Texture not found: {assetPath}");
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
                Debug.LogError($"[VfxPhase2B] Mesh not found: {assetPath}");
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

        private static Gradient MakeGradient(Color c0, Color c1, Color c2, Color c3)
        {
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(c0, 0.0f),
                    new GradientColorKey(c1, 0.35f),
                    new GradientColorKey(c2, 0.72f),
                    new GradientColorKey(c3, 1.0f)
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) }
            );
            return g;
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

        private static void VerifyUrpSettings(Phase2BFullSpectrumReport report)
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

        private static void AuditAllMaterialsAndShaders(Phase2BFullSpectrumReport report)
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
                name = "OrigGaxil_RLT_PackedAlpha",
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
