using System;
using System.Collections.Generic;
using Local.VfxCore.Runtime.Impact;
using UnityEngine;
using UnityEngine.Rendering;

namespace Local.VfxCore.Runtime.Gallery
{
    /// <summary>
    /// Lightweight collider marker placed on each exhibition booth so Grid Mode raycasts
    /// resolve directly to a booth slot index.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VfxBoothHitTarget : MonoBehaviour
    {
        [SerializeField] private int slotIndex;

        public int SlotIndex => slotIndex;

        public void Initialize(int index)
        {
            slotIndex = index;
        }
    }

    /// <summary>
    /// Master runtime controller for the interactive Unity 6 VFX Showcase Gallery.
    /// Manages paginated multi-booth staging (default 2x2), procedural URP Lit dark floor pads
    /// with ZWrite enabled for depth-intersection effects, smooth Grid/Focus transitions,
    /// playback speed/pause/replay controls, one-click element LUT swapping, and a zero-dependency
    /// dark translucent English+digit HUD.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VfxGalleryController : MonoBehaviour
    {
        private static readonly float[] TimeScalePresets = { 0.25f, 0.5f, 1.0f };

        private static readonly VfxGalleryKey[] SlotHotkeyMap =
        {
            VfxGalleryKey.Digit1,
            VfxGalleryKey.Digit2,
            VfxGalleryKey.Digit3,
            VfxGalleryKey.Digit4,
            VfxGalleryKey.Digit5,
            VfxGalleryKey.Digit6,
            VfxGalleryKey.Digit7,
            VfxGalleryKey.Digit8,
            VfxGalleryKey.Digit9
        };

        [Header("Core References")]
        [SerializeField] private VfxGalleryCatalog catalog;
        [SerializeField] private VfxOrbitCameraRig cameraRig;
        [SerializeField] private Transform stageRoot;

        [Header("Grid Layout")]
        [SerializeField, Min(1)] private int columns = 2;
        [SerializeField, Min(1)] private int rows = 2;
        [SerializeField, Min(2.5f)] private float boothSpacingX = 6.8f;
        [SerializeField, Min(2.5f)] private float boothSpacingZ = 6.8f;
        [SerializeField, Min(2.0f)] private float boothPadSize = 5.0f;
        [SerializeField] private bool showBackdropsInGridMode = true;
        [SerializeField] private bool hideNonFocusedVfxInFocusMode = false;

        [Header("Stage Visuals")]
        [SerializeField] private Color floorBaseColor = new Color(0.095f, 0.105f, 0.125f, 1.0f);
        [SerializeField] private Color backdropColor = new Color(0.052f, 0.058f, 0.075f, 1.0f);
        [SerializeField] private Color ringIdleColor = new Color(0.16f, 0.25f, 0.34f, 0.72f);
        [SerializeField] private Color ringFocusColor = new Color(0.32f, 0.82f, 1.0f, 1.0f);

        [Header("Environment Lighting")]
        [SerializeField] private VfxGalleryEnvironmentMode initialEnvironmentMode = VfxGalleryEnvironmentMode.Darkroom;
        [SerializeField] private Light environmentDirectionalLight;
        [SerializeField] private bool controlSceneFog = true;
        [SerializeField] private bool controlAmbientLighting = true;

        [Header("Impact Frame Settings")]
        [Tooltip("Enable fullscreen Impact Frame flash & micro-shake when inspecting a single booth in Focus Mode.")]
        [SerializeField] private bool enableImpactFramesInFocusMode = true;
        [Tooltip("Allow fullscreen Impact Frame flash in multi-booth Grid Mode (off by default to prevent simultaneous flashes).")]
        [SerializeField] private bool allowImpactFramesInGridMode = false;

        [Header("HUD Settings")]
        [SerializeField] private bool showHud = true;
        [SerializeField] private bool showLutBar = true;
        [SerializeField] private bool showWorldBoothLabels = true;

        private sealed class BoothSlotRuntime
        {
            public int slotIndex;
            public Transform root;
            public Transform vfxAnchor;
            public GameObject backdropObject;
            public Collider hitCollider;
            public MeshRenderer ringRenderer;
            public Vector3 worldCenter;
            public VfxGalleryEntry boundEntry;
            public GameObject spawnedInstance;
            public VfxLoopDriver loopDriver;
            public VfxImpactFrameDriver[] impactDrivers;
        }

        private struct ExternalLightSnapshot
        {
            public Light light;
            public bool originalEnabled;
            public float originalIntensity;
        }

        private readonly List<BoothSlotRuntime> boothSlots = new List<BoothSlotRuntime>();
        private readonly List<Rect> hudBlockingRects = new List<Rect>(16);
        private readonly List<UnityEngine.Object> ownedStageAssets = new List<UnityEngine.Object>();
        private readonly List<ExternalLightSnapshot> suppressedDirectionalLights = new List<ExternalLightSnapshot>();

        private Material floorMaterial;
        private Material backdropMaterial;
        private Material ringIdleMaterial;
        private Material ringFocusMaterial;
        private Mesh pedestalRingMesh;
        private Texture2D floorGridTexture;

        private VfxGalleryEnvironmentMode currentEnvironmentMode = VfxGalleryEnvironmentMode.Darkroom;
        private bool environmentStateCaptured;
        private bool originalFogEnabled;
        private FogMode originalFogMode;
        private Color originalFogColor;
        private float originalFogStartDistance;
        private float originalFogEndDistance;
        private AmbientMode originalAmbientMode;
        private Color originalAmbientLight;
        private bool ownedEnvironmentLight;

        private int currentPageIndex;
        private int focusedSlotIndex = -1;
        private int activeLutPresetIndex = -1;
        private bool isPaused;
        private float currentTimeScale = 1.0f;
        private float originalTimeScale = 1.0f;
        private bool timeScaleModified;

        // Smooth FPS & particle telemetry
        private float smoothedFps = 60f;
        private int cachedTotalParticles;
        private float telemetrySampleTimer;
        private float lastComputedAspect;

        // Cached OnGUI textures & styles
        private bool guiInitialized;
        private Texture2D texPanelBg;
        private Texture2D texCardBg;
        private Texture2D texBorder;
        private Texture2D texBtnNormal;
        private Texture2D texBtnHover;
        private Texture2D texBtnActive;
        private Texture2D texAccentCyan;
        private Texture2D texBadgeBg;
        private Texture2D texWhite;

        private GUIStyle styleTitle;
        private GUIStyle styleLabel;
        private GUIStyle styleMuted;
        private GUIStyle styleMetric;
        private GUIStyle styleCardTitle;
        private GUIStyle styleButton;
        private GUIStyle styleButtonActive;
        private GUIStyle styleBadgeTitle;
        private GUIStyle styleBadgeSub;

        public VfxGalleryCatalog Catalog => catalog;
        public VfxOrbitCameraRig CameraRig => cameraRig;
        public int Columns => Mathf.Max(1, columns);
        public int Rows => Mathf.Max(1, rows);
        public int SlotsPerPage => Columns * Rows;
        public int CurrentPageIndex => currentPageIndex;
        public int PageCount => catalog == null || catalog.EntryCount == 0
            ? 1
            : Mathf.CeilToInt(catalog.EntryCount / (float)SlotsPerPage);
        public int FocusedSlotIndex => focusedSlotIndex;
        public bool IsFocusMode => focusedSlotIndex >= 0 && cameraRig != null && cameraRig.IsFocusMode;
        public int ActiveLutPresetIndex => activeLutPresetIndex;
        public bool IsPaused => isPaused;
        public float CurrentTimeScale => currentTimeScale;
        public bool ShowHud => showHud;
        public VfxGalleryEnvironmentMode CurrentEnvironmentMode => currentEnvironmentMode;
        public Light EnvironmentDirectionalLight => environmentDirectionalLight;

        public bool EnableImpactFramesInFocusMode
        {
            get => enableImpactFramesInFocusMode;
            set
            {
                enableImpactFramesInFocusMode = value;
                if (Application.isPlaying)
                {
                    UpdateStageFocusVisuals();
                }
            }
        }

        public bool AllowImpactFramesInGridMode
        {
            get => allowImpactFramesInGridMode;
            set
            {
                allowImpactFramesInGridMode = value;
                if (Application.isPlaying)
                {
                    UpdateStageFocusVisuals();
                }
            }
        }

        public bool HideNonFocusedVfxInFocusMode
        {
            get => hideNonFocusedVfxInFocusMode;
            set
            {
                hideNonFocusedVfxInFocusMode = value;
                if (Application.isPlaying)
                {
                    UpdateStageFocusVisuals();
                }
            }
        }

        /// <summary>
        /// One-click scene assembly helper intended for Editor scene builders and bootstrap scripts.
        /// Ensures a dark-cleared camera with VfxOrbitCameraRig and a configured VfxGalleryController exist.
        /// </summary>
        public static VfxGalleryController CreateGalleryRig(
            VfxGalleryCatalog catalogAsset,
            Camera targetCamera = null,
            Transform parent = null)
        {
            Camera cam = targetCamera != null ? targetCamera : Camera.main;
            if (cam == null)
            {
                cam = FindFirstObjectByType<Camera>();
            }

            if (cam == null)
            {
                GameObject camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                if (parent != null)
                {
                    camGo.transform.SetParent(parent, false);
                }

                cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = VfxGalleryEnvironmentPresets.Darkroom.CameraBackgroundColor;
                cam.fieldOfView = 42f;
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 200f;
            }
            else
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = VfxGalleryEnvironmentPresets.Darkroom.CameraBackgroundColor;
            }

            VfxOrbitCameraRig rig = cam.GetComponent<VfxOrbitCameraRig>();
            if (rig == null)
            {
                rig = cam.gameObject.AddComponent<VfxOrbitCameraRig>();
            }

            VfxGalleryController controller = FindFirstObjectByType<VfxGalleryController>();
            if (controller == null)
            {
                GameObject controllerGo = new GameObject("VFXGalleryController");
                if (parent != null)
                {
                    controllerGo.transform.SetParent(parent, false);
                }

                controller = controllerGo.AddComponent<VfxGalleryController>();
            }

            controller.BindCatalogAndCamera(catalogAsset, rig, rebuildImmediately: Application.isPlaying);
            return controller;
        }

        /// <summary>
        /// Binds a catalog asset and orbit camera rig to this controller.
        /// Safe to invoke from Editor scene generation tools or at runtime.
        /// </summary>
        public void BindCatalogAndCamera(
            VfxGalleryCatalog newCatalog,
            VfxOrbitCameraRig newCameraRig,
            bool rebuildImmediately = false)
        {
            UnsubscribeCameraRig();
            catalog = newCatalog;
            cameraRig = newCameraRig;

            if (Application.isPlaying)
            {
                SubscribeCameraRig();
            }

            if (rebuildImmediately && Application.isPlaying)
            {
                currentPageIndex = 0;
                focusedSlotIndex = -1;
                EnsureStageBuilt();
                UpdateGridCameraFraming(instant: true);
                RebuildCurrentPage();
            }
        }

        /// <summary>
        /// Reconfigures grid dimensions and spacing. Rebuilds stage booths if already playing.
        /// </summary>
        public void ConfigureGridLayout(int gridColumns, int gridRows, float spacingX = 6.8f, float spacingZ = 6.8f)
        {
            columns = Mathf.Max(1, gridColumns);
            rows = Mathf.Max(1, gridRows);
            boothSpacingX = Mathf.Max(2.5f, spacingX);
            boothSpacingZ = Mathf.Max(2.5f, spacingZ);

            if (Application.isPlaying)
            {
                ExitFocus(instant: true);
                DestroyStageBooths();
                EnsureStageBuilt();
                UpdateGridCameraFraming(instant: true);
                RebuildCurrentPage();
            }
        }

        private void Awake()
        {
            originalTimeScale = Time.timeScale;
            currentEnvironmentMode = initialEnvironmentMode;
            EnsureCameraRigReference();
        }

        private void OnEnable()
        {
            EnsureCameraRigReference();
            SubscribeCameraRig();
        }

        private void Start()
        {
            EnsureStageBuilt();
            ApplyEnvironmentMode(currentEnvironmentMode);
            UpdateGridCameraFraming(instant: true);
            RebuildCurrentPage();
            UpdateStageFocusVisuals();
        }

        private void OnDisable()
        {
            UnsubscribeCameraRig();
            RestoreTimeScaleIfModified();
            RestoreEnvironmentSettingsIfModified();
        }

        private void OnDestroy()
        {
            UnsubscribeCameraRig();
            RestoreTimeScaleIfModified();
            RestoreEnvironmentSettingsIfModified();
            ClearSpawnedVfx();
            DestroyOwnedEnvironmentLight();
            DestroyStageAssets();
            DestroyGuiTextures();
        }

        private void Update()
        {
            float unscaledDt = Mathf.Max(0.0001f, Time.unscaledDeltaTime);
            float instantFps = 1.0f / unscaledDt;
            smoothedFps = Mathf.Lerp(smoothedFps, instantFps, 1f - Mathf.Exp(-6f * unscaledDt));

            telemetrySampleTimer += unscaledDt;
            if (telemetrySampleTimer >= 0.15f)
            {
                telemetrySampleTimer = 0f;
                cachedTotalParticles = GetTotalActiveParticleCount();
            }

            // Recompute grid framing if viewport aspect ratio changes (e.g. resizing Game View).
            Camera cam = cameraRig != null ? cameraRig.TargetCamera : Camera.main;
            if (cam != null && Mathf.Abs(cam.aspect - lastComputedAspect) > 0.02f)
            {
                UpdateGridCameraFraming(instant: false);
            }

            HandleGlobalHotkeys();
        }

        /// <summary>
        /// Navigates to the next catalog page (wrapping around when past the last page).
        /// </summary>
        public void NextPage()
        {
            if (PageCount <= 1)
            {
                return;
            }

            GoToPage((currentPageIndex + 1) % PageCount);
        }

        /// <summary>
        /// Navigates to the previous catalog page (wrapping around to the last page from page 0).
        /// </summary>
        public void PrevPage()
        {
            if (PageCount <= 1)
            {
                return;
            }

            GoToPage((currentPageIndex - 1 + PageCount) % PageCount);
        }

        /// <summary>
        /// Navigates to a specific zero-based page index and exits Focus Mode cleanly.
        /// </summary>
        public void GoToPage(int pageIndex)
        {
            int clamped = Mathf.Clamp(pageIndex, 0, Mathf.Max(0, PageCount - 1));
            if (clamped == currentPageIndex && boothSlots.Count > 0)
            {
                return;
            }

            currentPageIndex = clamped;
            if (focusedSlotIndex >= 0)
            {
                ExitFocus(instant: false);
            }

            RebuildCurrentPage();
        }

        /// <summary>
        /// Rebuilds all spawned VFX instances for the active page.
        /// </summary>
        public void RebuildCurrentPage()
        {
            EnsureStageBuilt();
            ClearSpawnedVfx();

            int startIndex = currentPageIndex * SlotsPerPage;

            for (int i = 0; i < boothSlots.Count; i++)
            {
                BoothSlotRuntime slot = boothSlots[i];
                VfxGalleryEntry entry = catalog != null ? catalog.GetEntry(startIndex + i) : null;
                slot.boundEntry = entry;

                bool hasEntry = entry != null;
                if (slot.root != null)
                {
                    slot.root.gameObject.SetActive(hasEntry);
                }

                if (!hasEntry || entry.prefab == null)
                {
                    continue;
                }

                GameObject instance = Instantiate(entry.prefab, slot.vfxAnchor);
                instance.name = "VFX_" + entry.GetDisplayLabel();
                instance.transform.localPosition = entry.previewOffset;
                instance.transform.localRotation = string.Equals(entry.id, "fx_u6_fireball", StringComparison.OrdinalIgnoreCase)
                    ? Quaternion.Euler(0f, 125f, 0f)
                    : Quaternion.identity;
                instance.transform.localScale = Vector3.one * entry.GetClampedPreviewScale();

                VfxLoopDriver driver = instance.GetComponent<VfxLoopDriver>();
                if (driver == null)
                {
                    driver = instance.AddComponent<VfxLoopDriver>();
                }

                driver.Configure(entry);
                driver.SetPaused(isPaused);
                ApplyActiveLutToDriver(driver);

                slot.spawnedInstance = instance;
                slot.loopDriver = driver;
                slot.impactDrivers = instance.GetComponentsInChildren<VfxImpactFrameDriver>(true);
            }

            UpdateStageFocusVisuals();
            cachedTotalParticles = GetTotalActiveParticleCount();
        }

        /// <summary>
        /// Smoothly flies the camera into 360-degree Focus Mode for a booth slot on the current page.
        /// </summary>
        public void FocusSlot(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= boothSlots.Count)
            {
                return;
            }

            BoothSlotRuntime slot = boothSlots[slotIndex];
            if (slot.boundEntry == null)
            {
                return;
            }

            focusedSlotIndex = slotIndex;

            if (cameraRig != null)
            {
                Vector3 pivot = slot.worldCenter + slot.boundEntry.focusTargetOffset;
                float dist = slot.boundEntry.GetClampedFocusDistance();
                cameraRig.FocusOn(pivot, dist);
            }

            UpdateStageFocusVisuals();
        }

        /// <summary>
        /// Returns from single-booth Focus Mode back to multi-booth Grid Mode.
        /// </summary>
        public void ExitFocus(bool instant = false)
        {
            focusedSlotIndex = -1;

            if (cameraRig != null)
            {
                cameraRig.ReturnToGrid(instant);
            }

            UpdateStageFocusVisuals();
        }

        /// <summary>
        /// Toggles between Grid Mode and Focus Mode (focuses the first active booth when entering Focus Mode).
        /// </summary>
        public void ToggleFocusMode()
        {
            if (IsFocusMode)
            {
                ExitFocus();
                return;
            }

            for (int i = 0; i < boothSlots.Count; i++)
            {
                if (boothSlots[i].boundEntry != null)
                {
                    FocusSlot(i);
                    return;
                }
            }
        }

        /// <summary>
        /// Pauses or resumes all active booth VFX on the current page.
        /// </summary>
        public void SetPaused(bool paused)
        {
            isPaused = paused;
            for (int i = 0; i < boothSlots.Count; i++)
            {
                if (boothSlots[i].loopDriver != null)
                {
                    boothSlots[i].loopDriver.SetPaused(isPaused);
                }
            }
        }

        public void TogglePaused()
        {
            SetPaused(!isPaused);
        }

        /// <summary>
        /// Restarts all active booth VFX on the current page (or focused booth if soloed).
        /// </summary>
        public void ReplayAll()
        {
            for (int i = 0; i < boothSlots.Count; i++)
            {
                if (boothSlots[i].loopDriver != null)
                {
                    boothSlots[i].loopDriver.RestartNow();
                }
            }
        }

        /// <summary>
        /// Restarts only the currently focused booth (falls back to ReplayAll in Grid Mode).
        /// </summary>
        public void ReplayFocusedOrAll()
        {
            if (IsFocusMode && focusedSlotIndex >= 0 && focusedSlotIndex < boothSlots.Count)
            {
                VfxLoopDriver driver = boothSlots[focusedSlotIndex].loopDriver;
                if (driver != null)
                {
                    driver.RestartNow();
                    return;
                }
            }

            ReplayAll();
        }

        /// <summary>
        /// Sets playback speed multiplier (e.g. 0.25f, 0.5f, 1.0f). Automatically restored on disable/destroy.
        /// </summary>
        public void SetTimeScale(float scale)
        {
            currentTimeScale = Mathf.Clamp(scale, 0.05f, 4.0f);
            Time.timeScale = currentTimeScale;
            timeScaleModified = true;
        }

        /// <summary>
        /// Applies an element LUT preset by index (-1 restores original materials and light tints).
        /// </summary>
        public void ApplyLutPresetIndex(int presetIndex)
        {
            if (catalog == null || presetIndex < 0 || presetIndex >= catalog.LutPresetCount)
            {
                activeLutPresetIndex = -1;
            }
            else
            {
                activeLutPresetIndex = presetIndex;
            }

            for (int i = 0; i < boothSlots.Count; i++)
            {
                ApplyActiveLutToDriver(boothSlots[i].loopDriver);
            }
        }

        public void ResetLutToOriginal()
        {
            ApplyLutPresetIndex(-1);
        }

        public void ToggleHudVisibility()
        {
            showHud = !showHud;
        }

        public void SetLutBarVisible(bool visible)
        {
            showLutBar = visible;
        }

        /// <summary>
        /// Switches the gallery between Darkroom, NeutralGray, and Daylight practical lighting/backdrop presets.
        /// Safe to call both at runtime and from headless CLI capture scripts (e.g. u6_cli Darkroom vs Daylight A/B shoots).
        /// </summary>
        public void SetEnvironmentMode(VfxGalleryEnvironmentMode mode)
        {
            currentEnvironmentMode = mode;
            if (!Application.isPlaying)
            {
                initialEnvironmentMode = mode;
            }

            ApplyEnvironmentMode(mode);
        }

        /// <summary>
        /// Cycles the practical lighting/backdrop environment mode: Darkroom -> NeutralGray -> Daylight -> Darkroom.
        /// Bound to hotkey 'B'.
        /// </summary>
        public void CycleEnvironmentMode()
        {
            SetEnvironmentMode(VfxGalleryEnvironmentPresets.GetNext(currentEnvironmentMode));
        }

        /// <summary>
        /// Configures whether VfxImpactFrameDriver fullscreen impact flashes &amp; micro-shake are permitted
        /// in Focus Mode and/or Grid Mode.
        /// </summary>
        public void SetImpactFramesEnabled(bool enableInFocus, bool allowInGrid = false)
        {
            enableImpactFramesInFocusMode = enableInFocus;
            allowImpactFramesInGridMode = allowInGrid;
            UpdateStageFocusVisuals();
        }

        /// <summary>
        /// Sums live active particle count across all spawned booths on the current page.
        /// </summary>
        public int GetTotalActiveParticleCount()
        {
            int total = 0;
            for (int i = 0; i < boothSlots.Count; i++)
            {
                if (boothSlots[i].loopDriver != null)
                {
                    total += boothSlots[i].loopDriver.GetActiveParticleCount();
                }
            }

            return total;
        }

        private void HandleGlobalHotkeys()
        {
            if (VfxGalleryInput.GetKeyDown(VfxGalleryKey.H))
            {
                ToggleHudVisibility();
            }

            if (VfxGalleryInput.GetKeyDown(VfxGalleryKey.B))
            {
                CycleEnvironmentMode();
            }

            if (VfxGalleryInput.GetKeyDown(VfxGalleryKey.P))
            {
                TogglePaused();
            }

            if (VfxGalleryInput.GetKeyDown(VfxGalleryKey.F))
            {
                ToggleFocusMode();
            }

            if (VfxGalleryInput.GetKeyDown(VfxGalleryKey.Backspace))
            {
                ReplayFocusedOrAll();
            }

            if (VfxGalleryInput.GetKeyDown(VfxGalleryKey.LeftArrow) || VfxGalleryInput.GetKeyDown(VfxGalleryKey.A))
            {
                PrevPage();
            }

            if (VfxGalleryInput.GetKeyDown(VfxGalleryKey.RightArrow) || VfxGalleryInput.GetKeyDown(VfxGalleryKey.D))
            {
                NextPage();
            }

            if (VfxGalleryInput.GetKeyDown(VfxGalleryKey.Digit0) || VfxGalleryInput.GetKeyDown(VfxGalleryKey.Backquote))
            {
                ResetLutToOriginal();
            }

            int maxSlotHotkeys = Mathf.Min(SlotsPerPage, SlotHotkeyMap.Length);
            for (int i = 0; i < maxSlotHotkeys; i++)
            {
                if (VfxGalleryInput.GetKeyDown(SlotHotkeyMap[i]))
                {
                    FocusSlot(i);
                    break;
                }
            }
        }

        private void HandleGridViewportClicked(Ray clickRay)
        {
            if (Physics.Raycast(clickRay, out RaycastHit hit, 120f, ~0, QueryTriggerInteraction.Collide))
            {
                VfxBoothHitTarget target = hit.collider.GetComponentInParent<VfxBoothHitTarget>();
                if (target != null)
                {
                    FocusSlot(target.SlotIndex);
                }
            }
        }

        private void HandleExitFocusRequested()
        {
            ExitFocus(instant: false);
        }

        private bool IsScreenPointOverHud(Vector2 screenPosition)
        {
            Vector2 guiPoint = VfxGalleryInput.ScreenToGuiPoint(screenPosition);
            for (int i = 0; i < hudBlockingRects.Count; i++)
            {
                if (hudBlockingRects[i].Contains(guiPoint))
                {
                    return true;
                }
            }

            return false;
        }

        private void ApplyActiveLutToDriver(VfxLoopDriver driver)
        {
            if (driver == null)
            {
                return;
            }

            if (activeLutPresetIndex < 0 || catalog == null)
            {
                driver.ApplyLutSwap(null, null);
                return;
            }

            VfxLutPreset preset = catalog.GetLutPreset(activeLutPresetIndex);
            if (preset == null)
            {
                driver.ApplyLutSwap(null, null);
                return;
            }

            Color? lightTint = preset.overrideLightTint ? preset.lightTint : (Color?)null;
            driver.ApplyLutSwap(preset.lutTexture, lightTint, preset.lutRow);
        }

        private void EnsureCameraRigReference()
        {
            if (cameraRig == null)
            {
                cameraRig = FindFirstObjectByType<VfxOrbitCameraRig>();
            }

            if (cameraRig == null)
            {
                Camera mainCam = Camera.main != null ? Camera.main : FindFirstObjectByType<Camera>();
                if (mainCam != null)
                {
                    cameraRig = mainCam.GetComponent<VfxOrbitCameraRig>();
                    if (cameraRig == null)
                    {
                        cameraRig = mainCam.gameObject.AddComponent<VfxOrbitCameraRig>();
                    }
                }
            }
        }

        private void SubscribeCameraRig()
        {
            if (cameraRig == null)
            {
                return;
            }

            cameraRig.IsPointerOverUi = IsScreenPointOverHud;
            cameraRig.OnGridViewportClicked -= HandleGridViewportClicked;
            cameraRig.OnGridViewportClicked += HandleGridViewportClicked;
            cameraRig.OnExitFocusRequested -= HandleExitFocusRequested;
            cameraRig.OnExitFocusRequested += HandleExitFocusRequested;
        }

        private void UnsubscribeCameraRig()
        {
            if (cameraRig == null)
            {
                return;
            }

            if (cameraRig.IsPointerOverUi == (Func<Vector2, bool>)IsScreenPointOverHud)
            {
                cameraRig.IsPointerOverUi = null;
            }

            cameraRig.OnGridViewportClicked -= HandleGridViewportClicked;
            cameraRig.OnExitFocusRequested -= HandleExitFocusRequested;
        }

        private void RestoreTimeScaleIfModified()
        {
            if (timeScaleModified)
            {
                Time.timeScale = originalTimeScale > 0.001f ? originalTimeScale : 1.0f;
                currentTimeScale = Time.timeScale;
                timeScaleModified = false;
            }
        }

        private void EnsureStageBuilt()
        {
            if (boothSlots.Count == SlotsPerPage)
            {
                return;
            }

            DestroyStageBooths();
            EnsureStageAssets();

            if (stageRoot == null)
            {
                Transform existing = transform.Find("GalleryStageRoot");
                if (existing != null)
                {
                    stageRoot = existing;
                }
                else
                {
                    GameObject rootGo = new GameObject("GalleryStageRoot");
                    rootGo.transform.SetParent(transform, false);
                    stageRoot = rootGo.transform;
                }
            }

            int cols = Columns;
            int rws = Rows;
            float halfW = (cols - 1) * 0.5f * boothSpacingX;
            float halfD = (rws - 1) * 0.5f * boothSpacingZ;

            for (int r = 0; r < rws; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int slotIdx = r * cols + c;
                    // Row 0 is placed at +Z (upper screen row) and Row N-1 at -Z (lower screen row)
                    // so slot numbers [1..4] read naturally left-to-right, top-to-bottom.
                    float x = c * boothSpacingX - halfW;
                    float z = halfD - r * boothSpacingZ;
                    Vector3 center = stageRoot.TransformPoint(new Vector3(x, 0f, z));

                    BoothSlotRuntime slot = CreateBoothSlot(slotIdx, new Vector3(x, 0f, z), center);
                    boothSlots.Add(slot);
                }
            }
        }

        private BoothSlotRuntime CreateBoothSlot(int slotIndex, Vector3 localPos, Vector3 worldPos)
        {
            GameObject boothGo = new GameObject("Booth_" + (slotIndex + 1));
            boothGo.transform.SetParent(stageRoot, false);
            boothGo.transform.localPosition = localPos;

            // 1. Dark opaque URP Lit floor pad with ZWrite ON so depth-intersection shields & point lights shine.
            GameObject floorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floorGo.name = "FloorPad";
            floorGo.transform.SetParent(boothGo.transform, false);
            floorGo.transform.localPosition = new Vector3(0f, -0.07f, 0f);
            floorGo.transform.localScale = new Vector3(boothPadSize, 0.14f, boothPadSize);

            Collider floorCol = floorGo.GetComponent<Collider>();
            if (floorCol != null)
            {
                DestroyObjectSafe(floorCol);
            }

            MeshRenderer floorRend = floorGo.GetComponent<MeshRenderer>();
            if (floorRend != null)
            {
                floorRend.sharedMaterial = floorMaterial;
                floorRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                floorRend.receiveShadows = true;
            }

            // 2. Subtle circular pedestal ring on top of the dark floor for scale & grounding reference.
            GameObject ringGo = new GameObject("PedestalRing");
            ringGo.transform.SetParent(boothGo.transform, false);
            ringGo.transform.localPosition = new Vector3(0f, 0.005f, 0f);
            MeshFilter ringFilter = ringGo.AddComponent<MeshFilter>();
            ringFilter.sharedMesh = pedestalRingMesh;
            MeshRenderer ringRend = ringGo.AddComponent<MeshRenderer>();
            ringRend.sharedMaterial = ringIdleMaterial;
            ringRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ringRend.receiveShadows = false;

            // 3. Soft dark backdrop wall behind the pad (auto-hidden in Focus Mode for unobstructed 360 orbit).
            GameObject backdropGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            backdropGo.name = "IsolationBackdrop";
            backdropGo.transform.SetParent(boothGo.transform, false);
            backdropGo.transform.localPosition = new Vector3(0f, 1.25f, boothPadSize * 0.5f - 0.05f);
            backdropGo.transform.localScale = new Vector3(boothPadSize, 2.5f, 0.08f);

            Collider backdropCol = backdropGo.GetComponent<Collider>();
            if (backdropCol != null)
            {
                DestroyObjectSafe(backdropCol);
            }

            MeshRenderer backdropRend = backdropGo.GetComponent<MeshRenderer>();
            if (backdropRend != null)
            {
                backdropRend.sharedMaterial = backdropMaterial;
                backdropRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                backdropRend.receiveShadows = false;
            }

            backdropGo.SetActive(showBackdropsInGridMode);

            // 4. Invisible trigger collider for reliable one-click focus raycasting in Grid Mode.
            GameObject hitGo = new GameObject("ClickHitBox");
            hitGo.transform.SetParent(boothGo.transform, false);
            BoxCollider hitBox = hitGo.AddComponent<BoxCollider>();
            hitBox.isTrigger = true;
            hitBox.center = new Vector3(0f, 1.45f, 0f);
            hitBox.size = new Vector3(boothPadSize * 0.94f, 3.0f, boothPadSize * 0.94f);
            VfxBoothHitTarget hitTarget = hitGo.AddComponent<VfxBoothHitTarget>();
            hitTarget.Initialize(slotIndex);

            // 5. Anchor transform where the catalog prefab is spawned.
            GameObject vfxAnchorGo = new GameObject("VfxAnchor");
            vfxAnchorGo.transform.SetParent(boothGo.transform, false);
            vfxAnchorGo.transform.localPosition = Vector3.zero;

            return new BoothSlotRuntime
            {
                slotIndex = slotIndex,
                root = boothGo.transform,
                vfxAnchor = vfxAnchorGo.transform,
                backdropObject = backdropGo,
                hitCollider = hitBox,
                ringRenderer = ringRend,
                worldCenter = worldPos
            };
        }

        private void UpdateStageFocusVisuals()
        {
            bool inFocus = focusedSlotIndex >= 0;
            Camera activeCam = ResolveActiveCamera();

            for (int i = 0; i < boothSlots.Count; i++)
            {
                BoothSlotRuntime slot = boothSlots[i];
                bool isThisFocused = inFocus && i == focusedSlotIndex;

                if (slot.backdropObject != null)
                {
                    slot.backdropObject.SetActive(!inFocus && showBackdropsInGridMode);
                }

                if (slot.hitCollider != null)
                {
                    slot.hitCollider.enabled = !inFocus;
                }

                if (slot.ringRenderer != null)
                {
                    slot.ringRenderer.sharedMaterial = isThisFocused ? ringFocusMaterial : ringIdleMaterial;
                }

                if (slot.vfxAnchor != null && hideNonFocusedVfxInFocusMode)
                {
                    slot.vfxAnchor.gameObject.SetActive(!inFocus || isThisFocused);
                }

                if (slot.impactDrivers != null && slot.impactDrivers.Length > 0)
                {
                    bool allowImpact = inFocus
                        ? (enableImpactFramesInFocusMode && isThisFocused)
                        : allowImpactFramesInGridMode;

                    for (int d = 0; d < slot.impactDrivers.Length; d++)
                    {
                        VfxImpactFrameDriver driver = slot.impactDrivers[d];
                        if (driver != null)
                        {
                            driver.OverrideCamera = activeCam;
                            driver.AllowScreenEffects = allowImpact;
                        }
                    }
                }
            }
        }

        private void UpdateGridCameraFraming(bool instant)
        {
            if (cameraRig == null)
            {
                return;
            }

            Camera cam = cameraRig.TargetCamera;
            float vFovDeg = cam != null ? cam.fieldOfView : 42f;
            float aspect = cam != null && cam.aspect > 0.1f ? cam.aspect : (16f / 9f);
            lastComputedAspect = aspect;

            float halfWidth = (Columns - 1) * 0.5f * boothSpacingX + boothPadSize * 0.62f;
            float halfDepth = (Rows - 1) * 0.5f * boothSpacingZ + boothPadSize * 0.62f;

            float vFovRad = vFovDeg * Mathf.Deg2Rad;
            float hFovRad = 2f * Mathf.Atan(Mathf.Tan(vFovRad * 0.5f) * aspect);

            float distForWidth = halfWidth / Mathf.Max(0.1f, Mathf.Tan(hFovRad * 0.5f));
            float distForDepth = (halfDepth * 0.88f + 1.4f) / Mathf.Max(0.1f, Mathf.Tan(vFovRad * 0.5f));
            float framedDistance = Mathf.Max(distForWidth, distForDepth) * 1.18f;

            Vector3 gridCenter = stageRoot != null ? stageRoot.position + new Vector3(0f, 0.55f, 0f) : new Vector3(0f, 0.55f, 0f);
            cameraRig.SetGridOverview(gridCenter, framedDistance, yaw: 0f, pitch: 32f, instant: instant);
        }

        private void EnsureStageAssets()
        {
            if (floorMaterial == null)
            {
                floorMaterial = CreateOpaqueStageMaterial("GalleryFloorPadMat", floorBaseColor, 0.36f, 0.08f);
                ownedStageAssets.Add(floorMaterial);
            }

            if (backdropMaterial == null)
            {
                backdropMaterial = CreateOpaqueStageMaterial("GalleryBackdropMat", backdropColor, 0.08f, 0.0f);
                ownedStageAssets.Add(backdropMaterial);
            }

            if (ringIdleMaterial == null)
            {
                ringIdleMaterial = CreateUnlitAccentMaterial("GalleryRingIdleMat", ringIdleColor);
                ownedStageAssets.Add(ringIdleMaterial);
            }

            if (ringFocusMaterial == null)
            {
                ringFocusMaterial = CreateUnlitAccentMaterial("GalleryRingFocusMat", ringFocusColor);
                ownedStageAssets.Add(ringFocusMaterial);
            }

            if (pedestalRingMesh == null)
            {
                pedestalRingMesh = BuildPedestalRingMesh(innerRadius: 1.80f, outerRadius: 1.88f, segments: 64);
                ownedStageAssets.Add(pedestalRingMesh);
            }

            if (floorGridTexture == null)
            {
                floorGridTexture = VfxGalleryEnvironmentPresets.CreateMatteGridTexture(resolution: 256, lineDarken: 0.18f);
                ownedStageAssets.Add(floorGridTexture);
            }
        }

        private static Material CreateOpaqueStageMaterial(string matName, Color color, float smoothness, float metallic)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }

            Material mat = new Material(shader)
            {
                name = matName,
                hideFlags = HideFlags.DontSave
            };

            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", color);
            }
            if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", color);
            }
            if (mat.HasProperty("_Smoothness"))
            {
                mat.SetFloat("_Smoothness", smoothness);
            }
            if (mat.HasProperty("_Glossiness"))
            {
                mat.SetFloat("_Glossiness", smoothness);
            }
            if (mat.HasProperty("_Metallic"))
            {
                mat.SetFloat("_Metallic", metallic);
            }
            if (mat.HasProperty("_ZWrite"))
            {
                mat.SetFloat("_ZWrite", 1f);
            }

            return mat;
        }

        private static Material CreateUnlitAccentMaterial(string matName, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }

            Material mat = new Material(shader)
            {
                name = matName,
                hideFlags = HideFlags.DontSave
            };

            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", color);
            }
            if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", color);
            }

            return mat;
        }

        private static Mesh BuildPedestalRingMesh(float innerRadius, float outerRadius, int segments)
        {
            int segCount = Mathf.Max(16, segments);
            Vector3[] vertices = new Vector3[segCount * 2];
            Vector3[] normals = new Vector3[segCount * 2];
            Vector2[] uvs = new Vector2[segCount * 2];
            int[] triangles = new int[segCount * 6];

            for (int i = 0; i < segCount; i++)
            {
                float angle = (i / (float)segCount) * Mathf.PI * 2f;
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);

                int vInner = i * 2;
                int vOuter = vInner + 1;

                vertices[vInner] = new Vector3(cos * innerRadius, 0f, sin * innerRadius);
                vertices[vOuter] = new Vector3(cos * outerRadius, 0f, sin * outerRadius);
                normals[vInner] = Vector3.up;
                normals[vOuter] = Vector3.up;
                uvs[vInner] = new Vector2(i / (float)segCount, 0f);
                uvs[vOuter] = new Vector2(i / (float)segCount, 1f);

                int next = (i + 1) % segCount;
                int nInner = next * 2;
                int nOuter = nInner + 1;

                int t = i * 6;
                triangles[t + 0] = vInner;
                triangles[t + 1] = nOuter;
                triangles[t + 2] = vOuter;

                triangles[t + 3] = vInner;
                triangles[t + 4] = nInner;
                triangles[t + 5] = nOuter;
            }

            Mesh mesh = new Mesh
            {
                name = "GalleryPedestalRingMesh",
                hideFlags = HideFlags.DontSave
            };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        private void ClearSpawnedVfx()
        {
            for (int i = 0; i < boothSlots.Count; i++)
            {
                BoothSlotRuntime slot = boothSlots[i];
                if (slot.spawnedInstance != null)
                {
                    DestroyObjectSafe(slot.spawnedInstance);
                    slot.spawnedInstance = null;
                }

                slot.loopDriver = null;
                slot.impactDrivers = null;
                slot.boundEntry = null;
            }
        }

        private void DestroyStageBooths()
        {
            ClearSpawnedVfx();
            for (int i = 0; i < boothSlots.Count; i++)
            {
                if (boothSlots[i].root != null)
                {
                    DestroyObjectSafe(boothSlots[i].root.gameObject);
                }
            }

            boothSlots.Clear();
        }

        private void DestroyStageAssets()
        {
            for (int i = 0; i < ownedStageAssets.Count; i++)
            {
                if (ownedStageAssets[i] != null)
                {
                    DestroyObjectSafe(ownedStageAssets[i]);
                }
            }

            ownedStageAssets.Clear();
            floorMaterial = null;
            backdropMaterial = null;
            ringIdleMaterial = null;
            ringFocusMaterial = null;
            pedestalRingMesh = null;
            floorGridTexture = null;
        }

        private static void DestroyObjectSafe(UnityEngine.Object obj)
        {
            if (obj == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }
        }

        #region Environment Lighting & Backdrop Switching

        private Camera ResolveActiveCamera()
        {
            if (cameraRig != null && cameraRig.TargetCamera != null)
            {
                return cameraRig.TargetCamera;
            }

            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                return mainCam;
            }

            return FindFirstObjectByType<Camera>();
        }

        private void CaptureOriginalEnvironmentStateOnce()
        {
            if (environmentStateCaptured)
            {
                return;
            }

            environmentStateCaptured = true;
            originalFogEnabled = RenderSettings.fog;
            originalFogMode = RenderSettings.fogMode;
            originalFogColor = RenderSettings.fogColor;
            originalFogStartDistance = RenderSettings.fogStartDistance;
            originalFogEndDistance = RenderSettings.fogEndDistance;
            originalAmbientMode = RenderSettings.ambientMode;
            originalAmbientLight = RenderSettings.ambientLight;
        }

        private void RestoreEnvironmentSettingsIfModified()
        {
            if (environmentStateCaptured)
            {
                if (controlSceneFog)
                {
                    RenderSettings.fog = originalFogEnabled;
                    RenderSettings.fogMode = originalFogMode;
                    RenderSettings.fogColor = originalFogColor;
                    RenderSettings.fogStartDistance = originalFogStartDistance;
                    RenderSettings.fogEndDistance = originalFogEndDistance;
                }

                if (controlAmbientLighting)
                {
                    RenderSettings.ambientMode = originalAmbientMode;
                    RenderSettings.ambientLight = originalAmbientLight;
                }

                environmentStateCaptured = false;
            }

            for (int i = 0; i < suppressedDirectionalLights.Count; i++)
            {
                ExternalLightSnapshot snap = suppressedDirectionalLights[i];
                if (snap.light != null)
                {
                    snap.light.enabled = snap.originalEnabled;
                    snap.light.intensity = snap.originalIntensity;
                }
            }

            suppressedDirectionalLights.Clear();
        }

        private void EnsureEnvironmentDirectionalLight()
        {
            if (environmentDirectionalLight != null)
            {
                return;
            }

            Transform searchRoot = stageRoot != null ? stageRoot : transform;
            Transform existingChild = searchRoot.Find("GalleryEnvironmentLight");
            if (existingChild != null)
            {
                environmentDirectionalLight = existingChild.GetComponent<Light>();
                if (environmentDirectionalLight != null)
                {
                    return;
                }
            }

            GameObject lightGo = new GameObject("GalleryEnvironmentLight");
            lightGo.transform.SetParent(searchRoot, false);
            lightGo.transform.localPosition = Vector3.zero;
            lightGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.shadows = LightShadows.Soft;
            dirLight.shadowStrength = 0.65f;
            dirLight.enabled = false;
            dirLight.intensity = 0f;

            environmentDirectionalLight = dirLight;
            ownedEnvironmentLight = true;
        }

        private void SuppressUnmanagedSceneDirectionalLights()
        {
            Light[] sceneLights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < sceneLights.Length; i++)
            {
                Light l = sceneLights[i];
                if (l == null || l == environmentDirectionalLight || l.type != LightType.Directional)
                {
                    continue;
                }

                // Skip lights owned by spawned VFX prefabs under any booth anchor.
                if (IsLightInsideBoothVfx(l.transform))
                {
                    continue;
                }

                if (!IsLightAlreadyTracked(l))
                {
                    suppressedDirectionalLights.Add(new ExternalLightSnapshot
                    {
                        light = l,
                        originalEnabled = l.enabled,
                        originalIntensity = l.intensity
                    });
                }

                l.enabled = false;
            }
        }

        private bool IsLightInsideBoothVfx(Transform lightTransform)
        {
            for (int i = 0; i < boothSlots.Count; i++)
            {
                Transform anchor = boothSlots[i].vfxAnchor;
                if (anchor != null && lightTransform.IsChildOf(anchor))
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsLightAlreadyTracked(Light candidate)
        {
            for (int i = 0; i < suppressedDirectionalLights.Count; i++)
            {
                if (suppressedDirectionalLights[i].light == candidate)
                {
                    return true;
                }
            }

            return false;
        }

        private void DestroyOwnedEnvironmentLight()
        {
            if (ownedEnvironmentLight && environmentDirectionalLight != null)
            {
                DestroyObjectSafe(environmentDirectionalLight.gameObject);
                environmentDirectionalLight = null;
                ownedEnvironmentLight = false;
            }
        }

        private void ApplyEnvironmentMode(VfxGalleryEnvironmentMode mode)
        {
            VfxGalleryEnvironmentPreset preset = VfxGalleryEnvironmentPresets.Get(mode);
            CaptureOriginalEnvironmentStateOnce();

            // 1. Camera solid background color
            Camera cam = ResolveActiveCamera();
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = preset.CameraBackgroundColor;
            }

            // 2. Linear Fog & Ambient Fill
            if (controlSceneFog)
            {
                RenderSettings.fog = preset.EnableFog;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = preset.FogColor;
                RenderSettings.fogStartDistance = preset.FogStartDistance;
                RenderSettings.fogEndDistance = preset.FogEndDistance;
            }

            if (controlAmbientLighting)
            {
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = preset.AmbientLightColor;
            }

            // 3. Controlled Directional Light (disabled/dim in Darkroom; calibrated 1.1 / 1.85 in NeutralGray / Daylight)
            EnsureEnvironmentDirectionalLight();
            SuppressUnmanagedSceneDirectionalLights();

            if (environmentDirectionalLight != null)
            {
                environmentDirectionalLight.type = LightType.Directional;
                environmentDirectionalLight.color = preset.DirectionalLightColor;
                environmentDirectionalLight.intensity = preset.DirectionalLightIntensity;
                environmentDirectionalLight.transform.rotation = Quaternion.Euler(preset.DirectionalLightEuler);
                environmentDirectionalLight.enabled = preset.EnableDirectionalLight && preset.DirectionalLightIntensity > 0.001f;
            }

            // 4. Stage Floor Pad, Backdrop Wall & Pedestal Ring Materials
            ApplyEnvironmentToStageMaterials(preset);

            // 5. HUD Panel Opacity & Contrast
            if (guiInitialized)
            {
                ApplyEnvironmentToGuiTheme(preset);
            }
        }

        private void ApplyEnvironmentToStageMaterials(VfxGalleryEnvironmentPreset preset)
        {
            bool isDarkroom = preset.Mode == VfxGalleryEnvironmentMode.Darkroom;
            Color targetFloorColor = isDarkroom ? floorBaseColor : preset.FloorBaseColor;
            Color targetBackdropColor = isDarkroom ? backdropColor : preset.BackdropColor;
            Color targetRingIdle = isDarkroom ? ringIdleColor : preset.RingIdleColor;
            Color targetRingFocus = isDarkroom ? ringFocusColor : preset.RingFocusColor;

            if (floorMaterial != null)
            {
                SetMaterialColor(floorMaterial, targetFloorColor);
                if (floorMaterial.HasProperty("_Smoothness"))
                {
                    floorMaterial.SetFloat("_Smoothness", preset.FloorSmoothness);
                }
                if (floorMaterial.HasProperty("_Glossiness"))
                {
                    floorMaterial.SetFloat("_Glossiness", preset.FloorSmoothness);
                }
                if (floorMaterial.HasProperty("_Metallic"))
                {
                    floorMaterial.SetFloat("_Metallic", preset.FloorMetallic);
                }

                Texture2D gridTex = preset.UseFloorGridTexture ? floorGridTexture : null;
                Vector2 gridScale = new Vector2(Mathf.Max(1f, boothPadSize), Mathf.Max(1f, boothPadSize));
                if (floorMaterial.HasProperty("_BaseMap"))
                {
                    floorMaterial.SetTexture("_BaseMap", gridTex);
                    floorMaterial.SetTextureScale("_BaseMap", gridScale);
                }
                if (floorMaterial.HasProperty("_MainTex"))
                {
                    floorMaterial.SetTexture("_MainTex", gridTex);
                    floorMaterial.SetTextureScale("_MainTex", gridScale);
                }
            }

            if (backdropMaterial != null)
            {
                SetMaterialColor(backdropMaterial, targetBackdropColor);
            }

            if (ringIdleMaterial != null)
            {
                SetMaterialColor(ringIdleMaterial, targetRingIdle);
            }

            if (ringFocusMaterial != null)
            {
                SetMaterialColor(ringFocusMaterial, targetRingFocus);
            }
        }

        private static void SetMaterialColor(Material mat, Color color)
        {
            if (mat == null)
            {
                return;
            }

            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", color);
            }
            if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", color);
            }
        }

        #endregion

        #region Dark Translucent OnGUI HUD

        private void OnGUI()
        {
            EnsureGuiResources();
            hudBlockingRects.Clear();

            float w = Screen.width;
            float h = Screen.height;

            if (!showHud)
            {
                Rect restoreRect = new Rect(w - 134f, h - 38f, 122f, 28f);
                hudBlockingRects.Add(restoreRect);
                if (GUI.Button(restoreRect, "Show HUD (H)", styleButton))
                {
                    showHud = true;
                }
                return;
            }

            if (showWorldBoothLabels && !IsFocusMode)
            {
                DrawWorldSpaceBoothLabels();
            }

            DrawTopBar(w);

            if (IsFocusMode)
            {
                DrawFocusDetailCard();
            }

            bool hasLuts = catalog != null && catalog.LutPresetCount > 0;
            float bottomBarHeight = 52f;
            float lutBarHeight = (hasLuts && showLutBar) ? 40f : 0f;

            if (hasLuts && showLutBar)
            {
                DrawLutSwapBar(w, h - bottomBarHeight - lutBarHeight - 6f, lutBarHeight);
            }

            DrawBottomControlBar(w, h - bottomBarHeight, bottomBarHeight);
        }

        private void DrawTopBar(float screenWidth)
        {
            const float barHeight = 46f;
            Rect barRect = new Rect(0f, 0f, screenWidth, barHeight);
            hudBlockingRects.Add(barRect);

            GUI.DrawTexture(barRect, texPanelBg);
            GUI.DrawTexture(new Rect(0f, barHeight - 1f, screenWidth, 1f), texBorder);

            string title = catalog != null && !string.IsNullOrWhiteSpace(catalog.galleryTitle)
                ? catalog.galleryTitle
                : "VFX SHOWCASE GALLERY (Unity 6 | No Flipbook)";

            float btnY = 9f;
            float btnH = 28f;

            // Left: Title
            float titleW = Mathf.Clamp(screenWidth * 0.23f, 160f, 330f);
            GUI.Label(new Rect(14f, 0f, titleW, barHeight), title, styleTitle);
            float leftEnd = 14f + titleW + 8f;

            // Right cluster (right-to-left): Hide | LUT | Telemetry | Dark | Gray | Day
            float rightCursor = screenWidth - 10f;

            rightCursor -= 44f;
            if (GUI.Button(new Rect(rightCursor, btnY, 44f, btnH), "Hide", styleButton))
            {
                showHud = false;
            }

            if (catalog != null && catalog.LutPresetCount > 0)
            {
                rightCursor -= 54f;
                if (GUI.Button(new Rect(rightCursor, btnY, 48f, btnH), "LUT", showLutBar ? styleButtonActive : styleButton))
                {
                    showLutBar = !showLutBar;
                }
            }

            rightCursor -= 176f;
            string telemetry = "FPS: " + Mathf.RoundToInt(smoothedFps) + "  |  Pts: " + cachedTotalParticles.ToString("N0");
            GUI.Label(new Rect(rightCursor, 0f, 170f, barHeight), telemetry, styleMetric);

            // Compact 3-mode practical lighting environment switcher: Dark | Gray | Day (Hotkey: B)
            const float envGap = 2f;
            const float darkW = 46f;
            const float grayW = 46f;
            const float dayW = 42f;
            float envGroupW = darkW + grayW + dayW + envGap * 2f;
            rightCursor -= (envGroupW + 10f);

            float envX = rightCursor;
            if (GUI.Button(
                new Rect(envX, btnY, darkW, btnH),
                "Dark",
                currentEnvironmentMode == VfxGalleryEnvironmentMode.Darkroom ? styleButtonActive : styleButton))
            {
                SetEnvironmentMode(VfxGalleryEnvironmentMode.Darkroom);
            }
            envX += darkW + envGap;

            if (GUI.Button(
                new Rect(envX, btnY, grayW, btnH),
                "Gray",
                currentEnvironmentMode == VfxGalleryEnvironmentMode.NeutralGray ? styleButtonActive : styleButton))
            {
                SetEnvironmentMode(VfxGalleryEnvironmentMode.NeutralGray);
            }
            envX += grayW + envGap;

            if (GUI.Button(
                new Rect(envX, btnY, dayW, btnH),
                "Day",
                currentEnvironmentMode == VfxGalleryEnvironmentMode.Daylight ? styleButtonActive : styleButton))
            {
                SetEnvironmentMode(VfxGalleryEnvironmentMode.Daylight);
            }

            // Center: Page Navigation & Grid/Focus Toggle (centered cleanly in remaining span)
            float centerClusterWidth = 326f;
            float availCenterSpan = rightCursor - 10f - leftEnd;
            float centerX = availCenterSpan >= centerClusterWidth
                ? leftEnd + (availCenterSpan - centerClusterWidth) * 0.5f
                : Mathf.Max(leftEnd, rightCursor - centerClusterWidth - 6f);

            if (GUI.Button(new Rect(centerX, btnY, 66f, btnH), "< Prev", styleButton))
            {
                PrevPage();
            }

            string pageText = "Page " + (currentPageIndex + 1) + " / " + PageCount;
            GUI.Label(new Rect(centerX + 70f, btnY, 82f, btnH), pageText, styleMetric);

            if (GUI.Button(new Rect(centerX + 156f, btnY, 66f, btnH), "Next >", styleButton))
            {
                NextPage();
            }

            string modeLabel = IsFocusMode ? "Back to Grid" : "Focus View";
            if (GUI.Button(new Rect(centerX + 228f, btnY, 98f, btnH), modeLabel, IsFocusMode ? styleButtonActive : styleButton))
            {
                ToggleFocusMode();
            }
        }

        private void DrawWorldSpaceBoothLabels()
        {
            Camera cam = cameraRig != null ? cameraRig.TargetCamera : Camera.main;
            if (cam == null)
            {
                return;
            }

            for (int i = 0; i < boothSlots.Count; i++)
            {
                BoothSlotRuntime slot = boothSlots[i];
                if (slot.boundEntry == null)
                {
                    continue;
                }

                Vector3 anchorWorld = slot.worldCenter + new Vector3(0f, 0.05f, -boothPadSize * 0.48f);
                Vector3 screenPos = cam.WorldToScreenPoint(anchorWorld);
                if (screenPos.z <= 0.1f)
                {
                    continue;
                }

                float pillW = 196f;
                float pillH = 42f;
                float guiX = Mathf.Clamp(screenPos.x - pillW * 0.5f, 10f, Screen.width - pillW - 10f);
                float guiY = Mathf.Clamp(Screen.height - screenPos.y - 10f, 54f, Screen.height - 142f);

                Rect pillRect = new Rect(guiX, guiY, pillW, pillH);
                hudBlockingRects.Add(pillRect);

                GUI.DrawTexture(pillRect, texBadgeBg);
                GUI.DrawTexture(new Rect(pillRect.x, pillRect.y, 3f, pillRect.height), texAccentCyan);

                string header = "[" + (i + 1) + "] " + slot.boundEntry.GetDisplayLabel();
                string loopDesc = slot.boundEntry.isBurst
                    ? "Burst " + slot.boundEntry.GetClampedLoopInterval().ToString("0.0") + "s"
                    : "Loop";
                string sub = slot.boundEntry.category + "  |  " + loopDesc;

                GUI.Label(new Rect(pillRect.x + 10f, pillRect.y + 3f, pillRect.width - 14f, 19f), header, styleBadgeTitle);
                GUI.Label(new Rect(pillRect.x + 10f, pillRect.y + 21f, pillRect.width - 14f, 17f), sub, styleBadgeSub);

                if (GUI.Button(pillRect, GUIContent.none, GUIStyle.none))
                {
                    FocusSlot(i);
                }
            }
        }

        private void DrawFocusDetailCard()
        {
            if (focusedSlotIndex < 0 || focusedSlotIndex >= boothSlots.Count)
            {
                return;
            }

            BoothSlotRuntime slot = boothSlots[focusedSlotIndex];
            VfxGalleryEntry entry = slot.boundEntry;
            if (entry == null)
            {
                return;
            }

            Rect cardRect = new Rect(14f, 58f, 384f, 184f);
            hudBlockingRects.Add(cardRect);

            GUI.DrawTexture(cardRect, texCardBg);
            GUI.DrawTexture(new Rect(cardRect.x, cardRect.y, 3f, cardRect.height), texAccentCyan);
            GUI.DrawTexture(new Rect(cardRect.x, cardRect.y, cardRect.width, 1f), texBorder);
            GUI.DrawTexture(new Rect(cardRect.x, cardRect.yMax - 1f, cardRect.width, 1f), texBorder);

            float x = cardRect.x + 14f;
            float y = cardRect.y + 10f;
            float innerW = cardRect.width - 26f;

            GUI.Label(new Rect(x, y, innerW, 24f), "[" + (focusedSlotIndex + 1) + "] " + entry.GetDisplayLabel(), styleCardTitle);
            y += 26f;

            string lutName = activeLutPresetIndex >= 0 && catalog != null && catalog.GetLutPreset(activeLutPresetIndex) != null
                ? catalog.GetLutPreset(activeLutPresetIndex).name
                : "Original";

            int slotParticles = slot.loopDriver != null ? slot.loopDriver.GetActiveParticleCount() : 0;
            string modeStr = entry.isBurst
                ? "Burst (" + entry.GetClampedLoopInterval().ToString("0.0") + "s)"
                : "Continuous";

            GUI.Label(new Rect(x, y, innerW, 18f), "Category: " + entry.category + "   |   Mode: " + modeStr, styleLabel);
            y += 20f;

            GUI.Label(new Rect(x, y, innerW, 18f), "Tech: " + (string.IsNullOrWhiteSpace(entry.techTags) ? "URP 17" : entry.techTags), styleMuted);
            y += 20f;

            string envName = VfxGalleryEnvironmentPresets.Get(currentEnvironmentMode).DisplayName;
            GUI.Label(
                new Rect(x, y, innerW, 18f),
                "Particles: " + slotParticles.ToString("N0") + "  |  LUT: " + lutName + "  |  Env: " + envName,
                styleLabel);
            y += 24f;

            // Quick card action buttons
            if (GUI.Button(new Rect(x, y, 94f, 26f), "Back to Grid", styleButtonActive))
            {
                ExitFocus();
            }

            if (GUI.Button(new Rect(x + 98f, y, 66f, 26f), "Replay", styleButton))
            {
                ReplayFocusedOrAll();
            }

            if (GUI.Button(new Rect(x + 168f, y, 86f, 26f), "Reset (R)", styleButton))
            {
                if (cameraRig != null)
                {
                    cameraRig.ResetView();
                }
            }

            string impactLabel = enableImpactFramesInFocusMode ? "Impact: ON" : "Impact: OFF";
            if (GUI.Button(
                new Rect(x + 258f, y, 96f, 26f),
                impactLabel,
                enableImpactFramesInFocusMode ? styleButtonActive : styleButton))
            {
                EnableImpactFramesInFocusMode = !enableImpactFramesInFocusMode;
            }

            y += 32f;
            GUI.Label(
                new Rect(x, y, innerW, 32f),
                "LMB Drag: Orbit 360 deg  |  Wheel: Zoom  |  B: Env\nRMB/MMB Drag: Height  |  R: Reset  |  ESC: Grid",
                styleMuted);
        }

        private void DrawLutSwapBar(float screenWidth, float y, float height)
        {
            int presetCount = catalog != null ? catalog.LutPresetCount : 0;
            if (presetCount <= 0)
            {
                return;
            }

            float btnW = 86f;
            float gap = 6f;
            float labelW = 78f;
            float totalW = labelW + (presetCount + 1) * btnW + presetCount * gap + 22f;
            totalW = Mathf.Min(totalW, screenWidth - 20f);

            Rect barRect = new Rect((screenWidth - totalW) * 0.5f, y, totalW, height);
            hudBlockingRects.Add(barRect);

            GUI.DrawTexture(barRect, texPanelBg);
            GUI.DrawTexture(new Rect(barRect.x, barRect.y, barRect.width, 1f), texBorder);

            float cursorX = barRect.x + 10f;
            float btnY = barRect.y + 6f;
            float btnH = height - 12f;

            GUI.Label(new Rect(cursorX, barRect.y, labelW, height), "LUT SWAP:", styleMuted);
            cursorX += labelW;

            // Original button
            bool origSelected = activeLutPresetIndex < 0;
            if (GUI.Button(new Rect(cursorX, btnY, btnW, btnH), "Original", origSelected ? styleButtonActive : styleButton))
            {
                ApplyLutPresetIndex(-1);
            }
            cursorX += btnW + gap;

            // Preset buttons
            for (int i = 0; i < presetCount; i++)
            {
                VfxLutPreset preset = catalog.GetLutPreset(i);
                string presetLabel = preset != null && !string.IsNullOrWhiteSpace(preset.name)
                    ? preset.name
                    : ("LUT " + (i + 1));

                bool selected = activeLutPresetIndex == i;
                Rect btnRect = new Rect(cursorX, btnY, btnW, btnH);
                if (GUI.Button(btnRect, presetLabel, selected ? styleButtonActive : styleButton))
                {
                    ApplyLutPresetIndex(i);
                }

                // Subtle element color indicator bar at the bottom of each LUT button
                if (preset != null)
                {
                    Color prevColor = GUI.color;
                    GUI.color = preset.GetUiAccentColor();
                    GUI.DrawTexture(new Rect(btnRect.x + 4f, btnRect.yMax - 3f, btnRect.width - 8f, 2f), texWhite);
                    GUI.color = prevColor;
                }

                cursorX += btnW + gap;
                if (cursorX + btnW > barRect.xMax - 6f)
                {
                    break;
                }
            }
        }

        private void DrawBottomControlBar(float screenWidth, float y, float height)
        {
            Rect barRect = new Rect(0f, y, screenWidth, height);
            hudBlockingRects.Add(barRect);

            GUI.DrawTexture(barRect, texPanelBg);
            GUI.DrawTexture(new Rect(0f, y, screenWidth, 1f), texBorder);

            float btnY = y + 11f;
            float btnH = 30f;
            float x = 14f;

            // Play / Pause
            string playLabel = isPaused ? "Play (P)" : "Pause (P)";
            if (GUI.Button(new Rect(x, btnY, 82f, btnH), playLabel, isPaused ? styleButtonActive : styleButton))
            {
                TogglePaused();
            }
            x += 88f;

            // Replay All
            if (GUI.Button(new Rect(x, btnY, 90f, btnH), "Replay All", styleButton))
            {
                ReplayAll();
            }
            x += 102f;

            // Speed buttons: 0.25x | 0.5x | 1.0x
            GUI.Label(new Rect(x, y, 48f, height), "Speed:", styleMuted);
            x += 50f;

            for (int i = 0; i < TimeScalePresets.Length; i++)
            {
                float speed = TimeScalePresets[i];
                bool active = Mathf.Abs(currentTimeScale - speed) < 0.02f;
                string speedLabel = speed.ToString("0.##") + "x";
                if (GUI.Button(new Rect(x, btnY, 54f, btnH), speedLabel, active ? styleButtonActive : styleButton))
                {
                    SetTimeScale(speed);
                }
                x += 58f;
            }

            // Right cluster: Quick-focus booth buttons [1]..[N]
            int activeCount = 0;
            for (int i = 0; i < boothSlots.Count; i++)
            {
                if (boothSlots[i].boundEntry != null)
                {
                    activeCount++;
                }
            }

            if (activeCount <= 0)
            {
                return;
            }

            float availRight = Mathf.Max(220f, screenWidth - x - 20f);
            float slotGap = 6f;
            float slotBtnW = Mathf.Clamp((availRight - (activeCount - 1) * slotGap) / activeCount, 108f, 168f);
            float totalSlotsW = activeCount * slotBtnW + (activeCount - 1) * slotGap;
            float slotX = Mathf.Max(x + 12f, screenWidth - totalSlotsW - 14f);

            for (int i = 0; i < boothSlots.Count; i++)
            {
                BoothSlotRuntime slot = boothSlots[i];
                if (slot.boundEntry == null)
                {
                    continue;
                }

                bool isFocused = focusedSlotIndex == i;
                string label = "[" + (i + 1) + "] " + TruncateLabel(slot.boundEntry.GetDisplayLabel(), 15);
                if (GUI.Button(new Rect(slotX, btnY, slotBtnW, btnH), label, isFocused ? styleButtonActive : styleButton))
                {
                    if (isFocused)
                    {
                        ExitFocus();
                    }
                    else
                    {
                        FocusSlot(i);
                    }
                }

                slotX += slotBtnW + slotGap;
            }
        }

        private static string TruncateLabel(string text, int maxChars)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= maxChars)
            {
                return text ?? string.Empty;
            }

            return text.Substring(0, Mathf.Max(1, maxChars - 2)) + "..";
        }

        private void EnsureGuiResources()
        {
            if (guiInitialized)
            {
                return;
            }

            guiInitialized = true;

            VfxGalleryEnvironmentPreset preset = VfxGalleryEnvironmentPresets.Get(currentEnvironmentMode);
            texPanelBg = CreateSolidTexture(preset.HudPanelBgColor);
            texCardBg = CreateSolidTexture(preset.HudCardBgColor);
            texBorder = CreateSolidTexture(preset.HudBorderColor);
            texBtnNormal = CreateSolidTexture(preset.HudButtonNormalColor);
            texBtnHover = CreateSolidTexture(preset.HudButtonHoverColor);
            texBtnActive = CreateSolidTexture(preset.HudButtonActiveColor);
            texAccentCyan = CreateSolidTexture(preset.HudAccentColor);
            texBadgeBg = CreateSolidTexture(preset.HudBadgeBgColor);
            texWhite = CreateSolidTexture(Color.white);

            styleTitle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            styleTitle.normal.textColor = new Color(0.92f, 0.96f, 1.0f, 1.0f);

            styleCardTitle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            styleCardTitle.normal.textColor = new Color(0.95f, 0.98f, 1.0f, 1.0f);

            styleLabel = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleLeft
            };
            styleLabel.normal.textColor = new Color(0.86f, 0.90f, 0.96f, 1.0f);

            styleMuted = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = true
            };
            styleMuted.normal.textColor = new Color(0.62f, 0.70f, 0.80f, 1.0f);

            styleMetric = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            styleMetric.normal.textColor = new Color(0.76f, 0.90f, 1.0f, 1.0f);

            styleButton = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(6, 6, 2, 2)
            };
            styleButton.normal.background = texBtnNormal;
            styleButton.hover.background = texBtnHover;
            styleButton.active.background = texBtnActive;
            styleButton.normal.textColor = new Color(0.88f, 0.92f, 0.97f, 1.0f);
            styleButton.hover.textColor = Color.white;
            styleButton.active.textColor = Color.white;

            styleButtonActive = new GUIStyle(styleButton);
            styleButtonActive.normal.background = texBtnActive;
            styleButtonActive.hover.background = texBtnActive;
            styleButtonActive.normal.textColor = Color.white;

            styleBadgeTitle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            styleBadgeTitle.normal.textColor = new Color(0.94f, 0.97f, 1.0f, 1.0f);

            styleBadgeSub = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                alignment = TextAnchor.MiddleLeft
            };
            styleBadgeSub.normal.textColor = new Color(0.64f, 0.75f, 0.86f, 1.0f);
        }

        private static Texture2D CreateSolidTexture(Color color)
        {
            Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.DontSave
            };
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }

        private void ApplyEnvironmentToGuiTheme(VfxGalleryEnvironmentPreset preset)
        {
            SetSolidTextureColor(texPanelBg, preset.HudPanelBgColor);
            SetSolidTextureColor(texCardBg, preset.HudCardBgColor);
            SetSolidTextureColor(texBorder, preset.HudBorderColor);
            SetSolidTextureColor(texBtnNormal, preset.HudButtonNormalColor);
            SetSolidTextureColor(texBtnHover, preset.HudButtonHoverColor);
            SetSolidTextureColor(texBtnActive, preset.HudButtonActiveColor);
            SetSolidTextureColor(texAccentCyan, preset.HudAccentColor);
            SetSolidTextureColor(texBadgeBg, preset.HudBadgeBgColor);
        }

        private static void SetSolidTextureColor(Texture2D tex, Color color)
        {
            if (tex == null)
            {
                return;
            }

            tex.SetPixel(0, 0, color);
            tex.Apply();
        }

        private void DestroyGuiTextures()
        {
            DestroyObjectSafe(texPanelBg);
            DestroyObjectSafe(texCardBg);
            DestroyObjectSafe(texBorder);
            DestroyObjectSafe(texBtnNormal);
            DestroyObjectSafe(texBtnHover);
            DestroyObjectSafe(texBtnActive);
            DestroyObjectSafe(texAccentCyan);
            DestroyObjectSafe(texBadgeBg);
            DestroyObjectSafe(texWhite);

            texPanelBg = null;
            texCardBg = null;
            texBorder = null;
            texBtnNormal = null;
            texBtnHover = null;
            texBtnActive = null;
            texAccentCyan = null;
            texBadgeBg = null;
            texWhite = null;
            guiInitialized = false;
        }

        #endregion
    }
}
