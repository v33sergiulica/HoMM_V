using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HommClone.UI
{
    /// <summary>
    /// One round button of a command wheel. Reacts to the pointer inside its circle only, and still shows its
    /// tooltip while it cannot be used.
    /// </summary>
    public sealed class CommandWheelButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, IPointerClickHandler, ICanvasRaycastFilter
    {
        private const float PressedScale = 0.93f;
        private const float GlowPulsesPerSecond = 0.7f;

        private RectTransform _rect;
        private Image _disc;
        private Image _iconImage;
        private Image _highlight;
        private Image _glow;
        private TextMeshProUGUI _badge;
        private GameObject _badgeObject;
        private CommandWheelIcon _icon;
        private bool _isLarge;
        private bool _isUsable = true;
        private bool _isHovered;
        private bool _isPressed;
        private bool _wasHidden;
        private float _iconTurn;
        private float _iconTarget;

        public event Action Clicked;
        public event Action<CommandWheelButton, bool> HoverChanged;

        public bool IsHovered => _isHovered;

        public static CommandWheelButton Create(Transform parent, string name, CommandWheelIcon icon, Vector2 position, float diameter, bool isLarge)
        {
            RectTransform rect = CommandWheel.CreateRect(parent, name, position, diameter);
            var button = rect.gameObject.AddComponent<CommandWheelButton>();
            button._rect = rect;
            button._icon = icon;
            button._isLarge = isLarge;
            button._disc = AddImage(rect, "Disc", null, 1f);
            button._disc.raycastTarget = true;
            button._iconImage = AddImage(rect, "Icon", null, isLarge ? 0.84f : 0.88f);
            button._highlight = AddImage(rect, "Highlight", CommandWheelArt.Highlight, 1f);
            button._glow = AddImage(rect, "Glow", CommandWheelArt.Glow, 1.14f);
            button._highlight.gameObject.SetActive(false);
            button._glow.gameObject.SetActive(false);
            button.Refresh();
            return button;
        }

        private static Image AddImage(RectTransform parent, string name, Sprite sprite, float scale)
        {
            RectTransform rect = CommandWheel.CreateRect(parent, name, Vector2.zero, parent.sizeDelta.x * scale);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        public void SetUsable(bool isUsable)
        {
            if (_isUsable == isUsable) return;
            _isUsable = isUsable;
            if (!isUsable) _isPressed = false;
            Refresh();
        }

        public void SetIcon(CommandWheelIcon icon)
        {
            if (_icon == icon) return;
            _icon = icon;
            Refresh();
        }

        /// <summary>
        /// Lets the button pulse, for something that is switched on.
        /// </summary>
        public void SetGlowing(bool isGlowing)
        {
            if (_glow.gameObject.activeSelf != isGlowing) _glow.gameObject.SetActive(isGlowing);
        }

        /// <summary>
        /// Small number at the edge of the button. Null or empty hides it.
        /// </summary>
        public void SetBadge(string text)
        {
            bool isShown = !string.IsNullOrEmpty(text);
            if (_badgeObject == null)
            {
                if (!isShown) return;
                CreateBadge();
            }
            _badgeObject.SetActive(isShown);
            if (isShown) _badge.text = text;
        }

        private void CreateBadge()
        {
            float radius = _rect.sizeDelta.x * 0.5f;
            RectTransform rect = CommandWheel.CreateRect(_rect, "Charges", new Vector2(-radius * 0.68f, -radius * 0.68f), 26f);
            var background = rect.gameObject.AddComponent<Image>();
            background.sprite = CommandWheelArt.GetDisc(false, false);
            background.raycastTarget = false;
            _badgeObject = rect.gameObject;

            RectTransform textRect = CommandWheel.CreateRect(rect, "Text", Vector2.zero, 26f);
            _badge = textRect.gameObject.AddComponent<TextMeshProUGUI>();
            _badge.alignment = TextAlignmentOptions.Center;
            _badge.fontSize = 15f;
            _badge.fontStyle = FontStyles.Bold;
            _badge.color = MedievalUITheme.GoldHighlight;
            _badge.raycastTarget = false;
        }

        private void Refresh()
        {
            _disc.sprite = CommandWheelArt.GetDisc(_isLarge, _isUsable);
            _iconImage.sprite = CommandWheelArt.GetIcon(_icon, _isUsable);
            _highlight.gameObject.SetActive(_isUsable && _isHovered);
            bool isDown = _isUsable && _isPressed && _isHovered;
            _rect.localScale = Vector3.one * (isDown ? PressedScale : 1f);
            Color tint = isDown ? new Color(0.72f, 0.72f, 0.72f) : Color.white;
            _disc.color = tint;
            _iconImage.color = tint;
        }

        /// <summary>
        /// Turns the picture upside down, like an hourglass that starts again.
        /// </summary>
        public void TurnIconOver() => _iconTarget += 180f;

        /// <summary>
        /// The pointer does not report that it left a button that was hidden together with its panel.
        /// </summary>
        private void OnDisable() => _wasHidden = true;

        private void Update()
        {
            if (_wasHidden)
            {
                _wasHidden = false;
                ForgetPointer();
            }
            if (_iconTurn != _iconTarget)
            {
                _iconTurn = Mathf.MoveTowards(_iconTurn, _iconTarget, Time.unscaledDeltaTime * 360f);
                _iconImage.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -_iconTurn);
                if (_iconTurn == _iconTarget) _iconTurn = _iconTarget = 0f; // The picture looks the same both ways up
            }
            if (!_glow.gameObject.activeSelf) return;
            float wave = 0.5f + 0.5f * Mathf.Cos(Time.unscaledTime * GlowPulsesPerSecond * 2f * Mathf.PI);
            _glow.color = new Color(1f, 1f, 1f, 0.55f + 0.45f * wave);
        }

        /// <summary>
        /// For when the button is about to disappear from under the pointer.
        /// </summary>
        public void ForgetPointer()
        {
            _isPressed = false;
            SetHovered(false);
        }

        private void SetHovered(bool isHovered)
        {
            if (_isHovered == isHovered) return;
            _isHovered = isHovered;
            Refresh();
            HoverChanged?.Invoke(this, isHovered);
        }

        public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera) => CommandWheel.IsInCircle(_rect, screenPoint, eventCamera, 1f);

        public void OnPointerEnter(PointerEventData eventData) => SetHovered(true);

        public void OnPointerExit(PointerEventData eventData) => SetHovered(false);

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            _isPressed = true;
            Refresh();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            _isPressed = false;
            Refresh();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || !_isUsable) return;
            if (Audio.AudioManager.Instance != null) Audio.AudioManager.Instance.PlayButtonClickSound();
            Clicked?.Invoke();
        }
    }
}
