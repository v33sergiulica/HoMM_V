using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using HommClone.Creatures;

namespace HommClone.EditorTools
{
    /// <summary>
    /// Batch JSON-to-ScriptableObject importer for CreatureData assets.
    /// Supports non-destructive upsert, pre-import validation, upgrade hierarchy linking,
    /// and automatic stub CreatureAbility asset creation.
    /// </summary>
    public class CreatureBatchImporter : EditorWindow
    {
        private const string CreaturesRootFolder = "Assets/Resources/Creatures";
        private const string AbilitiesFolder = "Assets/Resources/Abilities";

        private static readonly Dictionary<string, string> StandardSecondaryResources =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "Wood", "Wood" },
                { "Ore", "Ore" },
                { "Mercury", "Mercury" },
                { "Sulfur", "Sulfur" },
                { "Crystal", "Crystal" },
                { "Gems", "Gems" }
            };

        private static readonly Dictionary<string, string> AbilityAliases =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "Flyer", "FlyingAbility" },
                { "Flying", "FlyingAbility" },
                { "Large", "LargeCreatureAbility" },
                { "Large Creature", "LargeCreatureAbility" },
                { "No Range Penalty", "NoRangePenaltyAbility" },
                { "No Distance Penalty", "NoRangePenaltyAbility" },
                { "Caster", "CasterAbility" },
                { "Spellcaster", "CasterAbility" }
            };

        [Serializable]
        private class CreatureBatchJson
        {
            public string faction;
            public CreatureImportEntry[] creatures;
            public AbilityDescriptionEntry[] abilityDescriptions;
        }

        [Serializable]
        private class CreatureImportEntry
        {
            public string name;
            public string faction;
            public int tier;
            public int upgradeRank;
            public string baseCreatureName;
            public int attack;
            public int defense;
            public int minDamage;
            public int maxDamage;
            public int hitPoints;
            public int speed;
            public int initiative;
            public int shots;
            public int mana;
            public int weeklyGrowth;
            public int goldCost;
            public string secondaryResourceType;
            public int secondaryResourceCost;
            public int power;
            public int exp;
            public string[] abilities;
        }

        [Serializable]
        private class AbilityDescriptionEntry
        {
            public string name;
            public string description;
        }

        private TextAsset jsonTextAsset;
        private string jsonFilePath = "";
        private string statusReport = "";
        private MessageType statusMessageType = MessageType.Info;
        private Vector2 reportScrollPos;

        [MenuItem("Tools/HoMM/Creature Batch Importer")]
        public static void ShowWindow()
        {
            CreatureBatchImporter window = GetWindow<CreatureBatchImporter>("Creature Batch Importer");
            window.minSize = new Vector2(540f, 440f);
            window.Show();
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("HoMM V Creature Batch Importer", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Imports per-faction creature JSON into Assets/Resources/Creatures/<Faction>/Tier_<N>/ " +
                "using non-destructive upsert (preserves .meta GUIDs, prefab, and icon references) " +
                "and auto-creates missing stub abilities in Assets/Resources/Abilities/.",
                MessageType.Info);

            EditorGUILayout.Space(6f);

            EditorGUILayout.LabelField("JSON Source", EditorStyles.boldLabel);
            jsonTextAsset = (TextAsset)EditorGUILayout.ObjectField("JSON TextAsset", jsonTextAsset, typeof(TextAsset), false);

            EditorGUILayout.BeginHorizontal();
            jsonFilePath = EditorGUILayout.TextField("Or Disk File Path", jsonFilePath);
            if (GUILayout.Button("Browse...", GUILayout.Width(80f)))
            {
                string picked = EditorUtility.OpenFilePanel("Select Faction Creature JSON", Application.dataPath, "json");
                if (!string.IsNullOrEmpty(picked))
                {
                    jsonFilePath = picked;
                    jsonTextAsset = null;
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(10f);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Validate JSON (Dry Run)", GUILayout.Height(30f)))
            {
                RunValidationOnly();
            }
            if (GUILayout.Button("Import / Upsert Creatures", GUILayout.Height(30f)))
            {
                RunImport();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(10f);

            if (!string.IsNullOrEmpty(statusReport))
            {
                EditorGUILayout.LabelField("Report", EditorStyles.boldLabel);
                reportScrollPos = EditorGUILayout.BeginScrollView(reportScrollPos, GUILayout.ExpandHeight(true));
                EditorGUILayout.HelpBox(statusReport, statusMessageType);
                EditorGUILayout.EndScrollView();
            }
        }

        private bool TryLoadBatchJson(out CreatureBatchJson batch, out string error)
        {
            batch = null;
            error = "";

            string rawJson = null;
            if (jsonTextAsset != null)
            {
                rawJson = jsonTextAsset.text;
            }
            else if (!string.IsNullOrEmpty(jsonFilePath))
            {
                if (!File.Exists(jsonFilePath))
                {
                    error = "File not found: " + jsonFilePath;
                    return false;
                }
                rawJson = File.ReadAllText(jsonFilePath, Encoding.UTF8);
            }
            else
            {
                error = "Assign a JSON TextAsset or select a JSON file path first.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(rawJson))
            {
                error = "Selected JSON source is empty.";
                return false;
            }

            try
            {
                batch = JsonUtility.FromJson<CreatureBatchJson>(rawJson);
            }
            catch (Exception ex)
            {
                error = "Failed to parse JSON: " + ex.Message;
                return false;
            }

            if (batch == null)
            {
                error = "JsonUtility returned null. Verify top-level JSON object structure.";
                return false;
            }

            return true;
        }

        private void RunValidationOnly()
        {
            if (!TryLoadBatchJson(out CreatureBatchJson batch, out string loadError))
            {
                SetReport(loadError, MessageType.Error);
                return;
            }

            ValidateBatch(batch, out List<string> errors, out List<string> warnings);
            BuildValidationReport(batch, errors, warnings, isDryRun: true);
        }

        private void RunImport()
        {
            if (!TryLoadBatchJson(out CreatureBatchJson batch, out string loadError))
            {
                SetReport(loadError, MessageType.Error);
                return;
            }

            ValidateBatch(batch, out List<string> errors, out List<string> warnings);
            if (errors.Count > 0)
            {
                BuildValidationReport(batch, errors, warnings, isDryRun: false);
                Debug.LogError("[CreatureBatchImporter] Import aborted due to " + errors.Count + " validation error(s).");
                return;
            }

            EnsureFolderPath(CreaturesRootFolder);
            EnsureFolderPath(AbilitiesFolder);

            Dictionary<string, string> abilityDescMap = BuildAbilityDescriptionMap(batch.abilityDescriptions);
            Dictionary<string, CreatureAbility> abilityLookup = BuildExistingAbilityLookup();

            int createdCreatures = 0;
            int updatedCreatures = 0;
            int createdAbilities = 0;

            Dictionary<Faction, Dictionary<string, CreatureData>> existingByFaction =
                new Dictionary<Faction, Dictionary<string, CreatureData>>();
            Dictionary<string, CreatureData> importedByName =
                new Dictionary<string, CreatureData>(StringComparer.OrdinalIgnoreCase);
            List<(CreatureImportEntry entry, Faction faction, CreatureData asset)> importedEntries =
                new List<(CreatureImportEntry, Faction, CreatureData)>();

            // Pass 1: Upsert all CreatureData assets and resolve/create abilities
            for (int i = 0; i < batch.creatures.Length; i++)
            {
                CreatureImportEntry entry = batch.creatures[i];
                string cleanName = entry.name.Trim();
                Faction faction = ResolveEntryFaction(entry, batch.faction);

                if (!existingByFaction.TryGetValue(faction, out Dictionary<string, CreatureData> factionMap))
                {
                    factionMap = BuildExistingFactionCreatureLookup(faction);
                    existingByFaction[faction] = factionMap;
                }

                CreatureData asset = FindExistingCreature(factionMap, cleanName);
                bool isNew = asset == null;

                if (isNew)
                {
                    string tierFolder = CreaturesRootFolder + "/" + faction.ToString() + "/Tier_" + entry.tier;
                    EnsureFolderPath(tierFolder);
                    string assetPath = tierFolder + "/" + SanitizeAssetFileName(cleanName) + ".asset";
                    asset = ScriptableObject.CreateInstance<CreatureData>();
                    AssetDatabase.CreateAsset(asset, assetPath);
                    createdCreatures++;
                }
                else
                {
                    updatedCreatures++;
                }

                List<CreatureAbility> resolvedAbilities = ResolveCreatureAbilities(
                    entry.abilities,
                    abilityLookup,
                    abilityDescMap,
                    ref createdAbilities,
                    out bool hasShooterTag);

                string canonicalSecRes = NormalizeSecondaryResource(entry.secondaryResourceType);
                bool isRanged = entry.shots > 0 || hasShooterTag;

                ApplyCreatureFields(asset, entry, cleanName, faction, canonicalSecRes, isRanged, resolvedAbilities);

                factionMap[cleanName] = asset;
                importedByName[cleanName] = asset;
                importedEntries.Add((entry, faction, asset));
            }

            // Pass 2: Link baseCreature, upgradeVariantA, and upgradeVariantB references
            LinkUpgradeHierarchy(importedEntries, importedByName, existingByFaction);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Import completed successfully.");
            sb.AppendLine("Created creatures: " + createdCreatures);
            sb.AppendLine("Updated creatures: " + updatedCreatures);
            sb.AppendLine("Auto-created stub abilities: " + createdAbilities);

            if (warnings.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("Warnings (" + warnings.Count + "):");
                for (int i = 0; i < warnings.Count; i++)
                {
                    sb.AppendLine("- " + warnings[i]);
                }
            }

            string summary = sb.ToString();
            SetReport(summary, warnings.Count > 0 ? MessageType.Warning : MessageType.Info);
            Debug.Log("[CreatureBatchImporter] " + summary.Replace("\n", " | "));
        }

        private void ValidateBatch(CreatureBatchJson batch, out List<string> errors, out List<string> warnings)
        {
            errors = new List<string>();
            warnings = new List<string>();

            if (batch.creatures == null || batch.creatures.Length == 0)
            {
                errors.Add("JSON contains no entries in 'creatures' array.");
                return;
            }

            bool hasValidTopFaction = !string.IsNullOrWhiteSpace(batch.faction) &&
                                      TryParseFaction(batch.faction, out _);
            if (!string.IsNullOrWhiteSpace(batch.faction) && !hasValidTopFaction)
            {
                errors.Add("Top-level 'faction' is invalid: '" + batch.faction + "'.");
            }

            HashSet<string> seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> batchNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < batch.creatures.Length; i++)
            {
                CreatureImportEntry e = batch.creatures[i];
                if (e != null && !string.IsNullOrWhiteSpace(e.name))
                {
                    batchNames.Add(e.name.Trim());
                }
            }

            for (int i = 0; i < batch.creatures.Length; i++)
            {
                CreatureImportEntry e = batch.creatures[i];
                string prefix = "Entry[" + i + "]";

                if (e == null)
                {
                    errors.Add(prefix + ": Entry is null.");
                    continue;
                }

                string cleanName = string.IsNullOrWhiteSpace(e.name) ? "" : e.name.Trim();
                if (string.IsNullOrEmpty(cleanName))
                {
                    errors.Add(prefix + ": Missing creature 'name'.");
                }
                else
                {
                    prefix = "Entry[" + i + "] (" + cleanName + ")";
                    if (!seenNames.Add(cleanName))
                    {
                        errors.Add(prefix + ": Duplicate creature name in JSON.");
                    }
                }

                string factionStr = !string.IsNullOrWhiteSpace(e.faction) ? e.faction.Trim() : (batch.faction ?? "").Trim();
                if (!TryParseFaction(factionStr, out _))
                {
                    errors.Add(prefix + ": Invalid or missing faction '" + factionStr + "'.");
                }

                if (e.tier < 1 || e.tier > 7)
                {
                    errors.Add(prefix + ": Tier must be between 1 and 7 (got " + e.tier + ").");
                }

                if (e.upgradeRank < 0 || e.upgradeRank > 2)
                {
                    errors.Add(prefix + ": upgradeRank must be 0, 1, or 2 (got " + e.upgradeRank + ").");
                }

                if (e.minDamage < 0 || e.maxDamage < 0)
                {
                    errors.Add(prefix + ": Damage values cannot be negative (" + e.minDamage + "-" + e.maxDamage + ").");
                }
                else if (e.minDamage > e.maxDamage)
                {
                    errors.Add(prefix + ": minDamage (" + e.minDamage + ") > maxDamage (" + e.maxDamage + ").");
                }

                if (e.hitPoints <= 0)
                {
                    errors.Add(prefix + ": hitPoints must be > 0 (got " + e.hitPoints + ").");
                }

                if (e.attack < 0 || e.defense < 0 || e.speed < 0 || e.initiative < 0 || e.shots < 0 || e.mana < 0)
                {
                    errors.Add(prefix + ": Combat stats (attack/defense/speed/initiative/shots/mana) cannot be negative.");
                }

                if (e.weeklyGrowth <= 0)
                {
                    errors.Add(prefix + ": weeklyGrowth must be > 0 (got " + e.weeklyGrowth + ").");
                }

                if (e.goldCost <= 0)
                {
                    errors.Add(prefix + ": goldCost must be > 0 (got " + e.goldCost + ").");
                }

                if (e.power < 0)
                {
                    errors.Add(prefix + ": power cannot be negative (got " + e.power + ").");
                }

                if (e.exp < 0)
                {
                    errors.Add(prefix + ": exp cannot be negative (got " + e.exp + ").");
                }

                string rawSecType = (e.secondaryResourceType ?? "").Trim();
                if (!string.IsNullOrEmpty(rawSecType) && !StandardSecondaryResources.ContainsKey(rawSecType))
                {
                    errors.Add(
                        prefix + ": Invalid secondaryResourceType '" + rawSecType +
                        "'. Allowed: empty or Wood, Ore, Mercury, Sulfur, Crystal, Gems.");
                }

                if (e.secondaryResourceCost < 0)
                {
                    errors.Add(prefix + ": secondaryResourceCost cannot be negative (got " + e.secondaryResourceCost + ").");
                }
                else if (e.secondaryResourceCost > 0 && string.IsNullOrEmpty(rawSecType))
                {
                    errors.Add(prefix + ": secondaryResourceCost is " + e.secondaryResourceCost + " but secondaryResourceType is empty.");
                }
                else if (e.secondaryResourceCost == 0 && !string.IsNullOrEmpty(rawSecType))
                {
                    warnings.Add(prefix + ": secondaryResourceType is '" + rawSecType + "' but secondaryResourceCost is 0.");
                }

                if (e.upgradeRank > 0)
                {
                    string baseName = (e.baseCreatureName ?? "").Trim();
                    if (string.IsNullOrEmpty(baseName))
                    {
                        warnings.Add(prefix + ": upgradeRank > 0 without 'baseCreatureName'; will link by faction+tier base if present.");
                    }
                    else if (!batchNames.Contains(baseName))
                    {
                        warnings.Add(prefix + ": baseCreatureName '" + baseName + "' not in JSON batch; will attempt to resolve from existing faction assets.");
                    }
                }
            }
        }

        private void BuildValidationReport(CreatureBatchJson batch, List<string> errors, List<string> warnings, bool isDryRun)
        {
            StringBuilder sb = new StringBuilder();
            int count = batch.creatures != null ? batch.creatures.Length : 0;

            if (errors.Count == 0)
            {
                sb.AppendLine((isDryRun ? "Validation PASSED for " : "Validated ") + count + " creature(s).");
            }
            else
            {
                sb.AppendLine("Validation FAILED with " + errors.Count + " error(s) across " + count + " creature(s):");
                for (int i = 0; i < errors.Count; i++)
                {
                    sb.AppendLine("[ERROR] " + errors[i]);
                }
            }

            if (warnings.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("Warnings (" + warnings.Count + "):");
                for (int i = 0; i < warnings.Count; i++)
                {
                    sb.AppendLine("[WARN] " + warnings[i]);
                }
            }

            MessageType msgType = errors.Count > 0
                ? MessageType.Error
                : (warnings.Count > 0 ? MessageType.Warning : MessageType.Info);
            SetReport(sb.ToString(), msgType);
        }

        private static Dictionary<string, string> BuildAbilityDescriptionMap(AbilityDescriptionEntry[] entries)
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (entries == null) return map;

            for (int i = 0; i < entries.Length; i++)
            {
                if (entries[i] == null) continue;
                string clean = SanitizeAbilityName(entries[i].name);
                if (!string.IsNullOrEmpty(clean))
                {
                    map[clean] = (entries[i].description ?? "").Trim();
                }
            }
            return map;
        }

        private static Dictionary<string, CreatureAbility> BuildExistingAbilityLookup()
        {
            Dictionary<string, CreatureAbility> map = new Dictionary<string, CreatureAbility>(StringComparer.OrdinalIgnoreCase);
            if (!AssetDatabase.IsValidFolder(AbilitiesFolder)) return map;

            string[] guids = AssetDatabase.FindAssets("t:CreatureAbility", new[] { AbilitiesFolder });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                CreatureAbility ab = AssetDatabase.LoadAssetAtPath<CreatureAbility>(path);
                if (ab == null) continue;

                string byAbilityName = SanitizeAbilityName(ab.AbilityName);
                if (!string.IsNullOrEmpty(byAbilityName) && !map.ContainsKey(byAbilityName))
                {
                    map[byAbilityName] = ab;
                }

                string byAssetName = SanitizeAbilityName(ab.name);
                if (!string.IsNullOrEmpty(byAssetName) && !map.ContainsKey(byAssetName))
                {
                    map[byAssetName] = ab;
                }
            }
            return map;
        }

        private static List<CreatureAbility> ResolveCreatureAbilities(
            string[] rawAbilities,
            Dictionary<string, CreatureAbility> abilityLookup,
            Dictionary<string, string> descMap,
            ref int createdAbilities,
            out bool hasShooterTag)
        {
            List<CreatureAbility> result = new List<CreatureAbility>();
            HashSet<CreatureAbility> seenOnCreature = new HashSet<CreatureAbility>();
            hasShooterTag = false;

            if (rawAbilities == null) return result;

            for (int i = 0; i < rawAbilities.Length; i++)
            {
                string cleanName = SanitizeAbilityName(rawAbilities[i]);
                if (string.IsNullOrEmpty(cleanName)) continue;

                if (string.Equals(cleanName, "Shooter", StringComparison.OrdinalIgnoreCase))
                {
                    hasShooterTag = true;
                }

                CreatureAbility resolved = null;
                if (abilityLookup.TryGetValue(cleanName, out CreatureAbility direct))
                {
                    resolved = direct;
                }
                else if (AbilityAliases.TryGetValue(cleanName, out string aliasKey) &&
                         abilityLookup.TryGetValue(aliasKey, out CreatureAbility aliased))
                {
                    resolved = aliased;
                }
                else
                {
                    resolved = CreateStubAbilityAsset(cleanName, descMap);
                    if (resolved != null)
                    {
                        abilityLookup[cleanName] = resolved;
                        string assetKey = SanitizeAbilityName(resolved.name);
                        if (!string.IsNullOrEmpty(assetKey) && !abilityLookup.ContainsKey(assetKey))
                        {
                            abilityLookup[assetKey] = resolved;
                        }
                        createdAbilities++;
                    }
                }

                if (resolved != null && seenOnCreature.Add(resolved))
                {
                    result.Add(resolved);
                }
            }

            return result;
        }

        private static CreatureAbility CreateStubAbilityAsset(string cleanAbilityName, Dictionary<string, string> descMap)
        {
            EnsureFolderPath(AbilitiesFolder);

            string baseFileName = SanitizeAssetFileName(cleanAbilityName);
            string assetPath = AssetDatabase.GenerateUniqueAssetPath(AbilitiesFolder + "/" + baseFileName + ".asset");

            GenericCreatureAbility stub = ScriptableObject.CreateInstance<GenericCreatureAbility>();
            AssetDatabase.CreateAsset(stub, assetPath);

            string description = descMap.TryGetValue(cleanAbilityName, out string customDesc) && !string.IsNullOrEmpty(customDesc)
                ? customDesc
                : "Stub ability auto-created during CreatureData batch import.";

            SerializedObject so = new SerializedObject(stub);
            SerializedProperty nameProp = so.FindProperty("abilityName");
            SerializedProperty descProp = so.FindProperty("description");
            if (nameProp != null) nameProp.stringValue = cleanAbilityName;
            if (descProp != null) descProp.stringValue = description;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(stub);
            return stub;
        }

        private static Dictionary<string, CreatureData> BuildExistingFactionCreatureLookup(Faction faction)
        {
            Dictionary<string, CreatureData> map = new Dictionary<string, CreatureData>(StringComparer.OrdinalIgnoreCase);
            string factionFolder = CreaturesRootFolder + "/" + faction.ToString();
            if (!AssetDatabase.IsValidFolder(factionFolder)) return map;

            string[] guids = AssetDatabase.FindAssets("t:CreatureData", new[] { factionFolder });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                CreatureData c = AssetDatabase.LoadAssetAtPath<CreatureData>(path);
                if (c == null) continue;

                string byCreatureName = (c.CreatureName ?? "").Trim();
                if (!string.IsNullOrEmpty(byCreatureName) && !map.ContainsKey(byCreatureName))
                {
                    map[byCreatureName] = c;
                }

                string byAssetName = (c.name ?? "").Trim();
                if (!string.IsNullOrEmpty(byAssetName) && !map.ContainsKey(byAssetName))
                {
                    map[byAssetName] = c;
                }
            }
            return map;
        }

        private static CreatureData FindExistingCreature(Dictionary<string, CreatureData> factionMap, string cleanName)
        {
            if (factionMap.TryGetValue(cleanName, out CreatureData exact))
            {
                return exact;
            }

            string sanitizedFileName = SanitizeAssetFileName(cleanName);
            if (factionMap.TryGetValue(sanitizedFileName, out CreatureData byFile))
            {
                return byFile;
            }

            return null;
        }

        private static void ApplyCreatureFields(
            CreatureData asset,
            CreatureImportEntry entry,
            string cleanName,
            Faction faction,
            string canonicalSecRes,
            bool isRanged,
            List<CreatureAbility> resolvedAbilities)
        {
            SerializedObject so = new SerializedObject(asset);

            SetString(so, "creatureName", cleanName);
            SetEnum(so, "faction", (int)faction);
            SetInt(so, "tier", entry.tier);
            SetInt(so, "weeklyGrowth", entry.weeklyGrowth);
            SetInt(so, "upgradeRank", entry.upgradeRank);
            SetInt(so, "goldCost", entry.goldCost);
            SetString(so, "secondaryResourceType", canonicalSecRes);
            SetInt(so, "secondaryResourceCost", string.IsNullOrEmpty(canonicalSecRes) ? 0 : entry.secondaryResourceCost);
            SetInt(so, "manualPower", entry.power);
            SetInt(so, "expValue", entry.exp);

            SetInt(so, "maxHealth", entry.hitPoints);
            SetInt(so, "attack", entry.attack);
            SetInt(so, "defense", entry.defense);
            SetInt(so, "initiative", entry.initiative);
            SetInt(so, "speed", entry.speed);
            SetInt(so, "minDamage", entry.minDamage);
            SetInt(so, "maxDamage", entry.maxDamage);
            SetInt(so, "maxAmmo", entry.shots);
            SetInt(so, "maxMana", entry.mana);
            SetBool(so, "isRanged", isRanged);

            SerializedProperty abilitiesProp = so.FindProperty("abilities");
            if (abilitiesProp != null && abilitiesProp.isArray)
            {
                abilitiesProp.arraySize = resolvedAbilities.Count;
                for (int i = 0; i < resolvedAbilities.Count; i++)
                {
                    abilitiesProp.GetArrayElementAtIndex(i).objectReferenceValue = resolvedAbilities[i];
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
        }

        private static void LinkUpgradeHierarchy(
            List<(CreatureImportEntry entry, Faction faction, CreatureData asset)> importedEntries,
            Dictionary<string, CreatureData> importedByName,
            Dictionary<Faction, Dictionary<string, CreatureData>> existingByFaction)
        {
            // Map (faction, tier) -> base creature asset for fallback resolution
            Dictionary<(Faction, int), CreatureData> baseByTier = new Dictionary<(Faction, int), CreatureData>();
            for (int i = 0; i < importedEntries.Count; i++)
            {
                var item = importedEntries[i];
                if (item.entry.upgradeRank == 0)
                {
                    baseByTier[(item.faction, item.entry.tier)] = item.asset;
                }
            }

            for (int i = 0; i < importedEntries.Count; i++)
            {
                var item = importedEntries[i];
                if (item.entry.upgradeRank == 0)
                {
                    SerializedObject baseSo = new SerializedObject(item.asset);
                    SetObjectRef(baseSo, "baseCreature", null);
                    baseSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(item.asset);
                    continue;
                }

                CreatureData baseAsset = null;
                string baseName = (item.entry.baseCreatureName ?? "").Trim();
                if (!string.IsNullOrEmpty(baseName))
                {
                    if (!importedByName.TryGetValue(baseName, out baseAsset) &&
                        existingByFaction.TryGetValue(item.faction, out Dictionary<string, CreatureData> factionMap))
                    {
                        baseAsset = FindExistingCreature(factionMap, baseName);
                    }
                }

                if (baseAsset == null)
                {
                    baseByTier.TryGetValue((item.faction, item.entry.tier), out baseAsset);
                }

                SerializedObject upgSo = new SerializedObject(item.asset);
                SetObjectRef(upgSo, "baseCreature", baseAsset);
                upgSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(item.asset);

                if (baseAsset != null)
                {
                    SerializedObject baseSo = new SerializedObject(baseAsset);
                    if (item.entry.upgradeRank == 1)
                    {
                        SetObjectRef(baseSo, "upgradeVariantA", item.asset);
                    }
                    else if (item.entry.upgradeRank == 2)
                    {
                        SetObjectRef(baseSo, "upgradeVariantB", item.asset);
                    }
                    baseSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(baseAsset);
                }
            }
        }

        private static Faction ResolveEntryFaction(CreatureImportEntry entry, string batchFaction)
        {
            string raw = !string.IsNullOrWhiteSpace(entry.faction) ? entry.faction.Trim() : (batchFaction ?? "").Trim();
            TryParseFaction(raw, out Faction parsed);
            return parsed;
        }

        private static bool TryParseFaction(string raw, out Faction faction)
        {
            faction = Faction.Haven;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            return Enum.TryParse(raw.Trim(), ignoreCase: true, out faction);
        }

        private static string NormalizeSecondaryResource(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            string trimmed = raw.Trim();
            return StandardSecondaryResources.TryGetValue(trimmed, out string canonical) ? canonical : "";
        }

        private static string SanitizeAbilityName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            return raw.Trim().TrimEnd('.').Trim();
        }

        private static string SanitizeAssetFileName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "Unnamed";
            string replaced = raw.Trim().Replace("%", "Pct").Replace("/", "_").Replace("-", "_").Replace(" ", "_");
            StringBuilder sb = new StringBuilder(replaced.Length);
            bool lastUnderscore = false;
            for (int i = 0; i < replaced.Length; i++)
            {
                char c = replaced[i];
                bool isAlnum = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9');
                if (isAlnum)
                {
                    sb.Append(c);
                    lastUnderscore = false;
                }
                else if (c == '_' && !lastUnderscore && sb.Length > 0)
                {
                    sb.Append('_');
                    lastUnderscore = true;
                }
            }

            string result = sb.ToString().Trim('_');
            return string.IsNullOrEmpty(result) ? "Unnamed" : result;
        }

        private static void EnsureFolderPath(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;

            string[] parts = folderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }

        private static void SetString(SerializedObject so, string propName, string value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.stringValue = value;
        }

        private static void SetInt(SerializedObject so, string propName, int value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.intValue = value;
        }

        private static void SetBool(SerializedObject so, string propName, bool value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.boolValue = value;
        }

        private static void SetEnum(SerializedObject so, string propName, int enumIndex)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.enumValueIndex = enumIndex;
        }

        private static void SetObjectRef(SerializedObject so, string propName, UnityEngine.Object value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.objectReferenceValue = value;
        }

        private void SetReport(string text, MessageType type)
        {
            statusReport = text;
            statusMessageType = type;
            Repaint();
        }
    }
}
