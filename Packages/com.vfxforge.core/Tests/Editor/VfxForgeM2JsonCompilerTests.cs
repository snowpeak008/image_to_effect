using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using VFXForge.Core.Layer1;
using VFXForge.Core.Layer2;
using VFXForge.Core.Layer3;
using VFXForge.Core.Layer5;
using VFXForge.Editor.Layer2;
using VFXForge.Editor.Layer8;

namespace VFXForge.Core.Tests
{
    [TestFixture]
    public class VfxForgeM2JsonCompilerTests
    {
        private readonly List<UnityEngine.Object> _tracked = new List<UnityEngine.Object>();
        private readonly List<string> _tempAssetFolders = new List<string>();
        private readonly List<string> _tempDiskFiles = new List<string>();

        [TearDown]
        public void TearDown()
        {
            VfxForge.ResetRuntimeForTests();
            for (int i = _tracked.Count - 1; i >= 0; i--)
            {
                if (_tracked[i] != null) UnityEngine.Object.DestroyImmediate(_tracked[i]);
            }
            _tracked.Clear();

            for (int i = _tempAssetFolders.Count - 1; i >= 0; i--)
            {
                if (AssetDatabase.IsValidFolder(_tempAssetFolders[i]))
                {
                    AssetDatabase.DeleteAsset(_tempAssetFolders[i]);
                }
            }
            _tempAssetFolders.Clear();

            for (int i = _tempDiskFiles.Count - 1; i >= 0; i--)
            {
                if (File.Exists(_tempDiskFiles[i])) File.Delete(_tempDiskFiles[i]);
            }
            _tempDiskFiles.Clear();
        }

        private static string GetForgeRoot()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return Directory.GetParent(projectRoot).FullName;
        }

        [Test]
        public void M2_JsonCompiler_HardRejectsCrossFamilyAndSpatialLockViolation()
        {
            string invalidPath = Path.Combine(GetForgeRoot(), "Examples", "Recipes", "invalid_cross_family_reject.json");
            Assert.IsTrue(File.Exists(invalidPath), $"Missing test fixture: {invalidPath}");

            var result = VfxRecipeJsonCompiler.CompileRecipeFromJson(invalidPath, runVerify: false, runCapture: false, persistAssets: true);

            Assert.IsFalse(result.passed, "Invalid counterexample must be hard-rejected.");
            Assert.IsFalse(result.layer4Passed, "Layer 4 validation must fail on cross-family + spatial lock violation.");
            Assert.IsTrue(result.issues.Exists(i => i.code == "L4_STYLE_FAMILY_MISMATCH"), "Expected L4_STYLE_FAMILY_MISMATCH.");
            Assert.IsTrue(result.issues.Exists(i => i.code == "L4_MODULE_STYLE_CONFLICT"), "Expected L4_MODULE_STYLE_CONFLICT.");
            Assert.IsTrue(result.issues.Exists(i => i.code == "L4_SPATIAL_LOCK_RATIO"), "Expected L4_SPATIAL_LOCK_RATIO.");
            Assert.IsTrue(result.issues.Exists(i => i.code == "M2_PARAM_RANGE"), "Expected M2_PARAM_RANGE for uniformScale=25.0.");
            Assert.IsFalse(AssetDatabase.IsValidFolder("Assets/VFXForge/Generated/invalid_cross_family_reject"), "Rejected recipe must NOT write assets to disk.");
        }

        [Test]
        public void M2_JsonCompiler_CompilesValidRecipeToReadyToUsePrefab()
        {
            string sampleJson = @"{
  ""schemaVersion"": ""1.0.0"",
  ""recipeId"": ""ut_m2_compile_slash"",
  ""displayName"": ""UnitTest M2 Slash"",
  ""archetype"": ""Slash_Trail"",
  ""lifecycleMode"": ""OneShot"",
  ""styleFamily"": ""DarkARPG_Realistic"",
  ""durations"": { ""oneShot"": 0.9 },
  ""styleProfile"": {
    ""styleId"": ""ut_dark_slash"",
    ""displayName"": ""UT Dark Slash"",
    ""styleFamily"": ""DarkARPG_Realistic"",
    ""primaryColorHdr"": [0.5, 1.8, 3.0, 1.0],
    ""secondaryColorHdr"": [0.1, 0.4, 1.6, 1.0],
    ""emissionGain"": 2.1,
    ""erosionSharpness"": 1.2,
    ""tempoScale"": 1.15
  },
  ""modules"": [
    {
      ""moduleId"": ""ut_arc_main"",
      ""category"": ""Mesh_Erosion_Scroll"",
      ""carrier"": ""Mesh_Erosion_Scroll"",
      ""massRole"": ""Primary"",
      ""styleFamily"": ""DarkARPG_Realistic"",
      ""anchorPolicy"": ""AttachSocket"",
      ""nominalRadius"": 2.2,
      ""delaySec"": 0.0,
      ""durationSec"": 0.75
    },
    {
      ""moduleId"": ""ut_sparks"",
      ""category"": ""Debris_Embers_Swarm"",
      ""carrier"": ""Decal_Particle_Swarm"",
      ""massRole"": ""Accent"",
      ""styleFamily"": ""DarkARPG_Realistic"",
      ""anchorPolicy"": ""AttachSocket"",
      ""nominalRadius"": 2.0,
      ""delaySec"": 0.02,
      ""durationSec"": 0.8
    }
  ],
  ""defaultParameters"": {
    ""spatial.arcAngleDegrees"": 240.0,
    ""timing.tempoScale"": 1.15,
    ""visual.erosionSharpness"": 1.2,
    ""quality.lodTier"": ""High""
  },
  ""exposedParameters"": [
    ""spatial.arcAngleDegrees"",
    ""timing.tempoScale""
  ],
  ""budgetLimits"": {
    ""maxTriangles"": 600,
    ""maxActiveParticles"": 90,
    ""maxBatches"": 6,
    ""maxTextureVramMB"": 12.0
  }
}";
            _tempAssetFolders.Add("Assets/VFXForge/Generated/ut_m2_compile_slash");

            var result = VfxRecipeJsonCompiler.CompileRecipeFromJsonText(sampleJson, "<ut>", runVerify: false, runCapture: false, persistAssets: true);
            Assert.IsTrue(result.passed, $"Expected compile PASS, got issues: {result.issues.Count}");
            Assert.IsTrue(result.layer4Passed);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(result.prefabAssetPath);
            Assert.IsNotNull(prefab, "Generated Prefab must exist and load cleanly.");
            var dir = prefab.GetComponent<VfxDirectorController>();
            Assert.IsNotNull(dir, "Generated Prefab must have VfxDirectorController.");
            Assert.IsNotNull(dir.recipe, "VfxDirectorController.recipe must be bound.");
            Assert.IsNotNull(dir.activeStyleProfile, "VfxDirectorController.activeStyleProfile must be bound.");
            Assert.IsTrue(dir.defaultParameters.HasOverride(VfxParameterMask.ArcAngleDegrees));
            Assert.AreEqual(240.0f, dir.defaultParameters.arcAngleDegrees, 1e-3f);
            Assert.AreEqual(1.15f, dir.defaultParameters.tempoScale, 1e-3f);

            // Verify zero missing materials on saved Prefab renderers
            var renderers = prefab.GetComponentsInChildren<Renderer>(true);
            Assert.Greater(renderers.Length, 0, "Prefab must contain visual carrier renderers.");
            foreach (var r in renderers)
            {
                Assert.IsNotNull(r.sharedMaterial, $"Renderer '{r.name}' has null sharedMaterial.");
                Assert.IsFalse(string.IsNullOrEmpty(AssetDatabase.GetAssetPath(r.sharedMaterial)),
                    $"Material '{r.sharedMaterial.name}' on '{r.name}' must be persisted on disk.");
            }
        }

        [Test]
        public void M2_JsonCompiler_ExportRecipeToJson_RoundTripLossless()
        {
            var style = ScriptableObject.CreateInstance<BoundedStyleProfile>();
            _tracked.Add(style);
            style.profileId = "ut_roundtrip_style";
            style.displayName = "UT Roundtrip Style";
            style.styleFamily = VfxStyleFamily.DarkARPG_Realistic;
            style.primaryHdrColor = new Color(1.8f, 0.6f, 2.9f, 1f);
            style.secondaryHdrColor = new Color(0.4f, 0.1f, 1.2f, 1f);

            var recipe = ScriptableObject.CreateInstance<VfxRecipeAsset>();
            _tracked.Add(recipe);
            recipe.recipeId = "ut_roundtrip_burst";
            recipe.displayName = "UT Roundtrip Burst";
            recipe.archetype = VfxArchetype.Burst_Impact;
            recipe.lifecycleMode = VfxLifecycleMode.OneShot;
            recipe.styleFamily = VfxStyleFamily.DarkARPG_Realistic;
            recipe.totalOneShotDuration = 1.5f;
            recipe.defaultStyleProfile = style;
            recipe.defaultParameters = VfxParameterBlock.Empty
                .WithAoeRadius(3.0f)
                .WithTempoScale(1.25f)
                .WithLodTier(VfxLodTier.Medium);
            recipe.exposedParameters = new List<string> { VfxParamId.AoeRadiusMeters, VfxParamId.TempoScale };
            recipe.modules = new List<VfxSubEffectModule>
            {
                new VfxSubEffectModule
                {
                    moduleId = "rt_primary",
                    category = VfxModuleCategory.Fluid_Volume_6Way,
                    carrier = VfxCarrierType.Flipbook_6Way,
                    massRole = VfxMassRole.Primary,
                    styleFamily = VfxStyleFamily.DarkARPG_Realistic,
                    nominalRadius = 2.0f,
                    delaySeconds = 0.02f,
                    durationSeconds = 1.4f
                },
                new VfxSubEffectModule
                {
                    moduleId = "rt_decal",
                    category = VfxModuleCategory.Ground_Decal_Overlay,
                    carrier = VfxCarrierType.Decal_Particle_Swarm,
                    massRole = VfxMassRole.Secondary,
                    styleFamily = VfxStyleFamily.DarkARPG_Realistic,
                    nominalRadius = 2.3f, // 1.15x spatial lock PASS
                    delaySeconds = 0.02f,
                    durationSeconds = 1.45f
                }
            };

            string exportedJson = VfxRecipeJsonCompiler.ExportRecipeToJson(recipe, style, prettyPrint: true);
            Assert.IsFalse(string.IsNullOrWhiteSpace(exportedJson));
            StringAssert.Contains("\"recipeId\": \"ut_roundtrip_burst\"", exportedJson);
            StringAssert.Contains("\"spatial.aoeRadiusMeters\": 3", exportedJson);
            StringAssert.Contains("\"quality.lodTier\": \"Medium\"", exportedJson);

            var recompile = VfxRecipeJsonCompiler.CompileRecipeFromJsonText(exportedJson, "<roundtrip>", persistAssets: false);
            Assert.IsTrue(recompile.passed, "Round-trip JSON must re-compile cleanly with zero errors.");
            Assert.IsTrue(recompile.layer4Passed);
        }

        [Test]
        public void M2_CatalogExporter_Exports64ParamsAndFull6Of6Archetypes()
        {
            string tempOut = Path.Combine(Path.GetTempPath(), $"vfxforge_catalog_ut_{Guid.NewGuid():N}.json");
            _tempDiskFiles.Add(tempOut);

            string exportedPath = VfxCatalogExporter.ExportCatalogIndex(tempOut);
            Assert.IsTrue(File.Exists(exportedPath));

            string content = File.ReadAllText(exportedPath);
            StringAssert.Contains("\"archetypeCoverage\": \"6/6\"", content);
            StringAssert.Contains("\"parameterCount\": 64", content);
            StringAssert.Contains("\"spatial.uniformScale\"", content);
            StringAssert.Contains("\"gameplay.decalLifetimeSeconds\"", content);
            StringAssert.Contains("\"Burst_Impact\"", content);
            StringAssert.Contains("\"Status_Interaction\"", content);
        }
    }
}
