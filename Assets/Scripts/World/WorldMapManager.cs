using System.Collections.Generic;
using UnityEngine;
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
        private int _lastUiPlayer = -1;
        private int _lastUiDay = -1;
        private int _lastUiGold = int.MinValue;
        private int _lastUiWood = int.MinValue;
        private int _lastUiOre = int.MinValue;
        private int _lastUiGems = int.MinValue;
        private float _lastUiHeroMp = -1f;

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

            if (endTurnButton != null)
            {
                endTurnButton.onClick.RemoveAllListeners();
                endTurnButton.onClick.AddListener(OnEndTurnClicked);
            }

            if (heroHUDButton != null)
            {
                heroHUDButton.onClick.RemoveAllListeners();
                heroHUDButton.onClick.AddListener(OnHeroHUDClicked);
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

                    WorldMonsterStack[] monsters = FindObjectsByType<WorldMonsterStack>(FindObjectsSortMode.None);
                    foreach (var m in monsters)
                    {
                        if (m != null && m.GridPosition == monsterPos)
                        {
                            Debug.Log($"[WorldMapManager] Defeated monster stack at {m.GridPosition} removed from World Map!");
                            Destroy(m.gameObject);
                            break;
                        }
                    }

                    // Auto-claim any mines or collect pickable resources adjacent to or guarded by the defeated monster!
                    WorldMine[] mines = FindObjectsByType<WorldMine>(FindObjectsSortMode.None);
                    foreach (var mine in mines)
                    {
                        if (mine != null && (mine.GridPosition == monsterPos || Vector2Int.Distance(mine.GridPosition, monsterPos) <= 1.5f))
                        {
                            mine.ClaimMine(manager.activePlayerIndex);
                        }
                    }
                    UI.ResourceBarUI.Instance?.InvalidateMineCache();

                    WorldResourcePickable[] pickables = FindObjectsByType<WorldResourcePickable>(FindObjectsSortMode.None);
                    foreach (var p in pickables)
                    {
                        if (p != null && (p.GridPosition == monsterPos || Vector2Int.Distance(p.GridPosition, monsterPos) <= 1.5f))
                        {
                            p.Collect(manager.activePlayerIndex);
                        }
                    }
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

            // Block 3D world raycasting if mouse is over UI elements!
            if (UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
            {
                return;
            }

            Vector2 mousePos = Mouse.current.position.ReadValue();
            Ray ray = Camera.main.ScreenPointToRay(mousePos);

            // Right-Click to inspect or cancel selected path
            if (Mouse.current.rightButton.wasPressedThisFrame)
            {
                if (Physics.Raycast(ray, out RaycastHit rHit))
                {
                    WorldHero hero = rHit.collider.GetComponentInParent<WorldHero>() ?? rHit.collider.GetComponent<WorldHero>();
                    WorldTile tile = rHit.collider.GetComponentInParent<WorldTile>() ?? rHit.collider.GetComponent<WorldTile>();

                    if (hero == null && tile != null)
                    {
                        WorldHero[] allHeroes = FindObjectsByType<WorldHero>(FindObjectsSortMode.None);
                        foreach (var h in allHeroes)
                        {
                            if (h != null && h.GridPosition == tile.GridPosition)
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

                    WorldMonsterStack monster = rHit.collider.GetComponentInParent<WorldMonsterStack>() ?? rHit.collider.GetComponent<WorldMonsterStack>();
                    if (monster != null)
                    {
                        var inspection = MonsterInspectionUI.GetOrCreateInstance();
                        if (inspection != null) inspection.ShowWindow(monster);
                        return;
                    }
                }

                // Deselect current path or interrupt active hero movement on right click!
                if (_activeHero != null && _activeHero.IsMoving)
                {
                    _activeHero.StopMovement();
                }

                ClearPathHighlight();
                _selectedTargetPos = new Vector2Int(-1, -1);
                _selectedPath = null;
            }

            if (_activeHero == null || _activeHero.IsMoving || _gridManager == null) return;

            // Left-Click for 2-Step Path Selection & Confirmation (HoMM Classic Style!)
            if (Mouse.current.leftButton.wasPressedThisFrame)
            {
                if (Physics.Raycast(ray, out RaycastHit hit))
                {
                    WorldTile tile = hit.collider.GetComponentInParent<WorldTile>() ?? hit.collider.GetComponent<WorldTile>();
                    WorldMonsterStack targetMonster = hit.collider.GetComponentInParent<WorldMonsterStack>() ?? hit.collider.GetComponent<WorldMonsterStack>();
                    WorldHero targetHero = hit.collider.GetComponentInParent<WorldHero>() ?? hit.collider.GetComponent<WorldHero>();
                    WorldTreasureChest targetChest = hit.collider.GetComponentInParent<WorldTreasureChest>() ?? hit.collider.GetComponent<WorldTreasureChest>();
                    WorldResourcePickable targetPickable = hit.collider.GetComponentInParent<WorldResourcePickable>() ?? hit.collider.GetComponent<WorldResourcePickable>();
                    WorldMine targetMine = hit.collider.GetComponentInParent<WorldMine>() ?? hit.collider.GetComponent<WorldMine>();
                    WorldTown targetTown = hit.collider.GetComponentInParent<WorldTown>() ?? hit.collider.GetComponent<WorldTown>();
                    WorldAdventureDwelling targetDwelling = hit.collider.GetComponentInParent<WorldAdventureDwelling>() ?? hit.collider.GetComponent<WorldAdventureDwelling>();
                    WorldSpellShrine targetShrine = hit.collider.GetComponentInParent<WorldSpellShrine>() ?? hit.collider.GetComponent<WorldSpellShrine>();

                    Vector2Int targetPos = new Vector2Int(-1, -1);
                    if (targetMonster != null) targetPos = targetMonster.GridPosition;
                    else if (targetHero != null && targetHero != _activeHero) targetPos = targetHero.GridPosition;
                    else if (targetChest != null) targetPos = targetChest.GridPosition;
                    else if (targetPickable != null) targetPos = targetPickable.GridPosition;
                    else if (targetMine != null) targetPos = targetMine.GridPosition;
                    else if (targetTown != null) targetPos = targetTown.EntrancePosition;
                    else if (targetDwelling != null) targetPos = targetDwelling.GridPosition;
                    else if (targetShrine != null) targetPos = targetShrine.GridPosition;
                    else if (tile != null) targetPos = tile.GridPosition;
                    else if (_gridManager != null)
                    {
                        Vector2Int hitGrid = _gridManager.WorldToGridPosition(hit.point);
                        if (_gridManager.IsValidGridPosition(hitGrid))
                        {
                            targetPos = hitGrid;
                        }
                    }

                    if (targetPos != new Vector2Int(-1, -1) && targetPos != _activeHero.GridPosition)
                    {
                        // Dismiss right-click tooltip if active
                        var infoUI = UI.WorldObjectInfoUI.Instance;
                        if (infoUI != null && infoUI.IsShowing) infoUI.HideInfo();

                        // 2nd Click on SAME target tile -> CONFIRM & EXECUTE MOVEMENT!
                        if (targetPos == _selectedTargetPos && _selectedPath != null && _selectedPath.Count > 1)
                        {
                            List<Vector2Int> candidatePath = new List<Vector2Int>(_selectedPath);
                            ClearPathHighlight();
                            _selectedTargetPos = new Vector2Int(-1, -1);
                            _selectedPath = null;

                            List<Vector2Int> executablePath = BuildExecutableMovePath(_activeHero, candidatePath, out float plannedRemainingMp);
                            if (executablePath.Count > 1)
                            {
                                Network.GameNetManager.GetOrCreateInstance().BroadcastHeroMove(_activeHero.PlayerIndex, executablePath, plannedRemainingMp);

                                var camController = FindFirstObjectByType<WorldCameraController>();
                                if (camController != null)
                                {
                                    camController.FollowHeroSmooth(_activeHero.transform);
                                }

                                StartCoroutine(_activeHero.MoveAlongPathCoroutine(executablePath, () => {
                                    UpdateUI();
                                    CheckTileEncounter(_activeHero.GridPosition);
                                }));
                            }
                        }
                        // 1st Click on NEW target tile -> PROJECT PATH PREVIEW!
                        else
                        {
                            _selectedTargetPos = targetPos;
                            _selectedPath = _gridManager.FindPath(_activeHero.GridPosition, targetPos);
                            HighlightCurrentPath(_selectedPath);
                        }
                    }
                    else
                    {
                        ClearPathHighlight();
                        _selectedTargetPos = new Vector2Int(-1, -1);
                        _selectedPath = null;

                        var infoUI = UI.WorldObjectInfoUI.Instance;
                        if (infoUI != null && infoUI.IsShowing) infoUI.HideInfo();
                    }
                }
            }
            // Right-Click for World Object Description Modal (HoMM Classic Style!)
            else if (Mouse.current.rightButton.wasPressedThisFrame)
            {
                var infoUI = UI.WorldObjectInfoUI.GetOrCreateInstance();
                if (infoUI != null && infoUI.IsShowing)
                {
                    infoUI.HideInfo();
                }
                else if (Physics.Raycast(ray, out RaycastHit hit))
                {
                    GameObject hitObj = hit.collider.gameObject;
                    WorldObjectInfo.GetObjectInfo(hitObj, out string title, out string desc, out Sprite icon, out Color accentColor);

                    if (infoUI != null)
                    {
                        infoUI.ShowInfo(title, desc, icon, accentColor);
                    }
                }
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
            executable.Add(hero.GridPosition);

            int startIndex = (candidatePath[0] == hero.GridPosition) ? 1 : 0;
            for (int i = startIndex; i < candidatePath.Count; i++)
            {
                Vector2Int node = candidatePath[i];
                WorldTile tile = _gridManager.GetTileAt(node);
                if (tile == null || !tile.IsPassable) break;

                float mpCost = tile.MovementCost;
                if (remainingMp < mpCost) break;

                remainingMp = Mathf.Max(0f, remainingMp - mpCost);
                executable.Add(node);

                if (WillTileStopMovement(node))
                {
                    break;
                }
            }

            finalRemainingMp = remainingMp;
            return executable;
        }

        private bool WillTileStopMovement(Vector2Int pos)
        {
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
            WorldMonsterStack[] monsterStacks = FindObjectsByType<WorldMonsterStack>(FindObjectsSortMode.None);
            foreach (var monster in monsterStacks)
            {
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

        public bool CheckTileEncounter(Vector2Int heroPos)
        {
            var net = Network.GameNetManager.Instance;
            if (net != null && !net.IsMyTurn())
            {
                // In Multiplayer, remote players must not trigger encounters or scene transitions during opponent's turn
                return false;
            }

            var manager = GameDataManager.GetOrCreateInstance();

            // 0. Check PvP Hero vs Hero encounter
            if (manager != null)
            {
                WorldHero[] heroes = FindObjectsByType<WorldHero>(FindObjectsSortMode.None);
                foreach (var h in heroes)
                {
                    if (h != null && h.PlayerIndex != manager.activePlayerIndex && (h.GridPosition == heroPos || (_selectedTargetPos == h.GridPosition && Vector2Int.Distance(h.GridPosition, heroPos) <= 1.5f)))
                    {
                        TriggerPvPBattleEncounter(h);
                        return true; // PvP Battle triggered!
                    }
                }
            }

            // 1. Check direct monster stack encounters (Must step directly onto monster stack tile!)
            WorldMonsterStack[] monsters = FindObjectsByType<WorldMonsterStack>(FindObjectsSortMode.None);
            foreach (var m in monsters)
            {
                if (m != null && m.Count > 0 && m.GridPosition == heroPos)
                {
                    TriggerBattleEncounter(m);
                    return true; // Battle triggered!
                }
            }

            // 2. Check pickable resources (Must step on resource tile)
            WorldResourcePickable[] pickables = FindObjectsByType<WorldResourcePickable>(FindObjectsSortMode.None);
            foreach (var p in pickables)
            {
                if (p != null && p.GridPosition == heroPos)
                {
                    if (CheckGuardedInteraction(p.GridPosition, out var guardMonster))
                    {
                        Debug.Log($"[WorldMapManager] Resource at {p.GridPosition} is guarded by monster at {guardMonster.GridPosition}! Triggering battle!");
                        TriggerBattleEncounter(guardMonster);
                        return true; // Battle triggered!
                    }
                    else
                    {
                        p.Collect(manager != null ? manager.activePlayerIndex : 1);
                        return true; // Resource collected -> stop movement at this tile!
                    }
                }
            }

            // 3. Check mines / factories (Must step on mine tile)
            WorldMine[] mines = FindObjectsByType<WorldMine>(FindObjectsSortMode.None);
            foreach (var mine in mines)
            {
                if (mine != null && mine.GridPosition == heroPos)
                {
                    if (CheckGuardedInteraction(mine.GridPosition, out var guardMonster))
                    {
                        Debug.Log($"[WorldMapManager] Mine at {mine.GridPosition} is guarded by monster at {guardMonster.GridPosition}! Triggering battle!");
                        TriggerBattleEncounter(guardMonster);
                        return true; // Battle triggered!
                    }
                    else
                    {
                        mine.ClaimMine(manager != null ? manager.activePlayerIndex : 1);
                        UI.ResourceBarUI.Instance?.InvalidateMineCache();
                        UpdateUI();
                        return true; // Mine claimed -> stop movement at this tile!
                    }
                }
            }

            // 4. Check treasure chests (Must step on chest tile)
            WorldTreasureChest[] chests = FindObjectsByType<WorldTreasureChest>(FindObjectsSortMode.None);
            foreach (var chest in chests)
            {
                if (chest != null && chest.GridPosition == heroPos)
                {
                    if (CheckGuardedInteraction(chest.GridPosition, out var guardMonster))
                    {
                        Debug.Log($"[WorldMapManager] Treasure Chest at {chest.GridPosition} is guarded by monster at {guardMonster.GridPosition}! Triggering battle!");
                        TriggerBattleEncounter(guardMonster);
                        return true; // Battle triggered!
                    }
                    else
                    {
                        HeroData heroData = _activeHero != null ? _activeHero.Data : GameDataManager.GetOrCreateInstance().player1Hero;
                        chest.Interact(heroData);
                        return true; // Chest opened -> stop movement at this tile!
                    }
                }
            }

            // 5. Check Magic Shrines (Must step on shrine tile)
            WorldSpellShrine[] shrines = FindObjectsByType<WorldSpellShrine>(FindObjectsSortMode.None);
            foreach (var shrine in shrines)
            {
                if (shrine != null && shrine.GridPosition == heroPos)
                {
                    if (CheckGuardedInteraction(shrine.GridPosition, out var guardMonster))
                    {
                        Debug.Log($"[WorldMapManager] Magic Shrine at {shrine.GridPosition} is guarded by monster at {guardMonster.GridPosition}! Triggering battle!");
                        TriggerBattleEncounter(guardMonster);
                        return true; // Battle triggered!
                    }
                    else
                    {
                        HeroData heroData = _activeHero != null ? _activeHero.Data : GameDataManager.GetOrCreateInstance().player1Hero;
                        shrine.Interact(heroData);
                        return true; // Shrine visited -> stop movement at this tile!
                    }
                }
            }

            // 6. Check Towns (Must step on town entrance tile directly below the town or town tile)
            WorldTown[] towns = FindObjectsByType<WorldTown>(FindObjectsSortMode.None);
            foreach (var town in towns)
            {
                if (town != null && (town.EntrancePosition == heroPos || town.GridPosition == heroPos))
                {
                    HeroData heroData = _activeHero != null ? _activeHero.Data : (manager != null ? manager.GetActiveHero() : null);
                    town.Interact(heroData);
                    return true; // Town entered -> stop movement at this tile!
                }
            }

            // 7. Check Adventure Dwellings (Must step on dwelling tile)
            WorldAdventureDwelling[] dwellings = FindObjectsByType<WorldAdventureDwelling>(FindObjectsSortMode.None);
            foreach (var dw in dwellings)
            {
                if (dw != null && dw.GridPosition == heroPos)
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

        private void HighlightCurrentPath(List<Vector2Int> path)
        {
            ClearPathHighlight();
            _currentPath = path;

            HeroData data = _activeHero != null ? _activeHero.Data : null;
            float remainingMP = data != null ? data.currentMovementPoints : 15f;
            float accumulatedCost = 0f;
            bool encounterTriggeredInPath = false;

            for (int i = 1; i < path.Count; i++)
            {
                Vector2Int pos = path[i];
                WorldTile tile = _gridManager.GetTileAt(pos);
                if (tile != null)
                {
                    accumulatedCost += tile.MovementCost;
                    bool inRange = accumulatedCost <= remainingMP;

                    if (IsEncounterTile(pos))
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
                        state = PathTileState.ReachableSafe; // Green
                    }

                    tile.HighlightAsPath(state);
                }
            }
        }

        private void ClearPathHighlight()
        {
            if (_currentPath != null)
            {
                foreach (var pos in _currentPath)
                {
                    WorldTile tile = _gridManager.GetTileAt(pos);
                    if (tile != null) tile.ResetHighlight();
                }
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
                    heroInfoText.text = $"P{manager.activePlayerIndex} MP: {h.currentMovementPoints:F1} / {h.maxMovementPoints:F1}";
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

                // Fill Radial Ring for Hero Movement Points progress
                if (movementProgressImage != null && h != null && h.maxMovementPoints > 0)
                {
                    movementProgressImage.type = Image.Type.Filled;
                    movementProgressImage.fillAmount = Mathf.Clamp01(h.currentMovementPoints / h.maxMovementPoints);
                }

                // Update HUD Portrait Image & Medieval Square Frame in bottom-left corner
                if (heroHUDPortraitImage != null && h != null)
                {
                    EnsureHeroHUDPortraitFrame();
                    Sprite resolvedPortrait = UI.MedievalUITheme.GetHeroPortraitOrDefault(h.heroPortrait, h.faction);
                    if (resolvedPortrait != null)
                    {
                        heroHUDPortraitImage.sprite = resolvedPortrait;
                        heroHUDPortraitImage.color = Color.white;
                    }
                    heroHUDPortraitImage.preserveAspect = true;
                    UpdateHeroHUDFrameHighlight(manager.activePlayerIndex);
                }
            }
        }

        /// <summary>
        /// Wraps the bottom-left World HUD Hero Portrait in a slightly larger (+14 px per side)
        /// medieval square frame (ornate bronze/iron outer border + recessed dark inner well)
        /// at runtime without modifying the .unity scene file.
        /// </summary>
        private void EnsureHeroHUDPortraitFrame()
        {
            if (heroHUDPortraitImage == null) return;
            if (_heroHudFrameObj != null) return;

            RectTransform portRect = heroHUDPortraitImage.rectTransform;
            RectTransform parentRect = portRect.parent as RectTransform;
            if (parentRect == null) return;

            Canvas.ForceUpdateCanvases();
            heroHUDPortraitImage.preserveAspect = true;

            float rawW = portRect.rect.width > 8f ? portRect.rect.width : (portRect.sizeDelta.x > 8f ? portRect.sizeDelta.x : 88f);
            float rawH = portRect.rect.height > 8f ? portRect.rect.height : (portRect.sizeDelta.y > 8f ? portRect.sizeDelta.y : 88f);
            float innerSquare = Mathf.Max(rawW, rawH);
            const float marginPerSide = 14f; // +14 px larger than portrait on every side
            float outerSquare = innerSquare + (marginPerSide * 2f);

            // Compute portrait center in parent local coordinates so sibling radial rings / buttons stay aligned
            Vector3 worldCenter = portRect.TransformPoint(portRect.rect.center);
            Vector3 localCenter = parentRect.InverseTransformPoint(worldCenter);

            // If portrait sits flush against bottom-left screen edge (< marginPerSide), nudge gently inward so border never clips off-screen
            Rect pBounds = parentRect.rect;
            if (pBounds.width > outerSquare && pBounds.height > outerSquare)
            {
                float minX = pBounds.xMin + (outerSquare * 0.5f) + 6f;
                float minY = pBounds.yMin + (outerSquare * 0.5f) + 6f;
                float shiftX = localCenter.x < minX ? (minX - localCenter.x) : 0f;
                float shiftY = localCenter.y < minY ? (minY - localCenter.y) : 0f;
                if (shiftX > 0.5f || shiftY > 0.5f)
                {
                    portRect.localPosition += new Vector3(shiftX, shiftY, 0f);
                    localCenter += new Vector3(shiftX, shiftY, 0f);
                }
            }

            _heroHudFrameObj = new GameObject("HeroHUDMedievalSquareFrame", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Shadow));
            _heroHudFrameObj.transform.SetParent(parentRect, false);
            // Place directly behind heroHUDPortraitImage so portrait renders cleanly inside the inner well
            _heroHudFrameObj.transform.SetSiblingIndex(portRect.GetSiblingIndex());

            RectTransform frameRect = _heroHudFrameObj.GetComponent<RectTransform>();
            frameRect.anchorMin = new Vector2(0.5f, 0.5f);
            frameRect.anchorMax = new Vector2(0.5f, 0.5f);
            frameRect.pivot = new Vector2(0.5f, 0.5f);
            frameRect.localPosition = localCenter;
            frameRect.sizeDelta = new Vector2(outerSquare, outerSquare);

            _heroHudOuterFrameImg = _heroHudFrameObj.GetComponent<Image>();
            UI.MedievalUITheme.ApplyIronPanel(_heroHudOuterFrameImg);

            Shadow frameShadow = _heroHudFrameObj.GetComponent<Shadow>();
            frameShadow.effectColor = new Color(0f, 0f, 0f, 0.82f);
            frameShadow.effectDistance = new Vector2(4f, -5f);

            _heroHudFrameOutline = _heroHudFrameObj.AddComponent<Outline>();
            _heroHudFrameOutline.effectColor = UI.MedievalUITheme.GoldHighlight;
            _heroHudFrameOutline.effectDistance = new Vector2(2.2f, -2.2f);

            // Clicking the outer frame rim also opens the Hero Character Sheet seamlessly
            Button frameBtn = _heroHudFrameObj.GetComponent<Button>();
            frameBtn.transition = Selectable.Transition.None;
            frameBtn.onClick.AddListener(OnHeroHUDClicked);

            // Recessed Dark Inner-Well Square Backing (inset 7px inside outer bronze/iron border)
            GameObject innerWellObj = new GameObject("InnerPortraitWell", typeof(RectTransform), typeof(Image));
            innerWellObj.transform.SetParent(_heroHudFrameObj.transform, false);
            RectTransform wellRect = innerWellObj.GetComponent<RectTransform>();
            wellRect.anchorMin = Vector2.zero;
            wellRect.anchorMax = Vector2.one;
            wellRect.offsetMin = new Vector2(7f, 7f);
            wellRect.offsetMax = new Vector2(-7f, -7f);

            Image wellImg = innerWellObj.GetComponent<Image>();
            UI.MedievalUITheme.ApplyInnerWell(wellImg);
            wellImg.raycastTarget = false;

            // Ensure heroHUDButton still works even if heroHUDButton wasn't wired on heroHUDPortraitImage
            if (heroHUDButton == null)
            {
                Button existingPortBtn = heroHUDPortraitImage.GetComponent<Button>() ?? heroHUDPortraitImage.GetComponentInParent<Button>();
                if (existingPortBtn == null)
                {
                    heroHUDButton = heroHUDPortraitImage.gameObject.AddComponent<Button>();
                    heroHUDButton.onClick.AddListener(OnHeroHUDClicked);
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
            ClearPathHighlight();
            _selectedTargetPos = new Vector2Int(-1, -1);
            _selectedPath = null;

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
                // Switch to Player 2
                manager.activePlayerIndex = 2;
                manager.player2Hero.maxMovementPoints = manager.player2Hero.GetEffectiveMaxMovementPoints();
                manager.player2Hero.currentMovementPoints = manager.player2Hero.maxMovementPoints;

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
                // Advance Day & Process Daily Income (once, inside ProcessDaySkip) for Both Players
                manager.ProcessDaySkip();

                // Switch to Player 1
                manager.activePlayerIndex = 1;
                manager.player1Hero.maxMovementPoints = manager.player1Hero.GetEffectiveMaxMovementPoints();
                manager.player1Hero.currentMovementPoints = manager.player1Hero.maxMovementPoints;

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

            WorldHero[] heroes = FindObjectsByType<WorldHero>(FindObjectsSortMode.None);
            foreach (var h in heroes)
            {
                if (h != null && h.PlayerIndex == targetPlayer)
                {
                    _activeHero = h;
                    return _activeHero;
                }
            }
            if (_activeHero == null && heroes.Length > 0)
            {
                _activeHero = heroes[0];
            }
            return _activeHero;
        }

        public void FocusCameraOnActiveHero()
        {
            var manager = GameDataManager.GetOrCreateInstance();
            if (manager == null) return;

            var net = Network.GameNetManager.Instance;
            int targetPlayer = (net != null && (net.IsConnected || net.CurrentMode == Network.NetGameMode.Client)) ? net.LocalPlayerIndex : manager.activePlayerIndex;

            WorldHero[] heroes = FindObjectsByType<WorldHero>(FindObjectsSortMode.None);
            foreach (var h in heroes)
            {
                if (h != null && h.PlayerIndex == targetPlayer)
                {
                    _activeHero = h;

                    WorldCameraController camController = FindFirstObjectByType<WorldCameraController>();
                    if (camController == null && Camera.main != null)
                    {
                        camController = Camera.main.gameObject.AddComponent<WorldCameraController>();
                    }
                    if (camController != null)
                    {
                        camController.SetTargetHero(h.transform, snap: true);
                    }
                    else if (Camera.main != null)
                    {
                        Vector3 targetCam = h.transform.position;
                        targetCam.y = Camera.main.transform.position.y;
                        targetCam.z = h.transform.position.z - 6f; // Position camera view behind hero
                        Camera.main.transform.position = targetCam;
                    }
                    Debug.Log($"[WorldMapManager] Camera focused on Player {targetPlayer} Hero '{h.name}' at position {h.transform.position} (Grid: {h.GridPosition})!");
                    break;
                }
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
