using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using HommClone.Creatures;
using HommClone.Grid;
using HommClone.Turns;

namespace HommClone.Interaction
{
    /// <summary>
    /// Player input for activated abilities: choosing a target, showing what would happen, and using them.
    /// </summary>
    public partial class BattleInteractionManager
    {
        private static readonly Color AbilityEnemyColor = new Color(0.95f, 0.24f, 0.20f, 0.65f);
        private static readonly Color AbilityFriendColor = new Color(0.30f, 0.75f, 1.0f, 0.70f);

        private bool _isAbilityTargetingMode = false;
        private readonly List<CreatureStack> _abilityTargets = new List<CreatureStack>();

        public bool IsAbilityTargetingMode => _isAbilityTargetingMode;

        /// <summary>
        /// Uses the active stack's ability at once if it needs no target, otherwise lets the player choose one.
        /// Asking again while choosing cancels.
        /// </summary>
        public void StartAbility()
        {
            if (_isAbilityTargetingMode)
            {
                CancelAbilityTargeting();
                return;
            }
            if (_isBusy || _turnManager == null || !(_turnManager.ActiveUnit is CreatureStack user) || !user.CanUseAbility()) return;
            if (_isSpellTargetingMode) CancelSpellTargeting();

            AbilityTarget kind = CombatRules.GetAbilityTarget(user.Ability);
            if (kind == AbilityTarget.Nothing)
            {
                UseAbility(user, null, user.GridPosition);
                return;
            }

            _abilityTargets.Clear();
            if (kind != AbilityTarget.Tile) _abilityTargets.AddRange(_turnManager.ActiveStacks.FindAll(user.CanTargetWithAbility));
            _isAbilityTargetingMode = true;
            ClearHighlights();
            if (_uiManager != null)
            {
                _uiManager.HideHoverTooltip();
                _uiManager.ShowTargetingHint(user.AbilityName, kind == AbilityTarget.Tile ? "Left-Click a tile: Use" : "Left-Click a marked stack: Use");
            }
        }

        public void CancelAbilityTargeting()
        {
            _isAbilityTargetingMode = false;
            _abilityTargets.Clear();
            ClearHighlights();
            if (_cursorManager != null) _cursorManager.SetDefault();
            if (_uiManager != null)
            {
                _uiManager.HideHoverTooltip();
                _uiManager.HideSpellTargetingHint();
            }
        }

        private void HandleAbilityTargeting(CreatureStack user)
        {
            if (_uiManager != null) _uiManager.HideHoverTooltip();
            if (_cursorManager != null) _cursorManager.SetDefault();
            ClearHighlights();
            _hasActiveHighlights = true;
            MarkTiles(user, ActiveStandingColor);
            foreach (CreatureStack candidate in _abilityTargets) MarkTiles(candidate, candidate.PlayerIndex == user.PlayerIndex ? AbilityFriendColor : AbilityEnemyColor);

            Ray ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
            CreatureStack target = null;
            Vector2Int tile;
            if (CombatRules.GetAbilityTarget(user.Ability) == AbilityTarget.Tile)
            {
                Tile hovered = ResolveUnderlyingTile(ray);
                if (hovered == null) return;
                tile = hovered.GridPosition;
            }
            else
            {
                target = FindHoveredStack(ray, user.PlayerIndex);
                if (target == null || target.IsDead) return;
                tile = user.Ability == ActivatedAbility.Leap ? ChooseLeapTile(user, target, ray) : target.GridPosition;
            }

            AbilityPreview preview = user.PreviewAbility(target, tile);
            ShowPreview(user, preview);
            ShowAbilityTooltip(user, preview);
            if (!preview.isValid) return;

            if (_cursorManager != null) _cursorManager.SetAbility();
            if (Mouse.current.leftButton.wasPressedThisFrame) UseAbility(user, target, tile);
        }

        /// <summary>
        /// Landing tile of a leap: the one closest to the pointer.
        /// </summary>
        private static Vector2Int ChooseLeapTile(CreatureStack user, CreatureStack target, Ray ray)
        {
            Vector2Int best = target.GridPosition;
            float bestDistance = float.MaxValue;
            var ground = new Plane(Vector3.up, new Vector3(0f, Tile.ArenaGroundSurfaceY, 0f));
            Vector3 pointer = ground.Raycast(ray, out float enter) ? ray.GetPoint(enter) : target.transform.position;
            foreach (Vector2Int tile in user.FindLeapTiles(target))
            {
                Vector3 offset = user.GetWorldPositionForGrid(tile) - pointer;
                float distance = offset.x * offset.x + offset.z * offset.z;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                best = tile;
            }
            return best;
        }

        private void MarkTiles(CreatureStack stack, Color color)
        {
            foreach (Vector2Int position in stack.GetOccupiedTiles())
            {
                Tile tile = _gridManager.GetTileAt(position);
                if (tile != null) tile.SetPrimaryRangeHighlight(color);
            }
        }

        /// <summary>
        /// Marks whom an ability without a target would hit, while the pointer is on its button.
        /// </summary>
        private void ShowInstantAbilityArea(CreatureStack user)
        {
            if (user == null || CombatRules.GetAbilityTarget(user.Ability) != AbilityTarget.Nothing) return;
            _hasActiveHighlights = true;
            ShowPreview(user, user.PreviewAbility(null, user.GridPosition));
        }

        private void ShowPreview(CreatureStack user, AbilityPreview preview)
        {
            foreach (Vector2Int position in preview.area) FocusTile(position, SplashTileColor);
            foreach (Vector2Int position in preview.destination) FocusTile(position, MoveDestinationColor);
            foreach (CreatureStack.SideHit hit in preview.hits)
            {
                Color color = hit.stack.PlayerIndex == user.PlayerIndex ? SplashAllyColor : AttackTargetColor;
                foreach (Vector2Int position in hit.stack.GetOccupiedTiles()) FocusTile(position, color);
            }
        }

        private void ShowAbilityTooltip(CreatureStack user, AbilityPreview preview)
        {
            if (_uiManager == null) return;
            _uiManager.ShowHoverTooltip(Mouse.current.position.ReadValue(), DescribeAbility(user, preview));
            if (preview.hits.Count > 0)
            {
                CreatureStack.SideHit first = preview.hits[0];
                _uiManager.SetCombatLogHoverPreview($"{user.AbilityName}. Damage: {FormatRange(first.minDamage, first.maxDamage)} (Kills: {FormatKills(first)}).{preview.effects.Replace("\n", " | ")}");
            }
        }

        /// <summary>
        /// Tooltip text for using the ability as previewed.
        /// </summary>
        public static string DescribeAbility(CreatureStack user, AbilityPreview preview)
        {
            var text = new System.Text.StringBuilder($"<color={UI.MedievalUITheme.HexGold}><b>{user.AbilityName}</b></color>");
            if (!preview.isValid)
            {
                return text.Append($"\n<color={UI.MedievalUITheme.HexCrimson}>{preview.problem}</color>").ToString();
            }

            bool hitsFriend = false;
            foreach (CreatureStack.SideHit hit in preview.hits)
            {
                hitsFriend |= hit.stack.PlayerIndex == user.PlayerIndex && hit.maxDamage > 0;
                text.Append(preview.hits.Count == 1 ? "\nKills: " : $"\n{hit.stack.Name}: kills ");
                text.Append(hit.maxDamage > 0 ? $"<color=#FF4444>{FormatKills(hit)}</color>" : "0 (immune)");
                if (hit.chance < 1f) text.Append($" ({hit.chance:P0})");
                if (CombatRules.IsPhysicalDamage(user.Ability) && CombatRules.CanMiss(user.Traits, hit.stack.Traits)) text.Append($" (chance to miss: {CombatRules.IncorporealMissChance:P0})");
            }
            if (CombatRules.IsDamaging(user.Ability)) text.Append($"\nRetaliation: {(preview.canRetaliate ? "Yes" : "No")}");
            text.Append(preview.effects);
            if (hitsFriend) text.Append($"\n<color={UI.MedievalUITheme.HexCrimson}><b>Warning: Friendly Fire!</b></color>");
            return text.ToString();
        }

        private static string FormatKills(CreatureStack.SideHit hit)
        {
            return FormatRange(hit.stack.CalculateCasualties(hit.stack, hit.minDamage), hit.stack.CalculateCasualties(hit.stack, hit.maxDamage));
        }

        private void UseAbility(CreatureStack user, CreatureStack target, Vector2Int tile)
        {
            CancelAbilityTargeting();
            IsBusy = true;

            var net = Network.GameNetManager.Instance;
            if (net != null && net.IsConnected)
            {
                net.BroadcastBattleAction(new Network.NetBattleActionData
                {
                    actionType = Network.NetBattleActionType.UseAbility,
                    unitPos = user.GridPosition,
                    targetPos = target != null ? target.GridPosition : tile,
                    attackFromPos = tile
                });
            }
            StartCoroutine(user.UseAbilityCoroutine(target, tile, EndTurn));
        }

        private CreatureStack FindAbilityTarget(CreatureStack user, Network.NetBattleActionData action)
        {
            AbilityTarget kind = CombatRules.GetAbilityTarget(user.Ability);
            return kind == AbilityTarget.Nothing || kind == AbilityTarget.Tile
                ? null
                : _gridManager.GetVisibleCreatureAt(action.targetPos, action.sourcePlayerIndex);
        }

        /// <summary>
        /// Gives up the battle on behalf of the player whose turn it is.
        /// </summary>
        public void Flee()
        {
            if (_isBusy || _turnManager == null || _turnManager.ActiveUnit == null) return;
            int player = _turnManager.ActiveUnit.PlayerIndex;
            var net = Network.GameNetManager.Instance;
            if (net != null && net.IsConnected) net.BroadcastBattleAction(new Network.NetBattleActionData { actionType = Network.NetBattleActionType.Flee });
            _turnManager.Flee(player);
        }
    }
}
