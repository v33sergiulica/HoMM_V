using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;
using HommClone.Grid;
using HommClone.Creatures;
using HommClone.Turns;
using HommClone.Spells;
using HommClone.Combat.Sync;

namespace HommClone.Interaction
{
    /// <summary>
    /// Manages player mouse inputs, tile highlighting for movement/combat ranges,
    /// directional hover targeting on enemy units, and triggering movement/melee actions.
    /// </summary>
    public partial class BattleInteractionManager : MonoBehaviour
    {
        public static BattleInteractionManager Instance { get; private set; }

        private GridManager _gridManager;
        private TurnManager _turnManager;
        private UI.BattleUIManager _uiManager;

        private readonly BattleActionStateMachine<Network.NetBattleActionData> _remoteActionQueue =
            new BattleActionStateMachine<Network.NetBattleActionData>();
        private bool _isBusy = false;
        private bool _suppressAutoDrainOnBusyClear = false;
        private bool _hasActiveHighlights = false;
        private bool _clearedDuringCurrentBusy = false;
        private Network.GameNetManager _subscribedNetManager = null;

        public bool IsBusy
        {
            get => _isBusy;
            set
            {
                bool wasBusy = _isBusy;
                _isBusy = value;
                _remoteActionQueue.SetBusy(value);
                if (value)
                {
                    InvalidateSecondaryRangeCache();
                    ClearHighlights();
                    _clearedDuringCurrentBusy = true;
                    if (_uiManager != null) _uiManager.HideHoverTooltip();
                }
                else
                {
                    _clearedDuringCurrentBusy = false;
                }
                if (wasBusy && !value && !_suppressAutoDrainOnBusyClear)
                {
                    DrainPendingRemoteActions();
                }
            }
        }

        private CreatureStack _lastActiveStack = null;
        private Vector2Int _lastActiveStackPos;
        private Dictionary<Vector2Int, List<Vector2Int>> _reachableTiles = new Dictionary<Vector2Int, List<Vector2Int>>();

        // Cached board tile array (avoids per-frame FindObjectsByType<Tile> scans)
        private Tile[] _cachedTiles = null;

        // Cached Layer 2 (secondary inspected/hovered unit) BFS reachability
        private CreatureStack _cachedSecondaryUnit = null;
        private Vector2Int _cachedSecondaryPos;
        private int _cachedSecondarySpeed = -1;
        private readonly HashSet<Vector2Int> _cachedSecondaryTiles = new HashSet<Vector2Int>();

        // HoMM V tactical highlight palette
        private static readonly Color ActiveReachableColor = new Color(0.20f, 0.95f, 0.32f, 0.92f);
        private static readonly Color ActiveStandingColor = new Color(0.30f, 1.0f, 0.48f, 1.0f);
        private static readonly Color HeroTurnEnemyColor = new Color(0.95f, 0.24f, 0.20f, 0.65f);
        private static readonly Color SecondaryRangeColor = new Color(1.0f, 0.76f, 0.14f, 0.95f);
        private static readonly Color MoveDestinationColor = new Color(1.0f, 0.80f, 0.12f, 0.98f);
        private static readonly Color MovePathStepColor = new Color(1.0f, 0.86f, 0.28f, 0.82f);
        private static readonly Color AttackTargetColor = new Color(1.0f, 0.20f, 0.18f, 0.98f);
        private static readonly Color SplashTileColor = new Color(1.0f, 0.50f, 0.14f, 0.70f);
        private static readonly Color SplashAllyColor = new Color(1.0f, 0.78f, 0.14f, 0.98f);
        private static readonly Color MeleeAttackFromColor = new Color(1.0f, 0.45f, 0.12f, 0.94f);
        private static readonly Color MeleeApproachStepColor = new Color(1.0f, 0.34f, 0.14f, 0.80f);

        private Spells.Spell _selectedSpell = null;
        private bool _isSpellTargetingMode = false;
        private BattleCursorManager _cursorManager;
        private CreatureStack _lastMeleeTargetStack;
        private Tile _lastMeleeApproachTile;

        public bool IsSpellTargetingMode => _isSpellTargetingMode;
        public Spells.Spell SelectedSpell => _selectedSpell;

        private static string FormatRange(int minVal, int maxVal)
        {
            return (minVal == maxVal) ? minVal.ToString() : $"{minVal}-{maxVal}";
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

        private void Start()
        {
            _gridManager = FindFirstObjectByType<GridManager>();
            _turnManager = FindFirstObjectByType<TurnManager>();
            _uiManager = FindFirstObjectByType<UI.BattleUIManager>();
            _cursorManager = new BattleCursorManager();
            _cursorManager.EnsureInitialized();

            if (_turnManager != null)
            {
                _turnManager.OnTurnChanged += HandleTurnChanged;
            }

            _subscribedNetManager = Network.GameNetManager.Instance;
            if (_subscribedNetManager != null)
            {
                _subscribedNetManager.OnDisconnected += HandlePeerDisconnected;
                _subscribedNetManager.NotifyBattleInteractionReady(this);
            }
        }

        private void OnDisable()
        {
            if (_cursorManager != null)
            {
                _cursorManager.ForceResetDefault();
            }
            if (_uiManager != null)
            {
                _uiManager.HideHoverTooltip();
            }
        }

        private void OnDestroy()
        {
            if (_cursorManager != null)
            {
                _cursorManager.Dispose();
                _cursorManager = null;
            }

            if (_turnManager != null)
            {
                _turnManager.OnTurnChanged -= HandleTurnChanged;
            }

            if (_subscribedNetManager != null)
            {
                _subscribedNetManager.OnDisconnected -= HandlePeerDisconnected;
                _subscribedNetManager = null;
            }

            _remoteActionQueue.Reset();

            if (Instance == this)
            {
                Network.GameNetManager.Instance?.NotifyBattleInteractionUnloaded(this);
                Instance = null;
            }
        }

        public void ResetBattleSyncState()
        {
            _suppressAutoDrainOnBusyClear = true;
            try
            {
                _isBusy = false;
                _remoteActionQueue.Reset();
                _lastActiveStack = null;
                InvalidateSecondaryRangeCache();
            }
            finally
            {
                _suppressAutoDrainOnBusyClear = false;
            }
        }

        private void HandleTurnChanged()
        {
            _selectedSpell = null;
            _isSpellTargetingMode = false;
            _isAbilityTargetingMode = false;
            _lastActiveStack = null;
            _lastMeleeTargetStack = null;
            _lastMeleeApproachTile = null;
            InvalidateSecondaryRangeCache();
            ClearHighlights();
            if (_cursorManager != null) _cursorManager.ForceResetDefault();
            if (_uiManager != null)
            {
                _uiManager.HideHoverTooltip();
                _uiManager.HideSpellTargetingHint();
            }

            if (_turnManager != null && _turnManager.ActiveUnit is CreatureStack { IsDiving: true } diver)
            {
                // The strike was chosen a turn ago, so nobody has anything to decide
                IsBusy = true;
                StartCoroutine(diver.ResolveDiveCoroutine(EndTurn));
                return;
            }

            if (!_isBusy && !_suppressAutoDrainOnBusyClear)
            {
                DrainPendingRemoteActions();
            }
        }

        private bool IsActiveActorAnimating()
        {
            if (_turnManager == null) return false;

            if (_turnManager.ActiveUnit is CreatureStack activeStack && !activeStack.IsDead && activeStack.IsAnimating)
            {
                return true;
            }

            var stacks = _turnManager.ActiveStacks;
            if (stacks != null)
            {
                for (int i = 0; i < stacks.Count; i++)
                {
                    CreatureStack stack = stacks[i];
                    if (stack != null && !stack.IsDead && stack.IsAnimating)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private void InvalidateSecondaryRangeCache()
        {
            _cachedSecondaryUnit = null;
            _cachedSecondarySpeed = -1;
            _cachedSecondaryTiles.Clear();
        }

        private void HandlePeerDisconnected(string reason)
        {
            _remoteActionQueue.ClearPendingQueue();
        }

        private void Update()
        {
            if (_cursorManager != null) _cursorManager.BeginFrame();
            try
            {
                UpdateInteractionFrame();
            }
            finally
            {
                if (_cursorManager != null) _cursorManager.ApplyPending();
            }
        }

        private void UpdateInteractionFrame()
        {
            // Safeguards
            if (_turnManager == null || _gridManager == null || Camera.main == null || Mouse.current == null)
                return;

            // Block combat interaction inputs if Setup/Deployment is active
            var setup = FindFirstObjectByType<HommClone.Turns.BattleSetupManager>();
            if (setup != null && setup.CurrentState != HommClone.Turns.BattleSetupManager.SetupState.Combat)
            {
                return;
            }

            // Isolate board raycasts and right-click inspection while the Spellbook or a dialog is open
            if (_uiManager != null && _uiManager.IsModalOpen)
            {
                if (_hasActiveHighlights) ClearHighlights();
                return;
            }

            // High-priority Spell Cancel: intercept Right-Click and Escape BEFORE right-click unit
            // inspection AND BEFORE IsPointerOverGameObject so cancelling never opens ShowUnitInfoPanel.
            if (_isSpellTargetingMode || _isAbilityTargetingMode)
            {
                bool rightClickCancel = Mouse.current.rightButton.wasPressedThisFrame;
                bool escapeCancel = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
                if (rightClickCancel || escapeCancel)
                {
                    if (_isAbilityTargetingMode) CancelAbilityTargeting();
                    else CancelSpellTargeting();
                    if (escapeCancel)
                    {
                        UI.MedievalUITheme.ConsumeEscapeThisFrame();
                    }

                    if (!_isBusy && !IsActiveActorAnimating() && _turnManager.ActiveUnit != null)
                    {
                        DrawReachableRange(false);
                    }
                    return;
                }
            }

            // Handle right-click detailed info sheet on CreatureStacks or Heroes
            if (!_isSpellTargetingMode && !_isAbilityTargetingMode && Mouse.current.rightButton.wasPressedThisFrame)
            {
                Ray infoRay = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
                if (Physics.Raycast(infoRay, out RaycastHit infoHit, 100f))
                {
                    CreatureStack stack = infoHit.collider.GetComponentInParent<CreatureStack>();
                    if (stack == null) infoHit.collider.TryGetComponent<CreatureStack>(out stack);
                    if (stack != null && !stack.IsDead)
                    {
                        if (_uiManager != null)
                        {
                            _uiManager.ShowUnitInfoPanel(stack);
                            return;
                        }
                    }

                    Heroes.Hero hero = infoHit.collider.GetComponentInParent<Heroes.Hero>();
                    if (hero == null) infoHit.collider.TryGetComponent<Heroes.Hero>(out hero);
                    if (hero != null)
                    {
                        if (_uiManager != null)
                        {
                            _uiManager.ShowHeroInfoPanel(hero);
                            return;
                        }
                    }
                }
            }

            if (_isBusy || IsActiveActorAnimating())
            {
                if (!_clearedDuringCurrentBusy || _hasActiveHighlights)
                {
                    ClearHighlights();
                    _clearedDuringCurrentBusy = true;
                }
                if (_cursorManager != null) _cursorManager.SetDefault();
                if (_uiManager != null) _uiManager.HideHoverTooltip();
                return;
            }
            _clearedDuringCurrentBusy = false;

            // Block human player input if not local player's turn or AI controlled
            ITimelineParticipant activeUnit = _turnManager.ActiveUnit;
            if (activeUnit == null)
            {
                if (_cursorManager != null) _cursorManager.SetDefault();
                return;
            }

            var net = Network.GameNetManager.Instance;
            if (net != null && net.IsConnected)
            {
                if (activeUnit.PlayerIndex != net.LocalPlayerIndex)
                {
                    ClearHighlights();
                    if (_cursorManager != null) _cursorManager.SetDefault();
                    if (_uiManager != null) _uiManager.HideHoverTooltip();
                    return;
                }
            }
            else
            {
                var aiManager = FindFirstObjectByType<AI.BattleAIManager>();
                if (aiManager != null && aiManager.IsPlayerControlledByAI(activeUnit.PlayerIndex))
                {
                    ClearHighlights();
                    if (_cursorManager != null) _cursorManager.SetDefault();
                    if (_uiManager != null) _uiManager.HideHoverTooltip();
                    return;
                }
            }

            // Keep active unit reachability fresh even if pointer is currently over UI
            if (activeUnit is CreatureStack currentActiveStack)
            {
                if (_lastActiveStack != currentActiveStack || _lastActiveStackPos != currentActiveStack.GridPosition)
                {
                    _reachableTiles = _gridManager.GetReachableTiles(currentActiveStack.GridPosition, currentActiveStack.Speed, currentActiveStack.Data.IsFlying, currentActiveStack.IsLarge);
                    _lastActiveStack = currentActiveStack;
                    _lastActiveStackPos = currentActiveStack.GridPosition;
                }
            }
            else if (_lastActiveStack != null)
            {
                _reachableTiles.Clear();
                _lastActiveStack = null;
            }

            // When pointer is over UI, preserve Layer 1 (active green range) and Layer 2 (timeline/inspected gold range)
            // while clearing Layer 3 (hover destination/path/attack focus) and blocking world clicks
            if (UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
            {
                if (!_isSpellTargetingMode)
                {
                    DrawReachableRange(false);
                    CreatureStack uiSecondary = GetActiveUISecondaryStack(activeUnit);
                    if (uiSecondary != null)
                    {
                        HighlightUnitReachableRange(uiSecondary);
                    }
                    ClearFocusHighlights();
                    if (_uiManager != null && _uiManager.IsAbilityButtonHovered) ShowInstantAbilityArea(activeUnit as CreatureStack);
                }
                if (_cursorManager != null) _cursorManager.SetDefault();
                if (_uiManager != null) _uiManager.HideHoverTooltip();
                return;
            }

            if (_isAbilityTargetingMode && activeUnit is CreatureStack abilityUser)
            {
                HandleAbilityTargeting(abilityUser);
                return;
            }

            // Spell targeting mode validation (works for both Heroes and Casters!)
            if (_isSpellTargetingMode && _selectedSpell != null)
            {
                if (_cursorManager != null) _cursorManager.SetDefault();
                HandleSpellTargeting(activeUnit);
                return;
            }

            if (activeUnit is CreatureStack activeStack)
            {
                HandleCreatureTurn(activeStack);
            }
            else if (activeUnit is Heroes.Hero hero)
            {
                HandleHeroTurn(hero);
            }
        }

        private CreatureStack GetActiveUISecondaryStack(ITimelineParticipant activeUnit)
        {
            if (_uiManager == null) return null;

            CreatureStack hovered = _uiManager.HoveredTimelineStack;
            if (hovered != null && !hovered.IsDead && !ReferenceEquals(hovered, activeUnit))
            {
                return hovered;
            }

            CreatureStack inspected = _uiManager.InspectedStack;
            if (inspected != null && !inspected.IsDead && !ReferenceEquals(inspected, activeUnit))
            {
                return inspected;
            }

            return null;
        }

        private void HandleHeroTurn(Heroes.Hero hero)
        {
            // Raycast into scene from mouse screen position
            Ray ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
            bool hitSomething = Physics.Raycast(ray, out RaycastHit hit, 100f);

            // Always draw Layer 1 baseline highlights (enemy target cells on Hero's turn)
            DrawReachableRange(false);

            if (_cursorManager != null) _cursorManager.SetDefault();
            if (_uiManager != null)
            {
                _uiManager.HideHoverTooltip();
            }

            CreatureStack secondaryTarget = GetActiveUISecondaryStack(hero);

            if (hitSomething)
            {
                CreatureStack hitStack = hit.collider.GetComponentInParent<CreatureStack>();

                // Layer 2: Show hovered unit's movement range in warm gold/amber
                if (hitStack != null && !hitStack.IsDead && !hitStack.IsHero)
                {
                    secondaryTarget = hitStack;
                }

                if (hitStack != null && hitStack.PlayerIndex != hero.PlayerIndex && !hitStack.IsDead && !hitStack.IsHero)
                {
                    // Layer 3: Crisp crimson target highlight across full 1x1 or 2x2 footprint
                    foreach (Vector2Int pos in hitStack.GetOccupiedTiles())
                    {
                        Tile enemyTile = _gridManager.GetTileAt(pos);
                        if (enemyTile != null)
                        {
                            enemyTile.SetFocusHighlight(AttackTargetColor, isPathStep: false);
                        }
                    }

                    if (_cursorManager != null) _cursorManager.SetRanged();

                    // Estimate damage using Hero values
                    int finalDamage = CombatRules.GetHeroStrikeDamage(hero.Attack, hitStack.Defense);
                    int casualties = hitStack.CalculateCasualties(hitStack, finalDamage);

                    if (_uiManager != null)
                    {
                        string missNote = GetMissNote(CreatureTrait.None, hitStack);
                        string tooltip =
                            $"Kills: <color=#FF4444>{casualties}</color>\n" +
                            "Retaliation: No" + missNote;
                        _uiManager.ShowHoverTooltip(Mouse.current.position.ReadValue(), tooltip);
                        _uiManager.SetCombatLogHoverPreview($"Hero Strike. Damage: {finalDamage}-{finalDamage} (Kills: {casualties}-{casualties}).{missNote.Replace('\n', ' ')}");
                    }

                    if (Mouse.current.leftButton.wasPressedThisFrame)
                    {
                        IsBusy = true;
                        InvalidateSecondaryRangeCache();
                        ClearHighlights();
                        if (_cursorManager != null) _cursorManager.SetDefault();
                        if (_uiManager != null) _uiManager.HideHoverTooltip();

                        var net = Network.GameNetManager.Instance;
                        if (net != null && net.IsConnected)
                        {
                            net.BroadcastBattleAction(new Network.NetBattleActionData
                            {
                                actionType = Network.NetBattleActionType.HeroAttack,
                                sourcePlayerIndex = hero.PlayerIndex,
                                targetPos = hitStack.GridPosition
                            });
                        }

                        StartCoroutine(hero.DirectAttackCoroutine(hitStack, () =>
                        {
                            EndTurn();
                        }));
                    }
                }
            }

            if (secondaryTarget != null)
            {
                HighlightUnitReachableRange(secondaryTarget);
            }
        }

        private static SpellMastery ResolveActiveSpellMastery(ITimelineParticipant activeUnit, Spells.Spell spell)
        {
            if (activeUnit is Heroes.Hero hero)
            {
                return hero.ResolveMasteryForSpell(spell);
            }
            if (activeUnit is CreatureStack casterStack)
            {
                return casterStack.GetMasteryForSpell(spell);
            }
            return SpellMastery.Basic;
        }

        private void HandleSpellTargeting(ITimelineParticipant activeUnit)
        {
            if (_uiManager != null) _uiManager.HideHoverTooltip();
            ClearHighlights();

            Ray spellRay = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
            SpellMastery mastery = ResolveActiveSpellMastery(activeUnit, _selectedSpell);

            // Free-placement Area-of-Effect targeting (e.g. Fireball): any valid battle grid tile, occupied or empty, with full friendly fire
            if (_selectedSpell.IsAreaOfEffect)
            {
                Tile centerTile = ResolveUnderlyingTile(spellRay);
                if (centerTile == null) return;

                Vector2Int centerPos = centerTile.GridPosition;
                int radius = Mathf.Max(0, _selectedSpell.AreaRadius);

                HashSet<CreatureStack> affectedStacks = new HashSet<CreatureStack>();
                int enemyHits = 0;
                int allyHits = 0;
                int totalEstimatedKills = 0;

                bool isDamageSpell = _selectedSpell.EffectKind == Spells.SpellEffectKind.Damage;
                int minSpellDamage = int.MaxValue;
                int maxSpellDamage = 0;
                int resistingStacks = 0;

                Color emptyBlastColor = new Color(1.0f, 0.50f, 0.14f, 0.78f);
                Color enemyHitColor = new Color(1.0f, 0.22f, 0.12f, 0.96f);
                Color allyHitColor = new Color(1.0f, 0.78f, 0.14f, 0.96f);

                _hasActiveHighlights = true;

                // First pass: paint every in-bounds tile in the AoE footprint & gather unique affected stacks
                for (int dx = -radius; dx <= radius; dx++)
                {
                    for (int dy = -radius; dy <= radius; dy++)
                    {
                        Vector2Int pos = new Vector2Int(centerPos.x + dx, centerPos.y + dy);
                        Tile t = _gridManager.GetTileAt(pos);
                        if (t == null) continue;

                        CreatureStack occ = _gridManager.GetVisibleCreatureAt(pos, activeUnit.PlayerIndex);
                        if (occ != null && !occ.IsHero && _selectedSpell.CanAffect(occ))
                        {
                            if (affectedStacks.Add(occ))
                            {
                                if (occ.PlayerIndex == activeUnit.PlayerIndex) allyHits++;
                                else enemyHits++;
                                if (occ.CanResistSpell(_selectedSpell)) resistingStacks++;

                                if (isDamageSpell)
                                {
                                    int damage = _selectedSpell.GetDamage(activeUnit, occ, mastery);
                                    minSpellDamage = Mathf.Min(minSpellDamage, damage);
                                    maxSpellDamage = Mathf.Max(maxSpellDamage, damage);
                                    totalEstimatedKills += occ.CalculateCasualties(occ, damage);
                                }
                            }
                            t.SetColor(occ.PlayerIndex == activeUnit.PlayerIndex ? allyHitColor : enemyHitColor);
                        }
                        else if (occ != null && !occ.IsDead && !occ.IsHero)
                        {
                            t.SetColor(new Color(0.55f, 0.62f, 0.72f, 0.72f));
                        }
                        else
                        {
                            t.SetColor(emptyBlastColor);
                        }
                    }
                }

                // Second pass: ensure all footprint tiles of affected 2x2 Large stacks show clear hit tint
                foreach (CreatureStack affected in affectedStacks)
                {
                    Color hitCol = (affected.PlayerIndex == activeUnit.PlayerIndex) ? allyHitColor : enemyHitColor;
                    foreach (Vector2Int occPos in affected.GetOccupiedTiles())
                    {
                        Tile occTile = _gridManager.GetTileAt(occPos);
                        if (occTile != null) occTile.SetColor(hitCol);
                    }
                }

                if (_uiManager != null)
                {
                    int gridSpan = radius * 2 + 1;
                    string tooltip =
                        $"<color={UI.MedievalUITheme.HexGold}><b>Cast {_selectedSpell.SpellName}</b></color> <color={UI.MedievalUITheme.HexMuted}>({mastery})</color>\n";

                    if (isDamageSpell)
                    {
                        tooltip += $"AoE: <b>{gridSpan}x{gridSpan} Grid</b>";
                        if (affectedStacks.Count > 0) tooltip += $" | Damage: <b>{FormatRange(minSpellDamage, maxSpellDamage)}</b>";
                        tooltip += "\n";
                        if (affectedStacks.Count > 0)
                        {
                            tooltip += $"Targets: <b>{enemyHits}</b> enemy, <b>{allyHits}</b> ally | Est. Kills: <b>{totalEstimatedKills}</b>";
                            if (allyHits > 0)
                            {
                                tooltip += $"\n<color={UI.MedievalUITheme.HexCrimson}><b>Warning: Friendly Fire!</b></color>";
                            }
                        }
                        else
                        {
                            tooltip += $"<color={UI.MedievalUITheme.HexMuted}>Empty area (0 units in blast)</color>";
                        }
                    }
                    else
                    {
                        tooltip += $"AoE: <b>{gridSpan}x{gridSpan} Grid</b> | Cost: <color={UI.MedievalUITheme.HexAzure}><b>{_selectedSpell.GetManaCost(activeUnit)} MP</b></color>";
                    }
                    if (resistingStacks > 0) tooltip += $"\nChance to resist: {CombatRules.SpellResistChance:P0} ({resistingStacks} of {affectedStacks.Count})";

                    _uiManager.ShowHoverTooltip(Mouse.current.position.ReadValue(), tooltip);
                }

                if (Mouse.current.leftButton.wasPressedThisFrame)
                {
                    IsBusy = true;
                    InvalidateSecondaryRangeCache();
                    ClearHighlights();
                    if (_uiManager != null) _uiManager.HideHoverTooltip();

                    Spells.Spell spellToCast = _selectedSpell;
                    CancelSpellTargeting();

                    var net = Network.GameNetManager.Instance;
                    if (net != null && net.IsConnected)
                    {
                        net.BroadcastBattleAction(new Network.NetBattleActionData
                        {
                            actionType = Network.NetBattleActionType.CastSpell,
                            unitPos = (activeUnit is CreatureStack cs ? cs.GridPosition : Vector2Int.zero),
                            targetPos = centerPos,
                            spellName = spellToCast.SpellName
                        });
                    }

                    if (activeUnit is Heroes.Hero hero)
                    {
                        StartCoroutine(hero.CastSpellAtTileCoroutine(spellToCast, centerPos, () =>
                        {
                            EndTurn();
                        }));
                    }
                    else if (activeUnit is CreatureStack stack)
                    {
                        StartCoroutine(stack.CastSpellAtTileCoroutine(spellToCast, centerPos, () =>
                        {
                            EndTurn();
                        }));
                    }
                }

                return;
            }

            // Single-target spell raycast (check direct stack collider first, then underlying tile occupant)
            CreatureStack hitStack = FindHoveredStack(spellRay, activeUnit.PlayerIndex);

            if (hitStack != null && !hitStack.IsDead && !hitStack.IsHero)
            {
                if (!_selectedSpell.CanAffect(hitStack))
                {
                    if (_uiManager != null)
                    {
                        _uiManager.ShowHoverTooltip(
                            Mouse.current.position.ReadValue(),
                            $"<color={UI.MedievalUITheme.HexGold}><b>{hitStack.Name}</b></color>\n<color={UI.MedievalUITheme.HexCrimson}>Immune to {(hitStack.IsImmuneToMagic ? "Magic" : _selectedSpell.SpellName)}</color>");
                    }
                    return;
                }

                bool isValid = (_selectedSpell.Type == Spells.SpellType.Buff)
                    ? (hitStack.PlayerIndex == activeUnit.PlayerIndex)
                    : (hitStack.PlayerIndex != activeUnit.PlayerIndex);

                if (isValid)
                {
                    Color highlightColor = (_selectedSpell.Type == Spells.SpellType.Damage)
                        ? new Color(0f, 0.8f, 1f, 0.9f)
                        : (_selectedSpell.Type == Spells.SpellType.Buff
                            ? new Color(0.95f, 0.82f, 0.24f, 0.9f)
                            : new Color(0.7f, 0.4f, 1f, 0.9f));

                    foreach (Vector2Int occPos in hitStack.GetOccupiedTiles())
                    {
                        Tile targetTile = _gridManager.GetTileAt(occPos);
                        if (targetTile != null)
                        {
                            _hasActiveHighlights = true;
                            targetTile.SetColor(highlightColor);
                        }
                    }

                    // Spell Hover Tooltip
                    if (_uiManager != null)
                    {
                        string tooltip = "";
                        if (_selectedSpell is Spells.IceBoltSpell)
                        {
                            int spellDamage = _selectedSpell.GetDamage(activeUnit, hitStack, mastery);
                            int kills = hitStack.CalculateCasualties(hitStack, spellDamage);

                            tooltip =
                                $"<color={UI.MedievalUITheme.HexGold}><b>Cast {_selectedSpell.SpellName}</b></color> <color={UI.MedievalUITheme.HexMuted}>({mastery})</color>\n" +
                                $"Damage: <b>{spellDamage}</b>\n" +
                                $"Kills: <b>{kills}</b>";
                        }
                        else if (_selectedSpell is Spells.SlowSpell)
                        {
                            float reductionPercent = mastery switch
                            {
                                SpellMastery.Intermediate => 0.30f,
                                SpellMastery.Advanced => 0.45f,
                                SpellMastery.Expert => 0.60f,
                                _ => 0.20f
                            };
                            float initReductionRaw = hitStack.Initiative * reductionPercent;
                            float initiativeReduction = Mathf.Max(1f, Mathf.Round(initReductionRaw * 10f) / 10f);
                            tooltip =
                                $"<color={UI.MedievalUITheme.HexGold}><b>Cast {_selectedSpell.SpellName}</b></color> <color={UI.MedievalUITheme.HexMuted}>({mastery})</color>\n" +
                                $"Effect: <color=#C080FF><b>-{initiativeReduction:F1} Initiative</b></color>\n" +
                                $"Duration: <b>{Mathf.Max(1, activeUnit.SpellPower)}</b> rounds";
                        }
                        else if (_selectedSpell is Spells.HasteSpell)
                        {
                            float boostPercent = mastery switch
                            {
                                SpellMastery.Intermediate => 0.30f,
                                SpellMastery.Advanced => 0.45f,
                                SpellMastery.Expert => 0.60f,
                                _ => 0.20f
                            };
                            float initBoostRaw = hitStack.Initiative * boostPercent;
                            float initiativeIncrease = Mathf.Max(1f, Mathf.Round(initBoostRaw * 10f) / 10f);
                            tooltip =
                                $"<color={UI.MedievalUITheme.HexGold}><b>Cast {_selectedSpell.SpellName}</b></color> <color={UI.MedievalUITheme.HexMuted}>({mastery})</color>\n" +
                                $"Effect: <color={UI.MedievalUITheme.HexEmerald}><b>+{initiativeIncrease:F1} Initiative</b></color>\n" +
                                $"Duration: <b>{Mathf.Max(1, activeUnit.SpellPower)}</b> rounds";
                        }
                        else
                        {
                            tooltip =
                                $"<color={UI.MedievalUITheme.HexGold}><b>Cast {_selectedSpell.SpellName}</b></color> <color={UI.MedievalUITheme.HexMuted}>({mastery})</color>\n" +
                                $"Cost: <color={UI.MedievalUITheme.HexAzure}><b>{_selectedSpell.GetManaCost(activeUnit)} MP</b></color>";
                        }
                        if (hitStack.CanResistSpell(_selectedSpell)) tooltip += $"\nChance to resist: {CombatRules.SpellResistChance:P0}";

                        _uiManager.ShowHoverTooltip(Mouse.current.position.ReadValue(), tooltip);
                    }

                    if (Mouse.current.leftButton.wasPressedThisFrame)
                    {
                        IsBusy = true;
                        InvalidateSecondaryRangeCache();
                        ClearHighlights();
                        if (_uiManager != null) _uiManager.HideHoverTooltip();

                        Spells.Spell spellToCast = _selectedSpell;
                        CancelSpellTargeting();

                        var net = Network.GameNetManager.Instance;
                        if (net != null && net.IsConnected)
                        {
                            net.BroadcastBattleAction(new Network.NetBattleActionData
                            {
                                actionType = Network.NetBattleActionType.CastSpell,
                                unitPos = (activeUnit is CreatureStack cs ? cs.GridPosition : Vector2Int.zero),
                                targetPos = hitStack.GridPosition,
                                spellName = spellToCast.SpellName
                            });
                        }

                        if (activeUnit is Heroes.Hero hero)
                        {
                            StartCoroutine(hero.CastSpellCoroutine(spellToCast, hitStack, () =>
                            {
                                EndTurn();
                            }));
                        }
                        else if (activeUnit is CreatureStack stack)
                        {
                            StartCoroutine(stack.CastSpellCoroutine(spellToCast, hitStack, () =>
                            {
                                EndTurn();
                            }));
                        }
                    }
                }
            }
        }

        /// <summary>
        /// The visible stack under the pointer, whether it points at its model or at one of its tiles.
        /// </summary>
        private CreatureStack FindHoveredStack(Ray ray, int viewer)
        {
            CreatureStack stack = Physics.Raycast(ray, out RaycastHit hit, 100f) ? hit.collider.GetComponentInParent<CreatureStack>() : null;
            if (stack != null) return stack;
            Tile tile = ResolveUnderlyingTile(ray);
            return tile != null ? _gridManager.GetVisibleCreatureAt(tile.GridPosition, viewer) : null;
        }

        /// <summary>
        /// Resolves the canonical 2x2 origin (minX, minY) so that hoveredTile acts as the
        /// screen-space bottom-left corner of the 2x2 footprint for the current camera angle,
        /// falling back to the remaining containing origins near grid or obstacle borders.
        /// </summary>
        public static bool TryResolveLargeFootprintOrigin(
            Vector2Int hoveredTile,
            Camera cam,
            System.Func<Vector2Int, bool> isValidOrigin,
            out Vector2Int resolvedOrigin)
        {
            Vector3 flatRight = (cam != null) ? Vector3.ProjectOnPlane(cam.transform.right, Vector3.up) : Vector3.right;
            if (flatRight.sqrMagnitude < 0.0001f) flatRight = Vector3.right;
            else flatRight.Normalize();

            Vector3 flatForward = (cam != null) ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up) : Vector3.forward;
            if (flatForward.sqrMagnitude < 0.0001f) flatForward = Vector3.forward;
            else flatForward.Normalize();

            Vector2Int o0 = new Vector2Int(0, 0);
            Vector2Int o1 = new Vector2Int(1, 0);
            Vector2Int o2 = new Vector2Int(0, 1);
            Vector2Int o3 = new Vector2Int(1, 1);

            float s0 = ScoreCornerBottomLeft(o0, flatRight, flatForward);
            float s1 = ScoreCornerBottomLeft(o1, flatRight, flatForward);
            float s2 = ScoreCornerBottomLeft(o2, flatRight, flatForward);
            float s3 = ScoreCornerBottomLeft(o3, flatRight, flatForward);

            // 5-comparator sorting network: ascending by (dotRight + dotForward) so o0 is exact screen bottom-left
            SortCornerPair(ref o0, ref s0, ref o1, ref s1);
            SortCornerPair(ref o2, ref s2, ref o3, ref s3);
            SortCornerPair(ref o0, ref s0, ref o2, ref s2);
            SortCornerPair(ref o1, ref s1, ref o3, ref s3);
            SortCornerPair(ref o1, ref s1, ref o2, ref s2);

            Vector2Int c0 = hoveredTile - o0;
            if (isValidOrigin == null || isValidOrigin(c0))
            {
                resolvedOrigin = c0;
                return true;
            }

            Vector2Int c1 = hoveredTile - o1;
            if (isValidOrigin(c1))
            {
                resolvedOrigin = c1;
                return true;
            }

            Vector2Int c2 = hoveredTile - o2;
            if (isValidOrigin(c2))
            {
                resolvedOrigin = c2;
                return true;
            }

            Vector2Int c3 = hoveredTile - o3;
            if (isValidOrigin(c3))
            {
                resolvedOrigin = c3;
                return true;
            }

            resolvedOrigin = c0;
            return false;
        }

        private static float ScoreCornerBottomLeft(Vector2Int cornerOffset, Vector3 flatRight, Vector3 flatForward)
        {
            Vector3 worldOffset = new Vector3(cornerOffset.x, 0f, cornerOffset.y);
            return Vector3.Dot(worldOffset, flatRight) + Vector3.Dot(worldOffset, flatForward);
        }

        private static void SortCornerPair(ref Vector2Int a, ref float sa, ref Vector2Int b, ref float sb)
        {
            if (sb < sa)
            {
                Vector2Int tmpO = a;
                a = b;
                b = tmpO;

                float tmpS = sa;
                sa = sb;
                sb = tmpS;
            }
        }

        private Tile ResolveUnderlyingTile(Ray ray)
        {
            RaycastHit[] allHits = Physics.RaycastAll(ray, 100f);
            float bestDist = float.PositiveInfinity;
            Tile bestTile = null;
            for (int i = 0; i < allHits.Length; i++)
            {
                Tile t = allHits[i].collider.GetComponentInParent<Tile>();
                if (t != null && allHits[i].distance < bestDist)
                {
                    bestDist = allHits[i].distance;
                    bestTile = t;
                }
            }

            if (bestTile != null) return bestTile;

            Plane groundPlane = new Plane(Vector3.up, new Vector3(0f, Tile.ArenaGroundSurfaceY, 0f));
            if (groundPlane.Raycast(ray, out float enter) && enter > 0f && enter <= 100f && _gridManager != null)
            {
                Vector3 hitPt = ray.GetPoint(enter);
                return _gridManager.GetTileAt(new Vector2Int(Mathf.RoundToInt(hitPt.x), Mathf.RoundToInt(hitPt.z)));
            }

            return null;
        }

        private void HandleCreatureTurn(CreatureStack activeStack)
        {
            // Raycast into scene from mouse screen position
            Ray ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
            bool hitSomething = Physics.Raycast(ray, out RaycastHit hit, 100f);

            // Always draw Layer 1 active unit green movement range (never erased on hover/inspect)
            DrawReachableRange(false);

            // Clear any active hover tooltips and reset cursor by default
            if (_cursorManager != null) _cursorManager.SetDefault();
            if (_uiManager != null)
            {
                _uiManager.HideHoverTooltip();
            }

            CreatureStack secondaryTarget = GetActiveUISecondaryStack(activeStack);

            if (hitSomething)
            {
                CreatureStack hitStack = hit.collider.GetComponentInParent<CreatureStack>();
                Tile hitTile = hit.collider.GetComponentInParent<Tile>();

                // When hovering or clicking a tile covered by the active stack's own collider
                // (e.g. 1-tile self-overlapping move for a 2x2 unit), resolve the Tile underneath.
                if (hitTile == null && hitStack == activeStack)
                {
                    hitTile = ResolveUnderlyingTile(ray);
                }

                // 1. Hovering an ENEMY Stack -> Overlay enemy range on Layer 2 + Ranged/Melee preview on Layer 3
                if (hitStack != null && hitStack.PlayerIndex != activeStack.PlayerIndex && !hitStack.IsDead && !hitStack.IsHero)
                {
                    secondaryTarget = hitStack;

                    bool forceMelee = Keyboard.current != null && Keyboard.current.shiftKey.isPressed;

                    if (activeStack.CanShoot() && !forceMelee)
                    {
                        // --- RANGED SHOT MODE ---
                        string sideHits = ShowSideHits(activeStack, hitStack, false, activeStack.GridPosition, 0, null);
                        foreach (Vector2Int pos in hitStack.GetOccupiedTiles())
                        {
                            Tile enemyTile = _gridManager.GetTileAt(pos);
                            if (enemyTile != null)
                            {
                                enemyTile.SetFocusHighlight(AttackTargetColor, isPathStep: false);
                            }
                        }

                        if (_cursorManager != null) _cursorManager.SetRanged();

                        activeStack.GetDamageEstimation(hitStack, isMelee: false, out int minDmg, out int maxDmg, out int minKills, out int maxKills);
                        if (_uiManager != null)
                        {
                            string killsStr = FormatRange(minKills, maxKills);
                            string effects = activeStack.DescribeAttackEffects(hitStack, false, 0) + sideHits;
                            string tooltip =
                                $"Kills: <color=#FF4444>{killsStr}</color>\n" +
                                $"Retaliation: {(hitStack.CanShootBackAt(activeStack) ? "Yes" : "No")}" + effects;
                            _uiManager.ShowHoverTooltip(Mouse.current.position.ReadValue(), tooltip);
                            _uiManager.SetCombatLogHoverPreview($"Shoot. Damage: {minDmg}-{maxDmg} (Kills: {minKills}-{maxKills}).{effects.Replace("\n", " | ")}");
                        }

                        if (Mouse.current.leftButton.wasPressedThisFrame)
                        {
                            IsBusy = true;
                            InvalidateSecondaryRangeCache();
                            ClearHighlights();
                            if (_cursorManager != null) _cursorManager.SetDefault();
                            if (_uiManager != null) _uiManager.HideHoverTooltip();

                            var net = Network.GameNetManager.Instance;
                            if (net != null && net.IsConnected)
                            {
                                net.BroadcastBattleAction(new Network.NetBattleActionData
                                {
                                    actionType = Network.NetBattleActionType.RangedAttack,
                                    unitPos = activeStack.GridPosition,
                                    targetPos = hitStack.GridPosition
                                });
                            }

                            activeStack.LastAction = CreatureStack.StackLastActionType.Attack;
                            StartCoroutine(activeStack.RangedAttackCoroutine(hitStack, () =>
                            {
                                EndTurn();
                            }));
                        }
                    }
                    else
                    {
                        // --- MELEE ATTACK MODE ---
                        List<Tile> candidates = new List<Tile>();
                        List<Vector2Int> targetTiles = hitStack.GetOccupiedTiles();

                        List<Vector2Int> searchPositions = new List<Vector2Int>(_reachableTiles.Keys);
                        if (!searchPositions.Contains(activeStack.GridPosition))
                        {
                            searchPositions.Add(activeStack.GridPosition);
                        }

                        foreach (Vector2Int nPos in searchPositions)
                        {
                            Tile neighbor = _gridManager.GetTileAt(nPos);
                            if (neighbor == null) continue;

                            var occupant = _gridManager.GetVisibleCreatureAt(neighbor.GridPosition, activeStack.PlayerIndex);
                            if (occupant == null || occupant == activeStack)
                            {
                                bool isAdjacent = false;
                                foreach (Vector2Int selfTile in activeStack.GetOccupiedTiles())
                                {
                                    Vector2Int shiftedSelfTile = nPos + (selfTile - activeStack.GridPosition);
                                    foreach (Vector2Int tTile in targetTiles)
                                    {
                                        if (Mathf.Abs(shiftedSelfTile.x - tTile.x) <= 1 && Mathf.Abs(shiftedSelfTile.y - tTile.y) <= 1)
                                        {
                                            isAdjacent = true;
                                            break;
                                        }
                                    }
                                    if (isAdjacent) break;
                                }

                                if (isAdjacent)
                                {
                                    candidates.Add(neighbor);
                                }
                            }
                        }

                        Tile bestTile = null;
                        float maxSimilarity = -2f;

                        Vector3 enemyCenter = hitStack.transform.position;
                        Vector2 hitDirection = new Vector2(hit.point.x - enemyCenter.x, hit.point.z - enemyCenter.z);

                        if (hitDirection.sqrMagnitude > 0.001f)
                        {
                            hitDirection.Normalize();
                        }
                        else
                        {
                            hitDirection = (activeStack.PlayerIndex == 1) ? Vector2.right : Vector2.left;
                        }

                        foreach (Tile neighbor in candidates)
                        {
                            Vector3 neighborCenter = neighbor.transform.position;
                            Vector2 neighborDir = new Vector2(neighborCenter.x - enemyCenter.x, neighborCenter.z - enemyCenter.z).normalized;

                            float similarity = Vector2.Dot(hitDirection, neighborDir);
                            // Small stickiness bonus prevents approach tile & sword flickering on sector boundaries
                            if (hitStack == _lastMeleeTargetStack && neighbor == _lastMeleeApproachTile)
                            {
                                similarity += 0.10f;
                            }
                            if (similarity > maxSimilarity)
                            {
                                maxSimilarity = similarity;
                                bestTile = neighbor;
                            }
                        }

                        _lastMeleeTargetStack = hitStack;
                        _lastMeleeApproachTile = bestTile;

                        if (bestTile != null)
                        {
                            // Build attack-from footprint (1x1 or 2x2) so intermediate path steps skip it
                            HashSet<Vector2Int> attackFromFootprint = new HashSet<Vector2Int>();
                            int footprintSpan = activeStack.IsLarge ? 1 : 0;
                            for (int dx = 0; dx <= footprintSpan; dx++)
                            {
                                for (int dy = 0; dy <= footprintSpan; dy++)
                                {
                                    attackFromFootprint.Add(new Vector2Int(bestTile.GridPosition.x + dx, bestTile.GridPosition.y + dy));
                                }
                            }

                            if (_cursorManager != null)
                            {
                                _cursorManager.SetMeleeDirection(bestTile.transform.position, hitStack.transform.position, Camera.main);
                            }

                            // Calculate and display HoMM V Melee Hover Text + Bottom Combat Log Preview
                            List<Vector2Int> path = new List<Vector2Int>();
                            if (bestTile.GridPosition != activeStack.GridPosition)
                            {
                                path = _reachableTiles[bestTile.GridPosition];
                            }
                            int tilesWalked = 0;
                            for (int i = 1; i < path.Count; i++)
                            {
                                tilesWalked += Mathf.Abs(path[i].x - path[i - 1].x) + Mathf.Abs(path[i].y - path[i - 1].y);
                            }
                            string sideHits = ShowSideHits(activeStack, hitStack, true, bestTile.GridPosition, tilesWalked, path);
                            activeStack.GetDamageEstimation(hitStack, isMelee: true, out int minDmg, out int maxDmg, out int minKills, out int maxKills, bestTile.GridPosition, tilesWalked);
                            if (_uiManager != null)
                            {
                                bool fearGuaranteesNoRetal = activeStack.Data != null &&
                                    activeStack.Data.HasFearAttack &&
                                    !hitStack.IsImmuneToMindMagic &&
                                    activeStack.Data.GetFearAttackTriggerChance() >= 0.99f;
                                bool canRetaliate = !fearGuaranteesNoRetal && hitStack.CanRetaliateAgainst(activeStack, tilesWalked);
                                string killsStr = FormatRange(minKills, maxKills);
                                string effects = activeStack.DescribeAttackEffects(hitStack, true, tilesWalked) + sideHits;
                                string tooltip =
                                    $"Kills: <color=#FF4444>{killsStr}</color>\n" +
                                    $"Retaliation: {(canRetaliate ? "Yes" : "No")}" + effects;
                                _uiManager.ShowHoverTooltip(Mouse.current.position.ReadValue(), tooltip);

                                string retalNote = canRetaliate ? "Will retaliate" : "Will not retaliate";
                                _uiManager.SetCombatLogHoverPreview($"Attack. Damage: {minDmg}-{maxDmg} (Kills: {minKills}-{maxKills}). {retalNote}{effects.Replace("\n", " | ")}");
                            }

                            // Layer 3: Compact melee approach path markers (skipping final attack-from cells & start cell)
                            for (int pIdx = 1; pIdx < path.Count; pIdx++)
                            {
                                Vector2Int pos = path[pIdx];
                                for (int dx = 0; dx <= footprintSpan; dx++)
                                {
                                    for (int dy = 0; dy <= footprintSpan; dy++)
                                    {
                                        Vector2Int stepPos = new Vector2Int(pos.x + dx, pos.y + dy);
                                        if (attackFromFootprint.Contains(stepPos)) continue;
                                        Tile pTile = _gridManager.GetTileAt(stepPos);
                                        if (pTile != null)
                                        {
                                            pTile.SetFocusHighlight(MeleeApproachStepColor, isPathStep: true);
                                        }
                                    }
                                }
                            }

                            // Layer 3: Crisp attack-from stance footprint (1x1 or 2x2)
                            foreach (Vector2Int atkPos in attackFromFootprint)
                            {
                                Tile atkTile = _gridManager.GetTileAt(atkPos);
                                if (atkTile != null)
                                {
                                    atkTile.SetFocusHighlight(MeleeAttackFromColor, isPathStep: false);
                                }
                            }

                            // Layer 3: Crisp crimson target enemy footprint
                            foreach (Vector2Int pos in targetTiles)
                            {
                                Tile enemyTile = _gridManager.GetTileAt(pos);
                                if (enemyTile != null)
                                {
                                    enemyTile.SetFocusHighlight(AttackTargetColor, isPathStep: false);
                                }
                            }

                            if (Mouse.current.leftButton.wasPressedThisFrame)
                            {
                                IsBusy = true;
                                InvalidateSecondaryRangeCache();
                                ClearHighlights();
                                if (_cursorManager != null) _cursorManager.SetDefault();
                                if (_uiManager != null) _uiManager.HideHoverTooltip();

                                var net = Network.GameNetManager.Instance;
                                if (net != null && net.IsConnected)
                                {
                                    net.BroadcastBattleAction(new Network.NetBattleActionData
                                    {
                                        actionType = Network.NetBattleActionType.MeleeAttack,
                                        unitPos = activeStack.GridPosition,
                                        targetPos = hitStack.GridPosition,
                                        attackFromPos = bestTile.GridPosition,
                                        path = new List<Vector2Int>(path)
                                    });
                                }

                                activeStack.LastAction = CreatureStack.StackLastActionType.Attack;
                                if (path.Count > 0)
                                {
                                    StartCoroutine(activeStack.MoveAlongPathCoroutine(path, () =>
                                    {
                                        StartCoroutine(activeStack.MeleeAttackCoroutine(hitStack, () =>
                                        {
                                            EndTurn();
                                        }));
                                    }, hitStack));
                                }
                                else
                                {
                                    StartCoroutine(activeStack.MeleeAttackCoroutine(hitStack, () =>
                                    {
                                        EndTurn();
                                    }));
                                }
                            }
                        }
                        else
                        {
                            // Enemy is out of range for melee
                            if (_uiManager != null)
                            {
                                string tooltip = "<b>Melee Attack</b>\n<color=#ff4444>Out of Range</color>";
                                _uiManager.ShowHoverTooltip(Mouse.current.position.ReadValue(), tooltip);
                            }
                        }
                    }
                }
                // 2. Hovering a Reachable Tile (including tiles under our own 2x2 unit for 1-tile shifts)
                else if (hitTile != null)
                {
                    bool canMoveHere = false;
                    Vector2Int resolvedOrigin = hitTile.GridPosition;

                    if (activeStack.IsLarge)
                    {
                        TryResolveLargeFootprintOrigin(hitTile.GridPosition, Camera.main, null, out Vector2Int primaryOrigin);
                        if (primaryOrigin != activeStack.GridPosition)
                        {
                            canMoveHere = TryResolveLargeFootprintOrigin(
                                hitTile.GridPosition,
                                Camera.main,
                                origin => origin != activeStack.GridPosition
                                    && _reachableTiles.ContainsKey(origin)
                                    && _gridManager.LooksFree(origin, activeStack),
                                out resolvedOrigin);
                        }
                    }
                    else if (_reachableTiles.ContainsKey(hitTile.GridPosition) && hitTile.GridPosition != activeStack.GridPosition)
                    {
                        var occupant = _gridManager.GetVisibleCreatureAt(hitTile.GridPosition, activeStack.PlayerIndex);
                        if (occupant == null || occupant == activeStack)
                        {
                            canMoveHere = true;
                            resolvedOrigin = hitTile.GridPosition;
                        }
                    }

                    if (canMoveHere)
                    {
                        List<Vector2Int> path = _reachableTiles[resolvedOrigin];

                        HashSet<Vector2Int> destFootprint = new HashSet<Vector2Int>();
                        int footprintSpan = activeStack.IsLarge ? 1 : 0;
                        for (int dx = 0; dx <= footprintSpan; dx++)
                        {
                            for (int dy = 0; dy <= footprintSpan; dy++)
                            {
                                destFootprint.Add(new Vector2Int(resolvedOrigin.x + dx, resolvedOrigin.y + dy));
                            }
                        }

                        // Layer 3: Compact gold movement path step markers (skipping final destination tiles & start cell)
                        for (int pIdx = 1; pIdx < path.Count - 1; pIdx++)
                        {
                            Vector2Int pos = path[pIdx];
                            for (int dx = 0; dx <= footprintSpan; dx++)
                            {
                                for (int dy = 0; dy <= footprintSpan; dy++)
                                {
                                    Vector2Int stepPos = new Vector2Int(pos.x + dx, pos.y + dy);
                                    if (destFootprint.Contains(stepPos)) continue;
                                    Tile pTile = _gridManager.GetTileAt(stepPos);
                                    if (pTile != null)
                                    {
                                        pTile.SetFocusHighlight(MovePathStepColor, isPathStep: true);
                                    }
                                }
                            }
                        }

                        // Layer 3: Crisp gold/amber destination highlight (1x1 or full 2x2 Large footprint)
                        foreach (Vector2Int destPos in destFootprint)
                        {
                            Tile destTile = _gridManager.GetTileAt(destPos);
                            if (destTile != null)
                            {
                                destTile.SetFocusHighlight(MoveDestinationColor, isPathStep: false);
                            }
                        }

                        if (_cursorManager != null) _cursorManager.SetMove();

                        if (Mouse.current.leftButton.wasPressedThisFrame)
                        {
                            IsBusy = true;
                            InvalidateSecondaryRangeCache();
                            ClearHighlights();
                            if (_cursorManager != null) _cursorManager.SetDefault();

                            var net = Network.GameNetManager.Instance;
                            if (net != null && net.IsConnected)
                            {
                                net.BroadcastBattleAction(new Network.NetBattleActionData
                                {
                                    actionType = Network.NetBattleActionType.Move,
                                    unitPos = activeStack.GridPosition,
                                    targetPos = resolvedOrigin,
                                    path = new List<Vector2Int>(path)
                                });
                            }

                            activeStack.LastAction = CreatureStack.StackLastActionType.Move;
                            StartCoroutine(activeStack.MoveAlongPathCoroutine(path, () =>
                            {
                                EndTurn();
                            }));
                        }
                    }
                }
                // 3. Hovering an ALLIED non-active Stack -> Overlay its movement range on Layer 2
                else if (hitStack != null && hitStack.PlayerIndex == activeStack.PlayerIndex && hitStack != activeStack && !hitStack.IsDead && !hitStack.IsHero)
                {
                    secondaryTarget = hitStack;
                }
            }

            // Apply Layer 2 gold/amber range overlay (hovered board troop, hovered timeline card, or inspected modal troop)
            if (secondaryTarget != null)
            {
                HighlightUnitReachableRange(secondaryTarget);
            }
        }

        private void DrawReachableRange(bool hideForHover = false)
        {
            ClearHighlights();

            if (_turnManager == null || _turnManager.ActiveUnit == null || _gridManager == null) return;

            _hasActiveHighlights = true;
            ITimelineParticipant active = _turnManager.ActiveUnit;

            if (active is Heroes.Hero hero)
            {
                // Layer 1: Highlight all occupied tiles of active enemy stacks in soft crimson
                foreach (var stack in _turnManager.ActiveStacks)
                {
                    if (stack != null && !stack.IsDead && stack.PlayerIndex != hero.PlayerIndex && !stack.IsHiddenFrom(hero.PlayerIndex))
                    {
                        foreach (Vector2Int pos in stack.GetOccupiedTiles())
                        {
                            Tile tile = _gridManager.GetTileAt(pos);
                            if (tile != null)
                            {
                                tile.SetPrimaryRangeHighlight(HeroTurnEnemyColor);
                            }
                        }
                    }
                }
                return;
            }

            if (active is CreatureStack activeStack)
            {
                // Layer 1: Crisp HoMM V bright green movement range
                if (activeStack.IsLarge)
                {
                    HashSet<Vector2Int> reachableBodyTiles = new HashSet<Vector2Int>();
                    foreach (var pos in _reachableTiles.Keys)
                    {
                        reachableBodyTiles.Add(pos);
                        reachableBodyTiles.Add(new Vector2Int(pos.x + 1, pos.y));
                        reachableBodyTiles.Add(new Vector2Int(pos.x, pos.y + 1));
                        reachableBodyTiles.Add(new Vector2Int(pos.x + 1, pos.y + 1));
                    }
                    foreach (var pos in reachableBodyTiles)
                    {
                        Tile tile = _gridManager.GetTileAt(pos);
                        if (tile != null)
                        {
                            tile.SetPrimaryRangeHighlight(ActiveReachableColor);
                        }
                    }
                }
                else
                {
                    foreach (var pos in _reachableTiles.Keys)
                    {
                        Tile tile = _gridManager.GetTileAt(pos);
                        if (tile != null)
                        {
                            tile.SetPrimaryRangeHighlight(ActiveReachableColor);
                        }
                    }
                }

                // Layer 1: Brighter green on active stack's standing footprint
                foreach (var pos in activeStack.GetOccupiedTiles())
                {
                    Tile activeTile = _gridManager.GetTileAt(pos);
                    if (activeTile != null)
                    {
                        activeTile.SetPrimaryRangeHighlight(ActiveStandingColor);
                    }
                }
            }
        }

        private void HighlightUnitReachableRange(CreatureStack unit)
        {
            if (unit == null || unit.IsDead || unit.Data == null || unit.IsHiddenFromViewer || _gridManager == null) return;

            // Recompute secondary BFS only when the inspected/hovered troop or its state changes
            if (_cachedSecondaryUnit != unit || _cachedSecondaryPos != unit.GridPosition || _cachedSecondarySpeed != unit.Speed)
            {
                _cachedSecondaryTiles.Clear();
                var reachable = _gridManager.GetReachableTiles(unit.GridPosition, unit.Speed, unit.Data.IsFlying, unit.IsLarge);

                if (unit.IsLarge)
                {
                    foreach (var pos in reachable.Keys)
                    {
                        _cachedSecondaryTiles.Add(pos);
                        _cachedSecondaryTiles.Add(new Vector2Int(pos.x + 1, pos.y));
                        _cachedSecondaryTiles.Add(new Vector2Int(pos.x, pos.y + 1));
                        _cachedSecondaryTiles.Add(new Vector2Int(pos.x + 1, pos.y + 1));
                    }
                }
                else
                {
                    foreach (var pos in reachable.Keys)
                    {
                        _cachedSecondaryTiles.Add(pos);
                    }
                }

                _cachedSecondaryUnit = unit;
                _cachedSecondaryPos = unit.GridPosition;
                _cachedSecondarySpeed = unit.Speed;
            }

            // Layer 2: Concentric warm gold/amber overlay (preserves Layer 1 green underneath)
            _hasActiveHighlights = true;
            foreach (var pos in _cachedSecondaryTiles)
            {
                Tile tile = _gridManager.GetTileAt(pos);
                if (tile != null)
                {
                    tile.SetSecondaryRangeHighlight(SecondaryRangeColor);
                }
            }
        }

        private void EnsureCachedTiles()
        {
            if (_cachedTiles == null || _cachedTiles.Length == 0 || _cachedTiles[0] == null)
            {
                _cachedTiles = FindObjectsByType<Tile>(FindObjectsSortMode.None);
            }
        }

        private void ClearHighlights()
        {
            EnsureCachedTiles();
            for (int i = 0; i < _cachedTiles.Length; i++)
            {
                if (_cachedTiles[i] != null)
                {
                    _cachedTiles[i].ResetColor();
                }
            }
            _hasActiveHighlights = false;
        }

        private void ClearFocusHighlights()
        {
            EnsureCachedTiles();
            for (int i = 0; i < _cachedTiles.Length; i++)
            {
                if (_cachedTiles[i] != null)
                {
                    _cachedTiles[i].ClearFocusHighlight();
                }
            }
        }

        /// <summary>
        /// Marks every tile an attack may reach besides its target, and returns tooltip lines for the stacks it would hit.
        /// </summary>
        private string ShowSideHits(CreatureStack attacker, CreatureStack target, bool isMelee, Vector2Int attackFrom, int tilesWalked, List<Vector2Int> route)
        {
            var tiles = new HashSet<Vector2Int>();
            List<CreatureStack.SideHit> hits = attacker.PreviewSideHits(target, isMelee, attackFrom, tilesWalked, route, tiles);
            foreach (Vector2Int position in tiles) FocusTile(position, SplashTileColor);

            var notes = new System.Text.StringBuilder();
            bool hitsFriend = false;
            foreach (CreatureStack.SideHit hit in hits)
            {
                CreatureStack stack = hit.stack;
                bool isFriend = stack.PlayerIndex == attacker.PlayerIndex;
                hitsFriend |= isFriend && hit.maxDamage > 0;
                foreach (Vector2Int position in stack.GetOccupiedTiles()) FocusTile(position, isFriend ? SplashAllyColor : AttackTargetColor);

                string kills = FormatRange(stack.CalculateCasualties(stack, hit.minDamage), stack.CalculateCasualties(stack, hit.maxDamage));
                notes.Append($"\nAlso hits: {stack.Name}, kills {kills}");
                if (hit.chance < 1f) notes.Append($" ({hit.chance:P0})");
            }
            if (hitsFriend) notes.Append($"\n<color={UI.MedievalUITheme.HexCrimson}><b>Warning: Friendly Fire!</b></color>");
            return notes.ToString();
        }

        private void FocusTile(Vector2Int position, Color color)
        {
            Tile tile = _gridManager.GetTileAt(position);
            if (tile != null) tile.SetFocusHighlight(color, isPathStep: false);
        }

        private static string GetMissNote(CreatureTrait attacker, CreatureStack target)
        {
            return CombatRules.CanMiss(attacker, target.Traits) ? $"\nChance to miss: {CombatRules.IncorporealMissChance:P0}" : "";
        }

        private void EndTurn()
        {
            InvalidateSecondaryRangeCache();
            _lastActiveStack = null;
            _suppressAutoDrainOnBusyClear = true;
            try
            {
                IsBusy = false;
                if (_turnManager != null)
                {
                    _turnManager.ExecuteAction();
                }
            }
            finally
            {
                _suppressAutoDrainOnBusyClear = false;
            }

            DrainPendingRemoteActions();
        }

        private void DrainPendingRemoteActions()
        {
            if (_isBusy || _remoteActionQueue.PendingCount == 0)
            {
                return;
            }

            _remoteActionQueue.DrainReadyActions(
                ValidateRemoteActionState,
                ExecuteValidatedRemoteAction,
                LogRejectedRemoteAction);
        }
        public void StartSpellTargeting(Spells.Spell spell)
        {
            if (spell == null) return;
            _isAbilityTargetingMode = false;
            Spells.Spell canonical = Spells.SpellCatalog.Canonicalize(spell);
            _selectedSpell = canonical != null ? canonical : spell;
            _isSpellTargetingMode = true;
            ClearHighlights();
            if (_uiManager != null)
            {
                _uiManager.HideHoverTooltip();
                _uiManager.ShowSpellTargetingHint(_selectedSpell);
            }
            Debug.Log($"[Spell targeting] Entered spell targeting for: {_selectedSpell.SpellName}");
        }

        public void CancelSpellTargeting()
        {
            _selectedSpell = null;
            _isSpellTargetingMode = false;
            ClearHighlights();
            if (_cursorManager != null) _cursorManager.SetDefault();
            if (_uiManager != null)
            {
                _uiManager.HideHoverTooltip();
                _uiManager.HideSpellTargetingHint();
            }
            Debug.Log("[Spell targeting] Cancelled targeting.");
        }

        public void ExecuteRemoteBattleAction(Network.NetBattleActionData action)
        {
            var net = Network.GameNetManager.Instance;
            if (net == null || net.CurrentMode == Network.NetGameMode.Hotseat)
            {
                return;
            }

            _remoteActionQueue.ReceiveRemoteAction(
                action != null ? action.sequenceId : 0,
                action != null ? action.sourcePlayerIndex : 0,
                net.LocalPlayerIndex,
                action,
                ValidateRemoteActionState,
                ExecuteValidatedRemoteAction,
                LogRejectedRemoteAction);
        }

        private void LogRejectedRemoteAction(int sequenceId, Network.NetBattleActionData action, BattleActionRejectReason reason)
        {
            string actionLabel = action != null ? action.actionType.ToString() : "null";
            int sender = action != null ? action.sourcePlayerIndex : 0;
            Debug.LogWarning($"[BattleInteractionManager] Rejected remote BattleAction '{actionLabel}' (seq {sequenceId}, P{sender}): {reason}.");
        }

        private static Spells.Spell ResolveSpellByName(string spellName)
        {
            return Spells.SpellCatalog.ResolveByName(spellName);
        }

        private bool IsDestinationFootprintAvailable(CreatureStack movingStack, Vector2Int destination)
        {
            return _gridManager != null && movingStack != null && _gridManager.LooksFree(destination, movingStack);
        }

        private bool IsCombatFinished()
        {
            if (_turnManager == null) return false;
            if (_turnManager.ActiveUnit == null) return true;

            bool p1Alive = false;
            bool p2Alive = false;
            foreach (var stack in _turnManager.ActiveStacks)
            {
                if (stack == null || stack.IsDead) continue;
                if (stack.PlayerIndex == 1) p1Alive = true;
                else if (stack.PlayerIndex == 2) p2Alive = true;
            }

            return !p1Alive || !p2Alive;
        }

        private BattleActionRejectReason ValidateRemoteActionState(Network.NetBattleActionData action)
        {
            if (action == null) return BattleActionRejectReason.NullPayload;
            if (_turnManager == null) return BattleActionRejectReason.NotInCombatPhase;

            var setup = BattleSetupManager.Instance ?? FindFirstObjectByType<BattleSetupManager>();
            if (setup != null && setup.CurrentState != BattleSetupManager.SetupState.Combat)
            {
                return BattleActionRejectReason.NotInCombatPhase;
            }

            if (action.actionType == Network.NetBattleActionType.ReturnToWorld)
            {
                return IsCombatFinished()
                    ? BattleActionRejectReason.None
                    : BattleActionRejectReason.InvalidActionState;
            }

            ITimelineParticipant activeUnit = _turnManager.ActiveUnit;
            if (activeUnit == null || (activeUnit is MonoBehaviour mb && mb == null) || activeUnit.IsDead)
            {
                return BattleActionRejectReason.InvalidActor;
            }

            if (activeUnit.PlayerIndex != action.sourcePlayerIndex)
            {
                return BattleActionRejectReason.WrongTurn;
            }

            switch (action.actionType)
            {
                case Network.NetBattleActionType.Wait:
                case Network.NetBattleActionType.Defend:
                case Network.NetBattleActionType.Flee:
                    return BattleActionRejectReason.None;

                case Network.NetBattleActionType.Move:
                {
                    if (_gridManager == null) return BattleActionRejectReason.InvalidActionState;
                    if (!(activeUnit is CreatureStack moveStack) || moveStack.IsDead || moveStack.GridPosition != action.unitPos)
                    {
                        return BattleActionRejectReason.InvalidActor;
                    }
                    if (action.path == null || action.path.Count == 0)
                    {
                        return BattleActionRejectReason.InvalidActionState;
                    }
                    Vector2Int dest = action.path[action.path.Count - 1];
                    if (!IsDestinationFootprintAvailable(moveStack, dest))
                    {
                        return BattleActionRejectReason.InvalidTarget;
                    }
                    return BattleActionRejectReason.None;
                }

                case Network.NetBattleActionType.MeleeAttack:
                {
                    if (_gridManager == null) return BattleActionRejectReason.InvalidActionState;
                    if (!(activeUnit is CreatureStack attacker) || attacker.IsDead || attacker.GridPosition != action.unitPos)
                    {
                        return BattleActionRejectReason.InvalidActor;
                    }
                    CreatureStack target = _gridManager.GetVisibleCreatureAt(action.targetPos, action.sourcePlayerIndex);
                    if (target == null || target.IsDead || target.IsHero || target.PlayerIndex == attacker.PlayerIndex)
                    {
                        return BattleActionRejectReason.InvalidTarget;
                    }
                    if (action.path != null && action.path.Count > 0)
                    {
                        Vector2Int stepDest = action.path[action.path.Count - 1];
                        if (!IsDestinationFootprintAvailable(attacker, stepDest))
                        {
                            return BattleActionRejectReason.InvalidTarget;
                        }
                    }
                    return BattleActionRejectReason.None;
                }

                case Network.NetBattleActionType.RangedAttack:
                {
                    if (_gridManager == null) return BattleActionRejectReason.InvalidActionState;
                    if (!(activeUnit is CreatureStack attacker) || attacker.IsDead || attacker.GridPosition != action.unitPos)
                    {
                        return BattleActionRejectReason.InvalidActor;
                    }
                    if (!attacker.CanShoot())
                    {
                        return BattleActionRejectReason.InvalidActionState;
                    }
                    CreatureStack target = _gridManager.GetVisibleCreatureAt(action.targetPos, action.sourcePlayerIndex);
                    if (target == null || target.IsDead || target.IsHero || target.PlayerIndex == attacker.PlayerIndex)
                    {
                        return BattleActionRejectReason.InvalidTarget;
                    }
                    return BattleActionRejectReason.None;
                }

                case Network.NetBattleActionType.HeroAttack:
                {
                    if (_gridManager == null) return BattleActionRejectReason.InvalidActionState;
                    if (!(activeUnit is Heroes.Hero hero) || hero.IsDead || hero.PlayerIndex != action.sourcePlayerIndex)
                    {
                        return BattleActionRejectReason.InvalidActor;
                    }
                    CreatureStack target = _gridManager.GetVisibleCreatureAt(action.targetPos, action.sourcePlayerIndex);
                    if (target == null || target.IsDead || target.IsHero || target.PlayerIndex == hero.PlayerIndex)
                    {
                        return BattleActionRejectReason.InvalidTarget;
                    }
                    return BattleActionRejectReason.None;
                }

                case Network.NetBattleActionType.CastSpell:
                {
                    if (_gridManager == null) return BattleActionRejectReason.InvalidActionState;
                    Spells.Spell spell = ResolveSpellByName(action.spellName);
                    if (spell == null)
                    {
                        return BattleActionRejectReason.InvalidActionState;
                    }

                    int casterMana;
                    bool knowsSpell;
                    if (activeUnit is Heroes.Hero heroCaster)
                    {
                        if (heroCaster.IsDead) return BattleActionRejectReason.InvalidActor;
                        casterMana = heroCaster.CurrentMana;
                        knowsSpell = heroCaster.KnowsSpell(spell);
                    }
                    else if (activeUnit is CreatureStack stackCaster)
                    {
                        if (stackCaster.IsDead || stackCaster.GridPosition != action.unitPos)
                        {
                            return BattleActionRejectReason.InvalidActor;
                        }
                        casterMana = stackCaster.CurrentMana;
                        knowsSpell = stackCaster.KnowsSpell(spell);
                    }
                    else
                    {
                        return BattleActionRejectReason.InvalidActor;
                    }

                    if (!knowsSpell || casterMana < spell.GetManaCost(activeUnit))
                    {
                        return BattleActionRejectReason.InvalidActionState;
                    }

                    // Free-placement AoE spells can target any valid grid tile (occupied or empty)
                    if (spell.IsAreaOfEffect)
                    {
                        if (_gridManager.GetTileAt(action.targetPos) == null)
                        {
                            return BattleActionRejectReason.InvalidTarget;
                        }
                        return BattleActionRejectReason.None;
                    }

                    CreatureStack target = _gridManager.GetVisibleCreatureAt(action.targetPos, action.sourcePlayerIndex);
                    if (target == null || target.IsDead || target.IsHero)
                    {
                        return BattleActionRejectReason.InvalidTarget;
                    }

                    bool isBuff = (spell.Type == Spells.SpellType.Buff);
                    if (isBuff && target.PlayerIndex != activeUnit.PlayerIndex)
                    {
                        return BattleActionRejectReason.InvalidTarget;
                    }
                    if (!isBuff && target.PlayerIndex == activeUnit.PlayerIndex)
                    {
                        return BattleActionRejectReason.InvalidTarget;
                    }

                    return BattleActionRejectReason.None;
                }

                case Network.NetBattleActionType.UseAbility:
                {
                    if (!(activeUnit is CreatureStack user) || user.GridPosition != action.unitPos) return BattleActionRejectReason.InvalidActor;
                    return user.CanUseAbilityOn(FindAbilityTarget(user, action), action.attackFromPos)
                        ? BattleActionRejectReason.None
                        : BattleActionRejectReason.InvalidTarget;
                }

                default:
                    return BattleActionRejectReason.InvalidActionState;
            }
        }

        private void ExecuteValidatedRemoteAction(Network.NetBattleActionData action)
        {
            Debug.Log($"[BattleInteractionManager] Executing remote BattleAction: {action.actionType} (seq {action.sequenceId})");
            InvalidateSecondaryRangeCache();
            ClearHighlights();

            switch (action.actionType)
            {
                case Network.NetBattleActionType.Move:
                {
                    CreatureStack stack = _turnManager.ActiveUnit as CreatureStack;
                    IsBusy = true;
                    stack.LastAction = CreatureStack.StackLastActionType.Move;
                    StartCoroutine(stack.MoveAlongPathCoroutine(action.path, () =>
                    {
                        EndTurn();
                    }));
                    break;
                }

                case Network.NetBattleActionType.MeleeAttack:
                {
                    CreatureStack attacker = _turnManager.ActiveUnit as CreatureStack;
                    CreatureStack target = _gridManager.GetVisibleCreatureAt(action.targetPos, action.sourcePlayerIndex);
                    IsBusy = true;
                    attacker.LastAction = CreatureStack.StackLastActionType.Attack;
                    if (action.path != null && action.path.Count > 0)
                    {
                        StartCoroutine(attacker.MoveAlongPathCoroutine(action.path, () =>
                        {
                            StartCoroutine(attacker.MeleeAttackCoroutine(target, () =>
                            {
                                EndTurn();
                            }));
                        }, target));
                    }
                    else
                    {
                        StartCoroutine(attacker.MeleeAttackCoroutine(target, () =>
                        {
                            EndTurn();
                        }));
                    }
                    break;
                }

                case Network.NetBattleActionType.RangedAttack:
                {
                    CreatureStack attacker = _turnManager.ActiveUnit as CreatureStack;
                    CreatureStack target = _gridManager.GetVisibleCreatureAt(action.targetPos, action.sourcePlayerIndex);
                    IsBusy = true;
                    attacker.LastAction = CreatureStack.StackLastActionType.Attack;
                    StartCoroutine(attacker.RangedAttackCoroutine(target, () =>
                    {
                        EndTurn();
                    }));
                    break;
                }

                case Network.NetBattleActionType.HeroAttack:
                {
                    Heroes.Hero hero = _turnManager.ActiveUnit as Heroes.Hero;
                    CreatureStack target = _gridManager.GetVisibleCreatureAt(action.targetPos, action.sourcePlayerIndex);
                    IsBusy = true;
                    StartCoroutine(hero.DirectAttackCoroutine(target, () =>
                    {
                        EndTurn();
                    }));
                    break;
                }

                case Network.NetBattleActionType.CastSpell:
                {
                    Spells.Spell spell = ResolveSpellByName(action.spellName);
                    IsBusy = true;
                    if (spell != null && spell.IsAreaOfEffect)
                    {
                        if (_turnManager.ActiveUnit is Heroes.Hero hero)
                        {
                            StartCoroutine(hero.CastSpellAtTileCoroutine(spell, action.targetPos, () =>
                            {
                                EndTurn();
                            }));
                        }
                        else if (_turnManager.ActiveUnit is CreatureStack stack)
                        {
                            StartCoroutine(stack.CastSpellAtTileCoroutine(spell, action.targetPos, () =>
                            {
                                EndTurn();
                            }));
                        }
                    }
                    else
                    {
                        CreatureStack target = _gridManager.GetVisibleCreatureAt(action.targetPos, action.sourcePlayerIndex);
                        if (_turnManager.ActiveUnit is Heroes.Hero hero)
                        {
                            StartCoroutine(hero.CastSpellCoroutine(spell, target, () =>
                            {
                                EndTurn();
                            }));
                        }
                        else if (_turnManager.ActiveUnit is CreatureStack stack)
                        {
                            StartCoroutine(stack.CastSpellCoroutine(spell, target, () =>
                            {
                                EndTurn();
                            }));
                        }
                    }
                    break;
                }

                case Network.NetBattleActionType.Wait:
                {
                    _turnManager.ExecuteWait();
                    break;
                }

                case Network.NetBattleActionType.Defend:
                {
                    _turnManager.ExecuteDefend();
                    break;
                }

                case Network.NetBattleActionType.UseAbility:
                {
                    CreatureStack user = (CreatureStack)_turnManager.ActiveUnit;
                    IsBusy = true;
                    StartCoroutine(user.UseAbilityCoroutine(FindAbilityTarget(user, action), action.attackFromPos, EndTurn));
                    break;
                }

                case Network.NetBattleActionType.Flee:
                {
                    _turnManager.Flee(action.sourcePlayerIndex);
                    break;
                }

                case Network.NetBattleActionType.ReturnToWorld:
                {
                    _remoteActionQueue.ClearPendingQueue();
                    var net = Network.GameNetManager.Instance;
                    if (net != null) net.SetSuppressReturnToWorldBroadcast(true);
                    try
                    {
                        var ui = _uiManager ?? FindFirstObjectByType<UI.BattleUIManager>();
                        if (ui != null)
                        {
                            ui.ReturnToWorldMap();
                        }
                    }
                    finally
                    {
                        if (net != null) net.SetSuppressReturnToWorldBroadcast(false);
                    }
                    break;
                }
            }
        }
    }
}
