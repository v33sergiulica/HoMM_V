using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using TMPro;
using HommClone.World;
using HommClone.Artifacts;

namespace HommClone.UI
{
    /// <summary>
    /// HoMM V Weathered-Parchment & Dark-Iron Hero Equipment and Artifact Inventory UI.
    /// Features procedural 64x64 slot silhouettes, rarity-trimmed equipped frames,
    /// Attributes inner well with procedural stat icons, and a scrollable RectMask2D backpack grid.
    /// </summary>
    public class HeroEquipmentUI : MonoBehaviour
    {
        public static HeroEquipmentUI Instance { get; private set; }

        private GameObject _canvasObj;
        private GameObject _panelObj;

        private TextMeshProUGUI _heroTitleText;
        private TextMeshProUGUI _attributesText;
        private TextMeshProUGUI _setBonusText;

        private Image _heroPortraitImg;
        private TextMeshProUGUI _statAtkText;
        private TextMeshProUGUI _statDefText;
        private TextMeshProUGUI _statSpText;
        private TextMeshProUGUI _statKnwText;
        private TextMeshProUGUI _statMoraleText;
        private TextMeshProUGUI _statLuckText;
        private TextMeshProUGUI _statManaText;
        private TextMeshProUGUI _backpackCountText;

        private Transform _paperdollContainer;
        private Transform _backpackContainer;

        private GameObject _tooltipObj;
        private TextMeshProUGUI _tooltipText;

        private HeroData _currentHero;
        private bool _returnToHeroSheet = false;
        private Dictionary<ArtifactSlotType, GameObject> _slotUIObjects = new Dictionary<ArtifactSlotType, GameObject>();

        public bool IsOpen => _canvasObj != null && _canvasObj.activeSelf;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildUI();
            Hide();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!IsOpen || Keyboard.current == null) return;
            if (Keyboard.current.escapeKey.wasPressedThisFrame && !MedievalUITheme.WasEscapeConsumedThisFrame)
            {
                MedievalUITheme.ConsumeEscapeThisFrame();
                Hide();
            }
        }

        public static HeroEquipmentUI GetOrCreateInstance()
        {
            if (Instance == null)
            {
                var existing = FindFirstObjectByType<HeroEquipmentUI>();
                if (existing != null)
                {
                    Instance = existing;
                }
                else
                {
                    GameObject obj = new GameObject("HeroEquipmentUI_Manager");
                    Instance = obj.AddComponent<HeroEquipmentUI>();
                }
            }
            return Instance;
        }

        private void BuildUI()
        {
            if (_canvasObj != null) return;

            _canvasObj = new GameObject("HeroEquipmentCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvasObj.transform.SetParent(transform, false);

            Canvas canvas = _canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 101;
            MedievalUITheme.ConfigureCanvasScaler(_canvasObj.GetComponent<CanvasScaler>());

            // Modal Background Dimmer (click outside to close / return)
            GameObject bgObj = new GameObject("BgDimmer", typeof(RectTransform), typeof(Image), typeof(Button));
            bgObj.transform.SetParent(_canvasObj.transform, false);
            StretchFull(bgObj.GetComponent<RectTransform>());
            bgObj.GetComponent<Image>().color = new Color(0.03f, 0.02f, 0.02f, 0.74f);
            bgObj.GetComponent<Button>().onClick.AddListener(Hide);

            // Centered HoMM V Weathered-Parchment Main Window (1140x740 - safely fits even short Editor viewports)
            _panelObj = new GameObject("EquipmentPanel", typeof(RectTransform), typeof(Image), typeof(Shadow));
            _panelObj.transform.SetParent(_canvasObj.transform, false);
            RectTransform pRect = _panelObj.GetComponent<RectTransform>();
            pRect.anchorMin = new Vector2(0.5f, 0.5f);
            pRect.anchorMax = new Vector2(0.5f, 0.5f);
            pRect.pivot = new Vector2(0.5f, 0.5f);
            pRect.sizeDelta = new Vector2(1140f, 740f);
            pRect.anchoredPosition = Vector2.zero;

            MedievalUITheme.ApplyParchmentPanel(_panelObj.GetComponent<Image>(), rolledScroll: true);
            Shadow sh = _panelObj.GetComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(8f, -10f);

            // 1. HEADER BAR (Dark-Iron strip with Hero Portrait Badge + Title + Wax-Seal Close)
            GameObject headerBar = new GameObject("HeaderBar", typeof(RectTransform), typeof(Image));
            headerBar.transform.SetParent(_panelObj.transform, false);
            RectTransform hbRect = headerBar.GetComponent<RectTransform>();
            hbRect.anchorMin = new Vector2(0f, 1f);
            hbRect.anchorMax = new Vector2(1f, 1f);
            hbRect.pivot = new Vector2(0.5f, 1f);
            hbRect.anchoredPosition = new Vector2(0f, -14f);
            hbRect.sizeDelta = new Vector2(-36f, 54f);
            MedievalUITheme.ApplyIronPanel(headerBar.GetComponent<Image>());

            GameObject portWell = new GameObject("HeroPortraitBadge", typeof(RectTransform), typeof(Image));
            portWell.transform.SetParent(headerBar.transform, false);
            RectTransform pwRect = portWell.GetComponent<RectTransform>();
            pwRect.anchorMin = new Vector2(0f, 0.5f);
            pwRect.anchorMax = new Vector2(0f, 0.5f);
            pwRect.pivot = new Vector2(0f, 0.5f);
            pwRect.anchoredPosition = new Vector2(10f, 0f);
            pwRect.sizeDelta = new Vector2(40f, 40f);
            MedievalUITheme.ApplyInnerWell(portWell.GetComponent<Image>());

            GameObject portObj = new GameObject("PortraitImg", typeof(RectTransform), typeof(Image));
            portObj.transform.SetParent(portWell.transform, false);
            RectTransform piRect = portObj.GetComponent<RectTransform>();
            piRect.anchorMin = Vector2.zero;
            piRect.anchorMax = Vector2.one;
            piRect.offsetMin = new Vector2(3f, 3f);
            piRect.offsetMax = new Vector2(-3f, -3f);
            _heroPortraitImg = portObj.GetComponent<Image>();
            _heroPortraitImg.preserveAspect = true;
            _heroPortraitImg.raycastTarget = false;

            GameObject titleObj = new GameObject("TitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(headerBar.transform, false);
            RectTransform tRect = titleObj.GetComponent<RectTransform>();
            tRect.anchorMin = Vector2.zero;
            tRect.anchorMax = Vector2.one;
            tRect.offsetMin = new Vector2(60f, 0f);
            tRect.offsetMax = new Vector2(-60f, 0f);

            _heroTitleText = titleObj.GetComponent<TextMeshProUGUI>();
            _heroTitleText.fontSize = 20f;
            _heroTitleText.fontStyle = FontStyles.Bold;
            _heroTitleText.color = MedievalUITheme.GoldHighlight;
            _heroTitleText.alignment = TextAlignmentOptions.MidlineLeft;
            _heroTitleText.raycastTarget = false;

            // Crimson Wax-Seal Close Button [X]
            GameObject closeObj = new GameObject("CloseBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            closeObj.transform.SetParent(headerBar.transform, false);
            RectTransform cRect = closeObj.GetComponent<RectTransform>();
            cRect.anchorMin = new Vector2(1f, 0.5f);
            cRect.anchorMax = new Vector2(1f, 0.5f);
            cRect.pivot = new Vector2(1f, 0.5f);
            cRect.anchoredPosition = new Vector2(-10f, 0f);
            cRect.sizeDelta = new Vector2(36f, 36f);

            Button closeBtn = closeObj.GetComponent<Button>();
            MedievalUITheme.ApplyCloseButton(closeBtn);
            closeBtn.onClick.AddListener(Hide);

            // 2. ATTRIBUTES INNER WELL (Top Strip with 7 Procedural Stat Badges + Set Bonus Line)
            GameObject attrBox = new GameObject("AttributesBox", typeof(RectTransform), typeof(Image));
            attrBox.transform.SetParent(_panelObj.transform, false);
            RectTransform aRect = attrBox.GetComponent<RectTransform>();
            aRect.anchorMin = new Vector2(0f, 1f);
            aRect.anchorMax = new Vector2(1f, 1f);
            aRect.pivot = new Vector2(0.5f, 1f);
            aRect.anchoredPosition = new Vector2(0f, -76f);
            aRect.sizeDelta = new Vector2(-36f, 118f);
            MedievalUITheme.ApplyInnerWell(attrBox.GetComponent<Image>());

            GameObject attrHeaderObj = new GameObject("AttributesText", typeof(RectTransform), typeof(TextMeshProUGUI));
            attrHeaderObj.transform.SetParent(attrBox.transform, false);
            RectTransform ahRect = attrHeaderObj.GetComponent<RectTransform>();
            ahRect.anchorMin = new Vector2(0f, 1f);
            ahRect.anchorMax = new Vector2(1f, 1f);
            ahRect.pivot = new Vector2(0.5f, 1f);
            ahRect.anchoredPosition = new Vector2(0f, -6f);
            ahRect.sizeDelta = new Vector2(-24f, 20f);
            _attributesText = attrHeaderObj.GetComponent<TextMeshProUGUI>();
            _attributesText.fontSize = 12.5f;
            _attributesText.color = MedievalUITheme.BronzeBright;
            _attributesText.alignment = TextAlignmentOptions.MidlineLeft;
            _attributesText.raycastTarget = false;

            GameObject statStrip = new GameObject("AttributesStatStrip", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            statStrip.transform.SetParent(attrBox.transform, false);
            RectTransform ssRect = statStrip.GetComponent<RectTransform>();
            ssRect.anchorMin = new Vector2(0f, 0f);
            ssRect.anchorMax = new Vector2(1f, 1f);
            ssRect.offsetMin = new Vector2(12f, 28f);
            ssRect.offsetMax = new Vector2(-12f, -28f);
            HorizontalLayoutGroup ssHlg = statStrip.GetComponent<HorizontalLayoutGroup>();
            ssHlg.spacing = 8f;
            ssHlg.childControlWidth = true;
            ssHlg.childControlHeight = true;
            ssHlg.childForceExpandWidth = true;
            ssHlg.childForceExpandHeight = true;

            _statAtkText    = CreateStatBadge(statStrip.transform, "StatAtk",    MedievalUITheme.IconStatAttack);
            _statDefText    = CreateStatBadge(statStrip.transform, "StatDef",    MedievalUITheme.IconStatDefense);
            _statSpText     = CreateStatBadge(statStrip.transform, "StatSP",     MedievalUITheme.IconStatSpellPower);
            _statKnwText    = CreateStatBadge(statStrip.transform, "StatKnw",    MedievalUITheme.IconStatKnowledge);
            _statMoraleText = CreateStatBadge(statStrip.transform, "StatMorale", MedievalUITheme.IconStatMorale);
            _statLuckText   = CreateStatBadge(statStrip.transform, "StatLuck",   MedievalUITheme.IconStatLuck);
            _statManaText   = CreateStatBadge(statStrip.transform, "StatMana",   MedievalUITheme.IconGems);

            GameObject setObj = new GameObject("SetBonusText", typeof(RectTransform), typeof(TextMeshProUGUI));
            setObj.transform.SetParent(attrBox.transform, false);
            RectTransform sbRect = setObj.GetComponent<RectTransform>();
            sbRect.anchorMin = new Vector2(0f, 0f);
            sbRect.anchorMax = new Vector2(1f, 0f);
            sbRect.pivot = new Vector2(0.5f, 0f);
            sbRect.anchoredPosition = new Vector2(0f, 4f);
            sbRect.sizeDelta = new Vector2(-24f, 22f);
            _setBonusText = setObj.GetComponent<TextMeshProUGUI>();
            _setBonusText.fontSize = 12f;
            _setBonusText.color = MedievalUITheme.IvoryMuted;
            _setBonusText.alignment = TextAlignmentOptions.MidlineLeft;
            _setBonusText.textWrappingMode = TextWrappingModes.NoWrap;
            _setBonusText.overflowMode = TextOverflowModes.Ellipsis;
            _setBonusText.raycastTarget = false;

            // 3. PAPERDOLL EQUIPMENT SLOTS WELL (Middle Section - 10 Framed Cards)
            GameObject pdWell = new GameObject("PaperdollWell", typeof(RectTransform), typeof(Image));
            pdWell.transform.SetParent(_panelObj.transform, false);
            RectTransform pdwRect = pdWell.GetComponent<RectTransform>();
            pdwRect.anchorMin = new Vector2(0f, 1f);
            pdwRect.anchorMax = new Vector2(1f, 1f);
            pdwRect.pivot = new Vector2(0.5f, 1f);
            pdwRect.anchoredPosition = new Vector2(0f, -202f);
            pdwRect.sizeDelta = new Vector2(-36f, 326f);
            MedievalUITheme.ApplyInnerWell(pdWell.GetComponent<Image>());

            GameObject pdHeader = new GameObject("PaperdollHeader", typeof(RectTransform), typeof(TextMeshProUGUI));
            pdHeader.transform.SetParent(pdWell.transform, false);
            RectTransform pdhRect = pdHeader.GetComponent<RectTransform>();
            pdhRect.anchorMin = new Vector2(0f, 1f);
            pdhRect.anchorMax = new Vector2(1f, 1f);
            pdhRect.pivot = new Vector2(0.5f, 1f);
            pdhRect.anchoredPosition = new Vector2(0f, -6f);
            pdhRect.sizeDelta = new Vector2(-24f, 20f);
            var pdhTxt = pdHeader.GetComponent<TextMeshProUGUI>();
            pdhTxt.text = $"<color={MedievalUITheme.HexBronze}><b>EQUIPPED ARTIFACTS</b></color>  <size=11><color={MedievalUITheme.HexMuted}>(Click an equipped slot to unequip to backpack)</color></size>";
            pdhTxt.fontSize = 12.5f;
            pdhTxt.alignment = TextAlignmentOptions.MidlineLeft;
            pdhTxt.raycastTarget = false;

            GameObject pdObj = new GameObject("PaperdollContainer", typeof(RectTransform));
            pdObj.transform.SetParent(pdWell.transform, false);
            RectTransform pdRect = pdObj.GetComponent<RectTransform>();
            pdRect.anchorMin = Vector2.zero;
            pdRect.anchorMax = Vector2.one;
            pdRect.offsetMin = new Vector2(12f, 10f);
            pdRect.offsetMax = new Vector2(-12f, -28f);
            _paperdollContainer = pdObj.transform;

            // 4. HERO BACKPACK SECTION (Bottom Scrollable RectMask2D Grid - Zero Header Clipping)
            GameObject bpBox = new GameObject("BackpackBox", typeof(RectTransform), typeof(Image));
            bpBox.transform.SetParent(_panelObj.transform, false);
            RectTransform bpRect = bpBox.GetComponent<RectTransform>();
            bpRect.anchorMin = new Vector2(0f, 0f);
            bpRect.anchorMax = new Vector2(1f, 0f);
            bpRect.pivot = new Vector2(0.5f, 0f);
            bpRect.anchoredPosition = new Vector2(0f, 14f);
            bpRect.sizeDelta = new Vector2(-36f, 190f);
            MedievalUITheme.ApplyInnerWell(bpBox.GetComponent<Image>());

            GameObject bpHeader = new GameObject("BackpackHeader", typeof(RectTransform), typeof(TextMeshProUGUI));
            bpHeader.transform.SetParent(bpBox.transform, false);
            RectTransform bphRect = bpHeader.GetComponent<RectTransform>();
            bphRect.anchorMin = new Vector2(0f, 1f);
            bphRect.anchorMax = new Vector2(1f, 1f);
            bphRect.pivot = new Vector2(0.5f, 1f);
            bphRect.anchoredPosition = new Vector2(0f, -6f);
            bphRect.sizeDelta = new Vector2(-24f, 22f);
            _backpackCountText = bpHeader.GetComponent<TextMeshProUGUI>();
            _backpackCountText.text = $"<color={MedievalUITheme.HexGold}><b>HERO BACKPACK</b></color>  <size=11><color={MedievalUITheme.HexMuted}>(Click an artifact to equip)</color></size>";
            _backpackCountText.fontSize = 12.5f;
            _backpackCountText.alignment = TextAlignmentOptions.MidlineLeft;
            _backpackCountText.raycastTarget = false;

            // ScrollRect + RectMask2D Viewport
            GameObject bpScrollObj = new GameObject("BackpackScroll", typeof(RectTransform), typeof(ScrollRect));
            bpScrollObj.transform.SetParent(bpBox.transform, false);
            RectTransform bpsRect = bpScrollObj.GetComponent<RectTransform>();
            bpsRect.anchorMin = Vector2.zero;
            bpsRect.anchorMax = Vector2.one;
            bpsRect.offsetMin = new Vector2(10f, 8f);
            bpsRect.offsetMax = new Vector2(-10f, -32f);

            ScrollRect scrollRect = bpScrollObj.GetComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 24f;

            GameObject vpObj = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
            vpObj.transform.SetParent(bpScrollObj.transform, false);
            StretchFull(vpObj.GetComponent<RectTransform>());
            vpObj.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.001f); // Transparent raycast target for scroll wheel
            scrollRect.viewport = vpObj.GetComponent<RectTransform>();

            GameObject bpItemsObj = new GameObject("BackpackItemsContainer", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
            bpItemsObj.transform.SetParent(vpObj.transform, false);
            RectTransform bpiRect = bpItemsObj.GetComponent<RectTransform>();
            bpiRect.anchorMin = new Vector2(0f, 1f);
            bpiRect.anchorMax = new Vector2(1f, 1f);
            bpiRect.pivot = new Vector2(0.5f, 1f);
            bpiRect.anchoredPosition = Vector2.zero;
            bpiRect.sizeDelta = Vector2.zero;

            GridLayoutGroup bpGrid = bpItemsObj.GetComponent<GridLayoutGroup>();
            bpGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            bpGrid.constraintCount = 5;
            bpGrid.cellSize = new Vector2(204f, 66f);
            bpGrid.spacing = new Vector2(10f, 8f);
            bpGrid.padding = new RectOffset(4, 4, 4, 4);
            bpGrid.childAlignment = TextAnchor.UpperLeft;

            ContentSizeFitter csf = bpItemsObj.GetComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scrollRect.content = bpiRect;
            _backpackContainer = bpItemsObj.transform;

            // 5. Floating Dark-Iron Tooltip Overlay
            BuildTooltip();
        }

        private void BuildTooltip()
        {
            _tooltipObj = new GameObject("EquipTooltip", typeof(RectTransform), typeof(Image), typeof(Shadow));
            _tooltipObj.transform.SetParent(_canvasObj.transform, false);
            RectTransform tRect = _tooltipObj.GetComponent<RectTransform>();
            tRect.anchorMin = new Vector2(0.5f, 0.5f);
            tRect.anchorMax = new Vector2(0.5f, 0.5f);
            tRect.pivot = new Vector2(0.5f, 0.5f);
            tRect.sizeDelta = new Vector2(340f, 152f);

            Image tImg = _tooltipObj.GetComponent<Image>();
            MedievalUITheme.ApplyIronPanel(tImg);
            tImg.raycastTarget = false;

            Shadow sh = _tooltipObj.GetComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(4f, -6f);

            GameObject txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(_tooltipObj.transform, false);
            RectTransform txRect = txtObj.GetComponent<RectTransform>();
            txRect.anchorMin = Vector2.zero;
            txRect.anchorMax = Vector2.one;
            txRect.offsetMin = new Vector2(14f, 10f);
            txRect.offsetMax = new Vector2(-14f, -10f);

            _tooltipText = txtObj.GetComponent<TextMeshProUGUI>();
            _tooltipText.fontSize = 12.5f;
            _tooltipText.color = MedievalUITheme.IvoryLight;
            _tooltipText.alignment = TextAlignmentOptions.TopLeft;
            _tooltipText.textWrappingMode = TextWrappingModes.Normal;
            _tooltipText.raycastTarget = false;

            _tooltipObj.SetActive(false);
        }

        public void Show(HeroData hero = null, bool returnToHeroSheet = false)
        {
            if (hero == null)
            {
                var manager = GameDataManager.GetOrCreateInstance();
                hero = manager != null ? manager.GetActiveHero() : null;
            }
            if (hero == null) return;

            _currentHero = hero;
            _returnToHeroSheet = returnToHeroSheet;
            if (_currentHero.equippedArtifacts == null) _currentHero.equippedArtifacts = new List<ArtifactData>();
            if (_currentHero.backpack == null) _currentHero.backpack = new List<ArtifactData>();

            if (_canvasObj == null) BuildUI();
            _canvasObj.SetActive(true);
            HideTooltip();

            RefreshUI();
        }

        public void Hide()
        {
            bool shouldReturn = _returnToHeroSheet;
            _returnToHeroSheet = false;

            HideTooltip();
            if (_canvasObj != null) _canvasObj.SetActive(false);

            if (shouldReturn && _currentHero != null)
            {
                HeroCharacterSheetUI.GetOrCreateInstance().ShowWindow(_currentHero);
            }
        }

        public void RefreshUI()
        {
            if (_currentHero == null) return;
            HideTooltip();

            string safeHero = MedievalUITheme.SanitizeAscii(_currentHero.heroName);
            if (_heroTitleText != null)
            {
                _heroTitleText.text = $"<b>{safeHero}</b>  <size=78%><color={MedievalUITheme.HexMuted}>- Equipment & Artifact Inventory</color></size>";
            }

            if (_heroPortraitImg != null)
            {
                _heroPortraitImg.sprite = MedievalUITheme.GetHeroPortraitOrDefault(_currentHero.heroPortrait, _currentHero.faction);
                _heroPortraitImg.color = Color.white;
            }

            // Attributes Strip
            int totalAtt = _currentHero.GetTotalAttack();
            int totalDef = _currentHero.GetTotalDefense();
            int totalSP = _currentHero.GetTotalSpellPower();
            int totalKnw = _currentHero.GetTotalKnowledge();
            int totalMorale = _currentHero.GetTotalMorale();
            int totalLuck = _currentHero.GetTotalLuck();
            int maxMana = _currentHero.GetMaxMana();

            if (_attributesText != null)
            {
                _attributesText.text = $"<color={MedievalUITheme.HexBronze}><b>HERO ATTRIBUTES</b></color>  <size=11><color={MedievalUITheme.HexMuted}>(Equipped artifact bonuses shown in gold)</color></size>";
            }

            SetStatText(_statAtkText, "Attack", totalAtt, _currentHero.attack);
            SetStatText(_statDefText, "Defense", totalDef, _currentHero.defense);
            SetStatText(_statSpText, "Spell Pwr", totalSP, _currentHero.spellPower);
            SetStatText(_statKnwText, "Knowledge", totalKnw, _currentHero.knowledge);

            string morCol = totalMorale > 0 ? MedievalUITheme.HexEmerald : (totalMorale < 0 ? MedievalUITheme.HexCrimson : MedievalUITheme.HexIvory);
            string lckCol = totalLuck > 0 ? MedievalUITheme.HexGold : (totalLuck < 0 ? MedievalUITheme.HexCrimson : MedievalUITheme.HexIvory);
            if (_statMoraleText != null) _statMoraleText.text = $"<color={MedievalUITheme.HexMuted}>Morale</color>\n<color={morCol}><b>{(totalMorale >= 0 ? "+" : "")}{totalMorale}</b></color>";
            if (_statLuckText != null) _statLuckText.text = $"<color={MedievalUITheme.HexMuted}>Luck</color>\n<color={lckCol}><b>{(totalLuck >= 0 ? "+" : "")}{totalLuck}</b></color>";
            if (_statManaText != null) _statManaText.text = $"<color={MedievalUITheme.HexMuted}>Max Mana</color>\n<color={MedievalUITheme.HexAzure}><b>{maxMana}</b></color>";

            // Set Bonuses Line
            var activeSetBonuses = _currentHero.GetActiveSetBonuses();
            if (_setBonusText != null)
            {
                if (activeSetBonuses != null && activeSetBonuses.Count > 0)
                {
                    List<string> bList = new List<string>();
                    foreach (var b in activeSetBonuses)
                    {
                        bList.Add(MedievalUITheme.SanitizeAscii(b.bonusDescription));
                    }
                    _setBonusText.text = $"<color={MedievalUITheme.HexGold}><b>ACTIVE SET BONUSES:</b></color> <color={MedievalUITheme.HexEmerald}>{string.Join(" | ", bList)}</color>";
                }
                else
                {
                    _setBonusText.text = $"<color={MedievalUITheme.HexMuted}>Active Set Bonuses: None (equip matching relic sets to unlock bonuses)</color>";
                }
            }

            // Clear & Rebuild 10 Paperdoll Slots (3 tidy rows, zero overlap)
            foreach (Transform child in _paperdollContainer) Destroy(child.gameObject);
            _slotUIObjects.Clear();

            const float slotW = 248f;
            const float slotH = 84f;
            const float colStep = 262f;
            const float rowStep = 94f;

            var slotPositions = new List<(ArtifactSlotType slot, string name, Vector2 pos)>
            {
                (ArtifactSlotType.RingLeft,  "Left Ring",  new Vector2(-1.5f * colStep,  rowStep)),
                (ArtifactSlotType.Head,      "Head",       new Vector2(-0.5f * colStep,  rowStep)),
                (ArtifactSlotType.Neck,      "Neck",       new Vector2( 0.5f * colStep,  rowStep)),
                (ArtifactSlotType.Pocket,    "Pocket",     new Vector2( 1.5f * colStep,  rowStep)),

                (ArtifactSlotType.RingRight, "Right Ring", new Vector2(-1.5f * colStep,  0f)),
                (ArtifactSlotType.Body,      "Body Armor", new Vector2(-0.5f * colStep,  0f)),
                (ArtifactSlotType.LeftHand,  "Shield",     new Vector2( 0.5f * colStep,  0f)),
                (ArtifactSlotType.RightHand, "Weapon",     new Vector2( 1.5f * colStep,  0f)),

                (ArtifactSlotType.Cape,      "Cape",       new Vector2(-0.5f * colStep, -rowStep)),
                (ArtifactSlotType.Feet,      "Boots",      new Vector2( 0.5f * colStep, -rowStep))
            };

            foreach (var s in slotPositions)
            {
                ArtifactData equippedItem = _currentHero.GetEquippedInSlot(s.slot);
                GameObject slotObj = new GameObject($"Slot_{s.slot}", typeof(RectTransform), typeof(Image), typeof(Button));
                slotObj.transform.SetParent(_paperdollContainer, false);
                _slotUIObjects[s.slot] = slotObj;

                RectTransform sRect = slotObj.GetComponent<RectTransform>();
                sRect.anchorMin = new Vector2(0.5f, 0.5f);
                sRect.anchorMax = new Vector2(0.5f, 0.5f);
                sRect.pivot = new Vector2(0.5f, 0.5f);
                sRect.sizeDelta = new Vector2(slotW, slotH);
                sRect.anchoredPosition = s.pos;

                Image slotBg = slotObj.GetComponent<Image>();
                Button slotBtn = slotObj.GetComponent<Button>();

                // Icon Well (Left 58x58)
                GameObject iconWell = new GameObject("IconWell", typeof(RectTransform), typeof(Image));
                iconWell.transform.SetParent(slotObj.transform, false);
                RectTransform iwRect = iconWell.GetComponent<RectTransform>();
                iwRect.anchorMin = new Vector2(0f, 0.5f);
                iwRect.anchorMax = new Vector2(0f, 0.5f);
                iwRect.pivot = new Vector2(0f, 0.5f);
                iwRect.anchoredPosition = new Vector2(10f, 0f);
                iwRect.sizeDelta = new Vector2(58f, 58f);
                MedievalUITheme.ApplyInnerWell(iconWell.GetComponent<Image>());

                GameObject iconObj = new GameObject("SlotIcon", typeof(RectTransform), typeof(Image));
                iconObj.transform.SetParent(iconWell.transform, false);
                RectTransform icRect = iconObj.GetComponent<RectTransform>();
                icRect.anchorMin = Vector2.zero;
                icRect.anchorMax = Vector2.one;
                icRect.offsetMin = new Vector2(5f, 5f);
                icRect.offsetMax = new Vector2(-5f, -5f);
                Image icImg = iconObj.GetComponent<Image>();
                icImg.sprite = MedievalUITheme.GetArtifactSlotIcon(s.slot);
                icImg.preserveAspect = true;
                icImg.raycastTarget = false;

                // Label Area (Right)
                GameObject txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                txtObj.transform.SetParent(slotObj.transform, false);
                RectTransform txRect = txtObj.GetComponent<RectTransform>();
                txRect.anchorMin = Vector2.zero;
                txRect.anchorMax = Vector2.one;
                txRect.offsetMin = new Vector2(78f, 6f);
                txRect.offsetMax = new Vector2(-10f, -6f);

                TextMeshProUGUI label = txtObj.GetComponent<TextMeshProUGUI>();
                label.fontSize = 12.5f;
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.textWrappingMode = TextWrappingModes.Normal;
                label.raycastTarget = false;

                if (equippedItem != null)
                {
                    slotBg.type = Image.Type.Sliced;
                    slotBg.sprite = equippedItem.rarity == ArtifactRarity.Relic
                        ? MedievalUITheme.TileFrameBuilt
                        : (equippedItem.rarity == ArtifactRarity.Major ? MedievalUITheme.TileFrameBuildable : MedievalUITheme.DarkIronPanelSprite);
                    slotBg.color = Color.white;

                    Outline rarityTrim = slotObj.AddComponent<Outline>();
                    rarityTrim.effectColor = GetRarityBorderColor(equippedItem.rarity);
                    rarityTrim.effectDistance = new Vector2(2f, -2f);

                    icImg.color = Color.white;

                    string rarityHex = GetRarityHex(equippedItem.rarity);
                    string safeName = MedievalUITheme.SanitizeAscii(equippedItem.name);
                    label.text = $"<color={rarityHex}><b>{safeName}</b></color>\n<size=10.5><color={MedievalUITheme.HexMuted}>{s.name}  |  Unequip</color></size>";

                    ColorBlock cb = slotBtn.colors;
                    cb.normalColor = Color.white;
                    cb.highlightedColor = new Color(1.12f, 1.08f, 0.98f, 1f);
                    cb.pressedColor = new Color(0.86f, 0.82f, 0.75f, 1f);
                    slotBtn.colors = cb;
                    slotBtn.interactable = true;

                    ArtifactData captured = equippedItem;
                    slotBtn.onClick.AddListener(() =>
                    {
                        _currentHero.UnequipArtifact(captured);
                        RefreshUI();
                    });

                    AddTooltipTrigger(slotObj, captured);
                }
                else
                {
                    MedievalUITheme.ApplyIronPanel(slotBg);
                    slotBg.color = new Color(0.68f, 0.64f, 0.58f, 0.72f);
                    icImg.color = new Color(0.55f, 0.50f, 0.42f, 0.55f);

                    label.text = $"<color={MedievalUITheme.HexMuted}><b>{s.name}</b></color>\n<size=10.5><color=#7A7060>(Empty Slot)</color></size>";
                    slotBtn.interactable = false;
                }
            }

            // Rebuild Scrollable Backpack Grid
            foreach (Transform child in _backpackContainer) Destroy(child.gameObject);

            int validCount = 0;
            foreach (var item in _currentHero.backpack)
            {
                if (item != null) validCount++;
            }

            if (_backpackCountText != null)
            {
                _backpackCountText.text = $"<color={MedievalUITheme.HexGold}><b>HERO BACKPACK ({validCount})</b></color>  <size=11><color={MedievalUITheme.HexMuted}>(Click an artifact to equip)</color></size>";
            }

            if (validCount == 0)
            {
                GameObject emptyObj = new GameObject("EmptyBackpackNotice", typeof(RectTransform), typeof(TextMeshProUGUI));
                emptyObj.transform.SetParent(_backpackContainer, false);
                var emptyTxt = emptyObj.GetComponent<TextMeshProUGUI>();
                emptyTxt.text = $"<color={MedievalUITheme.HexMuted}>Backpack is empty.</color>";
                emptyTxt.fontSize = 13f;
                emptyTxt.alignment = TextAlignmentOptions.MidlineLeft;
                emptyTxt.raycastTarget = false;
            }
            else
            {
                foreach (var item in _currentHero.backpack)
                {
                    if (item == null) continue;

                    GameObject itemObj = new GameObject($"BP_{item.id}", typeof(RectTransform), typeof(Image), typeof(Button));
                    itemObj.transform.SetParent(_backpackContainer, false);

                    Image itemBg = itemObj.GetComponent<Image>();
                    MedievalUITheme.ApplyIronPanel(itemBg);

                    Outline trim = itemObj.AddComponent<Outline>();
                    trim.effectColor = GetRarityBorderColor(item.rarity);
                    trim.effectDistance = new Vector2(1.5f, -1.5f);

                    // Left Slot Icon (42x42)
                    GameObject icWell = new GameObject("IconWell", typeof(RectTransform), typeof(Image));
                    icWell.transform.SetParent(itemObj.transform, false);
                    RectTransform iwRt = icWell.GetComponent<RectTransform>();
                    iwRt.anchorMin = new Vector2(0f, 0.5f);
                    iwRt.anchorMax = new Vector2(0f, 0.5f);
                    iwRt.pivot = new Vector2(0f, 0.5f);
                    iwRt.anchoredPosition = new Vector2(8f, 0f);
                    iwRt.sizeDelta = new Vector2(44f, 44f);
                    MedievalUITheme.ApplyInnerWell(icWell.GetComponent<Image>());

                    GameObject icObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                    icObj.transform.SetParent(icWell.transform, false);
                    RectTransform icRt = icObj.GetComponent<RectTransform>();
                    icRt.anchorMin = Vector2.zero;
                    icRt.anchorMax = Vector2.one;
                    icRt.offsetMin = new Vector2(4f, 4f);
                    icRt.offsetMax = new Vector2(-4f, -4f);
                    Image icImg = icObj.GetComponent<Image>();
                    icImg.sprite = MedievalUITheme.GetArtifactSlotIcon(item.slotType);
                    icImg.preserveAspect = true;
                    icImg.raycastTarget = false;

                    // Right Text
                    GameObject txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                    txtObj.transform.SetParent(itemObj.transform, false);
                    RectTransform txRect = txtObj.GetComponent<RectTransform>();
                    txRect.anchorMin = Vector2.zero;
                    txRect.anchorMax = Vector2.one;
                    txRect.offsetMin = new Vector2(58f, 4f);
                    txRect.offsetMax = new Vector2(-8f, -4f);

                    TextMeshProUGUI label = txtObj.GetComponent<TextMeshProUGUI>();
                    label.fontSize = 11.5f;
                    label.alignment = TextAlignmentOptions.MidlineLeft;
                    label.textWrappingMode = TextWrappingModes.Normal;
                    label.raycastTarget = false;

                    string itemColor = GetRarityHex(item.rarity);
                    string safeName = MedievalUITheme.SanitizeAscii(item.name);
                    label.text = $"<color={itemColor}><b>{safeName}</b></color>\n<size=10><color={MedievalUITheme.HexBronze}>{item.slotType} - Equip</color></size>";

                    ArtifactData currentItem = item;
                    Button itemBtn = itemObj.GetComponent<Button>();
                    ColorBlock cb = itemBtn.colors;
                    cb.normalColor = Color.white;
                    cb.highlightedColor = new Color(1.14f, 1.09f, 0.96f, 1f);
                    cb.pressedColor = new Color(0.84f, 0.80f, 0.72f, 1f);
                    itemBtn.colors = cb;
                    itemBtn.onClick.AddListener(() =>
                    {
                        _currentHero.EquipArtifact(currentItem);
                        RefreshUI();
                    });

                    AddTooltipTrigger(itemObj, currentItem);
                }
            }
        }

        private void AddTooltipTrigger(GameObject obj, ArtifactData item)
        {
            EventTrigger trigger = obj.AddComponent<EventTrigger>();

            EventTrigger.Entry enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener((data) => ShowTooltip(item, obj.GetComponent<RectTransform>()));
            trigger.triggers.Add(enter);

            EventTrigger.Entry exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener((data) => HideTooltip());
            trigger.triggers.Add(exit);
        }

        private void ShowTooltip(ArtifactData item, RectTransform anchorRect)
        {
            if (item == null || _tooltipObj == null || _tooltipText == null) return;

            List<string> bonuses = new List<string>();
            if (item.attackBonus != 0) bonuses.Add($"Attack +{item.attackBonus}");
            if (item.defenseBonus != 0) bonuses.Add($"Defense +{item.defenseBonus}");
            if (item.spellPowerBonus != 0) bonuses.Add($"Spell Power +{item.spellPowerBonus}");
            if (item.knowledgeBonus != 0) bonuses.Add($"Knowledge +{item.knowledgeBonus}");
            if (item.moraleBonus != 0) bonuses.Add($"Morale +{item.moraleBonus}");
            if (item.luckBonus != 0) bonuses.Add($"Luck +{item.luckBonus}");
            if (item.movementPointsBonus != 0) bonuses.Add($"Movement +{item.movementPointsBonus} MP");

            string setStatus = "";
            if (!string.IsNullOrEmpty(item.setId))
            {
                var setData = ArtifactCatalog.GetSetById(item.setId);
                if (setData != null)
                {
                    int equippedCount = 0;
                    foreach (var a in _currentHero.equippedArtifacts)
                    {
                        if (a != null && a.setId == item.setId) equippedCount++;
                    }
                    setStatus = $"\n<color={MedievalUITheme.HexGold}><b>Set: {MedievalUITheme.SanitizeAscii(setData.setName)}</b></color> ({equippedCount}/{setData.artifactIds.Count} Equipped)";
                }
            }

            string rarityHex = GetRarityHex(item.rarity);
            string safeName = MedievalUITheme.SanitizeAscii(item.name);
            string safeDesc = MedievalUITheme.SanitizeAscii(item.description);
            string bonusLine = bonuses.Count > 0 ? string.Join(", ", bonuses) : "Special Effect";

            _tooltipText.text =
                $"<color={rarityHex}><b>{safeName}</b></color>  <size=11><color={MedievalUITheme.HexMuted}>[{item.rarity} - {item.slotType}]</color></size>\n" +
                $"<size=11.5><color={MedievalUITheme.HexIvory}>{safeDesc}</color></size>\n" +
                $"<color={MedievalUITheme.HexEmerald}><b>Bonuses:</b> {bonusLine}</color>{setStatus}";

            RectTransform tRect = _tooltipObj.GetComponent<RectTransform>();
            RectTransform canvasRect = _canvasObj.GetComponent<RectTransform>();

            Vector2 localPos = Vector2.zero;
            if (anchorRect != null && canvasRect != null)
            {
                Vector3 worldCenter = anchorRect.TransformPoint(anchorRect.rect.center);
                Vector2 screenPos = RectTransformUtility.WorldToScreenPoint(null, worldCenter);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPos, null, out localPos);
                localPos += new Vector2(0f, 118f);
            }

            // Clamp tooltip strictly within canvas bounds
            if (canvasRect != null)
            {
                float halfW = (canvasRect.rect.width * 0.5f) - (tRect.sizeDelta.x * 0.5f) - 16f;
                float halfH = (canvasRect.rect.height * 0.5f) - (tRect.sizeDelta.y * 0.5f) - 16f;
                localPos.x = Mathf.Clamp(localPos.x, -halfW, halfW);
                localPos.y = Mathf.Clamp(localPos.y, -halfH, halfH);
            }

            tRect.anchoredPosition = localPos;
            _tooltipObj.SetActive(true);
            _tooltipObj.transform.SetAsLastSibling();
        }

        private void HideTooltip()
        {
            if (_tooltipObj != null) _tooltipObj.SetActive(false);
        }

        private static TextMeshProUGUI CreateStatBadge(Transform parent, string name, Sprite iconSprite)
        {
            GameObject cell = new GameObject(name, typeof(RectTransform), typeof(Image));
            cell.transform.SetParent(parent, false);
            MedievalUITheme.ApplyIronPanel(cell.GetComponent<Image>());

            GameObject icObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icObj.transform.SetParent(cell.transform, false);
            RectTransform icRect = icObj.GetComponent<RectTransform>();
            icRect.anchorMin = new Vector2(0f, 0.5f);
            icRect.anchorMax = new Vector2(0f, 0.5f);
            icRect.pivot = new Vector2(0f, 0.5f);
            icRect.anchoredPosition = new Vector2(8f, 0f);
            icRect.sizeDelta = new Vector2(36f, 36f);
            Image icImg = icObj.GetComponent<Image>();
            icImg.sprite = iconSprite;
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;

            GameObject txtObj = new GameObject("Value", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(cell.transform, false);
            RectTransform tRect = txtObj.GetComponent<RectTransform>();
            tRect.anchorMin = Vector2.zero;
            tRect.anchorMax = Vector2.one;
            tRect.offsetMin = new Vector2(50f, 4f);
            tRect.offsetMax = new Vector2(-6f, -4f);

            TextMeshProUGUI txt = txtObj.GetComponent<TextMeshProUGUI>();
            txt.fontSize = 12.5f;
            txt.color = MedievalUITheme.IvoryLight;
            txt.alignment = TextAlignmentOptions.MidlineLeft;
            txt.raycastTarget = false;
            return txt;
        }

        private static void SetStatText(TextMeshProUGUI txt, string label, int total, int baseVal)
        {
            if (txt == null) return;
            string valStr = total != baseVal
                ? $"<color={MedievalUITheme.HexGold}><b>{total}</b></color> <size=10.5><color={MedievalUITheme.HexMuted}>({baseVal})</color></size>"
                : $"<color={MedievalUITheme.HexIvory}><b>{baseVal}</b></color>";
            txt.text = $"<color={MedievalUITheme.HexMuted}>{label}</color>\n{valStr}";
        }

        private static string GetRarityHex(ArtifactRarity rarity)
        {
            switch (rarity)
            {
                case ArtifactRarity.Relic: return MedievalUITheme.HexGold;
                case ArtifactRarity.Major: return MedievalUITheme.HexAzure;
                default:                   return MedievalUITheme.HexIvory;
            }
        }

        private static Color GetRarityBorderColor(ArtifactRarity rarity)
        {
            switch (rarity)
            {
                case ArtifactRarity.Relic: return new Color(0.96f, 0.80f, 0.34f, 0.95f);
                case ArtifactRarity.Major: return new Color(0.42f, 0.76f, 0.98f, 0.92f);
                default:                   return new Color(0.72f, 0.58f, 0.32f, 0.88f);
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
