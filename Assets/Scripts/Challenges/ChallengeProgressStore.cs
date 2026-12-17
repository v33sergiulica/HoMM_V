using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace HommClone.Challenges
{
    [Serializable]
    public class ChallengeProgressEntry
    {
        public string id = "";
        public bool completed = false;
        public int bestCurrencySpent = 0;
    }

    [Serializable]
    public class ChallengeProgressFile
    {
        public List<ChallengeProgressEntry> entries = new List<ChallengeProgressEntry>();
    }

    /// <summary>
    /// Persists Challenge completion and lowest currency spent per challenge id as JSON
    /// inside Application.persistentDataPath (matching SaveSystem.cs conventions).
    /// </summary>
    public static class ChallengeProgressStore
    {
        private const string ProgressFileName = "challenge_progress.json";

        private static ChallengeProgressFile _cachedData;
        private static string _cachedPath;

        public static string DefaultFilePath => Path.Combine(Application.persistentDataPath, ProgressFileName);

        public static void ClearCache()
        {
            _cachedData = null;
            _cachedPath = null;
        }

        public static ChallengeProgressFile LoadAll(string overrideFilePath = null, bool forceReload = false)
        {
            string path = string.IsNullOrEmpty(overrideFilePath) ? DefaultFilePath : overrideFilePath;
            if (!forceReload && _cachedData != null && string.Equals(_cachedPath, path, StringComparison.Ordinal))
            {
                return _cachedData;
            }

            _cachedPath = path;
            _cachedData = new ChallengeProgressFile();

            try
            {
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    if (!string.IsNullOrWhiteSpace(json))
                    {
                        ChallengeProgressFile parsed = JsonUtility.FromJson<ChallengeProgressFile>(json);
                        if (parsed != null && parsed.entries != null)
                        {
                            _cachedData = parsed;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ChallengeProgressStore] Failed to read progress file '{path}': {ex.Message}");
                _cachedData = new ChallengeProgressFile();
            }

            if (_cachedData.entries == null)
            {
                _cachedData.entries = new List<ChallengeProgressEntry>();
            }
            return _cachedData;
        }

        public static ChallengeProgressEntry GetProgress(string challengeId, string overrideFilePath = null)
        {
            if (string.IsNullOrWhiteSpace(challengeId)) return null;
            ChallengeProgressFile file = LoadAll(overrideFilePath);
            for (int i = 0; i < file.entries.Count; i++)
            {
                ChallengeProgressEntry entry = file.entries[i];
                if (entry != null && string.Equals(entry.id, challengeId, StringComparison.OrdinalIgnoreCase))
                {
                    return entry;
                }
            }
            return null;
        }

        public static bool RecordVictory(
            string challengeId,
            int currencySpent,
            out bool isNewBest,
            out int bestCurrencySpent,
            string overrideFilePath = null)
        {
            isNewBest = false;
            bestCurrencySpent = Mathf.Max(0, currencySpent);
            if (string.IsNullOrWhiteSpace(challengeId)) return false;

            int clampedSpent = Mathf.Max(0, currencySpent);
            ChallengeProgressFile file = LoadAll(overrideFilePath);

            ChallengeProgressEntry entry = null;
            for (int i = 0; i < file.entries.Count; i++)
            {
                ChallengeProgressEntry candidate = file.entries[i];
                if (candidate != null && string.Equals(candidate.id, challengeId, StringComparison.OrdinalIgnoreCase))
                {
                    entry = candidate;
                    break;
                }
            }

            if (entry == null)
            {
                entry = new ChallengeProgressEntry
                {
                    id = challengeId,
                    completed = true,
                    bestCurrencySpent = clampedSpent
                };
                file.entries.Add(entry);
                isNewBest = true;
            }
            else if (!entry.completed)
            {
                entry.completed = true;
                entry.bestCurrencySpent = clampedSpent;
                isNewBest = true;
            }
            else
            {
                int updatedBest = Mathf.Min(entry.bestCurrencySpent, clampedSpent);
                isNewBest = clampedSpent < entry.bestCurrencySpent;
                entry.bestCurrencySpent = updatedBest;
            }

            bestCurrencySpent = entry.bestCurrencySpent;
            return SaveInternal(file, string.IsNullOrEmpty(overrideFilePath) ? DefaultFilePath : overrideFilePath);
        }

        private static bool SaveInternal(ChallengeProgressFile file, string path)
        {
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string json = JsonUtility.ToJson(file, true);
                File.WriteAllText(path, json);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ChallengeProgressStore] Failed to save challenge progress to '{path}': {ex.Message}");
                return false;
            }
        }
    }
}
