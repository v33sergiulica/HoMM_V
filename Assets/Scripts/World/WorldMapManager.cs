using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;
using HommClone.Towns;

namespace HommClone.World
{
    /// <summary>
    /// Coordinates World Map interactions (raycast path selection, hero movement requests),
    /// top-bar UI rendering (Resources, MP, Day/Week), and End Turn advancement.
    /// Uses Unity's New Input System package.
    /// </summary>
    public class WorldMapManager : MonoBehaviour
    {
        public static WorldMapManager Instance { get; private set; }

        private WorldGridManager _gridManager;
        private WorldHero _activeHero;
        private List<Vector2Int> _currentPath = new List<Vector2Int>();

        [Header("User UI References (Optional / Custom Canvas)")]
        [SerializeField] private Button endTurnButton;
        [SerializeField] private TextMeshProUGUI resourceText;
        [SerializeField] private TextMeshProUGUI heroInfoText;
        [SerializeField] private TextMeshProUGUI dateText;
        [SerializeField] private Image dayProgressImage; // Radial Filled Image for Day 1-7
        [SerializeField] private Image movementProgressImage; // Radial Filled Image for Hero MP
        [SerializeField] private Image heroHUDPortraitImage; // Bottom-Left Hero Portrait Image
        [SerializeField] private Button heroHUDButton; // Clickable Bottom-Left Hero Portrait Button
        [SerializeField] [Range(0f, 1f)] private float dayMinFill = 0.0f;
        [SerializeField] [Range(0f, 1f)] private float dayMaxFill = 1.0f;
        [SerializeField] private List<Image> daySegmentImages = new List<Image>(); // Optional 7 discrete segment images
        [SerializeField] private string battleSceneName = "SampleScene"; // Name of your Battle Scene in Unity
        [SerializeField] private bool autoCreateFallbackUI = false;

        public string BattleSceneName => battleSceneName;
        private GameObject _uiCanvas;

        // Cached UI state to avoid redundant per-frame UI/mine refreshes
        private GameObject _heroHudFrameObj;
        private Image _heroHudOuterFrameImg;
        private Outline _heroHudFrameOutline;
        private GameObject _portraitDockObj;
        private Image _heroMpBarFillImg;
        private Image _townHudPortraitImg;
        private Image _townHudOwnerPennantImg;
        private Image _townHudStatusBadgeImg;
        private Outline _townHudFrameOutline;
        private int _focusedTownCycleIndex = 0;
        private float _lastHeroSlotClickTime = -10f;
        private float _lastTownSlotClickTime = -10f;
        private bool _rmbStartedInWorld = false;
        private WorldCameraController _cachedCameraController;
        private int _lastUiPlayer = -1;
        private int _lastUiDay = -1;
        private int _lastUiGold = int.MinValue;
        private int _lastUiWood = int.MinValue;
        private int _lastUiOre = int.MinValue;
        private int _lastUiGems = int.MinValue;
        private float _lastUiHeroMp = -1f;

        // Frame-scoped generation-stamped flat lookup grids for O(1) encounter, solid-object, diagonal-blocker, & stop-tile checks
        private int[] _encounterStamp;
        private int[] _guardedZoneStamp;
        private int[] _diagonalBlockerStamp;
        private int[] _solidObjectStamp;
        private int[] _stopMovementStamp;
        private int _encounterStampCounter = 0;
        private int _stopStampCounter = 0;
        private int _stampGridWidth = 0;
        private int _stampGridHeight = 0;
        private int _encounterCacheFrame = -1;
        private int _encounterCachePlayer = -1;
        private int _encounterCacheRegistryVersion = -1;
        private int _stopCacheFrame = -1;
        private int _stopCachePlayer = -1;
        private int _stopCacheRegistryVersion = -1;
        private readonly List<PathTileState> _pathPreviewStates = new List<PathTileState>(64);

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
                Network.GameNetManager.Instance?.NotifyWorldSceneUnloaded(this);
                Instance = null;
            }
        }

        private void Start()
        {
            var audioManager = HommClone.Audio.AudioManager.GetOrCreateInstance();
            if (audioManager != null)
            {
                audioManager.PlayWorldMapMusic();
            }
            _gridManager = FindFirstObjectByType<WorldGridManager>();
            WorldEntityRegistry.GetOrCreateInstance();
            WorldPathPreviewVisual.GetOrCreate(transform);
            var mapGen = WorldMapGenerator.Instance ?? FindFirstObjectByType<WorldMapGenerator>();
            if (mapGen == null)
            {
                mapGen = gameObject.AddComponent<WorldMapGenerator>();
            }

            var manager = GameDataManager.GetOrCreateInstance();
            if (manager != null)
            {
                manager.InitializeStarterArmies();
                if (!manager.isReturningFromBattle && manager.activePlayerIndex <= 0)
                {
                    manager.activePlayerIndex = 1; // Start game on Player 1's turn if unassigned
                }
            }

            UI.ResourceBarUI.GetOrCreateInstance();
            UI.WorldInGameMenuUI.GetOrCreateInstance();
            UI.WorldMinimapUI.GetOrCreateInstance();

            if (endTurnButton != null)
            {
                endTurnButton.onClick.RemoveAllListeners();
                endTurnButton.onClick.AddListener(OnEndTurnClicked);
            }

            EnsureHeroHUDPortraitFrame();

            if (autoCreateFallbackUI)
            {
                CreateWorldUI();
            }

            UI.MultiplayerChatUI.GetOrCreateInstance();

            var net = Network.GameNetManager.GetOrCreateInstance();
            bool isMultiplayerClient = net != null && net.CurrentMode == Network.NetGameMode.Client;

            if (isMultiplayerClient && net.HasPendingHostStateSync)
            {
                // Apply buffered Host state immediately (builds Host map once without throwaway local generation)
                net.NotifyWorldSceneReady(this);
                CheckPostBattleCleanup();
                return;
            }

            if (isMultiplayerClient && !net.HasReceivedInitialHostSync)
            {
                // Defer map generation until Host's initial SyncGameState arrives
                Debug.Log("[WorldMapManager] Client awaiting initial Host SyncGameState; skipping throwaway local map generation.");
                net.NotifyWorldSceneReady(this);
                net.UpdateTurnWaitingScreen(announceIfMyTurn: false);
                return;
            }

            // Explicitly sequence map generation BEFORE entity/post-battle/camera/fog setup
            bool preserveState = (isMultiplayerClient && net.HasReceivedInitialHostSync) || (manager != null && manager.isReturningFromBattle);
            mapGen.InitializeWorldMap(preserveExistingState: preserveState);

            EnsurePlayerHeroesExist();
            EnsureTownsExist();
            CheckPostBattleCleanup();
            FocusCameraOnActiveHero();
            UpdateUI();
            var fog = WorldFogOfWarManager.GetOrCreateInstance();
            fog.RevealInitialVisionForAllPlayers();
            fog.RefreshFogOfWar();

            net.NotifyWorldSceneReady(this);
            net.UpdateTurnWaitingScreen();
        }

        private void EnsureTownsExist()
        {
            WorldTown[] towns = FindObjectsByType<WorldTown>(FindObjectsSortMode.None);
            if (towns != null && towns.Length >= 2) return;

            var manager = GameDataManager.GetOrCreateInstance();
            if (manager != null) manager.InitializeDefaultTowns();

            if (towns == null || towns.Length == 0)
            {
                // Spawn Town 1 (Haven) at (5, 5)
                GameObject t1Obj = new GameObject("WorldTown_Haven_P1");
                var t1 = t1Obj.AddComponent<WorldTown>();
                t1.SetPositionAndOwner(new Vector2Int(5, 5), 1, "town_p1", "Haven Citadel", Creatures.Faction.Haven);

                // Spawn Town 2 (Academy) at (15, 15)
                GameObject t2Obj = new GameObject("WorldTown_Academy_P2");
                var t2 = t2Obj.AddComponent<WorldTown>();
                t2.SetPositionAndOwner(new Vector2Int(15, 15), 2, "town_p2", "Academy Spire", Creatures.Faction.Academy);

                Debug.Log("[WorldMapManager] Auto-spawned WorldTown instances for Player 1 (5,5) and Player 2 (15,15)!");
            }
        }

        private void EnsurePlayerHeroesExist()
        {
            WorldHero[] heroes = FindObjectsByType<WorldHero>(FindObjectsSortMode.None);
            var manager = GameDataManager.GetOrCreateInstance();

            WorldHero p1Hero = System.Array.Find(heroes, h => h != null && (h.PlayerIndex == 1 || h.gameObject.name.Contains("P1") || h.gameObject.name.Contains("Player1") || h.gameObject.name.Contains("LordChristian")));
            WorldHero p2Hero = System.Array.Find(heroes, h => h != null && (h.PlayerIndex == 2 || h.gameObject.name.Contains("P2") || h.gameObject.name.Contains("Player2") || h.gameObject.name.Contains("Sandro")));

            // If Player 1 is dead, ensure hero is removed
            if (manager != null && manager.player1Hero != null && manager.player1Hero.isDead)
            {
                if (p1Hero != null) Destroy(p1Hero.gameObject);
            }
            else
            {
                Vector2Int p1TargetPos = (manager != null && manager.player1Hero != null && manager.player1Hero.worldPosition != Vector2Int.zero && manager.player1Hero.worldPosition != new Vector2Int(-1, -1))
                    ? manager.player1Hero.worldPosition
                    : (p1Hero != null ? p1Hero.GridPosition : new Vector2Int(2, 2));

                if (p1Hero != null)
                {
                    p1Hero.SetPlayerIndexAndPosition(1, p1TargetPos);
                }
                else
                {
                    GameObject obj = new GameObject("WorldHero_LordChristian");
                    p1Hero = obj.AddComponent<WorldHero>();
                    p1Hero.SetPlayerIndexAndPosition(1, p1TargetPos);
                }
                if (manager != null && manager.player1Hero != null) manager.player1Hero.worldPosition = p1Hero.GridPosition;
            }

            // If Player 2 is dead, ensure hero is removed
            if (manager != null && manager.player2Hero != null && manager.player2Hero.isDead)
            {
                if (p2Hero != null) Destroy(p2Hero.gameObject);
            }
            else
            {
                Vector2Int p2TargetPos = (manager != null && manager.player2Hero != null && manager.player2Hero.worldPosition != Vector2Int.zero && manager.player2Hero.worldPosition != new Vector2Int(-1, -1))
                    ? manager.player2Hero.worldPosition
                    : (p2Hero != null ? p2Hero.GridPosition : new Vector2Int(23, 23));

                if (p2Hero != null)
                {
                    p2Hero.SetPlayerIndexAndPosition(2, p2TargetPos);
                }
                else
                {
                    GameObject obj = new GameObject("WorldHero_Sandro");
                    p2Hero = obj.AddComponent<WorldHero>();
                    p2Hero.SetPlayerIndexAndPosition(2, p2TargetPos);
                }
                if (manager != null && manager.player2Hero != null) manager.player2Hero.worldPosition = p2Hero.GridPosition;
            }
        }

        private void CreateMine(ResourceType type, int income, Vector2Int pos)
        {
            GameObject obj = new GameObject($"Mine_{type}_{pos.x}_{pos.y}");
            var mine = obj.AddComponent<WorldMine>();
            mine.Initialize(type, income, pos, owner: 0);
        }

        private void CreatePickable(ResourceType type, int qty, Vector2Int pos)
        {
            GameObject obj = new GameObject($"Pickup_{type}_{pos.x}_{pos.y}");
            var p = obj.AddComponent<WorldResourcePickable>();
            p.Initialize(type, qty, pos);
        }

        private void CheckPostBattleCleanup()
        {
            var manager = GameDataManager.GetOrCreateInstance();
            if (manager != null && manager.isReturningFromBattle)
            {
                manager.isReturningFromBattle = false;
                bool isPvP = manager.isPvPBattle;
                manager.isPvPBattle = false;

                bool hasPendingSiege = manager.HasPendingSiege;
                string siegeTownId = manager.pendingSiegeTownId;
                Vector2Int siegeTownPos = manager.pendingSiegeTownPosition;
                int siegeAttacker = manager.pendingSiegeAttackerPlayerIndex > 0 ? manager.pendingSiegeAttackerPlayerIndex : manager.activePlayerIndex;
                // Always clear pending siege state on return (both win and loss/retreat)
                manager.ClearPendingSiege();

                bool awardBattleXp = false;

                if (!isPvP && manager.battleWon && hasPendingSiege)
                {
                    awardBattleXp = true;
                    ResolvePendingSiegeCapture(manager, siegeTownId, siegeTownPos, siegeAttacker);
                }
                else if (!isPvP && manager.battleWon && manager.pendingBattleMonsterPosition != new Vector2Int(-1, -1))
                {
                    awardBattleXp = true;
                    Vector2Int monsterPos = manager.pendingBattleMonsterPosition;
                    manager.MarkMonsterDefeated(monsterPos);

                    var reg = WorldEntityRegistry.GetOrCreateInstance();
                    reg.EnsureSceneSyncedOnce();

                    for (int i = reg.Monsters.Count - 1; i >= 0; i--)
                    {
                        var m = reg.Monsters[i];
                        if (m != null && m.GridPosition == monsterPos)
                        {
                            Debug.Log($"[WorldMapManager] Defeated monster stack at {m.GridPosition} removed from World Map; alcove access unlocked!");
                            m.gameObject.SetActive(false);
                            Destroy(m.gameObject);
                            break;
                        }
                    }

                    // Clean HoMM V alcove resolution: defeating a guard removes the monster stack and opens
                    // direct access to guarded mines, resource piles, chests, artifacts, shrines, and dwellings
                    // without blindly auto-vacuuming rewards through obstacle walls across a radius.
                    UI.ResourceBarUI.Instance?.InvalidateMineCache();
                }

                if (awardBattleXp)
                {
                    // Award Experience Points for winning the battle encounter to the active hero
                    int xpReward = 1200;
                    HeroData winnerHero = manager.GetActiveHero();
                    if (winnerHero != null && !winnerHero.isDead)
                    {
                        bool leveledUp = winnerHero.GainXP(xpReward, out LevelUpInfo lvlInfo);
                        Debug.Log($"[WorldMapManager] Hero {winnerHero.heroName} gained {xpReward} XP! Current XP: {winnerHero.currentXP}/{winnerHero.xpToNextLevel} (Level {winnerHero.level})");

                        UI.WorldNotificationUI.ShowNotification(
                            "VICTORY REWARD!",
                            $"<b>{winnerHero.heroName}</b> won the battle and gained <b>+{xpReward:N0} XP</b>!",
                            accentColor: new Color(0.4f, 0.85f, 1f)
                        );

                        if (leveledUp)
                        {
                            var levelUpUI = UI.HeroLevelUpUI.Instance;
                            if (levelUpUI == null)
                            {
                                GameObject uiObj = new GameObject("HeroLevelUpUI");
                                levelUpUI = uiObj.AddComponent<UI.HeroLevelUpUI>();
                            }
                            levelUpUI.ShowLevelUp(winnerHero, lvlInfo);
                        }
                    }
                }

                // Check Hero Casualties / Perma-death
                WorldHero[] allHeroes = FindObjectsByType<WorldHero>(FindObjectsSortMode.None);

                if (manager.player1Hero != null && (manager.player1Hero.isDead || manager.player1Hero.army == null || manager.player1Hero.army.Count == 0))
                {
                    manager.player1Hero.isDead = true;
                    var p1HeroObj = System.Array.Find(allHeroes, h => h != null && h.PlayerIndex == 1);
                    if (p1HeroObj != null)
                    {
                        Destroy(p1HeroObj.gameObject);
                    }
                    UI.WorldNotificationUI.ShowNotification(
                        "HERO DEFEATED!",
                        $"<b>{manager.player1Hero.heroName}</b> (Player 1) has perished in battle!",
                        accentColor: new Color(1f, 0.3f, 0.3f)
                    );
                }

                if (manager.player2Hero != null && (manager.player2Hero.isDead || manager.player2Hero.army == null || manager.player2Hero.army.Count == 0))
                {
                    manager.player2Hero.isDead = true;
                    var p2HeroObj = System.Array.Find(allHeroes, h => h != null && h.PlayerIndex == 2);
                    if (p2HeroObj != null)
                    {
                        Destroy(p2HeroObj.gameObject);
                    }
                    UI.WorldNotificationUI.ShowNotification(
                        "HERO DEFEATED!",
                        $"<b>{manager.player2Hero.heroName}</b> (Player 2) has perished in battle!",
                        accentColor: new Color(1f, 0.3f, 0.3f)
                    );
                }

                // Check overall match end state
                InvalidatePathQueryLookups();
                CheckMatchVictoryDefeatConditions();
            }
        }

        private void ResolvePendingSiegeCapture(GameDataManager manager, string townId, Vector2Int townPos, int attackerPlayerIndex)
        {
            if (manager == null) return;

            // Clear defeated garrison from persistent TownData
            TownData townData = manager.GetTownById(townId) ?? manager.GetTownAtPosition(townPos);
            if (townData != null)
            {
                townData.garrisonArmy = new List<ArmySlot>();
                for (int i = 0; i < 7; i++) townData.garrisonArmy.Add(new ArmySlot(null, 0));
            }

            WorldTown[] towns = FindObjectsByType<WorldTown>(FindObjectsSortMode.None);
            WorldTown targetTown = System.Array.Find(towns, t => t != null && ((!string.IsNullOrEmpty(townId) && t.TownId == townId) || t.GridPosition == townPos));
            if (targetTown != null)
            {
                targetTown.ClaimTown(attackerPlayerIndex);
                UI.WorldNotificationUI.ShowNotification(
                    "TOWN CAPTURED!",
                    $"<b>{targetTown.TownName}</b> was captured by Player {attackerPlayerIndex}!",
                    accentColor: new Color(1f, 0.82f, 0.2f)
                );
            }
            else if (townData != null)
            {
                townData.ownerPlayerIndex = attackerPlayerIndex;
                Debug.Log($"[WorldMapManager] Siege victory captured TownData '{townData.townName}' for Player {attackerPlayerIndex}.");
            }
        }

        public void CheckMatchVictoryDefeatConditions()
        {
            var manager = GameDataManager.GetOrCreateInstance();
            if (manager == null) return;

            var resultUI = UI.MatchResultUI.GetOrCreateInstance();
            if (resultUI != null && resultUI.IsShowing) return;

            WorldTown[] towns = FindObjectsByType<WorldTown>(FindObjectsSortMode.None);

            bool p1HasHero = (manager.player1Hero != null && !manager.player1Hero.isDead && manager.player1Hero.army != null && manager.player1Hero.army.Count > 0);
            int p1TownsCount = 0;
            if (towns != null)
            {
                foreach (var t in towns)
                {
                    if (t != null && t.OwnerPlayerIndex == 1) p1TownsCount++;
                }
            }
            bool p1Alive = p1HasHero || p1TownsCount > 0;

            bool p2HasHero = (manager.player2Hero != null && !manager.player2Hero.isDead && manager.player2Hero.army != null && manager.player2Hero.army.Count > 0);
            int p2TownsCount = 0;
            if (towns != null)
            {
                foreach (var t in towns)
                {
                    if (t != null && t.OwnerPlayerIndex == 2) p2TownsCount++;
                }
            }
            bool p2Alive = p2HasHero || p2TownsCount > 0;

            var net = Network.GameNetManager.Instance;
            int localPlayer = (net != null && net.IsConnected) ? net.LocalPlayerIndex : manager.activePlayerIndex;

            if (!p1Alive && p2Alive)
            {
                // Player 2 Won!
                string reason = "Player 1 has lost all heroes and castles. Player 2 claims total victory!";
                Debug.Log($"[WorldMapManager] Match Finished! Winner: Player 2. {reason}");

                if (net != null && net.IsConnected && net.CurrentMode == Network.NetGameMode.Host)
                {
                    net.BroadcastMatchFinished(2, reason);
                }

                bool isLocalWin = (localPlayer == 2);
                resultUI.ShowResult(isLocalWin, 2, reason);
            }
            else if (!p2Alive && p1Alive)
            {
                // Player 1 Won!
                string reason = "Player 2 has lost all heroes and castles. Player 1 claims total victory!";
                Debug.Log($"[WorldMapManager] Match Finished! Winner: Player 1. {reason}");

                if (net != null && net.IsConnected && net.CurrentMode == Network.NetGameMode.Host)
                {
                    net.BroadcastMatchFinished(1, reason);
                }

                bool isLocalWin = (localPlayer == 1);
                resultUI.ShowResult(isLocalWin, 1, reason);
            }
        }

        private Vector2Int _selectedTargetPos = new Vector2Int(-1, -1);
        private List<Vector2Int> _selectedPath = null;
        private Vector2Int _selectedStopPos = new Vector2Int(-1, -1);
        private bool _selectedHasInteraction = false;
        private Vector2Int _selectedInteractTile = new Vector2Int(-1, -1);
        private bool _selectedInteractIsCombat = false;

        private void ClearSelectedPathState()
        {
            ClearPathHighlight();
            _selectedTargetPos = new Vector2Int(-1, -1);
            _selectedPath = null;
            _selectedStopPos = new Vector2Int(-1, -1);
            _selectedHasInteraction = false;
            _selectedInteractTile = new Vector2Int(-1, -1);
            _selectedInteractIsCombat = false;
        }

        private void Update()
        {
            if (UI.MultiplayerChatUI.Instance != null && UI.MultiplayerChatUI.Instance.IsChatFocused)
            {
                return;
            }

            if (Keyboard.current != null)
            {
                if (Keyboard.current.f5Key.wasPressedThisFrame)
                {
                    bool saved = SaveSystem.SaveGame("QuickSave");
                    if (saved)
                    {
                        UI.WorldNotificationUI.ShowNotification("GAME SAVED", "<b>QuickSave</b> created successfully (F5)", accentColor: new Color(0.2f, 0.9f, 0.4f));
                    }
                    return;
                }
                else if (Keyboard.current.f9Key.wasPressedThisFrame)
                {
                    Network.GameNetManager.Instance?.SetModeHotseat();
                    UI.WorldNotificationUI.ShowNotification("LOADING...", "Loading <b>QuickSave</b> (F9)...", accentColor: new Color(0.2f, 0.7f, 1f));
                    SaveSystem.LoadGame("QuickSave");
                    return;
                }
            }

            if (_gridManager == null) _gridManager = FindFirstObjectByType<WorldGridManager>();
            _activeHero = GetActiveWorldHero();

            if ((_activeHero != null && _activeHero.IsMoving) || HasUiStateChanged())
            {
                UpdateUI();
            }

            var net = Network.GameNetManager.GetOrCreateInstance();
            bool isMyTurn = net == null || net.IsMyTurn();

            if (endTurnButton != null)
            {
                endTurnButton.interactable = isMyTurn && (_activeHero == null || !_activeHero.IsMoving);
            }

            // Block input if it is not the local player's turn in Multiplayer!
            if (!isMyTurn)
            {
                return;
            }

            if (Mouse.current == null || Camera.main == null) return;

            if (UI.MedievalUITheme.IsAnyModalOpen())
            {
                _rmbStartedInWorld = false;
                return;
            }

            bool isOverUi = UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();

            if (Mouse.current.rightButton.wasPressedThisFrame)
            {
                _rmbStartedInWorld = !isOverUi;
            }

            // Block 3D world raycasting if mouse is over UI elements!
            if (isOverUi)
            {
                if (Mouse.current.rightButton.wasReleasedThisFrame || !Mouse.current.rightButton.isPressed)
                {
                    _rmbStartedInWorld = false;
                }
                return;
            }

            Vector2 mousePos = Mouse.current.position.ReadValue();
            Ray ray = Camera.main.ScreenPointToRay(mousePos);

            // Right-Click on release (< 6 px drag threshold coordinated with WorldCameraController)
            if (Mouse.current.rightButton.wasReleasedThisFrame)
            {
                bool startedInWorld = _rmbStartedInWorld;
                _rmbStartedInWorld = false;

                if (_cachedCameraController == null) _cachedCameraController = FindFirstObjectByType<WorldCameraController>();
                bool wasCameraDrag = _cachedCameraController != null && _cachedCameraController.WasRightDragConsumedThisFrame;

                if (startedInWorld && !wasCameraDrag)
                {
                    HandleWorldRightClick(ray);
                }
            }

            if (_activeHero == null || _activeHero.IsMoving || _gridManager == null) return;

            // Left-Click for 2-Step Path Selection & Confirmation (HoMM Classic Style + Stop-In-Front Interaction)
            if (Mouse.current.leftButton.wasPressedThisFrame)
            {
                Vector2Int targetPos = new Vector2Int(-1, -1);
                Vector2Int clickedEntityPos = new Vector2Int(-1, -1);
                WorldTown clickedTownDirect = null;
                bool hasHit = false;

                if (Physics.Raycast(ray, out RaycastHit hit))
                {
                    hasHit = true;
                    Collider hitCol = hit.collider;

                    WorldMonsterStack targetMonster = hitCol.GetComponentInParent<WorldMonsterStack>();
                    if (targetMonster != null)
                    {
                        targetPos = targetMonster.GridPosition;
                        clickedEntityPos = targetMonster.GridPosition;
                    }
                    else
                    {
                        WorldHero targetHero = hitCol.GetComponentInParent<WorldHero>();
                        if (targetHero != null && targetHero != _activeHero)
                        {
                            targetPos = targetHero.GridPosition;
                            clickedEntityPos = targetHero.GridPosition;
                        }
                        else if (hitCol.GetComponentInParent<WorldTreasureChest>() is WorldTreasureChest targetChest)
                        {
                            targetPos = targetChest.GridPosition;
                            clickedEntityPos = targetChest.GridPosition;
                        }
                        else if (hitCol.GetComponentInParent<WorldArtifactPickable>() is WorldArtifactPickable targetArtifact)
                        {
                            targetPos = targetArtifact.GridPosition;
                            clickedEntityPos = targetArtifact.GridPosition;
                        }
                        else if (hitCol.GetComponentInParent<WorldResourcePickable>() is WorldResourcePickable targetPickable)
                        {
                            targetPos = targetPickable.GridPosition;
                            clickedEntityPos = targetPickable.GridPosition;
                        }
                        else if (hitCol.GetComponentInParent<WorldMine>() is WorldMine targetMine)
                        {
                            targetPos = targetMine.GridPosition;
                            clickedEntityPos = targetMine.GridPosition;
                        }
                        else if (hitCol.GetComponentInParent<WorldTown>() is WorldTown targetTown)
                        {
                            clickedTownDirect = targetTown;
                            targetPos = targetTown.GridPosition;
                            clickedEntityPos = targetTown.GridPosition;
                        }
                        else if (hitCol.GetComponentInParent<WorldAdventureDwelling>() is WorldAdventureDwelling targetDwelling)
                        {
                            targetPos = targetDwelling.GridPosition;
                            clickedEntityPos = targetDwelling.GridPosition;
                        }
                        else if (hitCol.GetComponentInParent<WorldSpellShrine>() is WorldSpellShrine targetShrine)
                        {
                            targetPos = targetShrine.GridPosition;
                            clickedEntityPos = targetShrine.GridPosition;
                        }
                        else if (hitCol.GetComponentInParent<WorldAdventureLandmark>() is WorldAdventureLandmark targetLandmark)
                        {
                            targetPos = targetLandmark.GridPosition;
                            clickedEntityPos = targetLandmark.GridPosition;
                        }
                        else if (hitCol.GetComponentInParent<WorldTile>() is WorldTile tile)
                        {
                            targetPos = tile.GridPosition;
                        }
                        else if (_gridManager != null)
                        {
                            Vector2Int hitGrid = _gridManager.WorldToGridPosition(hit.point);
                            if (_gridManager.IsValidGridPosition(hitGrid))
                            {
                                targetPos = hitGrid;
                            }
                        }
                    }
                }
                else if (TryPickGroundTile(ray, out Vector2Int groundTile))
                {
                    hasHit = true;
                    targetPos = groundTile;
                }

                if (hasHit)
                {
                    // Guard 2: Strictly block clicking/pathing into Unexplored Fog of War
                    bool townAllowedThroughFog = clickedTownDirect != null && IsTownExploredForClick(clickedTownDirect);
                    if (!townAllowedThroughFog &&
                        (IsTileBlockedByUnexploredFog(targetPos) ||
                        (clickedEntityPos != new Vector2Int(-1, -1) && IsTileBlockedByUnexploredFog(clickedEntityPos))))
                    {
                        return;
                    }

                    if (targetPos != new Vector2Int(-1, -1))
                    {
                        // Dismiss right-click inspection popups if active
                        var infoUI = UI.WorldObjectInfoUI.Instance;
                        if (infoUI != null && infoUI.IsShowing) infoUI.HideInfo();
                        var monUI = MonsterInspectionUI.Instance;
                        if (monUI != null && monUI.IsOpen) monUI.HideWindow();

                        if (TryResolveMovePathForHero(
                            _activeHero,
                            targetPos,
                            blockUnexploredFog: true,
                            out List<Vector2Int> resolvedPath,
                            out Vector2Int resolvedStopPos,
                            out bool resolvedHasInteraction,
                            out Vector2Int resolvedInteractTile,
                            out bool resolvedIsCombat,
                            clickedTownDirect))
                        {
                            bool isSameConfirm =
                                (_selectedHasInteraction && resolvedHasInteraction && resolvedInteractTile == _selectedInteractTile) ||
                                (!_selectedHasInteraction && !resolvedHasInteraction && _selectedPath != null && _selectedPath.Count > 1 && resolvedStopPos == _selectedStopPos);

                            // 2nd Click on SAME target -> CONFIRM & EXECUTE MOVEMENT / INTERACTION!
                            if (isSameConfirm)
                            {
                                List<Vector2Int> candidatePath = _selectedPath != null
                                    ? new List<Vector2Int>(_selectedPath)
                                    : new List<Vector2Int>(resolvedPath);
                                Vector2Int capturedStopPos = _selectedStopPos;
                                bool capturedHasInteraction = _selectedHasInteraction;
                                Vector2Int capturedInteractTile = _selectedInteractTile;

                                ClearSelectedPathState();

                                if (candidatePath.Count <= 1)
                                {
                                    // Hero is already standing on the stop-in-front tile -> interact immediately!
                                    if (capturedHasInteraction && _activeHero.GridPosition == capturedStopPos)
                                    {
                                        _activeHero.FaceTile(capturedInteractTile);
                                        TriggerInteractionAtTile(capturedInteractTile);
                                        InvalidatePathQueryLookups();
                                        UpdateUI();
                                    }
                                }
                                else
                                {
                                    List<Vector2Int> executablePath = BuildExecutableMovePath(_activeHero, candidatePath, out float plannedRemainingMp);
                                    if (executablePath.Count > 1)
                                    {
                                        Network.GameNetManager.GetOrCreateInstance().BroadcastHeroMove(_activeHero.PlayerIndex, executablePath, plannedRemainingMp);

                                        if (_cachedCameraController == null) _cachedCameraController = FindFirstObjectByType<WorldCameraController>();
                                        if (_cachedCameraController != null)
                                        {
                                            _cachedCameraController.FollowHeroSmooth(_activeHero.transform);
                                        }

                                        StartCoroutine(_activeHero.MoveAlongPathCoroutine(executablePath, () => {
                                            InvalidatePathQueryLookups();
                                            UpdateUI();
                                            if (capturedHasInteraction && _activeHero != null && !_activeHero.WasMovementInterrupted && _activeHero.GridPosition == capturedStopPos)
                                            {
                                                _activeHero.FaceTile(capturedInteractTile);
                                                TriggerInteractionAtTile(capturedInteractTile);
                                                InvalidatePathQueryLookups();
                                                UpdateUI();
                                            }
                                        }));
                                    }
                                }
                            }
                            // 1st Click on NEW target -> PROJECT PATH PREVIEW (stopping in front of objects)!
                            else
                            {
                                _selectedPath = resolvedPath;
                                _selectedTargetPos = targetPos;
                                _selectedStopPos = resolvedStopPos;
                                _selectedHasInteraction = resolvedHasInteraction;
                                _selectedInteractTile = resolvedInteractTile;
                                _selectedInteractIsCombat = resolvedIsCombat;

                                HighlightCurrentPath(
                                    _selectedPath,
                                    resolvedHasInteraction ? (Vector2Int?)resolvedInteractTile : null,
                                    resolvedIsCombat);
                            }
                        }
                        else
                        {
                            ClearSelectedPathState();
                        }
                    }
                    else
                    {
                        ClearSelectedPathState();

                        var infoUI = UI.WorldObjectInfoUI.Instance;
                        if (infoUI != null && infoUI.IsShowing) infoUI.HideInfo();
                        var monUI = MonsterInspectionUI.Instance;
                        if (monUI != null && monUI.IsOpen) monUI.HideWindow();
                    }
                }
            }
        }

        private bool TryPickGroundTile(Ray ray, out Vector2Int gridPos)
        {
            gridPos = new Vector2Int(-1, -1);
            if (_gridManager == null) return false;

            Plane groundPlane = new Plane(Vector3.up, new Vector3(0f, WorldTerrainVisuals.WalkableGroundY, 0f));
            if (groundPlane.Raycast(ray, out float enter) && enter > 0f)
            {
                Vector3 hitPoint = ray.GetPoint(enter);
                Vector2Int candidate = _gridManager.WorldToGridPosition(hitPoint);
                if (_gridManager.IsValidGridPosition(candidate))
                {
                    gridPos = candidate;
                    return true;
                }
            }
            return false;
        }

        private static bool IsTileBlockedByUnexploredFog(Vector2Int pos)
        {
            if (pos.x < 0 || pos.y < 0) return false;
            var fog = WorldFogOfWarManager.Instance;
            return fog != null && fog.EnableFogOfWar && fog.GetTileFogState(pos) == TileFogState.Unexplored;
        }

        private void HandleWorldRightClick(Ray ray)
        {
            WorldTown hitTown = null;
            WorldHero hero = null;
            WorldMonsterStack monster = null;
            WorldTile tile = null;
            Collider hitCollider = null;
            Vector2Int rGridPos = new Vector2Int(-1, -1);
            bool hasHit = false;

            if (Physics.Raycast(ray, out RaycastHit rHit))
            {
                hasHit = true;
                hitCollider = rHit.collider;
                hitTown = hitCollider.GetComponentInParent<WorldTown>();
                if (hitTown == null) hitCollider.TryGetComponent(out hitTown);
                hero = hitCollider.GetComponentInParent<WorldHero>();
                if (hero == null) hitCollider.TryGetComponent(out hero);
                monster = hitCollider.GetComponentInParent<WorldMonsterStack>();
                if (monster == null) hitCollider.TryGetComponent(out monster);
                tile = hitCollider.GetComponentInParent<WorldTile>();
                if (tile == null) hitCollider.TryGetComponent(out tile);

                rGridPos = hitTown != null ? hitTown.GridPosition
                    : (hero != null ? hero.GridPosition
                    : (monster != null ? monster.GridPosition
                    : (tile != null ? tile.GridPosition
                    : (_gridManager != null ? _gridManager.WorldToGridPosition(rHit.point) : new Vector2Int(-1, -1)))));
            }
            else if (TryPickGroundTile(ray, out Vector2Int groundPos))
            {
                hasHit = true;
                rGridPos = groundPos;
            }

            if (hasHit)
            {
                int localPlayer = GetLocalOrActivePlayerIndex();
                var reg = WorldEntityRegistry.GetOrCreateInstance();
                reg.EnsureSceneSyncedOnce();

                if (hitTown == null && hero == null && monster == null && rGridPos.x >= 0)
                {
                    hitTown = reg.FindTownOccupyingTile(rGridPos);
                }

                // Never reveal/inspect hidden entities or tiles inside Unexplored Fog of War
                bool townVisibleThroughFog = hitTown != null && (hitTown.OwnerPlayerIndex == localPlayer || IsTownExploredForClick(hitTown));
                if (!townVisibleThroughFog && IsTileBlockedByUnexploredFog(rGridPos))
                {
                    if (_activeHero != null && _activeHero.IsMoving) _activeHero.StopMovement();
                    ClearSelectedPathState();
                    return;
                }

                // 1. Direct right-click on a friendly 3D WorldTown (or any of its 9 footprint tiles) -> enter TownScreenUI immediately!
                if (hitTown != null && hitTown.OwnerPlayerIndex == localPlayer)
                {
                    var gdm = GameDataManager.GetOrCreateInstance();
                    TownData townData = gdm != null
                        ? (gdm.GetTownById(hitTown.TownId) ?? gdm.GetTownAtPosition(hitTown.GridPosition))
                        : null;
                    if (townData != null)
                    {
                        OpenFriendlyTownScreen(townData, hitTown);
                        return;
                    }
                }

                // 2. Right-click Hero -> open/toggle Hero Character Sheet
                if (hero == null && rGridPos.x >= 0)
                {
                    for (int i = 0; i < reg.Heroes.Count; i++)
                    {
                        var h = reg.Heroes[i];
                        if (h != null && h.GridPosition == rGridPos)
                        {
                            hero = h;
                            break;
                        }
                    }
                }

                if (hero != null)
                {
                    var sheet = HeroCharacterSheetUI.GetOrCreateInstance();
                    if (sheet != null) sheet.ToggleWindow(hero.Data);
                    return;
                }

                // 3. Right-click Monster Stack -> open Monster Inspection
                if (monster != null)
                {
                    var inspection = MonsterInspectionUI.GetOrCreateInstance();
                    if (inspection != null) inspection.ShowWindow(monster);
                    return;
                }

                // 4. Cancel active hero movement / selected path if any
                bool hadActivePathOrMove = (_activeHero != null && _activeHero.IsMoving) || (_selectedPath != null && _selectedPath.Count > 0) || _selectedHasInteraction;
                if (_activeHero != null && _activeHero.IsMoving)
                {
                    _activeHero.StopMovement();
                }

                ClearSelectedPathState();

                if (!hadActivePathOrMove)
                {
                    var infoUI = UI.WorldObjectInfoUI.GetOrCreateInstance();
                    if (infoUI != null)
                    {
                        if (hitTown != null)
                        {
                            var cardData = WorldObjectInfo.GetObjectCardData(hitTown.gameObject);
                            infoUI.ShowCard(cardData);
                        }
                        else if (hitCollider != null && tile == null)
                        {
                            var cardData = WorldObjectInfo.GetObjectCardData(hitCollider.gameObject);
                            infoUI.ShowCard(cardData);
                        }
                        else if (infoUI.IsShowing)
                        {
                            infoUI.HideInfo();
                        }
                    }
                }
                return;
            }

            // Clicked empty void -> interrupt movement & clear path
            if (_activeHero != null && _activeHero.IsMoving)
            {
                _activeHero.StopMovement();
            }

            ClearSelectedPathState();
        }

        private int GetLocalOrActivePlayerIndex()
        {
            var net = Network.GameNetManager.Instance;
            if (net != null && (net.IsConnected || net.CurrentMode == Network.NetGameMode.Client))
            {
                return net.LocalPlayerIndex > 0 ? net.LocalPlayerIndex : 1;
            }
            var manager = GameDataManager.GetOrCreateInstance();
            return (manager != null && manager.activePlayerIndex > 0) ? manager.activePlayerIndex : 1;
        }

        /// <summary>
        /// Opens TownScreenUI for a friendly town, stopping hero walking audio cleanly and passing
        /// any friendly WorldHero standing at the town's position or entrance as visitingHero.
        /// </summary>
        private void OpenFriendlyTownScreen(TownData townData, WorldTown worldTown = null)
        {
            if (townData == null) return;

            // Stop active hero movement and walking audio cleanly
            if (_activeHero != null && _activeHero.IsMoving)
            {
                _activeHero.StopMovement();
            }
            if (HommClone.Audio.AudioManager.Instance != null)
            {
                HommClone.Audio.AudioManager.Instance.StopMoveSound();
            }

            HeroData visitingHero = null;
            Vector2Int entrancePos = worldTown != null
                ? worldTown.GetBestApproachPosition(_gridManager)
                : new Vector2Int(townData.gridPosition.x, Mathf.Max(0, townData.gridPosition.y - 2));

            WorldHero[] allHeroes = FindObjectsByType<WorldHero>(FindObjectsSortMode.None);
            foreach (var h in allHeroes)
            {
                if (h == null) continue;
                h.StopWalkingAudio();
                bool atTown = h.GridPosition == townData.gridPosition
                    || h.GridPosition == entrancePos
                    || (worldTown != null && (h.GridPosition == worldTown.EntrancePosition || worldTown.ContainsFootprintTile(h.GridPosition)));
                if (h.PlayerIndex == townData.ownerPlayerIndex && atTown)
                {
                    visitingHero = h.Data;
                }
            }

            ClearSelectedPathState();

            var townScreen = Towns.UI.TownScreenUI.GetOrCreateInstance();
            if (townScreen != null)
            {
                townScreen.OpenTownScreen(townData, visitingHero);
            }
        }

        private List<Vector2Int> BuildExecutableMovePath(WorldHero hero, List<Vector2Int> candidatePath, out float finalRemainingMp)
        {
            var executable = new List<Vector2Int>();
            finalRemainingMp = 0f;
            if (hero == null || _gridManager == null || candidatePath == null || candidatePath.Count == 0)
            {
                return executable;
            }

            HeroData data = hero.Data;
            float remainingMp = data != null ? data.currentMovementPoints : 0f;
            Vector2Int prevNode = hero.GridPosition;
            executable.Add(prevNode);

            int startIndex = (candidatePath[0] == prevNode) ? 1 : 0;
            for (int i = startIndex; i < candidatePath.Count; i++)
            {
                Vector2Int node = candidatePath[i];
                if (!_gridManager.IsValidGridPosition(node) || !_gridManager.IsPassable(node) || IsSolidObjectTile(node)) break;

                bool isDiag = WorldGridManager.IsStepDiagonal(prevNode, node);
                float mpCost = WorldGridManager.GetStepMovementCost(data, _gridManager.GetTileType(node), isDiag);
                if (remainingMp + 0.0001f < mpCost) break;

                remainingMp = Mathf.Max(0f, remainingMp - mpCost);
                executable.Add(node);
                prevNode = node;

                if (WillTileStopMovement(node))
                {
                    break;
                }
            }

            finalRemainingMp = remainingMp;
            return executable;
        }

        public void InvalidatePathQueryLookups()
        {
            _encounterCacheFrame = -1;
            _stopCacheFrame = -1;
        }

        private void EnsureStampBuffers(int width, int height)
        {
            int totalTiles = width * height;
            if (totalTiles <= 0) return;

            if (_encounterStamp == null || _encounterStamp.Length != totalTiles ||
                _diagonalBlockerStamp == null || _diagonalBlockerStamp.Length != totalTiles ||
                _solidObjectStamp == null || _solidObjectStamp.Length != totalTiles ||
                _stampGridWidth != width || _stampGridHeight != height)
            {
                _encounterStamp = new int[totalTiles];
                _guardedZoneStamp = new int[totalTiles];
                _diagonalBlockerStamp = new int[totalTiles];
                _solidObjectStamp = new int[totalTiles];
                _stopMovementStamp = new int[totalTiles];
                _encounterStampCounter = 0;
                _stopStampCounter = 0;
                _stampGridWidth = width;
                _stampGridHeight = height;
                _encounterCacheFrame = -1;
                _stopCacheFrame = -1;
            }
        }

        /// <summary>
        /// Refreshes the frame-scoped generation-stamped encounter, solid-object, and diagonal-blocker grids once per frame
        /// (or after invalidation), enabling O(1) zero-allocation lookups inside WorldGridManager.FindPath
        /// and HighlightCurrentPath using WorldEntityRegistry.
        /// </summary>
        public bool PrepareEncounterLookup(int width, int height)
        {
            if (width <= 0 || height <= 0) return false;
            EnsureStampBuffers(width, height);

            var manager = GameDataManager.Instance;
            if (manager == null) manager = GameDataManager.GetOrCreateInstance();
            int activePlayer = manager != null ? manager.activePlayerIndex : -1;
            int frame = Time.frameCount;

            var reg = WorldEntityRegistry.GetOrCreateInstance();
            reg.EnsureSceneSyncedOnce();
            int regVersion = reg.Version;

            if (_encounterCacheFrame == frame && _encounterCachePlayer == activePlayer &&
                _encounterCacheRegistryVersion == regVersion &&
                _stampGridWidth == width && _stampGridHeight == height)
            {
                return true;
            }

            if (_encounterStampCounter == int.MaxValue)
            {
                System.Array.Clear(_encounterStamp, 0, _encounterStamp.Length);
                System.Array.Clear(_guardedZoneStamp, 0, _guardedZoneStamp.Length);
                System.Array.Clear(_diagonalBlockerStamp, 0, _diagonalBlockerStamp.Length);
                System.Array.Clear(_solidObjectStamp, 0, _solidObjectStamp.Length);
                _encounterStampCounter = 1;
            }
            else
            {
                _encounterStampCounter++;
            }

            int stamp = _encounterStampCounter;

            // 0. Direct Enemy Hero tile (solid + encounter)
            if (manager != null)
            {
                var heroes = reg.Heroes;
                for (int i = 0; i < heroes.Count; i++)
                {
                    WorldHero h = heroes[i];
                    if (h != null && h.gameObject.activeInHierarchy && h.PlayerIndex != activePlayer)
                    {
                        Vector2Int hp = h.GridPosition;
                        if (hp.x >= 0 && hp.x < width && hp.y >= 0 && hp.y < height)
                        {
                            int idx = hp.y * width + hp.x;
                            _encounterStamp[idx] = stamp;
                            _diagonalBlockerStamp[idx] = stamp;
                            _solidObjectStamp[idx] = stamp;
                        }
                    }
                }
            }

            // 1. Direct monster stack tile + 8-neighbor guarded adjacency zone (solid + encounter)
            var monsters = reg.Monsters;
            for (int i = 0; i < monsters.Count; i++)
            {
                WorldMonsterStack m = monsters[i];
                if (m == null || !m.gameObject.activeInHierarchy || m.Count <= 0) continue;

                Vector2Int mp = m.GridPosition;
                if (mp.x >= 0 && mp.x < width && mp.y >= 0 && mp.y < height)
                {
                    int idx = mp.y * width + mp.x;
                    _encounterStamp[idx] = stamp;
                    _diagonalBlockerStamp[idx] = stamp;
                    _solidObjectStamp[idx] = stamp;
                }

                int minX = Mathf.Max(0, mp.x - 1);
                int maxX = Mathf.Min(width - 1, mp.x + 1);
                int minY = Mathf.Max(0, mp.y - 1);
                int maxY = Mathf.Min(height - 1, mp.y + 1);
                for (int gy = minY; gy <= maxY; gy++)
                {
                    int rowOffset = gy * width;
                    for (int gx = minX; gx <= maxX; gx++)
                    {
                        _guardedZoneStamp[rowOffset + gx] = stamp;
                    }
                }
            }

            // 2. Pickable resources (solid + diagonal blocker + guarded encounter)
            var pickables = reg.Pickables;
            for (int i = 0; i < pickables.Count; i++)
            {
                WorldResourcePickable p = pickables[i];
                if (p == null || !p.gameObject.activeInHierarchy) continue;
                Vector2Int pp = p.GridPosition;
                if (pp.x >= 0 && pp.x < width && pp.y >= 0 && pp.y < height)
                {
                    int idx = pp.y * width + pp.x;
                    _diagonalBlockerStamp[idx] = stamp;
                    _solidObjectStamp[idx] = stamp;
                    if (_guardedZoneStamp[idx] == stamp) _encounterStamp[idx] = stamp;
                }
            }

            // 3. Mines / factories (solid + diagonal blocker + guarded encounter)
            var mines = reg.Mines;
            for (int i = 0; i < mines.Count; i++)
            {
                WorldMine mine = mines[i];
                if (mine == null || !mine.gameObject.activeInHierarchy) continue;
                Vector2Int mp = mine.GridPosition;
                if (mp.x >= 0 && mp.x < width && mp.y >= 0 && mp.y < height)
                {
                    int idx = mp.y * width + mp.x;
                    _diagonalBlockerStamp[idx] = stamp;
                    _solidObjectStamp[idx] = stamp;
                    if (_guardedZoneStamp[idx] == stamp) _encounterStamp[idx] = stamp;
                }
            }

            // 4. Treasure chests (solid + diagonal blocker + guarded encounter)
            var chests = reg.Chests;
            for (int i = 0; i < chests.Count; i++)
            {
                WorldTreasureChest chest = chests[i];
                if (chest == null || !chest.gameObject.activeInHierarchy) continue;
                Vector2Int cp = chest.GridPosition;
                if (cp.x >= 0 && cp.x < width && cp.y >= 0 && cp.y < height)
                {
                    int idx = cp.y * width + cp.x;
                    _diagonalBlockerStamp[idx] = stamp;
                    _solidObjectStamp[idx] = stamp;
                    if (_guardedZoneStamp[idx] == stamp) _encounterStamp[idx] = stamp;
                }
            }

            // 4b. Artifact pedestals (solid + diagonal blocker + guarded encounter)
            var artifacts = reg.Artifacts;
            for (int i = 0; i < artifacts.Count; i++)
            {
                WorldArtifactPickable art = artifacts[i];
                if (art == null || !art.gameObject.activeInHierarchy) continue;
                Vector2Int ap = art.GridPosition;
                if (ap.x >= 0 && ap.x < width && ap.y >= 0 && ap.y < height)
                {
                    int idx = ap.y * width + ap.x;
                    _diagonalBlockerStamp[idx] = stamp;
                    _solidObjectStamp[idx] = stamp;
                    if (_guardedZoneStamp[idx] == stamp) _encounterStamp[idx] = stamp;
                }
            }

            // 5. Spell Shrines (solid + diagonal blocker + guarded encounter)
            var shrines = reg.Shrines;
            for (int i = 0; i < shrines.Count; i++)
            {
                WorldSpellShrine shrine = shrines[i];
                if (shrine == null || !shrine.gameObject.activeInHierarchy) continue;
                Vector2Int sp = shrine.GridPosition;
                if (sp.x >= 0 && sp.x < width && sp.y >= 0 && sp.y < height)
                {
                    int idx = sp.y * width + sp.x;
                    _diagonalBlockerStamp[idx] = stamp;
                    _solidObjectStamp[idx] = stamp;
                    if (_guardedZoneStamp[idx] == stamp) _encounterStamp[idx] = stamp;
                }
            }

            // 5b. Adventure Landmarks (solid + diagonal blocker + guarded encounter)
            var landmarks = reg.Landmarks;
            for (int i = 0; i < landmarks.Count; i++)
            {
                WorldAdventureLandmark lm = landmarks[i];
                if (lm == null || !lm.gameObject.activeInHierarchy) continue;
                Vector2Int lp = lm.GridPosition;
                if (lp.x >= 0 && lp.x < width && lp.y >= 0 && lp.y < height)
                {
                    int idx = lp.y * width + lp.x;
                    _diagonalBlockerStamp[idx] = stamp;
                    _solidObjectStamp[idx] = stamp;
                    if (_guardedZoneStamp[idx] == stamp) _encounterStamp[idx] = stamp;
                }
            }

            // 6. Adventure Dwellings (solid + diagonal blocker + guarded encounter)
            var dwellings = reg.Dwellings;
            for (int i = 0; i < dwellings.Count; i++)
            {
                WorldAdventureDwelling dw = dwellings[i];
                if (dw == null || !dw.gameObject.activeInHierarchy) continue;
                Vector2Int dp = dw.GridPosition;
                if (dp.x >= 0 && dp.x < width && dp.y >= 0 && dp.y < height)
                {
                    int idx = dp.y * width + dp.x;
                    _diagonalBlockerStamp[idx] = stamp;
                    _solidObjectStamp[idx] = stamp;
                    if (_guardedZoneStamp[idx] == stamp) _encounterStamp[idx] = stamp;
                }
            }

            // 7. Towns (solid 3x3 citadel body [cx-1..cx+1, cy-1..cy+1]; EntrancePosition at (cx, cy-2) stays walkable)
            var towns = reg.Towns;
            for (int i = 0; i < towns.Count; i++)
            {
                WorldTown town = towns[i];
                if (town == null || !town.gameObject.activeInHierarchy) continue;
                Vector2Int tp = town.GridPosition;
                for (int dy = -1; dy <= 1; dy++)
                {
                    int ty = tp.y + dy;
                    if (ty < 0 || ty >= height) continue;
                    int rowOffset = ty * width;
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int tx = tp.x + dx;
                        if (tx < 0 || tx >= width) continue;
                        int idx = rowOffset + tx;
                        _diagonalBlockerStamp[idx] = stamp;
                        _solidObjectStamp[idx] = stamp;
                    }
                }
            }

            _encounterCacheFrame = frame;
            _encounterCachePlayer = activePlayer;
            _encounterCacheRegistryVersion = regVersion;
            return true;
        }

        public bool IsEncounterTileFast(int flatIndex)
        {
            return _encounterStamp != null &&
                   (uint)flatIndex < (uint)_encounterStamp.Length &&
                   _encounterStamp[flatIndex] == _encounterStampCounter;
        }

        public bool IsDiagonalBlockerFast(int flatIndex)
        {
            return _diagonalBlockerStamp != null &&
                   (uint)flatIndex < (uint)_diagonalBlockerStamp.Length &&
                   _diagonalBlockerStamp[flatIndex] == _encounterStampCounter;
        }

        public bool IsSolidObjectTileFast(int flatIndex)
        {
            return _solidObjectStamp != null &&
                   (uint)flatIndex < (uint)_solidObjectStamp.Length &&
                   _solidObjectStamp[flatIndex] == _encounterStampCounter;
        }

        public bool IsSolidObjectTile(Vector2Int pos)
        {
            if (_gridManager == null) _gridManager = FindFirstObjectByType<WorldGridManager>();
            if (_gridManager == null || !_gridManager.IsValidGridPosition(pos)) return false;
            if (!PrepareEncounterLookup(_gridManager.Width, _gridManager.Height)) return false;
            return IsSolidObjectTileFast(pos.y * _gridManager.Width + pos.x);
        }

        private static bool IsTownExploredForClick(WorldTown town)
        {
            if (town == null) return false;
            var fog = WorldFogOfWarManager.Instance;
            if (fog == null || !fog.EnableFogOfWar) return true;
            Vector2Int c = town.GridPosition;
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (fog.GetTileFogState(new Vector2Int(c.x + dx, c.y + dy)) != TileFogState.Unexplored)
                    {
                        return true;
                    }
                }
            }
            return fog.GetTileFogState(town.EntrancePosition) != TileFogState.Unexplored;
        }

        /// <summary>
        /// Resolves a clicked target tile (ground, 3x3 town, or 1x1 world object) into a valid walkable
        /// stop-in-front path so heroes never walk onto or pass through world objects.
        /// </summary>
        public bool TryResolveMovePathForHero(
            WorldHero hero,
            Vector2Int clickedTile,
            bool blockUnexploredFog,
            out List<Vector2Int> path,
            out Vector2Int stopPos,
            out bool hasInteraction,
            out Vector2Int interactTile,
            out bool interactIsCombat,
            WorldTown directTown = null)
        {
            path = null;
            stopPos = new Vector2Int(-1, -1);
            hasInteraction = false;
            interactTile = new Vector2Int(-1, -1);
            interactIsCombat = false;

            if (hero == null) return false;
            if (_gridManager == null) _gridManager = FindFirstObjectByType<WorldGridManager>();
            if (_gridManager == null || !_gridManager.IsValidGridPosition(clickedTile)) return false;

            PrepareEncounterLookup(_gridManager.Width, _gridManager.Height);
            var reg = WorldEntityRegistry.GetOrCreateInstance();
            reg.EnsureSceneSyncedOnce();

            int activePlayer = hero.PlayerIndex;

            // 1. Check 3x3 WorldTown (direct collider click, any of the 9 footprint tiles, or front gate entrance tile)
            WorldTown targetTown = directTown;
            if (targetTown == null) targetTown = reg.FindTownOccupyingTile(clickedTile);
            if (targetTown == null) targetTown = reg.FindTownByEntrance(clickedTile);

            if (targetTown != null)
            {
                Vector2Int approach = targetTown.GetBestApproachPosition(_gridManager);

                // If an enemy hero or live monster sits directly on the gate approach tile, engage that blocker first
                if (IsHostileOccupantAt(reg, approach, activePlayer))
                {
                    interactTile = approach;
                    interactIsCombat = true;
                    hasInteraction = true;
                    return TryFindBestAdjacentPath(hero.GridPosition, approach, blockUnexploredFog, out stopPos, out path);
                }

                interactTile = targetTown.GridPosition;
                interactIsCombat = IsTownHostileOrGarrisoned(targetTown, activePlayer);
                hasInteraction = true;
                stopPos = approach;

                if (hero.GridPosition == approach)
                {
                    path = new List<Vector2Int>(1) { approach };
                    return true;
                }

                if (IsSolidObjectTile(approach))
                {
                    // Fallback if something non-hostile occupies the exact gate tile: step to best adjacent tile around gate
                    return TryFindBestAdjacentPath(hero.GridPosition, approach, blockUnexploredFog, out stopPos, out path);
                }

                path = _gridManager.FindPath(hero.GridPosition, approach, blockUnexploredFog);
                return path != null && path.Count > 1;
            }

            // 2. Check 1x1 interactive world objects (Enemy Hero, Monster, Pickable, Mine, Chest, Artifact, Shrine, Landmark, Dwelling)
            if (TryInspectInteractiveObjectAt(reg, clickedTile, activePlayer, out bool isDirectCombatObject))
            {
                Vector2Int resolvedInteract = clickedTile;
                bool isCombat = isDirectCombatObject;

                // Clicking a guarded reward/structure cleanly targets its guard stack first
                if (!isDirectCombatObject && CheckGuardedInteraction(clickedTile, out WorldMonsterStack guardMonster))
                {
                    resolvedInteract = guardMonster.GridPosition;
                    isCombat = true;
                }

                interactTile = resolvedInteract;
                interactIsCombat = isCombat;
                hasInteraction = true;
                return TryFindBestAdjacentPath(hero.GridPosition, resolvedInteract, blockUnexploredFog, out stopPos, out path);
            }

            // 3. Plain empty walkable ground tile
            if (clickedTile == hero.GridPosition) return false;
            if (!_gridManager.IsPassable(clickedTile) || IsSolidObjectTile(clickedTile)) return false;

            stopPos = clickedTile;
            path = _gridManager.FindPath(hero.GridPosition, clickedTile, blockUnexploredFog);
            return path != null && path.Count > 1;
        }

        private bool IsHostileOccupantAt(WorldEntityRegistry reg, Vector2Int pos, int activePlayer)
        {
            if (reg == null) return false;
            for (int i = 0; i < reg.Heroes.Count; i++)
            {
                var h = reg.Heroes[i];
                if (h != null && h.gameObject.activeInHierarchy && h.PlayerIndex != activePlayer && h.GridPosition == pos) return true;
            }
            for (int i = 0; i < reg.Monsters.Count; i++)
            {
                var m = reg.Monsters[i];
                if (m != null && m.gameObject.activeInHierarchy && m.Count > 0 && m.GridPosition == pos) return true;
            }
            return false;
        }

        private bool IsTownHostileOrGarrisoned(WorldTown town, int activePlayer)
        {
            if (town == null) return false;
            if (town.OwnerPlayerIndex == activePlayer) return false;
            if (town.OwnerPlayerIndex != 0) return true;
            TownData td = town.Data;
            if (td != null && td.garrisonArmy != null)
            {
                for (int i = 0; i < td.garrisonArmy.Count; i++)
                {
                    if (td.garrisonArmy[i] != null && td.garrisonArmy[i].creatureData != null && td.garrisonArmy[i].count > 0)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private bool TryInspectInteractiveObjectAt(WorldEntityRegistry reg, Vector2Int pos, int activePlayer, out bool isDirectCombatObject)
        {
            isDirectCombatObject = false;
            if (reg == null) return false;

            for (int i = 0; i < reg.Heroes.Count; i++)
            {
                var h = reg.Heroes[i];
                if (h != null && h.gameObject.activeInHierarchy && h.PlayerIndex != activePlayer && h.GridPosition == pos)
                {
                    isDirectCombatObject = true;
                    return true;
                }
            }
            for (int i = 0; i < reg.Monsters.Count; i++)
            {
                var m = reg.Monsters[i];
                if (m != null && m.gameObject.activeInHierarchy && m.Count > 0 && m.GridPosition == pos)
                {
                    isDirectCombatObject = true;
                    return true;
                }
            }
            for (int i = 0; i < reg.Pickables.Count; i++)
            {
                var p = reg.Pickables[i];
                if (p != null && p.gameObject.activeInHierarchy && p.GridPosition == pos) return true;
            }
            for (int i = 0; i < reg.Mines.Count; i++)
            {
                var m = reg.Mines[i];
                if (m != null && m.gameObject.activeInHierarchy && m.GridPosition == pos) return true;
            }
            for (int i = 0; i < reg.Chests.Count; i++)
            {
                var c = reg.Chests[i];
                if (c != null && c.gameObject.activeInHierarchy && c.GridPosition == pos) return true;
            }
            for (int i = 0; i < reg.Artifacts.Count; i++)
            {
                var a = reg.Artifacts[i];
                if (a != null && a.gameObject.activeInHierarchy && a.GridPosition == pos) return true;
            }
            for (int i = 0; i < reg.Shrines.Count; i++)
            {
                var s = reg.Shrines[i];
                if (s != null && s.gameObject.activeInHierarchy && s.GridPosition == pos) return true;
            }
            for (int i = 0; i < reg.Landmarks.Count; i++)
            {
                var lm = reg.Landmarks[i];
                if (lm != null && lm.gameObject.activeInHierarchy && lm.GridPosition == pos) return true;
            }
            for (int i = 0; i < reg.Dwellings.Count; i++)
            {
                var dw = reg.Dwellings[i];
                if (dw != null && dw.gameObject.activeInHierarchy && dw.GridPosition == pos) return true;
            }
            return false;
        }

        private bool CanInteractFromNeighborTile(Vector2Int standTile, Vector2Int targetTile)
        {
            int dx = targetTile.x - standTile.x;
            int dy = targetTile.y - standTile.y;
            if (dx == 0 && dy == 0) return false;
            if (Mathf.Abs(dx) > 1 || Mathf.Abs(dy) > 1) return false;

            // Cardinal adjacency is always valid
            if (dx == 0 || dy == 0) return true;

            // Diagonal interaction requires at least one orthogonal bridge tile to have passable terrain
            // (blocks reaching diagonally through double-Mountain corners while allowing alcove side-pile pickup)
            Vector2Int orthoA = new Vector2Int(standTile.x + dx, standTile.y);
            Vector2Int orthoB = new Vector2Int(standTile.x, standTile.y + dy);
            return (_gridManager.IsValidGridPosition(orthoA) && _gridManager.IsPassable(orthoA))
                || (_gridManager.IsValidGridPosition(orthoB) && _gridManager.IsPassable(orthoB));
        }

        private bool TryFindBestAdjacentPath(
            Vector2Int heroPos,
            Vector2Int targetTile,
            bool blockUnexploredFog,
            out Vector2Int bestStopPos,
            out List<Vector2Int> bestPath)
        {
            bestStopPos = new Vector2Int(-1, -1);
            bestPath = null;
            if (_gridManager == null) return false;

            // If hero is already standing on a valid adjacent stop tile, stop immediately with 0 steps
            if (CanInteractFromNeighborTile(heroPos, targetTile))
            {
                bestStopPos = heroPos;
                bestPath = new List<Vector2Int>(1) { heroPos };
                return true;
            }

            // Cardinal directions first (0..3), then diagonals (4..7)
            int[] ox = { 0, 1, 0, -1, 1, 1, -1, -1 };
            int[] oy = { -1, 0, 1, 0, -1, 1, -1, 1 };

            float bestScore = float.MaxValue;
            HeroData activeHeroData = _activeHero != null ? _activeHero.Data : null;

            for (int d = 0; d < 8; d++)
            {
                Vector2Int cand = new Vector2Int(targetTile.x + ox[d], targetTile.y + oy[d]);
                if (!_gridManager.IsValidGridPosition(cand) || !_gridManager.IsPassable(cand)) continue;
                if (blockUnexploredFog && IsTileBlockedByUnexploredFog(cand)) continue;
                if (IsSolidObjectTile(cand)) continue;
                if (!CanInteractFromNeighborTile(cand, targetTile)) continue;

                List<Vector2Int> candidatePath = _gridManager.FindPath(heroPos, cand, blockUnexploredFog);
                if (candidatePath == null || candidatePath.Count <= 1) continue;

                float cost = _gridManager.CalculatePathMovementCost(candidatePath, activeHeroData);
                // Subtle preference for face-on cardinal stop tiles when movement costs tie
                float score = cost + (d >= 4 ? 0.15f : 0f);
                if (score < bestScore)
                {
                    bestScore = score;
                    bestStopPos = cand;
                    bestPath = candidatePath;
                }
            }

            return bestPath != null;
        }

        private bool PrepareStopMovementLookup(int width, int height)
        {
            if (width <= 0 || height <= 0) return false;
            EnsureStampBuffers(width, height);

            var manager = GameDataManager.Instance ?? GameDataManager.GetOrCreateInstance();
            int activePlayer = manager != null ? manager.activePlayerIndex : 1;
            int frame = Time.frameCount;

            var reg = WorldEntityRegistry.GetOrCreateInstance();
            reg.EnsureSceneSyncedOnce();
            int regVersion = reg.Version;

            if (_stopCacheFrame == frame && _stopCachePlayer == activePlayer &&
                _stopCacheRegistryVersion == regVersion &&
                _stampGridWidth == width && _stampGridHeight == height)
            {
                return true;
            }

            if (_stopStampCounter == int.MaxValue)
            {
                System.Array.Clear(_stopMovementStamp, 0, _stopMovementStamp.Length);
                _stopStampCounter = 1;
            }
            else
            {
                _stopStampCounter++;
            }

            int stamp = _stopStampCounter;

            var heroes = reg.Heroes;
            for (int i = 0; i < heroes.Count; i++)
            {
                var h = heroes[i];
                if (h != null && h.PlayerIndex != activePlayer)
                {
                    Vector2Int p = h.GridPosition;
                    if (p.x >= 0 && p.x < width && p.y >= 0 && p.y < height) _stopMovementStamp[p.y * width + p.x] = stamp;
                }
            }
            var monsters = reg.Monsters;
            for (int i = 0; i < monsters.Count; i++)
            {
                var m = monsters[i];
                if (m != null && m.Count > 0)
                {
                    Vector2Int p = m.GridPosition;
                    if (p.x >= 0 && p.x < width && p.y >= 0 && p.y < height) _stopMovementStamp[p.y * width + p.x] = stamp;
                }
            }
            var pickables = reg.Pickables;
            for (int i = 0; i < pickables.Count; i++)
            {
                var pick = pickables[i];
                if (pick != null)
                {
                    Vector2Int p = pick.GridPosition;
                    if (p.x >= 0 && p.x < width && p.y >= 0 && p.y < height) _stopMovementStamp[p.y * width + p.x] = stamp;
                }
            }
            var mines = reg.Mines;
            for (int i = 0; i < mines.Count; i++)
            {
                var mine = mines[i];
                if (mine != null)
                {
                    Vector2Int p = mine.GridPosition;
                    if (p.x >= 0 && p.x < width && p.y >= 0 && p.y < height) _stopMovementStamp[p.y * width + p.x] = stamp;
                }
            }
            var chests = reg.Chests;
            for (int i = 0; i < chests.Count; i++)
            {
                var chest = chests[i];
                if (chest != null)
                {
                    Vector2Int p = chest.GridPosition;
                    if (p.x >= 0 && p.x < width && p.y >= 0 && p.y < height) _stopMovementStamp[p.y * width + p.x] = stamp;
                }
            }
            var artifacts = reg.Artifacts;
            for (int i = 0; i < artifacts.Count; i++)
            {
                var art = artifacts[i];
                if (art != null)
                {
                    Vector2Int p = art.GridPosition;
                    if (p.x >= 0 && p.x < width && p.y >= 0 && p.y < height) _stopMovementStamp[p.y * width + p.x] = stamp;
                }
            }
            var shrines = reg.Shrines;
            for (int i = 0; i < shrines.Count; i++)
            {
                var shrine = shrines[i];
                if (shrine != null)
                {
                    Vector2Int p = shrine.GridPosition;
                    if (p.x >= 0 && p.x < width && p.y >= 0 && p.y < height) _stopMovementStamp[p.y * width + p.x] = stamp;
                }
            }
            var landmarks = reg.Landmarks;
            for (int i = 0; i < landmarks.Count; i++)
            {
                var lm = landmarks[i];
                if (lm != null)
                {
                    Vector2Int p = lm.GridPosition;
                    if (p.x >= 0 && p.x < width && p.y >= 0 && p.y < height) _stopMovementStamp[p.y * width + p.x] = stamp;
                }
            }
            var towns = reg.Towns;
            for (int i = 0; i < towns.Count; i++)
            {
                var town = towns[i];
                if (town != null && town.gameObject.activeInHierarchy)
                {
                    Vector2Int tp = town.GridPosition;
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        int ty = tp.y + dy;
                        if (ty < 0 || ty >= height) continue;
                        int rowOffset = ty * width;
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int tx = tp.x + dx;
                            if (tx < 0 || tx >= width) continue;
                            _stopMovementStamp[rowOffset + tx] = stamp;
                        }
                    }
                }
            }
            var dwellings = reg.Dwellings;
            for (int i = 0; i < dwellings.Count; i++)
            {
                var dw = dwellings[i];
                if (dw != null)
                {
                    Vector2Int p = dw.GridPosition;
                    if (p.x >= 0 && p.x < width && p.y >= 0 && p.y < height) _stopMovementStamp[p.y * width + p.x] = stamp;
                }
            }

            _stopCacheFrame = frame;
            _stopCachePlayer = activePlayer;
            _stopCacheRegistryVersion = regVersion;
            return true;
        }

        private bool WillTileStopMovement(Vector2Int pos)
        {
            if (_gridManager == null) _gridManager = FindFirstObjectByType<WorldGridManager>();
            if (_gridManager != null && _gridManager.IsValidGridPosition(pos) &&
                PrepareStopMovementLookup(_gridManager.Width, _gridManager.Height))
            {
                return _stopMovementStamp[pos.y * _gridManager.Width + pos.x] == _stopStampCounter;
            }

            var manager = GameDataManager.GetOrCreateInstance();
            int activePlayer = manager != null ? manager.activePlayerIndex : 1;

            foreach (var h in FindObjectsByType<WorldHero>(FindObjectsSortMode.None))
            {
                if (h != null && h.PlayerIndex != activePlayer && h.GridPosition == pos) return true;
            }
            foreach (var m in FindObjectsByType<WorldMonsterStack>(FindObjectsSortMode.None))
            {
                if (m != null && m.Count > 0 && m.GridPosition == pos) return true;
            }
            foreach (var p in FindObjectsByType<WorldResourcePickable>(FindObjectsSortMode.None))
            {
                if (p != null && p.GridPosition == pos) return true;
            }
            foreach (var mine in FindObjectsByType<WorldMine>(FindObjectsSortMode.None))
            {
                if (mine != null && mine.GridPosition == pos) return true;
            }
            foreach (var chest in FindObjectsByType<WorldTreasureChest>(FindObjectsSortMode.None))
            {
                if (chest != null && chest.GridPosition == pos) return true;
            }
            foreach (var shrine in FindObjectsByType<WorldSpellShrine>(FindObjectsSortMode.None))
            {
                if (shrine != null && shrine.GridPosition == pos) return true;
            }
            foreach (var town in FindObjectsByType<WorldTown>(FindObjectsSortMode.None))
            {
                if (town != null && (town.EntrancePosition == pos || town.GridPosition == pos)) return true;
            }
            foreach (var dw in FindObjectsByType<WorldAdventureDwelling>(FindObjectsSortMode.None))
            {
                if (dw != null && dw.GridPosition == pos) return true;
            }

            return false;
        }

        public bool CheckGuardedInteraction(Vector2Int targetTile, out WorldMonsterStack guardingMonster)
        {
            guardingMonster = null;
            var reg = WorldEntityRegistry.GetOrCreateInstance();
            reg.EnsureSceneSyncedOnce();
            var monsterStacks = reg.Monsters;
            for (int i = 0; i < monsterStacks.Count; i++)
            {
                var monster = monsterStacks[i];
                if (monster == null || monster.Count <= 0) continue;
                int dx = Mathf.Abs(targetTile.x - monster.GridPosition.x);
                int dy = Mathf.Abs(targetTile.y - monster.GridPosition.y);
                // 8-neighbor adjacency (cardinal + diagonal <= 1)
                if (dx <= 1 && dy <= 1)
                {
                    guardingMonster = monster;
                    return true;
                }
            }
            return false;
        }

        public bool IsEncounterTile(Vector2Int pos)
        {
            if (_gridManager == null) _gridManager = FindFirstObjectByType<WorldGridManager>();
            if (_gridManager != null && _gridManager.IsValidGridPosition(pos) &&
                PrepareEncounterLookup(_gridManager.Width, _gridManager.Height))
            {
                return _encounterStamp[pos.y * _gridManager.Width + pos.x] == _encounterStampCounter;
            }

            var manager = GameDataManager.GetOrCreateInstance();

            // 0. Direct Enemy Hero tile
            if (manager != null)
            {
                WorldHero[] heroes = FindObjectsByType<WorldHero>(FindObjectsSortMode.None);
                foreach (var h in heroes)
                {
                    if (h != null && h.PlayerIndex != manager.activePlayerIndex && h.GridPosition == pos)
                    {
                        return true;
                    }
                }
            }

            // 1. Direct monster stack tile
            WorldMonsterStack[] monsters = FindObjectsByType<WorldMonsterStack>(FindObjectsSortMode.None);
            foreach (var m in monsters)
            {
                if (m != null && m.Count > 0 && m.GridPosition == pos)
                {
                    return true;
                }
            }

            // 2. Guarded pickable resource tile
            WorldResourcePickable[] pickables = FindObjectsByType<WorldResourcePickable>(FindObjectsSortMode.None);
            foreach (var p in pickables)
            {
                if (p != null && p.GridPosition == pos && CheckGuardedInteraction(p.GridPosition, out _))
                {
                    return true;
                }
            }

            // 3. Guarded mine / factory tile
            WorldMine[] mines = FindObjectsByType<WorldMine>(FindObjectsSortMode.None);
            foreach (var mine in mines)
            {
                if (mine != null && mine.GridPosition == pos && CheckGuardedInteraction(mine.GridPosition, out _))
                {
                    return true;
                }
            }

            // 4. Guarded treasure chest tile
            WorldTreasureChest[] chests = FindObjectsByType<WorldTreasureChest>(FindObjectsSortMode.None);
            foreach (var chest in chests)
            {
                if (chest != null && chest.GridPosition == pos && CheckGuardedInteraction(chest.GridPosition, out _))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Triggers an adjacent/stop-in-front interaction against the object or 3x3 town occupying targetTile.
        /// Called cleanly after a hero stops in front of a clicked interactive entity.
        /// </summary>
        public bool TriggerInteractionAtTile(Vector2Int targetTile)
        {
            return ExecuteTileInteraction(targetTile, includeTowns: true);
        }

        public bool CheckTileEncounter(Vector2Int heroPos)
        {
            // Mid-path safety check: never auto-open a town merely when walking past its walkable entrance road
            return ExecuteTileInteraction(heroPos, includeTowns: false);
        }

        private bool ExecuteTileInteraction(Vector2Int heroPos, bool includeTowns)
        {
            InvalidatePathQueryLookups();
            var net = Network.GameNetManager.Instance;
            if (net != null && !net.IsMyTurn())
            {
                // In Multiplayer, remote players must not trigger encounters or scene transitions during opponent's turn
                return false;
            }

            var manager = GameDataManager.GetOrCreateInstance();
            var reg = WorldEntityRegistry.GetOrCreateInstance();
            reg.EnsureSceneSyncedOnce();

            // 0. Check PvP Hero vs Hero encounter
            if (manager != null)
            {
                var heroes = reg.Heroes;
                for (int i = 0; i < heroes.Count; i++)
                {
                    var h = heroes[i];
                    if (h != null && h.gameObject.activeInHierarchy && h.PlayerIndex != manager.activePlayerIndex && h.GridPosition == heroPos)
                    {
                        TriggerPvPBattleEncounter(h);
                        return true; // PvP Battle triggered!
                    }
                }
            }

            // 1. Check direct monster stack encounters
            var monsters = reg.Monsters;
            for (int i = 0; i < monsters.Count; i++)
            {
                var m = monsters[i];
                if (m != null && m.gameObject.activeInHierarchy && m.Count > 0 && m.GridPosition == heroPos)
                {
                    TriggerBattleEncounter(m);
                    return true; // Battle triggered!
                }
            }

            // 2. Check pickable resources
            var pickables = reg.Pickables;
            for (int i = 0; i < pickables.Count; i++)
            {
                var p = pickables[i];
                if (p != null && p.gameObject.activeInHierarchy && p.GridPosition == heroPos)
                {
                    if (CheckGuardedInteraction(p.GridPosition, out var guardMonster))
                    {
                        Debug.Log($"[WorldMapManager] Resource at {p.GridPosition} is guarded by monster at {guardMonster.GridPosition}! Triggering battle!");
                        TriggerBattleEncounter(guardMonster);
                        return true;
                    }
                    else
                    {
                        p.Collect(manager != null ? manager.activePlayerIndex : 1);
                        InvalidatePathQueryLookups();
                        return true;
                    }
                }
            }

            // 3. Check mines / factories
            var mines = reg.Mines;
            for (int i = 0; i < mines.Count; i++)
            {
                var mine = mines[i];
                if (mine != null && mine.gameObject.activeInHierarchy && mine.GridPosition == heroPos)
                {
                    if (CheckGuardedInteraction(mine.GridPosition, out var guardMonster))
                    {
                        Debug.Log($"[WorldMapManager] Mine at {mine.GridPosition} is guarded by monster at {guardMonster.GridPosition}! Triggering battle!");
                        TriggerBattleEncounter(guardMonster);
                        return true;
                    }
                    else
                    {
                        mine.ClaimMine(manager != null ? manager.activePlayerIndex : 1);
                        UI.ResourceBarUI.Instance?.InvalidateMineCache();
                        UpdateUI();
                        return true;
                    }
                }
            }

            // 4. Check treasure chests
            var chests = reg.Chests;
            for (int i = 0; i < chests.Count; i++)
            {
                var chest = chests[i];
                if (chest != null && chest.gameObject.activeInHierarchy && chest.GridPosition == heroPos)
                {
                    if (CheckGuardedInteraction(chest.GridPosition, out var guardMonster))
                    {
                        Debug.Log($"[WorldMapManager] Treasure Chest at {chest.GridPosition} is guarded by monster at {guardMonster.GridPosition}! Triggering battle!");
                        TriggerBattleEncounter(guardMonster);
                        return true;
                    }
                    else
                    {
                        HeroData heroData = _activeHero != null ? _activeHero.Data : GameDataManager.GetOrCreateInstance().player1Hero;
                        chest.Interact(heroData);
                        InvalidatePathQueryLookups();
                        return true;
                    }
                }
            }

            // 4b. Check artifact pedestals
            var artifacts = reg.Artifacts;
            for (int i = 0; i < artifacts.Count; i++)
            {
                var art = artifacts[i];
                if (art != null && art.gameObject.activeInHierarchy && art.GridPosition == heroPos)
                {
                    if (CheckGuardedInteraction(art.GridPosition, out var guardMonster))
                    {
                        Debug.Log($"[WorldMapManager] Artifact at {art.GridPosition} is guarded by monster at {guardMonster.GridPosition}! Triggering battle!");
                        TriggerBattleEncounter(guardMonster);
                        return true;
                    }
                    else
                    {
                        HeroData heroData = _activeHero != null ? _activeHero.Data : (manager != null ? manager.GetActiveHero() : null);
                        art.Collect(heroData);
                        InvalidatePathQueryLookups();
                        return true;
                    }
                }
            }

            // 5. Check Magic Shrines
            var shrines = reg.Shrines;
            for (int i = 0; i < shrines.Count; i++)
            {
                var shrine = shrines[i];
                if (shrine != null && shrine.gameObject.activeInHierarchy && shrine.GridPosition == heroPos)
                {
                    if (CheckGuardedInteraction(shrine.GridPosition, out var guardMonster))
                    {
                        Debug.Log($"[WorldMapManager] Magic Shrine at {shrine.GridPosition} is guarded by monster at {guardMonster.GridPosition}! Triggering battle!");
                        TriggerBattleEncounter(guardMonster);
                        return true;
                    }
                    else
                    {
                        HeroData heroData = _activeHero != null ? _activeHero.Data : GameDataManager.GetOrCreateInstance().player1Hero;
                        shrine.Interact(heroData);
                        return true;
                    }
                }
            }

            // 5b. Check Adventure Landmarks (Campfire, Stat Boosters, Learning Stone, Stables)
            var landmarks = reg.Landmarks;
            for (int i = 0; i < landmarks.Count; i++)
            {
                var lm = landmarks[i];
                if (lm != null && lm.gameObject.activeInHierarchy && lm.GridPosition == heroPos)
                {
                    if (CheckGuardedInteraction(lm.GridPosition, out var guardMonster))
                    {
                        Debug.Log($"[WorldMapManager] Landmark '{lm.LandmarkType}' at {lm.GridPosition} is guarded by monster at {guardMonster.GridPosition}! Triggering battle!");
                        TriggerBattleEncounter(guardMonster);
                        return true;
                    }
                    else
                    {
                        int activePlayer = manager != null ? manager.activePlayerIndex : 1;
                        HeroData heroData = _activeHero != null ? _activeHero.Data : (manager != null ? manager.GetActiveHero() : null);
                        lm.Interact(heroData, activePlayer);
                        InvalidatePathQueryLookups();
                        return true;
                    }
                }
            }

            // 6. Check Towns (explicit stop-in-front interaction only)
            if (includeTowns)
            {
                var towns = reg.Towns;
                for (int i = 0; i < towns.Count; i++)
                {
                    var town = towns[i];
                    if (town != null && town.gameObject.activeInHierarchy &&
                        (town.GridPosition == heroPos || town.ContainsFootprintTile(heroPos) || town.EntrancePosition == heroPos))
                    {
                        HeroData heroData = _activeHero != null ? _activeHero.Data : (manager != null ? manager.GetActiveHero() : null);
                        town.Interact(heroData);
                        return true;
                    }
                }
            }

            // 7. Check Adventure Dwellings
            var dwellings = reg.Dwellings;
            for (int i = 0; i < dwellings.Count; i++)
            {
                var dw = dwellings[i];
                if (dw != null && dw.gameObject.activeInHierarchy && dw.GridPosition == heroPos)
                {
                    if (CheckGuardedInteraction(dw.GridPosition, out var guardMonster))
                    {
                        Debug.Log($"[WorldMapManager] Adventure Dwelling at {dw.GridPosition} is guarded by monster at {guardMonster.GridPosition}! Triggering battle!");
                        TriggerBattleEncounter(guardMonster);
                        return true;
                    }
                    else
                    {
                        HeroData heroData = _activeHero != null ? _activeHero.Data : (manager != null ? manager.GetActiveHero() : null);
                        if (dw.AvailableCount > 0)
                        {
                            if (dw.Recruit(heroData, dw.AvailableCount, out string msg))
                            {
                                UI.WorldNotificationUI.ShowNotification("RECRUITMENT SUCCESS", msg, accentColor: new Color(0.3f, 0.9f, 0.4f));
                            }
                            else
                            {
                                UI.WorldNotificationUI.ShowNotification("DWELLING", msg, accentColor: new Color(0.9f, 0.4f, 0.3f));
                            }
                        }
                        else
                        {
                            UI.WorldNotificationUI.ShowNotification("DWELLING EMPTY", $"No {dw.CreatureData?.CreatureName ?? "troops"} currently available. Returns next week!", accentColor: new Color(0.7f, 0.7f, 0.7f));
                        }
                        return true;
                    }
                }
            }

            return false;
        }

        public void TriggerSiegeBattle(string townId, Vector2Int townPos, int attackerPlayerIndex, List<ArmySlot> garrisonArmy)
        {
            var manager = GameDataManager.GetOrCreateInstance();
            if (manager == null) return;

            var validGarrison = new List<ArmySlot>();
            if (garrisonArmy != null)
            {
                foreach (var slot in garrisonArmy)
                {
                    if (slot != null && slot.creatureData != null && slot.count > 0)
                    {
                        validGarrison.Add(new ArmySlot(slot.creatureData, slot.count));
                    }
                }
            }

            if (validGarrison.Count == 0)
            {
                ResolvePendingSiegeCapture(manager, townId, townPos, attackerPlayerIndex);
                return;
            }

            if (_activeHero != null)
            {
                if (manager.activePlayerIndex == 1 && manager.player1Hero != null)
                    manager.player1Hero.worldPosition = _activeHero.GridPosition;
                else if (manager.activePlayerIndex == 2 && manager.player2Hero != null)
                    manager.player2Hero.worldPosition = _activeHero.GridPosition;
            }

            manager.isPvPBattle = false;
            manager.pendingBattleEnemyArmy = validGarrison;
            manager.pendingBattleMonsterPosition = townPos;
            manager.pendingSiegeTownId = townId ?? "";
            manager.pendingSiegeTownPosition = townPos;
            manager.pendingSiegeAttackerPlayerIndex = attackerPlayerIndex;

            Debug.Log($"[WorldMapManager] Triggering Siege Battle for town '{townId}' at {townPos} (Attacker P{attackerPlayerIndex})!");
            WorldFogOfWarManager.Instance?.SyncExploredToGameData();

            string targetScene = !string.IsNullOrEmpty(battleSceneName) ? battleSceneName : "BattleScene";
            try
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(targetScene);
            }
            catch
            {
                if (UnityEngine.SceneManagement.SceneManager.sceneCountInBuildSettings > 1)
                {
                    UnityEngine.SceneManagement.SceneManager.LoadScene(1);
                }
            }
        }

        public void TriggerBattleEncounter(WorldMonsterStack monster)
        {
            if (monster == null) return;
            var manager = GameDataManager.GetOrCreateInstance();
            if (manager == null) return;

            manager.ClearPendingSiege();

            if (_activeHero != null)
            {
                if (manager.activePlayerIndex == 1 && manager.player1Hero != null)
                    manager.player1Hero.worldPosition = _activeHero.GridPosition;
                else if (manager.activePlayerIndex == 2 && manager.player2Hero != null)
                    manager.player2Hero.worldPosition = _activeHero.GridPosition;
            }

            manager.isPvPBattle = false;
            manager.pendingBattleEnemyArmy.Clear();
            if (monster.CreatureData != null)
            {
                manager.pendingBattleEnemyArmy.Add(new ArmySlot(monster.CreatureData, monster.Count));
            }
            manager.pendingBattleMonsterPosition = monster.GridPosition;

            Debug.Log($"[WorldMapManager] Triggering Battle Encounter vs {monster.Count}x {(monster.CreatureData != null ? monster.CreatureData.CreatureName : "Monster")} at {monster.GridPosition}!");
            WorldFogOfWarManager.Instance?.SyncExploredToGameData();

            string targetScene = !string.IsNullOrEmpty(battleSceneName) ? battleSceneName : "BattleScene";

            try
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(targetScene);
            }
            catch
            {
                if (UnityEngine.SceneManagement.SceneManager.sceneCountInBuildSettings > 1)
                {
                    UnityEngine.SceneManagement.SceneManager.LoadScene(1);
                }
            }
        }

        public void TriggerPvPBattleEncounter(WorldHero enemyHero)
        {
            if (enemyHero == null) return;
            var manager = GameDataManager.GetOrCreateInstance();
            if (manager == null) return;

            if (_activeHero != null)
            {
                if (manager.activePlayerIndex == 1 && manager.player1Hero != null)
                    manager.player1Hero.worldPosition = _activeHero.GridPosition;
                else if (manager.activePlayerIndex == 2 && manager.player2Hero != null)
                    manager.player2Hero.worldPosition = _activeHero.GridPosition;
            }

            manager.ClearPendingSiege();
            manager.isPvPBattle = true;
            manager.pendingBattleEnemyArmy.Clear();

            HeroData enemyHeroData = enemyHero.Data;
            if (enemyHeroData != null && enemyHeroData.army != null)
            {
                foreach (var slot in enemyHeroData.army)
                {
                    if (slot != null && slot.creatureData != null && slot.count > 0)
                    {
                        manager.pendingBattleEnemyArmy.Add(new ArmySlot(slot.creatureData, slot.count));
                    }
                }
            }

            Debug.Log($"[WorldMapManager] Triggering PvP Battle Encounter: Player {manager.activePlayerIndex} Hero vs Player {enemyHero.PlayerIndex} Hero at {enemyHero.GridPosition}!");
            WorldFogOfWarManager.Instance?.SyncExploredToGameData();

            // In Online Multiplayer, notify opponent to enter battle scene simultaneously
            var net = Network.GameNetManager.Instance;
            if (net != null && net.IsConnected)
            {
                net.BroadcastStartPvPBattle();
            }

            string targetScene = !string.IsNullOrEmpty(battleSceneName) ? battleSceneName : "BattleScene";
            try
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(targetScene);
            }
            catch
            {
                if (UnityEngine.SceneManagement.SceneManager.sceneCountInBuildSettings > 1)
                {
                    UnityEngine.SceneManagement.SceneManager.LoadScene(1);
                }
            }
        }

        private void HighlightCurrentPath(List<Vector2Int> path, Vector2Int? interactionTarget = null, bool interactionIsCombat = false)
        {
            ClearPathHighlight();
            _currentPath = path != null ? new List<Vector2Int>(path) : null;
            bool hasSteps = path != null && path.Count > 1;
            if ((!hasSteps && !interactionTarget.HasValue) || _gridManager == null) return;

            int gridWidth = _gridManager.Width;
            bool hasFastEncounterLookup = PrepareEncounterLookup(gridWidth, _gridManager.Height);

            HeroData data = _activeHero != null ? _activeHero.Data : null;
            float remainingMP = data != null ? data.currentMovementPoints : 24f;
            float accumulatedCost = 0f;
            bool encounterTriggeredInPath = false;

            _pathPreviewStates.Clear();

            if (hasSteps)
            {
                for (int i = 1; i < path.Count; i++)
                {
                    Vector2Int prev = path[i - 1];
                    Vector2Int pos = path[i];
                    if (!_gridManager.IsValidGridPosition(pos))
                    {
                        _pathPreviewStates.Add(PathTileState.OutOfRange);
                        continue;
                    }

                    bool isDiag = WorldGridManager.IsStepDiagonal(prev, pos);
                    accumulatedCost += WorldGridManager.GetStepMovementCost(data, _gridManager.GetTileType(pos), isDiag);
                    bool inRange = accumulatedCost <= remainingMP + 0.0001f;

                    bool isEncounter = hasFastEncounterLookup
                        ? IsEncounterTileFast(pos.y * gridWidth + pos.x)
                        : IsEncounterTile(pos);
                    if (isEncounter)
                    {
                        encounterTriggeredInPath = true;
                    }

                    PathTileState state;
                    if (!inRange)
                    {
                        state = PathTileState.OutOfRange; // Grey
                    }
                    else if (encounterTriggeredInPath)
                    {
                        state = PathTileState.ReachableCombat; // Red
                    }
                    else
                    {
                        state = PathTileState.ReachableSafe; // Cyan/Green
                    }

                    _pathPreviewStates.Add(state);
                }
            }

            bool targetInRange = !hasSteps || accumulatedCost <= remainingMP + 0.0001f;
            WorldPathPreviewVisual.GetOrCreate(transform).ShowPath(
                _gridManager,
                path,
                _pathPreviewStates,
                interactionTarget,
                interactionIsCombat,
                targetInRange);
        }

        private void ClearPathHighlight()
        {
            WorldPathPreviewVisual.Instance?.Clear();
            if (_currentPath != null)
            {
                _currentPath.Clear();
            }
        }

        #region UI Logic
        private bool HasUiStateChanged()
        {
            var manager = GameDataManager.Instance;
            if (manager == null) return false;

            var r = manager.GetActiveResources();
            var h = manager.GetActiveHero();
            int gold = r != null ? r.gold : 0;
            int wood = r != null ? r.wood : 0;
            int ore = r != null ? r.ore : 0;
            int gems = r != null ? r.gems : 0;
            float mp = h != null ? h.currentMovementPoints : 0f;

            return _lastUiPlayer != manager.activePlayerIndex
                || _lastUiDay != manager.currentDay
                || _lastUiGold != gold
                || _lastUiWood != wood
                || _lastUiOre != ore
                || _lastUiGems != gems
                || !Mathf.Approximately(_lastUiHeroMp, mp);
        }

        public void UpdateUI()
        {
            var manager = GameDataManager.GetOrCreateInstance();
            if (manager != null)
            {
                var r = manager.GetActiveResources();
                var h = manager.GetActiveHero();

                _lastUiPlayer = manager.activePlayerIndex;
                _lastUiDay = manager.currentDay;
                _lastUiGold = r != null ? r.gold : 0;
                _lastUiWood = r != null ? r.wood : 0;
                _lastUiOre = r != null ? r.ore : 0;
                _lastUiGems = r != null ? r.gems : 0;
                _lastUiHeroMp = h != null ? h.currentMovementPoints : 0f;

                if (resourceText != null && r != null)
                {
                    resourceText.text = $"P{manager.activePlayerIndex} Gold: {r.gold} | Wood: {r.wood} | Ore: {r.ore} | Gems: {r.gems}";
                }

                UI.ResourceBarUI.GetOrCreateInstance().UpdateUI();

                if (heroInfoText != null && h != null)
                {
                    float effectiveMaxMp = h.GetEffectiveMaxMovementPoints();
                    heroInfoText.text = $"P{manager.activePlayerIndex} MP: {h.currentMovementPoints:F1} / {effectiveMaxMp:F1}";
                }

                if (dateText != null)
                {
                    dateText.text = $"Month {manager.currentMonth}, Week {manager.currentWeek}, Day {manager.currentDay}";
                }

                // Fill Radial Ring for Day 1-7 progress (1/7 to 7/7)
                if (dayProgressImage != null)
                {
                    dayProgressImage.type = Image.Type.Filled;
                    float progress = Mathf.Clamp01((float)manager.currentDay / 7.0f);
                    dayProgressImage.fillAmount = Mathf.Lerp(dayMinFill, dayMaxFill, progress);
                }

                // Optional 7 Discrete Day Segment Images (lights up Segment 1 to Segment 7 one by one!)
                if (daySegmentImages != null && daySegmentImages.Count > 0)
                {
                    for (int i = 0; i < daySegmentImages.Count; i++)
                    {
                        if (daySegmentImages[i] != null)
                        {
                            daySegmentImages[i].gameObject.SetActive(i < manager.currentDay);
                        }
                    }
                }

                // Fill Radial Ring for Hero Movement Points progress & bottom-left green MP bar
                float effectiveMax = h != null ? h.GetEffectiveMaxMovementPoints() : 0f;
                float mpFraction = (h != null && effectiveMax > 0f)
                    ? Mathf.Clamp01(h.currentMovementPoints / effectiveMax)
                    : 0f;
                if (movementProgressImage != null && h != null && effectiveMax > 0f)
                {
                    movementProgressImage.type = Image.Type.Filled;
                    movementProgressImage.fillAmount = mpFraction;
                }
                if (_heroMpBarFillImg != null)
                {
                    RectTransform fillRect = _heroMpBarFillImg.rectTransform;
                    fillRect.anchorMax = new Vector2(mpFraction, 1f);
                    _heroMpBarFillImg.color = mpFraction > 0.25f
                        ? new Color(0.26f, 0.84f, 0.34f, 1f)  // Lush HoMM emerald green
                        : new Color(0.92f, 0.58f, 0.16f, 1f); // Low-MP warm amber
                }

                // Update Hero & Town Vertical Portrait Dock next to Minimap
                EnsureHeroHUDPortraitFrame();
                if (heroHUDPortraitImage != null && h != null)
                {
                    Sprite resolvedPortrait = UI.MedievalUITheme.GetHeroPortraitOrDefault(h.heroPortrait, h.faction);
                    if (resolvedPortrait != null)
                    {
                        heroHUDPortraitImage.sprite = resolvedPortrait;
                        heroHUDPortraitImage.color = Color.white;
                    }
                    heroHUDPortraitImage.preserveAspect = true;
                    UpdateHeroHUDFrameHighlight(manager.activePlayerIndex);
                }
                UpdateTownDockSlot(manager.activePlayerIndex);
            }
        }

        /// <summary>
        /// Builds the HoMM V bottom-left Vertical Hero (Top) + Town (Bottom) Portrait Dock
        /// directly beside the Minimap (X = 234, Y = 14, 92x210 px) and re-parents heroHUDPortraitImage
        /// cleanly into the upper Hero slot without modifying the .unity scene file.
        /// </summary>
        private void EnsureHeroHUDPortraitFrame()
        {
            if (_portraitDockObj != null) return;

            var minimap = UI.WorldMinimapUI.GetOrCreateInstance();
            RectTransform clusterParent = minimap != null ? minimap.ClusterRootRect : null;
            if (clusterParent == null) return;

            // Hide legacy bottom-left radial MP ring if present so nothing ghosts behind the 210x210 Minimap
            if (movementProgressImage != null)
            {
                movementProgressImage.gameObject.SetActive(false);
            }

            // Vertical Dock Container right next to Minimap (210 + 14 + 10 = 234 px from left, flush 210 px height)
            _portraitDockObj = new GameObject("VerticalHeroTownDock", typeof(RectTransform), typeof(Image), typeof(Shadow));
            _portraitDockObj.transform.SetParent(clusterParent, false);
            RectTransform dockRect = _portraitDockObj.GetComponent<RectTransform>();
            dockRect.anchorMin = Vector2.zero;
            dockRect.anchorMax = Vector2.zero;
            dockRect.pivot = Vector2.zero;
            dockRect.anchoredPosition = new Vector2(UI.WorldMinimapUI.MinimapOffsetX + UI.WorldMinimapUI.MinimapSize + 10f, UI.WorldMinimapUI.MinimapOffsetY);
            dockRect.sizeDelta = new Vector2(92f, UI.WorldMinimapUI.MinimapSize);

            Image dockBg = _portraitDockObj.GetComponent<Image>();
            UI.MedievalUITheme.ApplyIronPanel(dockBg);
            dockBg.raycastTarget = true;

            Shadow dockShadow = _portraitDockObj.GetComponent<Shadow>();
            dockShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            dockShadow.effectDistance = new Vector2(4f, -5f);

            Outline dockBorder = _portraitDockObj.AddComponent<Outline>();
            dockBorder.effectColor = UI.MedievalUITheme.BronzeDark;
            dockBorder.effectDistance = new Vector2(1.5f, -1.5f);

            // =========================================================
            // UPPER SLOT: HERO PORTRAIT (74x74) + GREEN MP BAR
            // =========================================================
            _heroHudFrameObj = new GameObject("HeroPortraitSlotFrame", typeof(RectTransform), typeof(Image));
            _heroHudFrameObj.transform.SetParent(_portraitDockObj.transform, false);
            RectTransform heroFrameRect = _heroHudFrameObj.GetComponent<RectTransform>();
            heroFrameRect.anchorMin = new Vector2(0.5f, 1f);
            heroFrameRect.anchorMax = new Vector2(0.5f, 1f);
            heroFrameRect.pivot = new Vector2(0.5f, 1f);
            heroFrameRect.anchoredPosition = new Vector2(0f, -8f);
            heroFrameRect.sizeDelta = new Vector2(78f, 78f);

            _heroHudOuterFrameImg = _heroHudFrameObj.GetComponent<Image>();
            UI.MedievalUITheme.ApplyIronPanel(_heroHudOuterFrameImg);
            _heroHudOuterFrameImg.raycastTarget = true;

            _heroHudFrameOutline = _heroHudFrameObj.AddComponent<Outline>();
            _heroHudFrameOutline.effectColor = UI.MedievalUITheme.GoldHighlight;
            _heroHudFrameOutline.effectDistance = new Vector2(2.0f, -2.0f);

            GameObject heroWellObj = new GameObject("HeroInnerWell", typeof(RectTransform), typeof(Image));
            heroWellObj.transform.SetParent(_heroHudFrameObj.transform, false);
            RectTransform heroWellRect = heroWellObj.GetComponent<RectTransform>();
            heroWellRect.anchorMin = Vector2.zero;
            heroWellRect.anchorMax = Vector2.one;
            heroWellRect.offsetMin = new Vector2(3f, 3f);
            heroWellRect.offsetMax = new Vector2(-3f, -3f);
            Image heroWellImg = heroWellObj.GetComponent<Image>();
            UI.MedievalUITheme.ApplyInnerWell(heroWellImg);
            heroWellImg.raycastTarget = false;

            if (heroHUDPortraitImage != null)
            {
                // Move portrait into the new dock well first (in case it was a child of heroHUDButton in the scene)
                heroHUDPortraitImage.transform.SetParent(heroWellObj.transform, false);
                RectTransform pRect = heroHUDPortraitImage.rectTransform;
                pRect.anchorMin = Vector2.zero;
                pRect.anchorMax = Vector2.one;
                pRect.offsetMin = Vector2.zero;
                pRect.offsetMax = Vector2.zero;
                pRect.localScale = Vector3.one;
                pRect.localRotation = Quaternion.identity;
                heroHUDPortraitImage.preserveAspect = true;

                // Neutralize every legacy Button (runtime + persistent Inspector calls), EventTrigger, and Graphic raycast
                NeutralizeLegacyHeroClickables(heroHUDPortraitImage.gameObject);

                // Deactivate separate scene heroHUDButton so no legacy single-click listener can ever intercept clicks
                if (heroHUDButton != null && heroHUDButton.gameObject != heroHUDPortraitImage.gameObject)
                {
                    NeutralizeLegacyHeroClickables(heroHUDButton.gameObject);
                    heroHUDButton.gameObject.SetActive(false);
                }
            }
            else
            {
                if (heroHUDButton != null)
                {
                    NeutralizeLegacyHeroClickables(heroHUDButton.gameObject);
                    heroHUDButton.gameObject.SetActive(false);
                }

                GameObject portObj = new GameObject("HeroPortraitImage", typeof(RectTransform), typeof(Image));
                portObj.transform.SetParent(heroWellObj.transform, false);
                RectTransform pRect = portObj.GetComponent<RectTransform>();
                pRect.anchorMin = Vector2.zero;
                pRect.anchorMax = Vector2.one;
                pRect.offsetMin = Vector2.zero;
                pRect.offsetMax = Vector2.zero;
                heroHUDPortraitImage = portObj.GetComponent<Image>();
                heroHUDPortraitImage.preserveAspect = true;
                heroHUDPortraitImage.raycastTarget = false;
            }

            DockSlotPointerHandler heroClick = _heroHudFrameObj.AddComponent<DockSlotPointerHandler>();
            heroClick.Initialize(OnHeroDockLeftClick, OnHeroDockRightClick);

            // Thin Green Movement-Points Progress Bar directly beneath Hero Portrait
            GameObject mpTrackObj = new GameObject("HeroMPBarTrack", typeof(RectTransform), typeof(Image));
            mpTrackObj.transform.SetParent(_portraitDockObj.transform, false);
            RectTransform mpTrackRect = mpTrackObj.GetComponent<RectTransform>();
            mpTrackRect.anchorMin = new Vector2(0.5f, 1f);
            mpTrackRect.anchorMax = new Vector2(0.5f, 1f);
            mpTrackRect.pivot = new Vector2(0.5f, 1f);
            mpTrackRect.anchoredPosition = new Vector2(0f, -90f);
            mpTrackRect.sizeDelta = new Vector2(76f, 7f);

            Image mpTrackImg = mpTrackObj.GetComponent<Image>();
            mpTrackImg.color = new Color(0.07f, 0.06f, 0.05f, 1f);
            mpTrackImg.raycastTarget = false;

            Outline mpOutline = mpTrackObj.AddComponent<Outline>();
            mpOutline.effectColor = UI.MedievalUITheme.BronzeDark;
            mpOutline.effectDistance = new Vector2(1f, -1f);

            GameObject mpFillObj = new GameObject("HeroMPBarFill", typeof(RectTransform), typeof(Image));
            mpFillObj.transform.SetParent(mpTrackObj.transform, false);
            RectTransform mpFillRect = mpFillObj.GetComponent<RectTransform>();
            mpFillRect.anchorMin = Vector2.zero;
            mpFillRect.anchorMax = Vector2.one;
            mpFillRect.offsetMin = new Vector2(1f, 1f);
            mpFillRect.offsetMax = new Vector2(-1f, -1f);

            _heroMpBarFillImg = mpFillObj.GetComponent<Image>();
            _heroMpBarFillImg.color = new Color(0.26f, 0.84f, 0.34f, 1f);
            _heroMpBarFillImg.raycastTarget = false;

            // Subtle Ornate Horizontal Divider between Hero and Town slots
            GameObject divObj = new GameObject("DockDivider", typeof(RectTransform), typeof(Image));
            divObj.transform.SetParent(_portraitDockObj.transform, false);
            RectTransform divRect = divObj.GetComponent<RectTransform>();
            divRect.anchorMin = new Vector2(0.5f, 1f);
            divRect.anchorMax = new Vector2(0.5f, 1f);
            divRect.pivot = new Vector2(0.5f, 0.5f);
            divRect.anchoredPosition = new Vector2(0f, -104f);
            divRect.sizeDelta = new Vector2(72f, 3f);

            Image divImg = divObj.GetComponent<Image>();
            divImg.sprite = UI.MedievalUITheme.OrnateDividerSprite;
            divImg.color = UI.MedievalUITheme.BronzeMid;
            divImg.raycastTarget = false;

            // =========================================================
            // LOWER SLOT: TOWN PORTRAIT (74x74)
            // =========================================================
            GameObject townFrameObj = new GameObject("TownPortraitSlotFrame", typeof(RectTransform), typeof(Image));
            townFrameObj.transform.SetParent(_portraitDockObj.transform, false);
            RectTransform townFrameRect = townFrameObj.GetComponent<RectTransform>();
            townFrameRect.anchorMin = new Vector2(0.5f, 0f);
            townFrameRect.anchorMax = new Vector2(0.5f, 0f);
            townFrameRect.pivot = new Vector2(0.5f, 0f);
            townFrameRect.anchoredPosition = new Vector2(0f, 10f);
            townFrameRect.sizeDelta = new Vector2(78f, 78f);

            Image townFrameImg = townFrameObj.GetComponent<Image>();
            UI.MedievalUITheme.ApplyIronPanel(townFrameImg);
            townFrameImg.raycastTarget = true;

            _townHudFrameOutline = townFrameObj.AddComponent<Outline>();
            _townHudFrameOutline.effectColor = UI.MedievalUITheme.BronzeMid;
            _townHudFrameOutline.effectDistance = new Vector2(1.6f, -1.6f);

            GameObject townWellObj = new GameObject("TownInnerWell", typeof(RectTransform), typeof(Image));
            townWellObj.transform.SetParent(townFrameObj.transform, false);
            RectTransform townWellRect = townWellObj.GetComponent<RectTransform>();
            townWellRect.anchorMin = Vector2.zero;
            townWellRect.anchorMax = Vector2.one;
            townWellRect.offsetMin = new Vector2(3f, 3f);
            townWellRect.offsetMax = new Vector2(-3f, -3f);
            Image townWellImg = townWellObj.GetComponent<Image>();
            UI.MedievalUITheme.ApplyInnerWell(townWellImg);
            townWellImg.raycastTarget = false;

            GameObject townPortObj = new GameObject("TownPortraitImage", typeof(RectTransform), typeof(Image));
            townPortObj.transform.SetParent(townWellObj.transform, false);
            RectTransform townPortRect = townPortObj.GetComponent<RectTransform>();
            townPortRect.anchorMin = Vector2.zero;
            townPortRect.anchorMax = Vector2.one;
            townPortRect.offsetMin = Vector2.zero;
            townPortRect.offsetMax = Vector2.zero;
            _townHudPortraitImg = townPortObj.GetComponent<Image>();
            _townHudPortraitImg.sprite = UI.MedievalUITheme.GetTownPortraitSprite(Creatures.Faction.Haven);
            _townHudPortraitImg.preserveAspect = true;
            _townHudPortraitImg.raycastTarget = false;

            // Top-left Player Pennant Corner Indicator
            GameObject pennantObj = new GameObject("TownOwnerPennant", typeof(RectTransform), typeof(Image));
            pennantObj.transform.SetParent(townFrameObj.transform, false);
            RectTransform penRect = pennantObj.GetComponent<RectTransform>();
            penRect.anchorMin = new Vector2(0f, 1f);
            penRect.anchorMax = new Vector2(0f, 1f);
            penRect.pivot = new Vector2(0f, 1f);
            penRect.anchoredPosition = new Vector2(4f, -4f);
            penRect.sizeDelta = new Vector2(12f, 12f);
            _townHudOwnerPennantImg = pennantObj.GetComponent<Image>();
            _townHudOwnerPennantImg.color = new Color(0.20f, 0.56f, 0.96f, 1f);
            _townHudOwnerPennantImg.raycastTarget = false;
            Outline penOutline = pennantObj.AddComponent<Outline>();
            penOutline.effectColor = Color.black;
            penOutline.effectDistance = new Vector2(1f, -1f);

            // Bottom-right Town Build Status Badge
            GameObject badgeObj = new GameObject("TownBuildBadge", typeof(RectTransform), typeof(Image));
            badgeObj.transform.SetParent(townFrameObj.transform, false);
            RectTransform bRect = badgeObj.GetComponent<RectTransform>();
            bRect.anchorMin = new Vector2(1f, 0f);
            bRect.anchorMax = new Vector2(1f, 0f);
            bRect.pivot = new Vector2(1f, 0f);
            bRect.anchoredPosition = new Vector2(-4f, 4f);
            bRect.sizeDelta = new Vector2(18f, 18f);
            _townHudStatusBadgeImg = badgeObj.GetComponent<Image>();
            _townHudStatusBadgeImg.sprite = UI.MedievalUITheme.IconBuild;
            _townHudStatusBadgeImg.color = UI.MedievalUITheme.GoldHighlight;
            _townHudStatusBadgeImg.preserveAspect = true;
            _townHudStatusBadgeImg.raycastTarget = false;

            DockSlotPointerHandler townClick = townFrameObj.AddComponent<DockSlotPointerHandler>();
            townClick.Initialize(OnTownDockLeftClick, OnTownDockRightClick);
        }

        private List<TownData> GetFriendlyPlayerTowns(int playerIndex)
        {
            var list = new List<TownData>();
            var gdm = GameDataManager.GetOrCreateInstance();
            if (gdm != null && gdm.worldTowns != null)
            {
                for (int i = 0; i < gdm.worldTowns.Count; i++)
                {
                    TownData t = gdm.worldTowns[i];
                    if (t != null && t.ownerPlayerIndex == playerIndex)
                    {
                        list.Add(t);
                    }
                }
            }
            return list;
        }

        private void UpdateTownDockSlot(int activePlayerIndex)
        {
            if (_townHudPortraitImg == null) return;
            int localPlayer = GetLocalOrActivePlayerIndex();
            var friendlyTowns = GetFriendlyPlayerTowns(localPlayer);

            if (friendlyTowns.Count == 0)
            {
                _townHudPortraitImg.color = new Color(0.35f, 0.35f, 0.35f, 0.7f);
                if (_townHudOwnerPennantImg != null) _townHudOwnerPennantImg.gameObject.SetActive(false);
                if (_townHudStatusBadgeImg != null) _townHudStatusBadgeImg.gameObject.SetActive(false);
                return;
            }

            if (_focusedTownCycleIndex >= friendlyTowns.Count) _focusedTownCycleIndex = 0;
            TownData primaryTown = friendlyTowns[_focusedTownCycleIndex];

            _townHudPortraitImg.sprite = UI.MedievalUITheme.GetTownPortraitSprite(primaryTown.faction);
            _townHudPortraitImg.color = Color.white;

            if (_townHudOwnerPennantImg != null)
            {
                _townHudOwnerPennantImg.gameObject.SetActive(true);
                _townHudOwnerPennantImg.color = localPlayer == 2
                    ? new Color(0.86f, 0.24f, 0.24f, 1f)
                    : new Color(0.20f, 0.56f, 0.96f, 1f);
            }

            if (_townHudStatusBadgeImg != null)
            {
                _townHudStatusBadgeImg.gameObject.SetActive(true);
                _townHudStatusBadgeImg.color = UI.MedievalUITheme.GoldHighlight;
            }
        }

        private static void NeutralizeLegacyHeroClickables(GameObject root)
        {
            if (root == null) return;

            Button[] buttons = root.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                Button b = buttons[i];
                if (b == null) continue;
                b.onClick.RemoveAllListeners();
                int persistentCount = b.onClick.GetPersistentEventCount();
                for (int p = 0; p < persistentCount; p++)
                {
                    b.onClick.SetPersistentListenerState(p, UnityEngine.Events.UnityEventCallState.Off);
                }
                b.interactable = false;
                b.enabled = false;
            }

            EventTrigger[] triggers = root.GetComponentsInChildren<EventTrigger>(true);
            for (int i = 0; i < triggers.Length; i++)
            {
                EventTrigger et = triggers[i];
                if (et == null) continue;
                if (et.triggers != null) et.triggers.Clear();
                et.enabled = false;
            }

            Graphic[] graphics = root.GetComponentsInChildren<Graphic>(true);
            for (int i = 0; i < graphics.Length; i++)
            {
                if (graphics[i] != null) graphics[i].raycastTarget = false;
            }
        }

        private void OnHeroDockLeftClick()
        {
            float now = Time.unscaledTime;
            bool isDoubleClick = (now - _lastHeroSlotClickTime) < 0.35f;
            _lastHeroSlotClickTime = now;

            if (isDoubleClick)
            {
                OnHeroHUDClicked();
                return;
            }

            WorldHero activeHero = GetActiveWorldHero();
            if (activeHero != null)
            {
                WorldCameraController camController = FindFirstObjectByType<WorldCameraController>();
                if (camController != null)
                {
                    camController.FocusOnWorldPoint(activeHero.transform.position, snap: false);
                }
                else
                {
                    FocusCameraOnActiveHero();
                }
            }
        }

        private void OnHeroDockRightClick()
        {
            OnHeroHUDClicked();
        }

        private void OnTownDockLeftClick()
        {
            int localPlayer = GetLocalOrActivePlayerIndex();
            var friendlyTowns = GetFriendlyPlayerTowns(localPlayer);
            if (friendlyTowns.Count == 0) return;

            float now = Time.unscaledTime;
            bool isDoubleClick = (now - _lastTownSlotClickTime) < 0.35f;
            _lastTownSlotClickTime = now;

            if (!isDoubleClick && friendlyTowns.Count > 1)
            {
                _focusedTownCycleIndex = (_focusedTownCycleIndex + 1) % friendlyTowns.Count;
            }
            if (_focusedTownCycleIndex >= friendlyTowns.Count) _focusedTownCycleIndex = 0;

            TownData targetTown = friendlyTowns[_focusedTownCycleIndex];
            UpdateTownDockSlot(localPlayer);

            if (isDoubleClick)
            {
                WorldTown matchedWorldTown = FindWorldTownForData(targetTown);
                OpenFriendlyTownScreen(targetTown, matchedWorldTown);
                return;
            }

            FocusCameraOnTown(targetTown);
        }

        private void OnTownDockRightClick()
        {
            int localPlayer = GetLocalOrActivePlayerIndex();
            var friendlyTowns = GetFriendlyPlayerTowns(localPlayer);
            if (friendlyTowns.Count == 0) return;

            if (_focusedTownCycleIndex >= friendlyTowns.Count) _focusedTownCycleIndex = 0;
            TownData targetTown = friendlyTowns[_focusedTownCycleIndex];
            WorldTown matchedWorldTown = FindWorldTownForData(targetTown);
            OpenFriendlyTownScreen(targetTown, matchedWorldTown);
        }

        private WorldTown FindWorldTownForData(TownData townData)
        {
            if (townData == null) return null;
            WorldTown[] towns = FindObjectsByType<WorldTown>(FindObjectsSortMode.None);
            foreach (var t in towns)
            {
                if (t == null) continue;
                if ((!string.IsNullOrEmpty(townData.townId) && t.TownId == townData.townId) || t.GridPosition == townData.gridPosition)
                {
                    return t;
                }
            }
            return null;
        }

        private void FocusCameraOnTown(TownData townData)
        {
            if (townData == null) return;
            if (_gridManager == null) _gridManager = FindFirstObjectByType<WorldGridManager>();
            Vector3 worldPos = _gridManager != null
                ? _gridManager.GridToWorldPosition(townData.gridPosition)
                : new Vector3(townData.gridPosition.x * 1.2f, 0.10f, townData.gridPosition.y * 1.2f);

            WorldCameraController camController = FindFirstObjectByType<WorldCameraController>();
            if (camController != null)
            {
                camController.FocusOnWorldPoint(worldPos, snap: false);
            }
        }

        private class DockSlotPointerHandler : MonoBehaviour, IPointerClickHandler
        {
            private System.Action _onLeftClick;
            private System.Action _onRightClick;

            public void Initialize(System.Action onLeftClick, System.Action onRightClick)
            {
                _onLeftClick = onLeftClick;
                _onRightClick = onRightClick;
            }

            public void OnPointerClick(PointerEventData eventData)
            {
                if (eventData.button == PointerEventData.InputButton.Left)
                {
                    _onLeftClick?.Invoke();
                }
                else if (eventData.button == PointerEventData.InputButton.Right)
                {
                    _onRightClick?.Invoke();
                }
            }
        }

        private void UpdateHeroHUDFrameHighlight(int activePlayerIndex)
        {
            if (_heroHudFrameObj == null || _heroHudFrameOutline == null) return;

            var net = Network.GameNetManager.Instance;
            bool isSelectedAndMyTurn = (net == null || net.IsMyTurn()) && (_activeHero == null || _activeHero.PlayerIndex == activePlayerIndex);

            if (isSelectedAndMyTurn)
            {
                _heroHudFrameOutline.enabled = true;
                _heroHudFrameOutline.effectColor = UI.MedievalUITheme.GoldHighlight;
                if (_heroHudOuterFrameImg != null)
                {
                    _heroHudOuterFrameImg.color = new Color(1.12f, 1.05f, 0.90f, 1f);
                }
            }
            else
            {
                _heroHudFrameOutline.enabled = true;
                _heroHudFrameOutline.effectColor = UI.MedievalUITheme.BronzeDark;
                if (_heroHudOuterFrameImg != null)
                {
                    _heroHudOuterFrameImg.color = new Color(0.82f, 0.78f, 0.72f, 0.95f);
                }
            }
        }

        /// <summary>
        /// Called when clicking the HUD Hero Portrait icon in the bottom-left corner.
        /// Opens the Hero Character Sheet window!
        /// </summary>
        public void OnHeroHUDClicked()
        {
            Debug.Log("[WorldMapManager] Hero HUD Button Clicked!");
            var manager = GameDataManager.GetOrCreateInstance();
            var hData = manager != null ? manager.GetActiveHero() : null;
            var sheet = HeroCharacterSheetUI.GetOrCreateInstance();
            if (hData != null && sheet != null)
            {
                sheet.ShowWindow(hData);
            }
        }

        private float _lastEndTurnTime = 0f;

        /// <summary>
        /// Executes Hotseat Turn Switching between Player 1 & Player 2.
        /// </summary>
        public void OnEndTurnClicked()
        {
            var net = Network.GameNetManager.GetOrCreateInstance();
            if (net != null && !net.IsMyTurn()) return;
            if (_activeHero != null && _activeHero.IsMoving) return; // Cannot skip day while hero is moving!
            if (Time.time - _lastEndTurnTime < 0.5f) return; // Debounce to prevent double-click skips!
            _lastEndTurnTime = Time.time;

            // Clear any projected path trail on day skip/end turn
            InvalidatePathQueryLookups();
            ClearSelectedPathState();

            // Clear temporary QuickSave when turn ends/advances
            SaveSystem.ClearQuickSave();

            // In Multiplayer Client mode, request Host to process turn switch
            if (net != null && net.CurrentMode == Network.NetGameMode.Client)
            {
                net.RequestEndTurn();
                return;
            }

            var manager = GameDataManager.GetOrCreateInstance();
            if (manager == null) return;

            if (net != null && net.CurrentMode == Network.NetGameMode.Host && manager.activePlayerIndex != 1)
            {
                return;
            }

            if (manager.activePlayerIndex == 1)
            {
                // Persist current player's explored fog before turn switch
                WorldFogOfWarManager.Instance?.SyncExploredToGameData();

                // Switch to Player 2 (do NOT mutate base maxMovementPoints so Logistics never compounds)
                manager.activePlayerIndex = 2;
                manager.ResetHeroMovement(manager.player2Hero);

                FocusCameraOnActiveHero();
                UpdateUI();
                WorldFogOfWarManager.GetOrCreateInstance().RefreshFogOfWar();

                var announce = UI.TurnAnnouncementUI.Instance;
                if (announce == null)
                {
                    GameObject aObj = new GameObject("TurnAnnouncementUI");
                    announce = aObj.AddComponent<UI.TurnAnnouncementUI>();
                }
                announce.AnnounceTurn(2, manager.currentDay);

                Debug.Log($"[WorldMapManager] Hotseat Turn Switched to Player 2!");
            }
            else
            {
                // Persist current player's explored fog before turn switch
                WorldFogOfWarManager.Instance?.SyncExploredToGameData();

                // Advance Day & Process Daily Income (once, inside ProcessDaySkip) for Both Players
                manager.ProcessDaySkip();

                // Switch to Player 1 (do NOT mutate base maxMovementPoints so Logistics never compounds)
                manager.activePlayerIndex = 1;
                manager.ResetHeroMovement(manager.player1Hero);

                FocusCameraOnActiveHero();
                UpdateUI();
                WorldFogOfWarManager.GetOrCreateInstance().RefreshFogOfWar();

                var announce = UI.TurnAnnouncementUI.Instance;
                if (announce == null)
                {
                    GameObject aObj = new GameObject("TurnAnnouncementUI");
                    announce = aObj.AddComponent<UI.TurnAnnouncementUI>();
                }
                announce.AnnounceTurn(1, manager.currentDay);

                Debug.Log($"[WorldMapManager] End Turn: Advanced to Day {manager.currentDay}! Switched turn to Player 1.");
            }

            // Broadcast turn state to all network clients
            net?.BroadcastTurnToAll();
        }

        public WorldHero GetActiveWorldHero()
        {
            var manager = GameDataManager.GetOrCreateInstance();
            var net = Network.GameNetManager.Instance;
            int targetPlayer = (net != null && (net.IsConnected || net.CurrentMode == Network.NetGameMode.Client)) ? net.LocalPlayerIndex : (manager != null ? manager.activePlayerIndex : 1);

            if (_activeHero != null && _activeHero.PlayerIndex == targetPlayer)
            {
                return _activeHero;
            }

            var reg = WorldEntityRegistry.GetOrCreateInstance();
            reg.EnsureSceneSyncedOnce();
            WorldHero found = reg.FindHeroByPlayer(targetPlayer);
            if (found != null)
            {
                _activeHero = found;
                return _activeHero;
            }
            if (_activeHero == null && reg.Heroes.Count > 0)
            {
                _activeHero = reg.Heroes[0];
            }
            return _activeHero;
        }

        public void FocusCameraOnActiveHero()
        {
            var manager = GameDataManager.GetOrCreateInstance();
            if (manager == null) return;

            var net = Network.GameNetManager.Instance;
            int targetPlayer = (net != null && (net.IsConnected || net.CurrentMode == Network.NetGameMode.Client)) ? net.LocalPlayerIndex : manager.activePlayerIndex;

            var reg = WorldEntityRegistry.GetOrCreateInstance();
            reg.EnsureSceneSyncedOnce();
            WorldHero h = reg.FindHeroByPlayer(targetPlayer);
            if (h != null)
            {
                _activeHero = h;

                if (_cachedCameraController == null) _cachedCameraController = FindFirstObjectByType<WorldCameraController>();
                if (_cachedCameraController == null && Camera.main != null)
                {
                    _cachedCameraController = Camera.main.gameObject.AddComponent<WorldCameraController>();
                }
                if (_cachedCameraController != null)
                {
                    _cachedCameraController.SetTargetHero(h.transform, snap: true);
                }
                else if (Camera.main != null)
                {
                    Vector3 targetCam = h.transform.position;
                    targetCam.y = Camera.main.transform.position.y;
                    targetCam.z = h.transform.position.z - 6f;
                    Camera.main.transform.position = targetCam;
                }
                Debug.Log($"[WorldMapManager] Camera focused on Player {targetPlayer} Hero '{h.name}' at position {h.transform.position} (Grid: {h.GridPosition})!");
            }
        }

        public void QuitGame()
        {
            Debug.Log("[WorldMapManager] Quitting application...");
            Network.GameNetManager.Instance?.StopNetworking();
            #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
            #else
            Application.Quit();
            #endif
        }

        private void CreateWorldUI()
        {
            if (_uiCanvas != null) return;
            _uiCanvas = new GameObject("WorldUI_Canvas");
            Canvas canvas = _uiCanvas.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _uiCanvas.AddComponent<CanvasScaler>();
            _uiCanvas.AddComponent<GraphicRaycaster>();
        }
        #endregion
    }
}
