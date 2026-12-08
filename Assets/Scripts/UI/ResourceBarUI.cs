using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using HommClone.World;

namespace HommClone.UI
{
    /// <summary>
    /// Top Overlay Resource HUD displaying current player resources (Gold, Wood, Ore, Crystals),
    /// daily income rates (+X/day), and World Day counter.
    /// </summary>
    public class ResourceBarUI : MonoBehaviour
    {
        public static ResourceBarUI Instance { get; private set; }

        private GameObject _canvasObj;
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

            // Calculate daily income rates from cached owned mines for active player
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
                        case ResourceType.Ore: dailyOre += m.DailyIncome; break;
                        case ResourceType.Gems: dailyGems += m.DailyIncome; break;
                    }
                }
            }

            string pTag = activePlayer == 1 ? "<color=#44AAFF><b>[ P1 HAVEN ]</b></color>" : "<color=#FF5555><b>[ P2 NECRO ]</b></color>";
            if (_goldText != null) _goldText.text = $"{pTag} <color=#FFDD44><b>GOLD:</b></color> {res.gold:N0} <size=75%>(+{(dailyGold > 0 ? dailyGold.ToString() : "0")}/day)</size>";
            if (_woodText != null) _woodText.text = $"<color=#DDAA66><b>WOOD:</b></color> {res.wood:N0} <size=75%>(+{(dailyWood > 0 ? dailyWood.ToString() : "0")}/day)</size>";
            if (_oreText != null) _oreText.text = $"<color=#AABBCC><b>ORE:</b></color> {res.ore:N0} <size=75%>(+{(dailyOre > 0 ? dailyOre.ToString() : "0")}/day)</size>";
            if (_gemsText != null) _gemsText.text = $"<color=#66EEEE><b>GEMS:</b></color> {res.gems:N0} <size=75%>(+{(dailyGems > 0 ? dailyGems.ToString() : "0")}/day)</size>";
            if (_dayText != null) _dayText.text = $"<color=#FFCC00><b>DAY:</b></color> {gameData.currentDay} <size=75%>(M{gameData.currentMonth} W{gameData.currentWeek})</size>";
        }

        private void CreateHUD()
        {
            if (_canvasObj != null) return;

            _canvasObj = new GameObject("ResourceBar_Canvas");
            _canvasObj.transform.SetParent(transform, false);

            Canvas canvas = _canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;
            _canvasObj.AddComponent<CanvasScaler>();
            _canvasObj.AddComponent<GraphicRaycaster>();

            // Top Bar Panel Container
            GameObject barObj = new GameObject("TopBarPanel");
            barObj.transform.SetParent(_canvasObj.transform, false);
            RectTransform barRect = barObj.AddComponent<RectTransform>();
            barRect.anchorMin = new Vector2(0f, 1f);
            barRect.anchorMax = new Vector2(1f, 1f);
            barRect.pivot = new Vector2(0.5f, 1f);
            barRect.anchoredPosition = Vector2.zero;
            barRect.sizeDelta = new Vector2(0f, 36f);

            Image barBg = barObj.AddComponent<Image>();
            barBg.color = new Color(0.08f, 0.1f, 0.14f, 0.92f); // Dark Gold Slate

            // Horizontal Layout Container
            GameObject layoutObj = new GameObject("Layout");
            layoutObj.transform.SetParent(barObj.transform, false);
            RectTransform layRect = layoutObj.AddComponent<RectTransform>();
            layRect.anchorMin = Vector2.zero;
            layRect.anchorMax = Vector2.one;
            layRect.offsetMin = new Vector2(15f, 2f);
            layRect.offsetMax = new Vector2(-15f, -2f);

            HorizontalLayoutGroup horiz = layoutObj.AddComponent<HorizontalLayoutGroup>();
            horiz.spacing = 15;
            horiz.childControlWidth = true;
            horiz.childControlHeight = true;

            _goldText = CreateResourceLabel(layoutObj, "GoldText");
            _woodText = CreateResourceLabel(layoutObj, "WoodText");
            _oreText = CreateResourceLabel(layoutObj, "OreText");
            _gemsText = CreateResourceLabel(layoutObj, "GemsText");
            _dayText = CreateResourceLabel(layoutObj, "DayText");

            // Quit / Exit Game Button
            GameObject quitObj = new GameObject("QuitButton");
            quitObj.transform.SetParent(layoutObj.transform, false);
            Image qImg = quitObj.AddComponent<Image>();
            qImg.color = new Color(0.8f, 0.2f, 0.2f, 0.9f);
            Button qBtn = quitObj.AddComponent<Button>();
            qBtn.onClick.AddListener(() => {
                var mapManager = FindFirstObjectByType<WorldMapManager>();
                if (mapManager != null) mapManager.QuitGame();
                else
                {
                    #if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
                    #else
                    Application.Quit();
                    #endif
                }
            });

            GameObject qTextObj = new GameObject("QuitText");
            qTextObj.transform.SetParent(quitObj.transform, false);
            RectTransform qtRect = qTextObj.AddComponent<RectTransform>();
            qtRect.anchorMin = Vector2.zero;
            qtRect.anchorMax = Vector2.one;
            qtRect.offsetMin = Vector2.zero;
            qtRect.offsetMax = Vector2.zero;
            var qTxt = qTextObj.AddComponent<TextMeshProUGUI>();
            qTxt.text = "<b>EXIT GAME (ESC)</b>";
            qTxt.fontSize = 11;
            qTxt.color = Color.white;
            qTxt.alignment = TextAlignmentOptions.Center;
        }

        private TextMeshProUGUI CreateResourceLabel(GameObject parent, string name)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent.transform, false);
            var text = obj.AddComponent<TextMeshProUGUI>();
            text.fontSize = 12;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.Center;
            return text;
        }
    }
}
