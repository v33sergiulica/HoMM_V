using UnityEngine;
using HommClone.Creatures;

namespace HommClone.AI
{
    /// <summary>
    /// Activated abilities as candidate actions. Only uses that achieve something are searched.
    /// </summary>
    public static partial class MinimaxSearchEngine
    {
        /// <summary>
        /// Adds the most promising uses of the stack's ability. `reach` must be the stack's own, from GetActiveReach.
        /// </summary>
        /// <param name="includeEffects">Whether to add uses that only pay off on a later turn.</param>
        private static void AddAbilityCandidates(VirtualBattleState state, VirtualStackState user, ReachMap reach, bool includeEffects, ActionBuffer candidates, SearchContext context)
        {
            if (!state.CanUseAbility(user)) return;

            float killBonus = context.settings.weightKillShot * 0.01f;
            switch (user.ability)
            {
                case ActivatedAbility.DeathWail:
                case ActivatedAbility.Explosion:
                    float value = state.CalculateAreaValue(user, user.gridPosition, killBonus);
                    if (value > 0f) AddAbility(candidates, user, 0, user.gridPosition, 3, value);
                    break;

                case ActivatedAbility.BerserkerRage:
                    // Never searched if it would hit a friend
                    VirtualStackState victim = state.FindBerserkVictim(user, reach, out Vector2Int from, out int walk);
                    if (victim == null || victim.playerIndex == user.playerIndex) break;
                    MinimaxAction rage = AddAbility(candidates, user, victim.id, user.gridPosition, 2, 0f);
                    rage.destinationTile = from;
                    rage.tilesWalked = walk;
                    SetAttackOrder(rage, state.CalculateBerserkDamage(user, victim, from, walk), victim, 2);
                    break;

                case ActivatedAbility.ScatterShot:
                case ActivatedAbility.Stormcaller:
                    int squares = state.FindBestSquares(user, killBonus, context.settings.weightShots,
                        context.blastCenters, context.blastTurned, context.blastValues, context.blastCenters.Length);
                    AddTileUses(user, squares, candidates, context);
                    break;

                case ActivatedAbility.BattleDive:
                case ActivatedAbility.RushDive:
                    if (includeEffects) AddTileUses(user, state.FindBestDives(user, killBonus, context.blastCenters, context.blastValues, context.blastCenters.Length), candidates, context);
                    break;

                case ActivatedAbility.Leap:
                    AddLeaps(state, user, candidates, context);
                    break;

                case ActivatedAbility.ManaFeed:
                case ActivatedAbility.Channeling:
                    VirtualStackState hero = state.heroes.Find(user.playerIndex == 1 ? IsFirstPlayers : IsSecondPlayers);
                    bool castsSpells = hero != null && hero.spells != null && hero.spells.Length > 0;
                    if (includeEffects && castsSpells) AddAbility(candidates, user, 0, user.gridPosition, 2, 0f);
                    break;

                case ActivatedAbility.SiphonMana:
                case ActivatedAbility.Dash:
                case ActivatedAbility.RageOfTheForest:
                case ActivatedAbility.Invisibility:
                    if (includeEffects) AddAbility(candidates, user, 0, user.gridPosition, 2, 0f);
                    break;

                default:
                    if (includeEffects || CombatRules.IsDamaging(user.ability) || user.ability == ActivatedAbility.LayHands ||
                        user.ability == ActivatedAbility.Repair || user.ability == ActivatedAbility.ResurrectAllies)
                    {
                        AddTargetedUses(state, user, reach, candidates, context);
                    }
                    break;
            }
        }

        private static readonly System.Predicate<VirtualStackState> IsFirstPlayers = hero => hero.playerIndex == 1;
        private static readonly System.Predicate<VirtualStackState> IsSecondPlayers = hero => hero.playerIndex == 2;

        private static void AddTileUses(VirtualStackState user, int count, ActionBuffer candidates, SearchContext context)
        {
            for (int i = 0; i < count; i++) AddAbility(candidates, user, 0, context.blastCenters[i], 3, context.blastValues[i]);
        }

        private static void AddLeaps(VirtualBattleState state, VirtualStackState user, ActionBuffer candidates, SearchContext context)
        {
            int start = candidates.Count;
            foreach (var enemy in state.stacks)
            {
                if (enemy.IsDead || enemy.playerIndex == user.playerIndex || enemy.IsHiddenFrom(user.playerIndex)) continue;
                if (!state.FindLeapTile(user, enemy, context.settings.weightShots, out Vector2Int tile, out int damage)) continue;
                MinimaxAction leap = AddAbility(candidates, user, enemy.id, tile, 2, 0f);
                leap.destinationTile = tile;
                SetAttackOrder(leap, damage, enemy, 2);
            }
            candidates.KeepBest(start, context.blastCenters.Length);
        }

        /// <summary>
        /// Threat map that also covers the tiles the stack could leap to.
        /// </summary>
        private static float[] AddLeapTiles(VirtualBattleState state, VirtualStackState active, ActionBuffer candidates, float[] threatMap)
        {
            ReachMap reach = null;
            for (int i = 0; active.ability == ActivatedAbility.Leap && i < candidates.Count; i++)
            {
                if (candidates[i].actionType != MinimaxActionType.UseAbility) continue;
                reach ??= state.GetActiveReach(active);
                int cell = state.ToCell(candidates[i].destinationTile);
                if (reach.steps[cell] >= 0) continue;
                reach.steps[cell] = 0;
                reach.tiles[reach.count++] = cell;
            }
            if (reach == null && threatMap != null) return threatMap;
            return state.CalculateThreatMap(active, reach ?? state.GetActiveReach(active));
        }

        private static void AddTargetedUses(VirtualBattleState state, VirtualStackState user, ReachMap reach, ActionBuffer candidates, SearchContext context)
        {
            int start = candidates.Count;
            bool canShoot = user.CanShoot && !state.IsShooterBlocked(user);
            foreach (var target in state.stacks)
            {
                if (!state.CanTargetWithAbility(user, target, reach, out Vector2Int destination, out int steps)) continue;

                bool isFriendly = target.playerIndex == user.playerIndex;
                bool isShooter = target.CanShoot;
                int damage = 0;
                float value = target.Power;
                switch (user.ability)
                {
                    case ActivatedAbility.CallLightning:
                    case ActivatedAbility.StormBolt:
                    case ActivatedAbility.Flamestrike:
                    case ActivatedAbility.HarmTouch:
                        damage = state.CalculateStrikeDamage(user, target);
                        // An ordinary shot that hurts at least as much makes the ability pointless
                        if (canShoot && state.CalculateRangedDamage(user, target) >= Mathf.Min(damage, target.TotalHealth)) continue;
                        break;
                    case ActivatedAbility.HarpoonStrike:
                        damage = state.CalculateStrikeDamage(user, target);
                        break;
                    case ActivatedAbility.LayHands:
                    case ActivatedAbility.Repair:
                        int healing = target.maxHealth - target.currentHealth;
                        if (user.ability == ActivatedAbility.Repair) healing = CombatRules.GetRepairAmount(user.count, target.currentHealth, target.maxHealth);
                        value = (float)healing / Mathf.Max(1, target.maxHealth) * target.aiValuePerUnit + (target.IsCursed ? 0.1f * target.Power : 0f);
                        break;
                    case ActivatedAbility.ResurrectAllies:
                        value = (float)Mathf.Min(target.MissingHealth, CombatRules.GetAllyResurrection(user.count)) / target.maxHealth * target.aiValuePerUnit;
                        break;
                    case ActivatedAbility.TeleportOther:
                        // Worth it to pin a shooter, or to free a friendly one
                        if (!isShooter || isFriendly != state.IsShooterBlocked(target)) continue;
                        break;
                    case ActivatedAbility.StealAmmunition:
                        if (state.IsShooterBlocked(target)) value *= 0.5f;
                        break;
                    case ActivatedAbility.WheelOfFortune:
                        // Spinning again for somebody who already has the luck mostly wastes a charge
                        if (isFriendly ? target.fortuneLuck > 0 : target.fortuneLuck < 0) continue;
                        break;
                    case ActivatedAbility.RandomCurse:
                    case ActivatedAbility.RandomBlessing:
                        value = state.GetRandomSpellValue(user, target, context.settings.weightTempo);
                        if (value <= 0f) continue;
                        break;
                }

                MinimaxAction use = AddAbility(candidates, user, target.id, target.gridPosition, 2, value);
                use.destinationTile = destination;
                use.tilesWalked = steps;
                if (use.dealsDamage) SetAttackOrder(use, damage, target, 3);
            }
            candidates.KeepBest(start, context.blastCenters.Length);
        }

        private static MinimaxAction AddAbility(ActionBuffer candidates, VirtualStackState user, int targetId, Vector2Int tile, int orderClass, float orderValue)
        {
            MinimaxAction use = candidates.Add(MinimaxActionType.UseAbility, user.id, targetId, user.gridPosition);
            use.targetTile = tile;
            use.dealsDamage = CombatRules.IsDamaging(user.ability);
            use.isHoldingBack = !use.dealsDamage;
            use.orderClass = orderClass;
            use.orderValue = orderValue;
            return use;
        }
    }
}
