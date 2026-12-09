using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using HommClone.Creatures;
using HommClone.World;
using HommClone.UI;

namespace HommClone.Towns.UI
{
    /// <summary>
    /// Left-Half Full-Height HoMM V "Hire Creatures" Parchment Scroll (47% screen width, matching ref_homm5_town_recruit.jpg).
    /// Displays all 7 creature tiers stacked vertically with Base (Left) & Upgraded (Right) pairs,
    /// deterministic null-safe upgraded creature fallback, compact pinned Recruit Footer, and floating hover/right-click stat tooltip.
    /// </summary>
    public class TownRecruitmentUI : MonoBehaviour
    {
        public static TownRecruitmentUI Instance { get; private set; }
        public bool IsOpen => _modalObj != null && _modalObj.activeSelf;

        private GameObject _modalObj;
        private TextMeshProUGUI _subtitleText;
        private RectTransform _wellViewportRect;
        private Transform _dwellingListContainer;

        // Compact Pinned Recruit Footer inside the Left Scroll
        private GameObject _footerPurchaseGroup;
        private GameObject _footerEmptyGroup;
        private Image _footerPortraitImg;
        private TextMeshProUGUI _footerNameText;
        private TextMeshProUGUI _footerQtyText;
        private Button _btnDec;
        private Button _btnInc;
        private Button _btnMax;
        private Button _btnRecruit;
        private TextMeshProUGUI _btnRecruitLabel;

        // Sleek Floating Dark-Iron Stat & Ability Tooltip (opens beside left scroll on right-click or [?] hover)
        private GameObject _statTooltipObj;
        private RectTransform _statTooltipRect;
        private Image _statTooltipPortrait;
        private TextMeshProUGUI _statTooltipTitle;
        private TextMeshProUGUI _statTooltipBody;

        private TownData _currentTown;
        private HeroData _visitingHero;
        private readonly List<GameObject> _spawnedRowObjects = new List<GameObject>();
        private Vector2 _lastWellSize = Vector2.zero;

        // Current selected card state
        private int _selectedTier = -1;
        private bool _selectedIsUpgraded = false;
        private TownBuildingDefinition _selectedDwelling;
        private CreatureData _selectedCreature;
        private int _selectedCostPerUnit = 0;
        private int _selectedAvailablePool = 0;
        private int _selectedQuantity = 0;

        public static TownRecruitmentUI GetOrCreateInstance(Transform parentCanvas = null)
        {
            if (Instance == null)
            {
                var existing = FindFirstObjectByType<TownRecruitmentUI>();
                if (existing != null)
                {
                    Instance = existing;
                }
                else
                {
                    GameObject obj = new GameObject("TownRecruitmentUI", typeof(RectTransform));
                    if (parentCanvas != null) obj.transform.SetParent(parentCanvas, false);
                    RectTransform rt = obj.GetComponent<RectTransform>();
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                    Instance = obj.AddComponent<TownRecruitmentUI>();
                }
            }
            return Instance;
        }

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

        private void Update()
        {
            if (!IsOpen || _wellViewportRect == null || _currentTown == null) return;
            Vector2 curSize = _wellViewportRect.rect.size;
            if (curSize.x > 10f && curSize.y > 10f && (Mathf.Abs(curSize.x - _lastWellSize.x) > 2f || Mathf.Abs(curSize.y - _lastWellSize.y) > 2f))
            {
                RefreshList();
            }
        }

        private void BuildUI()
        {
            if (_modalObj != null) return;

            Canvas parentCanvas = GetComponentInParent<Canvas>();
            if (parentCanvas != null)
            {
                var scaler = parentCanvas.GetComponent<CanvasScaler>();
                if (scaler != null) MedievalUITheme.ConfigureCanvasScaler(scaler);
            }

            RectTransform selfRect = GetComponent<RectTransform>() ?? gameObject.AddComponent<RectTransform>();
            selfRect.anchorMin = Vector2.zero;
            selfRect.anchorMax = Vector2.one;
            selfRect.offsetMin = Vector2.zero;
            selfRect.offsetMax = Vector2.zero;

            _modalObj = new GameObject("RecruitmentContainer", typeof(RectTransform));
            _modalObj.transform.SetParent(transform, false);
            RectTransform mRect = _modalObj.GetComponent<RectTransform>();
            mRect.anchorMin = Vector2.zero;
            mRect.anchorMax = Vector2.one;
            mRect.offsetMin = Vector2.zero;
            mRect.offsetMax = Vector2.zero;

            // Strict Left-Half Full-Height Weathered Parchment Scroll (47% width, bottom edge to top header bar)
            // Leaves entire right 53% of screen completely open.
            GameObject panelObj = new GameObject("RecruitmentParchmentPanel", typeof(RectTransform), typeof(Image), typeof(Shadow));
            panelObj.transform.SetParent(_modalObj.transform, false);
            RectTransform pRect = panelObj.GetComponent<RectTransform>();
            pRect.anchorMin = new Vector2(0f, 0f);
            pRect.anchorMax = new Vector2(0.47f, 1f);
            pRect.pivot = new Vector2(0f, 0.5f);
            pRect.offsetMin = new Vector2(16f, 10f);
            pRect.offsetMax = new Vector2(0f, -60f);

            MedievalUITheme.ApplyParchmentPanel(panelObj.GetComponent<Image>(), rolledScroll: true);

            Shadow pShadow = panelObj.GetComponent<Shadow>();
            pShadow.effectColor = new Color(0f, 0f, 0f, 0.78f);
            pShadow.effectDistance = new Vector2(6f, -8f);

            // 1. Header Strip (50px tall)
            GameObject headerObj = new GameObject("HeaderStrip", typeof(RectTransform));
            headerObj.transform.SetParent(panelObj.transform, false);
            RectTransform hRect = headerObj.GetComponent<RectTransform>();
            hRect.anchorMin = new Vector2(0f, 1f);
            hRect.anchorMax = new Vector2(1f, 1f);
            hRect.pivot = new Vector2(0.5f, 1f);
            hRect.sizeDelta = new Vector2(0f, 50f);
            hRect.anchoredPosition = new Vector2(0f, -8f);

            GameObject titleObj = new GameObject("TitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(headerObj.transform, false);
            RectTransform tRect = titleObj.GetComponent<RectTransform>();
            tRect.anchorMin = new Vector2(0f, 0.42f);
            tRect.anchorMax = new Vector2(1f, 1f);
            tRect.offsetMin = new Vector2(22f, 0f);
            tRect.offsetMax = new Vector2(-64f, 0f);

            TextMeshProUGUI titleTxt = titleObj.GetComponent<TextMeshProUGUI>();
            titleTxt.text = "<b>Hire Creatures</b>";
            titleTxt.fontSize = 20.5f;
            titleTxt.color = MedievalUITheme.InkDark;
            titleTxt.alignment = TextAlignmentOptions.MidlineLeft;
            titleTxt.raycastTarget = false;

            GameObject subObj = new GameObject("SubtitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
            subObj.transform.SetParent(headerObj.transform, false);
            RectTransform subRect = subObj.GetComponent<RectTransform>();
            subRect.anchorMin = new Vector2(0f, 0f);
            subRect.anchorMax = new Vector2(1f, 0.44f);
            subRect.offsetMin = new Vector2(22f, 0f);
            subRect.offsetMax = new Vector2(-64f, 0f);

            _subtitleText = subObj.GetComponent<TextMeshProUGUI>();
            _subtitleText.text = "Base (Left) & Upgraded (Right)  |  Right-click or hover [?] for stats";
            _subtitleText.fontSize = 11.5f;
            _subtitleText.color = MedievalUITheme.InkMuted;
            _subtitleText.alignment = TextAlignmentOptions.MidlineLeft;
            _subtitleText.raycastTarget = false;

            // Crimson Wax-Seal Close Button
            GameObject closeBtnObj = new GameObject("CloseBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            closeBtnObj.transform.SetParent(headerObj.transform, false);
            RectTransform cRect = closeBtnObj.GetComponent<RectTransform>();
            cRect.anchorMin = new Vector2(1f, 0.5f);
            cRect.anchorMax = new Vector2(1f, 0.5f);
            cRect.pivot = new Vector2(1f, 0.5f);
            cRect.sizeDelta = new Vector2(34f, 34f);
            cRect.anchoredPosition = new Vector2(-18f, 0f);

            Button closeBtn = closeBtnObj.GetComponent<Button>();
            MedievalUITheme.ApplyCloseButton(closeBtn);
            closeBtn.onClick.AddListener(Hide);

            // 2. Recessed Dark Inner Well for 7 Stacked Tier Rows (RectMask2D + ScrollRect safety)
            GameObject scrollObj = new GameObject("BarracksScrollWell", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollObj.transform.SetParent(panelObj.transform, false);
            RectTransform sRect = scrollObj.GetComponent<RectTransform>();
            sRect.anchorMin = Vector2.zero;
            sRect.anchorMax = Vector2.one;
            sRect.offsetMin = new Vector2(18f, 126f);
            sRect.offsetMax = new Vector2(-18f, -60f);

            MedievalUITheme.ApplyInnerWell(scrollObj.GetComponent<Image>());

            ScrollRect scrollRect = scrollObj.GetComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 28f;

            GameObject viewportObj = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewportObj.transform.SetParent(scrollObj.transform, false);
            _wellViewportRect = viewportObj.GetComponent<RectTransform>();
            _wellViewportRect.anchorMin = Vector2.zero;
            _wellViewportRect.anchorMax = Vector2.one;
            _wellViewportRect.offsetMin = new Vector2(6f, 6f);
            _wellViewportRect.offsetMax = new Vector2(-6f, -6f);
            scrollRect.viewport = _wellViewportRect;

            GameObject contentObj = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentObj.transform.SetParent(viewportObj.transform, false);
            _dwellingListContainer = contentObj.transform;

            RectTransform ctContentRect = contentObj.GetComponent<RectTransform>();
            ctContentRect.anchorMin = new Vector2(0f, 1f);
            ctContentRect.anchorMax = new Vector2(1f, 1f);
            ctContentRect.pivot = new Vector2(0.5f, 1f);
            ctContentRect.anchoredPosition = Vector2.zero;
            ctContentRect.sizeDelta = Vector2.zero;

            var layout = contentObj.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 6f;
            layout.padding = new RectOffset(2, 2, 2, 2);
            layout.childControlHeight = false;
            layout.childControlWidth = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var fitter = contentObj.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scrollRect.content = ctContentRect;

            // 3. Compact Pinned Recruit Footer inside Left Scroll (height 102px)
            BuildPinnedRecruitFooter(panelObj.transform);

            // 4. Floating Dark-Iron Stat & Ability Tooltip (opens neatly beside the left scroll)
            BuildFloatingStatTooltip();
        }

        private void BuildPinnedRecruitFooter(Transform parent)
        {
            GameObject footerObj = new GameObject("RecruitFooter", typeof(RectTransform), typeof(Image));
            footerObj.transform.SetParent(parent, false);
            RectTransform fRect = footerObj.GetComponent<RectTransform>();
            fRect.anchorMin = new Vector2(0f, 0f);
            fRect.anchorMax = new Vector2(1f, 0f);
            fRect.pivot = new Vector2(0.5f, 0f);
            fRect.offsetMin = new Vector2(18f, 16f);
            fRect.offsetMax = new Vector2(-18f, 118f);

            MedievalUITheme.ApplyIronPanel(footerObj.GetComponent<Image>());

            // A. Active Purchase Controls Group
            _footerPurchaseGroup = new GameObject("PurchaseGroup", typeof(RectTransform));
            _footerPurchaseGroup.transform.SetParent(footerObj.transform, false);
            StretchFull(_footerPurchaseGroup.GetComponent<RectTransform>());

            GameObject portBox = new GameObject("SelPortraitBox", typeof(RectTransform), typeof(Image));
            portBox.transform.SetParent(_footerPurchaseGroup.transform, false);
            RectTransform pbRect = portBox.GetComponent<RectTransform>();
            pbRect.anchorMin = new Vector2(0f, 0.5f);
            pbRect.anchorMax = new Vector2(0f, 0.5f);
            pbRect.pivot = new Vector2(0f, 0.5f);
            pbRect.anchoredPosition = new Vector2(12f, 0f);
            pbRect.sizeDelta = new Vector2(68f, 68f);
            MedievalUITheme.ApplyInnerWell(portBox.GetComponent<Image>());

            GameObject portImgObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            portImgObj.transform.SetParent(portBox.transform, false);
            RectTransform piRect = portImgObj.GetComponent<RectTransform>();
            piRect.anchorMin = Vector2.zero;
            piRect.anchorMax = Vector2.one;
            piRect.offsetMin = new Vector2(4f, 4f);
            piRect.offsetMax = new Vector2(-4f, -4f);
            _footerPortraitImg = portImgObj.GetComponent<Image>();
            _footerPortraitImg.preserveAspect = true;
            _footerPortraitImg.raycastTarget = false;

            GameObject nameObj = new GameObject("SelNameText", typeof(RectTransform), typeof(TextMeshProUGUI));
            nameObj.transform.SetParent(_footerPurchaseGroup.transform, false);
            RectTransform nRect = nameObj.GetComponent<RectTransform>();
            nRect.anchorMin = new Vector2(0f, 0f);
            nRect.anchorMax = new Vector2(0.52f, 1f);
            nRect.offsetMin = new Vector2(90f, 8f);
            nRect.offsetMax = new Vector2(-6f, -8f);
            _footerNameText = nameObj.GetComponent<TextMeshProUGUI>();
            _footerNameText.fontSize = 14f;
            _footerNameText.color = MedievalUITheme.IvoryLight;
            _footerNameText.alignment = TextAlignmentOptions.MidlineLeft;
            _footerNameText.raycastTarget = false;

            // Stepper Controls on Right: [-] [Qty / TotalGold] [+] [Max] [Recruit]
            GameObject qtyBox = new GameObject("QtyReadout", typeof(RectTransform), typeof(Image));
            qtyBox.transform.SetParent(_footerPurchaseGroup.transform, false);
            RectTransform qbRect = qtyBox.GetComponent<RectTransform>();
            qbRect.anchorMin = new Vector2(1f, 0.5f);
            qbRect.anchorMax = new Vector2(1f, 0.5f);
            qbRect.pivot = new Vector2(1f, 0.5f);
            qbRect.anchoredPosition = new Vector2(-232f, 0f);
            qbRect.sizeDelta = new Vector2(96f, 52f);
            MedievalUITheme.ApplyInnerWell(qtyBox.GetComponent<Image>());

            GameObject qtyTxtObj = new GameObject("QtyText", typeof(RectTransform), typeof(TextMeshProUGUI));
            qtyTxtObj.transform.SetParent(qtyBox.transform, false);
            StretchFull(qtyTxtObj.GetComponent<RectTransform>());
            _footerQtyText = qtyTxtObj.GetComponent<TextMeshProUGUI>();
            _footerQtyText.fontSize = 13f;
            _footerQtyText.alignment = TextAlignmentOptions.Center;
            _footerQtyText.raycastTarget = false;

            _btnDec = CreateFooterButton(_footerPurchaseGroup.transform, "-", new Vector2(-334f, 0f), new Vector2(36f, 44f), () => AdjustSelectedQty(-1));
            _btnInc = CreateFooterButton(_footerPurchaseGroup.transform, "+", new Vector2(-190f, 0f), new Vector2(36f, 44f), () => AdjustSelectedQty(1));
            _btnMax = CreateFooterButton(_footerPurchaseGroup.transform, "Max", new Vector2(-132f, 0f), new Vector2(52f, 44f), SetSelectedQtyMax);
            _btnRecruit = CreateFooterButton(_footerPurchaseGroup.transform, "Recruit", new Vector2(-14f, 0f), new Vector2(112f, 48f), ExecuteSelectedRecruitment, primary: true);
            _btnRecruitLabel = _btnRecruit.GetComponentInChildren<TextMeshProUGUI>(true);

            // B. Empty State Group (when 0 dwellings are constructed)
            _footerEmptyGroup = new GameObject("EmptyFooterGroup", typeof(RectTransform));
            _footerEmptyGroup.transform.SetParent(footerObj.transform, false);
            StretchFull(_footerEmptyGroup.GetComponent<RectTransform>());

            GameObject emptyTxtObj = new GameObject("EmptyNotice", typeof(RectTransform), typeof(TextMeshProUGUI));
            emptyTxtObj.transform.SetParent(_footerEmptyGroup.transform, false);
            RectTransform etRect = emptyTxtObj.GetComponent<RectTransform>();
            etRect.anchorMin = new Vector2(0f, 0f);
            etRect.anchorMax = new Vector2(0.66f, 1f);
            etRect.offsetMin = new Vector2(18f, 8f);
            etRect.offsetMax = new Vector2(-8f, -8f);
            var etTxt = emptyTxtObj.GetComponent<TextMeshProUGUI>();
            etTxt.text = $"<color={MedievalUITheme.HexGold}><b>No Creature Dwellings Built Yet</b></color>\n<size=12><color={MedievalUITheme.HexMuted}>Construct a Fort and dwellings in the Building Tree to unlock recruitment.</color></size>";
            etTxt.fontSize = 14.5f;
            etTxt.alignment = TextAlignmentOptions.MidlineLeft;
            etTxt.raycastTarget = false;

            Button openTreeBtn = CreateFooterButton(_footerEmptyGroup.transform, "Open Building Tree", new Vector2(-16f, 0f), new Vector2(216f, 46f), () =>
            {
                TownData town = _currentTown;
                Hide();
                if (TownScreenUI.Instance != null) TownScreenUI.Instance.ShowBuildingTree();
                else if (TownBuildingTreeUI.Instance != null && town != null) TownBuildingTreeUI.Instance.Show(town);
            }, primary: true);
            MedievalUITheme.AttachButtonLeftIcon(openTreeBtn, MedievalUITheme.IconBuild, 20f, 12f);

            _footerEmptyGroup.SetActive(false);
        }

        private Button CreateFooterButton(Transform parent, string label, Vector2 rightPos, Vector2 size, System.Action onClick, bool primary = false)
        {
            GameObject btnObj = new GameObject($"Btn_{label.Replace(" ", "")}", typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);
            RectTransform bRect = btnObj.GetComponent<RectTransform>();
            bRect.anchorMin = new Vector2(1f, 0.5f);
            bRect.anchorMax = new Vector2(1f, 0.5f);
            bRect.pivot = new Vector2(1f, 0.5f);
            bRect.anchoredPosition = rightPos;
            bRect.sizeDelta = size;

            GameObject txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(btnObj.transform, false);
            StretchFull(txtObj.GetComponent<RectTransform>());
            var txt = txtObj.GetComponent<TextMeshProUGUI>();
            txt.text = $"<b>{label}</b>";
            txt.fontSize = 13.5f;
            txt.alignment = TextAlignmentOptions.Center;
            txt.raycastTarget = false;

            Button btn = btnObj.GetComponent<Button>();
            MedievalUITheme.ApplyIronButton(btn, txt, primaryAccent: primary);
            btn.onClick.AddListener(() => onClick?.Invoke());
            return btn;
        }

        private void BuildFloatingStatTooltip()
        {
            _statTooltipObj = new GameObject("CreatureFloatingTooltip", typeof(RectTransform), typeof(Image), typeof(Shadow));
            _statTooltipObj.transform.SetParent(_modalObj.transform, false);
            _statTooltipRect = _statTooltipObj.GetComponent<RectTransform>();
            _statTooltipRect.anchorMin = new Vector2(0.47f, 0.5f);
            _statTooltipRect.anchorMax = new Vector2(0.47f, 0.5f);
            _statTooltipRect.pivot = new Vector2(0f, 0.5f);
            _statTooltipRect.anchoredPosition = new Vector2(14f, 0f);
            _statTooltipRect.sizeDelta = new Vector2(320f, 260f);

            Image bg = _statTooltipObj.GetComponent<Image>();
            MedievalUITheme.ApplyIronPanel(bg);
            bg.raycastTarget = false;

            Shadow sh = _statTooltipObj.GetComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(4f, -6f);

            GameObject portBox = new GameObject("PortraitBox", typeof(RectTransform), typeof(Image));
            portBox.transform.SetParent(_statTooltipObj.transform, false);
            RectTransform pbRect = portBox.GetComponent<RectTransform>();
            pbRect.anchorMin = new Vector2(0f, 1f);
            pbRect.anchorMax = new Vector2(0f, 1f);
            pbRect.pivot = new Vector2(0f, 1f);
            pbRect.anchoredPosition = new Vector2(14f, -14f);
            pbRect.sizeDelta = new Vector2(60f, 60f);
            MedievalUITheme.ApplyInnerWell(portBox.GetComponent<Image>());

            GameObject portImg = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
            portImg.transform.SetParent(portBox.transform, false);
            RectTransform piRect = portImg.GetComponent<RectTransform>();
            piRect.anchorMin = Vector2.zero;
            piRect.anchorMax = Vector2.one;
            piRect.offsetMin = new Vector2(4f, 4f);
            piRect.offsetMax = new Vector2(-4f, -4f);
            _statTooltipPortrait = portImg.GetComponent<Image>();
            _statTooltipPortrait.preserveAspect = true;
            _statTooltipPortrait.raycastTarget = false;

            GameObject titleObj = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(_statTooltipObj.transform, false);
            RectTransform tRect = titleObj.GetComponent<RectTransform>();
            tRect.anchorMin = new Vector2(0f, 1f);
            tRect.anchorMax = new Vector2(1f, 1f);
            tRect.pivot = new Vector2(0f, 1f);
            tRect.offsetMin = new Vector2(84f, -74f);
            tRect.offsetMax = new Vector2(-14f, -14f);
            _statTooltipTitle = titleObj.GetComponent<TextMeshProUGUI>();
            _statTooltipTitle.fontSize = 15.5f;
            _statTooltipTitle.color = MedievalUITheme.GoldHighlight;
            _statTooltipTitle.alignment = TextAlignmentOptions.MidlineLeft;
            _statTooltipTitle.raycastTarget = false;

            GameObject bodyWell = new GameObject("StatsWell", typeof(RectTransform), typeof(Image));
            bodyWell.transform.SetParent(_statTooltipObj.transform, false);
            RectTransform bwRect = bodyWell.GetComponent<RectTransform>();
            bwRect.anchorMin = Vector2.zero;
            bwRect.anchorMax = Vector2.one;
            bwRect.offsetMin = new Vector2(14f, 14f);
            bwRect.offsetMax = new Vector2(-14f, -84f);
            MedievalUITheme.ApplyInnerWell(bodyWell.GetComponent<Image>());

            GameObject bodyObj = new GameObject("Body", typeof(RectTransform), typeof(TextMeshProUGUI));
            bodyObj.transform.SetParent(bodyWell.transform, false);
            RectTransform bRect = bodyObj.GetComponent<RectTransform>();
            bRect.anchorMin = Vector2.zero;
            bRect.anchorMax = Vector2.one;
            bRect.offsetMin = new Vector2(12f, 8f);
            bRect.offsetMax = new Vector2(-12f, -8f);
            _statTooltipBody = bodyObj.GetComponent<TextMeshProUGUI>();
            _statTooltipBody.fontSize = 12.5f;
            _statTooltipBody.lineSpacing = 3.5f;
            _statTooltipBody.color = MedievalUITheme.IvoryLight;
            _statTooltipBody.alignment = TextAlignmentOptions.TopLeft;
            _statTooltipBody.textWrappingMode = TextWrappingModes.Normal;
            _statTooltipBody.raycastTarget = false;

            _statTooltipObj.SetActive(false);
        }

        private void ShowFloatingStatTooltip(RectTransform sourceCard, CreatureData creature, TownBuildingDefinition dwelling, int tier, bool isUpgraded, int costPerUnit, int availablePool)
        {
            if (_statTooltipObj == null) return;

            Faction faction = creature != null ? creature.FactionType : (_currentTown != null ? _currentTown.faction : Faction.Haven);
            if (_statTooltipPortrait != null)
            {
                _statTooltipPortrait.sprite = MedievalUITheme.GetCreaturePlaceholderIcon(faction, tier, isUpgraded);
            }

            string cName = MedievalUITheme.SanitizeAscii(creature != null ? creature.CreatureName : $"Tier {tier}{(isUpgraded ? " Upgraded" : "")}");
            _statTooltipTitle.text = $"<b>{cName}</b>\n<size=11.5><color={MedievalUITheme.HexMuted}>{faction} - Tier {tier}{(isUpgraded ? " Upgraded" : " Base")}</color></size>";

            if (creature != null)
            {
                string abText = (creature.Abilities != null && creature.Abilities.Count > 0)
                    ? string.Join(", ", creature.Abilities.ConvertAll(a => a != null ? MedievalUITheme.SanitizeAscii(a.AbilityName) : ""))
                    : "None";

                _statTooltipBody.text =
                    $"<color={MedievalUITheme.HexBronze}>Attack:</color> <b>{creature.Attack}</b>     <color={MedievalUITheme.HexBronze}>Defense:</color> <b>{creature.Defense}</b>\n" +
                    $"<color={MedievalUITheme.HexBronze}>Damage:</color> <b>{creature.MinDamage}-{creature.MaxDamage}</b>   <color={MedievalUITheme.HexBronze}>Max HP:</color> <b>{creature.MaxHealth}</b>\n" +
                    $"<color={MedievalUITheme.HexBronze}>Speed:</color> <b>{creature.Speed}</b>       <color={MedievalUITheme.HexBronze}>Initiative:</color> <b>{creature.Initiative}</b>\n" +
                    $"<color={MedievalUITheme.HexBronze}>Cost:</color> <color={MedievalUITheme.HexGold}><b>{costPerUnit:N0}g</b></color>   <color={MedievalUITheme.HexBronze}>Pool:</color> <color={MedievalUITheme.HexEmerald}><b>{availablePool}</b> (+{(dwelling != null ? dwelling.baseWeeklyGrowth : 0)}/wk)</color>\n\n" +
                    $"<color={MedievalUITheme.HexGold}><b>Abilities:</b></color> <color={MedievalUITheme.HexAzure}>{abText}</color>";
            }
            else
            {
                _statTooltipBody.text =
                    $"<color={MedievalUITheme.HexBronze}>Tier:</color> <b>{tier}</b>\n" +
                    $"<color={MedievalUITheme.HexBronze}>Cost:</color> <color={MedievalUITheme.HexGold}><b>{costPerUnit:N0} Gold</b></color>\n" +
                    $"<color={MedievalUITheme.HexBronze}>Pool:</color> <color={MedievalUITheme.HexEmerald}><b>{availablePool}</b> (+{(dwelling != null ? dwelling.baseWeeklyGrowth : 0)}/wk)</color>";
            }

            _statTooltipObj.SetActive(true);
            _statTooltipObj.transform.SetAsLastSibling();

            // Align vertically with hovered card and clamp safely within screen height
            if (sourceCard != null)
            {
                RectTransform modalRect = _modalObj.GetComponent<RectTransform>();
                Vector3 localPos = modalRect.InverseTransformPoint(sourceCard.position);
                float halfH = modalRect.rect.height * 0.5f;
                float halfTipH = _statTooltipRect.sizeDelta.y * 0.5f;
                float clampedY = Mathf.Clamp(localPos.y, -halfH + halfTipH + 20f, halfH - halfTipH - 70f);
                _statTooltipRect.anchoredPosition = new Vector2(14f, clampedY);
            }
        }

        private void HideFloatingStatTooltip()
        {
            if (_statTooltipObj != null) _statTooltipObj.SetActive(false);
        }

        public void Show(TownData town, HeroData visitingHero = null)
        {
            if (TownBuildingTreeUI.Instance != null && TownBuildingTreeUI.Instance.IsVisible)
            {
                TownBuildingTreeUI.Instance.Hide();
            }

            _currentTown = town;
            _visitingHero = visitingHero;
            _selectedTier = -1;
            _selectedIsUpgraded = false;
            _modalObj.SetActive(true);
            HideFloatingStatTooltip();
            Canvas.ForceUpdateCanvases();
            RefreshList();
            TownScreenUI.Instance?.UpdateCenterEmblemVisibility();
        }

        public void Hide()
        {
            HideFloatingStatTooltip();
            if (_modalObj != null) _modalObj.SetActive(false);
            TownScreenUI.Instance?.UpdateCenterEmblemVisibility();
        }

        public void RefreshList()
        {
            for (int i = 0; i < _spawnedRowObjects.Count; i++)
            {
                if (_spawnedRowObjects[i] != null) Destroy(_spawnedRowObjects[i]);
            }
            _spawnedRowObjects.Clear();

            if (_currentTown == null) return;

            if (_subtitleText != null)
            {
                string dest = _visitingHero != null
                    ? $"Target: Visiting Hero ({MedievalUITheme.SanitizeAscii(_visitingHero.heroName)})"
                    : $"Target: Town Garrison ({MedievalUITheme.SanitizeAscii(_currentTown.townName)})";
                _subtitleText.text = $"{dest}  |  Base (Left) & Upgraded (Right)";
            }

            var allCreatures = GetSafeAllCreatures();
            var buildingTree = TownBuildingDatabase.GetBuildingTreeForFaction(_currentTown.faction);
            var gdm = GameDataManager.GetOrCreateInstance();
            int recruitOwner = (_visitingHero != null && gdm != null)
                ? (_visitingHero == gdm.player2Hero ? 2 : 1)
                : (_currentTown != null ? _currentTown.ownerPlayerIndex : 1);
            var playerRes = gdm?.GetResourcesForPlayer(recruitOwner);

            // Compute responsive height for all 7 tier rows from actual inner well viewport height
            float wellW = (_wellViewportRect != null && _wellViewportRect.rect.width > 100f) ? _wellViewportRect.rect.width : 838f;
            float wellH = (_wellViewportRect != null && _wellViewportRect.rect.height > 100f) ? _wellViewportRect.rect.height : 810f;
            _lastWellSize = new Vector2(wellW, wellH);

            const float rowSpacing = 6f;
            float rowHeight = Mathf.Clamp((wellH - 4f - 6f * rowSpacing) / 7f, 68f, 112f);

            int builtCount = 0;
            bool selectionStillValid = false;
            int firstSelectableTier = -1;
            bool firstSelectableUpgraded = false;
            TownBuildingDefinition firstSelectableDwelling = null;
            CreatureData firstSelectableCreature = null;
            int firstSelectableCost = 0;
            int firstSelectablePool = 0;

            for (int tier = 1; tier <= 7; tier++)
            {
                TownBuildingDefinition baseDw = null;
                TownBuildingDefinition upgDw = null;
                if (buildingTree != null)
                {
                    foreach (var b in buildingTree)
                    {
                        if (b == null || b.category != TownBuildingCategory.Dwelling || b.associatedCreatureTier != tier) continue;
                        if (b.isUpgradedDwelling) upgDw = b;
                        else baseDw = b;
                    }
                }

                bool hasBase = baseDw != null && _currentTown.HasBuilding(baseDw.buildingId);
                bool hasUpg  = upgDw != null && _currentTown.HasBuilding(upgDw.buildingId);
                if (hasBase || hasUpg) builtCount++;

                // Shared tier pool when upgraded dwelling is built; base pool when only base is built
                int baseRes = _currentTown.GetDwellingReserve(tier, false);
                int upgRes  = _currentTown.GetDwellingReserve(tier, true);
                int sharedPool = hasUpg ? (baseRes + upgRes) : baseRes;

                CreatureData baseCreature = FindBaseCreatureForTier(allCreatures, tier);
                CreatureData upgCreature  = ResolveUpgradedCreature(_currentTown, tier, baseCreature, allCreatures);

                int baseCost = GetCreatureGoldCost(tier, false);
                int upgCost  = GetCreatureGoldCost(tier, true);
                int weeklyGrowth = (upgDw != null && hasUpg) ? upgDw.baseWeeklyGrowth : (baseDw != null ? baseDw.baseWeeklyGrowth : 0);

                if (hasBase && firstSelectableTier == -1)
                {
                    firstSelectableTier = tier;
                    firstSelectableUpgraded = hasUpg;
                    firstSelectableDwelling = hasUpg ? upgDw : baseDw;
                    firstSelectableCreature = hasUpg ? upgCreature : baseCreature;
                    firstSelectableCost = hasUpg ? upgCost : baseCost;
                    firstSelectablePool = sharedPool;
                }

                if (_selectedTier == tier)
                {
                    if (!_selectedIsUpgraded && hasBase)
                    {
                        selectionStillValid = true;
                        _selectedDwelling = baseDw;
                        _selectedCreature = baseCreature;
                        _selectedCostPerUnit = baseCost;
                        _selectedAvailablePool = sharedPool;
                    }
                    else if (_selectedIsUpgraded && hasUpg)
                    {
                        selectionStillValid = true;
                        _selectedDwelling = upgDw;
                        _selectedCreature = upgCreature;
                        _selectedCostPerUnit = upgCost;
                        _selectedAvailablePool = sharedPool;
                    }
                }

                BuildTierPairRow(
                    tier,
                    rowHeight,
                    baseDw,
                    upgDw,
                    hasBase,
                    hasUpg,
                    baseCreature,
                    upgCreature,
                    baseCost,
                    upgCost,
                    sharedPool,
                    weeklyGrowth
                );
            }

            if (builtCount == 0)
            {
                _selectedTier = -1;
                if (_footerPurchaseGroup != null) _footerPurchaseGroup.SetActive(false);
                if (_footerEmptyGroup != null) _footerEmptyGroup.SetActive(true);
            }
            else
            {
                if (_footerPurchaseGroup != null) _footerPurchaseGroup.SetActive(true);
                if (_footerEmptyGroup != null) _footerEmptyGroup.SetActive(false);

                if (!selectionStillValid && firstSelectableTier != -1)
                {
                    SelectCard(firstSelectableTier, firstSelectableUpgraded, firstSelectableDwelling, firstSelectableCreature, firstSelectableCost, firstSelectablePool, rebuildHighlight: true);
                }
                else
                {
                    RefreshFooterUI(playerRes);
                }
            }
        }

        private void BuildTierPairRow(
            int tier,
            float rowHeight,
            TownBuildingDefinition baseDw,
            TownBuildingDefinition upgDw,
            bool hasBase,
            bool hasUpg,
            CreatureData baseCreature,
            CreatureData upgCreature,
            int baseCost,
            int upgCost,
            int sharedPool,
            int weeklyGrowth)
        {
            GameObject rowObj = new GameObject($"TierRow_T{tier}", typeof(RectTransform), typeof(LayoutElement), typeof(Image));
            rowObj.transform.SetParent(_dwellingListContainer, false);
            _spawnedRowObjects.Add(rowObj);

            rowObj.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, rowHeight);
            LayoutElement le = rowObj.GetComponent<LayoutElement>();
            le.minHeight = rowHeight;
            le.preferredHeight = rowHeight;

            Image rowBg = rowObj.GetComponent<Image>();
            rowBg.color = (hasBase || hasUpg) ? new Color(0.14f, 0.11f, 0.09f, 0.90f) : new Color(0.10f, 0.09f, 0.08f, 0.65f);

            // Left Tier & Weekly Growth Column (62px wide)
            GameObject tierCol = new GameObject("TierBadge", typeof(RectTransform), typeof(Image));
            tierCol.transform.SetParent(rowObj.transform, false);
            RectTransform tcRect = tierCol.GetComponent<RectTransform>();
            tcRect.anchorMin = new Vector2(0f, 0f);
            tcRect.anchorMax = new Vector2(0f, 1f);
            tcRect.offsetMin = new Vector2(4f, 4f);
            tcRect.offsetMax = new Vector2(64f, -4f);
            MedievalUITheme.ApplyInnerWell(tierCol.GetComponent<Image>());

            GameObject tcTxtObj = new GameObject("Txt", typeof(RectTransform), typeof(TextMeshProUGUI));
            tcTxtObj.transform.SetParent(tierCol.transform, false);
            StretchFull(tcTxtObj.GetComponent<RectTransform>());
            var tcTxt = tcTxtObj.GetComponent<TextMeshProUGUI>();
            tcTxt.alignment = TextAlignmentOptions.Center;
            tcTxt.fontSize = 12f;
            tcTxt.raycastTarget = false;
            tcTxt.text = (hasBase || hasUpg)
                ? $"<color={MedievalUITheme.HexGold}><b>T{tier}</b></color>\n<size=10.5><color={MedievalUITheme.HexEmerald}>{sharedPool}/+{weeklyGrowth}</color></size>"
                : $"<color={MedievalUITheme.HexMuted}><b>T{tier}</b></color>\n<size=10><color=#665C50>Locked</color></size>";

            // Container for side-by-side Base (Left) & Upgraded (Right) Cards
            GameObject pairHolder = new GameObject("PairCards", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            pairHolder.transform.SetParent(rowObj.transform, false);
            RectTransform phRect = pairHolder.GetComponent<RectTransform>();
            phRect.anchorMin = Vector2.zero;
            phRect.anchorMax = Vector2.one;
            phRect.offsetMin = new Vector2(70f, 4f);
            phRect.offsetMax = new Vector2(-4f, -4f);

            var hlg = pairHolder.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            // LEFT CARD: Base Creature
            BuildUnitCard(
                pairHolder.transform,
                tier,
                isUpgraded: false,
                isUnlocked: hasBase,
                lockHint: "Build Dwelling",
                dwelling: baseDw,
                creature: baseCreature,
                costPerUnit: baseCost,
                availablePool: sharedPool,
                rowHeight: rowHeight
            );

            // RIGHT CARD: Upgraded Creature
            BuildUnitCard(
                pairHolder.transform,
                tier,
                isUpgraded: true,
                isUnlocked: hasUpg,
                lockHint: hasBase ? "Upgrade Dwelling Required" : "Build Dwelling",
                dwelling: upgDw,
                creature: upgCreature,
                costPerUnit: upgCost,
                availablePool: sharedPool,
                rowHeight: rowHeight
            );
        }

        private void BuildUnitCard(
            Transform parent,
            int tier,
            bool isUpgraded,
            bool isUnlocked,
            string lockHint,
            TownBuildingDefinition dwelling,
            CreatureData creature,
            int costPerUnit,
            int availablePool,
            float rowHeight)
        {
            bool isSelected = isUnlocked && _selectedTier == tier && _selectedIsUpgraded == isUpgraded;

            GameObject cardObj = new GameObject(isUpgraded ? $"Upg_T{tier}" : $"Base_T{tier}", typeof(RectTransform), typeof(Image), typeof(Button));
            cardObj.transform.SetParent(parent, false);

            Image cardBg = cardObj.GetComponent<Image>();
            if (isUnlocked)
            {
                MedievalUITheme.ApplyIronPanel(cardBg);
                cardBg.color = isSelected ? new Color(1.18f, 1.08f, 0.88f, 1f) : Color.white;
            }
            else
            {
                MedievalUITheme.ApplyInnerWell(cardBg);
                cardBg.color = new Color(0.70f, 0.65f, 0.60f, 0.82f);
            }

            if (isSelected)
            {
                Outline selOutline = cardObj.AddComponent<Outline>();
                selOutline.effectColor = MedievalUITheme.GoldHighlight;
                selOutline.effectDistance = new Vector2(2.4f, -2.4f);
            }

            float portSize = Mathf.Clamp(rowHeight - 22f, 48f, 74f);

            // Square Portrait Icon
            GameObject portBox = new GameObject("PortraitBox", typeof(RectTransform), typeof(Image));
            portBox.transform.SetParent(cardObj.transform, false);
            RectTransform pbRect = portBox.GetComponent<RectTransform>();
            pbRect.anchorMin = new Vector2(0f, 0.5f);
            pbRect.anchorMax = new Vector2(0f, 0.5f);
            pbRect.pivot = new Vector2(0f, 0.5f);
            pbRect.anchoredPosition = new Vector2(8f, 0f);
            pbRect.sizeDelta = new Vector2(portSize, portSize);
            MedievalUITheme.ApplyInnerWell(portBox.GetComponent<Image>());

            GameObject portImgObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            portImgObj.transform.SetParent(portBox.transform, false);
            RectTransform piRect = portImgObj.GetComponent<RectTransform>();
            piRect.anchorMin = Vector2.zero;
            piRect.anchorMax = Vector2.one;
            piRect.offsetMin = new Vector2(3f, 3f);
            piRect.offsetMax = new Vector2(-3f, -3f);
            Image pImg = portImgObj.GetComponent<Image>();
            pImg.sprite = MedievalUITheme.GetCreaturePlaceholderIcon(_currentTown.faction, tier, isUpgraded);
            pImg.preserveAspect = true;
            pImg.color = isUnlocked ? Color.white : new Color(0.50f, 0.46f, 0.42f, 0.85f);
            pImg.raycastTarget = false;

            // Lock badge on portrait when locked
            if (!isUnlocked)
            {
                GameObject lockObj = new GameObject("Lock", typeof(RectTransform), typeof(Image));
                lockObj.transform.SetParent(portBox.transform, false);
                RectTransform lRect = lockObj.GetComponent<RectTransform>();
                lRect.anchorMin = new Vector2(1f, 0f);
                lRect.anchorMax = new Vector2(1f, 0f);
                lRect.pivot = new Vector2(1f, 0f);
                lRect.anchoredPosition = new Vector2(-3f, 3f);
                lRect.sizeDelta = new Vector2(18f, 18f);
                Image lImg = lockObj.GetComponent<Image>();
                lImg.sprite = MedievalUITheme.IconLock;
                lImg.preserveAspect = true;
                lImg.raycastTarget = false;
            }

            float textLeft = portSize + 16f;
            string cName = MedievalUITheme.SanitizeAscii(creature != null ? creature.CreatureName : $"Tier {tier}{(isUpgraded ? " Up" : "")}");

            // Creature Name
            GameObject nameObj = new GameObject("Name", typeof(RectTransform), typeof(TextMeshProUGUI));
            nameObj.transform.SetParent(cardObj.transform, false);
            RectTransform nRect = nameObj.GetComponent<RectTransform>();
            nRect.anchorMin = new Vector2(0f, 0.50f);
            nRect.anchorMax = new Vector2(1f, 0.94f);
            nRect.offsetMin = new Vector2(textLeft, 0f);
            nRect.offsetMax = new Vector2(-28f, 0f);
            var nTxt = nameObj.GetComponent<TextMeshProUGUI>();
            nTxt.text = $"<b>{cName}</b>";
            nTxt.fontSize = 13.5f;
            nTxt.color = isUnlocked ? (isSelected ? MedievalUITheme.GoldHighlight : MedievalUITheme.IvoryLight) : MedievalUITheme.IvoryMuted;
            nTxt.alignment = TextAlignmentOptions.MidlineLeft;
            nTxt.textWrappingMode = TextWrappingModes.NoWrap;
            nTxt.overflowMode = TextOverflowModes.Ellipsis;
            nTxt.raycastTarget = false;

            // Bottom Row: Gold Coin Icon + Cost + Pool OR Lock Hint
            if (isUnlocked)
            {
                GameObject coinObj = new GameObject("Coin", typeof(RectTransform), typeof(Image));
                coinObj.transform.SetParent(cardObj.transform, false);
                RectTransform coRect = coinObj.GetComponent<RectTransform>();
                coRect.anchorMin = new Vector2(0f, 0.25f);
                coRect.anchorMax = new Vector2(0f, 0.25f);
                coRect.pivot = new Vector2(0f, 0.5f);
                coRect.anchoredPosition = new Vector2(textLeft, 0f);
                coRect.sizeDelta = new Vector2(16f, 16f);
                Image coImg = coinObj.GetComponent<Image>();
                coImg.sprite = MedievalUITheme.IconGold;
                coImg.preserveAspect = true;
                coImg.raycastTarget = false;

                GameObject subObj = new GameObject("CostPool", typeof(RectTransform), typeof(TextMeshProUGUI));
                subObj.transform.SetParent(cardObj.transform, false);
                RectTransform sRect = subObj.GetComponent<RectTransform>();
                sRect.anchorMin = new Vector2(0f, 0.06f);
                sRect.anchorMax = new Vector2(1f, 0.48f);
                sRect.offsetMin = new Vector2(textLeft + 20f, 0f);
                sRect.offsetMax = new Vector2(-8f, 0f);
                var sTxt = subObj.GetComponent<TextMeshProUGUI>();
                sTxt.text = $"<color={MedievalUITheme.HexGold}><b>{costPerUnit:N0}</b></color>  |  <color={MedievalUITheme.HexEmerald}>Avail: <b>{availablePool}</b></color>";
                sTxt.fontSize = 11.5f;
                sTxt.alignment = TextAlignmentOptions.MidlineLeft;
                sTxt.raycastTarget = false;
            }
            else
            {
                GameObject lockTxtObj = new GameObject("LockHint", typeof(RectTransform), typeof(TextMeshProUGUI));
                lockTxtObj.transform.SetParent(cardObj.transform, false);
                RectTransform ltRect = lockTxtObj.GetComponent<RectTransform>();
                ltRect.anchorMin = new Vector2(0f, 0.06f);
                ltRect.anchorMax = new Vector2(1f, 0.48f);
                ltRect.offsetMin = new Vector2(textLeft, 0f);
                ltRect.offsetMax = new Vector2(-8f, 0f);
                var ltTxt = lockTxtObj.GetComponent<TextMeshProUGUI>();
                ltTxt.text = $"<color=#9C8C78><i>{lockHint}</i></color>";
                ltTxt.fontSize = 11f;
                ltTxt.alignment = TextAlignmentOptions.MidlineLeft;
                ltTxt.raycastTarget = false;
            }

            // Compact [?] Info Badge in top-right corner for quick hover stats
            GameObject infoObj = new GameObject("InfoBadge", typeof(RectTransform), typeof(Image));
            infoObj.transform.SetParent(cardObj.transform, false);
            RectTransform infRect = infoObj.GetComponent<RectTransform>();
            infRect.anchorMin = new Vector2(1f, 1f);
            infRect.anchorMax = new Vector2(1f, 1f);
            infRect.pivot = new Vector2(1f, 1f);
            infRect.anchoredPosition = new Vector2(-5f, -5f);
            infRect.sizeDelta = new Vector2(20f, 20f);
            MedievalUITheme.ApplyInnerWell(infoObj.GetComponent<Image>());

            GameObject infTxtObj = new GameObject("Q", typeof(RectTransform), typeof(TextMeshProUGUI));
            infTxtObj.transform.SetParent(infoObj.transform, false);
            StretchFull(infTxtObj.GetComponent<RectTransform>());
            var infTxt = infTxtObj.GetComponent<TextMeshProUGUI>();
            infTxt.text = "<b>?</b>";
            infTxt.fontSize = 11f;
            infTxt.color = MedievalUITheme.BronzeBright;
            infTxt.alignment = TextAlignmentOptions.Center;
            infTxt.raycastTarget = false;

            RectTransform cardRect = cardObj.GetComponent<RectTransform>();
            EventTrigger infoTrigger = infoObj.AddComponent<EventTrigger>();
            var infoEnter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            infoEnter.callback.AddListener((_) => ShowFloatingStatTooltip(cardRect, creature, dwelling, tier, isUpgraded, costPerUnit, availablePool));
            infoTrigger.triggers.Add(infoEnter);
            var infoExit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            infoExit.callback.AddListener((_) => HideFloatingStatTooltip());
            infoTrigger.triggers.Add(infoExit);

            // Card Click (Left = Select for Purchase; Right = Floating Stat Tooltip)
            Button btn = cardObj.GetComponent<Button>();
            btn.interactable = isUnlocked;
            if (isUnlocked)
            {
                btn.onClick.AddListener(() =>
                {
                    SelectCard(tier, isUpgraded, dwelling, creature, costPerUnit, availablePool, rebuildHighlight: true);
                });
            }

            EventTrigger cardTrigger = cardObj.AddComponent<EventTrigger>();
            var rClick = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            rClick.callback.AddListener((data) =>
            {
                var pData = (PointerEventData)data;
                if (pData.button == PointerEventData.InputButton.Right)
                {
                    ShowFloatingStatTooltip(cardRect, creature, dwelling, tier, isUpgraded, costPerUnit, availablePool);
                }
            });
            cardTrigger.triggers.Add(rClick);

            var cExit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            cExit.callback.AddListener((_) => HideFloatingStatTooltip());
            cardTrigger.triggers.Add(cExit);
        }

        private void SelectCard(int tier, bool isUpgraded, TownBuildingDefinition dwelling, CreatureData creature, int costPerUnit, int availablePool, bool rebuildHighlight)
        {
            _selectedTier = tier;
            _selectedIsUpgraded = isUpgraded;
            _selectedDwelling = dwelling;
            _selectedCreature = creature;
            _selectedCostPerUnit = costPerUnit;
            _selectedAvailablePool = availablePool;

            var playerRes = GetActivePlayerResources();
            int maxAfford = GetMaxAffordable(playerRes);
            _selectedQuantity = maxAfford > 0 ? maxAfford : 0;

            if (rebuildHighlight)
            {
                // Refresh gold highlight borders without losing selection
                RefreshList();
            }
            else
            {
                RefreshFooterUI(playerRes);
            }
        }

        private PlayerResources GetActivePlayerResources()
        {
            var gdm = GameDataManager.GetOrCreateInstance();
            int recruitOwner = (_visitingHero != null && gdm != null)
                ? (_visitingHero == gdm.player2Hero ? 2 : 1)
                : (_currentTown != null ? _currentTown.ownerPlayerIndex : 1);
            return gdm?.GetResourcesForPlayer(recruitOwner);
        }

        private int GetMaxAffordable(PlayerResources playerRes)
        {
            if (_selectedAvailablePool <= 0) return 0;
            if (_selectedCostPerUnit <= 0 || playerRes == null) return _selectedAvailablePool;
            return Mathf.Min(_selectedAvailablePool, playerRes.gold / _selectedCostPerUnit);
        }

        private void AdjustSelectedQty(int delta)
        {
            var playerRes = GetActivePlayerResources();
            int maxAfford = GetMaxAffordable(playerRes);
            _selectedQuantity = Mathf.Clamp(_selectedQuantity + delta, 0, maxAfford);
            RefreshFooterUI(playerRes);
        }

        private void SetSelectedQtyMax()
        {
            var playerRes = GetActivePlayerResources();
            _selectedQuantity = GetMaxAffordable(playerRes);
            RefreshFooterUI(playerRes);
        }

        private void RefreshFooterUI(PlayerResources playerRes)
        {
            if (_selectedTier <= 0) return;

            int maxAfford = GetMaxAffordable(playerRes);
            _selectedQuantity = Mathf.Clamp(_selectedQuantity, 0, maxAfford);

            if (_footerPortraitImg != null)
            {
                _footerPortraitImg.sprite = MedievalUITheme.GetCreaturePlaceholderIcon(_currentTown.faction, _selectedTier, _selectedIsUpgraded);
            }

            string cName = MedievalUITheme.SanitizeAscii(_selectedCreature != null ? _selectedCreature.CreatureName : $"Tier {_selectedTier} Unit");
            string targetStr = _visitingHero != null
                ? $"-> Visiting Hero ({MedievalUITheme.SanitizeAscii(_visitingHero.heroName)})"
                : $"-> Town Garrison";
            if (_footerNameText != null)
            {
                _footerNameText.text = $"<color={MedievalUITheme.HexGold}><b>{cName}</b></color>\n<size=11.5><color={MedievalUITheme.HexMuted}>{targetStr}</color></size>\n<size=11.5><color={MedievalUITheme.HexEmerald}>Pool: {_selectedAvailablePool}</color>  |  <color={MedievalUITheme.HexGold}>{_selectedCostPerUnit:N0}g each</color></size>";
            }

            int totalGold = _selectedQuantity * _selectedCostPerUnit;
            if (_footerQtyText != null)
            {
                _footerQtyText.text = $"<color={MedievalUITheme.HexIvory}><b>x{_selectedQuantity}</b></color>\n<size=11><color={MedievalUITheme.HexGold}>{totalGold:N0}g</color></size>";
            }

            bool canAdjust = maxAfford > 0;
            if (_btnDec != null) { _btnDec.interactable = canAdjust && _selectedQuantity > 0; MedievalUITheme.ApplyIronButton(_btnDec); }
            if (_btnInc != null) { _btnInc.interactable = canAdjust && _selectedQuantity < maxAfford; MedievalUITheme.ApplyIronButton(_btnInc); }
            if (_btnMax != null) { _btnMax.interactable = canAdjust; MedievalUITheme.ApplyIronButton(_btnMax); }

            if (_btnRecruit != null)
            {
                _btnRecruit.interactable = _selectedQuantity > 0 && maxAfford >= _selectedQuantity;
                if (_btnRecruitLabel != null)
                {
                    _btnRecruitLabel.text = _selectedAvailablePool == 0 ? "<b>Sold Out</b>" : $"<b>Recruit ({_selectedQuantity})</b>";
                }
                MedievalUITheme.ApplyIronButton(_btnRecruit, _btnRecruitLabel, primaryAccent: true);
            }
        }

        private void ExecuteSelectedRecruitment()
        {
            if (_currentTown == null || _selectedTier <= 0 || _selectedQuantity <= 0) return;

            var playerRes = GetActivePlayerResources();
            if (playerRes == null) return;

            int count = _selectedQuantity;
            int totalCost = count * _selectedCostPerUnit;
            if (playerRes.gold < totalCost)
            {
                Debug.LogWarning("[TownRecruitmentUI] Not enough gold to recruit units!");
                return;
            }

            // Guarantee non-null CreatureData even if upgraded asset is missing
            CreatureData creatureToRecruit = _selectedCreature;
            if (creatureToRecruit == null)
            {
                var allCreatures = GetSafeAllCreatures();
                CreatureData baseFallback = FindBaseCreatureForTier(allCreatures, _selectedTier);
                creatureToRecruit = _selectedIsUpgraded
                    ? ResolveUpgradedCreature(_currentTown, _selectedTier, baseFallback, allCreatures)
                    : baseFallback;
            }

            if (creatureToRecruit == null)
            {
                Debug.LogWarning("[TownRecruitmentUI] No valid CreatureData asset available to recruit.");
                return;
            }

            if (!DeductSharedTierReserve(_currentTown, _selectedTier, _selectedIsUpgraded, count))
            {
                Debug.LogWarning("[TownRecruitmentUI] Not enough dwelling reserves!");
                return;
            }

            playerRes.gold -= totalCost;

            if (_visitingHero != null)
            {
                AddArmyUnits(_visitingHero.army, creatureToRecruit, count);
                Debug.Log($"[TownRecruitmentUI] Recruited {count}x {creatureToRecruit.CreatureName} into Hero '{_visitingHero.heroName}'!");
            }
            else
            {
                AddArmyUnits(_currentTown.garrisonArmy, creatureToRecruit, count);
                Debug.Log($"[TownRecruitmentUI] Recruited {count}x {creatureToRecruit.CreatureName} into Garrison of '{_currentTown.townName}'!");
            }

            if (HommClone.Audio.AudioManager.Instance != null)
            {
                HommClone.Audio.AudioManager.Instance.PlayNotificationSound();
            }

            RefreshList();
            TownScreenUI.Instance?.RefreshScreen();
            var resUI = FindFirstObjectByType<ResourceBarUI>();
            if (resUI != null) resUI.UpdateUI();
        }

        private static bool DeductSharedTierReserve(TownData town, int tier, bool preferUpgradedBucket, int count)
        {
            if (town == null || count <= 0) return false;

            int primaryAvail = town.GetDwellingReserve(tier, preferUpgradedBucket);
            int secondaryAvail = town.GetDwellingReserve(tier, !preferUpgradedBucket);
            if (primaryAvail + secondaryAvail < count) return false;

            int takePrimary = Mathf.Min(primaryAvail, count);
            int takeSecondary = count - takePrimary;

            if (takePrimary > 0 && !town.DeductDwellingReserve(tier, preferUpgradedBucket, takePrimary)) return false;
            if (takeSecondary > 0 && !town.DeductDwellingReserve(tier, !preferUpgradedBucket, takeSecondary)) return false;
            return true;
        }

        private void AddArmyUnits(List<ArmySlot> army, CreatureData creature, int count)
        {
            if (army == null || creature == null || count <= 0) return;

            foreach (var slot in army)
            {
                if (slot != null && slot.creatureData != null &&
                    (slot.creatureData == creature || slot.creatureData.CreatureName == creature.CreatureName))
                {
                    slot.count += count;
                    return;
                }
            }

            for (int i = 0; i < army.Count; i++)
            {
                if (army[i] == null || army[i].creatureData == null || army[i].count <= 0)
                {
                    army[i] = new ArmySlot(creature, count);
                    return;
                }
            }

            if (army.Count < 7)
            {
                army.Add(new ArmySlot(creature, count));
            }
        }

        private static List<CreatureData> GetSafeAllCreatures()
        {
            var result = new List<CreatureData>();
            var fromSave = SaveSystem.GetAllCreatures();
            if (fromSave != null)
            {
                for (int i = 0; i < fromSave.Count; i++)
                {
                    if (fromSave[i] != null && !result.Contains(fromSave[i])) result.Add(fromSave[i]);
                }
            }
            if (result.Count == 0)
            {
                var loaded = Resources.FindObjectsOfTypeAll<CreatureData>();
                if (loaded != null)
                {
                    for (int i = 0; i < loaded.Length; i++)
                    {
                        if (loaded[i] != null && !result.Contains(loaded[i])) result.Add(loaded[i]);
                    }
                }
            }
            return result;
        }

        private CreatureData FindBaseCreatureForTier(List<CreatureData> pool, int tier)
        {
            Faction targetFaction = _currentTown != null ? _currentTown.faction : Faction.Haven;

            if (pool != null && pool.Count > 0)
            {
                var match = pool.Find(c => c != null && c.FactionType == targetFaction && c.Tier == tier);
                if (match != null) return match;

                if (targetFaction == Faction.Necropolis && tier == 1)
                {
                    var skel = pool.Find(c => c != null && (c.CreatureName.ToLower().Contains("skeleton") || c.name.ToLower().Contains("skeleton")));
                    if (skel != null) return skel;
                }

                var tierMatch = pool.Find(c => c != null && c.Tier == tier);
                if (tierMatch != null) return tierMatch;

                return pool[0];
            }

            var gdm = GameDataManager.GetOrCreateInstance();
            if (gdm != null)
            {
                var targetHero = (targetFaction == Faction.Necropolis) ? gdm.player2Hero : gdm.player1Hero;
                if (targetHero != null && targetHero.army != null)
                {
                    var slot = targetHero.army.Find(s => s != null && s.creatureData != null && s.creatureData.Tier == tier);
                    if (slot != null) return slot.creatureData;
                }
            }

            return null;
        }

        /// <summary>
        /// Deterministic, null-safe resolver for Upgraded tier creatures.
        /// Uses a real distinct upgraded faction/tier CreatureData if present; otherwise deterministically picks
        /// a valid non-null fallback from SaveSystem.GetAllCreatures() seeded by faction + tier so recruitment
        /// and tooltips never throw NullReferenceException.
        /// </summary>
        private static CreatureData ResolveUpgradedCreature(TownData town, int tier, CreatureData baseCreature, List<CreatureData> allCreatures = null)
        {
            var pool = allCreatures ?? GetSafeAllCreatures();
            if (pool == null || pool.Count == 0)
            {
                return baseCreature;
            }

            Faction faction = town != null ? town.faction : Faction.Haven;

            // 1. Prefer a distinct creature of the same faction & tier (real upgraded asset)
            var exactUpgrade = pool.Find(c => c != null && c != baseCreature && c.FactionType == faction && c.Tier == tier);
            if (exactUpgrade != null) return exactUpgrade;

            // 2. Deterministic fallback from distinct creatures (preferring same faction first, then full pool)
            var distinctSameFaction = pool.FindAll(c => c != null && c != baseCreature && c.FactionType == faction);
            var fallbackList = distinctSameFaction.Count > 0
                ? distinctSameFaction
                : pool.FindAll(c => c != null && c != baseCreature);

            if (fallbackList.Count > 0)
            {
                int seed = Mathf.Abs(((int)faction * 31) + (tier * 17));
                return fallbackList[seed % fallbackList.Count];
            }

            return baseCreature ?? pool[0];
        }

        private int GetCreatureGoldCost(int tier, bool isUpgraded)
        {
            int baseCost = tier switch
            {
                1 => 22,
                2 => 45,
                3 => 85,
                4 => 160,
                5 => 350,
                6 => 850,
                7 => 2500,
                _ => 50
            };
            return isUpgraded ? Mathf.CeilToInt(baseCost * 1.4f) : baseCost;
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
