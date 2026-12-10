using UnityEngine;
using UnityEngine.InputSystem;
using HommClone.UI;

namespace HommClone.World
{
    /// <summary>
    /// Smooth World Map camera controller with WASD panning, mouse edge-pan, scroll zoom, and Hero follow.
    /// Uses Unity's New Input System package.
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

        private Camera _cam;
        private float _currentZoomHeight;

        private void Awake()
        {
            _currentZoomHeight = Mathf.Clamp(defaultOffset.y, minZoom, maxZoom);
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

        private Vector3 GetCurrentOffset()
        {
            float y = _currentZoomHeight > 0.01f ? _currentZoomHeight : Mathf.Clamp(defaultOffset.y, minZoom, maxZoom);
            return new Vector3(defaultOffset.x, y, defaultOffset.z);
        }

        private void Start()
        {
            ApplyObsidianCameraBackdrop();
            _currentZoomHeight = Mathf.Clamp(defaultOffset.y, minZoom, maxZoom);

            if (targetHero == null)
            {
                var hero = FindFirstObjectByType<WorldHero>();
                if (hero != null) targetHero = hero.transform;
            }

            if (targetHero != null)
            {
                transform.position = targetHero.position + GetCurrentOffset();
                transform.rotation = Quaternion.Euler(55f, 0f, 0f);
            }
        }

        public void SetTargetHero(Transform heroTransform, bool snap = true)
        {
            targetHero = heroTransform;
            followHero = true;
            if (snap && targetHero != null)
            {
                transform.position = targetHero.position + GetCurrentOffset();
                transform.rotation = Quaternion.Euler(55f, 0f, 0f);
            }
        }

        public void FollowHeroSmooth(Transform heroTransform)
        {
            if (heroTransform == null) return;
            targetHero = heroTransform;
            followHero = true;
        }

        private void LateUpdate()
        {
            if (MedievalUITheme.IsAnyModalOpen()) return;

            HandleInputs();

            if (followHero && targetHero != null)
            {
                Vector3 targetPos = targetHero.position + GetCurrentOffset();
                transform.position = Vector3.Lerp(transform.position, targetPos, Time.deltaTime * 5f);
            }
        }

        private void HandleInputs()
        {
            if (MedievalUITheme.IsAnyModalOpen()) return;

            float moveX = 0f;
            float moveZ = 0f;

            if (Keyboard.current != null)
            {
                if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) moveZ += 1f;
                if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) moveZ -= 1f;
                if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) moveX += 1f;
                if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) moveX -= 1f;

                if (Keyboard.current.fKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame)
                {
                    followHero = true;
                }
            }

            if (moveX != 0 || moveZ != 0)
            {
                followHero = false; // Disable auto follow when player manual pans
                Vector3 moveDir = new Vector3(moveX, 0f, moveZ).normalized;
                transform.position += moveDir * panSpeed * Time.deltaTime;
            }

            // Scroll Zoom
            if (Mouse.current != null)
            {
                float scroll = Mouse.current.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    _currentZoomHeight = Mathf.Clamp(_currentZoomHeight - Mathf.Sign(scroll) * zoomSpeed * 0.8f, minZoom, maxZoom);
                    Vector3 pos = transform.position;
                    pos.y = _currentZoomHeight;
                    transform.position = pos;
                }
            }
        }
    }
}
