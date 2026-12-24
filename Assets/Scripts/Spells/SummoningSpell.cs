using UnityEngine;
using HommClone.Creatures;
using HommClone.Grid;
using HommClone.Turns;

namespace HommClone.Spells
{
    /// <summary>
    /// A Summoning Magic spell that deals no damage itself: creatures, objects and traps on free tiles, and what helps a
    /// friendly stack.
    /// </summary>
    public class SummoningSpell : EffectSpell
    {
        public override SpellType Type => SpellType.Buff;
        public override MagicSchool School => MagicSchool.Summoning;
        protected override string HexColor => UI.MedievalUITheme.HexEmerald;

        /// <summary>
        /// Whether the spell is cast at free tiles, where it puts something.
        /// </summary>
        public bool IsPlaced => EffectKind == SpellEffectKind.Summoning || EffectKind == SpellEffectKind.Trap;

        private int GetPower(ITimelineParticipant caster) => caster.SpellPower + GetPowerBonus(caster);
        private int GetAmount(ITimelineParticipant caster, SpellMastery mastery) => CombatRules.GetSummoningAmount(Id, mastery, GetPower(caster));

        public override string FindObjection(ITimelineParticipant caster, CreatureStack target)
        {
            string objection = base.FindObjection(caster, target);
            if (objection != null) return objection;
            switch (EffectKind)
            {
                case SpellEffectKind.Resurrection:
                    return target.HasLosses ? null : "Nothing to heal";
                case SpellEffectKind.Duplication:
                    int tier = GetAmount(caster, caster.GetMasteryForSpell(this));
                    if (target.Data.Tier > tier) return $"Only creatures up to tier {tier}";
                    if (CreatureStack.HasConjured(caster.PlayerIndex, Id)) return "Only one phantom at a time";
                    return CreatureStack.FindFreePlace(target.GridPosition, target.IsLarge).HasValue ? null : "No room for a phantom";
                default:
                    return null;
            }
        }

        public override string FindAreaObjection(ITimelineParticipant caster, in SpellAim aim)
        {
            if (!IsPlaced) return null;
            if (Id == SpellId.ConjurePhoenix && CreatureStack.HasConjured(caster.PlayerIndex, Id)) return "Only one Phoenix at a time";
            var gridManager = FindFirstObjectByType<GridManager>();
            if (gridManager == null) return "No room here";

            // Mines need one free tile, everything else needs all of them
            bool isTrap = EffectKind == SpellEffectKind.Trap;
            int radius = CombatRules.GetSpellRadius(Shape);
            for (int x = aim.tile.x - radius; x <= aim.tile.x + radius; x++)
            {
                for (int y = aim.tile.y - radius; y <= aim.tile.y + radius; y++)
                {
                    var tile = new Vector2Int(x, y);
                    if (CombatRules.IsTileInSpellArea(Shape, aim.isTurned, aim.tile, tile) && gridManager.LooksFree(tile, false, caster.PlayerIndex) == isTrap)
                    {
                        return isTrap ? null : "No room here";
                    }
                }
            }
            return isTrap ? "No room here" : null;
        }

        // --- Texts ---

        protected override string DescribeMass() => Description;

        /// <summary>
        /// What the spell would put on free tiles, for the tooltip.
        /// </summary>
        public string DescribePlacement(ITimelineParticipant caster, SpellMastery mastery) => DescribePower(caster, mastery);

        protected override string DescribePower(ITimelineParticipant caster, SpellMastery mastery) => DescribeAmount(caster, mastery) + DescribePowerBonus(caster);

        private string DescribeAmount(ITimelineParticipant caster, SpellMastery mastery)
        {
            int power = GetPower(caster);
            int amount = GetAmount(caster, mastery);
            CreatureData data = ConjuredCreatures.Get(Id, mastery, power, caster.CasterLevel);
            switch (Id)
            {
                case SpellId.RaiseDead: return $"Restores <b>{amount}</b> health. Each cast takes 20% of the creatures' original health until the battle ends";
                case SpellId.FireTrap: return $"Mines: <b>{amount}</b>, each for <b>{CombatRules.GetMineDamage(power)}</b> <color=#FF7733>Fire</color> damage";
                case SpellId.ArcaneCrystal: return $"Health: 1. Explodes for <b>{amount}</b> magical damage to everyone beside it";
                case SpellId.PhantomForces: return $"Copies creatures up to tier <b>{amount}</b>, without spells and activated abilities. Only one phantom at a time";
                case SpellId.BladeBarrier: return $"Health of each wall: <b>{amount}</b>. Shots and magic deal only 25% damage to it, and heroes cannot strike it";
                case SpellId.SummonElementals: return $"Summons <b>{amount}</b> {(data != null ? data.CreatureName : "Elemental")}{(amount == 1 ? "" : "s")}";
                case SpellId.SummonHive:
                    int swarm = CombatRules.GetFullSpellDamage(SpellId.WaspSwarm, SpellMastery.Expert, power, false);
                    return $"Health: <b>{amount}</b>, Defense: <b>{data.Defense}</b>, Initiative: <b>{CombatRules.GetHiveInitiative(mastery, power):0.0}</b>\n" +
                           $"Swarm: <b>{swarm}</b> damage and <b>-{CombatRules.GetSwarmAtbLoss(SpellMastery.Expert) / 100f:0.0}</b> ATB, for {CombatRules.HiveManaCost} of your mana each";
                case SpellId.ArcaneArmor: return $"Absorbs <b>{CombatRules.GetArmourShare(mastery)}%</b> of all damage, up to <b>{amount}</b>";
                default:
                    return data == null ? "" : $"Attack: <b>{data.Attack}</b>, Defense: <b>{data.Defense}</b>, Damage: <b>{data.MinDamage}-{data.MaxDamage}</b>\n" +
                        $"Health: <b>{data.MaxHealth}</b>, Speed: <b>{data.Speed}</b>, Initiative: <b>{data.Initiative}</b>. Only one Phoenix at a time";
            }
        }

        public override string DescribeEffect(ITimelineParticipant caster, CreatureStack target, SpellMastery mastery)
        {
            switch (Id)
            {
                case SpellId.RaiseDead:
                    string loan = target.Data.IsUndead ? "" : "\nWhoever is raised leaves after the battle";
                    return DescribeResurrection(target, GetAmount(caster, mastery)) + loan + DescribePowerBonus(caster);
                case SpellId.PhantomForces:
                    return $"Creates a phantom of <b>{target.Count}</b> {target.Data.CreatureName}\nVanishes as soon as it takes any damage";
                default:
                    return DescribePower(caster, mastery);
            }
        }

        // --- Casting ---

        protected override void ApplyAt(ITimelineParticipant caster, in SpellAim aim, SpellMastery mastery)
        {
            if (!IsPlaced)
            {
                base.ApplyAt(caster, aim, mastery);
                return;
            }

            int power = GetPower(caster);
            if (EffectKind == SpellEffectKind.Trap)
            {
                var turnManager = FindFirstObjectByType<TurnManager>();
                if (turnManager != null) turnManager.LayMines(aim.tile, GetAmount(caster, mastery), CombatRules.GetMineDamage(power), caster.PlayerIndex);
            }
            else if (Shape == SpellShape.Wall)
            {
                var gridManager = FindFirstObjectByType<GridManager>();
                for (int side = -1; side <= 1; side++)
                {
                    Vector2Int tile = aim.tile + (aim.isTurned ? Vector2Int.up : Vector2Int.right) * side;
                    if (!gridManager.IsTileOccupied(tile)) Conjure(caster, tile, mastery, power); // Invisible enemies stay where they are
                }
            }
            else
            {
                Vector2Int? tile = CreatureStack.FindFreePlace(aim.tile, Shape == SpellShape.LargeTile); // Next to an invisible enemy
                if (tile.HasValue) Conjure(caster, tile.Value, mastery, power);
            }
        }

        private void Conjure(ITimelineParticipant caster, Vector2Int tile, SpellMastery mastery, int power)
        {
            CreatureStack stack = CreatureStack.Conjure(Id, mastery, power, caster, tile);
            if (stack != null) SpellBurstVfx.Play(stack, SpellBurstVfx.GetColor(School));
        }

        protected override void ApplyTo(ITimelineParticipant caster, CreatureStack target, Vector2Int tile, SpellMastery mastery)
        {
            int amount = GetAmount(caster, mastery);
            switch (Id)
            {
                case SpellId.RaiseDead:
                    target.Resurrect(Id, amount);
                    break;
                case SpellId.PhantomForces:
                    target.CreatePhantom(caster);
                    break;
                case SpellId.ArcaneArmor:
                    target.Shield(amount, CombatRules.GetArmourShare(mastery), caster.CasterLevel);
                    break;
            }
        }
    }
}
