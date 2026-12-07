using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using VFXForge.Core.Layer1;
using VFXForge.Core.Layer2;
using VFXForge.Core.Layer3;
using VFXForge.Core.Layer5;
using VFXForge.Editor.Layer2;
using VFXForge.Editor.Workbench;

namespace VFXForge.Core.Tests
{
    [TestFixture]
    public class VfxForgeM3WorkbenchAndStressTests
    {
        private readonly List<UnityEngine.Object> _tracked = new List<UnityEngine.Object>();
        private readonly List<string> _tempFiles = new List<string>();

        [TearDown]
        public void TearDown()
        {
            VfxForge.ResetRuntimeForTests();
            for (int i = _tracked.Count - 1; i >= 0; i--)
            {
                if (_tracked[i] != null) UnityEngine.Object.DestroyImmediate(_tracked[i]);
            }
            _tracked.Clear();

            for (int i = _tempFiles.Count - 1; i >= 0; i--)
            {
                if (File.Exists(_tempFiles[i])) File.Delete(_tempFiles[i]);
            }
            _tempFiles.Clear();
        }

        [Test]
        public void M3_WorkbenchController_LoadsAll6ArchetypesAndFiltersSameFamilyStyles()
        {
            using (var ctrl = new VfxWorkbenchController())
            {
                ctrl.RefreshCatalog();
                Assert.GreaterOrEqual(ctrl.AllRecipes.Count, 7, "Expected full-spectrum persisted recipes.");

                // Verify all 6/6 archetypes have at least one recipe
                foreach (VfxArchetype arch in Enum.GetValues(typeof(VfxArchetype)))
                {
                    var list = ctrl.GetRecipesForArchetype(arch);
                    Assert.GreaterOrEqual(list.Count, 1, $"Workbench missing recipe for archetype {arch}.");
                }

                // Verify keyword search filter narrows results accurately
                var slashHits = ctrl.GetRecipesForArchetype(VfxArchetype.Slash_Trail, "slash");
                Assert.GreaterOrEqual(slashHits.Count, 1, "Search query 'slash' must match Slash_Trail recipes.");
                var impossibleHits = ctrl.GetRecipesForArchetype(VfxArchetype.Slash_Trail, "__nonexistent_xyz__");
                Assert.AreEqual(0, impossibleHits.Count);

                // Verify Layer 3 same-family style filtering & cross-family hard-reject
                ctrl.SelectRecipe(ctrl.AllRecipes[0], rebuildPreview: false);
                var compatStyles = ctrl.GetStylesForRecipe(ctrl.SelectedRecipe, compatibleOnly: true);
                Assert.GreaterOrEqual(compatStyles.Count, 1, "Expected at least one compatible BoundedStyleProfile.");
                Assert.IsTrue(ctrl.TrySelectStyleProfile(compatStyles[0].profile, out string okReason, rebuildPreview: false));
                Assert.IsTrue(string.IsNullOrEmpty(okReason));

                var foreignStyle = ScriptableObject.CreateInstance<BoundedStyleProfile>();
                _tracked.Add(foreignStyle);
                foreignStyle.profileId = "ut_m3_foreign_anime";
                foreignStyle.displayName = "Foreign Anime Cel";
                foreignStyle.styleFamily = ctrl.SelectedRecipe.styleFamily == VfxStyleFamily.Anime_Cel
                    ? VfxStyleFamily.SciFi_HardSurface
                    : VfxStyleFamily.Anime_Cel;

                bool acceptedForeign = ctrl.TrySelectStyleProfile(foreignStyle, out string rejectReason, rebuildPreview: false);
                Assert.IsFalse(acceptedForeign, "Cross-family style must be hard-rejected by WorkbenchController.");
                StringAssert.Contains("HARD REJECT", rejectReason);
            }
        }

        [Test]
        public void M3_WorkbenchController_GeneratesZeroGcCSharpSnippetWithOverriddenParamIds()
        {
            using (var ctrl = new VfxWorkbenchController())
            {
                ctrl.RefreshCatalog();
                Assert.Greater(ctrl.AllRecipes.Count, 0);
                ctrl.SelectRecipe(ctrl.AllRecipes[0], rebuildPreview: false);

                Assert.IsTrue(ctrl.SetFloatParameter(VfxParamId.AoeRadiusMeters, 3.75f, applyToPreview: false));
                Assert.IsTrue(ctrl.SetFloatParameter(VfxParamId.EmissionGain, 2.4f, applyToPreview: false));
                Assert.IsTrue(ctrl.SetBoolParameter(VfxParamId.EnableDebris, false, applyToPreview: false));
                Assert.IsTrue(ctrl.SetIntParameter(VfxParamId.LodTier, (int)VfxLodTier.Low, applyToPreview: false));

                string snippet = ctrl.GenerateCSharpSnippet();
                Assert.IsFalse(string.IsNullOrWhiteSpace(snippet));
                StringAssert.Contains("VfxParameterBlock.Empty", snippet);
                StringAssert.Contains("VfxParamId.AoeRadiusMeters", snippet);
                StringAssert.Contains("3.75f", snippet);
                StringAssert.Contains("VfxParamId.EmissionGain", snippet);
                StringAssert.Contains("2.4f", snippet);
                StringAssert.Contains("VfxParamId.EnableDebris", snippet);
                StringAssert.Contains("false", snippet);
                StringAssert.Contains("VfxParamId.LodTier", snippet);
                StringAssert.Contains("VfxLodTier.Low", snippet);
                StringAssert.Contains("VfxForge.Play", snippet);

                // Also verify Wall (-X) surface mode switches generated call to PlayAtSurface
                ctrl.SetSurfaceTestMode(VfxSurfaceTestMode.WallMinusX);
                string wallSnippet = ctrl.GenerateCSharpSnippet();
                StringAssert.Contains("VfxImpactContext.Create", wallSnippet);
                StringAssert.Contains("Vector3.left", wallSnippet);
                StringAssert.Contains("VfxForge.PlayAtSurface", wallSnippet);
            }
        }

        [Test]
        public void M3_WorkbenchController_ExportsStandardJson_RoundTripLossless()
        {
            using (var ctrl = new VfxWorkbenchController())
            {
                ctrl.RefreshCatalog();
                var burstList = ctrl.GetRecipesForArchetype(VfxArchetype.Burst_Impact);
                Assert.Greater(burstList.Count, 0);
                ctrl.SelectRecipe(burstList[0], rebuildPreview: false);

                ctrl.SetFloatParameter(VfxParamId.TempoScale, 1.35f, applyToPreview: false);
                ctrl.SetIntParameter(VfxParamId.LodTier, (int)VfxLodTier.Medium, applyToPreview: false);

                string tempJsonPath = Path.Combine(Path.GetTempPath(), $"vfxforge_m3_wb_export_{Guid.NewGuid():N}.json");
                _tempFiles.Add(tempJsonPath);

                string savedPath = ctrl.ExportCurrentRecipeToJson(tempJsonPath, out string exportedJson);
                Assert.AreEqual(tempJsonPath, savedPath);
                Assert.IsTrue(File.Exists(savedPath));
                StringAssert.Contains("\"timing.tempoScale\": 1.35", exportedJson);
                StringAssert.Contains("\"quality.lodTier\": \"Medium\"", exportedJson);

                var compileRes = VfxRecipeJsonCompiler.CompileRecipeFromJsonText(exportedJson, "<m3_wb_roundtrip>", persistAssets: false);
                Assert.IsTrue(compileRes.passed, "Workbench exported JSON must re-compile cleanly.");
                Assert.IsTrue(compileRes.layer4Passed, "Workbench exported JSON must pass Layer 4 validation.");
            }
        }

        [Test]
        public void M3_PoolManager_18Concurrent_2Waves_36Spawns_ZeroLeakAndHandleGuard()
        {
            var poolHost = new GameObject("UT_M3_PoolHost");
            _tracked.Add(poolHost);
            var pool = poolHost.AddComponent<VfxPoolManager>();
            pool.autoReleaseOnCompleted = false;
            VfxForge.SetPoolManager(pool);

            // Register 6 distinct archetype templates (matching the 18-concurrent combat distribution: 3+4+3+4+2+2 = 18)
            var recipeIds = new[]
            {
                "stress_burst",
                "stress_slash",
                "stress_zone",
                "stress_projectile",
                "stress_fluid",
                "stress_status"
            };
            var countsPerWave = new[] { 3, 4, 3, 4, 2, 2 }; // sum = 18

            for (int r = 0; r < recipeIds.Length; r++)
            {
                var prefab = new GameObject($"Prefab_{recipeIds[r]}");
                _tracked.Add(prefab);
                var dir = prefab.AddComponent<VfxDirectorController>();
                dir.oneShotDuration = 1.2f;
                VfxForge.RegisterRecipe(recipeIds[r], prefab, recipe: null, prewarmCount: 0, maxPoolSize: 8);
            }

            // Wave 1: spawn 18 simultaneous instances across all 6 archetypes
            var wave1Handles = new List<VfxHandle>(18);
            for (int r = 0; r < recipeIds.Length; r++)
            {
                for (int k = 0; k < countsPerWave[r]; k++)
                {
                    var spawn = VfxSpawnContext.FromOrigin(new Vector3(r * 2f, 0f, k * 2f), Vector3.forward);
                    var ov = VfxParameterBlock.Empty.WithUniformScale(1.0f + k * 0.05f).WithLodTier(VfxLodTier.High);
                    var h = VfxForge.Play(recipeIds[r], in spawn, in ov);
                    Assert.IsTrue(h.IsValid, $"Wave 1 handle {recipeIds[r]}#{k} must be valid.");
                    wave1Handles.Add(h);
                }
            }

            Assert.AreEqual(18, wave1Handles.Count);
            Assert.AreEqual(18, pool.ActiveCount);
            Assert.AreEqual(18, pool.PeakActiveCount);
            Assert.AreEqual(18, pool.TotalCreatedCount);
            Assert.AreEqual(0, pool.TotalReusedCount);

            // Release all 18 from Wave 1 and verify strict generation-guarded handle invalidation
            for (int i = 0; i < wave1Handles.Count; i++)
            {
                wave1Handles[i].Release();
                Assert.IsFalse(wave1Handles[i].IsValid, $"Wave 1 handle #{i} must become invalid immediately after Release.");
            }
            Assert.AreEqual(0, pool.ActiveCount);
            Assert.AreEqual(18, pool.PooledCount);

            // Wave 2: spawn 18 more simultaneous instances -> 36 total triggers, 100% pool reuse, 0 new instantiations!
            var wave2Handles = new List<VfxHandle>(18);
            for (int r = 0; r < recipeIds.Length; r++)
            {
                for (int k = 0; k < countsPerWave[r]; k++)
                {
                    var spawn = VfxSpawnContext.FromOrigin(new Vector3(r * 2f, 0f, k * 2f), Vector3.forward);
                    var ov = VfxParameterBlock.Empty.WithLodTier(VfxLodTier.Low).WithParticleRateMultiplier(0.35f);
                    var h = VfxForge.Play(recipeIds[r], in spawn, in ov);
                    Assert.IsTrue(h.IsValid, $"Wave 2 handle {recipeIds[r]}#{k} must be valid.");
                    wave2Handles.Add(h);
                }
            }

            Assert.AreEqual(18, pool.ActiveCount);
            Assert.AreEqual(18, pool.PeakActiveCount);
            Assert.AreEqual(18, pool.TotalCreatedCount, "Wave 2 must NOT allocate any new instances.");
            Assert.AreEqual(18, pool.TotalReusedCount, "Wave 2 must reuse all 18 pooled instances.");
            Assert.AreEqual(0, pool.PooledCount);

            // Ensure stale Wave 1 handles remain dead even while underlying controllers are active in Wave 2
            int danglingHandles = 0;
            for (int i = 0; i < wave1Handles.Count; i++)
            {
                if (wave1Handles[i].IsValid) danglingHandles++;
            }
            Assert.AreEqual(0, danglingHandles, "Stale Wave 1 handles must never become dangling references.");

            // Final cleanup: release Wave 2 -> 0 active, 18 pooled, 0 dangling
            pool.ReleaseAllActive();
            Assert.AreEqual(0, pool.ActiveCount);
            Assert.AreEqual(18, pool.PooledCount);
            for (int i = 0; i < wave2Handles.Count; i++)
            {
                Assert.IsFalse(wave2Handles[i].IsValid);
            }
        }
    }
}
