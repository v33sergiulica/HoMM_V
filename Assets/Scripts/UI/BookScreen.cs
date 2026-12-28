using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HommClone.UI
{
    /// <summary>
    /// A screen after Heroes of Might and Magic V: a tall page on the left, the hero or creature it is about on a meadow
    /// on the right, and a wheel with a door in the corner.
    /// </summary>
    public abstract class BookScreen : MonoBehaviour
    {
        protected const float SectionWidth = 496f;
        protected const float FirstSection = 78f;
        protected const float HeaderHeight = 200f;
        protected const float SecondSection = FirstSection + HeaderHeight + 10f;
        protected const float PageBottom = 911f;
        private const float SectionX = 32f;
        private const float PageX = 130f;
        private const float PageY = 105f;
        private const float PageWidth = 560f;
        private const float PageHeight = 935f;
        private const float TipWidth = 380f;
        private const int UsualOrder = 89; // Below the resource bar of the map
        private const int TownOrder = 96;

        private Canvas _canvas;
        private RawImage _view;
        private BookStage _stage;
        private RectTransform _contents;
        private TextMeshProUGUI _title;
        private RectTransform _tip;
        private int _openedFrame = -1;

        protected RectTransform Page { get; private set; }
        protected BookWheel Wheel { get; private set; }
        protected BookStage Stage => _stage != null ? _stage : _stage = BookStage.GetOrCreate();

        public bool IsOpen => _canvas != null && _canvas.gameObject.activeSelf;

        /// <summary>
        /// Whether one of these screens covers the map, the town or the battle.
        /// </summary>
        public static bool IsAnyOpen =>
            (CreatureInfoUI.Instance != null && CreatureInfoUI.Instance.IsOpen) ||
            (World.HeroCharacterSheetUI.Instance != null && World.HeroCharacterSheetUI.Instance.IsOpen);

        private static bool IsInTown => Towns.UI.TownScreenUI.Instance != null && Towns.UI.TownScreenUI.Instance.IsOpen;

        /// <summary>
        /// What is behind the screen, to go back to.
        /// </summary>
        protected static string PlaceBehind => IsInTown ? "town" : World.WorldMapManager.Instance != null ? "map" : "battle";

        /// <summary>
        /// True in the frame the screen came up, when the key that opened it is still being pressed.
        /// </summary>
        protected bool HasJustOpened => _openedFrame == Time.frameCount;

        protected abstract CommandWheelIcon LowerLeftIcon { get; }
        protected abstract CommandWheelIcon LowerRightIcon { get; }

        protected void BuildScreen()
        {
            var canvasObject = new GameObject($"{GetType().Name}_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            _canvas = canvasObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = UsualOrder;
            MedievalUITheme.ConfigureCanvasScaler(canvasObject.GetComponent<CanvasScaler>());

            _view = new GameObject("Meadow", typeof(RectTransform)).AddComponent<RawImage>();
            _view.transform.SetParent(canvasObject.transform, false);
            WorldDockUI.Stretch(_view.rectTransform, 0f);
            _view.gameObject.AddComponent<DragArea>().Dragged = distance => Stage.Turn(distance * -0.35f);

            CreateBehindPage(canvasObject.transform);
            Image page = BookParts.Picture(canvasObject.transform, "Page", PageX, PageY, PageWidth, PageHeight, null);
            MedievalUITheme.ApplyParchmentPanel(page);
            page.raycastTarget = true;
            Page = page.rectTransform;
            _title = BookParts.Text(Page, "Title", SectionX, 22f, SectionWidth, 48f, "", 37f, new Color(0.10f, 0.24f, 0.44f), TextAlignmentOptions.MidlineLeft);
            _title.fontStyle = FontStyles.Bold | FontStyles.Italic;

            Wheel = BookWheel.Create(canvasObject.transform, LowerLeftIcon, LowerRightIcon);
            canvasObject.SetActive(false);
        }

        /// <summary>
        /// For things that stick out from behind the page.
        /// </summary>
        protected virtual void CreateBehindPage(Transform canvas) { }

        protected void Open()
        {
            if (!IsOpen) _openedFrame = Time.frameCount;
            _canvas.gameObject.SetActive(true);
            _canvas.enabled = true;
            _canvas.sortingOrder = IsInTown ? TownOrder : UsualOrder;
            Wheel.SetDay(World.TurnLogic.TurnEconomyRules.GetDayOfWeek(World.GameDataManager.GetOrCreateInstance().currentDay));
        }

        protected void Close()
        {
            HideTip();
            foreach (CommandWheelButton button in Wheel.GetComponentsInChildren<CommandWheelButton>()) button.ForgetPointer();
            _canvas.gameObject.SetActive(false);
            if (_stage != null) _stage.Hide();
        }

        /// <summary>
        /// Lets another screen use the meadow without closing this one.
        /// </summary>
        protected void SetCovered(bool isCovered)
        {
            HideTip();
            _canvas.enabled = !isCovered;
        }

        protected virtual void LateUpdate()
        {
            if (!IsOpen || !_canvas.enabled) return;
            Stage.Draw(_canvas.pixelRect.size);
            _view.texture = Stage.Picture;
        }

        // --- Page ---

        protected void ClearPage(string title)
        {
            HideTip();
            _title.text = title;
            if (_contents != null)
            {
                _contents.gameObject.SetActive(false);
                Destroy(_contents.gameObject);
            }
            _contents = BookParts.Group(Page, "Contents", 0f, 0f, PageWidth, PageHeight);
        }

        protected RectTransform AddSection(string sectionName, float y, float height) =>
            BookParts.Section(_contents, sectionName, SectionX, y, SectionWidth, height);

        protected BookSlot AddSlot(RectTransform section, string slotName, float x, float y, float size, Sprite frame = null)
        {
            BookSlot slot = BookSlot.Create(section, slotName, x, y, size, frame != null ? frame : BookArt.Slot);
            slot.HoverChanged += HandleSlotHovered;
            return slot;
        }

        // --- Tooltip ---

        private void HandleSlotHovered(BookSlot slot, bool isHovered)
        {
            HideTip();
            if (isHovered && !string.IsNullOrEmpty(slot.Tip)) ShowTip(slot, slot.Tip);
        }

        /// <summary>
        /// Shows a text beside a slot until the pointer leaves it, with a list of pictures and texts below it if there is one.
        /// </summary>
        protected void ShowTip(BookSlot slot, string text, List<(Sprite picture, string text)> rows = null)
        {
            HideTip();
            const float edge = 18f;
            const float icon = 50f;
            _tip = BookParts.Group(_canvas.transform, "Tip", 0f, 0f, TipWidth, 0f);
            var background = _tip.gameObject.AddComponent<Image>();
            background.sprite = ParchmentArt.Card;
            background.type = Image.Type.Sliced;
            background.raycastTarget = false;

            float y = AddTipText(text, edge, edge, TipWidth - edge * 2f, 0f);
            if (rows != null)
            {
                foreach ((Sprite picture, string rowText) in rows)
                {
                    BookParts.Picture(_tip, "Picture", edge, y + 10f, icon, icon, picture);
                    y = AddTipText(rowText, edge + icon + 12f, y + 10f, TipWidth - edge * 2f - icon - 12f, icon);
                }
            }
            float height = y + edge;

            // To the right of the slot, moved back into the screen if it does not fit
            var canvas = (RectTransform)_canvas.transform;
            Vector3 corner = canvas.InverseTransformPoint(slot.Rect.TransformPoint(new Vector3(slot.Rect.rect.xMax, slot.Rect.rect.yMax)));
            float x = Mathf.Min(corner.x - canvas.rect.xMin + 10f, canvas.rect.width - TipWidth - 10f);
            float top = Mathf.Clamp(canvas.rect.yMax - corner.y, 10f, Mathf.Max(10f, canvas.rect.height - height - 10f));
            BookParts.Place(_tip, x, top, TipWidth, height);
        }

        private float AddTipText(string text, float x, float y, float width, float minHeight)
        {
            TextMeshProUGUI label = BookParts.Text(_tip, "Text", x, y, width, 0f, text, 17f, MedievalUITheme.IvoryLight, TextAlignmentOptions.TopLeft);
            label.textWrappingMode = TextWrappingModes.Normal;
            float height = Mathf.Max(minHeight, label.GetPreferredValues(label.text, width, 0f).y);
            label.rectTransform.sizeDelta = new Vector2(width, height);
            return y + height;
        }

        protected void HideTip()
        {
            if (_tip == null) return;
            _tip.gameObject.SetActive(false);
            Destroy(_tip.gameObject);
            _tip = null;
        }

        protected static string Bold(string text, string color = MedievalUITheme.HexGold) => $"<b><color={color}>{text}</color></b>";

        protected static string Muted(string text) => $"<size=88%><color={MedievalUITheme.HexMuted}>{text}</color></size>";

        /// <summary>
        /// The free meadow, where dragging turns the model.
        /// </summary>
        private sealed class DragArea : MonoBehaviour, IDragHandler
        {
            public System.Action<float> Dragged;

            public void OnDrag(PointerEventData eventData) => Dragged(eventData.delta.x);
        }
    }
}
