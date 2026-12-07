using UnityEngine;
using VFXForge.Core.Layer2;
using VFXForge.Core.Layer3;

namespace VFXForge.Core.Layer5
{
    /// <summary>
    /// One-stop static runtime facade for VFX-Forge (v2.0).
    /// Enables gameplay programmers and AI coding assistants to register, prewarm, spawn, steer,
    /// apply platform quality presets, and discover all 64 self-describing VFX parameters in a single line of zero-GC C#.
    /// </summary>
    public static class VfxForge
    {
        private static VfxPoolManager _poolManager;
        private static bool _ownsPoolObject;

        /// <summary>
        /// Active <see cref="VfxPoolManager"/> backing all <see cref="VfxForge"/> static calls.
        /// Lazily spawns a persistent pool host if none has been explicitly injected.
        /// </summary>
        public static VfxPoolManager Pool => EnsurePoolManager();

        /// <summary>
        /// Injects a custom scene-managed <see cref="VfxPoolManager"/> (optional; useful for DI or unit tests).
        /// </summary>
        public static void SetPoolManager(VfxPoolManager manager)
        {
            _poolManager = manager;
            _ownsPoolObject = false;
        }

        /// <summary>
        /// Clears pools and destroys the auto-created runtime pool host (primarily for EditMode/PlayMode unit tests).
        /// </summary>
        public static void ResetRuntimeForTests()
        {
            if (_poolManager != null)
            {
                _poolManager.ClearAllPools();
                if (_ownsPoolObject)
                {
                    if (Application.isPlaying)
                    {
                        UnityEngine.Object.Destroy(_poolManager.gameObject);
                    }
                    else
                    {
                        UnityEngine.Object.DestroyImmediate(_poolManager.gameObject);
                    }
                }
            }
            _poolManager = null;
            _ownsPoolObject = false;
        }

        public static void RegisterRecipe(
            string recipeId,
            GameObject prefab,
            VfxRecipeAsset recipe = null,
            int prewarmCount = 0,
            int maxPoolSize = 64)
        {
            EnsurePoolManager().RegisterRecipe(recipeId, prefab, recipe, prewarmCount, maxPoolSize);
        }

        public static void UnregisterRecipe(string recipeId, bool destroyInstances = true)
        {
            if (_poolManager == null) return;
            _poolManager.UnregisterRecipe(recipeId, destroyInstances);
        }

        public static void Prewarm(string recipeId, int count)
        {
            EnsurePoolManager().Prewarm(recipeId, count);
        }

        /// <summary>
        /// Spawns and plays a pooled VFX using an explicit <see cref="VfxSpawnContext"/> and sparse <see cref="VfxParameterBlock"/> overrides.
        /// </summary>
        public static VfxHandle Play(
            string recipeId,
            in VfxSpawnContext spawn,
            in VfxParameterBlock overrides)
        {
            return EnsurePoolManager().Acquire(recipeId, in spawn, in overrides, autoPlay: true);
        }

        /// <summary>
        /// Spawns and plays a pooled VFX with default parameters.
        /// </summary>
        public static VfxHandle Play(string recipeId, in VfxSpawnContext spawn)
        {
            VfxParameterBlock empty = default;
            return EnsurePoolManager().Acquire(recipeId, in spawn, in empty, autoPlay: true);
        }

        /// <summary>
        /// Spawns a surface-aligned VFX directly at a Unity Physics <see cref="RaycastHit"/> (vertical wall / 45-degree slope / ground / ceiling).
        /// </summary>
        public static VfxHandle PlayAtSurface(
            string recipeId,
            RaycastHit hit,
            Vector3 incomingDir,
            in VfxParameterBlock overrides)
        {
            float surfaceOffset = overrides.HasOverride(VfxParameterMask.SurfaceOffsetMeters)
                ? overrides.surfaceOffsetMeters
                : 0.02f;
            VfxImpactContext impact = VfxImpactContext.FromRaycastHit(hit, incomingDir, surfaceOffset);
            return PlayAtSurface(recipeId, in impact, in overrides);
        }

        /// <summary>
        /// Spawns a surface-aligned VFX directly at a pre-constructed <see cref="VfxImpactContext"/> (zero GC).
        /// </summary>
        public static VfxHandle PlayAtSurface(
            string recipeId,
            in VfxImpactContext impact,
            in VfxParameterBlock overrides)
        {
            VfxSpawnContext spawn = VfxSpawnContext.FromSurfaceImpact(in impact);
            return EnsurePoolManager().Acquire(recipeId, in spawn, in overrides, autoPlay: true);
        }

        /// <summary>
        /// Spawns a 3-stage projectile VFX (Cast -> Travel -> Impact) bound to a launch origin and Unity Physics <see cref="RaycastHit"/>.
        /// </summary>
        public static VfxHandle PlayProjectile(
            string recipeId,
            Vector3 origin,
            RaycastHit hit,
            in VfxParameterBlock overrides)
        {
            Vector3 incoming = hit.point - origin;
            Vector3 incomingDir = incoming.sqrMagnitude > 1e-6f ? incoming.normalized : -hit.normal;
            float surfaceOffset = overrides.HasOverride(VfxParameterMask.SurfaceOffsetMeters)
                ? overrides.surfaceOffsetMeters
                : 0.02f;
            VfxImpactContext impact = VfxImpactContext.FromRaycastHit(hit, incomingDir, surfaceOffset);
            return PlayProjectile(recipeId, origin, in impact, in overrides);
        }

        /// <summary>
        /// Spawns a 3-stage projectile VFX bound to a launch origin and <see cref="VfxImpactContext"/>.
        /// </summary>
        public static VfxHandle PlayProjectile(
            string recipeId,
            Vector3 origin,
            in VfxImpactContext impact,
            in VfxParameterBlock overrides)
        {
            VfxSpawnContext spawn = VfxSpawnContext.FromProjectileImpact(origin, in impact);
            return EnsurePoolManager().Acquire(recipeId, in spawn, in overrides, autoPlay: true);
        }

        /// <summary>
        /// Spawns a VFX attached to a character/weapon socket Transform (ideal for slash arcs, auras, and sustained shields).
        /// </summary>
        public static VfxHandle PlayAttached(
            string recipeId,
            Transform socket,
            in VfxParameterBlock overrides)
        {
            Vector3 origin = socket != null ? socket.position : Vector3.zero;
            Vector3 forward = socket != null ? socket.forward : Vector3.forward;
            VfxSpawnContext spawn = VfxSpawnContext.FromOrigin(origin, forward, socket);
            return EnsurePoolManager().Acquire(recipeId, in spawn, in overrides, autoPlay: true);
        }

        /// <summary>
        /// Returns all self-describing VFX-Forge runtime parameter descriptors (for Editor UI, reflection, and AI discovery).
        /// </summary>
        public static VfxParameterDescriptor[] DescribeAllParameters()
        {
            return VfxParameterSchemaRegistry.GetDescriptorsCopy();
        }

        /// <summary>
        /// Exports the full 64-parameter catalog as standard Unity JsonUtility JSON for AI coding assistants.
        /// </summary>
        public static string ExportParameterSchemaJson(bool prettyPrint = true)
        {
            return VfxParameterSchemaRegistry.ToJsonSchema(prettyPrint);
        }

        /// <summary>
        /// Creates a pre-tuned <see cref="VfxParameterBlock"/> for any of the 5 platform quality presets.
        /// </summary>
        public static VfxParameterBlock CreateQualityPreset(VfxQualityPreset preset)
        {
            return VfxQualityPresetUtility.CreateParameterBlock(preset);
        }

        private static VfxPoolManager EnsurePoolManager()
        {
            if (_poolManager != null) return _poolManager;

            var go = new GameObject("[VFXForge_PoolManager]");
            if (Application.isPlaying)
            {
                UnityEngine.Object.DontDestroyOnLoad(go);
            }
            else
            {
                go.hideFlags = HideFlags.HideAndDontSave;
            }
            _poolManager = go.AddComponent<VfxPoolManager>();
            _ownsPoolObject = true;
            return _poolManager;
        }
    }
}
