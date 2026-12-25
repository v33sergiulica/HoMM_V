using UnityEngine;

namespace HommClone.Creatures
{
    public static partial class ProceduralCreatureVisualBuilder
    {
        // =========================================================================
        // SYLVAN PALETTE (Base = Forest Green + Turquoise + Whitish-Gold,
        //                 B = Light Spring-Green + Warm Brownish-Yellow/Ochre,
        //                 C = Dark Slate/Indigo Blue + Cool Silver-Grey + Ice Crystal)
        // =========================================================================
        private static Material MatSylForestGreen => GetLit("Syl_ForestGreen", new Color(0.14f, 0.42f, 0.22f), 0.18f, 0.04f);
        private static Material MatSylTurquoise => GetLit("Syl_Turquoise", new Color(0.16f, 0.72f, 0.68f), 0.36f, 0.18f);
        private static Material MatSylTurquoiseGlow => GetEmissive("Syl_TurquoiseGlow", new Color(0.26f, 0.90f, 0.84f), new Color(0.18f, 0.82f, 0.76f) * 1.15f, 0.50f, 0.08f);
        private static Material MatSylWhiteGold => GetLit("Syl_WhiteGold", new Color(0.92f, 0.88f, 0.72f), 0.54f, 0.44f);
        private static Material MatSylDarkBark => GetLit("Syl_DarkBark", new Color(0.32f, 0.22f, 0.14f), 0.12f, 0.02f);

        private static Material MatSylSpringGreen => GetLit("Syl_SpringGreen", new Color(0.36f, 0.74f, 0.26f), 0.22f, 0.04f);
        private static Material MatSylBrownYellow => GetLit("Syl_BrownYellow", new Color(0.76f, 0.56f, 0.20f), 0.28f, 0.18f);
        private static Material MatSylWarmOchre => GetLit("Syl_WarmOchre", new Color(0.58f, 0.40f, 0.16f), 0.20f, 0.08f);
        private static Material MatSylSpringGlow => GetEmissive("Syl_SpringGlow", new Color(0.62f, 0.96f, 0.34f), new Color(0.52f, 0.90f, 0.22f) * 1.25f, 0.52f, 0.08f);
        private static Material MatSylAncientBark => GetLit("Syl_AncientBark", new Color(0.46f, 0.33f, 0.18f), 0.14f, 0.02f);

        private static Material MatSylDarkBlue => GetLit("Syl_DarkBlue", new Color(0.14f, 0.20f, 0.40f), 0.26f, 0.16f);
        private static Material MatSylSlateBlue => GetLit("Syl_SlateBlue", new Color(0.24f, 0.32f, 0.48f), 0.34f, 0.26f);
        private static Material MatSylSilverGrey => GetLit("Syl_SilverGrey", new Color(0.74f, 0.78f, 0.84f), 0.56f, 0.52f);
        private static Material MatSylWolfGrey => GetLit("Syl_WolfGrey", new Color(0.54f, 0.57f, 0.62f), 0.18f, 0.04f);
        private static Material MatSylDeadwood => GetLit("Syl_Deadwood", new Color(0.22f, 0.26f, 0.34f), 0.20f, 0.10f);
        private static Material MatSylIceCrystal => GetEmissive("Syl_IceCrystal", new Color(0.60f, 0.84f, 0.96f), new Color(0.36f, 0.72f, 0.96f) * 1.05f, 0.78f, 0.34f);
        private static Material MatSylArcaneGlow => GetEmissive("Syl_ArcaneGlow", new Color(0.54f, 0.88f, 1.00f), new Color(0.36f, 0.78f, 1.00f) * 1.35f, 0.60f, 0.10f);

        private static float BuildSylvanCreature(Transform p, int tier, int rank)
        {
            switch (tier)
            {
                case 1: return BuildSylvanTier1Pixie(p, rank);
                case 2: return BuildSylvanTier2BladeDancer(p, rank);
                case 3: return BuildSylvanTier3Hunter(p, rank);
                case 4: return BuildSylvanTier4Druid(p, rank);
                case 5: return BuildSylvanTier5Unicorn(p, rank);
                case 6: return BuildSylvanTier6Treant(p, rank);
                default: return BuildSylvanTier7Dragon(p, rank);
            }
        }

        private static void GetSylvanPalette(
            int rank,
            out Material clothMat,
            out Material accentMat,
            out Material metalMat,
            out Material glowMat)
        {
            if (rank == 1)
            {
                clothMat = MatSylSpringGreen;
                accentMat = MatSylBrownYellow;
                metalMat = MatGold;
                glowMat = MatSylSpringGlow;
            }
            else if (rank == 2)
            {
                clothMat = MatSylDarkBlue;
                accentMat = MatSylSilverGrey;
                metalMat = MatSylSilverGrey;
                glowMat = MatSylArcaneGlow;
            }
            else
            {
                clothMat = MatSylForestGreen;
                accentMat = MatSylTurquoise;
                metalMat = MatSylWhiteGold;
                glowMat = MatSylTurquoiseGlow;
            }
        }

        // ---------------------------------------------------------------------
        // TIER 1: Pixie (0) / Sprite (1) / Dryad (2) -- Petite Flying Fairy
        // ---------------------------------------------------------------------
        private static float BuildSylvanTier1Pixie(Transform p, int rank)
        {
            GetSylvanPalette(rank, out Material clothMat, out Material accentMat, out Material metalMat, out Material glowMat);
            Material skinMat = (rank == 2) ? MatSylSilverGrey : MatSkin;
            Material wingMat = (rank == 0) ? MatSylTurquoiseGlow : (rank == 1 ? MatSylSpringGlow : MatSylIceCrystal);
            Material hairMat = (rank == 0) ? MatSylWhiteGold : (rank == 1 ? MatSylBrownYellow : MatSylDarkBlue);

            float hoverY = 0.24f;

            // Delicate slender hovering legs + leaf-petal skirt
            AddPart(p, "LegL", GetCyl6(), new Vector3(-0.045f, hoverY + 0.14f, -0.02f), new Vector3(-14f, 0f, 6f), new Vector3(0.052f, 0.28f, 0.052f), skinMat);
            AddPart(p, "LegR", GetCyl6(), new Vector3(0.045f, hoverY + 0.14f, 0.02f), new Vector3(12f, 0f, -6f), new Vector3(0.052f, 0.28f, 0.052f), skinMat);
            AddPart(p, "PetalSkirt", GetFrustum6(), new Vector3(0f, hoverY + 0.22f, 0f), Vector3.zero, new Vector3(0.28f, 0.22f, 0.26f), clothMat);
            AddPart(p, "PetalTrimF", GetWedge(), new Vector3(0f, hoverY + 0.26f, 0.11f), new Vector3(18f, 0f, 0f), new Vector3(0.16f, 0.16f, 0.06f), accentMat);
            AddPart(p, "PetalTrimB", GetWedge(), new Vector3(0f, hoverY + 0.26f, -0.11f), new Vector3(-18f, 0f, 0f), new Vector3(0.16f, 0.16f, 0.06f), accentMat);

            // Petite bodice & graceful raised arms
            AddPart(p, "Torso", GetBox(), new Vector3(0f, hoverY + 0.48f, 0f), new Vector3(6f, 0f, 0f), new Vector3(0.16f, 0.24f, 0.12f), clothMat);
            AddPart(p, "Sash", GetBox(), new Vector3(0f, hoverY + 0.39f, 0.01f), Vector3.zero, new Vector3(0.18f, 0.06f, 0.14f), metalMat);
            AddPart(p, "ArmL", GetCyl6(), new Vector3(-0.13f, hoverY + 0.52f, 0.06f), new Vector3(36f, 0f, 34f), new Vector3(0.046f, 0.24f, 0.046f), skinMat);
            AddPart(p, "ArmR", GetCyl6(), new Vector3(0.13f, hoverY + 0.52f, 0.06f), new Vector3(36f, 0f, -34f), new Vector3(0.046f, 0.24f, 0.046f), skinMat);

            // Head, pointed fairy ears, hair & glowing eyes
            Vector3 headPos = new Vector3(0f, hoverY + 0.70f, 0.02f);
            AddPart(p, "Head", GetLowSphere(), headPos, Vector3.zero, new Vector3(0.16f, 0.18f, 0.16f), skinMat);
            AddPart(p, "HairCap", GetLowSphere(), headPos + new Vector3(0f, 0.03f, -0.02f), Vector3.zero, new Vector3(0.18f, 0.17f, 0.18f), hairMat);
            AddPart(p, "HairTail", GetCone6(), headPos + new Vector3(0f, -0.06f, -0.11f), new Vector3(-148f, 0f, 0f), new Vector3(0.09f, 0.22f, 0.09f), hairMat);
            AddPart(p, "EarL", GetCone6(), headPos + new Vector3(-0.09f, 0.01f, -0.01f), new Vector3(0f, 0f, 78f), new Vector3(0.04f, 0.12f, 0.04f), skinMat);
            AddPart(p, "EarR", GetCone6(), headPos + new Vector3(0.09f, 0.01f, -0.01f), new Vector3(0f, 0f, -78f), new Vector3(0.04f, 0.12f, 0.04f), skinMat);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.035f, 0.01f, 0.078f), Vector3.zero, new Vector3(0.032f, 0.026f, 0.026f), glowMat);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.035f, 0.01f, 0.078f), Vector3.zero, new Vector3(0.032f, 0.026f, 0.026f), glowMat);

            // Extruded butterfly / petal wings
            AddPart(p, "WingL", GetButterflyWingLeft(), new Vector3(-0.06f, hoverY + 0.54f, -0.08f), new Vector3(12f, 24f, -8f), new Vector3(0.56f, 0.56f, 0.56f), wingMat);
            AddPart(p, "WingR", GetButterflyWingRight(), new Vector3(0.06f, hoverY + 0.54f, -0.08f), new Vector3(12f, -24f, 8f), new Vector3(0.56f, 0.56f, 0.56f), wingMat);

            if (rank == 1) // Sprite: golden brow circlet + floating bright nature wisp
            {
                AddPart(p, "SpriteCirclet", GetRing(), headPos + new Vector3(0f, 0.06f, 0.01f), Vector3.zero, new Vector3(0.18f, 0.18f, 0.18f), MatSylBrownYellow);
                AddPart(p, "NatureWisp", GetOcta(), new Vector3(0.20f, hoverY + 0.62f, 0.16f), Vector3.zero, new Vector3(0.10f, 0.12f, 0.10f), MatSylSpringGlow);
            }
            else if (rank == 2) // Dryad: silver-grey floral diadem + twin glowing wisps
            {
                AddPart(p, "DryadCrown", GetCone6(), headPos + new Vector3(0f, 0.09f, 0.02f), Vector3.zero, new Vector3(0.08f, 0.12f, 0.08f), MatSylSilverGrey);
                AddPart(p, "DryadWispL", GetOcta(), new Vector3(-0.20f, hoverY + 0.60f, 0.14f), Vector3.zero, new Vector3(0.08f, 0.10f, 0.08f), MatSylArcaneGlow);
                AddPart(p, "DryadWispR", GetOcta(), new Vector3(0.20f, hoverY + 0.60f, 0.14f), Vector3.zero, new Vector3(0.08f, 0.10f, 0.08f), MatSylArcaneGlow);
            }

            return 1.16f;
        }

        // ---------------------------------------------------------------------
        // TIER 2: Blade Dancer (0) / War Dancer (1) / Wind Dancer (2)
        // ---------------------------------------------------------------------
        private static float BuildSylvanTier2BladeDancer(Transform p, int rank)
        {
            GetSylvanPalette(rank, out Material clothMat, out Material accentMat, out Material metalMat, out Material glowMat);
            Material legMat = (rank == 0) ? MatSylDarkBark : (rank == 1 ? MatSylWarmOchre : MatSylDarkBlue);
            Material hairMat = (rank == 0) ? MatSylWhiteGold : (rank == 1 ? MatSylBrownYellow : MatSylSilverGrey);
            Material bladeMat = (rank == 0) ? MatSilver : (rank == 1 ? MatSylWhiteGold : MatSylSilverGrey);

            // Agile slender elf stance grounded at Y = 0
            AddPart(p, "LegL", GetCyl6(), new Vector3(-0.10f, 0.26f, 0.04f), new Vector3(10f, 0f, 6f), new Vector3(0.09f, 0.52f, 0.09f), legMat);
            AddPart(p, "LegR", GetCyl6(), new Vector3(0.10f, 0.26f, -0.04f), new Vector3(-12f, 0f, -6f), new Vector3(0.09f, 0.52f, 0.09f), legMat);
            AddPart(p, "TunicSkirt", GetFrustum6(), new Vector3(0f, 0.38f, 0f), Vector3.zero, new Vector3(0.32f, 0.22f, 0.26f), clothMat);
            AddPart(p, "Torso", GetBox(), new Vector3(0f, 0.74f, 0f), new Vector3(8f, 0f, 0f), new Vector3(0.28f, 0.40f, 0.18f), clothMat);
            AddPart(p, "WaistSash", GetBox(), new Vector3(0f, 0.56f, 0.01f), Vector3.zero, new Vector3(0.31f, 0.09f, 0.21f), accentMat);

            // Dynamic raised dual-wielding arms
            AddPart(p, "ArmL", GetCyl6(), new Vector3(-0.22f, 0.78f, 0.08f), new Vector3(34f, 0f, 24f), new Vector3(0.075f, 0.34f, 0.075f), clothMat);
            AddPart(p, "ArmR", GetCyl6(), new Vector3(0.22f, 0.78f, 0.08f), new Vector3(44f, 0f, -24f), new Vector3(0.075f, 0.34f, 0.075f), clothMat);

            // Slender elven head, pointed ears & hair
            Vector3 headPos = new Vector3(0f, 1.07f, 0.03f);
            AddPart(p, "Head", GetLowSphere(), headPos, Vector3.zero, new Vector3(0.19f, 0.22f, 0.19f), MatSkin);
            AddPart(p, "Hair", GetLowSphere(), headPos + new Vector3(0f, 0.04f, -0.03f), Vector3.zero, new Vector3(0.21f, 0.19f, 0.20f), hairMat);
            AddPart(p, "EarL", GetCone6(), headPos + new Vector3(-0.11f, 0.01f, -0.01f), new Vector3(-6f, 0f, 78f), new Vector3(0.045f, 0.13f, 0.045f), MatSkin);
            AddPart(p, "EarR", GetCone6(), headPos + new Vector3(0.11f, 0.01f, -0.01f), new Vector3(-6f, 0f, -78f), new Vector3(0.045f, 0.13f, 0.045f), MatSkin);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.042f, 0.02f, 0.092f), Vector3.zero, new Vector3(0.034f, 0.026f, 0.026f), glowMat);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.042f, 0.02f, 0.092f), Vector3.zero, new Vector3(0.034f, 0.026f, 0.026f), glowMat);

            // Dual curved elven blades (one per hand)
            AddPart(p, "BladeHiltL", GetCyl6(), new Vector3(-0.30f, 0.72f, 0.20f), new Vector3(68f, -18f, 16f), new Vector3(0.045f, 0.16f, 0.045f), metalMat);
            AddPart(p, "CurvedBladeL", GetScytheBlade(), new Vector3(-0.32f, 0.74f, 0.24f), new Vector3(-24f, -20f, 14f), new Vector3(0.76f, 0.62f, 0.76f), bladeMat);
            AddPart(p, "BladeHiltR", GetCyl6(), new Vector3(0.30f, 0.74f, 0.22f), new Vector3(62f, 18f, -16f), new Vector3(0.045f, 0.16f, 0.045f), metalMat);
            AddPart(p, "CurvedBladeR", GetScytheBlade(), new Vector3(0.32f, 0.76f, 0.26f), new Vector3(-20f, 20f, -14f), new Vector3(0.76f, 0.62f, 0.76f), bladeMat);

            if (rank == 1) // War Dancer: warm brownish-yellow war sash, shoulder guards & golden brow circlet
            {
                AddPart(p, "PauldronL", GetWedge(), new Vector3(-0.22f, 0.92f, 0f), new Vector3(0f, 0f, 28f), new Vector3(0.14f, 0.12f, 0.18f), MatSylBrownYellow);
                AddPart(p, "PauldronR", GetWedge(), new Vector3(0.22f, 0.92f, 0f), new Vector3(0f, 0f, -28f), new Vector3(0.14f, 0.12f, 0.18f), MatSylBrownYellow);
                AddPart(p, "WarCirclet", GetRing(), headPos + new Vector3(0f, 0.06f, 0.01f), Vector3.zero, new Vector3(0.21f, 0.21f, 0.21f), MatGold);
                AddPart(p, "SashTail", GetWedge(), new Vector3(0f, 0.42f, -0.15f), new Vector3(-22f, 0f, 0f), new Vector3(0.18f, 0.34f, 0.08f), MatSylBrownYellow);
            }
            else if (rank == 2) // Wind Dancer: signature dark-blue face scarf + trailing wind sash + silver-grey pauldrons
            {
                AddPart(p, "FaceScarf", GetBox(), headPos + new Vector3(0f, -0.045f, 0.04f), Vector3.zero, new Vector3(0.21f, 0.105f, 0.17f), MatSylDarkBlue);
                AddPart(p, "ScarfCollar", GetRing(), headPos + new Vector3(0f, -0.10f, 0f), Vector3.zero, new Vector3(0.23f, 0.23f, 0.23f), MatSylDarkBlue);
                AddPart(p, "ScarfTail", GetWedge(), new Vector3(-0.04f, 0.80f, -0.18f), new Vector3(-34f, 10f, 12f), new Vector3(0.15f, 0.44f, 0.07f), MatSylDarkBlue);
                AddPart(p, "PauldronL", GetWedge(), new Vector3(-0.21f, 0.92f, 0f), new Vector3(0f, 0f, 24f), new Vector3(0.12f, 0.10f, 0.16f), MatSylSilverGrey);
                AddPart(p, "PauldronR", GetWedge(), new Vector3(0.21f, 0.92f, 0f), new Vector3(0f, 0f, -24f), new Vector3(0.12f, 0.10f, 0.16f), MatSylSilverGrey);
            }
            else // Blade Dancer: turquoise cuffs & white-gold baldric
            {
                AddPart(p, "Baldric", GetBox(), new Vector3(0f, 0.74f, 0.10f), new Vector3(8f, 0f, 36f), new Vector3(0.32f, 0.06f, 0.03f), MatSylWhiteGold);
            }

            return 1.24f;
        }

        // ---------------------------------------------------------------------
        // TIER 3: Hunter (0) / Master Hunter (1) / Arcane Archer (2)
        // ---------------------------------------------------------------------
        private static float BuildSylvanTier3Hunter(Transform p, int rank)
        {
            GetSylvanPalette(rank, out Material clothMat, out Material accentMat, out Material metalMat, out Material glowMat);
            Material bootMat = (rank == 0) ? MatSylDarkBark : (rank == 1 ? MatSylWarmOchre : MatSylDarkBlue);
            Material bowMat = (rank == 0) ? MatWood : (rank == 1 ? MatSylBrownYellow : MatSylSilverGrey);
            Material arrowMat = (rank == 2) ? MatSylArcaneGlow : metalMat;
            Material hairMat = (rank == 0) ? MatSylWhiteGold : (rank == 1 ? MatSylBrownYellow : MatSylSilverGrey);

            // Slender elven archer grounded at Y = 0
            AddHumanoidBase(p, 0.30f, 0.50f, 0.19f, 0.28f, bootMat, clothMat, MatSkin, 4f);
            AddPart(p, "RangerTunic", GetFrustum6(), new Vector3(0f, 0.40f, 0f), Vector3.zero, new Vector3(0.32f, 0.24f, 0.26f), clothMat);
            AddPart(p, "Belt", GetBox(), new Vector3(0f, 0.58f, 0.01f), Vector3.zero, new Vector3(0.30f, 0.07f, 0.21f), accentMat);
            AddPart(p, "Cloak", GetWedge(), new Vector3(0f, 0.62f, -0.15f), new Vector3(-10f, 0f, 0f), new Vector3(0.34f, 0.58f, 0.10f), clothMat);

            // Back quiver + arrow tips
            AddPart(p, "Quiver", GetCyl6(), new Vector3(0.12f, 0.74f, -0.14f), new Vector3(-16f, 0f, -20f), new Vector3(0.09f, 0.34f, 0.09f), bootMat);
            AddPart(p, "QuiverArrows", GetCone6(), new Vector3(0.15f, 0.90f, -0.18f), new Vector3(-16f, 0f, -20f), new Vector3(0.08f, 0.14f, 0.08f), arrowMat);

            // Pointed ears & eyes on Head (AddHumanoidBase placed Head at y = 0.50 + 0.52 = 1.02)
            Vector3 headPos = new Vector3(0f, 1.02f, 0.01f);
            AddPart(p, "EarL", GetCone6(), headPos + new Vector3(-0.11f, 0.01f, -0.01f), new Vector3(0f, 0f, 78f), new Vector3(0.042f, 0.13f, 0.042f), MatSkin);
            AddPart(p, "EarR", GetCone6(), headPos + new Vector3(0.11f, 0.01f, -0.01f), new Vector3(0f, 0f, -78f), new Vector3(0.042f, 0.13f, 0.042f), MatSkin);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.045f, 0.015f, 0.10f), Vector3.zero, new Vector3(0.032f, 0.026f, 0.026f), glowMat);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.045f, 0.015f, 0.10f), Vector3.zero, new Vector3(0.032f, 0.026f, 0.026f), glowMat);

            // Tall elven recurve longbow held forward on -X
            AddBowAssembly(p, -0.24f, 0.76f, 0.24f, 0.92f, bowMat, arrowMat);

            if (rank == 0) // Hunter: whitish-gold hair + turquoise shoulder clasp
            {
                AddPart(p, "Hair", GetLowSphere(), headPos + new Vector3(0f, 0.04f, -0.03f), Vector3.zero, new Vector3(0.22f, 0.19f, 0.21f), hairMat);
                AddPart(p, "Clasp", GetOcta(), new Vector3(0f, 0.86f, 0.12f), Vector3.zero, new Vector3(0.08f, 0.08f, 0.06f), MatSylTurquoise);
            }
            else if (rank == 1) // Master Hunter: feathered ranger cap + ochre shoulder guard + spring-green cape trim
            {
                AddPart(p, "RangerCap", GetFrustum6(), headPos + new Vector3(0f, 0.05f, -0.01f), new Vector3(-8f, 0f, 0f), new Vector3(0.24f, 0.13f, 0.24f), MatSylSpringGreen);
                AddPart(p, "FeatherPlume", GetWedge(), headPos + new Vector3(0.10f, 0.14f, -0.05f), new Vector3(-22f, 0f, -26f), new Vector3(0.05f, 0.22f, 0.10f), MatSylBrownYellow);
                AddPart(p, "ShoulderGuard", GetBox(), new Vector3(-0.18f, 0.86f, 0.02f), new Vector3(0f, 0f, 20f), new Vector3(0.14f, 0.10f, 0.20f), MatSylBrownYellow);
            }
            else // Arcane Archer: signature dark-blue hood + silver shoulder trim + glowing cyan-silver arcane bow energy
            {
                AddPart(p, "Hood", GetFrustum6(), headPos + new Vector3(0f, -0.02f, -0.02f), new Vector3(6f, 0f, 0f), new Vector3(0.29f, 0.28f, 0.29f), MatSylDarkBlue);
                AddPart(p, "HoodPoint", GetCone6(), headPos + new Vector3(0f, 0.08f, -0.14f), new Vector3(-52f, 0f, 0f), new Vector3(0.14f, 0.20f, 0.14f), MatSylDarkBlue);
                AddPart(p, "PauldronL", GetWedge(), new Vector3(-0.19f, 0.86f, 0f), new Vector3(0f, 0f, 24f), new Vector3(0.12f, 0.10f, 0.18f), MatSylSilverGrey);
                AddPart(p, "PauldronR", GetWedge(), new Vector3(0.19f, 0.86f, 0f), new Vector3(0f, 0f, -24f), new Vector3(0.12f, 0.10f, 0.18f), MatSylSilverGrey);
                AddPart(p, "ArcaneArrowGlow", GetOcta(), new Vector3(-0.24f, 0.76f, 0.44f), Vector3.zero, new Vector3(0.09f, 0.09f, 0.14f), MatSylArcaneGlow);
            }

            return 1.24f;
        }

        // ---------------------------------------------------------------------
        // TIER 4: Druid (0) / Druid Elder (1, Stag Antlers) / High Druid (2, Grey Wolf-Pelt Hood)
        // ---------------------------------------------------------------------
        private static float BuildSylvanTier4Druid(Transform p, int rank)
        {
            GetSylvanPalette(rank, out Material robeMat, out Material accentMat, out Material metalMat, out Material glowMat);
            Material staffWoodMat = (rank == 2) ? MatSylDeadwood : MatSylDarkBark;
            Material hairMat = (rank == 0) ? MatSylWhiteGold : (rank == 1 ? MatSylBrownYellow : MatSylSilverGrey);

            // Flowing druidic robes grounded at Y = 0
            AddPart(p, "RobeSkirt", GetFrustum6(), new Vector3(0f, 0.0f, 0f), Vector3.zero, new Vector3(0.50f, 0.62f, 0.44f), robeMat);
            AddPart(p, "Torso", GetBox(), new Vector3(0f, 0.78f, 0f), Vector3.zero, new Vector3(0.32f, 0.36f, 0.24f), robeMat);
            AddPart(p, "Stole", GetBox(), new Vector3(0f, 0.72f, 0.13f), Vector3.zero, new Vector3(0.13f, 0.56f, 0.04f), accentMat);
            AddPart(p, "Mantle", GetFrustum6(), new Vector3(0f, 0.82f, 0f), Vector3.zero, new Vector3(0.48f, 0.18f, 0.36f), accentMat);
            AddPart(p, "ArmL", GetCyl6(), new Vector3(-0.24f, 0.76f, 0.08f), new Vector3(32f, 0f, 16f), new Vector3(0.095f, 0.34f, 0.095f), robeMat);
            AddPart(p, "ArmR", GetCyl6(), new Vector3(0.24f, 0.76f, 0.10f), new Vector3(36f, 0f, -14f), new Vector3(0.095f, 0.34f, 0.095f), robeMat);

            // Head, ears & glowing caster eyes
            Vector3 headPos = new Vector3(0f, 1.09f, 0.02f);
            AddPart(p, "Head", GetLowSphere(), headPos, Vector3.zero, new Vector3(0.21f, 0.23f, 0.21f), MatSkin);
            AddPart(p, "EarL", GetCone6(), headPos + new Vector3(-0.11f, 0.01f, -0.01f), new Vector3(0f, 0f, 78f), new Vector3(0.045f, 0.13f, 0.045f), MatSkin);
            AddPart(p, "EarR", GetCone6(), headPos + new Vector3(0.11f, 0.01f, -0.01f), new Vector3(0f, 0f, -78f), new Vector3(0.045f, 0.13f, 0.045f), MatSkin);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.048f, 0.02f, 0.10f), Vector3.zero, new Vector3(0.036f, 0.030f, 0.030f), glowMat);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.048f, 0.02f, 0.10f), Vector3.zero, new Vector3(0.036f, 0.030f, 0.030f), glowMat);

            // Tall gnarled wooden caster staff with glowing nature orb
            AddStaffOrOrb(p, "DruidStaff", new Vector3(0.32f, 0.76f, 0.18f), new Vector3(12f, 0f, -6f), 1.48f, 0.055f, staffWoodMat, staffWoodMat, glowMat, gnarledTop: true);

            if (rank == 0) // Druid: whitish-gold hair/beard + turquoise circlet
            {
                AddPart(p, "Hair", GetLowSphere(), headPos + new Vector3(0f, 0.03f, -0.03f), Vector3.zero, new Vector3(0.23f, 0.20f, 0.22f), hairMat);
                AddPart(p, "Circlet", GetRing(), headPos + new Vector3(0f, 0.06f, 0.01f), Vector3.zero, new Vector3(0.23f, 0.23f, 0.23f), MatSylTurquoise);
                AddPart(p, "CircletGem", GetOcta(), headPos + new Vector3(0f, 0.07f, 0.115f), Vector3.zero, new Vector3(0.055f, 0.065f, 0.055f), MatSylTurquoiseGlow);
                return 1.48f;
            }
            if (rank == 1) // Druid Elder: distinct brown-gold branched stag antlers headpiece + golden beard
            {
                AddPart(p, "ElderBeard", GetCone6(), headPos + new Vector3(0f, -0.10f, 0.08f), new Vector3(165f, 0f, 0f), new Vector3(0.12f, 0.22f, 0.10f), MatSylBrownYellow);
                AddPart(p, "AntlerCrown", GetRing(), headPos + new Vector3(0f, 0.06f, 0f), Vector3.zero, new Vector3(0.24f, 0.24f, 0.24f), MatSylWarmOchre);
                for (int side = -1; side <= 1; side += 2)
                {
                    string tag = side < 0 ? "L" : "R";
                    AddPart(p, "AntlerMain" + tag, GetCyl6(), headPos + new Vector3(side * 0.14f, 0.22f, 0f), new Vector3(-12f, 0f, -side * 34f), new Vector3(0.045f, 0.34f, 0.045f), MatSylBrownYellow);
                    AddPart(p, "AntlerTineA" + tag, GetCone6(), headPos + new Vector3(side * 0.24f, 0.34f, 0.02f), new Vector3(16f, 0f, -side * 12f), new Vector3(0.042f, 0.20f, 0.042f), MatSylBrownYellow);
                    AddPart(p, "AntlerTineB" + tag, GetCone6(), headPos + new Vector3(side * 0.16f, 0.26f, 0.06f), new Vector3(38f, 0f, -side * 24f), new Vector3(0.038f, 0.16f, 0.038f), MatSylBrownYellow);
                }
                return 1.62f;
            }

            // High Druid (Rank 2): distinct grey wolf-pelt hood & fur shoulder mantle over dark-blue robes
            AddPart(p, "WolfPeltMantle", GetFrustum6(), new Vector3(0f, 0.85f, -0.01f), Vector3.zero, new Vector3(0.54f, 0.20f, 0.42f), MatSylWolfGrey);
            AddPart(p, "WolfHood", GetLowSphere(), headPos + new Vector3(0f, 0.06f, -0.02f), Vector3.zero, new Vector3(0.28f, 0.25f, 0.29f), MatSylWolfGrey);
            AddPart(p, "WolfSnout", GetWedge(), headPos + new Vector3(0f, 0.13f, 0.12f), new Vector3(24f, 0f, 0f), new Vector3(0.14f, 0.10f, 0.18f), MatSylWolfGrey);
            AddPart(p, "WolfEarL", GetCone6(), headPos + new Vector3(-0.11f, 0.16f, 0.02f), new Vector3(8f, 0f, 18f), new Vector3(0.07f, 0.15f, 0.07f), MatSylSilverGrey);
            AddPart(p, "WolfEarR", GetCone6(), headPos + new Vector3(0.11f, 0.16f, 0.02f), new Vector3(8f, 0f, -18f), new Vector3(0.07f, 0.15f, 0.07f), MatSylSilverGrey);
            return 1.56f;
        }

        // ---------------------------------------------------------------------
        // TIER 5: Unicorn (0) / Silver Unicorn (1) / Pristine Unicorn (2) -- 2x2 Large
        // ---------------------------------------------------------------------
        private static float BuildSylvanTier5Unicorn(Transform p, int rank)
        {
            Material coatMat = (rank == 0) ? MatSylWhiteGold : (rank == 1 ? MatHorseWhite : MatSylSilverGrey);
            Material maneMat = (rank == 0) ? MatSylTurquoise : (rank == 1 ? MatSylSpringGreen : MatSylDarkBlue);
            Material trimMat = (rank == 0) ? MatSylForestGreen : (rank == 1 ? MatSylBrownYellow : MatSylIceCrystal);
            Material hornMat = (rank == 0) ? MatSylTurquoiseGlow : (rank == 1 ? MatGold : MatSylIceCrystal);
            Material eyeMat = (rank == 0) ? MatSylTurquoiseGlow : (rank == 1 ? MatSylSpringGlow : MatSylArcaneGlow);

            // Graceful elven steed grounded at Y = 0
            Vector3 neckTop = AddQuadrupedBody(
                p,
                bodyW: 0.48f,
                bodyH: 0.40f,
                bodyLen: 1.04f,
                legH: 0.62f,
                legThick: 0.115f,
                neckLen: 0.46f,
                neckPitchDeg: 22f,
                coatMat: coatMat,
                legMat: coatMat,
                hoofMat: trimMat,
                tailMat: maneMat,
                archedTail: false);

            // Ornamental elven breastband & fetlock tufts
            AddPart(p, "BreastBand", GetBox(), new Vector3(0f, 0.78f, 0.50f), new Vector3(-16f, 0f, 0f), new Vector3(0.46f, 0.12f, 0.14f), trimMat);
            AddPart(p, "BackCaparison", GetBox(), new Vector3(0f, 0.84f, -0.02f), Vector3.zero, new Vector3(0.51f, 0.18f, 0.54f), trimMat);

            // Flowing sculpted mane crest along neck
            AddPart(p, "ManeCrest", GetWedge(), neckTop + new Vector3(0f, -0.14f, -0.13f), new Vector3(22f, 0f, 0f), new Vector3(0.11f, 0.44f, 0.18f), maneMat);

            // Graceful head ("MountHead" for RuntimePortraitStudio) + ears + eyes + long spiraled forehead horn
            Vector3 headPos = neckTop + new Vector3(0f, 0.05f, 0.16f);
            AddPart(p, "MountHead", GetBox(), headPos, new Vector3(34f, 0f, 0f), new Vector3(0.21f, 0.21f, 0.44f), coatMat);
            AddPart(p, "EarL", GetCone6(), headPos + new Vector3(-0.08f, 0.12f, -0.10f), new Vector3(-10f, 0f, 16f), new Vector3(0.055f, 0.16f, 0.055f), coatMat);
            AddPart(p, "EarR", GetCone6(), headPos + new Vector3(0.08f, 0.12f, -0.10f), new Vector3(-10f, 0f, -16f), new Vector3(0.055f, 0.16f, 0.055f), coatMat);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.10f, 0.04f, 0.04f), Vector3.zero, new Vector3(0.045f, 0.042f, 0.042f), eyeMat);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.10f, 0.04f, 0.04f), Vector3.zero, new Vector3(0.045f, 0.042f, 0.042f), eyeMat);

            // Long spiraled unicorn horn projecting forward/up from brow
            Vector3 hornBase = headPos + new Vector3(0f, 0.05f, 0.075f);
            AddPart(p, "UnicornHorn", GetCone6(), hornBase, new Vector3(44f, 0f, 0f), new Vector3(0.075f, 0.48f, 0.075f), hornMat);
            AddPart(p, "HornRing1", GetRing(), hornBase + new Vector3(0f, 0.06f, 0.06f), new Vector3(44f, 0f, 0f), new Vector3(0.08f, 0.08f, 0.08f), trimMat);
            AddPart(p, "HornRing2", GetRing(), hornBase + new Vector3(0f, 0.14f, 0.14f), new Vector3(44f, 0f, 0f), new Vector3(0.06f, 0.06f, 0.06f), trimMat);

            if (rank == 1) // Silver Unicorn: bright golden-green forelock & luminous back aura ring
            {
                AddPart(p, "SilverHalo", GetRing(), new Vector3(0f, 1.04f, 0.10f), new Vector3(14f, 0f, 0f), new Vector3(0.46f, 0.46f, 0.46f), MatSylSpringGlow);
            }
            else if (rank == 2) // Pristine Unicorn: crystalline dark-blue/ice mane shards along neck & rump
            {
                AddPart(p, "CrystalMane1", GetCone6(), neckTop + new Vector3(0f, 0.02f, -0.14f), new Vector3(-28f, 0f, 0f), new Vector3(0.09f, 0.24f, 0.09f), MatSylIceCrystal);
                AddPart(p, "CrystalMane2", GetCone6(), new Vector3(0f, 0.96f, 0.16f), new Vector3(-24f, 0f, 0f), new Vector3(0.09f, 0.22f, 0.09f), MatSylIceCrystal);
            }

            return 1.62f;
        }

        // ---------------------------------------------------------------------
        // TIER 6: Treant (0) / Ancient Treant (1) / Savage Treant (2) -- 2x2 Large
        // ---------------------------------------------------------------------
        private static float BuildSylvanTier6Treant(Transform p, int rank)
        {
            Material barkMat = (rank == 0) ? MatSylDarkBark : (rank == 1 ? MatSylAncientBark : MatSylDeadwood);
            Material canopyMat = (rank == 0) ? MatSylForestGreen : (rank == 1 ? MatSylBrownYellow : MatSylDarkBlue);
            Material accentMat = (rank == 0) ? MatSylTurquoise : (rank == 1 ? MatSylSpringGreen : MatSylSilverGrey);
            Material eyeMat = (rank == 0) ? MatSylTurquoiseGlow : (rank == 1 ? MatSylSpringGlow : MatSylArcaneGlow);

            // Splayed living root-feet grounded at Y = 0
            AddPart(p, "RootFL", GetCyl6(), new Vector3(-0.34f, 0.18f, 0.24f), new Vector3(36f, 0f, 24f), new Vector3(0.20f, 0.48f, 0.20f), barkMat);
            AddPart(p, "RootFR", GetCyl6(), new Vector3(0.34f, 0.18f, 0.24f), new Vector3(36f, 0f, -24f), new Vector3(0.20f, 0.48f, 0.20f), barkMat);
            AddPart(p, "RootBL", GetCyl6(), new Vector3(-0.30f, 0.18f, -0.26f), new Vector3(-34f, 0f, 20f), new Vector3(0.19f, 0.46f, 0.19f), barkMat);
            AddPart(p, "RootBR", GetCyl6(), new Vector3(0.30f, 0.18f, -0.26f), new Vector3(-34f, 0f, -20f), new Vector3(0.19f, 0.46f, 0.19f), barkMat);

            // Asymmetric gnarled living trunk
            AddPart(p, "TrunkLower", GetFrustum6(), new Vector3(0f, 0.14f, 0f), new Vector3(4f, 0f, -3f), new Vector3(0.84f, 0.68f, 0.72f), barkMat);
            AddPart(p, "TrunkUpper", GetBox(), new Vector3(0.02f, 1.02f, 0.04f), new Vector3(10f, 0f, 3f), new Vector3(0.76f, 0.64f, 0.56f), barkMat);
            AddPart(p, "MossPatch", GetBox(), new Vector3(-0.14f, 0.94f, 0.26f), new Vector3(10f, 0f, -8f), new Vector3(0.30f, 0.36f, 0.14f), accentMat);

            // Heavy clawed wooden branch-arms reaching forward
            AddPart(p, "BranchArmL", GetCyl6(), new Vector3(-0.56f, 0.98f, 0.14f), new Vector3(-34f, 0f, -17f), new Vector3(0.21f, 0.78f, 0.21f), barkMat);
            AddPart(p, "BranchArmR", GetCyl6(), new Vector3(0.56f, 0.98f, 0.14f), new Vector3(-32f, 0f, 17f), new Vector3(0.21f, 0.78f, 0.21f), barkMat);
            AddPart(p, "WoodClawL1", GetCone6(), new Vector3(-0.68f, 0.64f, 0.36f), new Vector3(72f, 0f, 18f), new Vector3(0.08f, 0.24f, 0.08f), barkMat);
            AddPart(p, "WoodClawL2", GetCone6(), new Vector3(-0.56f, 0.62f, 0.40f), new Vector3(78f, 0f, 8f), new Vector3(0.08f, 0.24f, 0.08f), barkMat);
            AddPart(p, "WoodClawR1", GetCone6(), new Vector3(0.68f, 0.66f, 0.36f), new Vector3(72f, 0f, -18f), new Vector3(0.08f, 0.24f, 0.08f), barkMat);
            AddPart(p, "WoodClawR2", GetCone6(), new Vector3(0.56f, 0.64f, 0.40f), new Vector3(78f, 0f, -8f), new Vector3(0.08f, 0.24f, 0.08f), barkMat);

            // Carved bark head embedded in upper trunk + glowing eyes
            Vector3 headPos = new Vector3(0f, 1.32f, 0.20f);
            AddPart(p, "Head", GetBox(), headPos, new Vector3(8f, 0f, 0f), new Vector3(0.46f, 0.38f, 0.34f), barkMat);
            AddPart(p, "BarkBrow", GetWedge(), headPos + new Vector3(0f, 0.16f, 0.10f), new Vector3(14f, 0f, 0f), new Vector3(0.52f, 0.12f, 0.24f), barkMat);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.11f, 0.03f, 0.17f), Vector3.zero, new Vector3(0.08f, 0.065f, 0.06f), eyeMat);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.11f, 0.03f, 0.17f), Vector3.zero, new Vector3(0.08f, 0.065f, 0.06f), eyeMat);

            if (rank == 2) // Savage Treant: jagged dark deadwood boughs, fierce thorn crown & glowing blue-silver rune fissure
            {
                AddPart(p, "RuneCore", GetOcta(), new Vector3(0f, 0.96f, 0.32f), Vector3.zero, new Vector3(0.18f, 0.28f, 0.10f), MatSylArcaneGlow);
                AddPart(p, "ThornBoughL", GetCone6(), new Vector3(-0.42f, 1.56f, -0.04f), new Vector3(-16f, 0f, 38f), new Vector3(0.18f, 0.62f, 0.18f), MatSylDeadwood);
                AddPart(p, "ThornBoughR", GetCone6(), new Vector3(0.42f, 1.56f, -0.04f), new Vector3(-16f, 0f, -38f), new Vector3(0.18f, 0.62f, 0.18f), MatSylDeadwood);
                AddPart(p, "ThornCrestC", GetCone6(), new Vector3(0f, 1.62f, -0.02f), new Vector3(-12f, 0f, 0f), new Vector3(0.22f, 0.56f, 0.22f), canopyMat);
                AddPart(p, "ShoulderSpikeL", GetCone6(), new Vector3(-0.46f, 1.32f, 0.06f), new Vector3(12f, 0f, 52f), new Vector3(0.12f, 0.34f, 0.12f), MatSylSilverGrey);
                AddPart(p, "ShoulderSpikeR", GetCone6(), new Vector3(0.46f, 1.32f, 0.06f), new Vector3(12f, 0f, -52f), new Vector3(0.12f, 0.34f, 0.12f), MatSylSilverGrey);
                return 2.02f;
            }

            // Faceted foliage canopy (lush forest green on Treant, golden autumn ochre on Ancient Treant)
            AddPart(p, "CanopyCenter", GetLowSphere(), new Vector3(0f, 1.72f, -0.02f), Vector3.zero, new Vector3(0.96f, 0.56f, 0.86f), canopyMat);
            AddPart(p, "CanopyLeft", GetLowSphere(), new Vector3(-0.44f, 1.54f, 0.02f), Vector3.zero, new Vector3(0.62f, 0.44f, 0.58f), canopyMat);
            AddPart(p, "CanopyRight", GetLowSphere(), new Vector3(0.44f, 1.56f, -0.04f), Vector3.zero, new Vector3(0.60f, 0.44f, 0.56f), canopyMat);
            AddPart(p, "CanopyAccent", GetLowSphere(), new Vector3(0.12f, 1.84f, 0.14f), Vector3.zero, new Vector3(0.46f, 0.32f, 0.42f), accentMat);

            if (rank == 1) // Ancient Treant: broad mossy antler-branches bursting above golden autumn canopy
            {
                AddPart(p, "AncientBoughL", GetCone6(), new Vector3(-0.36f, 1.86f, 0.04f), new Vector3(6f, 0f, 34f), new Vector3(0.12f, 0.38f, 0.12f), barkMat);
                AddPart(p, "AncientBoughR", GetCone6(), new Vector3(0.36f, 1.86f, 0.04f), new Vector3(6f, 0f, -34f), new Vector3(0.12f, 0.38f, 0.12f), barkMat);
            }

            return 2.06f;
        }

        // ---------------------------------------------------------------------
        // TIER 7: Green Dragon (0) / Emerald Dragon (1) / Crystal Dragon (2) -- 2x2 Large, Flying
        // ---------------------------------------------------------------------
        private static float BuildSylvanTier7Dragon(Transform p, int rank)
        {
            Material bodyMat = (rank == 0) ? MatSylForestGreen : (rank == 1 ? MatSylSpringGreen : MatSylSlateBlue);
            Material bellyMat = (rank == 0) ? MatSylWhiteGold : (rank == 1 ? MatSylBrownYellow : MatSylSilverGrey);
            Material wingMat = (rank == 0) ? MatSylTurquoise : (rank == 1 ? MatSylWarmOchre : MatSylDarkBlue);
            Material hornMat = (rank == 0) ? MatSylWhiteGold : (rank == 1 ? MatGold : MatSylIceCrystal);
            Material eyeMat = (rank == 0) ? MatSylTurquoiseGlow : (rank == 1 ? MatSylSpringGlow : MatSylArcaneGlow);
            Material crestMat = (rank == 0) ? MatSylTurquoise : (rank == 1 ? MatSylBrownYellow : MatSylIceCrystal);

            float hoverY = 0.14f;
            AddDragonChassis(p, 1.0f, hoverY, bodyMat, bellyMat, wingMat, hornMat, eyeMat, crestMat, includeWings: true);

            if (rank == 1) // Emerald Dragon: golden-ochre neck ruff fins & gleaming emerald wing trim
            {
                AddPart(p, "EmeraldRuffL", GetWedge(), new Vector3(-0.18f, 1.44f + hoverY, 0.42f), new Vector3(-24f, -18f, 44f), new Vector3(0.08f, 0.28f, 0.20f), MatSylBrownYellow);
                AddPart(p, "EmeraldRuffR", GetWedge(), new Vector3(0.18f, 1.44f + hoverY, 0.42f), new Vector3(-24f, 18f, -44f), new Vector3(0.08f, 0.28f, 0.20f), MatSylBrownYellow);
                AddPart(p, "TailGem", GetOcta(), new Vector3(0f, 0.50f + hoverY, -0.94f), Vector3.zero, new Vector3(0.14f, 0.14f, 0.22f), MatSylSpringGlow);
            }
            else if (rank == 2) // Crystal Dragon: jagged faceted icy blue-grey crystal spires along neck, back, wings & tail
            {
                AddPart(p, "CrystalSpire1", GetCone6(), new Vector3(0f, 1.48f + hoverY, 0.24f), new Vector3(-26f, 0f, 0f), new Vector3(0.13f, 0.36f, 0.13f), MatSylIceCrystal);
                AddPart(p, "CrystalSpire2", GetCone6(), new Vector3(0f, 1.24f + hoverY, 0.08f), new Vector3(-32f, 0f, 0f), new Vector3(0.15f, 0.40f, 0.15f), MatSylIceCrystal);
                AddPart(p, "CrystalSpire3", GetCone6(), new Vector3(0f, 0.98f + hoverY, -0.14f), new Vector3(-38f, 0f, 0f), new Vector3(0.14f, 0.36f, 0.14f), MatSylIceCrystal);
                AddPart(p, "CrystalShoulderL", GetOcta(), new Vector3(-0.34f, 1.06f + hoverY, 0.14f), new Vector3(12f, 0f, 28f), new Vector3(0.18f, 0.32f, 0.18f), MatSylIceCrystal);
                AddPart(p, "CrystalShoulderR", GetOcta(), new Vector3(0.34f, 1.06f + hoverY, 0.14f), new Vector3(12f, 0f, -28f), new Vector3(0.18f, 0.32f, 0.18f), MatSylIceCrystal);
                AddPart(p, "CrystalWingPeakL", GetCone6(), new Vector3(-0.72f, 1.56f + hoverY, -0.04f), new Vector3(6f, 0f, 44f), new Vector3(0.10f, 0.30f, 0.10f), MatSylIceCrystal);
                AddPart(p, "CrystalWingPeakR", GetCone6(), new Vector3(0.72f, 1.56f + hoverY, -0.04f), new Vector3(6f, 0f, -44f), new Vector3(0.10f, 0.30f, 0.10f), MatSylIceCrystal);
                AddPart(p, "CrystalTailShard", GetOcta(), new Vector3(0f, 0.50f + hoverY, -0.96f), Vector3.zero, new Vector3(0.16f, 0.16f, 0.28f), MatSylIceCrystal);
            }

            return 1.98f;
        }
    }
}
