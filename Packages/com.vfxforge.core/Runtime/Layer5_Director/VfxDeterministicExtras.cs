using UnityEngine;
using VFXForge.Core.Layer2;

namespace VFXForge.Core.Layer5
{
    /// <summary>
    /// Deterministic Ribbon Trail driver for Cast -> Travel -> Impact projectiles.
    /// Produces smooth, zero-jitter tapered trails in both EditMode batchmode capture and PlayMode,
    /// and reacts dynamically to VfxSpawnContext (OriginPoint -> TargetPoint).
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public class VfxDeterministicTrailDriver : MonoBehaviour, IDeterministicVfxSubDriver, ISpawnContextReceiver
    {
        public Vector3 startWorldPos = new Vector3(-2.2f, 1.1f, 0f);
        public Vector3 endWorldPos = new Vector3(2.2f, 1.1f, 0f);
        public float trailLengthMeters = 2.1f;
        public float headWidth = 0.36f;
        public float tailWidth = 0.02f;
        public float waveAmplitude = 0.06f;
        public int segments = 18;
        public AnimationCurve travelCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        private LineRenderer _line;

        public void ApplySpawnContext(in VfxSpawnContext spawn)
        {
            startWorldPos = spawn.OriginPoint;
            endWorldPos = spawn.TargetPoint;
        }

        public void EvaluateAt(float globalTime, float localTime, float normalizedLocalTime, bool isActive)
        {
            if (_line == null) _line = GetComponent<LineRenderer>();
            if (_line == null) return;

            _line.enabled = isActive;
            if (!isActive) return;

            float headT = travelCurve != null ? travelCurve.Evaluate(normalizedLocalTime) : normalizedLocalTime;
            Vector3 dir = endWorldPos - startWorldPos;
            float totalDist = Mathf.Max(0.01f, dir.magnitude);
            Vector3 dirNorm = dir / totalDist;
            Vector3 perp = Vector3.Cross(dirNorm, Vector3.up);
            if (perp.sqrMagnitude < 0.01f) perp = Vector3.Cross(dirNorm, Vector3.forward);
            perp.Normalize();
            Vector3 orthoUp = Vector3.Cross(perp, dirNorm).normalized;

            float headDist = totalDist * Mathf.Clamp01(headT);
            float tailDist = Mathf.Max(0f, headDist - trailLengthMeters);

            int count = Mathf.Max(4, segments);
            _line.positionCount = count;
            _line.useWorldSpace = true;
            _line.widthCurve = new AnimationCurve(
                new Keyframe(0f, tailWidth),
                new Keyframe(0.75f, headWidth * 0.72f),
                new Keyframe(1f, headWidth)
            );

            for (int i = 0; i < count; i++)
            {
                float frac = i / (float)(count - 1);
                float d = Mathf.Lerp(tailDist, headDist, frac);
                float wave = Mathf.Sin(frac * 9.5f - globalTime * 22f) * waveAmplitude * (1f - frac);
                float lift = Mathf.Cos(frac * 7.2f - globalTime * 18f) * waveAmplitude * 0.6f * (1f - frac);
                Vector3 pos = startWorldPos + dirNorm * d + perp * wave + orthoUp * lift;
                _line.SetPosition(i, pos);
            }
        }
    }

    /// <summary>
    /// Deterministic crossed-ribbon lightning arc driver using the 4x1 branching plasma strip texture.
    /// Connects a start point to a moving projectile target along any 3D flight axis (horizontal, sloped, or downward).
    /// </summary>
    public class VfxDeterministicStripArcDriver : MonoBehaviour, IDeterministicVfxSubDriver, ISpawnContextReceiver
    {
        public Vector3 fixedStartWorld = new Vector3(-2.2f, 1.1f, 0f);
        public Transform dynamicEndTarget;
        public float maxArcSpan = 2.8f;
        public float stripWidth = 0.65f;
        public float flipFps = 20f;

        private Renderer[] _renderers;
        private MaterialPropertyBlock _mpb;
        private static readonly int UvTilingOffsetId = Shader.PropertyToID("_UVTilingOffset");
        private static readonly int OpacityId = Shader.PropertyToID("_Opacity");

        public void ApplySpawnContext(in VfxSpawnContext spawn)
        {
            fixedStartWorld = spawn.OriginPoint;
        }

        public void EvaluateAt(float globalTime, float localTime, float normalizedLocalTime, bool isActive)
        {
            if (_renderers == null) _renderers = GetComponentsInChildren<Renderer>(true);
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            if (!isActive || dynamicEndTarget == null) return;

            Vector3 pEnd = dynamicEndTarget.position;
            Vector3 toEnd = pEnd - fixedStartWorld;
            float dist = toEnd.magnitude;
            if (dist < 0.15f)
            {
                transform.localScale = Vector3.zero;
                return;
            }

            Vector3 dir = toEnd / dist;
            float span = Mathf.Min(dist, maxArcSpan);
            Vector3 pStart = pEnd - dir * span;
            Vector3 mid = (pStart + pEnd) * 0.5f;

            transform.position = mid;
            // Full 3D alignment: map local +X strictly onto arbitrary 3D flight direction (horizontal, 45deg ramp, or steep downward ground hit)
            Vector3 upRef = Mathf.Abs(Vector3.Dot(dir, Vector3.up)) > 0.99f ? Vector3.forward : Vector3.up;
            transform.rotation = Quaternion.LookRotation(dir, upRef) * Quaternion.Euler(0f, -90f, 0f);
            transform.localScale = new Vector3(span, stripWidth, stripWidth);

            int rowIdx = Mathf.FloorToInt(localTime * Mathf.Max(1f, flipFps)) % 4;
            float fade = normalizedLocalTime > 0.85f ? Mathf.Clamp01(1f - (normalizedLocalTime - 0.85f) / 0.15f) : 1f;
            float pulse = 0.85f + 0.35f * Mathf.Abs(Mathf.Sin(localTime * 38f));

            for (int i = 0; i < _renderers.Length; i++)
            {
                var r = _renderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetVector(UvTilingOffsetId, new Vector4(1f, 0.25f, 0f, ((rowIdx + i) % 4) * 0.25f));
                _mpb.SetFloat(OpacityId, 1.35f * fade * pulse);
                r.SetPropertyBlock(_mpb);
            }
        }
    }

    /// <summary>
    /// Deterministic driver for nullsoftware/UnityLightning raymarching bolt shader.
    /// Allows deterministic batchmode capture of original and enhanced 3D lightning bolts.
    /// </summary>
    [RequireComponent(typeof(MeshRenderer))]
    public class VfxDeterministicLightningDriver : MonoBehaviour, IDeterministicVfxSubDriver, ISpawnContextReceiver
    {
        public Vector3 fixedStartWorld = new Vector3(-2.2f, 1.1f, 0f);
        public Vector3 fixedEndWorld = new Vector3(2.2f, 1.1f, 0f);
        public Transform dynamicStartTarget;
        public Transform dynamicEndTarget;
        public float boltRadius = 0.025f;
        public float glowRadius = 0.032f;
        public float glowIntensity = 0.95f;
        public float noiseScale = 0.95f;
        public float noiseAmplitude = 0.32f;
        public float noiseScrollSpeed = 14.0f;
        public bool staticOriginalMode = false;

        private MeshRenderer _renderer;

        private static readonly int StartPosId = Shader.PropertyToID("_StartPos");
        private static readonly int EndPosId = Shader.PropertyToID("_EndPos");
        private static readonly int ProgressId = Shader.PropertyToID("_Progress");
        private static readonly int BoltRadiusId = Shader.PropertyToID("_BoltRadius");
        private static readonly int GlowRadiusId = Shader.PropertyToID("_GlowRadius");
        private static readonly int GlowIntensityId = Shader.PropertyToID("_GlowIntensity");
        private static readonly int NoiseScaleId = Shader.PropertyToID("_NoiseScale");
        private static readonly int NoiseOffsetId = Shader.PropertyToID("_NoiseOffset");
        private static readonly int NoiseAmplitudeId = Shader.PropertyToID("_NoiseAmplitude");

        public void ApplySpawnContext(in VfxSpawnContext spawn)
        {
            fixedStartWorld = spawn.OriginPoint;
            fixedEndWorld = spawn.TargetPoint;
        }

        public void EvaluateAt(float globalTime, float localTime, float normalizedLocalTime, bool isActive)
        {
            if (_renderer == null) _renderer = GetComponent<MeshRenderer>();
            if (_renderer == null || _renderer.sharedMaterial == null) return;

            _renderer.enabled = isActive;
            if (!isActive) return;

            Vector3 p0 = dynamicStartTarget != null ? dynamicStartTarget.position : fixedStartWorld;
            Vector3 p1 = dynamicEndTarget != null ? dynamicEndTarget.position : fixedEndWorld;

            // Keep bounding box spanning start->end so raymarched quad/box covers full bolt
            Vector3 center = (p0 + p1) * 0.5f;
            float span = Mathf.Max(1.0f, Vector3.Distance(p0, p1));
            transform.position = center;
            transform.localScale = new Vector3(span + 2.0f, span + 2.0f, span + 2.0f);

            float progress = staticOriginalMode
                ? Mathf.Clamp01(normalizedLocalTime * 4.0f)
                : Mathf.Clamp01(normalizedLocalTime * 3.5f);
            float fadeOut = staticOriginalMode
                ? (normalizedLocalTime > 0.78f ? Mathf.Clamp01(1f - (normalizedLocalTime - 0.78f) / 0.22f) : 1f)
                : (normalizedLocalTime > 0.85f ? Mathf.Clamp01(1f - (normalizedLocalTime - 0.85f) / 0.15f) : 1f);

            var mat = _renderer.sharedMaterial;
            mat.SetVector(StartPosId, p0);
            mat.SetVector(EndPosId, p1);
            mat.SetFloat(ProgressId, progress);
            mat.SetFloat(BoltRadiusId, boltRadius * fadeOut);
            mat.SetFloat(GlowRadiusId, glowRadius * fadeOut);
            mat.SetFloat(GlowIntensityId, glowIntensity);
            mat.SetFloat(NoiseScaleId, noiseScale);
            mat.SetFloat(NoiseOffsetId, 5.2f + globalTime * noiseScrollSpeed);
            mat.SetFloat(NoiseAmplitudeId, noiseAmplitude);
        }
    }

    /// <summary>
    /// Phase 2C-2 deterministic normal-aligned volumetric burst driver (ImpactNormalBurst).
    /// Supports cylindrical NormalAxisLocked billboarding (locking local +Y 100% onto HitNormal)
    /// and exact flipbookOriginUvY base-pivot anchoring so 6-Way impact plumes erupt strictly along
    /// HitNormal from the scorch crater center on vertical walls (-X), 45-degree slopes, or flat ground (+Y).
    /// </summary>
    public class VfxDeterministicNormalBurstDriver : MonoBehaviour, IDeterministicVfxSubDriver, IImpactContextReceiver
    {
        public VfxBillboardMode billboardMode = VfxBillboardMode.NormalAxisLocked;
        [Range(0f, 1f)] public float flipbookOriginUvY = 0.21f;
        public float normalPivotBias = 0.04f;
        public float baseNormalOffset = 0.24f;
        public float outwardDriftMeters = 0.16f;
        public float lateThermalUpdraft = 0.14f;
        public float thermalUpdraftMeters = 0.04f;
        public bool faceCamera = true;
        public Camera targetCamera;

        private VfxImpactContext _impact;
        private bool _hasImpact;

        public void ApplyImpactContext(in VfxImpactContext impact)
        {
            _impact = impact;
            _hasImpact = true;
            ApplyAtNormalizedTime(0f);
        }

        public void EvaluateAt(float globalTime, float localTime, float normalizedLocalTime, bool isActive)
        {
            if (!isActive || !_hasImpact) return;
            ApplyAtNormalizedTime(normalizedLocalTime);
        }

        /// <summary>
        /// Authoritative shared math for NormalAxisLocked / SurfacePlaneAligned / CameraFacingWorldUp impact bursts.
        /// </summary>
        public static void ApplyNormalBurstTransform(
            Transform target,
            in VfxImpactContext impact,
            float normalizedLocalTime,
            VfxBillboardMode mode,
            float originUvY,
            float pivotBias,
            float legacyNormalOffset,
            float driftMeters,
            float lateUpdraftMeters,
            float legacyUpdraftMeters,
            bool shouldFaceCamera,
            Camera cam)
        {
            if (target == null) return;

            Vector3 axisUp = impact.GetSafeNormal(); // 100% locked to HitNormal (wall=-X, 45deg slope=(-0.71,0.71,0), ground=+Y)
            float clampedU = Mathf.Clamp01(normalizedLocalTime);
            float easeOut = 1f - (1f - clampedU) * (1f - clampedU);
            float horizontalFactor = 1f - Mathf.Clamp01(Vector3.Dot(axisUp, Vector3.up));

            switch (mode)
            {
                case VfxBillboardMode.NormalAxisLocked:
                {
                    // 1) Pin the flipbook eruption origin (originUvY) onto HitPoint using live world Quad height (lossyScale.y)
                    float quadHeight = Mathf.Abs(target.lossyScale.y);
                    if (quadHeight < 1e-4f) quadHeight = Mathf.Abs(target.localScale.y);
                    float pivotAlongNormal = (0.5f - Mathf.Clamp01(originUvY)) * quadHeight;

                    // 2) Strictly along HitNormal during early blast [0, 0.45]; subtle late thermal updraft only in cooling smoke > 0.45
                    float lateBuoyancy = Mathf.SmoothStep(0.45f, 1.0f, clampedU);
                    Vector3 updraftVec = Vector3.up * (lateUpdraftMeters * lateBuoyancy * horizontalFactor);

                    target.position = impact.HitPoint
                        + axisUp * (pivotBias + pivotAlongNormal + driftMeters * easeOut)
                        + updraftVec;

                    // 3) Cylindrical billboard: local +Y strictly locked to axisUp (= HitNormal), local -Z (Unity Quad front) faces camera
                    Camera activeCam = cam != null ? cam : Camera.main;
                    if (shouldFaceCamera && activeCam != null)
                    {
                        Vector3 toCam = activeCam.transform.position - target.position;
                        Vector3 forwardToCam = Vector3.ProjectOnPlane(toCam, axisUp);
                        if (forwardToCam.sqrMagnitude < 1e-4f)
                        {
                            Vector3 fallback = Mathf.Abs(Vector3.Dot(axisUp, Vector3.up)) > 0.95f ? Vector3.forward : Vector3.up;
                            forwardToCam = Vector3.ProjectOnPlane(fallback, axisUp);
                        }
                        forwardToCam.Normalize();
                        // Unity built-in Quad front face is local -Z, so LookRotation(-forwardToCam, axisUp) aims front face at camera with local +Y == HitNormal
                        target.rotation = Quaternion.LookRotation(-forwardToCam, axisUp);
                    }
                    break;
                }

                case VfxBillboardMode.SurfacePlaneAligned:
                {
                    target.SetPositionAndRotation(
                        impact.HitPoint + axisUp * (pivotBias + driftMeters * easeOut),
                        impact.GetQuadSurfaceRotation());
                    break;
                }

                default: // VfxBillboardMode.CameraFacingWorldUp (radial flashes / ambient clouds)
                {
                    float updraft = legacyUpdraftMeters * (0.35f + 0.65f * horizontalFactor);
                    target.position = impact.HitPoint
                        + axisUp * (legacyNormalOffset + driftMeters * easeOut)
                        + Vector3.up * (updraft * clampedU);

                    Camera activeCam = cam != null ? cam : Camera.main;
                    if (shouldFaceCamera && activeCam != null)
                    {
                        target.LookAt(activeCam.transform.position, Vector3.up);
                        target.Rotate(0f, 180f, 0f);
                    }
                    break;
                }
            }
        }

        private void ApplyAtNormalizedTime(float u)
        {
            ApplyNormalBurstTransform(
                transform,
                in _impact,
                u,
                billboardMode,
                flipbookOriginUvY,
                normalPivotBias,
                baseNormalOffset,
                outwardDriftMeters,
                lateThermalUpdraft,
                thermalUpdraftMeters,
                faceCamera,
                targetCamera);
        }
    }

    /// <summary>
    /// Phase 2C deterministic impact spark/debris hemisphere spray driver (ImpactReflectHemisphere).
    /// Aligns ParticleSystem emission along normalize(HitNormal * 0.72 + Reflect(IncomingDir, HitNormal) * 0.28)
    /// and binds an invisible bounce plane flush with the hit surface so sparks spray cleanly outward and never penetrate walls.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class VfxDeterministicImpactSparksDriver : MonoBehaviour, IDeterministicVfxSubDriver, IImpactContextReceiver
    {
        public float normalOffset = 0.08f;
        public float coneAngleDegrees = 56f;
        public float emitterRadius = 0.14f;
        public bool enableSurfaceBouncePlane = true;

        private ParticleSystem _ps;
        private Transform _bouncePlaneTransform;
        private VfxImpactContext _impact;
        private bool _hasImpact;

        public void ApplyImpactContext(in VfxImpactContext impact)
        {
            _impact = impact;
            _hasImpact = true;
            ConfigureParticleSystem();
        }

        public void EvaluateAt(float globalTime, float localTime, float normalizedLocalTime, bool isActive)
        {
            if (!_hasImpact) return;
            if (_ps == null) _ps = GetComponent<ParticleSystem>();
            // Keep transform locked to outward reflection hemisphere before ParticleSystem.Simulate runs
            transform.SetPositionAndRotation(
                _impact.GetOffsetPoint(Mathf.Max(0.06f, normalOffset)),
                _impact.GetHemisphereBurstRotation());
            if (_bouncePlaneTransform != null)
            {
                _bouncePlaneTransform.SetPositionAndRotation(
                    _impact.GetOffsetPoint(0.02f),
                    _impact.GetSurfaceRotation());
            }
        }

        private void ConfigureParticleSystem()
        {
            if (_ps == null) _ps = GetComponent<ParticleSystem>();
            if (_ps == null) return;

            transform.SetPositionAndRotation(
                _impact.GetOffsetPoint(Mathf.Max(0.06f, normalOffset)),
                _impact.GetHemisphereBurstRotation());

            var main = _ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var shape = _ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = coneAngleDegrees;
            shape.radius = emitterRadius;
            shape.radiusThickness = 0.85f;
            shape.rotation = Vector3.zero; // Local +Z already aligned to GetHemisphereBurstDirection()

            if (enableSurfaceBouncePlane)
            {
                if (_bouncePlaneTransform == null)
                {
                    var planeGo = new GameObject("ImpactSurfaceBouncePlane");
                    planeGo.transform.SetParent(transform.parent != null ? transform.parent : transform, false);
                    _bouncePlaneTransform = planeGo.transform;
                }
                _bouncePlaneTransform.SetPositionAndRotation(
                    _impact.GetOffsetPoint(0.02f),
                    _impact.GetSurfaceRotation());

                var col = _ps.collision;
                col.enabled = true;
                col.type = ParticleSystemCollisionType.Planes;
                col.SetPlane(0, _bouncePlaneTransform);
                col.bounce = 0.42f;
                col.dampen = 0.25f;
                col.lifetimeLoss = 0.08f;
            }
        }
    }

    /// <summary>
    /// Lightweight deterministic billboard orientation helper so child flare quads
    /// (e.g. projectile nose orb) always face the active camera regardless of parent 3D travel rotation.
    /// </summary>
    public class VfxBillboardFacingDriver : MonoBehaviour, IDeterministicVfxSubDriver
    {
        public Camera targetCamera;

        public void EvaluateAt(float globalTime, float localTime, float normalizedLocalTime, bool isActive)
        {
            if (!isActive) return;
            Camera cam = targetCamera != null ? targetCamera : Camera.main;
            if (cam == null) return;
            transform.LookAt(cam.transform.position, Vector3.up);
            transform.Rotate(0f, 180f, 0f);
        }
    }
}
