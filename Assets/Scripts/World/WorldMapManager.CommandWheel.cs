using System.Collections.Generic;
using System.Text;
using HommClone.Towns;
using HommClone.UI;
using HommClone.World.TurnLogic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HommClone.World
{
    /// <summary>
    /// The hexagonal command panel, its keyboard shortcuts, and journeys that take more than one day.
    /// </summary>
    public partial class WorldMapManager
    {
        private WorldCommandWheel _wheel;
        private Canvas _wheelCanvas;
        // Where each player's hero was last sent and has not arrived yet, by player index
        private readonly Vector2Int?[] _journeys = new Vector2Int?[3];
        private int _startedTurnPlayer;
        private int _startedTurnDay;
        private bool _hasWeekMessage;

        private void CreateCommandWheel()
        {
            HideSceneWheel();

            // Not below this object: the map generator clears everything there
            var canvasObject = new GameObject("WorldCommandWheel_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _wheelCanvas = canvasObject.GetComponent<Canvas>();
            _wheelCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _wheelCanvas.sortingOrder = 25;
            MedievalUITheme.ConfigureCanvasScaler(canvasObject.GetComponent<CanvasScaler>());

            _wheel = WorldCommandWheel.Create(canvasObject.transform);
            _wheel.Describe = DescribeWheelButton;
            _wheel.EndTurn.Clicked += OnEndTurnClicked;
            _wheel.Hero.Clicked += OnHeroHUDClicked;
            _wheel.Kingdom.Clicked += ShowKingdomReport;
            _wheel.Town.Clicked += OpenNextTown;
            _wheel.Menu.Clicked += () => WorldInGameMenuUI.GetOrCreateInstance().ToggleMenu();
            _wheel.Skills.Clicked += OpenHeroSkills;
            _wheel.Move.Clicked += ContinueJourney;
            StartCoroutine(HeroCharacterSheetUI.Prepare());
        }

        /// <summary>
        /// The scene still holds the picture that stood in for the panel.
        /// </summary>
        private void HideSceneWheel()
        {
            if (endTurnButton != null)
            {
                Transform panel = endTurnButton.transform.parent;
                bool isOwnPanel = panel != null && panel.GetComponent<Canvas>() == null;
                (isOwnPanel ? panel.gameObject : endTurnButton.gameObject).SetActive(false);
            }
            if (dayProgressImage != null) dayProgressImage.gameObject.SetActive(false);
        }

        private void UpdateCommandWheel(bool isMyTurn)
        {
            if (_wheel == null) return;
            bool isModalOpen = MedievalUITheme.IsAnyModalOpen();
            _wheel.SetVisible(!isModalOpen);
            if (isModalOpen && KingdomReportUI.Instance != null) KingdomReportUI.Instance.Hide();

            bool isIdle = isMyTurn && (_activeHero == null || !_activeHero.IsMoving);
            _wheel.EndTurn.SetUsable(isIdle);
            _wheel.Hero.SetUsable(_activeHero != null);
            _wheel.Skills.SetUsable(_activeHero != null);
            _wheel.Move.SetUsable(isIdle && _canHeroMove);
            _wheel.Town.SetUsable(isIdle && _hasTown);
            _wheel.EndTurn.SetGlowing(isIdle && !_canHeroMove && _townsToBuild.Count == 0);

            var manager = GameDataManager.Instance;
            if (!isMyTurn || manager == null) return;
            ShowWeekMessage(manager, isModalOpen);
            if (_startedTurnPlayer == manager.activePlayerIndex && _startedTurnDay == manager.currentDay) return;
            if (_startedTurnDay > 0) _wheel.EndTurn.TurnIconOver();
            _startedTurnPlayer = manager.activePlayerIndex;
            _startedTurnDay = manager.currentDay;
            HandleTurnStarted(manager);
        }

        private bool _canHeroMove;
        private bool _hasTown;
        private readonly List<TownData> _townsToBuild = new List<TownData>();

        private void RefreshCommandWheel(GameDataManager manager)
        {
            int player = GetLocalOrActivePlayerIndex();
            PlayerResources resources = manager.GetActiveResources();
            List<TownData> towns = GetFriendlyPlayerTowns(player);
            _hasTown = towns.Count > 0;
            _townsToBuild.Clear();
            foreach (TownData town in towns)
            {
                if (town.CanBuildAnything(resources)) _townsToBuild.Add(town);
            }
            _canHeroMove = CanHeroStillMove();
            if (_wheel != null) _wheel.SetDay(TurnEconomyRules.GetDayOfWeek(manager.currentDay));
        }

        private bool CanHeroStillMove()
        {
            WorldHero hero = GetActiveWorldHero();
            if (hero == null || hero.Data == null || _gridManager == null) return false;
            for (int x = -1; x <= 1; x++)
            {
                for (int y = -1; y <= 1; y++)
                {
                    var tile = new Vector2Int(hero.GridPosition.x + x, hero.GridPosition.y + y);
                    if ((x == 0 && y == 0) || !_gridManager.IsValidGridPosition(tile) || !_gridManager.IsPassable(tile)) continue;
                    float cost = WorldGridManager.GetStepMovementCost(hero.Data, _gridManager.GetTileType(tile), x != 0 && y != 0);
                    if (cost <= hero.Data.currentMovementPoints + 0.0001f) return true;
                }
            }
            return false;
        }

        // --- Dock ---

        private WorldDockUI _dock;
        private readonly List<HeroData> _ownHeroes = new List<HeroData>();
        private TownData _selectedTown;

        private void CreateDock()
        {
            if (movementProgressImage != null) movementProgressImage.gameObject.SetActive(false);
            if (heroHUDPortraitImage != null) heroHUDPortraitImage.gameObject.SetActive(false);
            if (heroHUDButton != null) heroHUDButton.gameObject.SetActive(false);

            RectTransform cluster = WorldMinimapUI.GetOrCreateInstance().ClusterRootRect;
            if (cluster == null) return;
            _dock = WorldDockUI.Create(cluster);
            _dock.HeroClicked += (hero, isOpening) =>
            {
                if (isOpening) HeroCharacterSheetUI.GetOrCreateInstance().ShowWindow(hero);
                else GlideCameraTo(FindWorldHeroForData(hero));
            };
            _dock.TownClicked += (town, isOpening) =>
            {
                _selectedTown = town;
                if (isOpening) OpenFriendlyTownScreen(town, FindWorldTownForData(town));
                else FocusCameraOnTown(town);
                RefreshDock(GameDataManager.GetOrCreateInstance());
            };
        }

        private void RefreshDock(GameDataManager manager)
        {
            if (_dock == null) CreateDock();
            if (_dock == null) return;
            var net = Network.GameNetManager.Instance;
            WorldHero activeHero = GetActiveWorldHero();
            int player = GetLocalOrActivePlayerIndex();
            _dock.Refresh(GetOwnHeroes(), activeHero != null ? activeHero.Data : null, GetFriendlyPlayerTowns(player), _townsToBuild, _selectedTown, net == null || net.IsMyTurn());
        }

        /// <summary>
        /// The living heroes of the player who sits at this computer.
        /// </summary>
        internal List<HeroData> GetOwnHeroes()
        {
            int player = GetLocalOrActivePlayerIndex();
            _ownHeroes.Clear();
            foreach (WorldHero hero in WorldEntityRegistry.GetOrCreateInstance().Heroes)
            {
                if (hero != null && hero.Data != null && hero.PlayerIndex == player) _ownHeroes.Add(hero.Data);
            }
            return _ownHeroes;
        }

        internal void LookAtHero(HeroData hero) => GlideCameraTo(FindWorldHeroForData(hero));

        private static WorldHero FindWorldHeroForData(HeroData data)
        {
            foreach (WorldHero hero in WorldEntityRegistry.GetOrCreateInstance().Heroes)
            {
                if (hero != null && hero.Data == data) return hero;
            }
            return null;
        }

        // --- What the buttons say ---

        private string DescribeWheelButton(CommandWheelButton button)
        {
            if (button == _wheel.EndTurn) return DescribeEndTurn();
            if (button == _wheel.Hero) return Tip("Hero", "H", "Opens the character sheet.");
            if (button == _wheel.Kingdom) return Tip("Kingdom", "K", "Shows the income and the recruits of the week.");
            if (button == _wheel.Menu) return Tip("Game menu", "Esc", "Save, load and settings.");
            if (button == _wheel.Skills) return Tip("Skills and abilities", "B", "Opens what the hero has learned.");
            if (button == _wheel.Town)
            {
                if (!_hasTown) return Tip("Town", "T", "You do not own a town.");
                return Tip("Town", "T", _townsToBuild.Count > 0 ? $"{_townsToBuild[0].townName} can still build today." : "Nothing left to build today.");
            }
            return DescribeMove();
        }

        private string DescribeMove()
        {
            if (_activeHero == null || _activeHero.Data == null) return Tip("Move", "C", "You have no hero.");
            string movement = $"Movement left: {_activeHero.Data.currentMovementPoints:0.#} of {_activeHero.Data.GetEffectiveMaxMovementPoints():0.#}";
            if (!_canHeroMove) return Tip("Move", "C", $"The hero is tired until tomorrow.\n{movement}");
            bool hasRoute = _selectedPath != null || _journeys[_activeHero.PlayerIndex].HasValue;
            return Tip(hasRoute ? "Continue the journey" : "Find the hero", "C", movement);
        }

        private string DescribeEndTurn()
        {
            var text = new StringBuilder();
            if (_canHeroMove && _activeHero != null && _activeHero.Data != null)
            {
                text.Append($"{_activeHero.Data.heroName} can still move ({_activeHero.Data.currentMovementPoints:0.#} left).\n");
            }
            foreach (TownData town in _townsToBuild) text.Append($"{town.townName} can still build.\n");
            if (text.Length == 0) text.Append("Everything is done for today.");
            return Tip("End turn", "E", text.ToString().TrimEnd());
        }

        private static string Tip(string title, string key, string text) =>
            $"<b><color={MedievalUITheme.HexGold}>{title}</color></b>  <size=80%><color={MedievalUITheme.HexMuted}>[{key}]</color></size>\n{MedievalUITheme.SanitizeAscii(text)}";

        // --- Shortcuts ---

        /// <returns>True when a key was used, so the pointer is left alone this frame.</returns>
        private bool HandleShortcuts()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || Turns.TurnManager.IsAnyInputFieldFocused()) return false;
            if (keyboard.eKey.wasPressedThisFrame) OnEndTurnClicked();
            else if (keyboard.hKey.wasPressedThisFrame) OnHeroHUDClicked();
            else if (keyboard.tKey.wasPressedThisFrame) OpenNextTown();
            else if (keyboard.bKey.wasPressedThisFrame) OpenHeroSkills();
            else if (keyboard.kKey.wasPressedThisFrame) ShowKingdomReport();
            else if (keyboard.cKey.wasPressedThisFrame) ContinueJourney();
            else return false;
            return true;
        }

        private void OpenHeroSkills()
        {
            if (_activeHero != null && _activeHero.Data != null) HeroCharacterSheetUI.GetOrCreateInstance().ShowWindow(_activeHero.Data, HeroPage.Skills);
        }

        /// <summary>
        /// Opens the first town that can still build, or else the one shown in the dock.
        /// </summary>
        private void OpenNextTown()
        {
            if (_activeHero != null && _activeHero.IsMoving) return;
            List<TownData> towns = GetFriendlyPlayerTowns(GetLocalOrActivePlayerIndex());
            if (towns.Count == 0) return;
            TownData town = _townsToBuild.Count > 0 ? _townsToBuild[0] : towns.Contains(_selectedTown) ? _selectedTown : towns[0];
            OpenFriendlyTownScreen(town, FindWorldTownForData(town));
        }

        private void ShowKingdomReport()
        {
            var report = KingdomReportUI.GetOrCreateInstance();
            if (report.IsOpen)
            {
                report.Hide();
                return;
            }
            var manager = GameDataManager.GetOrCreateInstance();
            int daysLeft = TurnEconomyRules.DaysPerWeek - TurnEconomyRules.GetDayOfWeek(manager.currentDay) + 1;
            string note = daysLeft == 1 ? "New recruits arrive tomorrow" : $"New recruits arrive in {daysLeft} days";
            report.Show("Your kingdom", note, manager, GetLocalOrActivePlayerIndex(), false);
        }

        // --- Journeys ---

        private void SetJourney(Vector2Int? target)
        {
            if (_activeHero != null && _activeHero.PlayerIndex > 0 && _activeHero.PlayerIndex < _journeys.Length) _journeys[_activeHero.PlayerIndex] = target;
        }

        /// <summary>
        /// Walks on along the shown path or towards the last target. Without one, the camera finds the hero.
        /// </summary>
        private void ContinueJourney()
        {
            if (_activeHero == null || _activeHero.IsMoving) return;
            if (_selectedPath != null || ShowJourney()) FollowSelectedPath();
            else GlideCameraTo(GetActiveWorldHero());
        }

        private void GlideCameraTo(WorldHero hero)
        {
            if (_cachedCameraController == null) _cachedCameraController = FindFirstObjectByType<WorldCameraController>();
            if (hero != null && _cachedCameraController != null) _cachedCameraController.FocusOnWorldPoint(hero.transform.position);
        }

        private bool ShowJourney()
        {
            if (_activeHero == null) return false;
            Vector2Int? target = _journeys[_activeHero.PlayerIndex];
            if (!target.HasValue) return false;
            if (SelectPathTo(target.Value)) return true;
            SetJourney(null);
            return false;
        }

        private void HandleTurnStarted(GameDataManager manager)
        {
            ShowJourney();
            _hasWeekMessage = manager.currentDay > 1 && TurnEconomyRules.GetDayOfWeek(manager.currentDay) == 1;
            if (KingdomReportUI.Instance != null) KingdomReportUI.Instance.Hide();
        }

        /// <summary>
        /// Waits until the ribbon with the player's name is gone and no window is open.
        /// </summary>
        private void ShowWeekMessage(GameDataManager manager, bool isModalOpen)
        {
            var announcement = TurnAnnouncementUI.Instance;
            if (!_hasWeekMessage || isModalOpen || (announcement != null && announcement.IsShowing)) return;
            _hasWeekMessage = false;
            KingdomReportUI.GetOrCreateInstance().Show($"Week {manager.currentWeek} begins", "New recruits have arrived", manager, GetLocalOrActivePlayerIndex(), true);
        }
    }
}
