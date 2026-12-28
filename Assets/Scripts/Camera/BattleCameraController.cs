using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using HommClone.Grid;

namespace HommClone.CameraControl
{
    /// <summary>
    /// Manages bounded HoMM V-style battle camera controls including subtle panning (WASD),
    /// free 360-degree orbiting (Right-Click + Drag), and zooming (Scroll Wheel).
    /// Frames Deployment forward from behind the deploying player's army, then smoothly flips
    /// to Left-vs-Right Combat view (Player 1 LEFT, Player 2 RIGHT) when battle begins.
    /// </summary>
    public class BattleCameraController : MonoBehaviour
    {
        [Header("Movement Speeds")]
        [SerializeField] private float panSpeed = 10f;
        [SerializeField] private float zoomSpeed = 10f;
        [SerializeField] private float rotateSpeed = 15f;

        [Header("Camera Constraints")]
        [SerializeField] private float minZoom = 3f;
        [SerializeField] private float maxZoom = 25f;
        [SerializeField] private float minPitch = 15f;
        [SerializeField] private float maxPitch = 80f;

        // Hard HoMM V safety bounds so camera never clips ground or reveals extended ground edges
        private const float SafeMinZoom = 7.0f;
        private const float SafeMaxZoom = 18.5f;
        private const float SafeMinPitch = 32f;
        private const float SafeMaxPitch = 68f;
        private const float PanLimitX = 3.0f;
        private const float PanLimitZ = 3.0f;
        private const float DefaultPitch = 50f;
        private const float DefaultDistance = 13.5f;
        private const float DeploymentDistance = 15.0f;
        private const float CombatDistance = 14.8f;
        private const float DeployBottomOffset = 1.15f;
        private const float CombatBottomOffset = 1.05f;
        private const float MinCameraClearanceAboveGround = 1.2f;
        private const float OrbitDragThresholdPx = 4f;

        // Arena reference center & layout orientation (computed from GridManager)
        private Vector3 _arenaCenter = new Vector3(4.5f, Tile.ArenaGroundSurfaceY, 5.5f);
        private bool _isVerticalLayout = true;
        private bool _hasArenaMetrics = false;
        private bool _hasInitializedView = false;

        // Target camera state
        private Vector3 _positionTarget;
        private float _yawTarget = 0f;
        private float _pitchTarget = DefaultPitch;
        private float _distanceTarget = DefaultDistance;

        // Current interpolated camera state
        private Vector3 _currentPosition;
        private float _currentYaw = 0f;
        private float _currentPitch = DefaultPitch;
        private float _currentDistance = DefaultDistance;

        // Saved original camera state for restoring after cinematic
        private Vector3 _originalTargetPos;
        private float _originalYaw;
        private float _originalPitch;
        private float _originalDistance;
        private bool _isCinematicMode = false;

        // Right-click drag threshold state (prevents twitch on crisp right-click inspect/unplace)
        private Vector2 _rightClickStartPos;
        private bool _isOrbitDragging = false;

        private float EffectiveMinZoom => Mathf.Max(minZoom, SafeMinZoom);
        private float EffectiveMaxZoom => Mathf.Max(EffectiveMinZoom, Mathf.Min(maxZoom, SafeMaxZoom));
        private float EffectiveMinPitch => Mathf.Max(minPitch, SafeMinPitch);
        private float EffectiveMaxPitch => Mathf.Max(EffectiveMinPitch, Mathf.Min(maxPitch, SafeMaxPitch));

        private void Start()
        {
            EnsureArenaMetrics();

            // Sync camera background to subtle horizon fog so no dark void or map edge ever appears
            Camera cam = GetComponent<Camera>();
            if (cam == null) cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = RenderSettings.fog ? RenderSettings.fogColor : BattleArenaEnvironment.HorizonFogColor;
            }

            if (!_hasInitializedView)
            {
                var setupManager = FindFirstObjectByType<Turns.BattleSetupManager>();
                if (setupManager != null && setupManager.CurrentState != Turns.BattleSetupManager.SetupState.Combat)
                {
                    SetDeploymentCameraView(isPlayer2: false, instant: true);
                }
                else
                {
                    SetCombatDefaultCameraView(instant: true);
                }
            }
            else
            {
                UpdateCameraPosition();
            }
        }

        private void EnsureArenaMetrics()
        {
            if (_hasArenaMetrics) return;

            GridManager gridManager = FindFirstObjectByType<GridManager>();
            if (gridManager != null)
            {
                // Idempotent fallback in case BattleSetupManager is absent in a test scene
                BattleArenaEnvironment.GetOrCreate(gridManager).BuildArena(gridManager);
                _isVerticalLayout = gridManager.Width < gridManager.Height;
                _arenaCenter = new Vector3(
                    (gridManager.Width - 1) * 0.5f,
                    Tile.ArenaGroundSurfaceY,
                    (gridManager.Height - 1) * 0.5f
                );
                _hasArenaMetrics = true;
            }
        }

        /// <summary>
        /// Frames the camera forward from behind the deploying player's army
        /// (Yaw 0 looking +Z for Player 1; Yaw 180 looking -Z for Player 2 on 10x12 grids).
        /// </summary>
        public void SetDeploymentCameraView(bool isPlayer2, bool instant = false)
        {
            EnsureArenaMetrics();

            Vector3 framingOffset = _isVerticalLayout
                ? new Vector3(0f, 0f, isPlayer2 ? DeployBottomOffset : -DeployBottomOffset)
                : new Vector3(0f, 0f, -CombatBottomOffset);
            float targetDistance = _isVerticalLayout ? DeploymentDistance : CombatDistance;

            _positionTarget = _arenaCenter + framingOffset;
            _yawTarget = _isVerticalLayout ? (isPlayer2 ? 180f : 0f) : 0f;
            _pitchTarget = Mathf.Clamp(DefaultPitch, EffectiveMinPitch, EffectiveMaxPitch);
            _distanceTarget = Mathf.Clamp(targetDistance, EffectiveMinZoom, EffectiveMaxZoom);
            _hasInitializedView = true;

            if (instant)
            {
                _currentPosition = _positionTarget;
                _currentYaw = _yawTarget;
                _currentPitch = _pitchTarget;
                _currentDistance = _distanceTarget;
                UpdateCameraPosition();
            }
        }

        /// <summary>
        /// Smoothly transitions the camera into the classic HoMM V Left-vs-Right combat orientation
        /// (Yaw -90 on 10x12 grids so Player 1 is on the Left and Player 2 is on the Right).
        /// </summary>
        public void SetCombatDefaultCameraView(bool instant = false)
        {
            EnsureArenaMetrics();

            Vector3 framingOffset = _isVerticalLayout
                ? new Vector3(CombatBottomOffset, 0f, 0f)
                : new Vector3(0f, 0f, -CombatBottomOffset);

            _positionTarget = _arenaCenter + framingOffset;
            _yawTarget = _isVerticalLayout ? -90f : 0f;
            _pitchTarget = Mathf.Clamp(DefaultPitch, EffectiveMinPitch, EffectiveMaxPitch);
            _distanceTarget = Mathf.Clamp(CombatDistance, EffectiveMinZoom, EffectiveMaxZoom);
            _hasInitializedView = true;

            if (instant)
            {
                _currentPosition = _positionTarget;
                _currentYaw = _yawTarget;
                _currentPitch = _pitchTarget;
                _currentDistance = _distanceTarget;
                UpdateCameraPosition();
            }
        }

        private void LateUpdate()
        {
            if (Mouse.current == null || Keyboard.current == null) return;

            // No manual control in cinematic mode, or while a page covers the arena
            if (!_isCinematicMode && !UI.BookScreen.IsAnyOpen)
            {
                bool pointerOverUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

                // 1. Bounded Zoom Control (Mouse Scroll Wheel)
                float scroll = Mouse.current.scroll.ReadValue().y;
                if (!pointerOverUI && Mathf.Abs(scroll) > 0.01f)
                {
                    float normalizedSteps = Mathf.Sign(scroll) * Mathf.Clamp(
                        Mathf.Abs(scroll) > 10f ? (Mathf.Abs(scroll) / 120f) : Mathf.Abs(scroll),
                        0.15f,
                        3.0f
                    );
                    float stepScale = Mathf.Clamp(zoomSpeed * 0.004f, 0.8f, 2.2f);
                    _distanceTarget -= normalizedSteps * stepScale;
                    _distanceTarget = Mathf.Clamp(_distanceTarget, EffectiveMinZoom, EffectiveMaxZoom);
                }

                // 2. Free 360-Degree Orbit Control (Hold Right Click + Drag Mouse beyond small threshold)
                if (Mouse.current.rightButton.wasPressedThisFrame)
                {
                    _rightClickStartPos = Mouse.current.position.ReadValue();
                    _isOrbitDragging = false;
                }
                else if (Mouse.current.rightButton.isPressed && !pointerOverUI)
                {
                    if (!_isOrbitDragging)
                    {
                        float dragDist = Vector2.Distance(Mouse.current.position.ReadValue(), _rightClickStartPos);
                        if (dragDist >= OrbitDragThresholdPx)
                        {
                            _isOrbitDragging = true;
                        }
                    }

                    if (_isOrbitDragging)
                    {
                        Vector2 mouseDelta = Mouse.current.delta.ReadValue();
                        float orbitFactor = Mathf.Clamp(rotateSpeed * 0.014f, 0.12f, 0.45f);
                        _yawTarget = Mathf.Repeat(_yawTarget + mouseDelta.x * orbitFactor, 360f);
                        _pitchTarget = Mathf.Clamp(_pitchTarget - mouseDelta.y * orbitFactor, EffectiveMinPitch, EffectiveMaxPitch);
                    }
                }
                else if (Mouse.current.rightButton.wasReleasedThisFrame)
                {
                    _isOrbitDragging = false;
                }

                // 3. Bounded Subtle Pan Control (WASD / Keyboard Arrows)
                if (!IsAnyInputFieldFocused())
                {
                    Vector3 panDirection = Vector3.zero;
                    if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed)
                    {
                        panDirection += transform.forward;
                    }
                    if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed)
                    {
                        panDirection -= transform.forward;
                    }
                    if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed)
                    {
                        panDirection -= transform.right;
                    }
                    if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed)
                    {
                        panDirection += transform.right;
                    }

                    // Keep panning flat on the arena ground plane and strictly clamped around center
                    panDirection.y = 0f;
                    if (panDirection.sqrMagnitude > 0.01f)
                    {
                        float effectivePanSpeed = Mathf.Clamp(panSpeed, 4f, 12f);
                        _positionTarget += panDirection.normalized * effectivePanSpeed * Time.deltaTime;
                        _positionTarget = ClampFocusTarget(_positionTarget);
                    }
                }
            }

            // Smoothly interpolate current camera state towards target values
            float lerpFactor = Mathf.Clamp01(Time.deltaTime * 6f);
            _currentPosition = Vector3.Lerp(_currentPosition, _positionTarget, lerpFactor);
            _currentYaw = Mathf.LerpAngle(_currentYaw, _yawTarget, lerpFactor);
            _currentPitch = Mathf.Lerp(_currentPitch, _pitchTarget, lerpFactor);
            _currentDistance = Mathf.Lerp(_currentDistance, _distanceTarget, lerpFactor);

            UpdateCameraPosition();
        }

        private Vector3 ClampFocusTarget(Vector3 target)
        {
            target.x = Mathf.Clamp(target.x, _arenaCenter.x - PanLimitX, _arenaCenter.x + PanLimitX);
            target.y = _arenaCenter.y;
            target.z = Mathf.Clamp(target.z, _arenaCenter.z - PanLimitZ, _arenaCenter.z + PanLimitZ);
            return target;
        }

        private void UpdateCameraPosition()
        {
            Quaternion rotation = Quaternion.Euler(_currentPitch, _currentYaw, 0f);
            Vector3 offset = rotation * new Vector3(0f, 0f, -_currentDistance);
            Vector3 desiredPos = _currentPosition + offset;

            // Final hard safeguard: never clip through or sit too close to the ground plane
            float minWorldY = _arenaCenter.y + MinCameraClearanceAboveGround;
            if (desiredPos.y < minWorldY)
            {
                desiredPos.y = minWorldY;
            }

            transform.position = desiredPos;
            transform.rotation = rotation;
        }

        private static bool IsAnyInputFieldFocused()
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null) return false;

            GameObject selected = eventSystem.currentSelectedGameObject;
            if (selected == null) return false;

            var tmpInput = selected.GetComponent<TMPro.TMP_InputField>() ?? selected.GetComponentInParent<TMPro.TMP_InputField>();
            if (tmpInput != null && tmpInput.isFocused) return true;

            var legacyInput = selected.GetComponent<UnityEngine.UI.InputField>() ?? selected.GetComponentInParent<UnityEngine.UI.InputField>();
            if (legacyInput != null && legacyInput.isFocused) return true;

            return false;
        }

        /// <summary>
        /// Smoothly transitions the camera to a dramatic close-up view of a combat strike
        /// while maintaining safe ground clearance.
        /// </summary>
        public void StartCinematicStrike(Vector3 attackerPos, Vector3 defenderPos)
        {
            if (_isCinematicMode) return;

            // Save player's custom camera state to restore later
            _originalTargetPos = _positionTarget;
            _originalYaw = _yawTarget;
            _originalPitch = _pitchTarget;
            _originalDistance = _distanceTarget;

            _isCinematicMode = true;

            // Focus on the midpoint between the two units clamped inside the arena
            Vector3 mid = (attackerPos + defenderPos) * 0.5f;
            _positionTarget = new Vector3(
                Mathf.Clamp(mid.x, _arenaCenter.x - 4.5f, _arenaCenter.x + 4.5f),
                _arenaCenter.y + 0.5f,
                Mathf.Clamp(mid.z, _arenaCenter.z - 5.0f, _arenaCenter.z + 5.0f)
            );

            // Bring camera close to the action without clipping terrain
            _distanceTarget = 5.0f;
            _pitchTarget = 26f;

            // Calculate side-profile angle perpendicular to the strike direction
            Vector3 attackDir = defenderPos - attackerPos;
            attackDir.y = 0f;
            if (attackDir.sqrMagnitude > 0.001f)
            {
                Vector3 sideDir = Vector3.Cross(attackDir.normalized, Vector3.up).normalized;
                _yawTarget = Mathf.Atan2(sideDir.x, sideDir.z) * Mathf.Rad2Deg;
            }
            else
            {
                _yawTarget = _originalYaw;
            }
        }

        /// <summary>
        /// Restores the camera view back to the player's previous custom orientation.
        /// </summary>
        public void StopCinematicStrike()
        {
            if (!_isCinematicMode) return;

            // Restore saved values clamped to valid player bounds (yaw remains free 360-degree)
            _positionTarget = ClampFocusTarget(_originalTargetPos);
            _yawTarget = _originalYaw;
            _pitchTarget = Mathf.Clamp(_originalPitch, EffectiveMinPitch, EffectiveMaxPitch);
            _distanceTarget = Mathf.Clamp(_originalDistance, EffectiveMinZoom, EffectiveMaxZoom);

            _isCinematicMode = false;
        }
    }
}
