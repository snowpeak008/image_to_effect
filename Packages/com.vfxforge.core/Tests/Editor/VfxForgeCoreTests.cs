using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VFXForge.Core.Layer1;
using VFXForge.Core.Layer2;
using VFXForge.Core.Layer3;
using VFXForge.Core.Layer4;
using VFXForge.Core.Layer5;

namespace VFXForge.Core.Tests
{
    [TestFixture]
    public class VfxForgeCoreTests
    {
        private readonly List<UnityEngine.Object> _spawnedObjects = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            VfxForge.ResetRuntimeForTests();
            for (int i = _spawnedObjects.Count - 1; i >= 0; i--)
            {
                if (_spawnedObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_spawnedObjects[i]);
                }
            }
            _spawnedObjects.Clear();
        }

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            if (obj != null) _spawnedObjects.Add(obj);
            return obj;
        }

        // =====================================================================
        // 1. VfxParameterSchemaRegistry & VfxParameterBlock (39 Parameters)
        // =====================================================================

        [Test]
        public void ParameterSchemaRegistry_CoversAll64ParametersWithUniqueIdsAndValidRanges()
        {
            var descriptors = VfxParameterSchemaRegistry.GetAllDescriptors();
            Assert.AreEqual(64, descriptors.Count, "Expected exactly 64 self-describing runtime parameters.");

            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < descriptors.Count; i++)
            {
                var d = descriptors[i];
                Assert.IsFalse(string.IsNullOrWhiteSpace(d.id), $"Descriptor[{i}] has empty id.");
                Assert.IsTrue(ids.Add(d.id), $"Duplicate parameter id detected: {d.id}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(d.category), $"Descriptor '{d.id}' missing category.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(d.description), $"Descriptor '{d.id}' missing description.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(d.unit), $"Descriptor '{d.id}' missing unit.");
                Assert.LessOrEqual(d.minValue, d.maxValue, $"Descriptor '{d.id}' has minValue > maxValue.");
                Assert.GreaterOrEqual(d.defaultValue, d.minValue, $"Descriptor '{d.id}' default < min.");
                Assert.LessOrEqual(d.defaultValue, d.maxValue, $"Descriptor '{d.id}' default > max.");

                Assert.IsTrue(VfxParameterSchemaRegistry.TryGetDescriptor(d.id, out var byCanonical));
                Assert.AreEqual(d.id, byCanonical.id);

                int dot = d.id.IndexOf('.');
                string shortName = dot >= 0 ? d.id.Substring(dot + 1) : d.id;
                Assert.IsTrue(VfxParameterSchemaRegistry.TryGetDescriptor(shortName, out var byShort));
                Assert.AreEqual(d.id, byShort.id);
            }

            string schemaJson = VfxParameterSchemaRegistry.ToJsonSchema(false);
            Assert.IsFalse(string.IsNullOrWhiteSpace(schemaJson));
            StringAssert.Contains(VfxParamId.UniformScale, schemaJson);
            StringAssert.Contains(VfxParamId.DecalLifetimeSeconds, schemaJson);
        }

        [Test]
        public void ParameterBlock_All39Parameters_ReadWriteViaStringAndTypedApis()
        {
            var block = VfxParameterBlock.CreateDefault();
            Assert.AreEqual(VfxParameterMask.None, block.OverrideMask);

            // Spatial & Geometry (10)
            Assert.IsTrue(block.TrySetFloat(VfxParamId.UniformScale, 2.2f));
            Assert.IsTrue(block.TrySetFloat(VfxParamId.AoeRadiusMeters, 5.5f));
            Assert.IsTrue(block.TrySetFloat(VfxParamId.BeamLengthMeters, 12.0f));
            Assert.IsTrue(block.TrySetFloat(VfxParamId.ArcAngleDegrees, 180.0f));
            Assert.IsTrue(block.TrySetFloat(VfxParamId.YawOffsetDegrees, 45.0f));
            Assert.IsTrue(block.TrySetFloat(VfxParamId.PitchOffsetDegrees, -15.0f));
            Assert.IsTrue(block.TrySetFloat(VfxParamId.SurfaceOffsetMeters, 0.04f));
            Assert.IsTrue(block.TrySetFloat(VfxParamId.FlipbookOriginUvY, 0.35f));
            Assert.IsTrue(block.TrySetInt(VfxParamId.BillboardMode, (int)VfxBillboardMode.NormalAxisLocked));
            Assert.IsTrue(block.TrySetInt(VfxParamId.SurfaceKind, (int)VfxSurfaceKind.Metal));

            // Timing & Director (8)
            Assert.IsTrue(block.TrySetFloat(VfxParamId.TempoScale, 1.5f));
            Assert.IsTrue(block.TrySetFloat(VfxParamId.StartDuration, 0.3f));
            Assert.IsTrue(block.TrySetFloat(VfxParamId.LoopDuration, 4.0f));
            Assert.IsTrue(block.TrySetFloat(VfxParamId.EndDuration, 0.8f));
            Assert.IsTrue(block.TrySetFloat(VfxParamId.CastDuration, 0.25f));
            Assert.IsTrue(block.TrySetFloat(VfxParamId.TravelSpeedMetersPerSec, 24.0f));
            Assert.IsTrue(block.TrySetFloat(VfxParamId.ImpactDelaySeconds, 0.15f));
            Assert.IsTrue(block.TrySetInt(VfxParamId.DeterministicSeed, 424242));

            // Visual & Shader Overrides (9)
            Color primaryHdr = new Color(3.2f, 0.9f, 0.15f, 1.0f);
            Color secondaryHdr = new Color(0.8f, 0.2f, 1.5f, 1.0f);
            Color smokeTint = new Color(0.4f, 0.45f, 0.5f, 1.0f);
            Assert.IsTrue(block.TrySetColor(VfxParamId.PrimaryColorHdr, primaryHdr));
            Assert.IsTrue(block.TrySetColor(VfxParamId.SecondaryColorHdr, secondaryHdr));
            Assert.IsTrue(block.TrySetColor(VfxParamId.SmokeAlbedoTint, smokeTint));
            Assert.IsTrue(block.TrySetFloat(VfxParamId.EmissionGain, 2.4f));
            Assert.IsTrue(block.TrySetFloat(VfxParamId.AlphaScale, 0.85f));
            Assert.IsTrue(block.TrySetFloat(VfxParamId.ErosionSharpness, 1.2f));
            Assert.IsTrue(block.TrySetFloat(VfxParamId.DistortionStrength, 0.6f));
            Assert.IsTrue(block.TrySetFloat(VfxParamId.LightingResponse, 1.8f));
            Assert.IsTrue(block.TrySetFloat(VfxParamId.SoftParticleFade, 0.55f));

            // Lighting & Camera Feedback (6)
            Assert.IsTrue(block.TrySetBool(VfxParamId.EnableDynamicLight, false));
            Assert.IsTrue(block.TrySetFloat(VfxParamId.LightIntensityScale, 1.75f));
            Assert.IsTrue(block.TrySetFloat(VfxParamId.LightRangeScale, 1.4f));
            Assert.IsTrue(block.TrySetBool(VfxParamId.EnableCameraShake, false));
            Assert.IsTrue(block.TrySetFloat(VfxParamId.CameraShakeAmplitude, 0.12f));
            Assert.IsTrue(block.TrySetFloat(VfxParamId.CameraShakeDuration, 0.28f));

            // Quality & Feature Toggles (6)
            Assert.IsTrue(block.TrySetInt(VfxParamId.LodTier, (int)VfxLodTier.Medium));
            Assert.IsTrue(block.TrySetFloat(VfxParamId.ParticleRateMultiplier, 0.75f));
            Assert.IsTrue(block.TrySetBool(VfxParamId.EnableDistortionPass, false));
            Assert.IsTrue(block.TrySetBool(VfxParamId.EnableDebris, false));
            Assert.IsTrue(block.TrySetBool(VfxParamId.EnableDecal, false));
            Assert.IsTrue(block.TrySetFloat(VfxParamId.DecalLifetimeSeconds, 6.5f));

            // Verify every single bit (all 39 bits) is set
            Assert.AreEqual(VfxParameterMask.All, block.OverrideMask, "All 39 parameter override bits must be set.");

            // Verify read-back (both canonical and short alias)
            Assert.IsTrue(block.TryGetFloat(VfxParamId.UniformScale, out float scale));
            Assert.AreEqual(2.2f, scale, 1e-4f);
            Assert.IsTrue(block.TryGetFloat("aoeRadiusMeters", out float aoe));
            Assert.AreEqual(5.5f, aoe, 1e-4f);
            Assert.IsTrue(block.TryGetInt(VfxParamId.DeterministicSeed, out int seed));
            Assert.AreEqual(424242, seed);
            Assert.IsTrue(block.TryGetBool(VfxParamId.EnableDecal, out bool decal));
            Assert.IsFalse(decal);
            Assert.IsTrue(block.TryGetColor(VfxParamId.PrimaryColorHdr, out Color readPrimary));
            Assert.AreEqual(primaryHdr.r, readPrimary.r, 1e-4f);
            Assert.AreEqual(VfxSurfaceKind.Metal, block.surfaceKind);
            Assert.AreEqual(VfxBillboardMode.NormalAxisLocked, block.billboardMode);
            Assert.AreEqual(VfxLodTier.Medium, block.lodTier);

            // Unknown parameter returns false cleanly
            Assert.IsFalse(block.TrySetFloat("nonexistent.param", 1f));
            Assert.IsFalse(block.TryGetFloat("nonexistent.param", out _));
            Assert.IsFalse(block.TrySetBool("nonexistent.bool", true));
            Assert.IsFalse(block.TrySetColor("nonexistent.color", Color.white));

            // JSON summary export
            string json = block.ToJsonSummary(false);
            Assert.IsFalse(string.IsNullOrWhiteSpace(json));
            StringAssert.Contains("\"uniformScale\":2.2", json);
            StringAssert.Contains("\"deterministicSeed\":424242", json);
            StringAssert.Contains("\"surfaceKind\":\"Metal\"", json);
        }

        [Test]
        public void ParameterBlock_Sanitize_ClampsOutOfRangeNaNAndLowLodRate()
        {
            var block = VfxParameterBlock.CreateDefault();
            block.uniformScale = 999f;
            block.aoeRadiusMeters = -5f;
            block.beamLengthMeters = float.NaN;
            block.arcAngleDegrees = 720f;
            block.yawOffsetDegrees = -999f;
            block.pitchOffsetDegrees = 180f;
            block.surfaceOffsetMeters = 0.0f;
            block.flipbookOriginUvY = float.PositiveInfinity;
            block.tempoScale = 0.01f;
            block.endDuration = 0.0f;
            block.emissionGain = 100f;
            block.alphaScale = -3f;
            block.cameraShakeAmplitude = 10f;
            block.lodTier = VfxLodTier.Low;
            block.particleRateMultiplier = 1.9f;
            block.deterministicSeed = -100;
            block.primaryColorHdr = new Color(float.NaN, -5f, 99f, 2f);

            block.Sanitize();

            Assert.AreEqual(10.0f, block.uniformScale, 1e-4f);
            Assert.AreEqual(0.2f, block.aoeRadiusMeters, 1e-4f);
            Assert.AreEqual(4.0f, block.beamLengthMeters, 1e-4f); // NaN -> default
            Assert.AreEqual(360.0f, block.arcAngleDegrees, 1e-4f);
            Assert.AreEqual(-180.0f, block.yawOffsetDegrees, 1e-4f);
            Assert.AreEqual(90.0f, block.pitchOffsetDegrees, 1e-4f);
            Assert.AreEqual(0.005f, block.surfaceOffsetMeters, 1e-4f);
            Assert.AreEqual(0.21f, block.flipbookOriginUvY, 1e-4f); // Infinity -> default
            Assert.AreEqual(0.2f, block.tempoScale, 1e-4f);
            Assert.AreEqual(0.05f, block.endDuration, 1e-4f);
            Assert.AreEqual(8.0f, block.emissionGain, 1e-4f);
            Assert.AreEqual(0.0f, block.alphaScale, 1e-4f);
            Assert.AreEqual(0.5f, block.cameraShakeAmplitude, 1e-4f);
            Assert.LessOrEqual(block.particleRateMultiplier, VfxParameterBlock.LowLodMaxParticleRateMultiplier + 1e-4f);
            Assert.AreEqual(0, block.deterministicSeed);
            Assert.IsFalse(float.IsNaN(block.primaryColorHdr.r));
            Assert.AreEqual(0f, block.primaryColorHdr.g, 1e-4f);
            Assert.AreEqual(1f, block.primaryColorHdr.a, 1e-4f);
        }

        [Test]
        public void ParameterBlock_ApplyFrom_RespectsSparseOverrideMaskOnly()
        {
            var baseline = VfxParameterBlock.CreateDefault()
                .WithUniformScale(1.8f)
                .WithEmissionGain(2.5f)
                .WithTempoScale(1.4f);

            // Sparse override touching ONLY 2 parameters (AoeRadiusMeters & EnableDecal)
            var sparse = VfxParameterBlock.Empty
                .WithAoeRadius(6.0f)
                .WithDecal(false);

            // Deliberately tamper an UNMASKED field on sparse to verify it is NOT copied
            sparse.uniformScale = 9.9f;
            sparse.emissionGain = 0.1f;

            baseline.ApplyFrom(in sparse);

            // Original values untouched
            Assert.AreEqual(1.8f, baseline.uniformScale, 1e-4f);
            Assert.AreEqual(2.5f, baseline.emissionGain, 1e-4f);
            Assert.AreEqual(1.4f, baseline.tempoScale, 1e-4f);
            // Masked fields applied
            Assert.AreEqual(6.0f, baseline.aoeRadiusMeters, 1e-4f);
            Assert.IsFalse(baseline.enableDecal);
            Assert.IsTrue(baseline.HasOverride(VfxParameterMask.AoeRadiusMeters));
            Assert.IsTrue(baseline.HasOverride(VfxParameterMask.EnableDecal));
            Assert.IsTrue(baseline.HasOverride(VfxParameterMask.UniformScale));
        }

        // =====================================================================
        // 2. VfxImpactContext Surface Basis Orthogonality (Zero NaN)
        // =====================================================================

        [Test]
        public void ImpactContext_GetSurfaceRotation_StrictlyOrthonormalNoNaN_AllSurfaces()
        {
            var cases = new (string label, Vector3 normal, Vector3 incoming)[]
            {
                ("VerticalWall_-X", new Vector3(-1f, 0f, 0f), new Vector3(1f, 0f, 0f)),
                ("VerticalWall_+Z", new Vector3(0f, 0f, 1f), new Vector3(0f, -0.2f, -1f)),
                ("Slope45", new Vector3(-0.7071068f, 0.7071068f, 0f), new Vector3(1f, -0.35f, 0f)),
                ("FlatGround_+Y", new Vector3(0f, 1f, 0f), new Vector3(0.4f, -0.9f, 0.2f)),
                ("FlatGround_VerticalDrop", new Vector3(0f, 1f, 0f), new Vector3(0f, -1f, 0f)),
                ("Ceiling_-Y_Degenerate", new Vector3(0f, -1f, 0f), new Vector3(0f, 1f, 0f)),
                ("Ceiling_-Y_Angled", new Vector3(0f, -1f, 0f), new Vector3(0.5f, 0.8f, -0.2f)),
                ("ZeroNormal_Fallback", Vector3.zero, Vector3.zero)
            };

            for (int i = 0; i < cases.Length; i++)
            {
                var c = cases[i];
                var impact = VfxImpactContext.Create(new Vector3(1f, 2f, 3f), c.normal, c.incoming, 0.02f);

                Quaternion surfRot = impact.GetSurfaceRotation();
                AssertValidQuaternion(surfRot, $"{c.label} SurfaceRotation");

                Vector3 right = surfRot * Vector3.right;
                Vector3 up = surfRot * Vector3.up;
                Vector3 fwd = surfRot * Vector3.forward;

                // Orthonormal triad check
                Assert.AreEqual(1f, right.magnitude, 1e-3f, $"{c.label} right length");
                Assert.AreEqual(1f, up.magnitude, 1e-3f, $"{c.label} up length");
                Assert.AreEqual(1f, fwd.magnitude, 1e-3f, $"{c.label} forward length");
                Assert.AreEqual(0f, Vector3.Dot(right, up), 1e-3f, $"{c.label} right perp up");
                Assert.AreEqual(0f, Vector3.Dot(up, fwd), 1e-3f, $"{c.label} up perp fwd");
                Assert.AreEqual(0f, Vector3.Dot(right, fwd), 1e-3f, $"{c.label} right perp fwd");

                // Local +Y must align strictly with HitNormal
                Vector3 expectedNormal = impact.GetSafeNormal();
                Assert.Greater(Vector3.Dot(up, expectedNormal), 0.999f, $"{c.label} local +Y must match HitNormal.");

                // Quad surface rotation: local -Z (Unity Quad front face) must align outward along HitNormal
                Quaternion quadRot = impact.GetQuadSurfaceRotation();
                AssertValidQuaternion(quadRot, $"{c.label} QuadSurfaceRotation");
                Vector3 quadFront = quadRot * (-Vector3.forward);
                Assert.Greater(Vector3.Dot(quadFront, expectedNormal), 0.999f, $"{c.label} Quad front (-Z) must match HitNormal.");

                // Hemisphere spray rotation must be valid & outward
                Quaternion hemiRot = impact.GetHemisphereBurstRotation();
                AssertValidQuaternion(hemiRot, $"{c.label} HemisphereBurstRotation");
                Vector3 hemiDir = hemiRot * Vector3.forward;
                Assert.Greater(Vector3.Dot(hemiDir, expectedNormal), 0.0f, $"{c.label} Hemisphere spray must point outward.");
            }
        }

        private static void AssertValidQuaternion(Quaternion q, string label)
        {
            Assert.IsFalse(float.IsNaN(q.x) || float.IsNaN(q.y) || float.IsNaN(q.z) || float.IsNaN(q.w), $"{label} contains NaN.");
            float norm = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            Assert.AreEqual(1f, norm, 1e-3f, $"{label} is not unit length.");
        }

        // =====================================================================
        // 3. VfxDirectorController Lifecycles, Events, Parameter Driving & Reset
        // =====================================================================

        [Test]
        public void Director_OneShotLifecycle_FiresEventsInStrictOrder()
        {
            var go = Track(new GameObject("Test_OneShot"));
            var dir = go.AddComponent<VfxDirectorController>();
            dir.lifecycleMode = VfxLifecycleMode.OneShot;
            dir.oneShotDuration = 0.8f;

            var events = new List<string>();
            dir.OnStarted += _ => events.Add("Started");
            dir.OnPhaseChanged += (_, p) => events.Add($"Phase:{p}");
            dir.OnCompleted += _ => events.Add("Completed");

            dir.Play();
            Assert.IsTrue(dir.IsPlaying);
            Assert.AreEqual(VfxLifecyclePhase.Start, dir.CurrentPhase);

            dir.Step(0.4f);
            Assert.IsTrue(dir.IsPlaying);
            Assert.AreEqual(VfxLifecyclePhase.Start, dir.CurrentPhase);

            dir.Step(0.5f);
            Assert.IsFalse(dir.IsPlaying);
            Assert.AreEqual(VfxLifecyclePhase.Completed, dir.CurrentPhase);

            CollectionAssert.AreEqual(
                new[] { "Started", "Phase:Start", "Phase:Completed", "Completed" },
                events);
        }

        [Test]
        public void Director_StartLoopEnd_InfiniteLoopHoldsUntilStopLoopThenEndsCleanly()
        {
            var go = Track(new GameObject("Test_InfiniteLoopShield"));
            var dir = go.AddComponent<VfxDirectorController>();
            dir.lifecycleMode = VfxLifecycleMode.StartLoopEnd;

            var overrides = VfxParameterBlock.Empty
                .WithStartDuration(0.3f)
                .WithInfiniteLoop() // loopDuration = 0f -> infinite until StopLoop()
                .WithEndDuration(0.4f);

            var phases = new List<VfxLifecyclePhase>();
            int completedCount = 0;
            dir.OnPhaseChanged += (_, p) => phases.Add(p);
            dir.OnCompleted += _ => completedCount++;

            dir.ApplyParameterBlock(in overrides);
            dir.Play();

            Assert.IsTrue(dir.IsInfiniteLoopMode);
            Assert.AreEqual(VfxLifecyclePhase.Start, dir.CurrentPhase);

            dir.Step(0.35f);
            Assert.AreEqual(VfxLifecyclePhase.Loop, dir.CurrentPhase);

            // Simulate holding shield for 10 full seconds: must stay in Loop and never complete
            for (int i = 0; i < 20; i++)
            {
                dir.Step(0.5f);
            }
            Assert.AreEqual(VfxLifecyclePhase.Loop, dir.CurrentPhase);
            Assert.IsTrue(dir.IsPlaying);
            Assert.AreEqual(0, completedCount);

            // Now call StopLoop() -> immediately enters End, then Completed after endDuration (0.4s)
            dir.StopLoop();
            Assert.AreEqual(VfxLifecyclePhase.End, dir.CurrentPhase);
            Assert.IsTrue(dir.IsPlaying);

            dir.Step(0.2f);
            Assert.AreEqual(VfxLifecyclePhase.End, dir.CurrentPhase);
            Assert.AreEqual(0, completedCount);

            dir.Step(0.25f);
            Assert.AreEqual(VfxLifecyclePhase.Completed, dir.CurrentPhase);
            Assert.IsFalse(dir.IsPlaying);
            Assert.AreEqual(1, completedCount);

            CollectionAssert.AreEqual(
                new[] { VfxLifecyclePhase.Start, VfxLifecyclePhase.Loop, VfxLifecyclePhase.End, VfxLifecyclePhase.Completed },
                phases);
        }

        [Test]
        public void Director_CastTravelImpact_DynamicTriggerImpact_TransitionsAndFiresImpactCallback()
        {
            var go = Track(new GameObject("Test_CastTravelImpact"));
            var dir = go.AddComponent<VfxDirectorController>();
            dir.lifecycleMode = VfxLifecycleMode.CastTravelImpact;
            dir.castDuration = 0.2f;
            dir.travelDuration = 1.0f;
            dir.impactDuration = 0.5f;

            var phases = new List<VfxLifecyclePhase>();
            int impactCount = 0;
            Vector3 capturedNormal = Vector3.zero;
            int completedCount = 0;

            dir.OnPhaseChanged += (_, p) => phases.Add(p);
            dir.OnImpactTriggered += (_, imp) =>
            {
                impactCount++;
                capturedNormal = imp.HitNormal;
            };
            dir.OnCompleted += _ => completedCount++;

            dir.Play();
            Assert.AreEqual(VfxLifecyclePhase.Cast, dir.CurrentPhase);

            dir.Step(0.25f);
            Assert.AreEqual(VfxLifecyclePhase.Travel, dir.CurrentPhase);
            Assert.AreEqual(0, impactCount);

            // Mid-flight dynamic collision on a vertical wall
            var impact = VfxImpactContext.Create(new Vector3(4f, 1.2f, 0f), new Vector3(-1f, 0f, 0f), Vector3.right);
            dir.TriggerImpact(in impact);

            Assert.AreEqual(VfxLifecyclePhase.Impact, dir.CurrentPhase);
            Assert.AreEqual(1, impactCount);
            Assert.Greater(Vector3.Dot(capturedNormal, Vector3.left), 0.999f);

            // Advance through Impact duration -> Completed
            dir.Step(0.55f);
            Assert.AreEqual(VfxLifecyclePhase.Completed, dir.CurrentPhase);
            Assert.AreEqual(1, completedCount);
            Assert.AreEqual(1, impactCount, "OnImpactTriggered must fire exactly once.");

            CollectionAssert.AreEqual(
                new[] { VfxLifecyclePhase.Cast, VfxLifecyclePhase.Travel, VfxLifecyclePhase.Impact, VfxLifecyclePhase.Completed },
                phases);
        }

        [Test]
        public void Director_ParameterBlock_DrivesScaleLightShakeMpbAndResetForPoolEliminatesDirtyState()
        {
            var root = Track(new GameObject("Test_ParamDrivenVfx"));
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Hero_Burst_Quad";
            quad.transform.SetParent(root.transform, false);
            UnityEngine.Object.DestroyImmediate(quad.GetComponent<Collider>());

            var decalQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            decalQuad.name = "Ground_Crater_Decal";
            decalQuad.transform.SetParent(root.transform, false);
            UnityEngine.Object.DestroyImmediate(decalQuad.GetComponent<Collider>());

            Shader testShader = Shader.Find("VFXForge/URP17/ArchetypeMeshErosion") ?? Shader.Find("Hidden/Internal-Colored");
            var sharedMat = Track(new Material(testShader) { name = "Test_SharedMat" });
            var quadRenderer = quad.GetComponent<Renderer>();
            quadRenderer.sharedMaterial = sharedMat;

            var lightGo = new GameObject("TransientLight");
            lightGo.transform.SetParent(root.transform, false);
            var ptLight = lightGo.AddComponent<Light>();
            ptLight.type = LightType.Point;

            var dir = root.AddComponent<VfxDirectorController>();
            dir.transientLight = ptLight;
            dir.peakLightIntensity = 10f;
            dir.lightRange = 6f;
            dir.oneShotDuration = 1.0f;
            dir.cues.Add(new VfxCueEntry { cueName = "PrimaryBurst", targetObject = quad, durationSeconds = 1.0f, baseScale = Vector3.one });
            dir.cues.Add(new VfxCueEntry { cueName = "GroundDecal", targetObject = decalQuad, durationSeconds = 1.0f, baseScale = new Vector3(2f, 2f, 1f), anchorPolicy = VfxAnchorPolicy.ImpactSurfaceAligned });
            dir.RefreshCaches();

            var overrides = VfxParameterBlock.Empty
                .WithUniformScale(2.5f)
                .WithPrimaryColorHdr(new Color(0.2f, 1.8f, 3.0f, 1.0f))
                .WithLightIntensityScale(2.0f)
                .WithLightRangeScale(1.5f)
                .WithCameraShake(false)
                .WithDecal(false);

            dir.ApplyParameterBlock(in overrides);
            dir.Play();
            dir.SimulateAt(0.05f);

            // Root scale updated
            Assert.AreEqual(2.5f, root.transform.localScale.x, 1e-4f);
            // Light scaled
            Assert.AreEqual(9.0f, ptLight.range, 1e-3f);
            Assert.Greater(ptLight.intensity, 12.0f);
            // Camera shake disabled
            Assert.AreEqual(Vector3.zero, dir.CurrentCameraShakeOffset);
            // Decal toggled off
            Assert.IsFalse(decalQuad.activeSelf);
            // Zero material instantiation leak: sharedMaterial must still be exact same reference
            Assert.AreSame(sharedMat, quadRenderer.sharedMaterial);

            // ResetForPool must completely wipe dirty state and bump generation
            uint genBefore = dir.PoolGeneration;
            dir.ResetForPool();

            Assert.AreNotEqual(genBefore, dir.PoolGeneration);
            Assert.AreEqual(Vector3.one, root.transform.localScale);
            Assert.AreEqual(VfxLifecyclePhase.Idle, dir.CurrentPhase);
            Assert.IsFalse(dir.IsPlaying);
            Assert.IsFalse(ptLight.enabled);
            Assert.AreEqual(0f, ptLight.intensity, 1e-4f);
            Assert.AreEqual(VfxParameterMask.None, dir.GetActiveParameters().OverrideMask);
        }

        // =====================================================================
        // 4. VfxPoolManager Reuse Stats, VfxHandle Generation Guard & VfxForge
        // =====================================================================

        [Test]
        public void PoolManager_AndHandle_ReuseStatsAndGenerationGuard()
        {
            var prefab = Track(new GameObject("Prefab_PooledBurst"));
            var prefabDir = prefab.AddComponent<VfxDirectorController>();
            prefabDir.lifecycleMode = VfxLifecycleMode.OneShot;
            prefabDir.oneShotDuration = 0.5f;
            prefab.SetActive(false);

            var poolGo = Track(new GameObject("Test_PoolManager"));
            var pool = poolGo.AddComponent<VfxPoolManager>();
            pool.RegisterRecipe("burst_test", prefab, null, prewarmCount: 2, maxPoolSize: 8);

            Assert.AreEqual(0, pool.ActiveCount);
            Assert.AreEqual(2, pool.PooledCount);
            Assert.AreEqual(2, pool.TotalCreatedCount);

            var spawn = VfxSpawnContext.FromOrigin(new Vector3(1f, 0f, 2f), Vector3.forward);
            var overrides = VfxParameterBlock.Empty.WithUniformScale(1.5f);

            VfxHandle h1 = pool.Acquire("burst_test", in spawn, in overrides);
            VfxHandle h2 = pool.Acquire("burst_test", in spawn, in overrides);
            VfxHandle h3 = pool.Acquire("burst_test", in spawn, in overrides);

            Assert.IsTrue(h1.IsValid);
            Assert.IsTrue(h2.IsValid);
            Assert.IsTrue(h3.IsValid);
            Assert.AreEqual(3, pool.ActiveCount);
            Assert.AreEqual(0, pool.PooledCount);
            Assert.AreEqual(3, pool.PeakActiveCount);
            Assert.AreEqual(2, pool.TotalReusedCount);
            Assert.AreEqual(3, pool.TotalCreatedCount);

            // Release h1 -> h1 becomes immediately invalid (generation bumped)
            var ctrl1 = h1.Controller;
            h1.Release();
            Assert.IsFalse(h1.IsValid, "Released handle must become immediately invalid.");
            Assert.AreEqual(2, pool.ActiveCount);
            Assert.AreEqual(1, pool.PooledCount);

            // Re-acquire reuses ctrl1 with a NEW generation -> stale h1 must NOT affect h4!
            VfxHandle h4 = pool.Acquire("burst_test", in spawn, VfxParameterBlock.Empty);
            Assert.IsTrue(h4.IsValid);
            Assert.AreSame(ctrl1, h4.Controller, "Pool should reuse released instance.");
            Assert.AreNotEqual(h1.Generation, h4.Generation);
            Assert.IsFalse(h1.IsValid);
            Assert.AreEqual(3, pool.TotalReusedCount);

            // Calling mutators on stale h1 must be safe no-ops and not touch h4
            h1.SetScale(8.0f);
            h1.Release();
            Assert.IsTrue(h4.IsValid, "Stale handle Release() must never release the newly acquired instance.");
            Assert.AreEqual(1.0f, h4.Controller.transform.localScale.x, 1e-4f);

            // Auto-release on completion
            h4.Controller.Step(0.6f);
            Assert.IsFalse(h4.IsValid, "Completed instance should auto-release to pool.");
            Assert.AreEqual(2, pool.ActiveCount);
            Assert.AreEqual(1, pool.PooledCount);

            pool.ReleaseAllActive();
            Assert.AreEqual(0, pool.ActiveCount);
            Assert.AreEqual(3, pool.PooledCount);
            pool.ClearAllPools();
        }

        [Test]
        public void VfxForge_StaticFacade_PlayAtSurfaceProjectileAttachedAndDescribeParameters()
        {
            var prefab = Track(new GameObject("Prefab_FacadeTest"));
            var prefabDir = prefab.AddComponent<VfxDirectorController>();
            prefabDir.lifecycleMode = VfxLifecycleMode.CastTravelImpact;
            prefabDir.castDuration = 0.1f;
            prefabDir.travelDuration = 0.4f;
            prefabDir.impactDuration = 0.3f;
            prefab.SetActive(false);

            VfxForge.RegisterRecipe("facade_bolt", prefab, null, prewarmCount: 1);

            // DescribeAllParameters returns all 64 descriptors
            var allParams = VfxForge.DescribeAllParameters();
            Assert.AreEqual(64, allParams.Length);

            // PlayProjectile with VfxImpactContext
            var wallImpact = VfxImpactContext.Create(new Vector3(5f, 1f, 0f), Vector3.left, Vector3.right);
            var hProj = VfxForge.PlayProjectile(
                "facade_bolt",
                Vector3.zero,
                in wallImpact,
                VfxParameterBlock.Empty.WithEmissionGain(2.0f));
            Assert.IsTrue(hProj.IsValid);
            Assert.IsTrue(hProj.Controller.HasImpactContext);
            Assert.AreEqual(VfxLifecyclePhase.Cast, hProj.CurrentPhase);

            // PlayAtSurface
            var hSurf = VfxForge.PlayAtSurface("facade_bolt", in wallImpact, VfxParameterBlock.Empty);
            Assert.IsTrue(hSurf.IsValid);

            // PlayAttached
            var socket = Track(new GameObject("HandSocket"));
            socket.transform.position = new Vector3(0f, 1.5f, 0f);
            var hAttach = VfxForge.PlayAttached("facade_bolt", socket.transform, VfxParameterBlock.Empty.WithUniformScale(0.75f));
            Assert.IsTrue(hAttach.IsValid);
            Assert.AreSame(socket.transform, hAttach.Controller.transform.parent);
            Assert.AreEqual(0.75f, hAttach.Controller.transform.localScale.x, 1e-4f);

            hProj.Release();
            hSurf.Release();
            hAttach.Release();
        }

        // =====================================================================
        // 5. Layer 3 Cross-Family Hard Reject & Layer 4 Spatial Lock (1.0~1.3x)
        // =====================================================================

        [Test]
        public void BoundedStyleProfile_HardRejectsCrossFamily_AcceptsSameFamily()
        {
            var go = Track(new GameObject("Test_StyleTarget"));
            var celProfile = Track(ScriptableObject.CreateInstance<BoundedStyleProfile>());
            celProfile.displayName = "AnimeCel_UnitTest";
            celProfile.styleFamily = VfxStyleFamily.Anime_Cel;

            // Cross-family swap must be hard-rejected
            bool rejected = celProfile.ApplyTo(go, VfxStyleFamily.DarkARPG_Realistic, out string rejectWarn);
            Assert.IsFalse(rejected);
            StringAssert.Contains("HARD REJECT", rejectWarn);

            // Same-family swap must succeed
            bool accepted = celProfile.ApplyTo(go, VfxStyleFamily.Anime_Cel, out string acceptWarn);
            Assert.IsTrue(accepted);
            Assert.IsTrue(string.IsNullOrEmpty(acceptWarn));
        }

        [Test]
        public void CompositionRuleValidator_EnforcesSpatialLockRatio1_0To1_3x()
        {
            // Ratio = 2.4 / 2.0 = 1.2x -> PASS
            var good = CreateBurstRecipe("recipe_ratio_1_2x", primaryRadius: 2.0f, decalRadius: 2.4f);
            var goodReport = CompositionRuleValidator.Validate(good);
            Assert.IsTrue(goodReport.passed, "1.2x decal/primary ratio must pass Layer 4 validation.");

            // Ratio = 1.8 / 2.0 = 0.9x (< 1.0x) -> FAIL
            var tooSmall = CreateBurstRecipe("recipe_ratio_0_9x", primaryRadius: 2.0f, decalRadius: 1.8f);
            var smallReport = CompositionRuleValidator.Validate(tooSmall);
            Assert.IsFalse(smallReport.passed, "0.9x decal/primary ratio must fail Layer 4 spatial lock.");
            Assert.IsTrue(smallReport.issues.Exists(i => i.ruleCode == "L4_SPATIAL_LOCK_RATIO"));

            // Ratio = 3.2 / 2.0 = 1.6x (> 1.3x) -> FAIL
            var tooBig = CreateBurstRecipe("recipe_ratio_1_6x", primaryRadius: 2.0f, decalRadius: 3.2f);
            var bigReport = CompositionRuleValidator.Validate(tooBig);
            Assert.IsFalse(bigReport.passed, "1.6x decal/primary ratio must fail Layer 4 spatial lock.");
            Assert.IsTrue(bigReport.issues.Exists(i => i.ruleCode == "L4_SPATIAL_LOCK_RATIO"));
        }

        private VfxRecipeAsset CreateBurstRecipe(string id, float primaryRadius, float decalRadius)
        {
            var r = Track(ScriptableObject.CreateInstance<VfxRecipeAsset>());
            r.recipeId = id;
            r.archetype = VfxArchetype.Burst_Impact;
            r.lifecycleMode = VfxLifecycleMode.OneShot;
            r.styleFamily = VfxStyleFamily.DarkARPG_Realistic;
            r.modules.Add(new VfxSubEffectModule
            {
                moduleId = "primary_volume",
                category = VfxModuleCategory.Fluid_Volume_6Way,
                massRole = VfxMassRole.Primary,
                styleFamily = VfxStyleFamily.DarkARPG_Realistic,
                nominalRadius = primaryRadius
            });
            r.modules.Add(new VfxSubEffectModule
            {
                moduleId = "ground_decal",
                category = VfxModuleCategory.Ground_Decal_Overlay,
                massRole = VfxMassRole.Secondary,
                styleFamily = VfxStyleFamily.DarkARPG_Realistic,
                nominalRadius = decalRadius
            });
            return r;
        }
    }
}
