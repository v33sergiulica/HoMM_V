using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HommClone.UI
{
    /// <summary>
    /// The small label next to the pointer on the adventure map.
    /// </summary>
    public sealed class WorldHoverLabelUI : MonoBehaviour
    {
        private const float MaxWidth = 330f;
        private static readonly Vector2 Padding = new Vector2(14f, 9f);

        private RectTransform _canvasRect;
        private RectTransform _box;
        private TextMeshProUGUI _text;

        public string Text => _box.gameObject.activeSelf ? _text.text : "";

        public static WorldHoverLabelUI Create(Transform parent)
        {
            var canvasObject = new GameObject("WorldHoverLabel_Canvas", typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(parent, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;
            MedievalUITheme.ConfigureCanvasScaler(canvasObject.GetComponent<CanvasScaler>());

            var label = canvasObject.AddComponent<WorldHoverLabelUI>();
            label._canvasRect = (RectTransform)canvasObject.transform;
            label.Build();
            return label;
        }

        private void Build()
        {
            var boxObject = new GameObject("Label", typeof(RectTransform), typeof(Image));
            _box = (RectTransform)boxObject.transform;
            _box.SetParent(_canvasRect, false);
            _box.anchorMin = _box.anchorMax = Vector2.zero;
            _box.pivot = new Vector2(0f, 1f);
            var background = boxObject.GetComponent<Image>();
            MedievalUITheme.ApplyIronPanel(background);
            background.raycastTarget = false;

            var textObject = new GameObject("Text", typeof(RectTransform));
            _text = textObject.AddComponent<TextMeshProUGUI>();
            RectTransform rect = _text.rectTransform;
            rect.SetParent(_box, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Padding;
            rect.offsetMax = -Padding;
            _text.fontSize = 17f;
            _text.color = MedievalUITheme.IvoryLight;
            _text.alignment = TextAlignmentOptions.TopLeft;
            _text.raycastTarget = false;
            Hide();
        }

        public void Show(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                Hide();
                return;
            }
            if (_box.gameObject.activeSelf && _text.text == text) return;
            _box.gameObject.SetActive(true);
            _text.text = text;
            Vector2 size = _text.GetPreferredValues(text, MaxWidth, 0f);
            _box.sizeDelta = new Vector2(Mathf.Min(size.x, MaxWidth), size.y) + Padding * 2f;
        }

        public void Hide() => _box.gameObject.SetActive(false);

        /// <summary>
        /// Keeps the label beside the pointer and inside the screen.
        /// </summary>
        public void Follow(Vector2 screenPoint)
        {
            if (!_box.gameObject.activeSelf || Screen.width <= 0 || Screen.height <= 0) return;
            Vector2 area = _canvasRect.rect.size;
            var point = new Vector2(screenPoint.x / Screen.width * area.x, screenPoint.y / Screen.height * area.y);
            Vector2 size = _box.sizeDelta;
            float x = point.x + 26f + size.x > area.x ? point.x - 14f - size.x : point.x + 26f;
            float y = point.y - 22f - size.y < 0f ? point.y + 14f + size.y : point.y - 22f;
            _box.anchoredPosition = new Vector2(Mathf.Max(0f, x), Mathf.Min(area.y, y));
        }
    }
}
