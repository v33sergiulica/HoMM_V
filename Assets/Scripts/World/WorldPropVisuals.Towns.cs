using System.Collections.Generic;
using UnityEngine;

namespace HommClone.World
{
    /// <summary>
    /// Procedural 3D World Map citadels for Inferno, Sylvan, Dungeon, Academy, and Fortress.
    /// All citadels are grounded at local y = 0 with a normalized ~1.76 footprint and -Z gatehouse
    /// matching Haven and Necropolis, and expose an excluded OwnerFlag for per-player tinting.
    /// </summary>
    public static partial class WorldPropVisuals
    {
        private static Mesh GetDome8Mesh() => GetOrCreateMesh("Dome8Bottom", () => BuildDomeBottomAnchored(8, 3));
        private static Mesh GetCanopyDomeMesh() => GetOrCreateMesh("CanopyDome8", () => BuildDomeBottomAnchored(8, 2));
        private static Mesh GetFlatRing12Mesh() => GetOrCreateMesh("FlatRing12", () => BuildFlatRingMesh(12, 0.36f, 0.50f, 0.08f));

        private static Mesh BuildDomeBottomAnchored(int sides, int rings)
        {
            List<Vector3> v = new List<Vector3>();
            List<int> t = new List<int>();
            float step = Mathf.PI * 2f / sides;
            Vector3 botCenter = Vector3.zero;
            Vector3 topTip = new Vector3(0f, 1f, 0f);

            for (int r = 0; r < rings; r++)
            {
                float phi0 = (Mathf.PI * 0.5f) * (r / (float)rings);
                float phi1 = (Mathf.PI * 0.5f) * ((r + 1) / (float)rings);
                float y0 = Mathf.Sin(phi0);
                float rad0 = Mathf.Cos(phi0) * 0.5f;
                float y1 = Mathf.Sin(phi1);
                float rad1 = Mathf.Cos(phi1) * 0.5f;

                for (int i = 0; i < sides; i++)
                {
                    float a0 = i * step;
                    float a1 = (i + 1) * step;
                    Vector3 p00 = new Vector3(Mathf.Cos(a0) * rad0, y0, Mathf.Sin(a0) * rad0);
                    Vector3 p10 = new Vector3(Mathf.Cos(a1) * rad0, y0, Mathf.Sin(a1) * rad0);

                    if (r == 0)
                    {
                        AddTri(v, t, botCenter, p00, p10);
                    }

                    if (r == rings - 1)
                    {
                        AddTri(v, t, p00, topTip, p10);
                    }
                    else
                    {
                        Vector3 p01 = new Vector3(Mathf.Cos(a0) * rad1, y1, Mathf.Sin(a0) * rad1);
                        Vector3 p11 = new Vector3(Mathf.Cos(a1) * rad1, y1, Mathf.Sin(a1) * rad1);
                        AddQuad(v, t, p00, p01, p11, p10);
                    }
                }
            }

            return FinalizeMesh($"Mesh_Prop_Dome_{sides}_{rings}", v, t);
        }

        private static Mesh BuildFlatRingMesh(int sides, float innerR, float outerR, float height)
        {
            List<Vector3> v = new List<Vector3>();
            List<int> t = new List<int>();
            float step = Mathf.PI * 2f / sides;
            float halfH = height * 0.5f;

            for (int i = 0; i < sides; i++)
            {
                float a0 = i * step;
                float a1 = (i + 1) * step;
                float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0);
                float c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);

                Vector3 ti0 = new Vector3(c0 * innerR,  halfH, s0 * innerR);
                Vector3 to0 = new Vector3(c0 * outerR,  halfH, s0 * outerR);
                Vector3 ti1 = new Vector3(c1 * innerR,  halfH, s1 * innerR);
                Vector3 to1 = new Vector3(c1 * outerR,  halfH, s1 * outerR);

                Vector3 bi0 = new Vector3(c0 * innerR, -halfH, s0 * innerR);
                Vector3 bo0 = new Vector3(c0 * outerR, -halfH, s0 * outerR);
                Vector3 bi1 = new Vector3(c1 * innerR, -halfH, s1 * innerR);
                Vector3 bo1 = new Vector3(c1 * outerR, -halfH, s1 * outerR);

                AddQuad(v, t, ti0, ti1, to1, to0); // Top
                AddQuad(v, t, bo0, bo1, bi1, bi0); // Bottom
                AddQuad(v, t, bo0, to0, to1, bo1); // Outer
                AddQuad(v, t, bi1, ti1, ti0, bi0); // Inner
            }

            return FinalizeMesh("Mesh_Prop_FlatRing", v, t);
        }

        // =====================================================================
        // INFERNO CITADEL: Volcanic obsidian fortress, lava fissures, demon horns & braziers
        // =====================================================================
        private static void BuildInfernoCitadel(Transform root, out GameObject flagBannerObj)
        {
            Material obsidianMat = GetMaterial("Inferno_Obsidian", new Color(0.14f, 0.12f, 0.13f, 1f), 0.24f, 0.22f);
            Material basaltMat   = GetMaterial("Inferno_Basalt",   new Color(0.24f, 0.18f, 0.17f, 1f), 0.16f, 0.14f);
            Material ironMat     = GetMaterial("Inferno_DarkIron", new Color(0.32f, 0.18f, 0.16f, 1f), 0.42f, 0.62f);
            Material hornMat     = GetMaterial("Inferno_HornBone", new Color(0.46f, 0.34f, 0.26f, 1f), 0.26f, 0.12f);
            Material lavaMat     = GetMaterial("Inferno_Lava",     new Color(1.00f, 0.38f, 0.06f, 1f), 0.30f, 0f,
                emission: new Color(1.35f, 0.42f, 0.05f));
            Material emberMat    = GetMaterial("Inferno_Ember",    new Color(1.00f, 0.66f, 0.12f, 1f), 0.24f, 0f,
                emission: new Color(1.45f, 0.72f, 0.10f));
            Material gateVoid    = GetMaterial("Inferno_GateVoid", new Color(0.08f, 0.03f, 0.02f, 1f), 0.05f, 0f);
            Material poleMat     = GetMaterial("Iron_Pole",        new Color(0.32f, 0.32f, 0.35f, 1f), 0.30f, 0.45f);
            Material flagMat     = GetMaterial("FlagClothBase",    Color.white, 0.16f, 0f);

            Mesh box = GetUnitBoxMesh();
            Mesh cyl = GetCylinder8Mesh();
            Mesh cone = GetCone8Mesh();
            Mesh rock = GetFacetedRockMesh(401);

            // Jagged volcanic basalt plinth + glowing molten fissures
            AddPart(root, "VolcanicPlinth", box, obsidianMat, Vector3.zero, new Vector3(1.74f, 0.11f, 1.74f));
            AddPart(root, "LavaCrackMain",  box, lavaMat, new Vector3(0f, 0.105f, -0.05f), new Vector3(1.52f, 0.02f, 0.11f), Quaternion.Euler(0f, 26f, 0f));
            AddPart(root, "LavaCrackCross", box, lavaMat, new Vector3(0f, 0.105f,  0.04f), new Vector3(1.44f, 0.02f, 0.09f), Quaternion.Euler(0f, -34f, 0f));
            AddPart(root, "LavaMoatFront",  box, lavaMat, new Vector3(0f, 0.106f, -0.58f), new Vector3(0.95f, 0.02f, 0.08f));

            // Jagged volcanic crag rocks flanking rear corners
            AddPart(root, "CragBL", rock, basaltMat, new Vector3(-0.74f, 0.04f,  0.66f), new Vector3(0.56f, 0.58f, 0.52f), Quaternion.Euler(0f, 22f, 0f));
            AddPart(root, "CragBR", rock, basaltMat, new Vector3( 0.74f, 0.04f,  0.66f), new Vector3(0.58f, 0.62f, 0.54f), Quaternion.Euler(0f, -38f, 0f));

            // Spiked basalt curtain walls
            AddPart(root, "WallBack",   box, basaltMat, new Vector3(0f, 0.11f,  0.68f), new Vector3(1.48f, 0.46f, 0.17f));
            AddPart(root, "WallLeft",   box, basaltMat, new Vector3(-0.68f, 0.11f, 0f), new Vector3(0.17f, 0.46f, 1.48f));
            AddPart(root, "WallRight",  box, basaltMat, new Vector3( 0.68f, 0.11f, 0f), new Vector3(0.17f, 0.46f, 1.48f));
            AddPart(root, "WallFrontL", box, basaltMat, new Vector3(-0.46f, 0.11f, -0.68f), new Vector3(0.48f, 0.46f, 0.17f));
            AddPart(root, "WallFrontR", box, basaltMat, new Vector3( 0.46f, 0.11f, -0.68f), new Vector3(0.48f, 0.46f, 0.17f));

            // 4 corner spiked iron-basalt bastions + glowing ember braziers
            Vector3[] corners =
            {
                new Vector3(-0.69f, 0.11f, -0.69f),
                new Vector3( 0.69f, 0.11f, -0.69f),
                new Vector3(-0.69f, 0.11f,  0.69f),
                new Vector3( 0.69f, 0.11f,  0.69f)
            };
            for (int i = 0; i < corners.Length; i++)
            {
                Vector3 c = corners[i];
                AddPart(root, $"Bastion_{i}", cyl, obsidianMat, c, new Vector3(0.32f, 0.72f, 0.32f));
                AddPart(root, $"BastionRim_{i}", cyl, ironMat, c + new Vector3(0f, 0.68f, 0f), new Vector3(0.37f, 0.08f, 0.37f));
                AddPart(root, $"BastionSpike_{i}", cone, ironMat, c + new Vector3(0f, 0.75f, 0f), new Vector3(0.20f, 0.42f, 0.20f));
                // Glowing brazier bowl beside front and rear towers
                float bx = c.x * 0.78f;
                float bz = c.z * 0.78f;
                AddPart(root, $"BrazierBowl_{i}", cyl, ironMat, new Vector3(bx, 0.56f, bz), new Vector3(0.14f, 0.09f, 0.14f));
                AddPart(root, $"BrazierFlame_{i}", cone, emberMat, new Vector3(bx, 0.64f, bz), new Vector3(0.11f, 0.22f, 0.11f));
            }

            // Demonic Gatehouse facing -Z
            AddPart(root, "GateBody",  box, obsidianMat, new Vector3(0f, 0.11f, -0.71f), new Vector3(0.56f, 0.68f, 0.28f));
            AddPart(root, "GateVoid",  box, gateVoid,    new Vector3(0f, 0.11f, -0.855f), new Vector3(0.28f, 0.42f, 0.05f));
            AddPart(root, "GateArch",  box, lavaMat,     new Vector3(0f, 0.53f, -0.84f),  new Vector3(0.34f, 0.05f, 0.06f));
            AddPart(root, "GateSpikeL", cone, hornMat, new Vector3(-0.22f, 0.76f, -0.76f), new Vector3(0.10f, 0.30f, 0.10f), Quaternion.Euler(-16f, 0f, 18f));
            AddPart(root, "GateSpikeR", cone, hornMat, new Vector3( 0.22f, 0.76f, -0.76f), new Vector3(0.10f, 0.30f, 0.10f), Quaternion.Euler(-16f, 0f, -18f));

            // Central Obsidian Demon-Spire Keep + glowing magma core window
            AddPart(root, "KeepBase",  box, obsidianMat, new Vector3(0f, 0.11f, 0.06f), new Vector3(0.80f, 0.84f, 0.76f));
            AddPart(root, "KeepUpper", cyl, obsidianMat, new Vector3(0f, 0.95f, 0.06f), new Vector3(0.54f, 0.52f, 0.54f));
            AddPart(root, "KeepSpire", cone, ironMat,    new Vector3(0f, 1.45f, 0.06f), new Vector3(0.42f, 0.66f, 0.42f));
            AddPart(root, "CoreGlowF", box, lavaMat,     new Vector3(0f, 0.64f, -0.33f), new Vector3(0.18f, 0.46f, 0.04f));
            AddPart(root, "CoreGlowL", box, lavaMat,     new Vector3(-0.41f, 0.64f, 0.06f), new Vector3(0.04f, 0.42f, 0.16f));
            AddPart(root, "CoreGlowR", box, lavaMat,     new Vector3( 0.41f, 0.64f, 0.06f), new Vector3(0.04f, 0.42f, 0.16f));

            // Sweeping curved Demon-Horn Crown flanking the central spire
            AddPart(root, "HornBaseL", cone, hornMat, new Vector3(-0.34f, 0.94f, 0.04f), new Vector3(0.18f, 0.46f, 0.18f), Quaternion.Euler(0f, 0f, 36f));
            AddPart(root, "HornTipL",  cone, hornMat, new Vector3(-0.56f, 1.32f, 0.04f), new Vector3(0.13f, 0.54f, 0.13f), Quaternion.Euler(0f, 0f, -18f));
            AddPart(root, "HornBaseR", cone, hornMat, new Vector3( 0.34f, 0.94f, 0.04f), new Vector3(0.18f, 0.46f, 0.18f), Quaternion.Euler(0f, 0f, -36f));
            AddPart(root, "HornTipR",  cone, hornMat, new Vector3( 0.56f, 1.32f, 0.04f), new Vector3(0.13f, 0.54f, 0.13f), Quaternion.Euler(0f, 0f, 18f));

            // Player ownership flag atop spire
            AddPart(root, "FlagPole", cyl, poleMat, new Vector3(0f, 1.98f, 0.06f), new Vector3(0.036f, 0.52f, 0.036f));
            flagBannerObj = AddPart(root, "OwnerFlag", GetSwallowtailFlagMesh(), flagMat, new Vector3(0f, 2.38f, 0.06f), new Vector3(0.50f, 0.24f, 0.035f));
        }

        // =====================================================================
        // SYLVAN CITADEL: Ancient Great Tree keep, splayed roots, emerald canopy & golden towers
        // =====================================================================
        private static void BuildSylvanCitadel(Transform root, out GameObject flagBannerObj)
        {
            Material mossPlinth = GetMaterial("Sylvan_MossPlinth", new Color(0.24f, 0.38f, 0.17f, 1f), 0.14f, 0f);
            Material barkMat    = GetMaterial("Sylvan_GreatBark",  new Color(0.34f, 0.23f, 0.14f, 1f), 0.14f, 0f);
            Material oakMat     = GetMaterial("Sylvan_GoldenOak",  new Color(0.76f, 0.64f, 0.38f, 1f), 0.24f, 0.12f);
            Material goldTrim   = GetMaterial("Sylvan_ElvenGold",  new Color(0.92f, 0.78f, 0.34f, 1f), 0.62f, 0.66f);
            Material leafDeep   = GetMaterial("Sylvan_LeafDeep",   new Color(0.12f, 0.46f, 0.22f, 1f), 0.18f, 0f);
            Material leafBright = GetMaterial("Sylvan_LeafBright", new Color(0.24f, 0.66f, 0.34f, 1f), 0.22f, 0f);
            Material leafTeal   = GetMaterial("Sylvan_LeafTeal",   new Color(0.18f, 0.62f, 0.50f, 1f), 0.24f, 0f);
            Material lanternMat = GetMaterial("Sylvan_Lantern",    new Color(1.00f, 0.96f, 0.76f, 1f), 0.45f, 0f,
                emission: new Color(1.25f, 1.15f, 0.68f));
            Material gateArch   = GetMaterial("Sylvan_GateArch",   new Color(0.14f, 0.11f, 0.07f, 1f), 0.08f, 0f);
            Material poleMat    = GetMaterial("Iron_Pole",         new Color(0.32f, 0.32f, 0.35f, 1f), 0.30f, 0.45f);
            Material flagMat    = GetMaterial("FlagClothBase",     Color.white, 0.16f, 0f);

            Mesh box = GetUnitBoxMesh();
            Mesh cyl = GetCylinder8Mesh();
            Mesh cone = GetCone8Mesh();
            Mesh canopy = GetCanopyDomeMesh();
            Mesh crystal = GetOctaCrystalMesh();

            // Lush mossy circular/octagonal terrace plinth
            AddPart(root, "MossPlinth", cyl, mossPlinth, Vector3.zero, new Vector3(1.76f, 0.11f, 1.76f));
            AddPart(root, "StoneRing",  cyl, oakMat,     new Vector3(0f, 0.09f, 0f), new Vector3(1.56f, 0.05f, 1.56f));

            // Massive Ancient Great Tree trunk & 6 splayed gnarled buttress roots
            AddPart(root, "GreatTrunkBase", cyl, barkMat, new Vector3(0f, 0.11f, 0.08f), new Vector3(0.68f, 1.18f, 0.68f));
            AddPart(root, "GreatTrunkMid",  cyl, barkMat, new Vector3(0f, 1.08f, 0.08f), new Vector3(0.46f, 0.54f, 0.46f));

            for (int i = 0; i < 6; i++)
            {
                float a = i * (Mathf.PI * 2f / 6f) + 0.35f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float yaw = -a * Mathf.Rad2Deg;
                AddPart(root, $"Root_{i}", box, barkMat,
                    new Vector3(dir.x * 0.46f, 0.10f, 0.08f + dir.z * 0.46f),
                    new Vector3(0.58f, 0.16f, 0.18f),
                    Quaternion.Euler(0f, yaw, -22f));
            }

            // Layered Emerald & Turquoise Faceted Great Tree Canopy Crown
            AddPart(root, "CanopyCenter", canopy, leafDeep,   new Vector3(0f, 1.24f, 0.08f), new Vector3(1.48f, 0.62f, 1.48f));
            AddPart(root, "CanopyTop",    canopy, leafBright, new Vector3(0f, 1.58f, 0.08f), new Vector3(1.06f, 0.50f, 1.06f));
            AddPart(root, "CanopyL",      canopy, leafTeal,   new Vector3(-0.56f, 1.12f, -0.10f), new Vector3(0.76f, 0.42f, 0.76f));
            AddPart(root, "CanopyR",      canopy, leafBright, new Vector3( 0.58f, 1.14f,  0.16f), new Vector3(0.78f, 0.44f, 0.78f));
            AddPart(root, "CanopyBack",   canopy, leafDeep,   new Vector3( 0.06f, 1.16f,  0.54f), new Vector3(0.84f, 0.46f, 0.84f));

            // Tiered Golden-Oak Elven Spire Towers & Aerial Bridges around the Great Tree
            Vector3[] towers =
            {
                new Vector3(-0.62f, 0.12f, -0.46f),
                new Vector3( 0.62f, 0.12f, -0.46f),
                new Vector3(-0.60f, 0.12f,  0.56f),
                new Vector3( 0.60f, 0.12f,  0.56f)
            };
            for (int i = 0; i < towers.Length; i++)
            {
                Vector3 tp = towers[i];
                float h = (i < 2) ? 0.88f : 1.02f;
                AddPart(root, $"ElvenTower_{i}",  cyl,  oakMat,     tp, new Vector3(0.28f, h, 0.28f));
                AddPart(root, $"ElvenDeck_{i}",   cyl,  goldTrim,   tp + new Vector3(0f, h - 0.06f, 0f), new Vector3(0.36f, 0.07f, 0.36f));
                AddPart(root, $"ElvenRoof_{i}",   cone, leafTeal,   tp + new Vector3(0f, h, 0f), new Vector3(0.36f, 0.46f, 0.36f));
                AddPart(root, $"ElvenLantern_{i}", crystal, lanternMat, tp + new Vector3(0f, h + 0.50f, 0f), new Vector3(0.11f, 0.16f, 0.11f));
            }

            // Wooden aerial walkways linking towers to trunk
            AddPart(root, "BridgeFL", box, oakMat, new Vector3(-0.32f, 0.64f, -0.22f), new Vector3(0.56f, 0.07f, 0.16f), Quaternion.Euler(0f, -35f, 0f));
            AddPart(root, "BridgeFR", box, oakMat, new Vector3( 0.32f, 0.64f, -0.22f), new Vector3(0.56f, 0.07f, 0.16f), Quaternion.Euler(0f,  35f, 0f));

            // Elven Archway Gatehouse facing -Z
            AddPart(root, "GatePillarL", cyl, oakMat,   new Vector3(-0.24f, 0.12f, -0.72f), new Vector3(0.14f, 0.56f, 0.14f));
            AddPart(root, "GatePillarR", cyl, oakMat,   new Vector3( 0.24f, 0.12f, -0.72f), new Vector3(0.14f, 0.56f, 0.14f));
            AddPart(root, "GateLintel",  box, goldTrim, new Vector3(0f, 0.62f, -0.72f), new Vector3(0.62f, 0.10f, 0.18f));
            AddPart(root, "GateOpening", box, gateArch, new Vector3(0f, 0.12f, -0.74f), new Vector3(0.32f, 0.46f, 0.08f));
            AddPart(root, "GateLantern", crystal, lanternMat, new Vector3(0f, 0.80f, -0.72f), new Vector3(0.13f, 0.18f, 0.13f));

            // Player ownership flag rising from the Great Tree crown
            AddPart(root, "FlagPole", cyl, poleMat, new Vector3(0f, 1.98f, 0.08f), new Vector3(0.036f, 0.52f, 0.036f));
            flagBannerObj = AddPart(root, "OwnerFlag", GetSwallowtailFlagMesh(), flagMat, new Vector3(0f, 2.38f, 0.08f), new Vector3(0.50f, 0.24f, 0.035f));
        }

        // =====================================================================
        // DUNGEON CITADEL: Subterranean basalt keep, obsidian spires, violet monoliths & dragon crest
        // =====================================================================
        private static void BuildDungeonCitadel(Transform root, out GameObject flagBannerObj)
        {
            Material slateMat    = GetMaterial("Dungeon_Slate",    new Color(0.17f, 0.16f, 0.21f, 1f), 0.22f, 0.20f);
            Material obsidianMat = GetMaterial("Dungeon_Obsidian", new Color(0.09f, 0.08f, 0.12f, 1f), 0.56f, 0.48f);
            Material steelMat    = GetMaterial("Dungeon_DarkSteel",new Color(0.34f, 0.34f, 0.42f, 1f), 0.54f, 0.72f);
            Material violetMat   = GetMaterial("Dungeon_Violet",   new Color(0.64f, 0.24f, 0.96f, 1f), 0.68f, 0.18f,
                emission: new Color(0.75f, 0.24f, 1.25f));
            Material crimsonMat  = GetMaterial("Dungeon_Crimson",  new Color(0.72f, 0.12f, 0.22f, 1f), 0.34f, 0.16f,
                emission: new Color(0.42f, 0.05f, 0.12f));
            Material gateVoid    = GetMaterial("Dungeon_GateVoid", new Color(0.04f, 0.03f, 0.06f, 1f), 0.05f, 0f);
            Material poleMat     = GetMaterial("Iron_Pole",        new Color(0.32f, 0.32f, 0.35f, 1f), 0.30f, 0.45f);
            Material flagMat     = GetMaterial("FlagClothBase",    Color.white, 0.16f, 0f);

            Mesh box = GetUnitBoxMesh();
            Mesh cyl = GetCylinder8Mesh();
            Mesh cone = GetCone8Mesh();
            Mesh crystal = GetOctaCrystalMesh();

            // Stepped subterranean slate/basalt terrace
            AddPart(root, "BasaltPlinth", box, slateMat,    Vector3.zero, new Vector3(1.76f, 0.11f, 1.76f));
            AddPart(root, "InnerTerrace", box, obsidianMat, new Vector3(0f, 0.11f, 0.06f), new Vector3(1.36f, 0.12f, 1.34f));

            // Sharp obsidian perimeter curtain walls
            AddPart(root, "WallBack",   box, slateMat, new Vector3(0f, 0.11f,  0.68f), new Vector3(1.48f, 0.44f, 0.16f));
            AddPart(root, "WallLeft",   box, slateMat, new Vector3(-0.68f, 0.11f, 0f), new Vector3(0.16f, 0.44f, 1.48f));
            AddPart(root, "WallRight",  box, slateMat, new Vector3( 0.68f, 0.11f, 0f), new Vector3(0.16f, 0.44f, 1.48f));
            AddPart(root, "WallFrontL", box, slateMat, new Vector3(-0.46f, 0.11f, -0.68f), new Vector3(0.48f, 0.44f, 0.16f));
            AddPart(root, "WallFrontR", box, slateMat, new Vector3( 0.46f, 0.11f, -0.68f), new Vector3(0.48f, 0.44f, 0.16f));

            // Sharp diagonal obsidian crystal spires & glowing royal-violet arcane monoliths
            AddPart(root, "ObsSpireFL", cone, obsidianMat, new Vector3(-0.70f, 0.11f, -0.66f), new Vector3(0.28f, 1.08f, 0.28f), Quaternion.Euler(-8f, 0f, 10f));
            AddPart(root, "ObsSpireFR", cone, obsidianMat, new Vector3( 0.70f, 0.11f, -0.66f), new Vector3(0.28f, 1.08f, 0.28f), Quaternion.Euler(-8f, 0f, -10f));
            AddPart(root, "ObsSpireBL", cone, obsidianMat, new Vector3(-0.68f, 0.11f,  0.66f), new Vector3(0.32f, 1.28f, 0.32f), Quaternion.Euler(10f, 0f, 12f));
            AddPart(root, "ObsSpireBR", cone, obsidianMat, new Vector3( 0.68f, 0.11f,  0.66f), new Vector3(0.32f, 1.28f, 0.32f), Quaternion.Euler(10f, 0f, -12f));

            // Glowing violet monolith crystals flanking courtyard
            AddPart(root, "VioletMonoL", crystal, violetMat, new Vector3(-0.48f, 0.52f, -0.20f), new Vector3(0.20f, 0.62f, 0.20f), Quaternion.Euler(0f, 18f, 8f));
            AddPart(root, "VioletMonoR", crystal, violetMat, new Vector3( 0.48f, 0.52f, -0.20f), new Vector3(0.20f, 0.62f, 0.20f), Quaternion.Euler(0f, -18f, -8f));
            AddPart(root, "VioletMonoB", crystal, violetMat, new Vector3( 0f,    0.70f,  0.54f), new Vector3(0.24f, 0.74f, 0.24f));

            // Spiked dark-steel gatehouse facing -Z
            AddPart(root, "GateBody",   box,  steelMat,    new Vector3(0f, 0.11f, -0.71f), new Vector3(0.56f, 0.68f, 0.26f));
            AddPart(root, "GateVoid",   box,  gateVoid,    new Vector3(0f, 0.11f, -0.845f), new Vector3(0.26f, 0.42f, 0.05f));
            AddPart(root, "GateRune",   box,  violetMat,   new Vector3(0f, 0.58f, -0.845f), new Vector3(0.30f, 0.06f, 0.05f));
            AddPart(root, "GateBladeL", cone, steelMat,    new Vector3(-0.22f, 0.76f, -0.72f), new Vector3(0.10f, 0.34f, 0.10f));
            AddPart(root, "GateBladeR", cone, steelMat,    new Vector3( 0.22f, 0.76f, -0.72f), new Vector3(0.10f, 0.34f, 0.10f));

            // Central Horned Dragon-Crest Obsidian Tower
            AddPart(root, "KeepLower",  box,  obsidianMat, new Vector3(0f, 0.22f, 0.06f), new Vector3(0.76f, 0.78f, 0.74f));
            AddPart(root, "KeepShaft",  cyl,  slateMat,    new Vector3(0f, 1.00f, 0.06f), new Vector3(0.50f, 0.58f, 0.50f));
            AddPart(root, "KeepCrown",  cone, obsidianMat, new Vector3(0f, 1.56f, 0.06f), new Vector3(0.46f, 0.56f, 0.46f));
            AddPart(root, "DragonEye",  crystal, crimsonMat, new Vector3(0f, 1.18f, -0.22f), new Vector3(0.16f, 0.28f, 0.10f));
            // Swept dragon-wing / horn blades on central keep
            AddPart(root, "DragonCrestL", cone, steelMat, new Vector3(-0.30f, 1.24f, 0.06f), new Vector3(0.14f, 0.62f, 0.22f), Quaternion.Euler(0f, 0f, 34f));
            AddPart(root, "DragonCrestR", cone, steelMat, new Vector3( 0.30f, 1.24f, 0.06f), new Vector3(0.14f, 0.62f, 0.22f), Quaternion.Euler(0f, 0f, -34f));

            // Player ownership flag atop citadel
            AddPart(root, "FlagPole", cyl, poleMat, new Vector3(0f, 1.98f, 0.06f), new Vector3(0.036f, 0.52f, 0.036f));
            flagBannerObj = AddPart(root, "OwnerFlag", GetSwallowtailFlagMesh(), flagMat, new Vector3(0f, 2.38f, 0.06f), new Vector3(0.50f, 0.24f, 0.035f));
        }

        // =====================================================================
        // ACADEMY CITADEL: Sandstone terraced plaza, cobalt-and-gold domes, minarets & arcane rings
        // =====================================================================
        private static void BuildAcademyCitadel(Transform root, out GameObject flagBannerObj)
        {
            Material sandstoneMat = GetMaterial("Academy_Sandstone", new Color(0.84f, 0.74f, 0.54f, 1f), 0.18f, 0f);
            Material sandDarkMat  = GetMaterial("Academy_SandTrim",  new Color(0.68f, 0.56f, 0.38f, 1f), 0.16f, 0f);
            Material cobaltMat    = GetMaterial("Academy_Cobalt",    new Color(0.12f, 0.32f, 0.72f, 1f), 0.56f, 0.24f);
            Material goldMat      = GetMaterial("Academy_Gold",      new Color(0.95f, 0.78f, 0.26f, 1f), 0.72f, 0.78f);
            Material cyanGlowMat  = GetMaterial("Academy_ArcaneCyan",new Color(0.32f, 0.90f, 1.00f, 1f), 0.65f, 0.15f,
                emission: new Color(0.38f, 1.05f, 1.35f));
            Material gateVoid     = GetMaterial("Academy_GateVoid",  new Color(0.10f, 0.12f, 0.20f, 1f), 0.06f, 0f);
            Material poleMat      = GetMaterial("Iron_Pole",         new Color(0.32f, 0.32f, 0.35f, 1f), 0.30f, 0.45f);
            Material flagMat      = GetMaterial("FlagClothBase",     Color.white, 0.16f, 0f);

            Mesh box = GetUnitBoxMesh();
            Mesh cyl = GetCylinder8Mesh();
            Mesh cone = GetCone8Mesh();
            Mesh dome = GetDome8Mesh();
            Mesh ring = GetFlatRing12Mesh();
            Mesh crystal = GetOctaCrystalMesh();

            // Terraced desert sandstone foundation plaza
            AddPart(root, "SandPlinth",   box, sandDarkMat,  Vector3.zero, new Vector3(1.76f, 0.11f, 1.76f));
            AddPart(root, "UpperTerrace", box, sandstoneMat, new Vector3(0f, 0.11f, 0.02f), new Vector3(1.48f, 0.14f, 1.48f));

            // Ornate sandstone curtain walls with gilded cornice strips
            AddPart(root, "WallBack",   box, sandstoneMat, new Vector3(0f, 0.24f,  0.66f), new Vector3(1.38f, 0.36f, 0.15f));
            AddPart(root, "WallLeft",   box, sandstoneMat, new Vector3(-0.66f, 0.24f, 0f), new Vector3(0.15f, 0.36f, 1.38f));
            AddPart(root, "WallRight",  box, sandstoneMat, new Vector3( 0.66f, 0.24f, 0f), new Vector3(0.15f, 0.36f, 1.38f));
            AddPart(root, "WallFrontL", box, sandstoneMat, new Vector3(-0.44f, 0.24f, -0.66f), new Vector3(0.44f, 0.36f, 0.15f));
            AddPart(root, "WallFrontR", box, sandstoneMat, new Vector3( 0.44f, 0.24f, -0.66f), new Vector3(0.44f, 0.36f, 0.15f));

            // 4 slender golden-sandstone minarets with cobalt domes & gold finials
            Vector3[] minarets =
            {
                new Vector3(-0.68f, 0.11f, -0.68f),
                new Vector3( 0.68f, 0.11f, -0.68f),
                new Vector3(-0.68f, 0.11f,  0.68f),
                new Vector3( 0.68f, 0.11f,  0.68f)
            };
            for (int i = 0; i < minarets.Length; i++)
            {
                Vector3 mp = minarets[i];
                float h = (i >= 2) ? 1.08f : 0.92f;
                AddPart(root, $"Minaret_{i}",        cyl,  sandstoneMat, mp, new Vector3(0.24f, h, 0.24f));
                AddPart(root, $"MinaretBalcony_{i}", cyl,  goldMat,      mp + new Vector3(0f, h - 0.10f, 0f), new Vector3(0.32f, 0.06f, 0.32f));
                AddPart(root, $"MinaretDome_{i}",    dome, cobaltMat,    mp + new Vector3(0f, h, 0f), new Vector3(0.28f, 0.26f, 0.28f));
                AddPart(root, $"MinaretFinial_{i}",  cone, goldMat,      mp + new Vector3(0f, h + 0.24f, 0f), new Vector3(0.08f, 0.22f, 0.08f));
            }

            // Grand Sandstone Gatehouse facing -Z
            AddPart(root, "GateBody",  box,  sandstoneMat, new Vector3(0f, 0.11f, -0.71f), new Vector3(0.54f, 0.64f, 0.26f));
            AddPart(root, "GateGold",  box,  goldMat,      new Vector3(0f, 0.72f, -0.71f), new Vector3(0.58f, 0.06f, 0.28f));
            AddPart(root, "GateDome",  dome, cobaltMat,    new Vector3(0f, 0.77f, -0.71f), new Vector3(0.34f, 0.22f, 0.28f));
            AddPart(root, "GateVoid",  box,  gateVoid,     new Vector3(0f, 0.11f, -0.845f), new Vector3(0.26f, 0.42f, 0.05f));

            // Central Grand Palace + Ornate Ribbed Cobalt & Gold Dome
            AddPart(root, "PalaceBase",  box,  sandstoneMat, new Vector3(0f, 0.24f, 0.06f), new Vector3(0.86f, 0.68f, 0.84f));
            AddPart(root, "PalaceBand",  box,  goldMat,      new Vector3(0f, 0.88f, 0.06f), new Vector3(0.90f, 0.06f, 0.88f));
            AddPart(root, "DrumTower",   cyl,  sandstoneMat, new Vector3(0f, 0.92f, 0.06f), new Vector3(0.68f, 0.28f, 0.68f));
            AddPart(root, "GrandDome",   dome, cobaltMat,    new Vector3(0f, 1.18f, 0.06f), new Vector3(0.76f, 0.56f, 0.76f));
            AddPart(root, "DomeRibA",    box,  goldMat,      new Vector3(0f, 1.18f, 0.06f), new Vector3(0.78f, 0.05f, 0.07f));
            AddPart(root, "DomeRibB",    box,  goldMat,      new Vector3(0f, 1.18f, 0.06f), new Vector3(0.07f, 0.05f, 0.78f));
            AddPart(root, "DomeFinial",  cone, goldMat,      new Vector3(0f, 1.72f, 0.06f), new Vector3(0.14f, 0.30f, 0.14f));

            // Hovering glowing cyan arcane rings & prism above the Grand Dome
            AddPart(root, "ArcaneRingA", ring,    cyanGlowMat, new Vector3(0f, 1.84f, 0.06f), new Vector3(0.62f, 0.62f, 0.62f), Quaternion.Euler(16f, 0f, 12f));
            AddPart(root, "ArcaneRingB", ring,    cyanGlowMat, new Vector3(0f, 1.92f, 0.06f), new Vector3(0.46f, 0.46f, 0.46f), Quaternion.Euler(-18f, 24f, -14f));
            AddPart(root, "ArcanePrism", crystal, cyanGlowMat, new Vector3(0f, 1.96f, 0.06f), new Vector3(0.14f, 0.24f, 0.14f));

            // Player ownership flag mounted beside central palace
            AddPart(root, "FlagPole", cyl, poleMat, new Vector3(0.36f, 1.66f, 0.06f), new Vector3(0.036f, 0.70f, 0.036f));
            flagBannerObj = AddPart(root, "OwnerFlag", GetSwallowtailFlagMesh(), flagMat, new Vector3(0.36f, 2.24f, 0.06f), new Vector3(0.50f, 0.24f, 0.035f));
        }

        // =====================================================================
        // FORTRESS CITADEL: Granite dwarven mountain keep, crags, bronze gate, twin magma chimneys
        // =====================================================================
        private static void BuildFortressCitadel(Transform root, out GameObject flagBannerObj)
        {
            Material graniteMat   = GetMaterial("Fortress_Granite",   new Color(0.46f, 0.47f, 0.50f, 1f), 0.16f, 0.08f);
            Material cragMat      = GetMaterial("Fortress_Crag",      new Color(0.32f, 0.33f, 0.36f, 1f), 0.14f, 0.04f);
            Material snowCapMat   = GetMaterial("Fortress_SnowCap",   new Color(0.86f, 0.90f, 0.95f, 1f), 0.22f, 0f);
            Material bronzeMat    = GetMaterial("Fortress_Bronze",    new Color(0.74f, 0.52f, 0.24f, 1f), 0.56f, 0.72f);
            Material ironMat      = GetMaterial("Fortress_Iron",      new Color(0.24f, 0.25f, 0.28f, 1f), 0.48f, 0.74f);
            Material royalBlueMat = GetMaterial("Fortress_RoyalBlue", new Color(0.16f, 0.36f, 0.76f, 1f), 0.22f, 0.12f);
            Material magmaMat     = GetMaterial("Fortress_Magma",     new Color(1.00f, 0.48f, 0.08f, 1f), 0.30f, 0f,
                emission: new Color(1.40f, 0.54f, 0.06f));
            Material gateDark     = GetMaterial("Fortress_GateDark",  new Color(0.12f, 0.10f, 0.09f, 1f), 0.12f, 0.30f);
            Material poleMat      = GetMaterial("Iron_Pole",          new Color(0.32f, 0.32f, 0.35f, 1f), 0.30f, 0.45f);
            Material flagMat      = GetMaterial("FlagClothBase",      Color.white, 0.16f, 0f);

            Mesh box = GetUnitBoxMesh();
            Mesh cyl = GetCylinder8Mesh();
            Mesh cone = GetCone8Mesh();
            Mesh rockA = GetFacetedRockMesh(503);
            Mesh rockB = GetFacetedRockMesh(547);

            // Heavy carved granite terrace plinth
            AddPart(root, "GranitePlinth", box, cragMat, Vector3.zero, new Vector3(1.76f, 0.12f, 1.76f));

            // Mountain crag cliffs cradling the back and flanks of the Dwarven keep
            AddPart(root, "MountCragBack",  rockA, cragMat,    new Vector3( 0.00f, 0.08f,  0.54f), new Vector3(1.56f, 1.28f, 0.86f));
            AddPart(root, "MountCragL",     rockB, cragMat,    new Vector3(-0.68f, 0.08f,  0.22f), new Vector3(0.72f, 0.96f, 0.92f));
            AddPart(root, "MountCragR",     rockA, cragMat,    new Vector3( 0.68f, 0.08f,  0.22f), new Vector3(0.72f, 0.98f, 0.92f));
            AddPart(root, "SnowRidgeBack",  rockB, snowCapMat, new Vector3( 0.00f, 0.94f,  0.58f), new Vector3(0.96f, 0.32f, 0.54f));

            // Heavy dwarven granite outer walls + bronze battlements
            AddPart(root, "WallLeft",   box, graniteMat, new Vector3(-0.66f, 0.12f, -0.26f), new Vector3(0.22f, 0.52f, 0.88f));
            AddPart(root, "WallRight",  box, graniteMat, new Vector3( 0.66f, 0.12f, -0.26f), new Vector3(0.22f, 0.52f, 0.88f));
            AddPart(root, "WallFrontL", box, graniteMat, new Vector3(-0.46f, 0.12f, -0.68f), new Vector3(0.46f, 0.52f, 0.20f));
            AddPart(root, "WallFrontR", box, graniteMat, new Vector3( 0.46f, 0.12f, -0.68f), new Vector3(0.46f, 0.52f, 0.20f));

            // Front blocky corner bastions with bronze shield plates
            AddPart(root, "BastionFL", box, graniteMat, new Vector3(-0.68f, 0.12f, -0.68f), new Vector3(0.34f, 0.74f, 0.34f));
            AddPart(root, "BastionFR", box, graniteMat, new Vector3( 0.68f, 0.12f, -0.68f), new Vector3(0.34f, 0.74f, 0.34f));
            AddPart(root, "CapFL",     box, bronzeMat,  new Vector3(-0.68f, 0.84f, -0.68f), new Vector3(0.38f, 0.08f, 0.38f));
            AddPart(root, "CapFR",     box, bronzeMat,  new Vector3( 0.68f, 0.84f, -0.68f), new Vector3(0.38f, 0.08f, 0.38f));

            // Horned Bronze-and-Iron Dwarven Gatehouse facing -Z
            AddPart(root, "GateBody",    box,  graniteMat, new Vector3(0f, 0.12f, -0.71f), new Vector3(0.62f, 0.74f, 0.28f));
            AddPart(root, "GateHeader",  box,  bronzeMat,  new Vector3(0f, 0.66f, -0.84f), new Vector3(0.66f, 0.12f, 0.08f));
            AddPart(root, "GateDoor",    box,  gateDark,   new Vector3(0f, 0.12f, -0.855f), new Vector3(0.32f, 0.48f, 0.05f));
            AddPart(root, "GateTrimL",   box,  ironMat,    new Vector3(-0.18f, 0.12f, -0.86f), new Vector3(0.05f, 0.52f, 0.06f));
            AddPart(root, "GateTrimR",   box,  ironMat,    new Vector3( 0.18f, 0.12f, -0.86f), new Vector3(0.05f, 0.52f, 0.06f));
            // Curved bronze dwarf-horns framing gate crest
            AddPart(root, "GateHornL", cone, bronzeMat, new Vector3(-0.24f, 0.76f, -0.78f), new Vector3(0.11f, 0.30f, 0.11f), Quaternion.Euler(0f, 0f, 40f));
            AddPart(root, "GateHornR", cone, bronzeMat, new Vector3( 0.24f, 0.76f, -0.78f), new Vector3(0.11f, 0.30f, 0.11f), Quaternion.Euler(0f, 0f, -40f));

            // Central Carved Granite Hall + Royal-Blue & Gold Runic Banners
            AddPart(root, "CentralHall",  box, graniteMat,   new Vector3(0f, 0.12f, 0.08f), new Vector3(0.94f, 1.06f, 0.78f));
            AddPart(root, "HallCrown",    box, bronzeMat,    new Vector3(0f, 1.16f, 0.08f), new Vector3(0.98f, 0.10f, 0.82f));
            AddPart(root, "HallUpper",    box, graniteMat,   new Vector3(0f, 1.24f, 0.10f), new Vector3(0.56f, 0.42f, 0.52f));
            AddPart(root, "HallRoof",     box, ironMat,      new Vector3(0f, 1.64f, 0.10f), new Vector3(0.62f, 0.10f, 0.58f));
            AddPart(root, "RuneBannerL",  box, royalBlueMat, new Vector3(-0.30f, 0.54f, -0.32f), new Vector3(0.16f, 0.50f, 0.04f));
            AddPart(root, "RuneBannerR",  box, royalBlueMat, new Vector3( 0.30f, 0.54f, -0.32f), new Vector3(0.16f, 0.50f, 0.04f));
            AddPart(root, "RuneGlow",     box, magmaMat,     new Vector3( 0.00f, 0.76f, -0.32f), new Vector3(0.18f, 0.30f, 0.04f));

            // Twin glowing magma forge chimneys flanking the central hall
            AddPart(root, "ChimneyL",     cyl,  ironMat,   new Vector3(-0.44f, 0.92f, 0.14f), new Vector3(0.24f, 0.74f, 0.24f));
            AddPart(root, "ChimneyRimL",  cyl,  bronzeMat, new Vector3(-0.44f, 1.62f, 0.14f), new Vector3(0.28f, 0.07f, 0.28f));
            AddPart(root, "ChimneyGlowL", cyl,  magmaMat,  new Vector3(-0.44f, 1.66f, 0.14f), new Vector3(0.18f, 0.08f, 0.18f));

            AddPart(root, "ChimneyR",     cyl,  ironMat,   new Vector3( 0.44f, 0.92f, 0.14f), new Vector3(0.24f, 0.74f, 0.24f));
            AddPart(root, "ChimneyRimR",  cyl,  bronzeMat, new Vector3( 0.44f, 1.62f, 0.14f), new Vector3(0.28f, 0.07f, 0.28f));
            AddPart(root, "ChimneyGlowR", cyl,  magmaMat,  new Vector3( 0.44f, 1.66f, 0.14f), new Vector3(0.18f, 0.08f, 0.18f));

            // Player ownership flag atop central mountain keep
            AddPart(root, "FlagPole", cyl, poleMat, new Vector3(0f, 1.72f, 0.10f), new Vector3(0.036f, 0.58f, 0.036f));
            flagBannerObj = AddPart(root, "OwnerFlag", GetSwallowtailFlagMesh(), flagMat, new Vector3(0f, 2.18f, 0.10f), new Vector3(0.50f, 0.24f, 0.035f));
        }
    }
}
