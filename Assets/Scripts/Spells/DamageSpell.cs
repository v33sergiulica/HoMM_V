using System.Collections.Generic;
using UnityEngine;
using HommClone.Creatures;
using HommClone.Turns;

namespace HommClone.Spells
{
    /// <summary>
    /// What a damaging spell does to one stack.
    /// </summary>
    public struct SpellHit
    {
        public CreatureStack stack;
        public int damage;
        public int rockDamage; // Physical damage of Armageddon, which nothing protects against
        public bool isImmune;  // To the spell itself, not to the rocks

        public int TotalDamage => damage + rockDamage;
    }

    /// <summary>
    /// A damaging spell. All of them work alike and take their numbers from CombatRules; SpellCatalog creates those
    /// that have no asset.
    /// </summary>
    public class DamageSpell : Spell
    {
        /// <summary>
        /// Viewer who sees every stack, hidden or not: the spell itself.
        /// </summary>
        public const int Everybody = 0;

        [SerializeField, HideInInspector] private SpellId spellId;

        public static DamageSpell Create(SpellId id)
        {
            DamageSpell spell = CreateInstance<DamageSpell>();
            spell.spellId = id;
            spell.name = CombatRules.GetDamageSpell(id).name;
            return spell;
        }

        private DamageSpellData Rules => CombatRules.GetDamageSpell(Id);

        public override SpellId Id => spellId;
        public override string SpellName => Rules.name;
        public override int ManaCost => Rules.manaCost;
        public override int SpellLevel => Rules.level;
        public override SpellType Type => SpellType.Damage;
        public override MagicSchool School => Rules.school;
        public override string Description => Rules.description;
        public override SpellShape Shape => Rules.shape;
        public override SpellElement Element => Rules.element;
        public override SpellEffectKind EffectKind => SpellEffectKind.Damage;

        /// <summary>
        /// Everybody the spell would hit, with the damage each one takes if it does not resist. The stacks of a Chain
        /// Lightning come in the order it strikes them, all others in the order of their tiles.
        /// </summary>
        /// <param name="target">First target of a spell cast at a stack.</param>
        /// <param name="viewer">Player who may only see what is visible to them, or Everybody.</param>
        public List<SpellHit> FindHits(ITimelineParticipant caster, CreatureStack target, Vector2Int tile, bool isTurned, SpellMastery mastery, int viewer)
        {
            List<CreatureStack> stacks = CreatureStack.FindLiving(stack => viewer == Everybody ? !stack.IsDiving : !stack.IsHiddenFrom(viewer));
            stacks.Sort((a, b) => a.GridPosition.y != b.GridPosition.y
                ? a.GridPosition.y.CompareTo(b.GridPosition.y)
                : a.GridPosition.x.CompareTo(b.GridPosition.x));
            int fullDamage = GetFullDamage(caster, mastery);
            var hits = new List<SpellHit>();

            switch (Shape)
            {
                case SpellShape.Target:
                    if (target != null) hits.Add(Measure(caster, target, fullDamage));
                    break;

                case SpellShape.Chain:
                    if (target == null || !stacks.Contains(target)) break;
                    AreaStack[] links = stacks.ConvertAll(stack => new AreaStack
                    {
                        position = stack.GridPosition,
                        isLarge = stack.IsLarge,
                        isAlive = CanAffect(caster, stack)
                    }).ToArray();
                    int[] chain = new int[CombatRules.ChainLightningHops + 1];
                    int length = CombatRules.FindLightningChain(links, links.Length, stacks.IndexOf(target), chain);
                    for (int i = 0; i < length; i++) hits.Add(Measure(caster, stacks[chain[i]], CombatRules.GetChainDamage(fullDamage, i)));
                    break;

                default:
                    var gridManager = FindFirstObjectByType<Grid.GridManager>();
                    foreach (CreatureStack stack in stacks)
                    {
                        if (!CombatRules.IsInSpellArea(Shape, isTurned, tile, stack.GridPosition, stack.IsLarge)) continue;
                        if (Element == SpellElement.Holy && !CombatRules.IsHarmedByHoly(stack.Traits)) continue;
                        if (Element == SpellElement.Unholy && stack.Traits.Has(CreatureTrait.Undead | CreatureTrait.Demonic)) continue;
                        SpellHit hit = Measure(caster, stack, fullDamage);
                        if (Id == SpellId.Armageddon && gridManager != null &&
                            CombatRules.IsUnderRocks(gridManager.Width, gridManager.Height, stack.GridPosition, stack.IsLarge))
                        {
                            hit.rockDamage = CombatRules.AddFrostbite(CombatRules.GetRockDamage(mastery, caster.SpellPower, IsNeutral(caster)), stack.Frostbite);
                        }
                        hits.Add(hit);
                    }
                    break;
            }
            return hits;
        }

        private int GetFullDamage(ITimelineParticipant caster, SpellMastery mastery)
        {
            return CombatRules.GetFullSpellDamage(Id, mastery, caster.SpellPower + GetPowerBonus(caster), IsNeutral(caster));
        }

        private SpellHit Measure(ITimelineParticipant caster, CreatureStack stack, int fullDamage)
        {
            bool canAffect = CanAffect(caster, stack);
            if (Id == SpellId.DivineVengeance) fullDamage = CombatRules.GetVengeanceDamage(fullDamage, stack.Frags);
            stack.GetNeighbourTraits(out CreatureTrait allies, out CreatureTrait enemies);
            return new SpellHit
            {
                stack = stack,
                isImmune = !canAffect,
                damage = canAffect ? CombatRules.GetSpellDamage(fullDamage, Element, stack.Traits, allies, enemies, stack.FireMark) : 0
            };
        }

        /// <summary>
        /// Extra effect the caster's perks add, or None.
        /// </summary>
        public SpellRider GetRider(ITimelineParticipant caster)
        {
            return Rules.rider != SpellRider.None && caster is Heroes.Hero hero && hero.HasPerk(CombatRules.GetRiderPerk(Rules.rider)) ? Rules.rider : SpellRider.None;
        }

        /// <summary>
        /// Extra Spell Power that the caster's perks give this spell.
        /// </summary>
        public int GetPowerBonus(ITimelineParticipant caster)
        {
            if (!(caster is Heroes.Hero hero)) return 0;
            if (Id == SpellId.WordOfLight && hero.HasPerk(CombatRules.MasterOfWrath)) return CombatRules.WrathPowerBonus;
            return Id == SpellId.CurseOfTheNetherworld && hero.HasPerk(CombatRules.MasterOfPain) ? CombatRules.PainPowerBonus : 0;
        }

        // --- Texts ---

        public override string Summarize(ITimelineParticipant caster, SpellMastery mastery)
        {
            int spellPower = caster.SpellPower;
            string perFrag = Id == SpellId.DivineVengeance ? " x the square root of the target's frags (creatures slain x their tier)" : "";
            string text = $"{Description}\nDamage: <b>{GetFullDamage(caster, mastery)}</b>{perFrag}{DescribeElement()} ({Describe(mastery)})";
            if (Id == SpellId.Armageddon) text += $"\nRocks in the middle {CombatRules.RockFieldSize}x{CombatRules.RockFieldSize}: <b>+{CombatRules.GetRockDamage(mastery, spellPower, IsNeutral(caster))}</b> physical";
            return text + DescribeExtras(caster, mastery);
        }

        private string DescribeElement()
        {
            switch (Element)
            {
                case SpellElement.Fire: return " <color=#FF7733>Fire</color>";
                case SpellElement.Water: return " <color=#44CCFF>Ice</color>";
                case SpellElement.Air: return " <color=#FFE066>Lightning</color>";
                case SpellElement.Earth: return " <color=#C8A060>Earth</color>";
                case SpellElement.Holy: return " <color=#FFF0A8>Holy</color>";
                case SpellElement.Unholy: return " <color=#C080FF>Unholy</color>";
                default: return " magical";
            }
        }

        /// <summary>
        /// Effects besides the damage, one line each.
        /// </summary>
        public string DescribeExtras(ITimelineParticipant caster, SpellMastery mastery)
        {
            string text = GetPowerBonus(caster) > 0 ? $"\nMaster of {(Id == SpellId.WordOfLight ? "Wrath" : "Pain")}: <b>+{GetPowerBonus(caster)}</b> Spell Power" : "";
            if (Shape == SpellShape.Wall) text += $"\nBurns for <b>{CombatRules.FirewallTurns}</b> of the caster's turns";
            if (Id == SpellId.DeepFreeze) text += $"\nFrostbite: <b>+{CombatRules.GetFrostbite(mastery, caster.SpellPower)}%</b> physical damage until its next turn";
            switch (GetRider(caster))
            {
                case SpellRider.Burn: text += "\nMaster of Fire: <b>-50%</b> Defense"; break;
                case SpellRider.Freeze: text += "\nMaster of Ice: <b>-0.3</b> ATB"; break;
                case SpellRider.Stun: text += "\nMaster of Storms: loses all its ATB"; break;
            }
            return text;
        }

        // --- Casting ---

        public override void Apply(ITimelineParticipant caster, in SpellAim aim, SpellMastery mastery)
        {
            if (caster == null || !CanCastAt(caster, aim)) return;
            Vector2Int tile = IsAreaOfEffect ? aim.tile : aim.target.GridPosition;
            Cast(caster, FindHits(caster, aim.target, tile, aim.isTurned, mastery, Everybody), tile, aim.isTurned, mastery);
        }

        /// <summary>
        /// Deals the damage, which was measured before anybody got hurt: the spell strikes everyone at once, so an aura
        /// still protects its neighbours when its own stack dies.
        /// </summary>
        private void Cast(ITimelineParticipant caster, List<SpellHit> hits, Vector2Int tile, bool isTurned, SpellMastery mastery)
        {
            Debug.Log($"[Spell Cast] {caster.Name} casts {SpellName} at ({tile.x}, {tile.y}). SpellPower: {caster.SpellPower}, Mastery: {mastery}, Stacks: {hits.Count}");
            SpellBurstVfx.Play(this, tile, isTurned, hits);

            int spellPower = caster.SpellPower; // Measured before the caster gets hurt by its own spell
            int fullDamage = GetFullDamage(caster, mastery);
            SpellRider rider = GetRider(caster);
            int totalDamage = 0;
            int totalKills = 0;
            int victims = 0;
            int friendlyVictims = 0;
            CreatureStack lastVictim = null;

            for (int i = 0; i < hits.Count; i++)
            {
                SpellHit hit = hits[i];
                if (hit.isImmune) ShowText(hit.stack, "Immune!", new Color(0.75f, 0.85f, 1f));
                else if (hit.stack.ResistsSpell(this)) hit.damage = 0;
                hits[i] = hit;
            }

            for (int i = 0; i < hits.Count; i++)
            {
                SpellHit hit = hits[i];
                CreatureStack victim = hit.stack;
                if (hit.TotalDamage <= 0 || victim.IsDead) continue;

                bool isFriendly = victim.PlayerIndex == caster.PlayerIndex;
                int countBefore = victim.Count;
                victim.TakeDamage(hit.TotalDamage);
                ShowText(victim, $"-{hit.TotalDamage}\n<size=75%>{SpellName}{(isFriendly ? " (Ally)" : "")}</size>", SpellBurstVfx.GetColor(Element));

                victims++;
                lastVictim = victim;
                if (isFriendly) friendlyVictims++;
                totalDamage += hit.TotalDamage;
                int kills = Mathf.Max(0, countBefore - victim.Count);
                totalKills += kills;
                if (caster is CreatureStack killer) killer.CountFrags(victim, kills);
                if (hit.damage <= 0 || victim.IsDead) continue;

                if (Shape != SpellShape.Chain || i == 0) victim.SufferSpellRider(rider, CombatRules.GetSpellDuration(spellPower), caster.CasterLevel);
                if (Id == SpellId.DeepFreeze) victim.SufferFrostbite(CombatRules.GetFrostbite(mastery, spellPower), caster.CasterLevel);
            }

            if (Shape == SpellShape.Wall)
            {
                var turnManager = FindFirstObjectByType<TurnManager>();
                if (turnManager != null)
                {
                    turnManager.RaiseFirewall(tile, isTurned, fullDamage,
                        rider == SpellRider.Burn ? CombatRules.GetSpellDuration(spellPower) : 0, caster);
                }
            }
            LogCast(caster, victims, friendlyVictims, lastVictim, totalDamage, totalKills);
        }

        private void LogCast(ITimelineParticipant caster, int victims, int friendlyVictims, CreatureStack lastVictim, int damage, int kills)
        {
            string text = $"{UI.BattleUIManager.FormatParticipantTag(caster.Name, caster.PlayerIndex)} casts <color=#{ColorUtility.ToHtmlStringRGB(SpellBurstVfx.GetColor(Element))}>{SpellName}</color>";
            string slain = kills > 0 ? $" ({kills} slain)" : "";
            if (victims == 0) text += " and harms nobody";
            else if (victims == 1 && friendlyVictims == 0) text += $" on {UI.BattleUIManager.FormatParticipantTag(lastVictim.Name, lastVictim.PlayerIndex)} for <b>{damage}</b> dmg{slain}";
            else text += $" on {victims} {(victims == 1 ? "stack" : "stacks")}{(friendlyVictims > 0 ? $", {friendlyVictims} of them friendly," : "")} for <b>{damage}</b> dmg in total{slain}";
            UI.BattleUIManager.LogCombatEvent(text + ".");
        }

        private static void ShowText(CreatureStack stack, string text, Color color)
        {
            var uiManager = FindFirstObjectByType<UI.BattleUIManager>();
            if (uiManager != null) uiManager.SpawnDamageText(stack.transform.position + Vector3.up * 1.8f, text, color);
        }
    }
}
