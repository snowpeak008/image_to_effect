using UnityEngine;

namespace VFXForge.Core.Layer5
{
    /// <summary>
    /// VFX-Forge 玩法程序标准静态入口（零 GC 结构体传参）。
    /// Standard static entry points for gameplay programmers to drive VFX-Forge effects
    /// directly from Unity Physics.Raycast / OnCollisionEnter without hardcoded angles or floor coordinates.
    /// </summary>
    public static class VfxForgeRuntime
    {
        /// <summary>
        /// 在物理射线命中表面立即播放贴面特效（自动贴合垂直墙面 / 45°斜坡 / 水平地面 / 天花板）。
        /// Plays a surface-aligned VFX immediately at a RaycastHit point and normal.
        /// </summary>
        /// <param name="director">目标特效的 VfxDirectorController / Target director controller.</param>
        /// <param name="hit">Unity Physics.Raycast 返回的命中信息 / RaycastHit from Unity physics.</param>
        /// <param name="incomingDir">攻击或弹道入射方向 / Incoming attack or projectile direction.</param>
        /// <param name="surfaceOffset">沿法线防 Z-fighting 微偏移（默认 0.02m）/ Normal bias to prevent Z-fighting.</param>
        public static void PlayAtSurface(
            VfxDirectorController director,
            RaycastHit hit,
            Vector3 incomingDir,
            float surfaceOffset = 0.02f)
        {
            if (director == null) return;
            VfxImpactContext impact = VfxImpactContext.FromRaycastHit(hit, incomingDir, surfaceOffset);
            PlayAtSurface(director, in impact);
        }

        /// <summary>
        /// 使用已构造的 VfxImpactContext 立即在受击表面播放特效（零 GC）。
        /// Plays a surface-aligned VFX using a pre-built VfxImpactContext (zero GC).
        /// </summary>
        public static void PlayAtSurface(
            VfxDirectorController director,
            in VfxImpactContext impact)
        {
            if (director == null) return;
            VfxSpawnContext spawn = VfxSpawnContext.FromSurfaceImpact(in impact);
            director.ApplySpawnContext(in spawn);
            director.Play();
        }

        /// <summary>
        /// 将三段式弹道特效（Cast -> Travel -> Impact）一行绑定到发射点与真实 Physics.Raycast 命中表面。
        /// Binds a 3-stage projectile VFX (Cast -> Travel -> Impact) from an origin point to a real Physics.Raycast hit surface.
        /// Does not auto-call Play() so callers can either Play() in runtime or SimulateAt(t) in deterministic capture.
        /// </summary>
        /// <param name="director">弹道特效的 VfxDirectorController / Projectile director controller.</param>
        /// <param name="origin">世界空间发射起点 / World-space launch origin.</param>
        /// <param name="hit">真实物理射线命中结果（含墙面/斜坡/地面坐标与法线）/ Real Physics.Raycast hit.</param>
        /// <param name="surfaceOffset">沿法线防 Z-fighting 微偏移（默认 0.02m）/ Normal offset against Z-fighting.</param>
        public static void BindProjectileRay(
            VfxDirectorController director,
            Vector3 origin,
            RaycastHit hit,
            float surfaceOffset = 0.02f)
        {
            if (director == null) return;
            Vector3 incoming = hit.point - origin;
            Vector3 incomingDir = incoming.sqrMagnitude > 1e-6f ? incoming.normalized : -hit.normal;
            VfxImpactContext impact = VfxImpactContext.FromRaycastHit(hit, incomingDir, surfaceOffset);
            BindProjectileImpact(director, origin, in impact);
        }

        /// <summary>
        /// 将弹道特效绑定到发射点与 VfxImpactContext（零 GC 传参，适用于 OnCollisionEnter 或自定义弹道解算）。
        /// Binds a projectile VFX to an origin point and VfxImpactContext (zero GC).
        /// </summary>
        public static void BindProjectileImpact(
            VfxDirectorController director,
            Vector3 origin,
            in VfxImpactContext impact)
        {
            if (director == null) return;
            VfxSpawnContext spawn = VfxSpawnContext.FromProjectileImpact(origin, in impact);
            director.ApplySpawnContext(in spawn);
        }
    }
}
