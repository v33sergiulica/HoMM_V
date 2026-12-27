using System;
using System.Collections.Generic;
using System.Text;
using HommClone.Towns;
using HommClone.World;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HommClone.UI
{
    /// <summary>
    /// The panel beside the minimap: the player's heroes with their movement above, the towns below. A lit hammer marks
    /// the towns that can still build today, and a right click on a hero shows the army.
    /// </summary>
    public sealed class WorldDockUI : MonoBehaviour
    {
        private const int Columns = 3;
        private const float Edge = 9f;
        private const float SlotSize = 78f;
        private const float SlotGap = 5f;
        private const float Room = Columns * SlotSize + (Columns - 1) * SlotGap;
        private const float Width = Room + Edge * 2f;
        private const float DoubleClickSeconds = 0.35f;

        private sealed class Slot
        {
            public RectTransform Rect;
            public Image Picture;
            public Outline Frame;
            // The movement bar of a hero, the hammer of a town
            public Image Mark;
        }

        private readonly List<Slot> _heroSlots = new List<Slot>();
        private readonly List<Slot> _townSlots = new List<Slot>();
        private readonly List<HeroData> _heroes = new List<HeroData>();
        private readonly List<TownData> _towns = new List<TownData>();
        private readonly HashSet<TownData> _townsToBuild = new HashSet<TownData>();
        private HeroArmyPopup _armyPopup;
        private Func<string> _describeHovered;

        /// <summary>
        /// What the pointer is on, or nothing.
        /// </summary>
        public string HoverText => _describeHovered == null || _armyPopup.IsOpen ? "" : _describeHovered();

        /// <summary>
        /// The argument tells whether the character sheet or the town should be opened; otherwise the camera goes there.
        /// </summary>
        public event Action<HeroData, bool> HeroClicked;
        public event Action<TownData, bool> TownClicked;

        public static WorldDockUI Create(RectTransform parent)
        {
            Image background = CreateImage(parent, "WorldDock", new Vector2(WorldMinimapUI.MinimapOffsetX + WorldMinimapUI.MinimapSize + 10f, WorldMinimapUI.MinimapOffsetY),
                new Vector2(Width, WorldMinimapUI.MinimapSize), true);
            MedievalUITheme.ApplyIronPanel(background);
            var shadow = background.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(4f, -5f);

            var dock = background.gameObject.AddComponent<WorldDockUI>();
            Image divider = CreateImage(background.transform, "Divider", new Vector2(Edge, Edge + SlotSize + 11f), new Vector2(Room, 3f), false);
            divider.sprite = MedievalUITheme.OrnateDividerSprite;
            divider.color = MedievalUITheme.BronzeMid;
            dock._armyPopup = HeroArmyPopup.Create(background.transform, new Vector2(0f, WorldMinimapUI.MinimapSize + 10f));
            return dock;
        }

        // --- Contents ---

        public void Refresh(List<HeroData> heroes, HeroData activeHero, List<TownData> towns, List<TownData> townsToBuild, TownData selectedTown, bool isMyTurn)
        {
            _heroes.Clear();
            _heroes.AddRange(heroes);
            _towns.Clear();
            _towns.AddRange(towns);
            _townsToBuild.Clear();
            _townsToBuild.UnionWith(townsToBuild);
            if (_armyPopup.IsOpen && !_heroes.Contains(_armyPopup.Hero)) _armyPopup.Hide();

            Arrange(_heroSlots, _heroes.Count, WorldMinimapUI.MinimapSize - Edge - SlotSize, CreateHeroSlot);
            for (int i = 0; i < _heroes.Count; i++) RefreshHero(_heroSlots[i], _heroes[i], isMyTurn && _heroes[i] == activeHero);
            Arrange(_townSlots, _towns.Count, Edge, CreateTownSlot);
            for (int i = 0; i < _towns.Count; i++) RefreshTown(_townSlots[i], _towns[i], _towns[i] == selectedTown);
        }

        /// <summary>
        /// Lays out one row. Free places stay as empty frames; more entries than columns make every slot smaller.
        /// </summary>
        private static void Arrange(List<Slot> slots, int used, float y, Func<int, Slot> create)
        {
            int shown = Mathf.Max(Columns, used);
            while (slots.Count < shown) slots.Add(create(slots.Count));
            float size = (Room - SlotGap * (shown - 1)) / shown;
            for (int i = 0; i < slots.Count; i++)
            {
                Slot slot = slots[i];
                slot.Rect.gameObject.SetActive(i < shown);
                slot.Rect.sizeDelta = Vector2.one * size;
                slot.Rect.anchoredPosition = new Vector2(Edge + i * (size + SlotGap), y + (SlotSize - size) * 0.5f);
                bool isUsed = i < used;
                slot.Picture.enabled = isUsed;
                slot.Mark.transform.parent.gameObject.SetActive(isUsed);
                if (!isUsed) slot.Frame.effectColor = MedievalUITheme.BronzeDark;
            }
        }

        private static void RefreshHero(Slot slot, HeroData hero, bool isActive)
        {
            slot.Picture.sprite = MedievalUITheme.GetHeroPortraitOrDefault(hero.heroPortrait, hero.faction);
            slot.Frame.effectColor = isActive ? MedievalUITheme.GoldHighlight : MedievalUITheme.BronzeMid;
            float full = hero.GetEffectiveMaxMovementPoints();
            float share = full > 0f ? Mathf.Clamp01(hero.currentMovementPoints / full) : 0f;
            slot.Mark.rectTransform.anchorMax = new Vector2(share, 1f);
            slot.Mark.enabled = share > 0.01f;
            slot.Mark.color = share > 0.25f ? new Color(0.26f, 0.84f, 0.34f) : new Color(0.92f, 0.58f, 0.16f);
        }

        private void RefreshTown(Slot slot, TownData town, bool isSelected)
        {
            slot.Picture.sprite = MedievalUITheme.GetTownPortraitSprite(town.faction);
            slot.Frame.effectColor = isSelected ? MedievalUITheme.GoldHighlight : MedievalUITheme.BronzeMid;
            slot.Mark.color = _townsToBuild.Contains(town) ? MedievalUITheme.GoldHighlight : new Color(0.30f, 0.29f, 0.28f, 0.85f);
        }

        private Slot CreateHeroSlot(int index)
        {
            Slot slot = CreateSlot($"Hero{index + 1}");
            Image track = CreateImage(slot.Rect, "Movement", Vector2.zero, Vector2.zero, false);
            track.color = new Color(0.07f, 0.06f, 0.05f);
            track.rectTransform.anchorMax = new Vector2(1f, 0f);
            track.rectTransform.offsetMin = new Vector2(0f, -10f);
            track.rectTransform.offsetMax = new Vector2(0f, -3f);
            slot.Mark = CreateImage(track.transform, "Left", Vector2.zero, Vector2.zero, false);
            Stretch(slot.Mark.rectTransform, 1f);
            AddPointer(slot, () => index < _heroes.Count, () => DescribeHero(_heroes[index]), isDouble => HeroClicked?.Invoke(_heroes[index], isDouble),
                () => _armyPopup.Show(_heroes[index]));
            return slot;
        }

        private Slot CreateTownSlot(int index)
        {
            Slot slot = CreateSlot($"Town{index + 1}");
            Image corner = CreateImage(slot.Rect, "CanBuild", Vector2.zero, Vector2.zero, false);
            corner.enabled = false;
            corner.rectTransform.anchorMin = new Vector2(0.64f, 0.04f);
            corner.rectTransform.anchorMax = new Vector2(0.96f, 0.36f);
            corner.rectTransform.offsetMin = corner.rectTransform.offsetMax = Vector2.zero;
            slot.Mark = CreateImage(corner.transform, "Hammer", Vector2.zero, Vector2.zero, false);
            Stretch(slot.Mark.rectTransform, 0f);
            slot.Mark.sprite = MedievalUITheme.IconBuild;
            slot.Mark.preserveAspect = true;
            AddPointer(slot, () => index < _towns.Count, () => DescribeTown(_towns[index]), isDouble => TownClicked?.Invoke(_towns[index], isDouble),
                () => TownClicked?.Invoke(_towns[index], true));
            return slot;
        }

        // --- Labels ---

        private static string DescribeHero(HeroData hero) =>
            $"{Title(hero.heroName)}\nLevel {hero.level}\nMovement: {hero.currentMovementPoints:0.#} of {hero.GetEffectiveMaxMovementPoints():0.#}\n{Hint("Right click shows the army\nDouble click opens the character sheet")}";

        private string DescribeTown(TownData town)
        {
            var text = new StringBuilder(Title(town.townName));
            text.Append($"\n+{town.GetDailyIncome():N0} gold a day");
            text.Append(_townsToBuild.Contains(town) ? $"\n<color={MedievalUITheme.HexEmerald}>Can still build today</color>"
                : town.hasBuiltToday ? "\nHas built today" : "\nNothing it can pay for");
            return text.Append($"\n{Hint("Double click opens the town")}").ToString();
        }

        internal static string Title(string text) => $"<b><color={MedievalUITheme.HexGold}>{MedievalUITheme.SanitizeAscii(text)}</color></b>";

        private static string Hint(string text) => $"<size=80%><color={MedievalUITheme.HexMuted}>{text}</color></size>";

        // --- Parts ---

        private Slot CreateSlot(string objectName)
        {
            Image frame = CreateFrame(transform, objectName, Vector2.zero, SlotSize, out Image picture);
            var outline = frame.gameObject.AddComponent<Outline>();
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            return new Slot { Rect = frame.rectTransform, Picture = picture, Frame = outline };
        }

        internal static Image CreateFrame(Transform parent, string objectName, Vector2 position, float size, out Image picture)
        {
            Image frame = CreateImage(parent, objectName, position, Vector2.one * size, true);
            MedievalUITheme.ApplyIronPanel(frame);
            Image well = CreateImage(frame.transform, "Well", Vector2.zero, Vector2.zero, false);
            MedievalUITheme.ApplyInnerWell(well);
            Stretch(well.rectTransform, 3f);
            picture = CreateImage(well.transform, "Picture", Vector2.zero, Vector2.zero, false);
            picture.preserveAspect = true;
            Stretch(picture.rectTransform, 1f);
            return frame;
        }

        internal static Image CreateImage(Transform parent, string objectName, Vector2 position, Vector2 size, bool catchesPointer)
        {
            var image = new GameObject(objectName, typeof(RectTransform)).AddComponent<Image>();
            RectTransform rect = image.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            image.raycastTarget = catchesPointer;
            return image;
        }

        internal static void Stretch(RectTransform rect, float inset)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * inset;
            rect.offsetMax = Vector2.one * -inset;
        }

        private void AddPointer(Slot slot, Func<bool> isUsed, Func<string> describe, Action<bool> clicked, Action rightClicked)
        {
            var pointer = slot.Rect.gameObject.AddComponent<SlotPointer>();
            pointer.Clicked = isDouble =>
            {
                if (isUsed()) clicked(isDouble);
            };
            pointer.RightClicked = () =>
            {
                if (isUsed()) rightClicked();
            };
            Func<string> describeSlot = () => isUsed() ? describe() : "";
            pointer.HoverChanged = isHovered =>
            {
                if (isHovered) _describeHovered = describeSlot;
                else if (_describeHovered == describeSlot) _describeHovered = null;
            };
        }

        private void OnDisable()
        {
            _describeHovered = null;
            if (_armyPopup != null) _armyPopup.Hide();
        }

        private sealed class SlotPointer : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
        {
            private float _lastClick = -10f;

            public Action<bool> Clicked;
            public Action RightClicked;
            public Action<bool> HoverChanged;

            public void OnPointerClick(PointerEventData eventData)
            {
                if (eventData.button == PointerEventData.InputButton.Right)
                {
                    RightClicked?.Invoke();
                    return;
                }
                if (eventData.button != PointerEventData.InputButton.Left) return;
                bool isDouble = Time.unscaledTime - _lastClick < DoubleClickSeconds;
                _lastClick = Time.unscaledTime;
                Clicked?.Invoke(isDouble);
            }

            public void OnPointerEnter(PointerEventData eventData) => HoverChanged?.Invoke(true);

            public void OnPointerExit(PointerEventData eventData) => HoverChanged?.Invoke(false);
        }
    }

    /// <summary>
    /// The army of a hero, shown above the dock after a right click until the next click.
    /// </summary>
    public sealed class HeroArmyPopup : MonoBehaviour
    {
        private const int Slots = 7;
        private const float SlotSize = 62f;
        private const float Gap = 5f;
        private const float Edge = 12f;
        private const float TitleHeight = 26f;

        private readonly Image[] _pictures = new Image[Slots];
        private readonly TextMeshProUGUI[] _counts = new TextMeshProUGUI[Slots];
        private TextMeshProUGUI _title;
        private int _shownFrame;

        public HeroData Hero { get; private set; }
        public bool IsOpen => gameObject.activeSelf;

        public static HeroArmyPopup Create(Transform parent, Vector2 position)
        {
            var size = new Vector2(Slots * SlotSize + (Slots - 1) * Gap + Edge * 2f, SlotSize + TitleHeight + Edge * 2f + 4f);
            Image background = WorldDockUI.CreateImage(parent, "HeroArmy", position, size, false);
            MedievalUITheme.ApplyIronPanel(background);
            background.raycastTarget = false;
            var popup = background.gameObject.AddComponent<HeroArmyPopup>();

            popup._title = CreateText(background.transform, "Title", 18f, TextAlignmentOptions.MidlineLeft);
            RectTransform title = popup._title.rectTransform;
            title.anchorMin = new Vector2(0f, 1f);
            title.anchorMax = Vector2.one;
            title.offsetMin = new Vector2(Edge, -Edge - TitleHeight);
            title.offsetMax = new Vector2(-Edge, -Edge + 2f);

            for (int i = 0; i < Slots; i++)
            {
                Image frame = WorldDockUI.CreateFrame(background.transform, $"Troop{i + 1}", new Vector2(Edge + i * (SlotSize + Gap), Edge), SlotSize, out popup._pictures[i]);
                frame.raycastTarget = false;
                TextMeshProUGUI count = CreateText(frame.transform, "Count", 16f, TextAlignmentOptions.BottomRight);
                WorldDockUI.Stretch(count.rectTransform, 4f);
                count.fontStyle = FontStyles.Bold;
                count.outlineWidth = 0.25f;
                count.outlineColor = Color.black;
                popup._counts[i] = count;
            }
            popup.Hide();
            return popup;
        }

        public void Show(HeroData hero)
        {
            Hero = hero;
            _shownFrame = Time.frameCount;
            _title.text = WorldDockUI.Title(hero.heroName);
            for (int i = 0; i < Slots; i++)
            {
                ArmySlot troop = hero.army != null && i < hero.army.Count ? hero.army[i] : null;
                bool isUsed = troop != null && troop.creatureData != null && troop.count > 0;
                _pictures[i].enabled = isUsed;
                _counts[i].text = isUsed ? troop.count.ToString() : "";
                if (isUsed) _pictures[i].sprite = MedievalUITheme.LoadRealCreaturePortrait(troop.creatureData);
            }
            gameObject.SetActive(true);
        }

        public void Hide() => gameObject.SetActive(false);

        private void Update()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || Time.frameCount == _shownFrame) return;
            if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame) Hide();
        }

        private static TextMeshProUGUI CreateText(Transform parent, string objectName, float size, TextAlignmentOptions alignment)
        {
            var text = new GameObject(objectName, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.transform.SetParent(parent, false);
            text.fontSize = size;
            text.alignment = alignment;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }
    }
}
