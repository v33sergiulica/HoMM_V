using UnityEngine;

namespace HommClone.Creatures
{
    public static partial class ProceduralCreatureVisualBuilder
    {
        // =========================================================================
        // INFERNO PALETTE (Base = Rose-Red/Warm Brown, B = Fiery Crimson + Orange Flame,
        //                  C = Charcoal-Black + Dark Fumes + Pale-Steel Contrast)
        // =========================================================================
        private static Material MatInfBaseHide => GetLit("Inf_BaseHide", new Color(0.62f, 0.34f, 0.28f), 0.18f, 0.04f);
        private static Material MatInfBaseBrown => GetLit("Inf_BaseBrown", new Color(0.46f, 0.27f, 0.20f), 0.16f, 0.04f);
        private static Material MatInfMutedIron => GetLit("Inf_MutedIron", new Color(0.42f, 0.41f, 0.43f), 0.38f, 0.46f);
        private static Material MatInfDullEmber => GetEmissive("Inf_DullEmber", new Color(0.76f, 0.32f, 0.14f), new Color(0.68f, 0.24f, 0.08f) * 0.65f, 0.35f, 0.05f);

        private static Material MatInfCrimsonHide => GetLit("Inf_CrimsonHide", new Color(0.76f, 0.14f, 0.11f), 0.24f, 0.06f);
        private static Material MatInfDarkRedArmor => GetLit("Inf_DarkRedArmor", new Color(0.36f, 0.08f, 0.09f), 0.46f, 0.52f);
        private static Material MatInfBlazeOrange => GetEmissive("Inf_BlazeOrange", new Color(1.00f, 0.48f, 0.08f), new Color(1.00f, 0.42f, 0.05f) * 1.45f, 0.50f, 0.10f);
        private static Material MatInfBlazeCore => GetEmissive("Inf_BlazeCore", new Color(1.00f, 0.86f, 0.32f), new Color(1.00f, 0.72f, 0.18f) * 1.65f, 0.55f, 0.05f);

        private static Material MatInfCharcoalHide => GetLit("Inf_CharcoalHide", new Color(0.14f, 0.13f, 0.15f), 0.24f, 0.14f);
        private static Material MatInfObsidianArmor => GetLit("Inf_ObsidianArmor", new Color(0.11f, 0.11f, 0.14f), 0.52f, 0.62f);
        private static Material MatInfPaleSteel => GetLit("Inf_PaleSteel", new Color(0.78f, 0.80f, 0.85f), 0.68f, 0.72f);
        private static Material MatInfPaleAshSkin => GetLit("Inf_PaleAshSkin", new Color(0.72f, 0.68f, 0.70f), 0.22f, 0.02f);
        private static Material MatInfBlackFume => GetLit("Inf_BlackFume", new Color(0.08f, 0.07f, 0.09f), 0.10f, 0.02f);
        private static Material MatInfSmolderAsh => GetEmissive("Inf_SmolderAsh", new Color(0.28f, 0.20f, 0.22f), new Color(0.42f, 0.14f, 0.14f) * 0.55f, 0.18f, 0.04f);

        private static float BuildInfernoCreature(Transform p, int tier, int rank)
        {
            switch (tier)
            {
                case 1: return BuildInfernoTier1Imp(p, rank);
                case 2: return BuildInfernoTier2HornedDemon(p, rank);
                case 3: return BuildInfernoTier3Hound(p, rank);
                case 4: return BuildInfernoTier4Succubus(p, rank);
                case 5: return BuildInfernoTier5Charger(p, rank);
                case 6: return BuildInfernoTier6PitLord(p, rank);
                default: return BuildInfernoTier7Devil(p, rank);
            }
        }

        private static void GetInfernoPalette(
            int rank,
            out Material hideMat,
            out Material armorMat,
            out Material hornMat,
            out Material eyeMat)
        {
            if (rank == 1)
            {
                hideMat = MatInfCrimsonHide;
                armorMat = MatInfDarkRedArmor;
                hornMat = MatGold;
                eyeMat = MatInfBlazeCore;
            }
            else if (rank == 2)
            {
                hideMat = MatInfCharcoalHide;
                armorMat = MatInfObsidianArmor;
                hornMat = MatInfPaleSteel;
                eyeMat = MatInfSmolderAsh;
            }
            else
            {
                hideMat = MatInfBaseHide;
                armorMat = MatInfMutedIron;
                hornMat = MatInfBaseBrown;
                eyeMat = MatInfDullEmber;
            }
        }

        // ---------------------------------------------------------------------
        // TIER 1: Imp (0) / Familiar (1) / Vermin (2)
        // ---------------------------------------------------------------------
        private static float BuildInfernoTier1Imp(Transform p, int rank)
        {
            GetInfernoPalette(rank, out Material hideMat, out Material armorMat, out Material hornMat, out Material eyeMat);
            Material wingMat = (rank == 0) ? MatInfBaseBrown : (rank == 1 ? MatInfDarkRedArmor : MatInfBlackFume);

            // Small hunched imp body grounded at Y = 0
            AddPart(p, "LegL", GetCyl6(), new Vector3(-0.08f, 0.15f, -0.02f), new Vector3(-12f, 0f, 6f), new Vector3(0.085f, 0.30f, 0.085f), hideMat);
            AddPart(p, "LegR", GetCyl6(), new Vector3(0.08f, 0.15f, -0.02f), new Vector3(-12f, 0f, -6f), new Vector3(0.085f, 0.30f, 0.085f), hideMat);
            AddPart(p, "Torso", GetLowSphere(), new Vector3(0f, 0.42f, 0.03f), new Vector3(22f, 0f, 0f), new Vector3(0.28f, 0.32f, 0.24f), hideMat);
            AddPart(p, "LoinCloth", GetBox(), new Vector3(0f, 0.29f, 0.04f), Vector3.zero, new Vector3(0.20f, 0.14f, 0.18f), armorMat);

            // Long clawed imp arms reaching forward
            AddPart(p, "ArmL", GetCyl6(), new Vector3(-0.19f, 0.40f, 0.12f), new Vector3(42f, 0f, 14f), new Vector3(0.07f, 0.30f, 0.07f), hideMat);
            AddPart(p, "ArmR", GetCyl6(), new Vector3(0.19f, 0.40f, 0.12f), new Vector3(42f, 0f, -14f), new Vector3(0.07f, 0.30f, 0.07f), hideMat);
            AddPart(p, "ClawL", GetCone6(), new Vector3(-0.21f, 0.30f, 0.24f), new Vector3(84f, 0f, 12f), new Vector3(0.06f, 0.11f, 0.06f), hornMat);
            AddPart(p, "ClawR", GetCone6(), new Vector3(0.21f, 0.30f, 0.24f), new Vector3(84f, 0f, -12f), new Vector3(0.06f, 0.11f, 0.06f), hornMat);

            // Imp head with oversized pointed ears & stubby curved horns
            Vector3 headPos = new Vector3(0f, 0.68f, 0.10f);
            AddPart(p, "Head", GetLowSphere(), headPos, new Vector3(12f, 0f, 0f), new Vector3(0.24f, 0.22f, 0.24f), hideMat);
            AddPart(p, "EarL", GetCone6(), headPos + new Vector3(-0.14f, 0.02f, -0.02f), new Vector3(-10f, 0f, 76f), new Vector3(0.07f, 0.22f, 0.06f), hideMat);
            AddPart(p, "EarR", GetCone6(), headPos + new Vector3(0.14f, 0.02f, -0.02f), new Vector3(-10f, 0f, -76f), new Vector3(0.07f, 0.22f, 0.06f), hideMat);
            AddHornPair(p, "ImpHorn", headPos, 0.07f, 0.09f, 0.02f, 0.18f, 0.048f, -22f, 24f, hornMat);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.055f, 0.02f, 0.11f), Vector3.zero, new Vector3(0.045f, 0.038f, 0.038f), eyeMat);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.055f, 0.02f, 0.11f), Vector3.zero, new Vector3(0.045f, 0.038f, 0.038f), eyeMat);

            // Tiny bat wings + barbed tail (-Z)
            AddPart(p, "WingL", GetBatWingLeft(), new Vector3(-0.10f, 0.50f, -0.08f), new Vector3(8f, 22f, -8f), new Vector3(0.28f, 0.30f, 0.26f), wingMat);
            AddPart(p, "WingR", GetBatWingRight(), new Vector3(0.10f, 0.50f, -0.08f), new Vector3(8f, -22f, 8f), new Vector3(0.28f, 0.30f, 0.26f), wingMat);
            AddPart(p, "Tail", GetCyl6(), new Vector3(0f, 0.34f, -0.22f), new Vector3(-58f, 0f, 0f), new Vector3(0.04f, 0.34f, 0.04f), hideMat);
            AddPart(p, "TailBarb", GetWedge(), new Vector3(0f, 0.44f, -0.36f), new Vector3(-40f, 0f, 0f), new Vector3(0.09f, 0.06f, 0.12f), hornMat);

            if (rank == 1) // Familiar: rising bright orange flame crest & mana-orb claws
            {
                AddFlameOrFumePlume(p, "FamiliarCrest", headPos + new Vector3(0f, 0.12f, -0.02f), 0.72f, 3, MatInfBlazeOrange, MatInfBlazeCore, isSmokeFume: false);
                AddPart(p, "BackFlame", GetCone6(), new Vector3(0f, 0.56f, -0.10f), new Vector3(-24f, 0f, 0f), new Vector3(0.12f, 0.22f, 0.12f), MatInfBlazeOrange);
                return 1.02f;
            }
            if (rank == 2) // Vermin: billowing dark-black/ash fume halo & pale-steel collar spikes
            {
                AddFlameOrFumePlume(p, "VerminFume", headPos + new Vector3(0f, 0.10f, -0.06f), 0.78f, 4, MatInfBlackFume, MatInfSmolderAsh, isSmokeFume: true);
                AddPart(p, "SpikeCollar", GetRing(), new Vector3(0f, 0.56f, 0.05f), Vector3.zero, new Vector3(0.24f, 0.24f, 0.24f), MatInfPaleSteel);
                return 1.00f;
            }
            return 0.92f;
        }

        // ---------------------------------------------------------------------
        // TIER 2: Horned Demon (0) / Horned Overseer (1) / Horned Grunt (2)
        // ---------------------------------------------------------------------
        private static float BuildInfernoTier2HornedDemon(Transform p, int rank)
        {
            GetInfernoPalette(rank, out Material hideMat, out Material armorMat, out Material hornMat, out Material eyeMat);

            // Wide-shouldered gorilla-stance brute grounded at Y = 0
            AddPart(p, "LegL", GetCyl6(), new Vector3(-0.18f, 0.18f, -0.06f), new Vector3(-10f, 0f, 6f), new Vector3(0.16f, 0.36f, 0.16f), hideMat);
            AddPart(p, "LegR", GetCyl6(), new Vector3(0.18f, 0.18f, -0.06f), new Vector3(-10f, 0f, -6f), new Vector3(0.16f, 0.36f, 0.16f), hideMat);
            AddPart(p, "BeltPlate", GetBox(), new Vector3(0f, 0.38f, 0f), Vector3.zero, new Vector3(0.42f, 0.12f, 0.28f), armorMat);
            AddPart(p, "Torso", GetBox(), new Vector3(0f, 0.62f, 0.04f), new Vector3(18f, 0f, 0f), new Vector3(0.54f, 0.44f, 0.36f), hideMat);
            AddPart(p, "HunchBack", GetLowSphere(), new Vector3(0f, 0.80f, -0.06f), Vector3.zero, new Vector3(0.48f, 0.30f, 0.36f), hideMat);

            // Oversized gorilla forearms & knuckles
            AddPart(p, "ShoulderL", GetLowSphere(), new Vector3(-0.34f, 0.76f, 0.04f), Vector3.zero, new Vector3(0.24f, 0.22f, 0.24f), (rank == 0) ? hideMat : armorMat);
            AddPart(p, "ShoulderR", GetLowSphere(), new Vector3(0.34f, 0.76f, 0.04f), Vector3.zero, new Vector3(0.24f, 0.22f, 0.24f), (rank == 0) ? hideMat : armorMat);
            AddPart(p, "ForearmL", GetCyl6(), new Vector3(-0.36f, 0.46f, 0.16f), new Vector3(28f, 0f, 8f), new Vector3(0.17f, 0.46f, 0.17f), hideMat);
            AddPart(p, "ForearmR", GetCyl6(), new Vector3(0.36f, 0.46f, 0.16f), new Vector3(28f, 0f, -8f), new Vector3(0.17f, 0.46f, 0.17f), hideMat);
            AddPart(p, "FistL", GetBox(), new Vector3(-0.37f, 0.28f, 0.26f), Vector3.zero, new Vector3(0.19f, 0.18f, 0.20f), armorMat);
            AddPart(p, "FistR", GetBox(), new Vector3(0.37f, 0.28f, 0.26f), Vector3.zero, new Vector3(0.19f, 0.18f, 0.20f), armorMat);

            // Low-set bull-necked horned head + thick curved ram horns
            Vector3 headPos = new Vector3(0f, 0.84f, 0.20f);
            AddPart(p, "Head", GetBox(), headPos, new Vector3(10f, 0f, 0f), new Vector3(0.28f, 0.24f, 0.26f), hideMat);
            AddHornPair(p, "RamHorn", headPos, 0.14f, 0.08f, -0.02f, 0.36f, 0.085f, -12f, 44f, hornMat, ramCurl: true);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.07f, 0.03f, 0.13f), Vector3.zero, new Vector3(0.055f, 0.045f, 0.04f), eyeMat);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.07f, 0.03f, 0.13f), Vector3.zero, new Vector3(0.055f, 0.045f, 0.04f), eyeMat);

            if (rank == 1) // Horned Overseer: blazing orange flames on shoulders & hunched back
            {
                AddFlameOrFumePlume(p, "OverseerBack", new Vector3(0f, 0.92f, -0.06f), 0.95f, 4, MatInfBlazeOrange, MatInfBlazeCore, isSmokeFume: false);
                AddFlameOrFumePlume(p, "OverseerShL", new Vector3(-0.34f, 0.86f, 0.04f), 0.62f, 2, MatInfBlazeOrange, MatInfBlazeCore, isSmokeFume: false);
                AddFlameOrFumePlume(p, "OverseerShR", new Vector3(0.34f, 0.86f, 0.04f), 0.62f, 2, MatInfBlazeOrange, MatInfBlazeCore, isSmokeFume: false);
                return 1.28f;
            }
            if (rank == 2) // Horned Grunt: heavy spiked black-iron bracers, pale-steel knuckle spikes, dark fumes
            {
                AddPart(p, "BracerSpikeL", GetCone6(), new Vector3(-0.42f, 0.36f, 0.28f), new Vector3(68f, 0f, 28f), new Vector3(0.08f, 0.18f, 0.08f), MatInfPaleSteel);
                AddPart(p, "BracerSpikeR", GetCone6(), new Vector3(0.42f, 0.36f, 0.28f), new Vector3(68f, 0f, -28f), new Vector3(0.08f, 0.18f, 0.08f), MatInfPaleSteel);
                AddPart(p, "BackSpikeL", GetCone6(), new Vector3(-0.14f, 0.94f, -0.08f), new Vector3(-22f, 0f, 20f), new Vector3(0.09f, 0.22f, 0.09f), MatInfPaleSteel);
                AddPart(p, "BackSpikeR", GetCone6(), new Vector3(0.14f, 0.94f, -0.08f), new Vector3(-22f, 0f, -20f), new Vector3(0.09f, 0.22f, 0.09f), MatInfPaleSteel);
                AddFlameOrFumePlume(p, "GruntFume", new Vector3(0f, 0.92f, -0.10f), 1.05f, 4, MatInfBlackFume, MatInfSmolderAsh, isSmokeFume: true);
                return 1.26f;
            }
            return 1.14f;
        }

        // ---------------------------------------------------------------------
        // TIER 3: Hell Hound (0, 1 head) / Cerberus (1, 3 heads + fire) / Firehound (2, 3 heads + black fumes)
        // ---------------------------------------------------------------------
        private static float BuildInfernoTier3Hound(Transform p, int rank)
        {
            GetInfernoPalette(rank, out Material hideMat, out Material armorMat, out Material hornMat, out Material eyeMat);

            Vector3 neckTop = AddQuadrupedBody(
                p,
                bodyW: 0.34f,
                bodyH: 0.30f,
                bodyLen: 0.72f,
                legH: 0.34f,
                legThick: 0.10f,
                neckLen: 0.22f,
                neckPitchDeg: 42f,
                coatMat: hideMat,
                legMat: hideMat,
                hoofMat: hornMat,
                tailMat: hideMat,
                archedTail: true);

            // Spiked iron hound collar
            AddPart(p, "SpikedCollar", GetCyl8(), neckTop + new Vector3(0f, -0.06f, -0.04f), new Vector3(42f, 0f, 0f), new Vector3(0.28f, 0.07f, 0.28f), armorMat);
            AddPart(p, "CollarSpikeL", GetCone6(), neckTop + new Vector3(-0.15f, -0.04f, -0.02f), new Vector3(0f, 0f, 74f), new Vector3(0.06f, 0.12f, 0.06f), hornMat);
            AddPart(p, "CollarSpikeR", GetCone6(), neckTop + new Vector3(0.15f, -0.04f, -0.02f), new Vector3(0f, 0f, -74f), new Vector3(0.06f, 0.12f, 0.06f), hornMat);

            // Center snarling head (canonical "Head" for RuntimePortraitStudio)
            AddHoundHead(p, "Head", neckTop + new Vector3(0f, 0.04f, 0.10f), Vector3.zero, 1.0f, hideMat, hornMat, eyeMat);

            if (rank >= 1) // Cerberus (B) & Firehound (C): 3 fanned-out snarling heads!
            {
                AddPart(p, "NeckSideL", GetCyl6(), neckTop + new Vector3(-0.13f, -0.02f, 0.02f), new Vector3(44f, -26f, 18f), new Vector3(0.12f, 0.20f, 0.12f), hideMat);
                AddPart(p, "NeckSideR", GetCyl6(), neckTop + new Vector3(0.13f, -0.02f, 0.02f), new Vector3(44f, 26f, -18f), new Vector3(0.12f, 0.20f, 0.12f), hideMat);
                AddHoundHead(p, "HeadLeft", neckTop + new Vector3(-0.22f, 0.03f, 0.08f), new Vector3(4f, -26f, 8f), 0.88f, hideMat, hornMat, eyeMat);
                AddHoundHead(p, "HeadRight", neckTop + new Vector3(0.22f, 0.03f, 0.08f), new Vector3(4f, 26f, -8f), 0.88f, hideMat, hornMat, eyeMat);
            }

            if (rank == 1) // Cerberus: blazing orange mane & spinal flames
            {
                AddFlameOrFumePlume(p, "CerberusMane", neckTop + new Vector3(0f, 0.12f, -0.08f), 0.85f, 4, MatInfBlazeOrange, MatInfBlazeCore, isSmokeFume: false);
                AddFlameOrFumePlume(p, "CerberusBack", new Vector3(0f, 0.62f, -0.08f), 0.68f, 3, MatInfBlazeOrange, MatInfBlazeCore, isSmokeFume: false);
                return 1.02f;
            }
            if (rank == 2) // Firehound: obsidian black hide, dorsal steel spines, dark smoke fumes
            {
                AddPart(p, "SpineSpike1", GetCone6(), new Vector3(0f, 0.66f, 0.06f), new Vector3(-24f, 0f, 0f), new Vector3(0.07f, 0.18f, 0.07f), MatInfPaleSteel);
                AddPart(p, "SpineSpike2", GetCone6(), new Vector3(0f, 0.65f, -0.14f), new Vector3(-30f, 0f, 0f), new Vector3(0.07f, 0.16f, 0.07f), MatInfPaleSteel);
                AddFlameOrFumePlume(p, "FirehoundFume", neckTop + new Vector3(0f, 0.12f, -0.12f), 0.90f, 4, MatInfBlackFume, MatInfSmolderAsh, isSmokeFume: true);
                return 1.02f;
            }

            return 0.88f;
        }

        private static void AddHoundHead(Transform p, string headName, Vector3 pos, Vector3 euler, float scale, Material hideMat, Material toothMat, Material eyeMat)
        {
            Quaternion rot = Quaternion.Euler(euler);
            AddPart(p, headName, GetBox(), pos, euler, new Vector3(0.20f, 0.18f, 0.24f) * scale, hideMat);
            AddPart(p, headName + "_Snout", GetBox(), pos + rot * new Vector3(0f, -0.02f, 0.16f * scale), euler, new Vector3(0.14f, 0.11f, 0.18f) * scale, hideMat);
            AddPart(p, headName + "_Jaw", GetBox(), pos + rot * new Vector3(0f, -0.09f * scale, 0.14f * scale), euler + new Vector3(24f, 0f, 0f), new Vector3(0.12f, 0.05f, 0.15f) * scale, toothMat);
            AddPart(p, headName + "_EarL", GetCone6(), pos + rot * new Vector3(-0.08f * scale, 0.09f * scale, -0.04f * scale), euler + new Vector3(-18f, 0f, 22f), new Vector3(0.06f, 0.14f, 0.06f) * scale, hideMat);
            AddPart(p, headName + "_EarR", GetCone6(), pos + rot * new Vector3(0.08f * scale, 0.09f * scale, -0.04f * scale), euler + new Vector3(-18f, 0f, -22f), new Vector3(0.06f, 0.14f, 0.06f) * scale, hideMat);
            if (headName == "Head")
            {
                AddPart(p, "EyeL", GetOcta(), pos + rot * new Vector3(-0.055f * scale, 0.04f * scale, 0.12f * scale), Vector3.zero, new Vector3(0.045f, 0.038f, 0.038f) * scale, eyeMat);
                AddPart(p, "EyeR", GetOcta(), pos + rot * new Vector3(0.055f * scale, 0.04f * scale, 0.12f * scale), Vector3.zero, new Vector3(0.045f, 0.038f, 0.038f) * scale, eyeMat);
            }
            else
            {
                AddPart(p, headName + "_EyeL", GetOcta(), pos + rot * new Vector3(-0.05f * scale, 0.04f * scale, 0.12f * scale), Vector3.zero, new Vector3(0.04f, 0.035f, 0.035f) * scale, eyeMat);
                AddPart(p, headName + "_EyeR", GetOcta(), pos + rot * new Vector3(0.05f * scale, 0.04f * scale, 0.12f * scale), Vector3.zero, new Vector3(0.04f, 0.035f, 0.035f) * scale, eyeMat);
            }
        }

        // ---------------------------------------------------------------------
        // TIER 4: Succubus (0) / Succubus Mistress (1) / Succubus Seducer (2)
        // ---------------------------------------------------------------------
        private static float BuildInfernoTier4Succubus(Transform p, int rank)
        {
            GetInfernoPalette(rank, out Material hideMat, out Material armorMat, out Material hornMat, out Material eyeMat);
            Material faceMat = (rank == 2) ? MatInfPaleAshSkin : hideMat;
            Material crownHornMat = (rank == 2) ? MatInfBlackFume : hornMat;
            Material orbMat = (rank == 0) ? MatInfDullEmber : (rank == 1 ? MatInfBlazeOrange : MatInfSmolderAsh);

            // Slender horned demonic humanoid grounded at Y = 0
            AddPart(p, "LegL", GetCyl6(), new Vector3(-0.08f, 0.25f, 0f), Vector3.zero, new Vector3(0.085f, 0.50f, 0.085f), armorMat);
            AddPart(p, "LegR", GetCyl6(), new Vector3(0.08f, 0.25f, 0f), Vector3.zero, new Vector3(0.085f, 0.50f, 0.085f), armorMat);
            AddPart(p, "Skirt", GetFrustum6(), new Vector3(0f, 0.14f, -0.02f), Vector3.zero, new Vector3(0.36f, 0.36f, 0.30f), armorMat);
            AddPart(p, "Torso", GetBox(), new Vector3(0f, 0.72f, 0f), new Vector3(-4f, 0f, 0f), new Vector3(0.24f, 0.38f, 0.18f), armorMat);
            AddPart(p, "ArmL", GetCyl6(), new Vector3(-0.18f, 0.72f, 0.08f), new Vector3(38f, 0f, 18f), new Vector3(0.068f, 0.34f, 0.068f), faceMat);
            AddPart(p, "ArmR", GetCyl6(), new Vector3(0.18f, 0.72f, 0.08f), new Vector3(38f, 0f, -18f), new Vector3(0.068f, 0.34f, 0.068f), faceMat);

            // Head + swept crown horns + glowing eyes
            Vector3 headPos = new Vector3(0f, 1.03f, 0.02f);
            AddPart(p, "Head", GetLowSphere(), headPos, Vector3.zero, new Vector3(0.19f, 0.22f, 0.20f), faceMat);
            AddHornPair(p, "CrownHorn", headPos, 0.07f, 0.08f, 0.01f, 0.30f, 0.045f, -34f, 28f, crownHornMat);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.045f, 0.02f, 0.095f), Vector3.zero, new Vector3(0.038f, 0.032f, 0.032f), eyeMat);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.045f, 0.02f, 0.095f), Vector3.zero, new Vector3(0.038f, 0.032f, 0.032f), eyeMat);

            // Subtle bat-wing mantle + barbed tail
            AddPart(p, "WingL", GetBatWingLeft(), new Vector3(-0.10f, 0.80f, -0.10f), new Vector3(10f, 24f, -12f), new Vector3(0.36f, 0.40f, 0.30f), armorMat);
            AddPart(p, "WingR", GetBatWingRight(), new Vector3(0.10f, 0.80f, -0.10f), new Vector3(10f, -24f, 12f), new Vector3(0.36f, 0.40f, 0.30f), armorMat);
            AddPart(p, "Tail", GetCyl6(), new Vector3(0f, 0.46f, -0.24f), new Vector3(-52f, 0f, 0f), new Vector3(0.035f, 0.44f, 0.035f), hideMat);
            AddPart(p, "TailSpade", GetWedge(), new Vector3(0f, 0.58f, -0.42f), new Vector3(-36f, 0f, 0f), new Vector3(0.08f, 0.05f, 0.12f), hornMat);

            // Twin ranged fire-orbs / chain-whip orbs held in outstretched palms
            AddPart(p, "FireOrbL", GetOcta(), new Vector3(-0.26f, 0.72f, 0.26f), Vector3.zero, new Vector3(0.12f, 0.14f, 0.12f), orbMat);
            AddPart(p, "FireOrbR", GetOcta(), new Vector3(0.26f, 0.72f, 0.26f), Vector3.zero, new Vector3(0.12f, 0.14f, 0.12f), orbMat);

            if (rank == 1) // Succubus Mistress: blazing orange flame-hair & fire-chain whip
            {
                AddFlameOrFumePlume(p, "MistressHair", headPos + new Vector3(0f, 0.08f, -0.06f), 0.78f, 4, MatInfBlazeOrange, MatInfBlazeCore, isSmokeFume: false);
                AddPart(p, "ChainWhip", GetScytheBlade(), new Vector3(0.26f, 0.68f, 0.28f), new Vector3(24f, 16f, -16f), new Vector3(0.50f, 0.50f, 0.50f), MatInfBlazeOrange);
                return 1.38f;
            }
            if (rank == 2) // Succubus Seducer: pale-ash contrast, silver collar, billowing dark fumes & whip
            {
                AddPart(p, "SilverCollar", GetRing(), new Vector3(0f, 0.90f, 0.02f), Vector3.zero, new Vector3(0.24f, 0.24f, 0.24f), MatInfPaleSteel);
                AddPart(p, "ShadowWhip", GetScytheBlade(), new Vector3(0.26f, 0.68f, 0.28f), new Vector3(24f, 16f, -16f), new Vector3(0.50f, 0.50f, 0.50f), MatInfPaleSteel);
                AddFlameOrFumePlume(p, "SeducerFume", headPos + new Vector3(0f, 0.06f, -0.10f), 0.86f, 4, MatInfBlackFume, MatInfSmolderAsh, isSmokeFume: true);
                return 1.38f;
            }
            return 1.28f;
        }

        // ---------------------------------------------------------------------
        // TIER 5: Hell Charger (0) / Nightmare (1) / Hell Stallion (2) -- 2x2 Large
        // ---------------------------------------------------------------------
        private static float BuildInfernoTier5Charger(Transform p, int rank)
        {
            GetInfernoPalette(rank, out Material hideMat, out Material armorMat, out Material hornMat, out Material eyeMat);
            Material hoofMat = (rank == 1) ? MatInfBlazeOrange : (rank == 2 ? MatInfPaleSteel : MatInfDullEmber);

            Vector3 neckTop = AddQuadrupedBody(
                p,
                bodyW: 0.54f,
                bodyH: 0.44f,
                bodyLen: 1.08f,
                legH: 0.60f,
                legThick: 0.14f,
                neckLen: 0.44f,
                neckPitchDeg: 26f,
                coatMat: hideMat,
                legMat: hideMat,
                hoofMat: hoofMat,
                tailMat: (rank == 1) ? MatInfBlazeOrange : armorMat,
                archedTail: false);

            // Spiked iron barding saddle & chest plate
            AddPart(p, "BardingBack", GetBox(), new Vector3(0f, 0.80f, -0.02f), Vector3.zero, new Vector3(0.60f, 0.34f, 0.84f), armorMat);
            AddPart(p, "BardingChest", GetShieldHeater(), new Vector3(0f, 0.78f, 0.56f), new Vector3(-12f, 0f, 0f), new Vector3(0.42f, 0.40f, 0.12f), armorMat);

            // Demonic steed head ("MountHead" for RuntimePortraitStudio) + curved brow horns + glowing eyes
            Vector3 headPos = neckTop + new Vector3(0f, 0.04f, 0.16f);
            AddPart(p, "MountHead", GetBox(), headPos, new Vector3(38f, 0f, 0f), new Vector3(0.24f, 0.24f, 0.46f), armorMat);
            AddHornPair(p, "SteedHorn", headPos + new Vector3(0f, 0.04f, -0.06f), 0.11f, 0.08f, 0.02f, 0.34f, 0.06f, 24f, 26f, hornMat);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.11f, 0.04f, 0.08f), Vector3.zero, new Vector3(0.055f, 0.05f, 0.05f), eyeMat);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.11f, 0.04f, 0.08f), Vector3.zero, new Vector3(0.055f, 0.05f, 0.05f), eyeMat);

            if (rank == 0) // Hell Charger: subtle dull ember mane ridge
            {
                AddPart(p, "EmberMane", GetWedge(), neckTop + new Vector3(0f, -0.10f, -0.14f), new Vector3(26f, 0f, 0f), new Vector3(0.09f, 0.40f, 0.16f), MatInfDullEmber);
                return 1.54f;
            }
            if (rank == 1) // Nightmare: roaring blazing orange mane, tail, and 4 hoof flames
            {
                AddFlameOrFumePlume(p, "NightmareMane", neckTop + new Vector3(0f, -0.02f, -0.14f), 1.05f, 4, MatInfBlazeOrange, MatInfBlazeCore, isSmokeFume: false);
                AddFlameOrFumePlume(p, "NightmareBack", new Vector3(0f, 0.98f, -0.10f), 0.92f, 3, MatInfBlazeOrange, MatInfBlazeCore, isSmokeFume: false);
                AddFlameOrFumePlume(p, "HoofFlameFL", new Vector3(-0.21f, 0.08f, 0.38f), 0.45f, 2, MatInfBlazeOrange, MatInfBlazeCore, isSmokeFume: false);
                AddFlameOrFumePlume(p, "HoofFlameFR", new Vector3(0.21f, 0.08f, 0.38f), 0.45f, 2, MatInfBlazeOrange, MatInfBlazeCore, isSmokeFume: false);
                AddFlameOrFumePlume(p, "HoofFlameBL", new Vector3(-0.21f, 0.08f, -0.40f), 0.45f, 2, MatInfBlazeOrange, MatInfBlazeCore, isSmokeFume: false);
                AddFlameOrFumePlume(p, "HoofFlameBR", new Vector3(0.21f, 0.08f, -0.40f), 0.45f, 2, MatInfBlazeOrange, MatInfBlazeCore, isSmokeFume: false);
                return 1.66f;
            }
            // Hell Stallion (Rank 2): charcoal-black metallic coat, pale-steel chest crest & billowing dark smoke tendrils
            AddPart(p, "StallionCrest", GetCone6(), new Vector3(0f, 0.80f, 0.62f), new Vector3(78f, 0f, 0f), new Vector3(0.12f, 0.24f, 0.12f), MatInfPaleSteel);
            AddFlameOrFumePlume(p, "StallionManeFume", neckTop + new Vector3(0f, 0.02f, -0.14f), 1.10f, 4, MatInfBlackFume, MatInfSmolderAsh, isSmokeFume: true);
            AddFlameOrFumePlume(p, "StallionBackFume", new Vector3(0f, 0.98f, -0.22f), 0.96f, 3, MatInfBlackFume, MatInfSmolderAsh, isSmokeFume: true);
            return 1.64f;
        }

        // ---------------------------------------------------------------------
        // TIER 6: Pit Fiend (0) / Pit Lord (1) / Pit Spawn (2) -- 2x2 Large, Wingless Giant Demon
        // ---------------------------------------------------------------------
        private static float BuildInfernoTier6PitLord(Transform p, int rank)
        {
            GetInfernoPalette(rank, out Material hideMat, out Material armorMat, out Material hornMat, out Material eyeMat);

            // Massive wingless heavy demonic torso grounded at Y = 0
            AddPart(p, "LegL", GetCyl6(), new Vector3(-0.24f, 0.34f, 0f), Vector3.zero, new Vector3(0.22f, 0.68f, 0.24f), armorMat);
            AddPart(p, "LegR", GetCyl6(), new Vector3(0.24f, 0.34f, 0f), Vector3.zero, new Vector3(0.22f, 0.68f, 0.24f), armorMat);
            AddPart(p, "WaistGuard", GetFrustum6(), new Vector3(0f, 0.56f, 0f), Vector3.zero, new Vector3(0.68f, 0.28f, 0.48f), armorMat);
            AddPart(p, "Torso", GetBox(), new Vector3(0f, 1.04f, 0.02f), new Vector3(8f, 0f, 0f), new Vector3(0.76f, 0.66f, 0.48f), hideMat);
            AddPart(p, "BreastPlate", GetBox(), new Vector3(0f, 1.06f, 0.14f), new Vector3(8f, 0f, 0f), new Vector3(0.62f, 0.44f, 0.28f), armorMat);

            // Broad spiked pauldrons & muscular arms
            AddPart(p, "PauldronL", GetLowSphere(), new Vector3(-0.48f, 1.28f, 0.02f), Vector3.zero, new Vector3(0.36f, 0.30f, 0.36f), armorMat);
            AddPart(p, "PauldronR", GetLowSphere(), new Vector3(0.48f, 1.28f, 0.02f), Vector3.zero, new Vector3(0.36f, 0.30f, 0.36f), armorMat);
            AddPart(p, "ShoulderSpikeL", GetCone6(), new Vector3(-0.56f, 1.44f, 0.02f), new Vector3(0f, 0f, 32f), new Vector3(0.11f, 0.28f, 0.11f), hornMat);
            AddPart(p, "ShoulderSpikeR", GetCone6(), new Vector3(0.56f, 1.44f, 0.02f), new Vector3(0f, 0f, -32f), new Vector3(0.11f, 0.28f, 0.11f), hornMat);
            AddPart(p, "ArmL", GetCyl6(), new Vector3(-0.48f, 0.96f, 0.14f), new Vector3(32f, 0f, 12f), new Vector3(0.18f, 0.52f, 0.18f), hideMat);
            AddPart(p, "ArmR", GetCyl6(), new Vector3(0.48f, 0.96f, 0.14f), new Vector3(34f, 0f, -12f), new Vector3(0.18f, 0.52f, 0.18f), hideMat);

            // Broad horned demonic head (canonical "Head")
            Vector3 headPos = new Vector3(0f, 1.52f, 0.10f);
            AddPart(p, "Head", GetBox(), headPos, new Vector3(6f, 0f, 0f), new Vector3(0.32f, 0.32f, 0.32f), hideMat);
            AddPart(p, "BrowRidge", GetBox(), headPos + new Vector3(0f, 0.09f, 0.10f), Vector3.zero, new Vector3(0.34f, 0.08f, 0.18f), armorMat);
            AddHornPair(p, "PitHorn", headPos, 0.15f, 0.12f, -0.02f, 0.46f, 0.09f, -18f, 36f, hornMat, ramCurl: true);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.08f, 0.02f, 0.16f), Vector3.zero, new Vector3(0.06f, 0.05f, 0.045f), eyeMat);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.08f, 0.02f, 0.16f), Vector3.zero, new Vector3(0.06f, 0.05f, 0.045f), eyeMat);

            // Massive demonic greatsword (+X/+Z) + off-hand whip/spiked gauntlet (-X/+Z)
            Material swordBlade = (rank == 0) ? MatInfMutedIron : (rank == 1 ? MatInfBlazeOrange : MatInfObsidianArmor);
            Material swordHilt = (rank == 2) ? MatInfPaleSteel : armorMat;
            AddSwordAssembly(p, new Vector3(0.48f, 0.86f, 0.30f), new Vector3(44f, -8f, -10f), 1.08f, 0.13f, swordBlade, swordHilt);

            // Off-hand spiked gauntlet + demonic whip tail
            AddPart(p, "GauntletL", GetBox(), new Vector3(-0.48f, 0.78f, 0.32f), Vector3.zero, new Vector3(0.22f, 0.22f, 0.24f), armorMat);
            AddPart(p, "WhipL", GetScytheBlade(), new Vector3(-0.48f, 0.74f, 0.38f), new Vector3(18f, -18f, 18f), new Vector3(0.68f, 0.68f, 0.68f), (rank == 1) ? MatInfBlazeOrange : hornMat);

            if (rank == 1) // Pit Lord: fiery molten greatsword & blazing orange back/shoulder fire
            {
                AddFlameOrFumePlume(p, "PitLordBack", new Vector3(0f, 1.44f, -0.18f), 1.15f, 5, MatInfBlazeOrange, MatInfBlazeCore, isSmokeFume: false);
                AddPart(p, "BladeCore", GetBox(), new Vector3(0.55f, 1.24f, 0.66f), new Vector3(44f, -8f, -10f), new Vector3(0.06f, 0.88f, 0.045f), MatInfBlazeCore);
                return 1.94f;
            }
            if (rank == 2) // Pit Spawn: pale-steel jagged sword edge + billowing dark fumes
            {
                AddPart(p, "SpawnSwordEdge", GetBox(), new Vector3(0.55f, 1.24f, 0.68f), new Vector3(44f, -8f, -10f), new Vector3(0.05f, 0.94f, 0.045f), MatInfPaleSteel);
                AddFlameOrFumePlume(p, "PitSpawnFume", new Vector3(0f, 1.44f, -0.20f), 1.22f, 5, MatInfBlackFume, MatInfSmolderAsh, isSmokeFume: true);
                return 1.94f;
            }
            return 1.84f;
        }

        // ---------------------------------------------------------------------
        // TIER 7: Devil (0) / Arch Devil (1) / Arch Demon (2) -- 2x2 Large, Winged Arch-Fiend
        // ---------------------------------------------------------------------
        private static float BuildInfernoTier7Devil(Transform p, int rank)
        {
            GetInfernoPalette(rank, out Material hideMat, out Material armorMat, out Material hornMat, out Material eyeMat);
            Material wingMat = (rank == 0) ? MatInfBaseBrown : (rank == 1 ? MatInfDarkRedArmor : MatInfBlackFume);
            Material axeBladeMat = (rank == 0) ? MatInfMutedIron : (rank == 1 ? MatInfBlazeOrange : MatInfPaleSteel);

            float hoverY = 0.14f;

            // Tall imposing armored arch-fiend silhouette
            AddPart(p, "GreaveL", GetCyl6(), new Vector3(-0.20f, 0.34f + hoverY * 0.5f, 0f), Vector3.zero, new Vector3(0.17f, 0.68f, 0.19f), armorMat);
            AddPart(p, "GreaveR", GetCyl6(), new Vector3(0.20f, 0.34f + hoverY * 0.5f, 0f), Vector3.zero, new Vector3(0.17f, 0.68f, 0.19f), armorMat);
            AddPart(p, "WarSkirt", GetFrustum6(), new Vector3(0f, 0.46f + hoverY, -0.02f), Vector3.zero, new Vector3(0.62f, 0.44f, 0.46f), armorMat);
            AddPart(p, "Cuirass", GetBox(), new Vector3(0f, 1.06f + hoverY, 0f), Vector3.zero, new Vector3(0.56f, 0.54f, 0.36f), armorMat);
            AddPart(p, "ChestCore", GetOcta(), new Vector3(0f, 1.08f + hoverY, 0.18f), Vector3.zero, new Vector3(0.18f, 0.24f, 0.12f), eyeMat);

            AddPart(p, "PauldronL", GetCone6(), new Vector3(-0.38f, 1.24f + hoverY, 0f), new Vector3(0f, 0f, 44f), new Vector3(0.28f, 0.34f, 0.30f), armorMat);
            AddPart(p, "PauldronR", GetCone6(), new Vector3(0.38f, 1.24f + hoverY, 0f), new Vector3(0f, 0f, -44f), new Vector3(0.28f, 0.34f, 0.30f), armorMat);
            AddPart(p, "ArmL", GetCyl6(), new Vector3(-0.36f, 0.98f + hoverY, 0.12f), new Vector3(28f, 0f, 12f), new Vector3(0.14f, 0.46f, 0.14f), hideMat);
            AddPart(p, "ArmR", GetCyl6(), new Vector3(0.36f, 0.98f + hoverY, 0.12f), new Vector3(32f, 0f, -12f), new Vector3(0.14f, 0.46f, 0.14f), hideMat);

            // Crowned arch-fiend head + swept crown horns + glowing eyes
            Vector3 headPos = new Vector3(0f, 1.48f + hoverY, 0.04f);
            AddPart(p, "Head", GetLowSphere(), headPos, Vector3.zero, new Vector3(0.26f, 0.29f, 0.27f), hideMat);
            AddPart(p, "CrownBand", GetRing(), headPos + new Vector3(0f, 0.11f, 0f), Vector3.zero, new Vector3(0.28f, 0.28f, 0.28f), hornMat);
            AddHornPair(p, "DevilCrownHorn", headPos, 0.10f, 0.11f, 0.0f, 0.48f, 0.07f, -26f, 30f, hornMat);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.065f, 0.02f, 0.13f), Vector3.zero, new Vector3(0.055f, 0.045f, 0.045f), eyeMat);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.065f, 0.02f, 0.13f), Vector3.zero, new Vector3(0.055f, 0.045f, 0.045f), eyeMat);

            // Massive tattered bat wings (distinct silhouette vs wingless Tier 6 Pit Lord!)
            AddPart(p, "DevilWingL", GetBatWingLeft(), new Vector3(-0.18f, 1.20f + hoverY, -0.14f), new Vector3(6f, 16f, -10f), new Vector3(0.86f, 0.94f, 0.72f), wingMat);
            AddPart(p, "DevilWingR", GetBatWingRight(), new Vector3(0.18f, 1.20f + hoverY, -0.14f), new Vector3(6f, -16f, 10f), new Vector3(0.86f, 0.94f, 0.72f), wingMat);
            AddPart(p, "WingClawL", GetCone6(), new Vector3(-0.52f, 1.66f + hoverY, -0.14f), new Vector3(12f, 0f, 38f), new Vector3(0.09f, 0.22f, 0.09f), hornMat);
            AddPart(p, "WingClawR", GetCone6(), new Vector3(0.52f, 1.66f + hoverY, -0.14f), new Vector3(12f, 0f, -38f), new Vector3(0.09f, 0.22f, 0.09f), hornMat);

            // Huge two-handed demonic battleaxe / halberd (+X/+Z)
            AddAxeOrHammer(
                p,
                "DevilAxe",
                new Vector3(0.36f, 0.96f + hoverY, 0.26f),
                new Vector3(26f, -6f, -10f),
                shaftLen: 1.56f,
                headScale: 1.25f,
                shaftMat: armorMat,
                bladeMat: axeBladeMat,
                trimMat: hornMat,
                isHammer: false,
                doubleBlade: true);

            if (rank == 1) // Arch Devil: blazing orange fire halo behind crown + fiery shoulder flames
            {
                AddPart(p, "FireHalo", GetRing(), headPos + new Vector3(0f, 0.14f, -0.10f), new Vector3(84f, 0f, 0f), new Vector3(0.56f, 0.56f, 0.56f), MatInfBlazeOrange);
                AddFlameOrFumePlume(p, "ArchDevilFlame", headPos + new Vector3(0f, 0.18f, -0.12f), 1.05f, 4, MatInfBlazeOrange, MatInfBlazeCore, isSmokeFume: false);
                return 2.02f;
            }
            if (rank == 2) // Arch Demon: billowing dark fumes + pale-steel crown crest & obsidian halo
            {
                AddPart(p, "DemonHalo", GetRing(), headPos + new Vector3(0f, 0.14f, -0.10f), new Vector3(84f, 0f, 0f), new Vector3(0.56f, 0.56f, 0.56f), MatInfPaleSteel);
                AddFlameOrFumePlume(p, "ArchDemonFume", headPos + new Vector3(0f, 0.16f, -0.14f), 1.20f, 5, MatInfBlackFume, MatInfSmolderAsh, isSmokeFume: true);
                return 2.02f;
            }
            return 1.96f;
        }
    }
}
