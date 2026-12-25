using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using HommClone.World;

namespace HommClone.Creatures
{
    /// <summary>
    /// Builds cached low-poly stylized 3D silhouettes for faction creatures
    /// when CreatureData.Prefab is null. Never overwrites custom assigned prefabs/models.
    /// All generated geometry treats local +Z as forward, rests grounded at local Y = 0
    /// (or hovers cleanly above local Y = 0 for incorporeal/flying spirits), has zero colliders,
    /// casts shadows, and shares static meshes and URP Lit palette materials across instances.
    /// </summary>
    public static partial class ProceduralCreatureVisualBuilder
    {
        private static readonly Dictionary<string, Mesh> _meshCache = new Dictionary<string, Mesh>();
        private static readonly Dictionary<string, Material> _matCache = new Dictionary<string, Material>();

        // Shared URP Lit & Emissive Palette Keys
        private static Material MatHavenLinen => GetLit("Haven_Linen", new Color(0.84f, 0.80f, 0.72f), 0.14f, 0.0f);
        private static Material MatStraw => GetLit("Straw", new Color(0.86f, 0.70f, 0.34f), 0.10f, 0.0f);
        private static Material MatHavenBlue => GetLit("Haven_Blue", new Color(0.16f, 0.34f, 0.68f), 0.22f, 0.05f);
        private static Material MatHavenNavy => GetLit("Haven_Navy", new Color(0.11f, 0.19f, 0.38f), 0.24f, 0.08f);
        private static Material MatHavenCrimson => GetLit("Haven_Crimson", new Color(0.66f, 0.14f, 0.16f), 0.24f, 0.06f);
        private static Material MatHavenWhite => GetLit("Haven_White", new Color(0.93f, 0.92f, 0.88f), 0.20f, 0.02f);
        private static Material MatHavenLeather => GetLit("Haven_Leather", new Color(0.42f, 0.26f, 0.14f), 0.18f, 0.04f);
        private static Material MatHavenDarkLeather => GetLit("Haven_DarkLeather", new Color(0.26f, 0.17f, 0.11f), 0.16f, 0.04f);
        private static Material MatWood => GetLit("Shared_Wood", new Color(0.45f, 0.30f, 0.16f), 0.14f, 0.0f);
        private static Material MatSkin => GetLit("Shared_Skin", new Color(0.82f, 0.66f, 0.54f), 0.16f, 0.0f);
        private static Material MatSteel => GetLit("Shared_Steel", new Color(0.62f, 0.66f, 0.70f), 0.56f, 0.58f);
        private static Material MatSilver => GetLit("Shared_Silver", new Color(0.82f, 0.85f, 0.89f), 0.68f, 0.70f);
        private static Material MatBronze => GetLit("Shared_Bronze", new Color(0.64f, 0.46f, 0.26f), 0.54f, 0.60f);
        private static Material MatGold => GetLit("Shared_Gold", new Color(0.88f, 0.70f, 0.22f), 0.72f, 0.74f);
        private static Material MatTawnyFur => GetLit("Haven_TawnyFur", new Color(0.76f, 0.56f, 0.30f), 0.14f, 0.0f);
        private static Material MatEagleBrown => GetLit("Haven_EagleBrown", new Color(0.46f, 0.32f, 0.20f), 0.16f, 0.0f);
        private static Material MatHorseBrown => GetLit("Haven_HorseBrown", new Color(0.36f, 0.22f, 0.13f), 0.20f, 0.02f);
        private static Material MatHorseWhite => GetLit("Haven_HorseWhite", new Color(0.86f, 0.85f, 0.82f), 0.22f, 0.02f);
        private static Material MatHorseBlack => GetLit("Haven_HorseBlack", new Color(0.15f, 0.15f, 0.18f), 0.24f, 0.04f);
        private static Material MatRadiantGold => GetEmissive("Haven_RadiantGold", new Color(1.0f, 0.88f, 0.38f), new Color(1.0f, 0.78f, 0.20f) * 1.15f, 0.65f, 0.40f);
        private static Material MatFlameBlade => GetEmissive("Haven_FlameBlade", new Color(1.0f, 0.62f, 0.18f), new Color(1.0f, 0.48f, 0.10f) * 1.35f, 0.60f, 0.25f);

        private static Material MatBone => GetLit("Necro_Bone", new Color(0.83f, 0.79f, 0.69f), 0.22f, 0.02f);
        private static Material MatCharBone => GetLit("Necro_CharBone", new Color(0.42f, 0.44f, 0.42f), 0.24f, 0.08f);
        private static Material MatGhostBone => GetLit("Necro_GhostBone", new Color(0.68f, 0.80f, 0.88f), 0.32f, 0.05f);
        private static Material MatGraveCloth => GetLit("Necro_GraveCloth", new Color(0.16f, 0.17f, 0.20f), 0.12f, 0.02f);
        private static Material MatRaggedBrown => GetLit("Necro_RaggedBrown", new Color(0.30f, 0.24f, 0.19f), 0.10f, 0.0f);
        private static Material MatRustIron => GetLit("Necro_RustIron", new Color(0.38f, 0.34f, 0.32f), 0.34f, 0.42f);
        private static Material MatObsidian => GetLit("Necro_Obsidian", new Color(0.15f, 0.15f, 0.20f), 0.48f, 0.56f);
        private static Material MatZombieFlesh => GetLit("Necro_ZombieFlesh", new Color(0.48f, 0.54f, 0.42f), 0.16f, 0.0f);
        private static Material MatPlagueFlesh => GetLit("Necro_PlagueFlesh", new Color(0.44f, 0.58f, 0.32f), 0.20f, 0.0f);
        private static Material MatRotFlesh => GetLit("Necro_RotFlesh", new Color(0.34f, 0.40f, 0.26f), 0.18f, 0.0f);
        private static Material MatVampSkin => GetLit("Necro_VampSkin", new Color(0.76f, 0.74f, 0.78f), 0.20f, 0.0f);
        private static Material MatVampCrimson => GetLit("Necro_VampCrimson", new Color(0.56f, 0.09f, 0.13f), 0.30f, 0.12f);
        private static Material MatNecroViolet => GetLit("Necro_Violet", new Color(0.34f, 0.18f, 0.48f), 0.28f, 0.14f);
        private static Material MatDarkStone => GetLit("Necro_DarkStone", new Color(0.24f, 0.25f, 0.28f), 0.16f, 0.04f);
        private static Material MatWingDark => GetLit("Necro_WingDark", new Color(0.20f, 0.18f, 0.22f), 0.14f, 0.02f);
        private static Material MatNecroGreenGlow => GetEmissive("Necro_GreenGlow", new Color(0.22f, 0.92f, 0.46f), new Color(0.18f, 0.95f, 0.42f) * 1.25f, 0.55f, 0.05f);
        private static Material MatNecroPaleGreenGlow => GetEmissive("Necro_PaleGreenGlow", new Color(0.46f, 0.98f, 0.56f), new Color(0.32f, 1.00f, 0.48f) * 1.48f, 0.58f, 0.05f);
        private static Material MatNecroDarkGreenBone => GetLit("Necro_DarkGreenBone", new Color(0.27f, 0.44f, 0.25f), 0.24f, 0.08f);
        private static Material MatNecroDarkGreenFlesh => GetLit("Necro_DarkGreenFlesh", new Color(0.17f, 0.37f, 0.18f), 0.20f, 0.04f);
        private static Material MatNecroDarkGreenArmor => GetLit("Necro_DarkGreenArmor", new Color(0.11f, 0.25f, 0.16f), 0.42f, 0.48f);
        private static Material MatNecroDarkGreenCloth => GetLit("Necro_DarkGreenCloth", new Color(0.09f, 0.23f, 0.13f), 0.14f, 0.04f);
        private static Material MatSpectreDarkGreen => GetEmissive("Necro_SpectreDarkGreen", new Color(0.10f, 0.36f, 0.17f), new Color(0.08f, 0.44f, 0.16f) * 0.72f, 0.38f, 0.05f);
        private static Material MatNecroPurpleBone => GetLit("Necro_PurpleBone", new Color(0.56f, 0.48f, 0.68f), 0.26f, 0.06f);
        private static Material MatNecroPurpleFlesh => GetLit("Necro_PurpleFlesh", new Color(0.34f, 0.22f, 0.44f), 0.20f, 0.04f);
        private static Material MatNecroPurpleArmor => GetLit("Necro_PurpleArmor", new Color(0.32f, 0.15f, 0.50f), 0.44f, 0.46f);
        private static Material MatGhostCyan => GetEmissive("Necro_GhostCyan", new Color(0.56f, 0.88f, 0.94f), new Color(0.32f, 0.78f, 0.92f) * 0.85f, 0.42f, 0.02f);
        private static Material MatGhostTeal => GetEmissive("Necro_GhostTeal", new Color(0.18f, 0.46f, 0.48f), new Color(0.15f, 0.65f, 0.58f) * 0.75f, 0.38f, 0.05f);
        private static Material MatGhostViolet => GetEmissive("Necro_GhostViolet", new Color(0.58f, 0.44f, 0.92f), new Color(0.52f, 0.30f, 0.95f) * 0.95f, 0.44f, 0.04f);
        private static Material MatRedEyeGlow => GetEmissive("Necro_RedGlow", new Color(0.95f, 0.18f, 0.16f), new Color(1.0f, 0.16f, 0.12f) * 1.35f, 0.50f, 0.0f);

        /// <summary>
        /// Attempts to populate parent with a procedural low-poly silhouette for supported factions.
        /// Returns false for unsupported factions so caller can use its generic fallback.
        /// </summary>
        public static bool TryBuildVisual(CreatureData data, Transform parent, out float visualHeight)
        {
            if (!TryBuildParts(data, parent, out visualHeight)) return false;
            if (!data.Traits.IsObject()) AddDetails(parent);
            return true;
        }

        private static bool TryBuildParts(CreatureData data, Transform parent, out float visualHeight)
        {
            visualHeight = 1.15f;
            if (data == null || parent == null) return false;
            if (data.Traits.IsObject())
            {
                visualHeight = BuildConjuredObject(data, parent);
                return true;
            }

            int rank = ResolveUpgradeRank(data);
            int tier = Mathf.Clamp(data.Tier, 1, 7);

            switch (data.FactionType)
            {
                case Faction.Haven:
                    switch (tier)
                    {
                        case 1: visualHeight = BuildHavenTier1(parent, rank); return true;
                        case 2: visualHeight = BuildHavenTier2(parent, rank); return true;
                        case 3: visualHeight = BuildHavenTier3(parent, rank); return true;
                        case 4: visualHeight = BuildHavenTier4Griffin(parent, rank); return true;
                        case 5: visualHeight = BuildHavenTier5Priest(parent, rank); return true;
                        case 6: visualHeight = BuildHavenTier6Cavalier(parent, rank); return true;
                        case 7: visualHeight = BuildHavenTier7Angel(parent, rank); return true;
                    }
                    break;

                case Faction.Necropolis:
                    switch (tier)
                    {
                        case 1: visualHeight = BuildNecroTier1Skeleton(parent, rank); return true;
                        case 2: visualHeight = BuildNecroTier2Zombie(parent, rank); return true;
                        case 3: visualHeight = BuildNecroTier3Ghost(parent, rank); return true;
                        case 4: visualHeight = BuildNecroTier4Vampire(parent, rank); return true;
                        case 5: visualHeight = BuildNecroTier5Lich(parent, rank); return true;
                        case 6: visualHeight = BuildNecroTier6Wight(parent, rank); return true;
                        case 7: visualHeight = BuildNecroTier7Dragon(parent, rank); return true;
                    }
                    break;

                case Faction.Inferno:
                    visualHeight = BuildInfernoCreature(parent, tier, rank);
                    return true;

                case Faction.Sylvan:
                    visualHeight = BuildSylvanCreature(parent, tier, rank);
                    return true;

                case Faction.Dungeon:
                    visualHeight = BuildDungeonCreature(parent, tier, rank);
                    return true;

                case Faction.Academy:
                    visualHeight = BuildAcademyCreature(parent, tier, rank);
                    return true;

                case Faction.Fortress:
                    visualHeight = BuildFortressCreature(parent, tier, rank);
                    return true;

                case Faction.Neutrals:
                    return TryBuildNeutralCreature(data, parent, out visualHeight);
            }

            return false;
        }

        private static readonly HashSet<string> _upgradeRank1ExactNames = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase)
        {
            // Haven (Upgrade B / Variant A)
            "conscript", "marksman", "squire", "imperial griffin", "inquisitor", "paladin", "archangel",
            // Necropolis
            "skeleton archer", "plague zombie", "spectre", "vampire lord", "archlich", "wraith", "spectral dragon",
            // Inferno
            "familiar", "horned overseer", "cerberus", "succubus mistress", "nightmare", "pit lord", "arch devil",
            // Sylvan
            "sprite", "war dancer", "master hunter", "druid elder", "silver unicorn", "ancient treant", "emerald dragon",
            // Dungeon
            "assassin", "blood fury", "minotaur guard", "grim raider", "deep hydra", "shadow matriarch", "black dragon",
            // Academy
            "master gremlin", "obsidian gargoyle", "steel golem", "archmage", "djinn sultan", "rakshasa raja", "titan",
            // Fortress
            "shieldguard", "skirmisher", "blackbear rider", "berserker", "rune patriarch", "flame lord", "magma dragon"
        };

        private static readonly HashSet<string> _upgradeRank2ExactNames = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase)
        {
            // Haven (Upgrade C / Variant B)
            "brute", "crossbowman", "vindicator", "battle griffin", "zealot", "champion", "seraph",
            // Necropolis
            "skeleton warrior", "rot zombie", "poltergeist", "vampire prince", "lich master", "banshee", "ghost dragon",
            // Inferno
            "vermin", "horned grunt", "firehound", "succubus seducer", "hell stallion", "pit spawn", "arch demon",
            // Sylvan
            "dryad", "wind dancer", "arcane archer", "high druid", "pristine unicorn", "savage treant", "crystal dragon",
            // Dungeon
            "stalker", "blood sister", "minotaur taskmaster", "brisk raider", "foul hydra", "shadow mistress", "red dragon",
            // Academy
            "gremlin saboteur", "elemental gargoyle", "magnetic golem", "battle mage", "djinn vizier", "rakshasa kshatra", "storm titan",
            // Fortress
            "mountain guard", "harpooner", "whitebear rider", "battlerager", "rune keeper", "thunder thane", "lava dragon"
        };

        /// <summary>
        /// Reliably resolves a creature's upgrade rank across all factions:
        /// 0 = Base, 1 = Upgrade B (Variant A), 2 = Upgrade C (Variant B).
        /// </summary>
        public static int GetEffectiveUpgradeRank(CreatureData data)
        {
            if (data == null) return 0;

            if (data.UpgradeRank == 1 || data.UpgradeRank == 2)
            {
                return data.UpgradeRank;
            }

            if (data.BaseCreature != null)
            {
                if (data.BaseCreature.UpgradeVariantB == data) return 2;
                if (data.BaseCreature.UpgradeVariantA == data) return 1;
            }

            string displayName = NormalizeCreatureLookupName(data.CreatureName);
            string assetName = NormalizeCreatureLookupName(data.name);

            if (!string.IsNullOrEmpty(displayName))
            {
                if (_upgradeRank2ExactNames.Contains(displayName)) return 2;
                if (_upgradeRank1ExactNames.Contains(displayName)) return 1;
            }

            if (!string.IsNullOrEmpty(assetName))
            {
                if (_upgradeRank2ExactNames.Contains(assetName)) return 2;
                if (_upgradeRank1ExactNames.Contains(assetName)) return 1;
            }

            string combined = (displayName + " " + assetName).ToLowerInvariant().Trim();
            if (combined.Contains("upg b") || combined.Contains("variant b") || combined.Contains("++")) return 2;
            if (combined.Contains("upg a") || combined.Contains("variant a") || combined.Contains("upgraded")) return 1;

            if (data.BaseCreature != null)
            {
                return 1;
            }

            return 0;
        }

        private static string NormalizeCreatureLookupName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            return raw.Replace('_', ' ').Trim();
        }

        private static int ResolveUpgradeRank(CreatureData data)
        {
            return GetEffectiveUpgradeRank(data);
        }

        // =========================================================================
        // HAVEN SILHOUETTES (TIERS 1 - 7)
        // =========================================================================

        private static float BuildHavenTier1(Transform p, int rank)
        {
            // R0 Peasant (straw hat, patched vest, pitchfork), R1 Conscript (white/gold spear+buckler), R2 Brute (crimson/iron 2H maul)
            if (rank == 2) // Brute (Upgrade C): crimson war-tunic, dark-iron armor accents, heavy two-handed maul
            {
                AddHumanoidBase(p, 0.34f, 0.44f, 0.25f, 0.36f, MatObsidian, MatHavenCrimson, MatSkin, 0.08f);
                // Dark iron shoulder guards with crimson & gold trim + crimson waist sash
                AddPart(p, "ShoulderL", GetLowSphere(), new Vector3(-0.24f, 0.74f, 0.01f), Vector3.zero, new Vector3(0.19f, 0.16f, 0.19f), MatObsidian);
                AddPart(p, "ShoulderR", GetLowSphere(), new Vector3(0.24f, 0.74f, 0.01f), Vector3.zero, new Vector3(0.19f, 0.16f, 0.19f), MatObsidian);
                AddPart(p, "ShoulderTrimL", GetBox(), new Vector3(-0.24f, 0.78f, 0.03f), new Vector3(0f, 0f, 18f), new Vector3(0.16f, 0.045f, 0.16f), MatHavenCrimson);
                AddPart(p, "ShoulderTrimR", GetBox(), new Vector3(0.24f, 0.78f, 0.03f), new Vector3(0f, 0f, -18f), new Vector3(0.16f, 0.045f, 0.16f), MatHavenCrimson);
                AddPart(p, "ChestHarness", GetBox(), new Vector3(0f, 0.64f, 0.03f), Vector3.zero, new Vector3(0.38f, 0.10f, 0.25f), MatObsidian);
                AddPart(p, "Belt", GetBox(), new Vector3(0f, 0.43f, 0.01f), Vector3.zero, new Vector3(0.38f, 0.09f, 0.26f), MatGold);
                AddPart(p, "BeltSash", GetBox(), new Vector3(0f, 0.32f, 0.06f), Vector3.zero, new Vector3(0.22f, 0.20f, 0.18f), MatHavenCrimson);
                AddPart(p, "BrowBand", GetCyl6(), new Vector3(0f, 0.99f, 0f), Vector3.zero, new Vector3(0.24f, 0.06f, 0.24f), MatHavenCrimson);
                // Heavy 2-handed maul angled forward +Z (crimson grip + dark iron & gold head)
                AddPart(p, "MaulShaft", GetCyl6(), new Vector3(0.14f, 0.66f, 0.24f), new Vector3(52f, -18f, 12f), new Vector3(0.055f, 0.76f, 0.055f), MatObsidian);
                AddPart(p, "MaulGrip", GetCyl6(), new Vector3(0.18f, 0.56f, 0.16f), new Vector3(52f, -18f, 12f), new Vector3(0.068f, 0.22f, 0.068f), MatHavenCrimson);
                AddPart(p, "MaulHead", GetCyl6(), new Vector3(0.04f, 0.92f, 0.48f), new Vector3(52f, -18f, 102f), new Vector3(0.20f, 0.28f, 0.20f), MatSteel);
                AddPart(p, "MaulBand", GetCyl6(), new Vector3(0.04f, 0.92f, 0.48f), new Vector3(52f, -18f, 102f), new Vector3(0.215f, 0.08f, 0.215f), MatGold);
                AddPart(p, "MaulSpike", GetCone6(), new Vector3(0.02f, 0.96f, 0.54f), new Vector3(70f, -18f, 0f), new Vector3(0.10f, 0.14f, 0.10f), MatSteel);
                return 1.15f;
            }
            if (rank == 1) // Conscript (Upgrade B): bright ivory/white tabard, polished gold hardware, white/gold buckler + gilded spear
            {
                AddHumanoidBase(p, 0.30f, 0.42f, 0.22f, 0.30f, MatSteel, MatHavenWhite, MatSkin, 0.02f);
                AddPart(p, "WhiteTabard", GetBox(), new Vector3(0f, 0.40f, 0.02f), Vector3.zero, new Vector3(0.32f, 0.26f, 0.24f), MatHavenWhite);
                AddPart(p, "GoldBelt", GetBox(), new Vector3(0f, 0.44f, 0.03f), Vector3.zero, new Vector3(0.33f, 0.08f, 0.25f), MatGold);
                AddPart(p, "ChestCrest", GetBox(), new Vector3(0f, 0.64f, 0.04f), Vector3.zero, new Vector3(0.12f, 0.24f, 0.22f), MatGold);
                AddPart(p, "ShoulderL", GetLowSphere(), new Vector3(-0.21f, 0.74f, 0.01f), Vector3.zero, new Vector3(0.15f, 0.13f, 0.16f), MatGold);
                AddPart(p, "ShoulderR", GetLowSphere(), new Vector3(0.21f, 0.74f, 0.01f), Vector3.zero, new Vector3(0.15f, 0.13f, 0.16f), MatGold);
                // Polished silver kettle helm with gold crown band
                AddPart(p, "HelmDome", GetLowSphere(), new Vector3(0f, 0.98f, 0f), Vector3.zero, new Vector3(0.24f, 0.18f, 0.24f), MatSilver);
                AddPart(p, "HelmBand", GetCyl8(), new Vector3(0f, 0.96f, 0f), Vector3.zero, new Vector3(0.255f, 0.045f, 0.255f), MatGold);
                AddPart(p, "HelmBrim", GetCyl8(), new Vector3(0f, 0.94f, 0f), Vector3.zero, new Vector3(0.34f, 0.03f, 0.34f), MatSilver);
                // White & gold round buckler (-X)
                AddPart(p, "BucklerRim", GetCyl8(), new Vector3(-0.235f, 0.58f, 0.135f), new Vector3(0f, -20f, 90f), new Vector3(0.33f, 0.045f, 0.33f), MatGold);
                AddPart(p, "Buckler", GetCyl8(), new Vector3(-0.245f, 0.58f, 0.145f), new Vector3(0f, -20f, 90f), new Vector3(0.28f, 0.052f, 0.28f), MatHavenWhite);
                AddPart(p, "BucklerBoss", GetLowSphere(), new Vector3(-0.275f, 0.58f, 0.155f), Vector3.zero, new Vector3(0.11f, 0.11f, 0.11f), MatGold);
                // Forward-tilted gilded spear (+X/+Z)
                AddPart(p, "SpearShaft", GetCyl6(), new Vector3(0.24f, 0.72f, 0.16f), new Vector3(26f, 0f, -4f), new Vector3(0.042f, 1.05f, 0.042f), MatWood);
                AddPart(p, "SpearCollar", GetCyl6(), new Vector3(0.265f, 1.06f, 0.33f), new Vector3(26f, 0f, -4f), new Vector3(0.075f, 0.09f, 0.075f), MatGold);
                AddPart(p, "SpearTip", GetCone6(), new Vector3(0.27f, 1.18f, 0.39f), new Vector3(26f, 0f, -4f), new Vector3(0.095f, 0.25f, 0.095f), MatSilver);
                return 1.24f;
            }
            // Peasant: linen shirt, leather vest and apron, wide straw hat, three-pronged pitchfork
            AddHumanoidBase(p, 0.28f, 0.40f, 0.20f, 0.27f, MatHavenLeather, MatHavenLinen, MatSkin, 0.0f);
            AddPart(p, "VestL", GetBox(), new Vector3(-0.10f, 0.62f, 0.01f), Vector3.zero, new Vector3(0.10f, 0.26f, 0.23f), MatHavenLeather);
            AddPart(p, "VestR", GetBox(), new Vector3(0.10f, 0.62f, 0.01f), Vector3.zero, new Vector3(0.10f, 0.26f, 0.23f), MatHavenLeather);
            AddPart(p, "Apron", GetBox(), new Vector3(0f, 0.36f, 0.09f), Vector3.zero, new Vector3(0.20f, 0.20f, 0.05f), MatHavenLinen);
            AddPart(p, "RopeBelt", GetBox(), new Vector3(0f, 0.46f, 0.01f), Vector3.zero, new Vector3(0.30f, 0.05f, 0.23f), RopeMaterial);
            AddPart(p, "NeckScarf", GetCyl8(), new Vector3(0f, 0.79f, 0.01f), Vector3.zero, new Vector3(0.20f, 0.07f, 0.19f), MatHavenCrimson);
            AddPart(p, "HatBrim", GetCyl8(), new Vector3(0f, 0.95f, 0f), new Vector3(-4f, 0f, 0f), new Vector3(0.44f, 0.03f, 0.44f), MatStraw);
            AddPart(p, "HatBand", GetCyl8(), new Vector3(0f, 0.98f, 0f), new Vector3(-4f, 0f, 0f), new Vector3(0.245f, 0.05f, 0.245f), MatHavenCrimson);
            AddPart(p, "HatCrown", GetFrustum6(), new Vector3(0f, 0.97f, 0f), new Vector3(-4f, 0f, 0f), new Vector3(0.23f, 0.15f, 0.23f), MatStraw);
            // Forward-tilted pitchfork (+X/+Z), held as the Conscript holds the spear
            var tilt = new Vector3(26f, 0f, -4f);
            Vector3 shaft = Quaternion.Euler(tilt) * Vector3.up;
            Vector3 fork = new Vector3(0.24f, 0.70f, 0.16f) + shaft * 0.48f;
            AddPart(p, "ForkShaft", GetCyl6(), new Vector3(0.24f, 0.70f, 0.16f), tilt, new Vector3(0.042f, 0.96f, 0.042f), MatWood);
            AddPart(p, "ForkHead", GetBox(), fork, tilt, new Vector3(0.20f, 0.04f, 0.04f), MatRustIron);
            for (int side = -1; side <= 1; side++)
            {
                AddPart(p, $"ForkProng{side + 1}", GetCone6(), fork + Quaternion.Euler(tilt) * Vector3.right * (0.085f * side), tilt, new Vector3(0.036f, 0.24f, 0.036f), MatSteel);
            }
            return 1.16f;
        }

        private static float BuildHavenTier2(Transform p, int rank)
        {
            // R0 Archer (blue hood + longbow), R1 Marksman (white/gold surcoat + gilded bow), R2 Crossbowman (crimson/steel brigandine + wide arbalest)
            Material legMat = (rank == 0) ? MatHavenDarkLeather : (rank == 1 ? MatHavenLinen : MatObsidian);
            Material tunic = (rank == 0) ? MatHavenBlue : (rank == 1 ? MatHavenWhite : MatHavenCrimson);
            Material trim = (rank == 0) ? MatHavenLinen : (rank == 1 ? MatGold : MatSteel);

            AddHumanoidBase(p, 0.30f, 0.44f, 0.20f, 0.29f, legMat, tunic, MatSkin, 0.0f);
            AddPart(p, "ChestTrim", GetBox(), new Vector3(0f, 0.60f, 0.02f), Vector3.zero, new Vector3(0.28f, 0.26f, 0.22f), trim);

            // Quiver on back (-Z)
            Material quiverMat = (rank == 0) ? MatHavenLeather : (rank == 1 ? MatHavenWhite : MatHavenCrimson);
            AddPart(p, "Quiver", GetCyl6(), new Vector3(-0.08f, 0.64f, -0.16f), new Vector3(-16f, 0f, 18f), new Vector3(0.11f, 0.36f, 0.11f), quiverMat);
            AddPart(p, "ArrowFletch", GetCone6(), new Vector3(-0.14f, 0.80f, -0.21f), new Vector3(-16f, 0f, 18f), new Vector3(0.12f, 0.10f, 0.12f), (rank == 2) ? MatGold : MatHavenWhite);

            if (rank == 0) // Archer: cloth hood + tall curved longbow (+Z)
            {
                AddPart(p, "Hood", GetCone6(), new Vector3(0f, 0.90f, -0.04f), new Vector3(-18f, 0f, 0f), new Vector3(0.28f, 0.24f, 0.30f), MatHavenBlue);
                AddBowAssembly(p, 0.0f, 0.66f, 0.28f, 0.56f, MatWood, MatSteel);
                return 1.16f;
            }
            if (rank == 1) // Marksman (Upgrade B): bright white/gold surcoat, gilded cap & shoulder guards, heavy gold-trimmed bow
            {
                AddPart(p, "WhiteTabard", GetBox(), new Vector3(0f, 0.42f, 0.02f), Vector3.zero, new Vector3(0.28f, 0.24f, 0.22f), MatHavenWhite);
                AddPart(p, "GoldBelt", GetBox(), new Vector3(0f, 0.46f, 0.03f), Vector3.zero, new Vector3(0.31f, 0.075f, 0.23f), MatGold);
                AddPart(p, "ShoulderL", GetLowSphere(), new Vector3(-0.20f, 0.74f, 0.01f), Vector3.zero, new Vector3(0.14f, 0.12f, 0.15f), MatGold);
                AddPart(p, "ShoulderR", GetLowSphere(), new Vector3(0.20f, 0.74f, 0.01f), Vector3.zero, new Vector3(0.14f, 0.12f, 0.15f), MatGold);
                AddPart(p, "Cap", GetFrustum6(), new Vector3(0f, 0.94f, 0f), new Vector3(-6f, 0f, 0f), new Vector3(0.27f, 0.14f, 0.30f), MatHavenWhite);
                AddPart(p, "CapBand", GetCyl8(), new Vector3(0f, 0.95f, 0f), Vector3.zero, new Vector3(0.275f, 0.04f, 0.28f), MatGold);
                AddPart(p, "FeatherPlume", GetWedge(), new Vector3(0.08f, 1.08f, -0.06f), new Vector3(-32f, 15f, -18f), new Vector3(0.055f, 0.26f, 0.11f), MatGold);
                AddPart(p, "QuiverBand", GetCyl6(), new Vector3(-0.10f, 0.72f, -0.18f), new Vector3(-16f, 0f, 18f), new Vector3(0.12f, 0.06f, 0.12f), MatGold);
                AddBowAssembly(p, 0.0f, 0.66f, 0.30f, 0.68f, MatHavenWhite, MatGold);
                return 1.24f;
            }
            // R2 Crossbowman (Upgrade C): crimson tabard & cloak, plumed steel helm, crimson/gold arbalest (+Z)
            AddPart(p, "CrimsonTabard", GetBox(), new Vector3(0f, 0.40f, 0.03f), Vector3.zero, new Vector3(0.27f, 0.24f, 0.22f), MatHavenCrimson);
            AddPart(p, "CrimsonCloak", GetWedge(), new Vector3(0f, 0.56f, -0.14f), new Vector3(-14f, 0f, 0f), new Vector3(0.34f, 0.46f, 0.10f), MatHavenCrimson);
            AddPart(p, "GoldBelt", GetBox(), new Vector3(0f, 0.45f, 0.03f), Vector3.zero, new Vector3(0.31f, 0.07f, 0.23f), MatGold);
            AddPart(p, "Helm", GetLowSphere(), new Vector3(0f, 0.98f, 0f), Vector3.zero, new Vector3(0.25f, 0.22f, 0.27f), MatSteel);
            AddPart(p, "HelmBand", GetCyl8(), new Vector3(0f, 0.98f, 0f), Vector3.zero, new Vector3(0.26f, 0.045f, 0.275f), MatGold);
            AddPart(p, "HelmPlume", GetWedge(), new Vector3(0f, 1.14f, -0.04f), new Vector3(-20f, 0f, 0f), new Vector3(0.07f, 0.22f, 0.22f), MatHavenCrimson);
            AddPart(p, "ShoulderL", GetBox(), new Vector3(-0.21f, 0.72f, 0f), new Vector3(0f, 0f, 18f), new Vector3(0.15f, 0.12f, 0.18f), MatSteel);
            AddPart(p, "ShoulderR", GetBox(), new Vector3(0.21f, 0.72f, 0f), new Vector3(0f, 0f, -18f), new Vector3(0.15f, 0.12f, 0.18f), MatSteel);
            AddPart(p, "QuiverBand", GetCyl6(), new Vector3(-0.10f, 0.72f, -0.18f), new Vector3(-16f, 0f, 18f), new Vector3(0.12f, 0.06f, 0.12f), MatGold);
            // Crossbow stock + wide steel prod + crimson stock inlay + gold bolt
            AddPart(p, "XbowStock", GetBox(), new Vector3(0.02f, 0.64f, 0.24f), Vector3.zero, new Vector3(0.085f, 0.095f, 0.44f), MatHavenCrimson);
            AddPart(p, "XbowTrim", GetBox(), new Vector3(0.02f, 0.65f, 0.34f), Vector3.zero, new Vector3(0.095f, 0.06f, 0.12f), MatGold);
            AddPart(p, "XbowProdL", GetBox(), new Vector3(-0.14f, 0.66f, 0.36f), new Vector3(0f, 24f, 0f), new Vector3(0.32f, 0.05f, 0.06f), MatSteel);
            AddPart(p, "XbowProdR", GetBox(), new Vector3(0.18f, 0.66f, 0.36f), new Vector3(0f, -24f, 0f), new Vector3(0.32f, 0.05f, 0.06f), MatSteel);
            AddPart(p, "XbowBolt", GetCyl6(), new Vector3(0.02f, 0.70f, 0.36f), new Vector3(90f, 0f, 0f), new Vector3(0.032f, 0.36f, 0.032f), MatGold);
            return 1.20f;
        }

        private static float BuildHavenTier3(Transform p, int rank)
        {
            // R0 Footman (heater shield + sword + kettle helm), R1 Squire (tower shield + plumed helm), R2 Vindicator (horned visor + crimson/iron heater shield + greatsword)
            Material armorMat = (rank == 0) ? MatSteel : (rank == 1 ? MatSilver : MatHavenCrimson);
            Material accentMat = (rank == 0) ? MatHavenBlue : (rank == 1 ? MatGold : MatGold);

            AddHumanoidBase(p, 0.34f, 0.46f, 0.24f, 0.34f, MatSteel, armorMat, MatSteel, 0.0f);
            AddPart(p, "Tabard", GetBox(), new Vector3(0f, 0.44f, 0.03f), Vector3.zero, new Vector3(0.24f, 0.36f, 0.22f), accentMat);
            AddPart(p, "PauldronL", GetLowSphere(), new Vector3(-0.24f, 0.78f, 0f), Vector3.zero, new Vector3(0.19f, 0.16f, 0.20f), armorMat);
            AddPart(p, "PauldronR", GetLowSphere(), new Vector3(0.24f, 0.78f, 0f), Vector3.zero, new Vector3(0.19f, 0.16f, 0.20f), armorMat);

            if (rank == 2) // Vindicator (Upgrade C): horned visored great helm + medieval heater/kite shield (-X) + crimson warblade (+X)
            {
                AddPart(p, "GreatHelm", GetCyl8(), new Vector3(0f, 1.02f, 0f), Vector3.zero, new Vector3(0.24f, 0.26f, 0.24f), MatSteel);
                AddPart(p, "VisorCross", GetBox(), new Vector3(0f, 1.02f, 0.12f), Vector3.zero, new Vector3(0.16f, 0.06f, 0.04f), MatGold);
                AddPart(p, "HornL", GetCone6(), new Vector3(-0.14f, 1.10f, 0.02f), new Vector3(12f, 0f, 34f), new Vector3(0.08f, 0.22f, 0.08f), MatGold);
                AddPart(p, "HornR", GetCone6(), new Vector3(0.14f, 1.10f, 0.02f), new Vector3(12f, 0f, -34f), new Vector3(0.08f, 0.22f, 0.08f), MatGold);
                // Distinct medieval heater/kite shield on off-hand (-X): dark iron frame + crimson heraldic face + gold boss & cross trim
                AddPart(p, "VindicatorShieldFrame", GetShieldHeater(), new Vector3(-0.27f, 0.56f, 0.13f), new Vector3(0f, -22f, 0f), new Vector3(0.36f, 0.68f, 0.075f), MatObsidian);
                AddPart(p, "VindicatorShieldFace", GetShieldHeater(), new Vector3(-0.285f, 0.56f, 0.15f), new Vector3(0f, -22f, 0f), new Vector3(0.30f, 0.60f, 0.055f), MatHavenCrimson);
                AddPart(p, "VindicatorShieldCrossV", GetBox(), new Vector3(-0.305f, 0.57f, 0.175f), new Vector3(0f, -22f, 0f), new Vector3(0.055f, 0.42f, 0.03f), MatGold);
                AddPart(p, "VindicatorShieldCrossH", GetBox(), new Vector3(-0.305f, 0.63f, 0.175f), new Vector3(0f, -22f, 0f), new Vector3(0.21f, 0.055f, 0.03f), MatGold);
                AddPart(p, "VindicatorShieldBoss", GetLowSphere(), new Vector3(-0.312f, 0.63f, 0.185f), Vector3.zero, new Vector3(0.11f, 0.11f, 0.08f), MatGold);
                // Heavy sword held cleanly on right hand (+X/+Z)
                AddSwordAssembly(p, new Vector3(0.26f, 0.64f, 0.19f), new Vector3(40f, -6f, -6f), 0.72f, 0.085f, MatSilver, MatGold);
                return 1.34f;
            }

            if (rank == 1) // Squire: plumed helm + tall tower shield (-X) + broadsword (+X)
            {
                AddPart(p, "Helm", GetCyl8(), new Vector3(0f, 1.02f, 0f), Vector3.zero, new Vector3(0.24f, 0.24f, 0.24f), MatSilver);
                AddPart(p, "Plume", GetWedge(), new Vector3(0f, 1.20f, -0.04f), new Vector3(-16f, 0f, 0f), new Vector3(0.08f, 0.24f, 0.22f), MatHavenBlue);
                // Tall tower shield
                AddPart(p, "TowerShield", GetShieldHeater(), new Vector3(-0.27f, 0.56f, 0.14f), new Vector3(0f, -22f, 0f), new Vector3(0.32f, 0.76f, 0.08f), MatHavenBlue);
                AddPart(p, "ShieldCrossV", GetBox(), new Vector3(-0.30f, 0.58f, 0.17f), new Vector3(0f, -22f, 0f), new Vector3(0.06f, 0.44f, 0.03f), MatGold);
                AddPart(p, "ShieldCrossH", GetBox(), new Vector3(-0.30f, 0.64f, 0.17f), new Vector3(0f, -22f, 0f), new Vector3(0.22f, 0.06f, 0.03f), MatGold);
                AddSwordAssembly(p, new Vector3(0.26f, 0.64f, 0.18f), new Vector3(44f, 0f, -6f), 0.56f, 0.075f, MatSilver, MatGold);
                return 1.32f;
            }

            // R0 Footman: kettle helm + heater shield (-X) + sword (+X)
            AddPart(p, "KettleHelm", GetLowSphere(), new Vector3(0f, 1.02f, 0f), Vector3.zero, new Vector3(0.25f, 0.20f, 0.25f), MatSteel);
            AddPart(p, "KettleBrim", GetCyl8(), new Vector3(0f, 0.96f, 0f), Vector3.zero, new Vector3(0.34f, 0.035f, 0.34f), MatSteel);
            AddPart(p, "HeaterShield", GetShieldHeater(), new Vector3(-0.26f, 0.58f, 0.14f), new Vector3(0f, -24f, 0f), new Vector3(0.30f, 0.54f, 0.07f), MatSteel);
            AddPart(p, "ShieldEmblem", GetBox(), new Vector3(-0.29f, 0.60f, 0.16f), new Vector3(0f, -24f, 0f), new Vector3(0.14f, 0.22f, 0.03f), MatHavenBlue);
            AddSwordAssembly(p, new Vector3(0.26f, 0.62f, 0.16f), new Vector3(46f, 0f, -6f), 0.52f, 0.07f, MatSteel, MatGold);
            return 1.20f;
        }

        private static float BuildHavenTier4Griffin(Transform p, int rank)
        {
            // 2x2 Large Flyer: Lion hindquarters, eagle chest/beak (+Z), spread layered wings, upgrades add barding & crest
            Material lionMat = (rank == 1) ? MatHavenWhite : (rank == 2 ? MatObsidian : MatTawnyFur);
            Material eagleMat = (rank == 0) ? MatEagleBrown : (rank == 1 ? MatHavenWhite : MatSteel);
            Material wingMat = (rank == 0) ? MatHavenWhite : (rank == 1 ? MatHavenBlue : MatHavenCrimson);
            Material wingTipMat = (rank == 1) ? MatGold : (rank == 2 ? MatGold : MatHavenWhite);
            Material tailTuftMat = (rank == 2) ? MatHavenCrimson : MatEagleBrown;

            float hoverY = 0.08f; // Slight lift for athletic flyer stance

            // Hindquarters & lion body (-Z)
            AddPart(p, "HindBody", GetLowSphere(), new Vector3(0f, 0.58f + hoverY, -0.26f), Vector3.zero, new Vector3(0.54f, 0.44f, 0.68f), lionMat);
            // Hind legs
            AddPart(p, "HindLegL", GetCyl6(), new Vector3(-0.22f, 0.28f + hoverY * 0.5f, -0.36f), new Vector3(-14f, 0f, 0f), new Vector3(0.15f, 0.52f, 0.16f), lionMat);
            AddPart(p, "HindLegR", GetCyl6(), new Vector3(0.22f, 0.28f + hoverY * 0.5f, -0.36f), new Vector3(-14f, 0f, 0f), new Vector3(0.15f, 0.52f, 0.16f), lionMat);
            // Lion tail (-Z)
            AddPart(p, "Tail", GetCyl6(), new Vector3(0f, 0.64f + hoverY, -0.64f), new Vector3(-55f, 0f, 0f), new Vector3(0.06f, 0.44f, 0.06f), lionMat);
            AddPart(p, "TailTuft", GetOcta(), new Vector3(0f, 0.78f + hoverY, -0.80f), Vector3.zero, new Vector3(0.12f, 0.14f, 0.14f), tailTuftMat);

            // Feathered eagle chest & forelegs (+Z)
            AddPart(p, "Chest", GetLowSphere(), new Vector3(0f, 0.72f + hoverY, 0.16f), Vector3.zero, new Vector3(0.60f, 0.54f, 0.58f), eagleMat);
            AddPart(p, "ForeLegL", GetCyl6(), new Vector3(-0.22f, 0.34f + hoverY * 0.5f, 0.30f), new Vector3(14f, 0f, 0f), new Vector3(0.14f, 0.56f, 0.14f), MatGold);
            AddPart(p, "ForeLegR", GetCyl6(), new Vector3(0.22f, 0.34f + hoverY * 0.5f, 0.30f), new Vector3(14f, 0f, 0f), new Vector3(0.14f, 0.56f, 0.14f), MatGold);

            // Proud eagle neck, head, hooked golden beak (+Z)
            AddPart(p, "Neck", GetFrustum6(), new Vector3(0f, 0.88f + hoverY, 0.32f), new Vector3(18f, 0f, 0f), new Vector3(0.32f, 0.34f, 0.32f), eagleMat);
            AddPart(p, "Head", GetLowSphere(), new Vector3(0f, 1.24f + hoverY, 0.44f), Vector3.zero, new Vector3(0.30f, 0.28f, 0.34f), eagleMat);
            AddPart(p, "Beak", GetCone6(), new Vector3(0f, 1.20f + hoverY, 0.60f), new Vector3(102f, 0f, 0f), new Vector3(0.14f, 0.24f, 0.16f), MatGold);
            // Ear tufts / crest
            AddPart(p, "EarL", GetCone6(), new Vector3(-0.11f, 1.34f + hoverY, 0.38f), new Vector3(-28f, 0f, 20f), new Vector3(0.08f, 0.20f, 0.08f), wingTipMat);
            AddPart(p, "EarR", GetCone6(), new Vector3(0.11f, 1.34f + hoverY, 0.38f), new Vector3(-28f, 0f, -20f), new Vector3(0.08f, 0.20f, 0.08f), wingTipMat);

            // Spread layered feathered wings (wingspan strictly <= 1.62m)
            float wingScale = (rank == 1) ? 0.78f : 0.74f;
            AddPart(p, "WingL", GetFeatherWingLeft(), new Vector3(-0.22f, 0.90f + hoverY, 0.08f), new Vector3(8f, 12f, -14f), new Vector3(wingScale, 0.72f, 0.68f), wingMat);
            AddPart(p, "WingR", GetFeatherWingRight(), new Vector3(0.22f, 0.90f + hoverY, 0.08f), new Vector3(8f, -12f, 14f), new Vector3(wingScale, 0.72f, 0.68f), wingMat);
            // Secondary pinion layer
            AddPart(p, "WingSubL", GetFeatherWingLeft(), new Vector3(-0.20f, 0.80f + hoverY, -0.02f), new Vector3(14f, 22f, -26f), new Vector3(wingScale * 0.78f, 0.54f, 0.54f), wingTipMat);
            AddPart(p, "WingSubR", GetFeatherWingRight(), new Vector3(0.20f, 0.80f + hoverY, -0.02f), new Vector3(14f, -22f, 26f), new Vector3(wingScale * 0.78f, 0.54f, 0.54f), wingTipMat);

            if (rank == 1) // Imperial Griffin: gilded royal crown crest & chest crest
            {
                AddPart(p, "CrownCrest", GetCone6(), new Vector3(0f, 1.38f + hoverY, 0.44f), new Vector3(-16f, 0f, 0f), new Vector3(0.14f, 0.24f, 0.18f), MatGold);
                AddPart(p, "ChestPlate", GetShieldHeater(), new Vector3(0f, 0.76f + hoverY, 0.44f), new Vector3(-12f, 0f, 0f), new Vector3(0.32f, 0.34f, 0.10f), MatGold);
                return 1.66f;
            }
            if (rank == 2) // Battle Griffin (Upgrade C): crimson barding caparison, crimson crest plume, steel & crimson/gold armor plates
            {
                AddPart(p, "CrimsonCaparison", GetBox(), new Vector3(0f, 0.62f + hoverY, -0.24f), Vector3.zero, new Vector3(0.58f, 0.36f, 0.58f), MatHavenCrimson);
                AddPart(p, "CaparisonTrim", GetBox(), new Vector3(0f, 0.44f + hoverY, -0.24f), Vector3.zero, new Vector3(0.60f, 0.06f, 0.60f), MatGold);
                AddPart(p, "BardingChest", GetShieldHeater(), new Vector3(0f, 0.76f + hoverY, 0.45f), new Vector3(-12f, 0f, 0f), new Vector3(0.38f, 0.38f, 0.12f), MatSteel);
                AddPart(p, "BardingEmblem", GetShieldHeater(), new Vector3(0f, 0.76f + hoverY, 0.49f), new Vector3(-12f, 0f, 0f), new Vector3(0.24f, 0.24f, 0.06f), MatHavenCrimson);
                AddPart(p, "HelmCrest", GetWedge(), new Vector3(0f, 1.42f + hoverY, 0.42f), Vector3.zero, new Vector3(0.10f, 0.26f, 0.32f), MatHavenCrimson);
                AddPart(p, "WingGuardL", GetBox(), new Vector3(-0.34f, 0.94f + hoverY, 0.12f), new Vector3(0f, 0f, -22f), new Vector3(0.26f, 0.12f, 0.24f), MatHavenCrimson);
                AddPart(p, "WingGuardR", GetBox(), new Vector3(0.34f, 0.94f + hoverY, 0.12f), new Vector3(0f, 0f, 22f), new Vector3(0.26f, 0.12f, 0.24f), MatHavenCrimson);
                AddPart(p, "WingTrimL", GetBox(), new Vector3(-0.36f, 1.00f + hoverY, 0.12f), new Vector3(0f, 0f, -22f), new Vector3(0.24f, 0.04f, 0.26f), MatGold);
                AddPart(p, "WingTrimR", GetBox(), new Vector3(0.36f, 1.00f + hoverY, 0.12f), new Vector3(0f, 0f, 22f), new Vector3(0.24f, 0.04f, 0.26f), MatGold);
                return 1.66f;
            }
            return 1.54f;
        }

        private static float BuildHavenTier5Priest(Transform p, int rank)
        {
            // R0 Priest (white/blue hooded vestments + staff),
            // R1 Inquisitor (Upgrade B: white/gold battle mantle + radiant golden halo + blazing censer staff),
            // R2 Zealot (Upgrade C: crimson/gold robe + tall crimson mitre + fiery halo + ornate crosier)
            Material robeMat = (rank == 2) ? MatHavenCrimson : MatHavenWhite;
            Material stoleMat = (rank == 0) ? MatHavenBlue : MatGold;

            // Grounded robed silhouette (Y = 0..0.92)
            AddPart(p, "RobeSkirt", GetFrustum6(), new Vector3(0f, 0f, 0f), Vector3.zero, new Vector3(0.56f, 0.62f, 0.52f), robeMat);
            AddPart(p, "Torso", GetBox(), new Vector3(0f, 0.72f, 0f), Vector3.zero, new Vector3(0.36f, 0.36f, 0.24f), robeMat);
            AddPart(p, "Stole", GetBox(), new Vector3(0f, 0.56f, 0.09f), Vector3.zero, new Vector3(0.14f, 0.68f, 0.14f), stoleMat);
            AddPart(p, "Mantle", GetFrustum6(), new Vector3(0f, 0.78f, 0f), Vector3.zero, new Vector3(0.48f, 0.16f, 0.34f), stoleMat);
            AddPart(p, "Head", GetLowSphere(), new Vector3(0f, 1.04f, 0.01f), Vector3.zero, new Vector3(0.22f, 0.24f, 0.22f), MatSkin);

            // Scripture book (-X)
            AddPart(p, "Tome", GetBox(), new Vector3(-0.22f, 0.70f, 0.14f), new Vector3(24f, 18f, 0f), new Vector3(0.16f, 0.06f, 0.22f), MatGold);

            // Tall sacred staff (+X/+Z)
            AddPart(p, "StaffShaft", GetCyl6(), new Vector3(0.26f, 0.68f, 0.12f), new Vector3(12f, 0f, -4f), new Vector3(0.05f, 1.24f, 0.05f), (rank == 0) ? MatWood : MatGold);

            if (rank == 0) // Priest: hooded vestments + sun staff
            {
                AddPart(p, "Hood", GetCone6(), new Vector3(0f, 0.96f, -0.04f), new Vector3(-16f, 0f, 0f), new Vector3(0.32f, 0.28f, 0.34f), MatHavenBlue);
                AddPart(p, "StaffSun", GetOcta(), new Vector3(0.28f, 1.32f, 0.25f), Vector3.zero, new Vector3(0.16f, 0.20f, 0.16f), MatRadiantGold);
                return 1.38f;
            }
            if (rank == 1) // Inquisitor (Upgrade B -- White/Gold): gilded battle mantle, radiant gold halo, sacred censer staff
            {
                AddPart(p, "PauldronL", GetLowSphere(), new Vector3(-0.26f, 0.86f, 0f), Vector3.zero, new Vector3(0.20f, 0.18f, 0.22f), MatGold);
                AddPart(p, "PauldronR", GetLowSphere(), new Vector3(0.26f, 0.86f, 0f), Vector3.zero, new Vector3(0.20f, 0.18f, 0.22f), MatGold);
                AddPart(p, "InquisitorHalo", GetRing(), new Vector3(0f, 1.24f, -0.08f), new Vector3(82f, 0f, 0f), new Vector3(0.42f, 0.42f, 0.42f), MatRadiantGold);
                AddPart(p, "CenserRing", GetRing(), new Vector3(0.28f, 1.34f, 0.26f), new Vector3(90f, 0f, 0f), new Vector3(0.22f, 0.22f, 0.22f), MatGold);
                AddPart(p, "CenserFlame", GetOcta(), new Vector3(0.28f, 1.34f, 0.26f), Vector3.zero, new Vector3(0.16f, 0.22f, 0.16f), MatRadiantGold);
                return 1.50f;
            }
            // R2 Zealot (Upgrade C -- Crimson/Gold): tall crimson mitre, fiery halo, ornate crosier
            AddPart(p, "Mitre", GetCone6(), new Vector3(0f, 1.12f, 0f), Vector3.zero, new Vector3(0.24f, 0.30f, 0.24f), MatHavenCrimson);
            AddPart(p, "MitreBand", GetCyl8(), new Vector3(0f, 1.13f, 0f), Vector3.zero, new Vector3(0.25f, 0.05f, 0.25f), MatGold);
            AddPart(p, "Halo", GetRing(), new Vector3(0f, 1.22f, -0.10f), new Vector3(76f, 0f, 0f), new Vector3(0.36f, 0.36f, 0.36f), MatFlameBlade);
            AddPart(p, "CrosierCross", GetBox(), new Vector3(0.28f, 1.30f, 0.25f), new Vector3(12f, 0f, 0f), new Vector3(0.22f, 0.07f, 0.07f), MatGold);
            AddPart(p, "CrosierOrb", GetOcta(), new Vector3(0.28f, 1.38f, 0.26f), Vector3.zero, new Vector3(0.15f, 0.16f, 0.15f), MatFlameBlade);
            return 1.48f;
        }

        private static float BuildHavenTier6Cavalier(Transform p, int rank)
        {
            // 2x2 Large Mounted Melee: Armored warhorse, saddle, barding, rider with plumed helm, shield, couched lance (+Z)
            Material horseMat = (rank == 0) ? MatHorseBrown : (rank == 1 ? MatHorseWhite : MatHorseBlack);
            Material bardingMat = (rank == 0) ? MatHavenBlue : (rank == 1 ? MatHavenWhite : MatHavenCrimson);
            Material armorMat = (rank == 0) ? MatSteel : (rank == 1 ? MatSilver : MatGold);
            Material trimMat = (rank == 0) ? MatHavenLinen : MatGold;

            // Warhorse legs (grounded strictly at Y = 0)
            AddPart(p, "LegFL", GetCyl6(), new Vector3(-0.20f, 0.30f, 0.36f), Vector3.zero, new Vector3(0.13f, 0.60f, 0.13f), horseMat);
            AddPart(p, "LegFR", GetCyl6(), new Vector3(0.20f, 0.30f, 0.36f), Vector3.zero, new Vector3(0.13f, 0.60f, 0.13f), horseMat);
            AddPart(p, "LegBL", GetCyl6(), new Vector3(-0.20f, 0.30f, -0.38f), Vector3.zero, new Vector3(0.14f, 0.60f, 0.14f), horseMat);
            AddPart(p, "LegBR", GetCyl6(), new Vector3(0.20f, 0.30f, -0.38f), Vector3.zero, new Vector3(0.14f, 0.60f, 0.14f), horseMat);

            // Warhorse barrel + draped caparison barding
            AddPart(p, "HorseBody", GetBox(), new Vector3(0f, 0.72f, -0.02f), Vector3.zero, new Vector3(0.54f, 0.44f, 1.06f), horseMat);
            AddPart(p, "Caparison", GetBox(), new Vector3(0f, 0.66f, -0.02f), Vector3.zero, new Vector3(0.60f, 0.46f, 1.10f), bardingMat);
            AddPart(p, "BardingTrim", GetBox(), new Vector3(0f, 0.44f, -0.02f), Vector3.zero, new Vector3(0.62f, 0.06f, 1.12f), trimMat);
            AddPart(p, "HorseTail", GetCone6(), new Vector3(0f, 0.44f, -0.64f), new Vector3(-162f, 0f, 0f), new Vector3(0.16f, 0.42f, 0.16f), MatHorseBlack);

            // Horse neck, armored chamfron head (+Z)
            AddPart(p, "HorseNeck", GetBox(), new Vector3(0f, 0.98f, 0.48f), new Vector3(24f, 0f, 0f), new Vector3(0.26f, 0.48f, 0.32f), bardingMat);
            AddPart(p, "HorseHead", GetBox(), new Vector3(0f, 1.18f, 0.68f), new Vector3(48f, 0f, 0f), new Vector3(0.22f, 0.24f, 0.42f), armorMat);
            AddPart(p, "HorseCrest", GetCone6(), new Vector3(0f, 1.34f, 0.60f), new Vector3(-12f, 0f, 0f), new Vector3(0.10f, 0.18f, 0.12f), trimMat);

            // Saddle + Armored Knight Rider
            AddPart(p, "Saddle", GetBox(), new Vector3(0f, 0.98f, -0.04f), Vector3.zero, new Vector3(0.42f, 0.14f, 0.46f), MatHavenDarkLeather);
            AddPart(p, "RiderTorso", GetBox(), new Vector3(0f, 1.24f, -0.02f), Vector3.zero, new Vector3(0.40f, 0.44f, 0.28f), armorMat);
            AddPart(p, "RiderPauldronL", GetLowSphere(), new Vector3(-0.26f, 1.38f, -0.02f), Vector3.zero, new Vector3(0.22f, 0.18f, 0.22f), armorMat);
            AddPart(p, "RiderPauldronR", GetLowSphere(), new Vector3(0.26f, 1.38f, -0.02f), Vector3.zero, new Vector3(0.22f, 0.18f, 0.22f), armorMat);
            AddPart(p, "RiderHelm", GetCyl8(), new Vector3(0f, 1.58f, 0f), Vector3.zero, new Vector3(0.24f, 0.26f, 0.26f), armorMat);
            // Sweeping plumed crest
            Material plumeMat = (rank == 0) ? MatHavenBlue : (rank == 1 ? MatRadiantGold : MatHavenCrimson);
            AddPart(p, "RiderPlume", GetWedge(), new Vector3(0f, 1.76f, -0.08f), new Vector3(-24f, 0f, 0f), new Vector3(0.10f, 0.26f, 0.34f), plumeMat);

            // Heraldic knight shield (-X)
            AddPart(p, "KnightShield", GetShieldHeater(), new Vector3(-0.34f, 1.22f, 0.12f), new Vector3(0f, -18f, 0f), new Vector3(0.34f, 0.56f, 0.08f), bardingMat);
            AddPart(p, "ShieldCross", GetBox(), new Vector3(-0.37f, 1.24f, 0.14f), new Vector3(0f, -18f, 0f), new Vector3(0.10f, 0.34f, 0.03f), trimMat);

            // Forward couched jousting lance (+X/+Z, bounded cleanly inside 2x2 footprint)
            AddPart(p, "LanceGuard", GetCone6(), new Vector3(0.32f, 1.18f, 0.22f), new Vector3(88f, 0f, 0f), new Vector3(0.20f, 0.22f, 0.20f), trimMat);
            AddPart(p, "LanceShaft", GetCone6(), new Vector3(0.32f, 1.18f, 0.30f), new Vector3(88f, 0f, 0f), new Vector3(0.12f, 0.78f, 0.12f), armorMat);
            if (rank >= 1) // Pennant flag near lance tip for Paladin / Champion
            {
                AddPart(p, "LancePennant", GetWedge(), new Vector3(0.32f, 1.06f, 0.72f), new Vector3(0f, 90f, 180f), new Vector3(0.24f, 0.16f, 0.04f), plumeMat);
            }
            if (rank == 2) // Champion horned helm accent
            {
                AddPart(p, "ChampHornL", GetCone6(), new Vector3(-0.14f, 1.66f, 0.02f), new Vector3(14f, 0f, 36f), new Vector3(0.08f, 0.22f, 0.08f), MatGold);
                AddPart(p, "ChampHornR", GetCone6(), new Vector3(0.14f, 1.66f, 0.02f), new Vector3(14f, 0f, -36f), new Vector3(0.08f, 0.22f, 0.08f), MatGold);
            }

            return 1.88f;
        }

        private static float BuildHavenTier7Angel(Transform p, int rank)
        {
            // 2x2 Large Flyer: Tall heroic winged figure, broad layered feathered wings, golden halo, radiant greatsword / dual blades (Seraph)
            Material armorMat = (rank == 0) ? MatSilver : (rank == 1 ? MatGold : MatHavenCrimson);
            Material robeMat = (rank == 2) ? MatHavenWhite : MatHavenWhite;
            Material wingMain = (rank == 2) ? MatRadiantGold : MatHavenWhite;
            Material wingTrim = (rank == 0) ? MatSilver : MatRadiantGold;
            Material bladeMat = (rank == 2) ? MatFlameBlade : MatRadiantGold;

            float hoverY = 0.18f;

            // Tall heroic robes + armored greaves
            AddPart(p, "LowerRobe", GetFrustum6(), new Vector3(0f, hoverY, 0f), Vector3.zero, new Vector3(0.60f, 0.78f, 0.48f), robeMat);
            AddPart(p, "WaistSash", GetBox(), new Vector3(0f, 0.78f + hoverY, 0.02f), Vector3.zero, new Vector3(0.42f, 0.14f, 0.30f), MatGold);
            AddPart(p, "Cuirass", GetBox(), new Vector3(0f, 1.04f + hoverY, 0f), Vector3.zero, new Vector3(0.48f, 0.46f, 0.30f), armorMat);
            AddPart(p, "PauldronL", GetLowSphere(), new Vector3(-0.32f, 1.22f + hoverY, 0f), Vector3.zero, new Vector3(0.24f, 0.20f, 0.24f), MatGold);
            AddPart(p, "PauldronR", GetLowSphere(), new Vector3(0.32f, 1.22f + hoverY, 0f), Vector3.zero, new Vector3(0.24f, 0.20f, 0.24f), MatGold);

            // Head, hood/crown, floating golden halo
            AddPart(p, "Head", GetLowSphere(), new Vector3(0f, 1.42f + hoverY, 0.02f), Vector3.zero, new Vector3(0.24f, 0.26f, 0.24f), MatSkin);
            AddPart(p, "CrownHood", GetCone6(), new Vector3(0f, 1.38f + hoverY, -0.04f), new Vector3(-20f, 0f, 0f), new Vector3(0.32f, 0.28f, 0.32f), armorMat);
            AddPart(p, "Halo", GetRing(), new Vector3(0f, 1.66f + hoverY, 0f), Vector3.zero, new Vector3(0.42f, 0.42f, 0.42f), MatRadiantGold);

            // Broad layered feathered wings (wingspan strictly <= 1.64m)
            AddPart(p, "WingUpperL", GetFeatherWingLeft(), new Vector3(-0.18f, 1.18f + hoverY, -0.14f), new Vector3(4f, 18f, -10f), new Vector3(0.82f, 0.92f, 0.70f), wingMain);
            AddPart(p, "WingUpperR", GetFeatherWingRight(), new Vector3(0.18f, 1.18f + hoverY, -0.14f), new Vector3(4f, -18f, 10f), new Vector3(0.82f, 0.92f, 0.70f), wingMain);
            AddPart(p, "WingLowerL", GetFeatherWingLeft(), new Vector3(-0.16f, 1.00f + hoverY, -0.18f), new Vector3(10f, 26f, -30f), new Vector3(0.68f, 0.72f, 0.56f), wingTrim);
            AddPart(p, "WingLowerR", GetFeatherWingRight(), new Vector3(0.16f, 1.00f + hoverY, -0.18f), new Vector3(10f, -26f, 30f), new Vector3(0.68f, 0.72f, 0.56f), wingTrim);

            if (rank == 2) // Seraph: extra 3rd wing pair + dual radiant flame blades
            {
                AddPart(p, "WingSeraphL", GetFeatherWingLeft(), new Vector3(-0.14f, 1.36f + hoverY, -0.16f), new Vector3(-8f, 14f, 12f), new Vector3(0.62f, 0.64f, 0.52f), MatFlameBlade);
                AddPart(p, "WingSeraphR", GetFeatherWingRight(), new Vector3(0.14f, 1.36f + hoverY, -0.16f), new Vector3(-8f, -14f, -12f), new Vector3(0.62f, 0.64f, 0.52f), MatFlameBlade);
                AddSwordAssembly(p, new Vector3(0.36f, 0.96f + hoverY, 0.24f), new Vector3(44f, 10f, -14f), 0.92f, 0.10f, bladeMat, MatGold);
                AddSwordAssembly(p, new Vector3(-0.36f, 0.96f + hoverY, 0.24f), new Vector3(44f, -10f, 14f), 0.92f, 0.10f, bladeMat, MatGold);
                return 1.98f;
            }

            // Angel / Archangel: massive radiant greatsword
            float swordLen = (rank == 1) ? 1.12f : 0.96f;
            AddSwordAssembly(p, new Vector3(0.32f, 0.98f + hoverY, 0.24f), new Vector3(38f, -10f, -6f), swordLen, 0.11f, bladeMat, MatGold);
            if (rank == 1) // Archangel chest radiance + larger outer halo
            {
                AddPart(p, "ArchHalo", GetRing(), new Vector3(0f, 1.72f + hoverY, -0.02f), Vector3.zero, new Vector3(0.56f, 0.56f, 0.56f), MatRadiantGold);
            }
            return 1.96f;
        }

        // =========================================================================
        // NECROPOLIS SILHOUETTES (TIERS 1 - 7)
        // =========================================================================

        private static float BuildNecroTier1Skeleton(Transform p, int rank)
        {
            // R0 Skeleton (pale bone + tattered shield),
            // R1 Skeleton Archer (Upgrade B: dark necrotic green bone + moss shroud + pale-green rune bow),
            // R2 Skeleton Warrior (Upgrade C: amethyst/violet purple armor + obsidian/purple spiked shield + glowing violet axe)
            Material boneMat = (rank == 0) ? MatBone : (rank == 1 ? MatNecroDarkGreenBone : MatNecroPurpleBone);
            Material eyeMat = (rank == 0) ? MatNecroGreenGlow : (rank == 1 ? MatNecroPaleGreenGlow : MatGhostViolet);

            // Articulated thin bone skeleton frame grounded at Y = 0
            AddPart(p, "BoneLegL", GetCyl6(), new Vector3(-0.09f, 0.21f, 0f), Vector3.zero, new Vector3(0.065f, 0.42f, 0.065f), boneMat);
            AddPart(p, "BoneLegR", GetCyl6(), new Vector3(0.09f, 0.21f, 0f), Vector3.zero, new Vector3(0.065f, 0.42f, 0.065f), boneMat);
            AddPart(p, "Pelvis", GetBox(), new Vector3(0f, 0.43f, 0f), Vector3.zero, new Vector3(0.24f, 0.08f, 0.14f), boneMat);
            AddPart(p, "Spine", GetCyl6(), new Vector3(0f, 0.64f, -0.02f), Vector3.zero, new Vector3(0.065f, 0.36f, 0.065f), boneMat);
            // Ribcage slats
            AddPart(p, "Rib1", GetBox(), new Vector3(0f, 0.58f, 0.02f), Vector3.zero, new Vector3(0.26f, 0.05f, 0.16f), boneMat);
            AddPart(p, "Rib2", GetBox(), new Vector3(0f, 0.67f, 0.02f), Vector3.zero, new Vector3(0.28f, 0.05f, 0.17f), boneMat);
            AddPart(p, "Rib3", GetBox(), new Vector3(0f, 0.76f, 0.02f), Vector3.zero, new Vector3(0.26f, 0.05f, 0.16f), boneMat);
            AddPart(p, "ArmL", GetCyl6(), new Vector3(-0.20f, 0.64f, 0.06f), new Vector3(24f, 0f, 12f), new Vector3(0.055f, 0.34f, 0.055f), boneMat);
            AddPart(p, "ArmR", GetCyl6(), new Vector3(0.20f, 0.64f, 0.06f), new Vector3(24f, 0f, -12f), new Vector3(0.055f, 0.34f, 0.055f), boneMat);
            AddPart(p, "Skull", GetLowSphere(), new Vector3(0f, 0.94f, 0.02f), Vector3.zero, new Vector3(0.21f, 0.23f, 0.22f), boneMat);
            AddPart(p, "EyeL", GetOcta(), new Vector3(-0.045f, 0.95f, 0.12f), Vector3.zero, new Vector3(0.048f, 0.042f, 0.042f), eyeMat);
            AddPart(p, "EyeR", GetOcta(), new Vector3(0.045f, 0.95f, 0.12f), Vector3.zero, new Vector3(0.048f, 0.042f, 0.042f), eyeMat);

            if (rank == 1) // Skeleton Archer (Upgrade B): dark necrotic green hood, oxidized armor trim, glowing pale-green bow
            {
                AddPart(p, "Hood", GetCone6(), new Vector3(0f, 0.92f, -0.04f), new Vector3(-20f, 0f, 0f), new Vector3(0.29f, 0.25f, 0.29f), MatNecroDarkGreenCloth);
                AddPart(p, "ShoulderL", GetBox(), new Vector3(-0.20f, 0.78f, 0f), new Vector3(0f, 0f, 18f), new Vector3(0.13f, 0.08f, 0.15f), MatNecroDarkGreenArmor);
                AddPart(p, "ShoulderR", GetBox(), new Vector3(0.20f, 0.78f, 0f), new Vector3(0f, 0f, -18f), new Vector3(0.13f, 0.08f, 0.15f), MatNecroDarkGreenArmor);
                AddPart(p, "WaistShroud", GetBox(), new Vector3(0f, 0.36f, 0.01f), Vector3.zero, new Vector3(0.22f, 0.18f, 0.16f), MatNecroDarkGreenCloth);
                AddPart(p, "Quiver", GetCyl6(), new Vector3(-0.09f, 0.64f, -0.15f), new Vector3(-16f, 0f, 16f), new Vector3(0.10f, 0.34f, 0.10f), MatNecroDarkGreenArmor);
                AddBowAssembly(p, 0.0f, 0.66f, 0.26f, 0.58f, MatNecroDarkGreenArmor, MatNecroPaleGreenGlow);
                return 1.16f;
            }
            if (rank == 2) // Skeleton Warrior (Upgrade C): amethyst/violet purple trim, obsidian armor, glowing violet shield & axe
            {
                AddPart(p, "Helm", GetCyl8(), new Vector3(0f, 1.00f, 0.01f), Vector3.zero, new Vector3(0.24f, 0.14f, 0.24f), MatObsidian);
                AddPart(p, "HelmTrim", GetCyl8(), new Vector3(0f, 1.01f, 0.01f), Vector3.zero, new Vector3(0.25f, 0.045f, 0.25f), MatNecroPurpleArmor);
                AddPart(p, "HelmRune", GetOcta(), new Vector3(0f, 1.03f, 0.12f), Vector3.zero, new Vector3(0.06f, 0.07f, 0.04f), MatGhostViolet);
                AddPart(p, "HornL", GetCone6(), new Vector3(-0.14f, 1.06f, 0.02f), new Vector3(10f, 0f, 38f), new Vector3(0.07f, 0.20f, 0.07f), MatNecroPurpleBone);
                AddPart(p, "HornR", GetCone6(), new Vector3(0.14f, 1.06f, 0.02f), new Vector3(10f, 0f, -38f), new Vector3(0.07f, 0.20f, 0.07f), MatNecroPurpleBone);
                AddPart(p, "PauldronL", GetBox(), new Vector3(-0.22f, 0.78f, 0f), new Vector3(0f, 0f, 22f), new Vector3(0.15f, 0.10f, 0.17f), MatNecroPurpleArmor);
                AddPart(p, "PauldronR", GetBox(), new Vector3(0.22f, 0.78f, 0f), new Vector3(0f, 0f, -22f), new Vector3(0.15f, 0.10f, 0.17f), MatNecroPurpleArmor);
                AddPart(p, "WaistTabard", GetBox(), new Vector3(0f, 0.34f, 0.02f), Vector3.zero, new Vector3(0.20f, 0.22f, 0.16f), MatNecroViolet);
                // Spiked obsidian & amethyst round shield (-X)
                AddPart(p, "RoundShield", GetCyl8(), new Vector3(-0.255f, 0.58f, 0.135f), new Vector3(0f, -20f, 90f), new Vector3(0.40f, 0.05f, 0.40f), MatObsidian);
                AddPart(p, "ShieldFace", GetCyl8(), new Vector3(-0.268f, 0.58f, 0.145f), new Vector3(0f, -20f, 90f), new Vector3(0.32f, 0.054f, 0.32f), MatNecroViolet);
                AddPart(p, "ShieldSpike", GetCone6(), new Vector3(-0.305f, 0.58f, 0.165f), new Vector3(0f, -20f, 90f), new Vector3(0.10f, 0.16f, 0.10f), MatGhostViolet);
                // Obsidian & violet rune battleaxe (+X/+Z)
                AddPart(p, "AxeShaft", GetCyl6(), new Vector3(0.24f, 0.64f, 0.18f), new Vector3(36f, 0f, -6f), new Vector3(0.045f, 0.68f, 0.045f), MatObsidian);
                AddPart(p, "AxeBlade", GetWedge(), new Vector3(0.26f, 0.88f, 0.36f), new Vector3(36f, 0f, -90f), new Vector3(0.24f, 0.22f, 0.05f), MatNecroPurpleArmor);
                AddPart(p, "AxeEdgeGlow", GetBox(), new Vector3(0.27f, 0.92f, 0.44f), new Vector3(36f, 0f, 0f), new Vector3(0.04f, 0.20f, 0.04f), MatGhostViolet);
                return 1.20f;
            }
            // R0 Skeleton: rusty spear/blade (+X) + tattered shield (-X)
            AddPart(p, "LoinRag", GetBox(), new Vector3(0f, 0.34f, 0.02f), Vector3.zero, new Vector3(0.20f, 0.20f, 0.16f), MatRaggedBrown);
            AddPart(p, "TatteredShield", GetShieldHeater(), new Vector3(-0.24f, 0.56f, 0.12f), new Vector3(0f, -24f, 6f), new Vector3(0.26f, 0.42f, 0.06f), MatRaggedBrown);
            AddPart(p, "SpearShaft", GetCyl6(), new Vector3(0.23f, 0.68f, 0.14f), new Vector3(24f, 0f, -4f), new Vector3(0.04f, 0.92f, 0.04f), MatWood);
            AddPart(p, "SpearBlade", GetCone6(), new Vector3(0.25f, 1.08f, 0.34f), new Vector3(24f, 0f, -4f), new Vector3(0.08f, 0.20f, 0.08f), MatRustIron);
            return 1.14f;
        }

        private static float BuildNecroTier2Zombie(Transform p, int rank)
        {
            // R0 Zombie (olive corpse + brown rags),
            // R1 Plague Zombie (Upgrade B: deep dark necrotic green flesh/rags + glowing pale-green pustules & eyes),
            // R2 Rot Zombie (Upgrade C: blighted amethyst/violet purple flesh/cloth + glowing violet spurs & hook)
            Material flesh = (rank == 0) ? MatZombieFlesh : (rank == 1 ? MatNecroDarkGreenFlesh : MatNecroPurpleFlesh);
            Material rag = (rank == 0) ? MatRaggedBrown : (rank == 1 ? MatNecroDarkGreenCloth : MatNecroViolet);
            Material legRag = (rank == 2) ? MatObsidian : rag;
            Material cleaverMat = (rank == 0) ? MatRustIron : (rank == 1 ? MatNecroDarkGreenArmor : MatObsidian);

            // Hunched asymmetrical shambling legs & forward-leaning torso
            AddPart(p, "LegL", GetCyl6(), new Vector3(-0.12f, 0.20f, -0.04f), new Vector3(-8f, 0f, 4f), new Vector3(0.14f, 0.40f, 0.14f), legRag);
            AddPart(p, "LegR", GetCyl6(), new Vector3(0.12f, 0.19f, 0.06f), new Vector3(12f, 0f, -4f), new Vector3(0.14f, 0.38f, 0.14f), legRag);
            AddPart(p, "Torso", GetBox(), new Vector3(0.02f, 0.54f, 0.05f), new Vector3(22f, 4f, -8f), new Vector3(0.38f, 0.40f, 0.28f), flesh);
            AddPart(p, "TatteredCoat", GetBox(), new Vector3(0f, 0.42f, -0.02f), new Vector3(14f, 0f, 0f), new Vector3(0.36f, 0.28f, 0.26f), rag);

            // Asymmetrical hunch + hanging head (+Z)
            AddPart(p, "Hunch", GetLowSphere(), new Vector3(-0.08f, 0.76f, -0.04f), Vector3.zero, new Vector3(0.30f, 0.26f, 0.28f), flesh);
            AddPart(p, "Head", GetLowSphere(), new Vector3(0.04f, 0.84f, 0.16f), new Vector3(18f, 0f, -14f), new Vector3(0.24f, 0.24f, 0.24f), flesh);
            // Reaching shambling left arm, heavy weapon right arm
            AddPart(p, "ArmL", GetCyl6(), new Vector3(-0.24f, 0.56f, 0.18f), new Vector3(58f, 0f, 10f), new Vector3(0.11f, 0.40f, 0.11f), flesh);
            AddPart(p, "ArmR", GetCyl6(), new Vector3(0.24f, 0.58f, 0.14f), new Vector3(34f, 0f, -12f), new Vector3(0.12f, 0.38f, 0.12f), flesh);

            // Heavy meat cleaver / club (+X/+Z)
            AddPart(p, "ClubShaft", GetCyl6(), new Vector3(0.26f, 0.52f, 0.30f), new Vector3(62f, 0f, -8f), new Vector3(0.055f, 0.44f, 0.055f), (rank == 2) ? MatObsidian : MatWood);
            AddPart(p, "CleaverBlade", GetBox(), new Vector3(0.28f, 0.58f, 0.44f), new Vector3(62f, 0f, -8f), new Vector3(0.05f, 0.28f, 0.16f), cleaverMat);

            if (rank == 1) // Plague Zombie (Upgrade B): dark necrotic green flesh/shroud + vivid pale-green eyes, pustules & toxic cleaver edge
            {
                AddPart(p, "EyeL", GetOcta(), new Vector3(-0.01f, 0.86f, 0.27f), Vector3.zero, new Vector3(0.045f, 0.04f, 0.04f), MatNecroPaleGreenGlow);
                AddPart(p, "EyeR", GetOcta(), new Vector3(0.08f, 0.85f, 0.27f), Vector3.zero, new Vector3(0.045f, 0.04f, 0.04f), MatNecroPaleGreenGlow);
                AddPart(p, "Pustule1", GetLowSphere(), new Vector3(-0.14f, 0.84f, -0.02f), Vector3.zero, new Vector3(0.14f, 0.13f, 0.14f), MatNecroPaleGreenGlow);
                AddPart(p, "Pustule2", GetLowSphere(), new Vector3(0.16f, 0.76f, 0.04f), Vector3.zero, new Vector3(0.12f, 0.12f, 0.12f), MatNecroPaleGreenGlow);
                AddPart(p, "Pustule3", GetLowSphere(), new Vector3(-0.04f, 0.64f, 0.16f), Vector3.zero, new Vector3(0.11f, 0.11f, 0.11f), MatNecroPaleGreenGlow);
                AddPart(p, "CleaverEdge", GetBox(), new Vector3(0.28f, 0.61f, 0.51f), new Vector3(62f, 0f, -8f), new Vector3(0.035f, 0.26f, 0.04f), MatNecroPaleGreenGlow);
                return 1.06f;
            }
            if (rank == 2) // Rot Zombie (Upgrade C): amethyst/violet purple blight spurs, glowing violet eyes, dark obsidian/violet meat hook
            {
                AddPart(p, "EyeL", GetOcta(), new Vector3(-0.01f, 0.86f, 0.27f), Vector3.zero, new Vector3(0.048f, 0.042f, 0.042f), MatGhostViolet);
                AddPart(p, "EyeR", GetOcta(), new Vector3(0.08f, 0.85f, 0.27f), Vector3.zero, new Vector3(0.048f, 0.042f, 0.042f), MatGhostViolet);
                AddPart(p, "ShoulderGuard", GetBox(), new Vector3(-0.20f, 0.74f, 0.06f), new Vector3(12f, 0f, 18f), new Vector3(0.16f, 0.09f, 0.18f), MatNecroPurpleArmor);
                AddPart(p, "BlightSpur1", GetCone6(), new Vector3(-0.14f, 0.82f, -0.04f), new Vector3(-16f, 0f, 22f), new Vector3(0.11f, 0.24f, 0.11f), MatGhostViolet);
                AddPart(p, "BlightSpur2", GetCone6(), new Vector3(0.06f, 0.84f, -0.08f), new Vector3(-22f, 0f, -14f), new Vector3(0.10f, 0.22f, 0.10f), MatNecroPurpleBone);
                AddPart(p, "CleaverGlow", GetBox(), new Vector3(0.28f, 0.61f, 0.51f), new Vector3(62f, 0f, -8f), new Vector3(0.035f, 0.26f, 0.04f), MatGhostViolet);
                AddPart(p, "LeftHook", GetScytheBlade(), new Vector3(-0.24f, 0.58f, 0.34f), new Vector3(12f, 0f, 12f), new Vector3(0.34f, 0.34f, 0.34f), MatGhostViolet);
                return 1.08f;
            }
            return 1.02f;
        }

        private static float BuildNecroTier3Ghost(Transform p, int rank)
        {
            // 1x1 Flyer: Hovering legless tattered shroud + wispy tail starting ~0.25m above local Y = 0
            // R0 Ghost (cyan), R1 Spectre (Upgrade B: deep dark necrotic green + vivid pale-green scythe), R2 Poltergeist (Upgrade C: purple intact)
            Material shroudMat = (rank == 0) ? MatGhostCyan : (rank == 1 ? MatSpectreDarkGreen : MatGhostViolet);
            Material coreMat = (rank == 0) ? MatGhostCyan : (rank == 1 ? MatNecroPaleGreenGlow : MatGhostViolet);

            // Wispy curled tail hovering at Y = 0.25m..0.58m (clearly legless)
            AddPart(p, "WispTail", GetCone6(), new Vector3(0f, 0.58f, -0.04f), new Vector3(166f, 0f, 0f), new Vector3(0.36f, 0.34f, 0.34f), shroudMat);
            // Floating tattered torso & mantle
            AddPart(p, "ShroudBody", GetFrustum6(), new Vector3(0f, 0.52f, 0f), new Vector3(6f, 0f, 0f), new Vector3(0.46f, 0.50f, 0.40f), shroudMat);
            // Hooded cowl & hollow shadow face with glowing eyes
            AddPart(p, "Cowl", GetCone6(), new Vector3(0f, 0.96f, -0.04f), new Vector3(-22f, 0f, 0f), new Vector3(0.36f, 0.36f, 0.38f), (rank == 1) ? MatNecroDarkGreenCloth : shroudMat);
            AddPart(p, "ShadowFace", GetLowSphere(), new Vector3(0f, 1.06f, 0.04f), Vector3.zero, new Vector3(0.18f, 0.20f, 0.16f), MatObsidian);
            AddPart(p, "EyeL", GetOcta(), new Vector3(-0.045f, 1.08f, 0.12f), Vector3.zero, new Vector3(0.05f, 0.04f, 0.04f), coreMat);
            AddPart(p, "EyeR", GetOcta(), new Vector3(0.045f, 1.08f, 0.12f), Vector3.zero, new Vector3(0.05f, 0.04f, 0.04f), coreMat);

            // Reaching spectral arms & claws (+Z)
            AddPart(p, "ArmL", GetCone6(), new Vector3(-0.22f, 0.86f, 0.10f), new Vector3(72f, -12f, 12f), new Vector3(0.11f, 0.38f, 0.11f), shroudMat);
            AddPart(p, "ArmR", GetCone6(), new Vector3(0.22f, 0.86f, 0.10f), new Vector3(72f, 12f, -12f), new Vector3(0.11f, 0.38f, 0.11f), shroudMat);

            if (rank == 1) // Spectre (Upgrade B): dark moss-green mantle + vivid pale-green core & spectral scythe
            {
                AddPart(p, "DarkMantle", GetFrustum6(), new Vector3(0f, 0.80f, -0.02f), Vector3.zero, new Vector3(0.50f, 0.18f, 0.42f), MatNecroDarkGreenCloth);
                AddPart(p, "CoreGlow", GetOcta(), new Vector3(0f, 0.82f, 0.14f), Vector3.zero, new Vector3(0.15f, 0.22f, 0.13f), MatNecroPaleGreenGlow);
                AddPart(p, "ScytheShaft", GetCyl6(), new Vector3(0.26f, 0.78f, 0.18f), new Vector3(26f, 0f, -8f), new Vector3(0.04f, 0.88f, 0.04f), MatNecroDarkGreenArmor);
                AddPart(p, "ScytheBlade", GetScytheBlade(), new Vector3(0.28f, 1.18f, 0.36f), new Vector3(14f, 0f, -8f), new Vector3(0.56f, 0.56f, 0.56f), MatNecroPaleGreenGlow);
                return 1.38f;
            }
            if (rank == 2) // Poltergeist: violet orbiting shards + glowing spectral claws
            {
                AddPart(p, "Shard1", GetOcta(), new Vector3(-0.30f, 0.68f, 0.14f), new Vector3(20f, 30f, 0f), new Vector3(0.10f, 0.16f, 0.10f), MatGhostViolet);
                AddPart(p, "Shard2", GetOcta(), new Vector3(0.30f, 0.92f, -0.06f), new Vector3(-20f, 15f, 10f), new Vector3(0.10f, 0.16f, 0.10f), MatGhostCyan);
                AddPart(p, "Shard3", GetOcta(), new Vector3(0.16f, 0.52f, 0.22f), new Vector3(12f, -24f, 0f), new Vector3(0.09f, 0.14f, 0.09f), MatGhostViolet);
                return 1.36f;
            }
            // R0 Ghost: trailing side shroud wisps
            AddPart(p, "SideWispL", GetWedge(), new Vector3(-0.22f, 0.54f, -0.08f), new Vector3(-14f, 0f, 18f), new Vector3(0.06f, 0.34f, 0.16f), MatGhostCyan);
            AddPart(p, "SideWispR", GetWedge(), new Vector3(0.22f, 0.54f, -0.08f), new Vector3(-14f, 0f, -18f), new Vector3(0.06f, 0.34f, 0.16f), MatGhostCyan);
            return 1.34f;
        }

        private static float BuildNecroTier4Vampire(Transform p, int rank)
        {
            // R0 Vampire (grounded, obsidian + crimson collar),
            // R1 Vampire Lord (Upgrade B: dark necrotic green skin/armor/cloak + vivid pale-green eyes & rune accents),
            // R2 Vampire Prince (Upgrade C: purple theme intact)
            bool isFlying = (rank >= 1);
            float liftY = (rank == 0) ? 0f : (rank == 1 ? 0.12f : 0.16f);
            Material armorMat = (rank == 0) ? MatObsidian : (rank == 1 ? MatNecroDarkGreenArmor : MatNecroViolet);
            Material capeMat = (rank == 1) ? MatNecroDarkGreenCloth : MatObsidian;
            Material collarMat = (rank == 1) ? MatNecroDarkGreenArmor : MatVampCrimson;
            Material skinMat = (rank == 1) ? MatNecroDarkGreenBone : MatVampSkin;
            Material eyeMat = (rank == 1) ? MatNecroPaleGreenGlow : MatRedEyeGlow;
            Material trimMat = (rank == 0) ? MatGold : (rank == 1 ? MatNecroPaleGreenGlow : MatSilver);

            // Legs & aristocratic torso
            AddPart(p, "LegL", GetCyl6(), new Vector3(-0.09f, 0.22f + liftY, 0f), Vector3.zero, new Vector3(0.11f, 0.44f, 0.11f), (rank == 1) ? MatNecroDarkGreenArmor : MatObsidian);
            AddPart(p, "LegR", GetCyl6(), new Vector3(0.09f, 0.22f + liftY, 0f), Vector3.zero, new Vector3(0.11f, 0.44f, 0.11f), (rank == 1) ? MatNecroDarkGreenArmor : MatObsidian);
            AddPart(p, "Torso", GetBox(), new Vector3(0f, 0.64f + liftY, 0f), Vector3.zero, new Vector3(0.32f, 0.42f, 0.22f), armorMat);
            AddPart(p, "ChestCrest", GetBox(), new Vector3(0f, 0.66f + liftY, 0.08f), Vector3.zero, new Vector3(0.14f, 0.24f, 0.10f), trimMat);

            // Sweeping dark cloak + iconic high gothic pointed collar
            AddPart(p, "CapeBack", GetFrustum6(), new Vector3(0f, 0.08f + liftY, -0.10f), new Vector3(-10f, 0f, 0f), new Vector3(0.52f, 0.80f, 0.24f), capeMat);
            AddPart(p, "HighCollarL", GetWedge(), new Vector3(-0.16f, 0.98f + liftY, -0.06f), new Vector3(-16f, 18f, 20f), new Vector3(0.06f, 0.28f, 0.20f), collarMat);
            AddPart(p, "HighCollarR", GetWedge(), new Vector3(0.16f, 0.98f + liftY, -0.06f), new Vector3(-16f, -18f, -20f), new Vector3(0.06f, 0.28f, 0.20f), collarMat);

            // Gaunt vampire head + glowing eyes
            AddPart(p, "Head", GetLowSphere(), new Vector3(0f, 0.98f + liftY, 0.02f), Vector3.zero, new Vector3(0.20f, 0.23f, 0.21f), skinMat);
            AddPart(p, "Hair", GetCone6(), new Vector3(0f, 1.04f + liftY, -0.04f), new Vector3(-34f, 0f, 0f), new Vector3(0.22f, 0.18f, 0.24f), MatObsidian);
            AddPart(p, "EyeL", GetOcta(), new Vector3(-0.045f, 1.00f + liftY, 0.11f), Vector3.zero, new Vector3(0.045f, 0.04f, 0.04f), eyeMat);
            AddPart(p, "EyeR", GetOcta(), new Vector3(0.045f, 1.00f + liftY, 0.11f), Vector3.zero, new Vector3(0.045f, 0.04f, 0.04f), eyeMat);

            if (isFlying) // Vampire Lord (dark necrotic green) & Vampire Prince (purple intact)
            {
                Material wingMem = (rank == 1) ? MatSpectreDarkGreen : MatNecroViolet;
                Material pauldronMat = (rank == 1) ? MatNecroDarkGreenArmor : trimMat;
                Material swordBlade = (rank == 1) ? MatNecroPaleGreenGlow : MatSilver;
                Material swordHilt = (rank == 1) ? MatNecroDarkGreenArmor : MatVampCrimson;
                AddPart(p, "BatCloakL", GetBatWingLeft(), new Vector3(-0.12f, 0.78f + liftY, -0.08f), new Vector3(6f, 18f, -6f), new Vector3(0.36f, 0.44f, 0.36f), wingMem);
                AddPart(p, "BatCloakR", GetBatWingRight(), new Vector3(0.12f, 0.78f + liftY, -0.08f), new Vector3(6f, -18f, 6f), new Vector3(0.36f, 0.44f, 0.36f), wingMem);
                AddPart(p, "PauldronL", GetLowSphere(), new Vector3(-0.22f, 0.82f + liftY, 0f), Vector3.zero, new Vector3(0.16f, 0.15f, 0.18f), pauldronMat);
                AddPart(p, "PauldronR", GetLowSphere(), new Vector3(0.22f, 0.82f + liftY, 0f), Vector3.zero, new Vector3(0.16f, 0.15f, 0.18f), pauldronMat);
                AddSwordAssembly(p, new Vector3(0.24f, 0.62f + liftY, 0.18f), new Vector3(42f, 0f, -8f), 0.66f, 0.07f, swordBlade, swordHilt);

                if (rank == 2) // Vampire Prince royal circlet crown
                {
                    AddPart(p, "Crown", GetRing(), new Vector3(0f, 1.12f + liftY, 0.01f), Vector3.zero, new Vector3(0.22f, 0.22f, 0.22f), MatSilver);
                    AddPart(p, "CrownGem", GetOcta(), new Vector3(0f, 1.16f + liftY, 0.10f), Vector3.zero, new Vector3(0.07f, 0.10f, 0.06f), MatRedEyeGlow);
                }
                return 1.38f;
            }

            // R0 Vampire: slender dueling rapier (+X/+Z)
            AddPart(p, "ArmL", GetCyl6(), new Vector3(-0.20f, 0.64f, 0.04f), new Vector3(22f, 0f, 10f), new Vector3(0.09f, 0.34f, 0.09f), armorMat);
            AddPart(p, "ArmR", GetCyl6(), new Vector3(0.20f, 0.64f, 0.04f), new Vector3(22f, 0f, -10f), new Vector3(0.09f, 0.34f, 0.09f), armorMat);
            AddSwordAssembly(p, new Vector3(0.22f, 0.60f, 0.16f), new Vector3(54f, 0f, -6f), 0.58f, 0.045f, MatSilver, MatGold);
            return 1.20f;
        }

        private static float BuildNecroTier5Lich(Transform p, int rank)
        {
            // 2x2 Large Ranged/Caster: Floating robed necromancer over carved dark-stone rune dais, crowned skull, tall skull-topped staff with glowing orb
            // R0 Lich (gravecloth + bronze), R1 Archlich (Upgrade B: dark necrotic green robes/bone + pale-green glow), R2 Lich Master (Upgrade C: purple intact)
            Material robeMat = (rank == 0) ? MatGraveCloth : (rank == 1 ? MatNecroDarkGreenCloth : MatNecroViolet);
            Material trimMat = (rank == 0) ? MatBronze : (rank == 1 ? MatNecroDarkGreenArmor : MatGold);
            Material skullMat = (rank == 1) ? MatNecroDarkGreenBone : MatBone;
            Material orbMat = (rank == 0) ? MatNecroGreenGlow : (rank == 1 ? MatNecroPaleGreenGlow : MatGhostCyan);

            // Carved hexagonal dark-stone necromantic dais grounded strictly at Y = 0
            AddPart(p, "DaisBase", GetFrustum6(), new Vector3(0f, 0f, 0f), Vector3.zero, new Vector3(1.16f, 0.18f, 1.16f), MatDarkStone);
            AddPart(p, "DaisRuneRing", GetRing(), new Vector3(0f, 0.19f, 0f), Vector3.zero, new Vector3(0.92f, 0.92f, 0.92f), orbMat);

            float floatY = 0.26f;

            // Tall floating necromancer robes + wide ritual shoulder mantle
            AddPart(p, "LichSkirt", GetFrustum6(), new Vector3(0f, floatY, 0f), Vector3.zero, new Vector3(0.76f, 0.78f, 0.66f), robeMat);
            AddPart(p, "LichTorso", GetBox(), new Vector3(0f, 0.92f + floatY, 0f), Vector3.zero, new Vector3(0.46f, 0.44f, 0.32f), robeMat);
            AddPart(p, "LichStole", GetBox(), new Vector3(0f, 0.72f + floatY, 0.14f), Vector3.zero, new Vector3(0.18f, 0.72f, 0.12f), (rank == 1) ? MatNecroPaleGreenGlow : trimMat);
            AddPart(p, "MantleL", GetWedge(), new Vector3(-0.34f, 1.12f + floatY, -0.02f), new Vector3(0f, 0f, 24f), new Vector3(0.24f, 0.18f, 0.34f), trimMat);
            AddPart(p, "MantleR", GetWedge(), new Vector3(0.34f, 1.12f + floatY, -0.02f), new Vector3(0f, 0f, -24f), new Vector3(0.24f, 0.18f, 0.34f), trimMat);

            // Crowned skull head
            AddPart(p, "Skull", GetLowSphere(), new Vector3(0f, 1.30f + floatY, 0.03f), Vector3.zero, new Vector3(0.26f, 0.28f, 0.26f), skullMat);
            AddPart(p, "EyeL", GetOcta(), new Vector3(-0.06f, 1.32f + floatY, 0.15f), Vector3.zero, new Vector3(0.055f, 0.045f, 0.04f), orbMat);
            AddPart(p, "EyeR", GetOcta(), new Vector3(0.06f, 1.32f + floatY, 0.15f), Vector3.zero, new Vector3(0.055f, 0.045f, 0.04f), orbMat);
            // Tall necromancer crown (taller & richer on Archlich / Lich Master)
            float crownH = (rank == 0) ? 0.26f : 0.36f;
            AddPart(p, "Crown", GetCone6(), new Vector3(0f, 1.38f + floatY, 0f), Vector3.zero, new Vector3(0.30f, crownH, 0.30f), trimMat);

            // Tall skull-topped staff (+X/+Z) with glowing death-cloud orb
            AddPart(p, "StaffShaft", GetCyl6(), new Vector3(0.38f, 0.78f + floatY, 0.20f), new Vector3(14f, 0f, -6f), new Vector3(0.065f, 1.38f, 0.065f), (rank == 1) ? MatNecroDarkGreenArmor : MatObsidian);
            AddPart(p, "StaffSkull", GetLowSphere(), new Vector3(0.44f, 1.44f + floatY, 0.36f), Vector3.zero, new Vector3(0.18f, 0.18f, 0.18f), skullMat);
            AddPart(p, "StaffOrb", GetOcta(), new Vector3(0.45f, 1.62f + floatY, 0.38f), Vector3.zero, new Vector3(0.22f, 0.24f, 0.22f), orbMat);

            if (rank == 1) // Archlich (Upgrade B): floating dark-green necromantic tome (-X) + vivid pale-green crown rune
            {
                AddPart(p, "CrownRune", GetCyl8(), new Vector3(0f, 1.40f + floatY, 0f), Vector3.zero, new Vector3(0.31f, 0.055f, 0.31f), MatNecroPaleGreenGlow);
                AddPart(p, "Grimoire", GetBox(), new Vector3(-0.42f, 0.98f + floatY, 0.22f), new Vector3(24f, 20f, -12f), new Vector3(0.24f, 0.08f, 0.30f), MatNecroDarkGreenArmor);
                AddPart(p, "GrimoireGlow", GetOcta(), new Vector3(-0.42f, 1.12f + floatY, 0.22f), Vector3.zero, new Vector3(0.15f, 0.18f, 0.15f), MatNecroPaleGreenGlow);
                return 1.94f;
            }
            if (rank == 2) // Lich Master: twin orbiting cyan soul crystals + horned crown
            {
                AddPart(p, "CrownHornL", GetCone6(), new Vector3(-0.18f, 1.50f + floatY, 0.02f), new Vector3(12f, 0f, 34f), new Vector3(0.09f, 0.26f, 0.09f), MatGold);
                AddPart(p, "CrownHornR", GetCone6(), new Vector3(0.18f, 1.50f + floatY, 0.02f), new Vector3(12f, 0f, -34f), new Vector3(0.09f, 0.26f, 0.09f), MatGold);
                AddPart(p, "SoulCrystalL", GetOcta(), new Vector3(-0.46f, 1.10f + floatY, 0.16f), new Vector3(18f, 18f, 0f), new Vector3(0.14f, 0.24f, 0.14f), MatGhostCyan);
                AddPart(p, "SoulCrystalR", GetOcta(), new Vector3(-0.34f, 1.38f + floatY, -0.14f), new Vector3(-14f, 24f, 0f), new Vector3(0.12f, 0.20f, 0.12f), MatNecroGreenGlow);
                return 1.96f;
            }
            return 1.88f;
        }

        private static float BuildNecroTier6Wight(Transform p, int rank)
        {
            // 2x2 Large Melee: Tall armored spectral reaper, hooded cowl, tattered cloak, curved war scythe / howling aura blades (Banshee)
            // R0 Wight (gravecloth + rust iron), R1 Wraith (Upgrade B: dark necrotic green cloak/armor + pale-green glow), R2 Banshee (Upgrade C: purple intact)
            Material cloakMat = (rank == 0) ? MatGraveCloth : (rank == 1 ? MatNecroDarkGreenCloth : MatNecroViolet);
            Material armorMat = (rank == 0) ? MatRustIron : (rank == 1 ? MatNecroDarkGreenArmor : MatSilver);
            Material glowMat = (rank == 0) ? MatNecroGreenGlow : (rank == 1 ? MatNecroPaleGreenGlow : MatGhostViolet);

            // Wide sweeping tattered reaper cloak grounded near Y = 0.02
            AddPart(p, "CloakBase", GetFrustum6(), new Vector3(0f, 0.02f, -0.04f), Vector3.zero, new Vector3(0.96f, 0.94f, 0.82f), cloakMat);
            AddPart(p, "CloakTrail", GetWedge(), new Vector3(0f, 0.36f, -0.44f), new Vector3(-28f, 0f, 0f), new Vector3(0.68f, 0.64f, 0.24f), cloakMat);

            // Tall armored reaper chest + jagged spiked pauldrons
            AddPart(p, "ChestPlate", GetBox(), new Vector3(0f, 1.12f, 0.02f), Vector3.zero, new Vector3(0.52f, 0.50f, 0.36f), armorMat);
            AddPart(p, "PauldronL", GetCone6(), new Vector3(-0.36f, 1.24f, 0.02f), new Vector3(0f, 0f, 42f), new Vector3(0.28f, 0.34f, 0.30f), armorMat);
            AddPart(p, "PauldronR", GetCone6(), new Vector3(0.36f, 1.24f, 0.02f), new Vector3(0f, 0f, -42f), new Vector3(0.28f, 0.34f, 0.30f), armorMat);

            // Deep reaper hood + shadowed face + glowing eyes
            AddPart(p, "Hood", GetCone6(), new Vector3(0f, 1.40f, -0.06f), new Vector3(-26f, 0f, 0f), new Vector3(0.46f, 0.46f, 0.50f), cloakMat);
            AddPart(p, "VoidFace", GetLowSphere(), new Vector3(0f, 1.52f, 0.06f), Vector3.zero, new Vector3(0.22f, 0.24f, 0.20f), MatObsidian);
            AddPart(p, "EyeL", GetOcta(), new Vector3(-0.055f, 1.54f, 0.16f), Vector3.zero, new Vector3(0.055f, 0.045f, 0.04f), glowMat);
            AddPart(p, "EyeR", GetOcta(), new Vector3(0.055f, 1.54f, 0.16f), Vector3.zero, new Vector3(0.055f, 0.045f, 0.04f), glowMat);

            if (rank == 2) // Banshee: mourning veil + howling aura ring + twin spectral howl blades
            {
                AddPart(p, "HowlHalo", GetRing(), new Vector3(0f, 1.52f, 0.10f), new Vector3(82f, 0f, 0f), new Vector3(0.58f, 0.58f, 0.58f), MatGhostViolet);
                AddPart(p, "VeilRibbonL", GetWedge(), new Vector3(-0.32f, 1.10f, -0.18f), new Vector3(-18f, 14f, 22f), new Vector3(0.10f, 0.68f, 0.24f), MatGhostCyan);
                AddPart(p, "VeilRibbonR", GetWedge(), new Vector3(0.32f, 1.10f, -0.18f), new Vector3(-18f, -14f, -22f), new Vector3(0.10f, 0.68f, 0.24f), MatGhostCyan);
                // Twin spectral sickle-blades (+X and -X angled forward)
                AddPart(p, "HowlBladeL", GetScytheBlade(), new Vector3(-0.40f, 1.10f, 0.34f), new Vector3(24f, -16f, 18f), new Vector3(0.76f, 0.76f, 0.76f), MatGhostViolet);
                AddPart(p, "HowlBladeR", GetScytheBlade(), new Vector3(0.40f, 1.10f, 0.34f), new Vector3(24f, 16f, -18f), new Vector3(0.76f, 0.76f, 0.76f), MatGhostViolet);
                return 1.88f;
            }

            // Wight / Wraith: massive curved two-handed war scythe (+X/+Z)
            Material bladeMat = (rank == 1) ? MatNecroPaleGreenGlow : MatSilver;
            AddPart(p, "ScytheShaft", GetCyl6(), new Vector3(0.34f, 0.96f, 0.24f), new Vector3(24f, 0f, -8f), new Vector3(0.065f, 1.66f, 0.065f), (rank == 1) ? MatNecroDarkGreenArmor : MatObsidian);
            AddPart(p, "ScytheBlade", GetScytheBlade(), new Vector3(0.38f, 1.68f, 0.54f), new Vector3(14f, 0f, -8f), new Vector3(1.05f, 1.05f, 1.05f), bladeMat);

            if (rank == 1) // Wraith (Upgrade B): glowing pale-green chest core + dark necrotic green bone horns
            {
                AddPart(p, "ChestCore", GetOcta(), new Vector3(0f, 1.14f, 0.20f), Vector3.zero, new Vector3(0.20f, 0.26f, 0.15f), MatNecroPaleGreenGlow);
                AddPart(p, "WraithHornL", GetCone6(), new Vector3(-0.18f, 1.66f, 0.02f), new Vector3(12f, 0f, 34f), new Vector3(0.09f, 0.28f, 0.09f), MatNecroDarkGreenBone);
                AddPart(p, "WraithHornR", GetCone6(), new Vector3(0.18f, 1.66f, 0.02f), new Vector3(12f, 0f, -34f), new Vector3(0.09f, 0.28f, 0.09f), MatNecroDarkGreenBone);
                return 1.96f;
            }
            return 1.88f;
        }

        private static float BuildNecroTier7Dragon(Transform p, int rank)
        {
            // 2x2 Large Flyer: Skeletal rearing undead dragon with segmented spine, ribcage, horned skull, jaw, tail, wide bat wings
            // R0 Bone Dragon (ivory bone + dark wings), R1 Spectral Dragon (Upgrade B: dark necrotic green bone/wings + pale-green glow), R2 Ghost Dragon (Upgrade C: purple intact)
            Material boneMat = (rank == 0) ? MatBone : (rank == 1 ? MatNecroDarkGreenBone : MatGhostBone);
            Material wingMat = (rank == 0) ? MatWingDark : (rank == 1 ? MatSpectreDarkGreen : MatGhostViolet);
            Material glowMat = (rank == 0) ? MatNecroGreenGlow : (rank == 1 ? MatNecroPaleGreenGlow : MatGhostCyan);

            float hoverY = 0.14f;

            // Skeletal hind legs & claws
            AddPart(p, "HindLegL", GetCyl6(), new Vector3(-0.28f, 0.30f + hoverY * 0.5f, -0.32f), new Vector3(-18f, 0f, 0f), new Vector3(0.14f, 0.58f, 0.14f), boneMat);
            AddPart(p, "HindLegR", GetCyl6(), new Vector3(0.28f, 0.30f + hoverY * 0.5f, -0.32f), new Vector3(-18f, 0f, 0f), new Vector3(0.14f, 0.58f, 0.14f), boneMat);
            AddPart(p, "ForeClawL", GetCyl6(), new Vector3(-0.17f, 0.64f + hoverY, 0.30f), new Vector3(-30f, 0f, -17f), new Vector3(0.11f, 0.44f, 0.11f), boneMat);
            AddPart(p, "ForeClawR", GetCyl6(), new Vector3(0.17f, 0.64f + hoverY, 0.30f), new Vector3(-30f, 0f, 17f), new Vector3(0.11f, 0.44f, 0.11f), boneMat);

            // Segmented dorsal spine + skeletal ribcage (rearing upward from -Z to +Z)
            AddPart(p, "Pelvis", GetBox(), new Vector3(0f, 0.58f + hoverY, -0.34f), new Vector3(-12f, 0f, 0f), new Vector3(0.46f, 0.22f, 0.34f), boneMat);
            AddPart(p, "SpineBody", GetCyl6(), new Vector3(0f, 0.78f + hoverY, -0.02f), new Vector3(64f, 0f, 0f), new Vector3(0.14f, 0.80f, 0.14f), boneMat);
            for (int r = 0; r < 4; r++)
            {
                float t = r / 3f;
                float ry = Mathf.Lerp(0.66f, 0.96f, t) + hoverY;
                float rz = Mathf.Lerp(-0.20f, 0.22f, t);
                float rw = Mathf.Lerp(0.40f, 0.58f, t);
                AddPart(p, "Rib" + r, GetBox(), new Vector3(0f, ry, rz), new Vector3(-24f, 0f, 0f), new Vector3(rw, 0.08f, 0.28f), boneMat);
            }

            if (rank >= 1) // Glowing necrotic core inside ribcage for Spectral / Ghost Dragon
            {
                AddPart(p, "SoulCore", GetOcta(), new Vector3(0f, 0.80f + hoverY, 0.04f), Vector3.zero, new Vector3(0.28f, 0.36f, 0.36f), glowMat);
            }

            // Segmented skeletal tail curving back (-Z)
            AddPart(p, "Tail1", GetCyl6(), new Vector3(0f, 0.54f + hoverY, -0.58f), new Vector3(76f, 0f, 0f), new Vector3(0.12f, 0.36f, 0.12f), boneMat);
            AddPart(p, "Tail2", GetCone6(), new Vector3(0f, 0.52f + hoverY, -0.76f), new Vector3(-92f, 0f, 0f), new Vector3(0.13f, 0.36f, 0.13f), boneMat);

            // Arched skeletal neck + horned dragon skull + open lower jaw (+Z)
            AddPart(p, "Neck1", GetCyl6(), new Vector3(0f, 1.12f + hoverY, 0.28f), new Vector3(14f, 0f, 0f), new Vector3(0.14f, 0.36f, 0.14f), boneMat);
            AddPart(p, "Neck2", GetCyl6(), new Vector3(0f, 1.36f + hoverY, 0.38f), new Vector3(32f, 0f, 0f), new Vector3(0.13f, 0.30f, 0.13f), boneMat);
            AddPart(p, "DragonSkull", GetBox(), new Vector3(0f, 1.48f + hoverY, 0.56f), new Vector3(14f, 0f, 0f), new Vector3(0.28f, 0.20f, 0.44f), boneMat);
            AddPart(p, "DragonJaw", GetBox(), new Vector3(0f, 1.35f + hoverY, 0.58f), new Vector3(36f, 0f, 0f), new Vector3(0.22f, 0.09f, 0.34f), boneMat);
            AddPart(p, "DragonHornL", GetCone6(), new Vector3(-0.14f, 1.58f + hoverY, 0.40f), new Vector3(-42f, 0f, 24f), new Vector3(0.09f, 0.34f, 0.09f), boneMat);
            AddPart(p, "DragonHornR", GetCone6(), new Vector3(0.14f, 1.58f + hoverY, 0.40f), new Vector3(-42f, 0f, -24f), new Vector3(0.09f, 0.34f, 0.09f), boneMat);
            AddPart(p, "EyeL", GetOcta(), new Vector3(-0.09f, 1.52f + hoverY, 0.66f), Vector3.zero, new Vector3(0.07f, 0.06f, 0.06f), glowMat);
            AddPart(p, "EyeR", GetOcta(), new Vector3(0.09f, 1.52f + hoverY, 0.66f), Vector3.zero, new Vector3(0.07f, 0.06f, 0.06f), glowMat);

            // Wide skeletal/ectoplasmic bat wings (wingspan strictly <= 1.64m)
            AddPart(p, "DragonWingL", GetBatWingLeft(), new Vector3(-0.18f, 1.02f + hoverY, 0.04f), new Vector3(8f, 14f, -12f), new Vector3(0.82f, 0.88f, 0.72f), wingMat);
            AddPart(p, "DragonWingR", GetBatWingRight(), new Vector3(0.18f, 1.02f + hoverY, 0.04f), new Vector3(8f, -14f, 12f), new Vector3(0.82f, 0.88f, 0.72f), wingMat);
            // Wing leading bone spars
            AddPart(p, "WingSparL", GetCyl6(), new Vector3(-0.48f, 1.36f + hoverY, -0.02f), new Vector3(6f, 12f, 54f), new Vector3(0.07f, 0.72f, 0.07f), boneMat);
            AddPart(p, "WingSparR", GetCyl6(), new Vector3(0.48f, 1.36f + hoverY, -0.02f), new Vector3(6f, -12f, -54f), new Vector3(0.07f, 0.72f, 0.07f), boneMat);

            return 1.94f;
        }

        // =========================================================================
        // SHARED COMPOSITE SUB-ASSEMBLIES (HUMANOID, BOW, SWORD)
        // =========================================================================

        private static void AddHumanoidBase(
            Transform p,
            float shoulderW,
            float legH,
            float torsoD,
            float torsoW,
            Material legMat,
            Material torsoMat,
            Material headMat,
            float leanDeg)
        {
            float legX = torsoW * 0.30f;
            AddPart(p, "LegL", GetCyl6(), new Vector3(-legX, legH * 0.5f, 0f), Vector3.zero, new Vector3(0.11f, legH, 0.11f), legMat);
            AddPart(p, "LegR", GetCyl6(), new Vector3(legX, legH * 0.5f, 0f), Vector3.zero, new Vector3(0.11f, legH, 0.11f), legMat);
            AddPart(p, "Torso", GetBox(), new Vector3(0f, legH + 0.20f, 0f), new Vector3(leanDeg, 0f, 0f), new Vector3(torsoW, 0.40f, torsoD), torsoMat);
            AddPart(p, "ArmL", GetCyl6(), new Vector3(-shoulderW * 0.62f, legH + 0.18f, 0.04f), new Vector3(22f, 0f, 10f), new Vector3(0.095f, 0.34f, 0.095f), torsoMat);
            AddPart(p, "ArmR", GetCyl6(), new Vector3(shoulderW * 0.62f, legH + 0.18f, 0.04f), new Vector3(22f, 0f, -10f), new Vector3(0.095f, 0.34f, 0.095f), torsoMat);
            AddPart(p, "Head", GetLowSphere(), new Vector3(0f, legH + 0.52f, 0.01f), Vector3.zero, new Vector3(0.21f, 0.23f, 0.21f), headMat);
        }

        private static Material MatBowString => GetLit("Shared_BowString", new Color(0.86f, 0.82f, 0.72f), 0.15f, 0.0f);

        private static void AddBowAssembly(Transform p, float x, float y, float z, float bowHeight, Material limbMat, Material tipMat)
        {
            float limbLen = bowHeight * 0.54f;
            AddPart(p, "BowUpper", GetBox(), new Vector3(x, y + limbLen * 0.44f, z - 0.03f), new Vector3(-28f, 0f, 0f), new Vector3(0.045f, limbLen, 0.045f), limbMat);
            AddPart(p, "BowLower", GetBox(), new Vector3(x, y - limbLen * 0.44f, z - 0.03f), new Vector3(28f, 0f, 0f), new Vector3(0.045f, limbLen, 0.045f), limbMat);
            AddPart(p, "Arrow", GetCyl6(), new Vector3(x, y, z + 0.04f), new Vector3(90f, 0f, 0f), new Vector3(0.025f, 0.44f, 0.025f), tipMat);

            // The string, in two halves that meet where the arrow is drawn
            Quaternion tilt = Quaternion.Euler(-28f, 0f, 0f);
            Vector3 tip = new Vector3(0f, limbLen * 0.44f, -0.03f) + tilt * new Vector3(0f, limbLen * 0.5f, 0f);
            for (int side = -1; side <= 1; side += 2)
            {
                AddPart(p, side > 0 ? "BowStringTop" : "BowStringBottom", GetCyl6(), new Vector3(x, y + side * tip.y * 0.5f, z + tip.z), Vector3.zero, new Vector3(0.01f, tip.y, 0.01f), MatBowString);
            }
        }

        private static void AddSwordAssembly(Transform p, Vector3 hiltPos, Vector3 eulerRot, float bladeLen, float bladeWidth, Material bladeMat, Material hiltMat)
        {
            Quaternion rot = Quaternion.Euler(eulerRot);
            AddPart(p, "SwordGuard", GetBox(), hiltPos, eulerRot, new Vector3(bladeWidth * 2.6f, 0.045f, 0.055f), hiltMat);
            Vector3 bladeCenter = hiltPos + rot * new Vector3(0f, bladeLen * 0.5f, 0f);
            AddPart(p, "SwordBlade", GetBox(), bladeCenter, eulerRot, new Vector3(bladeWidth, bladeLen, 0.035f), bladeMat);
            Vector3 tipBase = hiltPos + rot * new Vector3(0f, bladeLen, 0f);
            AddPart(p, "SwordTip", GetCone6(), tipBase, eulerRot, new Vector3(bladeWidth, 0.14f, 0.04f), bladeMat);
        }

        /// <summary>
        /// Builds a grounded 4-legged beast/steed body (+Z forward, hooves/paws strictly at Y = 0)
        /// and returns the local position at the top of the neck for attaching Head / MountHead.
        /// </summary>
        private static Vector3 AddQuadrupedBody(
            Transform p,
            float bodyW,
            float bodyH,
            float bodyLen,
            float legH,
            float legThick,
            float neckLen,
            float neckPitchDeg,
            Material coatMat,
            Material legMat,
            Material hoofMat,
            Material tailMat,
            bool archedTail = false)
        {
            float legX = bodyW * 0.38f;
            float legZFront = bodyLen * 0.34f;
            float legZBack = -bodyLen * 0.36f;
            float hoofH = Mathf.Clamp(legH * 0.16f, 0.06f, 0.12f);
            float bodyY = legH + bodyH * 0.34f;

            // 4 articulated legs + grounded hooves/paws (min Y == 0)
            AddPart(p, "LegFL", GetCyl6(), new Vector3(-legX, legH * 0.5f, legZFront), new Vector3(6f, 0f, 0f), new Vector3(legThick, legH, legThick), legMat);
            AddPart(p, "LegFR", GetCyl6(), new Vector3(legX, legH * 0.5f, legZFront), new Vector3(6f, 0f, 0f), new Vector3(legThick, legH, legThick), legMat);
            AddPart(p, "LegBL", GetCyl6(), new Vector3(-legX, legH * 0.5f, legZBack), new Vector3(-8f, 0f, 0f), new Vector3(legThick * 1.08f, legH, legThick * 1.08f), legMat);
            AddPart(p, "LegBR", GetCyl6(), new Vector3(legX, legH * 0.5f, legZBack), new Vector3(-8f, 0f, 0f), new Vector3(legThick * 1.08f, legH, legThick * 1.08f), legMat);

            AddPart(p, "HoofFL", GetCyl6(), new Vector3(-legX, hoofH * 0.5f, legZFront + 0.02f), Vector3.zero, new Vector3(legThick * 1.18f, hoofH, legThick * 1.24f), hoofMat);
            AddPart(p, "HoofFR", GetCyl6(), new Vector3(legX, hoofH * 0.5f, legZFront + 0.02f), Vector3.zero, new Vector3(legThick * 1.18f, hoofH, legThick * 1.24f), hoofMat);
            AddPart(p, "HoofBL", GetCyl6(), new Vector3(-legX, hoofH * 0.5f, legZBack - 0.02f), Vector3.zero, new Vector3(legThick * 1.18f, hoofH, legThick * 1.24f), hoofMat);
            AddPart(p, "HoofBR", GetCyl6(), new Vector3(legX, hoofH * 0.5f, legZBack - 0.02f), Vector3.zero, new Vector3(legThick * 1.18f, hoofH, legThick * 1.24f), hoofMat);

            // Muscular chest, torso barrel, and haunches
            AddPart(p, "Torso", GetBox(), new Vector3(0f, bodyY, 0f), Vector3.zero, new Vector3(bodyW, bodyH, bodyLen * 0.88f), coatMat);
            AddPart(p, "Chest", GetLowSphere(), new Vector3(0f, bodyY + bodyH * 0.06f, bodyLen * 0.34f), Vector3.zero, new Vector3(bodyW * 1.06f, bodyH * 1.06f, bodyLen * 0.44f), coatMat);
            AddPart(p, "Haunch", GetLowSphere(), new Vector3(0f, bodyY, -bodyLen * 0.36f), Vector3.zero, new Vector3(bodyW * 1.04f, bodyH * 1.02f, bodyLen * 0.44f), coatMat);

            // Tail (-Z)
            if (archedTail)
            {
                AddPart(p, "Tail", GetCyl6(), new Vector3(0f, bodyY + bodyH * 0.14f, -bodyLen * 0.62f), new Vector3(-48f, 0f, 0f), new Vector3(bodyW * 0.18f, bodyLen * 0.48f, bodyW * 0.18f), tailMat);
            }
            else
            {
                AddPart(p, "Tail", GetCone6(), new Vector3(0f, bodyY - bodyH * 0.10f, -bodyLen * 0.56f), new Vector3(-156f, 0f, 0f), new Vector3(bodyW * 0.34f, bodyLen * 0.52f, bodyW * 0.34f), tailMat);
            }

            // Neck angled forward/up (+Z/+Y)
            Vector3 neckBase = new Vector3(0f, bodyY + bodyH * 0.24f, bodyLen * 0.42f);
            float rad = neckPitchDeg * Mathf.Deg2Rad;
            Vector3 neckDir = new Vector3(0f, Mathf.Cos(rad), Mathf.Sin(rad));
            Vector3 neckMid = neckBase + neckDir * (neckLen * 0.48f);
            AddPart(p, "Neck", GetCyl6(), neckMid, new Vector3(neckPitchDeg, 0f, 0f), new Vector3(bodyW * 0.50f, neckLen, bodyW * 0.54f), coatMat);

            return neckBase + neckDir * neckLen;
        }

        /// <summary>
        /// Builds an armored/scaled rearing dragon chassis using RuntimePortraitStudio's canonical
        /// DragonSkull / DragonJaw / DragonHornL / DragonHornR / EyeL / EyeR / Neck2 part names.
        /// </summary>
        private static void AddDragonChassis(
            Transform p,
            float scale,
            float hoverY,
            Material bodyMat,
            Material bellyMat,
            Material wingMat,
            Material hornMat,
            Material eyeMat,
            Material crestMat,
            bool includeWings = true)
        {
            float s = Mathf.Clamp(scale, 0.70f, 1.25f);

            // Hind legs & foreclaws
            AddPart(p, "HindLegL", GetCyl6(), new Vector3(-0.28f * s, 0.28f * s + hoverY * 0.4f, -0.32f * s), new Vector3(-16f, 0f, 0f), new Vector3(0.18f * s, 0.56f * s, 0.19f * s), bodyMat);
            AddPart(p, "HindLegR", GetCyl6(), new Vector3(0.28f * s, 0.28f * s + hoverY * 0.4f, -0.32f * s), new Vector3(-16f, 0f, 0f), new Vector3(0.18f * s, 0.56f * s, 0.19f * s), bodyMat);
            AddPart(p, "ForeClawL", GetCyl6(), new Vector3(-0.26f * s, 0.42f * s + hoverY * 0.7f, 0.24f * s), new Vector3(26f, 0f, 10f), new Vector3(0.14f * s, 0.48f * s, 0.14f * s), bodyMat);
            AddPart(p, "ForeClawR", GetCyl6(), new Vector3(0.26f * s, 0.42f * s + hoverY * 0.7f, 0.24f * s), new Vector3(26f, 0f, -10f), new Vector3(0.14f * s, 0.48f * s, 0.14f * s), bodyMat);

            // Scaled rearing body + armored belly plate
            AddPart(p, "Haunch", GetLowSphere(), new Vector3(0f, 0.58f * s + hoverY, -0.32f * s), Vector3.zero, new Vector3(0.56f * s, 0.44f * s, 0.52f * s), bodyMat);
            AddPart(p, "DragonTorso", GetLowSphere(), new Vector3(0f, 0.80f * s + hoverY, 0.04f * s), new Vector3(20f, 0f, 0f), new Vector3(0.58f * s, 0.54f * s, 0.74f * s), bodyMat);
            AddPart(p, "BellyPlate", GetBox(), new Vector3(0f, 0.72f * s + hoverY, 0.14f * s), new Vector3(24f, 0f, 0f), new Vector3(0.40f * s, 0.36f * s, 0.52f * s), bellyMat);

            // Sweeping segmented dragon tail (-Z)
            AddPart(p, "Tail1", GetCyl6(), new Vector3(0f, 0.54f * s + hoverY, -0.58f * s), new Vector3(78f, 0f, 0f), new Vector3(0.22f * s, 0.42f * s, 0.22f * s), bodyMat);
            AddPart(p, "Tail2", GetCone6(), new Vector3(0f, 0.50f * s + hoverY, -0.78f * s), new Vector3(-94f, 0f, 0f), new Vector3(0.18f * s, 0.42f * s, 0.18f * s), bodyMat);

            // Arched armored neck + dorsal spine crests
            AddPart(p, "Neck1", GetCyl6(), new Vector3(0f, 1.12f * s + hoverY, 0.28f * s), new Vector3(14f, 0f, 0f), new Vector3(0.24f * s, 0.38f * s, 0.25f * s), bodyMat);
            AddPart(p, "Neck2", GetCyl6(), new Vector3(0f, 1.36f * s + hoverY, 0.38f * s), new Vector3(32f, 0f, 0f), new Vector3(0.21f * s, 0.32f * s, 0.22f * s), bodyMat);

            for (int c = 0; c < 4; c++)
            {
                float t = c / 3f;
                float cy = Mathf.Lerp(0.86f, 1.40f, t) * s + hoverY;
                float cz = Mathf.Lerp(-0.22f, 0.28f, t) * s;
                AddPart(p, "DorsalCrest_" + c, GetWedge(), new Vector3(0f, cy, cz), new Vector3(-28f, 0f, 0f), new Vector3(0.08f * s, 0.18f * s, 0.18f * s), crestMat);
            }

            // Horned dragon skull + jaw + glowing eyes (+Z)
            AddPart(p, "DragonSkull", GetBox(), new Vector3(0f, 1.48f * s + hoverY, 0.56f * s), new Vector3(14f, 0f, 0f), new Vector3(0.30f * s, 0.22f * s, 0.46f * s), bodyMat);
            AddPart(p, "DragonJaw", GetBox(), new Vector3(0f, 1.35f * s + hoverY, 0.58f * s), new Vector3(34f, 0f, 0f), new Vector3(0.24f * s, 0.10f * s, 0.36f * s), bellyMat);
            AddPart(p, "DragonHornL", GetCone6(), new Vector3(-0.14f * s, 1.58f * s + hoverY, 0.40f * s), new Vector3(-44f, 0f, 24f), new Vector3(0.09f * s, 0.36f * s, 0.09f * s), hornMat);
            AddPart(p, "DragonHornR", GetCone6(), new Vector3(0.14f * s, 1.58f * s + hoverY, 0.40f * s), new Vector3(-44f, 0f, -24f), new Vector3(0.09f * s, 0.36f * s, 0.09f * s), hornMat);
            AddPart(p, "EyeL", GetOcta(), new Vector3(-0.10f * s, 1.52f * s + hoverY, 0.66f * s), Vector3.zero, new Vector3(0.07f * s, 0.06f * s, 0.06f * s), eyeMat);
            AddPart(p, "EyeR", GetOcta(), new Vector3(0.10f * s, 1.52f * s + hoverY, 0.66f * s), Vector3.zero, new Vector3(0.07f * s, 0.06f * s, 0.06f * s), eyeMat);

            if (includeWings && wingMat != null)
            {
                AddPart(p, "DragonWingL", GetBatWingLeft(), new Vector3(-0.20f * s, 1.02f * s + hoverY, 0.04f * s), new Vector3(8f, 14f, -12f), new Vector3(0.84f * s, 0.90f * s, 0.72f * s), wingMat);
                AddPart(p, "DragonWingR", GetBatWingRight(), new Vector3(0.20f * s, 1.02f * s + hoverY, 0.04f * s), new Vector3(8f, -14f, 12f), new Vector3(0.84f * s, 0.90f * s, 0.72f * s), wingMat);
                AddPart(p, "WingSparL", GetCyl6(), new Vector3(-0.50f * s, 1.36f * s + hoverY, -0.02f * s), new Vector3(6f, 12f, 54f), new Vector3(0.075f * s, 0.74f * s, 0.075f * s), bodyMat);
                AddPart(p, "WingSparR", GetCyl6(), new Vector3(0.50f * s, 1.36f * s + hoverY, -0.02f * s), new Vector3(6f, -12f, -54f), new Vector3(0.075f * s, 0.74f * s, 0.075f * s), bodyMat);
            }
        }

        /// <summary>
        /// Builds a symmetrical pair of sculpted two-segment curved or ram-curled horns.
        /// </summary>
        private static void AddHornPair(
            Transform p,
            string prefix,
            Vector3 headCenter,
            float spreadX,
            float upY,
            float forwardZ,
            float length,
            float thickness,
            float tiltX,
            float splayZ,
            Material hornMat,
            bool ramCurl = false)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                string tag = side < 0 ? "L" : "R";
                Vector3 basePos = headCenter + new Vector3(side * spreadX, upY, forwardZ);
                Vector3 baseEuler = new Vector3(tiltX, 0f, -side * splayZ);
                Quaternion baseRot = Quaternion.Euler(baseEuler);

                float seg1Len = length * 0.55f;
                AddPart(p, $"{prefix}Base{tag}", GetCyl6(), basePos + baseRot * new Vector3(0f, seg1Len * 0.45f, 0f), baseEuler, new Vector3(thickness, seg1Len, thickness), hornMat);

                Vector3 tipOrigin = basePos + baseRot * new Vector3(0f, seg1Len * 0.88f, 0f);
                Vector3 tipEuler = ramCurl
                    ? new Vector3(tiltX + 48f, side * 18f, -side * (splayZ + 22f))
                    : new Vector3(tiltX - 24f, 0f, -side * (splayZ * 0.45f));
                AddPart(p, $"{prefix}Tip{tag}", GetCone6(), tipOrigin, tipEuler, new Vector3(thickness * 0.92f, length * 0.62f, thickness * 0.92f), hornMat);
            }
        }

        /// <summary>
        /// Builds layered faceted flame tongues (Inferno B) or billowing dark smoke/fume clusters (Inferno C).
        /// </summary>
        private static void AddFlameOrFumePlume(
            Transform p,
            string prefix,
            Vector3 basePos,
            float scale,
            int tongues,
            Material primaryMat,
            Material coreMat,
            bool isSmokeFume = false)
        {
            int count = Mathf.Clamp(tongues, 1, 5);
            for (int i = 0; i < count; i++)
            {
                float frac = count == 1 ? 0.5f : (i / (float)(count - 1));
                float angle = (frac - 0.5f) * 44f;
                float offX = (frac - 0.5f) * 0.16f * scale;
                float offZ = (i % 2 == 0 ? -0.04f : 0.04f) * scale;
                float hMult = 1.0f - Mathf.Abs(frac - 0.5f) * 0.45f;

                if (isSmokeFume)
                {
                    float puffY = (0.08f + i * 0.06f) * scale;
                    Vector3 puffPos = basePos + new Vector3(offX * 1.15f, puffY, offZ - 0.05f * i * scale);
                    float puffSize = (0.15f + 0.06f * hMult) * scale;
                    AddPart(p, $"{prefix}_Fume{i}", GetLowSphere(), puffPos, new Vector3(12f * i, 24f * i, angle * 0.5f), new Vector3(puffSize, puffSize * 1.12f, puffSize), (i == 0 && coreMat != null) ? coreMat : primaryMat);
                }
                else
                {
                    Vector3 tonguePos = basePos + new Vector3(offX, 0f, offZ);
                    Vector3 tongueRot = new Vector3(-12f - (i % 2) * 8f, 0f, -angle);
                    AddPart(p, $"{prefix}_Flame{i}", GetCone6(), tonguePos, tongueRot, new Vector3(0.11f * scale, 0.30f * scale * hMult, 0.11f * scale), primaryMat);
                }
            }

            if (!isSmokeFume && coreMat != null)
            {
                AddPart(p, $"{prefix}_Core", GetOcta(), basePos + new Vector3(0f, 0.08f * scale, 0f), Vector3.zero, new Vector3(0.11f * scale, 0.18f * scale, 0.11f * scale), coreMat);
            }
        }

        /// <summary>
        /// Builds a reusable gnarled or ornate caster staff with a glowing arcane focus orb.
        /// </summary>
        private static void AddStaffOrOrb(
            Transform p,
            string prefix,
            Vector3 gripPos,
            Vector3 eulerRot,
            float shaftLen,
            float shaftRadius,
            Material shaftMat,
            Material headMat,
            Material orbMat,
            bool gnarledTop = false)
        {
            Quaternion rot = Quaternion.Euler(eulerRot);
            AddPart(p, $"{prefix}Shaft", GetCyl6(), gripPos, eulerRot, new Vector3(shaftRadius, shaftLen, shaftRadius), shaftMat);

            Vector3 topPos = gripPos + rot * new Vector3(0f, shaftLen * 0.5f, 0f);
            if (gnarledTop)
            {
                AddPart(p, $"{prefix}BranchL", GetCone6(), topPos + rot * new Vector3(-0.04f, -0.02f, 0f), eulerRot + new Vector3(0f, 0f, 28f), new Vector3(shaftRadius * 1.3f, 0.22f, shaftRadius * 1.3f), headMat);
                AddPart(p, $"{prefix}BranchR", GetCone6(), topPos + rot * new Vector3(0.04f, -0.02f, 0f), eulerRot + new Vector3(0f, 0f, -28f), new Vector3(shaftRadius * 1.3f, 0.22f, shaftRadius * 1.3f), headMat);
            }
            else
            {
                AddPart(p, $"{prefix}Ring", GetRing(), topPos + rot * new Vector3(0f, 0.08f, 0f), eulerRot + new Vector3(90f, 0f, 0f), new Vector3(0.20f, 0.20f, 0.20f), headMat);
            }

            if (orbMat != null)
            {
                AddPart(p, $"{prefix}Orb", GetOcta(), topPos + rot * new Vector3(0f, 0.10f, 0f), Vector3.zero, new Vector3(0.15f, 0.18f, 0.15f), orbMat);
            }
        }

        /// <summary>
        /// Builds a heavy single/double-bladed battleaxe or warhammer along its local +Y grip axis.
        /// </summary>
        private static void AddAxeOrHammer(
            Transform p,
            string prefix,
            Vector3 gripPos,
            Vector3 eulerRot,
            float shaftLen,
            float headScale,
            Material shaftMat,
            Material bladeMat,
            Material trimMat,
            bool isHammer = false,
            bool doubleBlade = false)
        {
            Quaternion rot = Quaternion.Euler(eulerRot);
            AddPart(p, $"{prefix}Shaft", GetCyl6(), gripPos, eulerRot, new Vector3(0.052f * headScale, shaftLen, 0.052f * headScale), shaftMat);

            Vector3 headPos = gripPos + rot * new Vector3(0f, shaftLen * 0.42f, 0f);
            AddPart(p, $"{prefix}Collar", GetBox(), headPos, eulerRot, new Vector3(0.10f * headScale, 0.14f * headScale, 0.12f * headScale), trimMat);

            if (isHammer)
            {
                AddPart(p, $"{prefix}HammerHead", GetCyl6(), headPos, eulerRot + new Vector3(0f, 0f, 90f), new Vector3(0.22f * headScale, 0.34f * headScale, 0.22f * headScale), bladeMat);
                AddPart(p, $"{prefix}HammerSpike", GetCone6(), headPos + rot * new Vector3(0f, 0.10f * headScale, 0f), eulerRot, new Vector3(0.10f * headScale, 0.16f * headScale, 0.10f * headScale), trimMat);
            }
            else
            {
                AddPart(p, $"{prefix}BladeF", GetWedge(), headPos + rot * new Vector3(0f, 0f, 0.16f * headScale), eulerRot + new Vector3(90f, 0f, 0f), new Vector3(0.06f * headScale, 0.28f * headScale, 0.34f * headScale), bladeMat);
                if (doubleBlade)
                {
                    AddPart(p, $"{prefix}BladeB", GetWedge(), headPos + rot * new Vector3(0f, 0f, -0.16f * headScale), eulerRot + new Vector3(-90f, 0f, 0f), new Vector3(0.06f * headScale, 0.26f * headScale, 0.30f * headScale), bladeMat);
                }
                AddPart(p, $"{prefix}TopSpike", GetCone6(), headPos + rot * new Vector3(0f, 0.12f * headScale, 0f), eulerRot, new Vector3(0.08f * headScale, 0.20f * headScale, 0.08f * headScale), trimMat);
            }
        }

        /// <summary>
        /// Builds a medieval round shield (flat 8-sided disc + metallic outer rim + raised center boss)
        /// facing along the local +Z axis of eulerRot.
        /// </summary>
        private static void AddRoundShield(
            Transform p,
            string prefix,
            Vector3 pos,
            Vector3 eulerRot,
            float diameter,
            Material faceMat,
            Material rimMat,
            Material bossMat)
        {
            Quaternion rot = Quaternion.Euler(eulerRot);
            Vector3 discEuler = (rot * Quaternion.Euler(90f, 0f, 0f)).eulerAngles;

            AddPart(p, $"{prefix}Disc", GetCyl8(), pos, discEuler, new Vector3(diameter, 0.045f, diameter), faceMat);
            if (rimMat != null)
            {
                AddPart(p, $"{prefix}Rim", GetRing(), pos + rot * new Vector3(0f, 0f, 0.012f), discEuler, new Vector3(diameter * 1.02f, diameter * 1.02f, diameter * 1.02f), rimMat);
            }
            if (bossMat != null)
            {
                AddPart(p, $"{prefix}Boss", GetLowSphere(), pos + rot * new Vector3(0f, 0f, 0.036f), eulerRot, new Vector3(diameter * 0.30f, diameter * 0.30f, 0.09f), bossMat);
            }
        }

        /// <summary>
        /// Builds a rich multi-layered sculpted dwarven beard (mustache/cheeks, full braided cascade, and optional clasp)
        /// anchored cleanly below headPos.
        /// </summary>
        private static void AddDwarfBeard(
            Transform p,
            Vector3 headPos,
            float width,
            float length,
            Material beardMat,
            Material claspMat = null)
        {
            AddPart(p, "BeardMustache", GetBox(), headPos + new Vector3(0f, -0.055f, 0.095f), new Vector3(8f, 0f, 0f), new Vector3(width * 1.05f, 0.065f, 0.08f), beardMat);
            AddPart(p, "BeardMain", GetWedge(), headPos + new Vector3(0f, -0.07f - length * 0.45f, 0.085f), new Vector3(172f, 0f, 0f), new Vector3(width, length, 0.11f), beardMat);
            AddPart(p, "BeardSideL", GetCone6(), headPos + new Vector3(-width * 0.32f, -0.06f, 0.065f), new Vector3(168f, 0f, 12f), new Vector3(width * 0.36f, length * 0.72f, 0.08f), beardMat);
            AddPart(p, "BeardSideR", GetCone6(), headPos + new Vector3(width * 0.32f, -0.06f, 0.065f), new Vector3(168f, 0f, -12f), new Vector3(width * 0.36f, length * 0.72f, 0.08f), beardMat);

            if (claspMat != null)
            {
                AddPart(p, "BeardClasp", GetBox(), headPos + new Vector3(0f, -0.07f - length * 0.56f, 0.115f), new Vector3(10f, 0f, 0f), new Vector3(width * 0.48f, 0.048f, 0.065f), claspMat);
            }
        }

        private static void AddPart(Transform parent, string partName, Mesh mesh, Vector3 localPos, Vector3 localEuler, Vector3 localScale, Material mat)
        {
            if (mesh == null || mat == null) return;

            GameObject go = new GameObject(partName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = Refine(partName, mesh, localScale);

            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = partName.StartsWith("Hair") ? GetHairMaterial(mat) : mat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
        }

        // =========================================================================
        // STATIC SHARED MATERIAL & FLAT-SHADED MESH CACHES
        // =========================================================================

        private static Material GetLit(string key, Color color, float smoothness, float metallic)
        {
            if (_matCache.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }
            Material mat = MaterialUtils.CreateURPLitMaterial("Mat_ProcUnit_" + key, color, GetShadeTexture(), smoothness, metallic);
            _matCache[key] = mat;
            return mat;
        }

        /// <summary>
        /// The same color without the shine of metal.
        /// </summary>
        private static Material GetHairMaterial(Material mat) => GetLit("Hair_" + mat.name, mat.GetColor("_BaseColor"), 0.22f, 0f);

        private static Material GetEmissive(string key, Color baseColor, Color emissionColor, float smoothness, float metallic)
        {
            if (_matCache.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }
            Material mat = MaterialUtils.CreateURPLitMaterial("Mat_ProcUnit_" + key, baseColor, GetShadeTexture(), smoothness, metallic);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emissionColor);
            }
            _matCache[key] = mat;
            return mat;
        }

        private static Mesh GetRing() => WorldHero.GetSharedHollowTeamRingMesh();

        private static Mesh GetBox()
        {
            if (_meshCache.TryGetValue("Box", out Mesh cached) && cached != null) return cached;
            List<Vector3> v = new List<Vector3>();
            List<int> t = new List<int>();
            Vector3 p0 = new Vector3(-0.5f, -0.5f, -0.5f);
            Vector3 p1 = new Vector3( 0.5f, -0.5f, -0.5f);
            Vector3 p2 = new Vector3( 0.5f,  0.5f, -0.5f);
            Vector3 p3 = new Vector3(-0.5f,  0.5f, -0.5f);
            Vector3 p4 = new Vector3(-0.5f, -0.5f,  0.5f);
            Vector3 p5 = new Vector3( 0.5f, -0.5f,  0.5f);
            Vector3 p6 = new Vector3( 0.5f,  0.5f,  0.5f);
            Vector3 p7 = new Vector3(-0.5f,  0.5f,  0.5f);

            AddQuad(v, t, p4, p5, p6, p7); // +Z
            AddQuad(v, t, p1, p0, p3, p2); // -Z
            AddQuad(v, t, p5, p1, p2, p6); // +X
            AddQuad(v, t, p0, p4, p7, p3); // -X
            AddQuad(v, t, p7, p6, p2, p3); // +Y
            AddQuad(v, t, p0, p1, p5, p4); // -Y

            Mesh m = WorldTerrainVisuals.FinalizeFlatMesh("Mesh_ProcUnit_Box", v, t);
            _meshCache["Box"] = m;
            return m;
        }

        private static Mesh GetWedge()
        {
            if (_meshCache.TryGetValue("Wedge", out Mesh cached) && cached != null) return cached;
            List<Vector3> v = new List<Vector3>();
            List<int> t = new List<int>();
            // Triangular prism: flat base at Y=-0.5, ridge along Y=+0.5, Z=+0.5.. -0.5
            Vector3 b0 = new Vector3(-0.5f, -0.5f, -0.5f);
            Vector3 b1 = new Vector3( 0.5f, -0.5f, -0.5f);
            Vector3 b2 = new Vector3( 0.5f, -0.5f,  0.5f);
            Vector3 b3 = new Vector3(-0.5f, -0.5f,  0.5f);
            Vector3 top0 = new Vector3(0f, 0.5f, -0.5f);
            Vector3 top1 = new Vector3(0f, 0.5f,  0.5f);

            AddQuad(v, t, b0, b1, b2, b3);         // Bottom
            AddTri(v, t, b3, b2, top1);            // Front tri (+Z)
            AddTri(v, t, b1, b0, top0);            // Back tri (-Z)
            AddQuad(v, t, b2, b1, top0, top1);     // +X slope
            AddQuad(v, t, b0, b3, top1, top0);     // -X slope

            Mesh m = WorldTerrainVisuals.FinalizeFlatMesh("Mesh_ProcUnit_Wedge", v, t);
            _meshCache["Wedge"] = m;
            return m;
        }

        private static Mesh GetOcta()
        {
            if (_meshCache.TryGetValue("Octa", out Mesh cached) && cached != null) return cached;
            List<Vector3> v = new List<Vector3>();
            List<int> t = new List<int>();
            Vector3 up = new Vector3(0f, 0.5f, 0f);
            Vector3 dn = new Vector3(0f, -0.5f, 0f);
            Vector3 px = new Vector3(0.5f, 0f, 0f);
            Vector3 nx = new Vector3(-0.5f, 0f, 0f);
            Vector3 pz = new Vector3(0f, 0f, 0.5f);
            Vector3 nz = new Vector3(0f, 0f, -0.5f);

            AddTri(v, t, pz, px, up);
            AddTri(v, t, px, nz, up);
            AddTri(v, t, nz, nx, up);
            AddTri(v, t, nx, pz, up);

            AddTri(v, t, px, pz, dn);
            AddTri(v, t, nz, px, dn);
            AddTri(v, t, nx, nz, dn);
            AddTri(v, t, pz, nx, dn);

            Mesh m = WorldTerrainVisuals.FinalizeFlatMesh("Mesh_ProcUnit_Octa", v, t);
            _meshCache["Octa"] = m;
            return m;
        }

        private static Mesh GetLowSphere()
        {
            if (_meshCache.TryGetValue("LowSphere", out Mesh cached) && cached != null) return cached;
            List<Vector3> v = new List<Vector3>();
            List<int> t = new List<int>();

            int stacks = 5;
            int slices = 8;
            float r = 0.5f;

            for (int st = 0; st < stacks; st++)
            {
                float phi0 = Mathf.PI * st / stacks;
                float phi1 = Mathf.PI * (st + 1) / stacks;

                for (int sl = 0; sl < slices; sl++)
                {
                    float th0 = Mathf.PI * 2f * sl / slices;
                    float th1 = Mathf.PI * 2f * (sl + 1) / slices;

                    Vector3 p00 = SpherePoint(r, phi0, th0);
                    Vector3 p10 = SpherePoint(r, phi1, th0);
                    Vector3 p11 = SpherePoint(r, phi1, th1);
                    Vector3 p01 = SpherePoint(r, phi0, th1);

                    if (st == 0)
                    {
                        AddTri(v, t, p00, p11, p10);
                    }
                    else if (st == stacks - 1)
                    {
                        AddTri(v, t, p00, p01, p10);
                    }
                    else
                    {
                        AddQuad(v, t, p00, p01, p11, p10);
                    }
                }
            }

            Mesh m = WorldTerrainVisuals.FinalizeFlatMesh("Mesh_ProcUnit_LowSphere", v, t);
            _meshCache["LowSphere"] = m;
            return m;
        }

        private static Vector3 SpherePoint(float r, float phi, float theta)
        {
            float sp = Mathf.Sin(phi);
            return new Vector3(r * sp * Mathf.Cos(theta), r * Mathf.Cos(phi), r * sp * Mathf.Sin(theta));
        }

        private static Mesh GetCyl6() => GetClosedCylinder("Cyl6", 6, 0.5f, 0.5f, -0.5f, 0.5f);
        private static Mesh GetCyl8() => GetClosedCylinder("Cyl8", 8, 0.5f, 0.5f, -0.5f, 0.5f);
        private static Mesh GetCone6() => GetClosedCylinder("Cone6", 6, 0.5f, 0.001f, 0f, 1.0f);
        private static Mesh GetFrustum6() => GetClosedCylinder("Frustum6", 6, 0.5f, 0.28f, 0f, 1.0f);

        private static Mesh GetClosedCylinder(string key, int sides, float bottomR, float topR, float yBottom, float yTop)
        {
            if (_meshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;
            List<Vector3> v = new List<Vector3>();
            List<int> t = new List<int>();

            Vector3 botCenter = new Vector3(0f, yBottom, 0f);
            Vector3 topCenter = new Vector3(0f, yTop, 0f);
            float step = Mathf.PI * 2f / sides;

            for (int i = 0; i < sides; i++)
            {
                float a0 = i * step;
                float a1 = (i + 1) * step;

                Vector3 b0 = new Vector3(Mathf.Cos(a0) * bottomR, yBottom, Mathf.Sin(a0) * bottomR);
                Vector3 b1 = new Vector3(Mathf.Cos(a1) * bottomR, yBottom, Mathf.Sin(a1) * bottomR);
                Vector3 u0 = new Vector3(Mathf.Cos(a0) * topR, yTop, Mathf.Sin(a0) * topR);
                Vector3 u1 = new Vector3(Mathf.Cos(a1) * topR, yTop, Mathf.Sin(a1) * topR);

                // Side wall (outward winding)
                AddTri(v, t, b0, u0, u1);
                AddTri(v, t, b0, u1, b1);

                // Bottom cap (-Y normal)
                AddTri(v, t, botCenter, b0, b1);

                // Top cap (+Y normal)
                if (topR > 0.01f)
                {
                    AddTri(v, t, topCenter, u1, u0);
                }
            }

            if (sides > 8) return Store(key, v, t, 50f);
            Mesh m = WorldTerrainVisuals.FinalizeFlatMesh("Mesh_ProcUnit_" + key, v, t);
            _meshCache[key] = m;
            return m;
        }

        private static Mesh GetShieldHeater()
        {
            if (_meshCache.TryGetValue("ShieldHeater", out Mesh cached) && cached != null) return cached;
            Vector2[] profile = new Vector2[]
            {
                new Vector2(-0.50f,  0.50f),
                new Vector2( 0.50f,  0.50f),
                new Vector2( 0.46f, -0.05f),
                new Vector2( 0.00f, -0.50f),
                new Vector2(-0.46f, -0.05f)
            };
            Mesh m = BuildExtrudedPolygon("Mesh_ProcUnit_ShieldHeater", profile, 0.5f);
            _meshCache["ShieldHeater"] = m;
            return m;
        }

        private static Mesh GetScytheBlade()
        {
            if (_meshCache.TryGetValue("ScytheBlade", out Mesh cached) && cached != null) return cached;
            // Curved crescent blade extending in +Z and curving down -Y, extruded cleanly along X
            List<Vector3> v = new List<Vector3>();
            List<int> t = new List<int>();
            Vector2[] outerEdge = new Vector2[]
            {
                new Vector2(0.00f,  0.04f),
                new Vector2(0.24f,  0.08f),
                new Vector2(0.48f, -0.02f),
                new Vector2(0.66f, -0.28f)
            };
            Vector2[] innerEdge = new Vector2[]
            {
                new Vector2(0.00f, -0.05f),
                new Vector2(0.22f, -0.04f),
                new Vector2(0.42f, -0.12f),
                new Vector2(0.66f, -0.28f)
            };
            float hx = 0.026f;
            for (int i = 0; i < outerEdge.Length - 1; i++)
            {
                Vector3 o0R = new Vector3( hx, outerEdge[i].y,     outerEdge[i].x);
                Vector3 o1R = new Vector3( hx, outerEdge[i + 1].y, outerEdge[i + 1].x);
                Vector3 i1R = new Vector3( hx, innerEdge[i + 1].y, innerEdge[i + 1].x);
                Vector3 i0R = new Vector3( hx, innerEdge[i].y,     innerEdge[i].x);

                Vector3 o0L = new Vector3(-hx, outerEdge[i].y,     outerEdge[i].x);
                Vector3 o1L = new Vector3(-hx, outerEdge[i + 1].y, outerEdge[i + 1].x);
                Vector3 i1L = new Vector3(-hx, innerEdge[i + 1].y, innerEdge[i + 1].x);
                Vector3 i0L = new Vector3(-hx, innerEdge[i].y,     innerEdge[i].x);

                // +X and -X blade sides
                AddQuad(v, t, o0R, o1R, i1R, i0R);
                AddQuad(v, t, o0L, i0L, i1L, o1L);
                // Top outer spine and bottom inner edge
                AddQuad(v, t, o0L, o1L, o1R, o0R);
                AddQuad(v, t, i0R, i1R, i1L, i0L);
            }
            // Heel cap at i = 0
            AddQuad(v, t,
                new Vector3(-hx, innerEdge[0].y, innerEdge[0].x),
                new Vector3(-hx, outerEdge[0].y, outerEdge[0].x),
                new Vector3( hx, outerEdge[0].y, outerEdge[0].x),
                new Vector3( hx, innerEdge[0].y, innerEdge[0].x));

            Mesh m = WorldTerrainVisuals.FinalizeFlatMesh("Mesh_ProcUnit_ScytheBlade", v, t);
            _meshCache["ScytheBlade"] = m;
            return m;
        }

        private static Mesh GetFeatherWingRight() => GetOrBuildWing("FeatherWingR", false, isBat: false);
        private static Mesh GetFeatherWingLeft() => GetOrBuildWing("FeatherWingL", true, isBat: false);
        private static Mesh GetBatWingRight() => GetOrBuildWing("BatWingR", false, isBat: true);
        private static Mesh GetBatWingLeft() => GetOrBuildWing("BatWingL", true, isBat: true);
        private static Mesh GetButterflyWingRight() => GetOrBuildButterflyWing("ButterflyWingR", mirrorLeft: false);
        private static Mesh GetButterflyWingLeft() => GetOrBuildButterflyWing("ButterflyWingL", mirrorLeft: true);

        private static Mesh GetOrBuildButterflyWing(string key, bool mirrorLeft)
        {
            if (_meshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            // Delicate double-lobed fairy / petal wing rooted at (0,0,0), extending outward (+X right / -X left)
            Vector2[] outline = new Vector2[]
            {
                new Vector2(0.00f,  0.04f),
                new Vector2(0.32f,  0.48f),
                new Vector2(0.76f,  0.62f),
                new Vector2(0.94f,  0.34f),
                new Vector2(0.68f,  0.04f),
                new Vector2(0.42f, -0.02f),
                new Vector2(0.64f, -0.26f),
                new Vector2(0.46f, -0.52f),
                new Vector2(0.16f, -0.34f),
                new Vector2(0.00f, -0.06f)
            };

            float sign = mirrorLeft ? -1f : 1f;
            Vector2[] pts = new Vector2[outline.Length];
            for (int i = 0; i < outline.Length; i++)
            {
                pts[i] = new Vector2(outline[i].x * sign, outline[i].y);
            }
            if (mirrorLeft)
            {
                System.Array.Reverse(pts);
            }

            Mesh m = BuildExtrudedPolygon("Mesh_ProcUnit_" + key, pts, 0.025f);
            _meshCache[key] = m;
            return m;
        }

        private static Mesh GetOrBuildWing(string key, bool mirrorLeft, bool isBat)
        {
            if (_meshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            // Closed 3D wing plate rooted at (0,0,0), extending outward (+X for right, -X for left)
            Vector2[] outline = isBat
                ? new Vector2[]
                {
                    new Vector2(0.00f,  0.00f),
                    new Vector2(0.42f,  0.54f),
                    new Vector2(0.95f,  0.66f),
                    new Vector2(0.86f,  0.18f),
                    new Vector2(0.62f, -0.08f),
                    new Vector2(0.46f, -0.28f),
                    new Vector2(0.24f, -0.14f),
                    new Vector2(0.05f, -0.30f)
                }
                : new Vector2[]
                {
                    new Vector2(0.00f,  0.00f),
                    new Vector2(0.32f,  0.46f),
                    new Vector2(0.76f,  0.64f),
                    new Vector2(0.98f,  0.44f),
                    new Vector2(0.84f,  0.04f),
                    new Vector2(0.54f, -0.22f),
                    new Vector2(0.20f, -0.32f)
                };

            float sign = mirrorLeft ? -1f : 1f;
            Vector2[] pts = new Vector2[outline.Length];
            for (int i = 0; i < outline.Length; i++)
            {
                pts[i] = new Vector2(outline[i].x * sign, outline[i].y);
            }
            if (mirrorLeft)
            {
                System.Array.Reverse(pts);
            }

            Mesh m = BuildExtrudedPolygon("Mesh_ProcUnit_" + key, pts, 0.045f);
            _meshCache[key] = m;
            return m;
        }

        private static Mesh BuildExtrudedPolygon(string meshName, Vector2[] ccwOrCwPts, float halfDepthZ)
        {
            List<Vector3> v = new List<Vector3>();
            List<int> t = new List<int>();

            // Compute signed area in XY to normalize winding consistently (clockwise in XY -> +Z front face)
            float area = 0f;
            for (int i = 0; i < ccwOrCwPts.Length; i++)
            {
                Vector2 a = ccwOrCwPts[i];
                Vector2 b = ccwOrCwPts[(i + 1) % ccwOrCwPts.Length];
                area += (a.x * b.y - b.x * a.y);
            }

            Vector2[] poly = new Vector2[ccwOrCwPts.Length];
            for (int i = 0; i < ccwOrCwPts.Length; i++)
            {
                poly[i] = (area > 0f) ? ccwOrCwPts[ccwOrCwPts.Length - 1 - i] : ccwOrCwPts[i];
            }

            // Compute interior centroid for clean star-fan triangulation
            Vector2 center = Vector2.zero;
            for (int i = 0; i < poly.Length; i++) center += poly[i];
            center /= poly.Length;

            Vector3 cFront = new Vector3(center.x, center.y,  halfDepthZ);
            Vector3 cBack  = new Vector3(center.x, center.y, -halfDepthZ);

            for (int i = 0; i < poly.Length; i++)
            {
                int j = (i + 1) % poly.Length;
                Vector3 aF = new Vector3(poly[i].x, poly[i].y,  halfDepthZ);
                Vector3 bF = new Vector3(poly[j].x, poly[j].y,  halfDepthZ);
                Vector3 aB = new Vector3(poly[i].x, poly[i].y, -halfDepthZ);
                Vector3 bB = new Vector3(poly[j].x, poly[j].y, -halfDepthZ);

                // Front (+Z) and Back (-Z) caps
                AddTri(v, t, cFront, bF, aF);
                AddTri(v, t, cBack, aB, bB);

                // Outer perimeter rim
                AddQuad(v, t, aF, bF, bB, aB);
            }

            return WorldTerrainVisuals.FinalizeFlatMesh(meshName, v, t);
        }

        private static void AddTri(List<Vector3> verts, List<int> tris, Vector3 a, Vector3 b, Vector3 c)
        {
            int idx = verts.Count;
            verts.Add(a);
            verts.Add(b);
            verts.Add(c);
            tris.Add(idx);
            tris.Add(idx + 1);
            tris.Add(idx + 2);
        }

        private static void AddQuad(List<Vector3> verts, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            AddTri(verts, tris, a, b, c);
            AddTri(verts, tris, a, c, d);
        }
    }
}
