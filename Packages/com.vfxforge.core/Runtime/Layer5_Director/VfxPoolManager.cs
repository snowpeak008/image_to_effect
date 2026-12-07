using System;
using System.Collections.Generic;
using UnityEngine;
using VFXForge.Core.Layer2;
using VFXForge.Core.Layer3;

namespace VFXForge.Core.Layer5
{
    /// <summary>
    /// Zero-GC prewarmable VFX object pool partitioned by <c>recipeId</c>.
    /// Tracks ActiveCount, PooledCount, PeakActiveCount, and TotalReusedCount,
    /// and automatically resets and reclaims completed instances with generation-guarded <see cref="VfxHandle"/> tokens.
    /// </summary>
    public class VfxPoolManager : MonoBehaviour
    {
        public bool autoReleaseOnCompleted = true;

        public int ActiveCount { get; private set; }
        public int PooledCount { get; private set; }
        public int PeakActiveCount { get; private set; }
        public int TotalReusedCount { get; private set; }
        public int TotalCreatedCount { get; private set; }

        private sealed class RecipePool
        {
            public string recipeId;
            public GameObject prefab;
            public VfxRecipeAsset recipeAsset;
            public int maxPoolSize;
            public readonly Stack<VfxDirectorController> inactive = new Stack<VfxDirectorController>(16);
            public readonly HashSet<VfxDirectorController> active = new HashSet<VfxDirectorController>();
        }

        private readonly Dictionary<string, RecipePool> _pools =
            new Dictionary<string, RecipePool>(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<VfxDirectorController, RecipePool> _ownerLookup =
            new Dictionary<VfxDirectorController, RecipePool>();

        private readonly List<VfxDirectorController> _scratchReleaseList = new List<VfxDirectorController>(32);

        public void RegisterRecipe(
            string recipeId,
            GameObject prefab,
            VfxRecipeAsset recipe = null,
            int prewarmCount = 0,
            int maxPoolSize = 64)
        {
            if (string.IsNullOrWhiteSpace(recipeId))
            {
                throw new ArgumentException("[VfxPoolManager] recipeId cannot be null or empty.", nameof(recipeId));
            }
            if (prefab == null)
            {
                throw new ArgumentNullException(nameof(prefab), $"[VfxPoolManager] Prefab for recipe '{recipeId}' is null.");
            }

            string key = recipeId.Trim();
            if (!_pools.TryGetValue(key, out var pool))
            {
                pool = new RecipePool
                {
                    recipeId = key,
                    prefab = prefab,
                    recipeAsset = recipe,
                    maxPoolSize = Mathf.Max(1, maxPoolSize)
                };
                _pools[key] = pool;
            }
            else
            {
                pool.prefab = prefab;
                if (recipe != null) pool.recipeAsset = recipe;
                pool.maxPoolSize = Mathf.Max(1, maxPoolSize);
            }

            if (prewarmCount > 0)
            {
                Prewarm(key, prewarmCount);
            }
        }

        public bool HasRecipe(string recipeId)
        {
            return !string.IsNullOrWhiteSpace(recipeId) && _pools.ContainsKey(recipeId.Trim());
        }

        public void UnregisterRecipe(string recipeId, bool destroyInstances = true)
        {
            if (string.IsNullOrWhiteSpace(recipeId)) return;
            string key = recipeId.Trim();
            if (!_pools.TryGetValue(key, out var pool)) return;

            _scratchReleaseList.Clear();
            foreach (var ctrl in pool.active)
            {
                if (ctrl != null) _scratchReleaseList.Add(ctrl);
            }
            for (int i = 0; i < _scratchReleaseList.Count; i++)
            {
                var ctrl = _scratchReleaseList[i];
                ctrl.InternalOnCompletedForPool = null;
                ctrl.ResetForPool();
                _ownerLookup.Remove(ctrl);
                if (destroyInstances && ctrl != null)
                {
                    DestroySafe(ctrl.gameObject);
                }
            }
            ActiveCount = Mathf.Max(0, ActiveCount - pool.active.Count);
            pool.active.Clear();

            while (pool.inactive.Count > 0)
            {
                var ctrl = pool.inactive.Pop();
                PooledCount = Mathf.Max(0, PooledCount - 1);
                if (ctrl != null)
                {
                    ctrl.InternalOnCompletedForPool = null;
                    _ownerLookup.Remove(ctrl);
                    if (destroyInstances)
                    {
                        DestroySafe(ctrl.gameObject);
                    }
                }
            }

            _pools.Remove(key);
        }

        public void Prewarm(string recipeId, int count)
        {
            if (count <= 0 || string.IsNullOrWhiteSpace(recipeId)) return;
            if (!_pools.TryGetValue(recipeId.Trim(), out var pool))
            {
                Debug.LogWarning($"[VfxPoolManager] Cannot prewarm unregistered recipe '{recipeId}'.");
                return;
            }

            int targetToCreate = Mathf.Min(count, Mathf.Max(0, pool.maxPoolSize - pool.inactive.Count));
            for (int i = 0; i < targetToCreate; i++)
            {
                var ctrl = CreateInstance(pool);
                ctrl.ResetForPool();
                ctrl.gameObject.SetActive(false);
                pool.inactive.Push(ctrl);
                PooledCount++;
            }
        }

        public VfxHandle Acquire(
            string recipeId,
            in VfxSpawnContext spawn,
            in VfxParameterBlock overrides,
            bool autoPlay = true)
        {
            if (string.IsNullOrWhiteSpace(recipeId))
            {
                Debug.LogWarning("[VfxPoolManager] Acquire failed: recipeId is null or empty.");
                return VfxHandle.Invalid;
            }

            if (!_pools.TryGetValue(recipeId.Trim(), out var pool))
            {
                Debug.LogWarning($"[VfxPoolManager] Acquire failed: recipe '{recipeId}' is not registered.");
                return VfxHandle.Invalid;
            }

            VfxDirectorController ctrl = null;
            bool reused = false;

            while (pool.inactive.Count > 0)
            {
                var candidate = pool.inactive.Pop();
                PooledCount = Mathf.Max(0, PooledCount - 1);
                if (candidate != null)
                {
                    ctrl = candidate;
                    reused = true;
                    break;
                }
            }

            if (ctrl == null)
            {
                ctrl = CreateInstance(pool);
            }
            else
            {
                TotalReusedCount++;
            }

            pool.active.Add(ctrl);
            ActiveCount++;
            if (ActiveCount > PeakActiveCount)
            {
                PeakActiveCount = ActiveCount;
            }

            // Position & parent
            Transform rootTr = ctrl.transform;
            if (spawn.AttachSocket != null)
            {
                rootTr.SetParent(spawn.AttachSocket, false);
                rootTr.localPosition = Vector3.zero;
                rootTr.localRotation = Quaternion.identity;
            }
            else
            {
                rootTr.SetParent(transform, false);
                rootTr.position = spawn.OriginPoint;
                Vector3 fwd = spawn.GetSafeForward();
                Vector3 upRef = Mathf.Abs(Vector3.Dot(fwd, Vector3.up)) > 0.99f ? Vector3.forward : Vector3.up;
                rootTr.rotation = Quaternion.LookRotation(fwd, upRef);
            }

            ctrl.gameObject.SetActive(true);
            ctrl.CaptureSpawnBaseRotation();
            ctrl.InternalOnCompletedForPool = OnPooledDirectorCompleted;

            // Apply overrides & spawn context before Play()
            if (overrides.HasAnyOverride)
            {
                ctrl.ApplyParameterBlock(in overrides);
            }

            ctrl.ApplySpawnContext(in spawn);

            if (autoPlay)
            {
                ctrl.Play();
            }

            // Avoid unused variable warning in strict builds
            if (reused && ctrl.PoolGeneration == 0u)
            {
                ctrl.ResetForPool();
            }

            return new VfxHandle(this, ctrl);
        }

        public void Release(VfxHandle handle)
        {
            if (!handle.IsValid) return;
            Release(handle.Controller);
        }

        public void Release(VfxDirectorController controller)
        {
            if (controller == null) return;
            if (!_ownerLookup.TryGetValue(controller, out var pool))
            {
                controller.ResetForPool();
                controller.gameObject.SetActive(false);
                return;
            }

            if (!pool.active.Remove(controller))
            {
                // Already pooled or released
                return;
            }

            ActiveCount = Mathf.Max(0, ActiveCount - 1);
            controller.InternalOnCompletedForPool = null;
            controller.ResetForPool();

            controller.transform.SetParent(transform, false);
            controller.gameObject.SetActive(false);

            if (pool.inactive.Count < pool.maxPoolSize)
            {
                pool.inactive.Push(controller);
                PooledCount++;
            }
            else
            {
                _ownerLookup.Remove(controller);
                DestroySafe(controller.gameObject);
            }
        }

        public void ReleaseAllActive()
        {
            _scratchReleaseList.Clear();
            foreach (var kv in _pools)
            {
                foreach (var ctrl in kv.Value.active)
                {
                    if (ctrl != null) _scratchReleaseList.Add(ctrl);
                }
            }

            for (int i = 0; i < _scratchReleaseList.Count; i++)
            {
                Release(_scratchReleaseList[i]);
            }
            _scratchReleaseList.Clear();
        }

        public void ClearAllPools()
        {
            var keys = new List<string>(_pools.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                UnregisterRecipe(keys[i], destroyInstances: true);
            }
            ActiveCount = 0;
            PooledCount = 0;
            PeakActiveCount = 0;
            TotalReusedCount = 0;
            TotalCreatedCount = 0;
        }

        public bool GetRecipeStats(string recipeId, out int activeCount, out int pooledCount)
        {
            activeCount = 0;
            pooledCount = 0;
            if (string.IsNullOrWhiteSpace(recipeId)) return false;
            if (!_pools.TryGetValue(recipeId.Trim(), out var pool)) return false;
            activeCount = pool.active.Count;
            pooledCount = pool.inactive.Count;
            return true;
        }

        private VfxDirectorController CreateInstance(RecipePool pool)
        {
            GameObject go = Instantiate(pool.prefab, transform);
            go.name = $"{pool.recipeId}_Pooled_{TotalCreatedCount}";
            var ctrl = go.GetComponent<VfxDirectorController>();
            if (ctrl == null)
            {
                ctrl = go.AddComponent<VfxDirectorController>();
            }
            if (pool.recipeAsset != null)
            {
                ctrl.recipe = pool.recipeAsset;
                ctrl.SyncFromRecipe();
            }
            ctrl.autoPlayOnStart = false;
            ctrl.RefreshCaches();

            TotalCreatedCount++;
            _ownerLookup[ctrl] = pool;
            return ctrl;
        }

        private void OnPooledDirectorCompleted(VfxDirectorController controller)
        {
            if (!autoReleaseOnCompleted) return;
            Release(controller);
        }

        private void OnDestroy()
        {
            _pools.Clear();
            _ownerLookup.Clear();
            ActiveCount = 0;
            PooledCount = 0;
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }
        }
    }
}
