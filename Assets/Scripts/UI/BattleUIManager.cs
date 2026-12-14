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

            if (_combatLogLatestText != null)
            {
                _combatLogLatestText.text = formatted;
            }

            UpdateCombatLogToggleLabel();
            RefreshCombatLogDrawerContent();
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
            if (_bottomCommandDock != null) _bottomCommandDock.SetActive(true);
            if (_bottomRightActionDock != null) _bottomRightActionDock.SetActive(true);
            if (_combatLogBar != null) _combatLogBar.SetActive(true);
            if (_topBannerObj != null) _topBannerObj.SetActive(true);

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

                        if (stack.HasAbility<CasterAbility>())
                        {
                            var casterAbility = stack.GetAbility<CasterAbility>();
                            isCaster = casterAbility != null && casterAbility.Spells != null && casterAbility.Spells.Count > 0 && stack.Data != null && stack.Data.MaxMana > 0;
                        }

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
            bool showAuto = !isBattleOver && aiManager != null && aiManager.IsAutoCombatAllowed();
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
            GameObject tooltipObj = new GameObject("HoverTooltipPanel", typeof(RectTransform), typeof(Image), typeof(Shadow));
            tooltipObj.transform.SetParent(_canvasObj.transform, false);
            _tooltipPanel = tooltipObj.GetComponent<RectTransform>();
            _tooltipPanel.anchorMin = Vector2.zero;
            _tooltipPanel.anchorMax = Vector2.zero;
            _tooltipPanel.pivot = new Vector2(0f, 1f);
            _tooltipPanel.sizeDelta = new Vector2(210f, 66f);

            Image tooltipBg = tooltipObj.GetComponent<Image>();
            MedievalUITheme.ApplyIronPanel(tooltipBg);
            tooltipBg.raycastTarget = false;

            Shadow tShadow = tooltipObj.GetComponent<Shadow>();
            tShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            tShadow.effectDistance = new Vector2(3f, -4f);

            GameObject tooltipTxtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            tooltipTxtObj.transform.SetParent(tooltipObj.transform, false);
            _tooltipText = tooltipTxtObj.GetComponent<TextMeshProUGUI>();
            _tooltipText.alignment = TextAlignmentOptions.TopLeft;
            _tooltipText.fontSize = 12.5f;
            _tooltipText.lineSpacing = 2.5f;
            _tooltipText.color = MedievalUITheme.IvoryLight;
            _tooltipText.raycastTarget = false;
            _tooltipText.text = "";

            RectTransform txtRect = tooltipTxtObj.GetComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = new Vector2(10f, 8f);
            txtRect.offsetMax = new Vector2(-10f, -8f);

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

            // Resize cleanly to fit content
            _tooltipText.ForceMeshUpdate();
            Vector2 pref = _tooltipText.GetPreferredValues(260f, 160f);
            float w = Mathf.Clamp(pref.x + 24f, 185f, 280f);
            float h = Mathf.Clamp(pref.y + 18f, 54f, 150f);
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
            var setup = BattleSetupManager.Instance ?? FindFirstObjectByType<BattleSetupManager>();
            bool isQuickDuel = gdm != null && gdm.gameMode == HommClone.World.GameDataManager.GameMode.QuickDuel;
            bool isPvP = (setup != null)
                ? setup.IsPVP
                : (gdm != null && gdm.isPvPBattle && !isQuickDuel);
            bool p1Won = gdm != null
                ? gdm.battleWon
                : (!string.IsNullOrEmpty(winner) && winner.IndexOf("1", System.StringComparison.Ordinal) >= 0);

            int mySide = (net != null && net.IsConnected) ? net.LocalPlayerIndex : 1;
            int enemySide = (mySide == 1) ? 2 : 1;
            bool mySideWon = (mySide == 1) ? p1Won : !p1Won;
            bool enemySideWon = !mySideWon;

            bool hasPendingSiege = gdm != null && gdm.HasPendingSiege;
            bool hasPendingMonster = gdm != null && gdm.pendingBattleMonsterPosition != new Vector2Int(-1, -1);
            bool grantsWorldXp = !isPvP && !isQuickDuel && mySideWon && (hasPendingSiege || hasPendingMonster);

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
            l3Txt.text = grantsWorldXp
                ? $"Your hero gains <color={MedievalUITheme.HexGold}><b>1200</b></color> exp."
                : $"Battle ended in Round {_combatRound}";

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
            okLbl.text = "<b>OK</b>";
            okLbl.fontSize = 15f;
            okLbl.color = MedievalUITheme.IvoryLight;
            okLbl.alignment = TextAlignmentOptions.Center;
            okLbl.raycastTarget = false;

            MedievalUITheme.ApplyIronButton(okBtn, okLbl, primaryAccent: true);

            SyncSurvivingArmyToGameData();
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

            var manager = HommClone.World.GameDataManager.GetOrCreateInstance();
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
                ShowSpellBook();
            }
        }

        public void HideSpellBook()
        {
            if (_spellBookPanel != null)
            {
                _spellBookPanel.SetActive(false);
            }
        }

        private int _selectedSpellTab = 0; // 0 = ALL, 1 = LIGHT, 2 = DARK, 3 = DESTRUCTIVE

        public void ShowSpellBook()
        {
            if (_turnManager == null || _turnManager.ActiveUnit == null) return;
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

            if (_spellBookPanel == null)
            {
                _spellBookPanel = new GameObject("SpellBookPanel", typeof(RectTransform), typeof(Image), typeof(Shadow));
                _spellBookPanel.transform.SetParent(_canvasObj.transform, false);
                RectTransform rect = _spellBookPanel.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(560f, 450f);

                MedievalUITheme.ApplyIronPanel(_spellBookPanel.GetComponent<Image>());
                Shadow sh = _spellBookPanel.GetComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, 0.88f);
                sh.effectDistance = new Vector2(0f, -8f);
            }

            _spellBookPanel.SetActive(true);
            _spellBookPanel.transform.SetAsLastSibling();

            foreach (Transform child in _spellBookPanel.transform)
            {
                Destroy(child.gameObject);
            }

            // 1. Header Title & Mana + Wax Seal Close
            GameObject headerObj = new GameObject("Header", typeof(RectTransform), typeof(TextMeshProUGUI));
            headerObj.transform.SetParent(_spellBookPanel.transform, false);
            RectTransform headerRect = headerObj.GetComponent<RectTransform>();
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.pivot = new Vector2(0.5f, 1f);
            headerRect.anchoredPosition = new Vector2(0f, -12f);
            headerRect.sizeDelta = new Vector2(-80f, 38f);

            TextMeshProUGUI headerTxt = headerObj.GetComponent<TextMeshProUGUI>();
            headerTxt.alignment = TextAlignmentOptions.Center;
            headerTxt.fontSize = 18f;
            headerTxt.color = MedievalUITheme.GoldHighlight;
            headerTxt.text = $"<b>GRIMOIRE & SPELLBOOK</b>   <size=75%>(<color={MedievalUITheme.HexAzure}>MP: {currentMana} / {maxMana}</color>)</size>";

            GameObject xBtnObj = new GameObject("CloseWaxSeal", typeof(RectTransform), typeof(Image), typeof(Button));
            xBtnObj.transform.SetParent(_spellBookPanel.transform, false);
            RectTransform xr = xBtnObj.GetComponent<RectTransform>();
            xr.anchorMin = new Vector2(1f, 1f);
            xr.anchorMax = new Vector2(1f, 1f);
            xr.pivot = new Vector2(1f, 1f);
            xr.anchoredPosition = new Vector2(-12f, -12f);
            xr.sizeDelta = new Vector2(32f, 32f);
            Button xBtn = xBtnObj.GetComponent<Button>();
            MedievalUITheme.ApplyCloseButton(xBtn);
            xBtn.onClick.AddListener(HideSpellBook);

            // 2. Magic School Tabs Container
            GameObject tabsObj = new GameObject("TabsContainer", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            tabsObj.transform.SetParent(_spellBookPanel.transform, false);
            RectTransform tabsRect = tabsObj.GetComponent<RectTransform>();
            tabsRect.anchorMin = new Vector2(0f, 1f);
            tabsRect.anchorMax = new Vector2(1f, 1f);
            tabsRect.pivot = new Vector2(0.5f, 1f);
            tabsRect.anchoredPosition = new Vector2(0f, -56f);
            tabsRect.sizeDelta = new Vector2(-28f, 32f);

            HorizontalLayoutGroup tabsLayout = tabsObj.GetComponent<HorizontalLayoutGroup>();
            tabsLayout.spacing = 8f;
            tabsLayout.childAlignment = TextAnchor.MiddleCenter;
            tabsLayout.childControlWidth = true;
            tabsLayout.childControlHeight = true;

            string[] tabNames = new string[] { "ALL SPELLS", "LIGHT", "DARK", "DESTRUCTIVE" };
            Color[] tabColors = new Color[]
            {
                MedievalUITheme.IvoryLight,
                MedievalUITheme.GoldHighlight,
                new Color(0.80f, 0.52f, 1f),
                new Color(1f, 0.42f, 0.38f)
            };

            for (int t = 0; t < tabNames.Length; t++)
            {
                int tabIdx = t;
                GameObject tBtnObj = new GameObject($"Tab_{tabNames[t]}", typeof(RectTransform), typeof(Image), typeof(Button));
                tBtnObj.transform.SetParent(tabsObj.transform, false);

                bool isSelected = (_selectedSpellTab == tabIdx);
                Button tBtn = tBtnObj.GetComponent<Button>();

                GameObject tLblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                tLblObj.transform.SetParent(tBtnObj.transform, false);
                StretchFull(tLblObj.GetComponent<RectTransform>());
                TextMeshProUGUI tLbl = tLblObj.GetComponent<TextMeshProUGUI>();
                tLbl.alignment = TextAlignmentOptions.Center;
                tLbl.fontSize = 11.5f;
                tLbl.text = $"<b>{tabNames[t]}</b>";
                tLbl.raycastTarget = false;

                MedievalUITheme.ApplyIronButton(tBtn, tLbl, primaryAccent: isSelected);
                tLbl.color = isSelected ? tabColors[t] : MedievalUITheme.IvoryMuted;

                tBtn.onClick.AddListener(() =>
                {
                    _selectedSpellTab = tabIdx;
                    ShowSpellBook();
                });
            }

            // 3. Recessed Spells Grid Well
            GameObject wellObj = new GameObject("SpellsWell", typeof(RectTransform), typeof(Image));
            wellObj.transform.SetParent(_spellBookPanel.transform, false);
            RectTransform wellRect = wellObj.GetComponent<RectTransform>();
            wellRect.anchorMin = Vector2.zero;
            wellRect.anchorMax = Vector2.one;
            wellRect.offsetMin = new Vector2(14f, 54f);
            wellRect.offsetMax = new Vector2(-14f, -96f);
            MedievalUITheme.ApplyInnerWell(wellObj.GetComponent<Image>());

            GameObject gridObj = new GameObject("SpellsGrid", typeof(RectTransform), typeof(GridLayoutGroup));
            gridObj.transform.SetParent(wellObj.transform, false);
            RectTransform gridRect = gridObj.GetComponent<RectTransform>();
            gridRect.anchorMin = Vector2.zero;
            gridRect.anchorMax = Vector2.one;
            gridRect.offsetMin = new Vector2(10f, 10f);
            gridRect.offsetMax = new Vector2(-10f, -10f);

            GridLayoutGroup grid = gridObj.GetComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(248f, 68f);
            grid.spacing = new Vector2(12f, 10f);
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;

            List<Spell> filteredSpells = new List<Spell>();
            foreach (var s in spells)
            {
                if (s == null) continue;
                if (_selectedSpellTab == 0) filteredSpells.Add(s);
                else if (_selectedSpellTab == 1 && s.School == MagicSchool.Light) filteredSpells.Add(s);
                else if (_selectedSpellTab == 2 && s.School == MagicSchool.Dark) filteredSpells.Add(s);
                else if (_selectedSpellTab == 3 && s.School == MagicSchool.Destructive) filteredSpells.Add(s);
            }

            foreach (var spell in filteredSpells)
            {
                GameObject btnObj = new GameObject($"Spell_{spell.SpellName}", typeof(RectTransform), typeof(Image), typeof(Button));
                btnObj.transform.SetParent(gridObj.transform, false);

                Color schoolColor = (spell.School == MagicSchool.Light) ? MedievalUITheme.GoldHighlight :
                                    (spell.School == MagicSchool.Dark) ? new Color(0.76f, 0.48f, 1f) :
                                                                         new Color(1f, 0.40f, 0.36f);

                Button btn = btnObj.GetComponent<Button>();
                MedievalUITheme.ApplyIronButton(btn);

                // Icon Frame (Left 50x50 px)
                GameObject iconFrameObj = new GameObject("IconFrame", typeof(RectTransform), typeof(Image));
                iconFrameObj.transform.SetParent(btnObj.transform, false);
                RectTransform iconFrameRect = iconFrameObj.GetComponent<RectTransform>();
                iconFrameRect.anchorMin = new Vector2(0f, 0.5f);
                iconFrameRect.anchorMax = new Vector2(0f, 0.5f);
                iconFrameRect.pivot = new Vector2(0f, 0.5f);
                iconFrameRect.anchoredPosition = new Vector2(8f, 0f);
                iconFrameRect.sizeDelta = new Vector2(50f, 50f);
                MedievalUITheme.ApplyInnerWell(iconFrameObj.GetComponent<Image>());

                Outline iconBorder = iconFrameObj.AddComponent<Outline>();
                iconBorder.effectColor = schoolColor;
                iconBorder.effectDistance = new Vector2(1.2f, -1.2f);

                GameObject iconImgObj = new GameObject("SpellIcon", typeof(RectTransform), typeof(Image));
                iconImgObj.transform.SetParent(iconFrameObj.transform, false);
                RectTransform iconImgRect = iconImgObj.GetComponent<RectTransform>();
                iconImgRect.anchorMin = Vector2.zero;
                iconImgRect.anchorMax = Vector2.one;
                iconImgRect.offsetMin = new Vector2(2f, 2f);
                iconImgRect.offsetMax = new Vector2(-2f, -2f);

                Image iconImg = iconImgObj.GetComponent<Image>();
                iconImg.raycastTarget = false;
                if (spell.Icon != null)
                {
                    iconImg.sprite = spell.Icon;
                    iconImg.preserveAspect = true;
                    iconImg.color = Color.white;
                }
                else
                {
                    iconImg.color = schoolColor * 0.32f + new Color(0.14f, 0.14f, 0.16f, 0.9f);
                    GameObject initObj = new GameObject("Initials", typeof(RectTransform), typeof(TextMeshProUGUI));
                    initObj.transform.SetParent(iconImgObj.transform, false);
                    StretchFull(initObj.GetComponent<RectTransform>());
                    TextMeshProUGUI initTxt = initObj.GetComponent<TextMeshProUGUI>();
                    initTxt.alignment = TextAlignmentOptions.Center;
                    initTxt.fontSize = 15f;
                    initTxt.color = schoolColor;
                    initTxt.raycastTarget = false;
                    string initials = spell.SpellName.Length >= 2 ? spell.SpellName.Substring(0, 2).ToUpper() : "SP";
                    initTxt.text = $"<b>{initials}</b>";
                }

                // Pure-ASCII Spell Info Label
                SpellMastery mastery = heroData != null ? heroData.GetSchoolMastery(spell.School) : SpellMastery.Basic;
                string schoolHex = ColorUtility.ToHtmlStringRGB(schoolColor);
                string schoolTag = spell.School switch
                {
                    Spells.MagicSchool.Destructive => "DESTRUCTIVE",
                    Spells.MagicSchool.Dark => "DARK",
                    Spells.MagicSchool.Light => "LIGHT",
                    _ => "ARCANE"
                };

                GameObject lblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                lblObj.transform.SetParent(btnObj.transform, false);
                RectTransform lblRect = lblObj.GetComponent<RectTransform>();
                lblRect.anchorMin = Vector2.zero;
                lblRect.anchorMax = Vector2.one;
                lblRect.offsetMin = new Vector2(66f, 5f);
                lblRect.offsetMax = new Vector2(-6f, -5f);

                TextMeshProUGUI lbl = lblObj.GetComponent<TextMeshProUGUI>();
                lbl.alignment = TextAlignmentOptions.MidlineLeft;
                lbl.fontSize = 11.5f;
                lbl.color = MedievalUITheme.IvoryLight;
                lbl.raycastTarget = false;
                lbl.text =
                    $"<b>{MedievalUITheme.SanitizeAscii(spell.SpellName)}</b> <color=#{schoolHex}><size=78%>[{schoolTag}]</size></color>\n" +
                    $"<size=85%>Cost: <color={MedievalUITheme.HexAzure}><b>{spell.ManaCost} MP</b></color> | Rank: <color={MedievalUITheme.HexGold}>{mastery}</color></size>";

                if (currentMana < spell.ManaCost)
                {
                    btn.interactable = false;
                    lbl.color = new Color(0.75f, 0.72f, 0.68f, 0.45f);
                    if (iconImg != null) iconImg.color = new Color(iconImg.color.r, iconImg.color.g, iconImg.color.b, 0.4f);
                }
                else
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

            // 4. Footer Close Button
            GameObject closeObj = new GameObject("CloseButton", typeof(RectTransform), typeof(Image), typeof(Button));
            closeObj.transform.SetParent(_spellBookPanel.transform, false);
            RectTransform closeRect = closeObj.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(0.5f, 0f);
            closeRect.anchorMax = new Vector2(0.5f, 0f);
            closeRect.pivot = new Vector2(0.5f, 0f);
            closeRect.anchoredPosition = new Vector2(0f, 12f);
            closeRect.sizeDelta = new Vector2(156f, 34f);

            Button closeBtn = closeObj.GetComponent<Button>();
            closeBtn.onClick.AddListener(HideSpellBook);

            GameObject closeLblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            closeLblObj.transform.SetParent(closeObj.transform, false);
            StretchFull(closeLblObj.GetComponent<RectTransform>());
            TextMeshProUGUI closeLbl = closeLblObj.GetComponent<TextMeshProUGUI>();
            closeLbl.alignment = TextAlignmentOptions.Center;
            closeLbl.fontSize = 12f;
            closeLbl.color = MedievalUITheme.IvoryLight;
            closeLbl.raycastTarget = false;
            closeLbl.text = "<b>CLOSE SPELLBOOK</b>";

            MedievalUITheme.ApplyIronButton(closeBtn, closeLbl, destructiveAccent: true);
        }

        public void HideUnitInfoPanel()
        {
            InspectedStack = null;
            if (_unitInfoPanel != null)
            {
                _unitInfoPanel.SetActive(false);
            }
        }

        public void ShowUnitInfoPanel(CreatureStack stack)
        {
            if (stack == null || stack.Data == null) return;

            InspectedStack = stack;
            HideSpellBook();

            if (_unitInfoPanel != null && _unitInfoPanel.transform.Find("InnerPanel") == null)
            {
                Destroy(_unitInfoPanel);
                _unitInfoPanel = null;
            }

            if (_unitInfoPanel == null)
            {
                CreateUnitInfoPanelUI();
            }

            _unitInfoPanel.SetActive(true);
            _unitInfoPanel.transform.SetAsLastSibling();

            // Resolve portrait via Phase 5A MedievalUITheme + RuntimePortraitStudio
            var iconImg = _unitInfoPanel.transform.Find("InnerPanel/IconFrame/CreatureIcon")?.GetComponent<Image>();
            if (iconImg != null)
            {
                Sprite portrait = MedievalUITheme.LoadRealCreaturePortrait(stack.Data) ?? stack.Data.Icon;
                if (portrait != null)
                {
                    iconImg.gameObject.SetActive(true);
                    iconImg.sprite = portrait;
                    iconImg.color = Color.white;
                }
                else
                {
                    iconImg.gameObject.SetActive(false);
                }
            }

            var title = _unitInfoPanel.transform.Find("InnerPanel/TitleText")?.GetComponent<TextMeshProUGUI>();
            if (title != null)
            {
                string teamHex = stack.PlayerIndex == 1 ? MedievalUITheme.HexAzure : MedievalUITheme.HexCrimson;
                title.text = $"<b>{MedievalUITheme.SanitizeAscii(stack.Name)}</b> <size=75%><color={teamHex}>(Player {stack.PlayerIndex})</color></size>";
            }

            var stats = _unitInfoPanel.transform.Find("InnerPanel/DetailsCard/StatsText")?.GetComponent<TextMeshProUGUI>();
            if (stats == null) return;

            string effectsList;
            if (stack.ActiveEffects != null && stack.ActiveEffects.Count > 0)
            {
                List<string> effectNames = new List<string>();
                foreach (var fx in stack.ActiveEffects)
                {
                    effectNames.Add($"{MedievalUITheme.SanitizeAscii(fx.effectName)} ({fx.duration} rounds)");
                }
                effectsList = string.Join(", ", effectNames);
            }
            else
            {
                effectsList = "<color=#888888>None</color>";
            }

            string moraleColor = stack.Morale > 0 ? "#44FF44" : (stack.Morale < 0 ? "#FF4444" : "#FFFFFF");
            string luckColor = stack.Luck > 0 ? "#44FF44" : (stack.Luck < 0 ? "#FF4444" : "#FFFFFF");

            string atkStr = stack.Attack != stack.Data.Attack ? $"{stack.Attack} <size=80%>(Base: {stack.Data.Attack})</size>" : $"{stack.Data.Attack}";
            string defStr = stack.Defense != stack.Data.Defense ? $"{stack.Defense} <size=80%>(Base: {stack.Data.Defense})</size>" : $"{stack.Data.Defense}";
            string speedStr = stack.Speed != stack.Data.Speed ? $"{stack.Speed} <size=80%>(Base: {stack.Data.Speed})</size>" : $"{stack.Data.Speed}";

            string dmgStr = (stack.MinDamage != stack.Data.MinDamage || stack.MaxDamage != stack.Data.MaxDamage)
                ? $"{stack.MinDamage}-{stack.MaxDamage} <size=80%>(Base: {stack.Data.MinDamage}-{stack.Data.MaxDamage})</size>"
                : $"{stack.MinDamage}-{stack.MaxDamage}";

            string infoString = "";
            infoString += $"<color={MedievalUITheme.HexGold}><b>Count:</b></color> <color=#FFF0A0><b>{stack.Count}</b></color>\n";
            infoString += $"<color=#55FF66><b>HP (Top Unit):</b></color> <color=#AAFFAA>{stack.CurrentHealth}/{stack.Data.MaxHealth}</color>\n";
            infoString += $"<color=#FF77FF><b>Damage:</b></color> <color=#FFAAFF><b>{dmgStr}</b></color>\n";
            infoString += $"<color=#FF6666><b>Attack:</b></color> <color=#FFAAAA>{atkStr}</color>\n";
            infoString += $"<color=#55BBFF><b>Defense:</b></color> <color=#AAD8FF>{defStr}</color>\n";
            infoString += $"<color=#FF9955><b>Speed:</b></color> <color=#FFCC99>{speedStr}</color>\n";
            infoString += $"<color={MedievalUITheme.HexGold}><b>Initiative:</b></color> <color=#FFE680>{stack.Initiative:F1}</color>\n";
            infoString += $"<color=#66FFBB><b>Morale:</b></color> <color={moraleColor}>{(stack.Morale >= 0 ? "+" : "")}{stack.Morale}</color>\n";
            infoString += $"<color=#FFFF66><b>Luck:</b></color> <color={luckColor}>{(stack.Luck >= 0 ? "+" : "")}{stack.Luck}</color>\n";

            string rangeType = stack.Data.IsRanged ? $"Ranged (Ammo: {stack.CurrentAmmo}/{stack.Data.MaxAmmo})" : "Melee";
            infoString += $"<color=#E088FF><b>Attack Type:</b></color> <color=#F0CCFF>{rangeType}</color>\n";
            infoString += $"<color=#FF66AA><b>Total Power:</b></color> <color=#FFAADD>{stack.TroopPower}</color>\n";

            string abilitiesList;
            if (stack.Data.Abilities != null && stack.Data.Abilities.Count > 0)
            {
                List<string> abNames = new List<string>();
                foreach (var ab in stack.Data.Abilities)
                {
                    if (ab != null)
                    {
                        string abLabel = !string.IsNullOrEmpty(ab.AbilityName)
                            ? ab.AbilityName
                            : ab.GetType().Name.Replace("Ability", "");
                        abNames.Add(MedievalUITheme.SanitizeAscii(abLabel));
                    }
                }
                abilitiesList = abNames.Count > 0 ? string.Join(", ", abNames) : "<color=#888888>None</color>";
            }
            else
            {
                abilitiesList = "<color=#888888>None</color>";
            }

            infoString += $"<color=#FFFF88><b>Special Abilities:</b></color> <color=#FFFFDD>{abilitiesList}</color>\n";
            infoString += $"<color={MedievalUITheme.HexAzure}><b>Active Effects:</b></color> <color=#CCEEFF>{effectsList}</color>";

            stats.text = infoString;
        }

        private void CreateUnitInfoPanelUI()
        {
            _unitInfoPanel = new GameObject("UnitInfoPanel", typeof(RectTransform), typeof(Image), typeof(Shadow));
            _unitInfoPanel.transform.SetParent(_canvasObj.transform, false);

            RectTransform rect = _unitInfoPanel.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(560f, 510f);

            MedievalUITheme.ApplyIronPanel(_unitInfoPanel.GetComponent<Image>());
            Shadow sh = _unitInfoPanel.GetComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.88f);
            sh.effectDistance = new Vector2(0f, -8f);

            GameObject innerPanel = new GameObject("InnerPanel", typeof(RectTransform));
            innerPanel.transform.SetParent(_unitInfoPanel.transform, false);
            RectTransform inRect = innerPanel.GetComponent<RectTransform>();
            inRect.anchorMin = Vector2.zero;
            inRect.anchorMax = Vector2.one;
            inRect.offsetMin = new Vector2(8f, 8f);
            inRect.offsetMax = new Vector2(-8f, -8f);

            // 1. TOP HEADER: Title Text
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

            // 2. CLOSE BUTTON (Wax Seal)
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

            // 3. PORTRAIT FRAME (Left Side)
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

            // 4. DETAILS CARD WELL (Right Side)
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
            statsText.fontSize = 13f;
            statsText.color = MedievalUITheme.IvoryLight;
            statsText.lineSpacing = 4f;
            statsText.raycastTarget = false;

            RectTransform statsRect = statsObj.GetComponent<RectTransform>();
            statsRect.anchorMin = Vector2.zero;
            statsRect.anchorMax = Vector2.one;
            statsRect.offsetMin = new Vector2(12f, 10f);
            statsRect.offsetMax = new Vector2(-12f, -10f);

            // 5. BOTTOM CLOSE BUTTON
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
            closeLbl.fontSize = 12.5f;
            closeLbl.fontStyle = FontStyles.Bold;
            closeLbl.color = MedievalUITheme.IvoryLight;
            closeLbl.raycastTarget = false;
            closeLbl.text = "<b>CLOSE</b>";

            MedievalUITheme.ApplyIronButton(closeBtn, closeLbl, destructiveAccent: true);
        }

        public void ShowHeroInfoPanel(Heroes.Hero hero)
        {
            if (hero == null) return;
            InspectedStack = null;
            HideSpellBook();

            if (_unitInfoPanel != null && _unitInfoPanel.transform.Find("InnerPanel") == null)
            {
                Destroy(_unitInfoPanel);
                _unitInfoPanel = null;
            }

            if (_unitInfoPanel == null)
            {
                CreateUnitInfoPanelUI();
            }

            _unitInfoPanel.SetActive(true);
            _unitInfoPanel.transform.SetAsLastSibling();

            HommClone.World.HeroData heroData = ResolveHeroData(hero.PlayerIndex);

            // Populate Hero Portrait via Phase 5A resolver
            var iconImg = _unitInfoPanel.transform.Find("InnerPanel/IconFrame/CreatureIcon")?.GetComponent<Image>();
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

            var title = _unitInfoPanel.transform.Find("InnerPanel/TitleText")?.GetComponent<TextMeshProUGUI>();
            if (title != null)
            {
                string teamHex = hero.PlayerIndex == 1 ? MedievalUITheme.HexAzure : MedievalUITheme.HexCrimson;
                title.text = $"<color={MedievalUITheme.HexGold}><b>[HERO] {MedievalUITheme.SanitizeAscii(hero.Name)}</b></color> <size=75%><color={teamHex}>(Player {hero.PlayerIndex})</color></size>";
            }

            var stats = _unitInfoPanel.transform.Find("InnerPanel/DetailsCard/StatsText")?.GetComponent<TextMeshProUGUI>();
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
