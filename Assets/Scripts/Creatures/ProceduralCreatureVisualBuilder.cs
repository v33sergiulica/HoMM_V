using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using HommClone.World;

namespace HommClone.Creatures
{
    /// <summary>
    /// Builds cached low-poly stylized 3D silhouettes for Haven and Necropolis creatures
    /// when CreatureData.Prefab is null. Never overwrites custom assigned prefabs/models.
    /// All generated geometry treats local +Z as forward, rests grounded at local Y = 0
    /// (or hovers cleanly above local Y = 0 for incorporeal/flying spirits), has zero colliders,
    /// casts shadows, and shares static meshes and URP Lit palette materials across instances.
    /// </summary>
    public static class ProceduralCreatureVisualBuilder
    {
        private static readonly Dictionary<string, Mesh> _meshCache = new Dictionary<string, Mesh>();
        private static readonly Dictionary<string, Material> _matCache = new Dictionary<string, Material>();

        // Shared URP Lit & Emissive Palette Keys
        private static Material MatHavenLinen => GetLit("Haven_Linen", new Color(0.84f, 0.80f, 0.72f), 0.14f, 0.0f);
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
        private static Material MatGhostCyan => GetEmissive("Necro_GhostCyan", new Color(0.56f, 0.88f, 0.94f), new Color(0.32f, 0.78f, 0.92f) * 0.85f, 0.42f, 0.02f);
        private static Material MatGhostTeal => GetEmissive("Necro_GhostTeal", new Color(0.18f, 0.46f, 0.48f), new Color(0.15f, 0.65f, 0.58f) * 0.75f, 0.38f, 0.05f);
        private static Material MatGhostViolet => GetEmissive("Necro_GhostViolet", new Color(0.58f, 0.44f, 0.92f), new Color(0.52f, 0.30f, 0.95f) * 0.95f, 0.44f, 0.04f);
        private static Material MatRedEyeGlow => GetEmissive("Necro_RedGlow", new Color(0.95f, 0.18f, 0.16f), new Color(1.0f, 0.16f, 0.12f) * 1.35f, 0.50f, 0.0f);

        /// <summary>
        /// Attempts to populate parent with a procedural low-poly silhouette for Haven or Necropolis creatures.
        /// Returns false for other factions so caller can use its generic fallback.
        /// </summary>
        public static bool TryBuildVisual(CreatureData data, Transform parent, out float visualHeight)
        {
            visualHeight = 1.15f;
            if (data == null || parent == null) return false;

            if (data.FactionType != Faction.Haven && data.FactionType != Faction.Necropolis)
            {
                return false;
            }

            int rank = ResolveUpgradeRank(data);
            int tier = Mathf.Clamp(data.Tier, 1, 7);

            if (data.FactionType == Faction.Haven)
            {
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
            }
            else if (data.FactionType == Faction.Necropolis)
            {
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
            }

            return false;
        }

        private static int ResolveUpgradeRank(CreatureData data)
        {
            if (data.UpgradeRank == 1 || data.UpgradeRank == 2) return data.UpgradeRank;
            string n = (data.CreatureName ?? "").ToLowerInvariant();

            // Name-based safeguard in case a test asset left UpgradeRank at 0
            if (n.Contains("conscript") || n.Contains("marksman") || n.Contains("squire") ||
                n.Contains("imperial griffin") || n.Contains("inquisitor") || n.Contains("paladin") ||
                n.Contains("archangel") || n.Contains("skeleton archer") || n.Contains("plague zombie") ||
                n.Contains("spectre") || n.Contains("vampire lord") || n.Contains("archlich") ||
                n.Contains("wraith") || n.Contains("spectral dragon"))
            {
                return 1;
            }
            if (n.Contains("brute") || n.Contains("crossbowman") || n.Contains("vindicator") ||
                n.Contains("battle griffin") || n.Contains("zealot") || n.Contains("champion") ||
                n.Contains("seraph") || n.Contains("skeleton warrior") || n.Contains("rot zombie") ||
                n.Contains("poltergeist") || n.Contains("vampire prince") || n.Contains("lich master") ||
                n.Contains("banshee") || n.Contains("ghost dragon"))
            {
                return 2;
            }

            return 0;
        }

        // =========================================================================
        // HAVEN SILHOUETTES (TIERS 1 - 7)
        // =========================================================================

        private static float BuildHavenTier1(Transform p, int rank)
        {
            // R0 Peasant fallback (if Prefab ever unassigned), R1 Conscript (spear+buckler), R2 Brute (2H maul)
            if (rank == 2) // Brute: broad leather-armored brawler + heavy two-handed maul
            {
                AddHumanoidBase(p, 0.34f, 0.44f, 0.25f, 0.36f, MatHavenDarkLeather, MatHavenLeather, MatSkin, 0.08f);
                // Iron-studded shoulder straps & pauldrons
                AddPart(p, "ShoulderL", GetLowSphere(), new Vector3(-0.24f, 0.74f, 0.01f), Vector3.zero, new Vector3(0.18f, 0.16f, 0.18f), MatRustIron);
                AddPart(p, "ShoulderR", GetLowSphere(), new Vector3(0.24f, 0.74f, 0.01f), Vector3.zero, new Vector3(0.18f, 0.16f, 0.18f), MatRustIron);
                AddPart(p, "Belt", GetBox(), new Vector3(0f, 0.43f, 0.01f), Vector3.zero, new Vector3(0.38f, 0.09f, 0.25f), MatBronze);
                AddPart(p, "BrowBand", GetCyl6(), new Vector3(0f, 0.99f, 0f), Vector3.zero, new Vector3(0.23f, 0.05f, 0.23f), MatHavenDarkLeather);
                // Heavy 2-handed maul angled forward +Z
                AddPart(p, "MaulShaft", GetCyl6(), new Vector3(0.14f, 0.66f, 0.24f), new Vector3(52f, -18f, 12f), new Vector3(0.055f, 0.76f, 0.055f), MatWood);
                AddPart(p, "MaulHead", GetCyl6(), new Vector3(0.04f, 0.92f, 0.48f), new Vector3(52f, -18f, 102f), new Vector3(0.20f, 0.28f, 0.20f), MatSteel);
                AddPart(p, "MaulSpike", GetCone6(), new Vector3(0.02f, 0.96f, 0.54f), new Vector3(70f, -18f, 0f), new Vector3(0.10f, 0.14f, 0.10f), MatSteel);
                return 1.15f;
            }
            if (rank == 1) // Conscript: padded gambeson, steel kettle helm, round buckler + spear
            {
                AddHumanoidBase(p, 0.30f, 0.42f, 0.22f, 0.30f, MatHavenDarkLeather, MatHavenBlue, MatSkin, 0.02f);
                AddPart(p, "GambesonTrim", GetBox(), new Vector3(0f, 0.40f, 0.01f), Vector3.zero, new Vector3(0.32f, 0.10f, 0.23f), MatHavenLinen);
                // Kettle helm
                AddPart(p, "HelmDome", GetLowSphere(), new Vector3(0f, 0.98f, 0f), Vector3.zero, new Vector3(0.24f, 0.18f, 0.24f), MatSteel);
                AddPart(p, "HelmBrim", GetCyl8(), new Vector3(0f, 0.94f, 0f), Vector3.zero, new Vector3(0.34f, 0.03f, 0.34f), MatSteel);
                // Round buckler (-X)
                AddPart(p, "Buckler", GetCyl8(), new Vector3(-0.24f, 0.58f, 0.14f), new Vector3(0f, -20f, 90f), new Vector3(0.30f, 0.05f, 0.30f), MatWood);
                AddPart(p, "BucklerBoss", GetLowSphere(), new Vector3(-0.27f, 0.58f, 0.15f), Vector3.zero, new Vector3(0.10f, 0.10f, 0.10f), MatSteel);
                // Forward-tilted spear (+X/+Z)
                AddPart(p, "SpearShaft", GetCyl6(), new Vector3(0.24f, 0.72f, 0.16f), new Vector3(26f, 0f, -4f), new Vector3(0.042f, 1.05f, 0.042f), MatWood);
                AddPart(p, "SpearTip", GetCone6(), new Vector3(0.27f, 1.18f, 0.39f), new Vector3(26f, 0f, -4f), new Vector3(0.09f, 0.24f, 0.09f), MatSteel);
                return 1.24f;
            }
            // R0 Peasant fallback (never called while Peasant.asset has PeasantMesh.prefab)
            AddHumanoidBase(p, 0.28f, 0.40f, 0.20f, 0.27f, MatHavenLeather, MatHavenLinen, MatSkin, 0.0f);
            AddPart(p, "StrawHat", GetCone6(), new Vector3(0f, 0.94f, 0f), Vector3.zero, new Vector3(0.38f, 0.14f, 0.38f), MatTawnyFur);
            AddPart(p, "ForkShaft", GetCyl6(), new Vector3(0.22f, 0.64f, 0.10f), new Vector3(16f, 0f, 0f), new Vector3(0.04f, 0.96f, 0.04f), MatWood);
            AddPart(p, "ForkHead", GetBox(), new Vector3(0.22f, 1.10f, 0.23f), new Vector3(16f, 0f, 0f), new Vector3(0.16f, 0.04f, 0.04f), MatRustIron);
            return 1.14f;
        }

        private static float BuildHavenTier2(Transform p, int rank)
        {
            // R0 Archer (hood + longbow), R1 Marksman (feathered cap + heavy bow), R2 Crossbowman (brigandine + wide arbalest)
            Material tunic = (rank == 0) ? MatHavenBlue : (rank == 1 ? MatHavenNavy : MatHavenLeather);
            Material trim = (rank == 2) ? MatSteel : MatHavenLinen;

            AddHumanoidBase(p, 0.30f, 0.44f, 0.20f, 0.29f, MatHavenDarkLeather, tunic, MatSkin, 0.0f);
            AddPart(p, "ChestTrim", GetBox(), new Vector3(0f, 0.60f, 0.02f), Vector3.zero, new Vector3(0.28f, 0.26f, 0.22f), trim);

            // Quiver on back (-Z)
            AddPart(p, "Quiver", GetCyl6(), new Vector3(-0.08f, 0.64f, -0.16f), new Vector3(-16f, 0f, 18f), new Vector3(0.11f, 0.36f, 0.11f), MatHavenLeather);
            AddPart(p, "ArrowFletch", GetCone6(), new Vector3(-0.14f, 0.80f, -0.21f), new Vector3(-16f, 0f, 18f), new Vector3(0.12f, 0.10f, 0.12f), MatHavenWhite);

            if (rank == 0) // Archer: cloth hood + tall curved longbow (+Z)
            {
                AddPart(p, "Hood", GetCone6(), new Vector3(0f, 0.90f, -0.04f), new Vector3(-18f, 0f, 0f), new Vector3(0.28f, 0.24f, 0.30f), MatHavenBlue);
                AddBowAssembly(p, 0.0f, 0.66f, 0.28f, 0.56f, MatWood, MatSteel);
                return 1.16f;
            }
            if (rank == 1) // Marksman: feathered archer cap + heavy reinforced recurve bow
            {
                AddPart(p, "Cap", GetFrustum6(), new Vector3(0f, 0.94f, 0f), new Vector3(-6f, 0f, 0f), new Vector3(0.26f, 0.14f, 0.30f), MatHavenNavy);
                AddPart(p, "FeatherPlume", GetWedge(), new Vector3(0.08f, 1.07f, -0.06f), new Vector3(-32f, 15f, -18f), new Vector3(0.05f, 0.24f, 0.10f), MatHavenWhite);
                AddPart(p, "GoldTrim", GetBox(), new Vector3(0f, 0.64f, 0.03f), Vector3.zero, new Vector3(0.32f, 0.08f, 0.24f), MatGold);
                AddBowAssembly(p, 0.0f, 0.66f, 0.30f, 0.66f, MatHavenDarkLeather, MatGold);
                return 1.24f;
            }
            // R2 Crossbowman: visored helmet, brigandine shoulder plates, wide steel arbalest (+Z)
            AddPart(p, "Helm", GetLowSphere(), new Vector3(0f, 0.98f, 0f), Vector3.zero, new Vector3(0.25f, 0.22f, 0.27f), MatSteel);
            AddPart(p, "ShoulderL", GetBox(), new Vector3(-0.21f, 0.72f, 0f), new Vector3(0f, 0f, 18f), new Vector3(0.14f, 0.12f, 0.18f), MatSteel);
            AddPart(p, "ShoulderR", GetBox(), new Vector3(0.21f, 0.72f, 0f), new Vector3(0f, 0f, -18f), new Vector3(0.14f, 0.12f, 0.18f), MatSteel);
            // Crossbow stock + wide steel prod + bolt
            AddPart(p, "XbowStock", GetBox(), new Vector3(0.02f, 0.64f, 0.24f), Vector3.zero, new Vector3(0.08f, 0.09f, 0.44f), MatWood);
            AddPart(p, "XbowProdL", GetBox(), new Vector3(-0.14f, 0.66f, 0.36f), new Vector3(0f, 24f, 0f), new Vector3(0.32f, 0.05f, 0.06f), MatSteel);
            AddPart(p, "XbowProdR", GetBox(), new Vector3(0.18f, 0.66f, 0.36f), new Vector3(0f, -24f, 0f), new Vector3(0.32f, 0.05f, 0.06f), MatSteel);
            AddPart(p, "XbowBolt", GetCyl6(), new Vector3(0.02f, 0.70f, 0.36f), new Vector3(90f, 0f, 0f), new Vector3(0.03f, 0.36f, 0.03f), MatGold);
            return 1.18f;
        }

        private static float BuildHavenTier3(Transform p, int rank)
        {
            // R0 Footman (heater shield + sword + kettle helm), R1 Squire (tower shield + plumed helm), R2 Vindicator (2H greatsword + horned visor)
            Material armorMat = (rank == 0) ? MatSteel : (rank == 1 ? MatSilver : MatHavenCrimson);
            Material accentMat = (rank == 0) ? MatHavenBlue : (rank == 1 ? MatGold : MatGold);

            AddHumanoidBase(p, 0.34f, 0.46f, 0.24f, 0.34f, MatSteel, armorMat, MatSteel, 0.0f);
            AddPart(p, "Tabard", GetBox(), new Vector3(0f, 0.44f, 0.03f), Vector3.zero, new Vector3(0.24f, 0.36f, 0.22f), accentMat);
            AddPart(p, "PauldronL", GetLowSphere(), new Vector3(-0.24f, 0.78f, 0f), Vector3.zero, new Vector3(0.19f, 0.16f, 0.20f), armorMat);
            AddPart(p, "PauldronR", GetLowSphere(), new Vector3(0.24f, 0.78f, 0f), Vector3.zero, new Vector3(0.19f, 0.16f, 0.20f), armorMat);

            if (rank == 2) // Vindicator: horned visored great helm + massive 2H greatsword (no shield)
            {
                AddPart(p, "GreatHelm", GetCyl8(), new Vector3(0f, 1.02f, 0f), Vector3.zero, new Vector3(0.24f, 0.26f, 0.24f), MatSteel);
                AddPart(p, "VisorCross", GetBox(), new Vector3(0f, 1.02f, 0.12f), Vector3.zero, new Vector3(0.16f, 0.06f, 0.04f), MatGold);
                AddPart(p, "HornL", GetCone6(), new Vector3(-0.14f, 1.10f, 0.02f), new Vector3(12f, 0f, 34f), new Vector3(0.08f, 0.22f, 0.08f), MatGold);
                AddPart(p, "HornR", GetCone6(), new Vector3(0.14f, 1.10f, 0.02f), new Vector3(12f, 0f, -34f), new Vector3(0.08f, 0.22f, 0.08f), MatGold);
                // Two-handed greatsword angled forward +Z
                AddSwordAssembly(p, new Vector3(0.14f, 0.64f, 0.22f), new Vector3(38f, -12f, 8f), 0.78f, 0.09f, MatSilver, MatGold);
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
            Material lionMat = (rank == 1) ? MatHavenWhite : MatTawnyFur;
            Material eagleMat = (rank == 0) ? MatEagleBrown : (rank == 1 ? MatHavenWhite : MatSteel);
            Material wingMat = (rank == 0) ? MatHavenWhite : (rank == 1 ? MatHavenBlue : MatBronze);
            Material wingTipMat = (rank == 1) ? MatGold : MatHavenWhite;

            float hoverY = 0.08f; // Slight lift for athletic flyer stance

            // Hindquarters & lion body (-Z)
            AddPart(p, "HindBody", GetLowSphere(), new Vector3(0f, 0.58f + hoverY, -0.26f), Vector3.zero, new Vector3(0.54f, 0.44f, 0.68f), lionMat);
            // Hind legs
            AddPart(p, "HindLegL", GetCyl6(), new Vector3(-0.22f, 0.28f + hoverY * 0.5f, -0.36f), new Vector3(-14f, 0f, 0f), new Vector3(0.15f, 0.52f, 0.16f), lionMat);
            AddPart(p, "HindLegR", GetCyl6(), new Vector3(0.22f, 0.28f + hoverY * 0.5f, -0.36f), new Vector3(-14f, 0f, 0f), new Vector3(0.15f, 0.52f, 0.16f), lionMat);
            // Lion tail (-Z)
            AddPart(p, "Tail", GetCyl6(), new Vector3(0f, 0.64f + hoverY, -0.64f), new Vector3(-55f, 0f, 0f), new Vector3(0.06f, 0.44f, 0.06f), lionMat);
            AddPart(p, "TailTuft", GetOcta(), new Vector3(0f, 0.78f + hoverY, -0.80f), Vector3.zero, new Vector3(0.12f, 0.14f, 0.14f), MatEagleBrown);

            // Feathered eagle chest & forelegs (+Z)
            AddPart(p, "Chest", GetLowSphere(), new Vector3(0f, 0.72f + hoverY, 0.16f), Vector3.zero, new Vector3(0.60f, 0.54f, 0.58f), eagleMat);
            AddPart(p, "ForeLegL", GetCyl6(), new Vector3(-0.22f, 0.34f + hoverY * 0.5f, 0.30f), new Vector3(14f, 0f, 0f), new Vector3(0.14f, 0.56f, 0.14f), MatGold);
            AddPart(p, "ForeLegR", GetCyl6(), new Vector3(0.22f, 0.34f + hoverY * 0.5f, 0.30f), new Vector3(14f, 0f, 0f), new Vector3(0.14f, 0.56f, 0.14f), MatGold);

            // Proud eagle neck, head, hooked golden beak (+Z)
            AddPart(p, "Neck", GetFrustum6(), new Vector3(0f, 0.88f + hoverY, 0.32f), new Vector3(18f, 0f, 0f), new Vector3(0.32f, 0.34f, 0.32f), eagleMat);
            AddPart(p, "Head", GetLowSphere(), new Vector3(0f, 1.24f + hoverY, 0.44f), Vector3.zero, new Vector3(0.30f, 0.28f, 0.34f), eagleMat);
            AddPart(p, "Beak", GetCone6(), new Vector3(0f, 1.20f + hoverY, 0.64f), new Vector3(102f, 0f, 0f), new Vector3(0.14f, 0.24f, 0.16f), MatGold);
            // Ear tufts / crest
            AddPart(p, "EarL", GetCone6(), new Vector3(-0.11f, 1.34f + hoverY, 0.38f), new Vector3(-28f, 0f, 20f), new Vector3(0.08f, 0.20f, 0.08f), wingTipMat);
            AddPart(p, "EarR", GetCone6(), new Vector3(0.11f, 1.34f + hoverY, 0.38f), new Vector3(-28f, 0f, -20f), new Vector3(0.08f, 0.20f, 0.08f), wingTipMat);

            // Spread layered feathered wings (wingspan strictly <= 1.62m)
            float wingScale = (rank == 1) ? 0.78f : 0.72f;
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
            if (rank == 2) // Battle Griffin: armored barding plates on chest, helmet, and wing shoulders
            {
                AddPart(p, "BardingChest", GetShieldHeater(), new Vector3(0f, 0.76f + hoverY, 0.45f), new Vector3(-12f, 0f, 0f), new Vector3(0.38f, 0.38f, 0.12f), MatSteel);
                AddPart(p, "HelmCrest", GetWedge(), new Vector3(0f, 1.40f + hoverY, 0.42f), Vector3.zero, new Vector3(0.10f, 0.22f, 0.30f), MatBronze);
                AddPart(p, "WingGuardL", GetBox(), new Vector3(-0.34f, 0.94f + hoverY, 0.12f), new Vector3(0f, 0f, -22f), new Vector3(0.26f, 0.12f, 0.24f), MatBronze);
                AddPart(p, "WingGuardR", GetBox(), new Vector3(0.34f, 0.94f + hoverY, 0.12f), new Vector3(0f, 0f, 22f), new Vector3(0.26f, 0.12f, 0.24f), MatBronze);
                return 1.64f;
            }
            return 1.54f;
        }

        private static float BuildHavenTier5Priest(Transform p, int rank)
        {
            // R0 Priest (hooded vestments + staff), R1 Inquisitor (tall mitre + crosier + halo), R2 Zealot (battle mantle + blazing censer staff)
            Material robeMat = (rank == 0) ? MatHavenWhite : (rank == 1 ? MatHavenCrimson : MatHavenWhite);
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
            if (rank == 1) // Inquisitor: tall bishop mitre + halo + ornate crosier
            {
                AddPart(p, "Mitre", GetCone6(), new Vector3(0f, 1.12f, 0f), Vector3.zero, new Vector3(0.24f, 0.30f, 0.24f), MatHavenCrimson);
                AddPart(p, "MitreBand", GetCyl8(), new Vector3(0f, 1.13f, 0f), Vector3.zero, new Vector3(0.25f, 0.05f, 0.25f), MatGold);
                AddPart(p, "Halo", GetRing(), new Vector3(0f, 1.22f, -0.10f), new Vector3(76f, 0f, 0f), new Vector3(0.34f, 0.34f, 0.34f), MatRadiantGold);
                AddPart(p, "CrosierCross", GetBox(), new Vector3(0.28f, 1.30f, 0.25f), new Vector3(12f, 0f, 0f), new Vector3(0.22f, 0.07f, 0.07f), MatGold);
                AddPart(p, "CrosierOrb", GetOcta(), new Vector3(0.28f, 1.38f, 0.26f), Vector3.zero, new Vector3(0.14f, 0.14f, 0.14f), MatRadiantGold);
                return 1.48f;
            }
            // R2 Zealot: armored battle mantle + radiant crown + blazing censer staff
            AddPart(p, "PauldronL", GetLowSphere(), new Vector3(-0.26f, 0.86f, 0f), Vector3.zero, new Vector3(0.20f, 0.18f, 0.22f), MatGold);
            AddPart(p, "PauldronR", GetLowSphere(), new Vector3(0.26f, 0.86f, 0f), Vector3.zero, new Vector3(0.20f, 0.18f, 0.22f), MatGold);
            AddPart(p, "ZealotHalo", GetRing(), new Vector3(0f, 1.24f, -0.08f), new Vector3(82f, 0f, 0f), new Vector3(0.42f, 0.42f, 0.42f), MatFlameBlade);
            AddPart(p, "CenserRing", GetRing(), new Vector3(0.28f, 1.34f, 0.26f), new Vector3(90f, 0f, 0f), new Vector3(0.22f, 0.22f, 0.22f), MatGold);
            AddPart(p, "CenserFlame", GetOcta(), new Vector3(0.28f, 1.34f, 0.26f), Vector3.zero, new Vector3(0.16f, 0.22f, 0.16f), MatFlameBlade);
            return 1.50f;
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
            // R0 Skeleton (blade + tattered shield), R1 Skeleton Archer (bone bow + quiver), R2 Skeleton Warrior (spiked round shield + battleaxe + horned skull)
            // Articulated thin bone skeleton frame grounded at Y = 0
            AddPart(p, "BoneLegL", GetCyl6(), new Vector3(-0.09f, 0.21f, 0f), Vector3.zero, new Vector3(0.065f, 0.42f, 0.065f), MatBone);
            AddPart(p, "BoneLegR", GetCyl6(), new Vector3(0.09f, 0.21f, 0f), Vector3.zero, new Vector3(0.065f, 0.42f, 0.065f), MatBone);
            AddPart(p, "Pelvis", GetBox(), new Vector3(0f, 0.43f, 0f), Vector3.zero, new Vector3(0.24f, 0.08f, 0.14f), MatBone);
            AddPart(p, "Spine", GetCyl6(), new Vector3(0f, 0.64f, -0.02f), Vector3.zero, new Vector3(0.065f, 0.36f, 0.065f), MatBone);
            // Ribcage slats
            AddPart(p, "Rib1", GetBox(), new Vector3(0f, 0.58f, 0.02f), Vector3.zero, new Vector3(0.26f, 0.05f, 0.16f), MatBone);
            AddPart(p, "Rib2", GetBox(), new Vector3(0f, 0.67f, 0.02f), Vector3.zero, new Vector3(0.28f, 0.05f, 0.17f), MatBone);
            AddPart(p, "Rib3", GetBox(), new Vector3(0f, 0.76f, 0.02f), Vector3.zero, new Vector3(0.26f, 0.05f, 0.16f), MatBone);
            AddPart(p, "ArmL", GetCyl6(), new Vector3(-0.20f, 0.64f, 0.06f), new Vector3(24f, 0f, 12f), new Vector3(0.055f, 0.34f, 0.055f), MatBone);
            AddPart(p, "ArmR", GetCyl6(), new Vector3(0.20f, 0.64f, 0.06f), new Vector3(24f, 0f, -12f), new Vector3(0.055f, 0.34f, 0.055f), MatBone);
            AddPart(p, "Skull", GetLowSphere(), new Vector3(0f, 0.94f, 0.02f), Vector3.zero, new Vector3(0.21f, 0.23f, 0.22f), MatBone);
            AddPart(p, "EyeL", GetOcta(), new Vector3(-0.045f, 0.95f, 0.12f), Vector3.zero, new Vector3(0.045f, 0.04f, 0.04f), MatNecroGreenGlow);
            AddPart(p, "EyeR", GetOcta(), new Vector3(0.045f, 0.95f, 0.12f), Vector3.zero, new Vector3(0.045f, 0.04f, 0.04f), MatNecroGreenGlow);

            if (rank == 1) // Skeleton Archer: tattered hood, bone quiver (-Z), bone bow (+Z)
            {
                AddPart(p, "Hood", GetCone6(), new Vector3(0f, 0.92f, -0.04f), new Vector3(-20f, 0f, 0f), new Vector3(0.28f, 0.24f, 0.28f), MatGraveCloth);
                AddPart(p, "Quiver", GetCyl6(), new Vector3(-0.09f, 0.64f, -0.15f), new Vector3(-16f, 0f, 16f), new Vector3(0.10f, 0.34f, 0.10f), MatRaggedBrown);
                AddBowAssembly(p, 0.0f, 0.66f, 0.26f, 0.56f, MatBone, MatNecroGreenGlow);
                return 1.14f;
            }
            if (rank == 2) // Skeleton Warrior: horned skull helm, spiked round shield (-X), battleaxe (+X)
            {
                AddPart(p, "Helm", GetCyl8(), new Vector3(0f, 1.00f, 0.01f), Vector3.zero, new Vector3(0.24f, 0.14f, 0.24f), MatRustIron);
                AddPart(p, "HornL", GetCone6(), new Vector3(-0.14f, 1.06f, 0.02f), new Vector3(10f, 0f, 38f), new Vector3(0.07f, 0.20f, 0.07f), MatBone);
                AddPart(p, "HornR", GetCone6(), new Vector3(0.14f, 1.06f, 0.02f), new Vector3(10f, 0f, -38f), new Vector3(0.07f, 0.20f, 0.07f), MatBone);
                AddPart(p, "PauldronL", GetBox(), new Vector3(-0.22f, 0.78f, 0f), new Vector3(0f, 0f, 22f), new Vector3(0.14f, 0.09f, 0.16f), MatRustIron);
                AddPart(p, "PauldronR", GetBox(), new Vector3(0.22f, 0.78f, 0f), new Vector3(0f, 0f, -22f), new Vector3(0.14f, 0.09f, 0.16f), MatRustIron);
                // Spiked round shield (-X)
                AddPart(p, "RoundShield", GetCyl8(), new Vector3(-0.26f, 0.58f, 0.14f), new Vector3(0f, -20f, 90f), new Vector3(0.38f, 0.055f, 0.38f), MatObsidian);
                AddPart(p, "ShieldSpike", GetCone6(), new Vector3(-0.30f, 0.58f, 0.16f), new Vector3(0f, -20f, 90f), new Vector3(0.10f, 0.16f, 0.10f), MatRustIron);
                // Battleaxe (+X/+Z)
                AddPart(p, "AxeShaft", GetCyl6(), new Vector3(0.24f, 0.64f, 0.18f), new Vector3(36f, 0f, -6f), new Vector3(0.045f, 0.68f, 0.045f), MatWood);
                AddPart(p, "AxeBlade", GetWedge(), new Vector3(0.26f, 0.88f, 0.36f), new Vector3(36f, 0f, -90f), new Vector3(0.24f, 0.22f, 0.05f), MatRustIron);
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
            // R0 Zombie, R1 Plague Zombie (green pustules), R2 Rot Zombie (blight ochre/green + twin hooks/cleaver)
            Material flesh = (rank == 0) ? MatZombieFlesh : (rank == 1 ? MatPlagueFlesh : MatRotFlesh);
            Material rag = (rank == 2) ? MatGraveCloth : MatRaggedBrown;

            // Hunched asymmetrical shambling legs & forward-leaning torso
            AddPart(p, "LegL", GetCyl6(), new Vector3(-0.12f, 0.20f, -0.04f), new Vector3(-8f, 0f, 4f), new Vector3(0.14f, 0.40f, 0.14f), rag);
            AddPart(p, "LegR", GetCyl6(), new Vector3(0.12f, 0.19f, 0.06f), new Vector3(12f, 0f, -4f), new Vector3(0.14f, 0.38f, 0.14f), rag);
            AddPart(p, "Torso", GetBox(), new Vector3(0.02f, 0.54f, 0.05f), new Vector3(22f, 4f, -8f), new Vector3(0.38f, 0.40f, 0.28f), flesh);
            AddPart(p, "TatteredCoat", GetBox(), new Vector3(0f, 0.42f, -0.02f), new Vector3(14f, 0f, 0f), new Vector3(0.36f, 0.28f, 0.26f), rag);

            // Asymmetrical hunch + hanging head (+Z)
            AddPart(p, "Hunch", GetLowSphere(), new Vector3(-0.08f, 0.76f, -0.04f), Vector3.zero, new Vector3(0.30f, 0.26f, 0.28f), flesh);
            AddPart(p, "Head", GetLowSphere(), new Vector3(0.04f, 0.84f, 0.16f), new Vector3(18f, 0f, -14f), new Vector3(0.24f, 0.24f, 0.24f), flesh);
            // Reaching shambling left arm, heavy weapon right arm
            AddPart(p, "ArmL", GetCyl6(), new Vector3(-0.24f, 0.56f, 0.18f), new Vector3(58f, 0f, 10f), new Vector3(0.11f, 0.40f, 0.11f), flesh);
            AddPart(p, "ArmR", GetCyl6(), new Vector3(0.24f, 0.58f, 0.14f), new Vector3(34f, 0f, -12f), new Vector3(0.12f, 0.38f, 0.12f), flesh);

            // Heavy meat cleaver / club (+X/+Z)
            AddPart(p, "ClubShaft", GetCyl6(), new Vector3(0.26f, 0.52f, 0.30f), new Vector3(62f, 0f, -8f), new Vector3(0.055f, 0.44f, 0.055f), MatWood);
            AddPart(p, "CleaverBlade", GetBox(), new Vector3(0.28f, 0.58f, 0.44f), new Vector3(62f, 0f, -8f), new Vector3(0.05f, 0.28f, 0.16f), MatRustIron);

            if (rank == 1) // Plague Zombie: glowing toxic pustules on hunch & shoulder
            {
                AddPart(p, "Pustule1", GetLowSphere(), new Vector3(-0.14f, 0.84f, -0.02f), Vector3.zero, new Vector3(0.13f, 0.12f, 0.13f), MatNecroGreenGlow);
                AddPart(p, "Pustule2", GetLowSphere(), new Vector3(0.16f, 0.76f, 0.04f), Vector3.zero, new Vector3(0.11f, 0.11f, 0.11f), MatNecroGreenGlow);
                AddPart(p, "Pustule3", GetLowSphere(), new Vector3(-0.04f, 0.64f, 0.16f), Vector3.zero, new Vector3(0.10f, 0.10f, 0.10f), MatGold);
                return 1.06f;
            }
            if (rank == 2) // Rot Zombie: exposed necrotic blight spurs + left meat hook
            {
                AddPart(p, "BlightSpur1", GetCone6(), new Vector3(-0.14f, 0.82f, -0.04f), new Vector3(-16f, 0f, 22f), new Vector3(0.10f, 0.22f, 0.10f), MatNecroGreenGlow);
                AddPart(p, "BlightSpur2", GetCone6(), new Vector3(0.06f, 0.84f, -0.08f), new Vector3(-22f, 0f, -14f), new Vector3(0.09f, 0.20f, 0.09f), MatBone);
                AddPart(p, "LeftHook", GetScytheBlade(), new Vector3(-0.24f, 0.58f, 0.34f), new Vector3(12f, 0f, 12f), new Vector3(0.32f, 0.32f, 0.32f), MatRustIron);
                return 1.08f;
            }
            return 1.02f;
        }

        private static float BuildNecroTier3Ghost(Transform p, int rank)
        {
            // 1x1 Flyer: Hovering legless tattered shroud + wispy tail starting ~0.25m above local Y = 0
            Material shroudMat = (rank == 0) ? MatGhostCyan : (rank == 1 ? MatGhostTeal : MatGhostViolet);
            Material coreMat = (rank == 0) ? MatGhostCyan : (rank == 1 ? MatNecroGreenGlow : MatGhostViolet);

            // Wispy curled tail hovering at Y = 0.25m..0.58m (clearly legless)
            AddPart(p, "WispTail", GetCone6(), new Vector3(0f, 0.58f, -0.04f), new Vector3(166f, 0f, 0f), new Vector3(0.36f, 0.34f, 0.34f), shroudMat);
            // Floating tattered torso & mantle
            AddPart(p, "ShroudBody", GetFrustum6(), new Vector3(0f, 0.52f, 0f), new Vector3(6f, 0f, 0f), new Vector3(0.46f, 0.50f, 0.40f), shroudMat);
            // Hooded cowl & hollow shadow face with glowing eyes
            AddPart(p, "Cowl", GetCone6(), new Vector3(0f, 0.96f, -0.04f), new Vector3(-22f, 0f, 0f), new Vector3(0.36f, 0.36f, 0.38f), shroudMat);
            AddPart(p, "ShadowFace", GetLowSphere(), new Vector3(0f, 1.06f, 0.04f), Vector3.zero, new Vector3(0.18f, 0.20f, 0.16f), MatObsidian);
            AddPart(p, "EyeL", GetOcta(), new Vector3(-0.045f, 1.08f, 0.12f), Vector3.zero, new Vector3(0.05f, 0.04f, 0.04f), coreMat);
            AddPart(p, "EyeR", GetOcta(), new Vector3(0.045f, 1.08f, 0.12f), Vector3.zero, new Vector3(0.05f, 0.04f, 0.04f), coreMat);

            // Reaching spectral arms & claws (+Z)
            AddPart(p, "ArmL", GetCone6(), new Vector3(-0.22f, 0.86f, 0.10f), new Vector3(72f, -12f, 12f), new Vector3(0.11f, 0.38f, 0.11f), shroudMat);
            AddPart(p, "ArmR", GetCone6(), new Vector3(0.22f, 0.86f, 0.10f), new Vector3(72f, 12f, -12f), new Vector3(0.11f, 0.38f, 0.11f), shroudMat);

            if (rank == 1) // Spectre: spectral curved sickle/scythe + eerie green chest wisps
            {
                AddPart(p, "CoreGlow", GetOcta(), new Vector3(0f, 0.82f, 0.14f), Vector3.zero, new Vector3(0.14f, 0.20f, 0.12f), MatNecroGreenGlow);
                AddPart(p, "ScytheShaft", GetCyl6(), new Vector3(0.26f, 0.78f, 0.18f), new Vector3(26f, 0f, -8f), new Vector3(0.04f, 0.88f, 0.04f), MatObsidian);
                AddPart(p, "ScytheBlade", GetScytheBlade(), new Vector3(0.28f, 1.18f, 0.36f), new Vector3(14f, 0f, -8f), new Vector3(0.55f, 0.55f, 0.55f), MatNecroGreenGlow);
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
            // R0 Vampire (grounded, high-collared dark cape + rapier), R1 Vampire Lord & R2 Vampire Prince (hovering + wide bat-wing cloak + long sword)
            bool isFlying = (rank >= 1);
            float liftY = (rank == 0) ? 0f : (rank == 1 ? 0.12f : 0.16f);
            Material armorMat = (rank == 0) ? MatObsidian : (rank == 1 ? MatVampCrimson : MatNecroViolet);
            Material trimMat = (rank == 2) ? MatSilver : MatGold;

            // Legs & aristocratic torso
            AddPart(p, "LegL", GetCyl6(), new Vector3(-0.09f, 0.22f + liftY, 0f), Vector3.zero, new Vector3(0.11f, 0.44f, 0.11f), MatObsidian);
            AddPart(p, "LegR", GetCyl6(), new Vector3(0.09f, 0.22f + liftY, 0f), Vector3.zero, new Vector3(0.11f, 0.44f, 0.11f), MatObsidian);
            AddPart(p, "Torso", GetBox(), new Vector3(0f, 0.64f + liftY, 0f), Vector3.zero, new Vector3(0.32f, 0.42f, 0.22f), armorMat);
            AddPart(p, "ChestCrest", GetBox(), new Vector3(0f, 0.66f + liftY, 0.08f), Vector3.zero, new Vector3(0.14f, 0.24f, 0.10f), trimMat);

            // Sweeping dark cloak + iconic high gothic pointed collar
            AddPart(p, "CapeBack", GetFrustum6(), new Vector3(0f, 0.08f + liftY, -0.10f), new Vector3(-10f, 0f, 0f), new Vector3(0.52f, 0.80f, 0.24f), MatObsidian);
            AddPart(p, "HighCollarL", GetWedge(), new Vector3(-0.16f, 0.98f + liftY, -0.06f), new Vector3(-16f, 18f, 20f), new Vector3(0.06f, 0.28f, 0.20f), MatVampCrimson);
            AddPart(p, "HighCollarR", GetWedge(), new Vector3(0.16f, 0.98f + liftY, -0.06f), new Vector3(-16f, -18f, -20f), new Vector3(0.06f, 0.28f, 0.20f), MatVampCrimson);

            // Pale gaunt vampire head + glowing crimson eyes
            AddPart(p, "Head", GetLowSphere(), new Vector3(0f, 0.98f + liftY, 0.02f), Vector3.zero, new Vector3(0.20f, 0.23f, 0.21f), MatVampSkin);
            AddPart(p, "Hair", GetCone6(), new Vector3(0f, 1.04f + liftY, -0.04f), new Vector3(-34f, 0f, 0f), new Vector3(0.22f, 0.18f, 0.24f), MatObsidian);
            AddPart(p, "EyeL", GetOcta(), new Vector3(-0.045f, 1.00f + liftY, 0.11f), Vector3.zero, new Vector3(0.04f, 0.035f, 0.035f), MatRedEyeGlow);
            AddPart(p, "EyeR", GetOcta(), new Vector3(0.045f, 1.00f + liftY, 0.11f), Vector3.zero, new Vector3(0.04f, 0.035f, 0.035f), MatRedEyeGlow);

            if (isFlying) // Vampire Lord & Vampire Prince: wide bat-wing cloak (fits <= 0.78m) + long sword
            {
                Material wingMem = (rank == 1) ? MatVampCrimson : MatNecroViolet;
                AddPart(p, "BatCloakL", GetBatWingLeft(), new Vector3(-0.12f, 0.78f + liftY, -0.08f), new Vector3(6f, 18f, -6f), new Vector3(0.36f, 0.44f, 0.36f), wingMem);
                AddPart(p, "BatCloakR", GetBatWingRight(), new Vector3(0.12f, 0.78f + liftY, -0.08f), new Vector3(6f, -18f, 6f), new Vector3(0.36f, 0.44f, 0.36f), wingMem);
                AddPart(p, "PauldronL", GetLowSphere(), new Vector3(-0.22f, 0.82f + liftY, 0f), Vector3.zero, new Vector3(0.16f, 0.15f, 0.18f), trimMat);
                AddPart(p, "PauldronR", GetLowSphere(), new Vector3(0.22f, 0.82f + liftY, 0f), Vector3.zero, new Vector3(0.16f, 0.15f, 0.18f), trimMat);
                AddSwordAssembly(p, new Vector3(0.24f, 0.62f + liftY, 0.18f), new Vector3(42f, 0f, -8f), 0.66f, 0.07f, MatSilver, MatVampCrimson);

                if (rank == 2) // Vampire Prince royal circlet crown
                {
                    AddPart(p, "Crown", GetRing(), new Vector3(0f, 1.12f + liftY, 0.01f), Vector3.zero, new Vector3(0.22f, 0.22f, 0.22f), MatSilver);
                    AddPart(p, "CrownGem", GetOcta(), new Vector3(0f, 1.16f + liftY, 0.10f), Vector3.zero, new Vector3(0.07f, 0.10f, 0.06f), MatRedEyeGlow);
                }
                return 1.38f;
            }

            // R0 Vampire: slender dueling rapier (+X/+Z)
            AddSwordAssembly(p, new Vector3(0.22f, 0.60f, 0.16f), new Vector3(54f, 0f, -6f), 0.58f, 0.045f, MatSilver, MatGold);
            return 1.20f;
        }

        private static float BuildNecroTier5Lich(Transform p, int rank)
        {
            // 2x2 Large Ranged/Caster: Floating robed necromancer over carved dark-stone rune dais, crowned skull, tall skull-topped staff with glowing orb
            Material robeMat = (rank == 0) ? MatGraveCloth : (rank == 1 ? MatObsidian : MatNecroViolet);
            Material trimMat = (rank == 0) ? MatBronze : MatGold;
            Material orbMat = (rank == 2) ? MatGhostCyan : MatNecroGreenGlow;

            // Carved hexagonal dark-stone necromantic dais grounded strictly at Y = 0
            AddPart(p, "DaisBase", GetFrustum6(), new Vector3(0f, 0f, 0f), Vector3.zero, new Vector3(1.16f, 0.18f, 1.16f), MatDarkStone);
            AddPart(p, "DaisRuneRing", GetRing(), new Vector3(0f, 0.19f, 0f), Vector3.zero, new Vector3(0.92f, 0.92f, 0.92f), orbMat);

            float floatY = 0.26f;

            // Tall floating necromancer robes + wide ritual shoulder mantle
            AddPart(p, "LichSkirt", GetFrustum6(), new Vector3(0f, floatY, 0f), Vector3.zero, new Vector3(0.76f, 0.78f, 0.66f), robeMat);
            AddPart(p, "LichTorso", GetBox(), new Vector3(0f, 0.92f + floatY, 0f), Vector3.zero, new Vector3(0.46f, 0.44f, 0.32f), robeMat);
            AddPart(p, "LichStole", GetBox(), new Vector3(0f, 0.72f + floatY, 0.14f), Vector3.zero, new Vector3(0.18f, 0.72f, 0.12f), trimMat);
            AddPart(p, "MantleL", GetWedge(), new Vector3(-0.34f, 1.12f + floatY, -0.02f), new Vector3(0f, 0f, 24f), new Vector3(0.24f, 0.18f, 0.34f), trimMat);
            AddPart(p, "MantleR", GetWedge(), new Vector3(0.34f, 1.12f + floatY, -0.02f), new Vector3(0f, 0f, -24f), new Vector3(0.24f, 0.18f, 0.34f), trimMat);

            // Crowned skull head
            AddPart(p, "Skull", GetLowSphere(), new Vector3(0f, 1.30f + floatY, 0.03f), Vector3.zero, new Vector3(0.26f, 0.28f, 0.26f), MatBone);
            AddPart(p, "EyeL", GetOcta(), new Vector3(-0.06f, 1.32f + floatY, 0.15f), Vector3.zero, new Vector3(0.055f, 0.045f, 0.04f), orbMat);
            AddPart(p, "EyeR", GetOcta(), new Vector3(0.06f, 1.32f + floatY, 0.15f), Vector3.zero, new Vector3(0.055f, 0.045f, 0.04f), orbMat);
            // Tall necromancer crown (taller & richer on Archlich / Lich Master)
            float crownH = (rank == 0) ? 0.26f : 0.36f;
            AddPart(p, "Crown", GetCone6(), new Vector3(0f, 1.38f + floatY, 0f), Vector3.zero, new Vector3(0.30f, crownH, 0.30f), trimMat);

            // Tall skull-topped staff (+X/+Z) with glowing death-cloud orb
            AddPart(p, "StaffShaft", GetCyl6(), new Vector3(0.38f, 0.78f + floatY, 0.20f), new Vector3(14f, 0f, -6f), new Vector3(0.065f, 1.38f, 0.065f), MatObsidian);
            AddPart(p, "StaffSkull", GetLowSphere(), new Vector3(0.44f, 1.44f + floatY, 0.36f), Vector3.zero, new Vector3(0.18f, 0.18f, 0.18f), MatBone);
            AddPart(p, "StaffOrb", GetOcta(), new Vector3(0.45f, 1.62f + floatY, 0.38f), Vector3.zero, new Vector3(0.22f, 0.24f, 0.22f), orbMat);

            if (rank == 1) // Archlich: floating necromantic tome (-X) + collar horns
            {
                AddPart(p, "Grimoire", GetBox(), new Vector3(-0.42f, 0.98f + floatY, 0.22f), new Vector3(24f, 20f, -12f), new Vector3(0.24f, 0.08f, 0.30f), MatObsidian);
                AddPart(p, "GrimoireGlow", GetOcta(), new Vector3(-0.42f, 1.12f + floatY, 0.22f), Vector3.zero, new Vector3(0.14f, 0.16f, 0.14f), MatNecroGreenGlow);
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
            Material cloakMat = (rank == 0) ? MatGraveCloth : (rank == 1 ? MatObsidian : MatNecroViolet);
            Material armorMat = (rank == 0) ? MatRustIron : (rank == 1 ? MatObsidian : MatSilver);
            Material glowMat = (rank == 2) ? MatGhostViolet : MatNecroGreenGlow;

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
            Material bladeMat = (rank == 1) ? MatNecroGreenGlow : MatSilver;
            AddPart(p, "ScytheShaft", GetCyl6(), new Vector3(0.34f, 0.96f, 0.24f), new Vector3(24f, 0f, -8f), new Vector3(0.065f, 1.66f, 0.065f), MatObsidian);
            AddPart(p, "ScytheBlade", GetScytheBlade(), new Vector3(0.38f, 1.68f, 0.54f), new Vector3(14f, 0f, -8f), new Vector3(1.05f, 1.05f, 1.05f), bladeMat);

            if (rank == 1) // Wraith: glowing emerald chest core + horned hood crown
            {
                AddPart(p, "ChestCore", GetOcta(), new Vector3(0f, 1.14f, 0.20f), Vector3.zero, new Vector3(0.18f, 0.24f, 0.14f), MatNecroGreenGlow);
                AddPart(p, "WraithHornL", GetCone6(), new Vector3(-0.18f, 1.66f, 0.02f), new Vector3(12f, 0f, 34f), new Vector3(0.09f, 0.28f, 0.09f), MatObsidian);
                AddPart(p, "WraithHornR", GetCone6(), new Vector3(0.18f, 1.66f, 0.02f), new Vector3(12f, 0f, -34f), new Vector3(0.09f, 0.28f, 0.09f), MatObsidian);
                return 1.96f;
            }
            return 1.88f;
        }

        private static float BuildNecroTier7Dragon(Transform p, int rank)
        {
            // 2x2 Large Flyer: Skeletal rearing undead dragon with segmented spine, ribcage, horned skull, jaw, tail, wide bat wings
            Material boneMat = (rank == 0) ? MatBone : (rank == 1 ? MatCharBone : MatGhostBone);
            Material wingMat = (rank == 0) ? MatWingDark : (rank == 1 ? MatGhostTeal : MatGhostViolet);
            Material glowMat = (rank == 0) ? MatNecroGreenGlow : (rank == 1 ? MatNecroGreenGlow : MatGhostCyan);

            float hoverY = 0.14f;

            // Skeletal hind legs & claws
            AddPart(p, "HindLegL", GetCyl6(), new Vector3(-0.28f, 0.30f + hoverY * 0.5f, -0.32f), new Vector3(-18f, 0f, 0f), new Vector3(0.14f, 0.58f, 0.14f), boneMat);
            AddPart(p, "HindLegR", GetCyl6(), new Vector3(0.28f, 0.30f + hoverY * 0.5f, -0.32f), new Vector3(-18f, 0f, 0f), new Vector3(0.14f, 0.58f, 0.14f), boneMat);
            AddPart(p, "ForeClawL", GetCyl6(), new Vector3(-0.26f, 0.42f + hoverY, 0.26f), new Vector3(32f, 0f, 10f), new Vector3(0.11f, 0.44f, 0.11f), boneMat);
            AddPart(p, "ForeClawR", GetCyl6(), new Vector3(0.26f, 0.42f + hoverY, 0.26f), new Vector3(32f, 0f, -10f), new Vector3(0.11f, 0.44f, 0.11f), boneMat);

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

        private static void AddBowAssembly(Transform p, float x, float y, float z, float bowHeight, Material limbMat, Material tipMat)
        {
            float limbLen = bowHeight * 0.54f;
            AddPart(p, "BowUpper", GetBox(), new Vector3(x, y + limbLen * 0.44f, z - 0.03f), new Vector3(-28f, 0f, 0f), new Vector3(0.045f, limbLen, 0.045f), limbMat);
            AddPart(p, "BowLower", GetBox(), new Vector3(x, y - limbLen * 0.44f, z - 0.03f), new Vector3(28f, 0f, 0f), new Vector3(0.045f, limbLen, 0.045f), limbMat);
            AddPart(p, "Arrow", GetCyl6(), new Vector3(x, y, z + 0.04f), new Vector3(90f, 0f, 0f), new Vector3(0.025f, 0.44f, 0.025f), tipMat);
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

        private static void AddPart(Transform parent, string partName, Mesh mesh, Vector3 localPos, Vector3 localEuler, Vector3 localScale, Material mat)
        {
            if (mesh == null || mat == null) return;

            GameObject go = new GameObject(partName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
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
            Material mat = MaterialUtils.CreateURPLitMaterial("Mat_ProcUnit_" + key, color, null, smoothness, metallic);
            _matCache[key] = mat;
            return mat;
        }

        private static Material GetEmissive(string key, Color baseColor, Color emissionColor, float smoothness, float metallic)
        {
            if (_matCache.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }
            Material mat = MaterialUtils.CreateURPLitMaterial("Mat_ProcUnit_" + key, baseColor, null, smoothness, metallic);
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
