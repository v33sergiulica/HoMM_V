using UnityEngine;

namespace HommClone.Creatures
{
    public static partial class ProceduralCreatureVisualBuilder
    {
        // =========================================================================
        // NEUTRALS PALETTE (9 Iconic Neutral Creatures: Wolf, 4 Elementals, Mummy,
        //                   Death Knight, Manticore, Phoenix)
        // =========================================================================
        private static Material MatNeuWolfFur => GetLit("Neu_WolfFur", new Color(0.42f, 0.39f, 0.36f), 0.14f, 0.02f);
        private static Material MatNeuWolfLight => GetLit("Neu_WolfLight", new Color(0.68f, 0.65f, 0.60f), 0.14f, 0.02f);
        private static Material MatNeuWolfDark => GetLit("Neu_WolfDark", new Color(0.22f, 0.20f, 0.19f), 0.16f, 0.02f);

        private static Material MatNeuFireOrange => GetEmissive("Neu_FireOrange", new Color(1.00f, 0.44f, 0.06f), new Color(1.00f, 0.36f, 0.04f) * 1.45f, 0.48f, 0.06f);
        private static Material MatNeuFireYellow => GetEmissive("Neu_FireYellow", new Color(1.00f, 0.86f, 0.22f), new Color(1.00f, 0.74f, 0.14f) * 1.65f, 0.56f, 0.08f);
        private static Material MatNeuEmberCrust => GetLit("Neu_EmberCrust", new Color(0.32f, 0.12f, 0.08f), 0.28f, 0.12f);

        private static Material MatNeuWaterDeep => GetLit("Neu_WaterDeep", new Color(0.08f, 0.34f, 0.64f), 0.74f, 0.18f);
        private static Material MatNeuWaterCyan => GetEmissive("Neu_WaterCyan", new Color(0.24f, 0.78f, 0.94f), new Color(0.14f, 0.58f, 0.84f) * 0.85f, 0.82f, 0.16f);
        private static Material MatNeuWaterFoam => GetEmissive("Neu_WaterFoam", new Color(0.76f, 0.96f, 1.00f), new Color(0.54f, 0.88f, 1.00f) * 1.10f, 0.68f, 0.06f);

        private static Material MatNeuAirMist => GetLit("Neu_AirMist", new Color(0.76f, 0.80f, 0.86f), 0.28f, 0.04f);
        private static Material MatNeuAirCloud => GetLit("Neu_AirCloud", new Color(0.88f, 0.91f, 0.96f), 0.22f, 0.02f);
        private static Material MatNeuAirGlow => GetEmissive("Neu_AirGlow", new Color(0.64f, 0.86f, 1.00f), new Color(0.46f, 0.78f, 1.00f) * 1.35f, 0.55f, 0.06f);

        private static Material MatNeuGranite => GetLit("Neu_Granite", new Color(0.40f, 0.38f, 0.35f), 0.12f, 0.04f);
        private static Material MatNeuSlateRock => GetLit("Neu_SlateRock", new Color(0.28f, 0.26f, 0.24f), 0.14f, 0.06f);
        private static Material MatNeuAmberCrack => GetEmissive("Neu_AmberCrack", new Color(0.98f, 0.66f, 0.14f), new Color(0.98f, 0.52f, 0.06f) * 1.45f, 0.45f, 0.05f);

        private static Material MatNeuLinen => GetLit("Neu_Linen", new Color(0.84f, 0.78f, 0.62f), 0.12f, 0.0f);
        private static Material MatNeuAgedWrap => GetLit("Neu_AgedWrap", new Color(0.66f, 0.58f, 0.42f), 0.12f, 0.0f);
        private static Material MatNeuPharaohGreen => GetLit("Neu_PharaohGreen", new Color(0.10f, 0.34f, 0.24f), 0.28f, 0.14f);

        private static Material MatNeuDarkPlate => GetLit("Neu_DarkPlate", new Color(0.11f, 0.11f, 0.14f), 0.58f, 0.70f);
        private static Material MatNeuBloodCrimson => GetLit("Neu_BloodCrimson", new Color(0.58f, 0.08f, 0.10f), 0.28f, 0.12f);
        private static Material MatNeuEmeraldRune => GetEmissive("Neu_EmeraldRune", new Color(0.22f, 0.96f, 0.48f), new Color(0.16f, 0.96f, 0.40f) * 1.45f, 0.58f, 0.08f);

        private static Material MatNeuLionCoat => GetLit("Neu_LionCoat", new Color(0.58f, 0.32f, 0.18f), 0.16f, 0.04f);
        private static Material MatNeuLionMane => GetLit("Neu_LionMane", new Color(0.32f, 0.17f, 0.10f), 0.14f, 0.02f);
        private static Material MatNeuBatLeather => GetLit("Neu_BatLeather", new Color(0.24f, 0.14f, 0.14f), 0.20f, 0.04f);
        private static Material MatNeuVenomGlow => GetEmissive("Neu_VenomGlow", new Color(0.62f, 0.96f, 0.20f), new Color(0.54f, 0.98f, 0.12f) * 1.45f, 0.55f, 0.06f);

        private static Material MatNeuPhoenixCore => GetEmissive("Neu_PhoenixCore", new Color(1.00f, 0.96f, 0.68f), new Color(1.00f, 0.88f, 0.34f) * 1.75f, 0.62f, 0.08f);

        private static bool TryBuildNeutralCreature(CreatureData data, Transform p, out float visualHeight)
        {
            visualHeight = 1.15f;
            if (data == null || p == null) return false;

            string key = NormalizeCreatureLookupName(data.CreatureName).ToLowerInvariant();
            if (string.IsNullOrEmpty(key))
            {
                key = NormalizeCreatureLookupName(data.name).ToLowerInvariant();
            }

            if (key.Contains("wolf"))
            {
                visualHeight = BuildNeutralWolf(p);
                return true;
            }
            if (key.Contains("fire elemental"))
            {
                visualHeight = BuildNeutralFireElemental(p);
                return true;
            }
            if (key.Contains("water elemental"))
            {
                visualHeight = BuildNeutralWaterElemental(p);
                return true;
            }
            if (key.Contains("air elemental"))
            {
                visualHeight = BuildNeutralAirElemental(p);
                return true;
            }
            if (key.Contains("earth elemental"))
            {
                visualHeight = BuildNeutralEarthElemental(p);
                return true;
            }
            if (key.Contains("mummy"))
            {
                visualHeight = BuildNeutralMummy(p);
                return true;
            }
            if (key.Contains("death knight"))
            {
                visualHeight = BuildNeutralDeathKnight(p);
                return true;
            }
            if (key.Contains("manticore"))
            {
                visualHeight = BuildNeutralManticore(p);
                return true;
            }
            if (key.Contains("phoenix"))
            {
                visualHeight = BuildNeutralPhoenix(p);
                return true;
            }

            return false;
        }

        // ---------------------------------------------------------------------
        // TIER 2: Wolf (Agile Quadruped Timber Wolf)
        // ---------------------------------------------------------------------
        private static float BuildNeutralWolf(Transform p)
        {
            Vector3 neckTop = AddQuadrupedBody(
                p,
                bodyW: 0.34f,
                bodyH: 0.28f,
                bodyLen: 0.78f,
                legH: 0.40f,
                legThick: 0.085f,
                neckLen: 0.22f,
                neckPitchDeg: 38f,
                coatMat: MatNeuWolfFur,
                legMat: MatNeuWolfFur,
                hoofMat: MatNeuWolfDark,
                tailMat: MatNeuWolfFur,
                archedTail: false);

            // Lighter chest ruff + bushy timber wolf tail plume
            AddPart(p, "ChestRuff", GetLowSphere(), new Vector3(0f, 0.52f, 0.28f), Vector3.zero, new Vector3(0.36f, 0.28f, 0.28f), MatNeuWolfLight);
            AddPart(p, "BushyTail", GetLowSphere(), new Vector3(0f, 0.44f, -0.52f), new Vector3(-24f, 0f, 0f), new Vector3(0.16f, 0.16f, 0.36f), MatNeuWolfLight);

            // Snouted wolf Head + pointed ears + glowing amber eyes
            Vector3 headPos = neckTop + new Vector3(0f, 0.02f, 0.12f);
            AddPart(p, "Head", GetBox(), headPos, new Vector3(12f, 0f, 0f), new Vector3(0.20f, 0.19f, 0.24f), MatNeuWolfFur);
            AddPart(p, "WolfSnout", GetBox(), headPos + new Vector3(0f, -0.03f, 0.16f), new Vector3(10f, 0f, 0f), new Vector3(0.13f, 0.11f, 0.18f), MatNeuWolfLight);
            AddPart(p, "WolfNose", GetOcta(), headPos + new Vector3(0f, -0.01f, 0.26f), Vector3.zero, new Vector3(0.055f, 0.045f, 0.055f), MatNeuWolfDark);
            AddPart(p, "EarL", GetCone6(), headPos + new Vector3(-0.08f, 0.10f, -0.03f), new Vector3(-10f, 0f, 18f), new Vector3(0.065f, 0.16f, 0.065f), MatNeuWolfDark);
            AddPart(p, "EarR", GetCone6(), headPos + new Vector3(0.08f, 0.10f, -0.03f), new Vector3(-10f, 0f, -18f), new Vector3(0.065f, 0.16f, 0.065f), MatNeuWolfDark);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.06f, 0.04f, 0.11f), Vector3.zero, new Vector3(0.042f, 0.036f, 0.036f), MatNeuAmberCrack);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.06f, 0.04f, 0.11f), Vector3.zero, new Vector3(0.042f, 0.036f, 0.036f), MatNeuAmberCrack);

            return 0.90f;
        }

        // ---------------------------------------------------------------------
        // TIER 4: Fire Elemental (1x1 Miniature Wingless Fire-Dragon + Flaming Cannon Hands)
        // ---------------------------------------------------------------------
        private static float BuildNeutralFireElemental(Transform p)
        {
            // Compact upright bipedal miniature fire-dragon grounded at Y = 0
            AddPart(p, "LegL", GetCyl6(), new Vector3(-0.15f, 0.18f, -0.02f), new Vector3(-12f, 0f, 0f), new Vector3(0.14f, 0.36f, 0.15f), MatNeuEmberCrust);
            AddPart(p, "LegR", GetCyl6(), new Vector3(0.15f, 0.18f, -0.02f), new Vector3(-12f, 0f, 0f), new Vector3(0.14f, 0.36f, 0.15f), MatNeuEmberCrust);
            AddPart(p, "DrakeTail1", GetCyl6(), new Vector3(0f, 0.24f, -0.26f), new Vector3(72f, 0f, 0f), new Vector3(0.16f, 0.34f, 0.16f), MatNeuFireOrange);
            AddPart(p, "DrakeTailTip", GetCone6(), new Vector3(0f, 0.16f, -0.48f), new Vector3(-86f, 0f, 0f), new Vector3(0.12f, 0.26f, 0.12f), MatNeuFireYellow);

            // Blazing miniature drake torso + glowing yellow-orange core
            AddPart(p, "Torso", GetLowSphere(), new Vector3(0f, 0.56f, 0.02f), new Vector3(14f, 0f, 0f), new Vector3(0.42f, 0.44f, 0.38f), MatNeuFireOrange);
            AddPart(p, "ChestCore", GetOcta(), new Vector3(0f, 0.58f, 0.18f), Vector3.zero, new Vector3(0.22f, 0.28f, 0.14f), MatNeuFireYellow);
            AddPart(p, "CrustBack", GetBox(), new Vector3(0f, 0.62f, -0.14f), new Vector3(14f, 0f, 0f), new Vector3(0.32f, 0.34f, 0.14f), MatNeuEmberCrust);

            // Hollow flaming tube-hands / cannon forearms pointing forward (+Z) to shoot fire
            AddPart(p, "ShoulderL", GetLowSphere(), new Vector3(-0.27f, 0.68f, 0.04f), Vector3.zero, new Vector3(0.18f, 0.18f, 0.18f), MatNeuEmberCrust);
            AddPart(p, "ShoulderR", GetLowSphere(), new Vector3(0.27f, 0.68f, 0.04f), Vector3.zero, new Vector3(0.18f, 0.18f, 0.18f), MatNeuEmberCrust);
            AddPart(p, "CannonArmL", GetCyl8(), new Vector3(-0.30f, 0.62f, 0.26f), new Vector3(84f, 0f, 4f), new Vector3(0.14f, 0.34f, 0.14f), MatNeuEmberCrust);
            AddPart(p, "CannonArmR", GetCyl8(), new Vector3(0.30f, 0.62f, 0.26f), new Vector3(84f, 0f, -4f), new Vector3(0.14f, 0.34f, 0.14f), MatNeuEmberCrust);
            AddPart(p, "CannonRimL", GetRing(), new Vector3(-0.31f, 0.64f, 0.43f), new Vector3(84f, 0f, 4f), new Vector3(0.17f, 0.17f, 0.17f), MatNeuFireOrange);
            AddPart(p, "CannonRimR", GetRing(), new Vector3(0.31f, 0.64f, 0.43f), new Vector3(84f, 0f, -4f), new Vector3(0.17f, 0.17f, 0.17f), MatNeuFireOrange);
            AddPart(p, "CannonCoreL", GetOcta(), new Vector3(-0.31f, 0.64f, 0.42f), Vector3.zero, new Vector3(0.10f, 0.10f, 0.12f), MatNeuFireYellow);
            AddPart(p, "CannonCoreR", GetOcta(), new Vector3(0.31f, 0.64f, 0.42f), Vector3.zero, new Vector3(0.10f, 0.10f, 0.12f), MatNeuFireYellow);

            // Arched fiery drake neck + horned miniature dragon Head + flame crest
            AddPart(p, "Neck", GetCyl6(), new Vector3(0f, 0.84f, 0.08f), new Vector3(24f, 0f, 0f), new Vector3(0.17f, 0.26f, 0.17f), MatNeuFireOrange);
            Vector3 headPos = new Vector3(0f, 0.99f, 0.18f);
            AddPart(p, "Head", GetBox(), headPos, new Vector3(14f, 0f, 0f), new Vector3(0.22f, 0.18f, 0.32f), MatNeuFireOrange);
            AddPart(p, "Jaw", GetBox(), headPos + new Vector3(0f, -0.09f, 0.02f), new Vector3(32f, 0f, 0f), new Vector3(0.17f, 0.08f, 0.24f), MatNeuFireYellow);
            AddHornPair(p, "DrakeHorn", headPos, 0.08f, 0.08f, -0.04f, 0.24f, 0.05f, -38f, 24f, MatNeuEmberCrust);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.07f, 0.03f, 0.10f), Vector3.zero, new Vector3(0.05f, 0.042f, 0.042f), MatNeuPhoenixCore);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.07f, 0.03f, 0.10f), Vector3.zero, new Vector3(0.05f, 0.042f, 0.042f), MatNeuPhoenixCore);
            AddFlameOrFumePlume(p, "FireBackCrest", new Vector3(0f, 0.80f, -0.08f), 0.76f, 4, MatNeuFireOrange, MatNeuFireYellow, isSmokeFume: false);

            return 1.24f;
        }

        // ---------------------------------------------------------------------
        // TIER 4: Water Elemental (1x1 Reared-Up Coiled Water Serpent, Zero Weapons)
        // ---------------------------------------------------------------------
        private static float BuildNeutralWaterElemental(Transform p)
        {
            // Swirling coiled water base grounded cleanly at Y = 0
            AddPart(p, "WaterBasePool", GetCyl8(), new Vector3(0f, 0.04f, 0f), Vector3.zero, new Vector3(0.68f, 0.08f, 0.68f), MatNeuWaterDeep);
            AddPart(p, "FoamRingBase", GetRing(), new Vector3(0f, 0.06f, 0f), Vector3.zero, new Vector3(0.72f, 0.72f, 0.72f), MatNeuWaterFoam);
            AddPart(p, "Coil1", GetRing(), new Vector3(0f, 0.18f, 0f), new Vector3(6f, 0f, -6f), new Vector3(0.56f, 0.56f, 0.56f), MatNeuWaterCyan);
            AddPart(p, "Coil2", GetCyl8(), new Vector3(-0.06f, 0.36f, -0.06f), new Vector3(14f, 0f, -14f), new Vector3(0.32f, 0.38f, 0.32f), MatNeuWaterDeep);
            AddPart(p, "Coil3", GetCyl8(), new Vector3(0.05f, 0.64f, -0.04f), new Vector3(-16f, 0f, 12f), new Vector3(0.28f, 0.40f, 0.28f), MatNeuWaterCyan);
            AddPart(p, "Coil4", GetCyl8(), new Vector3(0f, 0.92f, 0.04f), new Vector3(22f, 0f, 0f), new Vector3(0.24f, 0.36f, 0.24f), MatNeuWaterDeep);

            // Flowing cascading water tendrils & wave fins (zero weapons)
            AddPart(p, "WaveFinL", GetWedge(), new Vector3(-0.22f, 0.74f, -0.06f), new Vector3(-14f, -18f, 34f), new Vector3(0.07f, 0.42f, 0.22f), MatNeuWaterCyan);
            AddPart(p, "WaveFinR", GetWedge(), new Vector3(0.22f, 0.74f, -0.06f), new Vector3(-14f, 18f, -34f), new Vector3(0.07f, 0.42f, 0.22f), MatNeuWaterCyan);
            AddPart(p, "TendrilL", GetCone6(), new Vector3(-0.24f, 0.44f, 0.16f), new Vector3(148f, 0f, 22f), new Vector3(0.09f, 0.34f, 0.09f), MatNeuWaterFoam);
            AddPart(p, "TendrilR", GetCone6(), new Vector3(0.24f, 0.44f, 0.16f), new Vector3(148f, 0f, -22f), new Vector3(0.09f, 0.34f, 0.09f), MatNeuWaterFoam);

            // Poised sinuous water serpent Head + wave crest fins + glowing foam-cyan eyes
            Vector3 headPos = new Vector3(0f, 1.14f, 0.18f);
            AddPart(p, "Head", GetBox(), headPos, new Vector3(18f, 0f, 0f), new Vector3(0.22f, 0.18f, 0.36f), MatNeuWaterCyan);
            AddPart(p, "SerpentJaw", GetBox(), headPos + new Vector3(0f, -0.08f, 0.02f), new Vector3(34f, 0f, 0f), new Vector3(0.17f, 0.08f, 0.26f), MatNeuWaterDeep);
            AddPart(p, "HeadFinC", GetWedge(), headPos + new Vector3(0f, 0.14f, -0.10f), new Vector3(-34f, 0f, 0f), new Vector3(0.06f, 0.26f, 0.24f), MatNeuWaterFoam);
            AddPart(p, "HeadFinL", GetWedge(), headPos + new Vector3(-0.14f, 0.04f, -0.08f), new Vector3(-24f, -20f, 44f), new Vector3(0.05f, 0.22f, 0.18f), MatNeuWaterFoam);
            AddPart(p, "HeadFinR", GetWedge(), headPos + new Vector3(0.14f, 0.04f, -0.08f), new Vector3(-24f, 20f, -44f), new Vector3(0.05f, 0.22f, 0.18f), MatNeuWaterFoam);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.07f, 0.04f, 0.12f), Vector3.zero, new Vector3(0.05f, 0.042f, 0.042f), MatNeuWaterFoam);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.07f, 0.04f, 0.12f), Vector3.zero, new Vector3(0.05f, 0.042f, 0.042f), MatNeuWaterFoam);

            return 1.36f;
        }

        // ---------------------------------------------------------------------
        // TIER 4: Air Elemental (1x1 Flying Swirling Mini Tornado)
        // ---------------------------------------------------------------------
        private static float BuildNeutralAirElemental(Transform p)
        {
            // Stacked offset tapered wind funnel narrowing toward ground (Y = 0.04)
            AddPart(p, "FunnelTip", GetCone6(), new Vector3(0f, 0.34f, 0f), new Vector3(180f, 0f, 0f), new Vector3(0.24f, 0.30f, 0.24f), MatNeuAirMist);
            AddPart(p, "FunnelRing1", GetRing(), new Vector3(0.03f, 0.22f, 0.02f), new Vector3(12f, 0f, -10f), new Vector3(0.30f, 0.30f, 0.30f), MatNeuAirCloud);
            AddPart(p, "FunnelMid1", GetFrustum6(), new Vector3(-0.04f, 0.62f, -0.02f), new Vector3(184f, 0f, 8f), new Vector3(0.40f, 0.32f, 0.40f), MatNeuAirCloud);
            AddPart(p, "FunnelRing2", GetRing(), new Vector3(-0.03f, 0.50f, 0.02f), new Vector3(-10f, 0f, 14f), new Vector3(0.46f, 0.46f, 0.46f), MatNeuAirGlow);
            AddPart(p, "FunnelMid2", GetFrustum6(), new Vector3(0.03f, 0.94f, 0.01f), new Vector3(176f, 0f, -6f), new Vector3(0.56f, 0.36f, 0.52f), MatNeuAirMist);
            AddPart(p, "FunnelRing3", GetRing(), new Vector3(0f, 0.82f, 0f), new Vector3(14f, 0f, -12f), new Vector3(0.62f, 0.62f, 0.62f), MatNeuAirCloud);

            // Storm cloud chest & misty outstretched storm-arms
            AddPart(p, "StormChest", GetLowSphere(), new Vector3(0f, 0.98f, 0.02f), Vector3.zero, new Vector3(0.52f, 0.34f, 0.40f), MatNeuAirCloud);
            AddPart(p, "CloudShoulderL", GetLowSphere(), new Vector3(-0.30f, 1.06f, 0f), Vector3.zero, new Vector3(0.24f, 0.22f, 0.24f), MatNeuAirCloud);
            AddPart(p, "CloudShoulderR", GetLowSphere(), new Vector3(0.30f, 1.06f, 0f), Vector3.zero, new Vector3(0.24f, 0.22f, 0.24f), MatNeuAirCloud);
            AddPart(p, "WindArmL", GetCone6(), new Vector3(-0.38f, 0.94f, 0.22f), new Vector3(68f, -18f, 18f), new Vector3(0.14f, 0.40f, 0.14f), MatNeuAirMist);
            AddPart(p, "WindArmR", GetCone6(), new Vector3(0.38f, 0.94f, 0.22f), new Vector3(68f, 18f, -18f), new Vector3(0.14f, 0.40f, 0.14f), MatNeuAirMist);

            // Misty storm Head + swirling crown + glowing pale-blue storm eyes
            Vector3 headPos = new Vector3(0f, 1.24f, 0.04f);
            AddPart(p, "Head", GetLowSphere(), headPos, Vector3.zero, new Vector3(0.24f, 0.24f, 0.24f), MatNeuAirCloud);
            AddPart(p, "StormCrown", GetRing(), headPos + new Vector3(0f, 0.10f, 0f), new Vector3(10f, 0f, -8f), new Vector3(0.32f, 0.32f, 0.32f), MatNeuAirGlow);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.06f, 0.02f, 0.115f), Vector3.zero, new Vector3(0.052f, 0.042f, 0.042f), MatNeuAirGlow);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.06f, 0.02f, 0.115f), Vector3.zero, new Vector3(0.052f, 0.042f, 0.042f), MatNeuAirGlow);

            return 1.44f;
        }

        // ---------------------------------------------------------------------
        // TIER 4: Earth Elemental (1x1 Short, Wide, Craggy Boulder Golem)
        // ---------------------------------------------------------------------
        private static float BuildNeutralEarthElemental(Transform p)
        {
            // Squat chunky granite boulder legs grounded at Y = 0
            AddPart(p, "LegRockL", GetOcta(), new Vector3(-0.22f, 0.16f, 0.02f), new Vector3(10f, 18f, 6f), new Vector3(0.30f, 0.34f, 0.32f), MatNeuSlateRock);
            AddPart(p, "LegRockR", GetOcta(), new Vector3(0.22f, 0.16f, -0.02f), new Vector3(-8f, -14f, -8f), new Vector3(0.30f, 0.34f, 0.32f), MatNeuSlateRock);

            // Wide asymmetrical bouldery granite body
            AddPart(p, "TorsoBoulder", GetOcta(), new Vector3(0f, 0.56f, 0f), new Vector3(8f, 12f, -4f), new Vector3(0.74f, 0.58f, 0.62f), MatNeuGranite);
            AddPart(p, "ChestCrag", GetBox(), new Vector3(0.04f, 0.54f, 0.24f), new Vector3(12f, -10f, 8f), new Vector3(0.42f, 0.34f, 0.24f), MatNeuSlateRock);
            AddPart(p, "AmberFissure", GetOcta(), new Vector3(0f, 0.56f, 0.32f), Vector3.zero, new Vector3(0.16f, 0.22f, 0.08f), MatNeuAmberCrack);

            // Asymmetrical craggy boulder shoulders (left higher & more jagged than right)
            AddPart(p, "BoulderShoulderL", GetOcta(), new Vector3(-0.42f, 0.84f, 0f), new Vector3(14f, 22f, 18f), new Vector3(0.38f, 0.36f, 0.36f), MatNeuGranite);
            AddPart(p, "BoulderPeakL", GetCone6(), new Vector3(-0.46f, 0.96f, -0.04f), new Vector3(-12f, 0f, 24f), new Vector3(0.20f, 0.26f, 0.20f), MatNeuSlateRock);
            AddPart(p, "BoulderShoulderR", GetOcta(), new Vector3(0.42f, 0.76f, 0.02f), new Vector3(-12f, -18f, -14f), new Vector3(0.34f, 0.32f, 0.34f), MatNeuSlateRock);

            // Heavy rocky boulder arms & massive fists
            AddPart(p, "RockArmL", GetBox(), new Vector3(-0.48f, 0.50f, 0.12f), new Vector3(-18f, 10f, -12f), new Vector3(0.22f, 0.38f, 0.24f), MatNeuGranite);
            AddPart(p, "RockArmR", GetBox(), new Vector3(0.48f, 0.46f, 0.14f), new Vector3(-24f, -8f, 12f), new Vector3(0.22f, 0.38f, 0.24f), MatNeuGranite);
            AddPart(p, "RockFistL", GetOcta(), new Vector3(-0.52f, 0.26f, 0.22f), new Vector3(12f, 20f, 0f), new Vector3(0.28f, 0.26f, 0.28f), MatNeuSlateRock);
            AddPart(p, "RockFistR", GetOcta(), new Vector3(0.52f, 0.24f, 0.24f), new Vector3(-10f, -16f, 0f), new Vector3(0.28f, 0.26f, 0.28f), MatNeuSlateRock);

            // Chunky recessed crag Head + glowing amber eye cracks
            Vector3 headPos = new Vector3(0f, 0.92f, 0.12f);
            AddPart(p, "Head", GetOcta(), headPos, new Vector3(6f, 8f, 0f), new Vector3(0.34f, 0.28f, 0.32f), MatNeuGranite);
            AddPart(p, "EyeL", GetBox(), headPos + new Vector3(-0.07f, 0.02f, 0.14f), new Vector3(0f, 0f, -12f), new Vector3(0.075f, 0.036f, 0.04f), MatNeuAmberCrack);
            AddPart(p, "EyeR", GetBox(), headPos + new Vector3(0.07f, 0.02f, 0.14f), new Vector3(0f, 0f, 12f), new Vector3(0.075f, 0.036f, 0.04f), MatNeuAmberCrack);

            return 1.18f;
        }

        // ---------------------------------------------------------------------
        // TIER 5: Mummy (1x1 Bandage-Wrapped Pharaoh Undead)
        // ---------------------------------------------------------------------
        private static float BuildNeutralMummy(Transform p)
        {
            // Bandage-wrapped legs & layered wrapping rings grounded at Y = 0
            AddPart(p, "LegL", GetCyl6(), new Vector3(-0.10f, 0.26f, 0f), Vector3.zero, new Vector3(0.115f, 0.52f, 0.115f), MatNeuLinen);
            AddPart(p, "LegR", GetCyl6(), new Vector3(0.10f, 0.26f, 0f), Vector3.zero, new Vector3(0.115f, 0.52f, 0.115f), MatNeuLinen);
            AddPart(p, "WrapLegL", GetRing(), new Vector3(-0.10f, 0.24f, 0f), Vector3.zero, new Vector3(0.13f, 0.13f, 0.13f), MatNeuAgedWrap);
            AddPart(p, "WrapLegR", GetRing(), new Vector3(0.10f, 0.30f, 0f), Vector3.zero, new Vector3(0.13f, 0.13f, 0.13f), MatNeuAgedWrap);

            // Bandaged torso with alternating tan/ivory wrap layers & golden pharaoh collar
            AddPart(p, "WaistCloth", GetFrustum6(), new Vector3(0f, 0.36f, 0f), Vector3.zero, new Vector3(0.36f, 0.26f, 0.28f), MatNeuAgedWrap);
            AddPart(p, "Torso", GetBox(), new Vector3(0f, 0.72f, 0f), new Vector3(8f, 0f, 0f), new Vector3(0.32f, 0.42f, 0.22f), MatNeuLinen);
            AddPart(p, "WrapChest1", GetBox(), new Vector3(0f, 0.64f, 0.01f), new Vector3(8f, 0f, 8f), new Vector3(0.34f, 0.08f, 0.24f), MatNeuAgedWrap);
            AddPart(p, "WrapChest2", GetBox(), new Vector3(0f, 0.78f, 0.01f), new Vector3(8f, 0f, -6f), new Vector3(0.34f, 0.08f, 0.24f), MatNeuAgedWrap);
            AddPart(p, "PharaohCollar", GetFrustum6(), new Vector3(0f, 0.84f, 0.01f), Vector3.zero, new Vector3(0.46f, 0.14f, 0.34f), MatGold);

            // Outstretched cursing arms with trailing loose bandage strips
            AddPart(p, "ArmL", GetCyl6(), new Vector3(-0.22f, 0.78f, 0.16f), new Vector3(68f, 0f, 10f), new Vector3(0.095f, 0.38f, 0.095f), MatNeuLinen);
            AddPart(p, "ArmR", GetCyl6(), new Vector3(0.22f, 0.80f, 0.18f), new Vector3(76f, 0f, -10f), new Vector3(0.095f, 0.38f, 0.095f), MatNeuLinen);
            AddPart(p, "BandageStripL", GetWedge(), new Vector3(-0.24f, 0.62f, 0.28f), new Vector3(174f, 0f, 0f), new Vector3(0.055f, 0.28f, 0.03f), MatNeuAgedWrap);
            AddPart(p, "BandageStripR", GetWedge(), new Vector3(0.24f, 0.64f, 0.30f), new Vector3(174f, 0f, 0f), new Vector3(0.055f, 0.28f, 0.03f), MatNeuAgedWrap);

            // Bandaged Head + striped dark-green & gold pharaoh nemes headdress + glowing sunken eyes
            Vector3 headPos = new Vector3(0f, 1.07f, 0.04f);
            AddPart(p, "Head", GetLowSphere(), headPos, Vector3.zero, new Vector3(0.20f, 0.23f, 0.21f), MatNeuLinen);
            AddPart(p, "HeadWrap", GetBox(), headPos + new Vector3(0f, -0.04f, 0.02f), Vector3.zero, new Vector3(0.21f, 0.07f, 0.20f), MatNeuAgedWrap);
            AddPart(p, "NemesCrown", GetBox(), headPos + new Vector3(0f, 0.07f, -0.02f), new Vector3(-8f, 0f, 0f), new Vector3(0.32f, 0.14f, 0.26f), MatNeuPharaohGreen);
            AddPart(p, "NemesBand", GetBox(), headPos + new Vector3(0f, 0.07f, 0.08f), Vector3.zero, new Vector3(0.26f, 0.05f, 0.09f), MatGold);
            AddPart(p, "NemesFlapL", GetWedge(), headPos + new Vector3(-0.16f, -0.10f, 0.01f), new Vector3(172f, 0f, 10f), new Vector3(0.11f, 0.34f, 0.12f), MatNeuPharaohGreen);
            AddPart(p, "NemesFlapR", GetWedge(), headPos + new Vector3(0.16f, -0.10f, 0.01f), new Vector3(172f, 0f, -10f), new Vector3(0.11f, 0.34f, 0.12f), MatNeuPharaohGreen);
            AddPart(p, "NemesStripeL", GetBox(), headPos + new Vector3(-0.16f, -0.10f, 0.07f), new Vector3(0f, 0f, 10f), new Vector3(0.09f, 0.05f, 0.04f), MatGold);
            AddPart(p, "NemesStripeR", GetBox(), headPos + new Vector3(0.16f, -0.10f, 0.07f), new Vector3(0f, 0f, -10f), new Vector3(0.09f, 0.05f, 0.04f), MatGold);
            AddPart(p, "UraeusCrest", GetCone6(), headPos + new Vector3(0f, 0.14f, 0.12f), new Vector3(16f, 0f, 0f), new Vector3(0.05f, 0.12f, 0.05f), MatGold);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.045f, 0.015f, 0.102f), Vector3.zero, new Vector3(0.040f, 0.032f, 0.032f), MatNeuEmeraldRune);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.045f, 0.015f, 0.102f), Vector3.zero, new Vector3(0.040f, 0.032f, 0.032f), MatNeuEmeraldRune);

            return 1.32f;
        }

        // ---------------------------------------------------------------------
        // TIER 6: Death Knight (2x2 Large Dark Counterpart of Haven Champion)
        // ---------------------------------------------------------------------
        private static float BuildNeutralDeathKnight(Transform p)
        {
            // Dark skeletal iron-barded warhorse grounded at Y = 0
            Vector3 neckTop = AddQuadrupedBody(
                p,
                bodyW: 0.52f,
                bodyH: 0.42f,
                bodyLen: 1.08f,
                legH: 0.58f,
                legThick: 0.13f,
                neckLen: 0.44f,
                neckPitchDeg: 26f,
                coatMat: MatNeuDarkPlate,
                legMat: MatCharBone,
                hoofMat: MatNeuDarkPlate,
                tailMat: MatNeuBloodCrimson,
                archedTail: false);

            // Spiked charcoal-black & crimson horse barding
            AddPart(p, "HorseBarding", GetBox(), new Vector3(0f, 0.80f, -0.02f), Vector3.zero, new Vector3(0.58f, 0.32f, 0.86f), MatNeuDarkPlate);
            AddPart(p, "HorseClothL", GetBox(), new Vector3(-0.30f, 0.64f, -0.02f), Vector3.zero, new Vector3(0.04f, 0.34f, 0.72f), MatNeuBloodCrimson);
            AddPart(p, "HorseClothR", GetBox(), new Vector3(0.30f, 0.64f, -0.02f), Vector3.zero, new Vector3(0.04f, 0.34f, 0.72f), MatNeuBloodCrimson);
            AddPart(p, "HorseChestArmor", GetShieldHeater(), new Vector3(0f, 0.76f, 0.56f), new Vector3(-12f, 0f, 0f), new Vector3(0.44f, 0.42f, 0.12f), MatNeuDarkPlate);

            // Skeletal armored warhorse MountHead + glowing emerald eyes
            Vector3 mountHeadPos = neckTop + new Vector3(0f, 0.04f, 0.16f);
            AddPart(p, "MountHead", GetBox(), mountHeadPos, new Vector3(36f, 0f, 0f), new Vector3(0.24f, 0.24f, 0.46f), MatBone);
            AddPart(p, "HorseFacePlate", GetBox(), mountHeadPos + new Vector3(0f, 0.06f, 0.04f), new Vector3(36f, 0f, 0f), new Vector3(0.25f, 0.10f, 0.40f), MatNeuDarkPlate);
            AddPart(p, "HorseEyeL", GetOcta(), mountHeadPos + new Vector3(-0.10f, 0.04f, 0.08f), Vector3.zero, new Vector3(0.048f, 0.044f, 0.044f), MatNeuEmeraldRune);
            AddPart(p, "HorseEyeR", GetOcta(), mountHeadPos + new Vector3(0.10f, 0.04f, 0.08f), Vector3.zero, new Vector3(0.048f, 0.044f, 0.044f), MatNeuEmeraldRune);

            // Evil Dark Knight seated in saddle ("RiderHelm" / "ChampHornL/R" / "RiderTorso" / "RiderPauldronL/R")
            AddPart(p, "RiderTorso", GetBox(), new Vector3(0f, 1.18f, -0.04f), new Vector3(8f, 0f, 0f), new Vector3(0.38f, 0.44f, 0.26f), MatNeuDarkPlate);
            AddPart(p, "RiderChestRune", GetOcta(), new Vector3(0f, 1.20f, 0.10f), Vector3.zero, new Vector3(0.11f, 0.16f, 0.05f), MatNeuEmeraldRune);
            AddPart(p, "RiderPauldronL", GetLowSphere(), new Vector3(-0.26f, 1.36f, -0.04f), Vector3.zero, new Vector3(0.22f, 0.20f, 0.24f), MatNeuDarkPlate);
            AddPart(p, "RiderPauldronR", GetLowSphere(), new Vector3(0.26f, 1.36f, -0.04f), Vector3.zero, new Vector3(0.22f, 0.20f, 0.24f), MatNeuDarkPlate);
            AddPart(p, "PauldronSpikeL", GetCone6(), new Vector3(-0.34f, 1.46f, -0.04f), new Vector3(0f, 0f, 36f), new Vector3(0.07f, 0.18f, 0.07f), MatSilver);
            AddPart(p, "PauldronSpikeR", GetCone6(), new Vector3(0.34f, 1.46f, -0.04f), new Vector3(0f, 0f, -36f), new Vector3(0.07f, 0.18f, 0.07f), MatSilver);
            AddPart(p, "RiderCloak", GetWedge(), new Vector3(0f, 1.06f, -0.26f), new Vector3(-26f, 0f, 0f), new Vector3(0.46f, 0.68f, 0.10f), MatNeuBloodCrimson);

            // Horned Dark Knight Helm + glowing emerald visor slit
            Vector3 riderHeadPos = new Vector3(0f, 1.54f, -0.02f);
            AddPart(p, "RiderHelm", GetCyl6(), riderHeadPos, Vector3.zero, new Vector3(0.24f, 0.26f, 0.25f), MatNeuDarkPlate);
            AddPart(p, "ChampHornL", GetCone6(), riderHeadPos + new Vector3(-0.13f, 0.10f, 0f), new Vector3(-16f, 0f, 42f), new Vector3(0.065f, 0.28f, 0.065f), MatBone);
            AddPart(p, "ChampHornR", GetCone6(), riderHeadPos + new Vector3(0.13f, 0.10f, 0f), new Vector3(-16f, 0f, -42f), new Vector3(0.065f, 0.28f, 0.065f), MatBone);
            AddPart(p, "VisorGlow", GetBox(), riderHeadPos + new Vector3(0f, 0.02f, 0.125f), Vector3.zero, new Vector3(0.16f, 0.042f, 0.03f), MatNeuEmeraldRune);

            // Heater dark shield on left & jagged runeblade lance on right
            AddPart(p, "DarkShield", GetShieldHeater(), new Vector3(-0.34f, 1.14f, 0.16f), new Vector3(0f, -24f, 0f), new Vector3(0.34f, 0.44f, 0.07f), MatNeuBloodCrimson);
            AddPart(p, "LanceShaft", GetCyl6(), new Vector3(0.30f, 1.18f, 0.46f), new Vector3(82f, 0f, 0f), new Vector3(0.06f, 1.66f, 0.06f), MatNeuDarkPlate);
            AddPart(p, "LanceBlade", GetCone6(), new Vector3(0.30f, 1.30f, 1.28f), new Vector3(82f, 0f, 0f), new Vector3(0.12f, 0.42f, 0.07f), MatNeuEmeraldRune);

            return 1.84f;
        }

        // ---------------------------------------------------------------------
        // TIER 6: Manticore (2x2 Large Flying Lion-Body + Bat Wings + Horned Humanoid Face + Scorpion Tail)
        // ---------------------------------------------------------------------
        private static float BuildNeutralManticore(Transform p)
        {
            // Muscular russet-brown lion body grounded at Y = 0
            Vector3 neckTop = AddQuadrupedBody(
                p,
                bodyW: 0.56f,
                bodyH: 0.44f,
                bodyLen: 1.04f,
                legH: 0.52f,
                legThick: 0.15f,
                neckLen: 0.30f,
                neckPitchDeg: 32f,
                coatMat: MatNeuLionCoat,
                legMat: MatNeuLionCoat,
                hoofMat: MatBone,
                tailMat: MatNeuLionMane,
                archedTail: true);

            // Shaggy dark-brown lion mane ruff framing the head & shoulders
            AddPart(p, "LionMane", GetLowSphere(), neckTop + new Vector3(0f, -0.06f, 0.04f), Vector3.zero, new Vector3(0.56f, 0.50f, 0.46f), MatNeuLionMane);

            // Menacing horned humanoid face ("Head") framed by shaggy lion mane
            Vector3 headPos = neckTop + new Vector3(0f, 0.04f, 0.18f);
            AddPart(p, "Head", GetLowSphere(), headPos, Vector3.zero, new Vector3(0.28f, 0.30f, 0.28f), MatSkin);
            AddPart(p, "FierceBrow", GetBox(), headPos + new Vector3(0f, 0.08f, 0.11f), new Vector3(14f, 0f, 0f), new Vector3(0.24f, 0.06f, 0.10f), MatNeuLionMane);
            AddPart(p, "FangL", GetCone6(), headPos + new Vector3(-0.06f, -0.09f, 0.13f), new Vector3(176f, 0f, 0f), new Vector3(0.035f, 0.09f, 0.035f), MatBone);
            AddPart(p, "FangR", GetCone6(), headPos + new Vector3(0.06f, -0.09f, 0.13f), new Vector3(176f, 0f, 0f), new Vector3(0.035f, 0.09f, 0.035f), MatBone);
            AddHornPair(p, "MantiHorn", headPos, 0.11f, 0.11f, -0.02f, 0.32f, 0.06f, -26f, 34f, MatNeuDarkPlate);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.065f, 0.02f, 0.14f), Vector3.zero, new Vector3(0.048f, 0.038f, 0.038f), MatNeuAmberCrack);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.065f, 0.02f, 0.14f), Vector3.zero, new Vector3(0.048f, 0.038f, 0.038f), MatNeuAmberCrack);

            // Large leathery dark bat wings
            AddPart(p, "WingL", GetBatWingLeft(), new Vector3(-0.20f, 0.86f, 0.08f), new Vector3(10f, 16f, -10f), new Vector3(0.84f, 0.88f, 0.72f), MatNeuBatLeather);
            AddPart(p, "WingR", GetBatWingRight(), new Vector3(0.20f, 0.86f, 0.08f), new Vector3(10f, -16f, 10f), new Vector3(0.84f, 0.88f, 0.72f), MatNeuBatLeather);

            // Long curved segmented scorpion tail arching overhead with glowing venom stinger
            AddPart(p, "ScorpTail1", GetCyl6(), new Vector3(0f, 0.96f, -0.62f), new Vector3(-24f, 0f, 0f), new Vector3(0.14f, 0.42f, 0.14f), MatNeuLionMane);
            AddPart(p, "ScorpTail2", GetCyl6(), new Vector3(0f, 1.32f, -0.58f), new Vector3(16f, 0f, 0f), new Vector3(0.12f, 0.38f, 0.12f), MatNeuLionCoat);
            AddPart(p, "ScorpTail3", GetCyl6(), new Vector3(0f, 1.56f, -0.34f), new Vector3(64f, 0f, 0f), new Vector3(0.11f, 0.36f, 0.11f), MatNeuLionMane);
            AddPart(p, "VenomBulb", GetLowSphere(), new Vector3(0f, 1.62f, -0.10f), Vector3.zero, new Vector3(0.18f, 0.16f, 0.20f), MatNeuVenomGlow);
            AddPart(p, "VenomStinger", GetCone6(), new Vector3(0f, 1.58f, 0.04f), new Vector3(114f, 0f, 0f), new Vector3(0.09f, 0.26f, 0.09f), MatNeuVenomGlow);

            return 1.76f;
        }

        // ---------------------------------------------------------------------
        // TIER 7: Phoenix (2x2 Large Flying Avian Fire Spirit)
        // ---------------------------------------------------------------------
        private static float BuildNeutralPhoenix(Transform p)
        {
            float hoverY = 0.50f;

            // Subtle fiery updraft plume beneath hovering phoenix
            AddPart(p, "FlameDraft", GetCone6(), new Vector3(0f, 0.02f, -0.06f), Vector3.zero, new Vector3(0.32f, 0.48f, 0.32f), MatNeuFireOrange);

            // Sleek sculpted avian bird body hovering above ground
            AddPart(p, "BirdTorso", GetLowSphere(), new Vector3(0f, hoverY + 0.44f, 0.02f), new Vector3(24f, 0f, 0f), new Vector3(0.46f, 0.42f, 0.72f), MatNeuFireOrange);
            AddPart(p, "BirdBreast", GetLowSphere(), new Vector3(0f, hoverY + 0.50f, 0.24f), Vector3.zero, new Vector3(0.40f, 0.36f, 0.40f), MatNeuFireYellow);
            AddPart(p, "TalonL", GetCone6(), new Vector3(-0.14f, hoverY + 0.18f, 0.08f), new Vector3(148f, 0f, 10f), new Vector3(0.08f, 0.22f, 0.08f), MatNeuPhoenixCore);
            AddPart(p, "TalonR", GetCone6(), new Vector3(0.14f, hoverY + 0.18f, 0.08f), new Vector3(148f, 0f, -10f), new Vector3(0.08f, 0.22f, 0.08f), MatNeuPhoenixCore);

            // Graceful arched fiery neck + sculpted raptor Head + sharp hooked Beak + flame CrownCrest
            AddPart(p, "Neck", GetCyl6(), new Vector3(0f, hoverY + 0.78f, 0.30f), new Vector3(18f, 0f, 0f), new Vector3(0.18f, 0.38f, 0.20f), MatNeuFireYellow);
            Vector3 headPos = new Vector3(0f, hoverY + 1.02f, 0.40f);
            AddPart(p, "Head", GetLowSphere(), headPos, Vector3.zero, new Vector3(0.24f, 0.24f, 0.28f), MatNeuFireYellow);
            AddPart(p, "Beak", GetCone6(), headPos + new Vector3(0f, -0.02f, 0.16f), new Vector3(102f, 0f, 0f), new Vector3(0.10f, 0.22f, 0.10f), MatNeuPhoenixCore);
            AddPart(p, "CrownCrest", GetWedge(), headPos + new Vector3(0f, 0.18f, -0.08f), new Vector3(-36f, 0f, 0f), new Vector3(0.08f, 0.34f, 0.28f), MatNeuFireOrange);
            AddPart(p, "EyeL", GetOcta(), headPos + new Vector3(-0.09f, 0.03f, 0.10f), Vector3.zero, new Vector3(0.055f, 0.045f, 0.045f), MatNeuPhoenixCore);
            AddPart(p, "EyeR", GetOcta(), headPos + new Vector3(0.09f, 0.03f, 0.10f), Vector3.zero, new Vector3(0.055f, 0.045f, 0.045f), MatNeuPhoenixCore);

            // Wide sweeping multi-layered fiery avian wings
            AddPart(p, "WingOuterL", GetFeatherWingLeft(), new Vector3(-0.18f, hoverY + 0.56f, 0.08f), new Vector3(10f, 14f, -14f), new Vector3(0.92f, 0.96f, 0.76f), MatNeuFireOrange);
            AddPart(p, "WingOuterR", GetFeatherWingRight(), new Vector3(0.18f, hoverY + 0.56f, 0.08f), new Vector3(10f, -14f, 14f), new Vector3(0.92f, 0.96f, 0.76f), MatNeuFireOrange);
            AddPart(p, "WingInnerL", GetFeatherWingLeft(), new Vector3(-0.16f, hoverY + 0.58f, 0.14f), new Vector3(12f, 18f, -8f), new Vector3(0.72f, 0.76f, 0.62f), MatNeuFireYellow);
            AddPart(p, "WingInnerR", GetFeatherWingRight(), new Vector3(0.16f, hoverY + 0.58f, 0.14f), new Vector3(12f, -18f, 8f), new Vector3(0.72f, 0.76f, 0.62f), MatNeuFireYellow);

            // Streaming multi-plume flame tail trailing behind (-Z)
            AddPart(p, "TailPlumeC", GetWedge(), new Vector3(0f, hoverY + 0.36f, -0.64f), new Vector3(-76f, 0f, 0f), new Vector3(0.24f, 0.74f, 0.12f), MatNeuFireYellow);
            AddPart(p, "TailPlumeL", GetWedge(), new Vector3(-0.22f, hoverY + 0.30f, -0.58f), new Vector3(-72f, -18f, 14f), new Vector3(0.18f, 0.64f, 0.10f), MatNeuFireOrange);
            AddPart(p, "TailPlumeR", GetWedge(), new Vector3(0.22f, hoverY + 0.30f, -0.58f), new Vector3(-72f, 18f, -14f), new Vector3(0.18f, 0.64f, 0.10f), MatNeuFireOrange);

            return 1.94f;
        }
    }
}
