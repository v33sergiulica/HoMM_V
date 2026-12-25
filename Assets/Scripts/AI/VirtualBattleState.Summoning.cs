using UnityEngine;
using HommClone.Creatures;
using HommClone.Spells;

namespace HommClone.AI
{
    /// <summary>
    /// Stacks and objects of Summoning Magic. Mirrors CreatureStack.Summoning.cs.
    /// </summary>
    public partial class VirtualStackState
    {
        public SpellId conjuredBy;
        public int blastDamage;       // Of a crystal that breaks
        public LastingMagic shield;   // Arcane Armor: its amount is the damage it can still absorb, its turns never run out
        public int shieldShare;       // Percent of the damage that it absorbs

        public bool IsObject => traits.IsObject();
        public bool IsPhantom => conjuredBy == SpellId.PhantomForces;
        public bool IsHive => conjuredBy == SpellId.SummonHive;
        public bool TakesTurns => initiative > 0f; // Crystals and barriers have none

        /// <summary>
        /// Whether this place in the list still waits for a stack that a simulated spell summons.
        /// </summary>
        public bool IsEmptySlot => initialCount == 0;

        /// <summary>
        /// Copies what never changes for a stack, so that a reserved place can hold any summoned one. Its id stays.
        /// </summary>
        public void CopyFixedFrom(VirtualStackState source)
        {
            name = source.name;
            homePlayer = source.homePlayer;
            initialCount = source.initialCount;
            startingCount = source.startingCount;
            originalHealth = source.originalHealth;
            minDamage = source.minDamage;
            maxDamage = source.maxDamage;
            ownTraits = source.ownTraits;
            deathStarePenalty = source.deathStarePenalty;
            isRanged = source.isRanged;
            isFlying = source.isFlying;
            isLarge = source.isLarge;
            hasStandYourGround = source.hasStandYourGround;
            hasUnlimitedRetaliation = source.hasUnlimitedRetaliation;
            hasNoEnemyRetaliation = source.hasNoEnemyRetaliation;
            hasFearAttack = source.hasFearAttack;
            fearTriggerChance = source.fearTriggerChance;
            aiValuePerUnit = source.aiValuePerUnit;
            creatureType = source.creatureType;
            weeklyGrowth = source.weeklyGrowth;
            tier = source.tier;
            casterLevel = source.casterLevel;
            isNeutral = source.isNeutral;
            isSummoned = source.isSummoned;
            conjuredBy = source.conjuredBy;
            blastDamage = source.blastDamage;
        }

        /// <summary>
        /// Lets Arcane Armor take its part of the damage. Returns how much that was.
        /// </summary>
        private int DamageArcaneArmor(int damage)
        {
            int absorbed = CombatRules.GetAbsorbedDamage(damage, shield.amount, shieldShare);
            shield.amount -= absorbed;
            if (shield.amount <= 0) shield = default;
            return absorbed;
        }

        /// <summary>
        /// Damage that Arcane Armor lets through. It cannot save a phantom.
        /// </summary>
        public int GetUnabsorbed(int damage) => shield.turns == 0 || IsPhantom ? damage : damage - CombatRules.GetAbsorbedDamage(damage, shield.amount, shieldShare);

        public void Shield(int strength, int percent, int level)
        {
            shield = new LastingMagic { amount = strength, turns = 1, level = level };
            shieldShare = percent;
        }

        /// <summary>
        /// Power that Arcane Armor is expected to save, at most the part it can absorb until the stack is gone.
        /// </summary>
        public float GetShieldValue(int strength, int percent)
        {
            if (strength <= 0) return 0f;
            float absorbed = Mathf.Min(strength, (float)TotalHealth * percent / (100 - percent));
            return 0.5f * absorbed / Mathf.Max(1, maxHealth) * aiValuePerUnit;
        }

        /// <summary>
        /// Turns the copy of a stack into a fresh one, free of all that happened to the original in this battle.
        /// </summary>
        public void BecomePhantom(int player)
        {
            Dispel(true);
            Dispel(false);
            CalmDown();
            SetFortune(0);
            fortuneTurns = 0;
            attack -= berserkShift + (rageTurns > 0 ? CombatRules.BattleRageAttack : 0);
            defense += berserkShift - defendBonus;
            if (isForestRaging)
            {
                int shift = Mathf.Max(0, defense); // Half of the Defense had become Attack
                attack -= shift;
                defense += shift;
                abilities |= CombatAbility.EntanglingRoots;
                initiativeBeforeEffects -= CombatRules.ForestRageInitiative;
                isForestRaging = false;
            }
            moraleBeforeAura -= roarMorale;
            speed += woundSpeedLoss;
            berserkShift = rageTurns = defendBonus = roarMorale = roarTurns = bonusHealth = 0;
            woundSpeedLoss = woundTurns = dashTurns = invisibleTurns = poisonTurns = poisonDamage = fireMarkTurns = 0;
            woundPenalty = dashBonus = fireMark = sleepChance = sleepDelay = 0f;
            playerIndex = homePlayer = player;
            conjuredBy = SpellId.PhantomForces;
            isSummoned = true;
            ownTraits |= CreatureTrait.Incorporeal;
            traits = ownTraits;
            initialCount = startingCount = count;
            healthLoss = 0;
            maxHealth = currentHealth = originalHealth;
            ability = ActivatedAbility.None;
            spells = null;
            abilityUses = channelBonus = frags = stolenAmmo = 0;
            maxMana = currentMana = 0;
            powerPerMana = 0f;
            entanglers = 0UL;
            hasRetaliatedThisRound = isRooted = isGoodMoraleTurn = hasJustWaited = hasMoved = false;
            hasPendingManaRaid = traits.Has(CreatureTrait.ManaDestroyer | CreatureTrait.ManaStealer);
            retaliationsSinceTurn = 0;
            tilesWalked = abilities.Has(CombatAbility.Agility) ? speed : 0;
            atb = 0f;
            RefreshInitiative();
        }
    }

    /// <summary>
    /// Simulation of Summoning Magic, with random effects at their expected value. Mirrors SummoningSpell.
    /// </summary>
    public partial class VirtualBattleState
    {
        private const int SlotsForBarrier = 4;
        private const int UsualSlots = 2;
        private const int MaxStacks = 64;            // Sets of stacks are stored in 64 bits
        private const float ExpectedMineHits = 0.3f; // Share of the hidden mines that an enemy will step on
        private const float ExpectedBlastShare = 0.3f; // Somebody may well leave a crystal alone
        private const float DelayedShare = 0.065f;   // Worth of keeping a melee stack from a shooter, as a share of its power
        private const float DelayedWithoutShooters = 0.4f;
        private const int WallRange = 2;             // How far from a stack an object still counts as in its way

        private static readonly int MineLevel = CombatRules.GetEffectSpell(SpellId.FireTrap).level;
        private static readonly int CrystalLevel = CombatRules.GetEffectSpell(SpellId.ArcaneCrystal).level;

        /// <summary>
        /// What a hive casts on each of its turns.
        /// </summary>
        private static readonly VirtualSpell HiveSwarm = new VirtualSpell
        {
            kind = SpellEffectKind.Damage,
            id = SpellId.WaspSwarm,
            mastery = SpellMastery.Expert,
            element = CombatRules.GetDamageSpell(SpellId.WaspSwarm).element,
            level = CombatRules.GetDamageSpell(SpellId.WaspSwarm).level
        };

        private int _firstSlot = int.MaxValue; // Index in `stacks` of the first place reserved for summoned ones

        /// <summary>
        /// Worth of one creature of a phantom, which rarely survives the next enemy turn.
        /// </summary>
        public static int GetPhantomWorth(int originalWorth) => Mathf.Max(1, originalWorth / 3);

        /// <summary>
        /// Reserves places in `stacks` for what the heroes may summon during a search, so that it allocates nothing.
        /// Call it when all stacks and heroes are there.
        /// </summary>
        public void ReserveSlots()
        {
            int slots = 0;
            foreach (var hero in heroes)
            {
                for (int i = 0; hero.spells != null && i < hero.spells.Length; i++)
                {
                    VirtualSpell spell = hero.spells[i];
                    bool isSummoning = spell.conjured != null || spell.kind == SpellEffectKind.Duplication;
                    if (isSummoning && hero.currentMana >= spell.manaCost / 2) slots = Mathf.Max(slots, spell.id == SpellId.BladeBarrier ? SlotsForBarrier : UsualSlots);
                }
            }
            if (slots == 0) return;
            _scratch = null; // Its lists were made for fewer stacks
            _firstSlot = stacks.Count;
            for (int i = 0; i < slots && stacks.Count < MaxStacks; i++) stacks.Add(new VirtualStackState { id = int.MinValue + i, maxHealth = 1 });
        }

        private VirtualStackState FindEmptySlot()
        {
            for (int i = _firstSlot; i < stacks.Count; i++)
            {
                if (stacks[i].IsEmptySlot) return stacks[i];
            }
            return null;
        }

        private int CountEmptySlots()
        {
            int count = 0;
            for (int i = _firstSlot; i < stacks.Count; i++)
            {
                if (stacks[i].IsEmptySlot) count++;
            }
            return count;
        }

        private bool HasConjured(int player, SpellId id)
        {
            foreach (var stack in stacks)
            {
                if (stack.conjuredBy == id && !stack.IsDead && stack.homePlayer == player) return true;
            }
            return false;
        }

        private bool CanCallPhantom(int player) => FindEmptySlot() != null && !HasConjured(player, SpellId.PhantomForces);

        /// <summary>
        /// Damage as a phantom feels it, which vanishes whatever hurts it. The chance to be missed is still to be applied.
        /// </summary>
        private static int GetHarm(VirtualStackState target, int damage) => target.IsPhantom && damage > 0 ? target.TotalHealth + target.bonusHealth : damage;

        /// <summary>
        /// What an attack dealt, for effects that depend on it: a phantom loses all its health to the weakest blow.
        /// </summary>
        private int GetRealDamage(VirtualStackState attacker, VirtualStackState target, int dealt)
        {
            if (!target.IsPhantom) return dealt;
            int damage = CombatRules.GetMeleeDamage(attacker.CalculateRawDamage(), GetCombatant(attacker), GetCombatant(target), 0);
            return Mathf.Min(dealt, Mathf.RoundToInt(damage * GetHitChance(attacker, target)));
        }

        // --- Casting ---

        /// <summary>
        /// Puts what a spell summons, or its mines, on free tiles.
        /// </summary>
        private void Place(VirtualStackState caster, VirtualSpell spell, Vector2Int centre, bool isTurned, int spellPower)
        {
            RefreshOccupants();
            if (spell.kind == SpellEffectKind.Trap)
            {
                LayMines(caster.playerIndex, spell, centre, spellPower);
                return;
            }
            if (spell.shape != SpellShape.Wall)
            {
                PlaceConjured(caster, spell.conjured, centre);
                return;
            }
            Vector2Int step = isTurned ? Vector2Int.up : Vector2Int.right;
            for (int side = -1; side <= 1; side++) PlaceConjured(caster, spell.conjured, centre + step * side);
        }

        private void PlaceConjured(VirtualStackState caster, VirtualStackState conjured, Vector2Int tile)
        {
            VirtualStackState slot = FindEmptySlot();
            if (slot == null || conjured == null || !IsFree(tile.x, tile.y, conjured.isLarge, 0, 0)) return;
            slot.CopyFixedFrom(conjured);
            slot.CopyMutableFrom(conjured);
            slot.homePlayer = caster.playerIndex;
            slot.playerIndex = caster.playerIndex;
            slot.gridPosition = tile;
        }

        private void CallPhantom(VirtualStackState caster, VirtualStackState original)
        {
            VirtualStackState slot = FindEmptySlot();
            RefreshOccupants();
            if (slot == null || !FindFreePlace(original.gridPosition, original.isLarge, out Vector2Int tile)) return;
            slot.CopyFixedFrom(original);
            slot.CopyMutableFrom(original);
            slot.BecomePhantom(caster.playerIndex);
            if (!original.IsPhantom) slot.aiValuePerUnit = GetPhantomWorth(original.aiValuePerUnit);
            slot.hasStandYourGround = caster.hasStandYourGround;
            slot.gridPosition = tile;
        }

        /// <summary>
        /// Mirrors CreatureStack.FindFreePlace. The occupants must be up to date.
        /// </summary>
        private bool FindFreePlace(Vector2Int goal, bool isLarge, out Vector2Int best)
        {
            best = goal;
            int bestDistance = -1;
            for (int cell = 0; cell < gridWidth * gridHeight; cell++)
            {
                Vector2Int tile = ToPosition(cell);
                int distance = CombatRules.GetLeapDistance(goal, tile);
                if ((bestDistance >= 0 && !CombatRules.IsBetterTile(distance, tile, bestDistance, best)) || !IsFree(tile.x, tile.y, isLarge, 0, 0)) continue;
                best = tile;
                bestDistance = distance;
            }
            return bestDistance >= 0;
        }

        // --- Mines ---

        /// <summary>
        /// Nobody knows which tiles get a mine, so all of them share the damage.
        /// </summary>
        private void LayMines(int player, VirtualSpell spell, Vector2Int centre, int spellPower)
        {
            int share = GetMineShare(spell, centre, spellPower);
            if (share == 0) return;
            for (int y = centre.y - TrapRadius; y <= centre.y + TrapRadius; y++)
            {
                for (int x = centre.x - TrapRadius; x <= centre.x + TrapRadius; x++)
                {
                    if (CanHoldMine(x, y)) mines.Place(new Vector2Int(x, y), player, share);
                }
            }
        }

        private static readonly int TrapRadius = CombatRules.GetSpellRadius(SpellShape.Square5);

        private bool CanHoldMine(int x, int y) => IsFree(x, y, false, 0, 0) && !mines.HasMine(new Vector2Int(x, y));

        /// <summary>
        /// Expected damage of the mine under each tile that may get one.
        /// </summary>
        private int GetMineShare(VirtualSpell spell, Vector2Int centre, int spellPower)
        {
            int places = 0;
            for (int y = centre.y - TrapRadius; y <= centre.y + TrapRadius; y++)
            {
                for (int x = centre.x - TrapRadius; x <= centre.x + TrapRadius; x++)
                {
                    if (CanHoldMine(x, y)) places++;
                }
            }
            if (places == 0) return 0;
            int laid = Mathf.Min(places, CombatRules.GetSummoningAmount(spell.id, spell.mastery, spellPower));
            return CombatRules.GetMineDamage(spellPower) * laid / places;
        }

        private bool MeetsMines(VirtualStackState stack) => mines != null && mines.Threatens(stack.playerIndex);

        /// <summary>
        /// Sets off the mines under a stack on every tile of its walk. A flyer only touches the ground where it lands.
        /// </summary>
        /// <param name="reach">Scanned for the stack, which still stands where it starts.</param>
        private void TriggerMines(VirtualStackState stack, Vector2Int destination, ReachMap reach)
        {
            if (stack.isFlying || reach.steps[ToCell(destination)] <= 0)
            {
                if (destination != stack.gridPosition) TriggerMines(stack, destination);
                return;
            }
            int[] route = Scratch.queue;
            int count = 0;
            for (int cell = ToCell(destination); reach.steps[cell] > 0; cell = reach.from[cell]) route[count++] = cell;
            while (count > 0 && !stack.IsDead) TriggerMines(stack, ToPosition(route[--count]));
        }

        /// <summary>
        /// Mirrors CreatureStack.TriggerMines for a stack that arrives on a tile.
        /// </summary>
        private void TriggerMines(VirtualStackState stack, Vector2Int position)
        {
            if (!MeetsMines(stack)) return;
            Vector2Int realPosition = stack.gridPosition;
            stack.gridPosition = position;
            int span = stack.isLarge ? 1 : 0;
            for (int dx = 0; dx <= span; dx++)
            {
                for (int dy = 0; dy <= span && !stack.IsDead; dy++)
                {
                    int damage = mines.Detonate(position + new Vector2Int(dx, dy), stack.playerIndex);
                    if (damage > 0 && MineLevel > stack.immunity.amount) Damage(stack, GetExpectedSpellDamage(damage, SpellElement.Fire, stack), isHit: false);
                }
            }
            stack.gridPosition = realPosition;
        }

        /// <summary>
        /// Power that the hidden mines of a player are expected to take from an army of the given power and health.
        /// </summary>
        private float GetTrapValue(int owner, float power, float health)
        {
            return health <= 0f ? 0f : power * Mathf.Min(0.5f, ExpectedMineHits * mines.GetTotalDamage(owner) / health);
        }

        // --- Objects ---

        private void SufferBlades(VirtualStackState attacker, VirtualStackState barrier, int dealt)
        {
            int damage = CombatRules.GetReflectedDamage(dealt, barrier.traits);
            if (damage > 0) Damage(attacker, damage, isHit: false);
        }

        /// <summary>
        /// Mirrors CreatureStack.ExplodeCrystal. One explosion may set off another before it is through with its victims, so each
        /// keeps its own list of damage.
        /// </summary>
        private void ExplodeCrystal(VirtualStackState crystal)
        {
            System.Span<int> damage = stackalloc int[stacks.Count];
            for (int i = 0; i < stacks.Count; i++)
            {
                VirtualStackState victim = stacks[i];
                bool isHit = victim != crystal && !victim.IsDead && !victim.IsOffBoard && CrystalLevel > victim.immunity.amount &&
                             AreAdjacent(crystal.gridPosition, crystal.isLarge, victim.gridPosition, victim.isLarge);
                damage[i] = isHit ? GetExpectedSpellDamage(crystal.blastDamage, SpellElement.None, victim) : 0;
            }
            for (int i = 0; i < stacks.Count; i++)
            {
                if (damage[i] > 0) Damage(stacks[i], damage[i], isHit: false);
            }
        }

        /// <summary>
        /// The turn of a hive. Mirrors CreatureStack.SendSwarmCoroutine.
        /// </summary>
        private void SendSwarm(VirtualStackState hive)
        {
            VirtualStackState hero = FindHero(hive.homePlayer);
            if (hero == null || hero.currentMana < CombatRules.HiveManaCost) return;

            VirtualStackState victim = null;
            int bestDistance = int.MaxValue;
            foreach (var stack in stacks)
            {
                if (stack.playerIndex == hive.playerIndex || !stack.CanBeAffectedBySpell(HiveSwarm) || stack.IsHiddenFrom(hive.playerIndex)) continue;
                int distance = CombatRules.GetFootprintDistance(hive.gridPosition, hive.isLarge, stack.gridPosition, stack.isLarge);
                if (victim != null && !CombatRules.IsBetterTile(distance, stack.gridPosition, bestDistance, victim.gridPosition)) continue;
                victim = stack;
                bestDistance = distance;
            }
            if (victim == null) return;

            hero.currentMana -= CombatRules.HiveManaCost;
            int spellPower = GetSpellPower(hero);
            Damage(victim, GetExpectedSpellDamage(CombatRules.GetFullSpellDamage(HiveSwarm.id, HiveSwarm.mastery, spellPower, false), HiveSwarm.element, victim), hive);
            SufferSpellEffects(victim, HiveSwarm, spellPower, 0, hive.casterLevel);
        }

        // --- Best tiles ---

        /// <summary>
        /// Finds the few places worth a look for a spell that puts something on free tiles: creatures beside enemy shooters and
        /// other targets, a hive far from everybody, objects in the way of enemy melee stacks, and traps ahead of them.
        /// Returns how many entries were filled, best first.
        /// </summary>
        /// <param name="shotWeight">Worth of an enemy shooter's shots, from MinimaxSettings.weightShots.</param>
        public int FindBestPlaces(VirtualStackState caster, VirtualSpell spell, float shotWeight, Vector2Int[] tiles, bool[] turned, float[] values, int limit)
        {
            int count = 0;
            RefreshOccupants();
            if (spell.kind == SpellEffectKind.Trap)
            {
                if (mines != null) FindTrapPlaces(caster, spell, tiles, turned, values, limit, ref count);
                return count;
            }

            VirtualStackState conjured = spell.conjured;
            if (conjured == null || CountEmptySlots() < (spell.shape == SpellShape.Wall ? 3 : 1)) return 0;
            if (spell.id == SpellId.ConjurePhoenix && HasConjured(caster.playerIndex, spell.id)) return 0;
            if (conjured.IsHive)
            {
                if (FindSafeTile(conjured, out Vector2Int refuge)) AddPlace(refuge, false, 0.5f * conjured.Power, tiles, turned, values, limit, ref count);
            }
            else if (conjured.IsObject) FindObstaclePlaces(caster, spell, tiles, turned, values, limit, ref count);
            else
            {
                foreach (var enemy in stacks)
                {
                    if (enemy.IsDead || enemy.IsObject || enemy.playerIndex == caster.playerIndex || enemy.IsHiddenFrom(caster.playerIndex)) continue;
                    if (!FindTileAt(conjured, enemy, shotWeight, out Vector2Int tile, out float value)) continue;
                    value += conjured.Power + 0.5f * TeleportedStrikeShare * GetDamageValue(enemy, CalculateMeleeAttackDamage(conjured, enemy, 0));
                    AddPlace(tile, false, value, tiles, turned, values, limit, ref count);
                }
            }
            return count;
        }

        /// <summary>
        /// Tiles in front of each enemy that walks into melee, and in front of the stack it is most likely after.
        /// </summary>
        private void FindObstaclePlaces(VirtualStackState caster, VirtualSpell spell, Vector2Int[] tiles, bool[] turned, float[] values, int limit, ref int count)
        {
            foreach (var enemy in stacks)
            {
                if (!IsWalkingIntoMelee(enemy, caster.playerIndex)) continue;
                VirtualStackState prey = FindPrey(enemy);
                if (prey == null || AreAdjacent(enemy.gridPosition, enemy.isLarge, prey.gridPosition, prey.isLarge)) continue;
                float delayed = enemy.Power * DelayedShare * (prey.CanShoot ? 1f : DelayedWithoutShooters);
                for (int end = 0; end < 2; end++)
                {
                    VirtualStackState from = end == 0 ? enemy : prey;
                    VirtualStackState to = end == 0 ? prey : enemy;
                    Vector2Int way = GetDirection(from, to);
                    bool isTurned = spell.shape == SpellShape.Wall && way.x != 0;
                    for (int steps = 1; steps <= WallRange; steps++)
                    {
                        Vector2Int tile = GetTileAhead(from, way, steps);
                        if (!HasRoomFor(spell, tile, isTurned)) continue;
                        AddPlace(tile, isTurned, delayed + ExpectedBlastShare * GetBlastValue(caster, spell.conjured, tile), tiles, turned, values, limit, ref count);
                        break;
                    }
                }
            }
        }

        private void FindTrapPlaces(VirtualStackState caster, VirtualSpell spell, Vector2Int[] tiles, bool[] turned, float[] values, int limit, ref int count)
        {
            int spellPower = GetSpellPower(caster) + spell.powerBonus;
            foreach (var enemy in stacks)
            {
                if (!IsWalkingIntoMelee(enemy, caster.playerIndex)) continue;
                VirtualStackState prey = FindPrey(enemy);
                if (prey == null) continue;
                int distance = CombatRules.GetFootprintDistance(enemy.gridPosition, enemy.isLarge, prey.gridPosition, prey.isLarge);
                if (distance <= 1) continue;
                Vector2Int centre = GetTileAhead(enemy, GetDirection(enemy, prey), Mathf.Clamp(distance / 2, 1, TrapRadius + 1));
                centre.x = Mathf.Clamp(centre.x, 0, gridWidth - 1);
                centre.y = Mathf.Clamp(centre.y, 0, gridHeight - 1);
                int crossed = Mathf.Min(distance - 1, 2 * TrapRadius + 1) * (enemy.isLarge ? 2 : 1);
                int damage = GetExpectedSpellDamage(GetMineShare(spell, centre, spellPower) * crossed, SpellElement.Fire, enemy);
                AddPlace(centre, false, GetDamageValue(enemy, damage), tiles, turned, values, limit, ref count);
            }
        }

        private static bool IsWalkingIntoMelee(VirtualStackState enemy, int player)
        {
            return !enemy.IsDead && !enemy.IsObject && enemy.playerIndex != player && !enemy.IsHiddenFrom(player) && !enemy.isFlying && !enemy.CanShoot;
        }

        /// <summary>
        /// Closest shooter that a melee stack could be after, or the closest other stack if there is none.
        /// </summary>
        private VirtualStackState FindPrey(VirtualStackState hunter)
        {
            VirtualStackState best = null;
            int bestDistance = int.MaxValue;
            foreach (var stack in stacks)
            {
                if (stack.IsDead || stack.IsObject || stack.playerIndex == hunter.playerIndex || stack.IsHiddenFrom(hunter.playerIndex)) continue;
                int distance = CombatRules.GetFootprintDistance(hunter.gridPosition, hunter.isLarge, stack.gridPosition, stack.isLarge);
                if (best != null && (best.CanShoot == stack.CanShoot ? distance >= bestDistance : best.CanShoot)) continue;
                best = stack;
                bestDistance = distance;
            }
            return best;
        }

        /// <summary>
        /// The main direction from one stack to another, along an axis or diagonally.
        /// </summary>
        private static Vector2Int GetDirection(VirtualStackState from, VirtualStackState to)
        {
            int dx = to.gridPosition.x - from.gridPosition.x;
            int dy = to.gridPosition.y - from.gridPosition.y;
            return new Vector2Int(2 * Mathf.Abs(dx) >= Mathf.Abs(dy) ? System.Math.Sign(dx) : 0, 2 * Mathf.Abs(dy) >= Mathf.Abs(dx) ? System.Math.Sign(dy) : 0);
        }

        private static Vector2Int GetTileAhead(VirtualStackState stack, Vector2Int way, int steps)
        {
            int span = stack.isLarge ? 1 : 0;
            return stack.gridPosition + way * steps + new Vector2Int(way.x > 0 ? span : 0, way.y > 0 ? span : 0);
        }

        private bool HasRoomFor(VirtualSpell spell, Vector2Int tile, bool isTurned)
        {
            if (!IsFree(tile.x, tile.y, spell.conjured.isLarge, 0, 0)) return false;
            if (spell.shape != SpellShape.Wall) return true;
            Vector2Int step = isTurned ? Vector2Int.up : Vector2Int.right;
            return IsFree(tile.x + step.x, tile.y + step.y, false, 0, 0) && IsFree(tile.x - step.x, tile.y - step.y, false, 0, 0);
        }

        /// <summary>
        /// Enemy power minus own power that a crystal on this tile would remove.
        /// </summary>
        private float GetBlastValue(VirtualStackState caster, VirtualStackState crystal, Vector2Int tile)
        {
            float value = 0f;
            if (crystal.blastDamage == 0) return value;
            foreach (var stack in stacks)
            {
                if (stack.IsDead || stack.IsHiddenFrom(caster.playerIndex) || CrystalLevel <= stack.immunity.amount) continue;
                if (!AreAdjacent(tile, false, stack.gridPosition, stack.isLarge)) continue;
                float loss = GetDamageValue(stack, GetExpectedSpellDamage(crystal.blastDamage, SpellElement.None, stack));
                value += stack.playerIndex == caster.playerIndex ? -loss : loss;
            }
            return value;
        }

        private static void AddPlace(Vector2Int tile, bool isTurned, float value, Vector2Int[] tiles, bool[] turned, float[] values, int limit, ref int count)
        {
            if (value <= 0f || (count == limit && value <= values[count - 1])) return;
            for (int i = 0; i < count; i++)
            {
                if (tiles[i] == tile && turned[i] == isTurned) return;
            }
            int place = count < limit ? count++ : count - 1;
            for (; place > 0 && values[place - 1] < value; place--)
            {
                tiles[place] = tiles[place - 1];
                turned[place] = turned[place - 1];
                values[place] = values[place - 1];
            }
            tiles[place] = tile;
            turned[place] = isTurned;
            values[place] = value;
        }
    }
}
