using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace HommClone.Tests.EditMode
{
    [TestFixture]
    public class WorldZoneGraphTests
    {
        private const int SizeTiny = 72;
        private const int SizeSmall = 96;
        private const int SizeMedium = 136;
        private const int SizeLarge = 176;

        private const int TemplateBorderedLands = 0;
        private const int TemplateFreeRoam = 1;

        private const int FactionHaven = 0;
        private const int FactionNecropolis = 1;

        private const int TileWater = 2;
        private const int TileMountain = 3;

        private const int KindTown = 0;
        private const int KindMine = 1;
        private const int KindResourcePickable = 2;
        private const int KindTreasureChest = 3;
        private const int KindSpellShrine = 4;
        private const int KindAdventureDwelling = 5;
        private const int KindMonsterStack = 6;
        private const int KindArtifactPickable = 7;
        private const int KindAdventureLandmark = 9;

        private const int LandmarkCampfire = 0;
        private const int LandmarkLearningStone = 5;
        private const int LandmarkStables = 6;

        private const int ResGold = 0;
        private const int ResWood = 1;
        private const int ResOre = 2;
        private const int ResGems = 3;

        private sealed class EntitySnapshot
        {
            public int Kind;
            public int X;
            public int Y;
            public int Owner;
            public int ResourceType;
            public int Amount;
            public string CreatureId;
            public int Count;
            public string SpellId;
            public string ArtifactId;
            public int Faction;
            public string TownName;
            public string Label;
            public int ClusterId;
            public int LandmarkType;
        }

        private sealed class BlueprintSnapshot
        {
            public object RawObject;
            public string MapId;
            public string MapName;
            public int Seed;
            public int Width;
            public int Height;
            public int SizeTier;
            public int TemplateType;
            public int P1SpawnX;
            public int P1SpawnY;
            public int P2SpawnX;
            public int P2SpawnY;
            public string TerrainRle;
            public string ZoneRle;
            public int[] Terrain;
            public byte[] Zones;
            public List<EntitySnapshot> Entities;
        }

        private static class RmgBridge
        {
            private static Assembly _gameAsm;
            private static Type _generatorType;
            private static Type _blueprintType;
            private static Type _savedLibraryType;
            private static Type _sizeTierEnum;
            private static Type _templateEnum;
            private static Type _factionEnum;
            private static MethodInfo _generateBlueprintMethod;
            private static MethodInfo _getTerrainMethod;
            private static MethodInfo _getZonesMethod;
            private static MethodInfo _serializeJsonMethod;
            private static MethodInfo _deserializeJsonMethod;
            private static MethodInfo _saveMapMethod;
            private static MethodInfo _listSavedMapsMethod;
            private static MethodInfo _loadMapMethod;
            private static MethodInfo _deleteMapMethod;

            private static void EnsureLoaded()
            {
                if (_generatorType != null) return;

                Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < loaded.Length; i++)
                {
                    Type candidate = loaded[i].GetType("HommClone.World.WorldZoneGraphGenerator", throwOnError: false);
                    if (candidate != null)
                    {
                        _gameAsm = loaded[i];
                        _generatorType = candidate;
                        break;
                    }
                }

                if (_generatorType == null)
                {
                    _gameAsm = Assembly.Load("Assembly-CSharp");
                    _generatorType = _gameAsm.GetType("HommClone.World.WorldZoneGraphGenerator", throwOnError: true);
                }

                _blueprintType = _gameAsm.GetType("HommClone.World.WorldMapBlueprint", throwOnError: true);
                _savedLibraryType = _gameAsm.GetType("HommClone.World.SavedMapLibrary", throwOnError: true);
                _sizeTierEnum = _gameAsm.GetType("HommClone.World.WorldMapSizeTier", throwOnError: true);
                _templateEnum = _gameAsm.GetType("HommClone.World.WorldMapTemplateType", throwOnError: true);
                _factionEnum = _gameAsm.GetType("HommClone.Creatures.Faction", throwOnError: true);

                _generateBlueprintMethod = _generatorType.GetMethod("GenerateBlueprint", BindingFlags.Public | BindingFlags.Static);
                _getTerrainMethod = _blueprintType.GetMethod("GetTerrain", BindingFlags.Public | BindingFlags.Instance);
                _getZonesMethod = _blueprintType.GetMethod("GetZones", BindingFlags.Public | BindingFlags.Instance);
                _serializeJsonMethod = _blueprintType.GetMethod("SerializeToJson", BindingFlags.Public | BindingFlags.Static);
                _deserializeJsonMethod = _blueprintType.GetMethod("DeserializeFromJson", BindingFlags.Public | BindingFlags.Static);

                MethodInfo[] saveOverloads = _savedLibraryType.GetMethods(BindingFlags.Public | BindingFlags.Static);
                for (int i = 0; i < saveOverloads.Length; i++)
                {
                    MethodInfo m = saveOverloads[i];
                    if (m.Name == "SaveMap" && m.GetParameters().Length == 4)
                    {
                        _saveMapMethod = m;
                        break;
                    }
                }
                _listSavedMapsMethod = _savedLibraryType.GetMethod("ListSavedMaps", BindingFlags.Public | BindingFlags.Static);
                _loadMapMethod = _savedLibraryType.GetMethod("LoadMap", BindingFlags.Public | BindingFlags.Static);
                _deleteMapMethod = _savedLibraryType.GetMethod("DeleteMap", BindingFlags.Public | BindingFlags.Static);

                Assert.IsNotNull(_generateBlueprintMethod, "WorldZoneGraphGenerator.GenerateBlueprint not found.");
                Assert.IsNotNull(_serializeJsonMethod, "WorldMapBlueprint.SerializeToJson not found.");
                Assert.IsNotNull(_deserializeJsonMethod, "WorldMapBlueprint.DeserializeFromJson not found.");
                Assert.IsNotNull(_saveMapMethod, "SavedMapLibrary.SaveMap(4 params) not found.");
                Assert.IsNotNull(_listSavedMapsMethod, "SavedMapLibrary.ListSavedMaps not found.");
                Assert.IsNotNull(_loadMapMethod, "SavedMapLibrary.LoadMap not found.");
                Assert.IsNotNull(_deleteMapMethod, "SavedMapLibrary.DeleteMap not found.");
            }

            public static BlueprintSnapshot Generate(int seed, int sizeTierValue, int templateValue, int p1Faction = FactionHaven, int p2Faction = FactionNecropolis)
            {
                EnsureLoaded();
                object tierObj = Enum.ToObject(_sizeTierEnum, sizeTierValue);
                object tmplObj = Enum.ToObject(_templateEnum, templateValue);
                object p1Obj = Enum.ToObject(_factionEnum, p1Faction);
                object p2Obj = Enum.ToObject(_factionEnum, p2Faction);

                object bpObj = _generateBlueprintMethod.Invoke(null, new object[] { seed, tierObj, tmplObj, p1Obj, p2Obj, null, null });
                Assert.IsNotNull(bpObj, "GenerateBlueprint returned null.");
                return ReadSnapshot(bpObj);
            }

            public static string SerializeJson(object blueprintObj)
            {
                EnsureLoaded();
                return (string)_serializeJsonMethod.Invoke(null, new object[] { blueprintObj, false });
            }

            public static BlueprintSnapshot DeserializeJson(string json)
            {
                EnsureLoaded();
                object bpObj = _deserializeJsonMethod.Invoke(null, new object[] { json });
                return bpObj != null ? ReadSnapshot(bpObj) : null;
            }

            public static bool SaveMap(object blueprintObj, string customName, string dir, out string savedMapId)
            {
                EnsureLoaded();
                object[] invokeArgs = { blueprintObj, customName, null, dir };
                bool ok = (bool)_saveMapMethod.Invoke(null, invokeArgs);
                savedMapId = invokeArgs[2] as string ?? "";
                return ok;
            }

            public static List<string> ListSavedMapIds(string dir)
            {
                EnsureLoaded();
                IList summaries = (IList)_listSavedMapsMethod.Invoke(null, new object[] { dir });
                List<string> ids = new List<string>();
                if (summaries != null)
                {
                    for (int i = 0; i < summaries.Count; i++)
                    {
                        object s = summaries[i];
                        FieldInfo idField = s.GetType().GetField("mapId");
                        ids.Add(idField != null ? (idField.GetValue(s) as string ?? "") : "");
                    }
                }
                return ids;
            }

            public static BlueprintSnapshot LoadMap(string mapId, string dir)
            {
                EnsureLoaded();
                object bpObj = _loadMapMethod.Invoke(null, new object[] { mapId, dir });
                return bpObj != null ? ReadSnapshot(bpObj) : null;
            }

            public static bool DeleteMap(string mapId, string dir)
            {
                EnsureLoaded();
                return (bool)_deleteMapMethod.Invoke(null, new object[] { mapId, dir });
            }

            private static BlueprintSnapshot ReadSnapshot(object bpObj)
            {
                Type t = bpObj.GetType();
                BlueprintSnapshot snap = new BlueprintSnapshot
                {
                    RawObject = bpObj,
                    MapId = (string)t.GetField("mapId").GetValue(bpObj) ?? "",
                    MapName = (string)t.GetField("mapName").GetValue(bpObj) ?? "",
                    Seed = (int)t.GetField("seed").GetValue(bpObj),
                    Width = (int)t.GetField("width").GetValue(bpObj),
                    Height = (int)t.GetField("height").GetValue(bpObj),
                    SizeTier = Convert.ToInt32(t.GetField("sizeTier").GetValue(bpObj)),
                    TemplateType = Convert.ToInt32(t.GetField("templateType").GetValue(bpObj)),
                    P1SpawnX = (int)t.GetField("p1SpawnX").GetValue(bpObj),
                    P1SpawnY = (int)t.GetField("p1SpawnY").GetValue(bpObj),
                    P2SpawnX = (int)t.GetField("p2SpawnX").GetValue(bpObj),
                    P2SpawnY = (int)t.GetField("p2SpawnY").GetValue(bpObj),
                    TerrainRle = (string)t.GetField("terrainRle").GetValue(bpObj) ?? "",
                    ZoneRle = (string)t.GetField("zoneRle").GetValue(bpObj) ?? "",
                    Entities = new List<EntitySnapshot>()
                };

                Array terrainArr = (Array)_getTerrainMethod.Invoke(bpObj, null);
                snap.Terrain = new int[terrainArr.Length];
                for (int i = 0; i < terrainArr.Length; i++)
                {
                    snap.Terrain[i] = Convert.ToInt32(terrainArr.GetValue(i));
                }

                snap.Zones = (byte[])_getZonesMethod.Invoke(bpObj, null);

                IList entities = (IList)t.GetField("entities").GetValue(bpObj);
                if (entities != null)
                {
                    for (int i = 0; i < entities.Count; i++)
                    {
                        object e = entities[i];
                        Type et = e.GetType();
                        snap.Entities.Add(new EntitySnapshot
                        {
                            Kind = Convert.ToInt32(et.GetField("kind").GetValue(e)),
                            X = (int)et.GetField("x").GetValue(e),
                            Y = (int)et.GetField("y").GetValue(e),
                            Owner = (int)et.GetField("ownerPlayerIndex").GetValue(e),
                            ResourceType = Convert.ToInt32(et.GetField("resourceType").GetValue(e)),
                            Amount = (int)et.GetField("amount").GetValue(e),
                            CreatureId = (string)et.GetField("creatureId").GetValue(e) ?? "",
                            Count = (int)et.GetField("count").GetValue(e),
                            SpellId = (string)et.GetField("spellId").GetValue(e) ?? "",
                            ArtifactId = (string)et.GetField("artifactId").GetValue(e) ?? "",
                            Faction = Convert.ToInt32(et.GetField("faction").GetValue(e)),
                            TownName = (string)et.GetField("townName").GetValue(e) ?? "",
                            Label = (string)et.GetField("label").GetValue(e) ?? "",
                            ClusterId = (int)et.GetField("clusterId").GetValue(e),
                            LandmarkType = et.GetField("landmarkType") != null ? Convert.ToInt32(et.GetField("landmarkType").GetValue(e)) : 0
                        });
                    }
                }

                return snap;
            }
        }

        [TestCase(SizeTiny, TemplateBorderedLands, 1001)]
        [TestCase(SizeTiny, TemplateFreeRoam, 1002)]
        [TestCase(SizeSmall, TemplateBorderedLands, 2001)]
        [TestCase(SizeSmall, TemplateFreeRoam, 2002)]
        [TestCase(SizeMedium, TemplateBorderedLands, 3001)]
        [TestCase(SizeMedium, TemplateFreeRoam, 3002)]
        [TestCase(SizeLarge, TemplateBorderedLands, 4001)]
        [TestCase(SizeLarge, TemplateFreeRoam, 4002)]
        public void GenerateBlueprint_IsStrictlyDeterministic(int sizeTier, int template, int seed)
        {
            BlueprintSnapshot a = RmgBridge.Generate(seed, sizeTier, template);
            BlueprintSnapshot b = RmgBridge.Generate(seed, sizeTier, template);

            Assert.AreEqual(sizeTier, a.Width);
            Assert.AreEqual(sizeTier, a.Height);
            Assert.AreEqual(a.Width, b.Width);
            Assert.AreEqual(a.Height, b.Height);
            Assert.AreEqual(a.P1SpawnX, b.P1SpawnX);
            Assert.AreEqual(a.P1SpawnY, b.P1SpawnY);
            Assert.AreEqual(a.P2SpawnX, b.P2SpawnX);
            Assert.AreEqual(a.P2SpawnY, b.P2SpawnY);
            Assert.AreEqual(a.TerrainRle, b.TerrainRle, "Terrain RLE mismatch on identical seed.");
            Assert.AreEqual(a.ZoneRle, b.ZoneRle, "Zone RLE mismatch on identical seed.");
            Assert.AreEqual(a.Terrain.Length, b.Terrain.Length);
            for (int i = 0; i < a.Terrain.Length; i++)
            {
                Assert.AreEqual(a.Terrain[i], b.Terrain[i], "Decoded terrain mismatch at tile index " + i);
            }

            Assert.AreEqual(a.Entities.Count, b.Entities.Count, "Entity count mismatch on identical seed.");
            for (int i = 0; i < a.Entities.Count; i++)
            {
                EntitySnapshot ea = a.Entities[i];
                EntitySnapshot eb = b.Entities[i];
                Assert.AreEqual(ea.Kind, eb.Kind);
                Assert.AreEqual(ea.X, eb.X);
                Assert.AreEqual(ea.Y, eb.Y);
                Assert.AreEqual(ea.Owner, eb.Owner);
                Assert.AreEqual(ea.ResourceType, eb.ResourceType);
                Assert.AreEqual(ea.Amount, eb.Amount);
                Assert.AreEqual(ea.CreatureId, eb.CreatureId);
                Assert.AreEqual(ea.Count, eb.Count);
                Assert.AreEqual(ea.SpellId, eb.SpellId);
                Assert.AreEqual(ea.ArtifactId, eb.ArtifactId);
                Assert.AreEqual(ea.Label, eb.Label);
                Assert.AreEqual(ea.ClusterId, eb.ClusterId);
            }
        }

        [TestCase(SizeTiny, TemplateBorderedLands, 1101)]
        [TestCase(SizeTiny, TemplateFreeRoam, 1102)]
        [TestCase(SizeSmall, TemplateBorderedLands, 2101)]
        [TestCase(SizeSmall, TemplateFreeRoam, 2102)]
        [TestCase(SizeMedium, TemplateBorderedLands, 3101)]
        [TestCase(SizeMedium, TemplateFreeRoam, 3102)]
        [TestCase(SizeLarge, TemplateBorderedLands, 4101)]
        [TestCase(SizeLarge, TemplateFreeRoam, 4102)]
        public void GenerateBlueprint_HasZeroWaterTiles(int sizeTier, int template, int seed)
        {
            BlueprintSnapshot bp = RmgBridge.Generate(seed, sizeTier, template);
            Assert.AreEqual(sizeTier * sizeTier, bp.Terrain.Length);

            int waterCount = 0;
            for (int i = 0; i < bp.Terrain.Length; i++)
            {
                if (bp.Terrain[i] == TileWater) waterCount++;
            }

            Assert.AreEqual(0, waterCount, "Land-only RMG must generate zero Water tiles.");
        }

        [TestCase(SizeTiny, TemplateBorderedLands, 1201)]
        [TestCase(SizeTiny, TemplateFreeRoam, 1202)]
        [TestCase(SizeSmall, TemplateBorderedLands, 2201)]
        [TestCase(SizeSmall, TemplateFreeRoam, 2202)]
        [TestCase(SizeMedium, TemplateBorderedLands, 3201)]
        [TestCase(SizeMedium, TemplateFreeRoam, 3202)]
        [TestCase(SizeLarge, TemplateBorderedLands, 4201)]
        [TestCase(SizeLarge, TemplateFreeRoam, 4202)]
        public void GenerateBlueprint_HasFullBfsReachability(int sizeTier, int template, int seed)
        {
            BlueprintSnapshot bp = RmgBridge.Generate(seed, sizeTier, template);
            int w = bp.Width;
            int h = bp.Height;
            bool[] visited = new bool[w * h];
            bool[] townBodyBlocked = new bool[w * h];
            Queue<int> queue = new Queue<int>(w * h / 2);

            // Reserve all 9 tiles of every 3x3 town body and assert zero terrain obstacles or overlapping entities inside
            for (int i = 0; i < bp.Entities.Count; i++)
            {
                EntitySnapshot e = bp.Entities[i];
                if (e.Kind != KindTown) continue;

                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int tx = e.X + dx;
                        int ty = e.Y + dy;
                        Assert.IsTrue(tx > 1 && ty > 1 && tx < w - 2 && ty < h - 2,
                            "3x3 town footprint out of safe interior bounds at (" + tx + "," + ty + ").");
                        int tIdx = ty * w + tx;
                        townBodyBlocked[tIdx] = true;
                        Assert.AreNotEqual(TileMountain, bp.Terrain[tIdx], "Mountain inside 3x3 town footprint.");
                        Assert.AreNotEqual(TileWater, bp.Terrain[tIdx], "Water inside 3x3 town footprint.");
                    }
                }

                int gateX = e.X;
                int gateY = Math.Max(1, e.Y - 2);
                int gateIdx = gateY * w + gateX;
                Assert.AreNotEqual(TileMountain, bp.Terrain[gateIdx], "Mountain blocking town front gate at (" + gateX + "," + gateY + ").");
                Assert.IsFalse(townBodyBlocked[gateIdx], "Town front gate overlaps 3x3 town body.");
            }

            for (int i = 0; i < bp.Entities.Count; i++)
            {
                EntitySnapshot e = bp.Entities[i];
                if (e.Kind == KindTown) continue;
                Assert.IsFalse(townBodyBlocked[e.Y * w + e.X],
                    "Non-town entity kind=" + e.Kind + " label=" + e.Label + " overlaps 3x3 town body at (" + e.X + "," + e.Y + ").");
            }

            int startIdx = bp.P1SpawnY * w + bp.P1SpawnX;
            Assert.IsTrue(bp.P1SpawnX > 0 && bp.P1SpawnY > 0 && bp.P1SpawnX < w - 1 && bp.P1SpawnY < h - 1, "Invalid P1 spawn.");
            Assert.IsFalse(townBodyBlocked[startIdx], "P1 spawn sits inside 3x3 town body.");
            Assert.AreNotEqual(TileMountain, bp.Terrain[startIdx], "P1 spawn sits on Mountain.");
            Assert.AreNotEqual(TileWater, bp.Terrain[startIdx], "P1 spawn sits on Water.");

            visited[startIdx] = true;
            queue.Enqueue(startIdx);

            int[] dx4 = { 0, 1, 0, -1 };
            int[] dy4 = { 1, 0, -1, 0 };

            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                int cy = cur / w;
                int cx = cur - cy * w;
                for (int d = 0; d < 4; d++)
                {
                    int nx = cx + dx4[d];
                    int ny = cy + dy4[d];
                    if (nx <= 0 || ny <= 0 || nx >= w - 1 || ny >= h - 1) continue;
                    int nIdx = ny * w + nx;
                    if (visited[nIdx]) continue;
                    if (townBodyBlocked[nIdx]) continue;
                    int tile = bp.Terrain[nIdx];
                    if (tile == TileMountain || tile == TileWater) continue;
                    visited[nIdx] = true;
                    queue.Enqueue(nIdx);
                }
            }

            int p2Idx = bp.P2SpawnY * w + bp.P2SpawnX;
            Assert.IsFalse(townBodyBlocked[p2Idx], "P2 spawn sits inside 3x3 town body.");
            Assert.IsTrue(visited[p2Idx], "P2 Town Entrance is NOT reachable from P1 Town Entrance.");

            for (int i = 0; i < bp.Entities.Count; i++)
            {
                EntitySnapshot e = bp.Entities[i];
                int tx = e.X;
                int ty = e.Kind == KindTown ? Math.Max(1, e.Y - 2) : e.Y;
                int idx = ty * w + tx;
                Assert.IsTrue(visited[idx],
                    "Unreachable entity kind=" + e.Kind + " label=" + e.Label + " at (" + tx + "," + ty + ").");
            }
        }

        [TestCase(SizeTiny, TemplateBorderedLands, 1301)]
        [TestCase(SizeTiny, TemplateFreeRoam, 1302)]
        [TestCase(SizeSmall, TemplateBorderedLands, 2301)]
        [TestCase(SizeSmall, TemplateFreeRoam, 2302)]
        [TestCase(SizeMedium, TemplateBorderedLands, 3301)]
        [TestCase(SizeMedium, TemplateFreeRoam, 3302)]
        [TestCase(SizeLarge, TemplateBorderedLands, 4301)]
        [TestCase(SizeLarge, TemplateFreeRoam, 4302)]
        public void GenerateBlueprint_PlacesPlayerTownsInOppositeCornersWithGuaranteedEconomy(int sizeTier, int template, int seed)
        {
            BlueprintSnapshot bp = RmgBridge.Generate(seed, sizeTier, template);

            EntitySnapshot p1Town = null;
            EntitySnapshot p2Town = null;
            List<EntitySnapshot> mines = new List<EntitySnapshot>();

            for (int i = 0; i < bp.Entities.Count; i++)
            {
                EntitySnapshot e = bp.Entities[i];
                if (e.Kind == KindTown)
                {
                    if (e.Owner == 1) p1Town = e;
                    else if (e.Owner == 2) p2Town = e;
                }
                else if (e.Kind == KindMine)
                {
                    mines.Add(e);
                }
            }

            Assert.IsNotNull(p1Town, "Player 1 Town missing.");
            Assert.IsNotNull(p2Town, "Player 2 Town missing.");

            float half = sizeTier * 0.5f;
            bool oppositeX = (p1Town.X < half && p2Town.X > half) || (p1Town.X > half && p2Town.X < half);
            bool oppositeY = (p1Town.Y < half && p2Town.Y > half) || (p1Town.Y > half && p2Town.Y < half);
            Assert.IsTrue(oppositeX && oppositeY,
                "Player towns must sit in opposite corners: P1=(" + p1Town.X + "," + p1Town.Y + "), P2=(" + p2Town.X + "," + p2Town.Y + ").");

            float townDist = Vector2.Distance(new Vector2(p1Town.X, p1Town.Y), new Vector2(p2Town.X, p2Town.Y));
            Assert.GreaterOrEqual(townDist, sizeTier * 0.65f, "Town separation distance is too small.");

            // Verify BOTH P1 Homeland (zoneId == 1) and P2 Homeland (zoneId == 2) independently have ALL 4 mines + symmetric economy & landmarks
            int w = bp.Width;
            byte p1ZoneId = bp.Zones[p1Town.Y * w + p1Town.X];
            byte p2ZoneId = bp.Zones[p2Town.Y * w + p2Town.X];
            Assert.AreEqual(1, p1ZoneId, "P1 Town must reside in Zone 1.");
            Assert.AreEqual(2, p2ZoneId, "P2 Town must reside in Zone 2.");

            float starterMaxDist = Mathf.Max(18f, sizeTier * 0.25f);
            bool p1Wood = false, p1Ore = false, p1Gems = false, p1Gold = false;
            bool p2Wood = false, p2Ore = false, p2Gems = false, p2Gold = false;
            int p1Chests = 0, p2Chests = 0, p1Dwellings = 0, p2Dwellings = 0, p1Shrines = 0, p2Shrines = 0;
            int p1Learn = 0, p2Learn = 0, p1Stables = 0, p2Stables = 0, p1Boosters = 0, p2Boosters = 0, p1Camps = 0, p2Camps = 0;

            for (int i = 0; i < mines.Count; i++)
            {
                EntitySnapshot m = mines[i];
                byte mZone = bp.Zones[m.Y * w + m.X];
                float d1 = Vector2.Distance(new Vector2(m.X, m.Y), new Vector2(bp.P1SpawnX, bp.P1SpawnY));
                float d2 = Vector2.Distance(new Vector2(m.X, m.Y), new Vector2(bp.P2SpawnX, bp.P2SpawnY));

                if (mZone == p1ZoneId)
                {
                    if (m.ResourceType == ResWood && d1 <= starterMaxDist) p1Wood = true;
                    if (m.ResourceType == ResOre && d1 <= starterMaxDist) p1Ore = true;
                    if (m.ResourceType == ResGems) p1Gems = true;
                    if (m.ResourceType == ResGold) p1Gold = true;
                }
                else if (mZone == p2ZoneId)
                {
                    if (m.ResourceType == ResWood && d2 <= starterMaxDist) p2Wood = true;
                    if (m.ResourceType == ResOre && d2 <= starterMaxDist) p2Ore = true;
                    if (m.ResourceType == ResGems) p2Gems = true;
                    if (m.ResourceType == ResGold) p2Gold = true;
                }
            }

            for (int i = 0; i < bp.Entities.Count; i++)
            {
                EntitySnapshot e = bp.Entities[i];
                byte ez = bp.Zones[e.Y * w + e.X];
                if (e.Kind == KindTreasureChest)
                {
                    if (ez == p1ZoneId) p1Chests++;
                    else if (ez == p2ZoneId) p2Chests++;
                }
                else if (e.Kind == KindAdventureDwelling)
                {
                    if (ez == p1ZoneId) p1Dwellings++;
                    else if (ez == p2ZoneId) p2Dwellings++;
                }
                else if (e.Kind == KindSpellShrine)
                {
                    if (ez == p1ZoneId) p1Shrines++;
                    else if (ez == p2ZoneId) p2Shrines++;
                }
                else if (e.Kind == KindAdventureLandmark)
                {
                    if (e.LandmarkType == LandmarkLearningStone) { if (ez == p1ZoneId) p1Learn++; else if (ez == p2ZoneId) p2Learn++; }
                    else if (e.LandmarkType == LandmarkStables) { if (ez == p1ZoneId) p1Stables++; else if (ez == p2ZoneId) p2Stables++; }
                    else if (e.LandmarkType == LandmarkCampfire) { if (ez == p1ZoneId) p1Camps++; else if (ez == p2ZoneId) p2Camps++; }
                    else { if (ez == p1ZoneId) p1Boosters++; else if (ez == p2ZoneId) p2Boosters++; }
                }
            }

            Assert.IsTrue(p1Wood, "Player 1 Homeland missing starter Sawmill within homeland distance.");
            Assert.IsTrue(p1Ore, "Player 1 Homeland missing starter Ore Pit within homeland distance.");
            Assert.IsTrue(p1Gems, "Player 1 Homeland missing Gems Mine.");
            Assert.IsTrue(p1Gold, "Player 1 Homeland missing Gold Mine.");
            Assert.IsTrue(p2Wood, "Player 2 Homeland missing starter Sawmill within homeland distance.");
            Assert.IsTrue(p2Ore, "Player 2 Homeland missing starter Ore Pit within homeland distance.");
            Assert.IsTrue(p2Gems, "Player 2 Homeland missing Gems Mine.");
            Assert.IsTrue(p2Gold, "Player 2 Homeland missing Gold Mine.");
            Assert.GreaterOrEqual(p1Chests, 2, "Player 1 Homeland missing starter treasure alcoves.");
            Assert.AreEqual(p1Chests, p2Chests, "P1 and P2 Homelands must have equal starter treasure chest counts.");
            Assert.GreaterOrEqual(p1Dwellings, 1, "Player 1 Homeland missing Tier 1-2 Dwelling.");
            Assert.AreEqual(p1Dwellings, p2Dwellings, "P1 and P2 Homelands must have equal Dwelling counts.");
            Assert.GreaterOrEqual(p1Shrines, 1, "Player 1 Homeland missing Spell Shrine.");
            Assert.AreEqual(p1Shrines, p2Shrines, "P1 and P2 Homelands must have equal Shrine counts.");
            Assert.GreaterOrEqual(p1Learn, 1, "Player 1 Homeland missing Learning Stone.");
            Assert.AreEqual(p1Learn, p2Learn, "P1 and P2 Homelands must have equal Learning Stone counts.");
            Assert.GreaterOrEqual(p1Stables, 1, "Player 1 Homeland missing Stables.");
            Assert.AreEqual(p1Stables, p2Stables, "P1 and P2 Homelands must have equal Stables counts.");
            Assert.GreaterOrEqual(p1Boosters, 2, "Player 1 Homeland missing Stat Boosters.");
            Assert.AreEqual(p1Boosters, p2Boosters, "P1 and P2 Homelands must have equal Stat Booster counts.");
            Assert.GreaterOrEqual(p1Camps, 2, "Player 1 Homeland missing Campfires.");
            Assert.AreEqual(p1Camps, p2Camps, "P1 and P2 Homelands must have equal Campfire counts.");

            int mountainTiles = 0;
            for (int i = 0; i < bp.Terrain.Length; i++)
            {
                if (bp.Terrain[i] == TileMountain) mountainTiles++;
            }
            float obstacleRatio = mountainTiles / (float)bp.Terrain.Length;
            Assert.GreaterOrEqual(obstacleRatio, 0.25f, "Interior groves + borders obstacle ratio too low: " + obstacleRatio);
            Assert.LessOrEqual(obstacleRatio, 0.45f, "Interior groves + borders obstacle ratio too high: " + obstacleRatio);
        }

        [TestCase(SizeTiny, TemplateBorderedLands, 1401)]
        [TestCase(SizeTiny, TemplateFreeRoam, 1402)]
        [TestCase(SizeSmall, TemplateBorderedLands, 2401)]
        [TestCase(SizeSmall, TemplateFreeRoam, 2402)]
        [TestCase(SizeMedium, TemplateBorderedLands, 3401)]
        [TestCase(SizeMedium, TemplateFreeRoam, 3402)]
        [TestCase(SizeLarge, TemplateBorderedLands, 4401)]
        [TestCase(SizeLarge, TemplateFreeRoam, 4402)]
        public void GenerateBlueprint_HasZeroOrphanMonsters(int sizeTier, int template, int seed)
        {
            BlueprintSnapshot bp = RmgBridge.Generate(seed, sizeTier, template);

            List<EntitySnapshot> monsters = new List<EntitySnapshot>();
            List<EntitySnapshot> rewards = new List<EntitySnapshot>();

            for (int i = 0; i < bp.Entities.Count; i++)
            {
                EntitySnapshot e = bp.Entities[i];
                if (e.Kind == KindMonsterStack)
                {
                    monsters.Add(e);
                }
                else if (e.Kind == KindMine
                    || e.Kind == KindResourcePickable
                    || e.Kind == KindTreasureChest
                    || e.Kind == KindArtifactPickable
                    || e.Kind == KindSpellShrine
                    || e.Kind == KindAdventureDwelling
                    || e.Kind == KindAdventureLandmark)
                {
                    rewards.Add(e);
                }
            }

            Assert.Greater(monsters.Count, 0, "Expected guarded clusters with monster stacks.");

            int passGuardCount = 0;
            for (int i = 0; i < monsters.Count; i++)
            {
                EntitySnapshot m = monsters[i];
                Assert.Greater(m.Count, 0, "Monster stack count must be > 0.");
                Assert.IsFalse(string.IsNullOrEmpty(m.CreatureId), "Monster stack must specify CreatureId.");

                if (m.Label == "PassGuard")
                {
                    passGuardCount++;
                    Assert.AreEqual(TemplateBorderedLands, template, "FreeRoam must not spawn PassGuard road blockers.");
                    continue;
                }

                bool guardsAdjacentReward = false;
                for (int r = 0; r < rewards.Count; r++)
                {
                    EntitySnapshot rw = rewards[r];
                    int chebyshev = Math.Max(Math.Abs(m.X - rw.X), Math.Abs(m.Y - rw.Y));
                    if (chebyshev <= 1)
                    {
                        guardsAdjacentReward = true;
                        break;
                    }
                }

                Assert.IsTrue(guardsAdjacentReward,
                    "Orphan/unguarded monster detected at (" + m.X + "," + m.Y + ") label=" + m.Label + " creature=" + m.CreatureId);
            }

            if (template == TemplateBorderedLands)
            {
                Assert.Greater(passGuardCount, 0, "BorderedLands should spawn chokepoint PassGuard stacks.");
            }
            else
            {
                Assert.AreEqual(0, passGuardCount, "FreeRoam must have zero PassGuard stacks.");
            }
        }

        [TestCase(SizeTiny, TemplateBorderedLands, 1501)]
        [TestCase(SizeTiny, TemplateFreeRoam, 1502)]
        [TestCase(SizeSmall, TemplateBorderedLands, 2501)]
        [TestCase(SizeSmall, TemplateFreeRoam, 2502)]
        [TestCase(SizeMedium, TemplateBorderedLands, 3501)]
        [TestCase(SizeMedium, TemplateFreeRoam, 3502)]
        [TestCase(SizeLarge, TemplateBorderedLands, 4501)]
        [TestCase(SizeLarge, TemplateFreeRoam, 4502)]
        public void GenerateBlueprint_SealsBorderedPassesAndAlcovesAgainstEightWayBypass(int sizeTier, int template, int seed)
        {
            BlueprintSnapshot bp = RmgBridge.Generate(seed, sizeTier, template);
            int w = bp.Width;
            int h = bp.Height;
            bool[] monsterBlocked = new bool[w * h];
            for (int i = 0; i < bp.Entities.Count; i++)
            {
                EntitySnapshot e = bp.Entities[i];
                if (e.Kind == KindMonsterStack)
                {
                    monsterBlocked[e.Y * w + e.X] = true;
                }
                else if (e.Kind == KindTown)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int tx = e.X + dx;
                            int ty = e.Y + dy;
                            if (tx >= 0 && tx < w && ty >= 0 && ty < h)
                            {
                                monsterBlocked[ty * w + tx] = true;
                            }
                        }
                    }
                }
            }

            bool IsOpenWithoutCombat(int x, int y)
            {
                if (x <= 0 || y <= 0 || x >= w - 1 || y >= h - 1) return false;
                int idx = y * w + x;
                int tile = bp.Terrain[idx];
                if (tile == TileMountain || tile == TileWater) return false;
                return !monsterBlocked[idx];
            }

            int[] dx8 = { 0, 1, 0, -1, 1, 1, -1, -1 };
            int[] dy8 = { 1, 0, -1, 0, 1, -1, 1, -1 };
            bool[] visited = new bool[w * h];
            Queue<int> queue = new Queue<int>(w * h / 4);

            int startIdx = bp.P1SpawnY * w + bp.P1SpawnX;
            visited[startIdx] = true;
            queue.Enqueue(startIdx);

            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                int cy = cur / w;
                int cx = cur - cy * w;
                for (int d = 0; d < 8; d++)
                {
                    int nx = cx + dx8[d];
                    int ny = cy + dy8[d];
                    if (!IsOpenWithoutCombat(nx, ny)) continue;
                    if (d >= 4)
                    {
                        if (!IsOpenWithoutCombat(cx + dx8[d], cy) || !IsOpenWithoutCombat(cx, cy + dy8[d])) continue;
                    }
                    int nIdx = ny * w + nx;
                    if (!visited[nIdx])
                    {
                        visited[nIdx] = true;
                        queue.Enqueue(nIdx);
                    }
                }
            }

            bool p2ReachableWithoutCombat = visited[bp.P2SpawnY * w + bp.P2SpawnX];
            if (template == TemplateBorderedLands)
            {
                Assert.IsFalse(p2ReachableWithoutCombat, "BorderedLands pass guards must seal P2 from combat-free bypass.");
            }
            else
            {
                Assert.IsTrue(p2ReachableWithoutCombat, "FreeRoam must allow open traversal between P1 and P2.");
            }

            for (int i = 0; i < bp.Entities.Count; i++)
            {
                EntitySnapshot e = bp.Entities[i];
                if (e.Kind == KindMine
                    || e.Kind == KindResourcePickable
                    || e.Kind == KindTreasureChest
                    || e.Kind == KindArtifactPickable
                    || e.Kind == KindSpellShrine
                    || e.Kind == KindAdventureDwelling
                    || (e.Kind == KindAdventureLandmark && e.ClusterId > 0))
                {
                    Assert.IsFalse(visited[e.Y * w + e.X],
                        "Guarded reward kind=" + e.Kind + " at (" + e.X + "," + e.Y + ") was bypassed without defeating its guard.");
                }
            }
        }

        [Test]
        public void SavedMapLibrary_RoundTripsBlueprintJsonAndMetadata()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "HommClone_SavedMapTests_" + Guid.NewGuid().ToString("N"));
            try
            {
                BlueprintSnapshot original = RmgBridge.Generate(7777, SizeTiny, TemplateBorderedLands);

                // Direct JSON round-trip check
                string json = RmgBridge.SerializeJson(original.RawObject);
                Assert.IsFalse(string.IsNullOrEmpty(json), "WorldMapBlueprint.SerializeToJson returned empty string.");

                BlueprintSnapshot decoded = RmgBridge.DeserializeJson(json);
                Assert.IsNotNull(decoded, "WorldMapBlueprint.DeserializeFromJson returned null.");
                Assert.AreEqual(original.Width, decoded.Width);
                Assert.AreEqual(original.Height, decoded.Height);
                Assert.AreEqual(original.Seed, decoded.Seed);
                Assert.AreEqual(original.TerrainRle, decoded.TerrainRle);
                Assert.AreEqual(original.Entities.Count, decoded.Entities.Count);

                // SavedMapLibrary Save -> List -> Load -> Delete round-trip
                bool saved = RmgBridge.SaveMap(original.RawObject, "Iron Pass Test", tempDir, out string mapId);
                Assert.IsTrue(saved, "SavedMapLibrary.SaveMap failed.");
                Assert.IsFalse(string.IsNullOrEmpty(mapId), "SavedMapLibrary returned empty mapId.");

                List<string> listedIds = RmgBridge.ListSavedMapIds(tempDir);
                Assert.Contains(mapId, listedIds, "Saved mapId not returned by ListSavedMaps.");

                BlueprintSnapshot loaded = RmgBridge.LoadMap(mapId, tempDir);
                Assert.IsNotNull(loaded, "SavedMapLibrary.LoadMap returned null.");
                Assert.AreEqual("Iron Pass Test", loaded.MapName);
                Assert.AreEqual(original.Width, loaded.Width);
                Assert.AreEqual(original.Height, loaded.Height);
                Assert.AreEqual(original.Terrain.Length, loaded.Terrain.Length);
                for (int i = 0; i < original.Terrain.Length; i++)
                {
                    Assert.AreEqual(original.Terrain[i], loaded.Terrain[i], "Terrain mismatch after SavedMapLibrary reload at " + i);
                }
                Assert.AreEqual(original.Entities.Count, loaded.Entities.Count);
                for (int i = 0; i < original.Entities.Count; i++)
                {
                    Assert.AreEqual(original.Entities[i].Kind, loaded.Entities[i].Kind);
                    Assert.AreEqual(original.Entities[i].X, loaded.Entities[i].X);
                    Assert.AreEqual(original.Entities[i].Y, loaded.Entities[i].Y);
                    Assert.AreEqual(original.Entities[i].CreatureId, loaded.Entities[i].CreatureId);
                    Assert.AreEqual(original.Entities[i].Count, loaded.Entities[i].Count);
                }

                bool deleted = RmgBridge.DeleteMap(mapId, tempDir);
                Assert.IsTrue(deleted, "SavedMapLibrary.DeleteMap failed.");
                Assert.IsFalse(RmgBridge.ListSavedMapIds(tempDir).Contains(mapId), "Deleted map still present in ListSavedMaps.");
            }
            finally
            {
                if (Directory.Exists(tempDir))
                {
                    Directory.Delete(tempDir, recursive: true);
                }
            }
        }
    }
}
