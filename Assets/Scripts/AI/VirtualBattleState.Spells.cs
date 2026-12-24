using UnityEngine;
using HommClone.Creatures;
using HommClone.Spells;

namespace HommClone.AI
{
    /// <summary>
    /// Simulation of spells and Firewalls. Mirrors DamageSpell, with random effects at their expected value.
    /// </summary>
    public partial class VirtualBattleState
    {
        private static readonly int FirewallLevel = CombatRules.GetDamageSpell(SpellId.Firewall).level;

        // --- Damage ---

        /// <summary>
        /// Damage of a spell before the resistances of whoever it hits.
        /// </summary>
        private int GetFullSpellDamage(VirtualStackState caster, VirtualSpell spell)
        {
            return CombatRules.GetFullSpellDamage(spell.id, spell.mastery, GetSpellPower(caster) + spell.powerBonus, spell.isWeakened);
        }

        /// <summary>
        /// Expected damage of a spell to its target, averaged over Magic Resistance.
        /// </summary>
        public int CalculateSpellDamage(VirtualStackState caster, VirtualSpell spell, VirtualStackState target)
        {
            int fullDamage = GetFullSpellDamage(caster, spell);
            if (spell.id == SpellId.DivineVengeance) fullDamage = CombatRules.GetVengeanceDamage(fullDamage, target.frags);
            return GetExpectedSpellDamage(fullDamage, spell.element, target);
        }

        private int GetExpectedSpellDamage(int fullDamage, SpellElement element, VirtualStackState target)
        {
            GetNeighbourTraits(target, out CreatureTrait allies, out CreatureTrait enemies);
            int damage = CombatRules.GetSpellDamage(fullDamage, element, target.traits, allies, enemies, target.fireMark);
            if (element == SpellElement.Physical) damage = CombatRules.AddFrostbite(damage, target.frostbite);
            damage = GetHarm(target, damage);
            return CombatRules.CanResistSpell(SpellEffectKind.Damage, element, target.traits, allies) ? Mathf.RoundToInt(damage * (1f - CombatRules.SpellResistChance)) : damage;
        }

        /// <summary>
        /// Chance that a spell gets past the target's Magic Resistance.
        /// </summary>
        private float GetSpellHitChance(VirtualSpell spell, VirtualStackState target)
        {
            GetNeighbourTraits(target, out CreatureTrait allies, out _);
            return CombatRules.CanResistSpell(spell.kind, spell.element, target.traits, allies) ? 1f - CombatRules.SpellResistChance : 1f;
        }

        /// <summary>
        /// Expected damage to a stack inside the area of a spell, Armageddon's rocks included.
        /// </summary>
        private int GetAreaDamage(VirtualStackState caster, VirtualSpell spell, int fullDamage, VirtualStackState stack)
        {
            int damage = stack.CanBeAffectedBySpell(spell) ? GetExpectedSpellDamage(fullDamage, spell.element, stack) : 0;
            if (spell.id == SpellId.Armageddon && CombatRules.IsUnderRocks(gridWidth, gridHeight, stack.gridPosition, stack.isLarge))
            {
                damage += CombatRules.AddFrostbite(CombatRules.GetRockDamage(spell.mastery, GetSpellPower(caster), spell.isWeakened), stack.frostbite);
            }
            return damage;
        }

        /// <summary>
        /// Writes the expected damage of a Chain Lightning to everybody into the scratch list.
        /// </summary>
        private void MeasureChain(VirtualStackState caster, VirtualSpell spell, VirtualStackState target)
        {
            AreaStack[] links = Scratch.areaStacks;
            for (int i = 0; i < stacks.Count; i++)
            {
                VirtualStackState stack = stacks[i];
                links[i].position = stack.gridPosition;
                links[i].isLarge = stack.isLarge;
                links[i].isAlive = !stack.IsOffBoard && stack.CanBeAffectedBySpell(spell);
                Scratch.blastDamage[i] = 0;
            }
            int[] chain = Scratch.chain;
            int length = CombatRules.FindLightningChain(links, stacks.Count, stacks.IndexOf(target), chain);
            int fullDamage = GetFullSpellDamage(caster, spell);
            for (int i = 0; i < length; i++)
            {
                Scratch.blastDamage[chain[i]] = GetExpectedSpellDamage(CombatRules.GetChainDamage(fullDamage, i), spell.element, stacks[chain[i]]);
            }
        }

        /// <summary>
        /// Enemy power minus own power that a Chain Lightning starting at this target removes.
        /// </summary>
        public float CalculateChainValue(VirtualStackState caster, VirtualSpell spell, VirtualStackState target, float killBonus)
        {
            MeasureChain(caster, spell, target);
            return SumSideHits(caster, killBonus);
        }

        // --- Casting ---

        /// <summary>
        /// Spends the mana and applies the spell. Spells with an area hit every stack in it, friend or foe.
        /// </summary>
        /// <param name="target">Whom a spell without an area is cast at.</param>
        public void SimulateSpell(VirtualStackState caster, VirtualSpell spell, VirtualStackState target, Vector2Int centre, bool isTurned)
        {
            int manaCost = GetManaCost(caster, spell);
            if (caster.IsDead || caster.currentMana < manaCost) return;
            if (!spell.IsArea && (target == null || !CanAffect(spell, target))) return;

            caster.currentMana -= manaCost;
            int spellPower = GetSpellPower(caster); // Before the caster gets hurt by its own spell
            int duration = CombatRules.GetSpellDuration(spellPower);
            if (spell.kind != SpellEffectKind.Damage)
            {
                if (spell.IsPlaced) Place(caster, spell, centre, isTurned, spellPower + spell.powerBonus);
                else CastEffect(caster, spell, target, centre, spellPower + spell.powerBonus);
                return;
            }

            caster.invisibleTurns = 0;
            if (spell.shape == SpellShape.Target)
            {
                Damage(target, CalculateSpellDamage(caster, spell, target), caster);
                SufferSpellEffects(target, spell, spellPower, duration, caster.casterLevel);
                return;
            }

            // All damage is measured before anyone dies, since the caster or an aura may be hit too
            int fullDamage = GetFullSpellDamage(caster, spell);
            int[] blastDamage = Scratch.blastDamage;
            if (spell.shape == SpellShape.Chain) MeasureChain(caster, spell, target);
            else
            {
                for (int i = 0; i < stacks.Count; i++)
                {
                    VirtualStackState stack = stacks[i];
                    bool isHit = !stack.IsDead && !stack.IsOffBoard && CombatRules.IsInSpellArea(spell.shape, isTurned, centre, stack.gridPosition, stack.isLarge);
                    blastDamage[i] = isHit ? GetAreaDamage(caster, spell, fullDamage, stack) : 0;
                }
            }
            for (int i = 0; i < stacks.Count; i++)
            {
                if (blastDamage[i] == 0) continue;
                Damage(stacks[i], blastDamage[i], caster);
                if (spell.shape != SpellShape.Chain || stacks[i] == target) SufferSpellEffects(stacks[i], spell, spellPower, duration, caster.casterLevel);
            }
            if (spell.shape == SpellShape.Wall)
            {
                fire.RaiseWall(centre, isTurned, fullDamage, spell.rider == SpellRider.Burn ? duration : 0, caster.casterLevel, CombatRules.GetFirewallTicks(GetInitiative(caster)));
            }
        }

        private void SufferSpellEffects(VirtualStackState stack, VirtualSpell spell, int spellPower, int duration, int casterLevel)
        {
            bool isFrostbite = spell.id == SpellId.DeepFreeze;
            bool isSwarm = spell.id == SpellId.WaspSwarm;
            if ((spell.rider == SpellRider.None && !isFrostbite && !isSwarm) || !stack.CanBeAffectedBySpell(spell)) return; // Rocks alone have no such effect
            float chance = GetSpellHitChance(spell, stack);
            stack.SufferSpellRider(spell.rider, chance, duration, casterLevel);
            if (isSwarm) stack.atb = Mathf.Lerp(stack.atb, CombatRules.LoseAtb(stack.atb, CombatRules.GetSwarmAtbLoss(spell.mastery)), chance);
            if (!isFrostbite) return;
            stack.frostbite = Mathf.RoundToInt(Mathf.Lerp(stack.frostbite, CombatRules.GetFrostbite(spell.mastery, spellPower), chance));
            stack.frostbiteLevel = casterLevel;
        }

        // --- Fire on the ground ---

        /// <summary>
        /// Expected damage of a fire to a stack.
        /// </summary>
        private int GetFlameDamage(VirtualStackState stack, in FireGround.Flame flame)
        {
            if (flame.damage == 0) return 0;
            if (flame.isWall && FirewallLevel <= stack.immunity.amount) return 0;
            if (flame.isWall) return GetExpectedSpellDamage(flame.damage, SpellElement.Fire, stack);
            GetNeighbourTraits(stack, out CreatureTrait allies, out CreatureTrait enemies);
            return GetHarm(stack, CombatRules.GetSpellDamage(flame.damage, SpellElement.Fire, stack.traits, allies, enemies, stack.fireMark));
        }

        /// <summary>
        /// Mirrors CreatureStack.SufferFlame.
        /// </summary>
        public void Burn(VirtualStackState stack, in FireGround.Flame flame)
        {
            int damage = stack.IsDead ? 0 : GetFlameDamage(stack, flame);
            if (damage == 0) return;
            GetNeighbourTraits(stack, out CreatureTrait allies, out _);
            Damage(stack, damage, isHit: false);
            if (flame.meltTurns > 0)
            {
                stack.SufferSpellRider(SpellRider.Burn, CombatRules.CanResistMagic(stack.traits, allies) ? 1f - CombatRules.SpellResistChance : 1f, flame.meltTurns, flame.casterLevel);
            }
        }

        /// <summary>
        /// A Firewall that a stack walks into, and where it stands at that moment.
        /// </summary>
        public struct WallCrossing
        {
            public FireGround.Flame flame;
            public Vector2Int position;
        }

        /// <summary>
        /// Burns a stack where it meets a Firewall, among the auras of whoever stands there.
        /// </summary>
        public void Burn(VirtualStackState stack, in WallCrossing crossing)
        {
            if (crossing.flame.damage == 0) return;
            Vector2Int position = stack.gridPosition;
            stack.gridPosition = crossing.position;
            Burn(stack, crossing.flame);
            stack.gridPosition = position;
        }

        /// <summary>
        /// The Firewalls that burn a stack on its way to `destination`, and on its way back if it returns. A walk only
        /// leads through one, the first it meets.
        /// </summary>
        /// <param name="reach">Scanned for the stack, which still stands where it starts.</param>
        private void FindWallsOnRoute(VirtualStackState stack, Vector2Int destination, ReachMap reach, out WallCrossing outward, out WallCrossing homeward)
        {
            outward = default;
            homeward = default;
            if (stack.isFlying) // It only touches the ground where it lands
            {
                outward = FindWall(stack.gridPosition, destination, stack.isLarge);
                homeward = FindWall(destination, stack.gridPosition, stack.isLarge);
                return;
            }
            int cell = ToCell(destination);
            for (int previous = reach.from[cell]; reach.steps[cell] > 0 && previous >= 0; cell = previous, previous = reach.from[cell])
            {
                WallCrossing ahead = FindWall(ToPosition(previous), ToPosition(cell), stack.isLarge);
                if (ahead.flame.damage > 0) outward = ahead;
                if (homeward.flame.damage == 0) homeward = FindWall(ToPosition(cell), ToPosition(previous), stack.isLarge);
            }
        }

        private WallCrossing FindWall(Vector2Int from, Vector2Int to, bool isLarge)
        {
            return new WallCrossing { flame = fire.GetWallAhead(from, to, isLarge), position = to };
        }

        // --- Best tiles ---

        /// <summary>
        /// Finds the best places for a spell with an area, by enemy power removed minus own power removed.
        /// Only places with a positive net value count, and each one hits a different set of stacks.
        /// Returns how many of `centres` were filled, best first.
        /// </summary>
        /// <param name="turned">Receives whether a wall has to be turned.</param>
        public int FindBestBlasts(VirtualStackState caster, VirtualSpell spell, float killBonus, Vector2Int[] centres, bool[] turned, float[] values, int limit)
        {
            bool isEverywhere = spell.shape == SpellShape.Battlefield;
            float total = 0f;
            int fullDamage = GetFullSpellDamage(caster, spell);
            ClearBlasts();
            for (int i = 0; i < stacks.Count; i++)
            {
                VirtualStackState stack = stacks[i];
                if (stack.IsDead || stack.IsHiddenFrom(caster.playerIndex)) continue;
                int damage = GetAreaDamage(caster, spell, fullDamage, stack);
                if (damage == 0) continue;

                float value = GetDamageValue(stack, damage, killBonus);
                if (stack.playerIndex == caster.playerIndex) value = -value;
                total += value;
                if (!isEverywhere) AddToBlasts(i, spell.shape, value);
            }
            if (!isEverywhere) return PickBlasts(centres, turned, values, limit);

            centres[0] = new Vector2Int(gridWidth / 2, gridHeight / 2);
            turned[0] = false;
            values[0] = total;
            return total > 0f ? 1 : 0;
        }

        private void ClearBlasts()
        {
            System.Array.Clear(Scratch.blastValue, 0, Scratch.blastValue.Length);
            System.Array.Clear(Scratch.blastVictims, 0, Scratch.blastVictims.Length);
        }

        /// <summary>
        /// Adds what hitting a stack is worth to every tile whose blast would reach it. Turned walls follow after all others.
        /// </summary>
        private void AddToBlasts(int stackIndex, SpellShape shape, float value)
        {
            VirtualStackState stack = stacks[stackIndex];
            int radius = CombatRules.GetSpellRadius(shape);
            int reach = radius + (stack.isLarge ? 1 : 0);
            int cells = gridWidth * gridHeight;
            for (int y = Mathf.Max(0, stack.gridPosition.y - radius); y <= Mathf.Min(gridHeight - 1, stack.gridPosition.y + reach); y++)
            {
                for (int x = Mathf.Max(0, stack.gridPosition.x - radius); x <= Mathf.Min(gridWidth - 1, stack.gridPosition.x + reach); x++)
                {
                    Vector2Int centre = new Vector2Int(x, y);
                    if (CombatRules.IsInSpellArea(shape, false, centre, stack.gridPosition, stack.isLarge)) AddToBlast(ToCell(centre), stackIndex, value);
                    if (shape == SpellShape.Wall && CombatRules.IsInSpellArea(shape, true, centre, stack.gridPosition, stack.isLarge)) AddToBlast(cells + ToCell(centre), stackIndex, value);
                }
            }
        }

        private void AddToBlast(int blast, int stackIndex, float value)
        {
            Scratch.blastValue[blast] += value;
            Scratch.blastVictims[blast] |= 1UL << stackIndex;
        }

        private int PickBlasts(Vector2Int[] centres, bool[] turned, float[] values, int limit)
        {
            float[] blastValue = Scratch.blastValue;
            ulong[] blastVictims = Scratch.blastVictims;
            int cells = gridWidth * gridHeight;
            int count = 0;
            while (count < limit)
            {
                int best = -1;
                for (int blast = 0; blast < blastValue.Length; blast++)
                {
                    if (blastValue[blast] > 0f && (best < 0 || blastValue[blast] > blastValue[best])) best = blast;
                }
                if (best < 0) break;

                centres[count] = ToPosition(best % cells);
                turned[count] = best >= cells;
                values[count++] = blastValue[best];
                ulong victims = blastVictims[best];
                for (int blast = 0; blast < blastValue.Length; blast++)
                {
                    if (blastVictims[blast] == victims) blastValue[blast] = 0f;
                }
            }
            return count;
        }
    }
}
