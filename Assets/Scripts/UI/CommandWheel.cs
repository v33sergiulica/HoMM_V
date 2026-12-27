using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HommClone.UI
{
    public enum CommandWheelIcon { Shield, Hourglass, Swords, Gears, Flag, Book, Ability, Helmet, Map, Horse, Castle, Door, ArrowLeft, ArrowRight }

    /// <summary>
    /// A round panel of buttons in the bottom right corner, after Heroes of Might and Magic V: buttons on a ring, one in
    /// the middle, and a tooltip above. Only looks and pointer handling; the owner decides what the buttons do.
    /// </summary>
    public abstract class CommandWheel : MonoBehaviour, ICanvasRaycastFilter
    {
        private const float TooltipWidth = 320f;

        private RectTransform _tooltip;
        private TextMeshProUGUI _tooltipText;
        private CommandWheelButton _hovered;

        protected RectTransform Rect { get; private set; }

        /// <summary>
        /// Share of the panel, from the centre outwards, that catches the pointer.
        /// </summary>
        protected abstract float SolidShare { get; }

        /// <summary>
        /// Returns the tooltip of a button; asked every time one is shown.
        /// </summary>
        public Func<CommandWheelButton, string> Describe { get; set; }

        protected static T Create<T>(Transform parent, float size, Sprite background) where T : CommandWheel
        {
            RectTransform rect = CreateRect(parent, typeof(T).Name, Vector2.zero, size);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(-10f, 8f);
            rect.gameObject.AddComponent<Image>().sprite = background;
            var wheel = rect.gameObject.AddComponent<T>();
            wheel.Rect = rect;
            return wheel;
        }

        /// <param name="degrees">Place on the ring, counterclockwise from the right.</param>
        protected CommandWheelButton AddButton(string buttonName, CommandWheelIcon icon, float degrees, float orbitRadius, float diameter)
        {
            float angle = degrees * Mathf.Deg2Rad;
            return AddButton(buttonName, icon, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * orbitRadius, diameter, false);
        }

        protected CommandWheelButton AddCentreButton(string buttonName, CommandWheelIcon icon, float diameter, bool isLarge) =>
            AddButton(buttonName, icon, Vector2.zero, diameter, isLarge);

        private CommandWheelButton AddButton(string buttonName, CommandWheelIcon icon, Vector2 position, float diameter, bool isLarge)
        {
            CommandWheelButton button = CommandWheelButton.Create(Rect, buttonName, icon, position, diameter, isLarge);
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

        public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera) => IsInCircle(Rect, screenPoint, eventCamera, SolidShare);

        /// <summary>
        /// Shows or hides the wheel. A hidden button never notices that the pointer left it.
        /// </summary>
        public void SetVisible(bool isVisible)
        {
            if (gameObject.activeSelf == isVisible) return;
            if (!isVisible)
            {
                foreach (CommandWheelButton button in GetComponentsInChildren<CommandWheelButton>()) button.ForgetPointer();
            }
            gameObject.SetActive(isVisible);
        }

        // --- Tooltip ---

        protected void CreateTooltip()
        {
            _tooltip = CreateRect(Rect, "Tooltip", Vector2.zero, TooltipWidth);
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

        private void HandleHoverChanged(CommandWheelButton button, bool isHovered)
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
