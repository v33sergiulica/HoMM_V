using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using System.Collections.Generic;
using HommClone.Turns;
using HommClone.Creatures;
using HommClone.Spells;

namespace HommClone.UI
{
    /// <summary>
    /// Procedurally instantiates and manages the HoMM V-inspired battle UI HUD
    /// (Bottom-center ATB initiative bar with 3D headshot portraits, docked Hero summary pill,
    /// Wait/Defend/Spells controls, top Turn/Round banner, clamped hover tooltips,
    /// Spellbook/Unit/Hero modals, and floating combat text).
    /// </summary>
    public class BattleUIManager : MonoBehaviour
    {
        private static BattleUIManager _activeInstance;

        private TurnManager _turnManager;

        [Header("UI Styling Colors")]
        [SerializeField] private Color player1Color = new Color(0.2f, 0.4f, 0.8f, 0.8f); // Soft Blue
        [SerializeField] private Color player2Color = new Color(0.8f, 0.2f, 0.2f, 0.8f); // Soft Red
        [SerializeField] private Color activeFrameColor = new Color(1.0f, 0.9f, 0.0f, 1.0f); // Gold highlight outline

        private GameObject _canvasObj;
        private Canvas _hudCanvas;
        private GameObject _bottomCommandDock;
        private GameObject _bottomRightActionDock;
        private GameObject _topBannerObj;
        private RectTransform _activeCardSlot;
        private RectTransform _timelineFrameRect;
        private RectTransform _timelinePanel;
        private Button _waitButton;
        private Button _defendButton;
        private Button _spellsButton;
        private TextMeshProUGUI _waitBtnLabel;
        private TextMeshProUGUI _defendBtnLabel;
        private TextMeshProUGUI _spellsBtnLabel;

        // Phase 6: HoMM V Combat Log Strip + Expandable Drawer
        private const int MaxCombatLogEntries = 60;
        private GameObject _combatLogBar;
        private TextMeshProUGUI _combatLogLatestText;
        private Button _combatLogToggleBtn;
        private TextMeshProUGUI _combatLogToggleLabel;
        private GameObject _combatLogDrawer;
        private ScrollRect _combatLogScrollRect;
        private TextMeshProUGUI _combatLogDrawerText;
        private readonly List<string> _combatLogEntries = new List<string>();
        private bool _isCombatLogExpanded = false;

        // Phase 6: Bottom-Right Auto-Combat Toggle Bar (PvE only)
        private GameObject _autoCombatDock;
        private Button _autoCombatButton;
        private TextMeshProUGUI _autoCombatBtnLabel;
        private GameObject _spellBookPanel;
        private GameObject _unitInfoPanel;
        private GameObject _heroInfoPanel;
        private TextMeshProUGUI _activeUnitLabel;
        private TextMeshProUGUI _roundBadgeLabel;

        // Docked Hero Summary Pill (left of ATB bar)
        private GameObject _heroSummaryPillObj;
        private Image _heroSummaryPortrait;
        private TextMeshProUGUI _heroSummaryNameText;
        private TextMeshProUGUI _heroSummaryStatsText;
        private Heroes.Hero _displayedDockHero;

        private List<GameObject> _timelineCards = new List<GameObject>();

        private RectTransform _tooltipPanel;
        private TextMeshProUGUI _tooltipText;
        private Material _tooltipOutlineMat;
        private bool _isShowingCombatLogHoverPreview = false;

        private CreatureStack _inspectedStack;
        private CreatureStack _hoveredTimelineStack;

        // Accurate HoMM V ATB cycle round tracking (10 ATB ticks = 1 standard Initiative-10 round)
        private int _combatRound = 1;
        private float _accumulatedAtbTicks = 0f;
        private readonly Dictionary<ITimelineParticipant, float> _lastSeenAtb = new Dictionary<ITimelineParticipant, float>();
        private bool _wasInCombatState = false;

        public CreatureStack InspectedStack
        {
            get
            {
                if (_inspectedStack == null || _inspectedStack.IsDead || (_unitInfoPanel != null && !_unitInfoPanel.activeSelf))
                {
                    _inspectedStack = null;
                }
                return _inspectedStack;
            }
            private set => _inspectedStack = value;
        }

        public CreatureStack HoveredTimelineStack
        {
            get
            {
                if (_hoveredTimelineStack == null || _hoveredTimelineStack.IsDead)
                {
                    _hoveredTimelineStack = null;
                }
                return _hoveredTimelineStack;
            }
            private set => _hoveredTimelineStack = value;
        }

        // Phase 6D: Open Parchment Grimoire Spellbook State & Static Procedural Sprites
        private int _spellBookPageIndex = 0;
        private string _hoveredSpellTooltipContent = null;
        private GameObject _spellTargetingHintBar;
        private TextMeshProUGUI _spellTargetingHintText;
        private static Sprite _grimoireCoverSprite;
        private static Sprite _grimoireSpineSprite;
        private static Sprite _grimoireLeftPageSprite;
        private static Sprite _grimoireRightPageSprite;
        private static Sprite _grimoireManaBookmarkSprite;
        private static Sprite _grimoireCloseBtnSprite;
        private static readonly Dictionary<string, Sprite> _grimoireRibbonCache = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, Sprite> _proceduralSpellIconCache = new Dictionary<string, Sprite>();

        public bool IsSpellBookOpen => _spellBookPanel != null && _spellBookPanel.activeSelf;

        private void Update()
        {
            if (IsSpellBookOpen)
            {
                if (UnityEngine.InputSystem.Keyboard.current != null &&
                    UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame)
                {
                    HideSpellBook();
                    MedievalUITheme.ConsumeEscapeThisFrame();
                    return;
                }

                if (!string.IsNullOrEmpty(_hoveredSpellTooltipContent) &&
                    UnityEngine.InputSystem.Mouse.current != null)
                {
                    ShowHoverTooltip(UnityEngine.InputSystem.Mouse.current.position.ReadValue(), _hoveredSpellTooltipContent);
                }
            }
        }

        private void Awake()
        {
            _activeInstance = this;
        }

        private void Start()
        {
            _activeInstance = this;
            _turnManager = FindFirstObjectByType<TurnManager>();
            if (_turnManager != null)
            {
                _turnManager.OnTurnChanged += RefreshUI;
            }

            CreateHUD();
            RefreshUI();
        }

        private void OnDestroy()
        {
            if (_tooltipOutlineMat != null)
            {
                Destroy(_tooltipOutlineMat);
                _tooltipOutlineMat = null;
            }
            if (_activeInstance == this)
            {
                _activeInstance = null;
            }
            if (_turnManager != null)
            {
                _turnManager.OnTurnChanged -= RefreshUI;
            }
        }

        public static string FormatParticipantTag(string participantName, int playerIndex)
        {
            string safeName = MedievalUITheme.SanitizeAscii(string.IsNullOrEmpty(participantName) ? "Unit" : participantName);
            string hex = (playerIndex == 1) ? MedievalUITheme.HexAzure : MedievalUITheme.HexCrimson;
            return $"<color={hex}><b>{safeName}</b></color>";
        }

        public static void LogCombatEvent(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            BattleUIManager ui = _activeInstance != null ? _activeInstance : FindFirstObjectByType<BattleUIManager>();
            if (ui != null)
            {
                ui.AddCombatLogEntry(message);
            }
        }

        public void AddCombatLogEntry(string message)
        {
            if (string.IsNullOrEmpty(message)) return;

            string safeMsg = MedievalUITheme.SanitizeAscii(message);
            string formatted = $"<color={MedievalUITheme.HexMuted}>[R{_combatRound}]</color> {safeMsg}";

            _combatLogEntries.Add(formatted);
            while (_combatLogEntries.Count > MaxCombatLogEntries)
            {
                _combatLogEntries.RemoveAt(0);
            }

            _isShowingCombatLogHoverPreview = false;
            if (_combatLogLatestText != null)
            {
                _combatLogLatestText.text = formatted;
            }

            UpdateCombatLogToggleLabel();
            RefreshCombatLogDrawerContent();
        }

        /// <summary>
        /// Temporarily displays a HoMM V-style attack/damage preview in the bottom combat log bar
        /// without appending it to the permanent combat log history.
        /// </summary>
        public void SetCombatLogHoverPreview(string previewMessage)
        {
            if (string.IsNullOrEmpty(previewMessage))
            {
                ClearCombatLogHoverPreview();
                return;
            }

            _isShowingCombatLogHoverPreview = true;
            if (_combatLogLatestText != null)
            {
                _combatLogLatestText.text = MedievalUITheme.SanitizeAscii(previewMessage);
            }
        }

        /// <summary>
        /// Restores the latest real combat log line in the bottom bar when the cursor leaves a target.
        /// </summary>
        public void ClearCombatLogHoverPreview()
        {
            if (!_isShowingCombatLogHoverPreview) return;
            _isShowingCombatLogHoverPreview = false;

            if (_combatLogLatestText == null) return;
            if (_combatLogEntries.Count > 0)
            {
                _combatLogLatestText.text = _combatLogEntries[_combatLogEntries.Count - 1];
            }
            else
            {
                _combatLogLatestText.text = $"<color={MedievalUITheme.HexMuted}>Battle log ready...</color>";
            }
        }

        private void ClearCombatLog()
        {
            _combatLogEntries.Clear();
            SetCombatLogExpanded(false);

            if (_combatLogLatestText != null)
            {
                _combatLogLatestText.text = $"<color={MedievalUITheme.HexMuted}>Battle log ready...</color>";
            }
            if (_combatLogDrawerText != null)
            {
                _combatLogDrawerText.text = $"<color={MedievalUITheme.HexMuted}>No combat events recorded yet.</color>";
            }
            UpdateCombatLogToggleLabel();
        }

        private void ToggleCombatLogDrawer()
        {
            SetCombatLogExpanded(!_isCombatLogExpanded);
        }

        private void SetCombatLogExpanded(bool expanded)
        {
            _isCombatLogExpanded = expanded;
            if (_combatLogDrawer != null)
            {
                _combatLogDrawer.SetActive(expanded);
                if (expanded)
                {
                    _combatLogDrawer.transform.SetAsLastSibling();
                    RefreshCombatLogDrawerContent();
                }
            }
            UpdateCombatLogToggleLabel();
        }

        private void UpdateCombatLogToggleLabel()
        {
            if (_combatLogToggleLabel == null) return;
            _combatLogToggleLabel.text = _isCombatLogExpanded
                ? "<b>LOG (v)</b>"
                : $"<b>LOG ({_combatLogEntries.Count}) ^</b>";
        }

        private void RefreshCombatLogDrawerContent()
        {
            if (_combatLogDrawerText == null) return;

            if (_combatLogEntries.Count == 0)
            {
                _combatLogDrawerText.text = $"<color={MedievalUITheme.HexMuted}>No combat events recorded yet.</color>";
            }
            else
            {
                _combatLogDrawerText.text = string.Join("\n", _combatLogEntries);
            }

            if (_combatLogDrawer != null && _combatLogDrawer.activeInHierarchy && _combatLogScrollRect != null)
            {
                Canvas.ForceUpdateCanvases();
                _combatLogScrollRect.verticalNormalizedPosition = 0f;
            }
        }

        /// <summary>
        /// Refreshes the active unit indicator, ATB timeline initiative bar, Hero summary pill, and action button interactability.
        /// </summary>
        public void RefreshUI()
        {
            // Keep Combat HUD strictly hidden during Lobby / Deployment so it never overlaps Deployment HUD
            var setup = FindFirstObjectByType<HommClone.Turns.BattleSetupManager>();
            bool inCombat = (setup == null || setup.CurrentState == HommClone.Turns.BattleSetupManager.SetupState.Combat);
            if (!inCombat)
            {
                _wasInCombatState = false;
                ResetRoundTracking();
                ClearCombatLog();
                HoveredTimelineStack = null;
                InspectedStack = null;
                HideHoverTooltip();
                HideSpellBook();
                if (_autoCombatDock != null) _autoCombatDock.SetActive(false);
                if (_combatLogBar != null) _combatLogBar.SetActive(false);
                if (_canvasObj != null) _canvasObj.SetActive(false);
                return;
            }

            if (!_wasInCombatState)
            {
                _wasInCombatState = true;
                ResetRoundTracking();
                ClearCombatLog();
                AddCombatLogEntry($"<color={MedievalUITheme.HexGold}>Combat started</color> -- Round 1.");
            }

            if (_canvasObj != null) _canvasObj.SetActive(true);
            bool spellBookOpen = IsSpellBookOpen;
            if (_bottomCommandDock != null) _bottomCommandDock.SetActive(!spellBookOpen);
            if (_bottomRightActionDock != null) _bottomRightActionDock.SetActive(!spellBookOpen);
            if (_combatLogBar != null) _combatLogBar.SetActive(!spellBookOpen);
            if (_topBannerObj != null) _topBannerObj.SetActive(!spellBookOpen);

            if (_turnManager == null) return;

            UpdateCombatRoundTracker();

            if (_roundBadgeLabel != null)
            {
                _roundBadgeLabel.text = $"<color={MedievalUITheme.HexGold}><b>ROUND {_combatRound}</b></color>";
            }

            // 1. Update Active Participant Banner and Action Controls
            Turns.ITimelineParticipant active = _turnManager.ActiveUnit;
            if (_activeUnitLabel != null)
            {
                if (active != null)
                {
                    string colorHex = (active.PlayerIndex == 1) ? "66B2FF" : "FF6666";
                    string cleanName = MedievalUITheme.SanitizeAscii(active.Name);
                    string activeText = $"<color=#{colorHex}><b>{cleanName}</b></color> <color={MedievalUITheme.HexMuted}>(P{active.PlayerIndex})</color>";

                    bool isCaster = false;

                    if (active is Heroes.Hero hero)
                    {
                        activeText = $"<color=#{colorHex}><b>{cleanName}</b></color> <color={MedievalUITheme.HexGold}>[HERO]</color>";
                        isCaster = hero.Spells != null && hero.Spells.Count > 0 && hero.MaxMana > 0;
                        activeText += $"  |  <color={MedievalUITheme.HexAzure}>MP {hero.CurrentMana}/{hero.MaxMana}</color>";
                    }
                    else if (active is CreatureStack stack)
                    {
                        if (stack.Data != null && stack.Data.IsRanged)
                        {
                            activeText += $"  |  <color={MedievalUITheme.HexIvory}>Ammo {stack.CurrentAmmo}/{stack.Data.MaxAmmo}</color>";
                            if (stack.IsBlocked())
                            {
                                activeText += $" <color={MedievalUITheme.HexCrimson}><b>(BLOCKED)</b></color>";
                            }
                        }

                        isCaster = stack.IsSpellCaster;

                        if (isCaster)
                        {
                            activeText += $"  |  <color={MedievalUITheme.HexAzure}>MP {stack.CurrentMana}/{stack.MaxMana}</color>";
                        }
                    }

                    var gdm = HommClone.World.GameDataManager.GetOrCreateInstance();
                    var net = Network.GameNetManager.Instance;
                    bool isHumanControlled = false;

                    if (net != null && net.IsConnected)
                    {
                        isHumanControlled = (active.PlayerIndex == net.LocalPlayerIndex);
                        if (!isHumanControlled)
                        {
                            activeText += $"  <color={MedievalUITheme.HexBronze}>(Opponent's Turn...)</color>";
                        }
                    }
                    else
                    {
                        var aiManager = FindFirstObjectByType<AI.BattleAIManager>();
                        bool isPvP = (setup != null)
                            ? setup.IsPVP
                            : (gdm != null && gdm.isPvPBattle && gdm.gameMode != HommClone.World.GameDataManager.GameMode.QuickDuel);
                        bool isAiControlled = !isPvP && aiManager != null && aiManager.IsPlayerControlledByAI(active.PlayerIndex);
                        isHumanControlled = isPvP || (active.PlayerIndex == 1 && !isAiControlled);
                        if (isAiControlled)
                        {
                            activeText += (active.PlayerIndex == 1)
                                ? $"  <color={MedievalUITheme.HexGold}>(Auto-Combat...)</color>"
                                : $"  <color={MedievalUITheme.HexBronze}>(Enemy Turn...)</color>";
                        }
                    }

                    _activeUnitLabel.text = activeText;

                    SetActionButtonInteractable(_waitButton, _waitBtnLabel, isHumanControlled);
                    SetActionButtonInteractable(_defendButton, _defendBtnLabel, isHumanControlled);
                    SetActionButtonInteractable(_spellsButton, _spellsBtnLabel, isHumanControlled && isCaster);
                    if (!isHumanControlled || !isCaster)
                    {
                        HideSpellBook();
                        HideSpellTargetingHint();
                    }
                    RefreshAutoCombatToggleUI(isBattleOver: false);
                }
                else
                {
                    _activeUnitLabel.text = $"<color={MedievalUITheme.HexMuted}>Preparing battlefield initiative...</color>";
                    SetActionButtonInteractable(_waitButton, _waitBtnLabel, false);
                    SetActionButtonInteractable(_defendButton, _defendBtnLabel, false);
                    SetActionButtonInteractable(_spellsButton, _spellsBtnLabel, false);
                    HideSpellBook();
                    HideSpellTargetingHint();
                    RefreshAutoCombatToggleUI(isBattleOver: true);
                }
            }

            // 2. Align Bottom-Left group (Hero summary pill omitted for clean HoMM V ATB strip)
            RefreshHeroSummaryPill(active);
            LayoutBottomLeftDock();

            // 3. Rebuild Active Portrait (Index 0 -> 148x148) + 10-Card ATB Timeline Strip (Indices 1..10 -> 92x92)
            HoveredTimelineStack = null;
            if (_inspectedStack == null || _inspectedStack.IsDead)
            {
                InspectedStack = null;
            }
            for (int i = 0; i < _timelineCards.Count; i++)
            {
                if (_timelineCards[i] != null) Destroy(_timelineCards[i]);
            }
            _timelineCards.Clear();

            var nextTurns = _turnManager.PredictFutureTimeline(11);
            for (int i = 0; i < nextTurns.Count; i++)
            {
                Turns.ITimelineParticipant participant = nextTurns[i];
                if (participant == null) continue;

                bool isActiveCard = (i == 0);
                float cardSize = isActiveCard ? 148f : 92f;
                Transform cardParent = (isActiveCard && _activeCardSlot != null) ? (Transform)_activeCardSlot : (Transform)_timelinePanel;
                if (cardParent == null) continue;

                GameObject cardObj = BuildATBPortraitCard(participant, i, cardSize, isActiveCard, cardParent);
                _timelineCards.Add(cardObj);
            }
        }

        private void ResetRoundTracking()
        {
            _combatRound = 1;
            _accumulatedAtbTicks = 0f;
            _lastSeenAtb.Clear();
        }

        private void UpdateCombatRoundTracker()
        {
            if (_turnManager == null || _turnManager.ActiveParticipants == null) return;

            var participants = _turnManager.ActiveParticipants;
            if (_lastSeenAtb.Count == 0)
            {
                for (int i = 0; i < participants.Count; i++)
                {
                    var p = participants[i];
                    if (p != null && !p.IsDead) _lastSeenAtb[p] = p.ATB;
                }
                _combatRound = 1;
                return;
            }

            // Estimate elapsed ATB ticks from any surviving non-reset participant whose ATB increased
            float estimatedTicks = 0f;
            bool foundSample = false;
            for (int i = 0; i < participants.Count; i++)
            {
                var p = participants[i];
                if (p == null || p.IsDead) continue;
                if (_lastSeenAtb.TryGetValue(p, out float prevAtb))
                {
                    float deltaAtb = p.ATB - prevAtb;
                    if (deltaAtb > 0.05f && p.Initiative > 0.01f)
                    {
                        float ticks = deltaAtb / p.Initiative;
                        if (!foundSample || ticks < estimatedTicks)
                        {
                            estimatedTicks = ticks;
                            foundSample = true;
                        }
                    }
                }
            }

            if (foundSample && estimatedTicks > 0f && estimatedTicks < 50f)
            {
                _accumulatedAtbTicks += estimatedTicks;
                _combatRound = 1 + Mathf.FloorToInt(_accumulatedAtbTicks / 10f);
            }

            _lastSeenAtb.Clear();
            for (int i = 0; i < participants.Count; i++)
            {
                var p = participants[i];
                if (p != null && !p.IsDead) _lastSeenAtb[p] = p.ATB;
            }
        }

        private void RefreshHeroSummaryPill(ITimelineParticipant active)
        {
            if (_heroSummaryPillObj == null) return;

            Heroes.Hero targetHero = ResolveDockHero(active);
            _displayedDockHero = targetHero;

            if (targetHero == null)
            {
                _heroSummaryPillObj.SetActive(false);
                return;
            }

            _heroSummaryPillObj.SetActive(true);

            var heroData = ResolveHeroData(targetHero.PlayerIndex);
            Sprite heroSprite = ResolveHeroPortrait(targetHero, heroData);
            if (_heroSummaryPortrait != null)
            {
                _heroSummaryPortrait.sprite = heroSprite;
                _heroSummaryPortrait.color = heroSprite != null ? Color.white : new Color(0.25f, 0.25f, 0.28f, 1f);
                _heroSummaryPortrait.gameObject.SetActive(heroSprite != null);
            }

            string cleanName = MedievalUITheme.SanitizeAscii(targetHero.Name);
            string teamHex = targetHero.PlayerIndex == 1 ? MedievalUITheme.HexAzure : MedievalUITheme.HexCrimson;
            if (_heroSummaryNameText != null)
            {
                _heroSummaryNameText.text = $"<color={teamHex}><b>{cleanName}</b></color>";
            }

            if (_heroSummaryStatsText != null)
            {
                _heroSummaryStatsText.text =
                    $"<color={MedievalUITheme.HexAzure}><b>MP: {targetHero.CurrentMana}/{targetHero.MaxMana}</b></color>\n" +
                    $"<color={MedievalUITheme.HexIvory}>A:{targetHero.Attack} D:{targetHero.Defense} SP:{targetHero.SpellPower}</color>";
            }
        }

        private Heroes.Hero ResolveDockHero(ITimelineParticipant active)
        {
            int preferredPlayer = 1;
            var net = Network.GameNetManager.Instance;
            var gdm = HommClone.World.GameDataManager.Instance;
            if (net != null && net.IsConnected)
            {
                preferredPlayer = net.LocalPlayerIndex;
            }
            else if (gdm != null && gdm.isPvPBattle && active != null)
            {
                preferredPlayer = active.PlayerIndex;
            }

            Heroes.Hero fallbackHero = null;
            if (_turnManager != null && _turnManager.ActiveParticipants != null)
            {
                for (int i = 0; i < _turnManager.ActiveParticipants.Count; i++)
                {
                    if (_turnManager.ActiveParticipants[i] is Heroes.Hero h && h != null)
                    {
                        if (h.PlayerIndex == preferredPlayer) return h;
                        if (fallbackHero == null) fallbackHero = h;
                    }
                }
            }

            var sceneHeroes = FindObjectsByType<Heroes.Hero>(FindObjectsSortMode.None);
            for (int i = 0; i < sceneHeroes.Length; i++)
            {
                var h = sceneHeroes[i];
                if (h == null) continue;
                if (h.PlayerIndex == preferredPlayer) return h;
                if (fallbackHero == null) fallbackHero = h;
            }
            return fallbackHero;
        }

        private void LayoutBottomLeftDock()
        {
            float cursorX = 0f;

            if (_activeCardSlot != null)
            {
                _activeCardSlot.anchoredPosition = new Vector2(cursorX, 0f);
                _activeCardSlot.sizeDelta = new Vector2(148f, 148f);
                cursorX += 148f + 12f;
            }

            if (_timelineFrameRect != null)
            {
                _timelineFrameRect.anchoredPosition = new Vector2(cursorX, 0f);
                _timelineFrameRect.sizeDelta = new Vector2(1044f, 122f);
                cursorX += 1044f;
            }

            if (_bottomCommandDock != null)
            {
                RectTransform dockRect = _bottomCommandDock.GetComponent<RectTransform>();
                if (dockRect != null)
                {
                    dockRect.sizeDelta = new Vector2(cursorX, 148f);
                }
            }
        }

        private GameObject BuildATBPortraitCard(ITimelineParticipant participant, int index, float cardSize, bool isActiveCard, Transform parent)
        {
            Color teamTint = (participant.PlayerIndex == 1) ? player1Color : player2Color;
            Color teamSolid = new Color(teamTint.r, teamTint.g, teamTint.b, 1f);
            Color baseBorderColor = isActiveCard ? activeFrameColor : teamSolid;

            GameObject cardObj = new GameObject($"Card_{index}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            cardObj.transform.SetParent(parent, false);

            RectTransform cardRect = cardObj.GetComponent<RectTransform>();
            if (isActiveCard)
            {
                cardRect.anchorMin = new Vector2(0.5f, 0.5f);
                cardRect.anchorMax = new Vector2(0.5f, 0.5f);
                cardRect.pivot = new Vector2(0.5f, 0.5f);
                cardRect.anchoredPosition = Vector2.zero;
            }
            cardRect.sizeDelta = new Vector2(cardSize, cardSize);

            LayoutElement le = cardObj.GetComponent<LayoutElement>();
            le.minWidth = cardSize;
            le.preferredWidth = cardSize;
            le.minHeight = cardSize;
            le.preferredHeight = cardSize;

            // Outer Frame Image (Gold for Active Unit, Team Color for Upcoming Cards)
            Image frameImg = cardObj.GetComponent<Image>();
            frameImg.color = baseBorderColor;

            Outline outerGlow = cardObj.AddComponent<Outline>();
            outerGlow.effectColor = isActiveCard
                ? new Color(activeFrameColor.r, activeFrameColor.g, activeFrameColor.b, 0.95f)
                : new Color(0f, 0f, 0f, 0.85f);
            outerGlow.effectDistance = isActiveCard ? new Vector2(2.8f, -2.8f) : new Vector2(1.5f, -1.5f);

            // Inner Team Rim + Dark Portrait Well
            float framePad = isActiveCard ? 4f : 2.5f;
            GameObject wellObj = new GameObject("PortraitWell", typeof(RectTransform), typeof(Image));
            wellObj.transform.SetParent(cardObj.transform, false);
            RectTransform wellRect = wellObj.GetComponent<RectTransform>();
            wellRect.anchorMin = Vector2.zero;
            wellRect.anchorMax = Vector2.one;
            wellRect.offsetMin = new Vector2(framePad, framePad);
            wellRect.offsetMax = new Vector2(-framePad, -framePad);

            Image wellImg = wellObj.GetComponent<Image>();
            wellImg.color = new Color(0.08f, 0.07f, 0.06f, 1f);
            wellImg.raycastTarget = false;

            if (isActiveCard)
            {
                Outline innerTeamRim = wellObj.AddComponent<Outline>();
                innerTeamRim.effectColor = teamSolid;
                innerTeamRim.effectDistance = new Vector2(2f, -2f);
            }

            Sprite portrait = ResolveParticipantPortrait(participant);
            if (portrait != null)
            {
                GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconObj.transform.SetParent(wellObj.transform, false);
                RectTransform iconRect = iconObj.GetComponent<RectTransform>();
                iconRect.anchorMin = Vector2.zero;
                iconRect.anchorMax = Vector2.one;
                iconRect.offsetMin = new Vector2(1.5f, 1.5f);
                iconRect.offsetMax = new Vector2(-1.5f, -1.5f);

                Image iconImg = iconObj.GetComponent<Image>();
                iconImg.sprite = portrait;
                iconImg.preserveAspect = true;
                iconImg.color = Color.white;
                iconImg.raycastTarget = false;
            }
            else
            {
                GameObject textObj = new GameObject("FallbackText", typeof(RectTransform), typeof(TextMeshProUGUI));
                textObj.transform.SetParent(wellObj.transform, false);
                StretchFull(textObj.GetComponent<RectTransform>());
                TextMeshProUGUI txt = textObj.GetComponent<TextMeshProUGUI>();
                txt.alignment = TextAlignmentOptions.Center;
                txt.fontSize = isActiveCard ? 16f : 13f;
                txt.color = MedievalUITheme.IvoryLight;
                txt.raycastTarget = false;
                string shortName = MedievalUITheme.SanitizeAscii(participant.Name);
                if (shortName.Length > 10) shortName = shortName.Substring(0, 9) + ".";
                txt.text = $"<b>{shortName}</b>";
            }

            if (participant is CreatureStack stack)
            {
                // Bottom-Right Stack Count Pill
                CreateCardBadgePill(
                    cardObj.transform,
                    "CountPill",
                    stack.Count.ToString(),
                    anchorMin: new Vector2(1f, 0f),
                    anchorMax: new Vector2(1f, 0f),
                    pivot: new Vector2(1f, 0f),
                    anchoredPos: isActiveCard ? new Vector2(-5f, 5f) : new Vector2(-4f, 4f),
                    size: isActiveCard ? new Vector2(62f, 30f) : new Vector2(48f, 25f),
                    bgColor: new Color(0.05f, 0.05f, 0.06f, 0.92f),
                    textColor: Color.white,
                    fontSize: isActiveCard ? 20f : 17f,
                    alignment: TextAlignmentOptions.MidlineRight);

                // Bottom-Left Ammo Pill for ranged shooters
                if (stack.Data != null && stack.Data.IsRanged)
                {
                    CreateCardBadgePill(
                        cardObj.transform,
                        "AmmoPill",
                        $"A:{stack.CurrentAmmo}",
                        anchorMin: new Vector2(0f, 0f),
                        anchorMax: new Vector2(0f, 0f),
                        pivot: new Vector2(0f, 0f),
                        anchoredPos: isActiveCard ? new Vector2(5f, 5f) : new Vector2(4f, 4f),
                        size: isActiveCard ? new Vector2(48f, 24f) : new Vector2(38f, 20f),
                        bgColor: new Color(0.10f, 0.14f, 0.18f, 0.88f),
                        textColor: MedievalUITheme.IvoryLight,
                        fontSize: isActiveCard ? 14f : 12f,
                        alignment: TextAlignmentOptions.Center);
                }

                // Top-Left Defend / Wait status indicator pip
                bool isDefending = (stack.LastAction == CreatureStack.StackLastActionType.Defend);
                bool isWaiting = (!isActiveCard && stack.ATB >= 49.5f && stack.ATB <= 52.5f && stack.LastAction != CreatureStack.StackLastActionType.Defend);
                if (isDefending)
                {
                    CreateCardBadgePill(
                        cardObj.transform,
                        "DefendPip",
                        "DEF",
                        anchorMin: new Vector2(0f, 1f),
                        anchorMax: new Vector2(0f, 1f),
                        pivot: new Vector2(0f, 1f),
                        anchoredPos: isActiveCard ? new Vector2(5f, -5f) : new Vector2(4f, -4f),
                        size: isActiveCard ? new Vector2(46f, 22f) : new Vector2(38f, 18f),
                        bgColor: new Color(0.10f, 0.30f, 0.58f, 0.94f),
                        textColor: MedievalUITheme.IvoryLight,
                        fontSize: isActiveCard ? 12f : 11f,
                        alignment: TextAlignmentOptions.Center);
                }
                else if (isWaiting)
                {
                    CreateCardBadgePill(
                        cardObj.transform,
                        "WaitPip",
                        "WAIT",
                        anchorMin: new Vector2(0f, 1f),
                        anchorMax: new Vector2(0f, 1f),
                        pivot: new Vector2(0f, 1f),
                        anchoredPos: isActiveCard ? new Vector2(5f, -5f) : new Vector2(4f, -4f),
                        size: isActiveCard ? new Vector2(54f, 22f) : new Vector2(44f, 18f),
                        bgColor: new Color(0.46f, 0.32f, 0.08f, 0.94f),
                        textColor: MedievalUITheme.GoldHighlight,
                        fontSize: isActiveCard ? 12f : 11f,
                        alignment: TextAlignmentOptions.Center);
                }

                AttachTimelineCardInteraction(cardObj, stack, frameImg, baseBorderColor);
            }
            else if (participant is Heroes.Hero hero)
            {
                // Gold HERO Crest Pill along bottom
                CreateCardBadgePill(
                    cardObj.transform,
                    "HeroPill",
                    "HERO",
                    anchorMin: new Vector2(0.5f, 0f),
                    anchorMax: new Vector2(0.5f, 0f),
                    pivot: new Vector2(0.5f, 0f),
                    anchoredPos: isActiveCard ? new Vector2(0f, 5f) : new Vector2(0f, 4f),
                    size: isActiveCard ? new Vector2(132f, 28f) : new Vector2(80f, 22f),
                    bgColor: new Color(0.38f, 0.24f, 0.06f, 0.94f),
                    textColor: MedievalUITheme.GoldHighlight,
                    fontSize: isActiveCard ? 16f : 13f,
                    alignment: TextAlignmentOptions.Center);

                AttachHeroTimelineCardInteraction(cardObj, hero, frameImg, baseBorderColor);
            }

            return cardObj;
        }

        private static void CreateCardBadgePill(
            Transform parent,
            string objName,
            string text,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 size,
            Color bgColor,
            Color textColor,
            float fontSize,
            TextAlignmentOptions alignment)
        {
            GameObject pillObj = new GameObject(objName, typeof(RectTransform), typeof(Image));
            pillObj.transform.SetParent(parent, false);
            RectTransform rt = pillObj.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image bg = pillObj.GetComponent<Image>();
            bg.color = bgColor;
            bg.raycastTarget = false;

            GameObject txtObj = new GameObject("Txt", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(pillObj.transform, false);
            StretchFull(txtObj.GetComponent<RectTransform>());
            TextMeshProUGUI tmp = txtObj.GetComponent<TextMeshProUGUI>();
            tmp.text = $"<b>{text}</b>";
            tmp.fontSize = fontSize;
            tmp.color = textColor;
            tmp.alignment = alignment;
            tmp.margin = new Vector4(2f, 0f, 3f, 0f);
            tmp.raycastTarget = false;
        }

        private Sprite ResolveParticipantPortrait(ITimelineParticipant participant)
        {
            if (participant is CreatureStack stack)
            {
                if (stack.Data != null)
                {
                    Sprite portrait = MedievalUITheme.LoadRealCreaturePortrait(stack.Data);
                    if (portrait != null) return portrait;
                }
                return stack.Icon;
            }
            if (participant is Heroes.Hero hero)
            {
                var heroData = ResolveHeroData(hero.PlayerIndex);
                return ResolveHeroPortrait(hero, heroData);
            }
            return participant != null ? participant.Icon : null;
        }

        private static World.HeroData ResolveHeroData(int playerIndex)
        {
            var gameData = HommClone.World.GameDataManager.GetOrCreateInstance();
            if (gameData == null) return null;
            if (gameData.isPvPBattle)
            {
                return (playerIndex == 1) ? gameData.player1Hero : gameData.player2Hero;
            }
            return (playerIndex == 1) ? gameData.GetActiveHero() : gameData.player2Hero;
        }

        private static Sprite ResolveHeroPortrait(Heroes.Hero hero, World.HeroData heroData)
        {
            if (heroData != null)
            {
                Sprite fromData = MedievalUITheme.GetHeroPortraitOrDefault(heroData);
                if (fromData != null) return fromData;
            }
            if (hero != null && hero.Icon != null) return hero.Icon;
            return MedievalUITheme.GetHeroPortraitOrDefault((Sprite)null, Faction.Haven);
        }

        private void AttachTimelineCardInteraction(GameObject cardObj, CreatureStack timelineStack, Image frameImg, Color defaultBorderColor)
        {
            if (cardObj == null || timelineStack == null) return;

            EventTrigger trigger = cardObj.AddComponent<EventTrigger>();

            EventTrigger.Entry enterEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enterEntry.callback.AddListener(_ =>
            {
                if (timelineStack != null && !timelineStack.IsDead)
                {
                    HoveredTimelineStack = timelineStack;
                    if (frameImg != null) frameImg.color = MedievalUITheme.GoldHighlight;
                }
            });
            trigger.triggers.Add(enterEntry);

            EventTrigger.Entry exitEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exitEntry.callback.AddListener(_ =>
            {
                if (_hoveredTimelineStack == timelineStack)
                {
                    HoveredTimelineStack = null;
                }
                if (frameImg != null) frameImg.color = defaultBorderColor;
            });
            trigger.triggers.Add(exitEntry);

            EventTrigger.Entry clickEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            clickEntry.callback.AddListener(baseData =>
            {
                if (baseData is PointerEventData ped &&
                    ped.button == PointerEventData.InputButton.Right &&
                    timelineStack != null && !timelineStack.IsDead)
                {
                    ShowUnitInfoPanel(timelineStack);
                }
            });
            trigger.triggers.Add(clickEntry);
        }

        private void AttachHeroTimelineCardInteraction(GameObject cardObj, Heroes.Hero hero, Image frameImg, Color defaultBorderColor)
        {
            if (cardObj == null || hero == null) return;

            EventTrigger trigger = cardObj.AddComponent<EventTrigger>();

            EventTrigger.Entry enterEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enterEntry.callback.AddListener(_ =>
            {
                if (frameImg != null) frameImg.color = MedievalUITheme.GoldHighlight;
            });
            trigger.triggers.Add(enterEntry);

            EventTrigger.Entry exitEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exitEntry.callback.AddListener(_ =>
            {
                if (frameImg != null) frameImg.color = defaultBorderColor;
            });
            trigger.triggers.Add(exitEntry);

            EventTrigger.Entry clickEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            clickEntry.callback.AddListener(baseData =>
            {
                if (baseData is PointerEventData ped && ped.button == PointerEventData.InputButton.Right && hero != null)
                {
                    ShowHeroInfoPanel(hero);
                }
            });
            trigger.triggers.Add(clickEntry);
        }

        /// <summary>
        /// Procedurally instantiates the HoMM V Canvas overlay hierarchy, Bottom Command Dock,
        /// Top Turn/Round Banner, and Clamped Hover Tooltip at startup.
        /// </summary>
        private void CreateHUD()
        {
            // Create root Canvas with responsive 1920x1080 CanvasScaler
            _canvasObj = new GameObject("BattleCanvas");
            _hudCanvas = _canvasObj.AddComponent<Canvas>();
            _hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _hudCanvas.sortingOrder = 20;
            CanvasScaler scaler = _canvasObj.AddComponent<CanvasScaler>();
            MedievalUITheme.ConfigureCanvasScaler(scaler);
            _canvasObj.AddComponent<GraphicRaycaster>();

            // 1. Compact Top-Center Turn & Round Banner (620x44, parented directly to BattleCanvas root)
            _topBannerObj = new GameObject("TopTurnBanner", typeof(RectTransform), typeof(Image), typeof(Shadow));
            _topBannerObj.transform.SetParent(_canvasObj.transform, false);
            RectTransform topRect = _topBannerObj.GetComponent<RectTransform>();
            topRect.anchorMin = new Vector2(0.5f, 1f);
            topRect.anchorMax = new Vector2(0.5f, 1f);
            topRect.pivot = new Vector2(0.5f, 1f);
            topRect.anchoredPosition = new Vector2(0f, -12f);
            topRect.sizeDelta = new Vector2(620f, 44f);

            Image topBg = _topBannerObj.GetComponent<Image>();
            MedievalUITheme.ApplyIronPanel(topBg);
            topBg.raycastTarget = false;

            Shadow topShadow = _topBannerObj.GetComponent<Shadow>();
            topShadow.effectColor = new Color(0f, 0f, 0f, 0.72f);
            topShadow.effectDistance = new Vector2(0f, -4f);

            // Round Pill (Left of Top Banner)
            GameObject roundPill = new GameObject("RoundBadge", typeof(RectTransform), typeof(Image));
            roundPill.transform.SetParent(_topBannerObj.transform, false);
            RectTransform rpRect = roundPill.GetComponent<RectTransform>();
            rpRect.anchorMin = new Vector2(0f, 0.5f);
            rpRect.anchorMax = new Vector2(0f, 0.5f);
            rpRect.pivot = new Vector2(0f, 0.5f);
            rpRect.anchoredPosition = new Vector2(10f, 0f);
            rpRect.sizeDelta = new Vector2(108f, 32f);
            Image rpBg = roundPill.GetComponent<Image>();
            MedievalUITheme.ApplyInnerWell(rpBg);
            rpBg.raycastTarget = false;

            GameObject roundTxtObj = new GameObject("RoundText", typeof(RectTransform), typeof(TextMeshProUGUI));
            roundTxtObj.transform.SetParent(roundPill.transform, false);
            StretchFull(roundTxtObj.GetComponent<RectTransform>());
            _roundBadgeLabel = roundTxtObj.GetComponent<TextMeshProUGUI>();
            _roundBadgeLabel.alignment = TextAlignmentOptions.Center;
            _roundBadgeLabel.fontSize = 14f;
            _roundBadgeLabel.color = MedievalUITheme.GoldHighlight;
            _roundBadgeLabel.raycastTarget = false;
            _roundBadgeLabel.text = $"<color={MedievalUITheme.HexGold}><b>ROUND 1</b></color>";

            // Active Unit Status Label (Right of Round Pill)
            GameObject labelObj = new GameObject("ActiveUnitLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelObj.transform.SetParent(_topBannerObj.transform, false);
            RectTransform labelRect = labelObj.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(128f, 2f);
            labelRect.offsetMax = new Vector2(-14f, -2f);

            _activeUnitLabel = labelObj.GetComponent<TextMeshProUGUI>();
            _activeUnitLabel.alignment = TextAlignmentOptions.MidlineLeft;
            _activeUnitLabel.fontSize = 16f;
            _activeUnitLabel.color = MedievalUITheme.IvoryLight;
            _activeUnitLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _activeUnitLabel.overflowMode = TextOverflowModes.Ellipsis;
            _activeUnitLabel.raycastTarget = false;
            _activeUnitLabel.text = "Preparing battlefield...";

            // 2. Bottom-Left HoMM V Group (Active Unit 148x148 + 12px gap + 10-Card 92x92 ATB Strip = 1204x148, raised +28px to y = 44)
            _bottomCommandDock = new GameObject("BottomCommandDock", typeof(RectTransform));
            _bottomCommandDock.transform.SetParent(_canvasObj.transform, false);
            RectTransform dockRect = _bottomCommandDock.GetComponent<RectTransform>();
            dockRect.anchorMin = new Vector2(0f, 0f);
            dockRect.anchorMax = new Vector2(0f, 0f);
            dockRect.pivot = new Vector2(0f, 0f);
            dockRect.anchoredPosition = new Vector2(24f, 44f);
            dockRect.sizeDelta = new Vector2(1204f, 148f);

            // 2A. Prominent Active Unit Portrait Slot (148x148 explicit sizeDelta on far bottom-left)
            GameObject activeSlotObj = new GameObject("ActiveUnitSlot", typeof(RectTransform), typeof(Shadow));
            activeSlotObj.transform.SetParent(_bottomCommandDock.transform, false);
            _activeCardSlot = activeSlotObj.GetComponent<RectTransform>();
            _activeCardSlot.anchorMin = new Vector2(0f, 0f);
            _activeCardSlot.anchorMax = new Vector2(0f, 0f);
            _activeCardSlot.pivot = new Vector2(0f, 0f);
            _activeCardSlot.anchoredPosition = Vector2.zero;
            _activeCardSlot.sizeDelta = new Vector2(148f, 148f);

            Shadow activeShadow = activeSlotObj.GetComponent<Shadow>();
            activeShadow.effectColor = new Color(0f, 0f, 0f, 0.84f);
            activeShadow.effectDistance = new Vector2(0f, -6f);

            // 2B. Spaced 10-Card Upcoming ATB Strip (10 x 92x92 cards, 10px spacing, padding 12/12/10/10 -> inner 1034x112, outer 1044x122)
            GameObject timelineFrameObj = new GameObject("TimelinePanel", typeof(RectTransform), typeof(Image), typeof(Shadow));
            timelineFrameObj.transform.SetParent(_bottomCommandDock.transform, false);
            _timelineFrameRect = timelineFrameObj.GetComponent<RectTransform>();
            _timelineFrameRect.anchorMin = new Vector2(0f, 0f);
            _timelineFrameRect.anchorMax = new Vector2(0f, 0f);
            _timelineFrameRect.pivot = new Vector2(0f, 0f);
            _timelineFrameRect.anchoredPosition = new Vector2(160f, 0f);
            _timelineFrameRect.sizeDelta = new Vector2(1044f, 122f);

            Image tlBg = timelineFrameObj.GetComponent<Image>();
            MedievalUITheme.ApplyIronPanel(tlBg);

            Shadow tlShadow = timelineFrameObj.GetComponent<Shadow>();
            tlShadow.effectColor = new Color(0f, 0f, 0f, 0.80f);
            tlShadow.effectDistance = new Vector2(0f, -5f);

            GameObject innerWellObj = new GameObject("TimelineInnerWell", typeof(RectTransform), typeof(Image));
            innerWellObj.transform.SetParent(timelineFrameObj.transform, false);
            RectTransform iwRect = innerWellObj.GetComponent<RectTransform>();
            iwRect.anchorMin = Vector2.zero;
            iwRect.anchorMax = Vector2.one;
            iwRect.offsetMin = new Vector2(5f, 5f);
            iwRect.offsetMax = new Vector2(-5f, -5f);
            MedievalUITheme.ApplyInnerWell(innerWellObj.GetComponent<Image>());

            _timelinePanel = innerWellObj.GetComponent<RectTransform>();
            HorizontalLayoutGroup hlg = innerWellObj.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(12, 12, 10, 10);
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlHeight = false;
            hlg.childControlWidth = false;
            hlg.childForceExpandHeight = false;
            hlg.childForceExpandWidth = false;

            // 3. Bottom-Right Standalone Action Cluster (310x122 at y = 44, aligned with ATB Strip)
            BuildRightActionCluster(_canvasObj.transform);

            // 3B. Phase 6: Bottom-Left Combat Log Strip (1204x30 at y = 10) + Scrollable Drawer
            BuildCombatLogUI(_canvasObj.transform);

            // 3C. Phase 6: Bottom-Right PvE Auto-Combat Toggle Bar (310x30 at y = 10)
            BuildAutoCombatToggleBar(_canvasObj.transform);

            // 4. Dark-Medieval Clamped Hover Tooltip Panel
            BuildHoverTooltip();
        }

        private void BuildHeroSummaryPill(Transform parent)
        {
            _heroSummaryPillObj = new GameObject("HeroSummaryPill", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Shadow));
            _heroSummaryPillObj.transform.SetParent(parent, false);

            RectTransform pillRect = _heroSummaryPillObj.GetComponent<RectTransform>();
            pillRect.anchorMin = new Vector2(0f, 0f);
            pillRect.anchorMax = new Vector2(0f, 0f);
            pillRect.pivot = new Vector2(0f, 0f);
            pillRect.anchoredPosition = Vector2.zero;
            pillRect.sizeDelta = new Vector2(174f, 86f);

            MedievalUITheme.ApplyIronPanel(_heroSummaryPillObj.GetComponent<Image>());

            Shadow sh = _heroSummaryPillObj.GetComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.78f);
            sh.effectDistance = new Vector2(0f, -4f);

            Button heroBtn = _heroSummaryPillObj.GetComponent<Button>();
            heroBtn.transition = Selectable.Transition.None;
            heroBtn.onClick.AddListener(() =>
            {
                if (_displayedDockHero != null) ShowHeroInfoPanel(_displayedDockHero);
            });

            EventTrigger trig = _heroSummaryPillObj.AddComponent<EventTrigger>();
            EventTrigger.Entry rClick = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            rClick.callback.AddListener(data =>
            {
                if (data is PointerEventData ped && ped.button == PointerEventData.InputButton.Right && _displayedDockHero != null)
                {
                    ShowHeroInfoPanel(_displayedDockHero);
                }
            });
            trig.triggers.Add(rClick);

            // Left Portrait Well (64x64 at x = 10)
            GameObject portWell = new GameObject("HeroPortraitWell", typeof(RectTransform), typeof(Image));
            portWell.transform.SetParent(_heroSummaryPillObj.transform, false);
            RectTransform pwRect = portWell.GetComponent<RectTransform>();
            pwRect.anchorMin = new Vector2(0f, 0.5f);
            pwRect.anchorMax = new Vector2(0f, 0.5f);
            pwRect.pivot = new Vector2(0f, 0.5f);
            pwRect.anchoredPosition = new Vector2(10f, 0f);
            pwRect.sizeDelta = new Vector2(64f, 64f);
            MedievalUITheme.ApplyInnerWell(portWell.GetComponent<Image>());

            GameObject portObj = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
            portObj.transform.SetParent(portWell.transform, false);
            RectTransform pRect = portObj.GetComponent<RectTransform>();
            pRect.anchorMin = Vector2.zero;
            pRect.anchorMax = Vector2.one;
            pRect.offsetMin = new Vector2(3f, 3f);
            pRect.offsetMax = new Vector2(-3f, -3f);
            _heroSummaryPortrait = portObj.GetComponent<Image>();
            _heroSummaryPortrait.preserveAspect = true;
            _heroSummaryPortrait.raycastTarget = false;

            // Right Text Column (88px wide: offsetMin.x = 80, offsetMax.x = -6 inside 174px pill)
            GameObject nameObj = new GameObject("HeroName", typeof(RectTransform), typeof(TextMeshProUGUI));
            nameObj.transform.SetParent(_heroSummaryPillObj.transform, false);
            RectTransform nRect = nameObj.GetComponent<RectTransform>();
            nRect.anchorMin = new Vector2(0f, 0.58f);
            nRect.anchorMax = new Vector2(1f, 0.92f);
            nRect.offsetMin = new Vector2(80f, 0f);
            nRect.offsetMax = new Vector2(-6f, 0f);
            _heroSummaryNameText = nameObj.GetComponent<TextMeshProUGUI>();
            _heroSummaryNameText.fontSize = 12f;
            _heroSummaryNameText.color = MedievalUITheme.GoldHighlight;
            _heroSummaryNameText.alignment = TextAlignmentOptions.MidlineLeft;
            _heroSummaryNameText.textWrappingMode = TextWrappingModes.NoWrap;
            _heroSummaryNameText.overflowMode = TextOverflowModes.Ellipsis;
            _heroSummaryNameText.raycastTarget = false;

            GameObject statsObj = new GameObject("HeroStats", typeof(RectTransform), typeof(TextMeshProUGUI));
            statsObj.transform.SetParent(_heroSummaryPillObj.transform, false);
            RectTransform sRect = statsObj.GetComponent<RectTransform>();
            sRect.anchorMin = new Vector2(0f, 0.10f);
            sRect.anchorMax = new Vector2(1f, 0.58f);
            sRect.offsetMin = new Vector2(80f, 0f);
            sRect.offsetMax = new Vector2(-6f, 0f);
            _heroSummaryStatsText = statsObj.GetComponent<TextMeshProUGUI>();
            _heroSummaryStatsText.fontSize = 10f;
            _heroSummaryStatsText.lineSpacing = 2f;
            _heroSummaryStatsText.color = MedievalUITheme.IvoryLight;
            _heroSummaryStatsText.alignment = TextAlignmentOptions.MidlineLeft;
            _heroSummaryStatsText.textWrappingMode = TextWrappingModes.NoWrap;
            _heroSummaryStatsText.overflowMode = TextOverflowModes.Ellipsis;
            _heroSummaryStatsText.raycastTarget = false;
        }

        private void BuildRightActionCluster(Transform parent)
        {
            GameObject actionPanelObj = new GameObject("ActionPanel", typeof(RectTransform), typeof(Image), typeof(Shadow));
            actionPanelObj.transform.SetParent(parent, false);
            _bottomRightActionDock = actionPanelObj;

            RectTransform apRect = actionPanelObj.GetComponent<RectTransform>();
            apRect.anchorMin = new Vector2(1f, 0f);
            apRect.anchorMax = new Vector2(1f, 0f);
            apRect.pivot = new Vector2(1f, 0f);
            apRect.anchoredPosition = new Vector2(-24f, 44f);
            apRect.sizeDelta = new Vector2(310f, 122f);

            MedievalUITheme.ApplyIronPanel(actionPanelObj.GetComponent<Image>());

            Shadow sh = actionPanelObj.GetComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.80f);
            sh.effectDistance = new Vector2(0f, -5f);

            // Top Row: SPELLS (286x50, fontSize 18)
            _spellsButton = CreateActionButton(actionPanelObj.transform, "SpellsButton", "SPELLS", () =>
            {
                ToggleSpellBook();
            });
            RectTransform spRect = _spellsButton.GetComponent<RectTransform>();
            spRect.anchorMin = new Vector2(0.5f, 1f);
            spRect.anchorMax = new Vector2(0.5f, 1f);
            spRect.pivot = new Vector2(0.5f, 1f);
            spRect.anchoredPosition = new Vector2(0f, -8f);
            spRect.sizeDelta = new Vector2(286f, 50f);
            _spellsBtnLabel = _spellsButton.GetComponentInChildren<TextMeshProUGUI>(true);
            if (_spellsBtnLabel != null)
            {
                _spellsBtnLabel.fontSize = 18f;
                _spellsBtnLabel.textWrappingMode = TextWrappingModes.NoWrap;
                RectTransform spLblRect = _spellsBtnLabel.GetComponent<RectTransform>();
                spLblRect.offsetMin = new Vector2(36f, 0f);
                spLblRect.offsetMax = new Vector2(-10f, 0f);
            }
            MedievalUITheme.ApplyIronButton(_spellsButton, _spellsBtnLabel, primaryAccent: true);
            MedievalUITheme.AttachButtonLeftIcon(_spellsButton, MedievalUITheme.IconStatSpellPower, 22f, 14f);

            // Bottom-Left: WAIT (138x48, fontSize 17)
            _waitButton = CreateActionButton(actionPanelObj.transform, "WaitButton", "WAIT", () =>
            {
                var interaction = Interaction.BattleInteractionManager.Instance;
                if (interaction != null && interaction.IsSpellTargetingMode)
                {
                    interaction.CancelSpellTargeting();
                }

                if (_turnManager != null)
                {
                    var net = Network.GameNetManager.Instance;
                    if (net != null && net.IsConnected)
                    {
                        net.BroadcastBattleAction(new Network.NetBattleActionData { actionType = Network.NetBattleActionType.Wait });
                    }
                    _turnManager.ExecuteWait();
                }
            });
            RectTransform wtRect = _waitButton.GetComponent<RectTransform>();
            wtRect.anchorMin = new Vector2(0f, 0f);
            wtRect.anchorMax = new Vector2(0f, 0f);
            wtRect.pivot = new Vector2(0f, 0f);
            wtRect.anchoredPosition = new Vector2(12f, 8f);
            wtRect.sizeDelta = new Vector2(138f, 48f);
            _waitBtnLabel = _waitButton.GetComponentInChildren<TextMeshProUGUI>(true);
            if (_waitBtnLabel != null)
            {
                _waitBtnLabel.fontSize = 17f;
                _waitBtnLabel.textWrappingMode = TextWrappingModes.NoWrap;
                RectTransform wtLblRect = _waitBtnLabel.GetComponent<RectTransform>();
                wtLblRect.offsetMin = new Vector2(32f, 0f);
                wtLblRect.offsetMax = new Vector2(-6f, 0f);
            }
            MedievalUITheme.ApplyIronButton(_waitButton, _waitBtnLabel, primaryAccent: false);
            MedievalUITheme.AttachButtonLeftIcon(_waitButton, MedievalUITheme.IconCalendar, 20f, 10f);

            // Bottom-Right: DEFEND (138x48, fontSize 17)
            _defendButton = CreateActionButton(actionPanelObj.transform, "DefendButton", "DEFEND", () =>
            {
                var interaction = Interaction.BattleInteractionManager.Instance;
                if (interaction != null && interaction.IsSpellTargetingMode)
                {
                    interaction.CancelSpellTargeting();
                }

                if (_turnManager != null)
                {
                    var net = Network.GameNetManager.Instance;
                    if (net != null && net.IsConnected)
                    {
                        net.BroadcastBattleAction(new Network.NetBattleActionData { actionType = Network.NetBattleActionType.Defend });
                    }
                    _turnManager.ExecuteDefend();
                }
            });
            RectTransform dfRect = _defendButton.GetComponent<RectTransform>();
            dfRect.anchorMin = new Vector2(1f, 0f);
            dfRect.anchorMax = new Vector2(1f, 0f);
            dfRect.pivot = new Vector2(1f, 0f);
            dfRect.anchoredPosition = new Vector2(-12f, 8f);
            dfRect.sizeDelta = new Vector2(138f, 48f);
            _defendBtnLabel = _defendButton.GetComponentInChildren<TextMeshProUGUI>(true);
            if (_defendBtnLabel != null)
            {
                _defendBtnLabel.fontSize = 17f;
                _defendBtnLabel.textWrappingMode = TextWrappingModes.NoWrap;
                RectTransform dfLblRect = _defendBtnLabel.GetComponent<RectTransform>();
                dfLblRect.offsetMin = new Vector2(32f, 0f);
                dfLblRect.offsetMax = new Vector2(-6f, 0f);
            }
            MedievalUITheme.ApplyIronButton(_defendButton, _defendBtnLabel, primaryAccent: false);
            MedievalUITheme.AttachButtonLeftIcon(_defendButton, MedievalUITheme.IconStatDefense, 20f, 10f);
        }

        private void BuildCombatLogUI(Transform parent)
        {
            // 1. Sleek Dark-Iron Combat Log Bar directly underneath 1+10 ATB Strip (1204x30 at (24, 10))
            _combatLogBar = new GameObject("CombatLogBar", typeof(RectTransform), typeof(Image), typeof(Shadow));
            _combatLogBar.transform.SetParent(parent, false);
            RectTransform barRect = _combatLogBar.GetComponent<RectTransform>();
            barRect.anchorMin = new Vector2(0f, 0f);
            barRect.anchorMax = new Vector2(0f, 0f);
            barRect.pivot = new Vector2(0f, 0f);
            barRect.anchoredPosition = new Vector2(24f, 10f);
            barRect.sizeDelta = new Vector2(1204f, 30f);

            MedievalUITheme.ApplyIronPanel(_combatLogBar.GetComponent<Image>());
            Shadow barShadow = _combatLogBar.GetComponent<Shadow>();
            barShadow.effectColor = new Color(0f, 0f, 0f, 0.78f);
            barShadow.effectDistance = new Vector2(0f, -3f);

            // Recessed Inner Well for Latest Combat Event Line
            GameObject wellObj = new GameObject("CombatLogWell", typeof(RectTransform), typeof(Image));
            wellObj.transform.SetParent(_combatLogBar.transform, false);
            RectTransform wellRect = wellObj.GetComponent<RectTransform>();
            wellRect.anchorMin = new Vector2(0f, 0.5f);
            wellRect.anchorMax = new Vector2(0f, 0.5f);
            wellRect.pivot = new Vector2(0f, 0.5f);
            wellRect.anchoredPosition = new Vector2(6f, 0f);
            wellRect.sizeDelta = new Vector2(1086f, 22f);
            Image wellImg = wellObj.GetComponent<Image>();
            MedievalUITheme.ApplyInnerWell(wellImg);
            wellImg.raycastTarget = false;

            GameObject latestObj = new GameObject("LatestLogText", typeof(RectTransform), typeof(TextMeshProUGUI));
            latestObj.transform.SetParent(wellObj.transform, false);
            RectTransform latestRect = latestObj.GetComponent<RectTransform>();
            latestRect.anchorMin = Vector2.zero;
            latestRect.anchorMax = Vector2.one;
            latestRect.offsetMin = new Vector2(8f, 0f);
            latestRect.offsetMax = new Vector2(-8f, 0f);
            _combatLogLatestText = latestObj.GetComponent<TextMeshProUGUI>();
            _combatLogLatestText.alignment = TextAlignmentOptions.MidlineLeft;
            _combatLogLatestText.fontSize = 13f;
            _combatLogLatestText.color = MedievalUITheme.IvoryLight;
            _combatLogLatestText.textWrappingMode = TextWrappingModes.NoWrap;
            _combatLogLatestText.overflowMode = TextOverflowModes.Ellipsis;
            _combatLogLatestText.raycastTarget = false;
            _combatLogLatestText.text = $"<color={MedievalUITheme.HexMuted}>Battle log ready...</color>";

            // Compact History Toggle Button on Right End of Bar (100x22)
            GameObject toggleObj = new GameObject("CombatLogToggleBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            toggleObj.transform.SetParent(_combatLogBar.transform, false);
            RectTransform toggleRect = toggleObj.GetComponent<RectTransform>();
            toggleRect.anchorMin = new Vector2(1f, 0.5f);
            toggleRect.anchorMax = new Vector2(1f, 0.5f);
            toggleRect.pivot = new Vector2(1f, 0.5f);
            toggleRect.anchoredPosition = new Vector2(-6f, 0f);
            toggleRect.sizeDelta = new Vector2(100f, 22f);

            _combatLogToggleBtn = toggleObj.GetComponent<Button>();
            _combatLogToggleBtn.onClick.AddListener(ToggleCombatLogDrawer);

            GameObject toggleLblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            toggleLblObj.transform.SetParent(toggleObj.transform, false);
            StretchFull(toggleLblObj.GetComponent<RectTransform>());
            _combatLogToggleLabel = toggleLblObj.GetComponent<TextMeshProUGUI>();
            _combatLogToggleLabel.alignment = TextAlignmentOptions.Center;
            _combatLogToggleLabel.fontSize = 11.5f;
            _combatLogToggleLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _combatLogToggleLabel.color = MedievalUITheme.GoldHighlight;
            _combatLogToggleLabel.raycastTarget = false;
            _combatLogToggleLabel.text = "<b>LOG (0) ^</b>";
            MedievalUITheme.ApplyIronButton(_combatLogToggleBtn, _combatLogToggleLabel, primaryAccent: false);

            // 2. Expandable Scrollable Combat Log History Drawer (640x210 at (24, 198), hidden by default)
            _combatLogDrawer = new GameObject("CombatLogDrawer", typeof(RectTransform), typeof(Image), typeof(Shadow));
            _combatLogDrawer.transform.SetParent(parent, false);
            RectTransform drawerRect = _combatLogDrawer.GetComponent<RectTransform>();
            drawerRect.anchorMin = new Vector2(0f, 0f);
            drawerRect.anchorMax = new Vector2(0f, 0f);
            drawerRect.pivot = new Vector2(0f, 0f);
            drawerRect.anchoredPosition = new Vector2(24f, 198f);
            drawerRect.sizeDelta = new Vector2(640f, 210f);

            MedievalUITheme.ApplyIronPanel(_combatLogDrawer.GetComponent<Image>());
            Shadow drawerShadow = _combatLogDrawer.GetComponent<Shadow>();
            drawerShadow.effectColor = new Color(0f, 0f, 0f, 0.86f);
            drawerShadow.effectDistance = new Vector2(0f, -6f);

            // Drawer Header
            GameObject headerObj = new GameObject("DrawerHeader", typeof(RectTransform), typeof(TextMeshProUGUI));
            headerObj.transform.SetParent(_combatLogDrawer.transform, false);
            RectTransform hdrRect = headerObj.GetComponent<RectTransform>();
            hdrRect.anchorMin = new Vector2(0f, 1f);
            hdrRect.anchorMax = new Vector2(0f, 1f);
            hdrRect.pivot = new Vector2(0f, 1f);
            hdrRect.anchoredPosition = new Vector2(12f, -6f);
            hdrRect.sizeDelta = new Vector2(560f, 24f);
            TextMeshProUGUI hdrTxt = headerObj.GetComponent<TextMeshProUGUI>();
            hdrTxt.alignment = TextAlignmentOptions.MidlineLeft;
            hdrTxt.fontSize = 13f;
            hdrTxt.color = MedievalUITheme.GoldHighlight;
            hdrTxt.raycastTarget = false;
            hdrTxt.text = "<b>COMBAT LOG HISTORY</b>";

            // Drawer Close Button
            GameObject closeObj = new GameObject("CloseLogBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            closeObj.transform.SetParent(_combatLogDrawer.transform, false);
            RectTransform closeRect = closeObj.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(1f, 1f);
            closeRect.anchorMax = new Vector2(1f, 1f);
            closeRect.pivot = new Vector2(1f, 1f);
            closeRect.anchoredPosition = new Vector2(-8f, -6f);
            closeRect.sizeDelta = new Vector2(24f, 24f);
            Button closeBtn = closeObj.GetComponent<Button>();
            MedievalUITheme.ApplyCloseButton(closeBtn);
            closeBtn.onClick.AddListener(() => SetCombatLogExpanded(false));

            // Scroll Well (624x166)
            GameObject scrollWellObj = new GameObject("LogScrollWell", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollWellObj.transform.SetParent(_combatLogDrawer.transform, false);
            RectTransform swRect = scrollWellObj.GetComponent<RectTransform>();
            swRect.anchorMin = new Vector2(0f, 0f);
            swRect.anchorMax = new Vector2(0f, 0f);
            swRect.pivot = new Vector2(0f, 0f);
            swRect.anchoredPosition = new Vector2(8f, 8f);
            swRect.sizeDelta = new Vector2(624f, 166f);
            MedievalUITheme.ApplyInnerWell(scrollWellObj.GetComponent<Image>());

            GameObject viewportObj = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewportObj.transform.SetParent(scrollWellObj.transform, false);
            RectTransform vpRect = viewportObj.GetComponent<RectTransform>();
            vpRect.anchorMin = Vector2.zero;
            vpRect.anchorMax = Vector2.one;
            vpRect.offsetMin = new Vector2(6f, 6f);
            vpRect.offsetMax = new Vector2(-6f, -6f);

            GameObject contentObj = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentObj.transform.SetParent(viewportObj.transform, false);
            RectTransform contentRect = contentObj.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.anchoredPosition = Vector2.zero;
            contentRect.sizeDelta = new Vector2(0f, 154f);

            VerticalLayoutGroup vlg = contentObj.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(4, 4, 4, 4);
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter fitter = contentObj.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            GameObject logTextObj = new GameObject("HistoryText", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            logTextObj.transform.SetParent(contentObj.transform, false);
            RectTransform ltRect = logTextObj.GetComponent<RectTransform>();
            ltRect.sizeDelta = new Vector2(604f, 146f);
            LayoutElement ltLe = logTextObj.GetComponent<LayoutElement>();
            ltLe.minHeight = 24f;
            _combatLogDrawerText = logTextObj.GetComponent<TextMeshProUGUI>();
            _combatLogDrawerText.alignment = TextAlignmentOptions.TopLeft;
            _combatLogDrawerText.fontSize = 12.5f;
            _combatLogDrawerText.lineSpacing = 3.5f;
            _combatLogDrawerText.color = MedievalUITheme.IvoryLight;
            _combatLogDrawerText.textWrappingMode = TextWrappingModes.Normal;
            _combatLogDrawerText.raycastTarget = false;
            _combatLogDrawerText.text = $"<color={MedievalUITheme.HexMuted}>No combat events recorded yet.</color>";

            _combatLogScrollRect = scrollWellObj.GetComponent<ScrollRect>();
            _combatLogScrollRect.viewport = vpRect;
            _combatLogScrollRect.content = contentRect;
            _combatLogScrollRect.horizontal = false;
            _combatLogScrollRect.vertical = true;
            _combatLogScrollRect.movementType = ScrollRect.MovementType.Clamped;
            _combatLogScrollRect.scrollSensitivity = 24f;

            _combatLogDrawer.SetActive(false);
        }

        private void BuildAutoCombatToggleBar(Transform parent)
        {
            _autoCombatDock = new GameObject("AutoCombatDock", typeof(RectTransform), typeof(Image), typeof(Shadow));
            _autoCombatDock.transform.SetParent(parent, false);
            RectTransform acDockRect = _autoCombatDock.GetComponent<RectTransform>();
            acDockRect.anchorMin = new Vector2(1f, 0f);
            acDockRect.anchorMax = new Vector2(1f, 0f);
            acDockRect.pivot = new Vector2(1f, 0f);
            acDockRect.anchoredPosition = new Vector2(-24f, 10f);
            acDockRect.sizeDelta = new Vector2(310f, 30f);

            MedievalUITheme.ApplyIronPanel(_autoCombatDock.GetComponent<Image>());
            Shadow sh = _autoCombatDock.GetComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.78f);
            sh.effectDistance = new Vector2(0f, -3f);

            GameObject btnObj = new GameObject("AutoCombatButton", typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(_autoCombatDock.transform, false);
            RectTransform btnRect = btnObj.GetComponent<RectTransform>();
            btnRect.anchorMin = new Vector2(0.5f, 0.5f);
            btnRect.anchorMax = new Vector2(0.5f, 0.5f);
            btnRect.pivot = new Vector2(0.5f, 0.5f);
            btnRect.anchoredPosition = Vector2.zero;
            btnRect.sizeDelta = new Vector2(298f, 22f);

            _autoCombatButton = btnObj.GetComponent<Button>();
            _autoCombatButton.onClick.AddListener(() =>
            {
                var aiManager = FindFirstObjectByType<AI.BattleAIManager>();
                if (aiManager != null && aiManager.IsAutoCombatAllowed())
                {
                    aiManager.SetAutoCombatForPlayer1(!aiManager.IsAutoCombatEnabled);
                }
            });

            GameObject lblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblObj.transform.SetParent(btnObj.transform, false);
            StretchFull(lblObj.GetComponent<RectTransform>());
            _autoCombatBtnLabel = lblObj.GetComponent<TextMeshProUGUI>();
            _autoCombatBtnLabel.alignment = TextAlignmentOptions.Center;
            _autoCombatBtnLabel.fontSize = 12.5f;
            _autoCombatBtnLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _autoCombatBtnLabel.color = MedievalUITheme.IvoryLight;
            _autoCombatBtnLabel.raycastTarget = false;
            _autoCombatBtnLabel.text = "<b>AUTO-COMBAT: OFF</b>";

            MedievalUITheme.ApplyIronButton(_autoCombatButton, _autoCombatBtnLabel, primaryAccent: false);
            _autoCombatDock.SetActive(false);
        }

        private void RefreshAutoCombatToggleUI(bool isBattleOver)
        {
            if (_autoCombatDock == null) return;

            var aiManager = FindFirstObjectByType<AI.BattleAIManager>();
            bool showAuto = !isBattleOver && !IsSpellBookOpen && aiManager != null && aiManager.IsAutoCombatAllowed();
            _autoCombatDock.SetActive(showAuto);

            if (!showAuto) return;

            bool isOn = aiManager.IsAutoCombatEnabled;
            if (_autoCombatButton != null)
            {
                _autoCombatButton.interactable = true;
            }
            if (_autoCombatBtnLabel != null)
            {
                _autoCombatBtnLabel.text = isOn ? "<b>AUTO-COMBAT: ON</b>" : "<b>AUTO-COMBAT: OFF</b>";
            }
            MedievalUITheme.ApplyIronButton(_autoCombatButton, _autoCombatBtnLabel, primaryAccent: isOn);
            if (_autoCombatBtnLabel != null)
            {
                _autoCombatBtnLabel.color = isOn ? MedievalUITheme.GoldHighlight : MedievalUITheme.IvoryLight;
            }
        }

        private void SetActionButtonInteractable(Button btn, TextMeshProUGUI label, bool interactable)
        {
            if (btn != null) btn.interactable = interactable;
            if (label != null)
            {
                label.color = interactable ? MedievalUITheme.IvoryLight : new Color(0.55f, 0.50f, 0.44f, 0.65f);
            }
        }

        private void BuildHoverTooltip()
        {
            // Boxless floating HoMM V combat hover text (no background panel or border)
            GameObject tooltipObj = new GameObject("HoverTooltipPanel", typeof(RectTransform));
            tooltipObj.transform.SetParent(_canvasObj.transform, false);
            _tooltipPanel = tooltipObj.GetComponent<RectTransform>();
            _tooltipPanel.anchorMin = Vector2.zero;
            _tooltipPanel.anchorMax = Vector2.zero;
            _tooltipPanel.pivot = new Vector2(0f, 1f);
            _tooltipPanel.localScale = Vector3.one;
            _tooltipPanel.sizeDelta = new Vector2(220f, 56f);

            GameObject tooltipTxtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            tooltipTxtObj.transform.SetParent(tooltipObj.transform, false);
            _tooltipText = tooltipTxtObj.GetComponent<TextMeshProUGUI>();
            _tooltipText.alignment = TextAlignmentOptions.TopLeft;
            _tooltipText.fontSize = 15.5f;
            _tooltipText.fontStyle = FontStyles.Bold;
            _tooltipText.lineSpacing = 2f;
            _tooltipText.color = Color.white;
            _tooltipText.textWrappingMode = TextWrappingModes.Normal;
            _tooltipText.overflowMode = TextOverflowModes.Overflow;
            _tooltipText.raycastTarget = false;
            _tooltipText.text = "";

            // Instanced TMP material with crisp black outline & subtle drop shadow (never mutates shared font)
            if (_tooltipText.fontSharedMaterial != null)
            {
                _tooltipOutlineMat = new Material(_tooltipText.fontSharedMaterial);
                _tooltipOutlineMat.name = "CombatHoverTooltip_OutlineMat";
                _tooltipOutlineMat.EnableKeyword("OUTLINE_ON");
                _tooltipOutlineMat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.25f);
                _tooltipOutlineMat.SetColor(ShaderUtilities.ID_OutlineColor, Color.black);
                _tooltipOutlineMat.EnableKeyword("UNDERLAY_ON");
                _tooltipOutlineMat.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.88f));
                _tooltipOutlineMat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.6f);
                _tooltipOutlineMat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.6f);
                _tooltipOutlineMat.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.25f);
                _tooltipOutlineMat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.22f);
                _tooltipText.fontMaterial = _tooltipOutlineMat;
            }

            RectTransform txtRect = tooltipTxtObj.GetComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = new Vector2(2f, 2f);
            txtRect.offsetMax = new Vector2(-2f, -2f);
            txtRect.localScale = Vector3.one;

            tooltipObj.SetActive(false);
        }

        private Button CreateActionButton(Transform parent, string name, string label, System.Action onClick)
        {
            GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);

            Button btn = btnObj.GetComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());

            GameObject txtObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(btnObj.transform, false);
            TextMeshProUGUI txt = txtObj.GetComponent<TextMeshProUGUI>();
            txt.alignment = TextAlignmentOptions.Center;
            txt.fontSize = 12.5f;
            txt.color = MedievalUITheme.IvoryLight;
            txt.raycastTarget = false;
            txt.text = $"<b>{label}</b>";

            RectTransform txtRect = txtObj.GetComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = new Vector2(22f, 0f);
            txtRect.offsetMax = new Vector2(-6f, 0f);

            return btn;
        }

        /// <summary>
        /// Spawns a floating combat text label in 3D space which moves upwards and fades out.
        /// </summary>
        public void SpawnDamageText(Vector3 worldPos, string text, Color color)
        {
            Vector3 randomOffset = new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(-0.05f, 0.05f), Random.Range(-0.35f, 0.35f));
            Vector3 spawnPos = worldPos + randomOffset;

            GameObject textObj = new GameObject("FloatingDamageText");
            textObj.transform.position = spawnPos;

            if (Camera.main != null)
            {
                textObj.transform.rotation = Camera.main.transform.rotation;
            }

            TextMeshPro tm = textObj.AddComponent<TextMeshPro>();
            tm.text = text;
            tm.color = color;
            tm.alignment = TextAlignmentOptions.Center;
            tm.fontSize = 5.2f;
            tm.fontStyle = FontStyles.Bold;

            StartCoroutine(FloatAndFadeCoroutine(textObj, tm));
        }

        private IEnumerator FloatAndFadeCoroutine(GameObject obj, TextMeshPro textMesh)
        {
            float duration = 1.8f;
            float elapsed = 0f;
            Vector3 startPos = obj.transform.position;
            Color startColor = textMesh.color;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;

                float floatOffset = Mathf.Sin(t * Mathf.PI * 0.5f) * 1.3f;
                obj.transform.position = startPos + Vector3.up * floatOffset;
                textMesh.color = new Color(startColor.r, startColor.g, startColor.b, 1f - t);

                if (Camera.main != null)
                {
                    obj.transform.rotation = Camera.main.transform.rotation;
                }

                yield return null;
            }

            Destroy(obj);
        }

        /// <summary>
        /// Shows the estimated damage and kills tooltip near the mouse cursor, clamped safely inside screen bounds.
        /// </summary>
        public void ShowHoverTooltip(Vector2 mousePosition, string content)
        {
            if (_tooltipPanel == null || _tooltipText == null) return;

            _tooltipText.text = MedievalUITheme.SanitizeAscii(content);
            _tooltipPanel.gameObject.SetActive(true);
            _tooltipPanel.SetAsLastSibling();

            // Resize cleanly to fit floating text tightly
            _tooltipText.ForceMeshUpdate();
            Vector2 pref = _tooltipText.GetPreferredValues(280f, 160f);
            float w = Mathf.Clamp(pref.x + 10f, 120f, 300f);
            float h = Mathf.Clamp(pref.y + 8f, 36f, 150f);
            _tooltipPanel.sizeDelta = new Vector2(w, h);

            float scale = (_hudCanvas != null && _hudCanvas.scaleFactor > 0.01f) ? _hudCanvas.scaleFactor : 1f;
            float pixelW = w * scale;
            float pixelH = h * scale;
            float margin = 12f * scale;

            float targetX = mousePosition.x + 18f * scale;
            float targetY = mousePosition.y - 16f * scale;

            if (targetX + pixelW > Screen.width - margin)
            {
                targetX = mousePosition.x - pixelW - 14f * scale;
            }
            if (targetY - pixelH < margin)
            {
                targetY = mousePosition.y + pixelH + 14f * scale;
            }

            targetX = Mathf.Clamp(targetX, margin, Mathf.Max(margin, Screen.width - pixelW - margin));
            targetY = Mathf.Clamp(targetY, pixelH + margin, Mathf.Max(pixelH + margin, Screen.height - margin));

            _tooltipPanel.position = new Vector3(targetX, targetY, 0f);
        }

        /// <summary>
        /// Hides the hover tooltip immediately.
        /// </summary>
        public void HideHoverTooltip()
        {
            if (_tooltipPanel != null)
            {
                _tooltipPanel.gameObject.SetActive(false);
            }
            ClearCombatLogHoverPreview();
        }

        /// <summary>
        /// Instantiates the compact HoMM V "Combat Results" modal (580x620) with decorative crest,
        /// Victory/Defeat & XP header, two fixed 7-slot casualty rows ("Lost units" / "Destroyed units"),
        /// and bottom-right OK button.
        /// </summary>
        public void ShowVictoryMessage(string winner)
        {
            if (_canvasObj == null) return;
            if (_canvasObj.transform.Find("VictoryPanel") != null) return;

            HideHoverTooltip();
            HideSpellBook();
            HideUnitInfoPanel();
            SetCombatLogExpanded(false);

            var aiManager = FindFirstObjectByType<AI.BattleAIManager>();
            if (aiManager != null && aiManager.IsAutoCombatEnabled)
            {
                aiManager.SetAutoCombatForPlayer1(false);
            }
            RefreshAutoCombatToggleUI(isBattleOver: true);

            // Disable action buttons immediately
            SetActionButtonInteractable(_waitButton, _waitBtnLabel, false);
            SetActionButtonInteractable(_defendButton, _defendBtnLabel, false);
            SetActionButtonInteractable(_spellsButton, _spellsBtnLabel, false);

            var gdm = HommClone.World.GameDataManager.GetOrCreateInstance();
            var net = Network.GameNetManager.Instance;
            var setup = BattleSetupManager.Instance;
            if (setup == null) setup = FindFirstObjectByType<BattleSetupManager>();
            bool isQuickDuel = gdm != null &&
                (gdm.battleLaunchMode == HommClone.World.GameDataManager.BattleLaunchMode.QuickDuel ||
                 gdm.gameMode == HommClone.World.GameDataManager.GameMode.QuickDuel);
            bool isChallenge = gdm != null &&
                (gdm.battleLaunchMode == HommClone.World.GameDataManager.BattleLaunchMode.Challenge ||
                 gdm.gameMode == HommClone.World.GameDataManager.GameMode.Challenge);
            bool isPvP = (setup != null)
                ? setup.IsPVP
                : (gdm != null && gdm.isPvPBattle && !isQuickDuel && !isChallenge);
            bool p1Won = gdm != null
                ? gdm.battleWon
                : (!string.IsNullOrEmpty(winner) && winner.IndexOf("1", System.StringComparison.Ordinal) >= 0);

            int mySide = (net != null && net.IsConnected) ? net.LocalPlayerIndex : 1;
            int enemySide = (mySide == 1) ? 2 : 1;
            bool mySideWon = (mySide == 1) ? p1Won : !p1Won;
            bool enemySideWon = !mySideWon;

            bool hasPendingSiege = gdm != null && gdm.HasPendingSiege;
            bool hasPendingMonster = gdm != null && gdm.pendingBattleMonsterPosition != new Vector2Int(-1, -1);
            bool grantsWorldXp = !isPvP && !isQuickDuel && !isChallenge && mySideWon && (hasPendingSiege || hasPendingMonster);

            bool challengeNewBest = false;
            int challengeBestSpent = 0;
            if (isChallenge && mySideWon && gdm != null && !string.IsNullOrEmpty(gdm.activeChallengeId))
            {
                HommClone.Challenges.ChallengeProgressStore.RecordVictory(
                    gdm.activeChallengeId,
                    gdm.activeChallengeCurrencySpent,
                    out challengeNewBest,
                    out challengeBestSpent);
            }

            List<CombatResultSlotEntry> lostEntries = BuildCombatResultEntries(mySide, sideLost: !mySideWon);
            List<CombatResultSlotEntry> destroyedEntries = BuildCombatResultEntries(enemySide, sideLost: !enemySideWon);

            // Fullscreen dark scrim
            GameObject victoryObj = new GameObject("VictoryPanel", typeof(RectTransform), typeof(Image));
            victoryObj.transform.SetParent(_canvasObj.transform, false);
            StretchFull(victoryObj.GetComponent<RectTransform>());
            Image scrim = victoryObj.GetComponent<Image>();
            scrim.color = new Color(0.03f, 0.025f, 0.02f, 0.80f);

            // Centered HoMM V Combat Results Frame (580x620 explicit sizeDelta)
            GameObject plaqueObj = new GameObject("VictoryPlaque", typeof(RectTransform), typeof(Image), typeof(Shadow));
            plaqueObj.transform.SetParent(victoryObj.transform, false);
            RectTransform pRect = plaqueObj.GetComponent<RectTransform>();
            pRect.anchorMin = new Vector2(0.5f, 0.5f);
            pRect.anchorMax = new Vector2(0.5f, 0.5f);
            pRect.pivot = new Vector2(0.5f, 0.5f);
            pRect.anchoredPosition = Vector2.zero;
            pRect.sizeDelta = new Vector2(580f, 620f);
            MedievalUITheme.ApplyIronPanel(plaqueObj.GetComponent<Image>());
            Shadow sh = plaqueObj.GetComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.90f);
            sh.effectDistance = new Vector2(0f, -10f);

            // Top-Left Title: "Combat Results" (fontSize = 24)
            GameObject titleObj = new GameObject("ResultsTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(plaqueObj.transform, false);
            RectTransform titleRect = titleObj.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = new Vector2(0f, 1f);
            titleRect.pivot = new Vector2(0f, 1f);
            titleRect.anchoredPosition = new Vector2(22f, -12f);
            titleRect.sizeDelta = new Vector2(536f, 34f);
            TextMeshProUGUI titleTxt = titleObj.GetComponent<TextMeshProUGUI>();
            titleTxt.alignment = TextAlignmentOptions.MidlineLeft;
            titleTxt.fontSize = 24f;
            titleTxt.fontStyle = FontStyles.Bold;
            titleTxt.color = MedievalUITheme.GoldHighlight;
            titleTxt.raycastTarget = false;
            titleTxt.text = "Combat Results";

            // Main Recessed Inner Well (536x492 explicit sizeDelta)
            GameObject wellObj = new GameObject("ResultsWell", typeof(RectTransform), typeof(Image));
            wellObj.transform.SetParent(plaqueObj.transform, false);
            RectTransform wellRect = wellObj.GetComponent<RectTransform>();
            wellRect.anchorMin = new Vector2(0.5f, 1f);
            wellRect.anchorMax = new Vector2(0.5f, 1f);
            wellRect.pivot = new Vector2(0.5f, 1f);
            wellRect.anchoredPosition = new Vector2(0f, -54f);
            wellRect.sizeDelta = new Vector2(536f, 492f);
            MedievalUITheme.ApplyInnerWell(wellObj.GetComponent<Image>());

            // --- UPPER RESULTS HEADER (~195px tall, NO Hero portraits) ---
            GameObject crestFrameObj = new GameObject("CombatCrestFrame", typeof(RectTransform), typeof(Image));
            crestFrameObj.transform.SetParent(wellObj.transform, false);
            RectTransform crestFrameRect = crestFrameObj.GetComponent<RectTransform>();
            crestFrameRect.anchorMin = new Vector2(0f, 1f);
            crestFrameRect.anchorMax = new Vector2(0f, 1f);
            crestFrameRect.pivot = new Vector2(0f, 1f);
            crestFrameRect.anchoredPosition = new Vector2(26f, -42f);
            crestFrameRect.sizeDelta = new Vector2(110f, 110f);
            MedievalUITheme.ApplyIronPanel(crestFrameObj.GetComponent<Image>());
            Outline crestOutline = crestFrameObj.AddComponent<Outline>();
            crestOutline.effectColor = mySideWon ? MedievalUITheme.BronzeBright : MedievalUITheme.WaxCrimsonBright;
            crestOutline.effectDistance = new Vector2(1.6f, -1.6f);

            GameObject crestIconObj = new GameObject("CombatCrestIcon", typeof(RectTransform), typeof(Image));
            crestIconObj.transform.SetParent(crestFrameObj.transform, false);
            RectTransform crestIconRect = crestIconObj.GetComponent<RectTransform>();
            crestIconRect.anchorMin = new Vector2(0.5f, 0.5f);
            crestIconRect.anchorMax = new Vector2(0.5f, 0.5f);
            crestIconRect.pivot = new Vector2(0.5f, 0.5f);
            crestIconRect.anchoredPosition = Vector2.zero;
            crestIconRect.sizeDelta = new Vector2(90f, 90f);
            Image crestImg = crestIconObj.GetComponent<Image>();
            crestImg.sprite = MedievalUITheme.IconStatAttack;
            crestImg.preserveAspect = true;
            crestImg.color = Color.white;
            crestImg.raycastTarget = false;

            // Stacked Header Lines (Right of Crest)
            GameObject line1Obj = new GameObject("OutcomeLine", typeof(RectTransform), typeof(TextMeshProUGUI));
            line1Obj.transform.SetParent(wellObj.transform, false);
            RectTransform l1Rect = line1Obj.GetComponent<RectTransform>();
            l1Rect.anchorMin = new Vector2(0f, 1f);
            l1Rect.anchorMax = new Vector2(0f, 1f);
            l1Rect.pivot = new Vector2(0f, 1f);
            l1Rect.anchoredPosition = new Vector2(156f, -44f);
            l1Rect.sizeDelta = new Vector2(360f, 28f);
            TextMeshProUGUI l1Txt = line1Obj.GetComponent<TextMeshProUGUI>();
            l1Txt.alignment = TextAlignmentOptions.MidlineLeft;
            l1Txt.fontSize = 20f;
            l1Txt.fontStyle = FontStyles.Bold | FontStyles.Italic;
            l1Txt.color = mySideWon ? MedievalUITheme.GoldHighlight : MedievalUITheme.WaxCrimsonBright;
            l1Txt.raycastTarget = false;
            l1Txt.text = mySideWon ? "Victory!" : "Defeat!";

            GameObject line2Obj = new GameObject("OutcomeSubline", typeof(RectTransform), typeof(TextMeshProUGUI));
            line2Obj.transform.SetParent(wellObj.transform, false);
            RectTransform l2Rect = line2Obj.GetComponent<RectTransform>();
            l2Rect.anchorMin = new Vector2(0f, 1f);
            l2Rect.anchorMax = new Vector2(0f, 1f);
            l2Rect.pivot = new Vector2(0f, 1f);
            l2Rect.anchoredPosition = new Vector2(156f, -76f);
            l2Rect.sizeDelta = new Vector2(360f, 24f);
            TextMeshProUGUI l2Txt = line2Obj.GetComponent<TextMeshProUGUI>();
            l2Txt.alignment = TextAlignmentOptions.MidlineLeft;
            l2Txt.fontSize = 15f;
            l2Txt.color = MedievalUITheme.IvoryLight;
            l2Txt.raycastTarget = false;
            l2Txt.text = mySideWon ? "The enemy has been defeated" : "Your army has been defeated";

            GameObject line3Obj = new GameObject("OutcomeDetailLine", typeof(RectTransform), typeof(TextMeshProUGUI));
            line3Obj.transform.SetParent(wellObj.transform, false);
            RectTransform l3Rect = line3Obj.GetComponent<RectTransform>();
            l3Rect.anchorMin = new Vector2(0f, 1f);
            l3Rect.anchorMax = new Vector2(0f, 1f);
            l3Rect.pivot = new Vector2(0f, 1f);
            l3Rect.anchoredPosition = new Vector2(156f, -122f);
            l3Rect.sizeDelta = new Vector2(360f, 24f);
            TextMeshProUGUI l3Txt = line3Obj.GetComponent<TextMeshProUGUI>();
            l3Txt.alignment = TextAlignmentOptions.MidlineLeft;
            l3Txt.fontSize = 15f;
            l3Txt.color = MedievalUITheme.IvoryLight;
            l3Txt.raycastTarget = false;
            if (isChallenge && gdm != null)
            {
                string curr = string.IsNullOrEmpty(gdm.activeChallengeCurrencyName) ? "Gold" : gdm.activeChallengeCurrencyName;
                if (mySideWon)
                {
                    string bestTag = challengeNewBest ? "New Best!" : $"Best: {challengeBestSpent:N0}";
                    l3Txt.text = $"Spent <color={MedievalUITheme.HexGold}><b>{gdm.activeChallengeCurrencySpent:N0}</b></color> / {gdm.activeChallengeBudget:N0} {curr} ({bestTag})";
                }
                else
                {
                    l3Txt.text = $"Defeated in Round {_combatRound} - Adjust draft and retry";
                }
            }
            else
            {
                l3Txt.text = grantsWorldXp
                    ? $"Your hero gains <color={MedievalUITheme.HexGold}><b>1200</b></color> exp."
                    : $"Battle ended in Round {_combatRound}";
            }

            // Ornate Divider separating header and casualty rows (y = -194)
            GameObject divObj = new GameObject("ResultsDivider", typeof(RectTransform), typeof(Image));
            divObj.transform.SetParent(wellObj.transform, false);
            RectTransform dRect = divObj.GetComponent<RectTransform>();
            dRect.anchorMin = new Vector2(0.5f, 1f);
            dRect.anchorMax = new Vector2(0.5f, 1f);
            dRect.pivot = new Vector2(0.5f, 1f);
            dRect.anchoredPosition = new Vector2(0f, -194f);
            dRect.sizeDelta = new Vector2(484f, 8f);
            Image divImg = divObj.GetComponent<Image>();
            divImg.sprite = MedievalUITheme.OrnateDividerSprite;
            divImg.raycastTarget = false;

            // --- LOWER CASUALTIES BLOCK (Two Fixed 7-Slot 64x64 Rows) ---
            BuildFixedCasualtySlotRow(
                wellObj.transform,
                "LostUnitsRow",
                headerLabel: "Lost units",
                headerY: -214f,
                entries: lostEntries);

            BuildFixedCasualtySlotRow(
                wellObj.transform,
                "DestroyedUnitsRow",
                headerLabel: "Destroyed units",
                headerY: -346f,
                entries: destroyedEntries);

            // Bottom-Right Compact OK Button (116x38 at (-22, 16))
            GameObject okBtnObj = new GameObject("ReturnButton", typeof(RectTransform), typeof(Image), typeof(Button));
            okBtnObj.transform.SetParent(plaqueObj.transform, false);
            RectTransform okRect = okBtnObj.GetComponent<RectTransform>();
            okRect.anchorMin = new Vector2(1f, 0f);
            okRect.anchorMax = new Vector2(1f, 0f);
            okRect.pivot = new Vector2(1f, 0f);
            okRect.anchoredPosition = new Vector2(-22f, 16f);
            okRect.sizeDelta = new Vector2(116f, 38f);

            Button okBtn = okBtnObj.GetComponent<Button>();
            okBtn.onClick.AddListener(ReturnToWorldMap);

            GameObject okLblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            okLblObj.transform.SetParent(okBtnObj.transform, false);
            StretchFull(okLblObj.GetComponent<RectTransform>());
            TextMeshProUGUI okLbl = okLblObj.GetComponent<TextMeshProUGUI>();
            okLbl.text = isChallenge ? "<b>CHALLENGES</b>" : (isQuickDuel ? "<b>MAIN MENU</b>" : "<b>OK</b>");
            okLbl.fontSize = 14f;
            okLbl.color = MedievalUITheme.IvoryLight;
            okLbl.alignment = TextAlignmentOptions.Center;
            okLbl.raycastTarget = false;

            MedievalUITheme.ApplyIronButton(okBtn, okLbl, primaryAccent: true);

            if (!isQuickDuel && !isChallenge)
            {
                SyncSurvivingArmyToGameData();
            }
        }

        private class CombatResultSlotEntry
        {
            public bool IsHero;
            public Sprite Portrait;
            public int Count;
        }

        private List<CombatResultSlotEntry> BuildCombatResultEntries(int playerIndex, bool sideLost)
        {
            List<CombatResultSlotEntry> entries = new List<CombatResultSlotEntry>();

            // 1. Slain Hero first (Slot 0 ONLY if this side lost AND actually had a real Hero participant)
            if (sideLost && _turnManager != null && _turnManager.HasParticipatingHero(playerIndex))
            {
                Heroes.Hero slainHero = _turnManager.GetParticipatingHero(playerIndex);
                HommClone.World.HeroData heroData = ResolveHeroData(playerIndex);
                Sprite heroPortrait = ResolveHeroPortrait(slainHero, heroData);
                entries.Add(new CombatResultSlotEntry
                {
                    IsHero = true,
                    Portrait = heroPortrait,
                    Count = 0
                });
            }

            // 2. Lost/Destroyed troop stacks ONLY (strictly LostCount > 0)
            if (_turnManager != null)
            {
                List<BattleStackCasualty> report = _turnManager.BuildCasualtyReport(playerIndex);
                for (int i = 0; i < report.Count; i++)
                {
                    BattleStackCasualty item = report[i];
                    if (item == null || item.Data == null || item.LostCount <= 0) continue;

                    Sprite portrait = MedievalUITheme.LoadRealCreaturePortrait(item.Data) ?? item.Data.Icon;
                    entries.Add(new CombatResultSlotEntry
                    {
                        IsHero = false,
                        Portrait = portrait,
                        Count = item.LostCount
                    });
                }
            }

            return entries;
        }

        private void BuildFixedCasualtySlotRow(
            Transform parent,
            string rowName,
            string headerLabel,
            float headerY,
            List<CombatResultSlotEntry> entries)
        {
            const int visibleSlots = 7;
            const float slotSize = 64f;
            const float slotSpacing = 6f;
            const float stripWidth = visibleSlots * slotSize + (visibleSlots - 1) * slotSpacing; // 484px

            // Centered Italic Row Header (fontSize = 16)
            GameObject hdrObj = new GameObject($"{rowName}_Header", typeof(RectTransform), typeof(TextMeshProUGUI));
            hdrObj.transform.SetParent(parent, false);
            RectTransform hdrRect = hdrObj.GetComponent<RectTransform>();
            hdrRect.anchorMin = new Vector2(0.5f, 1f);
            hdrRect.anchorMax = new Vector2(0.5f, 1f);
            hdrRect.pivot = new Vector2(0.5f, 1f);
            hdrRect.anchoredPosition = new Vector2(0f, headerY);
            hdrRect.sizeDelta = new Vector2(stripWidth, 24f);
            TextMeshProUGUI hdrTxt = hdrObj.GetComponent<TextMeshProUGUI>();
            hdrTxt.alignment = TextAlignmentOptions.Center;
            hdrTxt.fontSize = 16f;
            hdrTxt.fontStyle = FontStyles.Italic;
            hdrTxt.color = MedievalUITheme.IvoryLight;
            hdrTxt.raycastTarget = false;
            hdrTxt.text = headerLabel;

            // Fixed 7-Slot Container (484x64 explicit sizeDelta)
            float stripY = headerY - 32f;
            GameObject stripObj = new GameObject($"{rowName}_Strip", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            stripObj.transform.SetParent(parent, false);
            RectTransform stripRect = stripObj.GetComponent<RectTransform>();
            stripRect.anchorMin = new Vector2(0.5f, 1f);
            stripRect.anchorMax = new Vector2(0.5f, 1f);
            stripRect.pivot = new Vector2(0.5f, 1f);
            stripRect.anchoredPosition = new Vector2(0f, stripY);
            stripRect.sizeDelta = new Vector2(stripWidth, slotSize);

            HorizontalLayoutGroup hlg = stripObj.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(0, 0, 0, 0);
            hlg.spacing = slotSpacing;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            Image[] slotPortraitImgs = new Image[visibleSlots];
            TextMeshProUGUI[] slotCountLabels = new TextMeshProUGUI[visibleSlots];

            for (int i = 0; i < visibleSlots; i++)
            {
                GameObject slotObj = new GameObject($"Slot_{i}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                slotObj.transform.SetParent(stripObj.transform, false);

                RectTransform slotRect = slotObj.GetComponent<RectTransform>();
                slotRect.sizeDelta = new Vector2(slotSize, slotSize);

                LayoutElement le = slotObj.GetComponent<LayoutElement>();
                le.minWidth = slotSize;
                le.preferredWidth = slotSize;
                le.minHeight = slotSize;
                le.preferredHeight = slotSize;

                Image slotBg = slotObj.GetComponent<Image>();
                MedievalUITheme.ApplyInnerWell(slotBg);
                slotBg.raycastTarget = false;

                Outline slotBorder = slotObj.AddComponent<Outline>();
                slotBorder.effectColor = MedievalUITheme.BronzeDark;
                slotBorder.effectDistance = new Vector2(1.2f, -1.2f);

                // Portrait Image (58x58 inset inside 64x64 square)
                GameObject portObj = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
                portObj.transform.SetParent(slotObj.transform, false);
                RectTransform portRect = portObj.GetComponent<RectTransform>();
                portRect.anchorMin = new Vector2(0.5f, 0.5f);
                portRect.anchorMax = new Vector2(0.5f, 0.5f);
                portRect.pivot = new Vector2(0.5f, 0.5f);
                portRect.anchoredPosition = Vector2.zero;
                portRect.sizeDelta = new Vector2(58f, 58f);

                Image portImg = portObj.GetComponent<Image>();
                portImg.preserveAspect = true;
                portImg.raycastTarget = false;
                portObj.SetActive(false);
                slotPortraitImgs[i] = portImg;

                // Crisp Bold White Lost Count Number (Bottom-Right Corner, fontSize = 16)
                GameObject cntObj = new GameObject("Count", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(Shadow), typeof(Outline));
                cntObj.transform.SetParent(slotObj.transform, false);
                RectTransform cntRect = cntObj.GetComponent<RectTransform>();
                cntRect.anchorMin = new Vector2(1f, 0f);
                cntRect.anchorMax = new Vector2(1f, 0f);
                cntRect.pivot = new Vector2(1f, 0f);
                cntRect.anchoredPosition = new Vector2(-3f, 1f);
                cntRect.sizeDelta = new Vector2(58f, 22f);

                TextMeshProUGUI cntTxt = cntObj.GetComponent<TextMeshProUGUI>();
                cntTxt.alignment = TextAlignmentOptions.BottomRight;
                cntTxt.fontSize = 16f;
                cntTxt.fontStyle = FontStyles.Bold;
                cntTxt.color = Color.white;
                cntTxt.textWrappingMode = TextWrappingModes.NoWrap;
                cntTxt.overflowMode = TextOverflowModes.Overflow;
                cntTxt.raycastTarget = false;

                Outline cntOutline = cntObj.GetComponent<Outline>();
                cntOutline.effectColor = new Color(0f, 0f, 0f, 0.95f);
                cntOutline.effectDistance = new Vector2(1.2f, -1.2f);

                Shadow cntShadow = cntObj.GetComponent<Shadow>();
                cntShadow.effectColor = new Color(0f, 0f, 0f, 0.95f);
                cntShadow.effectDistance = new Vector2(1.5f, -1.5f);

                cntObj.SetActive(false);
                slotCountLabels[i] = cntTxt;
            }

            int pageOffset = 0;
            int totalEntries = entries != null ? entries.Count : 0;
            bool needsPaging = totalEntries > visibleSlots;

            Button prevBtn = null;
            Button nextBtn = null;

            System.Action refreshSlots = () =>
            {
                for (int i = 0; i < visibleSlots; i++)
                {
                    int entryIdx = pageOffset + i;
                    if (entries != null && entryIdx >= 0 && entryIdx < entries.Count)
                    {
                        CombatResultSlotEntry entry = entries[entryIdx];
                        Image pImg = slotPortraitImgs[i];
                        pImg.gameObject.SetActive(true);
                        if (entry.Portrait != null)
                        {
                            pImg.sprite = entry.Portrait;
                            pImg.color = Color.white;
                        }
                        else
                        {
                            pImg.sprite = null;
                            pImg.color = new Color(0.14f, 0.12f, 0.10f, 1f);
                        }

                        TextMeshProUGUI cTxt = slotCountLabels[i];
                        if (entry.IsHero)
                        {
                            cTxt.gameObject.SetActive(false);
                        }
                        else
                        {
                            cTxt.text = entry.Count.ToString();
                            cTxt.gameObject.SetActive(true);
                        }
                    }
                    else
                    {
                        slotPortraitImgs[i].gameObject.SetActive(false);
                        slotCountLabels[i].gameObject.SetActive(false);
                    }
                }

                if (prevBtn != null) prevBtn.interactable = (pageOffset > 0);
                if (nextBtn != null) nextBtn.interactable = (pageOffset + visibleSlots < totalEntries);
            };

            if (needsPaging)
            {
                prevBtn = CreateResultsPagerButton(parent, $"{rowName}_PrevBtn", "<", new Vector2(-254f, stripY - 10f), () =>
                {
                    if (pageOffset > 0)
                    {
                        pageOffset--;
                        refreshSlots();
                    }
                });

                nextBtn = CreateResultsPagerButton(parent, $"{rowName}_NextBtn", ">", new Vector2(254f, stripY - 10f), () =>
                {
                    if (pageOffset + visibleSlots < totalEntries)
                    {
                        pageOffset++;
                        refreshSlots();
                    }
                });
            }

            refreshSlots();
        }

        private Button CreateResultsPagerButton(Transform parent, string objName, string symbol, Vector2 anchoredPos, System.Action onClick)
        {
            GameObject btnObj = new GameObject(objName, typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);
            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(20f, 44f);

            Button btn = btnObj.GetComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());

            GameObject lblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblObj.transform.SetParent(btnObj.transform, false);
            StretchFull(lblObj.GetComponent<RectTransform>());
            TextMeshProUGUI lbl = lblObj.GetComponent<TextMeshProUGUI>();
            lbl.alignment = TextAlignmentOptions.Center;
            lbl.fontSize = 14f;
            lbl.color = MedievalUITheme.GoldHighlight;
            lbl.raycastTarget = false;
            lbl.text = $"<b>{symbol}</b>";

            MedievalUITheme.ApplyIronButton(btn, lbl, primaryAccent: false);
            return btn;
        }

        public void ReturnToWorldMap()
        {
            var manager = HommClone.World.GameDataManager.GetOrCreateInstance();
            bool isQuickDuel = manager != null &&
                (manager.battleLaunchMode == HommClone.World.GameDataManager.BattleLaunchMode.QuickDuel ||
                 manager.gameMode == HommClone.World.GameDataManager.GameMode.QuickDuel);
            bool isChallenge = manager != null &&
                (manager.battleLaunchMode == HommClone.World.GameDataManager.BattleLaunchMode.Challenge ||
                 manager.gameMode == HommClone.World.GameDataManager.GameMode.Challenge);

            if (isQuickDuel || isChallenge)
            {
                var menuAudio = HommClone.Audio.AudioManager.Instance;
                if (menuAudio != null)
                {
                    menuAudio.StopSFX();
                    menuAudio.PlayMenuMusic();
                }

                if (manager != null)
                {
                    manager.openChallengesOnMainMenuReturn = isChallenge;
                    manager.ClearBattleLaunchContext();
                }

                if (Application.CanStreamedLevelBeLoaded("MainMenuScene"))
                {
                    UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenuScene");
                }
                else
                {
                    UnityEngine.SceneManagement.SceneManager.LoadScene(0);
                }
                return;
            }

            SyncSurvivingArmyToGameData();

            var net = Network.GameNetManager.Instance;
            if (net != null && net.IsConnected)
            {
                net.BroadcastBattleAction(new Network.NetBattleActionData { actionType = Network.NetBattleActionType.ReturnToWorld });
            }

            var audioManager = HommClone.Audio.AudioManager.Instance;
            if (audioManager != null)
            {
                audioManager.StopSFX();
                audioManager.PlayWorldMapMusic();
            }

            if (manager != null)
            {
                manager.isReturningFromBattle = true;
            }

            int sceneCount = UnityEngine.SceneManagement.SceneManager.sceneCountInBuildSettings;
            if (sceneCount > 1)
            {
                try
                {
                    UnityEngine.SceneManagement.SceneManager.LoadScene("WorldMapScene");
                }
                catch
                {
                    UnityEngine.SceneManagement.SceneManager.LoadScene(0);
                }
            }
            else
            {
                if (_canvasObj != null)
                {
                    var victoryPanel = _canvasObj.transform.Find("VictoryPanel");
                    if (victoryPanel != null) Destroy(victoryPanel.gameObject);
                }

                var worldGrid = FindFirstObjectByType<World.WorldGridManager>(FindObjectsInactive.Include);
                if (worldGrid != null) worldGrid.gameObject.SetActive(true);

                var worldHero = FindFirstObjectByType<World.WorldHero>(FindObjectsInactive.Include);
                if (worldHero != null) worldHero.gameObject.SetActive(true);

                var worldMap = FindFirstObjectByType<World.WorldMapManager>();
                if (worldMap != null)
                {
                    worldMap.UpdateUI();
                }
                Debug.Log("[BattleUIManager] Returned to World Map view!");
            }
        }

        /// <summary>
        /// Saves surviving army units back to the hero in GameDataManager.
        /// </summary>
        public void SyncSurvivingArmyToGameData()
        {
            var manager = HommClone.World.GameDataManager.GetOrCreateInstance();
            if (manager == null) return;

            var allStacks = FindObjectsByType<CreatureStack>(FindObjectsSortMode.None);

            if (manager.isPvPBattle)
            {
                if (manager.player1Hero != null)
                {
                    manager.player1Hero.army = GetSurvivingArmyForPlayer(allStacks, 1);
                    if (manager.player1Hero.army.Count == 0)
                    {
                        manager.player1Hero.isDead = true;
                    }
                    Debug.Log($"[BattleUIManager] Saved surviving army for P1 ({manager.player1Hero.heroName}): {manager.player1Hero.army.Count} stacks left. isDead: {manager.player1Hero.isDead}");
                }
                if (manager.player2Hero != null)
                {
                    manager.player2Hero.army = GetSurvivingArmyForPlayer(allStacks, 2);
                    if (manager.player2Hero.army.Count == 0)
                    {
                        manager.player2Hero.isDead = true;
                    }
                    Debug.Log($"[BattleUIManager] Saved surviving army for P2 ({manager.player2Hero.heroName}): {manager.player2Hero.army.Count} stacks left. isDead: {manager.player2Hero.isDead}");
                }
            }
            else
            {
                var activeHero = manager.GetActiveHero();
                if (activeHero != null)
                {
                    activeHero.army = GetSurvivingArmyForPlayer(allStacks, 1);
                    if (activeHero.army.Count == 0)
                    {
                        activeHero.isDead = true;
                    }
                    Debug.Log($"[BattleUIManager] Saved surviving army for '{activeHero.heroName}': {activeHero.army.Count} stacks remaining. isDead: {activeHero.isDead}");
                }
            }
        }

        private List<World.ArmySlot> GetSurvivingArmyForPlayer(CreatureStack[] stacks, int playerIndex)
        {
            List<World.ArmySlot> result = new List<World.ArmySlot>();
            if (stacks == null) return result;

            foreach (var stack in stacks)
            {
                if (stack != null && stack.PlayerIndex == playerIndex && !stack.IsDead && stack.Count > 0 && stack.Data != null)
                {
                    result.Add(new World.ArmySlot(stack.Data, stack.Count));
                }
            }

            return result;
        }

        public void ToggleSpellBook()
        {
            if (_spellBookPanel != null && _spellBookPanel.activeSelf)
            {
                HideSpellBook();
            }
            else
            {
                _spellBookPageIndex = 0;
                ShowSpellBook();
            }
        }

        public void HideSpellBook()
        {
            bool wasOpen = _spellBookPanel != null && _spellBookPanel.activeSelf;
            _hoveredSpellTooltipContent = null;
            if (_spellBookPanel != null)
            {
                _spellBookPanel.SetActive(false);
            }
            HideHoverTooltip();
            if (wasOpen)
            {
                RefreshUI();
            }
        }

        /// <summary>
        /// True while the pointer is on the button of the active stack's ability.
        /// </summary>
        public bool IsAbilityButtonHovered { get; private set; }

        public void ShowSpellTargetingHint(Spell spell)
        {
            if (spell == null) return;
            ShowTargetingHint(spell.SpellName, spell.IsAreaOfEffect
                ? "Left-Click any tile: Cast (Friendly Fire)"
                : "Left-Click: Cast");
        }

        /// <summary>
        /// Shows what is being targeted, and how, at the top of the screen.
        /// </summary>
        public void ShowTargetingHint(string actionName, string prompt)
        {
            if (_canvasObj == null) return;

            if (_spellTargetingHintBar == null)
            {
                _spellTargetingHintBar = new GameObject("SpellTargetingHintBar", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
                _spellTargetingHintBar.transform.SetParent(_canvasObj.transform, false);

                RectTransform rt = _spellTargetingHintBar.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 1f);
                rt.anchorMax = new Vector2(0.5f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2(0f, -74f);
                rt.sizeDelta = new Vector2(600f, 36f);
                rt.localScale = Vector3.one;

                CanvasGroup cg = _spellTargetingHintBar.GetComponent<CanvasGroup>();
                cg.blocksRaycasts = false;
                cg.interactable = false;

                Image bg = _spellTargetingHintBar.GetComponent<Image>();
                MedievalUITheme.ApplyIronPanel(bg);
                bg.raycastTarget = false;

                Outline outline = _spellTargetingHintBar.AddComponent<Outline>();
                outline.effectColor = MedievalUITheme.GoldHighlight;
                outline.effectDistance = new Vector2(1.4f, -1.4f);

                Shadow shadow = _spellTargetingHintBar.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0f, 0f, 0.65f);
                shadow.effectDistance = new Vector2(0f, -4f);

                GameObject txtObj = new GameObject("HintText", typeof(RectTransform), typeof(TextMeshProUGUI));
                txtObj.transform.SetParent(_spellTargetingHintBar.transform, false);
                RectTransform tRect = txtObj.GetComponent<RectTransform>();
                tRect.anchorMin = Vector2.zero;
                tRect.anchorMax = Vector2.one;
                tRect.offsetMin = new Vector2(14f, 2f);
                tRect.offsetMax = new Vector2(-14f, -2f);
                tRect.localScale = Vector3.one;

                _spellTargetingHintText = txtObj.GetComponent<TextMeshProUGUI>();
                _spellTargetingHintText.fontSize = 14.5f;
                _spellTargetingHintText.alignment = TextAlignmentOptions.Center;
                _spellTargetingHintText.color = MedievalUITheme.IvoryLight;
                _spellTargetingHintText.textWrappingMode = TextWrappingModes.NoWrap;
                _spellTargetingHintText.overflowMode = TextOverflowModes.Ellipsis;
                _spellTargetingHintText.raycastTarget = false;
            }

            string cleanName = MedievalUITheme.SanitizeAscii(actionName);
            _spellTargetingHintText.text =
                $"Targeting: <color={MedievalUITheme.HexGold}><b>{cleanName}</b></color>  |  {prompt}  |  Right-Click / Esc: Cancel";
            _spellTargetingHintBar.SetActive(true);
            _spellTargetingHintBar.transform.SetAsLastSibling();
        }

        public void HideSpellTargetingHint()
        {
            if (_spellTargetingHintBar != null)
            {
                _spellTargetingHintBar.SetActive(false);
            }
        }

        private void SuppressCombatHudForSpellBook()
        {
            _hoveredSpellTooltipContent = null;
            HideHoverTooltip();
            HideSpellTargetingHint();
            HideUnitInfoPanel();
            SetCombatLogExpanded(false);
            if (_bottomCommandDock != null) _bottomCommandDock.SetActive(false);
            if (_bottomRightActionDock != null) _bottomRightActionDock.SetActive(false);
            if (_combatLogBar != null) _combatLogBar.SetActive(false);
            if (_autoCombatDock != null) _autoCombatDock.SetActive(false);
            if (_topBannerObj != null) _topBannerObj.SetActive(false);
        }

        private int _selectedSpellTab = 0; // 0 = All, 1+ = school index from BuildOrderedSpellSchools()

        public void ShowSpellBook()
        {
            if (_turnManager == null || _turnManager.ActiveUnit == null || _canvasObj == null) return;
            Turns.ITimelineParticipant active = _turnManager.ActiveUnit;

            List<Spell> spells = null;
            int currentMana = 0;
            int maxMana = 0;
            HommClone.World.HeroData heroData = null;

            if (active is Heroes.Hero hero)
            {
                spells = hero.Spells;
                currentMana = hero.CurrentMana;
                maxMana = hero.MaxMana;
                heroData = ResolveHeroData(hero.PlayerIndex);
            }
            else if (active is CreatureStack stack)
            {
                spells = stack.Spells;
                currentMana = stack.CurrentMana;
                maxMana = stack.MaxMana;
            }

            if (spells == null || spells.Count == 0 || maxMana == 0) return;

            // 1. Create or reuse full-screen dimmed raycast-blocking backdrop above all HUD layers
            if (_spellBookPanel == null)
            {
                _spellBookPanel = new GameObject("SpellBookPanel", typeof(RectTransform), typeof(Image));
                _spellBookPanel.transform.SetParent(_canvasObj.transform, false);
            }
            else
            {
                Shadow legacyShadow = _spellBookPanel.GetComponent<Shadow>();
                if (legacyShadow != null) Destroy(legacyShadow);
            }

            RectTransform backdropRect = _spellBookPanel.GetComponent<RectTransform>();
            StretchFull(backdropRect);
            backdropRect.localScale = Vector3.one;

            Image backdropImg = _spellBookPanel.GetComponent<Image>();
            backdropImg.sprite = null;
            backdropImg.type = Image.Type.Simple;
            backdropImg.color = new Color(0f, 0f, 0f, 0.52f);
            backdropImg.raycastTarget = true;

            _spellBookPanel.SetActive(true);
            SuppressCombatHudForSpellBook();
            _spellBookPanel.transform.SetAsLastSibling();

            foreach (Transform child in _spellBookPanel.transform)
            {
                Destroy(child.gameObject);
            }

            // Build ordered school tabs: 0 = All, followed by every MagicSchool enum value
            List<MagicSchool> orderedSchools = BuildOrderedSpellSchools();
            int totalTabs = 1 + orderedSchools.Count;
            if (_selectedSpellTab < 0 || _selectedSpellTab >= totalTabs)
            {
                _selectedSpellTab = 0;
            }

            // Filter spells by selected school tab
            List<Spell> filteredSpells = new List<Spell>();
            for (int i = 0; i < spells.Count; i++)
            {
                Spell s = spells[i];
                if (s == null) continue;
                if (_selectedSpellTab == 0 || s.School == orderedSchools[_selectedSpellTab - 1])
                {
                    filteredSpells.Add(s);
                }
            }

            const int spellsPerSpread = 6;
            int totalPages = Mathf.Max(1, Mathf.CeilToInt(filteredSpells.Count / (float)spellsPerSpread));
            _spellBookPageIndex = Mathf.Clamp(_spellBookPageIndex, 0, totalPages - 1);

            // 2. Centered Spacious Open-Book Container (1260 x 760 at (0, 26))
            GameObject bookRoot = new GameObject("GrimoireBook", typeof(RectTransform));
            bookRoot.transform.SetParent(_spellBookPanel.transform, false);
            RectTransform bookRect = bookRoot.GetComponent<RectTransform>();
            bookRect.anchorMin = new Vector2(0.5f, 0.5f);
            bookRect.anchorMax = new Vector2(0.5f, 0.5f);
            bookRect.pivot = new Vector2(0.5f, 0.5f);
            bookRect.anchoredPosition = new Vector2(0f, 26f);
            bookRect.localScale = Vector3.one;
            bookRect.sizeDelta = new Vector2(1260f, 760f);

            // 3. Hanging Mana Bookmark tucked underneath the book (154 x 96, slightly left of center spine)
            BuildGrimoireManaBookmark(bookRoot.transform, currentMana, maxMana);

            // 4. Right-Edge Protruding School Ribbon Bookmark Tabs (placed behind cover rim so left edge tucks cleanly)
            BuildGrimoireRightRibbonTabs(bookRoot.transform, orderedSchools);

            // 5. Leather-Bound Book Cover Frame with Iron Corner Brackets (1260 x 760)
            GameObject coverObj = new GameObject("BookCover", typeof(RectTransform), typeof(Image), typeof(Shadow));
            coverObj.transform.SetParent(bookRoot.transform, false);
            RectTransform coverRect = coverObj.GetComponent<RectTransform>();
            coverRect.anchorMin = new Vector2(0.5f, 0.5f);
            coverRect.anchorMax = new Vector2(0.5f, 0.5f);
            coverRect.pivot = new Vector2(0.5f, 0.5f);
            coverRect.anchoredPosition = Vector2.zero;
            coverRect.localScale = Vector3.one;
            coverRect.sizeDelta = new Vector2(1260f, 760f);

            Image coverImg = coverObj.GetComponent<Image>();
            coverImg.sprite = GetGrimoireCoverSprite();
            coverImg.color = Color.white;
            coverImg.raycastTarget = true;

            Shadow coverShadow = coverObj.GetComponent<Shadow>();
            coverShadow.effectColor = new Color(0f, 0f, 0f, 0.86f);
            coverShadow.effectDistance = new Vector2(0f, -14f);

            // Layered Page-Stack Thickness Edge Strips directly beneath left & right pages
            BuildGrimoirePageEdgeStack(bookRoot.transform, "LeftPageEdge", new Vector2(-304f, -352f), 576f);
            BuildGrimoirePageEdgeStack(bookRoot.transform, "RightPageEdge", new Vector2(304f, -352f), 576f);

            // 6. Open Parchment Pages: LeftPage & RightPage (each 576 x 696)
            GameObject leftPageObj = BuildGrimoirePage(bookRoot.transform, "LeftPage", new Vector2(-304f, 0f), isLeftPage: true);
            GameObject rightPageObj = BuildGrimoirePage(bookRoot.transform, "RightPage", new Vector2(304f, 0f), isLeftPage: false);

            // 7. Recessed Center Leather Spine overlapping inner gutter (44 x 724)
            GameObject spineObj = new GameObject("CenterSpine", typeof(RectTransform), typeof(Image));
            spineObj.transform.SetParent(bookRoot.transform, false);
            RectTransform spineRect = spineObj.GetComponent<RectTransform>();
            spineRect.anchorMin = new Vector2(0.5f, 0.5f);
            spineRect.anchorMax = new Vector2(0.5f, 0.5f);
            spineRect.pivot = new Vector2(0.5f, 0.5f);
            spineRect.anchoredPosition = Vector2.zero;
            spineRect.localScale = Vector3.one;
            spineRect.sizeDelta = new Vector2(44f, 724f);
            Image spineImg = spineObj.GetComponent<Image>();
            spineImg.sprite = GetGrimoireSpineSprite();
            spineImg.color = Color.white;
            spineImg.raycastTarget = false;

            // 8. Populate 3 Spacious Spells Per Page (Slots 0..2 Left, Slots 3..5 Right)
            int startIndex = _spellBookPageIndex * spellsPerSpread;
            Transform leftCol = CreateGrimoireSpellColumn(leftPageObj.transform, "LeftSpellColumn");
            Transform rightCol = CreateGrimoireSpellColumn(rightPageObj.transform, "RightSpellColumn");

            if (filteredSpells.Count == 0)
            {
                GameObject emptyObj = new GameObject("EmptySchoolNote", typeof(RectTransform), typeof(TextMeshProUGUI));
                emptyObj.transform.SetParent(leftPageObj.transform, false);
                RectTransform empRect = emptyObj.GetComponent<RectTransform>();
                empRect.anchorMin = new Vector2(0.5f, 0.5f);
                empRect.anchorMax = new Vector2(0.5f, 0.5f);
                empRect.pivot = new Vector2(0.5f, 0.5f);
                empRect.anchoredPosition = Vector2.zero;
                empRect.localScale = Vector3.one;
                empRect.sizeDelta = new Vector2(420f, 60f);

                TextMeshProUGUI empTxt = emptyObj.GetComponent<TextMeshProUGUI>();
                empTxt.alignment = TextAlignmentOptions.Center;
                empTxt.fontSize = 22f;
                empTxt.fontStyle = FontStyles.Italic;
                empTxt.color = new Color(0.32f, 0.21f, 0.11f, 0.85f);
                empTxt.raycastTarget = false;
                empTxt.text = "No spells inscribed in this school.";
            }
            else
            {
                for (int slot = 0; slot < spellsPerSpread; slot++)
                {
                    int idx = startIndex + slot;
                    if (idx >= filteredSpells.Count) break;

                    Spell spell = filteredSpells[idx];
                    Transform targetCol = (slot < 3) ? leftCol : rightCol;
                    BuildGrimoireSpellEntry(targetCol, spell, active, heroData, currentMana);
                }
            }

            // 9. Optional Page-Turn Buttons (< / >) when more than 6 spells match active school
            if (filteredSpells.Count > spellsPerSpread)
            {
                BuildGrimoirePageTurnButton(
                    leftPageObj.transform,
                    "PrevPageBtn",
                    "<",
                    anchor: new Vector2(0f, 0f),
                    pivot: new Vector2(0f, 0f),
                    anchoredPos: new Vector2(22f, 18f),
                    interactable: _spellBookPageIndex > 0,
                    onClick: () =>
                    {
                        if (_spellBookPageIndex > 0)
                        {
                            _spellBookPageIndex--;
                            HideHoverTooltip();
                            ShowSpellBook();
                        }
                    });

                BuildGrimoirePageTurnButton(
                    rightPageObj.transform,
                    "NextPageBtn",
                    ">",
                    anchor: new Vector2(1f, 0f),
                    pivot: new Vector2(1f, 0f),
                    anchoredPos: new Vector2(-98f, 18f),
                    interactable: _spellBookPageIndex < totalPages - 1,
                    onClick: () =>
                    {
                        if (_spellBookPageIndex < totalPages - 1)
                        {
                            _spellBookPageIndex++;
                            HideHoverTooltip();
                            ShowSpellBook();
                        }
                    });

                GameObject pgNumObj = new GameObject("PageNumber", typeof(RectTransform), typeof(TextMeshProUGUI));
                pgNumObj.transform.SetParent(leftPageObj.transform, false);
                RectTransform pgRect = pgNumObj.GetComponent<RectTransform>();
                pgRect.anchorMin = new Vector2(0.5f, 0f);
                pgRect.anchorMax = new Vector2(0.5f, 0f);
                pgRect.pivot = new Vector2(0.5f, 0f);
                pgRect.anchoredPosition = new Vector2(0f, 14f);
                pgRect.localScale = Vector3.one;
                pgRect.sizeDelta = new Vector2(160f, 24f);
                TextMeshProUGUI pgTxt = pgNumObj.GetComponent<TextMeshProUGUI>();
                pgTxt.alignment = TextAlignmentOptions.Center;
                pgTxt.fontSize = 15f;
                pgTxt.fontStyle = FontStyles.Italic;
                pgTxt.color = new Color(0.28f, 0.18f, 0.09f, 0.90f);
                pgTxt.raycastTarget = false;
                pgTxt.text = $"Page {_spellBookPageIndex + 1} / {totalPages}";
            }

            // 10. Bottom-Right Circular Parchment-Framed Crimson X Close Button (68 x 68 on RightPage)
            GameObject closeObj = new GameObject("GrimoireCloseBtn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Shadow));
            closeObj.transform.SetParent(rightPageObj.transform, false);
            RectTransform closeRect = closeObj.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(1f, 0f);
            closeRect.anchorMax = new Vector2(1f, 0f);
            closeRect.pivot = new Vector2(1f, 0f);
            closeRect.anchoredPosition = new Vector2(-18f, 18f);
            closeRect.localScale = Vector3.one;
            closeRect.sizeDelta = new Vector2(68f, 68f);

            Image closeImg = closeObj.GetComponent<Image>();
            closeImg.sprite = GetGrimoireCloseButtonSprite();
            closeImg.color = Color.white;

            Shadow closeShadow = closeObj.GetComponent<Shadow>();
            closeShadow.effectColor = new Color(0.18f, 0.10f, 0.04f, 0.55f);
            closeShadow.effectDistance = new Vector2(2f, -3f);

            Button closeBtn = closeObj.GetComponent<Button>();
            ColorBlock closeColors = closeBtn.colors;
            closeColors.normalColor = Color.white;
            closeColors.highlightedColor = new Color(1.08f, 1.04f, 0.96f, 1f);
            closeColors.pressedColor = new Color(0.86f, 0.78f, 0.72f, 1f);
            closeBtn.colors = closeColors;
            closeBtn.onClick.AddListener(HideSpellBook);
        }

        private static List<MagicSchool> BuildOrderedSpellSchools()
        {
            List<MagicSchool> ordered = new List<MagicSchool>();
            MagicSchool[] preferred = new MagicSchool[] { MagicSchool.Destructive, MagicSchool.Light, MagicSchool.Dark };
            for (int i = 0; i < preferred.Length; i++)
            {
                if (System.Enum.IsDefined(typeof(MagicSchool), preferred[i]) && !ordered.Contains(preferred[i]))
                {
                    ordered.Add(preferred[i]);
                }
            }
            foreach (MagicSchool s in System.Enum.GetValues(typeof(MagicSchool)))
            {
                if (!ordered.Contains(s))
                {
                    ordered.Add(s);
                }
            }
            return ordered;
        }

        private static void BuildGrimoirePageEdgeStack(Transform parent, string objName, Vector2 anchoredPos, float width)
        {
            GameObject edgeObj = new GameObject(objName, typeof(RectTransform), typeof(Image));
            edgeObj.transform.SetParent(parent, false);
            RectTransform rt = edgeObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.localScale = Vector3.one;
            rt.sizeDelta = new Vector2(width, 10f);
            Image img = edgeObj.GetComponent<Image>();
            img.color = new Color(0.70f, 0.58f, 0.39f, 1f);
            img.raycastTarget = false;
        }

        private static GameObject BuildGrimoirePage(Transform parent, string pageName, Vector2 anchoredPos, bool isLeftPage)
        {
            GameObject pageObj = new GameObject(pageName, typeof(RectTransform), typeof(Image));
            pageObj.transform.SetParent(parent, false);
            RectTransform rt = pageObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.localScale = Vector3.one;
            rt.sizeDelta = new Vector2(576f, 696f);

            Image img = pageObj.GetComponent<Image>();
            img.sprite = GetGrimoirePageSprite(isLeftPage);
            img.color = Color.white;
            img.raycastTarget = false;
            return pageObj;
        }

        private static Transform CreateGrimoireSpellColumn(Transform pageParent, string colName)
        {
            GameObject colObj = new GameObject(colName, typeof(RectTransform), typeof(VerticalLayoutGroup));
            colObj.transform.SetParent(pageParent, false);
            RectTransform rt = colObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.localScale = Vector3.one;
            rt.sizeDelta = new Vector2(440f, 652f);

            VerticalLayoutGroup vlg = colObj.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(0, 0, 0, 0);
            vlg.spacing = 14f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = false;
            vlg.childForceExpandHeight = false;
            return colObj.transform;
        }

        private void BuildGrimoireSpellEntry(
            Transform parentColumn,
            Spell spell,
            ITimelineParticipant active,
            HommClone.World.HeroData heroData,
            int currentMana)
        {
            int manaCost = spell.GetManaCost(active);
            bool canAfford = currentMana >= manaCost;
            Color schoolAccent = GetSchoolAccentColor(spell.School);
            SpellMastery castMastery = ResolveActiveCastMastery(active, spell, heroData);
            string effectSummary = BuildSpellEffectSummary(spell, active.SpellPower, castMastery);

            GameObject entryObj = new GameObject($"SpellEntry_{spell.SpellName}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            entryObj.transform.SetParent(parentColumn, false);
            RectTransform entryRect = entryObj.GetComponent<RectTransform>();
            entryRect.localScale = Vector3.one;
            entryRect.sizeDelta = new Vector2(440f, 208f);

            LayoutElement le = entryObj.GetComponent<LayoutElement>();
            le.minWidth = 440f;
            le.preferredWidth = 440f;
            le.minHeight = 208f;
            le.preferredHeight = 208f;

            Image hitImg = entryObj.GetComponent<Image>();
            hitImg.color = new Color(0f, 0f, 0f, 0f);
            hitImg.raycastTarget = true;

            Button btn = entryObj.GetComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.interactable = canAfford;

            // Framed 114 x 114 Spell Icon Medallion
            GameObject frameObj = new GameObject("IconMedallionFrame", typeof(RectTransform), typeof(Image), typeof(Shadow));
            frameObj.transform.SetParent(entryObj.transform, false);
            RectTransform frameRect = frameObj.GetComponent<RectTransform>();
            frameRect.anchorMin = new Vector2(0.5f, 1f);
            frameRect.anchorMax = new Vector2(0.5f, 1f);
            frameRect.pivot = new Vector2(0.5f, 1f);
            frameRect.anchoredPosition = new Vector2(0f, -10f);
            frameRect.localScale = Vector3.one;
            frameRect.sizeDelta = new Vector2(114f, 114f);

            Image frameImg = frameObj.GetComponent<Image>();
            MedievalUITheme.ApplyIronPanel(frameImg);
            frameImg.raycastTarget = false;

            Color baseOutlineColor = canAfford
                ? schoolAccent
                : new Color(0.45f, 0.36f, 0.28f, 0.65f);
            Outline frameOutline = frameObj.AddComponent<Outline>();
            frameOutline.effectColor = baseOutlineColor;
            frameOutline.effectDistance = new Vector2(2f, -2f);

            Shadow frameShadow = frameObj.GetComponent<Shadow>();
            frameShadow.effectColor = new Color(0.18f, 0.11f, 0.05f, 0.55f);
            frameShadow.effectDistance = new Vector2(2f, -4f);

            GameObject iconObj = new GameObject("SpellIcon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(frameObj.transform, false);
            RectTransform iconRect = iconObj.GetComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0.5f, 0.5f);
            iconRect.anchorMax = new Vector2(0.5f, 0.5f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.anchoredPosition = Vector2.zero;
            iconRect.localScale = Vector3.one;
            iconRect.sizeDelta = new Vector2(100f, 100f);

            Image iconImg = iconObj.GetComponent<Image>();
            iconImg.sprite = GetSpellGrimoireIcon(spell);
            iconImg.preserveAspect = true;
            iconImg.color = canAfford ? Color.white : new Color(0.55f, 0.50f, 0.48f, 0.60f);
            iconImg.raycastTarget = false;

            // Spell Name (Centered Bold Italic Dark Sepia Ink, fontSize = 23)
            GameObject nameObj = new GameObject("SpellName", typeof(RectTransform), typeof(TextMeshProUGUI));
            nameObj.transform.SetParent(entryObj.transform, false);
            RectTransform nameRect = nameObj.GetComponent<RectTransform>();
            nameRect.anchorMin = new Vector2(0.5f, 1f);
            nameRect.anchorMax = new Vector2(0.5f, 1f);
            nameRect.pivot = new Vector2(0.5f, 1f);
            nameRect.anchoredPosition = new Vector2(0f, -132f);
            nameRect.localScale = Vector3.one;
            nameRect.sizeDelta = new Vector2(420f, 32f);

            TextMeshProUGUI nameTxt = nameObj.GetComponent<TextMeshProUGUI>();
            nameTxt.alignment = TextAlignmentOptions.Center;
            nameTxt.fontSize = 23f;
            nameTxt.fontStyle = FontStyles.Bold | FontStyles.Italic;
            nameTxt.textWrappingMode = TextWrappingModes.NoWrap;
            nameTxt.overflowMode = TextOverflowModes.Ellipsis;
            nameTxt.color = canAfford
                ? new Color(0.165f, 0.102f, 0.047f, 1f) // #2A1A0C
                : new Color(0.35f, 0.25f, 0.17f, 0.65f);
            nameTxt.raycastTarget = false;
            nameTxt.text = MedievalUITheme.SanitizeAscii(spell.SpellName);

            // Mana Cost (Centered Italic Sepia Ink, fontSize = 19; dark crimson if unaffordable)
            GameObject costObj = new GameObject("ManaCost", typeof(RectTransform), typeof(TextMeshProUGUI));
            costObj.transform.SetParent(entryObj.transform, false);
            RectTransform costRect = costObj.GetComponent<RectTransform>();
            costRect.anchorMin = new Vector2(0.5f, 1f);
            costRect.anchorMax = new Vector2(0.5f, 1f);
            costRect.pivot = new Vector2(0.5f, 1f);
            costRect.anchoredPosition = new Vector2(0f, -166f);
            costRect.localScale = Vector3.one;
            costRect.sizeDelta = new Vector2(420f, 26f);

            TextMeshProUGUI costTxt = costObj.GetComponent<TextMeshProUGUI>();
            costTxt.alignment = TextAlignmentOptions.Center;
            costTxt.fontSize = 19f;
            costTxt.fontStyle = FontStyles.Italic;
            costTxt.color = canAfford
                ? new Color(0.231f, 0.141f, 0.071f, 1f) // #3B2412
                : new Color(0.608f, 0.110f, 0.110f, 1f); // #9B1C1C
            costTxt.raycastTarget = false;
            costTxt.text = $"Mana: {manaCost}";

            // Hover Tooltip with Live SpellPower-Scaled Effect Description & Subtle Frame Highlight
            string schoolHex = ColorUtility.ToHtmlStringRGB(schoolAccent);
            string tooltipContent =
                $"<color={MedievalUITheme.HexGold}><b>{MedievalUITheme.SanitizeAscii(spell.SpellName)}</b></color> " +
                $"<color=#{schoolHex}>[{spell.School}]</color>\n" +
                $"{effectSummary}\n" +
                $"Cost: <color={(canAfford ? MedievalUITheme.HexAzure : MedievalUITheme.HexCrimson)}><b>{manaCost} Mana</b></color>" +
                (canAfford ? "" : $" <color={MedievalUITheme.HexCrimson}>(Insufficient Mana)</color>");

            EventTrigger trigger = entryObj.AddComponent<EventTrigger>();

            EventTrigger.Entry enterEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enterEntry.callback.AddListener(data =>
            {
                if (canAfford && frameOutline != null)
                {
                    frameOutline.effectColor = MedievalUITheme.GoldHighlight;
                    frameOutline.effectDistance = new Vector2(2.8f, -2.8f);
                }
                _hoveredSpellTooltipContent = tooltipContent;
                if (data is PointerEventData ped)
                {
                    ShowHoverTooltip(ped.position, tooltipContent);
                }
            });
            trigger.triggers.Add(enterEntry);

            EventTrigger.Entry exitEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exitEntry.callback.AddListener(_ =>
            {
                if (frameOutline != null)
                {
                    frameOutline.effectColor = baseOutlineColor;
                    frameOutline.effectDistance = new Vector2(2f, -2f);
                }
                if (_hoveredSpellTooltipContent == tooltipContent)
                {
                    _hoveredSpellTooltipContent = null;
                }
                HideHoverTooltip();
            });
            trigger.triggers.Add(exitEntry);

            if (canAfford)
            {
                btn.onClick.AddListener(() =>
                {
                    HideSpellBook();
                    var interactionManager = FindFirstObjectByType<Interaction.BattleInteractionManager>();
                    if (interactionManager != null)
                    {
                        interactionManager.StartSpellTargeting(spell);
                    }
                });
            }
        }

        private void BuildGrimoireRightRibbonTabs(Transform bookParent, List<MagicSchool> orderedSchools)
        {
            int totalTabs = 1 + orderedSchools.Count;
            for (int i = 0; i < totalTabs; i++)
            {
                int tabIdx = i;
                bool isSelected = (_selectedSpellTab == tabIdx);
                string labelText;
                Color fillColor;
                Color trimColor;

                if (tabIdx == 0)
                {
                    labelText = "All";
                    fillColor = new Color(0.42f, 0.14f, 0.16f, 1f); // Royal burgundy
                    trimColor = MedievalUITheme.GoldHighlight;
                }
                else
                {
                    MagicSchool school = orderedSchools[tabIdx - 1];
                    labelText = school.ToString();
                    GetSchoolRibbonColors(school, out fillColor, out trimColor);
                }

                float protrudeX = isSelected ? 4f : -8f;
                float posY = -74f - tabIdx * 64f;

                GameObject tabObj = new GameObject($"RibbonTab_{labelText}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Shadow));
                tabObj.transform.SetParent(bookParent, false);
                RectTransform rt = tabObj.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(1f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(protrudeX, posY);
                rt.localScale = Vector3.one;
                rt.sizeDelta = new Vector2(126f, 54f);

                Image tabImg = tabObj.GetComponent<Image>();
                Color effectiveTrim = isSelected ? MedievalUITheme.GoldHighlight : trimColor;
                Color effectiveFill = isSelected
                    ? Color.Lerp(fillColor, new Color(1f, 0.92f, 0.72f, 1f), 0.16f)
                    : fillColor * 0.85f;
                effectiveFill.a = 1f;
                tabImg.sprite = GetRibbonBookmarkSprite($"Ribbon_{labelText}_{(isSelected ? "On" : "Off")}", effectiveFill, effectiveTrim);
                tabImg.color = Color.white;

                Shadow sh = tabObj.GetComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, 0.72f);
                sh.effectDistance = new Vector2(2f, -4f);

                Button btn = tabObj.GetComponent<Button>();
                ColorBlock cb = btn.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1.08f, 1.05f, 0.98f, 1f);
                cb.pressedColor = new Color(0.88f, 0.84f, 0.78f, 1f);
                btn.colors = cb;
                btn.onClick.AddListener(() =>
                {
                    if (_selectedSpellTab != tabIdx)
                    {
                        _selectedSpellTab = tabIdx;
                        _spellBookPageIndex = 0;
                        HideHoverTooltip();
                        ShowSpellBook();
                    }
                });

                GameObject lblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                lblObj.transform.SetParent(tabObj.transform, false);
                RectTransform lRect = lblObj.GetComponent<RectTransform>();
                lRect.anchorMin = Vector2.zero;
                lRect.anchorMax = Vector2.one;
                lRect.offsetMin = new Vector2(10f, 4f);
                lRect.offsetMax = new Vector2(-18f, -4f);

                TextMeshProUGUI lbl = lblObj.GetComponent<TextMeshProUGUI>();
                lbl.alignment = TextAlignmentOptions.MidlineLeft;
                lbl.fontSize = 14.5f;
                lbl.fontStyle = FontStyles.Bold | FontStyles.Italic;
                lbl.textWrappingMode = TextWrappingModes.NoWrap;
                lbl.overflowMode = TextOverflowModes.Ellipsis;
                lbl.color = isSelected ? MedievalUITheme.GoldHighlight : MedievalUITheme.IvoryLight;
                lbl.raycastTarget = false;
                lbl.text = labelText;
            }
        }

        private static void BuildGrimoireManaBookmark(Transform bookParent, int currentMana, int maxMana)
        {
            GameObject bmObj = new GameObject("ManaBookmark", typeof(RectTransform), typeof(Image), typeof(Shadow));
            bmObj.transform.SetParent(bookParent, false);
            RectTransform rt = bmObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(-110f, 12f);
            rt.localScale = Vector3.one;
            rt.sizeDelta = new Vector2(154f, 96f);

            Image img = bmObj.GetComponent<Image>();
            img.sprite = GetManaBookmarkSprite();
            img.color = Color.white;
            img.raycastTarget = false;

            Shadow sh = bmObj.GetComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.72f);
            sh.effectDistance = new Vector2(2f, -5f);

            GameObject txtObj = new GameObject("ManaText", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(bmObj.transform, false);
            RectTransform tRect = txtObj.GetComponent<RectTransform>();
            tRect.anchorMin = Vector2.zero;
            tRect.anchorMax = Vector2.one;
            tRect.offsetMin = new Vector2(8f, 16f);
            tRect.offsetMax = new Vector2(-8f, -12f);

            TextMeshProUGUI txt = txtObj.GetComponent<TextMeshProUGUI>();
            txt.alignment = TextAlignmentOptions.Center;
            txt.fontSize = 23f;
            txt.fontStyle = FontStyles.Bold | FontStyles.Italic;
            txt.lineSpacing = -4f;
            txt.color = new Color(0.165f, 0.102f, 0.047f, 1f); // #2A1A0C
            txt.raycastTarget = false;
            txt.text = $"Mana:\n{currentMana}/{maxMana}";
        }

        private static void BuildGrimoirePageTurnButton(
            Transform parent,
            string objName,
            string symbol,
            Vector2 anchor,
            Vector2 pivot,
            Vector2 anchoredPos,
            bool interactable,
            System.Action onClick)
        {
            GameObject btnObj = new GameObject(objName, typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);
            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.localScale = Vector3.one;
            rt.sizeDelta = new Vector2(46f, 46f);

            Button btn = btnObj.GetComponent<Button>();
            btn.interactable = interactable;
            btn.onClick.AddListener(() => onClick?.Invoke());

            GameObject lblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblObj.transform.SetParent(btnObj.transform, false);
            StretchFull(lblObj.GetComponent<RectTransform>());
            TextMeshProUGUI lbl = lblObj.GetComponent<TextMeshProUGUI>();
            lbl.alignment = TextAlignmentOptions.Center;
            lbl.fontSize = 22f;
            lbl.fontStyle = FontStyles.Bold;
            lbl.color = interactable ? new Color(0.18f, 0.11f, 0.05f, 1f) : new Color(0.35f, 0.28f, 0.20f, 0.45f);
            lbl.raycastTarget = false;
            lbl.text = symbol;

            MedievalUITheme.ApplyScrollButton(btn, lbl);
        }

        private static Color GetSchoolAccentColor(MagicSchool school)
        {
            switch (school)
            {
                case MagicSchool.Light: return MedievalUITheme.GoldHighlight;
                case MagicSchool.Dark: return new Color(0.76f, 0.48f, 1.00f, 1f);
                case MagicSchool.Destructive: return new Color(1.00f, 0.42f, 0.30f, 1f);
                default: return MedievalUITheme.EmeraldBright;
            }
        }

        private static void GetSchoolRibbonColors(MagicSchool school, out Color fillColor, out Color trimColor)
        {
            switch (school)
            {
                case MagicSchool.Destructive:
                    fillColor = new Color(0.56f, 0.14f, 0.12f, 1f);
                    trimColor = new Color(0.95f, 0.52f, 0.28f, 1f);
                    break;
                case MagicSchool.Light:
                    fillColor = new Color(0.54f, 0.40f, 0.12f, 1f);
                    trimColor = MedievalUITheme.GoldHighlight;
                    break;
                case MagicSchool.Dark:
                    fillColor = new Color(0.28f, 0.14f, 0.44f, 1f);
                    trimColor = new Color(0.74f, 0.50f, 0.96f, 1f);
                    break;
                default:
                    fillColor = new Color(0.14f, 0.38f, 0.22f, 1f);
                    trimColor = MedievalUITheme.EmeraldBright;
                    break;
            }
        }

        // =====================================================================
        // PHASE 6D: STATIC CACHED PROCEDURAL GRIMOIRE & SPELL EMBLEM ART
        // =====================================================================
        private static Sprite GetGrimoireCoverSprite()
        {
            if (_grimoireCoverSprite != null) return _grimoireCoverSprite;

            const int w = 512;
            const int h = 320;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            tex.name = "Tex_GrimoireCover";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color[] px = new Color[w * h];
            Color leatherBase = new Color(0.19f, 0.11f, 0.065f, 1f);
            Color leatherDark = new Color(0.10f, 0.055f, 0.032f, 1f);
            Color ironEdge = new Color(0.26f, 0.23f, 0.20f, 1f);
            Color ironBright = new Color(0.46f, 0.41f, 0.34f, 1f);
            Color giltLine = new Color(0.72f, 0.54f, 0.24f, 0.90f);

            for (int y = 0; y < h; y++)
            {
                float ny = (y / (float)(h - 1)) * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1)) * 2f - 1f;
                    int edgeDist = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                    float grain = Mathf.Sin(x * 0.37f + y * 0.19f) * Mathf.Cos(x * 0.13f - y * 0.41f) * 0.025f;
                    float vignette = Mathf.Clamp01(0.45f * (nx * nx + ny * ny));
                    Color c = Color.Lerp(leatherBase, leatherDark, vignette) + new Color(grain, grain * 0.7f, grain * 0.5f, 0f);

                    if (edgeDist < 4)
                    {
                        c = (edgeDist == 1 || edgeDist == 2) ? ironBright : ironEdge;
                    }
                    else if (edgeDist == 10 || edgeDist == 11)
                    {
                        c = Color.Lerp(c, giltLine, 0.65f);
                    }

                    // Metallic iron corner brackets (34x34 L-plates)
                    int cx = Mathf.Min(x, w - 1 - x);
                    int cy = Mathf.Min(y, h - 1 - y);
                    bool inCornerBracket = (cx < 34 && cy < 12) || (cy < 34 && cx < 12) || (cx < 18 && cy < 18);
                    if (inCornerBracket && edgeDist >= 2)
                    {
                        bool bracketBorder = (cx == 33 && cy < 12) || (cy == 33 && cx < 12) ||
                                             (cx == 11 && cy >= 18 && cy < 34) || (cy == 11 && cx >= 18 && cx < 34);
                        c = bracketBorder ? ironBright : Color.Lerp(ironEdge, ironBright, 0.35f + grain * 4f);

                        // Gold corner rivets
                        float r1 = Vector2.Distance(new Vector2(cx, cy), new Vector2(7f, 7f));
                        float r2 = Vector2.Distance(new Vector2(cx, cy), new Vector2(26f, 6f));
                        float r3 = Vector2.Distance(new Vector2(cx, cy), new Vector2(6f, 26f));
                        if (r1 < 2.2f || r2 < 2.0f || r3 < 2.0f)
                        {
                            c = MedievalUITheme.GoldHighlight;
                        }
                    }

                    c.a = 1f;
                    px[y * w + x] = c;
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            _grimoireCoverSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            return _grimoireCoverSprite;
        }

        private static Sprite GetGrimoireSpineSprite()
        {
            if (_grimoireSpineSprite != null) return _grimoireSpineSprite;

            const int w = 64;
            const int h = 256;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            tex.name = "Tex_GrimoireSpine";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color[] px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                bool giltBand = (y >= 24 && y <= 28) || (y >= 125 && y <= 130) || (y >= 227 && y <= 231);
                for (int x = 0; x < w; x++)
                {
                    float u = (x / (float)(w - 1)) * 2f - 1f; // -1..1
                    float absU = Mathf.Abs(u);
                    if (absU > 0.72f)
                    {
                        float shadowAlpha = Mathf.SmoothStep(0.55f, 0f, (absU - 0.72f) / 0.28f);
                        px[y * w + x] = new Color(0.08f, 0.04f, 0.015f, shadowAlpha);
                    }
                    else
                    {
                        float crease = Mathf.Pow(absU / 0.72f, 1.4f);
                        Color spineCol = Color.Lerp(new Color(0.06f, 0.035f, 0.02f, 1f), new Color(0.24f, 0.14f, 0.08f, 1f), crease);
                        if (giltBand && absU < 0.58f)
                        {
                            spineCol = Color.Lerp(spineCol, MedievalUITheme.BronzeBright, 0.55f);
                        }
                        px[y * w + x] = spineCol;
                    }
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            _grimoireSpineSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            return _grimoireSpineSprite;
        }

        private static Sprite GetGrimoirePageSprite(bool isLeftPage)
        {
            if (isLeftPage && _grimoireLeftPageSprite != null) return _grimoireLeftPageSprite;
            if (!isLeftPage && _grimoireRightPageSprite != null) return _grimoireRightPageSprite;

            const int w = 256;
            const int h = 320;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            tex.name = isLeftPage ? "Tex_GrimoireLeftPage" : "Tex_GrimoireRightPage";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color cream = new Color(0.937f, 0.878f, 0.722f, 1f); // #EFE0B8
            Color agedEdge = new Color(0.80f, 0.69f, 0.49f, 1f);
            Color sepiaBorder = new Color(0.42f, 0.29f, 0.16f, 1f);
            Color filigreeInk = new Color(0.52f, 0.37f, 0.21f, 0.75f);

            Color[] px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1);
                    float noise = Mathf.Sin(x * 0.21f + y * 0.17f) * Mathf.Cos(x * 0.09f - y * 0.27f) * 0.020f
                                + Mathf.Sin(x * 0.53f - y * 0.47f) * 0.008f;

                    // Soft edge aging
                    float edgeV = Mathf.Max(Mathf.Abs(v * 2f - 1f), Mathf.Abs(u * 2f - 1f));
                    float edgeFactor = Mathf.SmoothStep(0.70f, 1.0f, edgeV);
                    Color c = Color.Lerp(cream, agedEdge, edgeFactor * 0.72f) + new Color(noise, noise * 0.9f, noise * 0.7f, 0f);

                    // Realistic spine gutter shading along center spine edge
                    float spineDist = isLeftPage ? (1f - u) : u;
                    if (spineDist < 0.14f)
                    {
                        float gutterShade = Mathf.SmoothStep(0.14f, 0f, spineDist);
                        c = Color.Lerp(c, new Color(0.32f, 0.22f, 0.12f, 1f), gutterShade * 0.62f);
                    }

                    // Crisp outer parchment rim
                    if (x < 2 || x >= w - 2 || y < 2 || y >= h - 2)
                    {
                        c = sepiaBorder;
                    }

                    // Ornate vertical double-line decorative margin strips (inner & outer margins)
                    if (y >= 16 && y <= h - 16)
                    {
                        bool outerStripe = (x == 11 || x == 16);
                        bool innerStripe = (x == w - 12 || x == w - 17);
                        if (outerStripe || innerStripe)
                        {
                            c = Color.Lerp(c, filigreeInk, 0.65f);
                        }

                        // Periodic diamond filigree beads along vertical margins
                        int modY = y % 20;
                        int dy = Mathf.Abs(modY - 10);
                        int dxL = Mathf.Abs(x - 13);
                        int dxR = Mathf.Abs(x - (w - 14));
                        if ((dxL + dy <= 2) || (dxR + dy <= 2))
                        {
                            c = Color.Lerp(c, sepiaBorder, 0.60f);
                        }
                    }

                    // Top & bottom thin sepia header/footer rules connecting the side borders
                    if ((y == 16 || y == h - 16) && x >= 11 && x <= w - 12)
                    {
                        c = Color.Lerp(c, filigreeInk, 0.55f);
                    }

                    c.a = 1f;
                    px[y * w + x] = c;
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            if (isLeftPage) _grimoireLeftPageSprite = sp;
            else _grimoireRightPageSprite = sp;
            return sp;
        }

        private static Sprite GetManaBookmarkSprite()
        {
            if (_grimoireManaBookmarkSprite != null) return _grimoireManaBookmarkSprite;

            const int w = 160;
            const int h = 104;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            tex.name = "Tex_GrimoireManaBookmark";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color cream = new Color(0.92f, 0.85f, 0.67f, 1f);
            Color edgeDark = new Color(0.74f, 0.61f, 0.40f, 1f);
            Color sepiaBorder = new Color(0.36f, 0.24f, 0.13f, 1f);

            Color[] px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1);
                    // Torn/notched ragged bottom edge (y near 0)
                    float notch = Mathf.Max(0f, 12f - Mathf.Abs(u - 0.5f) * 52f);
                    float ragged = 5f + notch + Mathf.Sin(x * 0.23f) * 2.2f + Mathf.Cos(x * 0.61f) * 1.3f;
                    if (y < ragged)
                    {
                        px[y * w + x] = Color.clear;
                        continue;
                    }

                    float grain = Mathf.Sin(x * 0.25f + y * 0.19f) * 0.018f;
                    float edgeShade = Mathf.SmoothStep(0.75f, 1f, Mathf.Abs(u * 2f - 1f));
                    Color c = Color.Lerp(cream, edgeDark, edgeShade * 0.65f) + new Color(grain, grain * 0.85f, grain * 0.65f, 0f);

                    // Top shadow where bookmark emerges beneath leather cover
                    if (y > h - 18)
                    {
                        float topShadow = (y - (h - 18)) / 18f;
                        c = Color.Lerp(c, new Color(0.28f, 0.18f, 0.09f, 1f), topShadow * 0.58f);
                    }

                    // Sepia side borders and ragged bottom edge rim
                    if (x < 3 || x >= w - 3 || y < ragged + 2.5f)
                    {
                        c = sepiaBorder;
                    }
                    else if (x == 7 || x == w - 8)
                    {
                        c = Color.Lerp(c, sepiaBorder, 0.55f);
                    }

                    c.a = 1f;
                    px[y * w + x] = c;
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            _grimoireManaBookmarkSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            return _grimoireManaBookmarkSprite;
        }

        private static Sprite GetRibbonBookmarkSprite(string cacheKey, Color fillColor, Color trimColor)
        {
            if (_grimoireRibbonCache.TryGetValue(cacheKey, out Sprite cached) && cached != null)
            {
                return cached;
            }

            const int w = 144;
            const int h = 60;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            tex.name = $"Tex_{cacheKey}";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color[] px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float dyCenter = Mathf.Abs(y - (h - 1) * 0.5f) / ((h - 1) * 0.5f); // 0 center, 1 top/bottom
                float rightLimit = (w - 1) - (1f - dyCenter) * 16f; // Classic medieval swallowtail V-notch

                for (int x = 0; x < w; x++)
                {
                    if (x > rightLimit)
                    {
                        px[y * w + x] = Color.clear;
                        continue;
                    }

                    float shade = 0.86f + 0.14f * (1f - dyCenter * dyCenter);
                    Color c = fillColor * shade;

                    // Soft tuck shadow on left edge under book cover
                    if (x < 16)
                    {
                        float tuck = 1f - (x / 16f);
                        c = Color.Lerp(c, new Color(0.05f, 0.03f, 0.02f, 1f), tuck * 0.52f);
                    }

                    bool outerBorder = (y < 3 || y >= h - 3 || x > rightLimit - 3.2f);
                    bool innerTrim = (y == 6 || y == h - 7);
                    if (outerBorder)
                    {
                        c = trimColor;
                    }
                    else if (innerTrim && x > 6 && x < rightLimit - 6f)
                    {
                        c = Color.Lerp(c, trimColor, 0.62f);
                    }

                    c.a = 1f;
                    px[y * w + x] = c;
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            _grimoireRibbonCache[cacheKey] = sp;
            return sp;
        }

        private static Sprite GetGrimoireCloseButtonSprite()
        {
            if (_grimoireCloseBtnSprite != null) return _grimoireCloseBtnSprite;

            const int s = 96;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false, false);
            tex.name = "Tex_GrimoireCloseBtn";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color[] px = new Color[s * s];
            Vector2 center = new Vector2((s - 1) * 0.5f, (s - 1) * 0.5f);
            Color parchmentFace = new Color(0.91f, 0.83f, 0.64f, 1f);
            Color parchmentRim = new Color(0.70f, 0.56f, 0.35f, 1f);
            Color bronzeRing = MedievalUITheme.BronzeMid;
            Color bronzeDark = MedievalUITheme.BronzeDark;
            Color crimsonX = new Color(0.68f, 0.11f, 0.11f, 1f);
            Color crimsonEdge = new Color(0.36f, 0.04f, 0.04f, 1f);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), center);
                    if (d > 45f)
                    {
                        px[y * s + x] = Color.clear;
                        continue;
                    }

                    Color c;
                    if (d > 41f)
                    {
                        c = bronzeDark;
                    }
                    else if (d > 36f)
                    {
                        c = bronzeRing;
                    }
                    else
                    {
                        float t = Mathf.Clamp01(d / 36f);
                        c = Color.Lerp(parchmentFace, parchmentRim, t * 0.65f);
                    }

                    // Bold Crimson X strokes inside r <= 23
                    float dx = x - center.x;
                    float dy = y - center.y;
                    float absMax = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
                    if (absMax <= 21f)
                    {
                        float dDiag1 = Mathf.Abs(dx - dy) * 0.7071f;
                        float dDiag2 = Mathf.Abs(dx + dy) * 0.7071f;
                        float dStroke = Mathf.Min(dDiag1, dDiag2);
                        if (dStroke < 4.4f)
                        {
                            c = crimsonX;
                        }
                        else if (dStroke < 6.0f)
                        {
                            c = crimsonEdge;
                        }
                    }

                    c.a = 1f;
                    px[y * s + x] = c;
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            _grimoireCloseBtnSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
            return _grimoireCloseBtnSprite;
        }

        private static Sprite GetSpellGrimoireIcon(Spell spell)
        {
            if (spell == null) return null;

            // Strictly prioritize any real assigned Sprite icon (including across duplicate asset copies or Resources/UI/Spells)
            Sprite resolvedIcon = SpellCatalog.ResolveSpellIcon(spell);
            if (resolvedIcon != null) return resolvedIcon;

            string key;
            if (spell is IceBoltSpell) key = "IceBolt";
            else if (spell is FireballSpell) key = "Fireball";
            else if (spell is HasteSpell) key = "Haste";
            else if (spell is SlowSpell) key = "Slow";
            else key = $"School_{spell.School}";

            if (_proceduralSpellIconCache.TryGetValue(key, out Sprite cached) && cached != null)
            {
                return cached;
            }

            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
            tex.name = $"Tex_SpellEmblem_{key}";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color[] px = new Color[size * size];
            Vector2 c = new Vector2(63.5f, 63.5f);

            Color bgCenter, bgEdge, accent, highlight;
            if (key == "IceBolt")
            {
                bgCenter = new Color(0.10f, 0.34f, 0.56f, 1f);
                bgEdge = new Color(0.04f, 0.10f, 0.22f, 1f);
                accent = new Color(0.45f, 0.88f, 1.00f, 1f);
                highlight = new Color(0.92f, 0.98f, 1.00f, 1f);
            }
            else if (key == "Fireball")
            {
                bgCenter = new Color(0.58f, 0.16f, 0.04f, 1f);
                bgEdge = new Color(0.18f, 0.04f, 0.02f, 1f);
                accent = new Color(1.00f, 0.52f, 0.10f, 1f);
                highlight = new Color(1.00f, 0.95f, 0.65f, 1f);
            }
            else if (key == "Haste")
            {
                bgCenter = new Color(0.46f, 0.32f, 0.08f, 1f);
                bgEdge = new Color(0.16f, 0.10f, 0.03f, 1f);
                accent = new Color(1.00f, 0.82f, 0.28f, 1f);
                highlight = new Color(1.00f, 0.98f, 0.82f, 1f);
            }
            else if (key == "Slow")
            {
                bgCenter = new Color(0.28f, 0.12f, 0.44f, 1f);
                bgEdge = new Color(0.09f, 0.04f, 0.16f, 1f);
                accent = new Color(0.74f, 0.48f, 0.98f, 1f);
                highlight = new Color(0.96f, 0.84f, 0.52f, 1f);
            }
            else if (spell.School == MagicSchool.Light)
            {
                bgCenter = new Color(0.44f, 0.34f, 0.10f, 1f);
                bgEdge = new Color(0.15f, 0.11f, 0.04f, 1f);
                accent = MedievalUITheme.GoldHighlight;
                highlight = Color.white;
            }
            else if (spell.School == MagicSchool.Dark)
            {
                bgCenter = new Color(0.24f, 0.10f, 0.36f, 1f);
                bgEdge = new Color(0.08f, 0.03f, 0.14f, 1f);
                accent = new Color(0.76f, 0.48f, 1.00f, 1f);
                highlight = new Color(0.92f, 0.82f, 1.00f, 1f);
            }
            else
            {
                bgCenter = new Color(0.48f, 0.14f, 0.10f, 1f);
                bgEdge = new Color(0.16f, 0.04f, 0.04f, 1f);
                accent = new Color(1.00f, 0.46f, 0.32f, 1f);
                highlight = new Color(1.00f, 0.90f, 0.72f, 1f);
            }

            // Fill radial arcane medallion background + ornate inner rune ring
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), c);
                    float t = Mathf.Clamp01(dist / 78f);
                    Color col = Color.Lerp(bgCenter, bgEdge, t);

                    // Subtle concentric arcane halo ring
                    if (Mathf.Abs(dist - 52f) < 1.8f)
                    {
                        col = Color.Lerp(col, accent, 0.50f);
                    }
                    if (x < 3 || x >= size - 3 || y < 3 || y >= size - 3)
                    {
                        col = Color.Lerp(col, accent, 0.65f);
                    }

                    // Tailored emblem shapes per spell
                    if (key == "IceBolt")
                    {
                        // Central diagonal crystalline ice spear + two flanking frost shards
                        float rx = (x - c.x) * 0.7071f + (y - c.y) * 0.7071f;
                        float ry = -(x - c.x) * 0.7071f + (y - c.y) * 0.7071f;
                        float mainHalfW = (rx >= -44f && rx <= 46f) ? (1f - Mathf.Abs(rx - 4f) / 50f) * 14f : -1f;
                        float topHalfW = (rx >= -26f && rx <= 22f) ? (1f - Mathf.Abs(rx + 2f) / 26f) * 7f : -1f;

                        if (Mathf.Abs(ry) < mainHalfW)
                        {
                            float core = 1f - Mathf.Clamp01(Mathf.Abs(ry) / Mathf.Max(1f, mainHalfW));
                            col = Color.Lerp(accent, highlight, core * 0.85f);
                        }
                        else if (Mathf.Abs(ry - 17f) < topHalfW || Mathf.Abs(ry + 17f) < topHalfW)
                        {
                            col = Color.Lerp(col, accent, 0.88f);
                        }
                        else if (Mathf.Abs(ry) < mainHalfW + 5f && mainHalfW > 0f)
                        {
                            col = Color.Lerp(col, accent, 0.38f);
                        }
                    }
                    else if (key == "Fireball")
                    {
                        float angle = Mathf.Atan2(y - c.y, x - c.x);
                        float flameRadius = 34f + Mathf.Sin(angle * 7f) * 5.5f + Mathf.Cos(angle * 4f + 0.8f) * 4f;
                        if (dist < 22f)
                        {
                            col = Color.Lerp(highlight, accent, dist / 22f);
                        }
                        else if (dist < flameRadius)
                        {
                            float ft = (dist - 22f) / Mathf.Max(1f, flameRadius - 22f);
                            col = Color.Lerp(accent, new Color(0.86f, 0.20f, 0.04f, 1f), ft);
                        }
                    }
                    else if (key == "Haste")
                    {
                        // Twin forward golden speed chevrons / arcane lightning wing
                        float dx = x - c.x;
                        float dy = y - c.y;
                        float chev1 = Mathf.Abs(dx + Mathf.Abs(dy) * 0.82f - 16f);
                        float chev2 = Mathf.Abs(dx + Mathf.Abs(dy) * 0.82f + 12f);
                        if (Mathf.Abs(dy) < 38f && (chev1 < 6.5f || chev2 < 6.5f))
                        {
                            float dMin = Mathf.Min(chev1, chev2);
                            col = Color.Lerp(highlight, accent, dMin / 6.5f);
                        }
                        else if (Mathf.Abs(dy) < 38f && (chev1 < 11f || chev2 < 11f))
                        {
                            col = Color.Lerp(col, accent, 0.35f);
                        }
                    }
                    else if (key == "Slow")
                    {
                        // Ornate golden arcane hourglass with violet sands
                        float dx = Mathf.Abs(x - c.x);
                        float dy = y - c.y;
                        float absY = Mathf.Abs(dy);
                        bool capBar = (absY >= 34f && absY <= 40f && dx <= 30f);
                        float glassHalfW = 4f + (absY / 34f) * 23f;
                        bool glassFrame = (absY <= 34f && Mathf.Abs(dx - glassHalfW) < 3.0f);
                        bool sandTop = (dy > 4f && dy < 20f && dx < glassHalfW - 3.5f);
                        bool sandBot = (dy < -14f && dy > -33f && dx < glassHalfW - 3.5f);
                        bool sandStream = (dy <= 4f && dy >= -16f && dx < 2.2f);

                        if (capBar || glassFrame)
                        {
                            col = highlight;
                        }
                        else if (sandTop || sandBot || sandStream)
                        {
                            col = Color.Lerp(accent, Color.white, 0.25f);
                        }
                    }
                    else
                    {
                        // School fallback: 8-point arcane sunburst/sigil
                        float angle = Mathf.Atan2(y - c.y, x - c.x);
                        float starR = 16f + Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * 4f)), 2.5f) * 28f;
                        if (dist < starR)
                        {
                            col = Color.Lerp(highlight, accent, dist / starR);
                        }
                    }

                    col.a = 1f;
                    px[y * size + x] = col;
                }
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            _proceduralSpellIconCache[key] = sp;
            return sp;
        }

        private static SpellMastery ResolveActiveCastMastery(ITimelineParticipant caster, Spell spell, HommClone.World.HeroData heroData)
        {
            if (caster is Heroes.Hero hero)
            {
                if (heroData != null && spell != null)
                {
                    return heroData.GetSchoolMastery(spell.School);
                }
                return hero.ResolveMasteryForSpell(spell);
            }
            if (caster is CreatureStack stack)
            {
                return stack.GetMasteryForSpell(spell);
            }
            if (heroData != null && spell != null)
            {
                return heroData.GetSchoolMastery(spell.School);
            }
            return SpellMastery.Basic;
        }

        private static string BuildSpellEffectSummary(Spell spell, int spellPower, SpellMastery mastery)
        {
            if (spell == null) return "";
            int sp = Mathf.Max(1, spellPower);

            if (spell is IceBoltSpell)
            {
                float cst = mastery switch
                {
                    SpellMastery.Intermediate => 1.2f,
                    SpellMastery.Advanced => 1.5f,
                    SpellMastery.Expert => 2.0f,
                    _ => 1.0f
                };
                int dmg = Mathf.RoundToInt(sp * (cst * cst * 20f));
                return $"Deals <b>{dmg}</b> cold damage to a single enemy stack.";
            }

            if (spell is FireballSpell)
            {
                float mult = mastery switch
                {
                    SpellMastery.Intermediate => 20f,
                    SpellMastery.Advanced => 25f,
                    SpellMastery.Expert => 35f,
                    _ => 15f
                };
                int dmg = Mathf.RoundToInt(sp * mult);
                return $"Blasts a 3x3 area for <b>{dmg}</b> fire damage to all units (friendly fire).";
            }

            if (spell is HasteSpell)
            {
                int pct = mastery switch
                {
                    SpellMastery.Intermediate => 30,
                    SpellMastery.Advanced => 45,
                    SpellMastery.Expert => 60,
                    _ => 20
                };
                return $"Increases allied stack Initiative by <b>+{pct}%</b> for {sp} rounds.";
            }

            if (spell is SlowSpell)
            {
                int pct = mastery switch
                {
                    SpellMastery.Intermediate => 30,
                    SpellMastery.Advanced => 45,
                    SpellMastery.Expert => 60,
                    _ => 20
                };
                return $"Reduces enemy stack Initiative by <b>-{pct}%</b> for {sp} rounds.";
            }

            string raw = MedievalUITheme.SanitizeAscii(spell.Description);
            if (!string.IsNullOrWhiteSpace(raw)) return raw;
            return $"{spell.Type} spell ({mastery} mastery).";
        }

        public void HideUnitInfoPanel()
        {
            InspectedStack = null;
            if (_unitInfoPanel != null)
            {
                _unitInfoPanel.SetActive(false);
            }
            if (_heroInfoPanel != null)
            {
                _heroInfoPanel.SetActive(false);
            }
        }

        private static readonly Dictionary<string, string> KnownAbilityDescriptions = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase)
        {
            { "Acid Blood", "When attacked, splashes the 4 tiles on the attacker's side, dealing 25% of its normal damage to enemies there." },
            { "Acid Breath", "Attacks also hit whoever stands directly behind the target, friend or foe." },
            { "Agility", "+2 Defense for every tile walked, until the next turn. Starts the battle with the full bonus." },
            { "Armoured", "Immune to spells and effects that reduce Defense." },
            { "Assault", "Has a chance to strike a second time after the enemy's retaliation." },
            { "Aura of Bravery", "Morale of this creature and adjacent friendly stacks is never below +1." },
            { "Aura of Fire, Ice, Lightning Vulnerability", "This creature and all adjacent stacks, including allies, take 50% more damage from Fire, Ice and Lightning spells." },
            { "Aura of Magic Resistance", "This creature and adjacent friendly stacks have a 30% chance to completely resist hostile spells." },
            { "Bash", "Attacks have a chance to stun: the target's ATB drops to 0 and it cannot retaliate. Mechanical creatures are immune." },
            { "Battle Dive", "Takes off and strikes a chosen tile on its next turn, dealing double damage to whoever is there, friend or foe. Then lands on a random free tile." },
            { "Battle Frenzy", "Each retaliation deals 1.5 times the damage of the one before, until this creature's next turn." },
            { "Battle Rage", "After taking damage: +5 Attack and +2 Initiative for 2 turns." },
            { "Bear Roar", "Attacks may frighten each enemy in front, resetting its ATB. If any is frightened, the target cannot retaliate and this creature gets +1 Morale and 10% extra health for 2 turns." },
            { "Berserker Rage", "Turns all Defense into Attack until its next turn and attacks the nearest enemy in reach, or a friend if there is none. The victim cannot retaliate." },
            { "Blade of Slaughter", "+2 damage for every creature in the enemy stack." },
            { "Bravery", "Morale is never below +1." },
            { "Call Lightning", "Strikes a chosen enemy with 30 Air damage per creature in this stack. Magic-proof does not help against it." },
            { "Caster", "Can cast combat spells using its Mana pool." },
            { "Chain Shot", "Shots jump to the 3 nearest other stacks, friend or foe, losing half their damage every time. Demons are not affected." },
            { "Champion Charge", "After walking more than 2 tiles, attacks also deal 50% damage to the stack directly behind the target, friend or foe." },
            { "Channeling", "Raises its hero's Spell Power by its own, up to the hero's Knowledge, for as long as the stack lives. Several channeling stacks do not add up." },
            { "Cleave", "Strikes again at once if the attack kills at least one creature." },
            { "Crippling Wound", "Hits have a chance to reduce the target's Speed by 40% and Initiative by 20% for 2 turns." },
            { "Crossfire", "Shots also hit enemies directly beside the target, in a cross." },
            { "Cursing Attack", "Melee strikes weaken enemies so they deal minimum damage." },
            { "Dampen Magic", "Adjacent friendly stacks take no damage from Magic Attack shots." },
            { "Dash", "Skips this turn. Its Initiative is doubled for its next 3 actions." },
            { "Deadly Strike", "25% chance to kill half of the enemy stack." },
            { "Death Cloud", "Shots also deal 50% damage to all stacks next to the target, friend or foe, except Undead." },
            { "Death Stare", "This creature decreases all enemy stacks' Morale by -1." },
            { "Death Wail", "Damages all living enemies within 3 tiles, more the lower their Morale. The damage halves with every tile of distance." },
            { "Defensive Stance", "+5 Defense until the stack moves from its starting tile." },
            { "Demonic", "This creature is a demon. It is immune to Chain Shot." },
            { "Double Attack", "Strikes twice. The second strike comes after the enemy's retaliation." },
            { "Elemental", "Immune to Poison-, Blind- and Mind-related magic. Cannot be resurrected or healed by a First Aid Tent." },
            { "Elves Double Shot", "Shoots twice with every ranged attack." },
            { "Energy Channel", "While this creature is alive, its hero pays 25% less mana for spells." },
            { "Enraged", "Gains Attack for the rest of the battle whenever a friendly stack dies." },
            { "Entangling Roots", "Melee hits hold the target in place for as long as the two stacks touch. While it holds an enemy, the stack cannot be pushed aside." },
            { "Explosion", "Once per battle, burns all adjacent stacks, friend or foe, with Fire damage that depends on its Spell Power." },
            { "Fear Attack", "There's a chance the enemy attacked by this creature panics and tries to run to the edge of the arena to get as far away from the creature as possible, losing all initiative accumulated by this time. (Doesn't affect creatures immune to Mind-related spells). The target's ATB value is reset to 0." },
            { "Festering Aura", "All adjacent stacks except Undead, friend or foe, get -3 Attack, -2 Defense and -1 Morale." },
            { "Fire Breath", "Attacks also hit whoever stands directly behind the target, friend or foe." },
            { "Fire Proof 50%", "Takes 50% less damage from Fire spells." },
            { "Fire Shield", "Melee attackers take 20% of the damage they deal back as Fire damage." },
            { "Flamestrike", "Once per battle, attacks any enemy on the field for 20% more damage and leaves a Mark of Fire." },
            { "Flamewave", "Attacks have a chance to send a cone of fire 5 tiles deep behind the target. It hits enemies, more weakly in every row." },
            { "Flyer", "Flies over obstacles and other creatures during movement." },
            { "Flying", "Flies over obstacles and other creatures during movement." },
            { "Force Arrow", "Shots ignore half of the target's Defense and may stun it and push it back 1 tile." },
            { "Frightful Aura", "Adjacent enemy stacks get -3 Morale." },
            { "Giant Slayer", "+4 Attack and +4 Defense when fighting a Large Creature." },
            { "Harm Touch", "Kills one creature in an enemy stack within reach and dispels all helpful magic on it." },
            { "Harpoon Strike", "A shot that deals normal damage and drags the target 1 tile closer." },
            { "Hold Ground", "Cannot be forced off its starting tile by enemies." },
            { "Immune to Air", "Damaging Air spells cannot harm this creature." },
            { "Immune to Blind", "Cannot be blinded by spells or creature abilities." },
            { "Immune to Earth", "Damaging Earth spells cannot harm this creature." },
            { "Immune to Fire", "Damaging Fire spells cannot harm this creature." },
            { "Immune to Frenzy", "Cannot be driven into frenzy by dark magic." },
            { "Immune to Magic", "Creature is immune to all magical impact (including friendly spells)." },
            { "Immune to Slow", "Cannot be slowed." },
            { "Immune to Water", "Damaging Water spells cannot harm this creature." },
            { "Incinerate", "Attacks on adjacent enemies deal 50% more damage and cannot be retaliated." },
            { "Incorporeal", "Non-magical attacks have a 50% chance to miss, but never miss or hit more than twice in a row." },
            { "Invisibility", "Once per battle, becomes invisible for 3 turns, or until it attacks, stops next to an enemy or is run into. Enemies cannot target it or retaliate against its attack." },
            { "Jousting", "+5% damage for every tile walked before the attack." },
            { "Large Creature", "Occupies a 2x2 footprint on the battlefield." },
            { "Large Shield", "Takes 50% less damage from non-magical shooting attacks." },
            { "Lay Hands", "Completely heals one creature in a friendly stack within reach and dispels all harmful magic on it." },
            { "Leap", "Leaps over everything next to an enemy, at least 2 tiles and up to twice its Speed, and attacks with 10% more Attack per tile. The retaliation deals triple damage." },
            { "Life Drain", "Heals and revives this stack for half of the damage it deals, up to its starting size." },
            { "Liquid Flame Breath", "Sets the target's tiles on fire for 2 turns. Whoever ends a turn there takes 10 Fire damage per creature in this stack." },
            { "Lizard Bite", "The lizard bites adjacent enemies for 50% damage when a friendly stack attacks them." },
            { "Magic Attack", "Shots fly on through the target to the edge of the arena and hit every stack in line, friend or foe. They ignore shields and never miss Incorporeal creatures." },
            { "Magic-proof 25%", "Takes 25% less damage from spells." },
            { "Magic-proof 50%", "Takes 50% less damage from spells." },
            { "Magic-proof 75%", "Takes 75% less damage from spells." },
            { "Magma Shield", "Melee attackers take 40% of the damage they deal back as Fire damage." },
            { "Mana Destroyer", "On its first turn, destroys enemy hero mana equal to a quarter of the stack size." },
            { "Mana Drain", "Attacks drain the target's mana, one point per creature in this stack. Every point heals or revives 19 health, up to the starting stack size." },
            { "Mana Feed", "Hands all of its mana to its hero." },
            { "Mana Stealer", "On its first turn, steals enemy hero mana equal to a quarter of the stack size for its own hero." },
            { "Mark of Fire", "Hits have a chance to double all Fire damage the target takes for 2 turns." },
            { "Mechanical", "Morale is always neutral. Immune to Poison-, Blind- and Mind-related magic. Cannot be resurrected or healed by a First Aid Tent." },
            { "No Enemy Retaliation", "Targets cannot retaliate against this creature's attacks." },
            { "No Melee Penalty", "Deals full damage even when forced to fight in melee." },
            { "No Range Penalty", "Deals full ranged damage at any distance across the arena." },
            { "Pack Hunter", "When this creature attacks, all other friendly stacks of its kind next to the target attack too." },
            { "Paw Strike", "Attacks have a chance, higher after a longer walk, to push the target 1 tile away and reset its ATB." },
            { "Poisonous Attack", "Poisons living targets, which take damage at the start of their next turns." },
            { "Precise Shot", "Ignores the target's Defense when shooting from less than 3 tiles away." },
            { "Prismatic Breath", "Breathes 1 to 5 tiles in a random direction behind the target, hitting friend and foe. Luck makes it longer." },
            { "Purge", "Dispels positive enchantments from struck enemy stacks." },
            { "Rage of the Forest", "Turns half of its Defense into Attack and gains 5 Initiative for the rest of the battle, but loses Entangling Roots." },
            { "Range Penalty", "Always deals 50% damage when shooting, but has no melee penalty." },
            { "Ranged Retaliation", "Shoots back at enemy shooters." },
            { "Regeneration", "Heals 30-50 health at the start of each turn. Does not revive the dead." },
            { "Repair", "Once per battle, repairs 5 health per creature in this stack on a damaged Mechanical stack. Does not restore the destroyed." },
            { "Resurrect Allies", "Can restore fallen creatures in an allied stack." },
            { "Rider Charge", "Ignores 20% of the target's Defense for every tile walked before the attack." },
            { "Rush Dive", "Once per battle, 5 or more creatures disappear for a turn, then strike all enemies in a chosen line for 75% damage. Nobody can retaliate." },
            { "Scatter Shot", "Shoots at an area of 3x3 tiles, dealing 50% damage to all stacks there, friend or foe." },
            { "Searing Aura", "Adjacent enemies take 10 Fire damage per creature in this stack at the start of their turn." },
            { "Shield Allies", "Adjacent friendly stacks take 50% less damage from non-magical shooting attacks." },
            { "Shield Wall", "Takes 10% less melee damage for every tile the attacker walked, up to 90%." },
            { "Shooter", "Attacks from afar while unblocked and holding ammunition." },
            { "Siphon Mana", "Drains mana from the enemy hero, an eighth of a point per creature in this stack, and shares it among friendly casters." },
            { "Six-headed Attack", "Attacks hit all adjacent enemies at once." },
            { "Sorrow Strike", "Reduces the target's Morale and Luck on impact." },
            { "Spray Attack", "Attacks also hit enemies on the 2 tiles beside the target." },
            { "Steal Ammunition", "Once per battle, steals shots from an enemy shooter within reach: one per week of growth in this stack." },
            { "Storm Bolt", "Once per battle, hurls a Storm Strike at any enemy on the field." },
            { "Storm Strike", "Lightning jumps from the target to all enemies next to it, and on from there, with full strength." },
            { "Stormcaller", "Creates a thundercloud over 3x3 tiles for 3 turns. It deals 10 Air damage per creature in this stack at once and to whoever ends a turn there, and weakens shots from inside." },
            { "Strike and Return", "Returns to its starting tile after attacking." },
            { "Take Roots", "Defending gives +50% Defense and unlimited retaliation until the next turn." },
            { "Taxpayer", "Generates daily Gold for its kingdom." },
            { "Teleport Other", "Brings any stack within reach, friend or foe, to the closest free place next to this creature." },
            { "Three-headed Attack", "Attacks also hit enemies on the tiles next to the target." },
            { "Torpor", "Attacks have a chance to put a living target to sleep for 2 turns. Damage wakes it, but it cannot retaliate against that hit." },
            { "Undead", "This creature is not alive (like all other Necropolis creatures) and its morale is always neutral. It cannot be affected by Poison-, Blind- or Mind-related magic." },
            { "Unlimited Retaliation", "Creature always retaliates after melee attacks by enemies except when attacked by creatures with No Enemy Retaliation ability." },
            { "Vorpal Sword", "Melee hits deal extra damage equal to the health of one enemy creature." },
            { "War Dance Combo", "Attacks also deal 50% damage to all other adjacent enemies." },
            { "Warding Arrows", "Shots have a chance to delay the target by 0.2 of a turn." },
            { "Weakening Strike", "Every hit lowers the target's Attack and Defense by 2 for the rest of the battle." },
            { "Wheel of Fortune", "Three times per battle, gives a friendly stack 1 to 3 Luck or takes as much from an enemy." },
            { "Wheeling Attack", "On its way to the target, deals 25% damage to all enemies it passes. They cannot retaliate." },
            { "Whirlwind", "Attacks hit all enemies on the 6 tiles in front of this creature." },
        };

        private static string ResolveAbilityDescription(CreatureAbility ability, string cleanName, CreatureStack ownerStack = null)
        {
            if (ability != null)
            {
                if (ability is CasterAbility)
                {
                    if (ownerStack != null && ownerStack.Spells != null && ownerStack.Spells.Count > 0)
                    {
                        List<string> spellParts = new List<string>();
                        for (int i = 0; i < ownerStack.Spells.Count; i++)
                        {
                            Spell sp = ownerStack.Spells[i];
                            if (sp != null)
                            {
                                SpellMastery m = ownerStack.GetMasteryForSpell(sp);
                                spellParts.Add($"{MedievalUITheme.SanitizeAscii(sp.SpellName)} ({m})");
                            }
                        }
                        if (spellParts.Count > 0)
                        {
                            return $"Casts {string.Join(", ", spellParts)}.";
                        }
                    }
                    return "Can cast combat spells using its Mana pool.";
                }

                string rawDesc = MedievalUITheme.SanitizeAscii(ability.Description);
                if (!string.IsNullOrWhiteSpace(rawDesc) &&
                    !rawDesc.StartsWith("Stub ability", System.StringComparison.OrdinalIgnoreCase))
                {
                    return rawDesc;
                }

                if (ability is FlyingAbility) return "Flies over obstacles and other creatures during movement.";
                if (ability is LargeCreatureAbility) return "Occupies a 2x2 footprint on the battlefield.";
                if (ability is NoRangePenaltyAbility) return "Deals full ranged damage at any distance (no half-range penalty beyond 6 tiles).";
                if (ability is DeathStareAbility) return "This creature decreases all enemy stacks' Morale by -1.";
                if (ability is FearAttackAbility) return "There's a chance the enemy attacked by this creature panics and tries to run to the edge of the arena to get as far away from the creature as possible, losing all initiative accumulated by this time. (Doesn't affect creatures immune to Mind-related spells). The target's ATB value is reset to 0.";
                if (ability is ImmuneToMagicAbility) return "Creature is immune to all magical impact (including friendly spells).";
                if (ability is UndeadAbility) return "This creature is not alive (like all other Necropolis creatures) and its morale is always neutral. It cannot be affected by Poison-, Blind- or Mind-related magic.";
                if (ability is UnlimitedRetaliationAbility) return "Creature always retaliates after melee attacks by enemies except when attacked by creatures with No Enemy Retaliation ability.";
            }

            if (!string.IsNullOrEmpty(cleanName) && KnownAbilityDescriptions.TryGetValue(cleanName, out string mapped))
            {
                return mapped;
            }

            return "Special combat trait.";
        }

        private static string FormatEffectiveStatValue(int current, int baseVal)
        {
            if (current > baseVal)
            {
                return $"<color={MedievalUITheme.HexEmerald}><b>{current}</b></color> <color={MedievalUITheme.HexMuted}>({baseVal})</color>";
            }
            if (current < baseVal)
            {
                return $"<color={MedievalUITheme.HexCrimson}><b>{current}</b></color> <color={MedievalUITheme.HexMuted}>({baseVal})</color>";
            }
            return $"<b>{current}</b>";
        }

        private static string FormatSignedStatValue(int val)
        {
            string signed = val > 0 ? $"+{val}" : val.ToString();
            if (val > 0) return $"<color={MedievalUITheme.HexEmerald}><b>{signed}</b></color>";
            if (val < 0) return $"<color={MedievalUITheme.HexCrimson}><b>{signed}</b></color>";
            return $"<b>{signed}</b>";
        }

        public void ShowUnitInfoPanel(CreatureStack stack)
        {
            if (stack == null || stack.Data == null || _canvasObj == null) return;

            InspectedStack = stack;
            HideSpellBook();
            if (_heroInfoPanel != null) _heroInfoPanel.SetActive(false);

            if (_unitInfoPanel == null)
            {
                _unitInfoPanel = new GameObject("UnitInfoPanel", typeof(RectTransform), typeof(Image), typeof(Shadow));
                _unitInfoPanel.transform.SetParent(_canvasObj.transform, false);
            }

            RectTransform modalRect = _unitInfoPanel.GetComponent<RectTransform>();
            modalRect.anchorMin = new Vector2(0.5f, 0.5f);
            modalRect.anchorMax = new Vector2(0.5f, 0.5f);
            modalRect.pivot = new Vector2(0.5f, 0.5f);
            modalRect.anchoredPosition = Vector2.zero;
            modalRect.localScale = Vector3.one;
            modalRect.sizeDelta = new Vector2(480f, 700f);

            MedievalUITheme.ApplyIronPanel(_unitInfoPanel.GetComponent<Image>());
            Shadow modalShadow = _unitInfoPanel.GetComponent<Shadow>();
            modalShadow.effectColor = new Color(0f, 0f, 0f, 0.90f);
            modalShadow.effectDistance = new Vector2(0f, -10f);

            foreach (Transform child in _unitInfoPanel.transform)
            {
                Destroy(child.gameObject);
            }

            _unitInfoPanel.SetActive(true);
            _unitInfoPanel.transform.SetAsLastSibling();

            // Top Title ("Creature info", fontSize = 24) & Wax-Seal Close
            GameObject headerTitleObj = new GameObject("HeaderTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
            headerTitleObj.transform.SetParent(_unitInfoPanel.transform, false);
            RectTransform htRect = headerTitleObj.GetComponent<RectTransform>();
            htRect.anchorMin = new Vector2(0f, 1f);
            htRect.anchorMax = new Vector2(0f, 1f);
            htRect.pivot = new Vector2(0f, 1f);
            htRect.anchoredPosition = new Vector2(22f, -12f);
            htRect.sizeDelta = new Vector2(390f, 34f);
            TextMeshProUGUI htTxt = headerTitleObj.GetComponent<TextMeshProUGUI>();
            htTxt.alignment = TextAlignmentOptions.MidlineLeft;
            htTxt.fontSize = 24f;
            htTxt.fontStyle = FontStyles.Bold;
            htTxt.color = MedievalUITheme.GoldHighlight;
            htTxt.raycastTarget = false;
            htTxt.text = "Creature info";

            GameObject closeXObj = new GameObject("CloseXBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            closeXObj.transform.SetParent(_unitInfoPanel.transform, false);
            RectTransform xRect = closeXObj.GetComponent<RectTransform>();
            xRect.anchorMin = new Vector2(1f, 1f);
            xRect.anchorMax = new Vector2(1f, 1f);
            xRect.pivot = new Vector2(1f, 1f);
            xRect.anchoredPosition = new Vector2(-14f, -13f);
            xRect.sizeDelta = new Vector2(32f, 32f);
            Button xBtn = closeXObj.GetComponent<Button>();
            MedievalUITheme.ApplyCloseButton(xBtn);
            xBtn.onClick.AddListener(HideUnitInfoPanel);

            // --- BOX 1: IDENTITY HEADER (436x154 at y = -52) ---
            GameObject box1 = new GameObject("IdentityWell", typeof(RectTransform), typeof(Image));
            box1.transform.SetParent(_unitInfoPanel.transform, false);
            RectTransform b1Rect = box1.GetComponent<RectTransform>();
            b1Rect.anchorMin = new Vector2(0.5f, 1f);
            b1Rect.anchorMax = new Vector2(0.5f, 1f);
            b1Rect.pivot = new Vector2(0.5f, 1f);
            b1Rect.anchoredPosition = new Vector2(0f, -52f);
            b1Rect.sizeDelta = new Vector2(436f, 154f);
            MedievalUITheme.ApplyInnerWell(box1.GetComponent<Image>());

            Color teamBorderColor = (stack.PlayerIndex == 1)
                ? new Color(0.30f, 0.62f, 1.00f, 0.95f)
                : new Color(0.96f, 0.30f, 0.26f, 0.95f);

            // Left Framed Square Portrait (132x132)
            GameObject portFrame = new GameObject("PortraitFrame", typeof(RectTransform), typeof(Image));
            portFrame.transform.SetParent(box1.transform, false);
            RectTransform pfRect = portFrame.GetComponent<RectTransform>();
            pfRect.anchorMin = new Vector2(0f, 0.5f);
            pfRect.anchorMax = new Vector2(0f, 0.5f);
            pfRect.pivot = new Vector2(0f, 0.5f);
            pfRect.anchoredPosition = new Vector2(11f, 0f);
            pfRect.sizeDelta = new Vector2(132f, 132f);
            MedievalUITheme.ApplyIronPanel(portFrame.GetComponent<Image>());
            Outline pfOutline = portFrame.AddComponent<Outline>();
            pfOutline.effectColor = teamBorderColor;
            pfOutline.effectDistance = new Vector2(1.8f, -1.8f);

            GameObject portImgObj = new GameObject("CreaturePortrait", typeof(RectTransform), typeof(Image));
            portImgObj.transform.SetParent(portFrame.transform, false);
            RectTransform piRect = portImgObj.GetComponent<RectTransform>();
            piRect.anchorMin = new Vector2(0.5f, 0.5f);
            piRect.anchorMax = new Vector2(0.5f, 0.5f);
            piRect.pivot = new Vector2(0.5f, 0.5f);
            piRect.anchoredPosition = Vector2.zero;
            piRect.sizeDelta = new Vector2(122f, 122f);
            Image piImg = portImgObj.GetComponent<Image>();
            Sprite portrait = MedievalUITheme.LoadRealCreaturePortrait(stack.Data) ?? stack.Data.Icon;
            piImg.sprite = portrait;
            piImg.preserveAspect = true;
            piImg.color = portrait != null ? Color.white : new Color(0.16f, 0.14f, 0.12f, 1f);
            piImg.raycastTarget = false;

            // Right Identity Column (x = 154..426)
            GameObject cNameObj = new GameObject("CreatureName", typeof(RectTransform), typeof(TextMeshProUGUI));
            cNameObj.transform.SetParent(box1.transform, false);
            RectTransform cnRect = cNameObj.GetComponent<RectTransform>();
            cnRect.anchorMin = new Vector2(0f, 1f);
            cnRect.anchorMax = new Vector2(0f, 1f);
            cnRect.pivot = new Vector2(0f, 1f);
            cnRect.anchoredPosition = new Vector2(154f, -14f);
            cnRect.sizeDelta = new Vector2(272f, 28f);
            TextMeshProUGUI cnTxt = cNameObj.GetComponent<TextMeshProUGUI>();
            cnTxt.alignment = TextAlignmentOptions.MidlineLeft;
            cnTxt.fontSize = 21f;
            cnTxt.fontStyle = FontStyles.Bold;
            cnTxt.color = MedievalUITheme.GoldHighlight;
            cnTxt.textWrappingMode = TextWrappingModes.NoWrap;
            cnTxt.overflowMode = TextOverflowModes.Ellipsis;
            cnTxt.raycastTarget = false;
            cnTxt.text = MedievalUITheme.SanitizeAscii(stack.Name);

            GameObject tierObj = new GameObject("TierLine", typeof(RectTransform), typeof(TextMeshProUGUI));
            tierObj.transform.SetParent(box1.transform, false);
            RectTransform trRect = tierObj.GetComponent<RectTransform>();
            trRect.anchorMin = new Vector2(0f, 1f);
            trRect.anchorMax = new Vector2(0f, 1f);
            trRect.pivot = new Vector2(0f, 1f);
            trRect.anchoredPosition = new Vector2(154f, -48f);
            trRect.sizeDelta = new Vector2(272f, 22f);
            TextMeshProUGUI trTxt = tierObj.GetComponent<TextMeshProUGUI>();
            trTxt.alignment = TextAlignmentOptions.MidlineLeft;
            trTxt.fontSize = 15f;
            trTxt.color = MedievalUITheme.IvoryLight;
            trTxt.raycastTarget = false;
            trTxt.text = $"Tier {stack.Data.Tier}";

            GameObject townObj = new GameObject("TownLine", typeof(RectTransform), typeof(TextMeshProUGUI));
            townObj.transform.SetParent(box1.transform, false);
            RectTransform tnRect = townObj.GetComponent<RectTransform>();
            tnRect.anchorMin = new Vector2(0f, 1f);
            tnRect.anchorMax = new Vector2(0f, 1f);
            tnRect.pivot = new Vector2(0f, 1f);
            tnRect.anchoredPosition = new Vector2(154f, -72f);
            tnRect.sizeDelta = new Vector2(272f, 22f);
            TextMeshProUGUI tnTxt = townObj.GetComponent<TextMeshProUGUI>();
            tnTxt.alignment = TextAlignmentOptions.MidlineLeft;
            tnTxt.fontSize = 15f;
            tnTxt.color = MedievalUITheme.IvoryMuted;
            tnTxt.raycastTarget = false;
            tnTxt.text = $"Town: {stack.Data.FactionType}";

            GameObject qtyObj = new GameObject("QuantityLine", typeof(RectTransform), typeof(TextMeshProUGUI));
            qtyObj.transform.SetParent(box1.transform, false);
            RectTransform qtRect = qtyObj.GetComponent<RectTransform>();
            qtRect.anchorMin = new Vector2(0f, 0f);
            qtRect.anchorMax = new Vector2(0f, 0f);
            qtRect.pivot = new Vector2(0f, 0f);
            qtRect.anchoredPosition = new Vector2(154f, 14f);
            qtRect.sizeDelta = new Vector2(272f, 26f);
            TextMeshProUGUI qtTxt = qtyObj.GetComponent<TextMeshProUGUI>();
            qtTxt.alignment = TextAlignmentOptions.MidlineLeft;
            qtTxt.fontSize = 17f;
            qtTxt.fontStyle = FontStyles.Bold;
            qtTxt.color = MedievalUITheme.IvoryLight;
            qtTxt.raycastTarget = false;
            qtTxt.text = $"Quantity: <color={MedievalUITheme.HexGold}>{stack.Count}</color>";

            // --- BOX 2: ATTRIBUTES (436x164 at y = -216) ---
            GameObject box2 = new GameObject("AttributesWell", typeof(RectTransform), typeof(Image));
            box2.transform.SetParent(_unitInfoPanel.transform, false);
            RectTransform b2Rect = box2.GetComponent<RectTransform>();
            b2Rect.anchorMin = new Vector2(0.5f, 1f);
            b2Rect.anchorMax = new Vector2(0.5f, 1f);
            b2Rect.pivot = new Vector2(0.5f, 1f);
            b2Rect.anchoredPosition = new Vector2(0f, -216f);
            b2Rect.sizeDelta = new Vector2(436f, 164f);
            MedievalUITheme.ApplyInnerWell(box2.GetComponent<Image>());

            CreateWellHeader(box2.transform, "Attributes");

            // Vertical column separator
            GameObject vSep = new GameObject("ColSeparator", typeof(RectTransform), typeof(Image));
            vSep.transform.SetParent(box2.transform, false);
            RectTransform vsRect = vSep.GetComponent<RectTransform>();
            vsRect.anchorMin = new Vector2(0.5f, 1f);
            vsRect.anchorMax = new Vector2(0.5f, 1f);
            vsRect.pivot = new Vector2(0.5f, 1f);
            vsRect.anchoredPosition = new Vector2(4f, -38f);
            vsRect.sizeDelta = new Vector2(1.5f, 116f);
            Image vsImg = vSep.GetComponent<Image>();
            vsImg.color = new Color(0.55f, 0.43f, 0.24f, 0.35f);
            vsImg.raycastTarget = false;

            string dmgVal;
            if (stack.MinDamage != stack.Data.MinDamage || stack.MaxDamage != stack.Data.MaxDamage)
            {
                string dmgHex = (stack.MaxDamage >= stack.Data.MaxDamage) ? MedievalUITheme.HexEmerald : MedievalUITheme.HexCrimson;
                dmgVal = $"<color={dmgHex}><b>{stack.MinDamage} - {stack.MaxDamage}</b></color>";
            }
            else
            {
                dmgVal = $"<b>{stack.MinDamage} - {stack.MaxDamage}</b>";
            }

            string hpVal = (stack.CurrentHealth < stack.Data.MaxHealth)
                ? $"<color={MedievalUITheme.HexCrimson}><b>{stack.CurrentHealth}</b></color>/{stack.Data.MaxHealth}"
                : $"<b>{stack.Data.MaxHealth}</b>";

            string rangeVal;
            if (stack.Data.IsRanged)
            {
                string rangeType = CombatRules.HasRangePenalty(stack.Traits, int.MaxValue) ? "Half" : "Full";
                rangeVal = $"<b>{rangeType} ({stack.CurrentAmmo}/{stack.Data.MaxAmmo})</b>";
            }
            else
            {
                rangeVal = $"<color={MedievalUITheme.HexMuted}>None</color>";
            }

            float initVal = stack.Initiative;
            string initRaw = Mathf.Approximately(initVal, Mathf.Round(initVal))
                ? Mathf.RoundToInt(initVal).ToString()
                : initVal.ToString("0.0");
            string initStr;
            if (initVal > stack.Data.Initiative + 0.05f) initStr = $"<color={MedievalUITheme.HexEmerald}><b>{initRaw}</b></color>";
            else if (initVal < stack.Data.Initiative - 0.05f) initStr = $"<color={MedievalUITheme.HexCrimson}><b>{initRaw}</b></color>";
            else initStr = $"<b>{initRaw}</b>";

            // Left Column (5 rows: Attack, Defense, Damage, Hit points, Range)
            AddCreatureStatRow(box2.transform, 12f, -38f, 200f, MedievalUITheme.IconStatAttack, "Attack", FormatEffectiveStatValue(stack.Attack, stack.Data.Attack));
            AddCreatureStatRow(box2.transform, 12f, -62f, 200f, MedievalUITheme.IconStatDefense, "Defense", FormatEffectiveStatValue(stack.Defense, stack.Data.Defense));
            AddCreatureStatRow(box2.transform, 12f, -86f, 200f, MedievalUITheme.IconStatAttack, "Damage", dmgVal);
            AddCreatureStatRow(box2.transform, 12f, -110f, 200f, MedievalUITheme.IconExpStar, "Hit points", hpVal);
            AddCreatureStatRow(box2.transform, 12f, -134f, 200f, MedievalUITheme.IconStatSpellPower, "Range", rangeVal);

            // Right Column (4 rows: Morale, Luck, Speed, Initiative)
            AddCreatureStatRow(box2.transform, 230f, -38f, 194f, MedievalUITheme.IconStatMorale, "Morale", FormatSignedStatValue(stack.Morale));
            AddCreatureStatRow(box2.transform, 230f, -62f, 194f, MedievalUITheme.IconStatLuck, "Luck", FormatSignedStatValue(stack.Luck));
            AddCreatureStatRow(box2.transform, 230f, -86f, 194f, MedievalUITheme.IconMovement, "Speed", FormatEffectiveStatValue(stack.Speed, stack.Data.Speed));
            AddCreatureStatRow(box2.transform, 230f, -110f, 194f, MedievalUITheme.IconCalendar, "Initiative", initStr);

            // --- BOX 3: ABILITIES WELL (436x240 at y = -390, ScrollRect) ---
            GameObject box3 = new GameObject("AbilitiesWell", typeof(RectTransform), typeof(Image));
            box3.transform.SetParent(_unitInfoPanel.transform, false);
            RectTransform b3Rect = box3.GetComponent<RectTransform>();
            b3Rect.anchorMin = new Vector2(0.5f, 1f);
            b3Rect.anchorMax = new Vector2(0.5f, 1f);
            b3Rect.pivot = new Vector2(0.5f, 1f);
            b3Rect.anchoredPosition = new Vector2(0f, -390f);
            b3Rect.sizeDelta = new Vector2(436f, 240f);
            MedievalUITheme.ApplyInnerWell(box3.GetComponent<Image>());

            CreateWellHeader(box3.transform, "Abilities");

            GameObject abScrollObj = new GameObject("AbilitiesScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            abScrollObj.transform.SetParent(box3.transform, false);
            RectTransform abScrollRect = abScrollObj.GetComponent<RectTransform>();
            abScrollRect.anchorMin = new Vector2(0.5f, 1f);
            abScrollRect.anchorMax = new Vector2(0.5f, 1f);
            abScrollRect.pivot = new Vector2(0.5f, 1f);
            abScrollRect.anchoredPosition = new Vector2(0f, -36f);
            abScrollRect.sizeDelta = new Vector2(420f, 196f);
            abScrollRect.localScale = Vector3.one;

            // Transparent raycast target so ScrollRect receives mouse-wheel and drag events
            Image abScrollHitImg = abScrollObj.GetComponent<Image>();
            abScrollHitImg.color = new Color(0f, 0f, 0f, 0f);
            abScrollHitImg.raycastTarget = true;

            GameObject abViewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            abViewport.transform.SetParent(abScrollObj.transform, false);
            RectTransform abVpRect = abViewport.GetComponent<RectTransform>();
            abVpRect.anchorMin = Vector2.zero;
            abVpRect.anchorMax = Vector2.one;
            abVpRect.offsetMin = Vector2.zero;
            abVpRect.offsetMax = new Vector2(-14f, 0f);
            abVpRect.localScale = Vector3.one;
            Image abVpImg = abViewport.GetComponent<Image>();
            abVpImg.color = new Color(0f, 0f, 0f, 0f);
            abVpImg.raycastTarget = true;

            GameObject abContent = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            abContent.transform.SetParent(abViewport.transform, false);
            RectTransform abContentRect = abContent.GetComponent<RectTransform>();
            abContentRect.anchorMin = new Vector2(0f, 1f);
            abContentRect.anchorMax = new Vector2(1f, 1f);
            abContentRect.pivot = new Vector2(0.5f, 1f);
            abContentRect.anchoredPosition = Vector2.zero;
            abContentRect.sizeDelta = new Vector2(0f, 190f);
            abContentRect.localScale = Vector3.one;

            VerticalLayoutGroup abVlg = abContent.GetComponent<VerticalLayoutGroup>();
            abVlg.padding = new RectOffset(8, 8, 4, 8);
            abVlg.childAlignment = TextAnchor.UpperLeft;
            abVlg.childControlWidth = true;
            abVlg.childControlHeight = true;
            abVlg.childForceExpandWidth = true;
            abVlg.childForceExpandHeight = false;

            ContentSizeFitter abFitter = abContent.GetComponent<ContentSizeFitter>();
            abFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            abFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Slim vertical scrollbar docked on the right edge of AbilitiesScroll
            GameObject abScrollbarObj = new GameObject("ScrollbarVertical", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            abScrollbarObj.transform.SetParent(abScrollObj.transform, false);
            RectTransform abSbRect = abScrollbarObj.GetComponent<RectTransform>();
            abSbRect.anchorMin = new Vector2(1f, 0f);
            abSbRect.anchorMax = new Vector2(1f, 1f);
            abSbRect.pivot = new Vector2(1f, 0.5f);
            abSbRect.anchoredPosition = Vector2.zero;
            abSbRect.sizeDelta = new Vector2(10f, 0f);
            abSbRect.localScale = Vector3.one;
            Image abSbTrackImg = abScrollbarObj.GetComponent<Image>();
            abSbTrackImg.color = new Color(0.08f, 0.06f, 0.05f, 0.75f);

            GameObject abSlideArea = new GameObject("SlidingArea", typeof(RectTransform));
            abSlideArea.transform.SetParent(abScrollbarObj.transform, false);
            RectTransform abSlideRect = abSlideArea.GetComponent<RectTransform>();
            abSlideRect.anchorMin = Vector2.zero;
            abSlideRect.anchorMax = Vector2.one;
            abSlideRect.offsetMin = new Vector2(1f, 2f);
            abSlideRect.offsetMax = new Vector2(-1f, -2f);
            abSlideRect.localScale = Vector3.one;

            GameObject abHandleObj = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            abHandleObj.transform.SetParent(abSlideArea.transform, false);
            RectTransform abHandleRect = abHandleObj.GetComponent<RectTransform>();
            StretchFull(abHandleRect);
            Image abHandleImg = abHandleObj.GetComponent<Image>();
            abHandleImg.color = MedievalUITheme.BronzeMid;

            Scrollbar abScrollbar = abScrollbarObj.GetComponent<Scrollbar>();
            abScrollbar.direction = Scrollbar.Direction.BottomToTop;
            abScrollbar.handleRect = abHandleRect;
            abScrollbar.targetGraphic = abHandleImg;

            ScrollRect abScroll = abScrollObj.GetComponent<ScrollRect>();
            abScroll.viewport = abVpRect;
            abScroll.content = abContentRect;
            abScroll.verticalScrollbar = abScrollbar;
            abScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            abScroll.verticalScrollbarSpacing = 4f;
            abScroll.horizontal = false;
            abScroll.vertical = true;
            abScroll.movementType = ScrollRect.MovementType.Clamped;
            abScroll.scrollSensitivity = 28f;

            // Build formatted abilities list (one per line with clean spacing, no stub text)
            List<string> abilityLines = new List<string>();
            HashSet<string> seenNames = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);

            if (stack.Data.Abilities != null)
            {
                for (int i = 0; i < stack.Data.Abilities.Count; i++)
                {
                    CreatureAbility ab = stack.Data.Abilities[i];
                    if (ab == null) continue;
                    string abName = !string.IsNullOrWhiteSpace(ab.AbilityName)
                        ? MedievalUITheme.SanitizeAscii(ab.AbilityName)
                        : ab.GetType().Name.Replace("Ability", "");
                    if (!seenNames.Add(abName)) continue;

                    string abDesc = ResolveAbilityDescription(ab, abName, stack);
                    abilityLines.Add($"<color={MedievalUITheme.HexGold}><b>{abName}:</b></color> {abDesc}");
                }
            }

            if (stack.Data.IsRanged && !seenNames.Contains("Shooter"))
            {
                abilityLines.Insert(0, $"<color={MedievalUITheme.HexGold}><b>Shooter:</b></color> {KnownAbilityDescriptions["Shooter"]}");
            }

            GameObject abTxtObj = new GameObject("AbilitiesText", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            abTxtObj.transform.SetParent(abContent.transform, false);
            RectTransform abTxtRect = abTxtObj.GetComponent<RectTransform>();
            abTxtRect.sizeDelta = new Vector2(390f, 180f);
            abTxtRect.localScale = Vector3.one;
            LayoutElement abTxtLe = abTxtObj.GetComponent<LayoutElement>();
            abTxtLe.minHeight = 24f;

            TextMeshProUGUI abTxt = abTxtObj.GetComponent<TextMeshProUGUI>();
            abTxt.alignment = TextAlignmentOptions.TopLeft;
            abTxt.fontSize = 13.5f;
            abTxt.lineSpacing = 4f;
            abTxt.color = MedievalUITheme.IvoryLight;
            abTxt.textWrappingMode = TextWrappingModes.Normal;
            abTxt.overflowMode = TextOverflowModes.Overflow;
            abTxt.raycastTarget = false;
            abTxt.text = abilityLines.Count > 0
                ? string.Join("\n\n", abilityLines)
                : $"<color={MedievalUITheme.HexMuted}><i>No special abilities.</i></color>";

            abTxt.ForceMeshUpdate();
            abTxtLe.preferredHeight = Mathf.Max(24f, abTxt.GetPreferredValues(abTxt.text, 390f, 0f).y + 8f);
            LayoutRebuilder.ForceRebuildLayoutImmediate(abContentRect);
            abScroll.verticalNormalizedPosition = 1f;

            // --- SLIM BOTTOM BAR: CURRENT STATUS + OK BUTTON (436x54 at y = -638) ---
            GameObject bottomBar = new GameObject("StatusBottomBar", typeof(RectTransform), typeof(Image));
            bottomBar.transform.SetParent(_unitInfoPanel.transform, false);
            RectTransform bbRect = bottomBar.GetComponent<RectTransform>();
            bbRect.anchorMin = new Vector2(0.5f, 1f);
            bbRect.anchorMax = new Vector2(0.5f, 1f);
            bbRect.pivot = new Vector2(0.5f, 1f);
            bbRect.anchoredPosition = new Vector2(0f, -638f);
            bbRect.sizeDelta = new Vector2(436f, 54f);
            MedievalUITheme.ApplyInnerWell(bottomBar.GetComponent<Image>());

            GameObject stHdrObj = new GameObject("StatusHeader", typeof(RectTransform), typeof(TextMeshProUGUI));
            stHdrObj.transform.SetParent(bottomBar.transform, false);
            RectTransform shRect = stHdrObj.GetComponent<RectTransform>();
            shRect.anchorMin = new Vector2(0f, 1f);
            shRect.anchorMax = new Vector2(0f, 1f);
            shRect.pivot = new Vector2(0f, 1f);
            shRect.anchoredPosition = new Vector2(10f, -4f);
            shRect.sizeDelta = new Vector2(310f, 16f);
            TextMeshProUGUI shTxt = stHdrObj.GetComponent<TextMeshProUGUI>();
            shTxt.alignment = TextAlignmentOptions.MidlineLeft;
            shTxt.fontSize = 11.5f;
            shTxt.fontStyle = FontStyles.Italic;
            shTxt.color = MedievalUITheme.IvoryMuted;
            shTxt.raycastTarget = false;
            shTxt.text = "Current status";

            List<string> statusTags = new List<string>();
            if (stack.ActiveEffects != null)
            {
                for (int i = 0; i < stack.ActiveEffects.Count; i++)
                {
                    var fx = stack.ActiveEffects[i];
                    if (fx != null && !string.IsNullOrEmpty(fx.effectName))
                    {
                        statusTags.Add($"{MedievalUITheme.SanitizeAscii(fx.effectName)} ({fx.duration})");
                    }
                }
            }
            if (stack.LastAction == CreatureStack.StackLastActionType.Defend)
            {
                statusTags.Add("Defending");
            }
            if (stack.HasRetaliatedThisRound)
            {
                statusTags.Add("Retaliated");
            }
            if (stack.Data.IsRanged && stack.IsBlocked())
            {
                statusTags.Add("Blocked");
            }

            if (statusTags.Count > 0)
            {
                GameObject statusLineObj = new GameObject("StatusTags", typeof(RectTransform), typeof(TextMeshProUGUI));
                statusLineObj.transform.SetParent(bottomBar.transform, false);
                RectTransform slRect = statusLineObj.GetComponent<RectTransform>();
                slRect.anchorMin = new Vector2(0f, 0f);
                slRect.anchorMax = new Vector2(0f, 0f);
                slRect.pivot = new Vector2(0f, 0f);
                slRect.anchoredPosition = new Vector2(10f, 6f);
                slRect.sizeDelta = new Vector2(310f, 24f);
                TextMeshProUGUI slTxt = statusLineObj.GetComponent<TextMeshProUGUI>();
                slTxt.alignment = TextAlignmentOptions.MidlineLeft;
                slTxt.fontSize = 12.5f;
                slTxt.color = MedievalUITheme.AzureGlow;
                slTxt.textWrappingMode = TextWrappingModes.NoWrap;
                slTxt.overflowMode = TextOverflowModes.Ellipsis;
                slTxt.raycastTarget = false;
                slTxt.text = string.Join("  |  ", statusTags);
            }
            else
            {
                // Recessed empty HoMM V status sockets when no active status effects exist
                GameObject socketsObj = new GameObject("EmptyStatusSockets", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                socketsObj.transform.SetParent(bottomBar.transform, false);
                RectTransform skRect = socketsObj.GetComponent<RectTransform>();
                skRect.anchorMin = new Vector2(0f, 0f);
                skRect.anchorMax = new Vector2(0f, 0f);
                skRect.pivot = new Vector2(0f, 0f);
                skRect.anchoredPosition = new Vector2(10f, 6f);
                skRect.sizeDelta = new Vector2(200f, 24f);

                HorizontalLayoutGroup skHlg = socketsObj.GetComponent<HorizontalLayoutGroup>();
                skHlg.spacing = 6f;
                skHlg.childAlignment = TextAnchor.MiddleLeft;
                skHlg.childControlWidth = false;
                skHlg.childControlHeight = false;
                skHlg.childForceExpandWidth = false;
                skHlg.childForceExpandHeight = false;

                for (int s = 0; s < 5; s++)
                {
                    GameObject sock = new GameObject($"Socket_{s}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                    sock.transform.SetParent(socketsObj.transform, false);
                    sock.GetComponent<RectTransform>().sizeDelta = new Vector2(24f, 24f);
                    LayoutElement sle = sock.GetComponent<LayoutElement>();
                    sle.minWidth = 24f;
                    sle.preferredWidth = 24f;
                    sle.minHeight = 24f;
                    sle.preferredHeight = 24f;
                    Image sImg = sock.GetComponent<Image>();
                    sImg.color = new Color(0.06f, 0.05f, 0.04f, 0.95f);
                    sImg.raycastTarget = false;
                    Outline sOut = sock.AddComponent<Outline>();
                    sOut.effectColor = MedievalUITheme.BronzeDark;
                    sOut.effectDistance = new Vector2(1f, -1f);
                }
            }

            // Bottom-Right Compact OK Button (96x34)
            GameObject okObj = new GameObject("CloseButton", typeof(RectTransform), typeof(Image), typeof(Button));
            okObj.transform.SetParent(bottomBar.transform, false);
            RectTransform okRect = okObj.GetComponent<RectTransform>();
            okRect.anchorMin = new Vector2(1f, 0.5f);
            okRect.anchorMax = new Vector2(1f, 0.5f);
            okRect.pivot = new Vector2(1f, 0.5f);
            okRect.anchoredPosition = new Vector2(-10f, 0f);
            okRect.sizeDelta = new Vector2(96f, 34f);

            Button okBtn = okObj.GetComponent<Button>();
            okBtn.onClick.AddListener(HideUnitInfoPanel);

            GameObject okLblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            okLblObj.transform.SetParent(okObj.transform, false);
            StretchFull(okLblObj.GetComponent<RectTransform>());
            TextMeshProUGUI okLbl = okLblObj.GetComponent<TextMeshProUGUI>();
            okLbl.alignment = TextAlignmentOptions.Center;
            okLbl.fontSize = 14f;
            okLbl.fontStyle = FontStyles.Bold;
            okLbl.color = MedievalUITheme.IvoryLight;
            okLbl.raycastTarget = false;
            okLbl.text = "OK";

            MedievalUITheme.ApplyIronButton(okBtn, okLbl, primaryAccent: true);
        }

        private static void CreateWellHeader(Transform parent, string title)
        {
            GameObject hdrObj = new GameObject($"{title}Header", typeof(RectTransform), typeof(TextMeshProUGUI));
            hdrObj.transform.SetParent(parent, false);
            RectTransform hRect = hdrObj.GetComponent<RectTransform>();
            hRect.anchorMin = new Vector2(0.5f, 1f);
            hRect.anchorMax = new Vector2(0.5f, 1f);
            hRect.pivot = new Vector2(0.5f, 1f);
            hRect.anchoredPosition = new Vector2(0f, -6f);
            hRect.sizeDelta = new Vector2(416f, 22f);
            TextMeshProUGUI hTxt = hdrObj.GetComponent<TextMeshProUGUI>();
            hTxt.alignment = TextAlignmentOptions.Center;
            hTxt.fontSize = 16f;
            hTxt.fontStyle = FontStyles.Italic;
            hTxt.color = MedievalUITheme.GoldHighlight;
            hTxt.raycastTarget = false;
            hTxt.text = title;

            GameObject sepObj = new GameObject("HeaderSep", typeof(RectTransform), typeof(Image));
            sepObj.transform.SetParent(parent, false);
            RectTransform sepRect = sepObj.GetComponent<RectTransform>();
            sepRect.anchorMin = new Vector2(0.5f, 1f);
            sepRect.anchorMax = new Vector2(0.5f, 1f);
            sepRect.pivot = new Vector2(0.5f, 1f);
            sepRect.anchoredPosition = new Vector2(0f, -30f);
            sepRect.sizeDelta = new Vector2(408f, 1.5f);
            Image sepImg = sepObj.GetComponent<Image>();
            sepImg.color = new Color(0.55f, 0.43f, 0.24f, 0.42f);
            sepImg.raycastTarget = false;
        }

        private static void AddCreatureStatRow(Transform parent, float x, float y, float width, Sprite icon, string label, string formattedValue)
        {
            GameObject rowObj = new GameObject($"Stat_{label}", typeof(RectTransform));
            rowObj.transform.SetParent(parent, false);
            RectTransform rRect = rowObj.GetComponent<RectTransform>();
            rRect.anchorMin = new Vector2(0f, 1f);
            rRect.anchorMax = new Vector2(0f, 1f);
            rRect.pivot = new Vector2(0f, 1f);
            rRect.anchoredPosition = new Vector2(x, y);
            rRect.sizeDelta = new Vector2(width, 22f);

            float textStartX = 0f;
            if (icon != null)
            {
                GameObject icObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                icObj.transform.SetParent(rowObj.transform, false);
                RectTransform icRect = icObj.GetComponent<RectTransform>();
                icRect.anchorMin = new Vector2(0f, 0.5f);
                icRect.anchorMax = new Vector2(0f, 0.5f);
                icRect.pivot = new Vector2(0f, 0.5f);
                icRect.anchoredPosition = Vector2.zero;
                icRect.sizeDelta = new Vector2(16f, 16f);
                Image icImg = icObj.GetComponent<Image>();
                icImg.sprite = icon;
                icImg.preserveAspect = true;
                icImg.raycastTarget = false;
                textStartX = 22f;
            }

            GameObject lblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblObj.transform.SetParent(rowObj.transform, false);
            RectTransform lRect = lblObj.GetComponent<RectTransform>();
            lRect.anchorMin = new Vector2(0f, 0.5f);
            lRect.anchorMax = new Vector2(0f, 0.5f);
            lRect.pivot = new Vector2(0f, 0.5f);
            lRect.anchoredPosition = new Vector2(textStartX, 0f);
            lRect.sizeDelta = new Vector2(88f, 22f);
            TextMeshProUGUI lTxt = lblObj.GetComponent<TextMeshProUGUI>();
            lTxt.alignment = TextAlignmentOptions.MidlineLeft;
            lTxt.fontSize = 14f;
            lTxt.color = MedievalUITheme.IvoryMuted;
            lTxt.textWrappingMode = TextWrappingModes.NoWrap;
            lTxt.raycastTarget = false;
            lTxt.text = label;

            float valWidth = Mathf.Max(60f, width - textStartX - 88f);
            GameObject valObj = new GameObject("Value", typeof(RectTransform), typeof(TextMeshProUGUI));
            valObj.transform.SetParent(rowObj.transform, false);
            RectTransform vRect = valObj.GetComponent<RectTransform>();
            vRect.anchorMin = new Vector2(1f, 0.5f);
            vRect.anchorMax = new Vector2(1f, 0.5f);
            vRect.pivot = new Vector2(1f, 0.5f);
            vRect.anchoredPosition = Vector2.zero;
            vRect.sizeDelta = new Vector2(valWidth, 22f);
            TextMeshProUGUI vTxt = valObj.GetComponent<TextMeshProUGUI>();
            vTxt.alignment = TextAlignmentOptions.MidlineRight;
            vTxt.fontSize = 14f;
            vTxt.color = MedievalUITheme.IvoryLight;
            vTxt.textWrappingMode = TextWrappingModes.NoWrap;
            vTxt.overflowMode = TextOverflowModes.Overflow;
            vTxt.raycastTarget = false;
            vTxt.text = formattedValue;
        }

        private void CreateHeroInfoPanelUI()
        {
            _heroInfoPanel = new GameObject("HeroInfoPanel", typeof(RectTransform), typeof(Image), typeof(Shadow));
            _heroInfoPanel.transform.SetParent(_canvasObj.transform, false);

            RectTransform rect = _heroInfoPanel.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.localScale = Vector3.one;
            rect.sizeDelta = new Vector2(560f, 510f);

            MedievalUITheme.ApplyIronPanel(_heroInfoPanel.GetComponent<Image>());
            Shadow sh = _heroInfoPanel.GetComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.88f);
            sh.effectDistance = new Vector2(0f, -8f);

            GameObject innerPanel = new GameObject("InnerPanel", typeof(RectTransform));
            innerPanel.transform.SetParent(_heroInfoPanel.transform, false);
            RectTransform inRect = innerPanel.GetComponent<RectTransform>();
            inRect.anchorMin = Vector2.zero;
            inRect.anchorMax = Vector2.one;
            inRect.offsetMin = new Vector2(8f, 8f);
            inRect.offsetMax = new Vector2(-8f, -8f);

            GameObject titleObj = new GameObject("TitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(innerPanel.transform, false);
            TextMeshProUGUI titleText = titleObj.GetComponent<TextMeshProUGUI>();
            titleText.alignment = TextAlignmentOptions.MidlineLeft;
            titleText.fontSize = 20f;
            titleText.fontStyle = FontStyles.Bold;
            titleText.color = MedievalUITheme.GoldHighlight;
            RectTransform titleRect = titleObj.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0.03f, 0.90f);
            titleRect.anchorMax = new Vector2(0.86f, 0.98f);
            titleRect.offsetMin = Vector2.zero;
            titleRect.offsetMax = Vector2.zero;

            GameObject closeXObj = new GameObject("CloseXBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            closeXObj.transform.SetParent(innerPanel.transform, false);
            RectTransform xBtnRect = closeXObj.GetComponent<RectTransform>();
            xBtnRect.anchorMin = new Vector2(1f, 1f);
            xBtnRect.anchorMax = new Vector2(1f, 1f);
            xBtnRect.pivot = new Vector2(1f, 1f);
            xBtnRect.anchoredPosition = new Vector2(-6f, -6f);
            xBtnRect.sizeDelta = new Vector2(32f, 32f);
            Button xBtn = closeXObj.GetComponent<Button>();
            MedievalUITheme.ApplyCloseButton(xBtn);
            xBtn.onClick.AddListener(HideUnitInfoPanel);

            GameObject iconFrameObj = new GameObject("IconFrame", typeof(RectTransform), typeof(Image));
            iconFrameObj.transform.SetParent(innerPanel.transform, false);
            RectTransform iconFrameRect = iconFrameObj.GetComponent<RectTransform>();
            iconFrameRect.anchorMin = new Vector2(0.03f, 0.12f);
            iconFrameRect.anchorMax = new Vector2(0.36f, 0.88f);
            iconFrameRect.offsetMin = Vector2.zero;
            iconFrameRect.offsetMax = Vector2.zero;
            MedievalUITheme.ApplyInnerWell(iconFrameObj.GetComponent<Image>());
            Outline iconOutline = iconFrameObj.AddComponent<Outline>();
            iconOutline.effectColor = MedievalUITheme.BronzeMid;
            iconOutline.effectDistance = new Vector2(1.8f, -1.8f);

            GameObject iconObj = new GameObject("CreatureIcon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(iconFrameObj.transform, false);
            Image iconImg = iconObj.GetComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            RectTransform iconRect = iconObj.GetComponent<RectTransform>();
            iconRect.anchorMin = Vector2.zero;
            iconRect.anchorMax = Vector2.one;
            iconRect.offsetMin = new Vector2(6f, 6f);
            iconRect.offsetMax = new Vector2(-6f, -6f);

            GameObject cardObj = new GameObject("DetailsCard", typeof(RectTransform), typeof(Image));
            cardObj.transform.SetParent(innerPanel.transform, false);
            RectTransform cardRect = cardObj.GetComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.38f, 0.12f);
            cardRect.anchorMax = new Vector2(0.97f, 0.88f);
            cardRect.offsetMin = Vector2.zero;
            cardRect.offsetMax = Vector2.zero;
            MedievalUITheme.ApplyInnerWell(cardObj.GetComponent<Image>());

            GameObject statsObj = new GameObject("StatsText", typeof(RectTransform), typeof(TextMeshProUGUI));
            statsObj.transform.SetParent(cardObj.transform, false);
            TextMeshProUGUI statsText = statsObj.GetComponent<TextMeshProUGUI>();
            statsText.alignment = TextAlignmentOptions.TopLeft;
            statsText.fontSize = 14f;
            statsText.color = MedievalUITheme.IvoryLight;
            statsText.lineSpacing = 4f;
            statsText.raycastTarget = false;
            RectTransform statsRect = statsObj.GetComponent<RectTransform>();
            statsRect.anchorMin = Vector2.zero;
            statsRect.anchorMax = Vector2.one;
            statsRect.offsetMin = new Vector2(12f, 10f);
            statsRect.offsetMax = new Vector2(-12f, -10f);

            GameObject closeObj = new GameObject("CloseButton", typeof(RectTransform), typeof(Image), typeof(Button));
            closeObj.transform.SetParent(innerPanel.transform, false);
            RectTransform closeRect = closeObj.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(0.5f, 0f);
            closeRect.anchorMax = new Vector2(0.5f, 0f);
            closeRect.pivot = new Vector2(0.5f, 0f);
            closeRect.anchoredPosition = new Vector2(0f, 6f);
            closeRect.sizeDelta = new Vector2(144f, 36f);

            Button closeBtn = closeObj.GetComponent<Button>();
            closeBtn.onClick.AddListener(HideUnitInfoPanel);

            GameObject closeLblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            closeLblObj.transform.SetParent(closeObj.transform, false);
            StretchFull(closeLblObj.GetComponent<RectTransform>());
            TextMeshProUGUI closeLbl = closeLblObj.GetComponent<TextMeshProUGUI>();
            closeLbl.alignment = TextAlignmentOptions.Center;
            closeLbl.fontSize = 13.5f;
            closeLbl.fontStyle = FontStyles.Bold;
            closeLbl.color = MedievalUITheme.IvoryLight;
            closeLbl.raycastTarget = false;
            closeLbl.text = "<b>CLOSE</b>";

            MedievalUITheme.ApplyIronButton(closeBtn, closeLbl, destructiveAccent: true);
        }

        public void ShowHeroInfoPanel(Heroes.Hero hero)
        {
            if (hero == null || _canvasObj == null) return;
            InspectedStack = null;
            HideSpellBook();
            if (_unitInfoPanel != null) _unitInfoPanel.SetActive(false);

            if (_heroInfoPanel == null)
            {
                CreateHeroInfoPanelUI();
            }

            _heroInfoPanel.SetActive(true);
            _heroInfoPanel.transform.SetAsLastSibling();

            HommClone.World.HeroData heroData = ResolveHeroData(hero.PlayerIndex);

            // Populate Hero Portrait via Phase 5A resolver
            var iconImg = _heroInfoPanel.transform.Find("InnerPanel/IconFrame/CreatureIcon")?.GetComponent<Image>();
            Sprite heroSprite = ResolveHeroPortrait(hero, heroData);
            if (iconImg != null)
            {
                if (heroSprite != null)
                {
                    iconImg.gameObject.SetActive(true);
                    iconImg.sprite = heroSprite;
                    iconImg.color = Color.white;
                }
                else
                {
                    iconImg.gameObject.SetActive(false);
                }
            }

            var title = _heroInfoPanel.transform.Find("InnerPanel/TitleText")?.GetComponent<TextMeshProUGUI>();
            if (title != null)
            {
                string teamHex = hero.PlayerIndex == 1 ? MedievalUITheme.HexAzure : MedievalUITheme.HexCrimson;
                title.text = $"<color={MedievalUITheme.HexGold}><b>[HERO] {MedievalUITheme.SanitizeAscii(hero.Name)}</b></color> <size=75%><color={teamHex}>(Player {hero.PlayerIndex})</color></size>";
            }

            var stats = _heroInfoPanel.transform.Find("InnerPanel/DetailsCard/StatsText")?.GetComponent<TextMeshProUGUI>();
            if (stats == null) return;

            string infoString = "";
            infoString += $"<color=#FF6666><b>Attack:</b></color> <color=#FFAAAA>{hero.Attack}</color>";
            if (heroData != null) infoString += $" <size=80%>(Base: {heroData.attack})</size>";
            infoString += "\n";

            infoString += $"<color=#55BBFF><b>Defense:</b></color> <color=#AAD8FF>{hero.Defense}</color>";
            if (heroData != null) infoString += $" <size=80%>(Base: {heroData.defense})</size>";
            infoString += "\n";

            infoString += $"<color=#CC88FF><b>Spell Power:</b></color> <color=#E6CCFF>{hero.SpellPower}</color>";
            if (heroData != null) infoString += $" <size=80%>(Base: {heroData.spellPower})</size>";
            infoString += "\n";

            infoString += $"<color={MedievalUITheme.HexGold}><b>Knowledge:</b></color> <color=#FFE680>{hero.Knowledge}</color>";
            if (heroData != null) infoString += $" <size=80%>(Base: {heroData.knowledge})</size>";
            infoString += "\n";

            infoString += $"<color={MedievalUITheme.HexAzure}><b>Mana Pool:</b></color> <color=#99E6FF>{hero.CurrentMana} / {hero.MaxMana}</color>\n";
            infoString += $"<color=#FF9955><b>Initiative:</b></color> <color=#FFCC99>{hero.Initiative:F1}</color>\n";

            int morale = heroData != null ? heroData.GetTotalMorale() : hero.Morale;
            int luck = heroData != null ? heroData.GetTotalLuck() : hero.Luck;
            string moraleColor = morale > 0 ? "#44FF44" : (morale < 0 ? "#FF4444" : "#FFFFFF");
            string luckColor = luck > 0 ? "#FFFF44" : (luck < 0 ? "#FF4444" : "#FFFFFF");
            infoString += $"<color=#66FFBB><b>Morale Boost:</b></color> <color={moraleColor}>{(morale >= 0 ? "+" : "")}{morale}</color>\n";
            infoString += $"<color=#FFFF66><b>Luck Boost:</b></color> <color={luckColor}>{(luck >= 0 ? "+" : "")}{luck}</color>\n\n";

            string artifactsFormatted;
            if (heroData != null && heroData.equippedArtifacts != null && heroData.equippedArtifacts.Count > 0)
            {
                List<string> artNames = new List<string>();
                foreach (var art in heroData.equippedArtifacts)
                {
                    if (art != null) artNames.Add(MedievalUITheme.SanitizeAscii(art.name));
                }
                artifactsFormatted = artNames.Count > 0 ? string.Join(", ", artNames) : "<color=#888888>None</color>";
            }
            else
            {
                artifactsFormatted = "<color=#888888>None</color>";
            }

            infoString += $"<color=#FFFF88><b>Equipped Artifacts:</b></color> <color=#FFFFDD>{artifactsFormatted}</color>";
            stats.text = infoString;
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
