using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HommClone.UI
{
    /// <summary>
    /// A framed square on a page for a troop, an artifact, a skill or a spell.
    /// </summary>
    public sealed class BookSlot : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        private Image _frame;
        private Image _picture;

        /// <summary>
        /// What the tooltip says; without it the slot shows none.
        /// </summary>
        public string Tip { get; set; }
        public Action Clicked { get; set; }
        public Action RightClicked { get; set; }
        public event Action<BookSlot, bool> HoverChanged;

        public RectTransform Rect => (RectTransform)transform;

        internal static BookSlot Create(Transform parent, string slotName, float x, float y, float size, Sprite frame)
        {
            Image image = BookParts.Picture(parent, slotName, x, y, size, size, frame);
            image.type = Image.Type.Sliced;
            image.raycastTarget = true;
            var slot = image.gameObject.AddComponent<BookSlot>();
            slot._frame = image;
            return slot;
        }

        public BookSlot Show(Sprite picture, float inset = 5f)
        {
            float size = Rect.sizeDelta.x - inset * 2f;
            _picture = BookParts.Picture(transform, "Picture", inset, inset, size, size, picture);
            return this;
        }

        /// <summary>
        /// Drains the picture, for things that are not there yet.
        /// </summary>
        public void Dim(float strength) => _picture.color = new Color(strength, strength, strength, 0.55f);

        public void SetFrameColor(Color color) => _frame.color = color;

        /// <summary>
        /// Small text at the lower edge.
        /// </summary>
        public void SetCorner(string text, float size = 21f)
        {
            float width = Rect.sizeDelta.x;
            Image shade = BookParts.Picture(transform, "Shade", 5f, width - size - 9f, width - 10f, size + 4f, null);
            shade.color = new Color(0f, 0f, 0f, 0.45f);
            TextMeshProUGUI corner = BookParts.Text(transform, "Count", 5f, width - size - 9f, width - 12f, size + 4f, text, size, Color.white, TextAlignmentOptions.MidlineRight);
            corner.fontStyle = FontStyles.Bold;
            BookParts.FitLine(corner);
        }

        /// <summary>
        /// A question mark for a place that is free.
        /// </summary>
        public void SetFree()
        {
            float width = Rect.sizeDelta.x;
            TextMeshProUGUI mark = BookParts.Text(transform, "Free", 0f, 0f, width, width, "?", width * 0.5f, new Color(0.72f, 0.60f, 0.44f, 0.55f), TextAlignmentOptions.Center);
            mark.fontStyle = FontStyles.Bold;
        }

        public void SetBadge(Sprite sprite) => BookParts.Picture(transform, "Badge", 4f, 4f, 22f, 22f, sprite);

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (Clicked != null || RightClicked != null) transform.localScale = Vector3.one * 1.03f;
            HoverChanged?.Invoke(this, true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            transform.localScale = Vector3.one;
            HoverChanged?.Invoke(this, false);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Right) RightClicked?.Invoke();
            else if (eventData.button == PointerEventData.InputButton.Left && Clicked != null)
            {
                if (Audio.AudioManager.Instance != null) Audio.AudioManager.Instance.PlayButtonClickSound();
                Clicked();
            }
        }
    }

    /// <summary>
    /// Parts of a page. Positions count from the upper left corner of the parent, downwards.
    /// </summary>
    internal static class BookParts
    {
        public static readonly Color Heading = new Color(0.90f, 0.84f, 0.74f);
        public static readonly Color Label = new Color(0.80f, 0.74f, 0.66f);
        public static readonly Color Better = new Color(0.36f, 0.88f, 0.36f);
        public static readonly Color Worse = new Color(0.95f, 0.42f, 0.36f);

        public static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        public static RectTransform Group(Transform parent, string objectName, float x, float y, float width, float height)
        {
            var rect = (RectTransform)new GameObject(objectName, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            Place(rect, x, y, width, height);
            return rect;
        }

        public static Image Picture(Transform parent, string objectName, float x, float y, float width, float height, Sprite sprite)
        {
            var image = Group(parent, objectName, x, y, width, height).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = sprite != null;
            image.raycastTarget = false;
            return image;
        }

        public static TextMeshProUGUI Text(Transform parent, string objectName, float x, float y, float width, float height, string text, float size,
            Color color, TextAlignmentOptions alignment)
        {
            var label = Group(parent, objectName, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
            label.text = MedievalUITheme.SanitizeAscii(text);
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>
        /// A dark part of a page.
        /// </summary>
        public static RectTransform Section(Transform parent, string objectName, float x, float y, float width, float height)
        {
            const float edge = ParchmentArt.SectionEdge;
            Image frame = Picture(parent, objectName, x, y, width, height, ParchmentArt.Section);
            frame.type = Image.Type.Sliced;
            var leather = Group(frame.transform, "Leather", edge, edge, width - edge * 2f, height - edge * 2f).gameObject.AddComponent<RawImage>();
            leather.texture = ParchmentArt.Leather.texture;
            leather.texture.wrapMode = TextureWrapMode.Repeat; // Large parts are wider than the picture
            leather.uvRect = new Rect(x / ParchmentArt.FillingSize, 0f, width / ParchmentArt.FillingSize, height / ParchmentArt.FillingSize);
            leather.raycastTarget = false;
            return frame.rectTransform;
        }

        /// <summary>
        /// Keeps a text on one line and makes it smaller if it is too long.
        /// </summary>
        public static void FitLine(TextMeshProUGUI label)
        {
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.fontSizeMax = label.fontSize;
            label.fontSizeMin = 9f;
            label.enableAutoSizing = true;
        }

        /// <summary>
        /// A title in the middle of a section.
        /// </summary>
        public static TextMeshProUGUI Title(RectTransform section, string text, float y = 8f)
        {
            TextMeshProUGUI title = Text(section, "Heading", 0f, y, section.sizeDelta.x, 30f, text, 23f, Heading, TextAlignmentOptions.Center);
            title.fontStyle = FontStyles.Italic | FontStyles.Bold;
            return title;
        }

        /// <summary>
        /// Picture, name and value in one row.
        /// </summary>
        public static void Row(RectTransform section, float x, float y, float width, Sprite icon, string label, string value, Color valueColor)
        {
            Picture(section, "Icon", x, y + 1f, 24f, 24f, icon);
            Text(section, label, x + 33f, y, width - 33f, 26f, label, 19f, Label, TextAlignmentOptions.MidlineLeft).fontStyle = FontStyles.Italic;
            Text(section, label + "Value", x + 33f, y, width - 33f, 26f, value, 19f, valueColor, TextAlignmentOptions.MidlineRight).fontStyle = FontStyles.Bold;
        }

        /// <summary>
        /// Two rows of places for an army: four above, three below.
        /// </summary>
        public static Vector2 GetArmyPlace(int index, float size, float gap, float width)
        {
            int columns = index < 4 ? 4 : 3;
            int column = index < 4 ? index : index - 4;
            float left = (width - columns * size - (columns - 1) * gap) * 0.5f;
            return new Vector2(left + column * (size + gap), index < 4 ? 0f : size + gap);
        }
    }
}
