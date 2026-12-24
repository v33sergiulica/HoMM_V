using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using TMPro;
using HommClone.Artifacts;
using HommClone.Challenges;
using HommClone.Creatures;
using HommClone.Heroes;
using HommClone.Spells;
using HommClone.World;

namespace HommClone.UI
{
    /// <summary>
    /// Programmatic HoMM V UI for JSON-driven Challenges matching the Quick Duel Arena parchment window:
    /// - Full-page warm parchment sheet with dark-iron and antique-bronze double border
    /// - Recessed aged tan/bronze container wells
    /// - High-contrast deep walnut/espresso (#241C16) cards with antique-gold trim, warm cream text, and bright gold highlights
    /// </summary>
    public class ChallengesUI : MonoBehaviour
    {
        public static ChallengesUI Instance { get; private set; }

        private enum DraftTab
        {
            Troops = 0,
            Spells = 1,
            Artifacts = 2,
            Perks = 3
        }

        // Theme palette: Parchment page + Recessed aged tan wells + Dark walnut cards
        private static readonly Color HeaderInk = new Color(0.24f, 0.10f, 0.06f, 1f);            // Deep espresso/burgundy ink on parchment
        private static readonly Color SubHeaderBurgundy = new Color(0.45f, 0.11f, 0.08f, 1f);    // Crisp burgundy heading on aged tan
        private static readonly Color WalnutCardBg = new Color(0.141f, 0.110f, 0.086f, 0.98f);   // #241C16 deep walnut/espresso
        private static readonly Color WalnutSelectedBg = new Color(0.165f, 0.225f, 0.145f, 0.98f); // Subtle dark forest-walnut when selected
        private static readonly Color AntiqueGoldBorder = new Color(0.722f, 0.573f, 0.290f, 0.92f);
        private static readonly Color SelectedGoldBorder = new Color(0.94f, 0.79f, 0.42f, 1f);
        private static readonly Color CreamPrimary = new Color(0.955f, 0.915f, 0.835f, 1f);      // Warm cream text on walnut
        private static readonly Color CreamMuted = new Color(0.795f, 0.735f, 0.630f, 1f);        // Muted warm cream on walnut

        private Canvas _canvas;
        private GameObject _rootPanel;
        private Action _onClosed;
        private bool _isOpen;

        // Screen containers
        private GameObject _selectScreenObj;
        private GameObject _draftScreenObj;

        // Challenge Select widgets
        private Transform _challengeListContent;

        // Challenge Draft widgets
        private TextMeshProUGUI _draftTitleText;
        private TextMeshProUGUI _draftBudgetText;
        private Button _btnStartBattle;
        private TextMeshProUGUI _btnStartBattleLabel;
        private Image _heroPortraitImage;
        private TextMeshProUGUI _heroHeaderText;
        private TextMeshProUGUI _heroLoadoutText;
        private ScrollRect _heroLoadoutScroll;
        private Transform _enemySummaryContent;
        private Transform _shopListContent;
        private ScrollRect _shopScrollRect;

        private Button _tabBtnTroops;
        private Button _tabBtnSpells;
        private Button _tabBtnArtifacts;
        private Button _tabBtnPerks;
        private TextMeshProUGUI _tabLblTroops;
        private TextMeshProUGUI _tabLblSpells;
        private TextMeshProUGUI _tabLblArtifacts;
        private TextMeshProUGUI _tabLblPerks;

        // Runtime state
        private List<ChallengeDefinition> _loadedChallenges = new List<ChallengeDefinition>();
        private ChallengeDefinition _activeChallenge;
        private ChallengeDraftState _draftState;
        private DraftTab _activeTab = DraftTab.Troops;

        public bool IsOpen => _isOpen;

        public static ChallengesUI GetOrCreateInstance()
        {
            if (Instance != null) return Instance;

            GameObject go = new GameObject("ChallengesUI");
            ChallengesUI ui = go.AddComponent<ChallengesUI>();
            return ui;
        }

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
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (!_isOpen) return;

            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                MedievalUITheme.ConsumeEscapeThisFrame();
                if (_draftScreenObj != null && _draftScreenObj.activeSelf)
                {
                    ShowSelectView();
                }
                else
                {
                    Close();
                }
            }
        }

        public void Open(Action onClosed = null)
        {
            _onClosed = onClosed;
            EnsureBuilt();

            _isOpen = true;
            if (_rootPanel != null) _rootPanel.SetActive(true);
            ReloadChallengesFromDisk();
            ShowSelectView();
        }

        public void Close()
        {
            _isOpen = false;
            if (_rootPanel != null) _rootPanel.SetActive(false);

            Action callback = _onClosed;
            _onClosed = null;
            callback?.Invoke();
        }

        private void ReloadChallengesFromDisk()
        {
            ChallengeCatalogLoader.InvalidateCatalogCaches();
            ChallengeProgressStore.ClearCache();
            _loadedChallenges = ChallengeCatalogLoader.LoadAllChallenges();
        }

        #region UI Construction
        private void EnsureBuilt()
        {
            if (_rootPanel != null) return;

            // Dedicated overlay Canvas (high sorting order, zero .unity edits)
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 125;

            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            MedievalUITheme.ConfigureCanvasScaler(scaler);
            gameObject.AddComponent<GraphicRaycaster>();

            // Fullscreen dark scrim
            _rootPanel = new GameObject("ChallengesOverlayRoot", typeof(RectTransform), typeof(Image));
            _rootPanel.transform.SetParent(transform, false);
            RectTransform rootRect = _rootPanel.GetComponent<RectTransform>();
            StretchFull(rootRect);
            Image scrimImg = _rootPanel.GetComponent<Image>();
            scrimImg.color = new Color(0.02f, 0.015f, 0.01f, 0.76f);
            scrimImg.raycastTarget = true;

            // Centered Full-Page Warm Parchment Window matching Quick Duel Arena (1560 x 880)
            GameObject window = new GameObject("ChallengesWindow", typeof(RectTransform), typeof(Image));
            window.transform.SetParent(_rootPanel.transform, false);
            RectTransform winRect = window.GetComponent<RectTransform>();
            winRect.anchorMin = new Vector2(0.5f, 0.5f);
            winRect.anchorMax = new Vector2(0.5f, 0.5f);
            winRect.pivot = new Vector2(0.5f, 0.5f);
            winRect.anchoredPosition = Vector2.zero;
            winRect.sizeDelta = new Vector2(1560f, 880f);
            winRect.localScale = Vector3.one;

            // Exact Quick Duel Arena warm parchment sheet + dark-bronze/gold double frame
            MedievalUITheme.ApplyParchmentModalBackdrop(window);

            BuildSelectScreen(window.transform);
            BuildDraftScreen(window.transform);
        }

        private void BuildSelectScreen(Transform parent)
        {
            _selectScreenObj = new GameObject("ChallengeSelectScreen", typeof(RectTransform));
            _selectScreenObj.transform.SetParent(parent, false);
            StretchFull(_selectScreenObj.GetComponent<RectTransform>());

            // Top Header (dark espresso/burgundy ink on parchment)
            TextMeshProUGUI title = CreateLabel(_selectScreenObj.transform, "Title", "<b>CHALLENGES</b>", 34f, HeaderInk, TextAlignmentOptions.MidlineLeft);
            RectTransform tRect = title.GetComponent<RectTransform>();
            tRect.anchorMin = new Vector2(0f, 1f);
            tRect.anchorMax = new Vector2(0f, 1f);
            tRect.pivot = new Vector2(0f, 1f);
            tRect.anchoredPosition = new Vector2(40f, -26f);
            tRect.sizeDelta = new Vector2(560f, 44f);

#if UNITY_EDITOR
            // Editor-only Reload JSON button for quick iteration
            Button btnReload = CreateIronButton(_selectScreenObj.transform, "BtnReloadJson", "RELOAD JSON", new Vector2(168f, 38f), primaryAccent: false, destructiveAccent: false);
            RectTransform rRect = btnReload.GetComponent<RectTransform>();
            rRect.anchorMin = new Vector2(1f, 1f);
            rRect.anchorMax = new Vector2(1f, 1f);
            rRect.pivot = new Vector2(1f, 1f);
            rRect.anchoredPosition = new Vector2(-88f, -28f);
            btnReload.onClick.AddListener(() =>
            {
                ReloadChallengesFromDisk();
                PopulateSelectList();
            });
#endif

            // Close Wax-Seal X button
            Button btnClose = CreateCloseButton(_selectScreenObj.transform, "BtnCloseSelect", new Vector2(-28f, -26f));
            btnClose.onClick.AddListener(Close);

            // Divider
            GameObject div = MedievalUITheme.CreateOrnateDivider(_selectScreenObj.transform, 10f);
            RectTransform dRect = div.GetComponent<RectTransform>();
            dRect.anchorMin = new Vector2(0f, 1f);
            dRect.anchorMax = new Vector2(1f, 1f);
            dRect.pivot = new Vector2(0.5f, 1f);
            dRect.anchoredPosition = new Vector2(0f, -82f);
            dRect.sizeDelta = new Vector2(-72f, 10f);
            dRect.localScale = Vector3.one;

            // Recessed aged tan/bronze scrollable Challenge List Well
            ScrollRect scroll = CreateScrollWell(_selectScreenObj.transform, "ChallengeListWell", new Vector2(36f, 34f), new Vector2(-36f, -104f), out Transform content, useParchmentInsetWell: true);
            _challengeListContent = content;
            if (scroll != null && scroll.content != null)
            {
                VerticalLayoutGroup vlg = scroll.content.gameObject.AddComponent<VerticalLayoutGroup>();
                vlg.padding = new RectOffset(18, 18, 18, 18);
                vlg.spacing = 14f;
                vlg.childControlWidth = true;
                vlg.childControlHeight = true;
                vlg.childForceExpandWidth = true;
                vlg.childForceExpandHeight = false;

                ContentSizeFitter csf = scroll.content.gameObject.AddComponent<ContentSizeFitter>();
                csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
        }

        private void BuildDraftScreen(Transform parent)
        {
            _draftScreenObj = new GameObject("ChallengeDraftScreen", typeof(RectTransform));
            _draftScreenObj.transform.SetParent(parent, false);
            StretchFull(_draftScreenObj.GetComponent<RectTransform>());
            _draftScreenObj.SetActive(false);

            // Top Header Bar on parchment sheet
            Button btnBack = CreateIronButton(_draftScreenObj.transform, "BtnBackToSelect", "< CHALLENGES", new Vector2(168f, 40f), primaryAccent: false, destructiveAccent: false);
            RectTransform backRect = btnBack.GetComponent<RectTransform>();
            backRect.anchorMin = new Vector2(0f, 1f);
            backRect.anchorMax = new Vector2(0f, 1f);
            backRect.pivot = new Vector2(0f, 1f);
            backRect.anchoredPosition = new Vector2(32f, -26f);
            btnBack.onClick.AddListener(ShowSelectView);

            _draftTitleText = CreateLabel(_draftScreenObj.transform, "DraftTitle", "<b>Challenge Title</b>", 28f, HeaderInk, TextAlignmentOptions.MidlineLeft);
            RectTransform dtRect = _draftTitleText.GetComponent<RectTransform>();
            dtRect.anchorMin = new Vector2(0f, 1f);
            dtRect.anchorMax = new Vector2(0f, 1f);
            dtRect.pivot = new Vector2(0f, 1f);
            dtRect.anchoredPosition = new Vector2(218f, -18f);
            dtRect.sizeDelta = new Vector2(720f, 36f);

            // Prominent Remaining Currency readout in dark espresso/burgundy ink on parchment
            _draftBudgetText = CreateLabel(_draftScreenObj.transform, "DraftBudget", "<b>Remaining: 0 / 0 Gold</b>", 22f, HeaderInk, TextAlignmentOptions.MidlineLeft);
            RectTransform dbRect = _draftBudgetText.GetComponent<RectTransform>();
            dbRect.anchorMin = new Vector2(0f, 1f);
            dbRect.anchorMax = new Vector2(0f, 1f);
            dbRect.pivot = new Vector2(0f, 1f);
            dbRect.anchoredPosition = new Vector2(218f, -54f);
            dbRect.sizeDelta = new Vector2(720f, 32f);

            Button btnReset = CreateIronButton(_draftScreenObj.transform, "BtnResetDraft", "RESET", new Vector2(116f, 42f), primaryAccent: false, destructiveAccent: true);
            RectTransform rstRect = btnReset.GetComponent<RectTransform>();
            rstRect.anchorMin = new Vector2(1f, 1f);
            rstRect.anchorMax = new Vector2(1f, 1f);
            rstRect.pivot = new Vector2(1f, 1f);
            rstRect.anchoredPosition = new Vector2(-320f, -26f);
            btnReset.onClick.AddListener(ResetActiveDraft);

            _btnStartBattle = CreateIronButton(_draftScreenObj.transform, "BtnStartBattle", "START BATTLE", new Vector2(220f, 46f), primaryAccent: true, destructiveAccent: false);
            RectTransform sbRect = _btnStartBattle.GetComponent<RectTransform>();
            sbRect.anchorMin = new Vector2(1f, 1f);
            sbRect.anchorMax = new Vector2(1f, 1f);
            sbRect.pivot = new Vector2(1f, 1f);
            sbRect.anchoredPosition = new Vector2(-84f, -24f);
            _btnStartBattleLabel = _btnStartBattle.GetComponentInChildren<TextMeshProUGUI>(true);
            _btnStartBattle.onClick.AddListener(LaunchChallengeBattle);

            Button btnClose = CreateCloseButton(_draftScreenObj.transform, "BtnCloseDraft", new Vector2(-28f, -26f));
            btnClose.onClick.AddListener(Close);

            // Header Divider
            GameObject div = MedievalUITheme.CreateOrnateDivider(_draftScreenObj.transform, 10f);
            RectTransform dRect = div.GetComponent<RectTransform>();
            dRect.anchorMin = new Vector2(0f, 1f);
            dRect.anchorMax = new Vector2(1f, 1f);
            dRect.pivot = new Vector2(0.5f, 1f);
            dRect.anchoredPosition = new Vector2(0f, -94f);
            dRect.sizeDelta = new Vector2(-64f, 10f);
            dRect.localScale = Vector3.one;

            // LEFT COLUMN (Hero Loadout + Enemy Forces): X: 32..472 (width 440)
            GameObject leftCol = new GameObject("LeftSummaryColumn", typeof(RectTransform));
            leftCol.transform.SetParent(_draftScreenObj.transform, false);
            RectTransform leftRect = leftCol.GetComponent<RectTransform>();
            leftRect.anchorMin = new Vector2(0f, 0f);
            leftRect.anchorMax = new Vector2(0f, 1f);
            leftRect.pivot = new Vector2(0f, 0.5f);
            leftRect.offsetMin = new Vector2(32f, 30f);
            leftRect.offsetMax = new Vector2(472f, -112f);
            leftRect.localScale = Vector3.one;

            // Top Sidebar Well: Recessed aged tan/bronze container holding the dark walnut Hero Loadout card
            GameObject heroWell = new GameObject("HeroSummaryWell", typeof(RectTransform), typeof(Image));
            heroWell.transform.SetParent(leftCol.transform, false);
            RectTransform hwRect = heroWell.GetComponent<RectTransform>();
            hwRect.anchorMin = new Vector2(0f, 0.42f);
            hwRect.anchorMax = new Vector2(1f, 1f);
            hwRect.offsetMin = new Vector2(0f, 8f);
            hwRect.offsetMax = Vector2.zero;
            hwRect.localScale = Vector3.one;
            MedievalUITheme.StyleParchmentInsetBox(heroWell.GetComponent<Image>());

            // Deep Dark Walnut Hero Loadout Card inside the recessed well
            GameObject heroCard = new GameObject("HeroLoadoutCard", typeof(RectTransform), typeof(Image));
            heroCard.transform.SetParent(heroWell.transform, false);
            RectTransform hcRect = heroCard.GetComponent<RectTransform>();
            hcRect.anchorMin = Vector2.zero;
            hcRect.anchorMax = Vector2.one;
            hcRect.offsetMin = new Vector2(10f, 10f);
            hcRect.offsetMax = new Vector2(-10f, -10f);
            hcRect.localScale = Vector3.one;
            ApplyWalnutCard(heroCard, isSelected: false);

            // Non-overlapping Hero Header Row (HorizontalLayoutGroup: fixed portrait + flexible text)
            GameObject heroHeaderRow = new GameObject("HeroHeaderRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            heroHeaderRow.transform.SetParent(heroCard.transform, false);
            RectTransform hhRect = heroHeaderRow.GetComponent<RectTransform>();
            hhRect.anchorMin = new Vector2(0f, 1f);
            hhRect.anchorMax = new Vector2(1f, 1f);
            hhRect.pivot = new Vector2(0.5f, 1f);
            hhRect.anchoredPosition = new Vector2(0f, -12f);
            hhRect.sizeDelta = new Vector2(-24f, 76f);
            hhRect.localScale = Vector3.one;

            HorizontalLayoutGroup hhLayout = heroHeaderRow.GetComponent<HorizontalLayoutGroup>();
            hhLayout.spacing = 12f;
            hhLayout.padding = new RectOffset(0, 0, 0, 0);
            hhLayout.childAlignment = TextAnchor.MiddleLeft;
            hhLayout.childControlWidth = true;
            hhLayout.childControlHeight = true;
            hhLayout.childForceExpandWidth = false;
            hhLayout.childForceExpandHeight = false;

            // Fixed-width Portrait Frame
            GameObject portFrame = new GameObject("HeroPortraitFrame", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            portFrame.transform.SetParent(heroHeaderRow.transform, false);
            RectTransform pfRect = portFrame.GetComponent<RectTransform>();
            pfRect.sizeDelta = new Vector2(72f, 72f);
            pfRect.localScale = Vector3.one;
            MedievalUITheme.ApplyBronzeFrame(portFrame.GetComponent<Image>());
            LayoutElement portLe = portFrame.GetComponent<LayoutElement>();
            portLe.minWidth = 72f;
            portLe.preferredWidth = 72f;
            portLe.minHeight = 72f;
            portLe.preferredHeight = 72f;
            portLe.flexibleWidth = 0f;
            portLe.flexibleHeight = 0f;

            GameObject portObj = new GameObject("HeroPortrait", typeof(RectTransform), typeof(Image));
            portObj.transform.SetParent(portFrame.transform, false);
            RectTransform pImgRect = portObj.GetComponent<RectTransform>();
            pImgRect.anchorMin = Vector2.zero;
            pImgRect.anchorMax = Vector2.one;
            pImgRect.offsetMin = new Vector2(4f, 4f);
            pImgRect.offsetMax = new Vector2(-4f, -4f);
            pImgRect.localScale = Vector3.one;
            _heroPortraitImage = portObj.GetComponent<Image>();
            _heroPortraitImage.preserveAspect = true;

            // Flexible Hero Name / Faction / Stats column (warm cream/gold on walnut)
            _heroHeaderText = CreateLabel(heroHeaderRow.transform, "HeroHeaderText", "", 14f, CreamPrimary, TextAlignmentOptions.MidlineLeft);
            _heroHeaderText.textWrappingMode = TextWrappingModes.Normal;
            _heroHeaderText.overflowMode = TextOverflowModes.Ellipsis;
            LayoutElement hdrTextLe = _heroHeaderText.gameObject.AddComponent<LayoutElement>();
            hdrTextLe.flexibleWidth = 1f;
            hdrTextLe.minHeight = 72f;
            hdrTextLe.preferredHeight = 72f;

            // Thin antique-bronze divider below Hero Header
            GameObject heroDiv = MedievalUITheme.CreateOrnateDivider(heroCard.transform, 8f);
            RectTransform hdRect = heroDiv.GetComponent<RectTransform>();
            hdRect.anchorMin = new Vector2(0f, 1f);
            hdRect.anchorMax = new Vector2(1f, 1f);
            hdRect.pivot = new Vector2(0.5f, 1f);
            hdRect.anchoredPosition = new Vector2(0f, -94f);
            hdRect.sizeDelta = new Vector2(-24f, 8f);
            hdRect.localScale = Vector3.one;

            // Scrollable Hero Loadout Summary below header
            _heroLoadoutScroll = CreateScrollWell(heroCard.transform, "HeroLoadoutScroll", new Vector2(12f, 10f), new Vector2(-12f, -106f), out Transform loadoutContent, useParchmentInsetWell: false);
            if (_heroLoadoutScroll != null && _heroLoadoutScroll.content != null)
            {
                VerticalLayoutGroup lvlg = _heroLoadoutScroll.content.gameObject.AddComponent<VerticalLayoutGroup>();
                lvlg.padding = new RectOffset(4, 6, 4, 8);
                lvlg.spacing = 4f;
                lvlg.childControlWidth = true;
                lvlg.childControlHeight = true;
                lvlg.childForceExpandWidth = true;
                lvlg.childForceExpandHeight = false;

                ContentSizeFitter lcsf = _heroLoadoutScroll.content.gameObject.AddComponent<ContentSizeFitter>();
                lcsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

                _heroLoadoutText = CreateLabel(loadoutContent, "HeroLoadoutText", "", 14f, CreamPrimary, TextAlignmentOptions.TopLeft);
                _heroLoadoutText.textWrappingMode = TextWrappingModes.Normal;
                _heroLoadoutText.overflowMode = TextOverflowModes.Overflow;
                ContentSizeFitter txtCsf = _heroLoadoutText.gameObject.AddComponent<ContentSizeFitter>();
                txtCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }

            // Bottom Sidebar Well: Recessed aged tan/bronze Enemy Forces panel with dark walnut rows
            GameObject enemyPanel = new GameObject("EnemyForcesPanel", typeof(RectTransform), typeof(Image));
            enemyPanel.transform.SetParent(leftCol.transform, false);
            RectTransform epRect = enemyPanel.GetComponent<RectTransform>();
            epRect.anchorMin = new Vector2(0f, 0f);
            epRect.anchorMax = new Vector2(1f, 0.42f);
            epRect.offsetMin = Vector2.zero;
            epRect.offsetMax = new Vector2(0f, -6f);
            epRect.localScale = Vector3.one;
            MedievalUITheme.StyleParchmentInsetBox(enemyPanel.GetComponent<Image>());

            TextMeshProUGUI enemyHdr = CreateLabel(enemyPanel.transform, "EnemyHeader", "<b>ENEMY FORCES</b>", 16f, SubHeaderBurgundy, TextAlignmentOptions.MidlineLeft);
            RectTransform ehRect = enemyHdr.GetComponent<RectTransform>();
            ehRect.anchorMin = new Vector2(0f, 1f);
            ehRect.anchorMax = new Vector2(1f, 1f);
            ehRect.pivot = new Vector2(0f, 1f);
            ehRect.anchoredPosition = new Vector2(14f, -10f);
            ehRect.sizeDelta = new Vector2(-28f, 24f);

            GameObject enemyDiv = MedievalUITheme.CreateOrnateDivider(enemyPanel.transform, 8f);
            RectTransform edRect = enemyDiv.GetComponent<RectTransform>();
            edRect.anchorMin = new Vector2(0f, 1f);
            edRect.anchorMax = new Vector2(1f, 1f);
            edRect.pivot = new Vector2(0.5f, 1f);
            edRect.anchoredPosition = new Vector2(0f, -36f);
            edRect.sizeDelta = new Vector2(-24f, 8f);
            edRect.localScale = Vector3.one;

            ScrollRect enemyScroll = CreateScrollWell(enemyPanel.transform, "EnemyScroll", new Vector2(10f, 10f), new Vector2(-10f, -46f), out Transform enemyContent, useParchmentInsetWell: false);
            _enemySummaryContent = enemyContent;
            if (enemyScroll != null && enemyScroll.content != null)
            {
                VerticalLayoutGroup evlg = enemyScroll.content.gameObject.AddComponent<VerticalLayoutGroup>();
                evlg.padding = new RectOffset(4, 4, 4, 6);
                evlg.spacing = 6f;
                evlg.childControlWidth = true;
                evlg.childControlHeight = true;
                evlg.childForceExpandWidth = true;
                evlg.childForceExpandHeight = false;

                ContentSizeFitter ecsf = enemyScroll.content.gameObject.AddComponent<ContentSizeFitter>();
                ecsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }

            // RIGHT COLUMN (Tabs + Recessed Aged Tan Shop Well + Dark Walnut Cards): X: 490..1528
            GameObject rightCol = new GameObject("RightShopColumn", typeof(RectTransform));
            rightCol.transform.SetParent(_draftScreenObj.transform, false);
            RectTransform rightRect = rightCol.GetComponent<RectTransform>();
            rightRect.anchorMin = new Vector2(0f, 0f);
            rightRect.anchorMax = new Vector2(1f, 1f);
            rightRect.offsetMin = new Vector2(490f, 30f);
            rightRect.offsetMax = new Vector2(-32f, -112f);
            rightRect.localScale = Vector3.one;

            // Tab Strip
            GameObject tabStrip = new GameObject("TabStrip", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            tabStrip.transform.SetParent(rightCol.transform, false);
            RectTransform tsRect = tabStrip.GetComponent<RectTransform>();
            tsRect.anchorMin = new Vector2(0f, 1f);
            tsRect.anchorMax = new Vector2(1f, 1f);
            tsRect.pivot = new Vector2(0.5f, 1f);
            tsRect.anchoredPosition = Vector2.zero;
            tsRect.sizeDelta = new Vector2(0f, 44f);
            tsRect.localScale = Vector3.one;

            HorizontalLayoutGroup thlg = tabStrip.GetComponent<HorizontalLayoutGroup>();
            thlg.spacing = 10f;
            thlg.childControlWidth = true;
            thlg.childControlHeight = true;
            thlg.childForceExpandWidth = true;
            thlg.childForceExpandHeight = true;

            _tabBtnTroops = CreateTabButton(tabStrip.transform, "TabTroops", "TROOPS", out _tabLblTroops, () => SelectTab(DraftTab.Troops));
            _tabBtnSpells = CreateTabButton(tabStrip.transform, "TabSpells", "SPELLS", out _tabLblSpells, () => SelectTab(DraftTab.Spells));
            _tabBtnArtifacts = CreateTabButton(tabStrip.transform, "TabArtifacts", "ARTIFACTS", out _tabLblArtifacts, () => SelectTab(DraftTab.Artifacts));
            _tabBtnPerks = CreateTabButton(tabStrip.transform, "TabPerks", "SKILLS & PERKS", out _tabLblPerks, () => SelectTab(DraftTab.Perks));

            // Recessed aged tan/bronze Shop Scroll Well
            _shopScrollRect = CreateScrollWell(rightCol.transform, "ShopListWell", new Vector2(0f, 0f), new Vector2(0f, -54f), out Transform shopContent, useParchmentInsetWell: true);
            _shopListContent = shopContent;
            if (_shopScrollRect != null && _shopScrollRect.content != null)
            {
                VerticalLayoutGroup svlg = _shopScrollRect.content.gameObject.AddComponent<VerticalLayoutGroup>();
                svlg.padding = new RectOffset(14, 14, 14, 14);
                svlg.spacing = 10f;
                svlg.childControlWidth = true;
                svlg.childControlHeight = true;
                svlg.childForceExpandWidth = true;
                svlg.childForceExpandHeight = false;

                ContentSizeFitter scsf = _shopScrollRect.content.gameObject.AddComponent<ContentSizeFitter>();
                scsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
        }
        #endregion

        #region View Switching & Challenge Select Population
        private void ShowSelectView()
        {
            if (_selectScreenObj != null) _selectScreenObj.SetActive(true);
            if (_draftScreenObj != null) _draftScreenObj.SetActive(false);
            PopulateSelectList();
        }

        private void PopulateSelectList()
        {
            ClearChildren(_challengeListContent);

            if (_loadedChallenges == null || _loadedChallenges.Count == 0)
            {
                GameObject emptyCard = new GameObject("NoChallengesCard", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                emptyCard.transform.SetParent(_challengeListContent, false);
                RectTransform eRect = emptyCard.GetComponent<RectTransform>();
                eRect.sizeDelta = new Vector2(1420f, 110f);
                eRect.localScale = Vector3.one;
                ApplyWalnutCard(emptyCard, isSelected: false);
                LayoutElement le = emptyCard.GetComponent<LayoutElement>();
                le.minHeight = 110f;
                le.preferredHeight = 110f;

                TextMeshProUGUI msg = CreateLabel(emptyCard.transform, "EmptyMsg",
                    "<b>No Challenges Available</b>\nNo challenge scenarios were found.",
                    17f, CreamPrimary, TextAlignmentOptions.Center);
                StretchFull(msg.GetComponent<RectTransform>());
                return;
            }

            for (int i = 0; i < _loadedChallenges.Count; i++)
            {
                ChallengeDefinition def = _loadedChallenges[i];
                if (def == null) continue;
                CreateChallengeSelectCard(def);
            }
        }

        private void CreateChallengeSelectCard(ChallengeDefinition def)
        {
            ChallengeProgressEntry prog = ChallengeProgressStore.GetProgress(def.id);
            bool isCleared = prog != null && prog.completed;

            GameObject card = new GameObject("ChallengeCard_" + def.id, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            card.transform.SetParent(_challengeListContent, false);
            RectTransform cRect = card.GetComponent<RectTransform>();
            cRect.sizeDelta = new Vector2(1420f, 154f);
            cRect.localScale = Vector3.one;

            ApplyWalnutCard(card, isSelected: false);

            LayoutElement le = card.GetComponent<LayoutElement>();
            le.minHeight = 154f;
            le.preferredHeight = 154f;

            string safeTitle = MedievalUITheme.SanitizeAscii(def.title);
            string safeDesc = MedievalUITheme.SanitizeAscii(def.description);
            string safeCurrency = MedievalUITheme.SanitizeAscii(def.currencyName);

            TextMeshProUGUI titleTxt = CreateLabel(card.transform, "CardTitle", $"<b>{safeTitle}</b>", 23f, MedievalUITheme.GoldHighlight, TextAlignmentOptions.MidlineLeft);
            RectTransform tRect = titleTxt.GetComponent<RectTransform>();
            tRect.anchorMin = new Vector2(0f, 1f);
            tRect.anchorMax = new Vector2(1f, 1f);
            tRect.pivot = new Vector2(0f, 1f);
            tRect.anchoredPosition = new Vector2(24f, -14f);
            tRect.sizeDelta = new Vector2(-260f, 32f);

            TextMeshProUGUI descTxt = CreateLabel(card.transform, "CardDesc", safeDesc, 15f, CreamMuted, TextAlignmentOptions.TopLeft);
            RectTransform dRect = descTxt.GetComponent<RectTransform>();
            dRect.anchorMin = new Vector2(0f, 1f);
            dRect.anchorMax = new Vector2(1f, 1f);
            dRect.pivot = new Vector2(0f, 1f);
            dRect.anchoredPosition = new Vector2(24f, -48f);
            dRect.sizeDelta = new Vector2(-260f, 44f);
            descTxt.textWrappingMode = TextWrappingModes.Normal;
            descTxt.overflowMode = TextOverflowModes.Ellipsis;

            string enemySummary = BuildEnemySummaryLine(def);
            TextMeshProUGUI enemyTxt = CreateLabel(card.transform, "CardEnemies", enemySummary, 14f, new Color(0.92f, 0.72f, 0.56f, 1f), TextAlignmentOptions.MidlineLeft);
            RectTransform eRect = enemyTxt.GetComponent<RectTransform>();
            eRect.anchorMin = new Vector2(0f, 0f);
            eRect.anchorMax = new Vector2(1f, 0f);
            eRect.pivot = new Vector2(0f, 0f);
            eRect.anchoredPosition = new Vector2(24f, 42f);
            eRect.sizeDelta = new Vector2(-260f, 24f);

            string budgetStr = $"<color=#F6D579><b>Budget: {def.budget:N0} {safeCurrency}</b></color>{DescribeRules(def, "#6EE787")}";
            string statusBadge = isCleared
                ? $"   <color=#7A6A54>|</color>   <color=#6EE787><b>[CLEARED] Best: {prog.bestCurrencySpent:N0} / {def.budget:N0} {safeCurrency}</b></color>"
                : "   <color=#7A6A54>|</color>   <color=#B8A88E>Not Cleared Yet</color>";

            TextMeshProUGUI metaTxt = CreateLabel(card.transform, "CardMeta", budgetStr + statusBadge, 15f, CreamPrimary, TextAlignmentOptions.MidlineLeft);
            RectTransform mRect = metaTxt.GetComponent<RectTransform>();
            mRect.anchorMin = new Vector2(0f, 0f);
            mRect.anchorMax = new Vector2(1f, 0f);
            mRect.pivot = new Vector2(0f, 0f);
            mRect.anchoredPosition = new Vector2(24f, 14f);
            mRect.sizeDelta = new Vector2(-260f, 24f);

            Button btnEnter = CreateIronButton(card.transform, "BtnEnterDraft", "ENTER DRAFT", new Vector2(196f, 48f), primaryAccent: true, destructiveAccent: false);
            RectTransform bRect = btnEnter.GetComponent<RectTransform>();
            bRect.anchorMin = new Vector2(1f, 0.5f);
            bRect.anchorMax = new Vector2(1f, 0.5f);
            bRect.pivot = new Vector2(1f, 0.5f);
            bRect.anchoredPosition = new Vector2(-24f, 0f);
            ChallengeDefinition captured = def;
            btnEnter.onClick.AddListener(() => OpenDraftView(captured));
        }

        private static string BuildEnemySummaryLine(ChallengeDefinition def)
        {
            if (def == null || def.enemyArmy == null || def.enemyArmy.Count == 0)
            {
                return "<b>Enemy Forces:</b> None defined";
            }

            var sb = new StringBuilder("<b>Enemy Forces:</b> ");
            int shown = 0;
            for (int i = 0; i < def.enemyArmy.Count; i++)
            {
                ChallengeEnemyStackEntry entry = def.enemyArmy[i];
                if (entry == null || entry.count <= 0) continue;
                CreatureData c = ChallengeCatalogLoader.ResolveCreature(entry.creatureId, logWarningIfMissing: false);
                string cName = c != null ? c.CreatureName : entry.creatureId;
                if (shown > 0) sb.Append(", ");
                sb.Append(entry.count).Append("x ").Append(MedievalUITheme.SanitizeAscii(cName));
                shown++;
            }
            return shown > 0 ? sb.ToString() : "<b>Enemy Forces:</b> None defined";
        }
        #endregion

        #region Draft View & Interactive Shop
        private void OpenDraftView(ChallengeDefinition def)
        {
            if (def == null) return;
            _activeChallenge = def;
            _draftState = new ChallengeDraftState(def);
            _activeTab = DraftTab.Troops;

            if (_selectScreenObj != null) _selectScreenObj.SetActive(false);
            if (_draftScreenObj != null) _draftScreenObj.SetActive(true);

            PopulateEnemySummaryPanel();
            RefreshDraftHeaderAndSummary();
            if (_heroLoadoutScroll != null)
            {
                _heroLoadoutScroll.verticalNormalizedPosition = 1f;
            }
            SelectTab(DraftTab.Troops);
        }

        private void ResetActiveDraft()
        {
            if (_activeChallenge == null) return;
            _draftState = new ChallengeDraftState(_activeChallenge);
            RefreshDraftHeaderAndSummary();
            PopulateActiveShopTab();
        }

        private void SelectTab(DraftTab tab)
        {
            _activeTab = tab;
            UpdateTabButtonVisuals();
            PopulateActiveShopTab();
            if (_shopScrollRect != null)
            {
                _shopScrollRect.verticalNormalizedPosition = 1f;
            }
        }

        private void UpdateTabButtonVisuals()
        {
            int troopStacks = _draftState != null ? _draftState.GetDistinctTroopStackCount() : 0;
            int spellCount = CountBoughtSpells();
            int artCount = CountBoughtArtifacts();
            int perkCount = CountBoughtPerks() + CountBoughtSkills();

            if (_tabLblTroops != null) _tabLblTroops.text = $"TROOPS ({troopStacks}/7)";
            if (_tabLblSpells != null) _tabLblSpells.text = $"SPELLS ({spellCount})";
            if (_tabLblArtifacts != null) _tabLblArtifacts.text = $"ARTIFACTS ({artCount})";
            if (_tabLblPerks != null) _tabLblPerks.text = $"SKILLS & PERKS ({perkCount})";

            MedievalUITheme.ApplyIronButton(_tabBtnTroops, _tabLblTroops, primaryAccent: _activeTab == DraftTab.Troops);
            MedievalUITheme.ApplyIronButton(_tabBtnSpells, _tabLblSpells, primaryAccent: _activeTab == DraftTab.Spells);
            MedievalUITheme.ApplyIronButton(_tabBtnArtifacts, _tabLblArtifacts, primaryAccent: _activeTab == DraftTab.Artifacts);
            MedievalUITheme.ApplyIronButton(_tabBtnPerks, _tabLblPerks, primaryAccent: _activeTab == DraftTab.Perks);
        }

        private void RefreshDraftHeaderAndSummary()
        {
            if (_activeChallenge == null || _draftState == null) return;

            string safeTitle = MedievalUITheme.SanitizeAscii(_activeChallenge.title);
            string safeCurrency = MedievalUITheme.SanitizeAscii(_activeChallenge.currencyName);

            if (_draftTitleText != null)
            {
                _draftTitleText.text = $"<b>{safeTitle}</b>{DescribeRules(_activeChallenge, "#2E6B3A")}";
            }

            // Prominent Remaining readout in crisp espresso/burgundy ink on parchment
            if (_draftBudgetText != null)
            {
                string amountColor = _draftState.RemainingCurrency > 0 ? "#6B1D18" : "#9E1B1B";
                _draftBudgetText.text =
                    $"<color=#23170F><b>Remaining:</b></color> <color={amountColor}><b>{_draftState.RemainingCurrency:N0} / {_draftState.Budget:N0} {safeCurrency}</b></color>";
            }

            // Start Battle enabled ONLY if player has at least 1 troop unit (and valid enemy army)
            int totalUnits = _draftState.GetTotalTroopUnits();
            bool hasEnemy = _activeChallenge.enemyArmy != null && _activeChallenge.enemyArmy.Count > 0;
            bool canStart = totalUnits > 0 && hasEnemy;
            if (_btnStartBattle != null)
            {
                _btnStartBattle.interactable = canStart;
                if (_btnStartBattleLabel != null)
                {
                    _btnStartBattleLabel.text = totalUnits > 0 ? "START BATTLE" : "DRAFT TROOPS FIRST";
                }
                MedievalUITheme.ApplyIronButton(_btnStartBattle, _btnStartBattleLabel, primaryAccent: canStart);
            }

            // Hero portrait + non-overlapping header text (cream & gold on dark walnut)
            Faction heroFaction = ChallengeCatalogLoader.ResolveFaction(_activeChallenge.playerHeroFaction, Faction.Haven);
            if (_heroPortraitImage != null)
            {
                _heroPortraitImage.sprite = MedievalUITheme.GetHeroPortraitOrDefault(null, heroFaction);
                _heroPortraitImage.color = Color.white;
            }

            int bonusAtk = 0, bonusDef = 0, bonusSp = 0, bonusKno = 0;
            var equippedSlots = new HashSet<ArtifactSlotType>();
            if (_activeChallenge.artifactShop != null)
            {
                for (int i = 0; i < _activeChallenge.artifactShop.Count; i++)
                {
                    if (!_draftState.IsArtifactBought(i)) continue;
                    ArtifactData a = ChallengeCatalogLoader.ResolveArtifact(_activeChallenge.artifactShop[i].artifactId, logWarningIfMissing: false);
                    if (a == null) continue;
                    if (equippedSlots.Add(a.slotType))
                    {
                        bonusAtk += a.attackBonus;
                        bonusDef += a.defenseBonus;
                        bonusSp += a.spellPowerBonus;
                        bonusKno += a.knowledgeBonus;
                    }
                }
            }

            int atk = Mathf.Max(0, _activeChallenge.playerHeroAttack) + bonusAtk;
            int def = Mathf.Max(0, _activeChallenge.playerHeroDefense) + bonusDef;
            int sp = Mathf.Max(0, _activeChallenge.playerHeroSpellPower) + bonusSp;
            int kno = Mathf.Max(1, _activeChallenge.playerHeroKnowledge) + bonusKno;
            int mana = kno * 10;

            if (_heroHeaderText != null)
            {
                string safeHeroName = MedievalUITheme.SanitizeAscii(_activeChallenge.playerHeroName);
                _heroHeaderText.text =
                    $"<size=118%><color=#F6D579><b>{safeHeroName}</b></color></size>\n" +
                    $"<color=#CBBBA0>{heroFaction} Hero</color>\n" +
                    $"<color=#F4E9D5>ATK <b>{atk}</b>  DEF <b>{def}</b>  SP <b>{sp}</b>  KNO <b>{kno}</b>  ({mana} MP)</color>";
            }

            // Scrollable Loadout Summary with 4 clean sections on dark walnut:
            // 1. Drafted Army (X/7)  2. Spells  3. Artifacts  4. Skills & Perks (with inline skill ranks)
            var sb = new StringBuilder();

            // 1. Drafted Army
            sb.Append("<color=#F6D579><b>Drafted Army (").Append(_draftState.GetDistinctTroopStackCount()).Append("/7)</b></color>\n");
            if (totalUnits == 0)
            {
                sb.Append("<color=#B8A88E>  - None</color>\n");
            }
            else if (_activeChallenge.troopShop != null)
            {
                for (int i = 0; i < _activeChallenge.troopShop.Count; i++)
                {
                    int qty = _draftState.GetTroopCount(i);
                    if (qty <= 0) continue;
                    CreatureData c = ChallengeCatalogLoader.ResolveCreature(_activeChallenge.troopShop[i].creatureId, logWarningIfMissing: false);
                    string cName = c != null ? c.CreatureName : _activeChallenge.troopShop[i].creatureId;
                    sb.Append("  - <b>").Append(qty).Append("x</b> ").Append(MedievalUITheme.SanitizeAscii(cName)).Append("\n");
                }
            }

            // 2. Spells
            sb.Append("\n<color=#F6D579><b>Spells</b></color>\n");
            int listedSpells = 0;
            if (_activeChallenge.spellShop != null)
            {
                for (int i = 0; i < _activeChallenge.spellShop.Count; i++)
                {
                    if (!_draftState.IsSpellBought(i)) continue;
                    Spell spell = ChallengeCatalogLoader.ResolveSpell(_activeChallenge.spellShop[i].spellId, logWarningIfMissing: false);
                    string sName = spell != null ? spell.SpellName : _activeChallenge.spellShop[i].spellId;
                    sb.Append("  - ").Append(MedievalUITheme.SanitizeAscii(sName)).Append("\n");
                    listedSpells++;
                }
            }
            if (listedSpells == 0)
            {
                sb.Append("<color=#B8A88E>  - None</color>\n");
            }

            // 3. Artifacts
            sb.Append("\n<color=#F6D579><b>Artifacts</b></color>\n");
            int listedArtifacts = 0;
            if (_activeChallenge.artifactShop != null)
            {
                for (int i = 0; i < _activeChallenge.artifactShop.Count; i++)
                {
                    if (!_draftState.IsArtifactBought(i)) continue;
                    ArtifactData art = ChallengeCatalogLoader.ResolveArtifact(_activeChallenge.artifactShop[i].artifactId, logWarningIfMissing: false);
                    string aName = art != null ? art.name : _activeChallenge.artifactShop[i].artifactId;
                    sb.Append("  - ").Append(MedievalUITheme.SanitizeAscii(aName)).Append("\n");
                    listedArtifacts++;
                }
            }
            if (listedArtifacts == 0)
            {
                sb.Append("<color=#B8A88E>  - None</color>\n");
            }

            // 4. Perks (showing bought and auto-granted primary skill ranks inline)
            sb.Append("\n<color=#F6D579><b>Skills & Perks</b></color>\n");
            int listedPerks = 0;
            if (_activeChallenge.perkShop != null)
            {
                for (int i = 0; i < _activeChallenge.perkShop.Count; i++)
                {
                    if (!_draftState.IsPerkBought(i)) continue;
                    HeroPerk perk = ChallengeCatalogLoader.ResolvePerk(_activeChallenge.perkShop[i].perkId, logWarningIfMissing: false);
                    string pName = perk != null ? perk.PerkName : _activeChallenge.perkShop[i].perkId;
                    sb.Append("  - ").Append(MedievalUITheme.SanitizeAscii(pName)).Append("\n");
                    listedPerks++;
                }
            }

            Dictionary<SecondarySkillType, SkillRank> grantedSkills = _draftState.GetGrantedPrimarySkills();
            if (grantedSkills.Count > 0)
            {
                sb.Append("  <color=#6EE787><b>");
                int skIdx = 0;
                foreach (var kvp in grantedSkills)
                {
                    if (skIdx > 0) sb.Append(", ");
                    sb.Append(SecondarySkillSlot.FormatSkillType(kvp.Key)).Append(" (").Append(kvp.Value).Append(")");
                    skIdx++;
                }
                sb.Append("</b></color>\n");
            }
            else if (listedPerks == 0)
            {
                sb.Append("<color=#B8A88E>  - None</color>");
            }

            if (_heroLoadoutText != null)
            {
                _heroLoadoutText.text = sb.ToString().TrimEnd();
            }

            UpdateTabButtonVisuals();
        }

        private void PopulateEnemySummaryPanel()
        {
            ClearChildren(_enemySummaryContent);
            if (_activeChallenge == null || _activeChallenge.enemyArmy == null) return;

            for (int i = 0; i < _activeChallenge.enemyArmy.Count; i++)
            {
                ChallengeEnemyStackEntry entry = _activeChallenge.enemyArmy[i];
                if (entry == null || entry.count <= 0) continue;

                CreatureData creature = ChallengeCatalogLoader.ResolveCreature(entry.creatureId, logWarningIfMissing: true);
                GameObject row = new GameObject("EnemyRow_" + i, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                row.transform.SetParent(_enemySummaryContent, false);
                RectTransform rRect = row.GetComponent<RectTransform>();
                rRect.sizeDelta = new Vector2(390f, 48f);
                rRect.localScale = Vector3.one;
                ApplyWalnutCard(row, isSelected: false);

                LayoutElement le = row.GetComponent<LayoutElement>();
                le.minHeight = 48f;
                le.preferredHeight = 48f;

                // Framed Portrait
                GameObject frameObj = new GameObject("PortraitFrame", typeof(RectTransform), typeof(Image));
                frameObj.transform.SetParent(row.transform, false);
                RectTransform fRect = frameObj.GetComponent<RectTransform>();
                fRect.anchorMin = new Vector2(0f, 0.5f);
                fRect.anchorMax = new Vector2(0f, 0.5f);
                fRect.pivot = new Vector2(0f, 0.5f);
                fRect.anchoredPosition = new Vector2(8f, 0f);
                fRect.sizeDelta = new Vector2(36f, 36f);
                fRect.localScale = Vector3.one;
                MedievalUITheme.ApplyBronzeFrame(frameObj.GetComponent<Image>());

                GameObject iconObj = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
                iconObj.transform.SetParent(frameObj.transform, false);
                RectTransform iRect = iconObj.GetComponent<RectTransform>();
                iRect.anchorMin = Vector2.zero;
                iRect.anchorMax = Vector2.one;
                iRect.offsetMin = new Vector2(2f, 2f);
                iRect.offsetMax = new Vector2(-2f, -2f);
                iRect.localScale = Vector3.one;
                Image iconImg = iconObj.GetComponent<Image>();
                iconImg.preserveAspect = true;
                Sprite portrait = null;
                if (creature != null)
                {
                    portrait = MedievalUITheme.LoadRealCreaturePortrait(creature);
                    if (portrait == null) portrait = creature.Icon;
                }
                if (portrait != null)
                {
                    iconImg.sprite = portrait;
                    iconImg.color = Color.white;
                }
                else
                {
                    iconImg.color = new Color(0.45f, 0.16f, 0.14f, 1f);
                }

                // Clean icon + count + name only (warm cream on dark walnut)
                string labelText = creature != null
                    ? $"<color=#F6D579><b>{entry.count}x</b></color> <b>{MedievalUITheme.SanitizeAscii(creature.CreatureName)}</b>"
                    : $"<color=#FF8A80><b>{entry.count}x {MedievalUITheme.SanitizeAscii(entry.creatureId)} [MISSING]</b></color>";

                TextMeshProUGUI lbl = CreateLabel(row.transform, "EnemyLabel", labelText, 16f, CreamPrimary, TextAlignmentOptions.MidlineLeft);
                RectTransform lRect = lbl.GetComponent<RectTransform>();
                lRect.anchorMin = Vector2.zero;
                lRect.anchorMax = Vector2.one;
                lRect.offsetMin = new Vector2(54f, 4f);
                lRect.offsetMax = new Vector2(-10f, -4f);
            }
        }

        private void PopulateActiveShopTab()
        {
            ClearChildren(_shopListContent);
            if (_activeChallenge == null || _draftState == null) return;

            switch (_activeTab)
            {
                case DraftTab.Troops:
                    PopulateTroopShop();
                    break;
                case DraftTab.Spells:
                    PopulateSpellShop();
                    break;
                case DraftTab.Artifacts:
                    PopulateArtifactShop();
                    break;
                case DraftTab.Perks:
                    PopulateSkillShop();
                    PopulatePerkShop();
                    break;
            }
        }

        private void PopulateTroopShop()
        {
            var list = _activeChallenge.troopShop;
            if (list == null || list.Count == 0)
            {
                CreateEmptyShopNotice("No troops available in this challenge.");
                return;
            }

            string currency = MedievalUITheme.SanitizeAscii(_activeChallenge.currencyName);
            for (int i = 0; i < list.Count; i++)
            {
                ChallengeTroopShopEntry entry = list[i];
                if (entry == null) continue;

                CreatureData creature = ChallengeCatalogLoader.ResolveCreature(entry.creatureId, logWarningIfMissing: true);
                int qty = _draftState.GetTroopCount(i);
                int cost = Mathf.Max(0, entry.costPerUnit);
                int maxCount = Mathf.Max(0, entry.maxCount);
                bool canAddStack = qty > 0 || _draftState.GetDistinctTroopStackCount() < 7;
                bool canAffordOne = cost == 0 || _draftState.RemainingCurrency >= cost;

                GameObject row = CreateShopRowContainer("TroopRow_" + i, 88f, qty > 0);

                // Portrait
                Sprite portrait = null;
                if (creature != null)
                {
                    portrait = MedievalUITheme.LoadRealCreaturePortrait(creature);
                    if (portrait == null) portrait = creature.Icon;
                }
                CreateRowIcon(row.transform, portrait, 62f);

                // Clean Troop Name (warm cream) + Highlighted Unit Price (bright gold)
                string info;
                if (creature != null)
                {
                    info = $"<size=118%><color=#F4E9D5><b>{MedievalUITheme.SanitizeAscii(creature.CreatureName)}</b></color></size>\n" +
                           $"<size=115%><color=#F6D579><b>{cost:N0} {currency}</b></color></size>";
                }
                else
                {
                    info = $"<color=#FF8A80><b>{MedievalUITheme.SanitizeAscii(entry.creatureId)} [NOT FOUND]</b></color>";
                }

                TextMeshProUGUI lbl = CreateLabel(row.transform, "Info", info, 17f, CreamPrimary, TextAlignmentOptions.MidlineLeft);
                RectTransform lRect = lbl.GetComponent<RectTransform>();
                lRect.anchorMin = Vector2.zero;
                lRect.anchorMax = Vector2.one;
                lRect.offsetMin = new Vector2(88f, 8f);
                lRect.offsetMax = new Vector2(-320f, -8f);

                // Right-side Stepper Row (-5, -1, +1, +5, MAX) positioned in upper half
                int idx = i;
                float rightX = -16f;
                float btnTopOffset = -12f;

                Button btnMax = CreateTopRightActionButton(row.transform, "BtnMax", "MAX", new Vector2(56f, 34f), rightX, btnTopOffset, primaryAccent: true);
                btnMax.interactable = creature != null && canAddStack && qty < maxCount && canAffordOne;
                btnMax.onClick.AddListener(() => AdjustTroopAndRefresh(idx, maxCount));
                rightX -= 62f;

                Button btnPlus5 = CreateTopRightActionButton(row.transform, "BtnP5", "+5", new Vector2(48f, 34f), rightX, btnTopOffset, primaryAccent: false);
                btnPlus5.interactable = creature != null && canAddStack && qty < maxCount && canAffordOne;
                btnPlus5.onClick.AddListener(() => AdjustTroopAndRefresh(idx, 5));
                rightX -= 54f;

                Button btnPlus1 = CreateTopRightActionButton(row.transform, "BtnP1", "+1", new Vector2(48f, 34f), rightX, btnTopOffset, primaryAccent: false);
                btnPlus1.interactable = creature != null && canAddStack && qty < maxCount && canAffordOne;
                btnPlus1.onClick.AddListener(() => AdjustTroopAndRefresh(idx, 1));
                rightX -= 54f;

                Button btnMinus1 = CreateTopRightActionButton(row.transform, "BtnM1", "-1", new Vector2(48f, 34f), rightX, btnTopOffset, primaryAccent: false);
                btnMinus1.interactable = qty > 0;
                btnMinus1.onClick.AddListener(() => AdjustTroopAndRefresh(idx, -1));
                rightX -= 54f;

                Button btnMinus5 = CreateTopRightActionButton(row.transform, "BtnM5", "-5", new Vector2(48f, 34f), rightX, btnTopOffset, primaryAccent: false);
                btnMinus5.interactable = qty > 0;
                btnMinus5.onClick.AddListener(() => AdjustTroopAndRefresh(idx, -5));

                // Selected: X / Max readout directly underneath the button row
                string selColor = qty > 0 ? "#6EE787" : "#B8A88E";
                TextMeshProUGUI selTxt = CreateLabel(row.transform, "SelectedReadout",
                    $"<color={selColor}><b>Selected: {qty} / {maxCount}</b></color>",
                    15f, CreamPrimary, TextAlignmentOptions.Center);
                RectTransform sRect = selTxt.GetComponent<RectTransform>();
                sRect.anchorMin = new Vector2(1f, 0f);
                sRect.anchorMax = new Vector2(1f, 0f);
                sRect.pivot = new Vector2(1f, 0f);
                sRect.anchoredPosition = new Vector2(-16f, 10f);
                sRect.sizeDelta = new Vector2(272f, 24f);
            }
        }

        private void AdjustTroopAndRefresh(int index, int delta)
        {
            if (_draftState == null) return;
            if (_draftState.TryAdjustTroop(index, delta))
            {
                RefreshDraftHeaderAndSummary();
                PopulateActiveShopTab();
            }
        }

        private void PopulateSpellShop()
        {
            var list = _activeChallenge.spellShop;
            if (list == null || list.Count == 0)
            {
                CreateEmptyShopNotice("No spells available in this challenge.");
                return;
            }

            string currency = MedievalUITheme.SanitizeAscii(_activeChallenge.currencyName);
            for (int i = 0; i < list.Count; i++)
            {
                ChallengeSpellShopEntry entry = list[i];
                if (entry == null) continue;

                Spell spell = ChallengeCatalogLoader.ResolveSpell(entry.spellId, logWarningIfMissing: true);
                bool bought = _draftState.IsSpellBought(i);
                int cost = Mathf.Max(0, entry.cost);
                bool canAfford = _draftState.RemainingCurrency >= cost;

                GameObject row = CreateShopRowContainer("SpellRow_" + i, 86f, bought);

                Sprite icon = MedievalUITheme.IconSkills;
                if (spell != null)
                {
                    Sprite resolvedIcon = SpellCatalog.ResolveSpellIcon(spell);
                    if (resolvedIcon != null) icon = resolvedIcon;
                }
                CreateRowIcon(row.transform, icon, 58f);

                string info;
                if (spell != null)
                {
                    info = $"<size=110%><color=#F4E9D5><b>{MedievalUITheme.SanitizeAscii(spell.SpellName)}</b></color></size>  <size=88%><color=#CBBBA0>({spell.School} Magic | {spell.ManaCost} MP)</color></size>\n" +
                           $"<size=88%><color=#D8CAB2>{MedievalUITheme.SanitizeAscii(spell.Description)}</color></size>\n" +
                           $"<size=104%><color=#F6D579><b>{cost:N0} {currency}</b></color></size>";
                }
                else
                {
                    info = $"<color=#FF8A80><b>{MedievalUITheme.SanitizeAscii(entry.spellId)} [NOT FOUND]</b></color>";
                }

                TextMeshProUGUI lbl = CreateLabel(row.transform, "Info", info, 15f, CreamPrimary, TextAlignmentOptions.MidlineLeft);
                RectTransform lRect = lbl.GetComponent<RectTransform>();
                lRect.anchorMin = Vector2.zero;
                lRect.anchorMax = Vector2.one;
                lRect.offsetMin = new Vector2(84f, 6f);
                lRect.offsetMax = new Vector2(-170f, -6f);

                int idx = i;
                Button btn = CreateCompactActionButton(row.transform, "BtnToggleSpell", bought ? "REFUND" : "BUY", new Vector2(138f, 38f), -16f, primaryAccent: !bought, destructiveAccent: bought);
                btn.interactable = spell != null && (bought || canAfford);
                btn.onClick.AddListener(() =>
                {
                    if (_draftState.TryToggleSpell(idx))
                    {
                        RefreshDraftHeaderAndSummary();
                        PopulateActiveShopTab();
                    }
                });
            }
        }

        private void PopulateArtifactShop()
        {
            var list = _activeChallenge.artifactShop;
            if (list == null || list.Count == 0)
            {
                CreateEmptyShopNotice("No artifacts available in this challenge.");
                return;
            }

            var boughtSlotOwners = new Dictionary<ArtifactSlotType, int>();
            for (int i = 0; i < list.Count; i++)
            {
                if (!_draftState.IsArtifactBought(i)) continue;
                ArtifactData a = ChallengeCatalogLoader.ResolveArtifact(list[i].artifactId, logWarningIfMissing: false);
                if (a != null && !boughtSlotOwners.ContainsKey(a.slotType))
                {
                    boughtSlotOwners[a.slotType] = i;
                }
            }

            string currency = MedievalUITheme.SanitizeAscii(_activeChallenge.currencyName);
            for (int i = 0; i < list.Count; i++)
            {
                ChallengeArtifactShopEntry entry = list[i];
                if (entry == null) continue;

                ArtifactData artifact = ChallengeCatalogLoader.ResolveArtifact(entry.artifactId, logWarningIfMissing: true);
                bool bought = _draftState.IsArtifactBought(i);
                int cost = Mathf.Max(0, entry.cost);
                bool canAfford = _draftState.RemainingCurrency >= cost;
                bool slotConflict = !bought && artifact != null && boughtSlotOwners.ContainsKey(artifact.slotType);

                GameObject row = CreateShopRowContainer("ArtifactRow_" + i, 86f, bought);

                Sprite icon = artifact != null
                    ? (artifact.iconSprite != null ? artifact.iconSprite : MedievalUITheme.GetArtifactSlotIcon(artifact.slotType))
                    : MedievalUITheme.IconArtifacts;
                CreateRowIcon(row.transform, icon, 58f);

                string info;
                if (artifact != null)
                {
                    string slotNote = slotConflict ? "  <color=#FF8A80><b>[Slot Occupied]</b></color>" : "";
                    info = $"<size=110%><color=#F4E9D5><b>{MedievalUITheme.SanitizeAscii(artifact.name)}</b></color></size>  <size=88%><color=#CBBBA0>([{artifact.slotType}] - {artifact.rarity})</color></size>{slotNote}\n" +
                           $"<size=88%><color=#D8CAB2>{MedievalUITheme.SanitizeAscii(artifact.description)}</color></size>\n" +
                           $"<size=104%><color=#F6D579><b>{cost:N0} {currency}</b></color></size>";
                }
                else
                {
                    info = $"<color=#FF8A80><b>{MedievalUITheme.SanitizeAscii(entry.artifactId)} [NOT FOUND]</b></color>";
                }

                TextMeshProUGUI lbl = CreateLabel(row.transform, "Info", info, 15f, CreamPrimary, TextAlignmentOptions.MidlineLeft);
                RectTransform lRect = lbl.GetComponent<RectTransform>();
                lRect.anchorMin = Vector2.zero;
                lRect.anchorMax = Vector2.one;
                lRect.offsetMin = new Vector2(84f, 6f);
                lRect.offsetMax = new Vector2(-170f, -6f);

                int idx = i;
                Button btn = CreateCompactActionButton(row.transform, "BtnToggleArtifact", bought ? "REFUND" : "BUY", new Vector2(138f, 38f), -16f, primaryAccent: !bought, destructiveAccent: bought);
                btn.interactable = artifact != null && (bought || canAfford);
                btn.onClick.AddListener(() =>
                {
                    if (_draftState.TryToggleArtifact(idx))
                    {
                        RefreshDraftHeaderAndSummary();
                        PopulateActiveShopTab();
                    }
                });
            }
        }

        private void PopulateSkillShop()
        {
            var list = _activeChallenge.skillShop;
            if (list == null) return;

            string currency = MedievalUITheme.SanitizeAscii(_activeChallenge.currencyName);
            for (int i = 0; i < list.Count; i++)
            {
                ChallengeSkillShopEntry entry = list[i];
                if (!ChallengeCatalogLoader.TryResolveSkill(entry, out SecondarySkillType type, out SkillRank rank)) continue;

                var skill = new SecondarySkillSlot(type, rank);
                bool bought = _draftState.IsSkillBought(i);
                bool unlocked = _draftState.IsSkillUnlocked(i);
                int cost = Mathf.Max(0, entry.cost);

                GameObject row = CreateShopRowContainer("SkillRow_" + i, 86f, bought);
                CreateRowIcon(row.transform, MedievalUITheme.GetSecondarySkillIcon(type), 58f);

                string lockTag = unlocked ? "" : "  <size=88%><color=#FF8A80>[Buy the rank below first]</color></size>";
                string info = $"<size=110%><color=#F4E9D5><b>{skill.GetDisplayName()}</b></color></size>{lockTag}\n" +
                              $"<size=88%><color=#D8CAB2>{skill.GetDescription()}</color></size>\n" +
                              $"<size=104%><color=#F6D579><b>{cost:N0} {currency}</b></color></size>";

                TextMeshProUGUI lbl = CreateLabel(row.transform, "Info", info, 15f, CreamPrimary, TextAlignmentOptions.MidlineLeft);
                RectTransform lRect = lbl.GetComponent<RectTransform>();
                lRect.anchorMin = Vector2.zero;
                lRect.anchorMax = Vector2.one;
                lRect.offsetMin = new Vector2(84f, 6f);
                lRect.offsetMax = new Vector2(-170f, -6f);

                int idx = i;
                Button btn = CreateCompactActionButton(row.transform, "BtnToggleSkill", bought ? "REFUND" : "BUY", new Vector2(138f, 38f), -16f, primaryAccent: !bought, destructiveAccent: bought);
                btn.interactable = bought || (unlocked && _draftState.RemainingCurrency >= cost);
                btn.onClick.AddListener(() =>
                {
                    if (_draftState.TryToggleSkill(idx))
                    {
                        RefreshDraftHeaderAndSummary();
                        PopulateActiveShopTab();
                    }
                });
            }
        }

        private void PopulatePerkShop()
        {
            var list = _activeChallenge.perkShop;
            if (list == null || list.Count == 0)
            {
                if (_activeChallenge.skillShop == null || _activeChallenge.skillShop.Count == 0) CreateEmptyShopNotice("No skills or perks available in this challenge.");
                return;
            }

            string currency = MedievalUITheme.SanitizeAscii(_activeChallenge.currencyName);
            for (int i = 0; i < list.Count; i++)
            {
                ChallengePerkShopEntry entry = list[i];
                if (entry == null) continue;

                HeroPerk perk = ChallengeCatalogLoader.ResolvePerk(entry.perkId, logWarningIfMissing: true);
                bool bought = _draftState.IsPerkBought(i);
                int cost = Mathf.Max(0, entry.cost);
                bool canAfford = _draftState.RemainingCurrency >= cost;

                GameObject row = CreateShopRowContainer("PerkRow_" + i, 86f, bought);

                Sprite icon = (perk != null && perk.Icon != null) ? perk.Icon : MedievalUITheme.IconSkillTree;
                CreateRowIcon(row.transform, icon, 58f);

                string info;
                if (perk != null)
                {
                    int curParentRank = _draftState.GetParentSkillRankValue(perk.ParentSkill);
                    string rankLabel = curParentRank > 0 ? ((SkillRank)curParentRank).ToString() : "None";
                    string grantTag = bought
                        ? $"<color=#6EE787><b>[{perk.ParentSkill}: {rankLabel}]</b></color>"
                        : $"<color=#E6C57B>[+1 {perk.ParentSkill} Rank]</color>";

                    info = $"<size=110%><color=#F4E9D5><b>{MedievalUITheme.SanitizeAscii(perk.PerkName)}</b></color></size>  <size=88%>{grantTag}</size>\n" +
                           $"<size=88%><color=#D8CAB2>{MedievalUITheme.SanitizeAscii(perk.Description)}</color></size>\n" +
                           $"<size=104%><color=#F6D579><b>{cost:N0} {currency}</b></color></size>";
                }
                else
                {
                    info = $"<color=#FF8A80><b>{MedievalUITheme.SanitizeAscii(entry.perkId)} [NOT FOUND]</b></color>";
                }

                TextMeshProUGUI lbl = CreateLabel(row.transform, "Info", info, 15f, CreamPrimary, TextAlignmentOptions.MidlineLeft);
                RectTransform lRect = lbl.GetComponent<RectTransform>();
                lRect.anchorMin = Vector2.zero;
                lRect.anchorMax = Vector2.one;
                lRect.offsetMin = new Vector2(84f, 6f);
                lRect.offsetMax = new Vector2(-170f, -6f);

                int idx = i;
                Button btn = CreateCompactActionButton(row.transform, "BtnTogglePerk", bought ? "REFUND" : "BUY", new Vector2(138f, 38f), -16f, primaryAccent: !bought, destructiveAccent: bought);
                btn.interactable = perk != null && (bought || canAfford);
                btn.onClick.AddListener(() =>
                {
                    if (_draftState.TryTogglePerk(idx))
                    {
                        RefreshDraftHeaderAndSummary();
                        PopulateActiveShopTab();
                    }
                });
            }
        }

        private void LaunchChallengeBattle()
        {
            if (_activeChallenge == null || _draftState == null) return;
            if (_draftState.GetTotalTroopUnits() <= 0) return;

            if (!_draftState.BuildBattleLoadout(out HeroData playerHero, out List<ArmySlot> enemyArmy))
            {
                Debug.LogWarning("[ChallengesUI] Cannot launch Challenge: player hero army or enemy army is empty.");
                return;
            }

            GameDataManager gdm = GameDataManager.GetOrCreateInstance();
            gdm.ConfigureChallengeLaunch(
                _activeChallenge.id,
                _activeChallenge.currencyName,
                _draftState.Budget,
                _draftState.CurrencySpent,
                playerHero,
                enemyArmy,
                _activeChallenge.rngSeed,
                _activeChallenge.balanced);

            _isOpen = false;
            if (_rootPanel != null) _rootPanel.SetActive(false);

            Debug.Log($"[ChallengesUI] Launching Challenge '{_activeChallenge.id}' (Spent {_draftState.CurrencySpent}/{_draftState.Budget} {_activeChallenge.currencyName}) -> SampleScene");
            SceneManager.LoadScene("SampleScene");
        }
        #endregion

        #region Small Helpers & UI Factories
        private int CountBoughtSpells()
        {
            if (_activeChallenge == null || _activeChallenge.spellShop == null || _draftState == null) return 0;
            int n = 0;
            for (int i = 0; i < _activeChallenge.spellShop.Count; i++) if (_draftState.IsSpellBought(i)) n++;
            return n;
        }

        private int CountBoughtArtifacts()
        {
            if (_activeChallenge == null || _activeChallenge.artifactShop == null || _draftState == null) return 0;
            int n = 0;
            for (int i = 0; i < _activeChallenge.artifactShop.Count; i++) if (_draftState.IsArtifactBought(i)) n++;
            return n;
        }

        /// <summary>
        /// Special rules of a challenge, to go behind its title or budget.
        /// </summary>
        private static string DescribeRules(ChallengeDefinition def, string color)
        {
            string rules = "";
            if (def.balanced) rules += $"   <size=80%><color={color}><b>BALANCED</b></color></size>";
            if (def.rngSeed != 0) rules += $"   <size=80%><color={color}>Seed {def.rngSeed}</color></size>";
            return rules;
        }

        private int CountBoughtSkills()
        {
            if (_activeChallenge == null || _activeChallenge.skillShop == null || _draftState == null) return 0;
            int n = 0;
            for (int i = 0; i < _activeChallenge.skillShop.Count; i++) if (_draftState.IsSkillBought(i)) n++;
            return n;
        }

        private int CountBoughtPerks()
        {
            if (_activeChallenge == null || _activeChallenge.perkShop == null || _draftState == null) return 0;
            int n = 0;
            for (int i = 0; i < _activeChallenge.perkShop.Count; i++) if (_draftState.IsPerkBought(i)) n++;
            return n;
        }

        private static void ApplyWalnutCard(GameObject cardObj, bool isSelected)
        {
            if (cardObj == null) return;

            if (!cardObj.TryGetComponent<Image>(out Image img))
            {
                img = cardObj.AddComponent<Image>();
            }
            img.sprite = null;
            img.type = Image.Type.Simple;
            img.color = isSelected ? WalnutSelectedBg : WalnutCardBg;

            if (!cardObj.TryGetComponent<Outline>(out Outline border))
            {
                border = cardObj.AddComponent<Outline>();
            }
            border.effectColor = isSelected ? SelectedGoldBorder : AntiqueGoldBorder;
            border.effectDistance = new Vector2(1.4f, -1.4f);
        }

        private GameObject CreateShopRowContainer(string name, float height, bool isSelected)
        {
            GameObject row = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            row.transform.SetParent(_shopListContent, false);
            RectTransform rRect = row.GetComponent<RectTransform>();
            rRect.sizeDelta = new Vector2(980f, height);
            rRect.localScale = Vector3.one;

            ApplyWalnutCard(row, isSelected);

            LayoutElement le = row.GetComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;

            return row;
        }

        private void CreateRowIcon(Transform parent, Sprite sprite, float size)
        {
            GameObject frame = new GameObject("IconFrame", typeof(RectTransform), typeof(Image));
            frame.transform.SetParent(parent, false);
            RectTransform fRect = frame.GetComponent<RectTransform>();
            fRect.anchorMin = new Vector2(0f, 0.5f);
            fRect.anchorMax = new Vector2(0f, 0.5f);
            fRect.pivot = new Vector2(0f, 0.5f);
            fRect.anchoredPosition = new Vector2(14f, 0f);
            fRect.sizeDelta = new Vector2(size, size);
            fRect.localScale = Vector3.one;
            MedievalUITheme.ApplyBronzeFrame(frame.GetComponent<Image>());

            GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(frame.transform, false);
            RectTransform iRect = iconObj.GetComponent<RectTransform>();
            iRect.anchorMin = Vector2.zero;
            iRect.anchorMax = Vector2.one;
            iRect.offsetMin = new Vector2(4f, 4f);
            iRect.offsetMax = new Vector2(-4f, -4f);
            iRect.localScale = Vector3.one;
            Image img = iconObj.GetComponent<Image>();
            img.preserveAspect = true;
            if (sprite != null)
            {
                img.sprite = sprite;
                img.color = Color.white;
            }
            else
            {
                img.color = new Color(0.25f, 0.20f, 0.15f, 1f);
            }
        }

        private void CreateEmptyShopNotice(string message)
        {
            GameObject box = new GameObject("EmptyShopNotice", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            box.transform.SetParent(_shopListContent, false);
            RectTransform rect = box.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(960f, 72f);
            rect.localScale = Vector3.one;
            ApplyWalnutCard(box, isSelected: false);
            LayoutElement le = box.GetComponent<LayoutElement>();
            le.minHeight = 72f;
            le.preferredHeight = 72f;

            TextMeshProUGUI lbl = CreateLabel(box.transform, "Notice", message, 16f, CreamMuted, TextAlignmentOptions.Center);
            StretchFull(lbl.GetComponent<RectTransform>());
        }

        private Button CreateTabButton(Transform parent, string name, string labelText, out TextMeshProUGUI lblOut, Action onClick)
        {
            Button btn = CreateIronButton(parent, name, labelText, new Vector2(220f, 44f), primaryAccent: false, destructiveAccent: false);
            lblOut = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (lblOut != null) lblOut.fontSize = 15f;
            btn.onClick.AddListener(() => onClick?.Invoke());
            return btn;
        }

        private Button CreateCompactActionButton(Transform parent, string name, string labelText, Vector2 size, float rightOffsetX, bool primaryAccent, bool destructiveAccent = false)
        {
            Button btn = CreateIronButton(parent, name, labelText, size, primaryAccent, destructiveAccent);
            RectTransform r = btn.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(1f, 0.5f);
            r.anchorMax = new Vector2(1f, 0.5f);
            r.pivot = new Vector2(1f, 0.5f);
            r.anchoredPosition = new Vector2(rightOffsetX, 0f);
            r.sizeDelta = size;
            r.localScale = Vector3.one;
            TextMeshProUGUI lbl = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (lbl != null) lbl.fontSize = 14f;
            return btn;
        }

        private Button CreateTopRightActionButton(Transform parent, string name, string labelText, Vector2 size, float rightOffsetX, float topOffsetY, bool primaryAccent, bool destructiveAccent = false)
        {
            Button btn = CreateIronButton(parent, name, labelText, size, primaryAccent, destructiveAccent);
            RectTransform r = btn.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(1f, 1f);
            r.anchorMax = new Vector2(1f, 1f);
            r.pivot = new Vector2(1f, 1f);
            r.anchoredPosition = new Vector2(rightOffsetX, topOffsetY);
            r.sizeDelta = size;
            r.localScale = Vector3.one;
            TextMeshProUGUI lbl = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (lbl != null) lbl.fontSize = 14f;
            return btn;
        }

        private static Button CreateIronButton(Transform parent, string name, string labelText, Vector2 size, bool primaryAccent, bool destructiveAccent)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            obj.transform.SetParent(parent, false);
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;

            TextMeshProUGUI lbl = CreateLabel(obj.transform, "Label", labelText, 16f, MedievalUITheme.IvoryLight, TextAlignmentOptions.Center);
            StretchFull(lbl.GetComponent<RectTransform>());

            Button btn = obj.GetComponent<Button>();
            MedievalUITheme.ApplyIronButton(btn, lbl, primaryAccent: primaryAccent, destructiveAccent: destructiveAccent);
            return btn;
        }

        private static Button CreateCloseButton(Transform parent, string name, Vector2 topRightOffset)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            obj.transform.SetParent(parent, false);
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = topRightOffset;
            rect.sizeDelta = new Vector2(36f, 36f);
            rect.localScale = Vector3.one;

            Button btn = obj.GetComponent<Button>();
            MedievalUITheme.ApplyCloseButton(btn);
            return btn;
        }

        private static ScrollRect CreateScrollWell(Transform parent, string name, Vector2 offsetMin, Vector2 offsetMax, out Transform contentOut, bool useParchmentInsetWell = true)
        {
            GameObject well = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            well.transform.SetParent(parent, false);
            RectTransform wRect = well.GetComponent<RectTransform>();
            wRect.anchorMin = Vector2.zero;
            wRect.anchorMax = Vector2.one;
            wRect.offsetMin = offsetMin;
            wRect.offsetMax = offsetMax;
            wRect.localScale = Vector3.one;

            Image wImg = well.GetComponent<Image>();
            if (useParchmentInsetWell)
            {
                MedievalUITheme.StyleParchmentInsetBox(wImg);
            }
            else
            {
                wImg.color = new Color(0f, 0f, 0f, 0f);
            }

            GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewport.transform.SetParent(well.transform, false);
            RectTransform vpRect = viewport.GetComponent<RectTransform>();
            vpRect.anchorMin = Vector2.zero;
            vpRect.anchorMax = Vector2.one;
            vpRect.offsetMin = new Vector2(4f, 4f);
            vpRect.offsetMax = new Vector2(-4f, -4f);
            vpRect.localScale = Vector3.one;

            GameObject content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(viewport.transform, false);
            RectTransform cRect = content.GetComponent<RectTransform>();
            cRect.anchorMin = new Vector2(0f, 1f);
            cRect.anchorMax = new Vector2(1f, 1f);
            cRect.pivot = new Vector2(0.5f, 1f);
            cRect.anchoredPosition = Vector2.zero;
            cRect.sizeDelta = Vector2.zero;
            cRect.localScale = Vector3.one;

            ScrollRect sr = well.GetComponent<ScrollRect>();
            sr.viewport = vpRect;
            sr.content = cRect;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 36f;

            contentOut = content.transform;
            return sr;
        }

        private static TextMeshProUGUI CreateLabel(Transform parent, string name, string text, float fontSize, Color color, TextAlignmentOptions alignment)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.transform.SetParent(parent, false);
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.localScale = Vector3.one;

            TextMeshProUGUI tmp = obj.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void StretchFull(RectTransform rect)
        {
            if (rect == null) return;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
        }

        private static void ClearChildren(Transform parent)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Destroy(parent.GetChild(i).gameObject);
            }
        }
        #endregion
    }
}
