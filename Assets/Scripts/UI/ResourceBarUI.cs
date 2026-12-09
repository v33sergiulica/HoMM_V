using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using HommClone.Creatures;
using HommClone.World;

namespace HommClone.UI
{
    /// <summary>
    /// Centered HoMM V Dark-Iron & Tarnished-Bronze Top Resource Ribbon displaying
    /// active player faction badge, Gold, Wood, Ore, Gems (+daily income), and Month/Week/Day calendar.
    /// </summary>
    public class ResourceBarUI : MonoBehaviour
    {
        public static ResourceBarUI Instance { get; private set; }

        private GameObject _canvasObj;
        private Image _playerFactionIcon;
        private TextMeshProUGUI _playerTagText;
        private TextMeshProUGUI _goldText;
        private TextMeshProUGUI _woodText;
        private TextMeshProUGUI _oreText;
        private TextMeshProUGUI _gemsText;
        private TextMeshProUGUI _dayText;

        private readonly List<WorldMine> _cachedMines = new List<WorldMine>();
        private bool _mineCacheDirty = true;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            CreateHUD();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void InvalidateMineCache()
        {
            _mineCacheDirty = true;
        }

        private void RefreshMineCacheIfNeeded()
        {
            if (!_mineCacheDirty)
            {
                for (int i = 0; i < _cachedMines.Count; i++)
                {
                    if (_cachedMines[i] == null)
                    {
                        _mineCacheDirty = true;
                        break;
                    }
                }
            }

            if (!_mineCacheDirty) return;

            _cachedMines.Clear();
            var mines = FindObjectsByType<WorldMine>(FindObjectsSortMode.None);
            if (mines != null)
            {
                for (int i = 0; i < mines.Length; i++)
                {
                    if (mines[i] != null) _cachedMines.Add(mines[i]);
                }
            }
            _mineCacheDirty = false;
        }

        private void Start()
        {
            UpdateUI();
        }

        public static ResourceBarUI GetOrCreateInstance()
        {
            if (Instance == null)
            {
                var existing = FindFirstObjectByType<ResourceBarUI>();
                if (existing != null)
                {
                    Instance = existing;
                }
                else
                {
                    GameObject obj = new GameObject("ResourceBarUI_Manager");
                    Instance = obj.AddComponent<ResourceBarUI>();
                }
            }
            return Instance;
        }

        public void SetVisible(bool visible)
        {
            if (_canvasObj != null) _canvasObj.SetActive(visible);
        }

        public void UpdateUI()
        {
            if (_canvasObj == null) CreateHUD();

            var gameData = GameDataManager.GetOrCreateInstance();
            if (gameData == null) return;

            int activePlayer = gameData.activePlayerIndex;
            var res = gameData.GetActiveResources();
            if (res == null) return;

            RefreshMineCacheIfNeeded();
            int dailyGold = 0, dailyWood = 0, dailyOre = 0, dailyGems = 0;
            for (int i = 0; i < _cachedMines.Count; i++)
            {
                var m = _cachedMines[i];
                if (m == null) continue;
                int owner = gameData.GetSavedMineOwner(m.GridPosition, m.OwnerPlayerIndex);
                if (owner == activePlayer)
                {
                    switch (m.MineType)
                    {
                        case ResourceType.Gold: dailyGold += m.DailyIncome; break;
                        case ResourceType.Wood: dailyWood += m.DailyIncome; break;
                        case ResourceType.Ore:  dailyOre  += m.DailyIncome; break;
                        case ResourceType.Gems: dailyGems += m.DailyIncome; break;
                    }
                }
            }

            HeroData activeHero = activePlayer == 2 ? gameData.player2Hero : gameData.player1Hero;
            Faction activeFaction = activeHero != null
                ? activeHero.faction
                : (activePlayer == 2 ? Faction.Necropolis : Faction.Haven);

            if (_playerFactionIcon != null)
            {
                _playerFactionIcon.sprite = MedievalUITheme.GetFactionIcon(activeFaction);
            }

            if (_playerTagText != null)
            {
                string pCol = activePlayer == 1 ? MedievalUITheme.HexAzure : MedievalUITheme.HexCrimson;
                _playerTagText.text = $"<color={pCol}><b>P{activePlayer} {activeFaction.ToString().ToUpperInvariant()}</b></color>";
            }

            if (_goldText != null) _goldText.text = FormatResourceVal(MedievalUITheme.HexGold, res.gold, dailyGold);
            if (_woodText != null) _woodText.text = FormatResourceVal(MedievalUITheme.HexWood, res.wood, dailyWood);
            if (_oreText  != null) _oreText.text  = FormatResourceVal(MedievalUITheme.HexOre,  res.ore,  dailyOre);
            if (_gemsText != null) _gemsText.text = FormatResourceVal(MedievalUITheme.HexGems, res.gems, dailyGems);
            if (_dayText  != null) _dayText.text  = $"<color={MedievalUITheme.HexGold}><b>Day {gameData.currentDay}</b></color> <size=80%><color={MedievalUITheme.HexMuted}>(W{gameData.currentWeek} M{gameData.currentMonth})</color></size>";
        }

        private static string FormatResourceVal(string hexColor, int amount, int daily)
        {
            string incomeColor = daily > 0 ? MedievalUITheme.HexEmerald : MedievalUITheme.HexMuted;
            return $"<color={hexColor}><b>{amount:N0}</b></color> <size=78%><color={incomeColor}>(+{daily}/d)</color></size>";
        }

        private void CreateHUD()
        {
            if (_canvasObj != null) return;

            _canvasObj = new GameObject("ResourceBar_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvasObj.transform.SetParent(transform, false);

            Canvas canvas = _canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;

            // ScaleWithScreenSize (1920x1080, match 0.5) guarantees zero off-screen clipping on any aspect ratio
            MedievalUITheme.ConfigureCanvasScaler(_canvasObj.GetComponent<CanvasScaler>());

            // Sleek Centered Dark-Iron + Tarnished-Bronze HoMM V Top Ribbon (X: 12%..88%, Y: top 46px)
            GameObject barObj = new GameObject("TopResourceRibbon", typeof(RectTransform), typeof(Image), typeof(Shadow));
            barObj.transform.SetParent(_canvasObj.transform, false);
            RectTransform barRect = barObj.GetComponent<RectTransform>();
            barRect.anchorMin = new Vector2(0.11f, 1f);
            barRect.anchorMax = new Vector2(0.89f, 1f);
            barRect.pivot = new Vector2(0.5f, 1f);
            barRect.anchoredPosition = new Vector2(0f, -2f);
            barRect.sizeDelta = new Vector2(0f, 46f);

            MedievalUITheme.ApplyIronPanel(barObj.GetComponent<Image>());

            Shadow sh = barObj.GetComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.72f);
            sh.effectDistance = new Vector2(0f, -4f);

            // Responsive Horizontal Layout inside Ribbon
            GameObject layoutObj = new GameObject("RibbonLayout", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            layoutObj.transform.SetParent(barObj.transform, false);
            RectTransform layRect = layoutObj.GetComponent<RectTransform>();
            layRect.anchorMin = Vector2.zero;
            layRect.anchorMax = Vector2.one;
            layRect.offsetMin = new Vector2(14f, 6f);
            layRect.offsetMax = new Vector2(-14f, -6f);

            HorizontalLayoutGroup horiz = layoutObj.GetComponent<HorizontalLayoutGroup>();
            horiz.spacing = 10f;
            horiz.childAlignment = TextAnchor.MiddleCenter;
            horiz.childControlWidth = true;
            horiz.childControlHeight = true;
            horiz.childForceExpandWidth = true;
            horiz.childForceExpandHeight = true;

            // 1. Active Player Faction Crest Slot
            _playerTagText = CreateRibbonSlot(layoutObj.transform, "PlayerSlot", MedievalUITheme.GetFactionIcon(Faction.Haven), out _playerFactionIcon, 1.05f);

            // 2. Resource Slots with Procedural Icons
            _goldText = CreateRibbonSlot(layoutObj.transform, "GoldSlot", MedievalUITheme.IconGold, out _, 1.15f);
            _woodText = CreateRibbonSlot(layoutObj.transform, "WoodSlot", MedievalUITheme.IconWood, out _, 1.00f);
            _oreText  = CreateRibbonSlot(layoutObj.transform, "OreSlot",  MedievalUITheme.IconOre,  out _, 1.00f);
            _gemsText = CreateRibbonSlot(layoutObj.transform, "GemsSlot", MedievalUITheme.IconGems, out _, 1.00f);

            // 3. Calendar Slot (Day / Week / Month)
            _dayText  = CreateRibbonSlot(layoutObj.transform, "CalendarSlot", MedievalUITheme.IconCalendar, out _, 1.18f);
        }

        private TextMeshProUGUI CreateRibbonSlot(Transform parent, string name, Sprite iconSprite, out Image iconImageOut, float flexWeight)
        {
            GameObject slotObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            slotObj.transform.SetParent(parent, false);
            MedievalUITheme.ApplyInnerWell(slotObj.GetComponent<Image>());

            LayoutElement le = slotObj.GetComponent<LayoutElement>();
            le.minWidth = 110f;
            le.flexibleWidth = flexWeight;

            GameObject icObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icObj.transform.SetParent(slotObj.transform, false);
            RectTransform icRect = icObj.GetComponent<RectTransform>();
            icRect.anchorMin = new Vector2(0f, 0.5f);
            icRect.anchorMax = new Vector2(0f, 0.5f);
            icRect.pivot = new Vector2(0f, 0.5f);
            icRect.anchoredPosition = new Vector2(9f, 0f);
            icRect.sizeDelta = new Vector2(22f, 22f);

            iconImageOut = icObj.GetComponent<Image>();
            iconImageOut.sprite = iconSprite;
            iconImageOut.preserveAspect = true;
            iconImageOut.raycastTarget = false;

            GameObject txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(slotObj.transform, false);
            RectTransform tRect = txtObj.GetComponent<RectTransform>();
            tRect.anchorMin = Vector2.zero;
            tRect.anchorMax = Vector2.one;
            tRect.offsetMin = new Vector2(36f, 0f);
            tRect.offsetMax = new Vector2(-6f, 0f);

            var text = txtObj.GetComponent<TextMeshProUGUI>();
            text.fontSize = 13.5f;
            text.color = MedievalUITheme.IvoryLight;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            return text;
        }
    }
}
