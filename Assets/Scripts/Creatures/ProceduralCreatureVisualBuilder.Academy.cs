using UnityEngine;

namespace HommClone.Creatures
{
    public static partial class ProceduralCreatureVisualBuilder
    {
        // =========================================================================
        // ACADEMY PALETTE (Base = Warm Desert Beige + Sky/Royal Blue + Gold,
        //                  B = Deep Cobalt Blue + Warm Beige-Brown + Polished Gold,
        //                  C = Yellowish-Brown/Burnished Brass + Midnight Blue + Cyan/Fiery Runes)
        // =========================================================================
        private static Material MatAcadSandBeige => GetLit("Acad_SandBeige", new Color(0.84f, 0.75f, 0.56f), 0.16f, 0.04f);
        private static Material MatAcadSkyBlue => GetLit("Acad_SkyBlue", new Color(0.18f, 0.46f, 0.80f), 0.24f, 0.08f);
        private static Material MatAcadMossStone => GetLit("Acad_MossStone", new Color(0.36f, 0.44f, 0.34f), 0.14f, 0.04f);
        private static Material MatAcadGremlinSkin => GetLit("Acad_GremlinSkin", new Color(0.56f, 0.62f, 0.68f), 0.16f, 0.02f);
        private static Material MatAcadPaleBlueSkin => GetLit("Acad_PaleBlueSkin", new Color(0.68f, 0.78f, 0.88f), 0.24f, 0.06f);
        private static Material MatAcadSmokeBlueGrey => GetLit("Acad_SmokeBlueGrey", new Color(0.34f, 0.44f, 0.56f), 0.22f, 0.04f);
        private static Material MatAcadCrimsonTrim => GetLit("Acad_CrimsonTrim", new Color(0.68f, 0.16f, 0.18f), 0.24f, 0.08f);
        private static Material MatAcadIronMatte => GetLit("Acad_IronMatte", new Color(0.46f, 0.47f, 0.50f), 0.46f, 0.56f);

        private static Material MatAcadCobaltBlue => GetLit("Acad_CobaltBlue", new Color(0.12f, 0.26f, 0.66f), 0.32f, 0.16f);
        private static Material MatAcadBeigeBrown => GetLit("Acad_BeigeBrown", new Color(0.64f, 0.48f, 0.26f), 0.22f, 0.10f);
        private static Material MatAcadObsidian => GetLit("Acad_Obsidian", new Color(0.10f, 0.11f, 0.15f), 0.62f, 0.48f);
        private static Material MatAcadBlueSteel => GetLit("Acad_BlueSteel", new Color(0.36f, 0.48f, 0.66f), 0.68f, 0.76f);
        private static Material MatAcadIceBlueSkin => GetEmissive("Acad_IceBlueSkin", new Color(0.56f, 0.82f, 0.96f), new Color(0.24f, 0.58f, 0.82f) * 0.52f, 0.38f, 0.06f);
        private static Material MatAcadTigerGold => GetLit("Acad_TigerGold", new Color(0.84f, 0.54f, 0.16f), 0.22f, 0.08f);
        private static Material MatAcadMarbleBlueSkin => GetLit("Acad_MarbleBlueSkin", new Color(0.56f, 0.70f, 0.84f), 0.30f, 0.12f);
        private static Material MatAcadElectricBlue => GetEmissive("Acad_ElectricBlue", new Color(0.34f, 0.76f, 1.00f), new Color(0.26f, 0.72f, 1.00f) * 1.55f, 0.65f, 0.12f);

        private static Material MatAcadBrassOchre => GetLit("Acad_BrassOchre", new Color(0.70f, 0.50f, 0.16f), 0.54f, 0.58f);
        private static Material MatAcadYellowBrown => GetLit("Acad_YellowBrown", new Color(0.58f, 0.42f, 0.14f), 0.26f, 0.16f);
        private static Material MatAcadMidnightBlue => GetLit("Acad_MidnightBlue", new Color(0.08f, 0.14f, 0.34f), 0.36f, 0.24f);
        private static Material MatAcadBronzeDark => GetLit("Acad_BronzeDark", new Color(0.26f, 0.20f, 0.14f), 0.44f, 0.48f);
        private static Material MatAcadStormCyanSkin => GetEmissive("Acad_StormCyanSkin", new Color(0.20f, 0.74f, 0.78f), new Color(0.14f, 0.66f, 0.76f) * 0.72f, 0.44f, 0.14f);
        private static Material MatAcadCyanGlow => GetEmissive("Acad_CyanGlow", new Color(0.28f, 0.94f, 0.98f), new Color(0.18f, 0.90f, 0.98f) * 1.50f, 0.62f, 0.10f);
        private static Material MatAcadFieryRune => GetEmissive("Acad_FieryRune", new Color(1.00f, 0.52f, 0.10f), new Color(1.00f, 0.44f, 0.06f) * 1.55f, 0.55f, 0.10f);
        private static Material MatAcadGoldCyanGlow => GetEmissive("Acad_GoldCyanGlow", new Color(0.76f, 0.94f, 0.72f), new Color(0.46f, 0.88f, 0.78f) * 1.25f, 0.58f, 0.12f);

        private static float BuildAcademyCreature(Transform p, int tier, int rank)
        {
            switch (tier)
            {
                case 1: return BuildAcademyTier1Gremlin(p, rank);
                case 2: return BuildAcademyTier2Gargoyle(p, rank);
                case 3: return BuildAcademyTier3Golem(p, rank);
                case 4: return BuildAcademyTier4Mage(p, rank);
                case 5: return BuildAcademyTier5Djinn(p, rank);
                case 6: return BuildAcademyTier6Rakshasa(p, rank);
                default: return BuildAcademyTier7Titan(p, rank);
            }
        }

        private static void GetAcademyPalette(
            int rank,
            out Material clothMat,
            out Material primaryTrimMat,
            out Material metalMat,
            out Material glowMat)
        {
            if (rank == 1)
            {
                clothMat = MatAcadCobaltBlue;
                primaryTrimMat = MatAcadBeigeBrown;
                metalMat = MatGold;
                glowMat = MatAcadElectricBlue;
            }
            else if (rank == 2)
            {
                clothMat = MatAcadMidnightBlue;
                primaryTrimMat = MatAcadYellowBrown;
                metalMat = MatAcadBrassOchre;
                glowMat = MatAcadCyanGlow;
            }
            else
            {
                clothMat = MatAcadSandBeige;
                primaryTrimMat = MatAcadSkyBlue;
                metalMat = MatGold;
                glowMat = MatAcadElectricBlue;
            }
        }

        // ---------------------------------------------------------------------
        // TIER 1: Gremlin (0) / Master Gremlin (1) / Gremlin Saboteur (2)
        // ---------------------------------------------------------------------
        private static float BuildAcademyTier1Gremlin(Transform p, int rank)
        {
            GetAcademyPalette(rank, out Material clothMat, out Material accentMat, out Material metalMat, out Material glowMat);
            Material vestMat = (rank == 0) ? MatAcadSandBeige : (rank == 1 ? MatAcadBeigeBrown : MatAcadYellowBrown);
            Material hatMat = (rank == 0) ? MatAcadSkyBlue : (rank == 1 ? MatAcadCobaltBlue : MatAcadMidnightBlue);

            // Short hunched desert tinkerer grounded at Y = 0
            AddPart(p, "LegL", GetCyl6(), new Vector3(-0.085f, 0.14f, 0f), Vector3.zero, new Vector3(0.085f, 0.28f, 0.085f), hatMat);
            AddPart(p, "LegR", GetCyl6(), new Vector3(0.085f, 0.14f, 0f), Vector3.zero, new Vector3(0.085f, 0.28f, 0.085f), hatMat);
            AddPart(p, "Tunic", GetFrustum6(), new Vector3(0f, 0.22f, 0f), Vector3.zero, new Vector3(0.32f, 0.22f, 0.26f), vestMat);
            AddPart(p, "Torso", GetBox(), new Vector3(0f, 0.48f, 0.02f), new Vector3(16f, 0f, 0f), new Vector3(0.28f, 0.30f, 0.22f), vestMat);
            AddPart(p, "Sash", GetBox(), new Vector3(0f, 0.36f, 0.03f), Vector3.zero, new Vector3(0.30f, 0.07f, 0.24f), hatMat);

            // Arms cradling long shooting tube
            AddPart(p, "ArmL", GetCyl6(), new Vector3(-0.19f, 0.48f, 0.12f), new Vector3(54f, 0f, 16f), new Vector3(0.072f, 0.28f, 0.072f), vestMat);
            AddPart(p, "ArmR", GetCyl6(), new Vector3(0.19f, 0.48f, 0.12f), new Vector3(54f, 0f, -16f), new Vector3(0.072f, 0.28f, 0.072f), vestMat);

            // Gremlin Head + oversized pointed tinkerer ears + eyes
            Vector3 headPos = new Vector3(0f, 0.74f, 0.07f);
            AddPart(p, "Head", GetLowSphere(), headPos, Vector3.zero, new Vector3(0.23f, 0.22f, 0.23f), MatAcadGremlinSkin);
            AddPart(p, "EarL", GetCone6(), headPos + new Vector3(-0.15f, 0.01f, -0.02f), new Vector3(-8f, 0f, 78f), new Vector3(0.065f, 0.22f, 0.055f), MatAcadGremlinSkin);
            AddPart(p, "EarR", GetCone6(), headPos + new Vector3(0.15f, 0.01f, -0.02f), new Vector3(-8f, 0f, -78f), new Vector3(0.065f, 0.22f, 0.055f), MatAcadGremlinSkin);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.052f, 0.02f, 0.105f), Vector3.zero, new Vector3(0.040f, 0.034f, 0.034f), glowMat);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.052f, 0.02f, 0.105f), Vector3.zero, new Vector3(0.040f, 0.034f, 0.034f), glowMat);

            // Long brass/iron shooting tube angled forward (+Z)
            Material tubeMat = (rank == 0) ? MatBronze : (rank == 1 ? MatGold : MatAcadBrassOchre);
            AddPart(p, "TubeStock", GetBox(), new Vector3(0.12f, 0.48f, 0.12f), new Vector3(4f, 0f, 0f), new Vector3(0.07f, 0.08f, 0.24f), MatWood);
            AddPart(p, "TubeBarrel", GetCyl6(), new Vector3(0.10f, 0.50f, 0.42f), new Vector3(86f, 0f, 0f), new Vector3(0.075f, 0.62f, 0.075f), tubeMat);
            AddPart(p, "TubeMuzzle", GetFrustum6(), new Vector3(0.10f, 0.52f, 0.68f), new Vector3(-94f, 0f, 0f), new Vector3(rank == 2 ? 0.16f : 0.12f, 0.12f, rank == 2 ? 0.16f : 0.12f), metalMat);

            if (rank == 0) // Gremlin: desert cap
            {
                AddPart(p, "Cap", GetFrustum6(), headPos + new Vector3(0f, 0.06f, -0.01f), new Vector3(-8f, 0f, 0f), new Vector3(0.24f, 0.14f, 0.24f), hatMat);
                return 0.96f;
            }
            if (rank == 1) // Master Gremlin: cobalt cap, brass goggles & repair wrench backpack
            {
                AddPart(p, "Cap", GetFrustum6(), headPos + new Vector3(0f, 0.07f, -0.01f), new Vector3(-8f, 0f, 0f), new Vector3(0.25f, 0.15f, 0.25f), hatMat);
                AddPart(p, "GoggleL", GetRing(), headPos + new Vector3(-0.055f, 0.05f, 0.11f), new Vector3(90f, 0f, 0f), new Vector3(0.085f, 0.085f, 0.085f), MatGold);
                AddPart(p, "GoggleR", GetRing(), headPos + new Vector3(0.055f, 0.05f, 0.11f), new Vector3(90f, 0f, 0f), new Vector3(0.085f, 0.085f, 0.085f), MatGold);
                AddPart(p, "ToolPack", GetBox(), new Vector3(0f, 0.50f, -0.15f), Vector3.zero, new Vector3(0.22f, 0.24f, 0.14f), MatAcadBeigeBrown);
                AddPart(p, "WrenchShaft", GetBox(), new Vector3(-0.09f, 0.64f, -0.17f), new Vector3(0f, 0f, 22f), new Vector3(0.05f, 0.28f, 0.04f), MatSilver);
                AddPart(p, "WrenchHead", GetRing(), new Vector3(-0.14f, 0.76f, -0.17f), new Vector3(90f, 0f, 22f), new Vector3(0.11f, 0.11f, 0.11f), MatSilver);
                return 1.02f;
            }

            // Gremlin Saboteur (Rank 2): deep-blue hood, leather goggles & powder-keg pack with lit fuse
            AddPart(p, "SaboteurHood", GetFrustum6(), headPos + new Vector3(0f, -0.02f, -0.02f), new Vector3(6f, 0f, 0f), new Vector3(0.29f, 0.26f, 0.29f), MatAcadMidnightBlue);
            AddPart(p, "GoggleL", GetRing(), headPos + new Vector3(-0.055f, 0.03f, 0.115f), new Vector3(90f, 0f, 0f), new Vector3(0.09f, 0.09f, 0.09f), MatAcadBrassOchre);
            AddPart(p, "GoggleR", GetRing(), headPos + new Vector3(0.055f, 0.03f, 0.115f), new Vector3(90f, 0f, 0f), new Vector3(0.09f, 0.09f, 0.09f), MatAcadBrassOchre);
            AddPart(p, "PowderKeg", GetCyl8(), new Vector3(0f, 0.52f, -0.18f), new Vector3(0f, 0f, 90f), new Vector3(0.20f, 0.26f, 0.20f), MatAcadYellowBrown);
            AddPart(p, "FuseSpark", GetOcta(), new Vector3(0.14f, 0.64f, -0.18f), Vector3.zero, new Vector3(0.09f, 0.09f, 0.09f), MatAcadFieryRune);
            return 1.02f;
        }

        // ---------------------------------------------------------------------
        // TIER 2: Stone Gargoyle (0) / Obsidian Gargoyle (1) / Elemental Gargoyle (2) -- Flying
        // ---------------------------------------------------------------------
        private static float BuildAcademyTier2Gargoyle(Transform p, int rank)
        {
            Material stoneMat = (rank == 0) ? MatAcadMossStone : (rank == 1 ? MatAcadObsidian : MatAcadBronzeDark);
            Material trimMat = (rank == 0) ? MatAcadSandBeige : (rank == 1 ? MatAcadBlueSteel : MatAcadBrassOchre);
            Material wingMat = (rank == 0) ? MatAcadMossStone : (rank == 1 ? MatAcadObsidian : MatAcadYellowBrown);
            Material eyeMat = (rank == 0) ? MatAcadElectricBlue : (rank == 1 ? MatAcadCyanGlow : MatAcadFieryRune);

            // Carved hovering/grounded stone tablet plinth (grounded cleanly at Y = 0)
            AddPart(p, "StonePlinth", GetBox(), new Vector3(0f, 0.09f, 0f), Vector3.zero, new Vector3(0.60f, 0.18f, 0.52f), trimMat);
            AddPart(p, "PlinthCore", GetBox(), new Vector3(0f, 0.11f, 0f), Vector3.zero, new Vector3(0.50f, 0.19f, 0.42f), stoneMat);

            // Compact crouched horned stone gargoyle perched on plinth
            float perchY = 0.18f;
            AddPart(p, "LegL", GetCyl6(), new Vector3(-0.15f, perchY + 0.15f, -0.02f), new Vector3(-24f, 0f, 12f), new Vector3(0.11f, 0.30f, 0.12f), stoneMat);
            AddPart(p, "LegR", GetCyl6(), new Vector3(0.15f, perchY + 0.15f, -0.02f), new Vector3(-24f, 0f, -12f), new Vector3(0.11f, 0.30f, 0.12f), stoneMat);
            AddPart(p, "Torso", GetBox(), new Vector3(0f, perchY + 0.42f, 0.04f), new Vector3(24f, 0f, 0f), new Vector3(0.36f, 0.34f, 0.28f), stoneMat);
            AddPart(p, "ArmL", GetCyl6(), new Vector3(-0.24f, perchY + 0.34f, 0.16f), new Vector3(44f, 0f, 14f), new Vector3(0.10f, 0.34f, 0.10f), stoneMat);
            AddPart(p, "ArmR", GetCyl6(), new Vector3(0.24f, perchY + 0.34f, 0.16f), new Vector3(44f, 0f, -14f), new Vector3(0.10f, 0.34f, 0.10f), stoneMat);
            AddPart(p, "ClawL", GetCone6(), new Vector3(-0.24f, perchY + 0.14f, 0.24f), new Vector3(72f, 0f, 0f), new Vector3(0.08f, 0.14f, 0.08f), trimMat);
            AddPart(p, "ClawR", GetCone6(), new Vector3(0.24f, perchY + 0.14f, 0.24f), new Vector3(72f, 0f, 0f), new Vector3(0.08f, 0.14f, 0.08f), trimMat);

            // Horned stone gargoyle head + glowing eyes
            Vector3 headPos = new Vector3(0f, perchY + 0.68f, 0.14f);
            AddPart(p, "Head", GetBox(), headPos, new Vector3(12f, 0f, 0f), new Vector3(0.24f, 0.23f, 0.26f), stoneMat);
            AddHornPair(p, "GargHorn", headPos, 0.09f, 0.09f, -0.02f, 0.26f, 0.055f, -32f, 26f, trimMat);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.06f, 0.03f, 0.13f), Vector3.zero, new Vector3(0.048f, 0.040f, 0.040f), eyeMat);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.06f, 0.03f, 0.13f), Vector3.zero, new Vector3(0.048f, 0.040f, 0.040f), eyeMat);

            // Carved bat wings
            AddPart(p, "WingL", GetBatWingLeft(), new Vector3(-0.14f, perchY + 0.52f, -0.06f), new Vector3(12f, 18f, -10f), new Vector3(0.62f, 0.66f, 0.54f), wingMat);
            AddPart(p, "WingR", GetBatWingRight(), new Vector3(0.14f, perchY + 0.52f, -0.06f), new Vector3(12f, -18f, 10f), new Vector3(0.62f, 0.66f, 0.54f), wingMat);

            if (rank == 1) // Obsidian Gargoyle: cool silver-blue dorsal crest & wing spars
            {
                AddPart(p, "WingSparL", GetCyl6(), new Vector3(-0.34f, perchY + 0.74f, -0.10f), new Vector3(8f, 16f, 52f), new Vector3(0.055f, 0.52f, 0.055f), MatSilver);
                AddPart(p, "WingSparR", GetCyl6(), new Vector3(0.34f, perchY + 0.74f, -0.10f), new Vector3(8f, -16f, -52f), new Vector3(0.055f, 0.52f, 0.055f), MatSilver);
            }
            else if (rank == 2) // Elemental Gargoyle: glowing fiery-orange rune cracks across chest & tablet
            {
                AddPart(p, "ChestRune", GetOcta(), new Vector3(0f, perchY + 0.44f, 0.19f), Vector3.zero, new Vector3(0.16f, 0.20f, 0.08f), MatAcadFieryRune);
                AddPart(p, "PlinthRuneF", GetBox(), new Vector3(0f, 0.10f, 0.265f), Vector3.zero, new Vector3(0.36f, 0.06f, 0.03f), MatAcadFieryRune);
                AddPart(p, "WingRuneL", GetOcta(), new Vector3(-0.38f, perchY + 0.62f, -0.10f), Vector3.zero, new Vector3(0.10f, 0.14f, 0.08f), MatAcadFieryRune);
                AddPart(p, "WingRuneR", GetOcta(), new Vector3(0.38f, perchY + 0.62f, -0.10f), Vector3.zero, new Vector3(0.10f, 0.14f, 0.08f), MatAcadFieryRune);
            }

            return 1.24f;
        }

        // ---------------------------------------------------------------------
        // TIER 3: Iron Golem (0) / Steel Golem (1) / Magnetic Golem (2) -- 1x1 Automaton
        // ---------------------------------------------------------------------
        private static float BuildAcademyTier3Golem(Transform p, int rank)
        {
            Material bodyMat = (rank == 0) ? MatAcadIronMatte : (rank == 1 ? MatAcadBlueSteel : MatAcadBrassOchre);
            Material jointMat = (rank == 0) ? MatAcadSandBeige : (rank == 1 ? MatGold : MatAcadMidnightBlue);
            Material accentMat = (rank == 0) ? MatAcadSkyBlue : (rank == 1 ? MatAcadCobaltBlue : MatAcadMidnightBlue);
            Material glowMat = (rank == 0) ? MatAcadElectricBlue : (rank == 1 ? MatAcadElectricBlue : MatAcadCyanGlow);

            // Sleek, human-proportioned metallic automaton legs grounded at Y = 0
            AddPart(p, "FootL", GetWedge(), new Vector3(-0.14f, 0.055f, 0.04f), new Vector3(0f, 180f, 0f), new Vector3(0.14f, 0.11f, 0.22f), jointMat);
            AddPart(p, "FootR", GetWedge(), new Vector3(0.14f, 0.055f, 0.04f), new Vector3(0f, 180f, 0f), new Vector3(0.14f, 0.11f, 0.22f), jointMat);
            AddPart(p, "CalfL", GetCyl8(), new Vector3(-0.14f, 0.24f, 0f), new Vector3(-4f, 0f, 0f), new Vector3(0.125f, 0.30f, 0.135f), bodyMat);
            AddPart(p, "CalfR", GetCyl8(), new Vector3(0.14f, 0.24f, 0f), new Vector3(-4f, 0f, 0f), new Vector3(0.125f, 0.30f, 0.135f), bodyMat);
            AddPart(p, "KneeL", GetLowSphere(), new Vector3(-0.14f, 0.40f, 0.02f), Vector3.zero, new Vector3(0.135f, 0.12f, 0.14f), jointMat);
            AddPart(p, "KneeR", GetLowSphere(), new Vector3(0.14f, 0.40f, 0.02f), Vector3.zero, new Vector3(0.135f, 0.12f, 0.14f), jointMat);
            AddPart(p, "ThighL", GetCyl8(), new Vector3(-0.135f, 0.54f, 0f), new Vector3(4f, 0f, -2f), new Vector3(0.145f, 0.28f, 0.155f), bodyMat);
            AddPart(p, "ThighR", GetCyl8(), new Vector3(0.135f, 0.54f, 0f), new Vector3(4f, 0f, 2f), new Vector3(0.145f, 0.28f, 0.155f), bodyMat);

            // Tapered athletic pelvis, waist & V-tapered metallic torso
            AddPart(p, "Pelvis", GetCyl8(), new Vector3(0f, 0.67f, 0f), Vector3.zero, new Vector3(0.32f, 0.14f, 0.24f), jointMat);
            AddPart(p, "WaistTabard", GetWedge(), new Vector3(0f, 0.54f, 0.13f), new Vector3(180f, 0f, 0f), new Vector3(0.18f, 0.26f, 0.05f), accentMat);
            AddPart(p, "Abdomen", GetCyl8(), new Vector3(0f, 0.79f, 0f), Vector3.zero, new Vector3(0.30f, 0.20f, 0.23f), bodyMat);
            AddPart(p, "Torso", GetFrustum6(), new Vector3(0f, 1.12f, 0.01f), new Vector3(180f, 0f, 0f), new Vector3(0.48f, 0.36f, 0.32f), bodyMat);
            AddPart(p, "ChestSculpt", GetLowSphere(), new Vector3(0f, 0.99f, 0.06f), Vector3.zero, new Vector3(0.42f, 0.26f, 0.24f), bodyMat);
            AddPart(p, "CollarRim", GetRing(), new Vector3(0f, 1.13f, 0.01f), Vector3.zero, new Vector3(0.28f, 0.28f, 0.28f), jointMat);

            // Rounded sculpted deltoids, upper arms, forearms & clenched fists
            AddPart(p, "PauldronL", GetLowSphere(), new Vector3(-0.30f, 1.07f, 0.01f), Vector3.zero, new Vector3(0.20f, 0.19f, 0.22f), bodyMat);
            AddPart(p, "PauldronR", GetLowSphere(), new Vector3(0.30f, 1.07f, 0.01f), Vector3.zero, new Vector3(0.20f, 0.19f, 0.22f), bodyMat);
            AddPart(p, "UpperArmL", GetCyl8(), new Vector3(-0.32f, 0.91f, 0.02f), new Vector3(8f, 0f, 10f), new Vector3(0.12f, 0.24f, 0.125f), bodyMat);
            AddPart(p, "UpperArmR", GetCyl8(), new Vector3(0.32f, 0.91f, 0.02f), new Vector3(8f, 0f, -10f), new Vector3(0.12f, 0.24f, 0.125f), bodyMat);
            AddPart(p, "ElbowL", GetLowSphere(), new Vector3(-0.34f, 0.79f, 0.04f), Vector3.zero, new Vector3(0.115f, 0.11f, 0.115f), jointMat);
            AddPart(p, "ElbowR", GetLowSphere(), new Vector3(0.34f, 0.79f, 0.04f), Vector3.zero, new Vector3(0.115f, 0.11f, 0.115f), jointMat);
            AddPart(p, "ForearmL", GetCyl8(), new Vector3(-0.35f, 0.67f, 0.10f), new Vector3(26f, 0f, 4f), new Vector3(0.115f, 0.24f, 0.12f), bodyMat);
            AddPart(p, "ForearmR", GetCyl8(), new Vector3(0.35f, 0.67f, 0.10f), new Vector3(26f, 0f, -4f), new Vector3(0.115f, 0.24f, 0.12f), bodyMat);
            AddPart(p, "FistL", GetLowSphere(), new Vector3(-0.36f, 0.56f, 0.16f), Vector3.zero, new Vector3(0.135f, 0.13f, 0.145f), jointMat);
            AddPart(p, "FistR", GetLowSphere(), new Vector3(0.36f, 0.56f, 0.16f), Vector3.zero, new Vector3(0.135f, 0.13f, 0.145f), jointMat);

            // Proportional humanoid sculpted metal Head + brow visor + glowing eyes
            Vector3 headPos = new Vector3(0f, 1.27f, 0.02f);
            AddPart(p, "Head", GetLowSphere(), headPos, Vector3.zero, new Vector3(0.21f, 0.25f, 0.22f), bodyMat);
            AddPart(p, "JawPlate", GetWedge(), headPos + new Vector3(0f, -0.07f, 0.05f), new Vector3(180f, 0f, 0f), new Vector3(0.14f, 0.10f, 0.14f), jointMat);
            AddPart(p, "BrowPlate", GetBox(), headPos + new Vector3(0f, 0.06f, 0.06f), new Vector3(12f, 0f, 0f), new Vector3(0.19f, 0.055f, 0.12f), jointMat);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.048f, 0.015f, 0.105f), Vector3.zero, new Vector3(0.044f, 0.032f, 0.030f), glowMat);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.048f, 0.015f, 0.105f), Vector3.zero, new Vector3(0.044f, 0.032f, 0.030f), glowMat);

            if (rank == 1) // Steel Golem: crested gold helmet fin & polished gold deltoid bands
            {
                AddPart(p, "SteelCrest", GetWedge(), headPos + new Vector3(0f, 0.16f, -0.01f), new Vector3(-8f, 0f, 0f), new Vector3(0.055f, 0.15f, 0.22f), MatGold);
                AddPart(p, "PauldronTrimL", GetRing(), new Vector3(-0.30f, 1.07f, 0.01f), new Vector3(0f, 0f, 24f), new Vector3(0.22f, 0.22f, 0.22f), MatGold);
                AddPart(p, "PauldronTrimR", GetRing(), new Vector3(0.30f, 1.07f, 0.01f), new Vector3(0f, 0f, -24f), new Vector3(0.22f, 0.22f, 0.22f), MatGold);
                return 1.50f;
            }
            if (rank == 2) // Magnetic Golem: glowing cyan magnetic chest core + floating magnetic shoulder rings/arcs
            {
                AddPart(p, "MagCore", GetOcta(), new Vector3(0f, 0.99f, 0.18f), Vector3.zero, new Vector3(0.17f, 0.21f, 0.10f), MatAcadCyanGlow);
                AddPart(p, "MagCoreRing", GetRing(), new Vector3(0f, 0.99f, 0.17f), new Vector3(90f, 0f, 0f), new Vector3(0.24f, 0.24f, 0.24f), MatAcadMidnightBlue);
                AddPart(p, "MagArcL", GetRing(), new Vector3(-0.34f, 1.21f, 0.01f), new Vector3(24f, 0f, 32f), new Vector3(0.25f, 0.25f, 0.25f), MatAcadCyanGlow);
                AddPart(p, "MagArcR", GetRing(), new Vector3(0.34f, 1.21f, 0.01f), new Vector3(24f, 0f, -32f), new Vector3(0.25f, 0.25f, 0.25f), MatAcadCyanGlow);
                return 1.52f;
            }

            return 1.44f;
        }

        // ---------------------------------------------------------------------
        // TIER 4: Mage (0) / Archmage (1) / Battle Mage (2)
        // ---------------------------------------------------------------------
        private static float BuildAcademyTier4Mage(Transform p, int rank)
        {
            GetAcademyPalette(rank, out Material robeMat, out Material accentMat, out Material metalMat, out Material glowMat);
            Material beardMat = (rank == 0) ? MatWood : (rank == 1 ? MatHavenWhite : MatAcadObsidian);
            Material scrollGlowMat = (rank == 2) ? MatAcadFieryRune : glowMat;

            // Flowing desert wizard robes grounded at Y = 0
            AddPart(p, "RobeSkirt", GetFrustum6(), new Vector3(0f, 0.0f, 0f), Vector3.zero, new Vector3(0.48f, 0.62f, 0.44f), robeMat);
            AddPart(p, "RobeStole", GetBox(), new Vector3(0f, 0.60f, 0.16f), Vector3.zero, new Vector3(0.14f, 0.68f, 0.04f), accentMat);
            AddPart(p, "Torso", GetBox(), new Vector3(0f, 0.78f, 0f), Vector3.zero, new Vector3(0.32f, 0.36f, 0.24f), robeMat);
            AddPart(p, "Sash", GetBox(), new Vector3(0f, 0.60f, 0f), Vector3.zero, new Vector3(0.35f, 0.08f, 0.27f), metalMat);
            AddPart(p, "ArmL", GetCyl6(), new Vector3(-0.24f, 0.76f, 0.10f), new Vector3(42f, 0f, 16f), new Vector3(0.095f, 0.34f, 0.095f), robeMat);
            AddPart(p, "ArmR", GetCyl6(), new Vector3(0.24f, 0.76f, 0.10f), new Vector3(42f, 0f, -16f), new Vector3(0.095f, 0.34f, 0.095f), robeMat);

            // Wizard head, beard & eyes
            Vector3 headPos = new Vector3(0f, 1.09f, 0.02f);
            AddPart(p, "Head", GetLowSphere(), headPos, Vector3.zero, new Vector3(0.20f, 0.22f, 0.20f), MatSkin);
            AddPart(p, "Beard", GetCone6(), headPos + new Vector3(0f, -0.09f, 0.08f), new Vector3(168f, 0f, 0f), new Vector3(0.14f, rank == 1 ? 0.28f : 0.20f, 0.11f), beardMat);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.045f, 0.02f, 0.098f), Vector3.zero, new Vector3(0.034f, 0.028f, 0.028f), glowMat);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.045f, 0.02f, 0.098f), Vector3.zero, new Vector3(0.034f, 0.028f, 0.028f), glowMat);

            // Arcane wand/staff in right hand
            AddStaffOrOrb(p, "MageStaff", new Vector3(0.31f, 0.80f, 0.22f), new Vector3(16f, 0f, -8f), 1.38f, 0.048f, metalMat, metalMat, glowMat, gnarledTop: false);

            // Unfurled glowing parchment scroll in left hand
            AddPart(p, "ScrollParchment", GetBox(), new Vector3(-0.30f, 0.76f, 0.28f), new Vector3(24f, 16f, 0f), new Vector3(0.18f, 0.26f, 0.025f), MatAcadSandBeige);
            AddPart(p, "ScrollRollerTop", GetCyl6(), new Vector3(-0.30f, 0.88f, 0.23f), new Vector3(0f, 16f, 90f), new Vector3(0.045f, 0.22f, 0.045f), metalMat);
            AddPart(p, "ScrollRollerBot", GetCyl6(), new Vector3(-0.30f, 0.64f, 0.33f), new Vector3(0f, 16f, 90f), new Vector3(0.045f, 0.22f, 0.045f), metalMat);
            AddPart(p, "ScrollGlow", GetBox(), new Vector3(-0.30f, 0.76f, 0.30f), new Vector3(24f, 16f, 0f), new Vector3(0.11f, 0.16f, 0.018f), scrollGlowMat);

            if (rank == 0) // Mage: desert turban with sky-blue wrap & gold gem
            {
                AddPart(p, "Turban", GetLowSphere(), headPos + new Vector3(0f, 0.08f, -0.01f), Vector3.zero, new Vector3(0.28f, 0.20f, 0.28f), MatAcadSkyBlue);
                AddPart(p, "TurbanGem", GetOcta(), headPos + new Vector3(0f, 0.09f, 0.14f), Vector3.zero, new Vector3(0.06f, 0.08f, 0.05f), MatGold);
                return 1.48f;
            }
            if (rank == 1) // Archmage: ornate golden-brown/gold high collar + tall royal cobalt turban
            {
                AddPart(p, "ArchCollar", GetFrustum6(), new Vector3(0f, 0.90f, -0.02f), Vector3.zero, new Vector3(0.54f, 0.20f, 0.42f), MatAcadBeigeBrown);
                AddPart(p, "ArchCollarRim", GetRing(), new Vector3(0f, 1.00f, -0.02f), Vector3.zero, new Vector3(0.42f, 0.42f, 0.42f), MatGold);
                AddPart(p, "Turban", GetLowSphere(), headPos + new Vector3(0f, 0.10f, -0.01f), Vector3.zero, new Vector3(0.32f, 0.24f, 0.30f), MatAcadCobaltBlue);
                AddPart(p, "TurbanCrown", GetCone6(), headPos + new Vector3(0f, 0.18f, 0.04f), new Vector3(12f, 0f, 0f), new Vector3(0.08f, 0.16f, 0.08f), MatGold);
                return 1.56f;
            }

            // Battle Mage (Rank 2): yellowish-brown armored mantle + deep navy battle hood
            AddPart(p, "BattleMantle", GetFrustum6(), new Vector3(0f, 0.86f, 0f), Vector3.zero, new Vector3(0.56f, 0.22f, 0.44f), MatAcadBrassOchre);
            AddPart(p, "PauldronL", GetWedge(), new Vector3(-0.27f, 0.94f, 0f), new Vector3(0f, 0f, 24f), new Vector3(0.16f, 0.14f, 0.22f), MatAcadBrassOchre);
            AddPart(p, "PauldronR", GetWedge(), new Vector3(0.27f, 0.94f, 0f), new Vector3(0f, 0f, -24f), new Vector3(0.16f, 0.14f, 0.22f), MatAcadBrassOchre);
            AddPart(p, "BattleHood", GetFrustum6(), headPos + new Vector3(0f, -0.02f, -0.02f), new Vector3(6f, 0f, 0f), new Vector3(0.31f, 0.30f, 0.31f), MatAcadMidnightBlue);
            AddPart(p, "HoodTrim", GetRing(), headPos + new Vector3(0f, 0.02f, 0.04f), new Vector3(84f, 0f, 0f), new Vector3(0.28f, 0.28f, 0.28f), MatAcadBrassOchre);
            return 1.54f;
        }

        // ---------------------------------------------------------------------
        // TIER 5: Djinn (0) / Djinn Sultan (1) / Djinn Vizier (2) -- 2x2 Large, Flying Genie from Lamp
        // ---------------------------------------------------------------------
        private static float BuildAcademyTier5Djinn(Transform p, int rank)
        {
            Material skinMat = (rank == 0) ? MatAcadSmokeBlueGrey : (rank == 1 ? MatAcadIceBlueSkin : MatAcadStormCyanSkin);
            Material smokeMat = (rank == 0) ? MatAcadSmokeBlueGrey : (rank == 1 ? MatAcadElectricBlue : MatAcadGoldCyanGlow);
            Material lampMat = (rank == 0) ? MatBronze : (rank == 1 ? MatGold : MatAcadBrassOchre);
            Material lampAccentMat = (rank == 0) ? MatAcadSkyBlue : (rank == 1 ? MatAcadCobaltBlue : MatAcadMidnightBlue);
            Material turbanMat = (rank == 0) ? MatAcadCrimsonTrim : (rank == 1 ? MatAcadCobaltBlue : MatAcadMidnightBlue);
            Material sashMat = (rank == 0) ? MatAcadSandBeige : (rank == 1 ? MatGold : MatAcadYellowBrown);
            Material glowMat = (rank == 0) ? MatAcadElectricBlue : (rank == 1 ? MatAcadCyanGlow : MatAcadGoldCyanGlow);

            // Ornate magic lamp seated cleanly on the ground at Y = 0
            AddPart(p, "LampFoot", GetFrustum6(), new Vector3(0f, 0.0f, 0f), Vector3.zero, new Vector3(0.32f, 0.10f, 0.32f), lampMat);
            AddPart(p, "LampBody", GetLowSphere(), new Vector3(0f, 0.18f, 0f), Vector3.zero, new Vector3(0.46f, 0.22f, 0.34f), lampMat);
            AddPart(p, "LampBand", GetRing(), new Vector3(0f, 0.19f, 0f), Vector3.zero, new Vector3(0.44f, 0.44f, 0.44f), lampAccentMat);
            AddPart(p, "LampSpout", GetCone6(), new Vector3(0f, 0.22f, 0.14f), new Vector3(58f, 0f, 0f), new Vector3(0.14f, 0.32f, 0.14f), lampMat);
            AddPart(p, "LampHandle", GetRing(), new Vector3(0f, 0.22f, -0.20f), new Vector3(0f, 90f, 0f), new Vector3(0.16f, 0.16f, 0.16f), lampMat);

            // Swirling tapered arcane smoke vortex rising out of the magic lamp spout
            AddPart(p, "Vortex1", GetCone6(), new Vector3(0f, 0.32f, 0.18f), new Vector3(-22f, 0f, 0f), new Vector3(0.18f, 0.34f, 0.18f), smokeMat);
            AddPart(p, "Vortex2", GetCyl6(), new Vector3(0f, 0.64f, 0.06f), new Vector3(-16f, 0f, 8f), new Vector3(0.28f, 0.40f, 0.28f), smokeMat);
            AddPart(p, "Vortex3", GetFrustum6(), new Vector3(0f, 0.80f, 0f), new Vector3(180f, 0f, 0f), new Vector3(0.44f, 0.34f, 0.38f), skinMat);

            // Broad muscular genie upper torso & arms
            AddPart(p, "WaistSash", GetBox(), new Vector3(0f, 0.94f, 0f), Vector3.zero, new Vector3(0.42f, 0.14f, 0.30f), sashMat);
            AddPart(p, "Torso", GetBox(), new Vector3(0f, 1.20f, 0.02f), new Vector3(-4f, 0f, 0f), new Vector3(0.56f, 0.44f, 0.32f), skinMat);
            AddPart(p, "ArmL", GetCyl6(), new Vector3(-0.38f, 1.22f, 0.08f), new Vector3(34f, 0f, 24f), new Vector3(0.13f, 0.44f, 0.13f), skinMat);
            AddPart(p, "ArmR", GetCyl6(), new Vector3(0.38f, 1.22f, 0.08f), new Vector3(34f, 0f, -24f), new Vector3(0.13f, 0.44f, 0.13f), skinMat);
            AddPart(p, "BracerL", GetCyl6(), new Vector3(-0.46f, 1.12f, 0.22f), new Vector3(34f, 0f, 24f), new Vector3(0.15f, 0.12f, 0.15f), lampMat);
            AddPart(p, "BracerR", GetCyl6(), new Vector3(0.46f, 1.12f, 0.22f), new Vector3(34f, 0f, -24f), new Vector3(0.15f, 0.12f, 0.15f), lampMat);
            AddPart(p, "ArcaneHandL", GetOcta(), new Vector3(-0.48f, 1.10f, 0.30f), Vector3.zero, new Vector3(0.14f, 0.16f, 0.14f), glowMat);
            AddPart(p, "ArcaneHandR", GetOcta(), new Vector3(0.48f, 1.10f, 0.30f), Vector3.zero, new Vector3(0.14f, 0.16f, 0.14f), glowMat);

            // Genie Head, ornate turban & luminous eyes
            Vector3 headPos = new Vector3(0f, 1.54f, 0.04f);
            AddPart(p, "Head", GetLowSphere(), headPos, Vector3.zero, new Vector3(0.24f, 0.26f, 0.24f), skinMat);
            AddPart(p, "Turban", GetLowSphere(), headPos + new Vector3(0f, 0.11f, -0.01f), Vector3.zero, new Vector3(0.34f, 0.24f, 0.32f), turbanMat);
            AddPart(p, "TurbanBand", GetRing(), headPos + new Vector3(0f, 0.07f, 0.01f), Vector3.zero, new Vector3(0.32f, 0.32f, 0.32f), lampMat);
            AddPart(p, "TurbanGem", GetOcta(), headPos + new Vector3(0f, 0.11f, 0.16f), Vector3.zero, new Vector3(0.08f, 0.10f, 0.06f), glowMat);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.055f, 0.02f, 0.115f), Vector3.zero, new Vector3(0.044f, 0.036f, 0.036f), glowMat);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.055f, 0.02f, 0.115f), Vector3.zero, new Vector3(0.044f, 0.036f, 0.036f), glowMat);

            if (rank == 1) // Djinn Sultan: royal cobalt/gold pauldrons & tall sultan plume
            {
                AddPart(p, "SultanPlume", GetWedge(), headPos + new Vector3(0f, 0.28f, 0.10f), new Vector3(-16f, 0f, 0f), new Vector3(0.07f, 0.24f, 0.16f), MatGold);
                AddPart(p, "PauldronL", GetWedge(), new Vector3(-0.34f, 1.40f, 0.02f), new Vector3(0f, 0f, 24f), new Vector3(0.20f, 0.14f, 0.24f), MatGold);
                AddPart(p, "PauldronR", GetWedge(), new Vector3(0.34f, 1.40f, 0.02f), new Vector3(0f, 0f, -24f), new Vector3(0.20f, 0.14f, 0.24f), MatGold);
                return 1.96f;
            }
            if (rank == 2) // Djinn Vizier: brass-ochre royal mantle + glowing golden-cyan aura ring
            {
                AddPart(p, "VizierMantle", GetFrustum6(), new Vector3(0f, 1.32f, 0f), Vector3.zero, new Vector3(0.72f, 0.20f, 0.44f), MatAcadBrassOchre);
                AddPart(p, "VizierHalo", GetRing(), new Vector3(0f, 1.56f, -0.14f), new Vector3(88f, 0f, 0f), new Vector3(0.72f, 0.72f, 0.72f), MatAcadGoldCyanGlow);
                AddPart(p, "VizierCrest", GetCone6(), headPos + new Vector3(0f, 0.24f, 0.06f), new Vector3(12f, 0f, 0f), new Vector3(0.10f, 0.22f, 0.10f), MatAcadBrassOchre);
                return 1.98f;
            }

            return 1.88f;
        }

        // ---------------------------------------------------------------------
        // TIER 6: Rakshasa Rani (0, 2+back blades) / Rakshasa Raja (1, 4 arms) / Rakshasa Kshatra (2, 4 arms) -- 2x2 Large
        // ---------------------------------------------------------------------
        private static float BuildAcademyTier6Rakshasa(Transform p, int rank)
        {
            Material furMat = (rank == 0) ? MatAcadPaleBlueSkin : (rank == 1 ? MatAcadTigerGold : MatAcadYellowBrown);
            Material armorMat = (rank == 0) ? MatAcadSkyBlue : (rank == 1 ? MatAcadCobaltBlue : MatAcadMidnightBlue);
            Material trimMat = (rank == 0) ? MatAcadSandBeige : (rank == 1 ? MatGold : MatAcadBrassOchre);
            Material bladeMat = (rank == 0) ? MatSilver : (rank == 1 ? MatGold : MatSilver);
            Material eyeMat = (rank == 0) ? MatAcadElectricBlue : (rank == 1 ? MatAcadFieryRune : MatAcadCyanGlow);

            // Muscular feline/tiger-headed warrior grounded at Y = 0
            AddPart(p, "LegL", GetCyl6(), new Vector3(-0.20f, 0.30f, 0f), new Vector3(6f, 0f, 6f), new Vector3(0.18f, 0.60f, 0.19f), furMat);
            AddPart(p, "LegR", GetCyl6(), new Vector3(0.20f, 0.30f, 0f), new Vector3(6f, 0f, -6f), new Vector3(0.18f, 0.60f, 0.19f), furMat);
            AddPart(p, "GreaveL", GetCyl6(), new Vector3(-0.20f, 0.18f, 0.02f), Vector3.zero, new Vector3(0.20f, 0.28f, 0.21f), armorMat);
            AddPart(p, "GreaveR", GetCyl6(), new Vector3(0.20f, 0.18f, 0.02f), Vector3.zero, new Vector3(0.20f, 0.28f, 0.21f), armorMat);
            AddPart(p, "WarSkirt", GetFrustum6(), new Vector3(0f, 0.44f, 0f), Vector3.zero, new Vector3(0.58f, 0.30f, 0.46f), armorMat);
            AddPart(p, "Sash", GetBox(), new Vector3(0f, 0.68f, 0.02f), Vector3.zero, new Vector3(0.50f, 0.12f, 0.36f), trimMat);
            AddPart(p, "Torso", GetBox(), new Vector3(0f, 1.00f, 0.02f), new Vector3(8f, 0f, 0f), new Vector3(0.62f, 0.54f, 0.38f), furMat);
            AddPart(p, "ChestArmor", GetBox(), new Vector3(0f, 1.04f, 0.12f), new Vector3(8f, 0f, 0f), new Vector3(0.48f, 0.32f, 0.24f), armorMat);
            AddPart(p, "Tail", GetCyl6(), new Vector3(0f, 0.52f, -0.32f), new Vector3(-48f, 0f, 0f), new Vector3(0.07f, 0.48f, 0.07f), furMat);

            // Armored shoulder pauldrons + mane ruff
            AddPart(p, "PauldronL", GetWedge(), new Vector3(-0.40f, 1.22f, 0.02f), new Vector3(0f, 0f, 28f), new Vector3(0.24f, 0.18f, 0.28f), trimMat);
            AddPart(p, "PauldronR", GetWedge(), new Vector3(0.40f, 1.22f, 0.02f), new Vector3(0f, 0f, -28f), new Vector3(0.24f, 0.18f, 0.28f), trimMat);
            AddPart(p, "ManeRuff", GetFrustum6(), new Vector3(0f, 1.24f, -0.02f), Vector3.zero, new Vector3(0.52f, 0.20f, 0.44f), trimMat);

            // Ferocious fanged tiger/lion Head + tufted ears + glowing eyes
            Vector3 headPos = new Vector3(0f, 1.44f, 0.08f);
            AddPart(p, "Head", GetBox(), headPos, new Vector3(6f, 0f, 0f), new Vector3(0.30f, 0.28f, 0.30f), furMat);
            AddPart(p, "FelineSnout", GetBox(), headPos + new Vector3(0f, -0.04f, 0.16f), new Vector3(8f, 0f, 0f), new Vector3(0.20f, 0.15f, 0.16f), furMat);
            AddPart(p, "FangL", GetCone6(), headPos + new Vector3(-0.06f, -0.10f, 0.21f), new Vector3(176f, 0f, 0f), new Vector3(0.035f, 0.09f, 0.035f), MatBone);
            AddPart(p, "FangR", GetCone6(), headPos + new Vector3(0.06f, -0.10f, 0.21f), new Vector3(176f, 0f, 0f), new Vector3(0.035f, 0.09f, 0.035f), MatBone);
            AddPart(p, "EarL", GetCone6(), headPos + new Vector3(-0.12f, 0.14f, -0.02f), new Vector3(0f, 0f, 24f), new Vector3(0.08f, 0.14f, 0.07f), furMat);
            AddPart(p, "EarR", GetCone6(), headPos + new Vector3(0.12f, 0.14f, -0.02f), new Vector3(0f, 0f, -24f), new Vector3(0.08f, 0.14f, 0.07f), furMat);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.08f, 0.04f, 0.15f), Vector3.zero, new Vector3(0.052f, 0.042f, 0.042f), eyeMat);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.08f, 0.04f, 0.15f), Vector3.zero, new Vector3(0.052f, 0.042f, 0.042f), eyeMat);

            // Primary upper arms wielding curved scimitars
            AddPart(p, "ArmUpperL", GetCyl6(), new Vector3(-0.42f, 1.06f, 0.12f), new Vector3(38f, 0f, 26f), new Vector3(0.14f, 0.46f, 0.14f), furMat);
            AddPart(p, "ArmUpperR", GetCyl6(), new Vector3(0.42f, 1.06f, 0.12f), new Vector3(38f, 0f, -26f), new Vector3(0.14f, 0.46f, 0.14f), furMat);
            AddPart(p, "ScimitarUpperL", GetScytheBlade(), new Vector3(-0.54f, 0.96f, 0.28f), new Vector3(-24f, -22f, 20f), new Vector3(0.95f, 0.78f, 0.95f), bladeMat);
            AddPart(p, "ScimitarUpperR", GetScytheBlade(), new Vector3(0.54f, 0.96f, 0.28f), new Vector3(-24f, 22f, -20f), new Vector3(0.95f, 0.78f, 0.95f), bladeMat);

            if (rank == 0) // Rakshasa Rani: ornate crossed back blades
            {
                AddPart(p, "ScimitarBackL", GetScytheBlade(), new Vector3(-0.18f, 1.24f, -0.20f), new Vector3(-16f, -38f, 44f), new Vector3(0.84f, 0.68f, 0.84f), trimMat);
                AddPart(p, "ScimitarBackR", GetScytheBlade(), new Vector3(0.18f, 1.24f, -0.20f), new Vector3(-16f, 38f, -44f), new Vector3(0.84f, 0.68f, 0.84f), trimMat);
                return 1.72f;
            }

            // Rakshasa Raja (B) & Kshatra (C): 4 muscular arms (second lower pair holding curved scimitars!)
            float spread = (rank == 2) ? 0.56f : 0.48f;
            AddPart(p, "ArmLowerL", GetCyl6(), new Vector3(-0.38f, 0.80f, 0.14f), new Vector3(54f, 0f, 38f), new Vector3(0.125f, 0.44f, 0.125f), furMat);
            AddPart(p, "ArmLowerR", GetCyl6(), new Vector3(0.38f, 0.80f, 0.14f), new Vector3(54f, 0f, -38f), new Vector3(0.125f, 0.44f, 0.125f), furMat);
            AddPart(p, "ScimitarLowerL", GetScytheBlade(), new Vector3(-spread, 0.68f, 0.34f), new Vector3(12f, -30f, 28f), new Vector3(0.92f, 0.76f, 0.92f), bladeMat);
            AddPart(p, "ScimitarLowerR", GetScytheBlade(), new Vector3(spread, 0.68f, 0.34f), new Vector3(12f, 30f, -28f), new Vector3(0.92f, 0.76f, 0.92f), bladeMat);

            if (rank == 2) // Rakshasa Kshatra: fierce spiked brass brow crown & heavy armor plates
            {
                AddPart(p, "KshatraCrown", GetCone6(), headPos + new Vector3(0f, 0.18f, 0.06f), new Vector3(14f, 0f, 0f), new Vector3(0.14f, 0.22f, 0.10f), MatAcadBrassOchre);
                AddPart(p, "KshatraCollar", GetRing(), new Vector3(0f, 1.32f, 0.04f), Vector3.zero, new Vector3(0.46f, 0.46f, 0.46f), MatAcadMidnightBlue);
            }

            return 1.78f;
        }

        // ---------------------------------------------------------------------
        // TIER 7: Colossus (0) / Titan (1) / Storm Titan (2) -- 2x2 Large Towering Muscular Giant
        // ---------------------------------------------------------------------
        private static float BuildAcademyTier7Titan(Transform p, int rank)
        {
            Material skinMat = (rank == 0) ? MatAcadPaleBlueSkin : (rank == 1 ? MatAcadMarbleBlueSkin : MatAcadStormCyanSkin);
            Material armorMat = (rank == 0) ? MatAcadSkyBlue : (rank == 1 ? MatAcadCobaltBlue : MatAcadMidnightBlue);
            Material metalMat = (rank == 0) ? MatGold : (rank == 1 ? MatBronze : MatAcadBrassOchre);
            Material trimMat = (rank == 0) ? MatAcadSandBeige : (rank == 1 ? MatGold : MatAcadBrassOchre);
            Material glowMat = (rank == 0) ? MatAcadElectricBlue : (rank == 1 ? MatAcadElectricBlue : MatAcadCyanGlow);

            // Towering heavily muscled humanoid giant grounded at Y = 0
            AddPart(p, "BootL", GetBox(), new Vector3(-0.24f, 0.12f, 0.04f), Vector3.zero, new Vector3(0.24f, 0.24f, 0.30f), armorMat);
            AddPart(p, "BootR", GetBox(), new Vector3(0.24f, 0.12f, 0.04f), Vector3.zero, new Vector3(0.24f, 0.24f, 0.30f), armorMat);
            AddPart(p, "LegL", GetCyl6(), new Vector3(-0.24f, 0.48f, 0f), Vector3.zero, new Vector3(0.22f, 0.56f, 0.23f), skinMat);
            AddPart(p, "LegR", GetCyl6(), new Vector3(0.24f, 0.48f, 0f), Vector3.zero, new Vector3(0.22f, 0.56f, 0.23f), skinMat);
            AddPart(p, "Kilt", GetFrustum6(), new Vector3(0f, 0.62f, 0f), Vector3.zero, new Vector3(0.68f, 0.36f, 0.50f), armorMat);
            AddPart(p, "BeltPlate", GetBox(), new Vector3(0f, 0.88f, 0.02f), Vector3.zero, new Vector3(0.60f, 0.14f, 0.40f), trimMat);

            // Broad sculpted muscular torso (colored skin visible across chest & arms)
            AddPart(p, "Torso", GetBox(), new Vector3(0f, 1.24f, 0.02f), new Vector3(4f, 0f, 0f), new Vector3(0.76f, 0.62f, 0.44f), skinMat);
            AddPart(p, "PecHarness", GetBox(), new Vector3(0f, 1.26f, 0.21f), new Vector3(4f, 0f, 0f), new Vector3(0.56f, 0.16f, 0.08f), metalMat);
            AddPart(p, "ArmL", GetCyl6(), new Vector3(-0.50f, 1.20f, 0.06f), new Vector3(20f, 0f, 14f), new Vector3(0.20f, 0.58f, 0.20f), skinMat);
            AddPart(p, "ArmR", GetCyl6(), new Vector3(0.50f, 1.24f, 0.10f), new Vector3(34f, 0f, -14f), new Vector3(0.20f, 0.58f, 0.20f), skinMat);
            AddPart(p, "BracerL", GetCyl6(), new Vector3(-0.56f, 0.96f, 0.14f), new Vector3(20f, 0f, 14f), new Vector3(0.23f, 0.24f, 0.23f), metalMat);
            AddPart(p, "BracerR", GetCyl6(), new Vector3(0.56f, 1.00f, 0.22f), new Vector3(34f, 0f, -14f), new Vector3(0.23f, 0.24f, 0.23f), metalMat);

            // Heavy armored desert pauldrons
            AddPart(p, "PauldronL", GetLowSphere(), new Vector3(-0.50f, 1.48f, 0.02f), Vector3.zero, new Vector3(0.32f, 0.26f, 0.34f), armorMat);
            AddPart(p, "PauldronR", GetLowSphere(), new Vector3(0.50f, 1.48f, 0.02f), Vector3.zero, new Vector3(0.32f, 0.26f, 0.34f), armorMat);
            AddPart(p, "PauldronRimL", GetRing(), new Vector3(-0.50f, 1.48f, 0.02f), new Vector3(0f, 0f, 24f), new Vector3(0.34f, 0.34f, 0.34f), trimMat);
            AddPart(p, "PauldronRimR", GetRing(), new Vector3(0.50f, 1.48f, 0.02f), new Vector3(0f, 0f, -24f), new Vector3(0.34f, 0.34f, 0.34f), trimMat);

            // Giant Head + crested desert warrior helm + glowing eyes
            Vector3 headPos = new Vector3(0f, 1.72f, 0.04f);
            AddPart(p, "Head", GetLowSphere(), headPos, Vector3.zero, new Vector3(0.28f, 0.31f, 0.28f), skinMat);
            AddPart(p, "HelmCap", GetFrustum6(), headPos + new Vector3(0f, 0.04f, -0.02f), Vector3.zero, new Vector3(0.34f, 0.22f, 0.34f), armorMat);
            AddPart(p, "HelmCrest", GetWedge(), headPos + new Vector3(0f, 0.24f, -0.02f), new Vector3(-10f, 0f, 0f), new Vector3(0.08f, 0.24f, 0.32f), trimMat);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.07f, 0.02f, 0.14f), Vector3.zero, new Vector3(0.055f, 0.044f, 0.044f), glowMat);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.07f, 0.02f, 0.14f), Vector3.zero, new Vector3(0.055f, 0.044f, 0.044f), glowMat);

            // Powerful clenched gauntlets/fists on all 3 variants (bare-handed, zero held weapons)
            AddPart(p, "GauntletL", GetLowSphere(), new Vector3(-0.58f, 0.84f, 0.18f), Vector3.zero, new Vector3(0.24f, 0.22f, 0.24f), trimMat);
            AddPart(p, "GauntletR", GetLowSphere(), new Vector3(0.58f, 0.88f, 0.26f), Vector3.zero, new Vector3(0.24f, 0.22f, 0.24f), trimMat);

            if (rank == 0) // Colossus: heavy crushing bare melee gauntlets
            {
                return 2.08f;
            }

            // Titan (B) & Storm Titan (C): bare-handed with glowing forearm energy rings and charged palm cores
            Material energyMat = (rank == 2) ? MatAcadCyanGlow : MatAcadElectricBlue;
            AddPart(p, "ForearmEnergyRingL", GetRing(), new Vector3(-0.56f, 0.96f, 0.14f), new Vector3(20f, 0f, 14f), new Vector3(0.30f, 0.30f, 0.30f), energyMat);
            AddPart(p, "ForearmEnergyRingR", GetRing(), new Vector3(0.56f, 1.00f, 0.22f), new Vector3(34f, 0f, -14f), new Vector3(0.30f, 0.30f, 0.30f), energyMat);
            AddPart(p, "PalmChargeL", GetOcta(), new Vector3(-0.58f, 0.84f, 0.30f), Vector3.zero, new Vector3(0.13f, 0.13f, 0.13f), energyMat);
            AddPart(p, "PalmChargeR", GetOcta(), new Vector3(0.58f, 0.88f, 0.38f), Vector3.zero, new Vector3(0.15f, 0.15f, 0.15f), energyMat);

            if (rank == 2) // Storm Titan: electric-cyan shoulder storm arcs + glowing storm chest sigil
            {
                AddPart(p, "StormArcL", GetRing(), new Vector3(-0.54f, 1.66f, 0.02f), new Vector3(24f, 0f, 28f), new Vector3(0.40f, 0.40f, 0.40f), MatAcadCyanGlow);
                AddPart(p, "StormArcR", GetRing(), new Vector3(0.54f, 1.66f, 0.02f), new Vector3(24f, 0f, -28f), new Vector3(0.40f, 0.40f, 0.40f), MatAcadCyanGlow);
                AddPart(p, "StormChestSigil", GetOcta(), new Vector3(0f, 1.26f, 0.26f), Vector3.zero, new Vector3(0.18f, 0.24f, 0.08f), MatAcadCyanGlow);
            }

            return 2.12f;
        }
    }
}
