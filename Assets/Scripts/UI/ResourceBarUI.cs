using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using HommClone.Creatures;
using HommClone.World;

namespace HommClone.UI
{
    /// <summary>
    /// The bar at the top of the map, after Heroes of Might and Magic V: a dark strip between forged iron ends
    /// with the active player, their resources (and what they earn a day) and the calendar.
    /// </summary>
    public class ResourceBarUI : MonoBehaviour
    {
        public static ResourceBarUI Instance { get; private set; }

        private const float BarWidth = 1120f;
        private const float BarHeight = 46f;

        private GameObject _canvasObj;
        private Image _playerDisc;
        private Image _playerFactionIcon;
        private TextMeshProUGUI _playerTagText;
        private TextMeshProUGUI _goldText;
        private TextMeshProUGUI _woodText;
        private TextMeshProUGUI _oreText;
        private TextMeshProUGUI _gemsText;
        private TextMeshProUGUI _dayText;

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

            var income = gameData.GetDailyIncome(activePlayer);

            HeroData activeHero = activePlayer == 2 ? gameData.player2Hero : gameData.player1Hero;
            Faction activeFaction = activeHero != null
                ? activeHero.faction
                : (activePlayer == 2 ? Faction.Necropolis : Faction.Haven);

            if (_playerFactionIcon != null)
            {
                _playerFactionIcon.sprite = MedievalUITheme.GetFactionIcon(activeFaction);
            }

            Color playerColor = WorldPropVisuals.GetPlayerOwnerColor(activePlayer);
            _playerDisc.color = Color.Lerp(playerColor, Color.black, 0.35f);
            _playerTagText.text = $"P{activePlayer} {activeFaction}";
            _playerTagText.color = Color.Lerp(playerColor, Color.white, 0.4f);

            _goldText.text = FormatAmount(res.gold, income.Gold);
            _woodText.text = FormatAmount(res.wood, income.Wood);
            _oreText.text = FormatAmount(res.ore, income.Ore);
            _gemsText.text = FormatAmount(res.gems, income.Gems);
            _dayText.text = $"Day {gameData.currentDay} <size=78%><color={MedievalUITheme.HexMuted}>Week {gameData.currentWeek}, Month {gameData.currentMonth}</color></size>";
        }

        private static string FormatAmount(int amount, int daily)
        {
            return daily > 0 ? $"{amount:N0} <size=78%><color={MedievalUITheme.HexEmerald}>+{daily:N0}</color></size>" : amount.ToString("N0");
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

            // See-through, but clicks on the bar must not reach the map
            var bar = new GameObject("Bar", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            bar.SetParent(_canvasObj.transform, false);
            bar.anchorMin = bar.anchorMax = bar.pivot = new Vector2(0.5f, 1f);
            bar.anchoredPosition = new Vector2(0f, -2f);
            bar.sizeDelta = new Vector2(BarWidth, BarHeight);
            bar.GetComponent<Image>().color = Color.clear;

            Image frame = BookParts.Picture(bar, "Frame", 0f, (BarHeight - ResourceBarArt.Size) * 0.5f, BarWidth, ResourceBarArt.Size, ResourceBarArt.Frame);
            frame.type = Image.Type.Sliced;

            const float disc = 28f;
            _playerDisc = BookParts.Picture(bar, "PlayerDisc", ResourceBarArt.KnobX - disc * 0.5f, (BarHeight - disc) * 0.5f, disc, disc, ResourceBarArt.Disc);
            const float crest = 22f;
            _playerFactionIcon = BookParts.Picture(bar, "Crest", ResourceBarArt.KnobX - crest * 0.5f, (BarHeight - crest) * 0.5f, crest, crest, MedievalUITheme.GetFactionIcon(Faction.Haven));

            // The gold comes last, as in the original
            float x = ResourceBarArt.EndWidth + 10f;
            _playerTagText = AddText(bar, "Player", ref x, 140f);
            _woodText = AddEntry(bar, "Wood", MedievalUITheme.IconWood, ref x, 132f);
            _oreText = AddEntry(bar, "Ore", MedievalUITheme.IconOre, ref x, 132f);
            _gemsText = AddEntry(bar, "Gems", MedievalUITheme.IconGems, ref x, 132f);
            _goldText = AddEntry(bar, "Gold", MedievalUITheme.IconGold, ref x, 196f);
            _dayText = AddEntry(bar, "Calendar", MedievalUITheme.IconCalendar, ref x, 232f);
        }

        private static TextMeshProUGUI AddEntry(RectTransform bar, string name, Sprite icon, ref float x, float width)
        {
            const float size = 25f;
            BookParts.Picture(bar, name + "Icon", x, (BarHeight - size) * 0.5f, size, size, icon);
            x += size + 7f;
            return AddText(bar, name, ref x, width - size - 7f);
        }

        private static TextMeshProUGUI AddText(RectTransform bar, string name, ref float x, float width)
        {
            TextMeshProUGUI text = BookParts.Text(bar, name, x, 0f, width - 8f, BarHeight, "", 18f, Color.white, TextAlignmentOptions.MidlineLeft);
            BookParts.FitLine(text);
            x += width;
            return text;
        }
    }
}
