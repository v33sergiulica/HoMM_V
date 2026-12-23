using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HommClone.UI
{
    public enum BattleCommandIcon { Shield, Hourglass, Swords, Gears, Flag, Book, Ability }

    /// <summary>
    /// The round command panel in the corner of the battle screen, after Heroes of Might and Magic V. Only looks and
    /// pointer handling: BattleUIManager decides what the buttons do and when they can be used.
    /// </summary>
    public sealed class BattleCommandWheel : MonoBehaviour, ICanvasRaycastFilter
    {
        public const float HalfSize = 164f;
        public const float RingRadius = 134f;
        private const float OrbitRadius = 122f;
        private const float LargeDiameter = 168f;
        private const float SmallDiameter = 84f;
        private const float TooltipWidth = 320f;

        private RectTransform _rect;
        private RectTransform _tooltip;
        private TextMeshProUGUI _tooltipText;
        private BattleCommandButton _hovered;

        public BattleCommandButton Defend { get; private set; }
        public BattleCommandButton Wait { get; private set; }
        public BattleCommandButton Special { get; private set; } // Spells, an activated ability, or both
        public BattleCommandButton Flee { get; private set; }
        public BattleCommandButton AutoCombat { get; private set; }
        public BattleCommandButton Settings { get; private set; }

        /// <summary>
        /// Returns the tooltip of a button; asked every time one is shown.
        /// </summary>
        public Func<BattleCommandButton, string> Describe { get; set; }

        public static BattleCommandWheel Create(Transform parent)
        {
            RectTransform rect = CreateRect(parent, "BattleCommandWheel", Vector2.zero, HalfSize * 2f);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(-10f, 8f);

            var ring = rect.gameObject.AddComponent<Image>();
            ring.sprite = BattleCommandWheelArt.Ring;

            var wheel = rect.gameObject.AddComponent<BattleCommandWheel>();
            wheel._rect = rect;
            wheel.Defend = wheel.AddButton("DefendButton", BattleCommandIcon.Shield, null);
            wheel.Wait = wheel.AddButton("WaitButton", BattleCommandIcon.Hourglass, 90f);
            wheel.Special = wheel.AddButton("SpellsButton", BattleCommandIcon.Book, 150f);
            wheel.Flee = wheel.AddButton("FleeButton", BattleCommandIcon.Flag, 210f);
            wheel.AutoCombat = wheel.AddButton("AutoCombatButton", BattleCommandIcon.Swords, 30f);
            wheel.Settings = wheel.AddButton("SettingsButton", BattleCommandIcon.Gears, -30f);
            wheel.CreateTooltip();
            return wheel;
        }

        /// <param name="degrees">Place on the ring, counterclockwise from the right; null for the centre.</param>
        private BattleCommandButton AddButton(string buttonName, BattleCommandIcon icon, float? degrees)
        {
            float angle = (degrees ?? 0f) * Mathf.Deg2Rad;
            Vector2 position = degrees.HasValue ? new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * OrbitRadius : Vector2.zero;
            BattleCommandButton button = BattleCommandButton.Create(_rect, buttonName, icon, position, degrees.HasValue ? SmallDiameter : LargeDiameter, !degrees.HasValue);
            button.HoverChanged += HandleHoverChanged;
            return button;
        }

        internal static RectTransform CreateRect(Transform parent, string objectName, Vector2 position, float size)
        {
            var rect = (RectTransform)new GameObject(objectName, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(size, size);
            return rect;
        }

        internal static bool IsInCircle(RectTransform rect, Vector2 screenPoint, Camera eventCamera, float share)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screenPoint, eventCamera, out Vector2 point)) return false;
            return (point - rect.rect.center).magnitude <= rect.rect.width * 0.5f * share;
        }

        public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera) => IsInCircle(_rect, screenPoint, eventCamera, RingRadius / HalfSize);

        /// <summary>
        /// Shows or hides the wheel. A hidden button never notices that the pointer left it.
        /// </summary>
        public void SetVisible(bool isVisible)
        {
            if (gameObject.activeSelf == isVisible) return;
            if (!isVisible)
            {
                foreach (BattleCommandButton button in GetComponentsInChildren<BattleCommandButton>()) button.ForgetPointer();
            }
            gameObject.SetActive(isVisible);
        }

        // --- Tooltip ---

        private void CreateTooltip()
        {
            _tooltip = CreateRect(_rect, "Tooltip", Vector2.zero, TooltipWidth);
            _tooltip.anchorMin = _tooltip.anchorMax = new Vector2(1f, 1f);
            _tooltip.pivot = new Vector2(1f, 0f);
            _tooltip.anchoredPosition = new Vector2(-2f, 6f);
            var background = _tooltip.gameObject.AddComponent<Image>();
            MedievalUITheme.ApplyIronPanel(background);
            background.raycastTarget = false;

            RectTransform textRect = CreateRect(_tooltip, "Text", Vector2.zero, 0f);
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(16f, 12f);
            textRect.offsetMax = new Vector2(-16f, -12f);
            _tooltipText = textRect.gameObject.AddComponent<TextMeshProUGUI>();
            _tooltipText.fontSize = 15f;
            _tooltipText.color = MedievalUITheme.IvoryLight;
            _tooltipText.alignment = TextAlignmentOptions.TopLeft;
            _tooltipText.textWrappingMode = TextWrappingModes.Normal;
            _tooltipText.raycastTarget = false;
            _tooltip.gameObject.SetActive(false);
        }

        private void HandleHoverChanged(BattleCommandButton button, bool isHovered)
        {
            if (isHovered) _hovered = button;
            else if (_hovered == button) _hovered = null;
            RefreshTooltip();
        }

        /// <summary>
        /// Updates the tooltip after something changed under the pointer.
        /// </summary>
        public void RefreshTooltip()
        {
            string text = _hovered != null ? Describe?.Invoke(_hovered) : null;
            bool isShown = !string.IsNullOrEmpty(text);
            _tooltip.gameObject.SetActive(isShown);
            if (!isShown) return;
            _tooltipText.text = MedievalUITheme.SanitizeAscii(text);
            float height = _tooltipText.GetPreferredValues(TooltipWidth - 32f, 0f).y;
            _tooltip.sizeDelta = new Vector2(TooltipWidth, height + 26f);
        }
    }
}
