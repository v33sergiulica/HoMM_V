using UnityEngine;
using HommClone.Spells;

namespace HommClone.Creatures
{
    /// <summary>
    /// Numbers of one damaging spell. The arrays hold one value for each SpellMastery.
    /// </summary>
    public sealed class DamageSpellData
    {
        public readonly SpellId id;
        public readonly MagicSchool school;
        public readonly string name;
        public readonly int level;
        public readonly int manaCost;
        public readonly SpellElement element;
        public readonly SpellShape shape;
        public readonly SpellRider rider; // Only with the matching perk
        public readonly string description;
        public readonly int[] flatDamage;
        public readonly int[] damagePerPower;

        public DamageSpellData(SpellId id, string name, int level, int manaCost, SpellElement element, SpellShape shape, SpellRider rider,
            string description, int[] flatDamage, int[] damagePerPower, MagicSchool school = MagicSchool.Destructive)
        {
            this.id = id;
            this.school = school;
            this.name = name;
            this.level = level;
            this.manaCost = manaCost;
            this.element = element;
            this.shape = shape;
            this.rider = rider;
            this.description = description;
            this.flatDamage = flatDamage;
            this.damagePerPower = damagePerPower;
        }
    }

    /// <summary>
    /// Rules of the spells, shared by the real battle, the previews and the AI's simulation.
    /// </summary>
    public static partial class CombatRules
    {
        public const int ChainLightningHops = 3; // Stacks struck after the first
        public const int FirewallTurns = 3;      // Turns of its caster
        public const float FreezeAtbLoss = 30f;  // 0.3 of a full turn
        public const int RockFieldSize = 4;      // Side of the square in the middle that Armageddon's rocks hit

        private static readonly int[] EldritchBase = { 48, 56, 64, 72 };
        private static readonly int[] SpikesBase = { 24, 32, 40, 48 };
        private static readonly int[] IceBase = { 60, 72, 84, 96 };
        private static readonly int[] FirePower = { 11, 14, 17, 20 };
        private static readonly int[] WallPower = { 9, 11, 13, 15 };
        private static readonly int[] ChainPower = { 10, 15, 20, 25 };
        private static readonly int[] MeteorPower = { 9, 12, 15, 20 };
        private static readonly int[] ImplosionPower = { 12, 17, 20, 40 };
        private static readonly int[] ArmageddonPower = { 9, 12, 15, 30 };
        private static readonly int[] RockPower = { 5, 10, 15, 20 };
        private static readonly int[] FrostPower = { 10, 14, 15, 30 };
        private static readonly int[] VengeanceBase = { 7, 14, 21, 28 }; // As much as 7 more points of Spell Power
        private static readonly int[] VengeancePower = { 1, 2, 3, 4 };
        private static readonly int[] HolyBase = { 8, 12, 30, 144 };
        private static readonly int[] HolyPower = { 2, 3, 6, 12 };
        private static readonly int[] Eight = { 8, 8, 8, 8 };
        private static readonly int[] Twelve = { 12, 12, 12, 12 };

        /// <summary>
        /// Every damaging spell, at the index of its SpellId. The ids of all other spells follow after these.
        /// </summary>
        private static readonly DamageSpellData[] DamageSpells =
        {
            null,
            new DamageSpellData(SpellId.EldritchArrow, "Eldritch Arrow", 1, 4, SpellElement.None, SpellShape.Target, SpellRider.None,
                "Strikes an enemy with pure magical force.", EldritchBase, Eight),
            new DamageSpellData(SpellId.StoneSpikes, "Stone Spikes", 1, 5, SpellElement.Earth, SpellShape.Cross, SpellRider.None,
                "Spikes burst out of the ground in a cross of 5 tiles, under friend and foe.", SpikesBase, Eight),
            new DamageSpellData(SpellId.LightningBolt, "Lightning Bolt", 2, 5, SpellElement.Air, SpellShape.Target, SpellRider.Stun,
                "Strikes an enemy with lightning.", FirePower, FirePower),
            new DamageSpellData(SpellId.IceBolt, "Ice Bolt", 2, 6, SpellElement.Water, SpellShape.Target, SpellRider.Freeze,
                "Hurls a shard of ice at an enemy.", IceBase, Twelve),
            new DamageSpellData(SpellId.Fireball, "Fireball", 3, 10, SpellElement.Fire, SpellShape.Square3, SpellRider.Burn,
                "Explodes over 3x3 tiles and burns friend and foe.", FirePower, FirePower),
            new DamageSpellData(SpellId.CircleOfWinter, "Circle of Winter", 3, 9, SpellElement.Water, SpellShape.Ring, SpellRider.Freeze,
                "Freezes the 8 tiles around the chosen one, friend and foe. The middle stays unharmed.", IceBase, Twelve),
            new DamageSpellData(SpellId.Firewall, "Firewall", 3, 16, SpellElement.Fire, SpellShape.Wall, SpellRider.Burn,
                "A wall of fire over 3 tiles burns everyone it is cast on, who walks into it or who ends a turn in it.", WallPower, WallPower),
            new DamageSpellData(SpellId.ChainLightning, "Chain Lightning", 4, 16, SpellElement.Air, SpellShape.Chain, SpellRider.Stun,
                "Strikes an enemy and jumps to the 3 closest stacks, friend or foe, for half as much each time.", ChainPower, ChainPower),
            new DamageSpellData(SpellId.MeteorShower, "Meteor Shower", 4, 19, SpellElement.Earth, SpellShape.Square5, SpellRider.None,
                "Meteors rain on 5x5 tiles, on friend and foe.", MeteorPower, MeteorPower),
            new DamageSpellData(SpellId.Implosion, "Implosion", 5, 18, SpellElement.Earth, SpellShape.Target, SpellRider.None,
                "Crushes an enemy with tremendous force.", ImplosionPower, ImplosionPower),
            new DamageSpellData(SpellId.Armageddon, "Armageddon", 5, 20, SpellElement.Fire, SpellShape.Battlefield, SpellRider.Burn,
                "Burns every stack on the battlefield. Falling rocks also crush whoever stands in the middle.", ArmageddonPower, ArmageddonPower),
            new DamageSpellData(SpellId.DeepFreeze, "Deep Freeze", 5, 11, SpellElement.Water, SpellShape.Target, SpellRider.Freeze,
                "Freezes an enemy, which takes more physical damage until its next turn.", FrostPower, FrostPower),
            new DamageSpellData(SpellId.DivineVengeance, "Divine Vengeance", 5, 14, SpellElement.None, SpellShape.Target, SpellRider.None,
                "Punishes an enemy for everybody it has slain in this battle.", VengeanceBase, VengeancePower, MagicSchool.Light),
            new DamageSpellData(SpellId.WordOfLight, "Word of Light", 5, 15, SpellElement.Holy, SpellShape.Battlefield, SpellRider.None,
                "Burns all undead, demons and orcs on the battlefield, on both sides.", HolyBase, HolyPower, MagicSchool.Light),
            new DamageSpellData(SpellId.CurseOfTheNetherworld, "Curse of the Netherworld", 5, 15, SpellElement.Unholy, SpellShape.Battlefield, SpellRider.None,
                "Withers everybody on the battlefield except the undead and demons, on both sides.", HolyBase, HolyPower, MagicSchool.Dark)
        };

        /// <summary>
        /// Rules of a damaging spell, or null if this is another kind of spell.
        /// </summary>
        public static DamageSpellData GetDamageSpell(SpellId id)
        {
            if ((int)id < DamageSpells.Length) return DamageSpells[(int)id];
            int index = (int)id - (int)SpellId.FistOfWrath;
            return index >= 0 && index < SummoningDamageSpells.Length ? SummoningDamageSpells[index] : null;
        }

        // --- Casters ---

        /// <summary>
        /// Spell Power of a stack of creatures, which grows with the number of weeks it took to breed them.
        /// </summary>
        public static int GetCreatureSpellPower(int stackSize, int weeklyGrowth)
        {
            int factor = 10 * stackSize / Mathf.Max(1, weeklyGrowth);
            return Mathf.Max(1, Mathf.FloorToInt(21f * Mathf.Log10(10 + factor) - 22f));
        }

        /// <summary>
        /// Turns a buff or a curse lasts. A new cast replaces the old one, even if that shortens it.
        /// </summary>
        public static int GetSpellDuration(int spellPower) => Mathf.Max(1, spellPower);

        private static float RoundToTenth(float value) => Mathf.Floor(value * 10f + 0.501f) / 10f; // Tolerates float noise on exact halves

        // --- Damage ---

        /// <summary>
        /// Damage of a spell before the resistances of whoever it hits. Neutral creatures only reach 30% of it.
        /// </summary>
        public static int GetFullSpellDamage(SpellId id, SpellMastery mastery, int spellPower, bool isNeutralCaster)
        {
            DamageSpellData spell = GetDamageSpell(id);
            return WeakenNeutral(spell.flatDamage[(int)mastery] + spell.damagePerPower[(int)mastery] * Mathf.Max(0, spellPower), isNeutralCaster);
        }

        /// <summary>
        /// Physical damage of Armageddon's rocks, which no magical protection helps against.
        /// </summary>
        public static int GetRockDamage(SpellMastery mastery, int spellPower, bool isNeutralCaster)
        {
            return WeakenNeutral(RockPower[(int)mastery] * (1 + Mathf.Max(0, spellPower)), isNeutralCaster);
        }

        /// <summary>
        /// Neutral creatures only reach 30% of the damage of their spells.
        /// </summary>
        public static int WeakenNeutral(int damage, bool isNeutralCaster) => isNeutralCaster ? damage * 3 / 10 : damage;

        /// <summary>
        /// What is left of a Chain Lightning after a number of jumps.
        /// </summary>
        public static int GetChainDamage(int fullDamage, int jumps) => fullDamage >> jumps;

        /// <summary>
        /// Extra physical damage, in percent, that a stack takes after a Deep Freeze.
        /// </summary>
        public static int GetFrostbite(SpellMastery mastery, int spellPower)
        {
            return (Mathf.Max(0, spellPower) + 1) * (mastery == SpellMastery.None ? 1 : 3);
        }

        /// <summary>
        /// Physical damage to a stack that suffers from Frostbite.
        /// </summary>
        public static int AddFrostbite(int damage, int frostbite)
        {
            return frostbite == 0 ? damage : (int)((long)damage * (100 + frostbite) / 100);
        }

        /// <summary>
        /// Defense left while fire has softened the armour: half of it. `share` is 1 unless the AI is unsure whether it happens.
        /// </summary>
        public static int GetBurntDefense(int defense, float share)
        {
            return share <= 0f || defense <= 0 ? defense : defense - Mathf.RoundToInt(defense / 2 * share);
        }

        // --- Perks ---

        /// <summary>
        /// Perk that a hero needs for the extra effect of a spell.
        /// </summary>
        public static string GetRiderPerk(SpellRider rider)
        {
            switch (rider)
            {
                case SpellRider.Burn: return "master_of_fire";
                case SpellRider.Freeze: return "master_of_ice";
                case SpellRider.Stun: return "master_of_storms";
                default: return "";
            }
        }

        /// <summary>
        /// ATB a stack keeps after an extra effect that works on its turn: frozen stacks lose 0.3 of a turn, stunned ones all of it.
        /// </summary>
        public static float GetAtbAfterRider(float atb, SpellRider rider)
        {
            if (atb <= 0f || (rider != SpellRider.Freeze && rider != SpellRider.Stun)) return atb;
            return rider == SpellRider.Stun ? 0f : Mathf.Max(0f, atb - FreezeAtbLoss);
        }

        // --- Areas ---

        /// <summary>
        /// Whether a tile belongs to the area of a spell cast at `centre`. A wall runs along the
        /// starting rows of the armies, or from one army to the other if it `isTurned`.
        /// </summary>
        public static bool IsTileInSpellArea(SpellShape shape, bool isTurned, Vector2Int centre, Vector2Int tile)
        {
            int dx = Mathf.Abs(tile.x - centre.x);
            int dy = Mathf.Abs(tile.y - centre.y);
            switch (shape)
            {
                case SpellShape.Cross: return dx + dy <= 1;
                case SpellShape.Square3: return dx <= 1 && dy <= 1;
                case SpellShape.Ring: return dx <= 1 && dy <= 1 && dx + dy > 0;
                case SpellShape.Wall: return isTurned ? dx == 0 && dy <= 1 : dx <= 1 && dy == 0;
                case SpellShape.Square4: return tile.x >= centre.x - 1 && tile.x <= centre.x + 2 && tile.y >= centre.y - 1 && tile.y <= centre.y + 2;
                case SpellShape.Square5: return dx <= 2 && dy <= 2;
                case SpellShape.LargeTile: return tile.x >= centre.x && tile.x <= centre.x + 1 && tile.y >= centre.y && tile.y <= centre.y + 1;
                case SpellShape.Army:
                case SpellShape.Battlefield: return true;
                default: return dx + dy == 0;
            }
        }

        public static bool IsInSpellArea(SpellShape shape, bool isTurned, Vector2Int centre, Vector2Int origin, bool isLarge)
        {
            if (IsTileInSpellArea(shape, isTurned, centre, origin)) return true;
            return isLarge && (IsTileInSpellArea(shape, isTurned, centre, new Vector2Int(origin.x + 1, origin.y)) ||
                               IsTileInSpellArea(shape, isTurned, centre, new Vector2Int(origin.x, origin.y + 1)) ||
                               IsTileInSpellArea(shape, isTurned, centre, new Vector2Int(origin.x + 1, origin.y + 1)));
        }

        /// <summary>
        /// How far the area of a spell reaches from its centre.
        /// </summary>
        public static int GetSpellRadius(SpellShape shape)
        {
            switch (shape)
            {
                case SpellShape.Target:
                case SpellShape.Tile:
                case SpellShape.Chain: return 0;
                case SpellShape.Square4:
                case SpellShape.Square5: return 2;
                default: return 1;
            }
        }

        /// <summary>
        /// Whether a stack stands completely under Armageddon's rocks, in the middle of the battlefield.
        /// </summary>
        public static bool IsUnderRocks(int gridWidth, int gridHeight, Vector2Int origin, bool isLarge)
        {
            int left = (gridWidth - RockFieldSize) / 2;
            int bottom = (gridHeight - RockFieldSize) / 2;
            int span = isLarge ? 1 : 0;
            return origin.x >= left && origin.x + span < left + RockFieldSize && origin.y >= bottom && origin.y + span < bottom + RockFieldSize;
        }

        /// <summary>
        /// Chain Lightning: writes the indices of the stacks it strikes into `chain`, in order, and returns how many there
        /// are. It always jumps to the closest stack it has not struck yet; stacks that are not alive are passed over.
        /// </summary>
        /// <param name="chain">Needs room for the first target and every hop.</param>
        public static int FindLightningChain(AreaStack[] stacks, int count, int first, int[] chain)
        {
            for (int i = 0; i < count; i++) stacks[i].share = 0f;
            int length = 0;
            chain[length++] = first;
            stacks[first].share = 1f; // Marks whoever is already struck
            while (length <= ChainLightningHops)
            {
                int next = -1;
                for (int i = 0; i < count; i++)
                {
                    if (!stacks[i].isAlive || stacks[i].share > 0f) continue;
                    if (next < 0 || IsCloser(stacks[chain[length - 1]], stacks[i], stacks[next])) next = i;
                }
                if (next < 0) break;
                chain[length++] = next;
                stacks[next].share = 1f;
            }
            return length;
        }

        /// <summary>
        /// ATB ticks a Firewall burns: three turns of its caster.
        /// </summary>
        public static float GetFirewallTicks(float initiative) => FirewallTurns * 100f / Mathf.Max(1f, initiative);
    }
}
