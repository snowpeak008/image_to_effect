using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VFXForge.Core.Layer1;
using VFXForge.Core.Layer2;
using VFXForge.Core.Layer3;
using VFXForge.Core.Layer5;
using VFXForge.Editor.Layer2;

namespace VFXForge.Core.Tests
{
    [TestFixture]
    public class VfxForgeV2ParametersAndPipelineTests
    {
        private readonly List<UnityEngine.Object> _spawned = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            VfxForge.ResetRuntimeForTests();
            for (int i = _spawned.Count - 1; i >= 0; i--)
            {
                if (_spawned[i] != null) UnityEngine.Object.DestroyImmediate(_spawned[i]);
            }
            _spawned.Clear();
        }

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            if (obj != null) _spawned.Add(obj);
            return obj;
        }

        // =====================================================================
        // 1. 64-Parameter 8-Domain Schema Uniqueness & Safe Bounds
        // =====================================================================

        [Test]
        public void V2_SchemaRegistry_CoversExactly64ParametersAcross8DomainsWithUniqueIdsAndSafeBounds()
        {
            var descriptors = VfxParameterSchemaRegistry.GetAllDescriptors();
            Assert.AreEqual(64, descriptors.Count, "v2.0 must expose exactly 64 self-describing parameters.");
            Assert.AreEqual("2.0.0", VfxParameterSchemaRegistry.SchemaVersion);

            var expectedCategoryCounts = new Dictionary<string, int>
            {
                [VfxParameterSchemaRegistry.CategorySpatial] = 12,
                [VfxParameterSchemaRegistry.CategoryTiming] = 10,
                [VfxParameterSchemaRegistry.CategoryVisual] = 10,
                [VfxParameterSchemaRegistry.CategoryShader] = 10,
                [VfxParameterSchemaRegistry.CategoryPhysics] = 6,
                [VfxParameterSchemaRegistry.CategoryFeedback] = 6,
                [VfxParameterSchemaRegistry.CategoryQuality] = 6,
                [VfxParameterSchemaRegistry.CategoryGameplay] = 4
            };

            var observedCounts = new Dictionary<string, int>();
            var uniqueIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var uniqueShortNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var uniqueBits = new HashSet<VfxParamBit>();

            for (int i = 0; i < descriptors.Count; i++)
            {
                var d = descriptors[i];
                Assert.IsFalse(string.IsNullOrWhiteSpace(d.id), $"Descriptor[{i}] has empty id.");
                Assert.IsTrue(uniqueIds.Add(d.id), $"Duplicate canonical ID: {d.id}");

                int dot = d.id.IndexOf('.');
                Assert.Greater(dot, 0, $"Canonical ID '{d.id}' must contain domain prefix.");
                string shortName = d.id.Substring(dot + 1);
                Assert.IsTrue(uniqueShortNames.Add(shortName), $"Duplicate short name: {shortName}");

                Assert.IsTrue(VfxParameterBlock.TryGetParamBit(d.id, out VfxParamBit bit), $"No 128-bit mapping for '{d.id}'.");
                Assert.IsTrue(uniqueBits.Add(bit), $"Bit collision detected for '{d.id}' -> {bit}.");

                Assert.LessOrEqual(d.minValue, d.maxValue, $"min > max for '{d.id}'.");
                Assert.GreaterOrEqual(d.defaultValue, d.minValue, $"default < min for '{d.id}'.");
                Assert.LessOrEqual(d.defaultValue, d.maxValue, $"default > max for '{d.id}'.");

                observedCounts[d.category] = observedCounts.TryGetValue(d.category, out int c) ? c + 1 : 1;
            }

            Assert.AreEqual(8, observedCounts.Count, "Expected exactly 8 parameter domains.");
            foreach (var kv in expectedCategoryCounts)
            {
                Assert.IsTrue(observedCounts.ContainsKey(kv.Key), $"Missing domain '{kv.Key}'.");
                Assert.AreEqual(kv.Value, observedCounts[kv.Key], $"Domain '{kv.Key}' parameter count mismatch.");
            }

            // Backward-compatible v1.0 legacy domain aliases must still resolve cleanly
            Assert.IsTrue(VfxParameterSchemaRegistry.TryGetDescriptor("visual.erosionSharpness", out var legacyErosion));
            Assert.AreEqual(VfxParamId.ErosionSharpness, legacyErosion.id);
            Assert.IsTrue(VfxParameterSchemaRegistry.TryGetDescriptor("quality.decalLifetimeSeconds", out var legacyDecal));
            Assert.AreEqual(VfxParamId.DecalLifetimeSeconds, legacyDecal.id);
        }

        // =====================================================================
        // 2. 128-Bit Dual-ulong Sparse Mask & Serialization Round-Trip
        // =====================================================================

        [Test]
        public void V2_ParameterBlock_128BitMask_All64OverridesAndJsonSerializationRoundTrip()
        {
            var block = VfxParameterBlock.CreateDefault();
            Assert.IsFalse(block.HasAnyOverride);
            Assert.AreEqual(0UL, block.OverrideMaskLo);
            Assert.AreEqual(0UL, block.OverrideMaskHi);

            // Set all 64 parameters via descriptors
            var descriptors = VfxParameterSchemaRegistry.GetAllDescriptors();
            for (int i = 0; i < descriptors.Count; i++)
            {
                var d = descriptors[i];
                switch (d.type)
                {
                    case VfxParamType.Float:
                        float testFloat = Mathf.Clamp(d.defaultValue + 0.1f, d.minValue, d.maxValue);
                        Assert.IsTrue(block.TrySetFloat(d.id, testFloat), $"Failed TrySetFloat({d.id})");
                        break;
                    case VfxParamType.Int:
                        int testInt = Mathf.Clamp((int)d.defaultValue + 7, (int)d.minValue, (int)d.maxValue);
                        Assert.IsTrue(block.TrySetInt(d.id, testInt), $"Failed TrySetInt({d.id})");
                        break;
                    case VfxParamType.Bool:
                        Assert.IsTrue(block.TrySetBool(d.id, false), $"Failed TrySetBool({d.id})");
                        break;
                    case VfxParamType.Enum:
                        int testEnum = Mathf.Clamp(1, (int)d.minValue, (int)d.maxValue);
                        Assert.IsTrue(block.TrySetInt(d.id, testEnum), $"Failed TrySetInt(enum {d.id})");
                        break;
                    case VfxParamType.Color:
                        Assert.IsTrue(block.TrySetColor(d.id, new Color(0.25f, 0.35f, 0.45f, 1.0f)), $"Failed TrySetColor({d.id})");
                        break;
                    case VfxParamType.ColorHdr:
                        Assert.IsTrue(block.TrySetColor(d.id, new Color(2.5f, 1.2f, 0.4f, 1.0f)), $"Failed TrySetColor(HDR {d.id})");
                        break;
                }
            }

            Assert.AreEqual(VfxParameterMask128.All64, block.OverrideMask128, "All 64 bits across _overrideMaskLo and _overrideMaskHi must be set.");
            Assert.AreEqual(64, block.OverriddenCount);
            Assert.AreNotEqual(0UL, block.OverrideMaskLo);
            Assert.AreNotEqual(0UL, block.OverrideMaskHi);

            // Unity JsonUtility serialization/deserialization round-trip must preserve both ulong words and v2.0 fields
            string serialized = JsonUtility.ToJson(block);
            VfxParameterBlock deserialized = JsonUtility.FromJson<VfxParameterBlock>(serialized);
            Assert.AreEqual(block.OverrideMaskLo, deserialized.OverrideMaskLo);
            Assert.AreEqual(block.OverrideMaskHi, deserialized.OverrideMaskHi);
            Assert.AreEqual(block.OverrideMask128, deserialized.OverrideMask128);
            Assert.AreEqual(block.heightScale, deserialized.heightScale, 1e-4f);
            Assert.AreEqual(block.fresnelPower, deserialized.fresnelPower, 1e-4f);
            Assert.AreEqual(block.sfxCueId, deserialized.sfxCueId);
            Assert.AreEqual(block.hitStopMs, deserialized.hitStopMs, 1e-4f);

            // Sparse merge targeting ONLY Hi-word v2.0 fields must not touch Lo-word fields
            var baseBlock = VfxParameterBlock.Empty.WithUniformScale(1.8f);
            var sparseHi = VfxParameterBlock.Empty
                .WithHeightScale(2.2f)
                .WithRollOffset(35.0f)
                .WithHueShiftDegrees(90.0f)
                .WithFresnelPower(4.5f)
                .WithHitStopMs(65.0f)
                .WithSfxCueId(4021);
            sparseHi.uniformScale = 9.9f; // unmasked -> must NOT overwrite baseBlock

            baseBlock.ApplyFrom(in sparseHi);
            Assert.AreEqual(1.8f, baseBlock.uniformScale, 1e-4f);
            Assert.AreEqual(2.2f, baseBlock.heightScale, 1e-4f);
            Assert.AreEqual(35.0f, baseBlock.rollOffsetDegrees, 1e-4f);
            Assert.AreEqual(90.0f, baseBlock.hueShiftDegrees, 1e-4f);
            Assert.AreEqual(4.5f, baseBlock.fresnelPower, 1e-4f);
            Assert.AreEqual(65.0f, baseBlock.hitStopMs, 1e-4f);
            Assert.AreEqual(4021, baseBlock.sfxCueId);
            Assert.IsTrue(baseBlock.HasOverride(VfxParamBit.UniformScale));
            Assert.IsTrue(baseBlock.HasOverride(VfxParamBit.HeightScale));
            Assert.IsTrue(baseBlock.HasOverride(VfxParamBit.SfxCueId));
            Assert.IsFalse(baseBlock.HasOverride(VfxParamBit.AirDrag));
        }

        // =====================================================================
        // 3. Five-Tier Platform Quality Presets (PC_Ultra .. WebGL_Lite)
        // =====================================================================

        [Test]
        public void V2_QualityPresetUtility_ProducesMonotonic5TierBudgetsAndValidParameterBlocks()
        {
            VfxQualityPreset[] tiers =
            {
                VfxQualityPreset.PC_Ultra,
                VfxQualityPreset.Console_High,
                VfxQualityPreset.Mobile_Mid,
                VfxQualityPreset.Mobile_Low,
                VfxQualityPreset.WebGL_Lite
            };

            int prevTris = int.MaxValue;
            int prevParticles = int.MaxValue;
            float prevVram = float.MaxValue;

            for (int i = 0; i < tiers.Length; i++)
            {
                VfxQualityPreset tier = tiers[i];
                var redline = VfxQualityPresetUtility.GetBudgetRedline(tier);
                Assert.AreEqual(tier, redline.preset);
                Assert.LessOrEqual(redline.maxTrianglesBurst, prevTris, $"Burst tri limit should decrease or hold at {tier}.");
                Assert.LessOrEqual(redline.maxActiveParticles, prevParticles, $"Particle limit should decrease or hold at {tier}.");
                Assert.LessOrEqual(redline.maxTextureVramMB, prevVram, $"VRAM limit should decrease or hold at {tier}.");

                prevTris = redline.maxTrianglesBurst;
                prevParticles = redline.maxActiveParticles;
                prevVram = redline.maxTextureVramMB;

                VfxParameterBlock block = VfxQualityPresetUtility.CreateParameterBlock(tier);
                Assert.IsTrue(block.HasOverride(VfxParamBit.QualityPreset));
                Assert.AreEqual(tier, block.qualityPreset);
                Assert.AreEqual(redline.recommendedLodTier, block.lodTier);
                Assert.AreEqual(redline.allowDynamicLight, block.enableDynamicLight);
                Assert.AreEqual(redline.allowDistortionPass, block.enableDistortionPass);
                Assert.AreEqual(redline.allowDebris, block.enableDebris);
                Assert.AreEqual(redline.allowDecal, block.enableDecal);
            }

            // Mobile_Low & WebGL_Lite must disable heavy passes and cap particles <= 0.5x
            var webgl = VfxQualityPresetUtility.CreateParameterBlock(VfxQualityPreset.WebGL_Lite);
            Assert.AreEqual(VfxLodTier.Low, webgl.lodTier);
            Assert.IsFalse(webgl.enableDynamicLight);
            Assert.IsFalse(webgl.enableDistortionPass);
            Assert.IsFalse(webgl.enableDebris);
            Assert.LessOrEqual(webgl.particleRateMultiplier, VfxParameterBlock.LowLodMaxParticleRateMultiplier + 1e-4f);
        }

        // =====================================================================
        // 4. VfxDirectorController v2.0 Parameter Driving & OnGameplayCue Hooks
        // =====================================================================

        [Test]
        public void V2_Director_DrivesHeightScaleRollStartDelayAndEmitsGameplayCues()
        {
            var go = Track(new GameObject("Test_V2Director"));
            var dir = go.AddComponent<VfxDirectorController>();
            dir.lifecycleMode = VfxLifecycleMode.OneShot;
            dir.oneShotDuration = 1.0f;

            var cues = new List<(string cueType, float value)>();
            dir.OnGameplayCue += (_, cueType, val) => cues.Add((cueType, val));

            var overrides = VfxParameterBlock.Empty
                .WithUniformScale(2.0f)
                .WithHeightScale(1.5f)
                .WithRollOffset(45.0f)
                .WithStartDelay(0.25f)
                .WithAoeRadius(4.0f)
                .WithDamageRadiusSyncRatio(1.25f)
                .WithHitStopMs(80.0f)
                .WithSfxCueId(7701);

            dir.ApplyParameterBlock(in overrides);
            dir.Play();

            // Non-uniform height scale (X=2, Y=2*1.5=3, Z=2) & Z-roll rotation applied
            Assert.AreEqual(2.0f, go.transform.localScale.x, 1e-4f);
            Assert.AreEqual(3.0f, go.transform.localScale.y, 1e-4f);
            Assert.AreEqual(2.0f, go.transform.localScale.z, 1e-4f);
            Assert.AreEqual(45.0f, go.transform.localEulerAngles.z, 1e-2f);

            // StartDelay holds Idle before 0.25s, then enters Start
            Assert.AreEqual(VfxLifecyclePhase.Idle, dir.CurrentPhase);
            Assert.AreEqual(1.25f, dir.GetTotalDuration(), 1e-4f);
            dir.Step(0.30f);
            Assert.AreEqual(VfxLifecyclePhase.Start, dir.CurrentPhase);

            // Gameplay cues emitted cleanly (sfx, hitStopMs, damageRadius=4.0*1.25=5.0)
            Assert.IsTrue(cues.Exists(c => c.cueType == "sfx" && Mathf.Approximately(c.value, 7701f)));
            Assert.IsTrue(cues.Exists(c => c.cueType == "hitStopMs" && Mathf.Approximately(c.value, 80f)));
            Assert.IsTrue(cues.Exists(c => c.cueType == "damageRadius" && Mathf.Approximately(c.value, 5.0f)));
        }

        // =====================================================================
        // 5. Three-Pipeline Shader Auto-Resolver (URP17 / URP14 / BuiltIn)
        // =====================================================================

        [Test]
        public void V2_AutoMaterializer_DetectsAllThreePipelinesAndResolvesCanonicalShaders()
        {
            Assert.AreEqual(
                VfxRenderPipelineKind.Unity6_URP17,
                VfxAutoMaterializer.DetectRenderPipeline("UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset", 6000));
            Assert.AreEqual(
                VfxRenderPipelineKind.Unity2022_URP14,
                VfxAutoMaterializer.DetectRenderPipeline("UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset", 2022));
            Assert.AreEqual(
                VfxRenderPipelineKind.BuiltIn,
                VfxAutoMaterializer.DetectRenderPipeline(string.Empty, 2022));
            Assert.AreEqual(
                VfxRenderPipelineKind.BuiltIn,
                VfxAutoMaterializer.DetectRenderPipeline(null, 6000));

            // Unity 6 URP 17
            Assert.AreEqual("VFXForge/URP17/6WayLitMV", VfxAutoMaterializer.ResolveShaderName(VfxShaderKind.SixWayLitMV, VfxRenderPipelineKind.Unity6_URP17));
            Assert.AreEqual("VFXForge/URP17/ArchetypeMeshErosion", VfxAutoMaterializer.ResolveShaderName(VfxShaderKind.ArchetypeMeshErosion, VfxRenderPipelineKind.Unity6_URP17));
            Assert.AreEqual("VFXForge/URP17/GroundCraterDecal", VfxAutoMaterializer.ResolveShaderName(VfxShaderKind.SurfaceImpactDecal, VfxRenderPipelineKind.Unity6_URP17));

            // Unity 2022.3 LTS URP 14
            Assert.AreEqual("VFXForge/URP14/6WayLitMV", VfxAutoMaterializer.ResolveShaderName(VfxShaderKind.SixWayLitMV, VfxRenderPipelineKind.Unity2022_URP14));
            Assert.AreEqual("VFXForge/URP14/ArchetypeMeshErosion", VfxAutoMaterializer.ResolveShaderName(VfxShaderKind.ArchetypeMeshErosion, VfxRenderPipelineKind.Unity2022_URP14));
            Assert.AreEqual("VFXForge/URP14/SurfaceImpactDecal", VfxAutoMaterializer.ResolveShaderName(VfxShaderKind.SurfaceImpactDecal, VfxRenderPipelineKind.Unity2022_URP14));

            // Unity Built-in Render Pipeline
            Assert.AreEqual("VFXForge/BuiltIn/6WayLitMV", VfxAutoMaterializer.ResolveShaderName(VfxShaderKind.SixWayLitMV, VfxRenderPipelineKind.BuiltIn));
            Assert.AreEqual("VFXForge/BuiltIn/ArchetypeMeshErosion", VfxAutoMaterializer.ResolveShaderName(VfxShaderKind.ArchetypeMeshErosion, VfxRenderPipelineKind.BuiltIn));
            Assert.AreEqual("VFXForge/BuiltIn/SurfaceImpactDecal", VfxAutoMaterializer.ResolveShaderName(VfxShaderKind.SurfaceImpactDecal, VfxRenderPipelineKind.BuiltIn));
            Assert.AreEqual("Standard", VfxAutoMaterializer.ResolveShaderName(VfxShaderKind.LitDebris, VfxRenderPipelineKind.BuiltIn));
            Assert.AreEqual("Particles/Standard Unlit", VfxAutoMaterializer.ResolveShaderName(VfxShaderKind.ParticlesUnlit, VfxRenderPipelineKind.BuiltIn));

            // Legacy URP17 shader name remaps seamlessly to URP14 and BuiltIn
            Assert.AreEqual(
                "VFXForge/URP14/SurfaceImpactDecal",
                VfxAutoMaterializer.RemapShaderNameForPipeline("VFXForge/URP17/GroundCraterDecal", VfxRenderPipelineKind.Unity2022_URP14));
            Assert.AreEqual(
                "VFXForge/BuiltIn/6WayLitMV",
                VfxAutoMaterializer.RemapShaderNameForPipeline("VFXForge/URP17/6WayLitMV", VfxRenderPipelineKind.BuiltIn));
        }

        // =====================================================================
        // 6. v2.0.1 Per-Archetype Budgets (5 Presets x 6 Archetypes) & UPM Paths
        // =====================================================================

        [Test]
        public void V201_QualityPresetUtility_ProvidesMonotonic5x6ArchetypeBudgetsWithinRedlines()
        {
            VfxQualityPreset[] tiers =
            {
                VfxQualityPreset.PC_Ultra,
                VfxQualityPreset.Console_High,
                VfxQualityPreset.Mobile_Mid,
                VfxQualityPreset.Mobile_Low,
                VfxQualityPreset.WebGL_Lite
            };

            VfxArchetype[] archetypes =
            {
                VfxArchetype.Burst_Impact,
                VfxArchetype.Slash_Trail,
                VfxArchetype.Projectile_Beam,
                VfxArchetype.Zone_Shield_Aura,
                VfxArchetype.Continuous_Fluid_Env,
                VfxArchetype.Status_Interaction
            };

            for (int a = 0; a < archetypes.Length; a++)
            {
                VfxArchetype arch = archetypes[a];
                int prevParticles = int.MaxValue;
                int prevTris = int.MaxValue;
                int prevBatches = int.MaxValue;
                float prevOverdraw = float.MaxValue;
                float prevVram = float.MaxValue;

                for (int t = 0; t < tiers.Length; t++)
                {
                    VfxQualityPreset tier = tiers[t];
                    var redline = VfxQualityPresetUtility.GetBudgetRedline(tier);
                    var budget = VfxQualityPresetUtility.GetArchetypeBudget(tier, arch);

                    Assert.AreEqual(tier, budget.Preset);
                    Assert.AreEqual(arch, budget.Archetype);

                    int tierTriCeiling = (arch == VfxArchetype.Burst_Impact || arch == VfxArchetype.Continuous_Fluid_Env)
                        ? redline.maxTrianglesBurst
                        : redline.maxTrianglesCompact;

                    Assert.Greater(budget.MaxParticles, 0);
                    Assert.LessOrEqual(budget.MaxParticles, redline.maxActiveParticles);
                    Assert.LessOrEqual(budget.MaxTriangles, tierTriCeiling);
                    Assert.LessOrEqual(budget.MaxBatches, redline.maxBatches);
                    Assert.Greater(budget.MaxOverdrawLayers, 0f);
                    Assert.LessOrEqual(budget.MaxTextureVramMB, redline.maxTextureVramMB);

                    Assert.LessOrEqual(budget.MaxParticles, prevParticles);
                    Assert.LessOrEqual(budget.MaxTriangles, prevTris);
                    Assert.LessOrEqual(budget.MaxBatches, prevBatches);
                    Assert.LessOrEqual(budget.MaxOverdrawLayers, prevOverdraw);
                    Assert.LessOrEqual(budget.MaxTextureVramMB, prevVram);

                    prevParticles = budget.MaxParticles;
                    prevTris = budget.MaxTriangles;
                    prevBatches = budget.MaxBatches;
                    prevOverdraw = budget.MaxOverdrawLayers;
                    prevVram = budget.MaxTextureVramMB;
                }
            }

            // Spot-check Console_High and Mobile_Mid practical reference numbers
            var consoleBurst = VfxQualityPresetUtility.GetArchetypeBudget(VfxQualityPreset.Console_High, VfxArchetype.Burst_Impact);
            Assert.AreEqual(140, consoleBurst.MaxParticles);
            Assert.AreEqual(5.0f, consoleBurst.MaxOverdrawLayers, 1e-4f);

            var mobileStatus = VfxQualityPresetUtility.GetArchetypeBudget(VfxQualityPreset.Mobile_Mid, VfxArchetype.Status_Interaction);
            Assert.AreEqual(36, mobileStatus.MaxParticles);
            Assert.AreEqual(2.2f, mobileStatus.MaxOverdrawLayers, 1e-4f);
        }

        [Test]
        public void V201_AutoMaterializerAndCompiler_ResolveUpmPackagePathsAndWritableOutputRoot()
        {
            // Writable output root protection: never allow writing into read-only Packages/
            Assert.AreEqual(
                VfxAutoMaterializer.MaterializedOutputRoot,
                VfxAutoMaterializer.ResolveWritableOutputRoot(null));
            Assert.AreEqual(
                VfxAutoMaterializer.MaterializedOutputRoot,
                VfxAutoMaterializer.ResolveWritableOutputRoot("Packages/com.vfxforge.core/Materialized"));
            Assert.AreEqual(
                "Assets/CustomVfx/Out",
                VfxAutoMaterializer.ResolveWritableOutputRoot("Assets/CustomVfx/Out/"));

            // Multi-root PoolAsset candidate priority order
            var candidates = VfxRecipeJsonCompiler.BuildPoolAssetCandidatePaths(
                "01_RawCC0/kenney_particles/flare_01.png",
                "Packages/com.vfxforge.core");
            Assert.GreaterOrEqual(candidates.Count, 4);
            Assert.AreEqual("Packages/com.vfxforge.core/PoolAssets/01_RawCC0/kenney_particles/flare_01.png", candidates[0]);
            Assert.AreEqual("Packages/com.vfxforge.core/Samples~/StarterVFX/PoolAssets/01_RawCC0/kenney_particles/flare_01.png", candidates[1]);
            Assert.IsTrue(candidates.Contains("Assets/VFXForge/PoolAssets/01_RawCC0/kenney_particles/flare_01.png"));

            // Package + Assets recipe path classifiers
            Assert.IsTrue(VfxAutoMaterializer.IsMatchingPackageRecipePath("Packages/com.vfxforge.core/Recipes/water_splash.json"));
            Assert.IsTrue(VfxAutoMaterializer.IsMatchingPackageRecipePath("Packages/com.vfxforge.core/Samples~/StarterVFX/Recipes/slash.json"));
            Assert.IsTrue(VfxAutoMaterializer.IsMatchingPackageRecipePath("Packages/com.other.pkg/VFXForge/Recipes/custom.json"));
            Assert.IsFalse(VfxAutoMaterializer.IsMatchingPackageRecipePath("Packages/com.vfxforge.core/package.json"));
            Assert.IsTrue(VfxAutoMaterializer.IsMatchingAssetRecipePath("Assets/VFXForge/Recipes/burst.json"));
            Assert.IsFalse(VfxAutoMaterializer.IsMatchingAssetRecipePath("Assets/Other/Recipes/not_vfxforge.json"));
        }
    }
}
