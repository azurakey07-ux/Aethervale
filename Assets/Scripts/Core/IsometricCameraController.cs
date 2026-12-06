using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using EnhancedTouch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using InputTouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Aethervale.Core
{
    /// <summary>
    /// Mobile-first isometric camera controller built exclusively on Unity's New Input System
    /// (EnhancedTouch for mobile touch & pinch, Mouse fallback for Editor/Desktop testing).
    /// Supports 1-finger ground-locked panning, 2-finger pinch zoom, mouse wheel zoom,
    /// UI raycast blocking, and world map boundary clamping.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class IsometricCameraController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Camera targetCamera;
        [Tooltip("Optional: otomatis sinkronkan batas pan kamera dari ukuran GridManager.")]
        [SerializeField] private Aethervale.Grid.GridManager gridManager;
        [SerializeField] private bool autoSyncBoundsFromGrid = true;

        [Header("Ground Plane & Isometric Framing")]
        [SerializeField] private float groundPlaneY = 0f;
        [SerializeField] private float defaultCameraDistance = 25f;
        [SerializeField] private Vector3 defaultIsometricEuler = new Vector3(35.264f, 45f, 0f);

        [Header("Pan & PC Keyboard Settings")]
        [SerializeField] private float panSmoothing = 15f;
        [SerializeField] private float dragThresholdPixels = 8f;
        [SerializeField] private float keyboardPanSpeed = 28f;
        [SerializeField] private float shiftPanMultiplier = 2.25f;
        [SerializeField] private float yawRotationSmoothing = 12f;

        [Header("Zoom Settings")]
        [Tooltip("Untuk Orthographic Camera: min/max orthographicSize. Untuk Perspective: min/max jarak kamera.")]
        [SerializeField] private float minZoom = 3.5f;
        [SerializeField] private float maxZoom = 128f;
        [SerializeField] private float pinchZoomSpeed = 0.015f;
        [SerializeField] private float mouseScrollZoomSpeed = 2.8f;
        [SerializeField] private float zoomSmoothing = 14f;

        [Header("Map Bounds (Ground Focus XZ)")]
        [SerializeField] private Vector2 minMapBounds = new Vector2(-440f, -430f);
        [SerializeField] private Vector2 maxMapBounds = new Vector2(568f, 578f);
        [SerializeField] private float boundsPadding = 8f;

        private Plane _groundPlane;
        private Vector3 _currentFocusPoint;
        private Vector3 _targetFocusPoint;
        private float _cameraDistance;
        private float _targetZoom;
        private float _currentYaw = 45f;
        private float _targetYaw = 45f;

        private bool _isPointerDown;
        private bool _isDragging;
        private bool _dragReleasedThisFrame;
        private bool _wasPinching;
        private bool _pointerStartedOverUI;
        private Vector2 _pointerDownScreenPos;
        private Vector2 _lastPointerScreenPos;

        private readonly List<RaycastResult> _uiRaycastResults = new List<RaycastResult>(8);

        /// <summary>
        /// True saat kamera sedang digeser melewati ambang batas drag, atau baru saja melepas drag pada frame ini.
        /// Aman dipakai oleh script lain (GridManager / CropPlot) tanpa terpengaruh Script Execution Order.
        /// </summary>
        public bool IsDragging => _isDragging || _dragReleasedThisFrame;

        /// <summary>
        /// Kunci pan sementara (misalnya saat swipe panen tanaman di Modul 3).
        /// </summary>
        public bool IsPanLocked { get; set; }

        public Camera ControlledCamera => targetCamera;

        private void Awake()
        {
            if (targetCamera == null)
            {
                targetCamera = GetComponent<Camera>();
            }

            _groundPlane = new Plane(Vector3.up, new Vector3(0f, groundPlaneY, 0f));
        }

        private void OnEnable()
        {
            EnhancedTouchSupport.Enable();
        }

        private void OnDisable()
        {
            _isPointerDown = false;
            _isDragging = false;
            _dragReleasedThisFrame = false;
            _wasPinching = false;
        }

        private void Start()
        {
            if (autoSyncBoundsFromGrid && gridManager != null)
            {
                SyncBoundsFromGrid();
            }

            InitializeFocusAndZoom();
        }

        private void Update()
        {
            if (targetCamera == null)
            {
                return;
            }

            _dragReleasedThisFrame = false;
            HandleInput();
            ApplyCameraTransform();
        }

        /// <summary>
        /// Menghentikan drag pan yang sedang berlangsung (misalnya saat swipe panen/tanam dimulai).
        /// </summary>
        public void CancelCurrentDrag()
        {
            _isPointerDown = false;
            _isDragging = false;
            _dragReleasedThisFrame = false;
            _wasPinching = false;
            _pointerStartedOverUI = false;
        }

        /// <summary>
        /// Menyelaraskan rotasi kamera ke sudut isometrik standar dari Inspector ContextMenu.
        /// </summary>
        [ContextMenu("Align Isometric Angle")]
        public void AlignIsometricAngle()
        {
            if (targetCamera == null)
            {
                targetCamera = GetComponent<Camera>();
            }

            transform.rotation = Quaternion.Euler(defaultIsometricEuler);
            if (targetCamera != null)
            {
                targetCamera.orthographic = true;
            }
        }

        /// <summary>
        /// Sinkronisasi batas pan dari GridManager yang terhubung.
        /// </summary>
        public void SyncBoundsFromGrid()
        {
            if (gridManager == null)
            {
                return;
            }

            gridManager.GetWorldBounds(out Vector2 minXZ, out Vector2 maxXZ);
            minMapBounds = minXZ;
            maxMapBounds = maxXZ;
            groundPlaneY = gridManager.GridOrigin.y;
            _groundPlane = new Plane(Vector3.up, new Vector3(0f, groundPlaneY, 0f));
            _targetFocusPoint = ClampFocusPoint(_targetFocusPoint);
        }

        /// <summary>
        /// Mengarahkan fokus kamera ke titik dunia tertentu di bidang tanah.
        /// </summary>
        public void FocusOnWorldPoint(Vector3 worldPoint, bool instant = false)
        {
            worldPoint.y = WorldTerrainSampler.SampleHeight(worldPoint.x, worldPoint.z);
            _targetFocusPoint = ClampFocusPoint(worldPoint);
            if (instant)
            {
                _currentFocusPoint = _targetFocusPoint;
                UpdatePositionFromFocus();
            }
        }

        private void InitializeFocusAndZoom()
        {
            if (TryScreenCenterToGround(out Vector3 hitPoint))
            {
                _cameraDistance = Mathf.Max(2f, Vector3.Distance(transform.position, hitPoint));
                _currentFocusPoint = ClampFocusPoint(hitPoint);
            }
            else
            {
                _cameraDistance = defaultCameraDistance;
                Vector3 center = new Vector3(
                    (minMapBounds.x + maxMapBounds.x) * 0.5f,
                    groundPlaneY,
                    (minMapBounds.y + maxMapBounds.y) * 0.5f);
                _currentFocusPoint = ClampFocusPoint(center);
            }

            _targetFocusPoint = _currentFocusPoint;
            _currentYaw = transform.eulerAngles.y;
            _targetYaw = _currentYaw;

            if (targetCamera.orthographic)
            {
                _targetZoom = Mathf.Clamp(targetCamera.orthographicSize, minZoom, maxZoom);
                targetCamera.orthographicSize = _targetZoom;
            }
            else
            {
                _targetZoom = Mathf.Clamp(_cameraDistance, minZoom, maxZoom);
                _cameraDistance = _targetZoom;
            }

            UpdatePositionFromFocus();
        }

        private void HandleInput()
        {
            HandlePcKeyboardInput();

            var activeTouches = EnhancedTouch.activeTouches;
            if (activeTouches.Count > 0)
            {
                HandleTouchInput(activeTouches);
            }
            else
            {
                _wasPinching = false;
                HandleMouseInput();
            }
        }

        private void HandlePcKeyboardInput()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return;
            }

            // 1. WASD / Arrow Keys Panning (kecepatan menyesuaikan tinggi zoom agar nyaman di peta 528m)
            Vector2 moveInput = Vector2.zero;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) moveInput.y += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) moveInput.y -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) moveInput.x += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) moveInput.x -= 1f;

            if (moveInput.sqrMagnitude > 0.001f)
            {
                moveInput.Normalize();
                Vector3 camForwardXZ = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                Vector3 camRightXZ = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;

                float zoomScale = targetCamera.orthographic
                    ? Mathf.Clamp(targetCamera.orthographicSize / 14f, 0.55f, 3.8f)
                    : Mathf.Clamp(_cameraDistance / 28f, 0.65f, 4.5f);
                float sprint = (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed) ? shiftPanMultiplier : 1f;
                Vector3 worldDelta = (camRightXZ * moveInput.x + camForwardXZ * moveInput.y)
                                   * (keyboardPanSpeed * zoomScale * sprint * Time.unscaledDeltaTime);
                _targetFocusPoint = ClampFocusPoint(_targetFocusPoint + worldDelta);
            }

            // 2. Q / E Putar Sudut Kamera Isometrik 90 Derajat (gaya game strategi PC!)
            if (kb.qKey.wasPressedThisFrame)
            {
                _targetYaw -= 90f;
            }
            else if (kb.eKey.wasPressedThisFrame)
            {
                _targetYaw += 90f;
            }

            // 3. Space / Home Kembali Cepat ke Alun-Alun Utama Desa (skala v1 = 24,24 | v2 = 72,72)
            if (kb.homeKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
            {
                float hs = WorldTerrainSampler.HorizontalScale;
                _targetYaw = defaultIsometricEuler.y;
                FocusOnWorldPoint(new Vector3(24f * hs, 0f, 24f * hs), instant: false);
            }
        }

        private void HandleTouchInput(UnityEngine.InputSystem.Utilities.ReadOnlyArray<EnhancedTouch> touches)
        {
            if (touches.Count >= 2)
            {
                _isPointerDown = false;
                _isDragging = true;

                EnhancedTouch touch0 = touches[0];
                EnhancedTouch touch1 = touches[1];

                if (!_wasPinching)
                {
                    _wasPinching = true;
                    _pointerStartedOverUI = IsScreenPointOverUI(touch0.screenPosition) ||
                                            IsScreenPointOverUI(touch1.screenPosition);
                }

                if (_pointerStartedOverUI)
                {
                    return;
                }

                Vector2 prevPos0 = touch0.screenPosition - touch0.delta;
                Vector2 prevPos1 = touch1.screenPosition - touch1.delta;

                float prevDistance = Vector2.Distance(prevPos0, prevPos1);
                float currDistance = Vector2.Distance(touch0.screenPosition, touch1.screenPosition);
                float pinchDelta = currDistance - prevDistance;

                if (Mathf.Abs(pinchDelta) > 0.01f)
                {
                    // Jari menjauh (pinch out) -> zoom in (nilai lebih kecil).
                    ApplyZoomDelta(-pinchDelta * pinchZoomSpeed);
                }

                return;
            }

            // Transisi dari 2 jari kembali ke 1 jari: reset anchor agar kamera tidak melompat.
            EnhancedTouch primaryTouch = touches[0];
            if (_wasPinching)
            {
                _wasPinching = false;
                _isPointerDown = true;
                _isDragging = false;
                _pointerStartedOverUI = IsScreenPointOverUI(primaryTouch.screenPosition);
                _pointerDownScreenPos = primaryTouch.screenPosition;
                _lastPointerScreenPos = primaryTouch.screenPosition;
                return;
            }

            switch (primaryTouch.phase)
            {
                case InputTouchPhase.Began:
                    _isPointerDown = true;
                    _isDragging = false;
                    _pointerStartedOverUI = IsScreenPointOverUI(primaryTouch.screenPosition);
                    _pointerDownScreenPos = primaryTouch.screenPosition;
                    _lastPointerScreenPos = primaryTouch.screenPosition;
                    break;

                case InputTouchPhase.Moved:
                case InputTouchPhase.Stationary:
                    if (_isPointerDown && !_pointerStartedOverUI && !IsPanLocked)
                    {
                        ProcessPointerDrag(primaryTouch.screenPosition);
                    }
                    break;

                case InputTouchPhase.Ended:
                case InputTouchPhase.Canceled:
                    _dragReleasedThisFrame = _isDragging;
                    _isPointerDown = false;
                    _isDragging = false;
                    _pointerStartedOverUI = false;
                    break;
            }
        }

        private void HandleMouseInput()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return;
            }

            Vector2 mousePos = mouse.position.ReadValue();

            // 1. PC Cursor-Centered Mouse Scroll Zoom
            float rawScrollY = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(rawScrollY) > 0.01f && !IsScreenPointOverUI(mousePos))
            {
                float normalizedScroll = Mathf.Abs(rawScrollY) > 10f ? rawScrollY / 120f : rawScrollY;
                float zoomScale = targetCamera.orthographic ? Mathf.Clamp(targetCamera.orthographicSize / 15f, 0.55f, 3.2f) : 1f;
                float prevZoom = _targetZoom;
                ApplyZoomDelta(-normalizedScroll * mouseScrollZoomSpeed * zoomScale);

                // Geser fokus halus ke arah kursor mouse saat zoom in seperti game strategi PC modern
                if (_targetZoom < prevZoom && TryScreenToGround(mousePos, out Vector3 cursorGround))
                {
                    float zoomRatio = 1f - (_targetZoom / Mathf.Max(0.1f, prevZoom));
                    Vector3 pull = (cursorGround - _targetFocusPoint) * Mathf.Clamp(zoomRatio * 0.65f, 0f, 0.35f);
                    pull.y = 0f;
                    _targetFocusPoint = ClampFocusPoint(_targetFocusPoint + pull);
                }
            }

            // 2. PC Right-Mouse / Middle-Mouse Drag selalu bisa menggeser kamera (bahkan saat mode bangun!),
            // sedangkan Left-Mouse Drag menggeser kamera saat tidak sedang mengunci pan (panen/pasang).
            bool rmbOrMmbPressed = mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame;
            bool rmbOrMmbHeld = mouse.rightButton.isPressed || mouse.middleButton.isPressed;
            bool rmbOrMmbReleased = mouse.rightButton.wasReleasedThisFrame || mouse.middleButton.wasReleasedThisFrame;

            bool lmbAllowed = !IsPanLocked && (gridManager == null || !gridManager.IsPlacing);
            bool panPressedThisFrame = rmbOrMmbPressed || (lmbAllowed && mouse.leftButton.wasPressedThisFrame);
            bool panHeld = rmbOrMmbHeld || (lmbAllowed && mouse.leftButton.isPressed);
            bool panReleasedThisFrame = rmbOrMmbReleased || (lmbAllowed && mouse.leftButton.wasReleasedThisFrame);

            if (panPressedThisFrame)
            {
                _isPointerDown = true;
                _isDragging = false;
                _pointerStartedOverUI = IsScreenPointOverUI(mousePos);
                _pointerDownScreenPos = mousePos;
                _lastPointerScreenPos = mousePos;
            }
            else if (panHeld && _isPointerDown && !_pointerStartedOverUI)
            {
                ProcessPointerDrag(mousePos);
            }
            else if (panReleasedThisFrame || !panHeld)
            {
                _dragReleasedThisFrame = _isDragging;
                _isPointerDown = false;
                _isDragging = false;
                _pointerStartedOverUI = false;
            }
        }

        private void ProcessPointerDrag(Vector2 currentScreenPos)
        {
            if (!_isDragging)
            {
                if (Vector2.Distance(_pointerDownScreenPos, currentScreenPos) < dragThresholdPixels)
                {
                    return;
                }

                _isDragging = true;
                _lastPointerScreenPos = currentScreenPos;
                return;
            }

            if (Vector2.SqrMagnitude(currentScreenPos - _lastPointerScreenPos) <= 0.0001f)
            {
                return;
            }

            // Hitung delta pada bidang tanah memakai proyeksi kamera frame yang sama -> bebas jitter.
            if (TryScreenToGround(_lastPointerScreenPos, out Vector3 prevWorld) &&
                TryScreenToGround(currentScreenPos, out Vector3 currWorld))
            {
                Vector3 worldDelta = prevWorld - currWorld;
                worldDelta.y = 0f;
                _targetFocusPoint = ClampFocusPoint(_targetFocusPoint + worldDelta);
            }

            _lastPointerScreenPos = currentScreenPos;
        }

        private void ApplyZoomDelta(float delta)
        {
            _targetZoom = Mathf.Clamp(_targetZoom + delta, minZoom, maxZoom);
        }

        private void ApplyCameraTransform()
        {
            float dt = Time.unscaledDeltaTime;
            float panT = 1f - Mathf.Exp(-panSmoothing * dt);
            float zoomT = 1f - Mathf.Exp(-zoomSmoothing * dt);
            float yawT = 1f - Mathf.Exp(-yawRotationSmoothing * dt);

            _currentFocusPoint = Vector3.Lerp(_currentFocusPoint, _targetFocusPoint, panT);
            _currentYaw = Mathf.LerpAngle(_currentYaw, _targetYaw, yawT);
            transform.rotation = Quaternion.Euler(defaultIsometricEuler.x, _currentYaw, defaultIsometricEuler.z);

            if (targetCamera.orthographic)
            {
                targetCamera.orthographicSize = Mathf.Lerp(targetCamera.orthographicSize, _targetZoom, zoomT);
            }
            else
            {
                _cameraDistance = Mathf.Lerp(_cameraDistance, _targetZoom, zoomT);
            }

            UpdatePositionFromFocus();
        }

        private void UpdatePositionFromFocus()
        {
            transform.position = _currentFocusPoint - transform.forward * _cameraDistance;
        }

        private Vector3 ClampFocusPoint(Vector3 point)
        {
            float minX = Mathf.Min(minMapBounds.x, maxMapBounds.x) - boundsPadding;
            float maxX = Mathf.Max(minMapBounds.x, maxMapBounds.x) + boundsPadding;
            float minZ = Mathf.Min(minMapBounds.y, maxMapBounds.y) - boundsPadding;
            float maxZ = Mathf.Max(minMapBounds.y, maxMapBounds.y) + boundsPadding;

            point.x = Mathf.Clamp(point.x, minX, maxX);
            point.y = Mathf.Max(groundPlaneY, WorldTerrainSampler.SampleHeight(point.x, point.z));
            point.z = Mathf.Clamp(point.z, minZ, maxZ);
            return point;
        }

        private bool TryScreenCenterToGround(out Vector3 worldPoint)
        {
            Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            return TryScreenToGround(center, out worldPoint);
        }

        public bool TryScreenToGround(Vector2 screenPosition, out Vector3 worldPoint)
        {
            Ray ray = targetCamera.ScreenPointToRay(screenPosition);
            if (_groundPlane.Raycast(ray, out float enter) && enter > 0f)
            {
                worldPoint = ray.GetPoint(enter);
                return true;
            }

            worldPoint = Vector3.zero;
            return false;
        }

        public bool IsScreenPointOverUI(Vector2 screenPosition)
        {
            return UIInputGuard.IsPointerOverUI(screenPosition);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.85f, 1f, 0.8f);
            float minX = Mathf.Min(minMapBounds.x, maxMapBounds.x) - boundsPadding;
            float maxX = Mathf.Max(minMapBounds.x, maxMapBounds.x) + boundsPadding;
            float minZ = Mathf.Min(minMapBounds.y, maxMapBounds.y) - boundsPadding;
            float maxZ = Mathf.Max(minMapBounds.y, maxMapBounds.y) + boundsPadding;

            Vector3 p0 = new Vector3(minX, groundPlaneY + 0.05f, minZ);
            Vector3 p1 = new Vector3(maxX, groundPlaneY + 0.05f, minZ);
            Vector3 p2 = new Vector3(maxX, groundPlaneY + 0.05f, maxZ);
            Vector3 p3 = new Vector3(minX, groundPlaneY + 0.05f, maxZ);

            Gizmos.DrawLine(p0, p1);
            Gizmos.DrawLine(p1, p2);
            Gizmos.DrawLine(p2, p3);
            Gizmos.DrawLine(p3, p0);
        }
    }
}
