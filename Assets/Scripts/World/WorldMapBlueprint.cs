using System;
using System.Collections.Generic;
using UnityEngine;
using HommClone.Creatures;

namespace HommClone.World
{
    public enum WorldMapSizeTier
    {
        Tiny = 72,
        Small = 96,
        Medium = 136,
        Large = 176,
        ExtraLarge = 216,
        Huge = 256,
        Impossible = 320
    }

    public enum WorldMapTemplateType
    {
        BorderedLands = 0,
        FreeRoam = 1
    }

    public enum BlueprintEntityKind
    {
        Town = 0,
        Mine = 1,
        ResourcePickable = 2,
        TreasureChest = 3,
        SpellShrine = 4,
        AdventureDwelling = 5,
        MonsterStack = 6,
        ArtifactPickable = 7,
        HeroSpawn = 8,
        AdventureLandmark = 9
    }

    /// <summary>
    /// Serializable world entity spawn descriptor inside a WorldMapBlueprint.
    /// Supports both Battle-return reconstruction and Phase 7B Saved Maps Library.
    /// </summary>
    [Serializable]
    public class BlueprintEntity
    {
        public BlueprintEntityKind kind;
        public int x;
        public int y;
        public int ownerPlayerIndex;
        public ResourceType resourceType;
        public int amount;
        public int secondaryAmount;
        public int tertiaryAmount;
        public string creatureId = "";
        public int count;
        public string spellId = "";
        public string artifactId = "";
        public Faction faction = Faction.Haven;
        public string townId = "";
        public string townName = "";
        public string label = "";
        public int clusterId = -1;
        public WorldLandmarkType landmarkType = WorldLandmarkType.Campfire;

        public Vector2Int GridPosition => new Vector2Int(x, y);
    }

    /// <summary>
    /// Pure-C# serializable blueprint of a generated adventure map.
    /// Caches terrain, zone ownership, and entity spawn metadata across scene transitions
    /// (Battle returns) and serializes compactly to JSON for Saved Maps.
    /// </summary>
    [Serializable]
    public class WorldMapBlueprint
    {
        public string mapId = "";
        public string mapName = "";
        public string createdUtc = "";
        public int seed;
        public int width;
        public int height;
        public WorldMapSizeTier sizeTier = WorldMapSizeTier.Medium;
        public WorldMapTemplateType templateType = WorldMapTemplateType.BorderedLands;
        public Faction player1Faction = Faction.Haven;
        public Faction player2Faction = Faction.Necropolis;

        public int p1SpawnX = -1;
        public int p1SpawnY = -1;
        public int p2SpawnX = -1;
        public int p2SpawnY = -1;

        public string terrainRle = "";
        public string zoneRle = "";
        public List<BlueprintEntity> entities = new List<BlueprintEntity>();

        [NonSerialized] private WorldTileType[] _cachedTerrain;
        [NonSerialized] private byte[] _cachedZones;

        private const string FogRlePrefix = "RLE1:";
        private const string FogBitPrefix = "BIT1:";

        public Vector2Int Player1Spawn => new Vector2Int(p1SpawnX, p1SpawnY);
        public Vector2Int Player2Spawn => new Vector2Int(p2SpawnX, p2SpawnY);

        public bool Matches(int targetSeed, int targetWidth, int targetHeight, WorldMapTemplateType targetTemplate, Faction p1Fac, Faction p2Fac)
        {
            return seed == targetSeed
                && width == targetWidth
                && height == targetHeight
                && templateType == targetTemplate
                && player1Faction == p1Fac
                && player2Faction == p2Fac
                && !string.IsNullOrEmpty(terrainRle);
        }

        public void SetTerrain(WorldTileType[] terrain)
        {
            if (terrain == null || terrain.Length == 0)
            {
                _cachedTerrain = null;
                terrainRle = "";
                return;
            }

            int len = terrain.Length;
            _cachedTerrain = new WorldTileType[len];
            byte[] raw = new byte[len];
            for (int i = 0; i < len; i++)
            {
                _cachedTerrain[i] = terrain[i];
                raw[i] = (byte)terrain[i];
            }
            terrainRle = EncodeBytesRleBase64(raw);
        }

        public WorldTileType[] GetTerrain()
        {
            int expected = width * height;
            if (expected <= 0) return Array.Empty<WorldTileType>();

            if (_cachedTerrain != null && _cachedTerrain.Length == expected)
            {
                return _cachedTerrain;
            }

            byte[] raw = DecodeBytesRleBase64(terrainRle, expected);
            WorldTileType[] result = new WorldTileType[expected];
            for (int i = 0; i < expected; i++)
            {
                result[i] = (WorldTileType)raw[i];
            }
            _cachedTerrain = result;
            return _cachedTerrain;
        }

        public void SetZones(byte[] zones)
        {
            if (zones == null || zones.Length == 0)
            {
                _cachedZones = null;
                zoneRle = "";
                return;
            }

            int len = zones.Length;
            _cachedZones = new byte[len];
            Buffer.BlockCopy(zones, 0, _cachedZones, 0, len);
            zoneRle = EncodeBytesRleBase64(_cachedZones);
        }

        public byte[] GetZones()
        {
            int expected = width * height;
            if (expected <= 0) return Array.Empty<byte>();

            if (_cachedZones != null && _cachedZones.Length == expected)
            {
                return _cachedZones;
            }

            if (string.IsNullOrEmpty(zoneRle))
            {
                _cachedZones = new byte[expected];
                return _cachedZones;
            }

            _cachedZones = DecodeBytesRleBase64(zoneRle, expected);
            return _cachedZones;
        }

        /// <summary>
        /// Run-length encodes a byte array into [count (1..255), value] pairs and Base64-encodes it.
        /// </summary>
        public static string EncodeBytesRleBase64(byte[] data)
        {
            if (data == null || data.Length == 0) return "";

            List<byte> rle = new List<byte>(Mathf.Min(data.Length * 2, 1024));
            int i = 0;
            int len = data.Length;
            while (i < len)
            {
                byte value = data[i];
                int run = 1;
                while (i + run < len && data[i + run] == value && run < 255)
                {
                    run++;
                }
                rle.Add((byte)run);
                rle.Add(value);
                i += run;
            }

            return Convert.ToBase64String(rle.ToArray());
        }

        /// <summary>
        /// Decodes an RLE+Base64 payload created by EncodeBytesRleBase64 into an array of expectedLength.
        /// Safely clamps bounds on malformed or truncated data.
        /// </summary>
        public static byte[] DecodeBytesRleBase64(string encoded, int expectedLength)
        {
            if (expectedLength <= 0) return Array.Empty<byte>();
            byte[] output = new byte[expectedLength];
            if (string.IsNullOrEmpty(encoded)) return output;

            byte[] rle;
            try
            {
                rle = Convert.FromBase64String(encoded);
            }
            catch
            {
                return output;
            }

            int outIdx = 0;
            int rleLen = rle.Length;
            for (int i = 0; i + 1 < rleLen && outIdx < expectedLength; i += 2)
            {
                int run = rle[i];
                byte val = rle[i + 1];
                if (run <= 0) continue;

                int count = outIdx + run <= expectedLength ? run : (expectedLength - outIdx);
                for (int k = 0; k < count; k++)
                {
                    output[outIdx++] = val;
                }
            }

            return output;
        }

        /// <summary>
        /// Encodes a row-major explored fog bool[] into the smaller of RLE+Base64 ("RLE1:")
        /// or bit-packed Base64 ("BIT1:").
        /// </summary>
        public static string EncodeFogExplored(bool[] flatRowMajor, int gridWidth, int gridHeight)
        {
            int total = gridWidth * gridHeight;
            if (flatRowMajor == null || total <= 0 || flatRowMajor.Length < total) return "";

            // Try byte-RLE first (usually 200-1200 bytes for realistic exploration shapes)
            List<byte> rle = new List<byte>(256);
            int bitByteCount = (total + 7) >> 3;
            int i = 0;
            while (i < total)
            {
                bool val = flatRowMajor[i];
                int run = 1;
                while (i + run < total && flatRowMajor[i + run] == val && run < 255)
                {
                    run++;
                }
                rle.Add((byte)run);
                rle.Add(val ? (byte)1 : (byte)0);
                i += run;
                if (rle.Count >= bitByteCount)
                {
                    break;
                }
            }

            if (i >= total && rle.Count < bitByteCount)
            {
                return FogRlePrefix + Convert.ToBase64String(rle.ToArray());
            }

            // Fallback to dense 1-bit-per-tile packing (strict upper bound: 3.9 KB at 176x176)
            byte[] bits = new byte[bitByteCount];
            for (int idx = 0; idx < total; idx++)
            {
                if (flatRowMajor[idx])
                {
                    bits[idx >> 3] |= (byte)(1 << (idx & 7));
                }
            }
            return FogBitPrefix + Convert.ToBase64String(bits);
        }

        /// <summary>
        /// Decodes compact fog ("RLE1:" or "BIT1:") or legacy column-major '0'/'1' strings
        /// into both a 2D [x, y] bool array and a flat row-major [y * width + x] bool array.
        /// </summary>
        public static bool DecodeFogExplored(string encoded, bool[,] grid2D, bool[] flatRowMajor, int gridWidth, int gridHeight)
        {
            int total = gridWidth * gridHeight;
            if (string.IsNullOrEmpty(encoded) || total <= 0) return false;

            if (encoded.StartsWith(FogRlePrefix, StringComparison.Ordinal))
            {
                string payload = encoded.Substring(FogRlePrefix.Length);
                byte[] decoded = DecodeBytesRleBase64(payload, total);
                for (int y = 0; y < gridHeight; y++)
                {
                    int rowOffset = y * gridWidth;
                    for (int x = 0; x < gridWidth; x++)
                    {
                        bool exp = decoded[rowOffset + x] != 0;
                        if (grid2D != null) grid2D[x, y] = exp;
                        if (flatRowMajor != null) flatRowMajor[rowOffset + x] = exp;
                    }
                }
                return true;
            }

            if (encoded.StartsWith(FogBitPrefix, StringComparison.Ordinal))
            {
                string payload = encoded.Substring(FogBitPrefix.Length);
                byte[] bits;
                try
                {
                    bits = Convert.FromBase64String(payload);
                }
                catch
                {
                    return false;
                }

                for (int y = 0; y < gridHeight; y++)
                {
                    int rowOffset = y * gridWidth;
                    for (int x = 0; x < gridWidth; x++)
                    {
                        int idx = rowOffset + x;
                        int byteIdx = idx >> 3;
                        bool exp = byteIdx < bits.Length && ((bits[byteIdx] & (1 << (idx & 7))) != 0);
                        if (grid2D != null) grid2D[x, y] = exp;
                        if (flatRowMajor != null) flatRowMajor[idx] = exp;
                    }
                }
                return true;
            }

            // Backward-compatible legacy column-major '0'/'1' format
            if (encoded.Length != total) return false;

            int sIdx = 0;
            for (int x = 0; x < gridWidth; x++)
            {
                for (int y = 0; y < gridHeight; y++)
                {
                    bool exp = encoded[sIdx++] == '1';
                    if (grid2D != null) grid2D[x, y] = exp;
                    if (flatRowMajor != null) flatRowMajor[y * gridWidth + x] = exp;
                }
            }
            return true;
        }

        public static string SerializeToJson(WorldMapBlueprint blueprint, bool prettyPrint = false)
        {
            if (blueprint == null) return "";
            return JsonUtility.ToJson(blueprint, prettyPrint);
        }

        public static WorldMapBlueprint DeserializeFromJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                return JsonUtility.FromJson<WorldMapBlueprint>(json);
            }
            catch
            {
                return null;
            }
        }
    }
}
