using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using HommClone.UI;

namespace HommClone.World
{
    /// <summary>
    /// Mouse-first HoMM V-style World Map camera controller:
    /// - Guarded screen-edge / corner panning along flattened camera XZ axes (no WASD)
    /// - Right-click + drag (>= 6 px) smooth yaw orbit around the ground focal point
    /// - Scroll-wheel zoom along the camera look axis
    /// - Tight framing (~42-47 deg pitch) and forested border wall clamping
    /// </summary>
    public class WorldCameraController : MonoBehaviour
    {
        [Header("Camera Settings")]
        [SerializeField] private float panSpeed = 15f;
        [SerializeField] private float zoomSpeed = 8f;
        [SerializeField] private float minZoom = 5f;
        [SerializeField] private float maxZoom = 25f;
        [SerializeField] private Vector3 defaultOffset = new Vector3(0f, 14f, -10f);

        [Header("Target Follow")]
        [SerializeField] private Transform targetHero;
        [SerializeField] private bool followHero = true;

        private const float GroundPlaneY = 0.10f;
        private const float EdgePanMarginPx = 20f;
        private const float RightDragThresholdPx = 6f;
        private const float RotateDegreesPerPixel = 0.28f;
        private const float TightMinDistance = 6.5f;
        private const float TightMaxDistance = 16.5f;
        private const float LargeMapMaxDistance = 26.0f;
        private const float DefaultZoomDistance = 11.2f;
        private const float MinPitchDeg = 42.5f;
        private const float MaxPitchDeg = 53.5f;

        private Camera _cam;
        private float _currentZoomHeight;

        private WorldGridManager _gridManager;
        private Vector3 _focalPoint = new Vector3(6f, GroundPlaneY, 6f);
        private Vector3 _smoothFocusTarget;
        private bool _isSmoothFocusingPoint;
        private float _currentYaw = 0f;
        private float _currentZoomDistance = DefaultZoomDistance;
        private float _targetZoomDistance = DefaultZoomDistance;

        // RMB drag rotation state (cleared ONLY in LateUpdate to prevent Update() execution-order races)
        private bool _rmbTracking;
        private Vector2 _rmbDownPos;
        private Vector2 _rmbLastPos;
        private bool _isRightDragRotating;
        private bool _rmbDragConsumed;
        private bool _externalUiDragActive;

        public bool IsRightDragRotating => _isRightDragRotating;

        public bool WasRightDragConsumedThisFrame
        {
            get
            {
                if (_rmbDragConsumed) return true;
                if (_rmbTracking && Mouse.current != null)
                {
                    Vector2 cur = Mouse.current.position.ReadValue();
                    if (Vector2.Distance(cur, _rmbDownPos) >= RightDragThresholdPx)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        private void Awake()
        {
            _currentZoomDistance = Mathf.Clamp(DefaultZoomDistance, GetMinDistance(), GetMaxDistance());
            _targetZoomDistance = _currentZoomDistance;
            _currentZoomHeight = ComputeCameraHeight(_currentZoomDistance);
            ApplyObsidianCameraBackdrop();
        }

        private void ApplyObsidianCameraBackdrop()
        {
            if (_cam == null) _cam = GetComponent<Camera>();
            if (_cam == null) _cam = Camera.main;
            if (_cam != null)
            {
                _cam.clearFlags = CameraClearFlags.SolidColor;
                _cam.backgroundColor = new Color(0.0235f, 0.0235f, 0.0314f, 1f); // #060608 obsidian black
            }
        }

        private float GetMinDistance() => Mathf.Max(TightMinDistance, Mathf.Min(minZoom, TightMinDistance));

        private float GetMaxDistance()
        {
            if (_gridManager == null) _gridManager = FindFirstObjectByType<WorldGridManager>();
            int mapSpan = _gridManager != null ? Mathf.Max(_gridManager.Width, _gridManager.Height) : 26;
            float sizeScaledCap = mapSpan >= 64
                ? Mathf.Clamp(maxZoom, 24.0f, LargeMapMaxDistance)
                : Mathf.Clamp(maxZoom, TightMaxDistance, 22.0f);
            return Mathf.Max(GetMinDistance() + 2f, sizeScaledCap);
        }

        private float ComputePitch(float distance)
        {
            float t = Mathf.InverseLerp(GetMinDistance(), GetMaxDistance(), distance);
            return Mathf.Lerp(MinPitchDeg, MaxPitchDeg, t);
        }

        private float ComputeCameraHeight(float distance)
        {
            float pitchRad = ComputePitch(distance) * Mathf.Deg2Rad;
            return GroundPlaneY + Mathf.Sin(pitchRad) * distance;
        }

        private void Start()
        {
            ApplyObsidianCameraBackdrop();
            _gridManager = FindFirstObjectByType<WorldGridManager>();

            _currentZoomDistance = Mathf.Clamp(DefaultZoomDistance, GetMinDistance(), GetMaxDistance());
            _targetZoomDistance = _currentZoomDistance;
            _currentZoomHeight = ComputeCameraHeight(_currentZoomDistance);

            if (targetHero == null)
            {
                var hero = FindFirstObjectByType<WorldHero>();
                if (hero != null) targetHero = hero.transform;
            }

            if (targetHero != null)
            {
                _focalPoint = ClampFocalPointToMap(new Vector3(targetHero.position.x, GroundPlaneY, targetHero.position.z));
                ApplyCameraTransformImmediate();
            }
        }

        public void SetTargetHero(Transform heroTransform, bool snap = true)
        {
            targetHero = heroTransform;
            followHero = true;
            _isSmoothFocusingPoint = false;
            if (snap && targetHero != null)
            {
                _focalPoint = ClampFocalPointToMap(new Vector3(targetHero.position.x, GroundPlaneY, targetHero.position.z));
                ApplyCameraTransformImmediate();
            }
        }

        public void FollowHeroSmooth(Transform heroTransform)
        {
            if (heroTransform == null) return;
            targetHero = heroTransform;
            followHero = true;
            _isSmoothFocusingPoint = false;
        }

        public void FocusOnWorldPoint(Vector3 worldPos, bool snap = false)
        {
            followHero = false;
            Vector3 clamped = ClampFocalPointToMap(new Vector3(worldPos.x, GroundPlaneY, worldPos.z));
            if (snap)
            {
                _isSmoothFocusingPoint = false;
                _focalPoint = clamped;
                ApplyCameraTransformImmediate();
            }
            else
            {
                _smoothFocusTarget = clamped;
                _isSmoothFocusingPoint = true;
            }
        }

        public void SetExternalUiDragActive(bool active)
        {
            _externalUiDragActive = active;
        }

        public bool TryProjectViewportToGround(out Vector3 bl, out Vector3 tl, out Vector3 tr, out Vector3 br)
        {
            bl = tl = tr = br = Vector3.zero;
            if (_cam == null) _cam = GetComponent<Camera>() ?? Camera.main;
            if (_cam == null) return false;

            Plane groundPlane = new Plane(Vector3.up, new Vector3(0f, GroundPlaneY, 0f));
            bool ok = true;
            ok &= RaycastGroundPlane(_cam.ViewportPointToRay(new Vector3(0f, 0f, 0f)), groundPlane, out bl);
            ok &= RaycastGroundPlane(_cam.ViewportPointToRay(new Vector3(0f, 1f, 0f)), groundPlane, out tl);
            ok &= RaycastGroundPlane(_cam.ViewportPointToRay(new Vector3(1f, 1f, 0f)), groundPlane, out tr);
            ok &= RaycastGroundPlane(_cam.ViewportPointToRay(new Vector3(1f, 0f, 0f)), groundPlane, out br);
            return ok;
        }

        private static bool RaycastGroundPlane(Ray ray, Plane plane, out Vector3 hitPoint)
        {
            if (plane.Raycast(ray, out float enter) && enter > 0f)
            {
                hitPoint = ray.GetPoint(enter);
                return true;
            }
            // Fallback projection if ray is near horizon
            Vector3 dir = ray.direction;
            if (Mathf.Abs(dir.y) < 0.01f) dir.y = -0.01f;
            float t = Mathf.Clamp((GroundPlaneY - ray.origin.y) / dir.y, 1f, 200f);
            hitPoint = ray.origin + dir * t;
            hitPoint.y = GroundPlaneY;
            return true;
        }

        private void Update()
        {
            if (MedievalUITheme.IsAnyModalOpen())
            {
                _isRightDragRotating = false;
                return;
            }

            HandleMouseRotationAndZoom();
        }

        private void LateUpdate()
        {
            bool modalOpen = MedievalUITheme.IsAnyModalOpen();

            if (!modalOpen)
            {
                HandleEdgePanningAndShortcuts();

                if (followHero && targetHero != null)
                {
                    Vector3 desired = ClampFocalPointToMap(new Vector3(targetHero.position.x, GroundPlaneY, targetHero.position.z));
                    _focalPoint = Vector3.Lerp(_focalPoint, desired, Time.deltaTime * 6.5f);
                }
                else if (_isSmoothFocusingPoint)
                {
                    Vector3 desired = ClampFocalPointToMap(_smoothFocusTarget);
                    _focalPoint = Vector3.Lerp(_focalPoint, desired, Time.deltaTime * 9f);
                    if (Vector3.SqrMagnitude(_focalPoint - desired) < 0.01f)
                    {
                        _focalPoint = desired;
                        _isSmoothFocusingPoint = false;
                    }
                }

                _currentZoomDistance = Mathf.Lerp(_currentZoomDistance, _targetZoomDistance, Time.deltaTime * 11f);
                _currentZoomHeight = ComputeCameraHeight(_currentZoomDistance);
                _focalPoint = ClampFocalPointToMap(_focalPoint);
                ApplyCameraTransformImmediate();
            }

            // Guard 1: Clear RMB drag state ONLY in LateUpdate (after all Update() scripts read WasRightDragConsumedThisFrame)
            if (Mouse.current == null || !Mouse.current.rightButton.isPressed)
            {
                _rmbTracking = false;
                _isRightDragRotating = false;
                _rmbDragConsumed = false;
            }
        }

        private void HandleMouseRotationAndZoom()
        {
            if (Mouse.current == null) return;

            Vector2 mousePos = Mouse.current.position.ReadValue();
            bool pointerInsideScreen = mousePos.x >= 0f && mousePos.x <= Screen.width && mousePos.y >= 0f && mousePos.y <= Screen.height;
            bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

            // Right-Click + Drag (>= 6 px) yaw orbit around ground focal point
            if (Mouse.current.rightButton.wasPressedThisFrame)
            {
                if (Application.isFocused && pointerInsideScreen && !overUI && !_externalUiDragActive)
                {
                    _rmbTracking = true;
                    _rmbDownPos = mousePos;
                    _rmbLastPos = mousePos;
                    _isRightDragRotating = false;
                    _rmbDragConsumed = false;
                }
                else
                {
                    _rmbTracking = false;
                    _isRightDragRotating = false;
                }
            }
            else if (_rmbTracking && Mouse.current.rightButton.isPressed)
            {
                if (!_isRightDragRotating)
                {
                    if (Vector2.Distance(mousePos, _rmbDownPos) >= RightDragThresholdPx)
                    {
                        _isRightDragRotating = true;
                        _rmbDragConsumed = true;
                        _rmbLastPos = mousePos;
                    }
                }

                if (_isRightDragRotating)
                {
                    float deltaX = mousePos.x - _rmbLastPos.x;
                    _currentYaw = Mathf.Repeat(_currentYaw + deltaX * RotateDegreesPerPixel + 180f, 360f) - 180f;
                    _rmbLastPos = mousePos;
                }
            }
            else if (!Mouse.current.rightButton.isPressed)
            {
                // Keep _rmbDragConsumed alive until LateUpdate() so WorldMapManager.Update() reads it safely
                _isRightDragRotating = false;
            }

            // Scroll Wheel Zoom along look axis (ignored over UI / outside viewport)
            if (Application.isFocused && pointerInsideScreen && !overUI)
            {
                float scroll = Mouse.current.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    float zoomStep = Mathf.Sign(scroll) * (zoomSpeed * 0.22f);
                    _targetZoomDistance = Mathf.Clamp(_targetZoomDistance - zoomStep, GetMinDistance(), GetMaxDistance());
                }
            }
        }

        private void HandleEdgePanningAndShortcuts()
        {
            // Keep Space/F quick re-center on hero (WASD & Arrow keyboard panning removed)
            if (Keyboard.current != null && (Keyboard.current.fKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame))
            {
                if (targetHero != null)
                {
                    followHero = true;
                    _isSmoothFocusingPoint = false;
                }
            }

            if (Mouse.current == null) return;
            if (!Application.isFocused) return;
            if (_isRightDragRotating || _externalUiDragActive) return;

            Vector2 mousePos = Mouse.current.position.ReadValue();
            if (mousePos.x < 0f || mousePos.x > Screen.width || mousePos.y < 0f || mousePos.y > Screen.height)
            {
                return;
            }

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                return;
            }

            float panX = 0f;
            float panZ = 0f;

            if (mousePos.x <= EdgePanMarginPx) panX -= 1f;
            else if (mousePos.x >= Screen.width - EdgePanMarginPx) panX += 1f;

            if (mousePos.y <= EdgePanMarginPx) panZ -= 1f;
            else if (mousePos.y >= Screen.height - EdgePanMarginPx) panZ += 1f;

            if (panX != 0f || panZ != 0f)
            {
                followHero = false;
                _isSmoothFocusingPoint = false;

                Quaternion yawRot = Quaternion.Euler(0f, _currentYaw, 0f);
                Vector3 flatForward = yawRot * Vector3.forward;
                Vector3 flatRight = yawRot * Vector3.right;
                Vector3 moveDir = (flatRight * panX + flatForward * panZ).normalized;

                float zoomFactor = Mathf.Lerp(0.80f, 1.85f, Mathf.InverseLerp(GetMinDistance(), GetMaxDistance(), _currentZoomDistance));
                _focalPoint += moveDir * (panSpeed * zoomFactor * Time.deltaTime);
                _focalPoint = ClampFocalPointToMap(_focalPoint);
            }
        }

        private void ApplyCameraTransformImmediate()
        {
            float pitch = ComputePitch(_currentZoomDistance);
            Quaternion rot = Quaternion.Euler(pitch, _currentYaw, 0f);
            Vector3 forward = rot * Vector3.forward;

            transform.rotation = rot;
            transform.position = _focalPoint - forward * _currentZoomDistance;
        }

        private Vector3 ClampFocalPointToMap(Vector3 point)
        {
            point.y = GroundPlaneY;

            if (_gridManager == null) _gridManager = FindFirstObjectByType<WorldGridManager>();
            if (_gridManager == null || _gridManager.Width <= 2 || _gridManager.Height <= 2) return point;

            float tileSize = _gridManager.TileSize;
            float maxWorldX = (_gridManager.Width - 1) * tileSize;
            float maxWorldZ = (_gridManager.Height - 1) * tileSize;

            // Tighten clamp margin around forested border walls based on current zoom so map fills the screen
            float zoomT = Mathf.InverseLerp(GetMinDistance(), GetMaxDistance(), _currentZoomDistance);
            float insetTilesX = Mathf.Lerp(1.8f, 3.8f, zoomT);
            float insetTilesZ = Mathf.Lerp(1.6f, 3.4f, zoomT);

            float minX = insetTilesX * tileSize;
            float maxX = maxWorldX - insetTilesX * tileSize;
            float minZ = insetTilesZ * tileSize;
            float maxZ = maxWorldZ - insetTilesZ * tileSize;

            if (minX > maxX)
            {
                float midX = maxWorldX * 0.5f;
                minX = maxX = midX;
            }
            if (minZ > maxZ)
            {
                float midZ = maxWorldZ * 0.5f;
                minZ = maxZ = midZ;
            }

            point.x = Mathf.Clamp(point.x, minX, maxX);
            point.z = Mathf.Clamp(point.z, minZ, maxZ);
            return point;
        }
    }
}
