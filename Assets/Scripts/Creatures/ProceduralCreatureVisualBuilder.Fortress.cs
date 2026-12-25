using UnityEngine;

namespace HommClone.Creatures
{
    public static partial class ProceduralCreatureVisualBuilder
    {
        // =========================================================================
        // FORTRESS PALETTE (Base = Weathered Iron + Warm Copper + Brown Leather + Ginger Beard,
        //                   B = Dark Forge Bronze + Charcoal Iron + Fiery Ember/Crimson Runes,
        //                   C = White/Silver Beards + Gold + Royal Blue + Frost-Steel + White-Hot Core)
        // =========================================================================
        private static Material MatFrtIron => GetLit("Frt_Iron", new Color(0.45f, 0.46f, 0.49f), 0.44f, 0.56f);
        private static Material MatFrtCopper => GetLit("Frt_Copper", new Color(0.72f, 0.42f, 0.24f), 0.54f, 0.60f);
        private static Material MatFrtLeather => GetLit("Frt_Leather", new Color(0.40f, 0.25f, 0.14f), 0.16f, 0.04f);
        private static Material MatFrtGingerBeard => GetLit("Frt_GingerBeard", new Color(0.68f, 0.34f, 0.14f), 0.14f, 0.02f);
        private static Material MatFrtBrownBear => GetLit("Frt_BrownBear", new Color(0.36f, 0.22f, 0.12f), 0.14f, 0.02f);
        private static Material MatFrtMoltenRed => GetLit("Frt_MoltenRed", new Color(0.72f, 0.20f, 0.10f), 0.32f, 0.14f);
        private static Material MatFrtAmberRune => GetEmissive("Frt_AmberRune", new Color(0.98f, 0.66f, 0.16f), new Color(0.96f, 0.54f, 0.08f) * 1.30f, 0.52f, 0.08f);

        private static Material MatFrtDarkBronze => GetLit("Frt_DarkBronze", new Color(0.44f, 0.28f, 0.16f), 0.50f, 0.58f);
        private static Material MatFrtCharcoalIron => GetLit("Frt_CharcoalIron", new Color(0.18f, 0.17f, 0.20f), 0.46f, 0.60f);
        private static Material MatFrtSootBeard => GetLit("Frt_SootBeard", new Color(0.24f, 0.14f, 0.10f), 0.14f, 0.02f);
        private static Material MatFrtBlackBear => GetLit("Frt_BlackBear", new Color(0.11f, 0.11f, 0.13f), 0.18f, 0.04f);
        private static Material MatFrtCrimsonPaint => GetLit("Frt_CrimsonPaint", new Color(0.74f, 0.16f, 0.14f), 0.20f, 0.04f);
        private static Material MatFrtEmberGlow => GetEmissive("Frt_EmberGlow", new Color(1.00f, 0.46f, 0.08f), new Color(1.00f, 0.38f, 0.04f) * 1.55f, 0.55f, 0.08f);
        private static Material MatFrtVolcanicCrust => GetLit("Frt_VolcanicCrust", new Color(0.22f, 0.15f, 0.24f), 0.26f, 0.14f);

        private static Material MatFrtWhiteBeard => GetLit("Frt_WhiteBeard", new Color(0.92f, 0.93f, 0.96f), 0.20f, 0.02f);
        private static Material MatFrtRoyalBlue => GetLit("Frt_RoyalBlue", new Color(0.14f, 0.30f, 0.68f), 0.26f, 0.12f);
        private static Material MatFrtFrostSteel => GetLit("Frt_FrostSteel", new Color(0.74f, 0.80f, 0.88f), 0.68f, 0.76f);
        private static Material MatFrtWhiteBear => GetLit("Frt_WhiteBear", new Color(0.90f, 0.92f, 0.95f), 0.18f, 0.02f);
        private static Material MatFrtStormWhiteGlow => GetEmissive("Frt_StormWhiteGlow", new Color(0.72f, 0.94f, 1.00f), new Color(0.56f, 0.88f, 1.00f) * 1.55f, 0.64f, 0.12f);
        private static Material MatFrtObsidianPlate => GetLit("Frt_ObsidianPlate", new Color(0.10f, 0.10f, 0.13f), 0.54f, 0.60f);
        private static Material MatFrtWhiteHotGold => GetEmissive("Frt_WhiteHotGold", new Color(1.00f, 0.95f, 0.62f), new Color(1.00f, 0.86f, 0.32f) * 1.75f, 0.62f, 0.10f);

        private static float BuildFortressCreature(Transform p, int tier, int rank)
        {
            switch (tier)
            {
                case 1: return BuildFortressTier1Defender(p, rank);
                case 2: return BuildFortressTier2Spearwielder(p, rank);
                case 3: return BuildFortressTier3BearRider(p, rank);
                case 4: return BuildFortressTier4Brawler(p, rank);
                case 5: return BuildFortressTier5RunePriest(p, rank);
                case 6: return BuildFortressTier6Thane(p, rank);
                default: return BuildFortressTier7Dragon(p, rank);
            }
        }

        private static void GetFortressPalette(
            int rank,
            out Material armorMat,
            out Material trimMat,
            out Material clothMat,
            out Material beardMat,
            out Material glowMat)
        {
            if (rank == 1)
            {
                armorMat = MatFrtCharcoalIron;
                trimMat = MatFrtDarkBronze;
                clothMat = MatFrtCrimsonPaint;
                beardMat = MatFrtSootBeard;
                glowMat = MatFrtEmberGlow;
            }
            else if (rank == 2)
            {
                armorMat = MatFrtFrostSteel;
                trimMat = MatGold;
                clothMat = MatFrtRoyalBlue;
                beardMat = MatFrtWhiteBeard;
                glowMat = MatFrtStormWhiteGlow;
            }
            else
            {
                armorMat = MatFrtIron;
                trimMat = MatFrtCopper;
                clothMat = MatFrtLeather;
                beardMat = MatFrtGingerBeard;
                glowMat = MatFrtAmberRune;
            }
        }

        private static Vector3 AddStockyDwarfBody(
            Transform p,
            Material legMat,
            Material torsoMat,
            Material trimMat,
            Material skinMat,
            Material beardMat)
        {
            // Stocky, broad-shouldered dwarven proportions grounded at Y = 0
            AddPart(p, "BootL", GetBox(), new Vector3(-0.12f, 0.06f, 0.02f), Vector3.zero, new Vector3(0.14f, 0.12f, 0.19f), trimMat);
            AddPart(p, "BootR", GetBox(), new Vector3(0.12f, 0.06f, 0.02f), Vector3.zero, new Vector3(0.14f, 0.12f, 0.19f), trimMat);
            AddPart(p, "LegL", GetCyl6(), new Vector3(-0.12f, 0.22f, 0f), Vector3.zero, new Vector3(0.13f, 0.22f, 0.13f), legMat);
            AddPart(p, "LegR", GetCyl6(), new Vector3(0.12f, 0.22f, 0f), Vector3.zero, new Vector3(0.13f, 0.22f, 0.13f), legMat);
            AddPart(p, "MailSkirt", GetFrustum6(), new Vector3(0f, 0.26f, 0f), Vector3.zero, new Vector3(0.44f, 0.18f, 0.36f), legMat);
            AddPart(p, "Torso", GetBox(), new Vector3(0f, 0.54f, 0f), new Vector3(4f, 0f, 0f), new Vector3(0.42f, 0.36f, 0.29f), torsoMat);
            AddPart(p, "Belt", GetBox(), new Vector3(0f, 0.39f, 0.01f), Vector3.zero, new Vector3(0.44f, 0.08f, 0.31f), trimMat);
            AddPart(p, "PauldronL", GetLowSphere(), new Vector3(-0.26f, 0.68f, 0f), Vector3.zero, new Vector3(0.19f, 0.17f, 0.21f), trimMat);
            AddPart(p, "PauldronR", GetLowSphere(), new Vector3(0.26f, 0.68f, 0f), Vector3.zero, new Vector3(0.19f, 0.17f, 0.21f), trimMat);
            AddPart(p, "ArmL", GetCyl6(), new Vector3(-0.27f, 0.52f, 0.06f), new Vector3(26f, 0f, 12f), new Vector3(0.115f, 0.28f, 0.115f), torsoMat);
            AddPart(p, "ArmR", GetCyl6(), new Vector3(0.27f, 0.52f, 0.08f), new Vector3(34f, 0f, -12f), new Vector3(0.115f, 0.28f, 0.115f), torsoMat);

            Vector3 headPos = new Vector3(0f, 0.84f, 0.02f);
            AddPart(p, "Head", GetLowSphere(), headPos, Vector3.zero, new Vector3(0.22f, 0.22f, 0.22f), skinMat);
            AddDwarfBeard(p, headPos, 0.21f, 0.30f, beardMat, trimMat);
            return headPos;
        }

        // ---------------------------------------------------------------------
        // TIER 1: Defender (0) / Shieldguard (1) / Mountain Guard (2)
        // ---------------------------------------------------------------------
        private static float BuildFortressTier1Defender(Transform p, int rank)
        {
            GetFortressPalette(rank, out Material armorMat, out Material trimMat, out Material clothMat, out Material beardMat, out Material glowMat);
            Material shieldFaceMat = (rank == 0) ? MatWood : (rank == 1 ? MatFrtCharcoalIron : MatFrtRoyalBlue);
            Material helmMat = (rank == 2) ? MatGold : armorMat;

            Vector3 headPos = AddStockyDwarfBody(p, clothMat, armorMat, trimMat, MatSkin, beardMat);

            // Heavy dwarven helm + noseguard
            AddPart(p, "HelmCap", GetFrustum6(), headPos + new Vector3(0f, 0.03f, -0.01f), Vector3.zero, new Vector3(0.28f, 0.18f, 0.28f), helmMat);
            AddPart(p, "HelmRim", GetRing(), headPos + new Vector3(0f, 0.04f, 0f), Vector3.zero, new Vector3(0.26f, 0.26f, 0.26f), trimMat);
            AddPart(p, "NoseGuard", GetBox(), headPos + new Vector3(0f, 0.01f, 0.115f), Vector3.zero, new Vector3(0.04f, 0.10f, 0.04f), trimMat);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.048f, 0.02f, 0.102f), Vector3.zero, new Vector3(0.032f, 0.026f, 0.026f), glowMat);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.048f, 0.02f, 0.102f), Vector3.zero, new Vector3(0.032f, 0.026f, 0.026f), glowMat);

            // Prominent medieval round dwarven shield on left arm
            float shieldDiam = (rank == 0) ? 0.50f : 0.56f;
            AddRoundShield(p, "RoundShield", new Vector3(-0.30f, 0.50f, 0.24f), new Vector3(0f, -26f, 0f), shieldDiam, shieldFaceMat, trimMat, trimMat);

            // Short dwarven axe / battle-spear in right hand
            AddAxeOrHammer(p, "DefenderAxe", new Vector3(0.32f, 0.54f, 0.18f), new Vector3(26f, 0f, -8f), 0.72f, 0.68f, MatWood, armorMat, trimMat, isHammer: false, doubleBlade: rank >= 1);

            if (rank == 1) // Shieldguard: fiery ember shield rune + horned brow crest
            {
                AddPart(p, "ShieldRune", GetOcta(), new Vector3(-0.32f, 0.50f, 0.28f), Vector3.zero, new Vector3(0.11f, 0.14f, 0.06f), MatFrtEmberGlow);
                AddPart(p, "HelmCrest", GetWedge(), headPos + new Vector3(0f, 0.18f, 0f), Vector3.zero, new Vector3(0.06f, 0.12f, 0.22f), MatFrtEmberGlow);
            }
            else if (rank == 2) // Mountain Guard: royal-blue cloak + gold helm crest
            {
                AddPart(p, "RoyalCloak", GetWedge(), new Vector3(0f, 0.44f, -0.19f), new Vector3(-12f, 0f, 0f), new Vector3(0.46f, 0.56f, 0.10f), MatFrtRoyalBlue);
                AddPart(p, "HelmCrest", GetWedge(), headPos + new Vector3(0f, 0.19f, 0f), Vector3.zero, new Vector3(0.07f, 0.14f, 0.24f), MatGold);
            }

            return 1.06f;
        }

        // ---------------------------------------------------------------------
        // TIER 2: Spearwielder (0) / Skirmisher (1) / Harpooner (2)
        // ---------------------------------------------------------------------
        private static float BuildFortressTier2Spearwielder(Transform p, int rank)
        {
            GetFortressPalette(rank, out Material armorMat, out Material trimMat, out Material clothMat, out Material beardMat, out Material glowMat);
            Material tipMat = (rank == 0) ? MatFrtIron : (rank == 1 ? MatFrtEmberGlow : MatFrtFrostSteel);

            Vector3 headPos = AddStockyDwarfBody(p, clothMat, armorMat, trimMat, MatSkin, beardMat);
            AddPart(p, "HelmCap", GetFrustum6(), headPos + new Vector3(0f, 0.04f, -0.01f), new Vector3(-6f, 0f, 0f), new Vector3(0.26f, 0.14f, 0.26f), armorMat);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.048f, 0.02f, 0.102f), Vector3.zero, new Vector3(0.032f, 0.026f, 0.026f), glowMat);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.048f, 0.02f, 0.102f), Vector3.zero, new Vector3(0.032f, 0.026f, 0.026f), glowMat);

            // Small forearm buckler on left arm
            AddRoundShield(p, "Buckler", new Vector3(-0.30f, 0.52f, 0.18f), new Vector3(0f, -34f, 0f), 0.30f, clothMat, trimMat, armorMat);

            // Poised throwing spear / harpoon in right hand
            AddPart(p, "SpearShaft", GetCyl6(), new Vector3(0.32f, 0.64f, 0.18f), new Vector3(68f, 0f, -4f), new Vector3(0.045f, 1.12f, 0.045f), MatWood);
            AddPart(p, "SpearTip", GetCone6(), new Vector3(0.35f, 0.84f, 0.70f), new Vector3(68f, 0f, -4f), new Vector3(0.09f, 0.24f, 0.09f), tipMat);

            // Back quiver of spare throwing spears
            AddPart(p, "SpearQuiver", GetCyl6(), new Vector3(-0.08f, 0.56f, -0.19f), new Vector3(-16f, 0f, 18f), new Vector3(0.14f, 0.36f, 0.14f), clothMat);
            AddPart(p, "SpareSpear1", GetCyl6(), new Vector3(-0.14f, 0.78f, -0.24f), new Vector3(-16f, 0f, 18f), new Vector3(0.038f, 0.36f, 0.038f), MatWood);
            AddPart(p, "SpareSpear2", GetCyl6(), new Vector3(-0.06f, 0.80f, -0.22f), new Vector3(-14f, 0f, 12f), new Vector3(0.038f, 0.36f, 0.038f), MatWood);

            if (rank == 2) // Harpooner: barbed iron harpoon + rope coil at hip + royal-blue shoulder trim
            {
                AddPart(p, "HarpoonBarbL", GetCone6(), new Vector3(0.28f, 0.80f, 0.62f), new Vector3(-120f, 0f, 34f), new Vector3(0.055f, 0.16f, 0.055f), MatFrtFrostSteel);
                AddPart(p, "HarpoonBarbR", GetCone6(), new Vector3(0.42f, 0.80f, 0.62f), new Vector3(-120f, 0f, -34f), new Vector3(0.055f, 0.16f, 0.055f), MatFrtFrostSteel);
                AddPart(p, "RopeCoil", GetRing(), new Vector3(0.20f, 0.38f, 0.06f), new Vector3(0f, 90f, 14f), new Vector3(0.16f, 0.16f, 0.16f), MatHavenLinen);
            }

            return 1.06f;
        }

        // ---------------------------------------------------------------------
        // TIER 3: Bear Rider (0) / Blackbear Rider (1) / Whitebear Rider (2) -- 2x2 Large
        // ---------------------------------------------------------------------
        private static float BuildFortressTier3BearRider(Transform p, int rank)
        {
            GetFortressPalette(rank, out Material armorMat, out Material trimMat, out Material clothMat, out Material beardMat, out Material glowMat);
            Material bearMat = (rank == 0) ? MatFrtBrownBear : (rank == 1 ? MatFrtBlackBear : MatFrtWhiteBear);
            Material clawMat = (rank == 2) ? MatFrtFrostSteel : MatBone;

            // Thick-bodied muscular warbear grounded at Y = 0
            Vector3 neckTop = AddQuadrupedBody(
                p,
                bodyW: 0.66f,
                bodyH: 0.48f,
                bodyLen: 1.04f,
                legH: 0.40f,
                legThick: 0.21f,
                neckLen: 0.24f,
                neckPitchDeg: 52f,
                coatMat: bearMat,
                legMat: bearMat,
                hoofMat: clawMat,
                tailMat: bearMat,
                archedTail: false);

            // Muscular bear shoulder hump & armored war-saddle
            AddPart(p, "BearHump", GetLowSphere(), new Vector3(0f, 0.78f, 0.28f), Vector3.zero, new Vector3(0.68f, 0.40f, 0.46f), bearMat);
            AddPart(p, "Saddle", GetBox(), new Vector3(0f, 0.82f, -0.04f), Vector3.zero, new Vector3(0.70f, 0.20f, 0.56f), clothMat);
            AddPart(p, "BearChestGuard", GetShieldHeater(), new Vector3(0f, 0.62f, 0.56f), new Vector3(-12f, 0f, 0f), new Vector3(0.50f, 0.36f, 0.14f), armorMat);

            // Broad bear MountHead + rounded bear ears + snout + fierce eyes
            Vector3 mountHeadPos = neckTop + new Vector3(0f, -0.02f, 0.16f);
            AddPart(p, "MountHead", GetLowSphere(), mountHeadPos, Vector3.zero, new Vector3(0.36f, 0.32f, 0.36f), bearMat);
            AddPart(p, "BearSnout", GetBox(), mountHeadPos + new Vector3(0f, -0.05f, 0.18f), new Vector3(12f, 0f, 0f), new Vector3(0.20f, 0.15f, 0.18f), bearMat);
            AddPart(p, "EarL", GetLowSphere(), mountHeadPos + new Vector3(-0.14f, 0.14f, -0.02f), Vector3.zero, new Vector3(0.11f, 0.11f, 0.08f), bearMat);
            AddPart(p, "EarR", GetLowSphere(), mountHeadPos + new Vector3(0.14f, 0.14f, -0.02f), Vector3.zero, new Vector3(0.11f, 0.11f, 0.08f), bearMat);
            AddPart(p, "BearEyeL", GetOcta(), mountHeadPos + new Vector3(-0.09f, 0.04f, 0.16f), Vector3.zero, new Vector3(0.045f, 0.040f, 0.040f), glowMat);
            AddPart(p, "BearEyeR", GetOcta(), mountHeadPos + new Vector3(0.09f, 0.04f, 0.16f), Vector3.zero, new Vector3(0.045f, 0.040f, 0.040f), glowMat);
            if (rank >= 1)
            {
                AddPart(p, "BearBrowPlate", GetBox(), mountHeadPos + new Vector3(0f, 0.10f, 0.08f), new Vector3(16f, 0f, 0f), new Vector3(0.28f, 0.09f, 0.24f), trimMat);
            }

            // Heavy armored bearded dwarf rider ("RiderHelm" / "RiderTorso" / "RiderPauldronL/R" for RuntimePortraitStudio)
            AddPart(p, "RiderTorso", GetBox(), new Vector3(0f, 1.08f, -0.04f), new Vector3(8f, 0f, 0f), new Vector3(0.40f, 0.36f, 0.28f), armorMat);
            AddPart(p, "RiderPauldronL", GetLowSphere(), new Vector3(-0.26f, 1.22f, -0.04f), Vector3.zero, new Vector3(0.20f, 0.18f, 0.22f), trimMat);
            AddPart(p, "RiderPauldronR", GetLowSphere(), new Vector3(0.26f, 1.22f, -0.04f), Vector3.zero, new Vector3(0.20f, 0.18f, 0.22f), trimMat);
            Vector3 riderHeadPos = new Vector3(0f, 1.38f, -0.02f);
            AddPart(p, "RiderHelm", GetLowSphere(), riderHeadPos, Vector3.zero, new Vector3(0.24f, 0.24f, 0.24f), rank == 2 ? MatGold : armorMat);
            AddDwarfBeard(p, riderHeadPos, 0.22f, 0.28f, beardMat, trimMat);
            AddPart(p, "EyeL", GetOcta(), riderHeadPos + new Vector3(-0.05f, 0.01f, 0.115f), Vector3.zero, new Vector3(0.036f, 0.028f, 0.028f), glowMat);
            AddPart(p, "EyeR", GetOcta(), riderHeadPos + new Vector3(0.05f, 0.01f, 0.115f), Vector3.zero, new Vector3(0.036f, 0.028f, 0.028f), glowMat);
            if (rank == 2) // Whitebear Rider: royal-blue cloak + gold horned helm crest
            {
                AddPart(p, "RiderCloak", GetWedge(), new Vector3(0f, 0.98f, -0.24f), new Vector3(-24f, 0f, 0f), new Vector3(0.46f, 0.54f, 0.10f), MatFrtRoyalBlue);
                AddHornPair(p, "RiderHorn", riderHeadPos, 0.10f, 0.08f, 0f, 0.20f, 0.048f, 12f, 38f, MatGold);
            }

            // Stout dwarven warhammer held in right hand
            AddAxeOrHammer(p, "BearRiderHammer", new Vector3(0.32f, 1.18f, 0.18f), new Vector3(28f, 0f, -14f), 0.96f, 0.92f, MatWood, armorMat, trimMat, isHammer: true);

            return 1.60f;
        }

        // ---------------------------------------------------------------------
        // TIER 4: Brawler (0) / Berserker (1) / Battlerager (2) -- 1x1 Dual Punch-Daggers
        // ---------------------------------------------------------------------
        private static float BuildFortressTier4Brawler(Transform p, int rank)
        {
            GetFortressPalette(rank, out Material armorMat, out Material trimMat, out Material clothMat, out Material beardMat, out Material glowMat);
            Material skinMat = (rank == 1) ? MatFrtCrimsonPaint : MatSkin;
            Material torsoMat = (rank == 2) ? armorMat : skinMat;
            Material daggerMat = (rank == 0) ? MatFrtIron : (rank == 1 ? MatFrtEmberGlow : MatFrtFrostSteel);

            // Wide lunging stocky brawler stance grounded at Y = 0
            AddPart(p, "BootL", GetBox(), new Vector3(-0.16f, 0.06f, 0.05f), Vector3.zero, new Vector3(0.14f, 0.12f, 0.20f), clothMat);
            AddPart(p, "BootR", GetBox(), new Vector3(0.16f, 0.06f, -0.03f), Vector3.zero, new Vector3(0.14f, 0.12f, 0.20f), clothMat);
            AddPart(p, "LegL", GetCyl6(), new Vector3(-0.15f, 0.22f, 0.04f), new Vector3(12f, 0f, 8f), new Vector3(0.135f, 0.24f, 0.135f), clothMat);
            AddPart(p, "LegR", GetCyl6(), new Vector3(0.15f, 0.22f, -0.02f), new Vector3(-10f, 0f, -8f), new Vector3(0.135f, 0.24f, 0.135f), clothMat);
            AddPart(p, "Torso", GetBox(), new Vector3(0f, 0.56f, 0.02f), new Vector3(14f, 0f, 0f), new Vector3(0.44f, 0.38f, 0.28f), torsoMat);
            AddPart(p, "LeatherHarness", GetBox(), new Vector3(0f, 0.56f, 0.03f), new Vector3(14f, 0f, 34f), new Vector3(0.46f, 0.08f, 0.30f), clothMat);
            AddPart(p, "Belt", GetBox(), new Vector3(0f, 0.38f, 0.02f), Vector3.zero, new Vector3(0.44f, 0.09f, 0.30f), trimMat);

            // Aggressive hunched brawler arms thrusting forward
            AddPart(p, "ArmL", GetCyl6(), new Vector3(-0.29f, 0.56f, 0.10f), new Vector3(48f, 0f, 22f), new Vector3(0.13f, 0.30f, 0.13f), skinMat);
            AddPart(p, "ArmR", GetCyl6(), new Vector3(0.29f, 0.56f, 0.10f), new Vector3(48f, 0f, -22f), new Vector3(0.13f, 0.30f, 0.13f), skinMat);
            AddPart(p, "GauntletL", GetBox(), new Vector3(-0.33f, 0.48f, 0.24f), new Vector3(12f, 0f, 10f), new Vector3(0.15f, 0.14f, 0.16f), rank == 2 ? MatFrtFrostSteel : clothMat);
            AddPart(p, "GauntletR", GetBox(), new Vector3(0.33f, 0.48f, 0.24f), new Vector3(12f, 0f, -10f), new Vector3(0.15f, 0.14f, 0.16f), rank == 2 ? MatFrtFrostSteel : clothMat);

            // Dual punch-daggers protruding cleanly from both gauntlets
            AddPart(p, "DaggerPunchL", GetCone6(), new Vector3(-0.34f, 0.48f, 0.30f), new Vector3(84f, -8f, 0f), new Vector3(0.09f, 0.34f, 0.05f), daggerMat);
            AddPart(p, "DaggerPunchR", GetCone6(), new Vector3(0.34f, 0.48f, 0.30f), new Vector3(84f, 8f, 0f), new Vector3(0.09f, 0.34f, 0.05f), daggerMat);

            // Head + rich dwarven beard + fierce eyes
            Vector3 headPos = new Vector3(0f, 0.86f, 0.06f);
            AddPart(p, "Head", GetLowSphere(), headPos, Vector3.zero, new Vector3(0.22f, 0.22f, 0.22f), skinMat);
            AddDwarfBeard(p, headPos, 0.22f, 0.30f, beardMat, trimMat);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.048f, 0.02f, 0.102f), Vector3.zero, new Vector3(0.036f, 0.028f, 0.028f), glowMat);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.048f, 0.02f, 0.102f), Vector3.zero, new Vector3(0.036f, 0.028f, 0.028f), glowMat);

            if (rank == 0) // Brawler: spiky ginger mohawk crest
            {
                AddPart(p, "Mohawk", GetWedge(), headPos + new Vector3(0f, 0.14f, -0.02f), new Vector3(-10f, 0f, 0f), new Vector3(0.08f, 0.18f, 0.24f), MatFrtGingerBeard);
                return 1.08f;
            }
            if (rank == 1) // Berserker: wild fiery crest + spiked iron shoulder straps
            {
                AddPart(p, "BerserkCrest", GetWedge(), headPos + new Vector3(0f, 0.16f, -0.02f), new Vector3(-14f, 0f, 0f), new Vector3(0.10f, 0.22f, 0.26f), MatFrtEmberGlow);
                AddPart(p, "ShoulderSpikeL", GetCone6(), new Vector3(-0.26f, 0.72f, 0.04f), new Vector3(0f, 0f, 32f), new Vector3(0.08f, 0.18f, 0.08f), MatFrtCharcoalIron);
                AddPart(p, "ShoulderSpikeR", GetCone6(), new Vector3(0.26f, 0.72f, 0.04f), new Vector3(0f, 0f, -32f), new Vector3(0.08f, 0.18f, 0.08f), MatFrtCharcoalIron);
                return 1.12f;
            }

            // Battlerager (Rank 2): horned gold helm + heavy royal-blue/frost-steel pauldrons
            AddPart(p, "HelmCap", GetFrustum6(), headPos + new Vector3(0f, 0.03f, -0.01f), Vector3.zero, new Vector3(0.28f, 0.18f, 0.28f), MatGold);
            AddHornPair(p, "RagerHorn", headPos, 0.11f, 0.08f, 0f, 0.24f, 0.052f, 14f, 44f, MatGold);
            AddPart(p, "PauldronL", GetLowSphere(), new Vector3(-0.28f, 0.70f, 0.02f), Vector3.zero, new Vector3(0.22f, 0.20f, 0.24f), MatFrtRoyalBlue);
            AddPart(p, "PauldronR", GetLowSphere(), new Vector3(0.28f, 0.70f, 0.02f), Vector3.zero, new Vector3(0.22f, 0.20f, 0.24f), MatFrtRoyalBlue);
            return 1.14f;
        }

        // ---------------------------------------------------------------------
        // TIER 5: Rune Priest (0) / Rune Patriarch (1) / Rune Keeper (2) -- 1x1 Forged Runic Caster
        // ---------------------------------------------------------------------
        private static float BuildFortressTier5RunePriest(Transform p, int rank)
        {
            GetFortressPalette(rank, out Material armorMat, out Material trimMat, out Material clothMat, out Material beardMat, out Material glowMat);
            Material coatMat = (rank == 0) ? MatFrtLeather : (rank == 1 ? MatFrtCharcoalIron : MatFrtRoyalBlue);
            Material staffStoneMat = (rank == 2) ? MatFrtFrostSteel : MatDarkStone;

            // Broad armored dwarven fortress caster coat grounded at Y = 0
            AddPart(p, "ArmoredRobe", GetFrustum6(), new Vector3(0f, 0.0f, 0f), Vector3.zero, new Vector3(0.54f, 0.44f, 0.46f), coatMat);
            AddPart(p, "RuneApron", GetBox(), new Vector3(0f, 0.34f, 0.20f), Vector3.zero, new Vector3(0.22f, 0.46f, 0.05f), trimMat);
            AddPart(p, "Torso", GetBox(), new Vector3(0f, 0.60f, 0f), Vector3.zero, new Vector3(0.46f, 0.36f, 0.32f), armorMat);
            AddPart(p, "StoneMantle", GetFrustum6(), new Vector3(0f, 0.68f, 0f), Vector3.zero, new Vector3(0.62f, 0.18f, 0.46f), trimMat);
            AddPart(p, "RuneShoulderL", GetBox(), new Vector3(-0.30f, 0.78f, 0.04f), new Vector3(0f, 0f, 18f), new Vector3(0.14f, 0.16f, 0.20f), glowMat);
            AddPart(p, "RuneShoulderR", GetBox(), new Vector3(0.30f, 0.78f, 0.04f), new Vector3(0f, 0f, -18f), new Vector3(0.14f, 0.16f, 0.20f), glowMat);

            AddPart(p, "ArmL", GetCyl6(), new Vector3(-0.29f, 0.56f, 0.08f), new Vector3(36f, 0f, 16f), new Vector3(0.12f, 0.30f, 0.12f), coatMat);
            AddPart(p, "ArmR", GetCyl6(), new Vector3(0.29f, 0.56f, 0.12f), new Vector3(44f, 0f, -12f), new Vector3(0.12f, 0.30f, 0.12f), coatMat);

            // Hooded/armored bearded dwarf caster Head
            Vector3 headPos = new Vector3(0f, 0.90f, 0.02f);
            AddPart(p, "Head", GetLowSphere(), headPos, Vector3.zero, new Vector3(0.22f, 0.23f, 0.22f), MatSkin);
            AddDwarfBeard(p, headPos, 0.24f, 0.38f, beardMat, trimMat);
            AddPart(p, "RuneHood", GetFrustum6(), headPos + new Vector3(0f, -0.02f, -0.02f), new Vector3(6f, 0f, 0f), new Vector3(0.34f, 0.28f, 0.34f), coatMat);
            AddPart(p, "HoodMetalRim", GetRing(), headPos + new Vector3(0f, 0.02f, 0.04f), new Vector3(84f, 0f, 0f), new Vector3(0.30f, 0.30f, 0.30f), trimMat);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.048f, 0.02f, 0.105f), Vector3.zero, new Vector3(0.036f, 0.028f, 0.028f), glowMat);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.048f, 0.02f, 0.105f), Vector3.zero, new Vector3(0.036f, 0.028f, 0.028f), glowMat);

            // Thick forged iron-and-stone runic staff topped with glowing carved runic brazier/tablet
            AddPart(p, "RuneStaffShaft", GetCyl6(), new Vector3(0.35f, 0.66f, 0.20f), new Vector3(12f, 0f, -6f), new Vector3(0.085f, 1.24f, 0.085f), staffStoneMat);
            AddPart(p, "RuneStaffTablet", GetBox(), new Vector3(0.40f, 1.26f, 0.33f), new Vector3(12f, 0f, -6f), new Vector3(0.22f, 0.26f, 0.12f), trimMat);
            AddPart(p, "RuneStaffCore", GetOcta(), new Vector3(0.40f, 1.28f, 0.37f), Vector3.zero, new Vector3(0.15f, 0.20f, 0.12f), glowMat);

            if (rank == 1) // Rune Patriarch: roaring ember brazier top
            {
                AddFlameOrFumePlume(p, "PatriarchFlame", new Vector3(0.41f, 1.38f, 0.35f), 0.56f, 3, MatFrtEmberGlow, MatFrtWhiteHotGold, isSmokeFume: false);
            }

            return 1.46f;
        }

        // ---------------------------------------------------------------------
        // TIER 6: Thane (0) / Flame Lord (1) / Thunder Thane (2) -- 2x2 Large Towering Giant Rune-Warrior
        // ---------------------------------------------------------------------
        private static float BuildFortressTier6Thane(Transform p, int rank)
        {
            GetFortressPalette(rank, out Material armorMat, out Material trimMat, out Material clothMat, out Material beardMat, out Material glowMat);
            Material hammerHeadMat = (rank == 0) ? MatFrtIron : (rank == 1 ? MatFrtEmberGlow : MatFrtStormWhiteGlow);

            float hoverY = 0.14f;

            // Floating elemental lift rune ring near ground (grounds visually while conveying Flying status)
            AddPart(p, "RuneLiftRing", GetRing(), new Vector3(0f, 0.04f, 0f), Vector3.zero, new Vector3(0.86f, 0.86f, 0.86f), glowMat);

            // Towering, massive dwarven giant body
            AddPart(p, "BootL", GetBox(), new Vector3(-0.22f, hoverY + 0.10f, 0.02f), Vector3.zero, new Vector3(0.24f, 0.20f, 0.30f), trimMat);
            AddPart(p, "BootR", GetBox(), new Vector3(0.22f, hoverY + 0.10f, 0.02f), Vector3.zero, new Vector3(0.24f, 0.20f, 0.30f), trimMat);
            AddPart(p, "LegL", GetCyl6(), new Vector3(-0.22f, hoverY + 0.38f, 0f), Vector3.zero, new Vector3(0.22f, 0.44f, 0.23f), armorMat);
            AddPart(p, "LegR", GetCyl6(), new Vector3(0.22f, hoverY + 0.38f, 0f), Vector3.zero, new Vector3(0.22f, 0.44f, 0.23f), armorMat);
            AddPart(p, "WarKilt", GetFrustum6(), new Vector3(0f, hoverY + 0.48f, 0f), Vector3.zero, new Vector3(0.72f, 0.34f, 0.56f), clothMat);
            AddPart(p, "Torso", GetBox(), new Vector3(0f, hoverY + 1.00f, 0.02f), new Vector3(6f, 0f, 0f), new Vector3(0.76f, 0.58f, 0.46f), armorMat);
            AddPart(p, "ChestRune", GetOcta(), new Vector3(0f, hoverY + 1.02f, 0.26f), Vector3.zero, new Vector3(0.20f, 0.26f, 0.08f), glowMat);
            AddPart(p, "WarCloak", GetWedge(), new Vector3(0f, hoverY + 0.78f, -0.28f), new Vector3(-12f, 0f, 0f), new Vector3(0.72f, 1.00f, 0.12f), clothMat);

            // Oversized carved giant pauldrons & muscular armored arms
            AddPart(p, "PauldronL", GetLowSphere(), new Vector3(-0.48f, hoverY + 1.24f, 0.02f), Vector3.zero, new Vector3(0.36f, 0.32f, 0.36f), trimMat);
            AddPart(p, "PauldronR", GetLowSphere(), new Vector3(0.48f, hoverY + 1.24f, 0.02f), Vector3.zero, new Vector3(0.36f, 0.32f, 0.36f), trimMat);
            AddPart(p, "ArmL", GetCyl6(), new Vector3(-0.48f, hoverY + 0.94f, 0.10f), new Vector3(32f, 0f, 14f), new Vector3(0.20f, 0.52f, 0.20f), armorMat);
            AddPart(p, "ArmR", GetCyl6(), new Vector3(0.48f, hoverY + 0.94f, 0.14f), new Vector3(38f, 0f, -14f), new Vector3(0.20f, 0.52f, 0.20f), armorMat);

            // Giant bearded rune-warrior Head + grand horned crown helm
            Vector3 headPos = new Vector3(0f, hoverY + 1.48f, 0.04f);
            AddPart(p, "Head", GetLowSphere(), headPos, Vector3.zero, new Vector3(0.30f, 0.32f, 0.30f), MatSkin);
            AddDwarfBeard(p, headPos, 0.32f, 0.48f, beardMat, trimMat);
            AddPart(p, "HelmCap", GetFrustum6(), headPos + new Vector3(0f, 0.04f, -0.02f), Vector3.zero, new Vector3(0.38f, 0.24f, 0.38f), rank == 2 ? MatGold : armorMat);
            AddHornPair(p, "ThaneHorn", headPos, 0.15f, 0.12f, 0f, 0.34f, 0.075f, 10f, 44f, trimMat);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.07f, 0.02f, 0.145f), Vector3.zero, new Vector3(0.055f, 0.044f, 0.044f), glowMat);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.07f, 0.02f, 0.145f), Vector3.zero, new Vector3(0.055f, 0.044f, 0.044f), glowMat);

            // Huge two-handed dwarven warhammer
            AddAxeOrHammer(p, "ThaneHammer", new Vector3(0.54f, hoverY + 1.06f, 0.28f), new Vector3(18f, 0f, -10f), 1.66f, 1.32f, MatWood, hammerHeadMat, trimMat, isHammer: true);

            if (rank == 1) // Flame Lord: roaring fiery orange flame aura on shoulders & helm
            {
                AddFlameOrFumePlume(p, "FlameLordL", new Vector3(-0.48f, hoverY + 1.40f, 0.02f), 0.85f, 3, MatFrtEmberGlow, MatFrtWhiteHotGold, isSmokeFume: false);
                AddFlameOrFumePlume(p, "FlameLordR", new Vector3(0.48f, hoverY + 1.40f, 0.02f), 0.85f, 3, MatFrtEmberGlow, MatFrtWhiteHotGold, isSmokeFume: false);
                AddFlameOrFumePlume(p, "FlameLordCrown", headPos + new Vector3(0f, 0.24f, -0.02f), 0.72f, 3, MatFrtEmberGlow, MatFrtWhiteHotGold, isSmokeFume: false);
            }
            else if (rank == 2) // Thunder Thane: crackling blue-white lightning arcs around shoulders & helm
            {
                AddPart(p, "StormArcL", GetRing(), new Vector3(-0.52f, hoverY + 1.42f, 0.02f), new Vector3(24f, 0f, 32f), new Vector3(0.44f, 0.44f, 0.44f), MatFrtStormWhiteGlow);
                AddPart(p, "StormArcR", GetRing(), new Vector3(0.52f, hoverY + 1.42f, 0.02f), new Vector3(24f, 0f, -32f), new Vector3(0.44f, 0.44f, 0.44f), MatFrtStormWhiteGlow);
                AddPart(p, "ThunderHalo", GetRing(), headPos + new Vector3(0f, 0.10f, -0.14f), new Vector3(88f, 0f, 0f), new Vector3(0.68f, 0.68f, 0.68f), MatFrtStormWhiteGlow);
            }

            return 2.08f;
        }

        // ---------------------------------------------------------------------
        // TIER 7: Fire Dragon (0) / Magma Dragon (1) / Lava Dragon (2) -- 2x2 Large, Wingless Bipedal Drake
        // ---------------------------------------------------------------------
        private static float BuildFortressTier7Dragon(Transform p, int rank)
        {
            Material bodyMat = (rank == 0) ? MatFrtMoltenRed : (rank == 1 ? MatFrtVolcanicCrust : MatFrtObsidianPlate);
            Material bellyMat = (rank == 0) ? MatFrtAmberRune : (rank == 1 ? MatFrtEmberGlow : MatFrtWhiteHotGold);
            Material spineMat = (rank == 0) ? MatFrtEmberGlow : (rank == 1 ? MatFrtEmberGlow : MatFrtWhiteHotGold);
            Material hornMat = (rank == 0) ? MatFrtCopper : (rank == 1 ? MatFrtDarkBronze : MatFrtObsidianPlate);
            Material eyeMat = (rank == 2) ? MatFrtWhiteHotGold : MatFrtEmberGlow;

            // Thick muscular bipedal hind legs & wide clawed feet grounded strictly at Y = 0
            AddPart(p, "FootL", GetBox(), new Vector3(-0.32f, 0.08f, 0.10f), Vector3.zero, new Vector3(0.28f, 0.16f, 0.38f), bodyMat);
            AddPart(p, "FootR", GetBox(), new Vector3(0.32f, 0.08f, 0.10f), Vector3.zero, new Vector3(0.28f, 0.16f, 0.38f), bodyMat);
            AddPart(p, "HindShinL", GetCyl6(), new Vector3(-0.32f, 0.34f, -0.02f), new Vector3(-16f, 0f, 0f), new Vector3(0.24f, 0.44f, 0.26f), bodyMat);
            AddPart(p, "HindShinR", GetCyl6(), new Vector3(0.32f, 0.34f, -0.02f), new Vector3(-16f, 0f, 0f), new Vector3(0.24f, 0.44f, 0.26f), bodyMat);
            AddPart(p, "HindThighL", GetLowSphere(), new Vector3(-0.34f, 0.64f, -0.04f), Vector3.zero, new Vector3(0.36f, 0.42f, 0.42f), bodyMat);
            AddPart(p, "HindThighR", GetLowSphere(), new Vector3(0.34f, 0.64f, -0.04f), Vector3.zero, new Vector3(0.36f, 0.42f, 0.42f), bodyMat);

            // Heavy counterbalancing armored tail sweeping behind (-Z)
            AddPart(p, "Tail1", GetCyl6(), new Vector3(0f, 0.46f, -0.44f), new Vector3(68f, 0f, 0f), new Vector3(0.34f, 0.56f, 0.34f), bodyMat);
            AddPart(p, "Tail2", GetCyl6(), new Vector3(0f, 0.26f, -0.84f), new Vector3(84f, 0f, 0f), new Vector3(0.24f, 0.48f, 0.24f), bodyMat);
            AddPart(p, "TailTip", GetCone6(), new Vector3(0f, 0.20f, -1.10f), new Vector3(-86f, 0f, 0f), new Vector3(0.18f, 0.40f, 0.18f), spineMat);

            // Hunched broad upright volcanic torso + glowing molten core/belly plates (NO WINGS)
            AddPart(p, "DrakePelvis", GetLowSphere(), new Vector3(0f, 0.70f, -0.04f), Vector3.zero, new Vector3(0.72f, 0.50f, 0.64f), bodyMat);
            AddPart(p, "DrakeTorso", GetLowSphere(), new Vector3(0f, 1.12f, 0.08f), new Vector3(16f, 0f, 0f), new Vector3(0.76f, 0.68f, 0.66f), bodyMat);
            AddPart(p, "MoltenBelly", GetBox(), new Vector3(0f, 0.98f, 0.34f), new Vector3(16f, 0f, 0f), new Vector3(0.42f, 0.60f, 0.18f), bellyMat);

            // Hunched muscular clawed forelimbs
            AddPart(p, "ForeArmL", GetCyl6(), new Vector3(-0.44f, 1.02f, 0.32f), new Vector3(-54f, 0f, -5f), new Vector3(0.18f, 0.46f, 0.18f), bodyMat);
            AddPart(p, "ForeArmR", GetCyl6(), new Vector3(0.44f, 1.02f, 0.32f), new Vector3(-54f, 0f, 5f), new Vector3(0.18f, 0.46f, 0.18f), bodyMat);
            AddPart(p, "ForeClawL", GetCone6(), new Vector3(-0.46f, 0.86f, 0.54f), new Vector3(88f, 0f, 8f), new Vector3(0.12f, 0.22f, 0.12f), spineMat);
            AddPart(p, "ForeClawR", GetCone6(), new Vector3(0.46f, 0.86f, 0.54f), new Vector3(88f, 0f, -8f), new Vector3(0.12f, 0.22f, 0.12f), spineMat);

            // Thick arched volcanic neck + canonical DragonSkull / DragonJaw / DragonHornL/R / EyeL/R
            AddPart(p, "Neck1", GetCyl6(), new Vector3(0f, 1.44f, 0.22f), new Vector3(22f, 0f, 0f), new Vector3(0.32f, 0.38f, 0.32f), bodyMat);
            AddPart(p, "Neck2", GetCyl6(), new Vector3(0f, 1.66f, 0.34f), new Vector3(36f, 0f, 0f), new Vector3(0.28f, 0.32f, 0.28f), bodyMat);
            AddPart(p, "DragonSkull", GetBox(), new Vector3(0f, 1.78f, 0.54f), new Vector3(14f, 0f, 0f), new Vector3(0.36f, 0.26f, 0.52f), bodyMat);
            AddPart(p, "DragonJaw", GetBox(), new Vector3(0f, 1.63f, 0.56f), new Vector3(34f, 0f, 0f), new Vector3(0.28f, 0.12f, 0.42f), bellyMat);
            AddPart(p, "DragonHornL", GetCone6(), new Vector3(-0.17f, 1.90f, 0.36f), new Vector3(-42f, 0f, 26f), new Vector3(0.11f, 0.40f, 0.11f), hornMat);
            AddPart(p, "DragonHornR", GetCone6(), new Vector3(0.17f, 1.90f, 0.36f), new Vector3(-42f, 0f, -26f), new Vector3(0.11f, 0.40f, 0.11f), hornMat);
            AddPart(p, "EyeL", GetOcta(), new Vector3(-0.12f, 1.82f, 0.68f), Vector3.zero, new Vector3(0.08f, 0.068f, 0.068f), eyeMat);
            AddPart(p, "EyeR", GetOcta(), new Vector3(0.12f, 1.82f, 0.68f), Vector3.zero, new Vector3(0.08f, 0.068f, 0.068f), eyeMat);

            // Jagged dorsal lava-crystal spines down neck, back & tail
            for (int i = 0; i < 6; i++)
            {
                float t = i / 5f;
                float sy = Mathf.Lerp(0.54f, 1.70f, t);
                float sz = Mathf.Lerp(-0.68f, 0.22f, t);
                float sh = (i == 3 || i == 4) ? 0.38f : 0.26f;
                AddPart(p, "DorsalSpine_" + i, GetCone6(), new Vector3(0f, sy, sz), new Vector3(-36f, 0f, 0f), new Vector3(0.13f, sh, 0.13f), spineMat);
            }

            if (rank == 1) // Magma Dragon: glowing magma crust fissures across shoulders & ribs
            {
                AddPart(p, "MagmaFissureL", GetBox(), new Vector3(-0.36f, 1.24f, 0.10f), new Vector3(16f, 0f, 24f), new Vector3(0.16f, 0.32f, 0.16f), MatFrtEmberGlow);
                AddPart(p, "MagmaFissureR", GetBox(), new Vector3(0.36f, 1.24f, 0.10f), new Vector3(16f, 0f, -24f), new Vector3(0.16f, 0.32f, 0.16f), MatFrtEmberGlow);
            }
            else if (rank == 2) // Lava Dragon: jagged obsidian shoulder plates + bright white-hot molten gold core
            {
                AddPart(p, "ObsidianShoulderL", GetWedge(), new Vector3(-0.44f, 1.38f, 0.08f), new Vector3(12f, 0f, 34f), new Vector3(0.28f, 0.26f, 0.36f), MatFrtObsidianPlate);
                AddPart(p, "ObsidianShoulderR", GetWedge(), new Vector3(0.44f, 1.38f, 0.08f), new Vector3(12f, 0f, -34f), new Vector3(0.28f, 0.26f, 0.36f), MatFrtObsidianPlate);
                AddPart(p, "WhiteHotCore", GetOcta(), new Vector3(0f, 1.14f, 0.42f), Vector3.zero, new Vector3(0.30f, 0.38f, 0.16f), MatFrtWhiteHotGold);
            }

            return 2.12f;
        }
    }
}
