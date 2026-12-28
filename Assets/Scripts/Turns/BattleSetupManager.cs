using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using TMPro;
using HommClone.Creatures;
using HommClone.Turns;
using HommClone.World;
using HommClone.Combat.Sync;

namespace HommClone.Turns
{
    public class BattleSetupManager : MonoBehaviour
    {
        public enum SetupState { Lobby, Player1Deployment, Player2Deployment, Combat }

        [Header("Prefabs & Resources")]
        [SerializeField] private GameObject troopPrefab; // Standard base prefab for creature stacks
        [SerializeField] private List<CreatureData> availableCreatures = new List<CreatureData>();

        private SetupState _currentState = SetupState.Lobby;
        private bool _isPVP = false;
        private bool _isDraftMode = true;
        private int _currentBudget = 2000;

        // Draft Pools
        private List<CreatureData> _p1DraftedTypes = new List<CreatureData>();
        private List<int> _p1DraftedCounts = new List<int>();

        private List<CreatureData> _p2DraftedTypes = new List<CreatureData>();
        private List<int> _p2DraftedCounts = new List<int>();

        // Placed Stacks
        private List<CreatureStack> _p1Placed = new List<CreatureStack>();
        private List<CreatureStack> _p2Placed = new List<CreatureStack>();

        // Selected stack index in reserve for placement
        private int _selectedReserveIndex = -1;

        // References
        private TurnManager _turnManager;
        private Grid.GridManager _gridManager;
        private UI.BattleUIManager _uiManager;

        public static BattleSetupManager Instance { get; private set; }

        // UI GameObjects
        private GameObject _lobbyCanvas;
        private GameObject _deploymentHUD;
        private TextMeshProUGUI _deploymentTitleText;
        private Transform _reserveTrayContainer;
        private Image _deployHeroPortraitImage;
        private Image _deployHeroFrameImage;
        private TextMeshProUGUI _deployHeroNameText;
        private List<GameObject> _reserveButtons = new List<GameObject>();
        private Button _readyButton;
        private TextMeshProUGUI _readyButtonLabel;
        private Grid.Tile[] _cachedDeployTiles;
        private const int FixedDeploymentSlotCount = 7;
        private bool _p1IsAtLowIndex = true;
        private bool _isVerticalLayout = false;
        private Heroes.Hero _sidelineHeroP1;
        private Heroes.Hero _sidelineHeroP2;

        public SetupState CurrentState => _currentState;
        public bool IsPVP => _isPVP;
        public bool IsDraftMode => _isDraftMode;
        public int CurrentBudget => _currentBudget;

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
                Network.GameNetManager.Instance?.NotifyBattleSetupUnloaded(this);
                Instance = null;
            }
        }

        private void Start()
        {
            var audioManager = HommClone.Audio.AudioManager.GetOrCreateInstance();
            var launchData = World.GameDataManager.Instance;
            bool isChallengeBattle = launchData != null &&
                (launchData.battleLaunchMode == World.GameDataManager.BattleLaunchMode.Challenge ||
                 launchData.gameMode == World.GameDataManager.GameMode.Challenge);
            if (audioManager != null) audioManager.PlayCombatMusic(isChallengeBattle);
            _turnManager = FindFirstObjectByType<TurnManager>();
            if (_turnManager != null)
            {
                var autoStartField = typeof(TurnManager).GetField("autoStartBattle", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (autoStartField != null)
                {
                    autoStartField.SetValue(_turnManager, false);
                }
            }
            HideWorldMapVisuals();
            _gridManager = FindFirstObjectByType<Grid.GridManager>();
            _uiManager = FindFirstObjectByType<UI.BattleUIManager>();

            // Use shorter 10-tile edge deployment on 10x12 grids (P1 low-Z [0..allowedRows-1], P2 high-Z [height-allowedRows..height-1])
            _isVerticalLayout = _gridManager != null && _gridManager.Width < _gridManager.Height;
            _p1IsAtLowIndex = true;

            // A challenge with a fixed seed builds the arena, places the enemy and rolls the dice from it
            if (launchData != null && launchData.ChallengeRngSeed != 0) launchData.SetPendingBattleRngSeed(launchData.ChallengeRngSeed);

            if (_gridManager != null)
            {
                Grid.BattleArenaEnvironment.GetOrCreate(_gridManager).BuildArena(_gridManager);
                Debug.Log($"[Setup] Layout: {(_isVerticalLayout ? "VERTICAL (10-tile Z edges)" : "HORIZONTAL (X edges)")}, Player 1 LOW INDEX, Player 2 HIGH INDEX.");
            }

            // Resolve PvP vs PvE / Quick Duel / Challenge AI mode BEFORE spawning sideline heroes
            var gameData = HommClone.World.GameDataManager.GetOrCreateInstance();
            var net = Network.GameNetManager.Instance;
            bool isLanConnected = net != null && net.IsConnected;
            bool isChallengeMode = false;
            if (gameData != null)
            {
                isChallengeMode = gameData.battleLaunchMode == GameDataManager.BattleLaunchMode.Challenge
                    || gameData.gameMode == GameDataManager.GameMode.Challenge;
                bool isQuickDuelVsAI = !isLanConnected &&
                    (gameData.battleLaunchMode == GameDataManager.BattleLaunchMode.QuickDuel || gameData.gameMode == GameDataManager.GameMode.QuickDuel);
                if (isQuickDuelVsAI || isChallengeMode)
                {
                    gameData.isPvPBattle = false;
                }
                _isPVP = gameData.isPvPBattle;
            }

            SpawnSidelineHeroes();

            // Auto-gather available creatures from existing stacks in the scene if list is empty
            if (availableCreatures.Count == 0)
            {
                var allSceneStacks = FindObjectsByType<CreatureStack>(FindObjectsSortMode.None);
                foreach (var stack in allSceneStacks)
                {
                    if (stack.Data != null && !availableCreatures.Contains(stack.Data))
                    {
                        availableCreatures.Add(stack.Data);
                    }
                }
            }

            // Check if entering battle from a World Map encounter, Quick Duel, or Challenge
            if (gameData != null)
            {
                if (!isChallengeMode)
                {
                    gameData.InitializeStarterArmies(availableCreatures);
                }

                bool hasPendingBattle = gameData.pendingBattleEnemyArmy != null && gameData.pendingBattleEnemyArmy.Count > 0;
                HeroData activeHeroForBattle = gameData.GetActiveHero();
                bool hasHeroArmy = activeHeroForBattle != null && activeHeroForBattle.army != null && activeHeroForBattle.army.Count > 0;

                if (hasPendingBattle || hasHeroArmy || _isPVP)
                {
                    _p1DraftedTypes.Clear();
                    _p1DraftedCounts.Clear();
                    _p2DraftedTypes.Clear();
                    _p2DraftedCounts.Clear();

                    if (_isPVP)
                    {
                        // PvP Combat: Left side is always Player 1, Right side is always Player 2
                        foreach (var slot in gameData.player1Hero.army)
                        {
                            if (slot != null && slot.creatureData != null && slot.count > 0)
                            {
                                _p1DraftedTypes.Add(slot.creatureData);
                                _p1DraftedCounts.Add(slot.count);
                            }
                        }
                        foreach (var slot in gameData.player2Hero.army)
                        {
                            if (slot != null && slot.creatureData != null && slot.count > 0)
                            {
                                _p2DraftedTypes.Add(slot.creatureData);
                                _p2DraftedCounts.Add(slot.count);
                            }
                        }

                        // Fallback guarantee: if armies are still empty, spawn at least 1 Tier 1 starter troop for testing!
                        var allCreatures = World.SaveSystem.GetAllCreatures();
                        if (_p1DraftedTypes.Count == 0 && allCreatures != null && allCreatures.Count > 0)
                        {
                            var havenT1 = allCreatures.Find(c => c != null && (c.FactionType == HommClone.Creatures.Faction.Haven || c.CreatureName.ToLower().Contains("peasant"))) ?? allCreatures[0];
                            if (havenT1 != null)
                            {
                                _p1DraftedTypes.Add(havenT1);
                                _p1DraftedCounts.Add(20);
                            }
                        }

                        if (_p2DraftedTypes.Count == 0 && allCreatures != null && allCreatures.Count > 0)
                        {
                            var necroT1 = allCreatures.Find(c => c != null && (c.FactionType == HommClone.Creatures.Faction.Necropolis || c.CreatureName.ToLower().Contains("skeleton"))) ?? allCreatures[0];
                            if (necroT1 != null)
                            {
                                _p2DraftedTypes.Add(necroT1);
                                _p2DraftedCounts.Add(20);
                            }
                        }
                    }
                    else
                    {
                        // PvE / Quick Duel vs AI Combat: Left side is Active Hero, Right side is AI Enemy
                        if (hasHeroArmy)
                        {
                            foreach (var slot in activeHeroForBattle.army)
                            {
                                if (slot != null && slot.creatureData != null && slot.count > 0)
                                {
                                    _p1DraftedTypes.Add(slot.creatureData);
                                    _p1DraftedCounts.Add(slot.count);
                                }
                            }
                        }

                        if (hasPendingBattle)
                        {
                            foreach (var slot in gameData.pendingBattleEnemyArmy)
                            {
                                if (slot != null && slot.creatureData != null && slot.count > 0)
                                {
                                    _p2DraftedTypes.Add(slot.creatureData);
                                    _p2DraftedCounts.Add(slot.count);
                                }
                            }
                        }
                        else if (gameData.gameMode == GameDataManager.GameMode.QuickDuel && gameData.player2Hero != null && gameData.player2Hero.army != null)
                        {
                            foreach (var slot in gameData.player2Hero.army)
                            {
                                if (slot != null && slot.creatureData != null && slot.count > 0)
                                {
                                    _p2DraftedTypes.Add(slot.creatureData);
                                    _p2DraftedCounts.Add(slot.count);
                                }
                            }
                        }
                    }

                    Debug.Log($"[BattleSetupManager] World Map Encounter detected! (PvP: {_isPVP}) P1 Stacks: {_p1DraftedTypes.Count}, P2 Stacks: {_p2DraftedTypes.Count}. Bypassing Draft Lobby!");

                    // Start Deployment phase directly without Draft Lobby UI
                    StartDeployment();
                    Network.GameNetManager.Instance?.NotifyBattleSetupReady(this);
                    return;
                }
            }

            // Fallback: Enter standard Lobby UI if no World Map army exists
            _currentState = SetupState.Lobby;
            CreateLobbyUI();
            Network.GameNetManager.Instance?.NotifyBattleSetupReady(this);
        }

        private void Update()
        {
            if (_currentState == SetupState.Lobby || _currentState == SetupState.Combat)
                return;

            var net = Network.GameNetManager.Instance;
            if (net != null && net.IsConnected)
            {
                if (net.LocalPlayerIndex == 1)
                {
                    SetFactionVisibility(1, true);
                    SetFactionVisibility(2, false);
                }
                else if (net.LocalPlayerIndex == 2)
                {
                    SetFactionVisibility(1, false);
                    SetFactionVisibility(2, true);
                }
            }

            HandleDeploymentInput();
        }

        #region Lobby UI Generation
        private void CreateLobbyUI()
        {
            // Create a temporary canvas for the Setup Lobby
            _lobbyCanvas = new GameObject("BattleSetupLobbyCanvas");
            Canvas canvas = _lobbyCanvas.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _lobbyCanvas.AddComponent<CanvasScaler>();
            _lobbyCanvas.AddComponent<GraphicRaycaster>();

            // Background
            GameObject bgObj = new GameObject("Bg");
            bgObj.transform.SetParent(_lobbyCanvas.transform, false);
            Image bg = bgObj.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.08f, 0.1f, 0.98f);
            RectTransform bgRect = bgObj.GetComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.sizeDelta = Vector2.zero;

            // Title
            GameObject titleObj = new GameObject("Title");
            titleObj.transform.SetParent(_lobbyCanvas.transform, false);
            TextMeshProUGUI title = titleObj.AddComponent<TextMeshProUGUI>();
            title.text = "<b>TACTICAL BATTLE SIMULATOR LOBBY</b>";
            title.fontSize = 24;
            title.color = Color.yellow;
            title.alignment = TextAlignmentOptions.Center;
            RectTransform titleRect = titleObj.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0.5f, 1f);
            titleRect.anchorMax = new Vector2(0.5f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.anchoredPosition = new Vector2(0f, -20f);
            titleRect.sizeDelta = new Vector2(500f, 40f);

            // Controls Panel
            GameObject controlsObj = new GameObject("ControlsPanel");
            controlsObj.transform.SetParent(_lobbyCanvas.transform, false);
            RectTransform ctrlRect = controlsObj.AddComponent<RectTransform>();
            ctrlRect.anchorMin = new Vector2(0f, 0f);
            ctrlRect.anchorMax = new Vector2(1f, 1f);
            ctrlRect.offsetMin = new Vector2(50f, 100f);
            ctrlRect.offsetMax = new Vector2(-50f, -100f);

            // Add PVP vs AI Toggle Button
            CreateToggleButton(controlsObj, "ModeToggle", new Vector2(-150f, 150f), "Opponent: BOT (AI)", () => {
                _isPVP = !_isPVP;
                return _isPVP ? "Opponent: HUMAN (PVP)" : "Opponent: BOT (AI)";
            });

            // Add Preset vs Draft Toggle Button
            CreateToggleButton(controlsObj, "DraftToggle", new Vector2(150f, 150f), "Game Mode: DRAFT POOL", () => {
                _isDraftMode = !_isDraftMode;
                return _isDraftMode ? "Game Mode: DRAFT POOL" : "Game Mode: PRESET SCENE";
            });

            // Available Creatures List container
            GameObject shopObj = new GameObject("CreatureShop");
            shopObj.transform.SetParent(controlsObj.transform, false);
            RectTransform shopRect = shopObj.AddComponent<RectTransform>();
            shopRect.anchorMin = new Vector2(0f, 0.1f);
            shopRect.anchorMax = new Vector2(0.5f, 0.7f);
            shopRect.sizeDelta = Vector2.zero;

            Image shopBg = shopObj.AddComponent<Image>();
            shopBg.color = new Color(0.15f, 0.15f, 0.18f, 0.6f);

            // Add Title to shop
            GameObject shopTitle = new GameObject("ShopTitle");
            shopTitle.transform.SetParent(shopObj.transform, false);
            var sTitleText = shopTitle.AddComponent<TextMeshProUGUI>();
            sTitleText.text = "<b>Available Units (Click to Draft)</b>\n<size=75%>P1 clicks draft left, P2/Bot drafts right</size>";
            sTitleText.fontSize = 12;
            sTitleText.color = Color.white;
            sTitleText.alignment = TextAlignmentOptions.Center;
            RectTransform sTitleRect = shopTitle.GetComponent<RectTransform>();
            sTitleRect.anchorMin = new Vector2(0f, 1f);
            sTitleRect.anchorMax = new Vector2(1f, 1f);
            sTitleRect.pivot = new Vector2(0.5f, 1f);
            sTitleRect.anchoredPosition = new Vector2(0f, -5f);
            sTitleRect.sizeDelta = new Vector2(0f, 35f);

            // Grid for creatures in shop
            GameObject gridObj = new GameObject("Grid");
            gridObj.transform.SetParent(shopObj.transform, false);
            RectTransform gridRect = gridObj.AddComponent<RectTransform>();
            gridRect.anchorMin = Vector2.zero;
            gridRect.anchorMax = Vector2.one;
            gridRect.offsetMin = new Vector2(10f, 10f);
            gridRect.offsetMax = new Vector2(-10f, -40f);

            GridLayoutGroup glg = gridObj.AddComponent<GridLayoutGroup>();
            glg.cellSize = new Vector2(110f, 50f);
            glg.spacing = new Vector2(5f, 5f);
            glg.childAlignment = TextAnchor.UpperLeft;

            // Draft Info Panel (displays current selections and spent budget)
            GameObject infoObj = new GameObject("DraftInfoPanel");
            infoObj.transform.SetParent(controlsObj.transform, false);
            RectTransform infoRect = infoObj.AddComponent<RectTransform>();
            infoRect.anchorMin = new Vector2(0.55f, 0.1f);
            infoRect.anchorMax = new Vector2(1f, 0.7f);
            infoRect.sizeDelta = Vector2.zero;

            Image infoBg = infoObj.AddComponent<Image>();
            infoBg.color = new Color(0.15f, 0.15f, 0.18f, 0.6f);

            GameObject infoTxtObj = new GameObject("Text");
            infoTxtObj.transform.SetParent(infoObj.transform, false);
            TextMeshProUGUI infoTxt = infoTxtObj.AddComponent<TextMeshProUGUI>();
            infoTxt.fontSize = 12;
            infoTxt.color = Color.white;
            infoTxt.text = "<b>Army Draft Selection:</b>\n\nPlayer 1: Empty\nPlayer 2: Empty";

            RectTransform infoTxtRect = infoTxtObj.GetComponent<RectTransform>();
            infoTxtRect.anchorMin = Vector2.zero;
            infoTxtRect.anchorMax = Vector2.one;
            infoTxtRect.offsetMin = new Vector2(15f, 15f);
            infoTxtRect.offsetMax = new Vector2(-15f, -15f);

            // Populate Shop list
            foreach (var creature in availableCreatures)
            {
                if (creature == null) continue;

                GameObject itemObj = new GameObject(creature.CreatureName);
                itemObj.transform.SetParent(gridObj.transform, false);
                Image itemBg = itemObj.AddComponent<Image>();
                itemBg.color = new Color(0.2f, 0.2f, 0.22f, 1f);

                Button itemBtn = itemObj.AddComponent<Button>();

                GameObject lblObj = new GameObject("Label");
                lblObj.transform.SetParent(itemObj.transform, false);
                TextMeshProUGUI lbl = lblObj.AddComponent<TextMeshProUGUI>();
                lbl.fontSize = 9;
                lbl.color = Color.white;
                lbl.alignment = TextAlignmentOptions.Center;
                lbl.text = $"<b>{creature.CreatureName}</b>\nCost: {creature.AIValue}";

                RectTransform lblRect = lblObj.GetComponent<RectTransform>();
                lblRect.anchorMin = Vector2.zero;
                lblRect.anchorMax = Vector2.one;
                lblRect.sizeDelta = Vector2.zero;

                itemBtn.onClick.AddListener(() => {
                    DraftCreature(creature, infoTxt);
                });
            }

            // Start Combat Button
            GameObject startBtnObj = new GameObject("StartButton");
            startBtnObj.transform.SetParent(_lobbyCanvas.transform, false);
            RectTransform startRect = startBtnObj.AddComponent<RectTransform>();
            startRect.anchorMin = new Vector2(0.5f, 0f);
            startRect.anchorMax = new Vector2(0.5f, 0f);
            startRect.pivot = new Vector2(0.5f, 0f);
            startRect.anchoredPosition = new Vector2(0f, 30f);
            startRect.sizeDelta = new Vector2(180f, 40f);

            Image startImg = startBtnObj.AddComponent<Image>();
            startImg.color = new Color(0.12f, 0.35f, 0.12f, 1f);

            Button startBtn = startBtnObj.AddComponent<Button>();
            startBtn.onClick.AddListener(() => {
                StartDeployment();
            });

            GameObject startLblObj = new GameObject("Label");
            startLblObj.transform.SetParent(startBtnObj.transform, false);
            TextMeshProUGUI startLbl = startLblObj.AddComponent<TextMeshProUGUI>();
            startLbl.text = "<b>CONFIRM DRAFT</b>";
            startLbl.fontSize = 14;
            startLbl.color = Color.white;
            startLbl.alignment = TextAlignmentOptions.Center;

            RectTransform startLblRect = startLblObj.GetComponent<RectTransform>();
            startLblRect.anchorMin = Vector2.zero;
            startLblRect.anchorMax = Vector2.one;
            startLblRect.sizeDelta = Vector2.zero;
        }

        private void CreateToggleButton(GameObject parent, string name, Vector2 anchoredPos, string initialText, System.Func<string> onToggle)
        {
            GameObject btnObj = new GameObject(name);
            btnObj.transform.SetParent(parent.transform, false);
            RectTransform rect = btnObj.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.85f);
            rect.anchorMax = new Vector2(0.5f, 0.85f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = new Vector2(200f, 30f);

            Image img = btnObj.AddComponent<Image>();
            img.color = new Color(0.25f, 0.25f, 0.28f, 1f);

            Button btn = btnObj.AddComponent<Button>();

            GameObject lblObj = new GameObject("Label");
            lblObj.transform.SetParent(btnObj.transform, false);
            TextMeshProUGUI lbl = lblObj.AddComponent<TextMeshProUGUI>();
            lbl.fontSize = 11;
            lbl.color = Color.white;
            lbl.alignment = TextAlignmentOptions.Center;
            lbl.text = $"<b>{initialText}</b>";

            RectTransform lblRect = lblObj.GetComponent<RectTransform>();
            lblRect.anchorMin = Vector2.zero;
            lblRect.anchorMax = Vector2.one;
            lblRect.sizeDelta = Vector2.zero;

            btn.onClick.AddListener(() => {
                string nextText = onToggle.Invoke();
                lbl.text = $"<b>{nextText}</b>";
            });
        }

        private GameObject _activeModal = null;

        private void DraftCreature(CreatureData data, TextMeshProUGUI infoText)
        {
            if (!_isDraftMode || data == null) return;

            bool isCtrlPressed = (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.ctrlKey.isPressed);
            bool isAltPressed = (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.altKey.isPressed);
            bool draftForP2 = (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.shiftKey.isPressed);

            // Fast shortcuts: Ctrl+Click = +10, Alt+Click = MAX, standard Click = Open Quantity Modal
            if (isCtrlPressed)
            {
                DraftCreatureAmount(data, 10, draftForP2, infoText);
            }
            else if (isAltPressed)
            {
                List<CreatureData> types = draftForP2 ? _p2DraftedTypes : _p1DraftedTypes;
                List<int> counts = draftForP2 ? _p2DraftedCounts : _p1DraftedCounts;
                int totalSpent = 0;
                for (int i = 0; i < types.Count; i++) totalSpent += types[i].AIValue * counts[i];
                int maxAffordable = data.AIValue > 0 ? Mathf.Max(0, _currentBudget - totalSpent) / data.AIValue : 0;
                if (maxAffordable > 0) DraftCreatureAmount(data, maxAffordable, draftForP2, infoText);
            }
            else
            {
                OpenQuantityModal(data, infoText);
            }
        }

        private void OpenQuantityModal(CreatureData creature, TextMeshProUGUI infoText)
        {
            if (_activeModal != null) Destroy(_activeModal);

            bool draftForP2 = (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.shiftKey.isPressed);
            List<CreatureData> types = draftForP2 ? _p2DraftedTypes : _p1DraftedTypes;
            List<int> counts = draftForP2 ? _p2DraftedCounts : _p1DraftedCounts;

            int totalSpent = 0;
            for (int i = 0; i < types.Count; i++)
            {
                totalSpent += types[i].AIValue * counts[i];
            }
            int remainingBudget = Mathf.Max(0, _currentBudget - totalSpent);
            int maxAffordable = creature.AIValue > 0 ? remainingBudget / creature.AIValue : 0;

            if (maxAffordable <= 0)
            {
                Debug.LogWarning("Not enough power budget to draft this creature!");
                return;
            }

            int selectedQuantity = 0;

            _activeModal = new GameObject("QuantityModal");
            _activeModal.transform.SetParent(_lobbyCanvas.transform, false);

            RectTransform modalRect = _activeModal.AddComponent<RectTransform>();
            modalRect.anchorMin = new Vector2(0.5f, 0.5f);
            modalRect.anchorMax = new Vector2(0.5f, 0.5f);
            modalRect.pivot = new Vector2(0.5f, 0.5f);
            modalRect.sizeDelta = new Vector2(440f, 280f);

            Image bg = _activeModal.AddComponent<Image>();
            bg.color = new Color(0.1f, 0.1f, 0.13f, 0.96f);

            // Title
            GameObject titleObj = new GameObject("Title");
            titleObj.transform.SetParent(_activeModal.transform, false);
            TextMeshProUGUI titleTxt = titleObj.AddComponent<TextMeshProUGUI>();
            titleTxt.fontSize = 15;
            titleTxt.color = Color.gold;
            titleTxt.alignment = TextAlignmentOptions.Center;
            titleTxt.text = $"<b>Draft {creature.CreatureName}</b>";
            titleTxt.raycastTarget = false;
            RectTransform titleRect = titleObj.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0f, 0.83f);
            titleRect.anchorMax = new Vector2(1f, 0.97f);
            titleRect.sizeDelta = Vector2.zero;

            // Info Label
            GameObject countObj = new GameObject("CountLabel");
            countObj.transform.SetParent(_activeModal.transform, false);
            TextMeshProUGUI countTxt = countObj.AddComponent<TextMeshProUGUI>();
            countTxt.fontSize = 13;
            countTxt.color = Color.white;
            countTxt.alignment = TextAlignmentOptions.Center;
            countTxt.raycastTarget = false;

            void UpdateModalText()
            {
                int cost = selectedQuantity * creature.AIValue;
                string playerStr = draftForP2 ? "Player 2 (Bot/P2)" : "Player 1";
                countTxt.text = $"Target: <b>{playerStr}</b>\nQuantity: <color=yellow><b>{selectedQuantity}</b></color> / {maxAffordable}\nTotal Cost: <b>{cost}</b> / {remainingBudget} Power";
            }
            UpdateModalText();

            RectTransform countRect = countObj.GetComponent<RectTransform>();
            countRect.anchorMin = new Vector2(0.04f, 0.52f);
            countRect.anchorMax = new Vector2(0.96f, 0.82f);
            countRect.sizeDelta = Vector2.zero;

            // Preset Buttons Container
            GameObject btnRow = new GameObject("BtnRow");
            btnRow.transform.SetParent(_activeModal.transform, false);
            HorizontalLayoutGroup layout = btnRow.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 8;
            layout.childControlWidth = true;
            layout.childControlHeight = true;

            RectTransform rowRect = btnRow.GetComponent<RectTransform>();
            rowRect.anchorMin = new Vector2(0.04f, 0.28f);
            rowRect.anchorMax = new Vector2(0.96f, 0.48f);
            rowRect.sizeDelta = Vector2.zero;

            void CreateStepButton(string label, System.Action onClick)
            {
                GameObject bObj = new GameObject(label);
                bObj.transform.SetParent(btnRow.transform, false);
                Image bImg = bObj.AddComponent<Image>();
                bImg.color = new Color(0.22f, 0.24f, 0.3f, 1f);
                Button bBtn = bObj.AddComponent<Button>();
                bBtn.onClick.AddListener(() => onClick());

                GameObject tObj = new GameObject("Text");
                tObj.transform.SetParent(bObj.transform, false);
                TextMeshProUGUI tTxt = tObj.AddComponent<TextMeshProUGUI>();
                tTxt.fontSize = 12;
                tTxt.color = Color.white;
                tTxt.alignment = TextAlignmentOptions.Center;
                tTxt.text = $"<b>{label}</b>";
                tTxt.raycastTarget = false;
                RectTransform tRect = tObj.GetComponent<RectTransform>();
                tRect.anchorMin = Vector2.zero;
                tRect.anchorMax = Vector2.one;
                tRect.sizeDelta = Vector2.zero;
            }

            CreateStepButton("+1", () => { selectedQuantity = Mathf.Clamp(selectedQuantity + 1, 1, maxAffordable); UpdateModalText(); });
            CreateStepButton("+5", () => { selectedQuantity = Mathf.Clamp(selectedQuantity + 5, 1, maxAffordable); UpdateModalText(); });
            CreateStepButton("+10", () => { selectedQuantity = Mathf.Clamp(selectedQuantity + 10, 1, maxAffordable); UpdateModalText(); });
            CreateStepButton("+50", () => { selectedQuantity = Mathf.Clamp(selectedQuantity + 50, 1, maxAffordable); UpdateModalText(); });
            CreateStepButton("MAX", () => { selectedQuantity = maxAffordable; UpdateModalText(); });

            // Confirm & Cancel Buttons
            GameObject confirmBtnObj = new GameObject("ConfirmBtn");
            confirmBtnObj.transform.SetParent(_activeModal.transform, false);
            RectTransform confirmRect = confirmBtnObj.AddComponent<RectTransform>();
            confirmRect.anchorMin = new Vector2(0.04f, 0.05f);
            confirmRect.anchorMax = new Vector2(0.48f, 0.23f);
            confirmRect.sizeDelta = Vector2.zero;

            Image confirmImg = confirmBtnObj.AddComponent<Image>();
            confirmImg.color = new Color(0.15f, 0.48f, 0.15f, 1f);
            Button confirmBtn = confirmBtnObj.AddComponent<Button>();
            confirmBtn.onClick.AddListener(() => {
                DraftCreatureAmount(creature, selectedQuantity, draftForP2, infoText);
                Destroy(_activeModal);
            });

            GameObject cLblObj = new GameObject("Text");
            cLblObj.transform.SetParent(confirmBtnObj.transform, false);
            TextMeshProUGUI cLbl = cLblObj.AddComponent<TextMeshProUGUI>();
            cLbl.fontSize = 12;
            cLbl.color = Color.white;
            cLbl.alignment = TextAlignmentOptions.Center;
            cLbl.text = "<b>CONFIRM</b>";
            cLbl.raycastTarget = false;
            RectTransform cRect = cLblObj.GetComponent<RectTransform>();
            cRect.anchorMin = Vector2.zero;
            cRect.anchorMax = Vector2.one;
            cRect.sizeDelta = Vector2.zero;

            GameObject cancelBtnObj = new GameObject("CancelBtn");
            cancelBtnObj.transform.SetParent(_activeModal.transform, false);
            RectTransform cancelRect = cancelBtnObj.AddComponent<RectTransform>();
            cancelRect.anchorMin = new Vector2(0.52f, 0.05f);
            cancelRect.anchorMax = new Vector2(0.96f, 0.23f);
            cancelRect.sizeDelta = Vector2.zero;

            Image cancelImg = cancelBtnObj.AddComponent<Image>();
            cancelImg.color = new Color(0.48f, 0.15f, 0.15f, 1f);
            Button cancelBtn = cancelBtnObj.AddComponent<Button>();
            cancelBtn.onClick.AddListener(() => {
                Destroy(_activeModal);
            });

            GameObject xLblObj = new GameObject("Text");
            xLblObj.transform.SetParent(cancelBtnObj.transform, false);
            TextMeshProUGUI xLbl = xLblObj.AddComponent<TextMeshProUGUI>();
            xLbl.fontSize = 12;
            xLbl.color = Color.white;
            xLbl.alignment = TextAlignmentOptions.Center;
            xLbl.text = "<b>CANCEL</b>";
            xLbl.raycastTarget = false;
            RectTransform xRect = xLblObj.GetComponent<RectTransform>();
            xRect.anchorMin = Vector2.zero;
            xRect.anchorMax = Vector2.one;
            xRect.sizeDelta = Vector2.zero;
        }

        private void DraftCreatureAmount(CreatureData data, int amount, bool draftForP2, TextMeshProUGUI infoText)
        {
            if (!_isDraftMode || amount <= 0) return;

            List<CreatureData> types = draftForP2 ? _p2DraftedTypes : _p1DraftedTypes;
            List<int> counts = draftForP2 ? _p2DraftedCounts : _p1DraftedCounts;

            int cost = data.AIValue * amount;
            int totalSpent = 0;
            for (int i = 0; i < types.Count; i++)
            {
                totalSpent += types[i].AIValue * counts[i];
            }

            if (totalSpent + cost > _currentBudget)
            {
                Debug.LogWarning("Not enough power budget to draft this quantity!");
                return;
            }

            int index = types.IndexOf(data);
            if (index >= 0)
            {
                counts[index] += amount;
            }
            else
            {
                types.Add(data);
                counts.Add(amount);
            }

            UpdateDraftInfo(infoText);
        }

        private void UpdateDraftInfo(TextMeshProUGUI infoText)
        {
            string info = "<b>Army Draft Selection:</b>\n\n";

            int p1Spent = 0;
            info += "<b>Player 1 (Left Side):</b>\n";
            for (int i = 0; i < _p1DraftedTypes.Count; i++)
            {
                int totalCost = _p1DraftedTypes[i].AIValue * _p1DraftedCounts[i];
                info += $"- {_p1DraftedTypes[i].CreatureName} x{_p1DraftedCounts[i]} ({totalCost} Power)\n";
                p1Spent += totalCost;
            }
            info += $"Spent Budget: {p1Spent}/{_currentBudget} Power\n\n";

            int p2Spent = 0;
            info += "<b>Player 2 (Right Side / Bot):</b>\n";
            for (int i = 0; i < _p2DraftedTypes.Count; i++)
            {
                int totalCost = _p2DraftedTypes[i].AIValue * _p2DraftedCounts[i];
                info += $"- {_p2DraftedTypes[i].CreatureName} x{_p2DraftedCounts[i]} ({totalCost} Power)\n";
                p2Spent += totalCost;
            }
            info += $"Spent Budget: {p2Spent}/{_currentBudget} Power\n";
            info += "\n<i>*Hold SHIFT while clicking unit to draft for Player 2*</i>";

            infoText.text = info;
        }
        #endregion

        #region Deployment Orchestration
        private void StartDeployment()
        {
            // Close Lobby UI Canvas
            if (_lobbyCanvas != null)
            {
                Destroy(_lobbyCanvas);
            }

            // Gather active scene stacks ONLY if armies were not already populated by World Map / Hero Armies
            var sceneStacks = FindObjectsByType<CreatureStack>(FindObjectsSortMode.None);
            if (_p1DraftedTypes.Count == 0 && _p2DraftedTypes.Count == 0)
            {
                foreach (var stack in sceneStacks)
                {
                    if (stack == null || stack.Data == null) continue;
                    if (stack.PlayerIndex == 1)
                    {
                        _p1DraftedTypes.Add(stack.Data);
                        _p1DraftedCounts.Add(stack.Count);
                    }
                    else
                    {
                        _p2DraftedTypes.Add(stack.Data);
                        _p2DraftedCounts.Add(stack.Count);
                    }
                    Destroy(stack.gameObject); // temporary wipe scene to redeploy
                }
            }
            else
            {
                // Already have drafted armies from World Map -> destroy any scene placeholders
                foreach (var stack in sceneStacks)
                {
                    if (stack != null) Destroy(stack.gameObject);
                }
            }

            // Initialize turn manager structures
            if (_turnManager != null)
            {
                _turnManager.ClearParticipants();
            }

            // Spawn sideline heroes at the very start of deployment
            SpawnSidelineHeroes();

            // Create deployment HUD overlays
            CreateDeploymentHUD();

            var camController = FindFirstObjectByType<CameraControl.BattleCameraController>();
            var net = Network.GameNetManager.Instance;
            if (net != null && net.IsConnected)
            {
                if (net.LocalPlayerIndex == 1)
                {
                    // Player 1 (Host) deploys first
                    _currentState = SetupState.Player1Deployment;
                    SelectFirstAvailableReserveIndex();
                    SetFactionVisibility(1, true);
                    SetFactionVisibility(2, false);
                    _deploymentTitleText.text = "<b><color=#00D2FF>PLAYER 1 DEPLOYMENT PHASE (Your Turn)</color></b>";
                    RefreshDeploymentTray();
                    SetReadyButtonInteractable(true);
                    if (camController != null) camController.SetDeploymentCameraView(isPlayer2: false, instant: true);
                }
                else
                {
                    // Player 2 (Client) waits for Player 1 to deploy, viewing from Player 2's side
                    _currentState = SetupState.Player1Deployment;
                    _selectedReserveIndex = -1;
                    SetFactionVisibility(1, false);
                    SetFactionVisibility(2, false);
                    _deploymentTitleText.text = "<b><color=#FFB703>WAITING FOR PLAYER 1 TO DEPLOY...</color></b>";
                    ClearDeploymentTrayUI();
                    SetReadyButtonInteractable(false);
                    if (camController != null) camController.SetDeploymentCameraView(isPlayer2: true, instant: true);
                }
            }
            else
            {
                // Transition to Player 1 Deployment (Hotseat / Singleplayer)
                _currentState = SetupState.Player1Deployment;
                SelectFirstAvailableReserveIndex();
                SetFactionVisibility(1, true);
                SetFactionVisibility(2, false);
                RefreshDeploymentTray();
                if (camController != null) camController.SetDeploymentCameraView(isPlayer2: false, instant: true);
            }
        }

        private void SelectFirstAvailableReserveIndex()
        {
            List<int> counts = (_currentState == SetupState.Player1Deployment) ? _p1DraftedCounts : _p2DraftedCounts;
            for (int i = 0; i < counts.Count; i++)
            {
                if (counts[i] > 0)
                {
                    _selectedReserveIndex = i;
                    return;
                }
            }
            _selectedReserveIndex = -1;
        }

        public void SetReadyButtonInteractable(bool state)
        {
            if (_readyButton != null)
            {
                _readyButton.interactable = state;
            }
        }

        public void ClearDeploymentTrayUI()
        {
            foreach (var btn in _reserveButtons)
            {
                if (btn != null) Destroy(btn);
            }
            _reserveButtons.Clear();

            UpdateDeploymentHeroPortrait();

            if (_reserveTrayContainer == null) return;
            for (int slot = 0; slot < FixedDeploymentSlotCount; slot++)
            {
                BuildEmptyDeploymentSlot(slot);
            }
        }

        private void CreateDeploymentHUD()
        {
            _deploymentHUD = new GameObject("DeploymentHUDCanvas");
            Canvas canvas = _deploymentHUD.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 25;
            CanvasScaler scaler = _deploymentHUD.AddComponent<CanvasScaler>();
            UI.MedievalUITheme.ConfigureCanvasScaler(scaler);
            _deploymentHUD.AddComponent<GraphicRaycaster>();

            // Top-Center Dark-Medieval Deployment Banner
            GameObject bannerObj = new GameObject("Banner", typeof(RectTransform), typeof(Image), typeof(Shadow));
            bannerObj.transform.SetParent(_deploymentHUD.transform, false);
            Image bannerImg = bannerObj.GetComponent<Image>();
            UI.MedievalUITheme.ApplyIronPanel(bannerImg);
            bannerImg.raycastTarget = false;

            Shadow bannerShadow = bannerObj.GetComponent<Shadow>();
            bannerShadow.effectColor = new Color(0f, 0f, 0f, 0.78f);
            bannerShadow.effectDistance = new Vector2(0f, -4f);

            RectTransform bannerRect = bannerObj.GetComponent<RectTransform>();
            bannerRect.anchorMin = new Vector2(0.5f, 1f);
            bannerRect.anchorMax = new Vector2(0.5f, 1f);
            bannerRect.pivot = new Vector2(0.5f, 1f);
            bannerRect.anchoredPosition = new Vector2(0f, -12f);
            bannerRect.sizeDelta = new Vector2(600f, 46f);

            GameObject titleObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(bannerObj.transform, false);
            _deploymentTitleText = titleObj.GetComponent<TextMeshProUGUI>();
            _deploymentTitleText.fontSize = 17.5f;
            _deploymentTitleText.color = UI.MedievalUITheme.GoldHighlight;
            _deploymentTitleText.alignment = TextAlignmentOptions.Center;
            _deploymentTitleText.raycastTarget = false;
            _deploymentTitleText.text = "<b>PLAYER 1 DEPLOYMENT PHASE</b>";

            RectTransform titleRect = titleObj.GetComponent<RectTransform>();
            titleRect.anchorMin = Vector2.zero;
            titleRect.anchorMax = Vector2.one;
            titleRect.offsetMin = new Vector2(16f, 2f);
            titleRect.offsetMax = new Vector2(-16f, -2f);

            // Bottom-Left HoMM V Deployment Dock: Big Hero Portrait (156x156) + 12px gap + Fixed 7-Slot 92x92 Tray (738x122)
            GameObject leftDockObj = new GameObject("BottomLeftDeployDock", typeof(RectTransform));
            leftDockObj.transform.SetParent(_deploymentHUD.transform, false);
            RectTransform leftDockRect = leftDockObj.GetComponent<RectTransform>();
            leftDockRect.anchorMin = new Vector2(0f, 0f);
            leftDockRect.anchorMax = new Vector2(0f, 0f);
            leftDockRect.pivot = new Vector2(0f, 0f);
            leftDockRect.anchoredPosition = new Vector2(24f, 16f);
            leftDockRect.sizeDelta = new Vector2(906f, 156f);

            // 1. Large Framed Hero Portrait (156x156) on far left
            GameObject heroFrameObj = new GameObject("HeroPortraitFrame", typeof(RectTransform), typeof(Image), typeof(Shadow));
            heroFrameObj.transform.SetParent(leftDockObj.transform, false);
            RectTransform heroFrameRect = heroFrameObj.GetComponent<RectTransform>();
            heroFrameRect.anchorMin = new Vector2(0f, 0f);
            heroFrameRect.anchorMax = new Vector2(0f, 0f);
            heroFrameRect.pivot = new Vector2(0f, 0f);
            heroFrameRect.anchoredPosition = Vector2.zero;
            heroFrameRect.sizeDelta = new Vector2(156f, 156f);
            UI.MedievalUITheme.ApplyIronPanel(heroFrameObj.GetComponent<Image>());
            UI.RightClickArea.Add(heroFrameObj, ShowDeployingHero);

            Shadow heroShadow = heroFrameObj.GetComponent<Shadow>();
            heroShadow.effectColor = new Color(0f, 0f, 0f, 0.84f);
            heroShadow.effectDistance = new Vector2(0f, -6f);

            GameObject heroRimObj = new GameObject("TeamRim", typeof(RectTransform), typeof(Image));
            heroRimObj.transform.SetParent(heroFrameObj.transform, false);
            RectTransform heroRimRect = heroRimObj.GetComponent<RectTransform>();
            heroRimRect.anchorMin = Vector2.zero;
            heroRimRect.anchorMax = Vector2.one;
            heroRimRect.offsetMin = new Vector2(5f, 5f);
            heroRimRect.offsetMax = new Vector2(-5f, -5f);
            _deployHeroFrameImage = heroRimObj.GetComponent<Image>();
            _deployHeroFrameImage.color = new Color(0.24f, 0.52f, 0.92f, 1f);
            _deployHeroFrameImage.raycastTarget = false;

            GameObject heroWellObj = new GameObject("HeroWell", typeof(RectTransform), typeof(Image));
            heroWellObj.transform.SetParent(heroRimObj.transform, false);
            RectTransform heroWellRect = heroWellObj.GetComponent<RectTransform>();
            heroWellRect.anchorMin = Vector2.zero;
            heroWellRect.anchorMax = Vector2.one;
            heroWellRect.offsetMin = new Vector2(3f, 3f);
            heroWellRect.offsetMax = new Vector2(-3f, -3f);
            Image heroWellImg = heroWellObj.GetComponent<Image>();
            heroWellImg.color = new Color(0.07f, 0.06f, 0.06f, 1f);
            heroWellImg.raycastTarget = false;

            GameObject heroPortObj = new GameObject("HeroPortrait", typeof(RectTransform), typeof(Image));
            heroPortObj.transform.SetParent(heroWellObj.transform, false);
            RectTransform heroPortRect = heroPortObj.GetComponent<RectTransform>();
            heroPortRect.anchorMin = Vector2.zero;
            heroPortRect.anchorMax = Vector2.one;
            heroPortRect.offsetMin = new Vector2(2f, 26f);
            heroPortRect.offsetMax = new Vector2(-2f, -2f);
            _deployHeroPortraitImage = heroPortObj.GetComponent<Image>();
            _deployHeroPortraitImage.preserveAspect = true;
            _deployHeroPortraitImage.color = Color.white;
            _deployHeroPortraitImage.raycastTarget = false;

            GameObject heroRibbonObj = new GameObject("HeroNameRibbon", typeof(RectTransform), typeof(Image));
            heroRibbonObj.transform.SetParent(heroWellObj.transform, false);
            RectTransform heroRibbonRect = heroRibbonObj.GetComponent<RectTransform>();
            heroRibbonRect.anchorMin = new Vector2(0f, 0f);
            heroRibbonRect.anchorMax = new Vector2(1f, 0f);
            heroRibbonRect.pivot = new Vector2(0.5f, 0f);
            heroRibbonRect.sizeDelta = new Vector2(0f, 26f);
            Image heroRibbonImg = heroRibbonObj.GetComponent<Image>();
            heroRibbonImg.color = new Color(0.04f, 0.04f, 0.06f, 0.92f);
            heroRibbonImg.raycastTarget = false;

            GameObject heroNameObj = new GameObject("HeroName", typeof(RectTransform), typeof(TextMeshProUGUI));
            heroNameObj.transform.SetParent(heroRibbonObj.transform, false);
            RectTransform heroNameRect = heroNameObj.GetComponent<RectTransform>();
            heroNameRect.anchorMin = Vector2.zero;
            heroNameRect.anchorMax = Vector2.one;
            heroNameRect.offsetMin = new Vector2(5f, 0f);
            heroNameRect.offsetMax = new Vector2(-5f, 0f);
            _deployHeroNameText = heroNameObj.GetComponent<TextMeshProUGUI>();
            _deployHeroNameText.fontSize = 15f;
            _deployHeroNameText.color = UI.MedievalUITheme.GoldHighlight;
            _deployHeroNameText.alignment = TextAlignmentOptions.Center;
            _deployHeroNameText.textWrappingMode = TextWrappingModes.NoWrap;
            _deployHeroNameText.overflowMode = TextOverflowModes.Ellipsis;
            _deployHeroNameText.raycastTarget = false;
            _deployHeroNameText.text = "<b>Hero</b>";

            // 2. Fixed 7-Slot Army Tray immediately right of Hero Portrait (+12px gap)
            GameObject trayObj = new GameObject("ReserveTray", typeof(RectTransform), typeof(Image), typeof(Shadow));
            trayObj.transform.SetParent(leftDockObj.transform, false);
            Image trayImg = trayObj.GetComponent<Image>();
            UI.MedievalUITheme.ApplyIronPanel(trayImg);

            Shadow trayShadow = trayObj.GetComponent<Shadow>();
            trayShadow.effectColor = new Color(0f, 0f, 0f, 0.80f);
            trayShadow.effectDistance = new Vector2(0f, -5f);

            // Inner well = 728x112: padding(12,12,10,10) + 7x92 slots + 6x10 spacing = 728w x 112h; outer = 738x122
            RectTransform trayRect = trayObj.GetComponent<RectTransform>();
            trayRect.anchorMin = new Vector2(0f, 0f);
            trayRect.anchorMax = new Vector2(0f, 0f);
            trayRect.pivot = new Vector2(0f, 0f);
            trayRect.anchoredPosition = new Vector2(168f, 0f);
            trayRect.sizeDelta = new Vector2(738f, 122f);

            GameObject trayWellObj = new GameObject("ReserveInnerWell", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
            trayWellObj.transform.SetParent(trayObj.transform, false);
            RectTransform wellRect = trayWellObj.GetComponent<RectTransform>();
            wellRect.anchorMin = Vector2.zero;
            wellRect.anchorMax = Vector2.one;
            wellRect.offsetMin = new Vector2(5f, 5f);
            wellRect.offsetMax = new Vector2(-5f, -5f);
            UI.MedievalUITheme.ApplyInnerWell(trayWellObj.GetComponent<Image>());

            HorizontalLayoutGroup trayHlg = trayWellObj.GetComponent<HorizontalLayoutGroup>();
            trayHlg.padding = new RectOffset(12, 12, 10, 10);
            trayHlg.spacing = 10f;
            trayHlg.childAlignment = TextAnchor.MiddleLeft;
            trayHlg.childControlWidth = false;
            trayHlg.childControlHeight = false;
            trayHlg.childForceExpandWidth = false;
            trayHlg.childForceExpandHeight = false;

            _reserveTrayContainer = trayWellObj.transform;

            // Bottom-Right Standalone Ready / Confirm Placement Button (parented directly to DeploymentHUDCanvas root)
            GameObject readyBtnObj = new GameObject("ReadyButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Shadow));
            readyBtnObj.transform.SetParent(_deploymentHUD.transform, false);
            RectTransform readyRect = readyBtnObj.GetComponent<RectTransform>();
            readyRect.anchorMin = new Vector2(1f, 0f);
            readyRect.anchorMax = new Vector2(1f, 0f);
            readyRect.pivot = new Vector2(1f, 0f);
            readyRect.anchoredPosition = new Vector2(-24f, 24f);
            readyRect.sizeDelta = new Vector2(290f, 68f);

            Shadow rShadow = readyBtnObj.GetComponent<Shadow>();
            rShadow.effectColor = new Color(0f, 0f, 0f, 0.82f);
            rShadow.effectDistance = new Vector2(0f, -5f);

            _readyButton = readyBtnObj.GetComponent<Button>();
            _readyButton.onClick.AddListener(() =>
            {
                OnPlayerReady();
            });

            GameObject readyLblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            readyLblObj.transform.SetParent(readyBtnObj.transform, false);
            _readyButtonLabel = readyLblObj.GetComponent<TextMeshProUGUI>();
            _readyButtonLabel.text = "<b>CONFIRM PLACEMENT</b>";
            _readyButtonLabel.fontSize = 20f;
            _readyButtonLabel.enableAutoSizing = true;
            _readyButtonLabel.fontSizeMin = 16f;
            _readyButtonLabel.fontSizeMax = 20f;
            _readyButtonLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _readyButtonLabel.color = UI.MedievalUITheme.IvoryLight;
            _readyButtonLabel.alignment = TextAlignmentOptions.Center;
            _readyButtonLabel.raycastTarget = false;

            RectTransform readyLblRect = readyLblObj.GetComponent<RectTransform>();
            readyLblRect.anchorMin = Vector2.zero;
            readyLblRect.anchorMax = Vector2.one;
            readyLblRect.offsetMin = new Vector2(44f, 0f);
            readyLblRect.offsetMax = new Vector2(-10f, 0f);

            UI.MedievalUITheme.ApplyIronButton(_readyButton, _readyButtonLabel, primaryAccent: true);
            UI.MedievalUITheme.AttachButtonLeftIcon(_readyButton, UI.MedievalUITheme.IconCheck, 26f, 14f);

            UpdateDeploymentHeroPortrait();
        }

        private void UpdateDeploymentHeroPortrait()
        {
            if (_deployHeroPortraitImage == null) return;

            var net = Network.GameNetManager.Instance;
            bool isP2 = (_currentState == SetupState.Player2Deployment);
            if (net != null && net.IsConnected)
            {
                isP2 = (net.LocalPlayerIndex == 2);
            }

            var gameData = GameDataManager.Instance;
            HeroData heroData = null;
            if (gameData != null)
            {
                heroData = isP2
                    ? gameData.player2Hero
                    : (gameData.player1Hero ?? gameData.GetActiveHero());
            }

            Sprite heroSprite = UI.MedievalUITheme.GetHeroPortraitOrDefault(heroData);
            _deployHeroPortraitImage.sprite = heroSprite;
            _deployHeroPortraitImage.enabled = (heroSprite != null);

            if (_deployHeroFrameImage != null)
            {
                _deployHeroFrameImage.color = isP2
                    ? new Color(0.84f, 0.24f, 0.22f, 1f)
                    : new Color(0.24f, 0.52f, 0.92f, 1f);
            }

            if (_deployHeroNameText != null)
            {
                string displayName = (heroData != null && !string.IsNullOrEmpty(heroData.heroName))
                    ? UI.MedievalUITheme.SanitizeAscii(heroData.heroName)
                    : (isP2 ? "Player 2 Hero" : "Player 1 Hero");
                _deployHeroNameText.text = $"<b>{displayName}</b>";
            }
        }

        /// <summary>
        /// The page of a troop that waits for its place. The arrows go through all that still wait.
        /// </summary>
        private void ShowReserveTroop(int index)
        {
            bool isP2 = _currentState == SetupState.Player2Deployment;
            List<CreatureData> types = isP2 ? _p2DraftedTypes : _p1DraftedTypes;
            List<int> counts = isP2 ? _p2DraftedCounts : _p1DraftedCounts;
            Heroes.Hero hero = isP2 ? _sidelineHeroP2 : _sidelineHeroP1;
            var troops = new List<UI.TroopEntry>();
            for (int i = 0; i < types.Count && i < counts.Count; i++)
            {
                if (types[i] == null || counts[i] <= 0) continue;
                troops.Add(new UI.TroopEntry { Place = i, Creature = types[i], Count = counts[i].ToString(), Hero = hero != null ? hero.Data : null });
            }
            int shown = troops.FindIndex(troop => troop.Place == index);
            if (shown >= 0) UI.CreatureInfoUI.GetOrCreateInstance().Show(troops, shown, null);
        }

        private void ShowDeployingHero()
        {
            Heroes.Hero hero = _currentState == SetupState.Player2Deployment ? _sidelineHeroP2 : _sidelineHeroP1;
            var battleUI = FindFirstObjectByType<UI.BattleUIManager>();
            if (battleUI != null) battleUI.ShowHeroInfoPanel(hero);
        }

        private void BuildEmptyDeploymentSlot(int slotIndex)
        {
            GameObject slotObj = new GameObject($"ReserveSlotEmpty_{slotIndex}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            slotObj.transform.SetParent(_reserveTrayContainer, false);
            _reserveButtons.Add(slotObj);

            RectTransform slotRect = slotObj.GetComponent<RectTransform>();
            slotRect.sizeDelta = new Vector2(92f, 92f);

            LayoutElement le = slotObj.GetComponent<LayoutElement>();
            le.minWidth = 92f;
            le.preferredWidth = 92f;
            le.minHeight = 92f;
            le.preferredHeight = 92f;

            Image outerImg = slotObj.GetComponent<Image>();
            outerImg.color = new Color(0.22f, 0.21f, 0.20f, 0.95f);
            outerImg.raycastTarget = false;

            GameObject innerObj = new GameObject("EmptyWell", typeof(RectTransform), typeof(Image));
            innerObj.transform.SetParent(slotObj.transform, false);
            RectTransform innerRect = innerObj.GetComponent<RectTransform>();
            innerRect.anchorMin = Vector2.zero;
            innerRect.anchorMax = Vector2.one;
            innerRect.offsetMin = new Vector2(3f, 3f);
            innerRect.offsetMax = new Vector2(-3f, -3f);

            Image innerImg = innerObj.GetComponent<Image>();
            UI.MedievalUITheme.ApplyInnerWell(innerImg);
            innerImg.color = new Color(0.14f, 0.14f, 0.16f, 0.96f);
            innerImg.raycastTarget = false;
        }

        private void RefreshDeploymentTray()
        {
            foreach (var btn in _reserveButtons)
            {
                if (btn != null) Destroy(btn);
            }
            _reserveButtons.Clear();

            UpdateDeploymentHeroPortrait();

            if (_reserveTrayContainer == null) return;

            List<CreatureData> types = (_currentState == SetupState.Player1Deployment) ? _p1DraftedTypes : _p2DraftedTypes;
            List<int> counts = (_currentState == SetupState.Player1Deployment) ? _p1DraftedCounts : _p2DraftedCounts;

            bool isP2 = (_currentState == SetupState.Player2Deployment);
            Color teamFrameColor = isP2
                ? new Color(0.84f, 0.24f, 0.22f, 1f)
                : new Color(0.24f, 0.52f, 0.92f, 1f);

            for (int slot = 0; slot < FixedDeploymentSlotCount; slot++)
            {
                bool hasReserve = slot < types.Count && slot < counts.Count && types[slot] != null && counts[slot] > 0;
                if (!hasReserve)
                {
                    BuildEmptyDeploymentSlot(slot);
                    continue;
                }

                int index = slot;
                bool isSelected = (_selectedReserveIndex == index);

                GameObject btnObj = new GameObject($"ReserveItem_{slot}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
                btnObj.transform.SetParent(_reserveTrayContainer, false);
                _reserveButtons.Add(btnObj);

                RectTransform btnRect = btnObj.GetComponent<RectTransform>();
                btnRect.sizeDelta = new Vector2(92f, 92f);

                LayoutElement le = btnObj.GetComponent<LayoutElement>();
                le.minWidth = 92f;
                le.preferredWidth = 92f;
                le.minHeight = 92f;
                le.preferredHeight = 92f;

                Image frameImg = btnObj.GetComponent<Image>();
                frameImg.color = isSelected ? UI.MedievalUITheme.GoldHighlight : teamFrameColor;

                Outline border = btnObj.AddComponent<Outline>();
                border.effectColor = isSelected ? UI.MedievalUITheme.GoldHighlight : new Color(0f, 0f, 0f, 0.85f);
                border.effectDistance = isSelected ? new Vector2(3f, -3f) : new Vector2(1.8f, -1.8f);

                Button btn = btnObj.GetComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() =>
                {
                    _selectedReserveIndex = index;
                    RefreshDeploymentTray();
                });
                UI.RightClickArea.Add(btnObj, () => ShowReserveTroop(index));

                // Inner dark well holding Phase 5A portrait
                GameObject wellObj = new GameObject("PortraitWell", typeof(RectTransform), typeof(Image));
                wellObj.transform.SetParent(btnObj.transform, false);
                RectTransform wellRect = wellObj.GetComponent<RectTransform>();
                wellRect.anchorMin = Vector2.zero;
                wellRect.anchorMax = Vector2.one;
                wellRect.offsetMin = new Vector2(3f, 3f);
                wellRect.offsetMax = new Vector2(-3f, -3f);
                Image wellImg = wellObj.GetComponent<Image>();
                wellImg.color = new Color(0.08f, 0.07f, 0.06f, 1f);
                wellImg.raycastTarget = false;

                Sprite portrait = UI.MedievalUITheme.LoadRealCreaturePortrait(types[slot]) ?? types[slot].Icon;
                if (portrait != null)
                {
                    GameObject iconObj = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
                    iconObj.transform.SetParent(wellObj.transform, false);
                    RectTransform icRect = iconObj.GetComponent<RectTransform>();
                    icRect.anchorMin = Vector2.zero;
                    icRect.anchorMax = Vector2.one;
                    icRect.offsetMin = new Vector2(1f, 1f);
                    icRect.offsetMax = new Vector2(-1f, -1f);
                    Image icImg = iconObj.GetComponent<Image>();
                    icImg.sprite = portrait;
                    icImg.preserveAspect = true;
                    icImg.color = Color.white;
                    icImg.raycastTarget = false;
                }

                // Bottom-Right Stack Count Pill
                GameObject cntBgObj = new GameObject("CountPill", typeof(RectTransform), typeof(Image));
                cntBgObj.transform.SetParent(wellObj.transform, false);
                RectTransform cbRect = cntBgObj.GetComponent<RectTransform>();
                cbRect.anchorMin = new Vector2(1f, 0f);
                cbRect.anchorMax = new Vector2(1f, 0f);
                cbRect.pivot = new Vector2(1f, 0f);
                cbRect.anchoredPosition = new Vector2(-3f, 3f);
                cbRect.sizeDelta = new Vector2(48f, 25f);
                Image cbImg = cntBgObj.GetComponent<Image>();
                cbImg.color = new Color(0.04f, 0.04f, 0.06f, 0.92f);
                cbImg.raycastTarget = false;

                GameObject cntTxtObj = new GameObject("CountTxt", typeof(RectTransform), typeof(TextMeshProUGUI));
                cntTxtObj.transform.SetParent(cntBgObj.transform, false);
                RectTransform ctRect = cntTxtObj.GetComponent<RectTransform>();
                ctRect.anchorMin = Vector2.zero;
                ctRect.anchorMax = Vector2.one;
                ctRect.offsetMin = Vector2.zero;
                ctRect.offsetMax = Vector2.zero;

                TextMeshProUGUI cntTxt = cntTxtObj.GetComponent<TextMeshProUGUI>();
                cntTxt.fontSize = 17f;
                cntTxt.color = isSelected ? UI.MedievalUITheme.GoldHighlight : Color.white;
                cntTxt.alignment = TextAlignmentOptions.Center;
                cntTxt.textWrappingMode = TextWrappingModes.NoWrap;
                cntTxt.raycastTarget = false;
                cntTxt.text = $"<b>{counts[slot]}</b>";
            }
        }

        private void OnPlayerReady()
        {
            int placedStacksCount = (_currentState == SetupState.Player1Deployment) ? _p1Placed.Count : _p2Placed.Count;
            if (placedStacksCount == 0)
            {
                Debug.LogWarning("You must place at least one unit before confirming!");
                return;
            }

            var net = Network.GameNetManager.Instance;

            if (_currentState == SetupState.Player1Deployment)
            {
                if (net != null && net.IsConnected)
                {
                    // Broadcast Player 1's placed units to Client (Player 2)
                    var sync = new Network.NetDeploymentSyncData { deployingPlayerIndex = 1 };
                    foreach (var stack in _p1Placed)
                    {
                        if (stack != null && stack.Data != null)
                        {
                            sync.placedUnits.Add(new Network.NetPlacedUnit
                            {
                                creatureName = stack.Data.CreatureName,
                                count = stack.Count,
                                posX = stack.GridPosition.x,
                                posY = stack.GridPosition.y,
                                playerIndex = 1
                            });
                        }
                    }
                    net.BroadcastDeploymentSync(sync);

                    // Host now waits for Player 2
                    _currentState = SetupState.Player2Deployment;
                    _selectedReserveIndex = -1;
                    SetFactionVisibility(1, true);
                    SetFactionVisibility(2, false);
                    if (_deploymentTitleText != null)
                    {
                        _deploymentTitleText.text = "<b><color=#FFB703>WAITING FOR PLAYER 2 TO DEPLOY...</color></b>";
                    }
                    ClearDeploymentTrayUI();
                    SetReadyButtonInteractable(false);
                    return;
                }

                // Transition to Player 2 (Hotseat / PvE)
                _currentState = SetupState.Player2Deployment;
                _selectedReserveIndex = -1;

                // Fog of War: Hide Player 1 units, show Player 2 starting highlights
                SetFactionVisibility(1, false);
                SetFactionVisibility(2, true);

                if (!_isPVP)
                {
                    DeployBotAI();
                    OnPlayerReady();
                }
                else
                {
                    SelectFirstAvailableReserveIndex();
                    _deploymentTitleText.text = "<b>PLAYER 2 DEPLOYMENT PHASE</b>";
                    RefreshDeploymentTray();
                    var camController = FindFirstObjectByType<CameraControl.BattleCameraController>();
                    if (camController != null) camController.SetDeploymentCameraView(isPlayer2: true);
                }
            }
            else if (_currentState == SetupState.Player2Deployment)
            {
                if (net != null && net.IsConnected)
                {
                    // Broadcast Player 2's placed units to Host (Player 1)
                    var sync = new Network.NetDeploymentSyncData { deployingPlayerIndex = 2 };
                    foreach (var stack in _p2Placed)
                    {
                        if (stack != null && stack.Data != null)
                        {
                            sync.placedUnits.Add(new Network.NetPlacedUnit
                            {
                                creatureName = stack.Data.CreatureName,
                                count = stack.Count,
                                posX = stack.GridPosition.x,
                                posY = stack.GridPosition.y,
                                playerIndex = 2
                            });
                        }
                    }
                    net.BroadcastDeploymentSync(sync);

                    // Start Combat on Client (Player 2)
                    StartCombatPhase();
                    return;
                }

                // Hotseat / PvE combat start
                StartCombatPhase();
            }
        }

        public void ApplyRemoteDeployment(Network.NetDeploymentSyncData sync)
        {
            if (sync == null) return;
            Debug.Log($"[BattleSetupManager] Applying Remote Deployment for Player {sync.deployingPlayerIndex} ({sync.placedUnits.Count} units).");

            var allCreatures = World.SaveSystem.GetAllCreatures();

            if (sync.deployingPlayerIndex == 1)
            {
                // Client (P2) receives P1's placement!
                foreach (var st in _p1Placed)
                {
                    if (st != null) Destroy(st.gameObject);
                }
                _p1Placed.Clear();

                foreach (var unit in sync.placedUnits)
                {
                    var cData = allCreatures.Find(c => c != null && c.CreatureName == unit.creatureName);
                    if (cData != null)
                    {
                        SpawnStackAt(cData, unit.count, 1, new Vector2Int(unit.posX, unit.posY));
                    }
                }

                // Guarantee Player 2 has units in reserve tray
                if (_p2DraftedTypes.Count == 0)
                {
                    var necroT1 = allCreatures.Find(c => c != null && (c.FactionType == HommClone.Creatures.Faction.Necropolis || c.CreatureName.ToLower().Contains("skeleton"))) ?? (allCreatures.Count > 0 ? allCreatures[0] : null);
                    if (necroT1 != null)
                    {
                        _p2DraftedTypes.Add(necroT1);
                        _p2DraftedCounts.Add(20);
                    }
                }

                // Now it is Player 2's turn to deploy!
                _currentState = SetupState.Player2Deployment;
                SelectFirstAvailableReserveIndex();
                SetFactionVisibility(1, false);
                SetFactionVisibility(2, true);
                if (_deploymentTitleText != null)
                {
                    _deploymentTitleText.text = "<b><color=#FF0055>PLAYER 2 DEPLOYMENT PHASE (Your Turn)</color></b>";
                }
                RefreshDeploymentTray();
                SetReadyButtonInteractable(true);
                var camController = FindFirstObjectByType<CameraControl.BattleCameraController>();
                if (camController != null) camController.SetDeploymentCameraView(isPlayer2: true);
            }
            else if (sync.deployingPlayerIndex == 2)
            {
                // Host (P1) receives P2's placement!
                foreach (var st in _p2Placed)
                {
                    if (st != null) Destroy(st.gameObject);
                }
                _p2Placed.Clear();

                foreach (var unit in sync.placedUnits)
                {
                    var cData = allCreatures.Find(c => c != null && c.CreatureName == unit.creatureName);
                    if (cData != null)
                    {
                        SpawnStackAt(cData, unit.count, 2, new Vector2Int(unit.posX, unit.posY));
                    }
                }

                // Both players are now deployed -> Commence Combat!
                StartCombatPhase();
            }
        }

        private void StartCombatPhase()
        {
            _currentState = SetupState.Combat;

            // Close deployment UI
            if (_deploymentHUD != null)
            {
                Destroy(_deploymentHUD);
            }

            // Make all armies visible again
            SetFactionVisibility(1, true);
            SetFactionVisibility(2, true);

            // Flip camera smoothly from Deployment forward view to Left-vs-Right Combat view
            var camController = FindFirstObjectByType<CameraControl.BattleCameraController>();
            if (camController != null) camController.SetCombatDefaultCameraView();

            // Disable/Enable BattleAIManager based on PVP settings
            var aiManager = FindFirstObjectByType<AI.BattleAIManager>();
            if (aiManager != null)
            {
                var aiField = typeof(AI.BattleAIManager).GetField("aiEnabled", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (aiField != null)
                {
                    aiField.SetValue(aiManager, !_isPVP);
                }
            }

            // Clear and Register participants in exact order on both machines
            if (_turnManager != null)
            {
                _turnManager.ClearParticipants();
            }

            // Sidelined Heroes (P1 and P2)
            var combatGameData = World.GameDataManager.Instance;
            bool registerP2Hero = _isPVP || (combatGameData != null && combatGameData.gameMode == GameDataManager.GameMode.QuickDuel && combatGameData.player2Hero != null);
            if (_sidelineHeroP1 != null)
            {
                _sidelineHeroP1.gameObject.SetActive(true);
                if (_turnManager != null) _turnManager.RegisterParticipant(_sidelineHeroP1);
            }
            if (_sidelineHeroP2 != null && registerP2Hero)
            {
                _sidelineHeroP2.gameObject.SetActive(true);
                if (_turnManager != null) _turnManager.RegisterParticipant(_sidelineHeroP2);
            }

            // With a fixed seed, only where the stacks stand counts, not the order in which they were placed
            if (combatGameData != null && combatGameData.ChallengeRngSeed != 0)
            {
                _p1Placed.RemoveAll(stack => stack == null);
                _p1Placed.Sort((a, b) => a.GridPosition.y != b.GridPosition.y ? a.GridPosition.y.CompareTo(b.GridPosition.y) : a.GridPosition.x.CompareTo(b.GridPosition.x));
            }

            // Placed Creature Stacks
            foreach (var stack in _p1Placed)
            {
                if (stack != null)
                {
                    stack.gameObject.SetActive(true);
                    if (_turnManager != null) _turnManager.RegisterParticipant(stack);
                }
            }
            foreach (var stack in _p2Placed)
            {
                if (stack != null)
                {
                    stack.gameObject.SetActive(true);
                    if (_turnManager != null) _turnManager.RegisterParticipant(stack);
                }
            }

            // Trigger combat start
            Network.GameNetManager.Instance?.ResetBattleActionSequence();
            Interaction.BattleInteractionManager.Instance?.ResetBattleSyncState();

            var gameData = World.GameDataManager.Instance;
            if (gameData != null && gameData.TryConsumePendingBattleRngSeed(out int syncedSeed))
            {
                BattleRng.InitializeShared(syncedSeed);
                Debug.Log($"[BattleSetupManager] Seeded BattleRng with fixed seed: {syncedSeed}");
            }
            else
            {
                int localSeed = System.Guid.NewGuid().GetHashCode();
                if (localSeed == 0) localSeed = 1;
                BattleRng.InitializeShared(localSeed);
                Debug.Log($"[BattleSetupManager] Seeded BattleRng with local seed: {localSeed}");
            }

            if (_turnManager != null)
            {
                _turnManager.StartBattle();
            }
        }

        private void DeployBotAI()
        {
            if (_gridManager == null) return;

            int gridWidth = _gridManager.Width;
            int gridHeight = _gridManager.Height;
            int allowedRows = GetAllowedDeploymentRows(2);

            // Gather all available valid non-obstacle coordinates for Player 2 start
            List<Vector2Int> validTiles = new List<Vector2Int>();
            bool botLow = !_p1IsAtLowIndex;

            if (_isVerticalLayout)
            {
                int minY = botLow ? 0 : (gridHeight - allowedRows);
                int maxY = botLow ? allowedRows : gridHeight;
                for (int y = minY; y < maxY; y++)
                {
                    for (int x = 0; x < gridWidth; x++)
                    {
                        Vector2Int pos = new Vector2Int(x, y);
                        Grid.Tile tile = _gridManager.GetTileAt(pos);
                        if (tile != null && !tile.IsObstacle)
                        {
                            validTiles.Add(pos);
                        }
                    }
                }
            }
            else
            {
                int minX = botLow ? 0 : (gridWidth - allowedRows);
                int maxX = botLow ? allowedRows : gridWidth;
                for (int x = minX; x < maxX; x++)
                {
                    for (int y = 0; y < gridHeight; y++)
                    {
                        Vector2Int pos = new Vector2Int(x, y);
                        Grid.Tile tile = _gridManager.GetTileAt(pos);
                        if (tile != null && !tile.IsObstacle)
                        {
                            validTiles.Add(pos);
                        }
                    }
                }
            }

            // Shuffle valid start locations
            var gameData = GameDataManager.Instance;
            BattleRng placementRng = new BattleRng(gameData != null && gameData.TryPeekPendingBattleRngSeed(out int seed) ? seed : Random.Range(1, int.MaxValue));
            for (int i = 0; i < validTiles.Count; i++)
            {
                Vector2Int temp = validTiles[i];
                int randomIndex = placementRng.Range(i, validTiles.Count);
                validTiles[i] = validTiles[randomIndex];
                validTiles[randomIndex] = temp;
            }

            for (int i = 0; i < _p2DraftedTypes.Count; i++)
            {
                int stackCount = _p2DraftedCounts[i];
                if (stackCount <= 0) continue;

                CreatureData data = _p2DraftedTypes[i];
                bool placed = false;

                for (int tIdx = 0; tIdx < validTiles.Count; tIdx++)
                {
                    Vector2Int candidate = validTiles[tIdx];
                    if (CanPlaceDuringSetup(candidate, 2, data != null && data.IsLarge))
                    {
                        SpawnStackAt(data, stackCount, 2, candidate);
                        _p2DraftedCounts[i] = 0; // completely placed
                        placed = true;
                        break;
                    }
                }

                if (!placed)
                {
                    Debug.LogWarning("[Bot Setup] Out of valid deployment tiles for bot stacks!");
                }
            }
        }

        private bool CanPlaceDuringSetup(Vector2Int anchor, int playerIndex, bool isLarge)
        {
            if (_gridManager == null) return false;
            int maxOffset = isLarge ? 1 : 0;
            for (int dx = 0; dx <= maxOffset; dx++)
            {
                for (int dy = 0; dy <= maxOffset; dy++)
                {
                    Vector2Int pos = new Vector2Int(anchor.x + dx, anchor.y + dy);
                    if (_gridManager.GetTileAt(pos) == null || !IsValidStartingTile(pos, playerIndex) || IsTileOccupiedDuringSetup(pos))
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        private void HandleDeploymentInput()
        {
            if (_gridManager == null || Camera.main == null || UnityEngine.InputSystem.Mouse.current == null || UI.BookScreen.IsAnyOpen)
                return;

            var net = Network.GameNetManager.Instance;
            int activePlayer = (_currentState == SetupState.Player1Deployment) ? 1 : 2;
            if (net != null && net.IsConnected)
            {
                if (net.LocalPlayerIndex != activePlayer)
                {
                    // Block placement/interaction during opponent's deployment in Multiplayer
                    return;
                }
            }

            // Highlight valid starting zone on Layer 1 (and clear stale Layer 3 focus)
            HighlightValidStartingColumns();

            if (UnityEngine.EventSystems.EventSystem.current != null
                && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
            {
                return;
            }

            Ray ray = Camera.main.ScreenPointToRay(UnityEngine.InputSystem.Mouse.current.position.ReadValue());
            bool hitSomething = Physics.Raycast(ray, out RaycastHit hit, 100f);

            // Right-click picks up an already placed unit of the current player to return it to reserve
            if (UnityEngine.InputSystem.Mouse.current.rightButton.wasPressedThisFrame && hitSomething)
            {
                CreatureStack clickedStack = hit.collider.GetComponentInParent<CreatureStack>();
                if (clickedStack != null && clickedStack.PlayerIndex == activePlayer)
                {
                    ReturnStackToReserve(clickedStack);
                    return;
                }

                // Anybody else shows their page
                var battleUI = FindFirstObjectByType<UI.BattleUIManager>();
                Heroes.Hero clickedHero = hit.collider.GetComponentInParent<Heroes.Hero>();
                if (battleUI != null && clickedStack != null) battleUI.ShowUnitInfoPanel(clickedStack);
                else if (battleUI != null && clickedHero != null) battleUI.ShowHeroInfoPanel(clickedHero);
            }

            // Live Layer-3 hover preview + left-click placement for selected reserve stack
            if (_selectedReserveIndex >= 0 && hitSomething)
            {
                Grid.Tile tile = hit.collider.GetComponentInParent<Grid.Tile>();
                if (tile != null)
                {
                    List<CreatureData> types = (activePlayer == 1) ? _p1DraftedTypes : _p2DraftedTypes;
                    List<int> counts = (activePlayer == 1) ? _p1DraftedCounts : _p2DraftedCounts;

                    if (_selectedReserveIndex < types.Count && _selectedReserveIndex < counts.Count)
                    {
                        CreatureData selectedData = types[_selectedReserveIndex];
                        int selectedCount = counts[_selectedReserveIndex];

                        if (selectedData != null && selectedCount > 0)
                        {
                            bool isLarge = selectedData.IsLarge;
                            bool canPlace;
                            Vector2Int resolvedAnchor;

                            if (isLarge)
                            {
                                canPlace = Interaction.BattleInteractionManager.TryResolveLargeFootprintOrigin(
                                    tile.GridPosition,
                                    Camera.main,
                                    origin => CanPlaceDuringSetup(origin, activePlayer, isLarge: true),
                                    out resolvedAnchor);
                            }
                            else
                            {
                                resolvedAnchor = tile.GridPosition;
                                canPlace = CanPlaceDuringSetup(resolvedAnchor, activePlayer, isLarge: false);
                            }

                            if (canPlace)
                            {
                                Color previewValidColor = new Color(1.0f, 0.84f, 0.24f, 0.96f);
                                int span = isLarge ? 1 : 0;
                                for (int dx = 0; dx <= span; dx++)
                                {
                                    for (int dy = 0; dy <= span; dy++)
                                    {
                                        Grid.Tile pTile = _gridManager.GetTileAt(new Vector2Int(resolvedAnchor.x + dx, resolvedAnchor.y + dy));
                                        if (pTile != null)
                                        {
                                            pTile.SetFocusHighlight(previewValidColor, isPathStep: false);
                                        }
                                    }
                                }

                                if (UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame)
                                {
                                    SpawnStackAt(selectedData, selectedCount, activePlayer, resolvedAnchor);
                                    counts[_selectedReserveIndex] = 0; // placed
                                    SelectFirstAvailableReserveIndex();
                                    RefreshDeploymentTray();
                                }
                            }
                            else if (IsValidStartingTile(tile.GridPosition, activePlayer))
                            {
                                // Show crisp red invalid footprint preview when hovered spot inside deploy zone is blocked
                                Vector2Int invalidAnchor = resolvedAnchor;
                                if (isLarge)
                                {
                                    Interaction.BattleInteractionManager.TryResolveLargeFootprintOrigin(
                                        tile.GridPosition,
                                        Camera.main,
                                        null,
                                        out invalidAnchor);
                                }

                                Color previewInvalidColor = new Color(0.95f, 0.24f, 0.20f, 0.85f);
                                int span = isLarge ? 1 : 0;
                                for (int dx = 0; dx <= span; dx++)
                                {
                                    for (int dy = 0; dy <= span; dy++)
                                    {
                                        Grid.Tile pTile = _gridManager.GetTileAt(new Vector2Int(invalidAnchor.x + dx, invalidAnchor.y + dy));
                                        if (pTile != null && !pTile.IsObstacle)
                                        {
                                            pTile.SetFocusHighlight(previewInvalidColor, isPathStep: false);
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        public int GetAllowedDeploymentRows(int playerIndex)
        {
            var gameData = GameDataManager.GetOrCreateInstance();
            if (gameData == null) return 2;

            bool p1HasTactics = gameData.player1Hero != null && gameData.player1Hero.HasUnlockedPerk("tactics");
            bool p2HasTactics = gameData.player2Hero != null && gameData.player2Hero.HasUnlockedPerk("tactics");

            // Tactics rule: If BOTH heroes have Tactics, both effects are cancelled!
            if (p1HasTactics && p2HasTactics) return 2;

            if (playerIndex == 1 && p1HasTactics) return 3;
            if (playerIndex == 2 && p2HasTactics) return 3;

            return 2;
        }

        private bool IsValidStartingTile(Vector2Int pos, int playerIndex)
        {
            if (_gridManager == null) return false;
            int width = _gridManager.Width;
            int height = _gridManager.Height;
            if (pos.x < 0 || pos.x >= width || pos.y < 0 || pos.y >= height) return false;

            int maxSideDepth = Mathf.Max(1, (_isVerticalLayout ? height : width) / 2);
            int allowedRows = Mathf.Clamp(GetAllowedDeploymentRows(playerIndex), 1, maxSideDepth);

            // Strictly enforce opposite sides: Player 1 = low index, Player 2 = high index
            bool checkLow = (playerIndex == 1) ? _p1IsAtLowIndex : !_p1IsAtLowIndex;

            if (_isVerticalLayout)
            {
                if (checkLow)
                {
                    return pos.y >= 0 && pos.y < allowedRows;
                }
                else
                {
                    return pos.y >= (height - allowedRows) && pos.y < height;
                }
            }
            else
            {
                if (checkLow)
                {
                    return pos.x >= 0 && pos.x < allowedRows;
                }
                else
                {
                    return pos.x >= (width - allowedRows) && pos.x < width;
                }
            }
        }

        private void HighlightValidStartingColumns()
        {
            if (_gridManager == null) return;

            int activePlayer = (_currentState == SetupState.Player1Deployment) ? 1 : 2;
            int width = _gridManager.Width;
            int height = _gridManager.Height;

            // Clear all grid colors first (cached tiles avoid per-frame scene scans)
            if (_cachedDeployTiles == null || _cachedDeployTiles.Length == 0)
            {
                _cachedDeployTiles = FindObjectsByType<Grid.Tile>(FindObjectsSortMode.None);
            }
            for (int i = 0; i < _cachedDeployTiles.Length; i++)
            {
                if (_cachedDeployTiles[i] != null)
                {
                    _cachedDeployTiles[i].ResetColor();
                }
            }

            Color deploymentHighlightColor = new Color(0.2f, 0.6f, 1f, 0.4f);

            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    Vector2Int pos = new Vector2Int(x, y);
                    if (IsValidStartingTile(pos, activePlayer))
                    {
                        var t = _gridManager.GetTileAt(pos);
                        if (t != null && !t.IsObstacle) t.SetColor(deploymentHighlightColor);
                    }
                }
            }
        }

        private bool IsTileOccupiedDuringSetup(Vector2Int pos)
        {
            if (_gridManager != null)
            {
                Grid.Tile tile = _gridManager.GetTileAt(pos);
                if (tile == null || tile.IsObstacle) return true;
            }
            foreach (var stack in _p1Placed)
            {
                if (stack != null && stack.OccupiesTile(pos)) return true;
            }
            foreach (var stack in _p2Placed)
            {
                if (stack != null && stack.OccupiesTile(pos)) return true;
            }
            return false;
        }

        private Vector3 GetWorldPositionOf(Vector2Int position)
        {
            if (_gridManager != null)
            {
                Grid.Tile tile = _gridManager.GetTileAt(position);
                if (tile != null)
                {
                    return tile.transform.position;
                }
            }
            return Vector3.zero;
        }

        private void SpawnStackAt(CreatureData data, int count, int playerIndex, Vector2Int position)
        {
            if (_gridManager == null) return;
            CreatureStack stack = SpawnStack(data, count, playerIndex, position);

            // Register in setup list
            if (playerIndex == 1)
            {
                _p1Placed.Add(stack);
            }
            else
            {
                _p2Placed.Add(stack);
            }
        }

        /// <summary>
        /// Creates a stack on the battlefield. Whoever joins a battle that has begun must also be registered with the TurnManager.
        /// </summary>
        public CreatureStack SpawnStack(CreatureData data, int count, int playerIndex, Vector2Int position)
        {
            Vector3 worldPos = GetWorldPositionOf(position);
            GameObject stackGo;

            if (troopPrefab != null)
            {
                stackGo = Instantiate(troopPrefab, worldPos, Quaternion.identity);
            }
            else
            {
                // Fallback creation
                stackGo = new GameObject(data.CreatureName);
                stackGo.transform.position = worldPos;
                stackGo.AddComponent<BoxCollider>().size = new Vector3(0.8f, 0.8f, 0.8f);

                // Add text label
                GameObject txtObj = new GameObject("StackSizeText");
                txtObj.transform.SetParent(stackGo.transform, false);
                txtObj.transform.localPosition = new Vector3(0f, 1f, 0f);
                TextMeshPro tmpText = txtObj.AddComponent<TextMeshPro>();
                tmpText.fontSize = 4;
                tmpText.alignment = TextAlignmentOptions.Center;
            }

            CreatureStack stack = stackGo.GetComponent<CreatureStack>();
            if (stack == null)
            {
                stack = stackGo.AddComponent<CreatureStack>();
            }

            // Check if text size label is null, assign dynamically if so
            var textMeshField = typeof(CreatureStack).GetField("stackSizeText", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (textMeshField != null && textMeshField.GetValue(stack) == null)
            {
                TextMeshPro childTmp = stackGo.GetComponentInChildren<TextMeshPro>();
                if (childTmp == null)
                {
                    GameObject txtObj = new GameObject("StackSizeText");
                    txtObj.transform.SetParent(stackGo.transform, false);
                    txtObj.transform.localPosition = new Vector3(0f, 1f, 0f);
                    childTmp = txtObj.AddComponent<TextMeshPro>();
                    childTmp.fontSize = 4;
                    childTmp.alignment = TextAlignmentOptions.Center;
                }
                textMeshField.SetValue(stack, childTmp);
            }

            stack.Initialize(data, count, playerIndex, position);
            stack.FaceDefaultDirection();
            return stack;
        }

        private void ReturnStackToReserve(CreatureStack stack)
        {
            if (_gridManager == null) return;

            // Return to reserve counts
            List<CreatureData> types = (stack.PlayerIndex == 1) ? _p1DraftedTypes : _p2DraftedTypes;
            List<int> counts = (stack.PlayerIndex == 1) ? _p1DraftedCounts : _p2DraftedCounts;

            int index = types.IndexOf(stack.Data);
            if (index >= 0)
            {
                counts[index] += stack.Count;
            }
            else
            {
                types.Add(stack.Data);
                counts.Add(stack.Count);
            }

            // Remove from placed lists
            if (stack.PlayerIndex == 1)
            {
                _p1Placed.Remove(stack);
            }
            else
            {
                _p2Placed.Remove(stack);
            }

            // Destroy game object
            Destroy(stack.gameObject);

            // Reset tray selection and refresh
            _selectedReserveIndex = -1;
            RefreshDeploymentTray();
        }

        public void SetFactionVisibility(int playerIndex, bool visible)
        {
            List<CreatureStack> placed = (playerIndex == 1) ? _p1Placed : _p2Placed;

            foreach (var stack in placed)
            {
                if (stack == null) continue;

                stack.gameObject.SetActive(visible);

                if (visible)
                {
                    // Always ensure root placeholder renderer remains disabled (prevents pink box overlay)
                    var rootRenderer = stack.GetComponent<MeshRenderer>();
                    if (rootRenderer != null)
                    {
                        rootRenderer.enabled = false;
                    }
                }
            }
        }

        private void HideWorldMapVisuals()
        {
            var worldGrid = FindFirstObjectByType<World.WorldGridManager>();
            if (worldGrid != null) worldGrid.gameObject.SetActive(false);

            var worldHero = FindFirstObjectByType<World.WorldHero>();
            if (worldHero != null) worldHero.gameObject.SetActive(false);
        }

        private void SpawnSidelineHeroes()
        {
            var existingHeroes = FindObjectsByType<Heroes.Hero>(FindObjectsSortMode.None);
            Heroes.Hero p1Hero = System.Array.Find(existingHeroes, h => h != null && h.PlayerIndex == 1 && h.transform.parent == null);
            if (p1Hero == null) p1Hero = System.Array.Find(existingHeroes, h => h != null && h.PlayerIndex == 1);

            Heroes.Hero p2Hero = System.Array.Find(existingHeroes, h => h != null && h.PlayerIndex == 2 && h.transform.parent == null);
            if (p2Hero == null) p2Hero = System.Array.Find(existingHeroes, h => h != null && h.PlayerIndex == 2);

            var gameData = World.GameDataManager.GetOrCreateInstance();
            HeroData leftHeroData = (_isPVP || gameData == null) ? (gameData != null ? gameData.player1Hero : null) : gameData.GetActiveHero();

            float heroGroundY = Grid.Tile.ArenaGroundSurfaceY;
            float sidelineCenterX = (_gridManager != null) ? ((_gridManager.Width - 1) * 0.5f) : 4.5f;
            float sidelineCenterZ = (_gridManager != null) ? ((_gridManager.Height - 1) * 0.5f) : 5.5f;
            float rightSidelineX = (_gridManager != null) ? ((_gridManager.Width - 1) + 1.55f) : 10.55f;
            float backSidelineZ = (_gridManager != null) ? ((_gridManager.Height - 1) + 1.55f) : 12.55f;
            float upperFlankX = 0.35f; // Low-X is Screen UP at default Combat Yaw = -90 deg
            float lowerFlankX = (_gridManager != null) ? ((_gridManager.Width - 1) - 0.35f) : 8.65f; // Opposite diagonal flank
            float upperFlankZ = (_gridManager != null) ? Mathf.Max(0f, (_gridManager.Height - 1) - 0.35f) : 10.65f;

            Vector3 arenaCenter = new Vector3(sidelineCenterX, heroGroundY, sidelineCenterZ);

            // Diagonal opposite sideline corners: Top-Left for Player 1, Bottom-Right (opposite diagonal) for Player 2
            Vector3 p1HeroPos = _isVerticalLayout
                ? new Vector3(upperFlankX, heroGroundY, -1.55f)
                : new Vector3(-1.55f, heroGroundY, upperFlankZ);
            Vector3 p2HeroPos = _isVerticalLayout
                ? new Vector3(lowerFlankX, heroGroundY, backSidelineZ)
                : new Vector3(rightSidelineX, heroGroundY, 0.35f);

            Vector3 p1InwardDir = ComputeHorizontalDirection(p1HeroPos, arenaCenter, _isVerticalLayout ? Vector3.forward : Vector3.right);
            Vector3 p2InwardDir = ComputeHorizontalDirection(p2HeroPos, arenaCenter, _isVerticalLayout ? Vector3.back : Vector3.left);

            // Spawn Player 1 Hero 3D Object on the upper-left flank (Active Player in PvE, Player 1 in PvP)
            if (p1Hero == null)
            {
                GameObject p1Obj = new GameObject("Player1_Hero3D");
                p1Obj.transform.position = p1HeroPos;
                p1Hero = p1Obj.AddComponent<Heroes.Hero>();
                var view = p1Obj.AddComponent<Heroes.Hero3DView>();
                view.ConfigureCombatHeroVisual(leftHeroData, 1, p1InwardDir);
            }
            else
            {
                p1Hero.transform.position = p1HeroPos;
                if (!p1Hero.TryGetComponent<Heroes.Hero3DView>(out Heroes.Hero3DView view))
                {
                    view = p1Hero.gameObject.AddComponent<Heroes.Hero3DView>();
                }
                view.ConfigureCombatHeroVisual(leftHeroData, 1, p1InwardDir);
            }

            HeroData rightHeroData = (gameData != null) ? gameData.player2Hero : null;

            // Set Player 1 Hero stats from leftHeroData (including Artifacts & Set Bonuses)
            if (leftHeroData != null)
            {
                p1Hero.SetStats(leftHeroData.GetTotalAttack(), leftHeroData.GetTotalDefense(), leftHeroData.GetTotalSpellPower(), leftHeroData.GetTotalKnowledge(), leftHeroData.GetTotalMorale(), leftHeroData.GetTotalLuck(), leftHeroData.heroName, leftHeroData.heroPortrait, 1);
                p1Hero.SyncSpellsFromData(leftHeroData);
                Debug.Log($"[Hero Stats Applied] Left Sideline Hero '{p1Hero.Name}' stats set from '{leftHeroData.heroName}' (with Artifacts) -> Attack: {p1Hero.Attack}, Defense: {p1Hero.Defense}, Morale: {p1Hero.Morale}, Luck: {p1Hero.Luck}, Known Spells: {p1Hero.Spells.Count}");
            }

            // Spawn Player 2 Hero 3D Object on the upper-right flank ONLY in PVP or Quick Duel (NEVER in Challenge mode)
            bool isChallenge = gameData != null &&
                (gameData.battleLaunchMode == GameDataManager.BattleLaunchMode.Challenge || gameData.gameMode == GameDataManager.GameMode.Challenge);
            bool isQuickDuel = gameData != null &&
                (gameData.battleLaunchMode == GameDataManager.BattleLaunchMode.QuickDuel || gameData.gameMode == GameDataManager.GameMode.QuickDuel);
            bool shouldSpawnP2Hero = !isChallenge && (_isPVP || (isQuickDuel && rightHeroData != null));

            if (!shouldSpawnP2Hero && p2Hero != null)
            {
                p2Hero.gameObject.SetActive(false);
                p2Hero = null;
            }

            if (p2Hero == null && shouldSpawnP2Hero)
            {
                GameObject p2Obj = new GameObject("Player2_Hero3D");
                p2Obj.transform.position = p2HeroPos;
                p2Hero = p2Obj.AddComponent<Heroes.Hero>();

                int att = rightHeroData != null ? rightHeroData.GetTotalAttack() : 5;
                int def = rightHeroData != null ? rightHeroData.GetTotalDefense() : 5;
                int sp = rightHeroData != null ? rightHeroData.GetTotalSpellPower() : 5;
                int kn = rightHeroData != null ? rightHeroData.GetTotalKnowledge() : 5;
                int mor = rightHeroData != null ? rightHeroData.GetTotalMorale() : 0;
                int lck = rightHeroData != null ? rightHeroData.GetTotalLuck() : 0;
                string hName = rightHeroData != null ? rightHeroData.heroName : "Player 2 Hero";
                Sprite portrait = rightHeroData != null ? rightHeroData.heroPortrait : null;

                p2Hero.SetStats(att, def, sp, kn, mor, lck, hName, portrait, 2);
                if (rightHeroData != null) p2Hero.SyncSpellsFromData(rightHeroData);

                _sidelineHeroP2 = p2Hero;
                var view = p2Obj.AddComponent<Heroes.Hero3DView>();
                view.ConfigureCombatHeroVisual(rightHeroData, 2, p2InwardDir);
            }
            else if (shouldSpawnP2Hero && p2Hero != null)
            {
                p2Hero.transform.position = p2HeroPos;
                if (rightHeroData != null)
                {
                    p2Hero.SetStats(
                        rightHeroData.GetTotalAttack(),
                        rightHeroData.GetTotalDefense(),
                        rightHeroData.GetTotalSpellPower(),
                        rightHeroData.GetTotalKnowledge(),
                        rightHeroData.GetTotalMorale(),
                        rightHeroData.GetTotalLuck(),
                        rightHeroData.heroName,
                        rightHeroData.heroPortrait,
                        2);
                    p2Hero.SyncSpellsFromData(rightHeroData);
                }
                if (!p2Hero.TryGetComponent<Heroes.Hero3DView>(out Heroes.Hero3DView view))
                {
                    view = p2Hero.gameObject.AddComponent<Heroes.Hero3DView>();
                }
                view.ConfigureCombatHeroVisual(rightHeroData, 2, p2InwardDir);
                _sidelineHeroP2 = p2Hero;
            }
            else
            {
                _sidelineHeroP2 = null;
            }

            _sidelineHeroP1 = p1Hero;
            ApplySidelineHeroFacing();
            StartCoroutine(ApplySidelineHeroFacingNextFrame());

            // Assign HeroOwner to all placed & scene creature stacks
            var allSceneStacks = FindObjectsByType<CreatureStack>(FindObjectsSortMode.None);
            foreach (var stack in allSceneStacks)
            {
                if (stack == null) continue;
                if (stack.PlayerIndex == 1)
                {
                    stack.HeroOwner = p1Hero;
                    stack.ApplyHeroModifiers(leftHeroData);
                }
                else if (stack.PlayerIndex == 2)
                {
                    if (shouldSpawnP2Hero && p2Hero != null && rightHeroData != null)
                    {
                        stack.HeroOwner = p2Hero;
                        stack.ApplyHeroModifiers(rightHeroData);
                    }
                    else
                    {
                        // Pure neutral monster stack (Challenge / World Map neutral battle): zero enemy hero modifiers
                        stack.HeroOwner = null;
                    }
                }
            }
        }

        private static Vector3 ComputeHorizontalDirection(Vector3 fromPos, Vector3 toPos, Vector3 fallbackDir)
        {
            Vector3 dir = toPos - fromPos;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f)
            {
                return dir.normalized;
            }
            return fallbackDir;
        }

        private void ApplySidelineHeroFacing()
        {
            float heroGroundY = Grid.Tile.ArenaGroundSurfaceY;
            float sidelineCenterX = (_gridManager != null) ? ((_gridManager.Width - 1) * 0.5f) : 4.5f;
            float sidelineCenterZ = (_gridManager != null) ? ((_gridManager.Height - 1) * 0.5f) : 5.5f;
            Vector3 arenaCenter = new Vector3(sidelineCenterX, heroGroundY, sidelineCenterZ);

            Vector3 p1Fallback = _isVerticalLayout ? Vector3.forward : Vector3.right;
            Vector3 p2Fallback = _isVerticalLayout ? Vector3.back : Vector3.left;

            if (_sidelineHeroP1 != null)
            {
                Vector3 p1Facing = ComputeHorizontalDirection(_sidelineHeroP1.transform.position, arenaCenter, p1Fallback);
                var p1View = _sidelineHeroP1.GetComponent<Heroes.Hero3DView>();
                if (p1View != null) p1View.SetFacingDirection(p1Facing);
                else _sidelineHeroP1.transform.rotation = Quaternion.LookRotation(p1Facing);
            }
            if (_sidelineHeroP2 != null)
            {
                Vector3 p2Facing = ComputeHorizontalDirection(_sidelineHeroP2.transform.position, arenaCenter, p2Fallback);
                var p2View = _sidelineHeroP2.GetComponent<Heroes.Hero3DView>();
                if (p2View != null) p2View.SetFacingDirection(p2Facing);
                else _sidelineHeroP2.transform.rotation = Quaternion.LookRotation(p2Facing);
            }
        }

        private System.Collections.IEnumerator ApplySidelineHeroFacingNextFrame()
        {
            yield return null;
            ApplySidelineHeroFacing();
        }
        #endregion
    }
}
