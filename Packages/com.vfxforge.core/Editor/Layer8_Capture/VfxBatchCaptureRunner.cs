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
    public class ShaderAuditEntry
    {
        public string shaderName;
        public string assetPath;
        public bool isSupported;
        public bool hasError;
        public int errorCount;
        public string firstError;
    }

    [Serializable]
    public class SmokeCaptureEntry
    {
        public string caseId;
        public string sourceAssetPath;
        public string archetype;
        public string lightingMode;
        public string cameraMode;
        public int width;
        public int height;
        public int fps;
        public int frameCount;
        public string framesDirectory;
        public string budgetJsonPath;
        public string budgetVerdict;
        public int pinkMaterialCount;
        public int peakParticles;
        public int totalTriangles;
    }

    [Serializable]
    public class Phase2ASmokeReport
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
        public List<ShaderAuditEntry> coreShaderChecks = new List<ShaderAuditEntry>();
        public bool layer3CrossFamilyRejectPassed;
        public bool layer4SpatialLockValidatorPassed;
        public bool urpDepthOpaqueHdrVerified;
        public bool novaDistortionFeatureActive;
        public int consoleErrorsDuringCapture;
        public List<SmokeCaptureEntry> captures = new List<SmokeCaptureEntry>();
    }

    /// <summary>
    /// Layer 8 Human Review Capture Harness (Editor Batchmode).
    /// Strictly deterministic engineering audit + 20fps frame sequence capture + Layer 7 Budget JSON.
    /// Zero AI aesthetic scoring logic.
    /// </summary>
    public static class VfxBatchCaptureRunner
    {
        private static int _consoleErrorCounter;

        private static void OnLogMessageReceived(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                _consoleErrorCounter++;
            }
        }

        [MenuItem("VFX-Forge/Phase 2A/Run Smoke Audit & Capture")]
        public static void RunPhase2ASmoke()
        {
            _consoleErrorCounter = 0;
            Application.logMessageReceived += OnLogMessageReceived;

            try
            {
                string outputDir = GetArgValue("-vfxOutputDir");
                if (string.IsNullOrEmpty(outputDir))
                {
                    string projectRoot = Directory.GetParent(Application.dataPath).FullName;
                    string forgeRoot = Directory.GetParent(projectRoot).FullName;
                    outputDir = Path.Combine(forgeRoot, "Reports", "phase2a_smoke");
                }
                Directory.CreateDirectory(outputDir);

                var report = new Phase2ASmokeReport
                {
                    unityVersion = Application.unityVersion,
                    renderPipeline = GraphicsSettings.currentRenderPipeline != null
                        ? GraphicsSettings.currentRenderPipeline.name
                        : "NONE",
                    timestampUtc = DateTime.UtcNow.ToString("O")
                };

                // 1. Verify URP 17 Settings (Depth + Opaque + HDR + Nova ScreenSpaceDistortion)
                VerifyUrpSettings(report);

                // 2. Audit ALL Materials & Shaders in project for compile errors or pink fallback
                AuditAllMaterialsAndShaders(report);

                // 3. Unit-verify Layer 3 cross-family hard-reject & Layer 4 spatial lock validator
                RunArchitectureSelfChecks(report);

                // 4. Deterministic 20fps Smoke Captures in Dual-Lighting Showcase Arena
                const int width = 960;
                const int height = 720;
                const int fps = 20;

                // Case 1: NovaShader MIT Slash (DarkGothicDungeon, 50deg Isometric ARPG)
                CapturePrefabSmokeCase(
                    report,
                    outputDir,
                    "smoke_nova_slash01",
                    "Assets/ThirdParty_MIT/NovaShader/Samples/Prefabs/pfb_eff_slash01.prefab",
                    VfxArchetype.Slash_Trail,
                    ArenaLightingMode.DarkGothicDungeon,
                    ArenaCameraMode.IsometricARPG_50Deg,
                    width, height, fps, 1.5f, 1.0f
                );

                // Case 2: NovaShader MIT Barrier Shield (BrightCombatCourtyard, 3/4 Action)
                CapturePrefabSmokeCase(
                    report,
                    outputDir,
                    "smoke_nova_barrier01",
                    "Assets/ThirdParty_MIT/NovaShader/Samples/Prefabs/pfb_eff_barrier01.prefab",
                    VfxArchetype.Zone_Shield_Aura,
                    ArenaLightingMode.BrightCombatCourtyard,
                    ArenaCameraMode.ActionThirdPerson_3Quarter,
                    width, height, fps, 1.8f, 1.0f
                );

                // Case 3: Native URP 17 HLSL VFXForge_6WayLitMV driving Gaxil MIT 6-Way Explosion Flipbook
                CaptureNative6WaySmokeCase(
                    report,
                    outputDir,
                    "smoke_vfxforge_6way_explosion",
                    ArenaLightingMode.DarkGothicDungeon,
                    ArenaCameraMode.ActionThirdPerson_3Quarter,
                    width, height, fps, 1.5f
                );

                report.consoleErrorsDuringCapture = _consoleErrorCounter;

                string summaryPath = Path.Combine(outputDir, "phase2a_smoke_report.json");
                File.WriteAllText(summaryPath, JsonUtility.ToJson(report, true));
                Debug.Log($"[VFXForge Phase2A] Smoke audit & capture completed. Report: {summaryPath}");
                Debug.Log($"[VFXForge Phase2A] Materials={report.totalMaterialsAudited} Pink={report.pinkMaterialsFound} | Shaders={report.totalShadersAudited} Errors={report.shaderErrorsFound} | ConsoleErrors={report.consoleErrorsDuringCapture}");
            }
            finally
            {
                Application.logMessageReceived -= OnLogMessageReceived;
            }
        }

        private static void VerifyUrpSettings(Phase2ASmokeReport report)
        {
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null)
            {
                urp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            }

            if (urp != null)
            {
                report.urpDepthOpaqueHdrVerified = urp.supportsCameraDepthTexture && urp.supportsCameraOpaqueTexture && urp.supportsHDR;

                // Check renderer features via SerializedObject on VFXForge_Renderer.asset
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

        private static void AuditAllMaterialsAndShaders(Phase2ASmokeReport report)
        {
            // Audit all project materials in Assets/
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

            // Audit all shaders in Assets/ and Packages/com.vfxforge.core/
            string[] shaderGuids = AssetDatabase.FindAssets("t:Shader", new[] { "Assets", "Packages/com.vfxforge.core" });
            report.totalShadersAudited = shaderGuids.Length;

            for (int i = 0; i < shaderGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(shaderGuids[i]);
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
                if (shader == null) continue;

                var entry = BuildShaderAuditEntry(shader, path);
                if (entry.hasError || !entry.isSupported)
                {
                    report.shaderErrorsFound++;
                    report.failingShaders.Add(entry);
                }

                if (path.Contains("com.vfxforge.core") ||
                    shader.name.Contains("Nova/") ||
                    shader.name.Contains("VFXForge/") ||
                    shader.name.Contains("NullSoftware/"))
                {
                    report.coreShaderChecks.Add(entry);
                }
            }
        }

        private static ShaderAuditEntry BuildShaderAuditEntry(Shader shader, string path)
        {
            bool hasErr = ShaderUtil.ShaderHasError(shader);
            int msgCount = ShaderUtil.GetShaderMessageCount(shader);
            int errCount = 0;
            string firstErr = string.Empty;

            if (msgCount > 0)
            {
                var msgs = ShaderUtil.GetShaderMessages(shader);
                for (int i = 0; i < msgs.Length; i++)
                {
                    if (msgs[i].severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                    {
                        errCount++;
                        if (string.IsNullOrEmpty(firstErr))
                        {
                            firstErr = $"L{msgs[i].line}: {msgs[i].message}";
                        }
                    }
                }
            }

            return new ShaderAuditEntry
            {
                shaderName = shader.name,
                assetPath = path,
                isSupported = shader.isSupported,
                hasError = hasErr || errCount > 0,
                errorCount = errCount,
                firstError = firstErr
            };
        }

        private static void RunArchitectureSelfChecks(Phase2ASmokeReport report)
        {
            // Test Layer 3 cross-family hard-reject
            var testGo = new GameObject("L3_CrossFamilyTest");
            var profile = ScriptableObject.CreateInstance<BoundedStyleProfile>();
            profile.displayName = "AnimeCelTest";
            profile.styleFamily = VfxStyleFamily.Anime_Cel;

            // Expect rejection when applying Anime_Cel to DarkARPG_Realistic
            bool applied = profile.ApplyTo(testGo, VfxStyleFamily.DarkARPG_Realistic, out string warning);
            report.layer3CrossFamilyRejectPassed = (!applied && !string.IsNullOrEmpty(warning));

            UnityEngine.Object.DestroyImmediate(profile);
            UnityEngine.Object.DestroyImmediate(testGo);

            // Test Layer 4 spatial lock validator (1.0~1.3x passes, 2.0x fails)
            var recipeGood = ScriptableObject.CreateInstance<VfxRecipeAsset>();
            recipeGood.recipeId = "test_spatial_good";
            recipeGood.archetype = VfxArchetype.Burst_Impact;
            recipeGood.styleFamily = VfxStyleFamily.DarkARPG_Realistic;
            recipeGood.modules.Add(new VfxSubEffectModule
            {
                moduleId = "primary_fire",
                category = VfxModuleCategory.Fluid_Volume_6Way,
                massRole = VfxMassRole.Primary,
                styleFamily = VfxStyleFamily.DarkARPG_Realistic,
                nominalRadius = 2.0f
            });
            recipeGood.modules.Add(new VfxSubEffectModule
            {
                moduleId = "ground_scorch",
                category = VfxModuleCategory.Ground_Decal_Overlay,
                massRole = VfxMassRole.Secondary,
                styleFamily = VfxStyleFamily.DarkARPG_Realistic,
                nominalRadius = 2.4f // 1.2x ratio -> PASS
            });

            var recipeBad = ScriptableObject.CreateInstance<VfxRecipeAsset>();
            recipeBad.recipeId = "test_spatial_bad";
            recipeBad.archetype = VfxArchetype.Burst_Impact;
            recipeBad.styleFamily = VfxStyleFamily.DarkARPG_Realistic;
            recipeBad.modules.Add(new VfxSubEffectModule
            {
                moduleId = "primary_fire",
                category = VfxModuleCategory.Fluid_Volume_6Way,
                massRole = VfxMassRole.Primary,
                styleFamily = VfxStyleFamily.DarkARPG_Realistic,
                nominalRadius = 2.0f
            });
            recipeBad.modules.Add(new VfxSubEffectModule
            {
                moduleId = "ground_scorch_oversized",
                category = VfxModuleCategory.Ground_Decal_Overlay,
                massRole = VfxMassRole.Secondary,
                styleFamily = VfxStyleFamily.DarkARPG_Realistic,
                nominalRadius = 4.0f // 2.0x ratio -> FAIL
            });

            var resGood = CompositionRuleValidator.Validate(recipeGood);
            var resBad = CompositionRuleValidator.Validate(recipeBad);
            report.layer4SpatialLockValidatorPassed = resGood.passed && !resBad.passed;

            UnityEngine.Object.DestroyImmediate(recipeGood);
            UnityEngine.Object.DestroyImmediate(recipeBad);
        }

        private static void CapturePrefabSmokeCase(
            Phase2ASmokeReport report,
            string outputDir,
            string caseId,
            string prefabAssetPath,
            VfxArchetype archetype,
            ArenaLightingMode lightingMode,
            ArenaCameraMode cameraMode,
            int width,
            int height,
            int fps,
            float durationSeconds,
            float cameraDistMult)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabAssetPath);
            if (prefab == null)
            {
                Debug.LogError($"[VFXForge Phase2A] Prefab not found: {prefabAssetPath}");
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var arena = VfxShowcaseArenaBuilder.BuildArena(lightingMode, cameraMode);
            arena.ApplyCamera(cameraMode, cameraDistMult);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.position = new Vector3(0f, 1.0f, 0f);

            var director = instance.GetComponent<VfxDirectorController>();
            if (director == null)
            {
                director = instance.AddComponent<VfxDirectorController>();
            }
            director.oneShotDuration = durationSeconds;
            director.enableMicroShake = false;
            director.RefreshCaches();

            string framesDir = Path.Combine(outputDir, $"frames_{caseId}");
            Directory.CreateDirectory(framesDir);

            int totalFrames = Mathf.Max(1, Mathf.RoundToInt(durationSeconds * fps));
            int peakParticles = CaptureSequence(arena.mainCamera, director, instance, framesDir, width, height, fps, totalFrames);

            var budget = PerformanceBudgetGate.Evaluate(instance, archetype, peakParticles, _consoleErrorCounter);
            string budgetPath = Path.Combine(outputDir, $"budget_{caseId}.json");
            File.WriteAllText(budgetPath, budget.ToJson(true));

            report.captures.Add(new SmokeCaptureEntry
            {
                caseId = caseId,
                sourceAssetPath = prefabAssetPath,
                archetype = archetype.ToString(),
                lightingMode = lightingMode.ToString(),
                cameraMode = cameraMode.ToString(),
                width = width,
                height = height,
                fps = fps,
                frameCount = totalFrames,
                framesDirectory = framesDir,
                budgetJsonPath = budgetPath,
                budgetVerdict = budget.verdict,
                pinkMaterialCount = budget.pinkErrorMaterialCount,
                peakParticles = budget.activeParticlesPeak,
                totalTriangles = budget.totalTriangles
            });
        }

        private static void CaptureNative6WaySmokeCase(
            Phase2ASmokeReport report,
            string outputDir,
            string caseId,
            ArenaLightingMode lightingMode,
            ArenaCameraMode cameraMode,
            int width,
            int height,
            int fps,
            float durationSeconds)
        {
            var shader = Shader.Find("VFXForge/URP17/6WayLitMV");
            if (shader == null)
            {
                Debug.LogError("[VFXForge Phase2A] Native shader VFXForge/URP17/6WayLitMV not found!");
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var arena = VfxShowcaseArenaBuilder.BuildArena(lightingMode, cameraMode);
            arena.ApplyCamera(cameraMode, 0.85f);

            var root = new GameObject("VFXForge_6WayLitMV_ExplosionSmoke");
            root.transform.position = new Vector3(0f, 1.35f, 0f);

            // Quad facing camera for clean 6-way + MV + Blackbody verification
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Explosion_6Way_Billboard";
            quad.transform.SetParent(root.transform, false);
            quad.transform.localScale = new Vector3(3.2f, 3.2f, 1f);
            quad.transform.LookAt(arena.mainCamera.transform.position, Vector3.up);
            quad.transform.Rotate(0f, 180f, 0f);

            var mat = new Material(shader) { name = "VFXForge_6WayExplosion_RuntimeMat" };
            var texRLT = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty_MIT/SixWaySpritesheets/Spritesheets/Explosion/explosion_six_point_1_tlr_.png");
            var texBBF = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty_MIT/SixWaySpritesheets/Spritesheets/Explosion/explosion_six_point_2_bbf_.png");
            var texMV = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty_MIT/SixWaySpritesheets/Spritesheets/Explosion/explosion_motion_vector.png");
            var texEmissive = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty_MIT/SixWaySpritesheets/Spritesheets/Explosion/explosion_emissive_and_scattering.png");
            var texAlpha = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty_MIT/SixWaySpritesheets/Spritesheets/Explosion/explosion_alpha.png");

            // Gaxil's six_point_1_tlr has RGB light maps; ensure alpha channel comes cleanly from explosion_alpha if tlr alpha is opaque
            mat.SetTexture("_RLTMap", BuildPackedRltAlpha(texRLT, texAlpha) ?? texRLT);
            mat.SetTexture("_BBFMap", texBBF);
            mat.SetTexture("_MVMap", texMV);
            mat.SetTexture("_TempMap", texEmissive);
            mat.SetVector("_FlipbookGrid", new Vector4(8f, 8f, 0f, 0f));
            mat.SetFloat("_MotionVectorStrength", 0.03f);
            mat.SetColor("_SmokeAlbedo", new Color(0.32f, 0.30f, 0.30f, 1f));
            mat.SetColor("_ShadowTint", new Color(0.06f, 0.05f, 0.06f, 1f));
            mat.SetColor("_EmissionColor", new Color(2.8f, 1.05f, 0.28f, 1f));
            mat.SetFloat("_EmissionIntensity", 3.5f);
            mat.SetFloat("_LightingResponse", 1.3f);
            mat.SetFloat("_SoftParticleFade", 0.45f);
            quad.GetComponent<Renderer>().sharedMaterial = mat;

            // Also verify ArchetypeMeshErosion shader on a ground shockwave ring in the same shot!
            var ringCueList = new List<VfxCueEntry>();
            var erosionShader = Shader.Find("VFXForge/URP17/ArchetypeMeshErosion");
            if (erosionShader != null)
            {
                var ringQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                ringQuad.name = "Ground_Shockwave_ErosionRing";
                ringQuad.transform.SetParent(root.transform, false);
                ringQuad.transform.localPosition = new Vector3(0f, -1.30f, 0f);
                ringQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                ringQuad.transform.localScale = new Vector3(3.6f, 3.6f, 1f);

                var erosionMat = new Material(erosionShader) { name = "VFXForge_GroundRing_Mat" };
                var ringTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty_MIT/Forcefield/Textures/ring.png");
                var noiseTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty_MIT/Forcefield/Textures/fire_01.png");
                if (ringTex != null) erosionMat.SetTexture("_MainTex", ringTex);
                if (noiseTex != null)
                {
                    erosionMat.SetTexture("_NoiseTex", noiseTex);
                    erosionMat.SetTexture("_DistortTex", noiseTex);
                }
                erosionMat.SetFloat("_UseManualTime", 1f);
                erosionMat.SetColor("_PrimaryColor", new Color(2.4f, 0.75f, 0.2f, 1f));
                erosionMat.SetColor("_SecondaryColor", new Color(0.9f, 0.18f, 0.05f, 1f));
                erosionMat.SetFloat("_ErosionProgress", 0.12f);
                erosionMat.SetFloat("_FresnelUnmasked", 0f);
                erosionMat.SetFloat("_IntersectionIntensity", 0.0f);
                erosionMat.SetFloat("_Opacity", 0.9f);
                ringQuad.GetComponent<Renderer>().sharedMaterial = erosionMat;

                // Wire Layer 5 Cue Sheet for crisp fast-out ground shockwave expansion
                var ringCue = new VfxCueEntry
                {
                    cueName = "GroundShockwaveRing",
                    targetObject = ringQuad,
                    delayMs = 20f,
                    durationSeconds = 0.65f,
                    baseScale = new Vector3(4.2f, 4.2f, 1f),
                    nonUniformScaleX = new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(0.35f, 0.88f), new Keyframe(1f, 1.05f)),
                    nonUniformScaleY = new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(0.35f, 0.88f), new Keyframe(1f, 1.05f)),
                    nonUniformScaleZ = AnimationCurve.Constant(0f, 1f, 1f)
                };
                ringCueList.Add(ringCue);
            }

            // Dynamic transient light managed by Layer 5 VfxDirectorController
            var lightGo = new GameObject("Explosion_TransientLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.4f, 0f);
            var ptLight = lightGo.AddComponent<Light>();
            ptLight.type = LightType.Point;

            var director = root.AddComponent<VfxDirectorController>();
            director.oneShotDuration = durationSeconds;
            director.transientLight = ptLight;
            director.peakLightIntensity = 14f;
            director.lightRange = 9f;
            director.enableMicroShake = false;
            director.cues.AddRange(ringCueList);
            director.RefreshCaches();

            string framesDir = Path.Combine(outputDir, $"frames_{caseId}");
            Directory.CreateDirectory(framesDir);

            int totalFrames = Mathf.Max(1, Mathf.RoundToInt(durationSeconds * fps));
            int peakParticles = CaptureSequence(arena.mainCamera, director, root, framesDir, width, height, fps, totalFrames);

            var budget = PerformanceBudgetGate.Evaluate(root, VfxArchetype.Burst_Impact, peakParticles, _consoleErrorCounter);
            string budgetPath = Path.Combine(outputDir, $"budget_{caseId}.json");
            File.WriteAllText(budgetPath, budget.ToJson(true));

            report.captures.Add(new SmokeCaptureEntry
            {
                caseId = caseId,
                sourceAssetPath = "Packages/com.vfxforge.core/Shaders/VFXForge_6WayLitMV.shader",
                archetype = VfxArchetype.Burst_Impact.ToString(),
                lightingMode = lightingMode.ToString(),
                cameraMode = cameraMode.ToString(),
                width = width,
                height = height,
                fps = fps,
                frameCount = totalFrames,
                framesDirectory = framesDir,
                budgetJsonPath = budgetPath,
                budgetVerdict = budget.verdict,
                pinkMaterialCount = budget.pinkErrorMaterialCount,
                peakParticles = budget.activeParticlesPeak,
                totalTriangles = budget.totalTriangles
            });
        }

        private static Texture2D BuildPackedRltAlpha(Texture2D rltTex, Texture2D alphaTex)
        {
            if (rltTex == null) return null;
            if (alphaTex == null) return rltTex;

            // Use RenderTexture blit to read non-readable imported textures safely in Editor batchmode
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
                name = "Explosion_RLT_PackedAlpha",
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

        private static int CaptureSequence(
            Camera cam,
            VfxDirectorController director,
            GameObject vfxRoot,
            string framesDir,
            int width,
            int height,
            int fps,
            int totalFrames)
        {
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 1;
            rt.Create();

            var tex = new Texture2D(width, height, TextureFormat.RGB24, false, false);
            var particleSystems = vfxRoot.GetComponentsInChildren<ParticleSystem>(true);
            int peakParticles = 0;

            cam.targetTexture = rt;
            RenderTexture prevActive = RenderTexture.active;

            try
            {
                for (int frame = 0; frame < totalFrames; frame++)
                {
                    float t = frame / (float)fps;
                    director.SimulateAt(t);

                    int activeNow = 0;
                    for (int p = 0; p < particleSystems.Length; p++)
                    {
                        if (particleSystems[p] != null) activeNow += particleSystems[p].particleCount;
                    }
                    if (activeNow > peakParticles) peakParticles = activeNow;

                    cam.Render();

                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    tex.Apply();

                    byte[] pngBytes = tex.EncodeToPNG();
                    File.WriteAllBytes(Path.Combine(framesDir, $"frame_{frame:D4}.png"), pngBytes);
                }
            }
            finally
            {
                cam.targetTexture = null;
                RenderTexture.active = prevActive;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(tex);
            }

            return peakParticles;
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
