using System;
using UnityEngine;

namespace VFXForge.Core.Layer5
{
    /// <summary>
    /// Optional interface for deterministic sub-drivers that react to dynamic runtime surface impact data.
    /// </summary>
    public interface IImpactContextReceiver
    {
        void ApplyImpactContext(in VfxImpactContext impact);
    }

    /// <summary>
    /// Optional interface for deterministic sub-drivers that react to spawn/trajectory context.
    /// </summary>
    public interface ISpawnContextReceiver
    {
        void ApplySpawnContext(in VfxSpawnContext spawn);
    }

    /// <summary>
    /// Zero-GC runtime surface impact payload passed from gameplay code (RaycastHit / Collision / Skill System)
    /// into VFX-Forge. Enables decals, 6-Way smoke bursts, and spark sprays to adapt automatically to vertical walls,
    /// 45-degree slopes, flat ground, or ceilings without hardcoded angles or heights.
    /// </summary>
    [Serializable]
    public struct VfxImpactContext
    {
        /// <summary>World-space impact point on the struck surface.</summary>
        public Vector3 HitPoint;

        /// <summary>Outward world-space surface normal at HitPoint (e.g. (-1,0,0) wall, (-0.71,0.71,0) slope, (0,1,0) ground).</summary>
        public Vector3 HitNormal;

        /// <summary>Unit incoming velocity/ray direction of the projectile or strike (pointing toward HitPoint).</summary>
        public Vector3 IncomingDirection;

        /// <summary>Optional Transform of the struck object (for moving targets).</summary>
        public Transform HitTransform;

        /// <summary>Optional Collider of the struck surface.</summary>
        public Collider HitCollider;

        /// <summary>Default normal offset (meters) to prevent Z-fighting on flush surface decals (default 0.02m).</summary>
        public float SurfaceOffset;

        /// <summary>
        /// One-line factory from Unity Physics.Raycast / RaycastHit. Zero GC allocation.
        /// </summary>
        public static VfxImpactContext FromRaycastHit(
            RaycastHit hit,
            Vector3 incomingDirection,
            float surfaceOffset = 0.02f)
        {
            Vector3 n = hit.normal.sqrMagnitude > 1e-6f ? hit.normal.normalized : Vector3.up;
            Vector3 inc = incomingDirection.sqrMagnitude > 1e-6f ? incomingDirection.normalized : -n;
            return new VfxImpactContext
            {
                HitPoint = hit.point,
                HitNormal = n,
                IncomingDirection = inc,
                HitTransform = hit.transform,
                HitCollider = hit.collider,
                SurfaceOffset = surfaceOffset
            };
        }

        /// <summary>
        /// One-line factory from Unity OnCollisionEnter(Collision). Uses GetContact(0) for zero GC allocation.
        /// </summary>
        public static VfxImpactContext FromCollision(
            Collision collision,
            Vector3 incomingDirection,
            float surfaceOffset = 0.02f)
        {
            Vector3 point = Vector3.zero;
            Vector3 normal = Vector3.up;
            Transform tr = null;
            Collider col = null;

            if (collision != null)
            {
                tr = collision.transform;
                col = collision.collider;
                if (collision.contactCount > 0)
                {
                    ContactPoint cp = collision.GetContact(0);
                    point = cp.point;
                    normal = cp.normal.sqrMagnitude > 1e-6f ? cp.normal.normalized : Vector3.up;
                }
                else if (tr != null)
                {
                    point = tr.position;
                }
            }

            Vector3 inc = incomingDirection.sqrMagnitude > 1e-6f ? incomingDirection.normalized : -normal;
            return new VfxImpactContext
            {
                HitPoint = point,
                HitNormal = normal,
                IncomingDirection = inc,
                HitTransform = tr,
                HitCollider = col,
                SurfaceOffset = surfaceOffset
            };
        }

        /// <summary>
        /// Direct factory for deterministic tests, scripted events, or custom hit solvers.
        /// </summary>
        public static VfxImpactContext Create(
            Vector3 hitPoint,
            Vector3 hitNormal,
            Vector3 incomingDirection,
            float surfaceOffset = 0.02f,
            Transform hitTransform = null,
            Collider hitCollider = null)
        {
            Vector3 n = hitNormal.sqrMagnitude > 1e-6f ? hitNormal.normalized : Vector3.up;
            Vector3 inc = incomingDirection.sqrMagnitude > 1e-6f ? incomingDirection.normalized : -n;
            return new VfxImpactContext
            {
                HitPoint = hitPoint,
                HitNormal = n,
                IncomingDirection = inc,
                HitTransform = hitTransform,
                HitCollider = hitCollider,
                SurfaceOffset = surfaceOffset
            };
        }

        public Vector3 GetSafeNormal()
        {
            return HitNormal.sqrMagnitude > 1e-6f ? HitNormal.normalized : Vector3.up;
        }

        public Vector3 GetSafeIncomingDirection()
        {
            if (IncomingDirection.sqrMagnitude > 1e-6f)
            {
                return IncomingDirection.normalized;
            }
            return -GetSafeNormal();
        }

        public Vector3 GetOffsetPoint()
        {
            return HitPoint + GetSafeNormal() * SurfaceOffset;
        }

        public Vector3 GetOffsetPoint(float overrideNormalOffset)
        {
            return HitPoint + GetSafeNormal() * overrideNormalOffset;
        }

        /// <summary>
        /// Computes a stable orthonormal surface basis where local +Y strictly aligns with HitNormal
        /// and local XZ plane lies flush on the struck surface. Safely handles ground/ceiling degeneracy
        /// (abs(dot(n, up)) > 0.99) without gimbal lock.
        /// </summary>
        public Quaternion GetSurfaceRotation()
        {
            Vector3 n = GetSafeNormal();
            Vector3 tangentForward;

            if (Mathf.Abs(Vector3.Dot(n, Vector3.up)) > 0.99f)
            {
                Vector3 projected = Vector3.ProjectOnPlane(GetSafeIncomingDirection(), n);
                tangentForward = projected.sqrMagnitude > 1e-4f ? projected.normalized : Vector3.forward;
            }
            else
            {
                Vector3 projectedUp = Vector3.ProjectOnPlane(Vector3.up, n);
                tangentForward = projectedUp.sqrMagnitude > 1e-4f ? projectedUp.normalized : Vector3.forward;
            }

            return Quaternion.LookRotation(tangentForward, n);
        }

        /// <summary>
        /// Convenience rotation for Unity PrimitiveType.Quad decals (whose front face normal is local -Z):
        /// aligns the Quad's front normal (-Z) strictly outward along HitNormal so Cull Back renders only the exterior face.
        /// </summary>
        public Quaternion GetQuadSurfaceRotation()
        {
            return GetSurfaceRotation() * Quaternion.Euler(90f, 0f, 0f);
        }

        /// <summary>
        /// Computes physical reflection direction of IncomingDirection across HitNormal.
        /// </summary>
        public Vector3 GetReflectionDirection()
        {
            Vector3 n = GetSafeNormal();
            Vector3 inc = GetSafeIncomingDirection();
            Vector3 refl = Vector3.Reflect(inc, n);
            return refl.sqrMagnitude > 1e-6f ? refl.normalized : n;
        }

        /// <summary>
        /// Computes primary outward hemisphere spray axis:
        /// normalize(HitNormal * 0.72f + Reflect(IncomingDir, HitNormal) * 0.28f).
        /// </summary>
        public Vector3 GetHemisphereBurstDirection()
        {
            Vector3 n = GetSafeNormal();
            Vector3 refl = GetReflectionDirection();
            Vector3 blended = n * 0.72f + refl * 0.28f;
            return blended.sqrMagnitude > 1e-6f ? blended.normalized : n;
        }

        /// <summary>
        /// Computes rotation whose local +Z (Unity ParticleSystem Cone/Hemisphere axis) aligns with
        /// GetHemisphereBurstDirection(), safely avoiding gimbal lock for vertical hits.
        /// </summary>
        public Quaternion GetHemisphereBurstRotation()
        {
            Vector3 dir = GetHemisphereBurstDirection();
            Vector3 upRef = Mathf.Abs(Vector3.Dot(dir, Vector3.up)) > 0.99f ? Vector3.forward : Vector3.up;
            return Quaternion.LookRotation(dir, upRef);
        }
    }

    /// <summary>
    /// Zero-GC runtime spawn context passed from gameplay code to initialize origin, target, travel direction,
    /// optional socket attachment, and optional pre-resolved impact context.
    /// </summary>
    [Serializable]
    public struct VfxSpawnContext
    {
        public Vector3 OriginPoint;
        public Vector3 TargetPoint;
        public Vector3 ForwardDirection;
        public VfxImpactContext Impact;
        public bool HasImpact;
        public Transform AttachSocket;

        public Vector3 GetSafeForward()
        {
            if (ForwardDirection.sqrMagnitude > 1e-6f) return ForwardDirection.normalized;
            Vector3 delta = TargetPoint - OriginPoint;
            if (delta.sqrMagnitude > 1e-6f) return delta.normalized;
            return Vector3.forward;
        }

        public static VfxSpawnContext FromOrigin(
            Vector3 originPoint,
            Vector3 forwardDirection,
            Transform attachSocket = null)
        {
            Vector3 fwd = forwardDirection.sqrMagnitude > 1e-6f ? forwardDirection.normalized : Vector3.forward;
            return new VfxSpawnContext
            {
                OriginPoint = originPoint,
                TargetPoint = originPoint + fwd,
                ForwardDirection = fwd,
                HasImpact = false,
                AttachSocket = attachSocket
            };
        }

        public static VfxSpawnContext FromProjectileImpact(
            Vector3 originPoint,
            in VfxImpactContext impact,
            Transform attachSocket = null)
        {
            Vector3 delta = impact.HitPoint - originPoint;
            Vector3 fwd = delta.sqrMagnitude > 1e-6f ? delta.normalized : impact.GetSafeIncomingDirection();
            return new VfxSpawnContext
            {
                OriginPoint = originPoint,
                TargetPoint = impact.HitPoint,
                ForwardDirection = fwd,
                Impact = impact,
                HasImpact = true,
                AttachSocket = attachSocket
            };
        }

        public static VfxSpawnContext FromSurfaceImpact(
            in VfxImpactContext impact,
            Transform attachSocket = null)
        {
            return new VfxSpawnContext
            {
                OriginPoint = impact.HitPoint,
                TargetPoint = impact.HitPoint,
                ForwardDirection = impact.GetSafeNormal(),
                Impact = impact,
                HasImpact = true,
                AttachSocket = attachSocket
            };
        }
    }
}
