using System.Collections.Generic;
using HommClone.Towns;
using HommClone.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace HommClone.World
{
    /// <summary>
    /// What the pointer shows on the adventure map: the action a click would lead to, what lies there and how far it is.
    /// </summary>
    public partial class WorldMapManager
    {
        private WorldHoverLabelUI _hoverLabel;
        private Vector2Int _hoverTile = new Vector2Int(-1, -1);
        private Component _hoverObject;
        private Vector2Int _hoverHeroTile;
        private float _hoverMovement;
        private int _hoverVersion = -1;
        private WorldCursor _hoverCursor;
        private string _hoverText = "";
        private readonly List<PathDayEnd> _pathDays = new List<PathDayEnd>();

        private void LateUpdate()
        {
            if (!CanHover())
            {
                ClearHover();
                if (_dock != null && _dock.isActiveAndEnabled) ShowLabel(_dock.HoverText);
                return;
            }

            Vector2 pointer = Mouse.current.position.ReadValue();
            if (!TryPickWorldTarget(Camera.main.ScreenPointToRay(pointer), out WorldTarget target))
            {
                ClearHover();
                return;
            }
            if (target.Object == null) target.Object = FindObjectOn(target.Tile);

            HeroData hero = _activeHero != null ? _activeHero.Data : null;
            Vector2Int heroTile = _activeHero != null ? _activeHero.GridPosition : new Vector2Int(-1, -1);
            float movement = hero != null ? hero.currentMovementPoints : 0f;
            int version = WorldEntityRegistry.GetOrCreateInstance().Version;
            bool isSame = target.Tile == _hoverTile && target.Object == _hoverObject && heroTile == _hoverHeroTile
                && Mathf.Approximately(movement, _hoverMovement) && version == _hoverVersion;
            if (!isSame)
            {
                _hoverTile = target.Tile;
                _hoverObject = target.Object;
                _hoverHeroTile = heroTile;
                _hoverMovement = movement;
                _hoverVersion = version;
                _hoverText = DescribeTarget(target, out _hoverCursor);
            }
            WorldCursors.Show(_hoverCursor);
            ShowLabel(_hoverText);
        }

        private void ShowLabel(string text)
        {
            if (string.IsNullOrEmpty(text) && _hoverLabel == null) return;
            if (_hoverLabel == null) _hoverLabel = WorldHoverLabelUI.Create(null);
            _hoverLabel.Show(text);
            _hoverLabel.Follow(Mouse.current.position.ReadValue());
        }

        private void OnDisable() => ClearHover();

        private bool CanHover()
        {
            if (Mouse.current == null || Camera.main == null || _gridManager == null) return false;
            if (_activeHero != null && _activeHero.IsMoving) return false;
            if (MedievalUITheme.IsAnyModalOpen()) return false;
            var net = Network.GameNetManager.Instance;
            if (net != null && !net.IsMyTurn()) return false;
            if (_cachedCameraController != null && _cachedCameraController.IsRightDragRotating) return false;
            return EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject();
        }

        private void ClearHover()
        {
            WorldCursors.Show(WorldCursor.Default);
            _hoverTile = new Vector2Int(-1, -1);
            _hoverObject = null;
            if (_hoverLabel != null) _hoverLabel.Hide();
        }

        /// <summary>
        /// The pointer often hits the ground beside a small object that stands on the same tile.
        /// </summary>
        private Component FindObjectOn(Vector2Int tile)
        {
            var registry = WorldEntityRegistry.GetOrCreateInstance();
            registry.EnsureSceneSyncedOnce();
            WorldTown town = registry.FindTownOccupyingTile(tile);
            if (town != null) return town;
            foreach (WorldMonsterStack monster in registry.Monsters) if (IsOn(monster, tile, monster != null ? monster.GridPosition : default) && monster.Count > 0) return monster;
            foreach (WorldHero hero in registry.Heroes) if (hero != _activeHero && IsOn(hero, tile, hero != null ? hero.GridPosition : default)) return hero;
            foreach (WorldMine mine in registry.Mines) if (IsOn(mine, tile, mine != null ? mine.GridPosition : default)) return mine;
            foreach (WorldResourcePickable pickable in registry.Pickables) if (IsOn(pickable, tile, pickable != null ? pickable.GridPosition : default)) return pickable;
            foreach (WorldTreasureChest chest in registry.Chests) if (IsOn(chest, tile, chest != null ? chest.GridPosition : default)) return chest;
            foreach (WorldArtifactPickable artifact in registry.Artifacts) if (IsOn(artifact, tile, artifact != null ? artifact.GridPosition : default)) return artifact;
            foreach (WorldSpellShrine shrine in registry.Shrines) if (IsOn(shrine, tile, shrine != null ? shrine.GridPosition : default)) return shrine;
            foreach (WorldAdventureLandmark landmark in registry.Landmarks) if (IsOn(landmark, tile, landmark != null ? landmark.GridPosition : default)) return landmark;
            foreach (WorldAdventureDwelling dwelling in registry.Dwellings) if (IsOn(dwelling, tile, dwelling != null ? dwelling.GridPosition : default)) return dwelling;
            return null;
        }

        private static bool IsOn(Component worldObject, Vector2Int tile, Vector2Int position) =>
            worldObject != null && worldObject.gameObject.activeInHierarchy && position == tile;

        // --- Text and pointer ---

        private string DescribeTarget(WorldTarget target, out WorldCursor cursor)
        {
            WorldMonsterStack guard = null;
            string text = target.Object != null ? DescribeObject(target.Object, target.Tile, out guard) : "";

            bool hasWay = TryResolveMovePathForHero(_activeHero, target.Tile, true, out List<Vector2Int> path, out _,
                out bool hasInteraction, out _, out bool isCombat, target.Town);
            if (!hasWay)
            {
                cursor = _activeHero == null || target.Tile == _activeHero.GridPosition ? WorldCursor.Default : WorldCursor.Blocked;
                return AddLine(text, target.Object != null && _activeHero != null ? Tint("No free way there", MedievalUITheme.HexCrimson) : "");
            }

            cursor = isCombat ? WorldCursor.Attack
                : !hasInteraction ? WorldCursor.Walk
                : target.Object is WorldResourcePickable || target.Object is WorldTreasureChest || target.Object is WorldArtifactPickable ? WorldCursor.PickUp
                : WorldCursor.Enter;

            if (guard != null) text = AddLine(text, Tint($"Guarded by {DescribeCount(guard)}", MedievalUITheme.HexCrimson));
            WorldMonsterStack enemy = target.Object as WorldMonsterStack ?? guard;
            if (enemy != null) text = AddLine(text, DescribeThreat(enemy));

            int days = GetPathDays(path, _pathDays);
            if (days > 1) return AddLine(text, Tint($"{days} days away", MedievalUITheme.HexGold));
            if (path.Count <= 1) return text;
            float cost = _gridManager.CalculatePathMovementCost(path, _activeHero.Data);
            return AddLine(text, Tint($"Movement: {cost:0.#} of {_activeHero.Data.currentMovementPoints:0.#}", MedievalUITheme.HexMuted));
        }

        private string DescribeObject(Component worldObject, Vector2Int tile, out WorldMonsterStack guard)
        {
            guard = null;
            WorldObjectInfo.ObjectInfoCardData card = WorldObjectInfo.GetObjectCardData(worldObject.gameObject);
            string objectName = worldObject is WorldMine namedMine ? namedMine.DisplayName : card.Title;
            string title = $"<b>{Tint(MedievalUITheme.SanitizeAscii(objectName), MedievalUITheme.HexGold)}</b>";
            if (!(worldObject is WorldMonsterStack) && !(worldObject is WorldHero) && !(worldObject is WorldTown)) CheckGuardedInteraction(tile, out guard);

            int player = GetLocalOrActivePlayerIndex();
            switch (worldObject)
            {
                case WorldMonsterStack monster:
                    return AddLine(title, MonsterInspectionUI.GetVagueDescriptor(monster.Count));
                case WorldMine mine:
                    return AddLine(title, $"+{mine.DailyIncome:N0} {mine.MineType} a day, {DescribeOwner(mine.OwnerPlayerIndex, player)}");
                case WorldTown town:
                    return AddLine(title, $"{town.Faction} town, {DescribeOwner(town.OwnerPlayerIndex, player)}");
                case WorldResourcePickable pickable:
                    return AddLine(title, $"+{pickable.Amount:N0} {pickable.ResourceType}");
                case WorldTreasureChest _:
                    return AddLine(title, "Gold or experience");
                case WorldAdventureDwelling dwelling:
                    string creature = dwelling.CreatureData != null ? dwelling.CreatureData.CreatureName : "Troops";
                    return AddLine(title, dwelling.AvailableCount > 0 ? $"{dwelling.AvailableCount} {creature} to hire" : "Nobody left to hire this week");
                case WorldHero hero:
                    return AddLine(title, $"Level {(hero.Data != null ? hero.Data.level : 1)}, player {hero.PlayerIndex}");
                case WorldAdventureLandmark _:
                    return AddLine(AddLine(title, card.Description), card.BadgeText.StartsWith("VISITED") ? Tint("Already visited", MedievalUITheme.HexMuted) : "");
                case WorldSpellShrine _:
                    return AddLine(title, card.BadgeText == "VISITED" ? "The hero already knows this spell" : "Teaches this spell");
                default:
                    return AddLine(title, card.Description);
            }
        }

        private static string DescribeOwner(int owner, int player) => owner == player ? "yours" : owner == 0 ? "unclaimed" : $"player {owner}";

        private static string DescribeCount(WorldMonsterStack monster)
        {
            string name = monster.CreatureData != null ? monster.CreatureData.CreatureName : "monsters";
            return $"{name}: {MonsterInspectionUI.GetVagueDescriptor(monster.Count)}";
        }

        /// <summary>
        /// Compares the power of the monsters with the army of the hero.
        /// </summary>
        private string DescribeThreat(WorldMonsterStack monster)
        {
            return _activeHero != null && TryGetThreat(_activeHero.Data, monster, out string level, out string color) ? $"Threat: {Tint(level, color)}" : "";
        }

        internal static bool TryGetThreat(HeroData hero, WorldMonsterStack monster, out string level, out string color)
        {
            level = color = "";
            if (hero == null || hero.army == null || monster.CreatureData == null) return false;
            float own = 0f;
            foreach (ArmySlot slot in hero.army)
            {
                if (slot != null && slot.creatureData != null) own += slot.creatureData.ManualPower * slot.count;
            }
            float enemy = monster.CreatureData.ManualPower * monster.Count;
            if (own <= 0f || enemy <= 0f) return false;

            float share = enemy / own;
            level = share < 0.15f ? "Trivial" : share < 0.35f ? "Low" : share < 0.65f ? "Moderate" : share < 1f ? "Challenging" : share < 1.6f ? "Dangerous" : "Deadly";
            color = share < 0.35f ? MedievalUITheme.HexEmerald : share < 1f ? MedievalUITheme.HexGold : MedievalUITheme.HexCrimson;
            return true;
        }

        private static string Tint(string text, string color) => $"<color={color}>{text}</color>";

        private static string AddLine(string text, string line) => string.IsNullOrEmpty(line) ? text : string.IsNullOrEmpty(text) ? line : $"{text}\n{line}";

        // --- Days on the way ---

        /// <summary>
        /// Splits a path into days the way the hero walks it: movement that is left over in the evening is lost.
        /// </summary>
        /// <param name="ends">Receives the last tile of every day except the one of arrival.</param>
        /// <returns>The day of arrival, 1 for today.</returns>
        private int GetPathDays(List<Vector2Int> path, List<PathDayEnd> ends)
        {
            ends.Clear();
            HeroData hero = _activeHero != null ? _activeHero.Data : null;
            if (hero == null || path == null) return 1;

            int day = 1;
            float full = hero.GetEffectiveMaxMovementPoints();
            float left = hero.currentMovementPoints;
            for (int i = 1; i < path.Count; i++)
            {
                float cost = WorldGridManager.GetStepMovementCost(hero, _gridManager.GetTileType(path[i]), WorldGridManager.IsStepDiagonal(path[i - 1], path[i]));
                if (cost > left + 0.0001f)
                {
                    ends.Add(new PathDayEnd(path[i - 1], day));
                    day++;
                    left = full;
                }
                left -= cost;
            }
            return day;
        }
    }
}
