using System;
using UnityEngine;

namespace Local.VfxCore.Runtime.Gallery
{
    /// <summary>
    /// Smooth multi-booth Grid overview and single-booth 360-degree orbit camera controller.
    /// Operates on unscaled time so camera navigation stays responsive during pause and slow-motion playback.
    /// Supports both Unity New Input System and Legacy Input Manager via VfxGalleryInput.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VfxOrbitCameraRig : MonoBehaviour
    {
        public enum CameraMode
        {
            Grid = 0,
            Focus = 1
        }

        [Header("Camera Reference")]
        [SerializeField] private Camera targetCamera;

        [Header("Grid Mode Framing")]
        [SerializeField] private float gridDefaultYaw = 0f;
        [SerializeField] private float gridDefaultPitch = 32f;
        [SerializeField] private float gridDefaultDistance = 13.5f;

        [Header("Focus Mode Orbit & Zoom")]
        [SerializeField] private float focusDefaultYaw = 28f;
        [SerializeField] private float focusDefaultPitch = 18f;
        [SerializeField] private float minPitch = -10f;
        [SerializeField] private float maxPitch = 75f;
        [SerializeField] private float minDistance = 1.2f;
        [SerializeField] private float maxDistance = 16.0f;
        [SerializeField] private float minVerticalOffset = -1.5f;
        [SerializeField] private float maxVerticalOffset = 3.5f;
        [SerializeField] private float minCameraHeight = 0.12f;

        [Header("Sensitivity & Smoothing")]
        [SerializeField] private float orbitSensitivity = 0.32f;
        [SerializeField] private float zoomSensitivity = 0.14f;
        [SerializeField] private float verticalPanSensitivity = 0.0022f;
        [SerializeField] private float modeTransitionSpeed = 8.5f;
        [SerializeField] private float orbitSmoothSpeed = 16.0f;
        [SerializeField] private float clickMaxDragPixels = 7.0f;

        private CameraMode mode = CameraMode.Grid;

        // Grid framing target state
        private Vector3 gridPivot = Vector3.zero;
        private float gridTargetYaw;
        private float gridTargetPitch;
        private float gridTargetDistance;

        // Focus framing default & target state
        private Vector3 focusPivot = new Vector3(0f, 0.8f, 0f);
        private float focusSavedDefaultYaw = 28f;
        private float focusSavedDefaultPitch = 18f;
        private float focusSavedDefaultDistance = 4.5f;
        private float focusTargetYaw = 28f;
        private float focusTargetPitch = 18f;
        private float focusTargetDistance = 4.5f;
        private float focusTargetVerticalOffset;

        // Live damped camera state
        private Vector3 currentPivot;
        private float currentYaw;
        private float currentPitch;
        private float currentDistance;
        private float currentVerticalOffset;
        private bool stateInitialized;

        // Pointer drag tracking
        private bool isLmbDragging;
        private bool isVerticalPanDragging;
        private bool lmbStartedOverUi;
        private bool panStartedOverUi;
        private Vector2 lmbDownScreenPos;
        private Vector2 lastPointerScreenPos;

        /// <summary>
        /// Optional callback receiving screen-space pointer coordinates (bottom-left origin)
        /// and returning true when the pointer is hovering an active HUD rect.
        /// </summary>
        public Func<Vector2, bool> IsPointerOverUi { get; set; }

        /// <summary>
        /// Fired when the user performs a clean click (not a drag and not over UI) in Grid Mode.
        /// </summary>
        public event Action<Ray> OnGridViewportClicked;

        /// <summary>
        /// Fired when the user presses ESC or Space while in Focus Mode.
        /// </summary>
        public event Action OnExitFocusRequested;

        public CameraMode Mode => mode;
        public bool IsFocusMode => mode == CameraMode.Focus;
        public Camera TargetCamera => EnsureCamera();
        public float CurrentYaw => currentYaw;
        public float CurrentPitch => currentPitch;
        public float CurrentDistance => currentDistance;

        /// <summary>
        /// Optional transient world-space camera position offset (e.g. driven by VfxImpactFrameDriver micro-shake).
        /// Applied non-destructively after orbit calculation so orbit state never drifts.
        /// </summary>
        public Vector3 ExternalShakeOffset { get; set; }

        private void Awake()
        {
            EnsureCamera();
            gridTargetYaw = gridDefaultYaw;
            gridTargetPitch = gridDefaultPitch;
            gridTargetDistance = gridDefaultDistance;

            if (!stateInitialized)
            {
                SnapToTargetState();
            }
        }

        private void Update()
        {
            EnsureCamera();

            HandleKeyboardShortcuts();
            HandlePointerInput();
            StepCameraTransform(Mathf.Min(Time.unscaledDeltaTime, 0.1f));
        }

        /// <summary>
        /// Configures the Grid Mode overview center, distance, and orientation.
        /// </summary>
        public void SetGridOverview(
            Vector3 center,
            float distance,
            float? yaw = null,
            float? pitch = null,
            bool instant = false)
        {
            gridPivot = center;
            gridDefaultDistance = Mathf.Max(2.5f, distance);
            gridTargetDistance = gridDefaultDistance;

            if (yaw.HasValue)
            {
                gridDefaultYaw = yaw.Value;
                gridTargetYaw = yaw.Value;
            }

            if (pitch.HasValue)
            {
                gridDefaultPitch = Mathf.Clamp(pitch.Value, 5f, 80f);
                gridTargetPitch = gridDefaultPitch;
            }

            if (instant && mode == CameraMode.Grid)
            {
                SnapToTargetState();
            }
        }

        /// <summary>
        /// Smoothly flies the camera into Focus Mode centered on a specific booth pivot.
        /// </summary>
        public void FocusOn(
            Vector3 pivotWorldPosition,
            float distance,
            float? initialYaw = null,
            float? initialPitch = null,
            bool instant = false)
        {
            mode = CameraMode.Focus;
            focusPivot = pivotWorldPosition;

            focusSavedDefaultDistance = Mathf.Clamp(distance, minDistance, maxDistance);
            focusSavedDefaultYaw = initialYaw ?? focusDefaultYaw;
            focusSavedDefaultPitch = Mathf.Clamp(initialPitch ?? focusDefaultPitch, minPitch, maxPitch);

            focusTargetDistance = focusSavedDefaultDistance;
            focusTargetYaw = focusSavedDefaultYaw;
            focusTargetPitch = focusSavedDefaultPitch;
            focusTargetVerticalOffset = 0f;

            isLmbDragging = false;
            isVerticalPanDragging = false;

            if (instant)
            {
                SnapToTargetState();
            }
        }

        /// <summary>
        /// Smoothly returns the camera to Grid Mode framing the full page of booths.
        /// </summary>
        public void ReturnToGrid(bool instant = false)
        {
            mode = CameraMode.Grid;
            gridTargetYaw = gridDefaultYaw;
            gridTargetPitch = gridDefaultPitch;
            gridTargetDistance = gridDefaultDistance;

            isLmbDragging = false;
            isVerticalPanDragging = false;

            if (instant)
            {
                SnapToTargetState();
            }
        }

        /// <summary>
        /// Resets orbit yaw, pitch, zoom distance, and vertical pan offset to defaults.
        /// </summary>
        public void ResetView()
        {
            if (mode == CameraMode.Focus)
            {
                focusTargetYaw = focusSavedDefaultYaw;
                focusTargetPitch = focusSavedDefaultPitch;
                focusTargetDistance = focusSavedDefaultDistance;
                focusTargetVerticalOffset = 0f;
            }
            else
            {
                gridTargetYaw = gridDefaultYaw;
                gridTargetPitch = gridDefaultPitch;
                gridTargetDistance = gridDefaultDistance;
            }
        }

        private void HandleKeyboardShortcuts()
        {
            if (mode == CameraMode.Focus)
            {
                if (VfxGalleryInput.GetKeyDown(VfxGalleryKey.Escape) || VfxGalleryInput.GetKeyDown(VfxGalleryKey.Space))
                {
                    if (OnExitFocusRequested != null)
                    {
                        OnExitFocusRequested.Invoke();
                    }
                    else
                    {
                        ReturnToGrid();
                    }
                    return;
                }

                if (VfxGalleryInput.GetKeyDown(VfxGalleryKey.R))
                {
                    ResetView();
                }
            }
            else if (VfxGalleryInput.GetKeyDown(VfxGalleryKey.R))
            {
                ResetView();
            }
        }

        private void HandlePointerInput()
        {
            Vector2 pointerPos = VfxGalleryInput.MousePosition;
            bool pointerOverUi = IsPointerOverUi != null && IsPointerOverUi(pointerPos);

            // Mouse wheel zoom (ignored while hovering HUD).
            if (!pointerOverUi)
            {
                float scrollY = VfxGalleryInput.MouseScrollDelta.y;
                if (Mathf.Abs(scrollY) > 0.0001f)
                {
                    float zoomFactor = Mathf.Clamp(1f - scrollY * zoomSensitivity, 0.65f, 1.45f);
                    if (mode == CameraMode.Focus)
                    {
                        focusTargetDistance = Mathf.Clamp(focusTargetDistance * zoomFactor, minDistance, maxDistance);
                    }
                    else
                    {
                        float gridMin = Mathf.Max(minDistance * 1.5f, gridDefaultDistance * 0.55f);
                        float gridMax = Mathf.Max(gridDefaultDistance * 1.55f, gridMin + 2f);
                        gridTargetDistance = Mathf.Clamp(gridTargetDistance * zoomFactor, gridMin, gridMax);
                    }
                }
            }

            // Left mouse button: click-to-focus in Grid Mode, 360-degree orbit in Focus Mode.
            if (VfxGalleryInput.GetMouseButtonDown(0))
            {
                lmbStartedOverUi = pointerOverUi;
                lmbDownScreenPos = pointerPos;
                lastPointerScreenPos = pointerPos;
                isLmbDragging = !lmbStartedOverUi;
            }

            if (isLmbDragging && VfxGalleryInput.GetMouseButton(0))
            {
                Vector2 delta = pointerPos - lastPointerScreenPos;
                if (mode == CameraMode.Focus)
                {
                    focusTargetYaw += delta.x * orbitSensitivity;
                    focusTargetPitch = Mathf.Clamp(focusTargetPitch - delta.y * orbitSensitivity, minPitch, maxPitch);
                }
            }

            if (VfxGalleryInput.GetMouseButtonUp(0))
            {
                if (isLmbDragging && !lmbStartedOverUi && mode == CameraMode.Grid)
                {
                    float dragDistance = Vector2.Distance(pointerPos, lmbDownScreenPos);
                    if (dragDistance <= clickMaxDragPixels && !pointerOverUi && targetCamera != null)
                    {
                        Ray clickRay = targetCamera.ScreenPointToRay(new Vector3(pointerPos.x, pointerPos.y, 0f));
                        OnGridViewportClicked?.Invoke(clickRay);
                    }
                }

                isLmbDragging = false;
                lmbStartedOverUi = false;
            }

            // Right or Middle mouse button drag: vertical observation height adjustment in Focus Mode.
            bool panDown = VfxGalleryInput.GetMouseButtonDown(1) || VfxGalleryInput.GetMouseButtonDown(2);
            bool panHeld = VfxGalleryInput.GetMouseButton(1) || VfxGalleryInput.GetMouseButton(2);

            if (panDown)
            {
                panStartedOverUi = pointerOverUi;
                lastPointerScreenPos = pointerPos;
                isVerticalPanDragging = !panStartedOverUi && mode == CameraMode.Focus;
            }

            if (isVerticalPanDragging && panHeld && mode == CameraMode.Focus)
            {
                Vector2 delta = pointerPos - lastPointerScreenPos;
                float heightDelta = -delta.y * verticalPanSensitivity * Mathf.Max(1.5f, focusTargetDistance);
                focusTargetVerticalOffset = Mathf.Clamp(
                    focusTargetVerticalOffset + heightDelta,
                    minVerticalOffset,
                    maxVerticalOffset);
            }

            if (!panHeld)
            {
                isVerticalPanDragging = false;
                panStartedOverUi = false;
            }

            lastPointerScreenPos = pointerPos;
        }

        private void StepCameraTransform(float dt)
        {
            Vector3 desiredPivot = mode == CameraMode.Focus ? focusPivot : gridPivot;
            float desiredYaw = mode == CameraMode.Focus ? focusTargetYaw : gridTargetYaw;
            float desiredPitch = mode == CameraMode.Focus ? focusTargetPitch : gridTargetPitch;
            float desiredDistance = mode == CameraMode.Focus ? focusTargetDistance : gridTargetDistance;
            float desiredVerticalOffset = mode == CameraMode.Focus ? focusTargetVerticalOffset : 0f;

            if (!stateInitialized)
            {
                currentPivot = desiredPivot;
                currentYaw = desiredYaw;
                currentPitch = desiredPitch;
                currentDistance = desiredDistance;
                currentVerticalOffset = desiredVerticalOffset;
                stateInitialized = true;
            }
            else
            {
                float moveT = 1f - Mathf.Exp(-modeTransitionSpeed * dt);
                float rotSpeed = (mode == CameraMode.Focus && (isLmbDragging || isVerticalPanDragging))
                    ? orbitSmoothSpeed
                    : modeTransitionSpeed;
                float rotT = 1f - Mathf.Exp(-rotSpeed * dt);

                currentPivot = Vector3.Lerp(currentPivot, desiredPivot, moveT);
                currentYaw = Mathf.LerpAngle(currentYaw, desiredYaw, rotT);
                currentPitch = Mathf.Lerp(currentPitch, desiredPitch, rotT);
                currentDistance = Mathf.Lerp(currentDistance, desiredDistance, moveT);
                currentVerticalOffset = Mathf.Lerp(currentVerticalOffset, desiredVerticalOffset, rotT);
            }

            ApplyCurrentTransform();
        }

        private void SnapToTargetState()
        {
            currentPivot = mode == CameraMode.Focus ? focusPivot : gridPivot;
            currentYaw = mode == CameraMode.Focus ? focusTargetYaw : gridTargetYaw;
            currentPitch = mode == CameraMode.Focus ? focusTargetPitch : gridTargetPitch;
            currentDistance = mode == CameraMode.Focus ? focusTargetDistance : gridTargetDistance;
            currentVerticalOffset = mode == CameraMode.Focus ? focusTargetVerticalOffset : 0f;
            stateInitialized = true;
            ApplyCurrentTransform();
        }

        private void ApplyCurrentTransform()
        {
            Quaternion orbitRotation = Quaternion.Euler(currentPitch, currentYaw, 0f);
            Vector3 lookTarget = currentPivot + Vector3.up * currentVerticalOffset;
            Vector3 desiredPosition = lookTarget - (orbitRotation * Vector3.forward) * currentDistance;

            if (desiredPosition.y < minCameraHeight)
            {
                desiredPosition.y = minCameraHeight;
            }

            Vector3 shakeOffset = ExternalShakeOffset;
            transform.position = desiredPosition + shakeOffset;
            transform.LookAt(lookTarget + shakeOffset * 0.35f, Vector3.up);
        }

        private Camera EnsureCamera()
        {
            if (targetCamera == null)
            {
                targetCamera = GetComponent<Camera>();
                if (targetCamera == null)
                {
                    targetCamera = Camera.main;
                }
                if (targetCamera == null)
                {
                    targetCamera = FindFirstObjectByType<Camera>();
                }
            }

            return targetCamera;
        }
    }
}
