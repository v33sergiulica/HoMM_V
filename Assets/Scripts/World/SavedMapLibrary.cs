using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace HommClone.World
{
    /// <summary>
    /// Lightweight metadata summary for displaying Saved Maps in the Main Menu browser.
    /// </summary>
    [Serializable]
    public class SavedMapSummary
    {
        public string mapId = "";
        public string mapName = "";
        public WorldMapSizeTier sizeTier = WorldMapSizeTier.Tiny;
        public int width = 72;
        public int height = 72;
        public WorldMapTemplateType templateType = WorldMapTemplateType.BorderedLands;
        public int seed = 0;
        public string createdUtc = "";
    }

    /// <summary>
    /// Persistent Saved Maps Library storing clean initial WorldMapBlueprint JSON files
    /// under Application.persistentDataPath/SavedMaps/&lt;mapId&gt;.json using atomic writes.
    /// </summary>
    public static class SavedMapLibrary
    {
        public static string DefaultDirectoryPath => Path.Combine(Application.persistentDataPath, "SavedMaps");

        public static string EnsureDirectory(string directoryOverride = null)
        {
            string dir = string.IsNullOrEmpty(directoryOverride) ? DefaultDirectoryPath : directoryOverride;
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            return dir;
        }

        public static string SanitizeMapId(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "saved_map";
            StringBuilder sb = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-')
                {
                    sb.Append(c);
                }
                else if (c == ' ' || c == '.')
                {
                    sb.Append('_');
                }
            }
            string clean = sb.ToString().Trim('_');
            if (clean.Length > 48) clean = clean.Substring(0, 48);
            return string.IsNullOrEmpty(clean) ? "saved_map" : clean;
        }

        public static string SanitizeDisplayName(string raw, string fallback)
        {
            if (string.IsNullOrWhiteSpace(raw)) return fallback;
            StringBuilder sb = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (c >= 32 && c <= 126)
                {
                    sb.Append(c);
                }
            }
            string clean = sb.ToString().Trim();
            if (clean.Length > 48) clean = clean.Substring(0, 48).Trim();
            return string.IsNullOrEmpty(clean) ? fallback : clean;
        }

        public static bool SaveMap(WorldMapBlueprint blueprint, string customName)
        {
            return SaveMap(blueprint, customName, out _, directoryOverride: null);
        }

        public static bool SaveMap(WorldMapBlueprint blueprint, string customName, out string savedMapId, string directoryOverride = null)
        {
            savedMapId = "";
            if (blueprint == null || blueprint.width <= 0 || blueprint.height <= 0)
            {
                Debug.LogWarning("[SavedMapLibrary] Cannot save null or empty WorldMapBlueprint.");
                return false;
            }

            try
            {
                string dir = EnsureDirectory(directoryOverride);
                string fallbackName = $"{WorldZoneGraphGenerator.GetSizeTierShortLabel(blueprint.sizeTier)} #{blueprint.seed}";
                string cleanName = SanitizeDisplayName(customName, fallbackName);
                string baseId = SanitizeMapId(cleanName);
                string stamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
                string mapId = $"{baseId}_{stamp}";

                // Clone via JSON so we never mutate the live in-memory cached blueprint's ID/name unexpectedly
                string baseJson = WorldMapBlueprint.SerializeToJson(blueprint, prettyPrint: false);
                WorldMapBlueprint copy = WorldMapBlueprint.DeserializeFromJson(baseJson);
                if (copy == null) return false;

                copy.mapId = mapId;
                copy.mapName = cleanName;
                copy.createdUtc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm");

                string finalJson = WorldMapBlueprint.SerializeToJson(copy, prettyPrint: false);
                string finalPath = Path.Combine(dir, $"{mapId}.json");
                string tempPath = finalPath + ".tmp";

                File.WriteAllText(tempPath, finalJson, Encoding.UTF8);
                File.Copy(tempPath, finalPath, overwrite: true);
                File.Delete(tempPath);

                savedMapId = mapId;
                Debug.Log($"[SavedMapLibrary] Saved map '{cleanName}' ({copy.width}x{copy.height}, {copy.templateType}) to {finalPath}");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SavedMapLibrary] Failed to save map '{customName}': {ex.Message}");
                return false;
            }
        }

        public static List<SavedMapSummary> ListSavedMaps(string directoryOverride = null)
        {
            List<SavedMapSummary> list = new List<SavedMapSummary>();
            try
            {
                string dir = EnsureDirectory(directoryOverride);
                string[] files = Directory.GetFiles(dir, "*.json");
                for (int i = 0; i < files.Length; i++)
                {
                    try
                    {
                        string json = File.ReadAllText(files[i], Encoding.UTF8);
                        WorldMapBlueprint bp = WorldMapBlueprint.DeserializeFromJson(json);
                        if (bp == null || bp.width <= 0 || bp.height <= 0) continue;

                        string fileId = Path.GetFileNameWithoutExtension(files[i]);
                        list.Add(new SavedMapSummary
                        {
                            mapId = !string.IsNullOrEmpty(bp.mapId) ? bp.mapId : fileId,
                            mapName = !string.IsNullOrEmpty(bp.mapName) ? bp.mapName : fileId,
                            sizeTier = bp.sizeTier,
                            width = bp.width,
                            height = bp.height,
                            templateType = bp.templateType,
                            seed = bp.seed,
                            createdUtc = bp.createdUtc ?? ""
                        });
                    }
                    catch
                    {
                        // Skip malformed map files gracefully
                    }
                }

                list.Sort((a, b) => string.CompareOrdinal(b.createdUtc, a.createdUtc));
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SavedMapLibrary] Failed to list saved maps: {ex.Message}");
            }
            return list;
        }

        public static WorldMapBlueprint LoadMap(string mapId, string directoryOverride = null)
        {
            if (string.IsNullOrWhiteSpace(mapId)) return null;
            try
            {
                string dir = EnsureDirectory(directoryOverride);
                string cleanId = SanitizeMapId(mapId);
                string filePath = Path.Combine(dir, $"{cleanId}.json");
                if (!File.Exists(filePath))
                {
                    // Fallback to direct filename if saved with different case/punctuation
                    string rawPath = Path.Combine(dir, $"{Path.GetFileNameWithoutExtension(mapId)}.json");
                    if (File.Exists(rawPath)) filePath = rawPath;
                    else return null;
                }

                string json = File.ReadAllText(filePath, Encoding.UTF8);
                return WorldMapBlueprint.DeserializeFromJson(json);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SavedMapLibrary] Failed to load map '{mapId}': {ex.Message}");
                return null;
            }
        }

        public static bool DeleteMap(string mapId, string directoryOverride = null)
        {
            if (string.IsNullOrWhiteSpace(mapId)) return false;
            try
            {
                string dir = EnsureDirectory(directoryOverride);
                string cleanId = SanitizeMapId(mapId);
                string filePath = Path.Combine(dir, $"{cleanId}.json");
                if (!File.Exists(filePath))
                {
                    string rawPath = Path.Combine(dir, $"{Path.GetFileNameWithoutExtension(mapId)}.json");
                    if (File.Exists(rawPath)) filePath = rawPath;
                    else return false;
                }

                File.Delete(filePath);
                Debug.Log($"[SavedMapLibrary] Deleted saved map '{cleanId}'.");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SavedMapLibrary] Failed to delete map '{mapId}': {ex.Message}");
                return false;
            }
        }
    }
}
