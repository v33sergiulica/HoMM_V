using System;
using System.Collections.Generic;
using UnityEngine;
using HommClone.Creatures;

namespace HommClone.Spells
{
    /// <summary>
    /// Canonical runtime registry for all Spell ScriptableObjects.
    /// Loads from Resources/Spells so cold launches from Main Menu, Save loads,
    /// Shrines, Mage Guilds, and LAN sync always resolve spells reliably and
    /// deduplicate duplicate asset copies across Resources/Spells and GameData/Spells.
    /// </summary>
    public static class SpellCatalog
    {
        private static readonly List<Spell> _canonicalSpells = new List<Spell>();
        private static readonly Dictionary<string, Spell> _byKey = new Dictionary<string, Spell>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<SpellId, Spell> _massVersions = new Dictionary<SpellId, Spell>();
        private static readonly Dictionary<string, Sprite> _iconByKey = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        private static bool _loaded = false;

        /// <summary>
        /// Mastery of creature casters unless their spell or caster ability says otherwise.
        /// </summary>
        public const SpellMastery DefaultCreatureMastery = SpellMastery.Advanced;

        private static readonly int[] MageGuildSlotsPerLevel = { 5, 4, 3, 2, 1 };

        /// <summary>
        /// Normalizes a raw spell name or alias into a canonical lookup key.
        /// Example: "Ice Bolt", "IceBolt", "IceBoltSpell" -> "icebolt";
        /// "Slow", "Slow Spell", "SlowSpell" -> "slow".
        /// </summary>
        public static string NormalizeKey(string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName)) return "";

            char[] buffer = new char[rawName.Length];
            int len = 0;
            for (int i = 0; i < rawName.Length; i++)
            {
                char ch = rawName[i];
                if (char.IsLetterOrDigit(ch))
                {
                    buffer[len++] = char.ToLowerInvariant(ch);
                }
            }

            if (len == 0) return "";
            string compact = new string(buffer, 0, len);
            if (compact.Length > 5 && compact.EndsWith("spell", StringComparison.Ordinal))
            {
                compact = compact.Substring(0, compact.Length - 5);
            }
            return compact;
        }

        public static string NormalizeKey(Spell spell)
        {
            if (spell == null) return "";
            string key = NormalizeKey(spell.SpellName);
            if (string.IsNullOrEmpty(key))
            {
                key = NormalizeKey(spell.name);
            }
            return key;
        }

        public static bool SameSpell(Spell a, Spell b)
        {
            if (a == null || b == null) return false;
            if (ReferenceEquals(a, b)) return true;
            string ka = NormalizeKey(a);
            string kb = NormalizeKey(b);
            return !string.IsNullOrEmpty(ka) && string.Equals(ka, kb, StringComparison.OrdinalIgnoreCase);
        }

        public static void EnsureLoaded(bool forceRefresh = false)
        {
            if (_loaded && !forceRefresh && _canonicalSpells.Count > 0) return;

            _canonicalSpells.Clear();
            _byKey.Clear();
            _iconByKey.Clear();

            // 1. Primary source: Resources/Spells (works on cold launch in Editor & Builds)
            Spell[] resourceSpells = Resources.LoadAll<Spell>("Spells");
            RegisterSpellArray(resourceSpells, preferReplace: true);

            // 2. Fallback: any Spell asset anywhere in Resources
            if (_canonicalSpells.Count == 0)
            {
                Spell[] anyResourceSpells = Resources.LoadAll<Spell>("");
                RegisterSpellArray(anyResourceSpells, preferReplace: false);
            }

            // 3. Also scan already-loaded Spell instances (e.g. GameData/Spells referenced by scenes/prefabs)
            //    so any icon assigned on a duplicate copy is harvested without creating duplicate entries.
            Spell[] loadedSpells = Resources.FindObjectsOfTypeAll<Spell>();
            RegisterSpellArray(loadedSpells, preferReplace: false);

            // 4. Spells without an asset exist only in code
            foreach (SpellId id in Enum.GetValues(typeof(SpellId)))
            {
                if (id == SpellId.None) continue;
                LightSpellData light = CombatRules.GetLightSpell(id);
                if (!_byKey.ContainsKey(NormalizeKey(light != null ? light.name : CombatRules.GetDamageSpell(id).name)))
                {
                    RegisterSpellArray(new Spell[] { light != null ? LightSpell.Create(id) : DamageSpell.Create(id) }, preferReplace: false);
                }
                if (light == null || light.massPerk == "") continue;

                // Mass versions can be looked up by name, but nobody teaches them
                if (!_massVersions.TryGetValue(id, out Spell mass) || mass == null) _massVersions[id] = mass = LightSpell.Create(id, isMass: true);
                _byKey[NormalizeKey(mass)] = mass;
            }

            _canonicalSpells.Sort((a, b) =>
            {
                int lvlCmp = a.SpellLevel.CompareTo(b.SpellLevel);
                if (lvlCmp != 0) return lvlCmp;
                return string.Compare(a.SpellName, b.SpellName, StringComparison.OrdinalIgnoreCase);
            });

            _loaded = true;
        }

        private static void RegisterSpellArray(Spell[] spells, bool preferReplace)
        {
            if (spells == null) return;
            for (int i = 0; i < spells.Length; i++)
            {
                Spell s = spells[i];
                if (s == null || s.IsMass) continue;

                string key = NormalizeKey(s);
                if (string.IsNullOrEmpty(key)) continue;

                // Always harvest a non-null Sprite icon from any copy of this spell
                if (s.Icon != null && (!_iconByKey.ContainsKey(key) || _iconByKey[key] == null))
                {
                    _iconByKey[key] = s.Icon;
                }

                if (!_byKey.TryGetValue(key, out Spell existing) || existing == null)
                {
                    _byKey[key] = s;
                    _canonicalSpells.Add(s);
                }
                else if (preferReplace || (existing.Icon == null && s.Icon != null))
                {
                    int idx = _canonicalSpells.IndexOf(existing);
                    _byKey[key] = s;
                    if (idx >= 0) _canonicalSpells[idx] = s;
                    else _canonicalSpells.Add(s);
                }
            }
        }

        public static IReadOnlyList<Spell> GetAllSpells()
        {
            EnsureLoaded();
            return _canonicalSpells;
        }

        public static Spell Canonicalize(Spell spell)
        {
            if (spell == null) return null;
            EnsureLoaded();

            string key = NormalizeKey(spell);
            if (!string.IsNullOrEmpty(key))
            {
                if (spell.Icon != null && (!_iconByKey.ContainsKey(key) || _iconByKey[key] == null))
                {
                    _iconByKey[key] = spell.Icon;
                }

                if (_byKey.TryGetValue(key, out Spell canonical) && canonical != null)
                {
                    return canonical;
                }
            }

            return spell;
        }

        /// <summary>
        /// The version of a spell for many stacks that a perk grants, or null if it has none.
        /// </summary>
        public static Spell GetMassVersion(Spell spell)
        {
            EnsureLoaded();
            return spell != null && !spell.IsMass && _massVersions.TryGetValue(spell.Id, out Spell mass) ? mass : null;
        }

        public static Spell ResolveByName(string spellName)
        {
            if (string.IsNullOrWhiteSpace(spellName)) return null;
            EnsureLoaded();

            string key = NormalizeKey(spellName);
            if (!string.IsNullOrEmpty(key) && _byKey.TryGetValue(key, out Spell found) && found != null)
            {
                return found;
            }

            return null;
        }

        /// <summary>
        /// Strictly prioritizes any real assigned Sprite icon before returning null
        /// (letting UI fall back to procedural rune art only when no real sprite exists).
        /// </summary>
        public static Sprite ResolveSpellIcon(Spell spell)
        {
            if (spell == null) return null;

            // 1. Direct Inspector icon on this spell instance always wins
            if (spell.Icon != null) return spell.Icon;

            EnsureLoaded();
            string key = NormalizeKey(spell);
            if (string.IsNullOrEmpty(key)) return null;

            // 2. Harvested non-null icon from any sibling duplicate asset (e.g. GameData/Spells vs Resources/Spells)
            if (_iconByKey.TryGetValue(key, out Sprite cached) && cached != null)
            {
                return cached;
            }

            // Re-scan currently loaded Spell objects once in case a scene/prefab copy loaded later
            Spell[] loadedNow = Resources.FindObjectsOfTypeAll<Spell>();
            if (loadedNow != null)
            {
                for (int i = 0; i < loadedNow.Length; i++)
                {
                    Spell other = loadedNow[i];
                    if (other != null && other.Icon != null && string.Equals(NormalizeKey(other), key, StringComparison.OrdinalIgnoreCase))
                    {
                        _iconByKey[key] = other.Icon;
                        return other.Icon;
                    }
                }
            }

            // 3. Optional Resources/UI/Spells or Resources/Spells sprite override
            Sprite loadedSprite = TryLoadSpellResourceSprite(spell, key);
            if (loadedSprite != null)
            {
                _iconByKey[key] = loadedSprite;
                return loadedSprite;
            }

            return null;
        }

        private static Sprite TryLoadSpellResourceSprite(Spell spell, string key)
        {
            string cleanAssetName = spell != null ? spell.name : "";
            string cleanSpellName = spell != null ? (spell.SpellName ?? "").Replace(" ", "") : "";

            string[] candidates =
            {
                $"UI/Spells/{cleanSpellName}",
                $"UI/Spells/{cleanAssetName}",
                $"UI/Spells/{key}",
                $"Spells/{cleanSpellName}",
                $"Spells/{key}"
            };

            for (int i = 0; i < candidates.Length; i++)
            {
                string path = candidates[i];
                if (string.IsNullOrEmpty(path) || path.EndsWith("/", StringComparison.Ordinal)) continue;
                Sprite sp = Resources.Load<Sprite>(path);
                if (sp != null) return sp;
            }

            return null;
        }

        /// <summary>
        /// Maps legacy Spell assets that omit spellLevel in YAML to HoMM V spell tiers (1..5).
        /// </summary>
        public static int GetDefaultSpellLevel(Spell spell)
        {
            if (spell == null) return 1;

            if (spell is HasteSpell || spell is SlowSpell) return 1;

            string key = NormalizeKey(spell);
            if (key == "haste" || key == "slow") return 1;

            int mana = spell.ManaCost;
            if (mana <= 5) return 1;
            if (mana <= 8) return 2;
            if (mana <= 12) return 3;
            if (mana <= 17) return 4;
            return 5;
        }

        /// <summary>
        /// Returns deterministic Mage Guild spells for a Town up to guildLevel (1..5).
        /// Automatically picks up any future Level 1..5 Spell assets placed in Resources/Spells.
        /// </summary>
        public static List<Spell> GetMageGuildSpellsForTown(Faction faction, int guildLevel, int seed)
        {
            var result = new List<Spell>();
            int clampedLevel = Mathf.Clamp(guildLevel, 0, 5);
            if (clampedLevel <= 0) return result;

            EnsureLoaded();
            if (_canonicalSpells.Count == 0) return result;

            MagicSchool[] schoolPriority = GetFactionSchoolPriority(faction);
            var rng = new System.Random(seed);

            for (int level = 1; level <= clampedLevel; level++)
            {
                int slotBudget = MageGuildSlotsPerLevel[level - 1];
                var levelPool = new List<Spell>();
                for (int i = 0; i < _canonicalSpells.Count; i++)
                {
                    Spell s = _canonicalSpells[i];
                    if (s != null && s.SpellLevel == level)
                    {
                        levelPool.Add(s);
                    }
                }

                if (levelPool.Count == 0) continue;

                // Sort deterministically by faction school affinity, with seeded tie-breaking
                var scored = new List<(Spell spell, int schoolRank, int tie)>(levelPool.Count);
                for (int i = 0; i < levelPool.Count; i++)
                {
                    Spell s = levelPool[i];
                    int rank = Array.IndexOf(schoolPriority, s.School);
                    if (rank < 0) rank = schoolPriority.Length;
                    scored.Add((s, rank, rng.Next()));
                }

                scored.Sort((a, b) =>
                {
                    int rCmp = a.schoolRank.CompareTo(b.schoolRank);
                    if (rCmp != 0) return rCmp;
                    return a.tie.CompareTo(b.tie);
                });

                int take = Mathf.Min(slotBudget, scored.Count);
                for (int i = 0; i < take; i++)
                {
                    Spell chosen = scored[i].spell;
                    if (!ContainsSameSpell(result, chosen))
                    {
                        result.Add(chosen);
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Thematic fallback spells for caster creatures when CreatureData.InnateSpells is empty.
        /// </summary>
        public static List<CreatureSpellEntry> GetFallbackCreatureCasterSpells(CreatureData data)
        {
            var result = new List<CreatureSpellEntry>();
            if (data == null) return result;

            EnsureLoaded();
            if (_canonicalSpells.Count == 0) return result;

            Spell haste = ResolveByName("Haste");
            Spell slow = ResolveByName("Slow");
            Spell iceBolt = ResolveByName("Ice Bolt");
            Spell fireball = ResolveByName("FireBall");

            string cleanName = NormalizeKey(data.CreatureName);

            // Haven casters: Light Magic support (Inquisitor / Zealot / Seraph)
            if (cleanName == "inquisitor")
            {
                AddEntryIfValid(result, haste, SpellMastery.Advanced);
                return result;
            }
            if (cleanName == "zealot")
            {
                AddEntryIfValid(result, haste, SpellMastery.Advanced);
                AddEntryIfValid(result, iceBolt, SpellMastery.Basic);
                return result;
            }
            if (cleanName == "seraph")
            {
                AddEntryIfValid(result, haste, SpellMastery.Expert);
                return result;
            }

            // Necropolis casters: Dark Magic debuffs (Archlich / Lich Master)
            if (cleanName == "archlich")
            {
                AddEntryIfValid(result, slow, SpellMastery.Advanced);
                return result;
            }
            if (cleanName == "lichmaster")
            {
                AddEntryIfValid(result, slow, SpellMastery.Expert);
                AddEntryIfValid(result, iceBolt, SpellMastery.Basic);
                return result;
            }

            // Sylvan casters: Light / Nature Destructive (Sprite / Druid line)
            if (cleanName == "sprite")
            {
                AddEntryIfValid(result, haste, SpellMastery.Basic);
                return result;
            }
            if (cleanName == "druid")
            {
                AddEntryIfValid(result, iceBolt, SpellMastery.Basic);
                return result;
            }
            if (cleanName == "druidelder" || cleanName == "highdruid")
            {
                AddEntryIfValid(result, iceBolt, SpellMastery.Advanced);
                AddEntryIfValid(result, haste, SpellMastery.Basic);
                return result;
            }

            // Academy casters: Destructive scholars (Mage / Battle Mage / Archmage)
            if (cleanName == "mage" || cleanName == "battlemage")
            {
                AddEntryIfValid(result, iceBolt, SpellMastery.Basic);
                AddEntryIfValid(result, fireball, SpellMastery.Basic);
                return result;
            }
            if (cleanName == "archmage")
            {
                AddEntryIfValid(result, iceBolt, SpellMastery.Advanced);
                AddEntryIfValid(result, fireball, SpellMastery.Advanced);
                AddEntryIfValid(result, haste, SpellMastery.Basic);
                return result;
            }

            // Inferno casters: Fiery Destructive & Dark (Pit Fiend / Pit Lord)
            if (cleanName == "pitfiend")
            {
                AddEntryIfValid(result, fireball, SpellMastery.Basic);
                return result;
            }
            if (cleanName == "pitlord")
            {
                AddEntryIfValid(result, fireball, SpellMastery.Expert);
                AddEntryIfValid(result, slow, SpellMastery.Advanced);
                return result;
            }

            // Dungeon casters: Dark & Destructive (Shadow Witch line)
            if (cleanName == "shadowwitch")
            {
                AddEntryIfValid(result, slow, SpellMastery.Basic);
                return result;
            }
            if (cleanName == "shadowmatriarch" || cleanName == "shadowmistress")
            {
                AddEntryIfValid(result, slow, SpellMastery.Advanced);
                AddEntryIfValid(result, iceBolt, SpellMastery.Basic);
                return result;
            }

            // Fortress casters: Fire & Light (Rune Priest line)
            if (cleanName == "runepriest")
            {
                AddEntryIfValid(result, fireball, SpellMastery.Basic);
                return result;
            }
            if (cleanName == "runepatriarch" || cleanName == "runekeeper")
            {
                AddEntryIfValid(result, fireball, SpellMastery.Advanced);
                AddEntryIfValid(result, haste, SpellMastery.Basic);
                return result;
            }

            // Neutral casters (Water Elemental / Mummy)
            if (cleanName == "waterelemental")
            {
                AddEntryIfValid(result, iceBolt, SpellMastery.Advanced);
                return result;
            }
            if (cleanName == "mummy")
            {
                AddEntryIfValid(result, slow, SpellMastery.Advanced);
                AddEntryIfValid(result, iceBolt, SpellMastery.Basic);
                return result;
            }

            // Generic faction fallback for any other caster creature
            switch (data.FactionType)
            {
                case Faction.Haven:
                case Faction.Sylvan:
                    AddEntryIfValid(result, haste, DefaultCreatureMastery);
                    break;
                case Faction.Necropolis:
                case Faction.Dungeon:
                    AddEntryIfValid(result, slow, DefaultCreatureMastery);
                    break;
                case Faction.Inferno:
                case Faction.Fortress:
                    AddEntryIfValid(result, fireball, DefaultCreatureMastery);
                    break;
                default:
                    AddEntryIfValid(result, iceBolt, DefaultCreatureMastery);
                    break;
            }

            return result;
        }

        public static bool ContainsSameSpell(IReadOnlyList<Spell> list, Spell target)
        {
            if (list == null || target == null) return false;
            for (int i = 0; i < list.Count; i++)
            {
                if (SameSpell(list[i], target)) return true;
            }
            return false;
        }

        private static void AddEntryIfValid(List<CreatureSpellEntry> list, Spell spell, SpellMastery mastery)
        {
            if (spell == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                if (SameSpell(list[i].spell, spell)) return;
            }
            list.Add(new CreatureSpellEntry(spell, mastery));
        }

        private static MagicSchool[] GetFactionSchoolPriority(Faction faction)
        {
            switch (faction)
            {
                case Faction.Haven:
                case Faction.Sylvan:
                    return new[] { MagicSchool.Light, MagicSchool.Destructive, MagicSchool.Dark, MagicSchool.Summoning };
                case Faction.Necropolis:
                case Faction.Dungeon:
                    return new[] { MagicSchool.Dark, MagicSchool.Destructive, MagicSchool.Light, MagicSchool.Summoning };
                default:
                    return new[] { MagicSchool.Destructive, MagicSchool.Light, MagicSchool.Dark, MagicSchool.Summoning };
            }
        }
    }
}
