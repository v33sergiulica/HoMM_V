using UnityEngine;
using HommClone.Creatures;

namespace HommClone.AI
{
    /// <summary>
    /// Simulation of the activated abilities. Mirrors CreatureStack.Abilities, with random effects at their expected value.
    /// </summary>
    public partial class VirtualBattleState
    {
        private const int ExpectedFortune = (1 + CombatRules.MaxFortune) / 2;
        private const float PendingDiveShare = 0.5f; // The enemy may still walk away from where a dive will strike

        /// <summary>
        /// Where a stack that is not on the board is kept: far from everybody, including other such stacks.
        /// </summary>
        public static Vector2Int GetPlaceOffBoard(int stackIndex) => CombatRules.OffBoard + new Vector2Int(-10 * stackIndex, 0);

        private VirtualStackState FindHero(int player)
        {
            foreach (var hero in heroes)
            {
                if (hero.playerIndex == player) return hero;
            }
            return null;
        }

        private int GetStrongestChannel(int player)
        {
            int strongest = 0;
            foreach (var stack in stacks)
            {
                if (!stack.IsDead && stack.playerIndex == player) strongest = Mathf.Max(strongest, stack.channelBonus);
            }
            return strongest;
        }

        /// <summary>
        /// Spell Power of a caster; a hero's includes the strongest Channeling of its army.
        /// </summary>
        public int GetSpellPower(VirtualStackState caster)
        {
            return caster.isHero ? caster.heroSpellPower + GetStrongestChannel(caster.playerIndex) : caster.SpellPower;
        }

        private float GetShotShare(VirtualStackState shooter, Vector2Int tile)
        {
            return CombatRules.GetClearShare(shooter.confusion.amount) * (clouds == null ? 1f : clouds.GetShotShare(tile, shooter.isLarge));
        }

        /// <summary>
        /// Expected damage a stack takes for ending its turn on this tile under a thundercloud.
        /// </summary>
        private int GetCloudDamage(VirtualStackState stack, Vector2Int tile)
        {
            int damage = clouds == null ? 0 : clouds.GetDamage(tile, stack.isLarge);
            if (damage == 0) return 0;
            GetNeighbourTraits(stack, out CreatureTrait allies, out CreatureTrait enemies);
            damage = GetHarm(stack, CombatRules.GetSpellDamage(damage, Spells.SpellElement.Air, stack.traits, allies, enemies, 0f));
            return CombatRules.CanResistMagic(stack.traits, allies) ? Mathf.RoundToInt(damage * (1f - CombatRules.SpellResistChance)) : damage;
        }

        private void RevealBesideEnemy(VirtualStackState stack)
        {
            if (stack.invisibleTurns > 0 && IsShooterBlocked(stack)) stack.invisibleTurns = 0;
        }

        /// <summary>
        /// Walks a stack to a tile it ends its move on, which may take it through a Firewall or over mines. Stopping next to an enemy
        /// gives an invisible stack away.
        /// </summary>
        public void Walk(VirtualStackState stack, Vector2Int tile, int steps)
        {
            WallCrossing wall = default;
            bool hasWalls = fire != null && fire.HasWalls;
            bool hasMines = tile != stack.gridPosition && MeetsMines(stack);
            if (hasMines || (hasWalls && tile != stack.gridPosition))
            {
                RefreshOccupants();
                ScanReach(stack, null, Scratch.probeReach);
                if (hasWalls) FindWallsOnRoute(stack, tile, Scratch.probeReach, out wall, out _);
            }
            Burn(stack, wall);
            if (hasMines) TriggerMines(stack, tile, Scratch.probeReach);
            stack.MoveTo(tile, steps);
            RevealBesideEnemy(stack);
        }

        private void PutAt(VirtualStackState stack, Vector2Int tile)
        {
            stack.gridPosition = tile;
            stack.hasMoved = true;
            TriggerMines(stack, tile);
            RevealBesideEnemy(stack);
        }

        // --- Who can use it, and on whom ---

        /// <summary>
        /// Whether the rules allow the stack to use its ability this turn. Whether there is somebody to use it on
        /// is up to the search.
        /// </summary>
        public bool CanUseAbility(VirtualStackState user)
        {
            if (user.ability == ActivatedAbility.None || user.abilityUses <= 0 || user.IsOffBoard) return false;
            return CombatRules.CanUse(new AbilityUser
            {
                ability = user.ability,
                usesLeft = user.abilityUses,
                count = user.count,
                canShoot = user.CanShoot && !IsShooterBlocked(user),
                isHeld = user.entanglers != 0UL && GetHolders(user) != 0UL,
                touchesEnemy = user.ability == ActivatedAbility.Invisibility && IsShooterBlocked(user),
                isInEffect = user.dashTurns > 0 || user.invisibleTurns > 0,
                amount = GetAbilityAmount(user)
            });
        }

        private int GetAbilityAmount(VirtualStackState user)
        {
            VirtualStackState hero;
            switch (user.ability)
            {
                case ActivatedAbility.BerserkerRage:
                    return 1;
                case ActivatedAbility.ManaFeed:
                    hero = FindHero(user.playerIndex);
                    return hero != null ? Mathf.Min(user.currentMana, hero.maxMana - hero.currentMana) : 0;
                case ActivatedAbility.SiphonMana:
                    hero = FindHero(3 - user.playerIndex);
                    return hero != null ? CombatRules.GetSiphonedMana(user.count, hero.currentMana) : 0;
                case ActivatedAbility.Channeling:
                    hero = FindHero(user.playerIndex);
                    return hero != null ? CombatRules.GetChannelBonus(user.SpellPower, hero.knowledge) - GetStrongestChannel(user.playerIndex) : 0;
                case ActivatedAbility.StealAmmunition:
                    return CombatRules.GetStolenAmmo(user.count, user.weeklyGrowth);
                default:
                    return 0;
            }
        }

        private bool IsAnchored(VirtualStackState stack) => !CanBeMoved(stack) || IsHoldingSomebody(stack);

        /// <summary>
        /// Whether the ability works on this target. Leap is not covered, see FindLeapTile.
        /// </summary>
        /// <param name="reach">From GetActiveReach for the user.</param>
        /// <param name="tile">Where the user walks for an ability that needs a touch, otherwise its own tile.</param>
        /// <param name="steps">Length of that walk.</param>
        public bool CanTargetWithAbility(VirtualStackState user, VirtualStackState target, ReachMap reach, out Vector2Int tile, out int steps)
        {
            tile = user.gridPosition;
            steps = 0;
            if (target.IsDead || target.IsHiddenFrom(user.playerIndex)) return false;
            int walk = FindTileBeside(user, target, reach, out Vector2Int walkTile);
            bool isTeleport = user.ability == ActivatedAbility.TeleportOther;
            bool isValid = CombatRules.CanTarget(user.ability, new AbilityVictim
            {
                isSelf = target == user,
                isFriendly = target.playerIndex == user.playerIndex,
                isInvisible = target.invisibleTurns > 0,
                isWounded = target.currentHealth < target.maxHealth,
                hasLosses = target.MissingHealth > 0,
                isCursed = target.IsCursed,
                isAnchored = isTeleport && IsAnchored(target),
                isAdjacent = AreAdjacent(user.gridPosition, user.isLarge, target.gridPosition, target.isLarge),
                isInReach = walk >= 0,
                hasRoom = !isTeleport || FindTeleportTile(user, target, out _),
                ammo = target.isRanged ? target.currentAmmo : 0,
                spellImmunity = target.immunity.amount,
                canBeCleansed = user.ability == ActivatedAbility.RandomBlessing && CouldCleanse(user, target),
                traits = target.traits
            });
            if (isValid && CombatRules.IsTouch(user.ability))
            {
                tile = walkTile;
                steps = walk;
            }
            return isValid;
        }

        // --- Tiles ---

        /// <summary>
        /// Shortest walk to a tile next to the target, or -1 if it is out of reach.
        /// </summary>
        private int FindTileBeside(VirtualStackState user, VirtualStackState target, ReachMap reach, out Vector2Int best)
        {
            best = user.gridPosition;
            int bestSteps = -1;
            int margin = user.isLarge ? 2 : 1;
            int span = target.isLarge ? 2 : 1;
            for (int y = Mathf.Max(0, target.gridPosition.y - margin); y <= Mathf.Min(gridHeight - 1, target.gridPosition.y + span); y++)
            {
                for (int x = Mathf.Max(0, target.gridPosition.x - margin); x <= Mathf.Min(gridWidth - 1, target.gridPosition.x + span); x++)
                {
                    int steps = reach.steps[x + y * gridWidth];
                    Vector2Int tile = new Vector2Int(x, y);
                    if (steps < 0 || (bestSteps >= 0 && !CombatRules.IsBetterTile(steps, tile, bestSteps, best))) continue;
                    best = tile;
                    bestSteps = steps;
                }
            }
            return bestSteps;
        }

        /// <summary>
        /// Whom Berserker Rage attacks, and from where. Null if nobody is within reach.
        /// </summary>
        public VirtualStackState FindBerserkVictim(VirtualStackState user, ReachMap reach, out Vector2Int tile, out int steps)
        {
            tile = user.gridPosition;
            steps = 0;
            VirtualStackState best = null;
            for (int pass = 0; pass < 2 && best == null; pass++)
            {
                foreach (var stack in stacks)
                {
                    if (stack == user || stack.IsDead || stack.IsHiddenFrom(user.playerIndex) || (stack.playerIndex == user.playerIndex) != (pass == 1)) continue;
                    int walk = FindTileBeside(user, stack, reach, out Vector2Int walkTile);
                    if (walk < 0 || (best != null && !CombatRules.IsBetterTile(walk, stack.gridPosition, steps, best.gridPosition))) continue;
                    best = stack;
                    tile = walkTile;
                    steps = walk;
                }
            }
            return best;
        }

        /// <summary>
        /// The most promising place to leap at the target: the damage from there, plus shooters pinned, minus other
        /// enemies around. The occupants must be up to date (GetActiveReach).
        /// </summary>
        public bool FindLeapTile(VirtualStackState user, VirtualStackState target, float shotWeight, out Vector2Int best, out int damage)
        {
            best = user.gridPosition;
            damage = 0;
            float bestValue = float.NegativeInfinity;
            int self = stacks.IndexOf(user) + 1;
            int margin = user.isLarge ? 2 : 1;
            int span = target.isLarge ? 2 : 1;
            for (int x = target.gridPosition.x - margin; x <= target.gridPosition.x + span; x++)
            {
                for (int y = target.gridPosition.y - margin; y <= target.gridPosition.y + span; y++)
                {
                    Vector2Int tile = new Vector2Int(x, y);
                    if (!CombatRules.IsInLeapRange(CombatRules.GetLeapDistance(user.gridPosition, tile), user.speed) || !IsFree(x, y, user.isLarge, self, self)) continue;
                    int tileDamage = CalculateLeapDamage(user, target, tile);
                    float value = GetDamageValue(target, tileDamage, 0f);
                    foreach (var enemy in stacks)
                    {
                        if (enemy == target || enemy.IsDead || enemy.IsObject || enemy.playerIndex == user.playerIndex) continue;
                        if (!AreAdjacent(tile, user.isLarge, enemy.gridPosition, enemy.isLarge)) continue;
                        value += enemy.CanShoot ? GetShotValue(enemy) * shotWeight : -0.05f * user.Power;
                    }
                    if (value <= bestValue) continue;
                    bestValue = value;
                    best = tile;
                    damage = tileDamage;
                }
            }
            return bestValue > float.NegativeInfinity;
        }

        private int CalculateLeapDamage(VirtualStackState user, VirtualStackState target, Vector2Int tile)
        {
            Vector2Int realPosition = user.gridPosition;
            bool hadMoved = user.hasMoved;
            int bonus = CombatRules.GetLeapAttackBonus(user.attack, CombatRules.GetLeapDistance(realPosition, tile));
            user.gridPosition = tile;
            user.hasMoved = true;
            user.attack += bonus;
            int damage = CalculateMeleeAttackDamage(user, target, 0);
            user.attack -= bonus;
            user.hasMoved = hadMoved;
            user.gridPosition = realPosition;
            return damage;
        }

        /// <summary>
        /// Expected damage of the attack Berserker Rage would make from this tile.
        /// </summary>
        public int CalculateBerserkDamage(VirtualStackState user, VirtualStackState target, Vector2Int tile, int steps)
        {
            Vector2Int realPosition = user.gridPosition;
            int shift = Mathf.Max(0, user.defense);
            user.gridPosition = tile;
            user.attack += shift;
            int damage = CalculateMeleeAttackDamage(user, target, steps);
            user.attack -= shift;
            user.gridPosition = realPosition;
            return damage;
        }

        private bool FindTeleportTile(VirtualStackState user, VirtualStackState target, out Vector2Int best)
        {
            best = target.gridPosition;
            int bestDistance = -1;
            int self = stacks.IndexOf(target) + 1;
            int margin = target.isLarge ? 2 : 1;
            int span = user.isLarge ? 2 : 1;
            for (int x = user.gridPosition.x - margin; x <= user.gridPosition.x + span; x++)
            {
                for (int y = user.gridPosition.y - margin; y <= user.gridPosition.y + span; y++)
                {
                    Vector2Int tile = new Vector2Int(x, y);
                    int distance = CombatRules.GetCentreDistance(target.gridPosition, target.isLarge, tile, target.isLarge);
                    if (bestDistance >= 0 && !CombatRules.IsBetterTile(distance, tile, bestDistance, best)) continue;
                    if (CombatRules.GetFootprintDistance(tile, target.isLarge, user.gridPosition, user.isLarge) != 1 || !IsFree(x, y, target.isLarge, self, self)) continue;
                    best = tile;
                    bestDistance = distance;
                }
            }
            return bestDistance >= 0;
        }

        /// <summary>
        /// Rush Dive returns as close as possible to where it began. Battle Dive lands anywhere, on average in the middle.
        /// </summary>
        private Vector2Int ChooseLandingTile(VirtualStackState diver)
        {
            RefreshOccupants();
            Vector2Int goal = diver.ability == ActivatedAbility.RushDive ? diver.diveOrigin : new Vector2Int(gridWidth / 2, gridHeight / 2);
            Vector2Int best = diver.diveOrigin;
            int bestDistance = int.MaxValue;
            int self = stacks.IndexOf(diver) + 1;
            for (int y = 0; y < gridHeight; y++)
            {
                for (int x = 0; x < gridWidth; x++)
                {
                    Vector2Int tile = new Vector2Int(x, y);
                    int distance = CombatRules.GetLeapDistance(goal, tile);
                    if (distance >= bestDistance || !IsFree(x, y, diver.isLarge, self, self)) continue;
                    best = tile;
                    bestDistance = distance;
                }
            }
            return best;
        }

        // --- Damage ---

        private AbilityStrike GetStrike(VirtualStackState user, Vector2Int tile)
        {
            int rawDamage = user.CalculateRawDamage();
            if (CombatRules.IsAimedShot(user.ability)) rawDamage = CombatRules.ScaleRawDamage(rawDamage, GetShotShare(user, user.gridPosition));
            return new AbilityStrike
            {
                ability = user.ability,
                user = GetCombatant(user),
                origin = user.isDiving ? user.diveOrigin : user.gridPosition,
                isUserLarge = user.isLarge,
                tile = tile,
                rawDamage = rawDamage,
                spellPower = user.SpellPower
            };
        }

        private StrikeVictim GetStrikeVictim(VirtualStackState user, VirtualStackState stack)
        {
            return new StrikeVictim
            {
                stats = GetCombatant(stack),
                position = stack.gridPosition,
                isLarge = stack.isLarge,
                isSelf = stack == user,
                isFriendly = stack.playerIndex == user.playerIndex,
                fireMark = stack.fireMark,
                morale = user.ability == ActivatedAbility.DeathWail ? GetMoraleValue(stack) : 0
            };
        }

        /// <summary>
        /// Damage of a strike averaged over misses and Magic Resistance.
        /// </summary>
        private static int GetExpectedStrikeDamage(in AbilityStrike strike, in StrikeVictim victim, VirtualStackState user, VirtualStackState stack)
        {
            int damage = GetHarm(stack, CombatRules.GetStrikeDamage(strike, victim));
            if (CombatRules.IsPhysicalDamage(strike.ability)) return GetExpectedDamage(damage, user.traits, stack);
            return CombatRules.IsMagicalDamage(strike.ability) && CombatRules.CanResistMagic(stack.traits, victim.stats.allies)
                ? Mathf.RoundToInt(damage * (1f - CombatRules.SpellResistChance))
                : damage;
        }

        /// <summary>
        /// Expected damage of an ability that strikes a single target.
        /// </summary>
        public int CalculateStrikeDamage(VirtualStackState user, VirtualStackState target)
        {
            if (user.ability == ActivatedAbility.HarmTouch) return GetHarm(target, target.currentHealth + target.bonusHealth);
            return GetExpectedStrikeDamage(GetStrike(user, target.gridPosition), GetStrikeVictim(user, target), user, target);
        }

        /// <summary>
        /// Enemy power minus own power that an ability with an area removes, as far as its user can see.
        /// </summary>
        public float CalculateAreaValue(VirtualStackState user, Vector2Int tile, float killBonus) => CalculateAreaValue(user, tile, killBonus, out _);

        private float CalculateAreaValue(VirtualStackState user, Vector2Int tile, float killBonus, out ulong victims)
        {
            float value = 0f;
            victims = 0UL;
            AbilityStrike strike = GetStrike(user, tile);
            for (int i = 0; i < stacks.Count; i++)
            {
                VirtualStackState stack = stacks[i];
                if (stack.IsDead || stack.IsHiddenFrom(user.playerIndex)) continue;
                StrikeVictim victim = GetStrikeVictim(user, stack);
                if (!CombatRules.IsInStrikeArea(strike, victim)) continue;
                float loss = GetDamageValue(stack, GetExpectedStrikeDamage(strike, victim, user, stack), killBonus);
                value += stack.playerIndex == user.playerIndex ? -loss : loss;
                victims |= 1UL << i;
            }
            return value;
        }

        private int LandStrike(VirtualStackState user, VirtualStackState victim, int damage)
        {
            float trigger = GetHitEffectChance(user, victim);
            int dealt = Damage(victim, damage, user);
            if (dealt > 0 && CombatRules.IsPhysicalDamage(user.ability)) ApplyLastingEffects(user, victim, dealt, GetHitChance(user, victim), trigger);
            return dealt;
        }

        /// <summary>
        /// Hits everybody in the ability's area. All damage is measured before anyone gets hurt.
        /// </summary>
        private void StrikeArea(VirtualStackState user, Vector2Int tile)
        {
            int[] damage = Scratch.blastDamage;
            AbilityStrike strike = GetStrike(user, tile);
            for (int i = 0; i < stacks.Count; i++)
            {
                damage[i] = 0;
                if (stacks[i].IsDead || stacks[i].IsOffBoard) continue;
                StrikeVictim victim = GetStrikeVictim(user, stacks[i]);
                if (CombatRules.IsInStrikeArea(strike, victim)) damage[i] = GetExpectedStrikeDamage(strike, victim, user, stacks[i]);
            }
            for (int i = 0; i < stacks.Count; i++)
            {
                if (damage[i] > 0) LandStrike(user, stacks[i], damage[i]);
            }
        }

        // --- Best tiles ---

        /// <summary>
        /// Best tiles for Scatter Shot or a thundercloud, best first; each one hits a different set of stacks.
        /// Returns how many of `centers` were filled.
        /// </summary>
        public int FindBestSquares(VirtualStackState user, float killBonus, float shotWeight, Vector2Int[] centers, bool[] turned, float[] values, int limit)
        {
            ClearBlasts();
            bool isCloud = user.ability == ActivatedAbility.Stormcaller;
            for (int i = 0; i < stacks.Count; i++)
            {
                VirtualStackState stack = stacks[i];
                if (stack.IsDead || stack.IsHiddenFrom(user.playerIndex)) continue;
                float value = GetDamageValue(stack, CalculateStrikeDamage(user, stack), killBonus);
                if (isCloud && stack.CanShoot) value += GetShotValue(stack) * shotWeight * Mathf.Min(0.9f, user.count * 0.01f);
                AddToBlasts(i, Spells.SpellShape.Square3, stack.playerIndex == user.playerIndex ? -value : value);
            }
            if (isCloud && clouds.Count > 0)
            {
                for (int cell = 0; cell < Scratch.blastValue.Length; cell++)
                {
                    if (!clouds.CanAdd(ToPosition(cell))) Scratch.blastValue[cell] = 0f;
                }
            }
            return PickBlasts(centers, turned, values, limit);
        }

        /// <summary>
        /// Best tiles to dive at: those that enemies stand on now. Same result as FindBestSquares.
        /// </summary>
        public int FindBestDives(VirtualStackState user, float killBonus, Vector2Int[] tiles, float[] values, int limit)
        {
            int count = 0;
            ulong[] victimsOf = Scratch.blastVictims;
            foreach (var enemy in stacks)
            {
                if (enemy.IsDead || enemy.playerIndex == user.playerIndex || enemy.IsHiddenFrom(user.playerIndex)) continue;
                float value = CalculateAreaValue(user, enemy.gridPosition, killBonus, out ulong victims);
                bool isKnown = value <= 0f;
                for (int i = 0; i < count; i++) isKnown |= victimsOf[i] == victims;
                if (isKnown || (count == limit && value <= values[count - 1])) continue;

                int slot = count < limit ? count++ : count - 1;
                for (; slot > 0 && values[slot - 1] < value; slot--)
                {
                    values[slot] = values[slot - 1];
                    tiles[slot] = tiles[slot - 1];
                    victimsOf[slot] = victimsOf[slot - 1];
                }
                values[slot] = value;
                tiles[slot] = enemy.gridPosition;
                victimsOf[slot] = victims;
            }
            return count;
        }

        // --- Execution ---

        /// <summary>
        /// Plays an ability that the search found to be usable.
        /// </summary>
        /// <param name="tile">The chosen tile, or where a leap lands.</param>
        /// <param name="destination">Where the user walks first, for touches and Berserker Rage.</param>
        public void SimulateAbility(VirtualStackState user, VirtualStackState target, Vector2Int tile, Vector2Int destination, int tilesWalked)
        {
            if (user.abilityUses != CombatRules.UnlimitedUses) user.abilityUses--;
            VirtualStackState hero;
            int amount;
            switch (user.ability)
            {
                case ActivatedAbility.CallLightning:
                    LandStrike(user, target, CalculateStrikeDamage(user, target));
                    break;
                case ActivatedAbility.DeathWail:
                case ActivatedAbility.Explosion:
                    StrikeArea(user, user.gridPosition);
                    break;
                case ActivatedAbility.ScatterShot:
                    user.currentAmmo--;
                    StrikeArea(user, tile);
                    break;
                case ActivatedAbility.HarpoonStrike:
                    user.currentAmmo--;
                    if (LandStrike(user, target, CalculateStrikeDamage(user, target)) > 0 && !target.IsDead && GetHitChance(user, target) >= 0.5f) PullTowards(target, user);
                    break;
                case ActivatedAbility.StormBolt:
                    HurlStormBolt(user, target);
                    break;
                case ActivatedAbility.Flamestrike:
                    if (LandStrike(user, target, CalculateStrikeDamage(user, target)) > 0 && !target.IsDead) target.SufferFireMark(GetHitChance(user, target));
                    break;
                case ActivatedAbility.Stormcaller:
                    clouds.Add(tile, user.count, GetInitiative(user));
                    StrikeArea(user, tile);
                    break;
                case ActivatedAbility.HarmTouch:
                    Walk(user, destination, tilesWalked);
                    if (user.IsDead) break;
                    Dispel(target, true);
                    Damage(target, CalculateStrikeDamage(user, target), user);
                    break;
                case ActivatedAbility.LayHands:
                    Walk(user, destination, tilesWalked);
                    if (user.IsDead) break;
                    Dispel(target, false);
                    target.Heal(target.maxHealth - target.currentHealth);
                    break;
                case ActivatedAbility.Repair:
                    target.Heal(CombatRules.GetRepairAmount(user.count, target.currentHealth, target.maxHealth));
                    break;
                case ActivatedAbility.ResurrectAllies:
                    target.Heal(CombatRules.GetAllyResurrection(user.count));
                    break;
                case ActivatedAbility.TeleportOther:
                    RefreshOccupants();
                    if (FindTeleportTile(user, target, out Vector2Int place)) PutAt(target, place);
                    break;
                case ActivatedAbility.Dash:
                    user.StartDash();
                    break;
                case ActivatedAbility.RageOfTheForest:
                    ReleaseHeldStacks(user);
                    user.StartForestRage();
                    break;
                case ActivatedAbility.Invisibility:
                    user.invisibleTurns = CombatRules.InvisibleTurns;
                    break;
                case ActivatedAbility.WheelOfFortune:
                    target.ChangeFortune(target.playerIndex == user.playerIndex ? ExpectedFortune : -ExpectedFortune, user.SpellPower, user.casterLevel);
                    break;
                case ActivatedAbility.RandomCurse:
                case ActivatedAbility.RandomBlessing:
                    CastRandomSpell(user, target);
                    break;
                case ActivatedAbility.StealAmmunition:
                    amount = Mathf.Min(target.currentAmmo, GetAbilityAmount(user));
                    target.currentAmmo -= amount;
                    target.stolenAmmo += amount;
                    break;
                case ActivatedAbility.ManaFeed:
                    amount = GetAbilityAmount(user);
                    user.currentMana -= amount;
                    FindHero(user.playerIndex).currentMana += amount;
                    break;
                case ActivatedAbility.SiphonMana:
                    SiphonMana(user);
                    break;
                case ActivatedAbility.Channeling:
                    hero = FindHero(user.playerIndex);
                    user.channelBonus = CombatRules.GetChannelBonus(user.SpellPower, hero.knowledge);
                    break;
                case ActivatedAbility.Leap:
                    LeapAt(user, target, tile);
                    break;
                case ActivatedAbility.BerserkerRage:
                    user.GoBerserk();
                    ulong passed = MoveToAttack(user, target, destination, tilesWalked, out _);
                    SimulateMeleeAttack(user, target, false, tilesWalked, passed, 0f);
                    break;
                case ActivatedAbility.BattleDive:
                case ActivatedAbility.RushDive:
                    user.isDiving = true;
                    user.diveOrigin = user.gridPosition;
                    user.diveTile = tile;
                    user.gridPosition = GetPlaceOffBoard(stacks.IndexOf(user));
                    break;
            }
        }

        private void HurlStormBolt(VirtualStackState user, VirtualStackState target)
        {
            FindSideHits(user, target, true, 0);
            MeasureSideHits(user, true, 0, 0, user.CalculateRawDamage());
            LandStrike(user, target, CalculateStrikeDamage(user, target));
            LandSideHits(user, false, 1f);
        }

        private void LeapAt(VirtualStackState user, VirtualStackState target, Vector2Int tile)
        {
            int bonus = CombatRules.GetLeapAttackBonus(user.attack, CombatRules.GetLeapDistance(user.gridPosition, tile));
            user.gridPosition = tile;
            user.hasMoved = true;
            TriggerMines(user, tile);
            user.attack += bonus;
            SimulateMeleeAttack(user, target, false, 0, 0UL, CombatRules.LeapRetaliation);
            user.attack -= bonus;
        }

        private void PullTowards(VirtualStackState target, VirtualStackState harpooner)
        {
            if (IsAnchored(target) || AreAdjacent(target.gridPosition, target.isLarge, harpooner.gridPosition, harpooner.isLarge)) return;
            Vector2Int tile = target.gridPosition - CombatRules.GetPushStep(harpooner.gridPosition, harpooner.isLarge, target.gridPosition, target.isLarge);
            RefreshOccupants();
            int self = stacks.IndexOf(target) + 1;
            if (IsFree(tile.x, tile.y, target.isLarge, self, self)) PutAt(target, tile);
        }

        private void ReleaseHeldStacks(VirtualStackState treant)
        {
            ulong self = 1UL << stacks.IndexOf(treant);
            foreach (var stack in stacks) stack.entanglers &= ~self;
        }

        private void SiphonMana(VirtualStackState user)
        {
            int amount = GetAbilityAmount(user);
            FindHero(3 - user.playerIndex).currentMana -= amount;

            VirtualStackState hero = FindHero(user.playerIndex);
            bool feedsHero = hero != null && hero.currentMana < hero.maxMana;
            int shares = feedsHero ? 1 : 0;
            foreach (var stack in stacks)
            {
                if (IsThirsty(stack, user.playerIndex)) shares++;
            }
            if (shares == 0) return;

            int index = 0;
            if (feedsHero) hero.currentMana = Mathf.Min(hero.maxMana, hero.currentMana + CombatRules.GetSiphonShare(amount, shares, index++));
            foreach (var stack in stacks)
            {
                if (IsThirsty(stack, user.playerIndex)) stack.currentMana = Mathf.Min(stack.maxMana, stack.currentMana + CombatRules.GetSiphonShare(amount, shares, index++));
            }
        }

        private static bool IsThirsty(VirtualStackState stack, int player)
        {
            return !stack.IsDead && !stack.isDiving && stack.playerIndex == player && stack.currentMana < stack.maxMana;
        }

        /// <summary>
        /// Ends a dive on the stack's turn. Nobody knows where an enemy that took off before the search will strike.
        /// </summary>
        private void ResolveDive(VirtualStackState diver)
        {
            if (IsKnownDive(diver)) StrikeArea(diver, diver.diveTile);
            diver.gridPosition = ChooseLandingTile(diver);
            diver.isDiving = false;
            diver.hasMoved = true;
            TriggerMines(diver, diver.gridPosition);
        }

        private static bool IsKnownDive(VirtualStackState diver) => diver.isDiving && diver.diveTile.x >= 0;

        // --- Evaluation ---

        /// <summary>
        /// Power of a stack after the lasting effects of activated abilities.
        /// </summary>
        private float AdjustPower(VirtualStackState stack, float power, float tempoWeight)
        {
            if (stack.IsEnchanted || stack.healthLoss > 0) power = AdjustPowerForMagic(stack, power, tempoWeight);
            if (stack.isForestRaging) power *= 1f + tempoWeight * CombatRules.ForestRageInitiative / Mathf.Max(1f, stack.initiativeBeforeEffects - CombatRules.ForestRageInitiative);
            if (stack.fortuneTurns > 0) power *= 1f + tempoWeight * 0.1f * stack.fortuneLuck * Mathf.Min(1f, stack.fortuneTurns / 3f);
            if (stack.invisibleTurns > 0) power *= 1f + 0.02f * stack.invisibleTurns;
            if (stack.stolenAmmo > 0) power *= 1f - 0.3f * stack.stolenAmmo / (stack.stolenAmmo + stack.currentAmmo);
            if (clouds != null && clouds.Count > 0)
            {
                // Whoever stands in a storm gets struck again, unless it gives up a turn's position to leave
                int damage = GetCloudDamage(stack, stack.gridPosition);
                if (damage > 0) power -= 0.5f * GetDamageValue(stack, damage, 0f);
            }
            return power;
        }

        /// <summary>
        /// Expected gain of a dive whose strike is still to come.
        /// </summary>
        private float GetPendingDiveValue(VirtualStackState diver)
        {
            return IsKnownDive(diver) ? PendingDiveShare * CalculateAreaValue(diver, diver.diveTile, 0f) : 0f;
        }
    }
}
