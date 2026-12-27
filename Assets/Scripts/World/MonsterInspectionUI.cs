using System.Collections.Generic;
using HommClone.Creatures;
using HommClone.UI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HommClone.World
{
    /// <summary>
    /// The card of a monster stack on the map: who they are, roughly how many, and how dangerous they are for the active
    /// hero. A right click on the troop opens its page.
    /// </summary>
    public class MonsterInspectionUI : MonoBehaviour
    {
        private const int ArmySlots = 7;
        private const float Width = 352f;
        private const float Height = 352f;
        private const float SlotSize = 66f;
        private const float SlotGap = 9f;

        public static MonsterInspectionUI Instance { get; private set; }

        private GameObject _canvasObject;
        private RectTransform _card;

        public WorldMonsterStack InspectingMonster { get; private set; }
        public bool IsOpen => _canvasObject != null && _canvasObject.activeSelf;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!IsOpen || Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
            HideWindow();
            MedievalUITheme.ConsumeEscapeThisFrame();
        }

        public static MonsterInspectionUI GetOrCreateInstance()
        {
            if (Instance == null) Instance = FindFirstObjectByType<MonsterInspectionUI>();
            if (Instance == null) Instance = new GameObject("MonsterInspectionUI_Manager").AddComponent<MonsterInspectionUI>();
            return Instance;
        }

        public void ShowWindow(WorldMonsterStack monster)
        {
            if (monster == null) return;
            if (WorldObjectInfoUI.Instance != null && WorldObjectInfoUI.Instance.IsShowing) WorldObjectInfoUI.Instance.HideInfo();
            if (_canvasObject == null) CreateCanvas();
            InspectingMonster = monster;
            _canvasObject.SetActive(true);
            FillCard(monster);
        }

        public void HideWindow()
        {
            InspectingMonster = null;
            if (_canvasObject != null) _canvasObject.SetActive(false);
        }

        public static string GetVagueDescriptor(int count)
        {
            if (count <= 4) return "Few (1-4)";
            if (count <= 9) return "Several (5-9)";
            if (count <= 19) return "Pack (10-19)";
            if (count <= 49) return "Lots (20-49)";
            if (count <= 99) return "Horde (50-99)";
            if (count <= 249) return "Throng (100-249)";
            if (count <= 499) return "Swarm (250-499)";
            if (count <= 999) return "Zounds (500-999)";
            return "Legion (1000+)";
        }

        private void CreateCanvas()
        {
            _canvasObject = new GameObject("MonsterInspection_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvasObject.transform.SetParent(transform, false);
            var canvas = _canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 115; // Above the resource bar
            MedievalUITheme.ConfigureCanvasScaler(_canvasObject.GetComponent<CanvasScaler>());
        }

        private void FillCard(WorldMonsterStack monster)
        {
            if (_card != null) Destroy(_card.gameObject);
            _card = BookParts.Section(_canvasObject.transform, "Card", 0f, 0f, Width, Height);
            _card.GetComponent<Image>().raycastTarget = true;
            _card.anchorMin = _card.anchorMax = _card.pivot = new Vector2(0.5f, 0.5f);
            _card.anchoredPosition = new Vector2(0f, 60f);

            CreatureData creature = monster.CreatureData;
            HeroData hero = GameDataManager.Instance != null ? GameDataManager.Instance.GetActiveHero() : null;
            int count = Mathf.Max(1, monster.Count);
            string estimate = GetVagueDescriptor(count);
            bool isExact = hero != null && hero.HasScouting();

            TextMeshProUGUI title = AddLine(14f, 34f, creature != null ? creature.CreatureName : "Monsters", 27f, MedievalUITheme.GoldHighlight);
            title.fontStyle = FontStyles.Bold | FontStyles.Italic;
            AddLine(50f, 26f, "Neutral", 19f, Color.white);
            AddLine(82f, 28f, "Army", 21f, BookParts.Heading);
            for (int place = 0; place < ArmySlots; place++)
            {
                Vector2 position = BookParts.GetArmyPlace(place, SlotSize, SlotGap, Width);
                BookSlot slot = BookSlot.Create(_card, $"Troop{place + 1}", position.x, position.y + 116f, SlotSize, BookArt.Slot);
                if (place > 0 || creature == null) continue;
                slot.Show(MedievalUITheme.LoadRealCreaturePortrait(creature));
                slot.SetCorner(isExact ? count.ToString() : estimate.Split(' ')[0], 15f);
                slot.RightClicked = () => OpenCreature(creature, isExact ? count.ToString() : estimate);
            }
            AddLine(268f, 26f, isExact ? $"{count} in number" : estimate, 18f, BookParts.Label);
            if (WorldMapManager.TryGetThreat(hero, monster, out string threat, out string color))
            {
                AddLine(298f, 28f, $"Threat level: <color={color}>{threat}</color>", 20f, BookParts.Heading);
            }
        }

        private TextMeshProUGUI AddLine(float y, float height, string text, float size, Color color)
        {
            TextMeshProUGUI line = BookParts.Text(_card, "Line", 14f, y, Width - 28f, height, text, size, color, TextAlignmentOptions.Center);
            line.fontStyle = FontStyles.Italic;
            return line;
        }

        private void OpenCreature(CreatureData creature, string count)
        {
            HideWindow();
            CreatureInfoUI.GetOrCreateInstance().Show(new List<TroopEntry> { new TroopEntry { Creature = creature, Count = count } }, 0, null);
        }
    }
}
