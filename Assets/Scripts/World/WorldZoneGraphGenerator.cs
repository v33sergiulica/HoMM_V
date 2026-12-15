using System;
using System.Collections.Generic;
using UnityEngine;
using HommClone.Artifacts;
using HommClone.Creatures;

namespace HommClone.World
{
    /// <summary>
    /// Lightweight pure-C# descriptor of a creature for deterministic RMG guard selection
    /// without requiring Unity Resources or ScriptableObject instantiation in EditMode tests.
    /// </summary>
    public readonly struct CreatureGuardCandidate
    {
        public readonly string CreatureName;
        public readonly int Tier;
        public readonly int PowerValue;
        public readonly Faction FactionType;
        public readonly int GoldCost;

        public CreatureGuardCandidate(string creatureName, int tier, int powerValue, Faction factionType, int goldCost)
        {
            CreatureName = creatureName;
            Tier = tier;
            PowerValue = powerValue > 0 ? powerValue : 100;
            FactionType = factionType;
            GoldCost = goldCost > 0 ? goldCost : 50;
        }
    }

    /// <summary>
    /// Pure-C# deterministic HoMM V-inspired Land-Only Zone-Graph Random Map Generator (RMG):
    /// - Zero water tiles (land-only across T 72x72, S 96x96, M 136x136, L 176x176, and locked XL/H/I tiers)
    /// - Symmetric multi-zone topology with opposite-corner player Homelands
    /// - Domain-warped Voronoi zones separated by organic 3-5 tile Mountain/Forest ridges
    /// - BorderedLands (unbypassable 1-tile guarded chokepoints) & FreeRoam (3-4 tile open passes)
    /// - Weighted-A* organic Road Network linking Towns, starter mines, passes, and central crossroads
    /// - Guaranteed Homeland Economy (Sawmill, Ore Pit, loose piles, Dwelling, Shrine) + Rare/Gold mines
    /// - Zero random monsters: every non-pass stack guards an Atomic Guarded Cluster inside a U-shaped alcove
    /// - 100% BFS reachability verification and auto-carve repair before returning WorldMapBlueprint
    /// </summary>
    public static class WorldZoneGraphGenerator
    {
        // Extensible rare resource pool (currently Gems in active economy; add Crystal/Sulfur/Mercury here later)
        private static readonly ResourceType[] RareResourcePool = { ResourceType.Gems };

        private static readonly string[] DefaultSpellNames = { "FireBall", "Haste", "IceBolt", "Slow" };

        private static readonly CreatureGuardCandidate[] DefaultGuardRoster =
        {
            new CreatureGuardCandidate("Peasant", 1, 55, Faction.Haven, 15),
            new CreatureGuardCandidate("Skeleton", 1, 60, Faction.Necropolis, 18),
            new CreatureGuardCandidate("Archer", 2, 120, Faction.Haven, 50),
            new CreatureGuardCandidate("Zombie", 2, 115, Faction.Necropolis, 45),
            new CreatureGuardCandidate("Footman", 3, 240, Faction.Haven, 110),
            new CreatureGuardCandidate("Ghost", 3, 250, Faction.Necropolis, 120),
            new CreatureGuardCandidate("Griffin", 4, 420, Faction.Haven, 250),
            new CreatureGuardCandidate("Vampire", 4, 460, Faction.Necropolis, 300),
            new CreatureGuardCandidate("Priest", 5, 760, Faction.Haven, 550),
            new CreatureGuardCandidate("Lich", 5, 820, Faction.Necropolis, 600),
            new CreatureGuardCandidate("Cavalier", 6, 1350, Faction.Haven, 1200),
            new CreatureGuardCandidate("Wight", 6, 1300, Faction.Necropolis, 1150),
            new CreatureGuardCandidate("Angel", 7, 2600, Faction.Haven, 2800),
            new CreatureGuardCandidate("Bone Dragon", 7, 2400, Faction.Necropolis, 2500)
        };

        private enum ZoneRole
        {
            Player1Home,
            Player2Home,
            InnerExpansionP1,
            InnerExpansionP2,
            FlankResource,
            ContestedTown,
            CentralTreasure
        }

        private sealed class ZoneSpec
        {
            public byte Id;
            public ZoneRole Role;
            public float NormX;
            public float NormY;
            public Vector2Int Center;
            public Vector2Int Anchor; // Passable town entrance or zone hub tile
            public Vector2Int TownPos;
            public bool HasTown;
            public int TownOwner;
            public int WealthTier; // 1 = Home, 2 = InnerExp, 3 = Flank/Contested, 4 = Central Treasure
            public Faction BiomeFaction;
            public readonly List<int> Neighbors = new List<int>(4);
        }

        private sealed class PassRecord
        {
            public int ZoneA;
            public int ZoneB;
            public Vector2Int Throat;
            public Vector2Int Dir;
            public Vector2Int Perp;
            public bool HasGuard;
        }

        private static readonly int[] CardDx = { 0, 1, 0, -1 };
        private static readonly int[] CardDy = { 1, 0, -1, 0 };

        public static List<CreatureGuardCandidate> BuildCandidatesFromUnityAssets(IReadOnlyList<CreatureData> creatures)
        {
            var result = new List<CreatureGuardCandidate>(64);
            if (creatures != null)
            {
                for (int i = 0; i < creatures.Count; i++)
                {
                    CreatureData c = creatures[i];
                    if (c == null || string.IsNullOrEmpty(c.CreatureName)) continue;
                    int tier = Mathf.Clamp(c.Tier, 1, 7);
                    int avgDmg = Mathf.Max(1, (c.MinDamage + c.MaxDamage) / 2);
                    int power = Mathf.Max(40, c.MaxHealth * 3 + avgDmg * 10 + (c.Attack + c.Defense) * 6 + tier * tier * 35);
                    int goldCost = c.GoldCost > 0 ? c.GoldCost : (tier * tier * 40);
                    result.Add(new CreatureGuardCandidate(c.CreatureName, tier, power, c.FactionType, goldCost));
                }
            }
            if (result.Count == 0)
            {
                result.AddRange(DefaultGuardRoster);
            }
            return result;
        }

        public static WorldMapBlueprint GenerateBlueprint(
            int seed,
            WorldMapSizeTier sizeTier,
            WorldMapTemplateType templateType,
            Faction p1Faction,
            Faction p2Faction,
            IReadOnlyList<CreatureGuardCandidate> creatureCatalog = null,
            IReadOnlyList<string> spellNames = null)
        {
            int size = Mathf.Clamp((int)sizeTier, 48, 320);
            System.Random rng = new System.Random(seed);

            IReadOnlyList<CreatureGuardCandidate> roster = (creatureCatalog != null && creatureCatalog.Count > 0)
                ? creatureCatalog
                : DefaultGuardRoster;
            IReadOnlyList<string> spells = (spellNames != null && spellNames.Count > 0)
                ? spellNames
                : DefaultSpellNames;

            var blueprint = new WorldMapBlueprint
            {
                mapId = $"map_{seed}_{size}_{(int)templateType}",
                mapName = $"{GetSizeTierShortLabel(sizeTier)} {GetTemplateDisplayName(templateType)} #{seed}",
                createdUtc = "",
                seed = seed,
                width = size,
                height = size,
                sizeTier = sizeTier,
                templateType = templateType,
                player1Faction = p1Faction,
                player2Faction = p2Faction
            };

            // 1. Build symmetric Zone Graph for the selected size tier
            List<ZoneSpec> zones = BuildZoneGraph(sizeTier, size, p1Faction, p2Faction, rng);

            // 2. Rasterize organic domain-warped Voronoi zones and 3-5 tile Mountain/Forest ridges (ZERO Water)
            int total = size * size;
            WorldTileType[] terrain = new WorldTileType[total];
            byte[] zoneIds = new byte[total];
            byte[] flags = new byte[total]; // bit 0: locked/protected, bit 1: road, bit 2: pass wall, bit 3: entity occupied

            const byte FlagProtected = 1;
            const byte FlagRoad = 2;
            const byte FlagPassWall = 4;
            const byte FlagOccupied = 8;

            RasterizeZonesAndRidges(size, seed, templateType, zones, terrain, zoneIds, flags, FlagPassWall);

            // 3. Place Towns in Home & ContestedTown zones and carve clear courtyards
            int neutralTownCounter = 0;
            for (int i = 0; i < zones.Count; i++)
            {
                ZoneSpec z = zones[i];
                if (z.HasTown)
                {
                    Vector2Int tPos = ClampTownPos(z.Center, size);
                    Vector2Int entrance = new Vector2Int(tPos.x, tPos.y - 2);
                    z.TownPos = tPos;
                    z.Anchor = entrance;

                    CarveTownCourtyard(size, tPos, entrance, z, terrain, zoneIds, flags, FlagProtected | FlagOccupied);

                    string tId;
                    string tName;
                    if (z.TownOwner == 1)
                    {
                        tId = "town_p1";
                        tName = GameDataManager.GetDefaultTownName(z.BiomeFaction, 1);
                        blueprint.p1SpawnX = entrance.x;
                        blueprint.p1SpawnY = entrance.y;
                    }
                    else if (z.TownOwner == 2)
                    {
                        tId = "town_p2";
                        tName = GameDataManager.GetDefaultTownName(z.BiomeFaction, 2);
                        blueprint.p2SpawnX = entrance.x;
                        blueprint.p2SpawnY = entrance.y;
                    }
                    else
                    {
                        neutralTownCounter++;
                        tId = $"town_neutral_{neutralTownCounter}";
                        tName = $"{z.BiomeFaction} Outpost {neutralTownCounter}";
                    }

                    blueprint.entities.Add(new BlueprintEntity
                    {
                        kind = BlueprintEntityKind.Town,
                        x = tPos.x,
                        y = tPos.y,
                        ownerPlayerIndex = z.TownOwner,
                        faction = z.BiomeFaction,
                        townId = tId,
                        townName = tName
                    });
                }
                else
                {
                    Vector2Int hub = ClampInterior(z.Center, size, margin: 5);
                    z.Anchor = hub;
                    ClearDiskPassable(size, hub, radius: 2, z, terrain, zoneIds, flags);
                }
            }

            // 4. Carve Inter-Zone Passes (1-tile guarded throats in BorderedLands, 3-4 tile open passes in FreeRoam)
            List<PassRecord> passes = new List<PassRecord>(32);
            int nextClusterId = 1;
            for (int i = 0; i < zones.Count; i++)
            {
                ZoneSpec za = zones[i];
                for (int n = 0; n < za.Neighbors.Count; n++)
                {
                    int nbId = za.Neighbors[n];
                    if (nbId <= za.Id) continue; // Process each undirected edge once
                    ZoneSpec zb = zones[nbId - 1];

                    PassRecord pass = CarveZonePass(size, za, zb, templateType, terrain, zoneIds, flags, FlagProtected | FlagRoad, FlagPassWall);
                    if (pass != null)
                    {
                        passes.Add(pass);
                        if (templateType == WorldMapTemplateType.BorderedLands)
                        {
                            pass.HasGuard = true;
                            int guardTierBudget = Mathf.Max(za.WealthTier, zb.WealthTier);
                            int passValue = GetPassGuardValue(guardTierBudget);
                            PickGuardStack(passValue, roster, rng, out string creatureName, out int count);

                            flags[pass.Throat.y * size + pass.Throat.x] |= (FlagProtected | FlagOccupied);
                            blueprint.entities.Add(new BlueprintEntity
                            {
                                kind = BlueprintEntityKind.MonsterStack,
                                x = pass.Throat.x,
                                y = pass.Throat.y,
                                creatureId = creatureName,
                                count = count,
                                label = "PassGuard",
                                clusterId = nextClusterId++
                            });
                        }
                    }
                }
            }

            // 5. Carve Organic Weighted-A* Road Network across the Zone Graph
            for (int i = 0; i < passes.Count; i++)
            {
                PassRecord p = passes[i];
                ZoneSpec za = zones[p.ZoneA - 1];
                ZoneSpec zb = zones[p.ZoneB - 1];
                Vector2Int approachA = p.Throat - p.Dir;
                Vector2Int approachB = p.Throat + p.Dir;
                CarveOrganicRoad(size, seed, za.Anchor, approachA, terrain, flags, FlagProtected, FlagRoad, FlagPassWall);
                CarveOrganicRoad(size, seed, approachB, zb.Anchor, terrain, flags, FlagProtected, FlagRoad, FlagPassWall);
            }

            // 6. Place Guaranteed Homeland Economy + Atomic Guarded Clusters across every zone (ZERO Random Monsters!)
            List<ArtifactData> commonArts = new List<ArtifactData>();
            List<ArtifactData> majorArts = new List<ArtifactData>();
            List<ArtifactData> relicArts = new List<ArtifactData>();
            BucketArtifacts(commonArts, majorArts, relicArts);

            int rareMineCursor = 0;
            WorldLandmarkType homeMartialBooster = (rng.Next(2) == 0) ? WorldLandmarkType.MercenaryCamp : WorldLandmarkType.MarlettoTower;
            WorldLandmarkType homeMagicBooster = (rng.Next(2) == 0) ? WorldLandmarkType.StarAxis : WorldLandmarkType.GardenOfRevelation;

            for (int i = 0; i < zones.Count; i++)
            {
                ZoneSpec z = zones[i];
                PopulateZoneClusters(
                    size,
                    sizeTier,
                    seed,
                    z,
                    homeMartialBooster,
                    homeMagicBooster,
                    terrain,
                    zoneIds,
                    flags,
                    FlagProtected,
                    FlagRoad,
                    FlagPassWall,
                    FlagOccupied,
                    blueprint,
                    roster,
                    spells,
                    commonArts,
                    majorArts,
                    relicArts,
                    ref rareMineCursor,
                    ref nextClusterId,
                    rng
                );
            }

            // 6b. Stamp organic interior tree copses & rocky outcrops (targeting ~28-38% total obstacle coverage)
            // Strictly preserves 2-tile clear buffers around roads, Town entrances, and alcove mouths.
            StampInteriorGroves(size, seed, zones, terrain, flags, FlagRoad, FlagPassWall, FlagOccupied, rng);

            // 7. Verify 100% BFS Reachability from P1 Town Entrance to P2 Town Entrance and every Entity; auto-repair any pinch
            EnsureFullReachability(size, blueprint.Player1Spawn, blueprint, terrain, flags, FlagPassWall);

            // Safety sweep: guarantee zero Water tiles anywhere
            for (int i = 0; i < total; i++)
            {
                if (terrain[i] == WorldTileType.Water)
                {
                    terrain[i] = WorldTileType.Grass;
                }
            }

            blueprint.SetTerrain(terrain);
            blueprint.SetZones(zoneIds);
            return blueprint;
        }

        #region Stage 1: Symmetric Zone Graph Templates
        private static List<ZoneSpec> BuildZoneGraph(WorldMapSizeTier tier, int size, Faction p1Faction, Faction p2Faction, System.Random rng)
        {
            bool flipVertical = rng.Next(2) == 1;
            var zones = new List<ZoneSpec>(16);

            void AddZone(int id, ZoneRole role, float nx, float ny, int wealth, bool hasTown, int townOwner, Faction biome)
            {
                float fy = flipVertical ? (1f - ny) : ny;
                Vector2Int center = new Vector2Int(
                    Mathf.Clamp(Mathf.RoundToInt(nx * (size - 1)), 6, size - 7),
                    Mathf.Clamp(Mathf.RoundToInt(fy * (size - 1)), 6, size - 7)
                );
                zones.Add(new ZoneSpec
                {
                    Id = (byte)id,
                    Role = role,
                    NormX = nx,
                    NormY = fy,
                    Center = center,
                    WealthTier = wealth,
                    HasTown = hasTown,
                    TownOwner = townOwner,
                    BiomeFaction = biome
                });
            }

            void Link(int a, int b)
            {
                ZoneSpec za = zones[a - 1];
                ZoneSpec zb = zones[b - 1];
                if (!za.Neighbors.Contains(b)) za.Neighbors.Add(b);
                if (!zb.Neighbors.Contains(a)) zb.Neighbors.Add(a);
            }

            Faction[] playable = HommClone.Towns.TownBuildingDatabase.PlayableFactions;
            int idxA = rng.Next(playable.Length);
            int idxB = (idxA + 1 + rng.Next(playable.Length - 1)) % playable.Length;
            int idxC = (idxB + 1 + rng.Next(playable.Length - 1)) % playable.Length;
            int idxD = (idxC + 1 + rng.Next(playable.Length - 1)) % playable.Length;
            Faction neutralBiomeA = playable[idxA];
            Faction neutralBiomeB = playable[idxB];
            Faction neutralBiomeC = playable[idxC];
            Faction neutralBiomeD = playable[idxD];

            // Slight symmetric center jitter so different seeds create fresh geography while staying balanced
            float jx = ((float)rng.NextDouble() - 0.5f) * 0.04f;
            float jy = ((float)rng.NextDouble() - 0.5f) * 0.04f;

            if (tier == WorldMapSizeTier.Tiny)
            {
                // 5 Zones: 2 opposite-corner Homes, 1 Central Treasure, 2 Flank Resource Lands
                AddZone(1, ZoneRole.Player1Home,     0.17f + jx, 0.18f + jy, 1, true,  1, p1Faction);
                AddZone(2, ZoneRole.Player2Home,     0.83f - jx, 0.82f - jy, 1, true,  2, p2Faction);
                AddZone(3, ZoneRole.CentralTreasure, 0.50f,      0.50f,      4, false, 0, Faction.Haven);
                AddZone(4, ZoneRole.FlankResource,   0.19f - jy, 0.80f + jx, 3, false, 0, neutralBiomeA);
                AddZone(5, ZoneRole.FlankResource,   0.81f + jy, 0.20f - jx, 3, false, 0, neutralBiomeB);

                Link(1, 3); Link(1, 4); Link(1, 5);
                Link(2, 3); Link(2, 4); Link(2, 5);
            }
            else if (tier == WorldMapSizeTier.Small)
            {
                // 7 Zones: 2 Homes, 2 Inner Expansions, 1 Central Treasure, 2 Flank Lands
                AddZone(1, ZoneRole.Player1Home,      0.14f + jx, 0.15f + jy, 1, true,  1, p1Faction);
                AddZone(2, ZoneRole.Player2Home,      0.86f - jx, 0.85f - jy, 1, true,  2, p2Faction);
                AddZone(3, ZoneRole.InnerExpansionP1, 0.40f + jx, 0.18f - jy, 2, false, 0, p1Faction);
                AddZone(4, ZoneRole.InnerExpansionP2, 0.60f - jx, 0.82f + jy, 2, false, 0, p2Faction);
                AddZone(5, ZoneRole.CentralTreasure,  0.50f,      0.50f,      4, false, 0, Faction.Haven);
                AddZone(6, ZoneRole.FlankResource,    0.17f - jy, 0.78f + jx, 3, false, 0, neutralBiomeA);
                AddZone(7, ZoneRole.FlankResource,    0.83f + jy, 0.22f - jx, 3, false, 0, neutralBiomeB);

                Link(1, 3); Link(1, 6);
                Link(2, 4); Link(2, 7);
                Link(3, 5); Link(3, 7);
                Link(4, 5); Link(4, 6);
                Link(6, 5); Link(7, 5);
            }
            else if (tier == WorldMapSizeTier.Medium)
            {
                // 11 Zones: 2 Homes, 4 Inner Expansions, 2 Contested Neutral Towns, 2 Mid Crossings, 1 Central Treasure
                AddZone(1,  ZoneRole.Player1Home,      0.12f + jx, 0.13f + jy, 1, true,  1, p1Faction);
                AddZone(2,  ZoneRole.Player2Home,      0.88f - jx, 0.87f - jy, 1, true,  2, p2Faction);
                AddZone(3,  ZoneRole.InnerExpansionP1, 0.39f + jx, 0.14f - jy, 2, false, 0, p1Faction);
                AddZone(4,  ZoneRole.InnerExpansionP2, 0.61f - jx, 0.86f + jy, 2, false, 0, p2Faction);
                AddZone(5,  ZoneRole.InnerExpansionP1, 0.14f - jy, 0.44f + jx, 2, false, 0, p1Faction);
                AddZone(6,  ZoneRole.InnerExpansionP2, 0.86f + jy, 0.56f - jx, 2, false, 0, p2Faction);
                AddZone(7,  ZoneRole.ContestedTown,    0.18f + jx, 0.82f - jy, 3, true,  0, neutralBiomeA);
                AddZone(8,  ZoneRole.ContestedTown,    0.82f - jx, 0.18f + jy, 3, true,  0, neutralBiomeB);
                AddZone(9,  ZoneRole.FlankResource,    0.34f,      0.52f + jy, 3, false, 0, neutralBiomeA);
                AddZone(10, ZoneRole.FlankResource,    0.66f,      0.48f - jy, 3, false, 0, neutralBiomeB);
                AddZone(11, ZoneRole.CentralTreasure,  0.50f,      0.50f,      4, false, 0, Faction.Haven);

                Link(1, 3); Link(1, 5);
                Link(2, 4); Link(2, 6);
                Link(3, 8); Link(3, 10);
                Link(4, 7); Link(4, 9);
                Link(5, 7); Link(5, 9);
                Link(6, 8); Link(6, 10);
                Link(7, 9); Link(8, 10);
                Link(9, 11); Link(10, 11);
            }
            else
            {
                // Large (176) & future XL/H/I: 15 Zones (multi-ring classic HoMM V macro layout with 4 Neutral Towns)
                AddZone(1,  ZoneRole.Player1Home,      0.11f + jx, 0.11f + jy, 1, true,  1, p1Faction);
                AddZone(2,  ZoneRole.Player2Home,      0.89f - jx, 0.89f - jy, 1, true,  2, p2Faction);
                AddZone(3,  ZoneRole.InnerExpansionP1, 0.34f + jx, 0.12f,      2, false, 0, p1Faction);
                AddZone(4,  ZoneRole.InnerExpansionP2, 0.66f - jx, 0.88f,      2, false, 0, p2Faction);
                AddZone(5,  ZoneRole.InnerExpansionP1, 0.11f,      0.35f + jy, 2, false, 0, p1Faction);
                AddZone(6,  ZoneRole.InnerExpansionP2, 0.89f,      0.65f - jy, 2, false, 0, p2Faction);
                AddZone(7,  ZoneRole.FlankResource,    0.58f + jx, 0.13f - jy, 3, false, 0, neutralBiomeB);
                AddZone(8,  ZoneRole.FlankResource,    0.42f - jx, 0.87f + jy, 3, false, 0, neutralBiomeA);
                AddZone(9,  ZoneRole.ContestedTown,    0.15f + jx, 0.84f - jy, 3, true,  0, neutralBiomeA);
                AddZone(10, ZoneRole.ContestedTown,    0.85f - jx, 0.16f + jy, 3, true,  0, neutralBiomeB);
                AddZone(11, ZoneRole.ContestedTown,    0.26f,      0.56f + jy, 3, true,  0, neutralBiomeC);
                AddZone(12, ZoneRole.ContestedTown,    0.74f,      0.44f - jy, 3, true,  0, neutralBiomeD);
                AddZone(13, ZoneRole.FlankResource,    0.42f - jx, 0.68f,      3, false, 0, neutralBiomeA);
                AddZone(14, ZoneRole.FlankResource,    0.58f + jx, 0.32f,      3, false, 0, neutralBiomeB);
                AddZone(15, ZoneRole.CentralTreasure,  0.50f,      0.50f,      4, false, 0, Faction.Haven);

                Link(1, 3); Link(1, 5);
                Link(2, 4); Link(2, 6);
                Link(3, 7); Link(3, 14);
                Link(4, 8); Link(4, 13);
                Link(5, 11); Link(5, 14);
                Link(6, 12); Link(6, 13);
                Link(7, 10); Link(7, 14);
                Link(8, 9);  Link(8, 13);
                Link(9, 11); Link(10, 12);
                Link(11, 13); Link(11, 15);
                Link(12, 14); Link(12, 15);
                Link(13, 15); Link(14, 15);
            }

            return zones;
        }
        #endregion

        #region Stage 2: Organic Domain-Warped Voronoi & Ridges
        private static void RasterizeZonesAndRidges(
            int size,
            int seed,
            WorldMapTemplateType templateType,
            List<ZoneSpec> zones,
            WorldTileType[] terrain,
            byte[] zoneIds,
            byte[] flags,
            byte flagPassWall)
        {
            float warpAmp = Mathf.Clamp(size * 0.045f, 3.0f, 7.5f);
            float warpFreq = 0.065f;
            float ridgeHalfWidth = templateType == WorldMapTemplateType.BorderedLands ? 2.15f : 1.20f;

            for (int y = 0; y < size; y++)
            {
                int row = y * size;
                for (int x = 0; x < size; x++)
                {
                    int idx = row + x;

                    float wx = x + (ValueNoise2D(x * warpFreq, y * warpFreq, seed ^ 0x1A2B) - 0.5f) * 2f * warpAmp;
                    float wy = y + (ValueNoise2D(x * warpFreq, y * warpFreq, seed ^ 0x4C5D) - 0.5f) * 2f * warpAmp;

                    float bestD1 = float.MaxValue;
                    float bestD2 = float.MaxValue;
                    int bestZone = 0;

                    for (int z = 0; z < zones.Count; z++)
                    {
                        float dx = wx - zones[z].Center.x;
                        float dy = wy - zones[z].Center.y;
                        float dSq = dx * dx + dy * dy;
                        if (dSq < bestD1)
                        {
                            bestD2 = bestD1;
                            bestD1 = dSq;
                            bestZone = z;
                        }
                        else if (dSq < bestD2)
                        {
                            bestD2 = dSq;
                        }
                    }

                    ZoneSpec ownerZone = zones[bestZone];
                    zoneIds[idx] = ownerZone.Id;

                    // Outer 2-tile impassable forest/mountain boundary frame
                    if (x <= 1 || y <= 1 || x >= size - 2 || y >= size - 2)
                    {
                        terrain[idx] = WorldTileType.Mountain;
                        flags[idx] |= flagPassWall;
                        continue;
                    }

                    float borderGap = Mathf.Sqrt(bestD2) - Mathf.Sqrt(bestD1);
                    float edgeNoise = (ValueNoise2D(x * 0.22f, y * 0.22f, seed ^ 0x77E1) - 0.5f) * 1.15f;

                    bool isRidge = false;
                    if (templateType == WorldMapTemplateType.BorderedLands)
                    {
                        isRidge = (borderGap + edgeNoise) < ridgeHalfWidth;
                    }
                    else
                    {
                        // FreeRoam: lighter broken scenic forest ridges with wide open natural passages
                        float breakNoise = ValueNoise2D(x * 0.11f, y * 0.11f, seed ^ 0x29F3);
                        isRidge = (borderGap + edgeNoise * 0.6f) < ridgeHalfWidth && breakNoise > 0.54f;
                    }

                    if (isRidge)
                    {
                        terrain[idx] = WorldTileType.Mountain;
                        if (templateType == WorldMapTemplateType.BorderedLands)
                        {
                            flags[idx] |= flagPassWall;
                        }
                    }
                    else
                    {
                        WorldTileType baseTile = ownerZone.BiomeFaction == Faction.Necropolis
                            ? WorldTileType.Dirt
                            : WorldTileType.Grass;

                        // Subtle organic soil/moss variation per biome (strictly land-only)
                        float patch = ValueNoise2D(x * 0.14f, y * 0.14f, seed ^ 0x5519);
                        if (ownerZone.Role == ZoneRole.Player1Home)
                        {
                            if (patch > 0.77f) baseTile = WorldTileType.Dirt;
                        }
                        else if (ownerZone.Role == ZoneRole.Player2Home)
                        {
                            if (patch > 0.73f) baseTile = WorldTileType.Grass;
                        }
                        else if (ownerZone.Role == ZoneRole.CentralTreasure || ownerZone.Role == ZoneRole.FlankResource || ownerZone.Role == ZoneRole.ContestedTown)
                        {
                            if (patch > 0.68f) baseTile = WorldTileType.Dirt;
                        }

                        terrain[idx] = baseTile;
                    }
                }
            }

            // BorderedLands watertight zone-seam guarantee: ensure zero 4-way or 8-way cracks between distinct zones
            if (templateType == WorldMapTemplateType.BorderedLands)
            {
                for (int y = 2; y < size - 2; y++)
                {
                    int row = y * size;
                    for (int x = 2; x < size - 2; x++)
                    {
                        int idx = row + x;
                        byte z0 = zoneIds[idx];
                        if (zoneIds[idx - 1] != z0 || zoneIds[idx + 1] != z0
                            || zoneIds[idx - size] != z0 || zoneIds[idx + size] != z0)
                        {
                            terrain[idx] = WorldTileType.Mountain;
                            flags[idx] |= flagPassWall;
                        }
                    }
                }
            }
        }
        #endregion

        #region Stage 3 & 4: Courtyards, Passes, and Weighted-A* Organic Roads
        private static Vector2Int ClampTownPos(Vector2Int raw, int size)
        {
            // Keep full 3x3 town body ([cx-1..cx+1, cy-1..cy+1]) plus front approach (cx, cy-2) and runway (cx, cy-3) inside interior bounds
            return new Vector2Int(
                Mathf.Clamp(raw.x, 6, size - 7),
                Mathf.Clamp(raw.y, 7, size - 7)
            );
        }

        private static Vector2Int ClampInterior(Vector2Int raw, int size, int margin)
        {
            return new Vector2Int(
                Mathf.Clamp(raw.x, margin, size - margin - 1),
                Mathf.Clamp(raw.y, margin, size - margin - 1)
            );
        }

        private static void CarveTownCourtyard(
            int size,
            Vector2Int townPos,
            Vector2Int entrance,
            ZoneSpec zone,
            WorldTileType[] terrain,
            byte[] zoneIds,
            byte[] flags,
            byte townFlags)
        {
            WorldTileType baseTerrain = zone.BiomeFaction == Faction.Necropolis ? WorldTileType.Dirt : WorldTileType.Grass;

            // Clear passable courtyard surrounding the 3x3 town body and south front-gate approach
            for (int dx = -2; dx <= 2; dx++)
            {
                for (int dy = -3; dy <= 2; dy++)
                {
                    int nx = townPos.x + dx;
                    int ny = townPos.y + dy;
                    if (nx <= 1 || ny <= 1 || nx >= size - 2 || ny >= size - 2) continue;
                    int idx = ny * size + nx;
                    terrain[idx] = baseTerrain;
                    zoneIds[idx] = zone.Id;
                    flags[idx] &= unchecked((byte)~4); // Clear FlagPassWall inside courtyard

                    if (Mathf.Abs(dx) <= 1 && Mathf.Abs(dy) <= 1)
                    {
                        // Reserve all 9 tiles of the solid 3x3 town body so zero roads, entities, or groves enter it
                        flags[idx] |= townFlags;
                    }
                    else if (Mathf.Abs(dx) <= 1 && dy == -2)
                    {
                        flags[idx] |= 1; // FlagProtected along front gate apron
                    }
                }
            }

            if (entrance.x > 1 && entrance.y > 1 && entrance.x < size - 2 && entrance.y < size - 2)
            {
                int eIdx = entrance.y * size + entrance.x;
                terrain[eIdx] = WorldTileType.Road;
                flags[eIdx] = (byte)((flags[eIdx] & ~8) | 3); // Walkable FlagProtected | FlagRoad, never FlagOccupied
            }

            Vector2Int runway = new Vector2Int(entrance.x, entrance.y - 1);
            if (runway.x > 1 && runway.y > 1 && runway.x < size - 2 && runway.y < size - 2)
            {
                int rIdx = runway.y * size + runway.x;
                flags[rIdx] |= 1; // FlagProtected clear runway in front of gate
            }
        }

        private static void ClearDiskPassable(int size, Vector2Int center, int radius, ZoneSpec zone, WorldTileType[] terrain, byte[] zoneIds, byte[] flags)
        {
            WorldTileType baseTerrain = zone.BiomeFaction == Faction.Necropolis ? WorldTileType.Dirt : WorldTileType.Grass;
            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dy = -radius; dy <= radius; dy++)
                {
                    if (dx * dx + dy * dy > radius * radius) continue;
                    int nx = center.x + dx;
                    int ny = center.y + dy;
                    if (nx <= 1 || ny <= 1 || nx >= size - 2 || ny >= size - 2) continue;
                    int idx = ny * size + nx;
                    if (terrain[idx] == WorldTileType.Mountain)
                    {
                        terrain[idx] = baseTerrain;
                    }
                    flags[idx] &= unchecked((byte)~4); // Clear FlagPassWall inside hub clearing
                    zoneIds[idx] = zone.Id;
                }
            }
        }

        private static PassRecord CarveZonePass(
            int size,
            ZoneSpec za,
            ZoneSpec zb,
            WorldMapTemplateType templateType,
            WorldTileType[] terrain,
            byte[] zoneIds,
            byte[] flags,
            byte roadFlags,
            byte passWallFlag)
        {
            Vector2 a = new Vector2(za.Anchor.x, za.Anchor.y);
            Vector2 b = new Vector2(zb.Anchor.x, zb.Anchor.y);
            Vector2 delta = b - a;
            int samples = Mathf.Max(16, Mathf.CeilToInt(delta.magnitude * 2f));

            // Find the ridge crossing midpoint between zone A and zone B
            Vector2Int bestMid = new Vector2Int(
                Mathf.Clamp(Mathf.RoundToInt((a.x + b.x) * 0.5f), 4, size - 5),
                Mathf.Clamp(Mathf.RoundToInt((a.y + b.y) * 0.5f), 4, size - 5)
            );

            int firstB = -1;
            int lastA = -1;
            for (int s = 0; s <= samples; s++)
            {
                float t = s / (float)samples;
                int px = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(a.x, b.x, t)), 3, size - 4);
                int py = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(a.y, b.y, t)), 3, size - 4);
                byte zid = zoneIds[py * size + px];
                if (zid == za.Id) lastA = s;
                else if (zid == zb.Id && firstB < 0) firstB = s;
            }

            if (lastA >= 0 && firstB >= 0)
            {
                float midT = (lastA + firstB) * 0.5f / samples;
                bestMid = new Vector2Int(
                    Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(a.x, b.x, midT)), 4, size - 5),
                    Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(a.y, b.y, midT)), 4, size - 5)
                );
            }

            // Pick cardinal pass axis aligned with the dominant direction between zones
            Vector2Int dir;
            if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.y))
            {
                dir = new Vector2Int(delta.x >= 0f ? 1 : -1, 0);
            }
            else
            {
                dir = new Vector2Int(0, delta.y >= 0f ? 1 : -1);
            }
            Vector2Int perp = new Vector2Int(-dir.y, dir.x);

            if (templateType == WorldMapTemplateType.BorderedLands)
            {
                // Carve 1-tile road throat extending into open interior of both Zone A (-dir) and Zone B (+dir)
                int maxNeg = 4;
                for (int step = 1; step <= 10; step++)
                {
                    Vector2Int p = bestMid - dir * step;
                    if (p.x <= 2 || p.y <= 2 || p.x >= size - 3 || p.y >= size - 3) break;
                    maxNeg = step;
                    int idx = p.y * size + p.x;
                    if (step >= 3 && zoneIds[idx] == za.Id && terrain[idx] != WorldTileType.Mountain) break;
                }
                int maxPos = 4;
                for (int step = 1; step <= 10; step++)
                {
                    Vector2Int p = bestMid + dir * step;
                    if (p.x <= 2 || p.y <= 2 || p.x >= size - 3 || p.y >= size - 3) break;
                    maxPos = step;
                    int idx = p.y * size + p.x;
                    if (step >= 3 && zoneIds[idx] == zb.Id && terrain[idx] != WorldTileType.Mountain) break;
                }

                for (int step = -maxNeg; step <= maxPos; step++)
                {
                    Vector2Int p = bestMid + dir * step;
                    if (p.x <= 1 || p.y <= 1 || p.x >= size - 2 || p.y >= size - 2) continue;
                    int idx = p.y * size + p.x;
                    terrain[idx] = WorldTileType.Road;
                    flags[idx] = (byte)((flags[idx] & ~passWallFlag) | roadFlags);
                }

                // Flanking walls strictly perpendicular to the throat at step -1, 0, +1 (prevents any 8-way diagonal bypass)
                for (int along = -1; along <= 1; along++)
                {
                    int maxDepth = along == 0 ? 2 : 1;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        for (int depth = 1; depth <= maxDepth; depth++)
                        {
                            Vector2Int w = bestMid + dir * along + perp * (side * depth);
                            if (w.x <= 1 || w.y <= 1 || w.x >= size - 2 || w.y >= size - 2) continue;
                            int wIdx = w.y * size + w.x;
                            if ((flags[wIdx] & 8) == 0 && (flags[wIdx] & 2) == 0) // Never overwrite Town/Road
                            {
                                terrain[wIdx] = WorldTileType.Mountain;
                                flags[wIdx] |= passWallFlag;
                            }
                        }
                    }
                }
            }
            else
            {
                // FreeRoam: carve wide 3-4 tile open pass with zero guard stack
                for (int step = -4; step <= 4; step++)
                {
                    for (int lat = -1; lat <= 2; lat++)
                    {
                        Vector2Int p = bestMid + dir * step + perp * lat;
                        if (p.x <= 1 || p.y <= 1 || p.x >= size - 2 || p.y >= size - 2) continue;
                        int idx = p.y * size + p.x;
                        if (lat == 0)
                        {
                            terrain[idx] = WorldTileType.Road;
                            flags[idx] |= roadFlags;
                        }
                        else if (terrain[idx] == WorldTileType.Mountain)
                        {
                            terrain[idx] = WorldTileType.Grass;
                        }
                    }
                }
            }

            return new PassRecord
            {
                ZoneA = za.Id,
                ZoneB = zb.Id,
                Throat = bestMid,
                Dir = dir,
                Perp = perp,
                HasGuard = false
            };
        }

        private static void CarveOrganicRoad(
            int size,
            int seed,
            Vector2Int start,
            Vector2Int goal,
            WorldTileType[] terrain,
            byte[] flags,
            byte flagProtected,
            byte flagRoad,
            byte flagPassWall)
        {
            if (start == goal) return;
            if (start.x <= 1 || start.y <= 1 || start.x >= size - 2 || start.y >= size - 2) return;
            if (goal.x <= 1 || goal.y <= 1 || goal.x >= size - 2 || goal.y >= size - 2) return;

            int total = size * size;
            float[] gCost = new float[total];
            int[] parent = new int[total];
            bool[] closed = new bool[total];

            for (int i = 0; i < total; i++)
            {
                gCost[i] = float.MaxValue;
                parent[i] = -1;
            }

            int startIdx = start.y * size + start.x;
            int goalIdx = goal.y * size + goal.x;

            // Resizable binary min-heap with per-entry keys (safe under lazy re-insertion)
            int heapCap = Mathf.Max(256, size * 4);
            int[] heapNodes = new int[heapCap];
            float[] heapKeys = new float[heapCap];
            int heapCount = 0;

            void Push(int node, float f)
            {
                if (heapCount >= heapCap)
                {
                    heapCap *= 2;
                    Array.Resize(ref heapNodes, heapCap);
                    Array.Resize(ref heapKeys, heapCap);
                }

                int pos = heapCount++;
                while (pos > 0)
                {
                    int pPos = (pos - 1) >> 1;
                    if (f < heapKeys[pPos])
                    {
                        heapNodes[pos] = heapNodes[pPos];
                        heapKeys[pos] = heapKeys[pPos];
                        pos = pPos;
                    }
                    else break;
                }
                heapNodes[pos] = node;
                heapKeys[pos] = f;
            }

            int Pop()
            {
                int root = heapNodes[0];
                heapCount--;
                if (heapCount > 0)
                {
                    int lastNode = heapNodes[heapCount];
                    float lastKey = heapKeys[heapCount];
                    int pos = 0;
                    int half = heapCount >> 1;
                    while (pos < half)
                    {
                        int left = (pos << 1) + 1;
                        int best = left;
                        int right = left + 1;
                        if (right < heapCount && heapKeys[right] < heapKeys[left]) best = right;
                        if (heapKeys[best] < lastKey)
                        {
                            heapNodes[pos] = heapNodes[best];
                            heapKeys[pos] = heapKeys[best];
                            pos = best;
                        }
                        else break;
                    }
                    heapNodes[pos] = lastNode;
                    heapKeys[pos] = lastKey;
                }
                return root;
            }

            gCost[startIdx] = 0f;
            Push(startIdx, Mathf.Abs(start.x - goal.x) + Mathf.Abs(start.y - goal.y));

            bool found = false;
            while (heapCount > 0)
            {
                int cur = Pop();
                if (closed[cur]) continue;
                closed[cur] = true;

                if (cur == goalIdx)
                {
                    found = true;
                    break;
                }

                int cy = cur / size;
                int cx = cur - cy * size;
                float cg = gCost[cur];

                for (int d = 0; d < 4; d++)
                {
                    int nx = cx + CardDx[d];
                    int ny = cy + CardDy[d];
                    if (nx <= 1 || ny <= 1 || nx >= size - 2 || ny >= size - 2) continue;

                    int nIdx = ny * size + nx;
                    if (closed[nIdx]) continue;

                    // Strictly avoid carving through Towns (occupied) or Chokepoint Pass flanking walls
                    if (nIdx != goalIdx && (flags[nIdx] & (8 | flagPassWall)) != 0) continue;

                    float stepCost;
                    if (terrain[nIdx] == WorldTileType.Road)
                    {
                        stepCost = 0.55f; // Prefer merging onto existing highways cleanly
                    }
                    else if (terrain[nIdx] == WorldTileType.Mountain)
                    {
                        stepCost = 14.0f; // Avoid mountains unless forced to maintain connectivity
                    }
                    else
                    {
                        float jitter = ValueNoise2D(nx * 0.25f, ny * 0.25f, seed ^ 0x61C3) * 0.65f;
                        stepCost = 1.0f + jitter;
                    }

                    float ng = cg + stepCost;
                    if (ng < gCost[nIdx])
                    {
                        gCost[nIdx] = ng;
                        parent[nIdx] = cur;
                        float h = (Mathf.Abs(nx - goal.x) + Mathf.Abs(ny - goal.y)) * 0.9f;
                        Push(nIdx, ng + h);
                    }
                }
            }

            if (!found) return;

            int trace = goalIdx;
            while (trace != -1)
            {
                if ((flags[trace] & 8) == 0) // Never overwrite Town center
                {
                    terrain[trace] = WorldTileType.Road;
                    flags[trace] |= (byte)(flagRoad | flagProtected);
                }
                trace = parent[trace];
            }
        }
        #endregion

        #region Stage 5 & 6: Guaranteed Homeland Economy & Atomic Guarded Clusters
        private static void PopulateZoneClusters(
            int size,
            WorldMapSizeTier sizeTier,
            int seed,
            ZoneSpec zone,
            WorldLandmarkType homeMartialBooster,
            WorldLandmarkType homeMagicBooster,
            WorldTileType[] terrain,
            byte[] zoneIds,
            byte[] flags,
            byte flagProtected,
            byte flagRoad,
            byte flagPassWall,
            byte flagOccupied,
            WorldMapBlueprint blueprint,
            IReadOnlyList<CreatureGuardCandidate> roster,
            IReadOnlyList<string> spells,
            List<ArtifactData> commonArts,
            List<ArtifactData> majorArts,
            List<ArtifactData> relicArts,
            ref int rareMineCursor,
            ref int nextClusterId,
            System.Random rng)
        {
            int tierRank = sizeTier == WorldMapSizeTier.Tiny ? 0
                : (sizeTier == WorldMapSizeTier.Small ? 1
                : (sizeTier == WorldMapSizeTier.Medium ? 2 : 3));

            if (zone.Role == ZoneRole.Player1Home || zone.Role == ZoneRole.Player2Home)
            {
                // 1. GUARANTEED Inner-Homeland Sawmill (Wood) + 2 Wood piles (Tier 1-2 guard, road spur)
                TryPlaceMineCluster(
                    size, seed, zone, ResourceType.Wood, dailyIncome: 2, loosePileQty: 5,
                    minDist: 5, maxDist: 14, connectRoadSpur: true,
                    terrain, zoneIds, flags, flagProtected, flagRoad, flagPassWall, flagOccupied,
                    blueprint, roster, ref nextClusterId, rng, forceFallback: true
                );

                // 2. GUARANTEED Inner-Homeland Ore Pit (Ore) + 2 Ore piles (Tier 1-2 guard, road spur)
                TryPlaceMineCluster(
                    size, seed, zone, ResourceType.Ore, dailyIncome: 2, loosePileQty: 5,
                    minDist: 5, maxDist: 14, connectRoadSpur: true,
                    terrain, zoneIds, flags, flagProtected, flagRoad, flagPassWall, flagOccupied,
                    blueprint, roster, ref nextClusterId, rng, forceFallback: true
                );

                // 3. GUARANTEED Mid/Outer-Homeland Gems Mine + 2 Gems piles (Tier 2-3 guard)
                ResourceType homeRareRes = RareResourcePool[rareMineCursor++ % RareResourcePool.Length];
                TryPlaceMineCluster(
                    size, seed, zone, homeRareRes, dailyIncome: 1, loosePileQty: 3,
                    minDist: 8, maxDist: 22, connectRoadSpur: false,
                    terrain, zoneIds, flags, flagProtected, flagRoad, flagPassWall, flagOccupied,
                    blueprint, roster, ref nextClusterId, rng, forceFallback: true
                );

                // 4. GUARANTEED Mid/Outer-Homeland Gold Mine + 2 Gold piles (Tier 2-3 guard)
                TryPlaceMineCluster(
                    size, seed, zone, ResourceType.Gold, dailyIncome: 1000, loosePileQty: 700,
                    minDist: 8, maxDist: 24, connectRoadSpur: false,
                    terrain, zoneIds, flags, flagProtected, flagRoad, flagPassWall, flagOccupied,
                    blueprint, roster, ref nextClusterId, rng, forceFallback: true
                );

                // 5. GUARANTEED Symmetric Starter Gold/Chest & Common Artifact Alcoves (2 on T/S, 3 on M/L)
                TryPlaceTreasureArtifactCluster(
                    size, zone, includeArtifact: false, artifactPool: commonArts,
                    chestGold: 1500, chestXp: 1000, extraRes: ResourceType.Gold, extraResQty: 600,
                    minDist: 5, maxDist: 18, terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied,
                    blueprint, roster, ref nextClusterId, rng, forceFallback: true
                );
                TryPlaceTreasureArtifactCluster(
                    size, zone, includeArtifact: true, artifactPool: commonArts,
                    chestGold: 1500, chestXp: 1000, extraRes: ResourceType.Gold, extraResQty: 500,
                    minDist: 7, maxDist: 22, terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied,
                    blueprint, roster, ref nextClusterId, rng, forceFallback: true
                );
                if (tierRank >= 2)
                {
                    TryPlaceTreasureArtifactCluster(
                        size, zone, includeArtifact: false, artifactPool: commonArts,
                        chestGold: 1800, chestXp: 1200, extraRes: ResourceType.Wood, extraResQty: 6,
                        minDist: 8, maxDist: 26, terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied,
                        blueprint, roster, ref nextClusterId, rng, forceFallback: true
                    );
                }

                // 6. GUARANTEED Homeland Tier 1-2 Faction Dwelling + Level-1 Spell Shrine
                TryPlaceDwellingCluster(
                    size, zone, preferredFaction: zone.BiomeFaction, minTier: 1, maxTier: 2,
                    minDist: 6, maxDist: 22, terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied,
                    blueprint, roster, ref nextClusterId, rng, forceFallback: true
                );
                TryPlaceShrineCluster(
                    size, zone, minDist: 6, maxDist: 22, terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied,
                    blueprint, roster, spells, ref nextClusterId, rng, forceFallback: true
                );

                // 7. GUARANTEED Symmetric Homeland Adventure Landmarks
                // 7a. Learning Stone (guarded) + 2 Symmetric Stat Boosters (guarded)
                TryPlaceGuardedLandmarkCluster(
                    size, zone, WorldLandmarkType.LearningStone, minDist: 6, maxDist: 22,
                    terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied,
                    blueprint, roster, ref nextClusterId, rng, forceFallback: true
                );
                TryPlaceGuardedLandmarkCluster(
                    size, zone, homeMartialBooster, minDist: 6, maxDist: 24,
                    terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied,
                    blueprint, roster, ref nextClusterId, rng, forceFallback: true
                );
                TryPlaceGuardedLandmarkCluster(
                    size, zone, homeMagicBooster, minDist: 7, maxDist: 24,
                    terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied,
                    blueprint, roster, ref nextClusterId, rng, forceFallback: true
                );

                // 7b. Stables (open roadside nook near starter road/exit) + 2-3 Campfires in light side clearings
                TryPlaceOpenLandmark(
                    size, zone, WorldLandmarkType.Stables, minDist: 4, maxDist: 12,
                    terrain, zoneIds, flags, flagProtected, flagRoad, flagPassWall, flagOccupied,
                    blueprint, rng, preferNearRoad: true, forceFallback: true
                );
                int homeCampfires = tierRank >= 2 ? 3 : 2;
                for (int cf = 0; cf < homeCampfires; cf++)
                {
                    TryPlaceOpenLandmark(
                        size, zone, WorldLandmarkType.Campfire, minDist: 5, maxDist: 22 + tierRank * 3,
                        terrain, zoneIds, flags, flagProtected, flagRoad, flagPassWall, flagOccupied,
                        blueprint, rng, preferNearRoad: false, forceFallback: true
                    );
                }

                // 8. Extra Guarded Resource Pockets inside Homeland (scaled by tier, zero random monsters)
                int homePockets = 2 + tierRank; // T:2, S:3, M:4, L:5
                ResourceType[] homePocketRes = { ResourceType.Gold, ResourceType.Wood, ResourceType.Ore, ResourceType.Gems, ResourceType.Gold };
                for (int p = 0; p < homePockets; p++)
                {
                    ResourceType pr = homePocketRes[p % homePocketRes.Length];
                    int qty = pr == ResourceType.Gold ? 900 : (pr == ResourceType.Gems ? 3 : 6);
                    TryPlaceResourcePocketCluster(
                        size, zone, pr, qty, minDist: 6, maxDist: 24 + tierRank * 4,
                        terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied,
                        blueprint, roster, ref nextClusterId, rng, forceFallback: false
                    );
                }
            }
            else if (zone.Role == ZoneRole.InnerExpansionP1 || zone.Role == ZoneRole.InnerExpansionP2)
            {
                // Guaranteed Rare Resource Mine (Gems) + Gold Mine + Dwellings + Shrines + Artifacts + Landmarks + Pockets
                ResourceType rareRes = RareResourcePool[rareMineCursor++ % RareResourcePool.Length];
                TryPlaceMineCluster(
                    size, seed, zone, rareRes, dailyIncome: 1, loosePileQty: 3,
                    minDist: 4, maxDist: 22, connectRoadSpur: false,
                    terrain, zoneIds, flags, flagProtected, flagRoad, flagPassWall, flagOccupied,
                    blueprint, roster, ref nextClusterId, rng, forceFallback: true
                );
                TryPlaceMineCluster(
                    size, seed, zone, ResourceType.Gold, dailyIncome: 1000, loosePileQty: 750,
                    minDist: 4, maxDist: 24, connectRoadSpur: false,
                    terrain, zoneIds, flags, flagProtected, flagRoad, flagPassWall, flagOccupied,
                    blueprint, roster, ref nextClusterId, rng, forceFallback: true
                );

                int expTreasures = tierRank >= 2 ? 3 : 2;
                for (int t = 0; t < expTreasures; t++)
                {
                    TryPlaceTreasureArtifactCluster(
                        size, zone, includeArtifact: t < 2, artifactPool: t == 0 ? commonArts : majorArts,
                        chestGold: 2000, chestXp: 1500, extraRes: t % 2 == 0 ? rareRes : ResourceType.Gold, extraResQty: t % 2 == 0 ? 3 : 900,
                        minDist: 4, maxDist: 24 + tierRank * 3, terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied,
                        blueprint, roster, ref nextClusterId, rng, forceFallback: t == 0
                    );
                }

                int expDwellings = tierRank >= 2 ? 2 : 1;
                for (int d = 0; d < expDwellings; d++)
                {
                    TryPlaceDwellingCluster(
                        size, zone, preferredFaction: zone.BiomeFaction, minTier: 2 + d, maxTier: 3 + d,
                        minDist: 4, maxDist: 24 + tierRank * 3, terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied,
                        blueprint, roster, ref nextClusterId, rng, forceFallback: d == 0
                    );
                }

                int expShrines = tierRank >= 2 ? 2 : 1;
                for (int s = 0; s < expShrines; s++)
                {
                    TryPlaceShrineCluster(
                        size, zone, minDist: 4, maxDist: 24 + tierRank * 3, terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied,
                        blueprint, roster, spells, ref nextClusterId, rng, forceFallback: s == 0
                    );
                }

                // Expansion Adventure Landmarks
                TryPlaceGuardedLandmarkCluster(
                    size, zone, WorldLandmarkType.LearningStone, minDist: 4, maxDist: 24 + tierRank * 3,
                    terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied,
                    blueprint, roster, ref nextClusterId, rng, forceFallback: false
                );
                int expBoosters = tierRank >= 2 ? 2 : 1;
                for (int b = 0; b < expBoosters; b++)
                {
                    WorldLandmarkType booster = PickStatBoosterLandmark(zone.Id + b, rng);
                    TryPlaceGuardedLandmarkCluster(
                        size, zone, booster, minDist: 4, maxDist: 24 + tierRank * 3,
                        terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied,
                        blueprint, roster, ref nextClusterId, rng, forceFallback: false
                    );
                }
                TryPlaceOpenLandmark(
                    size, zone, WorldLandmarkType.Stables, minDist: 4, maxDist: 16,
                    terrain, zoneIds, flags, flagProtected, flagRoad, flagPassWall, flagOccupied,
                    blueprint, rng, preferNearRoad: true, forceFallback: false
                );
                for (int cf = 0; cf < 2; cf++)
                {
                    TryPlaceOpenLandmark(
                        size, zone, WorldLandmarkType.Campfire, minDist: 4, maxDist: 24 + tierRank * 3,
                        terrain, zoneIds, flags, flagProtected, flagRoad, flagPassWall, flagOccupied,
                        blueprint, rng, preferNearRoad: false, forceFallback: false
                    );
                }

                int expPockets = 2 + tierRank;
                for (int p = 0; p < expPockets; p++)
                {
                    ResourceType pr = (p % 3 == 0) ? ResourceType.Gems : (p % 3 == 1 ? ResourceType.Gold : ResourceType.Ore);
                    int qty = pr == ResourceType.Gold ? 1100 : (pr == ResourceType.Gems ? 4 : 7);
                    TryPlaceResourcePocketCluster(
                        size, zone, pr, qty, minDist: 4, maxDist: 26 + tierRank * 3,
                        terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied,
                        blueprint, roster, ref nextClusterId, rng, forceFallback: false
                    );
                }
            }
            else if (zone.Role == ZoneRole.FlankResource || zone.Role == ZoneRole.ContestedTown)
            {
                ResourceType rareRes = RareResourcePool[rareMineCursor++ % RareResourcePool.Length];
                TryPlaceMineCluster(
                    size, seed, zone, ResourceType.Gold, dailyIncome: 1000, loosePileQty: 1000,
                    minDist: 4, maxDist: 24, connectRoadSpur: false,
                    terrain, zoneIds, flags, flagProtected, flagRoad, flagPassWall, flagOccupied,
                    blueprint, roster, ref nextClusterId, rng, forceFallback: true
                );
                TryPlaceMineCluster(
                    size, seed, zone, rareRes, dailyIncome: 1, loosePileQty: 4,
                    minDist: 4, maxDist: 26, connectRoadSpur: false,
                    terrain, zoneIds, flags, flagProtected, flagRoad, flagPassWall, flagOccupied,
                    blueprint, roster, ref nextClusterId, rng, forceFallback: false
                );
                if (tierRank >= 2)
                {
                    ResourceType bonusMine = (zone.Id % 2 == 0) ? ResourceType.Wood : ResourceType.Ore;
                    TryPlaceMineCluster(
                        size, seed, zone, bonusMine, dailyIncome: 2, loosePileQty: 6,
                        minDist: 5, maxDist: 28, connectRoadSpur: false,
                        terrain, zoneIds, flags, flagProtected, flagRoad, flagPassWall, flagOccupied,
                        blueprint, roster, ref nextClusterId, rng, forceFallback: false
                    );
                }

                int flankTreasures = tierRank >= 2 ? 3 : 2;
                for (int t = 0; t < flankTreasures; t++)
                {
                    TryPlaceTreasureArtifactCluster(
                        size, zone, includeArtifact: t < 2, artifactPool: majorArts,
                        chestGold: 2500, chestXp: 1500, extraRes: t % 2 == 0 ? ResourceType.Gold : rareRes, extraResQty: t % 2 == 0 ? 1000 : 4,
                        minDist: 4, maxDist: 26 + tierRank * 3, terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied,
                        blueprint, roster, ref nextClusterId, rng, forceFallback: false
                    );
                }

                int flankDwellings = tierRank >= 2 ? 2 : 1;
                for (int d = 0; d < flankDwellings; d++)
                {
                    TryPlaceDwellingCluster(
                        size, zone, preferredFaction: zone.BiomeFaction, minTier: 3 + d, maxTier: 5,
                        minDist: 5, maxDist: 26 + tierRank * 3, terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied,
                        blueprint, roster, ref nextClusterId, rng, forceFallback: false
                    );
                }

                int flankShrines = tierRank >= 2 ? 2 : 1;
                for (int s = 0; s < flankShrines; s++)
                {
                    TryPlaceShrineCluster(
                        size, zone, minDist: 5, maxDist: 26 + tierRank * 3, terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied,
                        blueprint, roster, spells, ref nextClusterId, rng, forceFallback: false
                    );
                }

                // Flank / Contested Landmarks
                TryPlaceGuardedLandmarkCluster(
                    size, zone, WorldLandmarkType.LearningStone, minDist: 4, maxDist: 26 + tierRank * 3,
                    terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied,
                    blueprint, roster, ref nextClusterId, rng, forceFallback: false
                );
                for (int b = 0; b < 2; b++)
                {
                    WorldLandmarkType booster = PickStatBoosterLandmark(zone.Id * 2 + b, rng);
                    TryPlaceGuardedLandmarkCluster(
                        size, zone, booster, minDist: 4, maxDist: 26 + tierRank * 3,
                        terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied,
                        blueprint, roster, ref nextClusterId, rng, forceFallback: false
                    );
                }
                if (tierRank >= 2 || zone.HasTown)
                {
                    TryPlaceOpenLandmark(
                        size, zone, WorldLandmarkType.Stables, minDist: 4, maxDist: 16,
                        terrain, zoneIds, flags, flagProtected, flagRoad, flagPassWall, flagOccupied,
                        blueprint, rng, preferNearRoad: true, forceFallback: false
                    );
                }
                int flankCampfires = tierRank >= 2 ? 3 : 2;
                for (int cf = 0; cf < flankCampfires; cf++)
                {
                    TryPlaceOpenLandmark(
                        size, zone, WorldLandmarkType.Campfire, minDist: 4, maxDist: 26 + tierRank * 3,
                        terrain, zoneIds, flags, flagProtected, flagRoad, flagPassWall, flagOccupied,
                        blueprint, rng, preferNearRoad: false, forceFallback: false
                    );
                }

                int flankPockets = 2 + tierRank;
                for (int p = 0; p < flankPockets; p++)
                {
                    ResourceType pr = (p % 2 == 0) ? ResourceType.Gold : ResourceType.Gems;
                    int qty = pr == ResourceType.Gold ? 1250 : 4;
                    TryPlaceResourcePocketCluster(
                        size, zone, pr, qty, minDist: 4, maxDist: 26 + tierRank * 3,
                        terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied,
                        blueprint, roster, ref nextClusterId, rng, forceFallback: false
                    );
                }
            }
            else if (zone.Role == ZoneRole.CentralTreasure)
            {
                // High-value Central Treasure Vaults: Gold + Gems Mines, Relic/Major Artifacts, High-Tier Dwellings, Shrines
                int goldMines = tierRank >= 1 ? 2 : 1;
                for (int g = 0; g < goldMines; g++)
                {
                    TryPlaceMineCluster(
                        size, seed, zone, ResourceType.Gold, dailyIncome: 1000, loosePileQty: 1200,
                        minDist: 3, maxDist: 24 + tierRank * 3, connectRoadSpur: false,
                        terrain, zoneIds, flags, flagProtected, flagRoad, flagPassWall, flagOccupied,
                        blueprint, roster, ref nextClusterId, rng, forceFallback: g == 0
                    );
                }
                int rareMines = tierRank >= 2 ? 2 : 1;
                for (int rm = 0; rm < rareMines; rm++)
                {
                    TryPlaceMineCluster(
                        size, seed, zone, RareResourcePool[rm % RareResourcePool.Length], dailyIncome: 1, loosePileQty: 5,
                        minDist: 3, maxDist: 24 + tierRank * 3, connectRoadSpur: false,
                        terrain, zoneIds, flags, flagProtected, flagRoad, flagPassWall, flagOccupied,
                        blueprint, roster, ref nextClusterId, rng, forceFallback: rm == 0
                    );
                }

                int vaults = tierRank >= 2 ? 4 : 3;
                for (int v = 0; v < vaults; v++)
                {
                    TryPlaceTreasureArtifactCluster(
                        size, zone, includeArtifact: true, artifactPool: relicArts.Count > 0 ? relicArts : majorArts,
                        chestGold: 3000, chestXp: 2000, extraRes: v % 2 == 0 ? ResourceType.Gold : ResourceType.Gems, extraResQty: v % 2 == 0 ? 1500 : 5,
                        minDist: 3, maxDist: 24 + tierRank * 3, terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied,
                        blueprint, roster, ref nextClusterId, rng, forceFallback: v < 2
                    );
                }
                for (int d = 0; d < 2; d++)
                {
                    TryPlaceDwellingCluster(
                        size, zone, preferredFaction: d == 0 ? Faction.Haven : Faction.Necropolis, minTier: 5, maxTier: 7,
                        minDist: 4, maxDist: 26 + tierRank * 3, terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied,
                        blueprint, roster, ref nextClusterId, rng, forceFallback: d == 0
                    );
                }
                for (int s = 0; s < 2; s++)
                {
                    TryPlaceShrineCluster(
                        size, zone, minDist: 4, maxDist: 26 + tierRank * 3, terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied,
                        blueprint, roster, spells, ref nextClusterId, rng, forceFallback: s == 0
                    );
                }

                // Central Landmarks
                TryPlaceGuardedLandmarkCluster(
                    size, zone, WorldLandmarkType.LearningStone, minDist: 4, maxDist: 24 + tierRank * 3,
                    terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied,
                    blueprint, roster, ref nextClusterId, rng, forceFallback: false
                );
                for (int b = 0; b < 2; b++)
                {
                    WorldLandmarkType booster = PickStatBoosterLandmark(b + 1, rng);
                    TryPlaceGuardedLandmarkCluster(
                        size, zone, booster, minDist: 4, maxDist: 24 + tierRank * 3,
                        terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied,
                        blueprint, roster, ref nextClusterId, rng, forceFallback: false
                    );
                }
                for (int cf = 0; cf < 2; cf++)
                {
                    TryPlaceOpenLandmark(
                        size, zone, WorldLandmarkType.Campfire, minDist: 4, maxDist: 24 + tierRank * 3,
                        terrain, zoneIds, flags, flagProtected, flagRoad, flagPassWall, flagOccupied,
                        blueprint, rng, preferNearRoad: false, forceFallback: false
                    );
                }

                int centralPockets = 2 + (tierRank >= 2 ? 1 : 0);
                for (int p = 0; p < centralPockets; p++)
                {
                    ResourceType pr = p % 2 == 0 ? ResourceType.Gold : ResourceType.Gems;
                    TryPlaceResourcePocketCluster(
                        size, zone, pr, pr == ResourceType.Gold ? 1800 : 6, minDist: 4, maxDist: 26 + tierRank * 3,
                        terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied,
                        blueprint, roster, ref nextClusterId, rng, forceFallback: false
                    );
                }
            }
        }

        private static bool TryPlaceMineCluster(
            int size,
            int seed,
            ZoneSpec zone,
            ResourceType resType,
            int dailyIncome,
            int loosePileQty,
            int minDist,
            int maxDist,
            bool connectRoadSpur,
            WorldTileType[] terrain,
            byte[] zoneIds,
            byte[] flags,
            byte flagProtected,
            byte flagRoad,
            byte flagPassWall,
            byte flagOccupied,
            WorldMapBlueprint blueprint,
            IReadOnlyList<CreatureGuardCandidate> roster,
            ref int nextClusterId,
            System.Random rng,
            bool forceFallback)
        {
            if (!TryCarveWideAlcove(size, zone, minDist, maxDist, terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied, rng,
                out Vector2Int centerReward, out Vector2Int sideA, out Vector2Int sideB, out Vector2Int guardPos, out Vector2Int approachPos, forceFallback))
            {
                return false;
            }

            int clusterId = nextClusterId++;

            // Primary Mine
            blueprint.entities.Add(new BlueprintEntity
            {
                kind = BlueprintEntityKind.Mine,
                x = centerReward.x,
                y = centerReward.y,
                resourceType = resType,
                amount = dailyIncome,
                ownerPlayerIndex = 0,
                clusterId = clusterId
            });

            // 1-2 Matching Loose Resource Piles tucked inside the same alcove behind the guard
            blueprint.entities.Add(new BlueprintEntity
            {
                kind = BlueprintEntityKind.ResourcePickable,
                x = sideA.x,
                y = sideA.y,
                resourceType = resType,
                amount = loosePileQty,
                clusterId = clusterId
            });
            blueprint.entities.Add(new BlueprintEntity
            {
                kind = BlueprintEntityKind.ResourcePickable,
                x = sideB.x,
                y = sideB.y,
                resourceType = resType,
                amount = Mathf.Max(1, loosePileQty - (resType == ResourceType.Gold ? 200 : 1)),
                clusterId = clusterId
            });

            // Value-scaled front guard (Wood/Ore starter mines = Day 1-2 Tier 1-2; Gems/Gold = heavier)
            int rewardValue = ComputeMineClusterValue(resType, loosePileQty * 2, zone.WealthTier);
            PickGuardStack(rewardValue, roster, rng, out string guardName, out int guardCount);

            blueprint.entities.Add(new BlueprintEntity
            {
                kind = BlueprintEntityKind.MonsterStack,
                x = guardPos.x,
                y = guardPos.y,
                creatureId = guardName,
                count = guardCount,
                label = $"Guard_{resType}",
                clusterId = clusterId
            });

            if (connectRoadSpur)
            {
                CarveOrganicRoad(size, seed, zone.Anchor, approachPos, terrain, flags, flagProtected, flagRoad, flagPassWall);
            }
            return true;
        }

        private static bool TryPlaceTreasureArtifactCluster(
            int size,
            ZoneSpec zone,
            bool includeArtifact,
            List<ArtifactData> artifactPool,
            int chestGold,
            int chestXp,
            ResourceType extraRes,
            int extraResQty,
            int minDist,
            int maxDist,
            WorldTileType[] terrain,
            byte[] zoneIds,
            byte[] flags,
            byte flagProtected,
            byte flagPassWall,
            byte flagOccupied,
            WorldMapBlueprint blueprint,
            IReadOnlyList<CreatureGuardCandidate> roster,
            ref int nextClusterId,
            System.Random rng,
            bool forceFallback = false)
        {
            if (!TryCarveWideAlcove(size, zone, minDist, maxDist, terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied, rng,
                out Vector2Int centerReward, out Vector2Int sideA, out Vector2Int sideB, out Vector2Int guardPos, out _, forceFallback))
            {
                return false;
            }

            int clusterId = nextClusterId++;
            int totalValue = Mathf.RoundToInt(chestGold * 0.6f) + EstimateResourcePileValue(extraRes, extraResQty);

            if (includeArtifact && artifactPool != null && artifactPool.Count > 0)
            {
                ArtifactData chosen = artifactPool[rng.Next(artifactPool.Count)];
                totalValue += chosen.rarity == ArtifactRarity.Relic ? 6800 : (chosen.rarity == ArtifactRarity.Major ? 3600 : 1700);
                blueprint.entities.Add(new BlueprintEntity
                {
                    kind = BlueprintEntityKind.ArtifactPickable,
                    x = centerReward.x,
                    y = centerReward.y,
                    artifactId = chosen.id,
                    label = chosen.name,
                    clusterId = clusterId
                });
                blueprint.entities.Add(new BlueprintEntity
                {
                    kind = BlueprintEntityKind.TreasureChest,
                    x = sideA.x,
                    y = sideA.y,
                    amount = chestGold,
                    secondaryAmount = chestXp,
                    clusterId = clusterId
                });
            }
            else
            {
                blueprint.entities.Add(new BlueprintEntity
                {
                    kind = BlueprintEntityKind.TreasureChest,
                    x = centerReward.x,
                    y = centerReward.y,
                    amount = chestGold,
                    secondaryAmount = chestXp,
                    clusterId = clusterId
                });
                blueprint.entities.Add(new BlueprintEntity
                {
                    kind = BlueprintEntityKind.ResourcePickable,
                    x = sideA.x,
                    y = sideA.y,
                    resourceType = ResourceType.Gold,
                    amount = 500,
                    clusterId = clusterId
                });
                totalValue += 250;
            }

            blueprint.entities.Add(new BlueprintEntity
            {
                kind = BlueprintEntityKind.ResourcePickable,
                x = sideB.x,
                y = sideB.y,
                resourceType = extraRes,
                amount = extraResQty,
                clusterId = clusterId
            });

            totalValue = Mathf.RoundToInt(totalValue * (0.85f + zone.WealthTier * 0.15f));
            PickGuardStack(totalValue, roster, rng, out string guardName, out int guardCount);

            blueprint.entities.Add(new BlueprintEntity
            {
                kind = BlueprintEntityKind.MonsterStack,
                x = guardPos.x,
                y = guardPos.y,
                creatureId = guardName,
                count = guardCount,
                label = includeArtifact ? "Guard_Artifact" : "Guard_Treasure",
                clusterId = clusterId
            });
            return true;
        }

        private static bool TryPlaceDwellingCluster(
            int size,
            ZoneSpec zone,
            Faction preferredFaction,
            int minTier,
            int maxTier,
            int minDist,
            int maxDist,
            WorldTileType[] terrain,
            byte[] zoneIds,
            byte[] flags,
            byte flagProtected,
            byte flagPassWall,
            byte flagOccupied,
            WorldMapBlueprint blueprint,
            IReadOnlyList<CreatureGuardCandidate> roster,
            ref int nextClusterId,
            System.Random rng,
            bool forceFallback = false)
        {
            if (!TryCarveCompactAlcove(size, zone, minDist, maxDist, terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied, rng,
                out Vector2Int rewardPos, out Vector2Int guardPos, forceFallback))
            {
                return false;
            }

            CreatureGuardCandidate dwCreature = PickDwellingCreature(preferredFaction, minTier, maxTier, roster, rng);
            int clusterId = nextClusterId++;
            int weeklyGrowth = Mathf.Clamp(24 - dwCreature.Tier * 3, 2, 20);
            int initialCount = weeklyGrowth;

            blueprint.entities.Add(new BlueprintEntity
            {
                kind = BlueprintEntityKind.AdventureDwelling,
                x = rewardPos.x,
                y = rewardPos.y,
                faction = dwCreature.FactionType,
                creatureId = dwCreature.CreatureName,
                amount = initialCount,
                secondaryAmount = weeklyGrowth,
                tertiaryAmount = dwCreature.GoldCost,
                label = $"{dwCreature.CreatureName} Outpost",
                clusterId = clusterId
            });

            int rewardValue = dwCreature.Tier * 950 + zone.WealthTier * 400;
            PickGuardStack(rewardValue, roster, rng, out string guardName, out int guardCount);

            blueprint.entities.Add(new BlueprintEntity
            {
                kind = BlueprintEntityKind.MonsterStack,
                x = guardPos.x,
                y = guardPos.y,
                creatureId = guardName,
                count = guardCount,
                label = "Guard_Dwelling",
                clusterId = clusterId
            });
            return true;
        }

        private static bool TryPlaceShrineCluster(
            int size,
            ZoneSpec zone,
            int minDist,
            int maxDist,
            WorldTileType[] terrain,
            byte[] zoneIds,
            byte[] flags,
            byte flagProtected,
            byte flagPassWall,
            byte flagOccupied,
            WorldMapBlueprint blueprint,
            IReadOnlyList<CreatureGuardCandidate> roster,
            IReadOnlyList<string> spells,
            ref int nextClusterId,
            System.Random rng,
            bool forceFallback = false)
        {
            if (!TryCarveCompactAlcove(size, zone, minDist, maxDist, terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied, rng,
                out Vector2Int rewardPos, out Vector2Int guardPos, forceFallback))
            {
                return false;
            }

            string spellName = spells[rng.Next(spells.Count)];
            int clusterId = nextClusterId++;

            blueprint.entities.Add(new BlueprintEntity
            {
                kind = BlueprintEntityKind.SpellShrine,
                x = rewardPos.x,
                y = rewardPos.y,
                spellId = spellName,
                label = $"Shrine of {spellName}",
                clusterId = clusterId
            });

            int rewardValue = 1350 + zone.WealthTier * 550;
            PickGuardStack(rewardValue, roster, rng, out string guardName, out int guardCount);

            blueprint.entities.Add(new BlueprintEntity
            {
                kind = BlueprintEntityKind.MonsterStack,
                x = guardPos.x,
                y = guardPos.y,
                creatureId = guardName,
                count = guardCount,
                label = "Guard_Shrine",
                clusterId = clusterId
            });
            return true;
        }

        private static bool TryPlaceResourcePocketCluster(
            int size,
            ZoneSpec zone,
            ResourceType resType,
            int quantity,
            int minDist,
            int maxDist,
            WorldTileType[] terrain,
            byte[] zoneIds,
            byte[] flags,
            byte flagProtected,
            byte flagPassWall,
            byte flagOccupied,
            WorldMapBlueprint blueprint,
            IReadOnlyList<CreatureGuardCandidate> roster,
            ref int nextClusterId,
            System.Random rng,
            bool forceFallback = false)
        {
            if (!TryCarveCompactAlcove(size, zone, minDist, maxDist, terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied, rng,
                out Vector2Int rewardPos, out Vector2Int guardPos, forceFallback))
            {
                return false;
            }

            int clusterId = nextClusterId++;
            blueprint.entities.Add(new BlueprintEntity
            {
                kind = BlueprintEntityKind.ResourcePickable,
                x = rewardPos.x,
                y = rewardPos.y,
                resourceType = resType,
                amount = quantity,
                clusterId = clusterId
            });

            int rewardValue = Mathf.RoundToInt((EstimateResourcePileValue(resType, quantity) + 650) * (0.85f + zone.WealthTier * 0.15f));
            PickGuardStack(rewardValue, roster, rng, out string guardName, out int guardCount);

            blueprint.entities.Add(new BlueprintEntity
            {
                kind = BlueprintEntityKind.MonsterStack,
                x = guardPos.x,
                y = guardPos.y,
                creatureId = guardName,
                count = guardCount,
                label = $"Guard_Pocket_{resType}",
                clusterId = clusterId
            });
            return true;
        }

        private static void FillPreferredCardinalDirs(Vector2Int toAnchor, Vector2Int[] dirs)
        {
            Vector2Int dx = new Vector2Int(toAnchor.x >= 0 ? 1 : -1, 0);
            Vector2Int dy = new Vector2Int(0, toAnchor.y >= 0 ? 1 : -1);
            if (Mathf.Abs(toAnchor.x) >= Mathf.Abs(toAnchor.y))
            {
                dirs[0] = dx;
                dirs[1] = dy;
                dirs[2] = -dy;
                dirs[3] = -dx;
            }
            else
            {
                dirs[0] = dy;
                dirs[1] = dx;
                dirs[2] = -dx;
                dirs[3] = -dy;
            }
        }

        private static bool IsNearZoneTownOrAnchor(ZoneSpec zone, Vector2Int c, int minClearRadius)
        {
            if (Mathf.Max(Mathf.Abs(c.x - zone.Anchor.x), Mathf.Abs(c.y - zone.Anchor.y)) < minClearRadius) return true;
            if (zone.HasTown && Mathf.Max(Mathf.Abs(c.x - zone.TownPos.x), Mathf.Abs(c.y - zone.TownPos.y)) < Mathf.Max(minClearRadius, 4)) return true;
            return false;
        }

        /// <summary>
        /// Stamps a 5x4 U-shaped alcove (3 interior reward tiles + 1 front guard tile framed by Mountain walls)
        /// facing toward the zone hub so the guard strictly controls the only 1-tile entrance.
        /// </summary>
        private static bool TryCarveWideAlcove(
            int size,
            ZoneSpec zone,
            int minDist,
            int maxDist,
            WorldTileType[] terrain,
            byte[] zoneIds,
            byte[] flags,
            byte flagProtected,
            byte flagPassWall,
            byte flagOccupied,
            System.Random rng,
            out Vector2Int centerReward,
            out Vector2Int sideA,
            out Vector2Int sideB,
            out Vector2Int guardPos,
            out Vector2Int approachPos,
            bool forceFallback)
        {
            centerReward = sideA = sideB = guardPos = approachPos = Vector2Int.zero;
            WorldTileType floorType = zone.BiomeFaction == Faction.Necropolis ? WorldTileType.Dirt : WorldTileType.Grass;
            Vector2Int[] dirs = new Vector2Int[4];
            byte strictForbidden = (byte)(flagProtected | flagPassWall | flagOccupied);

            int searchMax = forceFallback ? Mathf.Max(maxDist, 14) : maxDist;
            int attempts = forceFallback ? 260 : 160;

            for (int a = 0; a < attempts; a++)
            {
                float radius = minDist + (float)rng.NextDouble() * Mathf.Max(2, searchMax - minDist);
                float angle = (float)(rng.NextDouble() * Math.PI * 2.0);
                int cx = zone.Anchor.x + Mathf.RoundToInt(Mathf.Cos(angle) * radius);
                int cy = zone.Anchor.y + Mathf.RoundToInt(Mathf.Sin(angle) * radius);

                if (cx < 5 || cy < 5 || cx > size - 6 || cy > size - 6) continue;
                if (zoneIds[cy * size + cx] != zone.Id) continue;

                Vector2Int c = new Vector2Int(cx, cy);
                FillPreferredCardinalDirs(zone.Anchor - c, dirs);
                bool allowMountainCarve = a > attempts / 2;

                for (int d = 0; d < 4; d++)
                {
                    Vector2Int frontDir = dirs[d];
                    Vector2Int sideDir = new Vector2Int(-frontDir.y, frontDir.x);
                    if (CanPlaceWideAlcove(size, zone.Id, c, frontDir, sideDir, terrain, zoneIds, flags, strictForbidden, allowMountainCarve))
                    {
                        StampWideAlcove(size, c, frontDir, sideDir, floorType, terrain, flags, flagProtected, flagOccupied,
                            out centerReward, out sideA, out sideB, out guardPos, out approachPos);
                        return true;
                    }
                }
            }

            if (forceFallback)
            {
                // Pass 2: Deterministic expanding rings (5..14 first, then up to size/2) testing all 4 orientations
                int maxRing = Mathf.Max(14, size / 2);
                for (int pass = 0; pass < 2; pass++)
                {
                    byte forbid = pass == 0 ? strictForbidden : (byte)(flagPassWall | flagOccupied);
                    int rStart = pass == 0 ? Mathf.Min(minDist, 5) : 5;
                    int rEnd = pass == 0 ? maxRing : Mathf.Min(22, maxRing);

                    for (int r = rStart; r <= rEnd; r++)
                    {
                        for (int dx = -r; dx <= r; dx++)
                        {
                            for (int dy = -r; dy <= r; dy++)
                            {
                                if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue;
                                int cx = zone.Anchor.x + dx;
                                int cy = zone.Anchor.y + dy;
                                if (cx < 5 || cy < 5 || cx > size - 6 || cy > size - 6) continue;
                                if (zoneIds[cy * size + cx] != zone.Id) continue;

                                Vector2Int c = new Vector2Int(cx, cy);
                                if (pass == 1 && IsNearZoneTownOrAnchor(zone, c, 4)) continue;

                                FillPreferredCardinalDirs(zone.Anchor - c, dirs);
                                for (int d = 0; d < 4; d++)
                                {
                                    Vector2Int frontDir = dirs[d];
                                    Vector2Int sideDir = new Vector2Int(-frontDir.y, frontDir.x);
                                    if (CanPlaceWideAlcove(size, zone.Id, c, frontDir, sideDir, terrain, zoneIds, flags, forbid, allowMountainCarve: true))
                                    {
                                        StampWideAlcove(size, c, frontDir, sideDir, floorType, terrain, flags, flagProtected, flagOccupied,
                                            out centerReward, out sideA, out sideB, out guardPos, out approachPos);
                                        return true;
                                    }
                                }
                            }
                        }
                    }
                }
            }

            return false;
        }

        private static bool CanPlaceWideAlcove(
            int size,
            byte zoneId,
            Vector2Int c,
            Vector2Int frontDir,
            Vector2Int sideDir,
            WorldTileType[] terrain,
            byte[] zoneIds,
            byte[] flags,
            byte forbiddenFlags,
            bool allowMountainCarve)
        {
            // Footprint: depth in [-1 (back wall), 0 (reward row), +1 (guard row), +2 (open approach)], lat in [-2..+2]
            for (int depth = -1; depth <= 2; depth++)
            {
                for (int lat = -2; lat <= 2; lat++)
                {
                    Vector2Int p = c + frontDir * depth + sideDir * lat;
                    if (p.x <= 2 || p.y <= 2 || p.x >= size - 3 || p.y >= size - 3) return false;
                    int idx = p.y * size + p.x;
                    if (zoneIds[idx] != zoneId) return false;
                    if (depth < 2)
                    {
                        if ((flags[idx] & forbiddenFlags) != 0) return false;
                        if (!allowMountainCarve && depth >= 0 && terrain[idx] == WorldTileType.Mountain) return false;
                    }
                    else
                    {
                        // Approach row: center tile must be free of occupied entities/pass walls
                        if (lat == 0 && (flags[idx] & (8 | 4)) != 0) return false;
                    }
                }
            }
            return true;
        }

        private static void StampWideAlcove(
            int size,
            Vector2Int c,
            Vector2Int frontDir,
            Vector2Int sideDir,
            WorldTileType floorType,
            WorldTileType[] terrain,
            byte[] flags,
            byte flagProtected,
            byte flagOccupied,
            out Vector2Int centerReward,
            out Vector2Int sideA,
            out Vector2Int sideB,
            out Vector2Int guardPos,
            out Vector2Int approachPos)
        {
            // Back wall (depth = -1, lat = -2..+2) -- sealed with FlagPassWall (4) so roads/repair never puncture alcoves
            for (int lat = -2; lat <= 2; lat++)
            {
                Vector2Int w = c - frontDir + sideDir * lat;
                int idx = w.y * size + w.x;
                terrain[idx] = WorldTileType.Mountain;
                flags[idx] |= (byte)(flagProtected | 4);
            }

            // Reward row (depth = 0): M, sideA, centerReward, sideB, M
            Vector2Int wallL0 = c - sideDir * 2;
            Vector2Int wallR0 = c + sideDir * 2;
            terrain[wallL0.y * size + wallL0.x] = WorldTileType.Mountain;
            terrain[wallR0.y * size + wallR0.x] = WorldTileType.Mountain;
            flags[wallL0.y * size + wallL0.x] |= (byte)(flagProtected | 4);
            flags[wallR0.y * size + wallR0.x] |= (byte)(flagProtected | 4);

            sideA = c - sideDir;
            centerReward = c;
            sideB = c + sideDir;
            terrain[sideA.y * size + sideA.x] = floorType;
            terrain[centerReward.y * size + centerReward.x] = floorType;
            terrain[sideB.y * size + sideB.x] = floorType;
            flags[sideA.y * size + sideA.x] |= (byte)(flagProtected | flagOccupied);
            flags[centerReward.y * size + centerReward.x] |= (byte)(flagProtected | flagOccupied);
            flags[sideB.y * size + sideB.x] |= (byte)(flagProtected | flagOccupied);

            // Guard row (depth = +1): M, M, Guard, M, M (strictly 1-tile doorway!)
            guardPos = c + frontDir;
            for (int lat = -2; lat <= 2; lat++)
            {
                Vector2Int p = guardPos + sideDir * lat;
                int idx = p.y * size + p.x;
                if (lat == 0)
                {
                    terrain[idx] = floorType;
                    flags[idx] |= (byte)(flagProtected | flagOccupied);
                }
                else
                {
                    terrain[idx] = WorldTileType.Mountain;
                    flags[idx] |= (byte)(flagProtected | 4);
                }
            }

            // Open approach clearance (depth = +2, lat = -1..+1)
            approachPos = c + frontDir * 2;
            for (int lat = -1; lat <= 1; lat++)
            {
                Vector2Int ap = approachPos + sideDir * lat;
                int idx = ap.y * size + ap.x;
                if (terrain[idx] == WorldTileType.Mountain && (flags[idx] & 4) == 0)
                {
                    terrain[idx] = floorType;
                }
                flags[idx] |= flagProtected;
            }
        }

        /// <summary>
        /// Stamps a 3x4 compact U-shaped alcove (1 interior reward tile + 1 front guard tile framed by Mountain walls).
        /// </summary>
        private static bool TryCarveCompactAlcove(
            int size,
            ZoneSpec zone,
            int minDist,
            int maxDist,
            WorldTileType[] terrain,
            byte[] zoneIds,
            byte[] flags,
            byte flagProtected,
            byte flagPassWall,
            byte flagOccupied,
            System.Random rng,
            out Vector2Int rewardPos,
            out Vector2Int guardPos,
            bool forceFallback = false)
        {
            rewardPos = guardPos = Vector2Int.zero;
            WorldTileType floorType = zone.BiomeFaction == Faction.Necropolis ? WorldTileType.Dirt : WorldTileType.Grass;
            byte strictForbidden = (byte)(flagProtected | flagPassWall | flagOccupied);
            Vector2Int[] dirs = new Vector2Int[4];

            int attempts = forceFallback ? 220 : 150;
            for (int a = 0; a < attempts; a++)
            {
                float radius = minDist + (float)rng.NextDouble() * Mathf.Max(2, maxDist - minDist);
                float angle = (float)(rng.NextDouble() * Math.PI * 2.0);
                int cx = zone.Anchor.x + Mathf.RoundToInt(Mathf.Cos(angle) * radius);
                int cy = zone.Anchor.y + Mathf.RoundToInt(Mathf.Sin(angle) * radius);
                if (cx < 4 || cy < 4 || cx > size - 5 || cy > size - 5) continue;
                if (zoneIds[cy * size + cx] != zone.Id) continue;

                Vector2Int c = new Vector2Int(cx, cy);
                FillPreferredCardinalDirs(zone.Anchor - c, dirs);
                for (int d = 0; d < 4; d++)
                {
                    Vector2Int frontDir = dirs[d];
                    Vector2Int sideDir = new Vector2Int(-frontDir.y, frontDir.x);
                    if (CanPlaceCompactAlcove(size, zone.Id, c, frontDir, sideDir, zoneIds, flags, strictForbidden))
                    {
                        StampCompactAlcove(size, c, frontDir, sideDir, floorType, terrain, flags, flagProtected, flagPassWall, flagOccupied, out rewardPos, out guardPos);
                        return true;
                    }
                }
            }

            if (forceFallback)
            {
                int maxRing = Mathf.Max(14, size / 2);
                for (int pass = 0; pass < 2; pass++)
                {
                    byte forbid = pass == 0 ? strictForbidden : (byte)(flagPassWall | flagOccupied);
                    int rStart = pass == 0 ? Mathf.Min(minDist, 5) : 5;
                    int rEnd = pass == 0 ? maxRing : Mathf.Min(22, maxRing);

                    for (int r = rStart; r <= rEnd; r++)
                    {
                        for (int dx = -r; dx <= r; dx++)
                        {
                            for (int dy = -r; dy <= r; dy++)
                            {
                                if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue;
                                int cx = zone.Anchor.x + dx;
                                int cy = zone.Anchor.y + dy;
                                if (cx < 4 || cy < 4 || cx > size - 5 || cy > size - 5) continue;
                                if (zoneIds[cy * size + cx] != zone.Id) continue;

                                Vector2Int c = new Vector2Int(cx, cy);
                                if (pass == 1 && IsNearZoneTownOrAnchor(zone, c, 4)) continue;

                                FillPreferredCardinalDirs(zone.Anchor - c, dirs);
                                for (int d = 0; d < 4; d++)
                                {
                                    Vector2Int frontDir = dirs[d];
                                    Vector2Int sideDir = new Vector2Int(-frontDir.y, frontDir.x);
                                    if (CanPlaceCompactAlcove(size, zone.Id, c, frontDir, sideDir, zoneIds, flags, forbid))
                                    {
                                        StampCompactAlcove(size, c, frontDir, sideDir, floorType, terrain, flags, flagProtected, flagPassWall, flagOccupied, out rewardPos, out guardPos);
                                        return true;
                                    }
                                }
                            }
                        }
                    }
                }
            }

            return false;
        }

        private static bool CanPlaceCompactAlcove(
            int size,
            byte zoneId,
            Vector2Int c,
            Vector2Int frontDir,
            Vector2Int sideDir,
            byte[] zoneIds,
            byte[] flags,
            byte forbidden)
        {
            for (int depth = -1; depth <= 2; depth++)
            {
                for (int lat = -1; lat <= 1; lat++)
                {
                    Vector2Int p = c + frontDir * depth + sideDir * lat;
                    if (p.x <= 2 || p.y <= 2 || p.x >= size - 3 || p.y >= size - 3) return false;
                    int idx = p.y * size + p.x;
                    if (zoneIds[idx] != zoneId) return false;
                    if (depth < 2 && (flags[idx] & forbidden) != 0) return false;
                    if (depth == 2 && lat == 0 && (flags[idx] & (8 | 4)) != 0) return false;
                }
            }
            return true;
        }

        private static void StampCompactAlcove(
            int size,
            Vector2Int c,
            Vector2Int frontDir,
            Vector2Int sideDir,
            WorldTileType floorType,
            WorldTileType[] terrain,
            byte[] flags,
            byte flagProtected,
            byte flagPassWall,
            byte flagOccupied,
            out Vector2Int rewardPos,
            out Vector2Int guardPos)
        {
            // Stamp 3x3 U-pocket + open approach (sealed with flagPassWall so roads/repair never puncture alcoves)
            for (int lat = -1; lat <= 1; lat++)
            {
                Vector2Int back = c - frontDir + sideDir * lat;
                int bIdx = back.y * size + back.x;
                terrain[bIdx] = WorldTileType.Mountain;
                flags[bIdx] |= (byte)(flagProtected | flagPassWall);
            }

            Vector2Int wL = c - sideDir;
            Vector2Int wR = c + sideDir;
            terrain[wL.y * size + wL.x] = WorldTileType.Mountain;
            terrain[wR.y * size + wR.x] = WorldTileType.Mountain;
            flags[wL.y * size + wL.x] |= (byte)(flagProtected | flagPassWall);
            flags[wR.y * size + wR.x] |= (byte)(flagProtected | flagPassWall);

            rewardPos = c;
            terrain[c.y * size + c.x] = floorType;
            flags[c.y * size + c.x] |= (byte)(flagProtected | flagOccupied);

            guardPos = c + frontDir;
            Vector2Int gL = guardPos - sideDir;
            Vector2Int gR = guardPos + sideDir;
            terrain[gL.y * size + gL.x] = WorldTileType.Mountain;
            terrain[gR.y * size + gR.x] = WorldTileType.Mountain;
            flags[gL.y * size + gL.x] |= (byte)(flagProtected | flagPassWall);
            flags[gR.y * size + gR.x] |= (byte)(flagProtected | flagPassWall);

            terrain[guardPos.y * size + guardPos.x] = floorType;
            flags[guardPos.y * size + guardPos.x] |= (byte)(flagProtected | flagOccupied);

            Vector2Int approach = c + frontDir * 2;
            int apIdx = approach.y * size + approach.x;
            if (terrain[apIdx] == WorldTileType.Mountain && (flags[apIdx] & 4) == 0)
            {
                terrain[apIdx] = floorType;
            }
            flags[apIdx] |= flagProtected;
        }

        /// <summary>
        /// Stamps organic irregular 2x2..5x4 interior forest copses & rocky outcrops using deterministic value noise,
        /// preserving a strict 2-tile clearance halo around roads, Town entrances, and alcove mouths.
        /// Targets ~32-34% total map obstacle coverage (within 28-38%) so open lawns break up into winding clearings.
        /// </summary>
        private static void StampInteriorGroves(
            int size,
            int seed,
            List<ZoneSpec> zones,
            WorldTileType[] terrain,
            byte[] flags,
            byte flagRoad,
            byte flagPassWall,
            byte flagOccupied,
            System.Random rng)
        {
            int total = size * size;
            bool[] keepClear = new bool[total];
            int currentObstacles = 0;

            void MarkBuffer(int cx, int cy, int radius)
            {
                int minY = Mathf.Max(0, cy - radius);
                int maxY = Mathf.Min(size - 1, cy + radius);
                int minX = Mathf.Max(0, cx - radius);
                int maxX = Mathf.Min(size - 1, cx + radius);
                for (int y = minY; y <= maxY; y++)
                {
                    int row = y * size;
                    for (int x = minX; x <= maxX; x++)
                    {
                        keepClear[row + x] = true;
                    }
                }
            }

            // Build 2-tile buffer around roads, entities, and alcove mouths, plus 1-tile buffer around pass/alcove seals
            for (int y = 0; y < size; y++)
            {
                int row = y * size;
                for (int x = 0; x < size; x++)
                {
                    int idx = row + x;
                    if (terrain[idx] == WorldTileType.Mountain)
                    {
                        currentObstacles++;
                    }

                    byte f = flags[idx];
                    if ((f & (flagRoad | flagOccupied)) != 0)
                    {
                        MarkBuffer(x, y, 2);
                    }
                    else if ((f & flagPassWall) != 0)
                    {
                        MarkBuffer(x, y, 1);
                    }
                }
            }

            // Extra 3-tile clear halo around every Town and Zone Hub Anchor
            for (int z = 0; z < zones.Count; z++)
            {
                ZoneSpec zs = zones[z];
                MarkBuffer(zs.Anchor.x, zs.Anchor.y, 3);
                if (zs.HasTown)
                {
                    MarkBuffer(zs.TownPos.x, zs.TownPos.y, 3);
                }
            }

            int targetObstacles = Mathf.RoundToInt(total * 0.33f);
            if (currentObstacles >= targetObstacles) return;

            // Gather deterministic noise-favored copse seed positions strictly inside open interior tiles
            List<int> primarySeeds = new List<int>(total / 8);
            List<int> secondarySeeds = new List<int>(total / 8);
            for (int y = 3; y < size - 3; y++)
            {
                int row = y * size;
                for (int x = 3; x < size - 3; x++)
                {
                    int idx = row + x;
                    if (keepClear[idx] || terrain[idx] == WorldTileType.Mountain) continue;

                    float nCoarse = ValueNoise2D(x * 0.17f, y * 0.17f, seed ^ 0x3B71);
                    float nDetail = ValueNoise2D(x * 0.41f, y * 0.41f, seed ^ 0x91D5);
                    float score = nCoarse * 0.68f + nDetail * 0.32f;
                    if (score > 0.56f) primarySeeds.Add(idx);
                    else if (score > 0.45f) secondarySeeds.Add(idx);
                }
            }

            void Shuffle(List<int> list)
            {
                for (int i = list.Count - 1; i > 0; i--)
                {
                    int j = rng.Next(i + 1);
                    int tmp = list[i];
                    list[i] = list[j];
                    list[j] = tmp;
                }
            }

            Shuffle(primarySeeds);
            Shuffle(secondarySeeds);

            bool[] groveSpaced = new bool[total];
            int minTargetObstacles = Mathf.RoundToInt(total * 0.30f);

            int StampBlobAt(int seedIdx, bool respectSpacing)
            {
                int sy = seedIdx / size;
                int sx = seedIdx - sy * size;
                if (keepClear[seedIdx] || terrain[seedIdx] == WorldTileType.Mountain) return 0;
                if (respectSpacing && groveSpaced[seedIdx]) return 0;

                // Irregular 2x2..5x4 organic grove/outcrop ellipse perturbed by deterministic noise
                int halfW = rng.Next(1, 3); // radius 1..2 -> width 2..5
                int halfH = rng.Next(1, 3); // radius 1..2 -> height 2..4
                float rx = halfW + 0.30f;
                float ry = halfH + 0.20f;
                int placed = 0;

                for (int dy = -halfH; dy <= halfH; dy++)
                {
                    int ny = sy + dy;
                    if (ny <= 2 || ny >= size - 3) continue;
                    int row = ny * size;
                    for (int dx = -halfW; dx <= halfW; dx++)
                    {
                        int nx = sx + dx;
                        if (nx <= 2 || nx >= size - 3) continue;
                        int nIdx = row + nx;
                        if (keepClear[nIdx] || terrain[nIdx] == WorldTileType.Mountain) continue;
                        if (respectSpacing && groveSpaced[nIdx]) continue;

                        float norm = (dx * dx) / (rx * rx) + (dy * dy) / (ry * ry);
                        float jitter = (ValueNoise2D(nx * 0.65f, ny * 0.65f, seed ^ 0x4E29) - 0.5f) * 0.55f;
                        if (norm + jitter <= 1.0f)
                        {
                            terrain[nIdx] = WorldTileType.Mountain;
                            placed++;
                            currentObstacles++;
                            if (currentObstacles >= targetObstacles) break;
                        }
                    }
                    if (currentObstacles >= targetObstacles) break;
                }

                // Mark a 1-tile winding trail halo around the stamped copse so groves form distinct natural clearings
                if (placed > 0)
                {
                    int minY = Mathf.Max(2, sy - halfH - 1);
                    int maxY = Mathf.Min(size - 3, sy + halfH + 1);
                    int minX = Mathf.Max(2, sx - halfW - 1);
                    int maxX = Mathf.Min(size - 3, sx + halfW + 1);
                    for (int y = minY; y <= maxY; y++)
                    {
                        int row = y * size;
                        for (int x = minX; x <= maxX; x++)
                        {
                            groveSpaced[row + x] = true;
                        }
                    }
                }
                return placed;
            }

            // Pass 1: Spaced organic copses with natural 1-2 tile winding paths between groves
            for (int i = 0; i < primarySeeds.Count && currentObstacles < targetObstacles; i++)
            {
                StampBlobAt(primarySeeds[i], respectSpacing: true);
            }
            for (int i = 0; i < secondarySeeds.Count && currentObstacles < targetObstacles; i++)
            {
                StampBlobAt(secondarySeeds[i], respectSpacing: true);
            }

            // Pass 2: If map is still below 30% obstacle coverage (e.g., wide FreeRoam), fill remaining open clearings
            for (int i = 0; i < primarySeeds.Count && currentObstacles < minTargetObstacles; i++)
            {
                StampBlobAt(primarySeeds[i], respectSpacing: false);
            }
            for (int i = 0; i < secondarySeeds.Count && currentObstacles < minTargetObstacles; i++)
            {
                StampBlobAt(secondarySeeds[i], respectSpacing: false);
            }
        }

        private static int ComputeMineClusterValue(ResourceType type, int totalLooseQty, int wealthTier)
        {
            // Keep Homeland (wealthTier == 1) Gems & Gold mines firmly in Tier 2-3 guard band (1800..3199)
            // while Wood/Ore stay Tier 1-2 (<1800) and Expansion/Flank/Central mines scale up to Tier 3-6.
            if (wealthTier <= 1)
            {
                if (type == ResourceType.Gems) return 2350;
                if (type == ResourceType.Gold) return 2900;
            }

            int baseMineValue;
            switch (type)
            {
                case ResourceType.Wood:
                case ResourceType.Ore:
                    baseMineValue = 950;
                    break;
                case ResourceType.Gems:
                    baseMineValue = 2500;
                    break;
                case ResourceType.Gold:
                    baseMineValue = 3900;
                    break;
                default:
                    baseMineValue = 1500;
                    break;
            }
            int pilesValue = EstimateResourcePileValue(type, totalLooseQty);
            return Mathf.RoundToInt((baseMineValue + pilesValue) * (0.85f + wealthTier * 0.15f));
        }

        private static WorldLandmarkType PickStatBoosterLandmark(int indexSeed, System.Random rng)
        {
            int idx = (indexSeed + rng.Next(4)) & 3;
            switch (idx)
            {
                case 0: return WorldLandmarkType.MercenaryCamp;
                case 1: return WorldLandmarkType.MarlettoTower;
                case 2: return WorldLandmarkType.StarAxis;
                default: return WorldLandmarkType.GardenOfRevelation;
            }
        }

        private static bool TryPlaceGuardedLandmarkCluster(
            int size,
            ZoneSpec zone,
            WorldLandmarkType landmarkType,
            int minDist,
            int maxDist,
            WorldTileType[] terrain,
            byte[] zoneIds,
            byte[] flags,
            byte flagProtected,
            byte flagPassWall,
            byte flagOccupied,
            WorldMapBlueprint blueprint,
            IReadOnlyList<CreatureGuardCandidate> roster,
            ref int nextClusterId,
            System.Random rng,
            bool forceFallback)
        {
            if (!TryCarveCompactAlcove(size, zone, minDist, maxDist, terrain, zoneIds, flags, flagProtected, flagPassWall, flagOccupied, rng,
                out Vector2Int rewardPos, out Vector2Int guardPos, forceFallback))
            {
                return false;
            }

            int clusterId = nextClusterId++;
            blueprint.entities.Add(new BlueprintEntity
            {
                kind = BlueprintEntityKind.AdventureLandmark,
                landmarkType = landmarkType,
                x = rewardPos.x,
                y = rewardPos.y,
                label = WorldAdventureLandmark.GetDisplayName(landmarkType),
                clusterId = clusterId
            });

            int baseVal = landmarkType == WorldLandmarkType.LearningStone ? 1500 : 1850;
            int rewardValue = Mathf.RoundToInt((baseVal + zone.WealthTier * 550) * (0.85f + zone.WealthTier * 0.15f));
            PickGuardStack(rewardValue, roster, rng, out string guardName, out int guardCount);

            blueprint.entities.Add(new BlueprintEntity
            {
                kind = BlueprintEntityKind.MonsterStack,
                x = guardPos.x,
                y = guardPos.y,
                creatureId = guardName,
                count = guardCount,
                label = $"Guard_{landmarkType}",
                clusterId = clusterId
            });
            return true;
        }

        private static bool TryPlaceOpenLandmark(
            int size,
            ZoneSpec zone,
            WorldLandmarkType landmarkType,
            int minDist,
            int maxDist,
            WorldTileType[] terrain,
            byte[] zoneIds,
            byte[] flags,
            byte flagProtected,
            byte flagRoad,
            byte flagPassWall,
            byte flagOccupied,
            WorldMapBlueprint blueprint,
            System.Random rng,
            bool preferNearRoad,
            bool forceFallback)
        {
            byte strictForbid = (byte)(flagProtected | flagRoad | flagPassWall | flagOccupied);
            WorldTileType floorType = zone.BiomeFaction == Faction.Necropolis ? WorldTileType.Dirt : WorldTileType.Grass;

            bool IsAdjacentToRoad(int x, int y)
            {
                for (int dx = -2; dx <= 2; dx++)
                {
                    for (int dy = -2; dy <= 2; dy++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx <= 1 || ny <= 1 || nx >= size - 2 || ny >= size - 2) continue;
                        if ((flags[ny * size + nx] & flagRoad) != 0) return true;
                    }
                }
                return false;
            }

            bool HasPassableNeighbor(int x, int y)
            {
                for (int d = 0; d < 4; d++)
                {
                    int nx = x + CardDx[d], ny = y + CardDy[d];
                    if (nx <= 1 || ny <= 1 || nx >= size - 2 || ny >= size - 2) continue;
                    int nIdx = ny * size + nx;
                    if (terrain[nIdx] != WorldTileType.Mountain && (flags[nIdx] & flagOccupied) == 0) return true;
                }
                return false;
            }

            bool IsClearOfEntities(int x, int y)
            {
                for (int dx = -2; dx <= 2; dx++)
                {
                    for (int dy = -2; dy <= 2; dy++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx <= 0 || ny <= 0 || nx >= size - 1 || ny >= size - 1) continue;
                        if ((flags[ny * size + nx] & flagOccupied) != 0) return false;
                    }
                }
                return true;
            }

            bool IsValidOpenTile(int x, int y, byte forbidMask, bool requireNearRoad)
            {
                if (x < 3 || y < 3 || x > size - 4 || y > size - 4) return false;
                int idx = y * size + x;
                if (zoneIds[idx] != zone.Id) return false;
                if ((flags[idx] & forbidMask) != 0) return false;
                if (terrain[idx] == WorldTileType.Mountain) return false;
                if (IsNearZoneTownOrAnchor(zone, new Vector2Int(x, y), 3)) return false;
                if (!IsClearOfEntities(x, y)) return false;
                if (!HasPassableNeighbor(x, y)) return false;
                if (requireNearRoad && !IsAdjacentToRoad(x, y)) return false;
                return true;
            }

            Vector2Int chosen = new Vector2Int(-1, -1);

            for (int a = 0; a < 180; a++)
            {
                float radius = minDist + (float)rng.NextDouble() * Mathf.Max(2, maxDist - minDist);
                float angle = (float)(rng.NextDouble() * Math.PI * 2.0);
                int cx = zone.Anchor.x + Mathf.RoundToInt(Mathf.Cos(angle) * radius);
                int cy = zone.Anchor.y + Mathf.RoundToInt(Mathf.Sin(angle) * radius);
                bool reqRoad = preferNearRoad && a < 100;
                if (IsValidOpenTile(cx, cy, strictForbid, reqRoad))
                {
                    chosen = new Vector2Int(cx, cy);
                    break;
                }
            }

            if (chosen.x < 0 && forceFallback)
            {
                int maxRing = Mathf.Max(maxDist, size / 2);
                for (int pass = 0; pass < 2 && chosen.x < 0; pass++)
                {
                    byte forbid = pass == 0 ? strictForbid : (byte)(flagRoad | flagPassWall | flagOccupied);
                    for (int r = Mathf.Max(3, minDist); r <= maxRing && chosen.x < 0; r++)
                    {
                        for (int dx = -r; dx <= r && chosen.x < 0; dx++)
                        {
                            for (int dy = -r; dy <= r && chosen.x < 0; dy++)
                            {
                                if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue;
                                int cx = zone.Anchor.x + dx;
                                int cy = zone.Anchor.y + dy;
                                if (IsValidOpenTile(cx, cy, forbid, requireNearRoad: false))
                                {
                                    chosen = new Vector2Int(cx, cy);
                                }
                            }
                        }
                    }
                }
            }

            if (chosen.x < 0) return false;

            int cIdx = chosen.y * size + chosen.x;
            if (terrain[cIdx] == WorldTileType.Mountain) terrain[cIdx] = floorType;
            flags[cIdx] |= (byte)(flagProtected | flagOccupied);

            int campGold = 0;
            ResourceType campRes = ResourceType.Wood;
            int campResAmt = 0;
            if (landmarkType == WorldLandmarkType.Campfire)
            {
                campGold = 400 + rng.Next(7) * 50; // 400..700 in steps of 50
                int resRoll = rng.Next(3);
                campRes = resRoll == 0 ? ResourceType.Wood : (resRoll == 1 ? ResourceType.Ore : ResourceType.Gems);
                campResAmt = 2 + rng.Next(3); // 2..4
            }

            blueprint.entities.Add(new BlueprintEntity
            {
                kind = BlueprintEntityKind.AdventureLandmark,
                landmarkType = landmarkType,
                x = chosen.x,
                y = chosen.y,
                amount = campGold,
                resourceType = campRes,
                secondaryAmount = campResAmt,
                label = WorldAdventureLandmark.GetDisplayName(landmarkType),
                clusterId = -1 // Intentionally unguarded open-nook landmark
            });
            return true;
        }

        private static int EstimateResourcePileValue(ResourceType type, int qty)
        {
            switch (type)
            {
                case ResourceType.Gold: return Mathf.RoundToInt(qty * 0.5f);
                case ResourceType.Gems: return qty * 280;
                default: return qty * 70;
            }
        }

        private static int GetPassGuardValue(int maxWealthTier)
        {
            switch (maxWealthTier)
            {
                case 1: return 1400;
                case 2: return 2600;
                case 3: return 4800;
                default: return 8200;
            }
        }

        private static void PickGuardStack(
            int rewardValue,
            IReadOnlyList<CreatureGuardCandidate> roster,
            System.Random rng,
            out string creatureName,
            out int count)
        {
            int minTier, maxTier;
            if (rewardValue < 1800) { minTier = 1; maxTier = 2; }
            else if (rewardValue < 3200) { minTier = 2; maxTier = 3; }
            else if (rewardValue < 5400) { minTier = 3; maxTier = 5; }
            else if (rewardValue < 8200) { minTier = 5; maxTier = 6; }
            else { minTier = 6; maxTier = 7; }

            List<CreatureGuardCandidate> matches = new List<CreatureGuardCandidate>(16);
            for (int i = 0; i < roster.Count; i++)
            {
                if (roster[i].Tier >= minTier && roster[i].Tier <= maxTier)
                {
                    matches.Add(roster[i]);
                }
            }

            CreatureGuardCandidate chosen = matches.Count > 0
                ? matches[rng.Next(matches.Count)]
                : roster[rng.Next(roster.Count)];

            creatureName = chosen.CreatureName;
            int minCount = chosen.Tier >= 6 ? 2 : (chosen.Tier >= 4 ? 5 : 10);
            int maxCount = chosen.Tier >= 6 ? 12 : (chosen.Tier >= 4 ? 26 : 45);
            int rawCount = Mathf.RoundToInt(rewardValue / (float)Mathf.Max(40, chosen.PowerValue));
            count = Mathf.Clamp(rawCount, minCount, maxCount);
        }

        private static CreatureGuardCandidate PickDwellingCreature(
            Faction preferredFaction,
            int minTier,
            int maxTier,
            IReadOnlyList<CreatureGuardCandidate> roster,
            System.Random rng)
        {
            List<CreatureGuardCandidate> exact = new List<CreatureGuardCandidate>(8);
            List<CreatureGuardCandidate> anyTier = new List<CreatureGuardCandidate>(8);

            for (int i = 0; i < roster.Count; i++)
            {
                var c = roster[i];
                if (c.Tier >= minTier && c.Tier <= maxTier)
                {
                    anyTier.Add(c);
                    if (c.FactionType == preferredFaction) exact.Add(c);
                }
            }

            if (exact.Count > 0) return exact[rng.Next(exact.Count)];
            if (anyTier.Count > 0) return anyTier[rng.Next(anyTier.Count)];
            return roster[rng.Next(roster.Count)];
        }

        private static void BucketArtifacts(List<ArtifactData> common, List<ArtifactData> major, List<ArtifactData> relic)
        {
            var all = ArtifactCatalog.GetAllArtifacts();
            if (all == null) return;
            for (int i = 0; i < all.Count; i++)
            {
                var a = all[i];
                if (a == null) continue;
                switch (a.rarity)
                {
                    case ArtifactRarity.Relic: relic.Add(a); break;
                    case ArtifactRarity.Major: major.Add(a); break;
                    default: common.Add(a); break;
                }
            }
        }
        #endregion

        #region Stage 7: 100% BFS Reachability Verification & Repair
        private static void EnsureFullReachability(
            int size,
            Vector2Int origin,
            WorldMapBlueprint blueprint,
            WorldTileType[] terrain,
            byte[] flags,
            byte flagPassWall)
        {
            int total = size * size;
            bool[] visited = new bool[total];
            bool[] townBodyBlocked = new bool[total];
            int[] queue = new int[total];

            for (int i = 0; i < blueprint.entities.Count; i++)
            {
                var e = blueprint.entities[i];
                if (e == null || e.kind != BlueprintEntityKind.Town) continue;
                for (int dy = -1; dy <= 1; dy++)
                {
                    int ty = e.y + dy;
                    if (ty <= 0 || ty >= size - 1) continue;
                    int row = ty * size;
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int tx = e.x + dx;
                        if (tx <= 0 || tx >= size - 1) continue;
                        townBodyBlocked[row + tx] = true;
                    }
                }
            }

            void RunBfs()
            {
                Array.Clear(visited, 0, total);
                int head = 0, tail = 0;
                int startIdx = origin.y * size + origin.x;
                if (terrain[startIdx] == WorldTileType.Mountain || terrain[startIdx] == WorldTileType.Water)
                {
                    terrain[startIdx] = WorldTileType.Road;
                }
                visited[startIdx] = true;
                queue[tail++] = startIdx;

                while (head < tail)
                {
                    int cur = queue[head++];
                    int cy = cur / size;
                    int cx = cur - cy * size;
                    for (int d = 0; d < 4; d++)
                    {
                        int nx = cx + CardDx[d];
                        int ny = cy + CardDy[d];
                        if (nx <= 0 || ny <= 0 || nx >= size - 1 || ny >= size - 1) continue;
                        int nIdx = ny * size + nx;
                        if (visited[nIdx]) continue;
                        if (townBodyBlocked[nIdx]) continue;
                        if (terrain[nIdx] == WorldTileType.Mountain || terrain[nIdx] == WorldTileType.Water) continue;
                        visited[nIdx] = true;
                        queue[tail++] = nIdx;
                    }
                }
            }

            // Collect every target coordinate that must be reachable from P1 Town Entrance
            // Check guards / entrances first so alcove interiors connect cleanly through their guarded doorway, never through walls
            List<Vector2Int> targets = new List<Vector2Int>(blueprint.entities.Count + 2);
            targets.Add(blueprint.Player2Spawn);
            for (int i = 0; i < blueprint.entities.Count; i++)
            {
                var e = blueprint.entities[i];
                if (e == null) continue;
                if (e.kind == BlueprintEntityKind.Town)
                {
                    targets.Add(new Vector2Int(e.x, Mathf.Max(1, e.y - 2)));
                }
                else if (e.kind == BlueprintEntityKind.MonsterStack)
                {
                    targets.Add(new Vector2Int(e.x, e.y));
                }
            }
            for (int i = 0; i < blueprint.entities.Count; i++)
            {
                var e = blueprint.entities[i];
                if (e == null || e.kind == BlueprintEntityKind.Town || e.kind == BlueprintEntityKind.MonsterStack) continue;
                targets.Add(new Vector2Int(e.x, e.y));
            }

            RunBfs();

            int[] repairDist = new int[total];
            int[] repairParent = new int[total];
            for (int t = 0; t < targets.Count; t++)
            {
                Vector2Int target = targets[t];
                if (target.x <= 0 || target.y <= 0 || target.x >= size - 1 || target.y >= size - 1) continue;
                int tIdx = target.y * size + target.x;
                if (visited[tIdx]) continue;

                // Weighted repair search from target to any visited tile: strongly penalizes sealed alcove/border walls
                for (int i = 0; i < total; i++)
                {
                    repairDist[i] = int.MaxValue;
                    repairParent[i] = -1;
                }

                // Simple bucketed Dijkstra (weights 0, 1, 50)
                List<int> bucketCur = new List<int>(64);
                repairDist[tIdx] = 0;
                bucketCur.Add(tIdx);
                int reachedVisited = -1;

                while (bucketCur.Count > 0)
                {
                    int bestPos = 0;
                    int bestCost = repairDist[bucketCur[0]];
                    for (int k = 1; k < bucketCur.Count; k++)
                    {
                        int c = repairDist[bucketCur[k]];
                        if (c < bestCost)
                        {
                            bestCost = c;
                            bestPos = k;
                        }
                    }

                    int cur = bucketCur[bestPos];
                    bucketCur[bestPos] = bucketCur[bucketCur.Count - 1];
                    bucketCur.RemoveAt(bucketCur.Count - 1);

                    if (visited[cur])
                    {
                        reachedVisited = cur;
                        break;
                    }

                    int cy = cur / size;
                    int cx = cur - cy * size;
                    for (int d = 0; d < 4; d++)
                    {
                        int nx = cx + CardDx[d];
                        int ny = cy + CardDy[d];
                        if (nx <= 1 || ny <= 1 || nx >= size - 2 || ny >= size - 2) continue;
                        int nIdx = ny * size + nx;
                        if (townBodyBlocked[nIdx]) continue;
                        int stepW;
                        if (terrain[nIdx] != WorldTileType.Mountain && terrain[nIdx] != WorldTileType.Water) stepW = 1;
                        else if ((flags[nIdx] & flagPassWall) != 0) stepW = 500; // Never break alcove/border seals unless forced
                        else stepW = 4;

                        int nd = bestCost + stepW;
                        if (nd < repairDist[nIdx])
                        {
                            repairDist[nIdx] = nd;
                            repairParent[nIdx] = cur;
                            bucketCur.Add(nIdx);
                        }
                    }
                }

                if (reachedVisited >= 0)
                {
                    int trace = reachedVisited;
                    while (trace != -1)
                    {
                        if (terrain[trace] == WorldTileType.Mountain || terrain[trace] == WorldTileType.Water)
                        {
                            terrain[trace] = (flags[trace] & flagPassWall) != 0 ? WorldTileType.Road : WorldTileType.Grass;
                        }
                        trace = repairParent[trace];
                    }
                }

                RunBfs();
            }
        }
        #endregion

        #region Pure-C# Deterministic Value Noise & UI Helpers
        private static float ValueNoise2D(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x);
            int yi = Mathf.FloorToInt(y);
            float tx = x - xi;
            float ty = y - yi;
            float sx = tx * tx * (3f - 2f * tx);
            float sy = ty * ty * (3f - 2f * ty);

            float v00 = Hash01(xi, yi, seed);
            float v10 = Hash01(xi + 1, yi, seed);
            float v01 = Hash01(xi, yi + 1, seed);
            float v11 = Hash01(xi + 1, yi + 1, seed);

            float a = v00 + (v10 - v00) * sx;
            float b = v01 + (v11 - v01) * sx;
            return a + (b - a) * sy;
        }

        private static float Hash01(int x, int y, int seed)
        {
            int h = unchecked((x * 374761393) ^ (y * 668265263) ^ (seed * 1442695041));
            h = unchecked((h ^ (h >> 13)) * 1274126177);
            h ^= (h >> 16);
            return (h & 0xFFFF) * (1f / 65535f);
        }

        public static string GetSizeTierShortLabel(WorldMapSizeTier tier)
        {
            switch (tier)
            {
                case WorldMapSizeTier.Tiny: return "T (72x72)";
                case WorldMapSizeTier.Small: return "S (96x96)";
                case WorldMapSizeTier.Medium: return "M (136x136)";
                case WorldMapSizeTier.Large: return "L (176x176)";
                case WorldMapSizeTier.ExtraLarge: return "XL (216x216)";
                case WorldMapSizeTier.Huge: return "H (256x256)";
                case WorldMapSizeTier.Impossible: return "I (320x320)";
                default: return "M (136x136)";
            }
        }

        public static string GetTemplateDisplayName(WorldMapTemplateType template)
        {
            return template == WorldMapTemplateType.FreeRoam ? "Free Roam" : "Bordered Lands";
        }

        public static bool IsSizeTierUnlockedV1(WorldMapSizeTier tier)
        {
            return tier == WorldMapSizeTier.Tiny
                || tier == WorldMapSizeTier.Small
                || tier == WorldMapSizeTier.Medium
                || tier == WorldMapSizeTier.Large;
        }
        #endregion
    }
}
