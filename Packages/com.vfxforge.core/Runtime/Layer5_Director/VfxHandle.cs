using System;
using UnityEngine;
using VFXForge.Core.Layer3;

namespace VFXForge.Core.Layer5
{
    /// <summary>
    /// Lightweight zero-GC value-type handle referencing a live <see cref="VfxDirectorController"/> instance.
    /// Carries a generation token to permanently prevent dangling references after pool release/reuse.
    /// </summary>
    public readonly struct VfxHandle : IEquatable<VfxHandle>
    {
        private readonly VfxPoolManager _pool;
        private readonly VfxDirectorController _controller;
        private readonly uint _generation;

        public static VfxHandle Invalid => default;

        internal VfxHandle(VfxPoolManager pool, VfxDirectorController controller)
        {
            _pool = pool;
            _controller = controller;
            _generation = controller != null ? controller.PoolGeneration : 0u;
        }

        /// <summary>
        /// True only if the underlying controller exists and its pool generation still matches this handle.
        /// Immediately turns false when the instance is released back to the pool.
        /// </summary>
        public bool IsValid => _controller != null && _generation != 0u && _controller.PoolGeneration == _generation;

        public bool IsPlaying => IsValid && _controller.IsPlaying;

        public VfxLifecyclePhase CurrentPhase => IsValid ? _controller.CurrentPhase : VfxLifecyclePhase.Idle;

        public float ElapsedSeconds => IsValid ? _controller.ElapsedSeconds : 0f;

        /// <summary>
        /// Direct access to the underlying <see cref="VfxDirectorController"/> when valid; returns null if stale/released.
        /// </summary>
        public VfxDirectorController Controller => IsValid ? _controller : null;

        public uint Generation => _generation;

        public VfxHandle SetFloat(string paramId, float value)
        {
            if (IsValid) _controller.SetFloat(paramId, value);
            return this;
        }

        public VfxHandle SetInt(string paramId, int value)
        {
            if (IsValid) _controller.SetInt(paramId, value);
            return this;
        }

        public VfxHandle SetBool(string paramId, bool value)
        {
            if (IsValid) _controller.SetBool(paramId, value);
            return this;
        }

        public VfxHandle SetColor(string paramId, Color color)
        {
            if (IsValid) _controller.SetColor(paramId, color);
            return this;
        }

        public VfxHandle SetScale(float uniformScale)
        {
            if (IsValid) _controller.SetFloat(VfxParamId.UniformScale, uniformScale);
            return this;
        }

        public VfxHandle SetTarget(Vector3 targetWorldPosition)
        {
            if (IsValid) _controller.SetTargetPosition(targetWorldPosition);
            return this;
        }

        public VfxHandle ApplyParameters(in VfxParameterBlock overrides)
        {
            if (IsValid) _controller.ApplyParameterBlock(in overrides);
            return this;
        }

        public VfxHandle TriggerImpact(RaycastHit hit, Vector3 incomingDir, float surfaceOffset = 0.02f)
        {
            if (IsValid)
            {
                VfxImpactContext impact = VfxImpactContext.FromRaycastHit(hit, incomingDir, surfaceOffset);
                _controller.TriggerImpact(in impact);
            }
            return this;
        }

        public VfxHandle TriggerImpact(in VfxImpactContext impact)
        {
            if (IsValid) _controller.TriggerImpact(in impact);
            return this;
        }

        public VfxHandle StopLoop()
        {
            if (IsValid) _controller.StopLoop();
            return this;
        }

        public VfxHandle OnCompleted(Action<VfxDirectorController> callback)
        {
            if (IsValid && callback != null)
            {
                _controller.OnCompleted += callback;
            }
            return this;
        }

        public VfxHandle OnPhaseChanged(Action<VfxDirectorController, VfxLifecyclePhase> callback)
        {
            if (IsValid && callback != null)
            {
                _controller.OnPhaseChanged += callback;
            }
            return this;
        }

        public VfxHandle OnImpactTriggered(Action<VfxDirectorController, VfxImpactContext> callback)
        {
            if (IsValid && callback != null)
            {
                _controller.OnImpactTriggered += callback;
            }
            return this;
        }

        public VfxHandle OnGameplayCue(Action<VfxDirectorController, string, float> callback)
        {
            if (IsValid && callback != null)
            {
                _controller.OnGameplayCue += callback;
            }
            return this;
        }

        /// <summary>
        /// Immediately returns this VFX instance to its owning <see cref="VfxPoolManager"/> (or resets/deactivates if unpooled).
        /// Subsequent calls on this handle become safe no-ops because <see cref="IsValid"/> turns false.
        /// </summary>
        public void Release()
        {
            if (!IsValid) return;

            if (_pool != null)
            {
                _pool.Release(this);
            }
            else
            {
                _controller.ResetForPool();
                _controller.gameObject.SetActive(false);
            }
        }

        public bool Equals(VfxHandle other)
        {
            return ReferenceEquals(_controller, other._controller) && _generation == other._generation;
        }

        public override bool Equals(object obj)
        {
            return obj is VfxHandle other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int h = _controller != null ? _controller.GetHashCode() : 0;
                return (h * 397) ^ (int)_generation;
            }
        }

        public static bool operator ==(VfxHandle left, VfxHandle right) => left.Equals(right);
        public static bool operator !=(VfxHandle left, VfxHandle right) => !left.Equals(right);
    }
}
