using UnityEngine;

namespace HommClone.Creatures
{
    public static partial class ProceduralCreatureVisualBuilder
    {
        // =========================================================================
        // DUNGEON PALETTE (Base = Slate-Grey + Pale Skin + Olive/Blue-Grey Scales,
        //                  B = Pitch-Black Obsidian + Royal Violet + Dark Gold/Teal,
        //                  C = Heavy Dark-Steel Plate + Bold Crimson Red)
        // =========================================================================
        private static Material MatDngPaleSkin => GetLit("Dng_PaleSkin", new Color(0.84f, 0.80f, 0.82f), 0.18f, 0.02f);
        private static Material MatDngSlateCloth => GetLit("Dng_SlateCloth", new Color(0.32f, 0.34f, 0.40f), 0.16f, 0.06f);
        private static Material MatDngSlateArmor => GetLit("Dng_SlateArmor", new Color(0.42f, 0.45f, 0.50f), 0.44f, 0.48f);
        private static Material MatDngMatteIron => GetLit("Dng_MatteIron", new Color(0.46f, 0.48f, 0.52f), 0.42f, 0.52f);
        private static Material MatDngScaleBlueGrey => GetLit("Dng_ScaleBlueGrey", new Color(0.42f, 0.48f, 0.56f), 0.28f, 0.12f);
        private static Material MatDngScaleOlive => GetLit("Dng_ScaleOlive", new Color(0.36f, 0.46f, 0.28f), 0.24f, 0.08f);
        private static Material MatDngBullHideBase => GetLit("Dng_BullHideBase", new Color(0.38f, 0.34f, 0.32f), 0.16f, 0.04f);
        private static Material MatDngIndigoCloth => GetLit("Dng_IndigoCloth", new Color(0.24f, 0.22f, 0.36f), 0.20f, 0.06f);
        private static Material MatDngPaleVioletGlow => GetEmissive("Dng_PaleVioletGlow", new Color(0.68f, 0.58f, 0.88f), new Color(0.52f, 0.42f, 0.78f) * 0.95f, 0.45f, 0.05f);

        private static Material MatDngObsidian => GetLit("Dng_Obsidian", new Color(0.09f, 0.08f, 0.12f), 0.54f, 0.62f);
        private static Material MatDngBlackScale => GetLit("Dng_BlackScale", new Color(0.08f, 0.08f, 0.11f), 0.58f, 0.46f);
        private static Material MatDngRoyalViolet => GetLit("Dng_RoyalViolet", new Color(0.36f, 0.14f, 0.58f), 0.32f, 0.18f);
        private static Material MatDngVioletGlow => GetEmissive("Dng_VioletGlow", new Color(0.66f, 0.26f, 0.96f), new Color(0.60f, 0.18f, 0.98f) * 1.40f, 0.55f, 0.08f);
        private static Material MatDngDarkGold => GetLit("Dng_DarkGold", new Color(0.74f, 0.56f, 0.18f), 0.68f, 0.72f);
        private static Material MatDngTealLizard => GetLit("Dng_TealLizard", new Color(0.14f, 0.48f, 0.56f), 0.32f, 0.16f);
        private static Material MatDngDeepMagenta => GetLit("Dng_DeepMagenta", new Color(0.42f, 0.14f, 0.38f), 0.34f, 0.16f);
        private static Material MatDngPoisonGreen => GetEmissive("Dng_PoisonGreen", new Color(0.28f, 0.78f, 0.26f), new Color(0.22f, 0.76f, 0.18f) * 1.15f, 0.42f, 0.06f);

        private static Material MatDngHeavySteel => GetLit("Dng_HeavySteel", new Color(0.28f, 0.30f, 0.35f), 0.62f, 0.74f);
        private static Material MatDngCrimson => GetLit("Dng_Crimson", new Color(0.72f, 0.10f, 0.13f), 0.28f, 0.12f);
        private static Material MatDngCrimsonScale => GetLit("Dng_CrimsonScale", new Color(0.64f, 0.11f, 0.14f), 0.34f, 0.16f);
        private static Material MatDngFoulScale => GetLit("Dng_FoulScale", new Color(0.40f, 0.14f, 0.12f), 0.26f, 0.10f);
        private static Material MatDngCrimsonGlow => GetEmissive("Dng_CrimsonGlow", new Color(0.96f, 0.18f, 0.16f), new Color(0.98f, 0.16f, 0.12f) * 1.45f, 0.55f, 0.08f);
        private static Material MatDngAcidGreenGlow => GetEmissive("Dng_AcidGreenGlow", new Color(0.56f, 0.96f, 0.18f), new Color(0.48f, 0.98f, 0.12f) * 1.45f, 0.52f, 0.06f);

        private static float BuildDungeonCreature(Transform p, int tier, int rank)
        {
            switch (tier)
            {
                case 1: return BuildDungeonTier1Scout(p, rank);
                case 2: return BuildDungeonTier2BloodMaiden(p, rank);
                case 3: return BuildDungeonTier3Minotaur(p, rank);
                case 4: return BuildDungeonTier4Raider(p, rank);
                case 5: return BuildDungeonTier5Hydra(p, rank);
                case 6: return BuildDungeonTier6ShadowWitch(p, rank);
                default: return BuildDungeonTier7Dragon(p, rank);
            }
        }

        private static void GetDungeonPalette(
            int rank,
            out Material clothMat,
            out Material armorMat,
            out Material accentMat,
            out Material glowMat)
        {
            if (rank == 1)
            {
                clothMat = MatDngObsidian;
                armorMat = MatDngObsidian;
                accentMat = MatDngRoyalViolet;
                glowMat = MatDngVioletGlow;
            }
            else if (rank == 2)
            {
                clothMat = MatDngCrimson;
                armorMat = MatDngHeavySteel;
                accentMat = MatDngCrimson;
                glowMat = MatDngCrimsonGlow;
            }
            else
            {
                clothMat = MatDngSlateCloth;
                armorMat = MatDngSlateArmor;
                accentMat = MatDngMatteIron;
                glowMat = MatDngPaleVioletGlow;
            }
        }

        // ---------------------------------------------------------------------
        // TIER 1: Scout (0) / Assassin (1) / Stalker (2)
        // ---------------------------------------------------------------------
        private static float BuildDungeonTier1Scout(Transform p, int rank)
        {
            GetDungeonPalette(rank, out Material clothMat, out Material armorMat, out Material accentMat, out Material glowMat);
            Material cloakMat = (rank == 2) ? MatDngHeavySteel : clothMat;

            // Agile crouched dark-elf assassin grounded at Y = 0
            AddPart(p, "LegL", GetCyl6(), new Vector3(-0.10f, 0.23f, 0.04f), new Vector3(14f, 0f, 5f), new Vector3(0.095f, 0.46f, 0.095f), armorMat);
            AddPart(p, "LegR", GetCyl6(), new Vector3(0.10f, 0.23f, -0.04f), new Vector3(-14f, 0f, -5f), new Vector3(0.095f, 0.46f, 0.095f), armorMat);
            AddPart(p, "Tunic", GetFrustum6(), new Vector3(0f, 0.34f, 0f), Vector3.zero, new Vector3(0.32f, 0.22f, 0.26f), clothMat);
            AddPart(p, "Torso", GetBox(), new Vector3(0f, 0.68f, 0.02f), new Vector3(12f, 0f, 0f), new Vector3(0.28f, 0.38f, 0.20f), armorMat);
            AddPart(p, "Belt", GetBox(), new Vector3(0f, 0.52f, 0.02f), Vector3.zero, new Vector3(0.31f, 0.07f, 0.22f), accentMat);
            AddPart(p, "Cloak", GetWedge(), new Vector3(0f, 0.56f, -0.15f), new Vector3(-14f, 0f, 0f), new Vector3(0.38f, 0.62f, 0.11f), cloakMat);

            // Arms
            AddPart(p, "ArmL", GetCyl6(), new Vector3(-0.20f, 0.70f, 0.08f), new Vector3(34f, 0f, 16f), new Vector3(0.082f, 0.32f, 0.082f), armorMat);
            AddPart(p, "ArmR", GetCyl6(), new Vector3(0.20f, 0.70f, 0.12f), new Vector3(54f, 0f, -12f), new Vector3(0.082f, 0.32f, 0.082f), armorMat);

            // Hooded dark-elf head + glowing eyes
            Vector3 headPos = new Vector3(0f, 0.99f, 0.05f);
            AddPart(p, "Head", GetLowSphere(), headPos, Vector3.zero, new Vector3(0.19f, 0.21f, 0.19f), MatDngPaleSkin);
            AddPart(p, "Hood", GetFrustum6(), headPos + new Vector3(0f, -0.02f, -0.02f), new Vector3(8f, 0f, 0f), new Vector3(0.28f, 0.27f, 0.28f), cloakMat);
            AddPart(p, "HoodPeak", GetCone6(), headPos + new Vector3(0f, 0.08f, -0.14f), new Vector3(-54f, 0f, 0f), new Vector3(0.14f, 0.20f, 0.14f), cloakMat);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.045f, 0.015f, 0.095f), Vector3.zero, new Vector3(0.032f, 0.026f, 0.026f), glowMat);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.045f, 0.015f, 0.095f), Vector3.zero, new Vector3(0.032f, 0.026f, 0.026f), glowMat);

            if (rank == 2) // Stalker: masked heavy steel hood, spiked bracers/pauldrons, crimson trim & dual curved melee daggers
            {
                AddPart(p, "MaskPlate", GetBox(), headPos + new Vector3(0f, -0.04f, 0.05f), Vector3.zero, new Vector3(0.19f, 0.10f, 0.14f), MatDngHeavySteel);
                AddPart(p, "HoodCrimsonTrim", GetRing(), headPos + new Vector3(0f, 0.02f, 0.02f), new Vector3(82f, 0f, 0f), new Vector3(0.26f, 0.26f, 0.26f), MatDngCrimson);
                AddPart(p, "PauldronL", GetWedge(), new Vector3(-0.22f, 0.86f, 0.02f), new Vector3(0f, 0f, 26f), new Vector3(0.16f, 0.13f, 0.22f), MatDngHeavySteel);
                AddPart(p, "PauldronR", GetWedge(), new Vector3(0.22f, 0.86f, 0.02f), new Vector3(0f, 0f, -26f), new Vector3(0.16f, 0.13f, 0.22f), MatDngHeavySteel);
                AddPart(p, "CloakLining", GetWedge(), new Vector3(0f, 0.54f, -0.11f), new Vector3(-14f, 0f, 0f), new Vector3(0.32f, 0.56f, 0.06f), MatDngCrimson);
                AddPart(p, "BracerL", GetCyl6(), new Vector3(-0.24f, 0.62f, 0.16f), new Vector3(34f, 0f, 16f), new Vector3(0.105f, 0.14f, 0.105f), MatDngHeavySteel);
                AddPart(p, "BracerR", GetCyl6(), new Vector3(0.24f, 0.62f, 0.18f), new Vector3(54f, 0f, -12f), new Vector3(0.105f, 0.14f, 0.105f), MatDngHeavySteel);

                // Dual curved melee daggers
                AddPart(p, "DaggerL", GetScytheBlade(), new Vector3(-0.245f, 0.61f, 0.18f), new Vector3(12f, -18f, 16f), new Vector3(0.56f, 0.48f, 0.56f), MatSilver);
                AddPart(p, "DaggerR", GetScytheBlade(), new Vector3(0.245f, 0.61f, 0.20f), new Vector3(10f, 18f, -16f), new Vector3(0.56f, 0.48f, 0.56f), MatSilver);
                return 1.20f;
            }

            // Scout (Base) & Assassin (B): compact wrist/hand crossbow mounted on right forearm
            Material boltMat = (rank == 1) ? MatDngPoisonGreen : MatDngMatteIron;
            Material bowFrameMat = (rank == 1) ? MatDngDarkGold : MatDngMatteIron;
            AddPart(p, "CrossbowStock", GetBox(), new Vector3(0.24f, 0.66f, 0.30f), new Vector3(6f, 0f, 0f), new Vector3(0.065f, 0.065f, 0.34f), armorMat);
            AddPart(p, "CrossbowProd", GetBox(), new Vector3(0.24f, 0.68f, 0.42f), Vector3.zero, new Vector3(0.32f, 0.04f, 0.05f), bowFrameMat);
            AddPart(p, "CrossbowBolt", GetCyl6(), new Vector3(0.24f, 0.70f, 0.38f), new Vector3(90f, 0f, 0f), new Vector3(0.025f, 0.28f, 0.025f), boltMat);

            if (rank == 1) // Assassin: green-tinted hair fringe, poison belt vial, subtle gold clasps
            {
                AddPart(p, "PoisonHair", GetBox(), headPos + new Vector3(0f, 0.04f, 0.06f), Vector3.zero, new Vector3(0.18f, 0.06f, 0.09f), MatDngPoisonGreen);
                AddPart(p, "PoisonVial", GetCyl6(), new Vector3(-0.15f, 0.50f, 0.09f), new Vector3(0f, 0f, 14f), new Vector3(0.055f, 0.12f, 0.055f), MatDngPoisonGreen);
                AddPart(p, "CloakClasp", GetOcta(), new Vector3(0f, 0.84f, 0.13f), Vector3.zero, new Vector3(0.07f, 0.07f, 0.05f), MatDngDarkGold);
            }

            return 1.18f;
        }

        // ---------------------------------------------------------------------
        // TIER 2: Blood Maiden (0) / Blood Fury (1) / Blood Sister (2)
        // ---------------------------------------------------------------------
        private static float BuildDungeonTier2BloodMaiden(Transform p, int rank)
        {
            GetDungeonPalette(rank, out Material clothMat, out Material armorMat, out Material accentMat, out Material glowMat);
            Material hairMat = (rank == 0) ? MatSilver : (rank == 1 ? MatDngRoyalViolet : MatDngObsidian);
            Material bladeMat = (rank == 0) ? MatDngMatteIron : (rank == 1 ? MatSilver : MatSilver);
            Material hiltMat = (rank == 0) ? MatDngSlateArmor : (rank == 1 ? MatDngDarkGold : MatDngCrimson);

            // Sleek agile female dark-elf skirmisher grounded at Y = 0
            AddPart(p, "LegL", GetCyl6(), new Vector3(-0.085f, 0.26f, 0.03f), new Vector3(10f, 0f, 5f), new Vector3(0.080f, 0.52f, 0.080f), armorMat);
            AddPart(p, "LegR", GetCyl6(), new Vector3(0.085f, 0.26f, -0.03f), new Vector3(-10f, 0f, -5f), new Vector3(0.080f, 0.52f, 0.080f), armorMat);
            AddPart(p, "WarSkirt", GetFrustum6(), new Vector3(0f, 0.38f, 0f), Vector3.zero, new Vector3(0.28f, 0.20f, 0.23f), clothMat);
            AddPart(p, "Torso", GetBox(), new Vector3(0f, 0.72f, 0f), new Vector3(6f, 0f, 0f), new Vector3(0.24f, 0.36f, 0.16f), armorMat);
            AddPart(p, "Sash", GetBox(), new Vector3(0f, 0.56f, 0.01f), Vector3.zero, new Vector3(0.27f, 0.08f, 0.19f), accentMat);

            // Slender raised arms
            AddPart(p, "ArmL", GetCyl6(), new Vector3(-0.19f, 0.75f, 0.08f), new Vector3(36f, 0f, 22f), new Vector3(0.068f, 0.34f, 0.068f), MatDngPaleSkin);
            AddPart(p, "ArmR", GetCyl6(), new Vector3(0.19f, 0.75f, 0.08f), new Vector3(44f, 0f, -22f), new Vector3(0.068f, 0.34f, 0.068f), MatDngPaleSkin);

            // Head, long pointed dark-elf ears & flowing hair
            Vector3 headPos = new Vector3(0f, 1.04f, 0.02f);
            AddPart(p, "Head", GetLowSphere(), headPos, Vector3.zero, new Vector3(0.18f, 0.21f, 0.19f), MatDngPaleSkin);
            AddPart(p, "HairCap", GetLowSphere(), headPos + new Vector3(0f, 0.04f, -0.03f), Vector3.zero, new Vector3(0.20f, 0.18f, 0.20f), hairMat);
            AddPart(p, "HairFlow", GetWedge(), headPos + new Vector3(0f, -0.14f, -0.14f), new Vector3(-24f, 0f, 0f), new Vector3(0.18f, 0.42f, 0.09f), hairMat);
            AddPart(p, "EarL", GetCone6(), headPos + new Vector3(-0.10f, 0.01f, -0.01f), new Vector3(-6f, 0f, 78f), new Vector3(0.042f, 0.15f, 0.042f), MatDngPaleSkin);
            AddPart(p, "EarR", GetCone6(), headPos + new Vector3(0.10f, 0.01f, -0.01f), new Vector3(-6f, 0f, -78f), new Vector3(0.042f, 0.15f, 0.042f), MatDngPaleSkin);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.040f, 0.015f, 0.092f), Vector3.zero, new Vector3(0.032f, 0.026f, 0.026f), glowMat);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.040f, 0.015f, 0.092f), Vector3.zero, new Vector3(0.032f, 0.026f, 0.026f), glowMat);

            // Dual curved assassin daggers
            AddPart(p, "DaggerHiltL", GetCyl6(), new Vector3(-0.27f, 0.68f, 0.20f), new Vector3(62f, -18f, 16f), new Vector3(0.042f, 0.14f, 0.042f), hiltMat);
            AddPart(p, "DaggerL", GetScytheBlade(), new Vector3(-0.29f, 0.70f, 0.24f), new Vector3(-20f, -18f, 16f), new Vector3(0.66f, 0.56f, 0.66f), bladeMat);
            AddPart(p, "DaggerHiltR", GetCyl6(), new Vector3(0.27f, 0.70f, 0.22f), new Vector3(58f, 18f, -16f), new Vector3(0.042f, 0.14f, 0.042f), hiltMat);
            AddPart(p, "DaggerR", GetScytheBlade(), new Vector3(0.29f, 0.72f, 0.26f), new Vector3(-18f, 18f, -16f), new Vector3(0.66f, 0.56f, 0.66f), bladeMat);

            if (rank == 1) // Blood Fury: obsidian armor trim, violet sash tail & dark-gold brow diadem
            {
                AddPart(p, "FuryDiadem", GetRing(), headPos + new Vector3(0f, 0.06f, 0.01f), Vector3.zero, new Vector3(0.20f, 0.20f, 0.20f), MatDngDarkGold);
                AddPart(p, "FuryRibbon", GetWedge(), new Vector3(0f, 0.42f, -0.15f), new Vector3(-22f, 0f, 0f), new Vector3(0.16f, 0.36f, 0.07f), MatDngRoyalViolet);
            }
            else if (rank == 2) // Blood Sister: heavier dark-steel pauldrons, armored circlet, steel bracers & crimson capelet
            {
                AddPart(p, "PauldronL", GetWedge(), new Vector3(-0.21f, 0.89f, 0f), new Vector3(0f, 0f, 28f), new Vector3(0.16f, 0.13f, 0.20f), MatDngHeavySteel);
                AddPart(p, "PauldronR", GetWedge(), new Vector3(0.21f, 0.89f, 0f), new Vector3(0f, 0f, -28f), new Vector3(0.16f, 0.13f, 0.20f), MatDngHeavySteel);
                AddPart(p, "SisterCirclet", GetRing(), headPos + new Vector3(0f, 0.06f, 0.01f), Vector3.zero, new Vector3(0.21f, 0.21f, 0.21f), MatDngHeavySteel);
                AddPart(p, "SisterCrest", GetCone6(), headPos + new Vector3(0f, 0.10f, 0.09f), new Vector3(14f, 0f, 0f), new Vector3(0.06f, 0.12f, 0.06f), MatDngCrimson);
                AddPart(p, "CrimsonCapelet", GetWedge(), new Vector3(0f, 0.66f, -0.14f), new Vector3(-16f, 0f, 0f), new Vector3(0.34f, 0.46f, 0.08f), MatDngCrimson);
            }

            return 1.22f;
        }

        // ---------------------------------------------------------------------
        // TIER 3: Minotaur (0) / Minotaur Guard (1) / Minotaur Taskmaster (2)
        // ---------------------------------------------------------------------
        private static float BuildDungeonTier3Minotaur(Transform p, int rank)
        {
            GetDungeonPalette(rank, out Material clothMat, out Material armorMat, out Material accentMat, out Material glowMat);
            Material hideMat = (rank == 0) ? MatDngBullHideBase : (rank == 1 ? MatDngObsidian : MatDngFoulScale);
            Material hornMat = (rank == 1) ? MatDngDarkGold : MatBone;
            Material axeBladeMat = (rank == 0) ? MatDngMatteIron : (rank == 1 ? MatDngObsidian : MatSilver);
            Material axeTrimMat = (rank == 0) ? MatDngSlateArmor : (rank == 1 ? MatDngDarkGold : MatDngCrimson);

            // Tall muscular upright bull-headed warrior grounded at Y = 0
            AddPart(p, "HoofL", GetCyl6(), new Vector3(-0.17f, 0.06f, 0.02f), Vector3.zero, new Vector3(0.16f, 0.12f, 0.18f), MatDngObsidian);
            AddPart(p, "HoofR", GetCyl6(), new Vector3(0.17f, 0.06f, 0.02f), Vector3.zero, new Vector3(0.16f, 0.12f, 0.18f), MatDngObsidian);
            AddPart(p, "LegL", GetCyl6(), new Vector3(-0.17f, 0.30f, 0f), Vector3.zero, new Vector3(0.16f, 0.48f, 0.17f), hideMat);
            AddPart(p, "LegR", GetCyl6(), new Vector3(0.17f, 0.30f, 0f), Vector3.zero, new Vector3(0.16f, 0.48f, 0.17f), hideMat);
            AddPart(p, "LoinCloth", GetFrustum6(), new Vector3(0f, 0.44f, 0f), Vector3.zero, new Vector3(0.50f, 0.24f, 0.38f), clothMat);
            AddPart(p, "Torso", GetBox(), new Vector3(0f, 0.84f, 0.02f), new Vector3(10f, 0f, 0f), new Vector3(0.58f, 0.50f, 0.36f), hideMat);
            AddPart(p, "Tail", GetCyl6(), new Vector3(0f, 0.48f, -0.24f), new Vector3(-52f, 0f, 0f), new Vector3(0.05f, 0.36f, 0.05f), hideMat);

            // Broad muscular arms gripping heavy 2H battleaxe
            AddPart(p, "ArmL", GetCyl6(), new Vector3(-0.36f, 0.84f, 0.08f), new Vector3(28f, 0f, 16f), new Vector3(0.15f, 0.46f, 0.15f), hideMat);
            AddPart(p, "ArmR", GetCyl6(), new Vector3(0.36f, 0.84f, 0.12f), new Vector3(40f, 0f, -14f), new Vector3(0.15f, 0.46f, 0.15f), hideMat);

            // Snouted bull head + nose ring + massive curved horns
            Vector3 headPos = new Vector3(0f, 1.24f, 0.08f);
            AddPart(p, "Head", GetBox(), headPos, new Vector3(8f, 0f, 0f), new Vector3(0.28f, 0.28f, 0.32f), hideMat);
            AddPart(p, "BullSnout", GetBox(), headPos + new Vector3(0f, -0.05f, 0.16f), new Vector3(12f, 0f, 0f), new Vector3(0.20f, 0.16f, 0.18f), hideMat);
            AddPart(p, "NoseRing", GetRing(), headPos + new Vector3(0f, -0.09f, 0.25f), new Vector3(90f, 0f, 0f), new Vector3(0.10f, 0.10f, 0.10f), axeTrimMat);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.08f, 0.04f, 0.16f), Vector3.zero, new Vector3(0.048f, 0.040f, 0.040f), glowMat);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.08f, 0.04f, 0.16f), Vector3.zero, new Vector3(0.048f, 0.040f, 0.040f), glowMat);
            AddHornPair(p, "BullHorn", headPos, 0.13f, 0.10f, 0.02f, 0.42f, 0.085f, 12f, 52f, hornMat, ramCurl: false);

            // Heavy two-handed battleaxe
            AddAxeOrHammer(p, "MinotaurAxe", new Vector3(0.42f, 0.96f, 0.24f), new Vector3(18f, 0f, -12f), 1.48f, 1.15f, MatWood, axeBladeMat, axeTrimMat, isHammer: false, doubleBlade: true);

            if (rank == 0) // Minotaur: slate leather chest strap
            {
                AddPart(p, "Strap", GetBox(), new Vector3(0f, 0.84f, 0.04f), new Vector3(10f, 0f, 34f), new Vector3(0.62f, 0.10f, 0.39f), MatDngSlateCloth);
                return 1.54f;
            }
            if (rank == 1) // Minotaur Guard: black-and-gold chestplate & broad pauldrons
            {
                AddPart(p, "GuardBreastplate", GetBox(), new Vector3(0f, 0.86f, 0.06f), new Vector3(10f, 0f, 0f), new Vector3(0.56f, 0.42f, 0.36f), MatDngObsidian);
                AddPart(p, "GuardGoldTrim", GetBox(), new Vector3(0f, 0.86f, 0.23f), new Vector3(10f, 0f, 0f), new Vector3(0.24f, 0.36f, 0.05f), MatDngDarkGold);
                AddPart(p, "PauldronL", GetLowSphere(), new Vector3(-0.38f, 1.04f, 0.02f), Vector3.zero, new Vector3(0.26f, 0.24f, 0.26f), MatDngObsidian);
                AddPart(p, "PauldronR", GetLowSphere(), new Vector3(0.38f, 1.04f, 0.02f), Vector3.zero, new Vector3(0.26f, 0.24f, 0.26f), MatDngObsidian);
                return 1.58f;
            }

            // Minotaur Taskmaster (Rank 2): heavy spiked steel helm/plate + bold crimson war-cape
            AddPart(p, "TaskmasterPlate", GetBox(), new Vector3(0f, 0.86f, 0.06f), new Vector3(10f, 0f, 0f), new Vector3(0.62f, 0.48f, 0.40f), MatDngHeavySteel);
            AddPart(p, "TaskmasterHelm", GetFrustum6(), headPos + new Vector3(0f, 0.02f, -0.02f), new Vector3(8f, 0f, 0f), new Vector3(0.34f, 0.24f, 0.36f), MatDngHeavySteel);
            AddPart(p, "HelmSpike", GetCone6(), headPos + new Vector3(0f, 0.20f, 0.04f), new Vector3(10f, 0f, 0f), new Vector3(0.08f, 0.22f, 0.08f), MatDngCrimson);
            AddPart(p, "PauldronL", GetLowSphere(), new Vector3(-0.40f, 1.06f, 0.02f), Vector3.zero, new Vector3(0.32f, 0.28f, 0.30f), MatDngHeavySteel);
            AddPart(p, "PauldronR", GetLowSphere(), new Vector3(0.40f, 1.06f, 0.02f), Vector3.zero, new Vector3(0.32f, 0.28f, 0.30f), MatDngHeavySteel);
            AddPart(p, "PauldronSpikeL", GetCone6(), new Vector3(-0.48f, 1.18f, 0.02f), new Vector3(0f, 0f, 34f), new Vector3(0.08f, 0.20f, 0.08f), MatSilver);
            AddPart(p, "PauldronSpikeR", GetCone6(), new Vector3(0.48f, 1.18f, 0.02f), new Vector3(0f, 0f, -34f), new Vector3(0.08f, 0.20f, 0.08f), MatSilver);
            AddPart(p, "WarCape", GetWedge(), new Vector3(0f, 0.70f, -0.26f), new Vector3(-14f, 0f, 0f), new Vector3(0.58f, 0.86f, 0.12f), MatDngCrimson);
            return 1.66f;
        }

        // ---------------------------------------------------------------------
        // TIER 4: Dark Raider (0) / Grim Raider (1) / Brisk Raider (2) -- 2x2 Large
        // ---------------------------------------------------------------------
        private static float BuildDungeonTier4Raider(Transform p, int rank)
        {
            GetDungeonPalette(rank, out Material clothMat, out Material armorMat, out Material accentMat, out Material glowMat);
            Material lizardMat = (rank == 0) ? MatDngScaleOlive : (rank == 1 ? MatDngTealLizard : MatDngCrimsonScale);
            Material lizardBellyMat = (rank == 0) ? MatDngScaleBlueGrey : (rank == 1 ? MatDngObsidian : MatDngHeavySteel);
            Material lanceMat = (rank == 0) ? MatDngMatteIron : (rank == 1 ? MatDngDarkGold : MatSilver);

            // Giant crested dragon-like lizard mount grounded at Y = 0
            Vector3 neckTop = AddQuadrupedBody(
                p,
                bodyW: 0.56f,
                bodyH: 0.38f,
                bodyLen: 1.12f,
                legH: 0.44f,
                legThick: 0.15f,
                neckLen: 0.42f,
                neckPitchDeg: 34f,
                coatMat: lizardMat,
                legMat: lizardMat,
                hoofMat: MatDngObsidian,
                tailMat: lizardMat,
                archedTail: false);

            // Sweeping scaled tail extension + dorsal lizard spine ridge
            AddPart(p, "LizardTailExt", GetCone6(), new Vector3(0f, 0.46f, -0.82f), new Vector3(-104f, 0f, 0f), new Vector3(0.20f, 0.54f, 0.20f), lizardMat);
            for (int c = 0; c < 4; c++)
            {
                float cz = Mathf.Lerp(-0.36f, 0.34f, c / 3f);
                AddPart(p, "LizardSpine_" + c, GetWedge(), new Vector3(0f, 0.78f, cz), new Vector3(-18f, 0f, 0f), new Vector3(0.08f, 0.16f, 0.14f), lizardBellyMat);
            }

            // Reptilian crested MountHead + jaws + glowing eyes
            Vector3 mountHeadPos = neckTop + new Vector3(0f, 0.02f, 0.18f);
            AddPart(p, "MountHead", GetBox(), mountHeadPos, new Vector3(20f, 0f, 0f), new Vector3(0.28f, 0.22f, 0.48f), lizardMat);
            AddPart(p, "MountJaw", GetBox(), mountHeadPos + new Vector3(0f, -0.10f, 0.04f), new Vector3(32f, 0f, 0f), new Vector3(0.22f, 0.09f, 0.36f), lizardBellyMat);
            AddPart(p, "MountFrill", GetWedge(), mountHeadPos + new Vector3(0f, 0.12f, -0.16f), new Vector3(-32f, 0f, 0f), new Vector3(0.10f, 0.22f, 0.22f), accentMat);
            AddPart(p, "MountEyeL", GetOcta(), mountHeadPos + new Vector3(-0.12f, 0.04f, 0.10f), Vector3.zero, new Vector3(0.05f, 0.045f, 0.045f), glowMat);
            AddPart(p, "MountEyeR", GetOcta(), mountHeadPos + new Vector3(0.12f, 0.04f, 0.10f), Vector3.zero, new Vector3(0.05f, 0.045f, 0.045f), glowMat);

            // Saddle & optional barding
            AddPart(p, "Saddle", GetBox(), new Vector3(0f, 0.78f, -0.02f), Vector3.zero, new Vector3(0.60f, 0.22f, 0.56f), armorMat);
            if (rank >= 1)
            {
                AddPart(p, "LizardBarding", GetShieldHeater(), new Vector3(0f, 0.66f, 0.56f), new Vector3(-16f, 0f, 0f), new Vector3(0.46f, 0.36f, 0.12f), armorMat);
            }
            if (rank == 2) // Brisk Raider: heavy steel head/flank plates
            {
                AddPart(p, "MountHeadPlate", GetBox(), mountHeadPos + new Vector3(0f, 0.08f, 0.02f), new Vector3(20f, 0f, 0f), new Vector3(0.26f, 0.09f, 0.42f), MatDngHeavySteel);
            }

            // Armored Dark-Elf Lancer seated in saddle ("RiderHelm" / "RiderTorso" / "RiderPauldronL/R" for RuntimePortraitStudio)
            AddPart(p, "RiderTorso", GetBox(), new Vector3(0f, 1.08f, -0.04f), new Vector3(10f, 0f, 0f), new Vector3(0.32f, 0.40f, 0.22f), armorMat);
            AddPart(p, "RiderPauldronL", GetWedge(), new Vector3(-0.22f, 1.24f, -0.04f), new Vector3(0f, 0f, 26f), new Vector3(rank == 2 ? 0.18f : 0.13f, 0.13f, 0.20f), armorMat);
            AddPart(p, "RiderPauldronR", GetWedge(), new Vector3(0.22f, 1.24f, -0.04f), new Vector3(0f, 0f, -26f), new Vector3(rank == 2 ? 0.18f : 0.13f, 0.13f, 0.20f), armorMat);
            AddPart(p, "RiderCloak", GetWedge(), new Vector3(0f, 1.00f, -0.24f), new Vector3(-28f, 0f, 0f), new Vector3(0.38f, 0.56f, 0.10f), clothMat);
            AddPart(p, "RiderHelm", GetLowSphere(), new Vector3(0f, 1.40f, -0.02f), Vector3.zero, new Vector3(0.22f, 0.24f, 0.23f), armorMat);
            AddPart(p, "RiderPlume", GetWedge(), new Vector3(0f, 1.54f, -0.08f), new Vector3(-28f, 0f, 0f), new Vector3(0.08f, 0.24f, 0.22f), accentMat);
            AddPart(p, "EyeL", GetOcta(), new Vector3(-0.045f, 1.40f, 0.09f), Vector3.zero, new Vector3(0.036f, 0.028f, 0.028f), glowMat);
            AddPart(p, "EyeR", GetOcta(), new Vector3(0.045f, 1.40f, 0.09f), Vector3.zero, new Vector3(0.036f, 0.028f, 0.028f), glowMat);

            // Long cavalry lance angled forward (+Z)
            AddPart(p, "LanceShaft", GetCyl6(), new Vector3(0.26f, 1.06f, 0.50f), new Vector3(84f, 0f, 0f), new Vector3(0.055f, 1.72f, 0.055f), MatWood);
            AddPart(p, "LanceGuard", GetCone6(), new Vector3(0.26f, 1.04f, 0.08f), new Vector3(84f, 0f, 0f), new Vector3(0.16f, 0.20f, 0.16f), armorMat);
            AddPart(p, "LanceTip", GetCone6(), new Vector3(0.26f, 1.15f, 1.32f), new Vector3(84f, 0f, 0f), new Vector3(0.09f, 0.34f, 0.09f), lanceMat);
            AddPart(p, "LancePennant", GetWedge(), new Vector3(0.26f, 0.98f, 0.96f), new Vector3(180f, 0f, 0f), new Vector3(0.04f, 0.26f, 0.22f), accentMat);

            return 1.68f;
        }

        // ---------------------------------------------------------------------
        // TIER 5: Hydra (0, 3 heads) / Deep Hydra (1, 6 heads) / Foul Hydra (2, 6 heads) -- 2x2 Large
        // ---------------------------------------------------------------------
        private static float BuildDungeonTier5Hydra(Transform p, int rank)
        {
            Material scaleMat = (rank == 0) ? MatDngScaleBlueGrey : (rank == 1 ? MatDngDeepMagenta : MatDngFoulScale);
            Material bellyMat = (rank == 0) ? MatDngScaleOlive : (rank == 1 ? MatDngObsidian : MatDngHeavySteel);
            Material spineMat = (rank == 0) ? MatDngSlateArmor : (rank == 1 ? MatDngRoyalViolet : MatDngHeavySteel);
            Material eyeMat = (rank == 0) ? MatDngPaleVioletGlow : (rank == 1 ? MatDngVioletGlow : MatDngAcidGreenGlow);

            // Low, heavy multi-necked reptilian body grounded at Y = 0
            AddPart(p, "LegFL", GetCyl6(), new Vector3(-0.38f, 0.18f, 0.30f), new Vector3(14f, 0f, 16f), new Vector3(0.20f, 0.38f, 0.22f), scaleMat);
            AddPart(p, "LegFR", GetCyl6(), new Vector3(0.38f, 0.18f, 0.30f), new Vector3(14f, 0f, -16f), new Vector3(0.20f, 0.38f, 0.22f), scaleMat);
            AddPart(p, "LegBL", GetCyl6(), new Vector3(-0.36f, 0.18f, -0.34f), new Vector3(-14f, 0f, 16f), new Vector3(0.22f, 0.38f, 0.24f), scaleMat);
            AddPart(p, "LegBR", GetCyl6(), new Vector3(0.36f, 0.18f, -0.34f), new Vector3(-14f, 0f, -16f), new Vector3(0.22f, 0.38f, 0.24f), scaleMat);

            AddPart(p, "HydraBody", GetLowSphere(), new Vector3(0f, 0.44f, -0.02f), Vector3.zero, new Vector3(0.86f, 0.50f, 1.06f), scaleMat);
            AddPart(p, "HydraBelly", GetBox(), new Vector3(0f, 0.28f, 0.02f), Vector3.zero, new Vector3(0.64f, 0.22f, 0.84f), bellyMat);
            AddPart(p, "HydraTail1", GetCyl6(), new Vector3(0f, 0.34f, -0.66f), new Vector3(78f, 0f, 0f), new Vector3(0.28f, 0.46f, 0.28f), scaleMat);
            AddPart(p, "HydraTail2", GetCone6(), new Vector3(0f, 0.28f, -0.92f), new Vector3(-92f, 0f, 0f), new Vector3(0.22f, 0.46f, 0.22f), scaleMat);

            // Dorsal spikes along back
            for (int i = 0; i < 4; i++)
            {
                float sz = Mathf.Lerp(-0.42f, 0.22f, i / 3f);
                AddPart(p, "HydraSpine_" + i, GetCone6(), new Vector3(0f, 0.68f, sz), new Vector3(-24f, 0f, 0f), new Vector3(0.11f, 0.22f, 0.11f), spineMat);
            }

            // Center serpentine neck & canonical DragonSkull head for clean RuntimePortraitStudio framing
            AddHydraNeckAndHead(p, isPrimaryCenter: true, tag: "Center", baseOffset: new Vector3(0f, 0.56f, 0.36f), yawDeg: 0f, neckH: 0.72f, reachZ: 0.36f, headScale: 1.0f, scaleMat: scaleMat, jawMat: bellyMat, crestMat: spineMat, eyeMat: eyeMat);

            if (rank == 0) // Base Hydra: 3 fanned heads total
            {
                AddHydraNeckAndHead(p, false, "L1", new Vector3(-0.24f, 0.54f, 0.30f), -34f, 0.62f, 0.36f, 0.90f, scaleMat, bellyMat, spineMat, eyeMat);
                AddHydraNeckAndHead(p, false, "R1", new Vector3(0.24f, 0.54f, 0.30f), 34f, 0.62f, 0.36f, 0.90f, scaleMat, bellyMat, spineMat, eyeMat);
                return 1.44f;
            }

            // Deep Hydra (B) & Foul Hydra (C): 6 fanned serpentine necks/heads total
            AddHydraNeckAndHead(p, false, "L1", new Vector3(-0.18f, 0.56f, 0.34f), -22f, 0.68f, 0.34f, 0.86f, scaleMat, bellyMat, spineMat, eyeMat);
            AddHydraNeckAndHead(p, false, "R1", new Vector3(0.18f, 0.56f, 0.34f), 22f, 0.68f, 0.34f, 0.86f, scaleMat, bellyMat, spineMat, eyeMat);
            AddHydraNeckAndHead(p, false, "L2", new Vector3(-0.34f, 0.50f, 0.24f), -48f, 0.56f, 0.34f, 0.82f, scaleMat, bellyMat, spineMat, eyeMat);
            AddHydraNeckAndHead(p, false, "R2", new Vector3(0.34f, 0.50f, 0.24f), 48f, 0.56f, 0.34f, 0.82f, scaleMat, bellyMat, spineMat, eyeMat);
            AddHydraNeckAndHead(p, false, "TopBack", new Vector3(0f, 0.62f, 0.20f), 0f, 0.88f, 0.24f, 0.84f, scaleMat, bellyMat, spineMat, eyeMat);

            return 1.62f;
        }

        private static void AddHydraNeckAndHead(
            Transform p,
            bool isPrimaryCenter,
            string tag,
            Vector3 baseOffset,
            float yawDeg,
            float neckH,
            float reachZ,
            float headScale,
            Material scaleMat,
            Material jawMat,
            Material crestMat,
            Material eyeMat)
        {
            Quaternion yawRot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 seg1End = baseOffset + yawRot * new Vector3(0f, neckH * 0.54f, reachZ * 0.42f);
            Vector3 seg1Mid = (baseOffset + seg1End) * 0.5f;
            AddPart(p, isPrimaryCenter ? "Neck1" : "HydraNeck1_" + tag, GetCyl6(), seg1Mid, new Vector3(24f, yawDeg, 0f), new Vector3(0.15f * headScale, neckH * 0.58f, 0.15f * headScale), scaleMat);

            Vector3 headPos = baseOffset + yawRot * new Vector3(0f, neckH, reachZ);
            Vector3 seg2Mid = (seg1End + headPos) * 0.5f;
            AddPart(p, isPrimaryCenter ? "Neck2" : "HydraNeck2_" + tag, GetCyl6(), seg2Mid, new Vector3(38f, yawDeg, 0f), new Vector3(0.13f * headScale, neckH * 0.54f, 0.13f * headScale), scaleMat);

            Vector3 skullEuler = new Vector3(14f, yawDeg, 0f);
            AddPart(p, isPrimaryCenter ? "DragonSkull" : "HydraSkull_" + tag, GetBox(), headPos + yawRot * new Vector3(0f, 0.02f, 0.10f * headScale), skullEuler, new Vector3(0.22f * headScale, 0.17f * headScale, 0.34f * headScale), scaleMat);
            AddPart(p, isPrimaryCenter ? "DragonJaw" : "HydraJaw_" + tag, GetBox(), headPos + yawRot * new Vector3(0f, -0.07f * headScale, 0.12f * headScale), new Vector3(34f, yawDeg, 0f), new Vector3(0.17f * headScale, 0.08f * headScale, 0.28f * headScale), jawMat);
            AddPart(p, isPrimaryCenter ? "DragonHornL" : "HydraFrillL_" + tag, GetCone6(), headPos + yawRot * new Vector3(-0.10f * headScale, 0.08f * headScale, -0.02f), new Vector3(-42f, yawDeg, 26f), new Vector3(0.06f * headScale, 0.20f * headScale, 0.06f * headScale), crestMat);
            AddPart(p, isPrimaryCenter ? "DragonHornR" : "HydraFrillR_" + tag, GetCone6(), headPos + yawRot * new Vector3(0.10f * headScale, 0.08f * headScale, -0.02f), new Vector3(-42f, yawDeg, -26f), new Vector3(0.06f * headScale, 0.20f * headScale, 0.06f * headScale), crestMat);
            AddPart(p, isPrimaryCenter ? "EyeL" : "HydraEyeL_" + tag, GetOcta(), headPos + yawRot * new Vector3(-0.07f * headScale, 0.05f * headScale, 0.18f * headScale), Vector3.zero, new Vector3(0.05f * headScale, 0.045f * headScale, 0.045f * headScale), eyeMat);
            AddPart(p, isPrimaryCenter ? "EyeR" : "HydraEyeR_" + tag, GetOcta(), headPos + yawRot * new Vector3(0.07f * headScale, 0.05f * headScale, 0.18f * headScale), Vector3.zero, new Vector3(0.05f * headScale, 0.045f * headScale, 0.045f * headScale), eyeMat);
        }

        // ---------------------------------------------------------------------
        // TIER 6: Shadow Witch (0) / Shadow Matriarch (1) / Shadow Mistress (2) -- 1x1
        // ---------------------------------------------------------------------
        private static float BuildDungeonTier6ShadowWitch(Transform p, int rank)
        {
            GetDungeonPalette(rank, out Material clothMat, out Material armorMat, out Material accentMat, out Material glowMat);
            Material robeMat = (rank == 0) ? MatDngIndigoCloth : (rank == 1 ? MatDngObsidian : MatDngCrimson);
            Material collarMat = (rank == 0) ? MatDngSlateArmor : (rank == 1 ? MatDngObsidian : MatDngHeavySteel);
            Material trimMat = (rank == 0) ? MatDngSlateCloth : (rank == 1 ? MatDngDarkGold : MatDngCrimson);

            // Sleek dark-elf sorceress robes grounded at Y = 0
            AddPart(p, "RobeSkirt", GetFrustum6(), new Vector3(0f, 0.0f, 0f), Vector3.zero, new Vector3(0.46f, 0.64f, 0.40f), robeMat);
            AddPart(p, "RobePanel", GetBox(), new Vector3(0f, 0.42f, 0.15f), Vector3.zero, new Vector3(0.14f, 0.56f, 0.05f), trimMat);
            AddPart(p, "Torso", GetBox(), new Vector3(0f, 0.78f, 0f), new Vector3(-4f, 0f, 0f), new Vector3(0.26f, 0.38f, 0.19f), armorMat);
            AddPart(p, "ArmL", GetCyl6(), new Vector3(-0.20f, 0.78f, 0.08f), new Vector3(36f, 0f, 18f), new Vector3(0.075f, 0.34f, 0.075f), MatDngPaleSkin);
            AddPart(p, "ArmR", GetCyl6(), new Vector3(0.20f, 0.78f, 0.10f), new Vector3(44f, 0f, -18f), new Vector3(0.075f, 0.34f, 0.075f), MatDngPaleSkin);

            // Tall ornate fan-like dark-elf collar behind head
            AddPart(p, "HighCollarC", GetWedge(), new Vector3(0f, 1.12f, -0.13f), new Vector3(-16f, 0f, 0f), new Vector3(0.48f, 0.42f, 0.08f), collarMat);
            AddPart(p, "HighCollarL", GetCone6(), new Vector3(-0.19f, 1.12f, -0.13f), new Vector3(-14f, 0f, 22f), new Vector3(0.09f, 0.32f, 0.07f), trimMat);
            AddPart(p, "HighCollarR", GetCone6(), new Vector3(0.19f, 1.12f, -0.13f), new Vector3(-14f, 0f, -22f), new Vector3(0.09f, 0.32f, 0.07f), trimMat);

            // Head, pointed ears, dark crown & glowing eyes
            Vector3 headPos = new Vector3(0f, 1.10f, 0.02f);
            AddPart(p, "Head", GetLowSphere(), headPos, Vector3.zero, new Vector3(0.19f, 0.22f, 0.20f), MatDngPaleSkin);
            AddPart(p, "HairCrown", GetLowSphere(), headPos + new Vector3(0f, 0.06f, -0.02f), Vector3.zero, new Vector3(0.21f, 0.18f, 0.21f), MatDngObsidian);
            AddPart(p, "EarL", GetCone6(), headPos + new Vector3(-0.10f, 0.01f, -0.01f), new Vector3(-4f, 0f, 78f), new Vector3(0.042f, 0.15f, 0.042f), MatDngPaleSkin);
            AddPart(p, "EarR", GetCone6(), headPos + new Vector3(0.10f, 0.01f, -0.01f), new Vector3(-4f, 0f, -78f), new Vector3(0.042f, 0.15f, 0.042f), MatDngPaleSkin);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.045f, 0.02f, 0.095f), Vector3.zero, new Vector3(0.036f, 0.030f, 0.030f), glowMat);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.045f, 0.02f, 0.095f), Vector3.zero, new Vector3(0.036f, 0.030f, 0.030f), glowMat);

            // Arcane focus orb in left hand
            AddPart(p, "ArcaneOrb", GetOcta(), new Vector3(-0.28f, 0.78f, 0.26f), Vector3.zero, new Vector3(0.14f, 0.16f, 0.14f), glowMat);

            // Coiled glowing whip held in right hand (curved segmented lash arc)
            AddPart(p, "WhipHandle", GetCyl6(), new Vector3(0.28f, 0.72f, 0.22f), new Vector3(48f, 0f, -14f), new Vector3(0.045f, 0.22f, 0.045f), collarMat);
            AddPart(p, "WhipArc1", GetCyl6(), new Vector3(0.36f, 0.88f, 0.34f), new Vector3(24f, 0f, -34f), new Vector3(0.036f, 0.36f, 0.036f), glowMat);
            AddPart(p, "WhipArc2", GetCyl6(), new Vector3(0.46f, 1.08f, 0.28f), new Vector3(-28f, 0f, -12f), new Vector3(0.032f, 0.34f, 0.032f), glowMat);
            AddPart(p, "WhipTip", GetScytheBlade(), new Vector3(0.44f, 1.24f, 0.16f), new Vector3(-24f, 24f, -32f), new Vector3(0.56f, 0.52f, 0.56f), glowMat);

            if (rank == 1) // Shadow Matriarch: tall gilded crown & royal violet shoulders
            {
                AddPart(p, "MatriarchCrown", GetCone6(), headPos + new Vector3(0f, 0.12f, 0.03f), new Vector3(12f, 0f, 0f), new Vector3(0.10f, 0.20f, 0.08f), MatDngDarkGold);
                AddPart(p, "MatriarchPauldronL", GetWedge(), new Vector3(-0.20f, 0.94f, 0f), new Vector3(0f, 0f, 24f), new Vector3(0.12f, 0.10f, 0.18f), MatDngRoyalViolet);
                AddPart(p, "MatriarchPauldronR", GetWedge(), new Vector3(0.20f, 0.94f, 0f), new Vector3(0f, 0f, -24f), new Vector3(0.12f, 0.10f, 0.18f), MatDngRoyalViolet);
            }
            else if (rank == 2) // Shadow Mistress: heavy steel-and-crimson armored collar, steel pauldrons & glowing visor
            {
                AddPart(p, "MistressVisor", GetBox(), headPos + new Vector3(0f, 0.03f, 0.07f), Vector3.zero, new Vector3(0.20f, 0.065f, 0.09f), MatDngHeavySteel);
                AddPart(p, "PauldronL", GetWedge(), new Vector3(-0.22f, 0.95f, 0f), new Vector3(0f, 0f, 28f), new Vector3(0.18f, 0.14f, 0.22f), MatDngHeavySteel);
                AddPart(p, "PauldronR", GetWedge(), new Vector3(0.22f, 0.95f, 0f), new Vector3(0f, 0f, -28f), new Vector3(0.18f, 0.14f, 0.22f), MatDngHeavySteel);
                AddPart(p, "MistressCape", GetWedge(), new Vector3(0f, 0.56f, -0.22f), new Vector3(-14f, 0f, 0f), new Vector3(0.46f, 0.78f, 0.10f), MatDngCrimson);
            }

            return 1.50f;
        }

        // ---------------------------------------------------------------------
        // TIER 7: Shadow Dragon (0) / Black Dragon (1) / Red Dragon (2) -- 2x2 Large, Flying
        // ---------------------------------------------------------------------
        private static float BuildDungeonTier7Dragon(Transform p, int rank)
        {
            Material bodyMat = (rank == 0) ? MatDngScaleBlueGrey : (rank == 1 ? MatDngBlackScale : MatDngCrimsonScale);
            Material bellyMat = (rank == 0) ? MatDngSlateCloth : (rank == 1 ? MatDngObsidian : MatDngHeavySteel);
            Material wingMat = (rank == 0) ? MatDngIndigoCloth : (rank == 1 ? MatDngObsidian : MatDngCrimson);
            Material hornMat = (rank == 0) ? MatDngMatteIron : (rank == 1 ? MatDngDarkGold : MatDngCrimson);
            Material eyeMat = (rank == 0) ? MatDngPaleVioletGlow : (rank == 1 ? MatDngVioletGlow : MatDngCrimsonGlow);
            Material crestMat = (rank == 0) ? MatDngSlateArmor : (rank == 1 ? MatDngDarkGold : MatDngHeavySteel);

            float hoverY = 0.14f;
            AddDragonChassis(p, 1.04f, hoverY, bodyMat, bellyMat, wingMat, hornMat, eyeMat, crestMat, includeWings: true);

            if (rank == 1) // Black Dragon: dark-gold crown spikes & violet throat glow
            {
                AddPart(p, "BlackDragonGlow", GetOcta(), new Vector3(0f, 1.18f + hoverY, 0.36f), Vector3.zero, new Vector3(0.16f, 0.22f, 0.14f), MatDngVioletGlow);
                AddPart(p, "BlackTailBlade", GetWedge(), new Vector3(0f, 0.52f + hoverY, -0.96f), new Vector3(-92f, 0f, 0f), new Vector3(0.14f, 0.26f, 0.18f), MatDngDarkGold);
            }
            else if (rank == 2) // Red Dragon: bold crimson cheek frills + heavy dark-steel dorsal/shoulder armor plates
            {
                AddPart(p, "RedFrillL", GetWedge(), new Vector3(-0.22f, 1.48f + hoverY, 0.44f), new Vector3(-22f, -18f, 44f), new Vector3(0.09f, 0.30f, 0.22f), MatDngCrimson);
                AddPart(p, "RedFrillR", GetWedge(), new Vector3(0.22f, 1.48f + hoverY, 0.44f), new Vector3(-22f, 18f, -44f), new Vector3(0.09f, 0.30f, 0.22f), MatDngCrimson);
                AddPart(p, "SteelBackPlate1", GetBox(), new Vector3(0f, 1.06f + hoverY, 0.08f), new Vector3(22f, 0f, 0f), new Vector3(0.56f, 0.14f, 0.46f), MatDngHeavySteel);
                AddPart(p, "SteelShoulderL", GetWedge(), new Vector3(-0.34f, 1.00f + hoverY, 0.20f), new Vector3(12f, 0f, 28f), new Vector3(0.22f, 0.18f, 0.30f), MatDngHeavySteel);
                AddPart(p, "SteelShoulderR", GetWedge(), new Vector3(0.34f, 1.00f + hoverY, 0.20f), new Vector3(12f, 0f, -28f), new Vector3(0.22f, 0.18f, 0.30f), MatDngHeavySteel);
            }

            return 2.04f;
        }
    }
}
