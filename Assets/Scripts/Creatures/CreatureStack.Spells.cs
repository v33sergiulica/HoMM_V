using System.Collections.Generic;
using UnityEngine;
using HommClone.Spells;

namespace HommClone.Creatures
{
    /// <summary>
    /// What Light Magic does to a stack, how magic is removed from it, and the kills it answers for.
    /// </summary>
    public partial class CreatureStack
    {
        public const string StrengthEffect = "Divine Strength";
        public const string EnduranceEffect = "Endurance";
        public const string RegenerationEffect = "Regeneration";
        public const string MightEffect = "Righteous Might";
        public const string DeflectionEffect = "Deflect Missile";
        public const string ImmunityEffect = "Magical Immunity";

        private int _resurrections;

        /// <summary>
        /// Health of one creature. Every Resurrection takes some of it until the battle ends.
        /// </summary>
        public int MaxHealth => creatureData == null ? 1 : CombatRules.GetMaxHealth(creatureData.MaxHealth, _resurrections);
        public int Resurrections => _resurrections;
        public int MissingHealth => StartingCount * MaxHealth - TotalHealth;
        public bool HasLosses => MissingHealth > 0;

        public int CasterLevel => creatureData == null ? 1 : CombatRules.GetCreatureLevel(creatureData.Tier, creatureData.UpgradeRank > 0);

        /// <summary>
        /// Highest level of the spells that Magical Immunity keeps off, 0 without it.
        /// </summary>
        public int SpellImmunity => GetEffectAmount(ImmunityEffect);

        /// <summary>
        /// Strength of an active effect, 0 if there is none.
        /// </summary>
        public int GetEffectAmount(string effectName) => FindEffect(effectName)?.amount ?? 0;

        // --- Kills ---

        /// <summary>
        /// Enemies this stack has slain, each counted as often as its tier. Divine Vengeance punishes it for them.
        /// </summary>
        public int Frags { get; private set; }

        /// <summary>
        /// Creatures that a spell called into the battle, whose death counts for nobody.
        /// </summary>
        public bool IsSummoned { get; set; }

        public void CountFrags(CreatureStack victim, int kills)
        {
            if (kills > 0 && victim.playerIndex != playerIndex && !victim.IsSummoned) Frags += kills * victim.creatureData.Tier;
        }

        private void ResetSpellState()
        {
            _resurrections = 0;
            Frags = 0;
        }

        // --- Damage range ---

        /// <summary>
        /// Least damage the whole stack rolls, before Attack and Defense.
        /// </summary>
        public int GetMinimumRoll() => GetMinimumRoll(GetEffectAmount(StrengthEffect));
        public int GetMinimumRoll(int strength) => CombatRules.GetMinimumRoll(MinDamage, MaxDamage, count, strength);

        /// <summary>
        /// Least damage of a single creature, for the stack's data sheet.
        /// </summary>
        public int BlessedMinDamage => CombatRules.GetMinimumRoll(MinDamage, MaxDamage, 1, GetEffectAmount(StrengthEffect));

        // --- Blessings ---

        /// <summary>
        /// Puts a blessing on the stack, in place of an earlier one of the same spell.
        /// </summary>
        public void Bless(SpellId id, int amount, int turns, int casterLevel)
        {
            var effect = new ActiveStatusEffect { duration = turns, amount = amount, nature = EffectNature.Blessing, casterLevel = casterLevel };
            string change;
            switch (id)
            {
                case SpellId.DivineStrength:
                    effect.effectName = StrengthEffect;
                    change = amount >= 100 ? "Maximum damage" : $"+{amount}% minimum damage";
                    break;
                case SpellId.Haste:
                    effect.effectName = HasteEffect;
                    float bonus = CombatRules.GetHasteBonus(GetInitiativeWithout(HasteEffect), amount);
                    effect.initiativeChange = bonus;
                    effect.onRemove = stack => stack.AddInitiativeModifier(-bonus);
                    AddInitiativeModifier(bonus);
                    change = $"+{bonus:0.0} Initiative";
                    break;
                case SpellId.Endurance:
                    effect.effectName = EnduranceEffect;
                    effect.onRemove = stack => stack.AddDefenseBonus(-amount);
                    AddDefenseBonus(amount);
                    change = $"+{amount} Defense";
                    break;
                case SpellId.RighteousMight:
                    effect.effectName = MightEffect;
                    effect.onRemove = stack => stack.AddAttackBonus(-amount);
                    AddAttackBonus(amount);
                    change = $"+{amount} Attack";
                    break;
                case SpellId.DeflectMissile:
                    effect.effectName = DeflectionEffect;
                    change = $"-{amount}% ranged damage";
                    break;
                case SpellId.Regeneration:
                    effect.effectName = RegenerationEffect;
                    change = $"{CombatRules.GetRegeneratedHealth(MaxHealth, amount)} health per turn";
                    break;
                case SpellId.MagicalImmunity:
                    effect.effectName = ImmunityEffect;
                    change = $"Spells up to level {amount}";
                    break;
                default:
                    return;
            }
            AddStatusEffect(effect);
            ShowEffect($"{effect.effectName}!\n<size=75%>{change}</size>", UI.MedievalUITheme.HexGold, "receives", $"{effect.effectName} ({change}, {turns} turns)");
        }

        /// <summary>
        /// Heals from the blessing at the start of the stack's turn. It runs down here, so no turn of it is lost.
        /// </summary>
        private void HealFromBlessing()
        {
            ActiveStatusEffect blessing = FindEffect(RegenerationEffect);
            if (blessing == null) return;
            if (--blessing.duration <= 0) activeEffects.Remove(blessing);
            Heal(CombatRules.GetRegeneratedHealth(MaxHealth, blessing.amount));
        }

        // --- Removing magic ---

        private static EffectNature GetNature(bool isPositive) => isPositive ? EffectNature.Blessing : EffectNature.Curse;

        private bool HasMagicalEffect(bool isPositive) => activeEffects.Exists(effect => effect.nature == GetNature(isPositive));

        /// <summary>
        /// Tries to remove each magical effect that helps, or each that harms, the stack. Returns the names of those that are gone.
        /// </summary>
        private List<string> Dispel(bool isPositive, int baseChance = CombatRules.SureDispel, int level = 0)
        {
            var removed = new List<string>();
            foreach (ActiveStatusEffect effect in activeEffects.FindAll(effect => effect.nature == GetNature(isPositive)))
            {
                if (!Triggers(CombatRules.GetDispelChance(baseChance, level, effect.casterLevel) / 100f)) continue;
                RemoveEffect(effect.effectName);
                removed.Add(effect.effectName);
            }
            return removed;
        }

        /// <summary>
        /// Magical Immunity starts by removing all magic, good and bad.
        /// </summary>
        public void DispelAll()
        {
            Dispel(true);
            Dispel(false);
        }

        public void Cleanse(bool isPositive, int baseChance, int level)
        {
            if (!HasMagicalEffect(isPositive))
            {
                ShowEffect("No effect", "#c0c0c0", "has", $"no {(isPositive ? "helpful" : "harmful")} magic to lose");
                return;
            }
            List<string> removed = Dispel(isPositive, baseChance, level);
            if (removed.Count == 0) ShowEffect("Magic holds!", "#c0c0c0", "keeps all its", "magic");
            else ShowEffect("Cleansed!", UI.MedievalUITheme.HexGold, "is freed from", string.Join(", ", removed));
        }

        /// <summary>
        /// Lists the magical effects of one kind, one line each, with the chance to remove them if a base chance is given.
        /// </summary>
        public string DescribeMagic(EffectNature nature, int baseChance = CombatRules.SureDispel, int level = 0)
        {
            string text = "";
            foreach (ActiveStatusEffect effect in activeEffects)
            {
                if (effect.nature != nature) continue;
                string chance = baseChance == CombatRules.SureDispel ? "" : $": <b>{CombatRules.GetDispelChance(baseChance, level, effect.casterLevel)}%</b>";
                text += $" {effect.effectName}{chance},";
            }
            return text.TrimEnd(',');
        }

        // --- Resurrection ---

        /// <summary>
        /// Heals the stack and revives its fallen creatures for good, up to its size at the start of the battle.
        /// </summary>
        public void Resurrect(int health) => Heal(health);

        /// <summary>
        /// Every creature of the stack loses a tenth of its original health until the battle ends.
        /// </summary>
        public void WeakenHealth()
        {
            _resurrections++;
            currentHealth = Mathf.Min(currentHealth, MaxHealth);
            UpdateVisualLabels();
        }

        public void PreviewResurrection(int health, out int healed, out int revived, out int maxHealth)
        {
            int newCount = count;
            int newHealth = currentHealth;
            CombatRules.Heal(ref newCount, ref newHealth, MaxHealth, StartingCount, health);
            healed = (newCount - 1) * MaxHealth + newHealth - TotalHealth;
            revived = newCount - count;
            maxHealth = CombatRules.GetMaxHealth(creatureData.MaxHealth, _resurrections + 1);
        }

        // --- Teleportation ---

        /// <summary>
        /// Whether the stack could stand on a tile, as far as a player can see.
        /// </summary>
        public bool CanTeleportTo(Vector2Int tile, int viewer)
        {
            var gridManager = FindFirstObjectByType<Grid.GridManager>();
            if (gridManager == null || tile == gridPosition) return false;
            foreach (Vector2Int part in GetFootprint(tile, IsLarge))
            {
                Grid.Tile place = gridManager.GetTileAt(part);
                if (place == null || place.IsObstacle) return false;
            }
            return !_allBattleStacks.Exists(other => other != null && other != this && !other.IsDead && !other.IsHiddenFrom(viewer) &&
                CombatRules.GetFootprintDistance(tile, IsLarge, other.gridPosition, other.IsLarge) == 0);
        }

        /// <summary>
        /// Takes the stack to a tile, or as close as possible if somebody invisible stands there. Roots it leaves behind let go of it.
        /// </summary>
        public void TeleportTo(Vector2Int tile)
        {
            if (!IsFree(tile)) tile = FindFreeTileNear(tile) ?? gridPosition;
            if (tile == gridPosition) return;
            PutAt(tile);
            ShedBrokenRoots();
            ShowEffect("Teleported!", UI.MedievalUITheme.HexAzure, "is", "teleported");
        }
    }
}
