using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using HommClone.World;

namespace HommClone.UI
{
    /// <summary>
    /// HoMM V Weathered-Parchment & Dark-Iron Treasure Chest Choice Modal.
    /// Presents Gold vs Experience choice cards with procedural medieval emblems.
    /// </summary>
    public class TreasureChestUI : MonoBehaviour
    {
        public static TreasureChestUI Instance { get; private set; }

        private GameObject _panel;
        private TextMeshProUGUI _titleText;
        private TextMeshProUGUI _promptText;
        private Button _goldButton;
        private TextMeshProUGUI _goldButtonText;
        private Button _xpButton;
        private TextMeshProUGUI _xpButtonText;

        private HeroData _targetHero;
        private int _goldAmount;
        private int _xpAmount;
        private Action _onChoiceMade;

        public bool IsOpen => _panel != null && _panel.activeSelf;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildUI();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void BuildUI()
        {
            if (_panel != null) return;

            GameObject canvasObj = new GameObject("TreasureChest_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObj.transform.SetParent(transform, false);

            Canvas canvas = canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 101;
            MedievalUITheme.ConfigureCanvasScaler(canvasObj.GetComponent<CanvasScaler>());

            // Full-screen dim backdrop (_panel preserves SetActive semantics and blocks background clicks)
            _panel = new GameObject("TreasureChestPanel", typeof(RectTransform), typeof(Image));
            _panel.transform.SetParent(canvasObj.transform, false);
            StretchFull(_panel.GetComponent<RectTransform>());
            _panel.GetComponent<Image>().color = new Color(0.03f, 0.02f, 0.02f, 0.72f);

            // Centered HoMM V Weathered-Parchment Dialog Card (660x390)
            GameObject dialogCard = new GameObject("TreasureChestCard", typeof(RectTransform), typeof(Image), typeof(Shadow));
            dialogCard.transform.SetParent(_panel.transform, false);
            RectTransform cardRect = dialogCard.GetComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.pivot = new Vector2(0.5f, 0.5f);
            cardRect.anchoredPosition = Vector2.zero;
            cardRect.sizeDelta = new Vector2(660f, 390f);

            MedievalUITheme.ApplyParchmentPanel(dialogCard.GetComponent<Image>(), rolledScroll: true);
            Shadow sh = dialogCard.GetComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(8f, -10f);

            // 1. Dark-Iron Header Bar with Procedural Treasure Chest Emblem
            GameObject headerBar = new GameObject("HeaderBar", typeof(RectTransform), typeof(Image));
            headerBar.transform.SetParent(dialogCard.transform, false);
            RectTransform hbRect = headerBar.GetComponent<RectTransform>();
            hbRect.anchorMin = new Vector2(0f, 1f);
            hbRect.anchorMax = new Vector2(1f, 1f);
            hbRect.pivot = new Vector2(0.5f, 1f);
            hbRect.anchoredPosition = new Vector2(0f, -16f);
            hbRect.sizeDelta = new Vector2(-36f, 68f);
            MedievalUITheme.ApplyIronPanel(headerBar.GetComponent<Image>());

            GameObject chestWell = new GameObject("ChestEmblemWell", typeof(RectTransform), typeof(Image));
            chestWell.transform.SetParent(headerBar.transform, false);
            RectTransform cwRect = chestWell.GetComponent<RectTransform>();
            cwRect.anchorMin = new Vector2(0f, 0.5f);
            cwRect.anchorMax = new Vector2(0f, 0.5f);
            cwRect.pivot = new Vector2(0f, 0.5f);
            cwRect.anchoredPosition = new Vector2(12f, 0f);
            cwRect.sizeDelta = new Vector2(54f, 54f);
            MedievalUITheme.ApplyInnerWell(chestWell.GetComponent<Image>());

            GameObject chestIconObj = new GameObject("ChestIcon", typeof(RectTransform), typeof(Image));
            chestIconObj.transform.SetParent(chestWell.transform, false);
            RectTransform ciRect = chestIconObj.GetComponent<RectTransform>();
            ciRect.anchorMin = Vector2.zero;
            ciRect.anchorMax = Vector2.one;
            ciRect.offsetMin = new Vector2(4f, 4f);
            ciRect.offsetMax = new Vector2(-4f, -4f);
            Image ciImg = chestIconObj.GetComponent<Image>();
            ciImg.sprite = MedievalUITheme.IconTreasureChest;
            ciImg.preserveAspect = true;
            ciImg.raycastTarget = false;

            GameObject titleObj = new GameObject("TitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(headerBar.transform, false);
            RectTransform titleRect = titleObj.GetComponent<RectTransform>();
            titleRect.anchorMin = Vector2.zero;
            titleRect.anchorMax = Vector2.one;
            titleRect.offsetMin = new Vector2(78f, 4f);
            titleRect.offsetMax = new Vector2(-18f, -4f);

            _titleText = titleObj.GetComponent<TextMeshProUGUI>();
            _titleText.fontSize = 23f;
            _titleText.fontStyle = FontStyles.Bold;
            _titleText.alignment = TextAlignmentOptions.MidlineLeft;
            _titleText.color = MedievalUITheme.GoldHighlight;
            _titleText.text = $"<b>TREASURE CHEST</b>\n<size=12><color={MedievalUITheme.HexMuted}>Ancient Spoils Discovered</color></size>";
            _titleText.raycastTarget = false;

            // 2. Inner Well Prompt Box
            GameObject promptWell = new GameObject("PromptWell", typeof(RectTransform), typeof(Image));
            promptWell.transform.SetParent(dialogCard.transform, false);
            RectTransform pwRect = promptWell.GetComponent<RectTransform>();
            pwRect.anchorMin = new Vector2(0f, 1f);
            pwRect.anchorMax = new Vector2(1f, 1f);
            pwRect.pivot = new Vector2(0.5f, 1f);
            pwRect.anchoredPosition = new Vector2(0f, -94f);
            pwRect.sizeDelta = new Vector2(-36f, 92f);
            MedievalUITheme.ApplyInnerWell(promptWell.GetComponent<Image>());

            GameObject promptObj = new GameObject("PromptText", typeof(RectTransform), typeof(TextMeshProUGUI));
            promptObj.transform.SetParent(promptWell.transform, false);
            RectTransform promptRect = promptObj.GetComponent<RectTransform>();
            promptRect.anchorMin = Vector2.zero;
            promptRect.anchorMax = Vector2.one;
            promptRect.offsetMin = new Vector2(20f, 10f);
            promptRect.offsetMax = new Vector2(-20f, -10f);

            _promptText = promptObj.GetComponent<TextMeshProUGUI>();
            _promptText.fontSize = 15.5f;
            _promptText.alignment = TextAlignmentOptions.Center;
            _promptText.color = MedievalUITheme.IvoryLight;
            _promptText.textWrappingMode = TextWrappingModes.Normal;
            _promptText.text = "Upon opening the chest, you discover ancient riches!\nWill you claim the Gold for your kingdom or distribute it to your troops for Experience?";
            _promptText.raycastTarget = false;

            // 3. Two Matching Dark-Iron/Bronze Choice Cards Side-by-Side
            GameObject choiceRow = new GameObject("ChoiceCardsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            choiceRow.transform.SetParent(dialogCard.transform, false);
            RectTransform crRect = choiceRow.GetComponent<RectTransform>();
            crRect.anchorMin = new Vector2(0f, 0f);
            crRect.anchorMax = new Vector2(1f, 0f);
            crRect.pivot = new Vector2(0.5f, 0f);
            crRect.anchoredPosition = new Vector2(0f, 22f);
            crRect.sizeDelta = new Vector2(-36f, 162f);

            HorizontalLayoutGroup hlg = choiceRow.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 18f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            CreateChoiceCard(
                choiceRow.transform,
                "GoldButton",
                MedievalUITheme.IconGold,
                "2,000 GOLD",
                "Claim for your kingdom treasury",
                MedievalUITheme.GoldHighlight,
                OnGoldChosen,
                out _goldButton,
                out _goldButtonText
            );

            CreateChoiceCard(
                choiceRow.transform,
                "XPButton",
                MedievalUITheme.IconExpStar,
                "1,000 EXP",
                "Distribute to your troops for Experience",
                MedievalUITheme.AzureGlow,
                OnXPChosen,
                out _xpButton,
                out _xpButtonText
            );

            _panel.SetActive(false);
        }

        private static void CreateChoiceCard(
            Transform parent,
            string objName,
            Sprite iconSprite,
            string defaultLabel,
            string subtitle,
            Color accentColor,
            UnityEngine.Events.UnityAction onClick,
            out Button button,
            out TextMeshProUGUI labelText)
        {
            GameObject cardObj = new GameObject(objName, typeof(RectTransform), typeof(Image), typeof(Button));
            cardObj.transform.SetParent(parent, false);

            Image cardImg = cardObj.GetComponent<Image>();
            MedievalUITheme.ApplyIronPanel(cardImg);

            Outline border = cardObj.AddComponent<Outline>();
            border.effectColor = new Color(accentColor.r, accentColor.g, accentColor.b, 0.72f);
            border.effectDistance = new Vector2(2f, -2f);

            button = cardObj.GetComponent<Button>();
            ColorBlock cb = button.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.16f, 1.11f, 0.98f, 1f);
            cb.pressedColor = new Color(0.84f, 0.80f, 0.72f, 1f);
            button.colors = cb;
            button.onClick.AddListener(onClick);

            // Centered Icon Well (Top Half)
            GameObject icWell = new GameObject("IconWell", typeof(RectTransform), typeof(Image));
            icWell.transform.SetParent(cardObj.transform, false);
            RectTransform iwRect = icWell.GetComponent<RectTransform>();
            iwRect.anchorMin = new Vector2(0.5f, 1f);
            iwRect.anchorMax = new Vector2(0.5f, 1f);
            iwRect.pivot = new Vector2(0.5f, 1f);
            iwRect.anchoredPosition = new Vector2(0f, -14f);
            iwRect.sizeDelta = new Vector2(68f, 68f);
            MedievalUITheme.ApplyInnerWell(icWell.GetComponent<Image>());

            GameObject icObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icObj.transform.SetParent(icWell.transform, false);
            RectTransform icRect = icObj.GetComponent<RectTransform>();
            icRect.anchorMin = Vector2.zero;
            icRect.anchorMax = Vector2.one;
            icRect.offsetMin = new Vector2(5f, 5f);
            icRect.offsetMax = new Vector2(-5f, -5f);
            Image icImg = icObj.GetComponent<Image>();
            icImg.sprite = iconSprite;
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;

            // Value Label
            GameObject txtObj = new GameObject("ChoiceText", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(cardObj.transform, false);
            RectTransform txRect = txtObj.GetComponent<RectTransform>();
            txRect.anchorMin = new Vector2(0f, 0f);
            txRect.anchorMax = new Vector2(1f, 0f);
            txRect.pivot = new Vector2(0.5f, 0f);
            txRect.anchoredPosition = new Vector2(0f, 34f);
            txRect.sizeDelta = new Vector2(-16f, 36f);

            labelText = txtObj.GetComponent<TextMeshProUGUI>();
            labelText.fontSize = 20f;
            labelText.fontStyle = FontStyles.Bold;
            labelText.alignment = TextAlignmentOptions.Center;
            labelText.color = MedievalUITheme.IvoryLight;
            labelText.text = defaultLabel;
            labelText.raycastTarget = false;

            // Subtitle
            GameObject subObj = new GameObject("SubtitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
            subObj.transform.SetParent(cardObj.transform, false);
            RectTransform sbRect = subObj.GetComponent<RectTransform>();
            sbRect.anchorMin = new Vector2(0f, 0f);
            sbRect.anchorMax = new Vector2(1f, 0f);
            sbRect.pivot = new Vector2(0.5f, 0f);
            sbRect.anchoredPosition = new Vector2(0f, 10f);
            sbRect.sizeDelta = new Vector2(-16f, 24f);

            TextMeshProUGUI subTxt = subObj.GetComponent<TextMeshProUGUI>();
            subTxt.fontSize = 11.5f;
            subTxt.alignment = TextAlignmentOptions.Center;
            subTxt.color = MedievalUITheme.IvoryMuted;
            subTxt.text = subtitle;
            subTxt.raycastTarget = false;
        }

        public void ShowChestChoice(HeroData hero, int gold, int xp, Action onChoiceMade)
        {
            if (_panel == null) BuildUI();

            _targetHero = hero;
            _goldAmount = gold;
            _xpAmount = xp;
            _onChoiceMade = onChoiceMade;

            _goldButtonText.text = $"<color={MedievalUITheme.HexGold}>+{gold:N0} GOLD</color>";
            _xpButtonText.text = $"<color={MedievalUITheme.HexAzure}>+{xp:N0} EXP</color>";

            _panel.SetActive(true);
        }

        private void OnGoldChosen()
        {
            var dataManager = GameDataManager.GetOrCreateInstance();
            if (dataManager != null)
            {
                var res = dataManager.GetActiveResources();
                if (res != null)
                {
                    res.gold += _goldAmount;
                    Debug.Log($"[TreasureChestUI] Added +{_goldAmount} Gold to Player {dataManager.activePlayerIndex} Resources! Total Gold: {res.gold}");
                }
            }

            WorldNotificationUI.ShowNotification(
                "TREASURE CLAIMED",
                $"Acquired <b>+{_goldAmount:N0} Gold</b>!",
                accentColor: MedievalUITheme.GoldHighlight
            );

            ResourceBarUI.GetOrCreateInstance().UpdateUI();

            _panel.SetActive(false);
            _onChoiceMade?.Invoke();
        }

        private void OnXPChosen()
        {
            if (_targetHero != null)
            {
                bool leveledUp = _targetHero.GainXP(_xpAmount, out LevelUpInfo lvlInfo);
                Debug.Log($"[TreasureChestUI] Hero {_targetHero.heroName} gained +{_xpAmount} XP! Current XP: {_targetHero.currentXP}/{_targetHero.xpToNextLevel}");

                WorldNotificationUI.ShowNotification(
                    "EXPERIENCE GAINED",
                    $"<b>{MedievalUITheme.SanitizeAscii(_targetHero.heroName)}</b> gained <b>+{_xpAmount:N0} XP</b>!",
                    accentColor: MedievalUITheme.AzureGlow
                );

                _panel.SetActive(false);

                if (leveledUp)
                {
                    var levelUpUI = HeroLevelUpUI.Instance;
                    if (levelUpUI == null)
                    {
                        GameObject uiObj = new GameObject("HeroLevelUpUI");
                        levelUpUI = uiObj.AddComponent<HeroLevelUpUI>();
                    }
                    levelUpUI.ShowLevelUp(_targetHero, lvlInfo, onClose: () =>
                    {
                        _onChoiceMade?.Invoke();
                    });
                }
                else
                {
                    _onChoiceMade?.Invoke();
                }
            }
            else
            {
                _panel.SetActive(false);
                _onChoiceMade?.Invoke();
            }
        }

        private static void StretchFull(RectTransform rect)
        {
            if (rect == null) return;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
