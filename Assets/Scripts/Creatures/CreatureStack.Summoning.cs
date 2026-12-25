using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using HommClone.Combat.Sync;
using HommClone.Grid;
using HommClone.Spells;

namespace HommClone.Creatures
{
    /// <summary>
    /// What Summoning Magic does to a stack, and the stacks and objects that it calls into the battle.
    /// </summary>
    public partial class CreatureStack
    {
        public const string ArcaneArmorEffect = "Arcane Armor";

        private const string SummoningColor = UI.MedievalUITheme.HexEmerald;

        private Heroes.Hero _summoner; // Who pays for the swarms of a hive
        private int _blastDamage;      // Of a crystal that breaks
        private int _temporaryCount;

        public int BlastDamage => _blastDamage;

        /// <summary>
        /// Spell that called this stack into the battle, or None.
        /// </summary>
        public SpellId ConjuredBy { get; private set; }

        /// <summary>
        /// Creatures that a spell called into the battle, whose death counts for nobody and who leave when it ends.
        /// </summary>
        public bool IsSummoned => ConjuredBy != SpellId.None;

        /// <summary>
        /// A copy made by Phantom Forces, which vanishes as soon as anything harms it.
        /// </summary>
        public bool IsPhantom => ConjuredBy == SpellId.PhantomForces;

        public bool IsHive => ConjuredBy == SpellId.SummonHive;

        /// <summary>
        /// A crystal, a barrier or a hive.
        /// </summary>
        public bool IsObject => Traits.IsObject();

        /// <summary>
        /// Whether the stack is part of the turn order. Crystals and barriers just stand there.
        /// </summary>
        public bool TakesTurns => !IsObject || creatureData.Initiative > 0;

        /// <summary>
        /// Living creatures that Raise Dead only lends until the battle ends. They are the first to fall again.
        /// </summary>
        public int TemporaryCount => Mathf.Min(_temporaryCount, count);

        /// <summary>
        /// Creatures that go home with their hero after the battle.
        /// </summary>
        public int SurvivingCount => IsDead || IsSummoned ? 0 : count - TemporaryCount;

        private void ResetSummoningState()
        {
            ConjuredBy = SpellId.None;
            _summoner = null;
            _blastDamage = 0;
            _temporaryCount = 0;
        }

        // --- Joining the battle ---

        /// <summary>
        /// Whether a player already has what this spell can only call once at a time.
        /// </summary>
        public static bool HasConjured(int player, SpellId id)
        {
            return _allBattleStacks.Exists(stack => stack != null && !stack.IsDead && stack.ConjuredBy == id && stack.HomePlayer == player);
        }

        /// <summary>
        /// Free place closest to a tile, which is the tile itself if nobody stands there.
        /// </summary>
        public static Vector2Int? FindFreePlace(Vector2Int goal, bool isLarge)
        {
            var gridManager = FindFirstObjectByType<GridManager>();
            Vector2Int? best = null;
            for (int y = 0; gridManager != null && y < gridManager.Height; y++)
            {
                for (int x = 0; x < gridManager.Width; x++)
                {
                    var tile = new Vector2Int(x, y);
                    if (isLarge ? !gridManager.IsAreaClearForLarge(tile) : gridManager.IsTileOccupied(tile)) continue;
                    if (!best.HasValue || CombatRules.IsBetterTile(CombatRules.GetLeapDistance(goal, tile), tile, CombatRules.GetLeapDistance(goal, best.Value), best.Value)) best = tile;
                }
            }
            return best;
        }

        /// <summary>
        /// Adds a stack to the battle that lasts no longer than it. Returns null if that is not possible.
        /// </summary>
        private static CreatureStack Conjure(SpellId id, CreatureData data, int creatures, Turns.ITimelineParticipant summoner, Vector2Int tile)
        {
            var setup = Turns.BattleSetupManager.Instance;
            var turnManager = GetTurnManager();
            if (setup == null || turnManager == null || data == null) return null;

            CreatureStack stack = setup.SpawnStack(data, creatures, summoner.PlayerIndex, tile);
            Heroes.Hero hero = turnManager.GetParticipatingHero(summoner.PlayerIndex);
            stack.HeroOwner = hero;
            if (hero != null) stack.ApplyHeroModifiers(hero.Data);
            stack.ConjuredBy = id;
            stack._summoner = summoner as Heroes.Hero;
            turnManager.RegisterStack(stack);
            return stack;
        }

        /// <summary>
        /// Calls the creatures or the object of a Summoning spell to a tile.
        /// </summary>
        /// <param name="spellPower">With the bonus of the perk that helps the spell.</param>
        public static CreatureStack Conjure(SpellId id, SpellMastery mastery, int spellPower, Turns.ITimelineParticipant summoner, Vector2Int tile)
        {
            CreatureData data = ConjuredCreatures.Get(id, mastery, spellPower, summoner.CasterLevel);
            CreatureStack stack = Conjure(id, data, ConjuredCreatures.GetCount(id, mastery, spellPower), summoner, tile);
            if (stack == null) return null;

            if (id == SpellId.ArcaneCrystal) stack._blastDamage = CombatRules.GetSummoningAmount(id, mastery, spellPower);
            if (id == SpellId.SummonHive)
            {
                stack.AddInitiativeModifier(CombatRules.GetHiveInitiative(mastery, spellPower) - data.Initiative);
                stack.SetATB(CombatRules.GetHiveAtb(BattleRng.Shared.NextFloat()));
            }
            stack.ShowEffect("Summoned!", SummoningColor, "appears", "on the battlefield");
            return stack;
        }

        /// <summary>
        /// Phantom Forces: puts a copy of this stack, without any of the magic on it, on the closest free place.
        /// </summary>
        public void CreatePhantom(Turns.ITimelineParticipant summoner)
        {
            Vector2Int? tile = FindFreePlace(gridPosition, IsLarge);
            CreatureStack phantom = tile.HasValue ? Conjure(SpellId.PhantomForces, creatureData, count, summoner, tile.Value) : null;
            if (phantom == null) return;
            phantom.currentAmmo = currentAmmo;
            phantom.currentMana = 0;
            phantom._abilityUsesLeft = 0;
            Transform model = phantom.transform.Find("VisualModel");
            if (model != null) ProceduralCreatureVisualBuilder.MakePhantom(model);
            phantom.ShowEffect("Phantom!", SummoningColor, "is", "only a phantom");
        }

        // --- Harm ---

        /// <summary>
        /// Part of the damage to this stack that its Arcane Armor would take.
        /// </summary>
        private int GetAbsorbedDamage(int damage)
        {
            ActiveStatusEffect armour = activeEffects.Count > 0 ? FindEffect(ArcaneArmorEffect) : null;
            return armour == null ? 0 : CombatRules.GetAbsorbedDamage(damage, armour.shield, armour.amount);
        }

        /// <summary>
        /// Lets Arcane Armor take its part of the damage. Returns the rest.
        /// </summary>
        private int DamageArcaneArmor(int damage)
        {
            int absorbed = GetAbsorbedDamage(damage);
            if (absorbed == 0) return damage;
            ActiveStatusEffect armour = FindEffect(ArcaneArmorEffect);
            armour.shield -= absorbed;
            UI.BattleUIManager.LogCombatEvent($"The <color={SummoningColor}>Arcane Armor</color> of {UI.BattleUIManager.FormatParticipantTag(Name, playerIndex)} absorbs <b>{absorbed}</b> dmg.");
            if (armour.shield <= 0)
            {
                RemoveEffect(ArcaneArmorEffect);
                ShowEffect("Armor broken!", "#c0c0c0", "loses its", "Arcane Armor");
            }
            return damage - absorbed;
        }

        /// <summary>
        /// Puts Arcane Armor on the stack, in place of what is left of an earlier one.
        /// </summary>
        public void Shield(int strength, int percent, int casterLevel)
        {
            AddStatusEffect(new ActiveStatusEffect
            {
                effectName = ArcaneArmorEffect,
                duration = 1,
                hasOwnClock = true,
                amount = percent,
                shield = strength,
                nature = EffectNature.Blessing,
                casterLevel = casterLevel
            });
            ShowEffect($"Arcane Armor!\n<size=75%>Absorbs {percent}% of {strength}</size>", SummoningColor, "receives", $"Arcane Armor (absorbs {percent}% of the damage, {strength} in all)");
        }

        /// <summary>
        /// A phantom does not survive any damage.
        /// </summary>
        private void Vanish()
        {
            count = 0;
            currentHealth = 0;
            _bonusHealth = 0;
            UpdateVisualLabels();
            ShowEffect("Vanished!", "#c0c0c0", "vanishes", "into thin air");
            Die();
        }

        /// <summary>
        /// Hurts whoever struck a Blade Barrier in melee as much as the barrier itself.
        /// </summary>
        private void SufferBlades(CreatureStack barrier, int dealt)
        {
            int damage = CombatRules.GetReflectedDamage(dealt, barrier.Traits);
            if (damage > 0) SufferEffectDamage(damage, $"is cut by the <color={SummoningColor}>Blade Barrier</color>");
        }

        /// <summary>
        /// A broken crystal explodes under everybody beside it. The damage is measured before anybody gets hurt.
        /// </summary>
        private void ExplodeCrystal()
        {
            if (_blastDamage <= 0) return;
            int blast = _blastDamage;
            _blastDamage = 0;
            SpellBurstVfx.Play(GetChestPosition(), SpellBurstVfx.GetColor(SpellElement.None));

            List<CreatureStack> victims = FindLiving(stack => stack != this && !stack._isDiving && IsAdjacentTo(stack));
            int level = CombatRules.GetEffectSpell(SpellId.ArcaneCrystal).level;
            int[] damage = victims.ConvertAll(victim => victim.GetSpellEffectDamage(blast, SpellElement.None, level)).ToArray();
            for (int i = 0; i < damage.Length; i++)
            {
                if (damage[i] <= 0 || victims[i].IsDead || victims[i].ResistsMagic("the explosion")) continue;
                victims[i].SufferEffectDamage(damage[i], $"is caught in the <color={SummoningColor}>explosion</color> of a crystal");
            }
        }

        /// <summary>
        /// Damage to this stack from something that a spell of this level left behind.
        /// </summary>
        private int GetSpellEffectDamage(int damage, SpellElement element, int level)
        {
            if (level <= SpellImmunity) return 0;
            GetNeighbourTraits(out CreatureTrait allies, out CreatureTrait enemies);
            return CombatRules.GetSpellDamage(damage, element, Traits, allies, enemies, FireMark);
        }

        /// <summary>
        /// Sets off the mines of the enemy under this stack.
        /// </summary>
        private void TriggerMines()
        {
            var turnManager = GetTurnManager();
            if (turnManager == null || turnManager.Mines == null || turnManager.Mines.Count == 0) return;
            int level = CombatRules.GetEffectSpell(SpellId.FireTrap).level;
            foreach (Vector2Int tile in GetFootprint(gridPosition, IsLarge))
            {
                if (IsDead) return;
                int damage = turnManager.DetonateMine(tile, playerIndex);
                if (damage == 0) continue;
                damage = GetSpellEffectDamage(damage, SpellElement.Fire, level);
                if (damage <= 0) ShowEffect("Immune!", "#c0d8ff", "is not hurt by the", "Fire Trap");
                else if (!ResistsMagic("the Fire Trap")) SufferEffectDamage(damage, "steps on a <color=#FF7733>Fire Trap</color>");
            }
        }

        // --- Hive ---

        /// <summary>
        /// Whom a hive attacks: the closest enemy that its wasps can sting.
        /// </summary>
        private CreatureStack FindSwarmVictim(Spell swarm)
        {
            CreatureStack best = null;
            int bestDistance = int.MaxValue;
            foreach (CreatureStack stack in _allBattleStacks)
            {
                if (stack == null || stack.IsDead || stack.playerIndex == playerIndex || stack.IsHiddenFrom(playerIndex) || !swarm.CanAffect(this, stack)) continue;
                int distance = CombatRules.GetFootprintDistance(gridPosition, IsLarge, stack.gridPosition, stack.IsLarge);
                if (best != null && !CombatRules.IsBetterTile(distance, stack.gridPosition, bestDistance, best.gridPosition)) continue;
                best = stack;
                bestDistance = distance;
            }
            return best;
        }

        /// <summary>
        /// The turn of a hive: an Expert Wasp Swarm with the Spell Power of its summoner, who pays for it.
        /// </summary>
        private IEnumerator SendSwarmCoroutine(Action onComplete)
        {
            BeginAnimation();
            bool animEnded = false;
            try
            {
                yield return new WaitForSeconds(0.5f);
                Spell swarm = SpellCatalog.ResolveByName(CombatRules.GetDamageSpell(SpellId.WaspSwarm).name);
                CreatureStack victim = swarm != null ? FindSwarmVictim(swarm) : null;
                bool isPaid = _summoner != null && _summoner.CurrentMana >= CombatRules.HiveManaCost;
                if (victim != null && isPaid)
                {
                    _summoner.ConsumeMana(CombatRules.HiveManaCost);
                    swarm.Apply(this, new SpellAim(victim, victim.gridPosition), SpellMastery.Expert);
                    yield return new WaitForSeconds(1.2f);
                }
                else
                {
                    ShowEffect(isPaid ? "Nobody to sting" : "No mana left", "#c0c0c0", "finds", isPaid ? "nobody to sting" : "no mana for a swarm");
                    yield return new WaitForSeconds(0.6f);
                }

                EndAnimation();
                animEnded = true;
                onComplete?.Invoke();
            }
            finally
            {
                if (!animEnded) EndAnimation();
            }
        }
    }
}
