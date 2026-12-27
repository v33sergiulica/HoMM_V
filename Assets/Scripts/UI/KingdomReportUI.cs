using System.Collections.Generic;
using HommClone.Towns;
using HommClone.World;
using HommClone.World.TurnLogic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HommClone.UI
{
    /// <summary>
    /// A message under a ribbon at the top of the map: the daily income and the recruits every town gets each week. It
    /// comes up by itself when a week begins, and a click closes it.
    /// </summary>
    public sealed class KingdomReportUI : MonoBehaviour, IPointerClickHandler
    {
        private const float Width = 600f;
        private const float RibbonHeight = 66f;
        private const float Padding = 20f;
        private const float RecruitSize = 62f;
        private const float RecruitGap = 12f;
        private const float FadeSeconds = 0.35f;
        private const float WeekMessageSeconds = 9f;

        public static KingdomReportUI Instance { get; private set; }

        private CanvasGroup _group;
        private RectTransform _panel;
        private RectTransform _contents;
        private TextMeshProUGUI _title;
        private float _shownSince;
        private float _hideAt;

        public bool IsOpen => _panel != null && _panel.gameObject.activeSelf;

        public static KingdomReportUI GetOrCreateInstance()
        {
            if (Instance != null) return Instance;
            var canvasObject = new GameObject("KingdomReport_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 28;
            MedievalUITheme.ConfigureCanvasScaler(canvasObject.GetComponent<CanvasScaler>());

            Image panel = CreateImage(canvasObject.transform, "Report", ParchmentArt.Card);
            panel.type = Image.Type.Sliced;
            Instance = panel.gameObject.AddComponent<KingdomReportUI>();
            Instance.Build(panel.rectTransform);
            return Instance;
        }

        private void Build(RectTransform panel)
        {
            _panel = panel;
            _panel.anchorMin = _panel.anchorMax = _panel.pivot = new Vector2(0.5f, 1f);
            _panel.anchoredPosition = new Vector2(0f, -96f);
            _group = gameObject.AddComponent<CanvasGroup>();

            Image ribbon = CreateImage(_panel, "Ribbon", ParchmentArt.BlueRibbon);
            ParchmentArt.FitRibbon(ribbon, RibbonHeight);
            ribbon.raycastTarget = false;
            Place(ribbon.rectTransform, new Vector2(0f, RibbonHeight * 0.55f), new Vector2(Width + 60f, RibbonHeight));
            _title = CreateText(ribbon.transform, "Title", 27f, MedievalUITheme.HexGold);
            Place(_title.rectTransform, new Vector2(0f, -4f), new Vector2(Width - 60f, RibbonHeight * ParchmentArt.RibbonBand));
            _title.fontStyle = FontStyles.Bold;
            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Hide() => gameObject.SetActive(false);

        public void OnPointerClick(PointerEventData eventData) => Hide();

        public void Show(string title, string note, GameDataManager data, int player, bool closesByItself)
        {
            _title.text = MedievalUITheme.SanitizeAscii(title);
            if (_contents != null) Destroy(_contents.gameObject);
            _contents = (RectTransform)new GameObject("Contents", typeof(RectTransform)).transform;
            _contents.SetParent(_panel, false);
            Place(_contents, Vector2.zero, new Vector2(Width, 0f));

            float y = -RibbonHeight * 0.45f - 10f;
            y = AddLine(note, 19f, MedievalUITheme.HexIvory, y) - 6f;
            y = AddIncome(data.GetDailyIncome(player), y) - 8f;
            bool hasRecruits = false;
            foreach (TownData town in data.worldTowns)
            {
                if (town == null || town.ownerPlayerIndex != player) continue;
                y = AddTown(town, y, ref hasRecruits);
            }
            if (!hasRecruits) y = AddLine("Build dwellings in your town to get recruits every week.", 17f, MedievalUITheme.HexMuted, y);
            _panel.sizeDelta = new Vector2(Width, Padding - y);

            _shownSince = Time.unscaledTime;
            _hideAt = closesByItself ? Time.unscaledTime + WeekMessageSeconds : float.MaxValue;
            _group.alpha = 0f;
            gameObject.SetActive(true);
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            if (now >= _hideAt)
            {
                Hide();
                return;
            }
            _group.alpha = Mathf.Min(Mathf.Clamp01((now - _shownSince) / FadeSeconds), Mathf.Clamp01((_hideAt - now) / FadeSeconds));
        }

        // --- Contents ---

        private float AddLine(string text, float size, string color, float y)
        {
            TextMeshProUGUI line = CreateText(_contents, "Line", size, color);
            line.text = MedievalUITheme.SanitizeAscii(text);
            Place(line.rectTransform, new Vector2(0f, y), new Vector2(Width - Padding * 2f, size * 1.5f));
            return y - size * 1.5f;
        }

        private float AddIncome(ResourceAmounts income, float y)
        {
            var parts = new[]
            {
                (MedievalUITheme.IconGold, income.Gold), (MedievalUITheme.IconWood, income.Wood),
                (MedievalUITheme.IconOre, income.Ore), (MedievalUITheme.IconGems, income.Gems)
            };
            const float step = 118f;
            TextMeshProUGUI label = CreateText(_contents, "Income", 17f, MedievalUITheme.HexMuted);
            label.text = "Each day";
            label.alignment = TextAlignmentOptions.MidlineLeft;
            Place(label.rectTransform, new Vector2(-Width * 0.5f + Padding + 40f, y), new Vector2(80f, 32f));
            for (int i = 0; i < parts.Length; i++)
            {
                float x = -Width * 0.5f + Padding + 120f + i * step;
                Image icon = CreateImage(_contents, "Icon", parts[i].Item1);
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                Place(icon.rectTransform, new Vector2(x, y - 1f), new Vector2(30f, 30f));
                TextMeshProUGUI amount = CreateText(_contents, "Amount", 19f, parts[i].Item2 > 0 ? MedievalUITheme.HexIvory : MedievalUITheme.HexMuted);
                amount.text = $"+{parts[i].Item2:N0}";
                amount.alignment = TextAlignmentOptions.MidlineLeft;
                Place(amount.rectTransform, new Vector2(x + 62f, y), new Vector2(82f, 32f));
            }
            return y - 34f;
        }

        private float AddTown(TownData town, float y, ref bool hasRecruits)
        {
            List<TownBuildingDefinition> dwellings = town.GetGrowingDwellings();
            if (dwellings.Count == 0) return y;
            hasRecruits = true;
            y = AddLine(town.townName, 19f, MedievalUITheme.HexGold, y) - 2f;

            float x = -((dwellings.Count - 1) * (RecruitSize + RecruitGap)) * 0.5f;
            foreach (TownBuildingDefinition dwelling in dwellings)
            {
                Image frame = CreateImage(_contents, "Recruit", null);
                MedievalUITheme.ApplyIronPanel(frame);
                frame.raycastTarget = false;
                Place(frame.rectTransform, new Vector2(x, y), new Vector2(RecruitSize, RecruitSize));
                Image picture = CreateImage(frame.transform, "Picture", MedievalUITheme.GetDwellingCreaturePortrait(town.faction, dwelling.associatedCreatureTier, dwelling.isUpgradedDwelling));
                picture.preserveAspect = true;
                picture.raycastTarget = false;
                Place(picture.rectTransform, new Vector2(0f, -4f), new Vector2(RecruitSize - 8f, RecruitSize - 8f));
                TextMeshProUGUI amount = CreateText(_contents, "Amount", 18f, MedievalUITheme.HexEmerald);
                amount.text = $"<b>+{town.GetEffectiveDwellingGrowth(dwelling)}</b>";
                Place(amount.rectTransform, new Vector2(x, y - RecruitSize - 1f), new Vector2(RecruitSize + RecruitGap, 24f));
                x += RecruitSize + RecruitGap;
            }
            return y - RecruitSize - 32f;
        }

        // --- Parts ---

        /// <summary>
        /// Positions count from the middle of the parent's upper edge.
        /// </summary>
        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static Image CreateImage(Transform parent, string objectName, Sprite sprite)
        {
            var image = new GameObject(objectName, typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.sprite = sprite;
            return image;
        }

        private static TextMeshProUGUI CreateText(Transform parent, string objectName, float size, string color)
        {
            var text = new GameObject(objectName, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.transform.SetParent(parent, false);
            text.fontSize = size;
            text.color = ColorUtility.TryParseHtmlString(color, out Color parsed) ? parsed : Color.white;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            return text;
        }
    }
}
