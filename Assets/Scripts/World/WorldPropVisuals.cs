using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using HommClone.Creatures;

namespace HommClone.World
{
    /// <summary>
    /// Procedural stylized low-poly URP 3D visual builder for World Map landmarks and pickups
    /// with Resources/Props/&lt;Key&gt; override hooks, safe cache validation, per-instance flag tinting,
    /// and clean runtime asset disposal.
    /// All procedural models are bottom-anchored at local y = 0 so placing the root at localY = +0.10f
    /// (or +0.10f - heightOffset) seats every landmark flush on walkable ground (worldY = +0.10f).
    /// </summary>
    public static partial class WorldPropVisuals
    {
        public const float WalkableGroundY = 0.10f;

        private static readonly Dictionary<string, Mesh> _meshCache = new Dictionary<string, Mesh>(48);
        private static readonly Dictionary<string, Material> _materialCache = new Dictionary<string, Material>(96);
        private static readonly Dictionary<string, CombinedVisualTemplate> _combinedTemplateCache = new Dictionary<string, CombinedVisualTemplate>(32);
        private static readonly Dictionary<string, CombinedMonsterTemplate> _monsterTemplateCache = new Dictionary<string, CombinedMonsterTemplate>(64);
        private static readonly Dictionary<string, Material> _worldLabelMaterialCache = new Dictionary<string, Material>(8);

        private sealed class CombinedVisualTemplate
        {
            public Mesh Mesh;
            public Material[] Materials;
        }

        private sealed class CombinedMonsterTemplate
        {
            public Mesh Mesh;
            public Material[] Materials;
            public Bounds CreatureBounds;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCachesOnDomainReload()
        {
            _meshCache.Clear();
            _materialCache.Clear();
            _combinedTemplateCache.Clear();
            _monsterTemplateCache.Clear();
            _worldLabelMaterialCache.Clear();
        }

        public static void CleanupRuntimeAssets()
        {
            foreach (var kvp in _worldLabelMaterialCache)
            {
                if (kvp.Value != null) SafeDestroy(kvp.Value);
            }
            _worldLabelMaterialCache.Clear();
            foreach (var kvp in _monsterTemplateCache)
            {
                if (kvp.Value != null && kvp.Value.Mesh != null) SafeDestroy(kvp.Value.Mesh);
            }
            _monsterTemplateCache.Clear();

            foreach (var kvp in _combinedTemplateCache)
            {
                if (kvp.Value != null && kvp.Value.Mesh != null) SafeDestroy(kvp.Value.Mesh);
            }
            _combinedTemplateCache.Clear();

            foreach (var kvp in _meshCache)
            {
                if (kvp.Value != null) SafeDestroy(kvp.Value);
            }
            _meshCache.Clear();

            foreach (var kvp in _materialCache)
            {
                if (kvp.Value != null) SafeDestroy(kvp.Value);
            }
            _materialCache.Clear();
        }

        // =====================================================================
        // GUARD 1: PER-INSTANCE OWNERSHIP FLAG TINTING (MaterialPropertyBlock)
        // =====================================================================
        public static Color GetPlayerOwnerColor(int ownerPlayerIndex)
        {
            if (ownerPlayerIndex == 1) return new Color(0.14f, 0.48f, 0.96f, 1f); // P1 Royal Blue
            if (ownerPlayerIndex == 2) return new Color(0.92f, 0.20f, 0.20f, 1f); // P2 Crimson
            return new Color(0.56f, 0.56f, 0.58f, 1f);                            // Neutral Slate
        }

        public static void ApplyOwnerFlagColor(Renderer flagRenderer, int ownerPlayerIndex)
        {
            if (flagRenderer == null) return;
            Color c = GetPlayerOwnerColor(ownerPlayerIndex);
            flagRenderer.sharedMaterial = GetMaterial("FlagClothBase", Color.white, smoothness: 0.16f, metallic: 0.0f);

            MaterialPropertyBlock block = new MaterialPropertyBlock();
            flagRenderer.GetPropertyBlock(block);
            block.SetColor("_BaseColor", c);
            block.SetColor("_Color", c);
            flagRenderer.SetPropertyBlock(block);
        }

        /// <summary>
        /// Applies a high-contrast dark SDF outline and subtle shadow underlay to a 3D world-space
        /// TextMeshPro label using a cached instanced material so TMP's shared font asset is never mutated.
        /// </summary>
        public static void ApplyHighContrastWorldLabelStyle(
            TMPro.TextMeshPro text,
            float outlineWidth = 0.30f,
            Color? outlineColor = null,
            bool enableUnderlay = true)
        {
            if (text == null) return;

            text.extraPadding = true;
            text.sortingOrder = 12;

            Material baseMat = text.fontSharedMaterial;
            if (baseMat == null && text.font != null)
            {
                baseMat = text.font.material;
            }
            if (baseMat == null) return;

            float clampedWidth = Mathf.Clamp(outlineWidth, 0.20f, 0.36f);
            Color32 outCol = outlineColor.HasValue
                ? (Color32)outlineColor.Value
                : new Color32(10, 10, 14, 255);
            string cacheKey = $"{baseMat.GetInstanceID()}_{Mathf.RoundToInt(clampedWidth * 100f)}_{outCol.r}_{outCol.g}_{outCol.b}_{(enableUnderlay ? 1 : 0)}";

            if (!_worldLabelMaterialCache.TryGetValue(cacheKey, out Material styledMat) || styledMat == null)
            {
                styledMat = new Material(baseMat)
                {
                    name = $"Mat_WorldLabelTMP_{cacheKey}"
                };

                if (styledMat.HasProperty(TMPro.ShaderUtilities.ID_FaceColor))
                {
                    styledMat.SetColor(TMPro.ShaderUtilities.ID_FaceColor, Color.white);
                }
                if (styledMat.HasProperty(TMPro.ShaderUtilities.ID_OutlineWidth))
                {
                    styledMat.EnableKeyword("OUTLINE_ON");
                    styledMat.SetFloat(TMPro.ShaderUtilities.ID_OutlineWidth, clampedWidth);
                }
                if (styledMat.HasProperty(TMPro.ShaderUtilities.ID_OutlineColor))
                {
                    styledMat.SetColor(TMPro.ShaderUtilities.ID_OutlineColor, outCol);
                }
                if (styledMat.HasProperty(TMPro.ShaderUtilities.ID_OutlineSoftness))
                {
                    styledMat.SetFloat(TMPro.ShaderUtilities.ID_OutlineSoftness, 0.04f);
                }

                if (enableUnderlay && styledMat.HasProperty(TMPro.ShaderUtilities.ID_UnderlayColor))
                {
                    styledMat.EnableKeyword("UNDERLAY_ON");
                    styledMat.SetColor(TMPro.ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.88f));
                    if (styledMat.HasProperty(TMPro.ShaderUtilities.ID_UnderlayOffsetX))
                    {
                        styledMat.SetFloat(TMPro.ShaderUtilities.ID_UnderlayOffsetX, 0.45f);
                    }
                    if (styledMat.HasProperty(TMPro.ShaderUtilities.ID_UnderlayOffsetY))
                    {
                        styledMat.SetFloat(TMPro.ShaderUtilities.ID_UnderlayOffsetY, -0.55f);
                    }
                    if (styledMat.HasProperty(TMPro.ShaderUtilities.ID_UnderlayDilate))
                    {
                        styledMat.SetFloat(TMPro.ShaderUtilities.ID_UnderlayDilate, 0.45f);
                    }
                    if (styledMat.HasProperty(TMPro.ShaderUtilities.ID_UnderlaySoftness))
                    {
                        styledMat.SetFloat(TMPro.ShaderUtilities.ID_UnderlaySoftness, 0.25f);
                    }
                }

                _worldLabelMaterialCache[cacheKey] = styledMat;
            }

            text.fontSharedMaterial = styledMat;
        }

        // =====================================================================
        // 1. TOWNS (Props/Town_<Faction> override, plus all 7 procedural citadels)
        // Normalized ~1.76 plinth with -Z gatehouse (MainMenuDiorama keeps 1.0x; WorldTown scales for 3x3)
        // =====================================================================
        public static GameObject BuildTownVisual(Transform parent, Faction faction, out GameObject flagBannerObj, float groundLocalY = WalkableGroundY)
        {
            flagBannerObj = null;

            string key = $"Props/Town_{faction}";
            GameObject overrideInst = TrySpawnOverridePrefab(key, parent, groundLocalY);
            if (overrideInst != null)
            {
                overrideInst.name = "TownVisualRoot";
                flagBannerObj = FindOrAttachFlagBanner(overrideInst.transform, new Vector3(0f, 2.0f, 0f));
                return overrideInst;
            }

            GameObject root = new GameObject("TownVisualRoot");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0f, groundLocalY, 0f);

            switch (faction)
            {
                case Faction.Necropolis:
                    BuildNecropolisCitadel(root.transform, out flagBannerObj);
                    CombineStaticParts(root.transform, "Town_Necropolis", excludeObj: flagBannerObj);
                    break;

                case Faction.Inferno:
                    BuildInfernoCitadel(root.transform, out flagBannerObj);
                    CombineStaticParts(root.transform, "Town_Inferno", excludeObj: flagBannerObj);
                    break;

                case Faction.Sylvan:
                    BuildSylvanCitadel(root.transform, out flagBannerObj);
                    CombineStaticParts(root.transform, "Town_Sylvan", excludeObj: flagBannerObj);
                    break;

                case Faction.Dungeon:
                    BuildDungeonCitadel(root.transform, out flagBannerObj);
                    CombineStaticParts(root.transform, "Town_Dungeon", excludeObj: flagBannerObj);
                    break;

                case Faction.Academy:
                    BuildAcademyCitadel(root.transform, out flagBannerObj);
                    CombineStaticParts(root.transform, "Town_Academy", excludeObj: flagBannerObj);
                    break;

                case Faction.Fortress:
                    BuildFortressCitadel(root.transform, out flagBannerObj);
                    CombineStaticParts(root.transform, "Town_Fortress", excludeObj: flagBannerObj);
                    break;

                default:
                    BuildHavenCitadel(root.transform, false, out flagBannerObj);
                    CombineStaticParts(root.transform, "Town_Haven", excludeObj: flagBannerObj);
                    break;
            }

            return root;
        }

        private static void BuildHavenCitadel(Transform root, bool isAcademy, out GameObject flagBannerObj)
        {
            Material plinthMat = GetMaterial("Haven_Plinth", new Color(0.45f, 0.42f, 0.36f, 1f), 0.12f, 0f);
            Material wallMat   = isAcademy
                ? GetMaterial("Academy_Marble", new Color(0.84f, 0.83f, 0.78f, 1f), 0.22f, 0f)
                : GetMaterial("Haven_Stone", new Color(0.75f, 0.70f, 0.60f, 1f), 0.16f, 0f);
            Material trimMat   = GetMaterial("Haven_StoneTrim", new Color(0.62f, 0.56f, 0.47f, 1f), 0.14f, 0f);
            Material roofMat   = isAcademy
                ? GetMaterial("Academy_Roof", new Color(0.18f, 0.52f, 0.78f, 1f), 0.24f, 0.08f)
                : GetMaterial("Haven_RoyalBlue", new Color(0.15f, 0.34f, 0.68f, 1f), 0.22f, 0.06f);
            Material goldMat   = GetMaterial("Haven_Gold", new Color(0.88f, 0.72f, 0.26f, 1f), 0.55f, 0.55f);
            Material gateDark  = GetMaterial("Arch_Dark", new Color(0.11f, 0.09f, 0.08f, 1f), 0.08f, 0f);
            Material poleMat   = GetMaterial("Iron_Pole", new Color(0.32f, 0.32f, 0.35f, 1f), 0.30f, 0.45f);

            // Foundation plinth (1.76 x 0.10 x 1.76 -- compact & clear of EntrancePosition at -1.20)
            AddPart(root, "Plinth", GetUnitBoxMesh(), plinthMat, new Vector3(0f, 0f, 0f), new Vector3(1.76f, 0.10f, 1.76f));

            // Stone curtain wall perimeter (half-extent 0.68)
            AddPart(root, "Wall_North", GetUnitBoxMesh(), wallMat, new Vector3(0f, 0.10f, 0.66f), new Vector3(1.36f, 0.56f, 0.18f));
            AddPart(root, "Wall_East",  GetUnitBoxMesh(), wallMat, new Vector3(0.66f, 0.10f, 0f), new Vector3(0.18f, 0.56f, 1.36f));
            AddPart(root, "Wall_West",  GetUnitBoxMesh(), wallMat, new Vector3(-0.66f, 0.10f, 0f), new Vector3(0.18f, 0.56f, 1.36f));
            AddPart(root, "Wall_SouthL", GetUnitBoxMesh(), wallMat, new Vector3(-0.44f, 0.10f, -0.66f), new Vector3(0.46f, 0.56f, 0.18f));
            AddPart(root, "Wall_SouthR", GetUnitBoxMesh(), wallMat, new Vector3(0.44f, 0.10f, -0.66f), new Vector3(0.46f, 0.56f, 0.18f));

            // Crenellations along curtain walls
            for (int i = -2; i <= 2; i++)
            {
                float off = i * 0.24f;
                AddPart(root, "MerlonN", GetUnitBoxMesh(), trimMat, new Vector3(off, 0.66f, 0.66f), new Vector3(0.11f, 0.09f, 0.19f));
                AddPart(root, "MerlonE", GetUnitBoxMesh(), trimMat, new Vector3(0.66f, 0.66f, off), new Vector3(0.19f, 0.09f, 0.11f));
                AddPart(root, "MerlonW", GetUnitBoxMesh(), trimMat, new Vector3(-0.66f, 0.66f, off), new Vector3(0.19f, 0.09f, 0.11f));
            }

            // 4 Corner Watchtowers with pitched royal-blue conical roofs & golden finials
            Vector2[] corners =
            {
                new Vector2(-0.68f, -0.68f),
                new Vector2( 0.68f, -0.68f),
                new Vector2(-0.68f,  0.68f),
                new Vector2( 0.68f,  0.68f)
            };
            for (int i = 0; i < corners.Length; i++)
            {
                Vector3 c = new Vector3(corners[i].x, 0.10f, corners[i].y);
                AddPart(root, $"CornerTower_{i}", GetCylinder8Mesh(), wallMat, c, new Vector3(0.36f, 0.88f, 0.36f));
                AddPart(root, $"CornerRim_{i}", GetCylinder8Mesh(), trimMat, c + new Vector3(0f, 0.84f, 0f), new Vector3(0.41f, 0.08f, 0.41f));
                AddPart(root, $"CornerRoof_{i}", GetCone8Mesh(), roofMat, c + new Vector3(0f, 0.92f, 0f), new Vector3(0.44f, 0.46f, 0.44f));
                AddPart(root, $"CornerFinial_{i}", GetCone8Mesh(), goldMat, c + new Vector3(0f, 1.36f, 0f), new Vector3(0.06f, 0.14f, 0.06f));
            }

            // Arched Stone Gatehouse facing -Z toward EntrancePosition (front at -0.84, clear of hero at -1.20)
            AddPart(root, "Gatehouse", GetUnitBoxMesh(), wallMat, new Vector3(0f, 0.10f, -0.71f), new Vector3(0.56f, 0.74f, 0.26f));
            AddPart(root, "GateRoof", GetGableRoofMesh(), roofMat, new Vector3(0f, 0.84f, -0.71f), new Vector3(0.60f, 0.24f, 0.30f));
            AddPart(root, "GateArch", GetUnitBoxMesh(), gateDark, new Vector3(0f, 0.10f, -0.78f), new Vector3(0.28f, 0.42f, 0.14f));
            AddPart(root, "GateCrest", GetUnitBoxMesh(), goldMat, new Vector3(0f, 0.60f, -0.84f), new Vector3(0.14f, 0.16f, 0.04f));

            // Stepped Central Citadel Keep + Cathedral Spire
            AddPart(root, "KeepLower", GetUnitBoxMesh(), wallMat, new Vector3(0f, 0.10f, 0.04f), new Vector3(0.88f, 0.94f, 0.86f));
            AddPart(root, "KeepUpper", GetUnitBoxMesh(), trimMat, new Vector3(0f, 1.04f, 0.04f), new Vector3(0.58f, 0.44f, 0.58f));
            AddPart(root, "KeepGoldTrim", GetUnitBoxMesh(), goldMat, new Vector3(0f, 1.46f, 0.04f), new Vector3(0.62f, 0.05f, 0.62f));
            AddPart(root, "KeepSpire", GetCone8Mesh(), roofMat, new Vector3(0f, 1.50f, 0.04f), new Vector3(0.62f, 0.64f, 0.62f));

            // Tall Central Flagpole & Player-Colored Swallowtail Pennant
            AddPart(root, "FlagPole", GetCylinder8Mesh(), poleMat, new Vector3(0f, 2.08f, 0.04f), new Vector3(0.035f, 0.46f, 0.035f));
            flagBannerObj = AddPart(root, "OwnerFlag", GetSwallowtailFlagMesh(), GetMaterial("FlagClothBase", Color.white, 0.16f, 0f), new Vector3(0f, 2.28f, 0.04f), new Vector3(0.55f, 0.26f, 0.04f));
        }

        private static void BuildNecropolisCitadel(Transform root, out GameObject flagBannerObj)
        {
            Material obsidianBase = GetMaterial("Necro_Base", new Color(0.14f, 0.14f, 0.17f, 1f), 0.18f, 0.10f);
            Material obsidianWall = GetMaterial("Necro_Wall", new Color(0.20f, 0.19f, 0.24f, 1f), 0.22f, 0.12f);
            Material charcoalRoof = GetMaterial("Necro_Roof", new Color(0.11f, 0.12f, 0.15f, 1f), 0.28f, 0.18f);
            Material boneMat      = GetMaterial("Necro_Bone", new Color(0.64f, 0.62f, 0.54f, 1f), 0.16f, 0f);
            Material necroGlow    = GetMaterial("Necro_CoreGlow", new Color(0.22f, 0.90f, 0.48f, 1f), 0.55f, 0.1f, emission: new Color(0.18f, 0.85f, 0.42f) * 1.4f);
            Material gateDark     = GetMaterial("Arch_Dark", new Color(0.06f, 0.06f, 0.08f, 1f), 0.08f, 0f);
            Material poleMat      = GetMaterial("Iron_Pole", new Color(0.26f, 0.26f, 0.30f, 1f), 0.30f, 0.45f);

            // Jagged Dark Obsidian Base (1.76 x 0.10 x 1.76)
            AddPart(root, "Plinth", GetUnitBoxMesh(), obsidianBase, new Vector3(0f, 0f, 0f), new Vector3(1.76f, 0.10f, 1.76f));

            // Dark Perimeter Walls
            AddPart(root, "Wall_North", GetUnitBoxMesh(), obsidianWall, new Vector3(0f, 0.10f, 0.66f), new Vector3(1.36f, 0.58f, 0.18f));
            AddPart(root, "Wall_East",  GetUnitBoxMesh(), obsidianWall, new Vector3(0.66f, 0.10f, 0f), new Vector3(0.18f, 0.58f, 1.36f));
            AddPart(root, "Wall_West",  GetUnitBoxMesh(), obsidianWall, new Vector3(-0.66f, 0.10f, 0f), new Vector3(0.18f, 0.58f, 1.36f));
            AddPart(root, "Wall_SouthL", GetUnitBoxMesh(), obsidianWall, new Vector3(-0.44f, 0.10f, -0.66f), new Vector3(0.46f, 0.58f, 0.18f));
            AddPart(root, "Wall_SouthR", GetUnitBoxMesh(), obsidianWall, new Vector3(0.44f, 0.10f, -0.66f), new Vector3(0.46f, 0.58f, 0.18f));

            // Jagged Wall Spikes
            for (int i = -2; i <= 2; i++)
            {
                float off = i * 0.24f;
                AddPart(root, "SpikeN", GetCone8Mesh(), charcoalRoof, new Vector3(off, 0.68f, 0.66f), new Vector3(0.10f, 0.22f, 0.10f));
                AddPart(root, "SpikeE", GetCone8Mesh(), charcoalRoof, new Vector3(0.66f, 0.68f, off), new Vector3(0.10f, 0.22f, 0.10f));
                AddPart(root, "SpikeW", GetCone8Mesh(), charcoalRoof, new Vector3(-0.66f, 0.68f, off), new Vector3(0.10f, 0.22f, 0.10f));
            }

            // 4 Spiked Gothic Corner Towers
            Vector2[] corners =
            {
                new Vector2(-0.68f, -0.68f),
                new Vector2( 0.68f, -0.68f),
                new Vector2(-0.68f,  0.68f),
                new Vector2( 0.68f,  0.68f)
            };
            for (int i = 0; i < corners.Length; i++)
            {
                Vector3 c = new Vector3(corners[i].x, 0.10f, corners[i].y);
                AddPart(root, $"GothicTower_{i}", GetCylinder8Mesh(), obsidianWall, c, new Vector3(0.34f, 0.96f, 0.34f));
                AddPart(root, $"GothicSpire_{i}", GetCone8Mesh(), charcoalRoof, c + new Vector3(0f, 0.96f, 0f), new Vector3(0.38f, 0.62f, 0.38f));
            }

            // Spiked Bone-and-Obsidian Gatehouse facing -Z
            AddPart(root, "Gatehouse", GetUnitBoxMesh(), obsidianWall, new Vector3(0f, 0.10f, -0.71f), new Vector3(0.56f, 0.78f, 0.26f));
            AddPart(root, "GateArch", GetUnitBoxMesh(), gateDark, new Vector3(0f, 0.10f, -0.78f), new Vector3(0.28f, 0.44f, 0.14f));
            AddPart(root, "GateHornL", GetCone8Mesh(), boneMat, new Vector3(-0.22f, 0.88f, -0.71f), new Vector3(0.10f, 0.30f, 0.10f), Quaternion.Euler(0f, 0f, 14f));
            AddPart(root, "GateHornR", GetCone8Mesh(), boneMat, new Vector3( 0.22f, 0.88f, -0.71f), new Vector3(0.10f, 0.30f, 0.10f), Quaternion.Euler(0f, 0f, -14f));

            // Central Obsidian & Bone Spire with Glowing Necrotic Core
            AddPart(root, "KeepBase", GetUnitBoxMesh(), obsidianWall, new Vector3(0f, 0.10f, 0.04f), new Vector3(0.84f, 0.88f, 0.84f));
            AddPart(root, "KeepRibL", GetUnitBoxMesh(), boneMat, new Vector3(-0.34f, 0.98f, 0.04f), new Vector3(0.10f, 0.55f, 0.14f), Quaternion.Euler(0f, 0f, -12f));
            AddPart(root, "KeepRibR", GetUnitBoxMesh(), boneMat, new Vector3( 0.34f, 0.98f, 0.04f), new Vector3(0.10f, 0.55f, 0.14f), Quaternion.Euler(0f, 0f, 12f));
            AddPart(root, "NecroCore", GetOctaCrystalMesh(), necroGlow, new Vector3(0f, 1.32f, 0.04f), new Vector3(0.28f, 0.42f, 0.28f));
            AddPart(root, "CentralSpire", GetCone8Mesh(), charcoalRoof, new Vector3(0f, 1.54f, 0.04f), new Vector3(0.42f, 0.70f, 0.42f));

            // Tall Flagpole & Player-Colored Pennant
            AddPart(root, "FlagPole", GetCylinder8Mesh(), poleMat, new Vector3(0f, 2.15f, 0.04f), new Vector3(0.035f, 0.44f, 0.035f));
            flagBannerObj = AddPart(root, "OwnerFlag", GetSwallowtailFlagMesh(), GetMaterial("FlagClothBase", Color.white, 0.16f, 0f), new Vector3(0f, 2.34f, 0.04f), new Vector3(0.55f, 0.26f, 0.04f));
        }

        // =====================================================================
        // 2. TREASURE CHEST (Props/Chest)
        // =====================================================================
        public static GameObject BuildTreasureChestVisual(Transform parent, float groundLocalY = WalkableGroundY)
        {
            GameObject overrideInst = TrySpawnOverridePrefab("Props/Chest", parent, groundLocalY);
            if (overrideInst != null)
            {
                overrideInst.name = "ChestVisualRoot";
                return overrideInst;
            }

            GameObject root = new GameObject("ChestVisualRoot");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0f, groundLocalY, 0f);

            Material oakMat   = GetMaterial("Chest_Oak", new Color(0.35f, 0.20f, 0.10f, 1f), 0.18f, 0f);
            Material lidMat   = GetMaterial("Chest_LidOak", new Color(0.41f, 0.24f, 0.12f, 1f), 0.22f, 0f);
            Material goldBand = GetMaterial("Chest_GoldTrim", new Color(0.90f, 0.72f, 0.22f, 1f), 0.62f, 0.65f, emission: new Color(0.18f, 0.12f, 0.02f));
            Material lockMat  = GetMaterial("Chest_BrassLock", new Color(0.98f, 0.82f, 0.30f, 1f), 0.70f, 0.75f, emission: new Color(0.24f, 0.17f, 0.03f));

            // Dark oak lower box seated at y = 0
            AddPart(root.transform, "ChestBody", GetUnitBoxMesh(), oakMat, new Vector3(0f, 0f, 0f), new Vector3(0.68f, 0.34f, 0.46f));

            // Pitched/arched barrel lid
            AddPart(root.transform, "ChestLid", GetArchedLidMesh(), lidMat, new Vector3(0f, 0.34f, 0f), new Vector3(0.70f, 0.18f, 0.48f));

            // Metallic gold trim bands wrapping body & arched lid
            AddPart(root.transform, "RimBand", GetUnitBoxMesh(), goldBand, new Vector3(0f, 0.31f, 0f), new Vector3(0.72f, 0.055f, 0.50f));
            AddPart(root.transform, "StrapL", GetUnitBoxMesh(), goldBand, new Vector3(-0.22f, 0f, 0f), new Vector3(0.065f, 0.35f, 0.49f));
            AddPart(root.transform, "StrapR", GetUnitBoxMesh(), goldBand, new Vector3( 0.22f, 0f, 0f), new Vector3(0.065f, 0.35f, 0.49f));
            AddPart(root.transform, "LidStrapL", GetArchedLidMesh(), goldBand, new Vector3(-0.22f, 0.34f, 0f), new Vector3(0.07f, 0.195f, 0.50f));
            AddPart(root.transform, "LidStrapR", GetArchedLidMesh(), goldBand, new Vector3( 0.22f, 0.34f, 0f), new Vector3(0.07f, 0.195f, 0.50f));

            // Front brass lockplate facing -Z
            AddPart(root.transform, "LockPlate", GetUnitBoxMesh(), lockMat, new Vector3(0f, 0.22f, -0.245f), new Vector3(0.14f, 0.16f, 0.04f));

            // Subtle rotation for natural adventure-map presentation
            root.transform.localRotation = Quaternion.Euler(0f, -16f, 0f);
            CombineStaticParts(root.transform, "TreasureChest");
            return root;
        }

        // =====================================================================
        // 3. SPELL SHRINE (Props/Shrine)
        // =====================================================================
        public static GameObject BuildSpellShrineVisual(Transform parent, Color crystalColor, float groundLocalY = WalkableGroundY)
        {
            GameObject overrideInst = TrySpawnOverridePrefab("Props/Shrine", parent, groundLocalY);
            if (overrideInst != null)
            {
                overrideInst.name = "ShrineVisualRoot";
                return overrideInst;
            }

            GameObject root = new GameObject("ShrineVisualRoot");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0f, groundLocalY, 0f);

            Material stoneBase = GetMaterial("Shrine_StoneBase", new Color(0.42f, 0.43f, 0.47f, 1f), 0.16f, 0f);
            Material stoneTop  = GetMaterial("Shrine_StoneTop", new Color(0.55f, 0.56f, 0.60f, 1f), 0.20f, 0f);
            Material runeBand  = GetMaterial("Shrine_RuneGold", new Color(0.84f, 0.72f, 0.34f, 1f), 0.48f, 0.4f);

            string crystalKey = $"Shrine_Crystal_{ColorUtility.ToHtmlStringRGB(crystalColor)}";
            Material crystalMat = GetMaterial(crystalKey, crystalColor, smoothness: 0.75f, metallic: 0.10f, emission: crystalColor * 1.15f);

            // Stepped circular ancient stone dais
            AddPart(root.transform, "DaisStep1", GetCylinder8Mesh(), stoneBase, new Vector3(0f, 0f, 0f), new Vector3(1.12f, 0.12f, 1.12f));
            AddPart(root.transform, "DaisStep2", GetCylinder8Mesh(), stoneTop,  new Vector3(0f, 0.12f, 0f), new Vector3(0.84f, 0.10f, 0.84f));
            AddPart(root.transform, "DaisPedestal", GetCylinder8Mesh(), stoneBase, new Vector3(0f, 0.22f, 0f), new Vector3(0.32f, 0.22f, 0.32f));
            AddPart(root.transform, "RuneRing", GetCylinder8Mesh(), runeBand, new Vector3(0f, 0.42f, 0f), new Vector3(0.36f, 0.04f, 0.36f));

            // 4 Carved Rune Obelisk Pillars framing the floating crystal
            for (int i = 0; i < 4; i++)
            {
                float angle = (i * 90f + 45f) * Mathf.Deg2Rad;
                Vector3 p = new Vector3(Mathf.Cos(angle) * 0.42f, 0.12f, Mathf.Sin(angle) * 0.42f);
                Quaternion rot = Quaternion.Euler(0f, -(i * 90f + 45f), 0f);
                AddPart(root.transform, $"RunePillar_{i}", GetUnitBoxMesh(), stoneBase, p, new Vector3(0.14f, 0.62f, 0.14f), rot);
                AddPart(root.transform, $"RuneCap_{i}", GetCone8Mesh(), stoneTop, p + new Vector3(0f, 0.62f, 0f), new Vector3(0.16f, 0.14f, 0.16f), rot);
                AddPart(root.transform, $"RuneTrim_{i}", GetUnitBoxMesh(), runeBand, p + new Vector3(0f, 0.44f, 0f), new Vector3(0.16f, 0.045f, 0.16f), rot);
            }

            // Floating Faceted Arcane Crystal with subtle hover & spin
            GameObject crystal = AddPart(root.transform, "ArcaneCrystal", GetOctaCrystalMesh(), crystalMat, new Vector3(0f, 0.88f, 0f), new Vector3(0.30f, 0.46f, 0.30f));
            crystal.AddComponent<ShrineCrystalAnimator>();

            CombineStaticParts(root.transform, "SpellShrine_Base", excludeObj: crystal);
            return root;
        }

        // =====================================================================
        // 4. MINES & SAWMILLS (Props/Mine_<ResourceType>)
        // =====================================================================
        public static GameObject BuildMineVisual(Transform parent, ResourceType mineType, out Renderer flagRenderer, float groundLocalY = WalkableGroundY)
        {
            flagRenderer = null;

            string key = $"Props/Mine_{mineType}";
            GameObject overrideInst = TrySpawnOverridePrefab(key, parent, groundLocalY);
            if (overrideInst != null)
            {
                overrideInst.name = "MineVisualRoot";
                GameObject flagObj = FindOrAttachFlagBanner(overrideInst.transform, new Vector3(0.38f, 0.72f, 0.34f));
                flagRenderer = flagObj != null ? flagObj.GetComponent<Renderer>() : null;
                return overrideInst;
            }

            GameObject root = new GameObject("MineVisualRoot");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0f, groundLocalY, 0f);

            if (mineType == ResourceType.Wood)
            {
                BuildSawmill(root.transform, out flagRenderer);
                CombineStaticParts(root.transform, "Mine_Wood", excludeObj: flagRenderer != null ? flagRenderer.gameObject : null);
            }
            else
            {
                BuildRockPortalMine(root.transform, mineType.ToString(), out flagRenderer);
                CombineStaticParts(root.transform, $"Mine_{mineType}", excludeObj: flagRenderer != null ? flagRenderer.gameObject : null);
            }

            return root;
        }

        private static void BuildSawmill(Transform root, out Renderer flagRenderer)
        {
            Material deckMat   = GetMaterial("Wood_Plank", new Color(0.46f, 0.31f, 0.17f, 1f), 0.12f, 0f);
            Material timberMat = GetMaterial("Wood_Timber", new Color(0.38f, 0.24f, 0.12f, 1f), 0.12f, 0f);
            Material logEndMat = GetMaterial("Wood_CutEnd", new Color(0.76f, 0.60f, 0.38f, 1f), 0.10f, 0f);
            Material roofMat   = GetMaterial("Sawmill_Roof", new Color(0.54f, 0.24f, 0.14f, 1f), 0.16f, 0f);
            Material ironMat   = GetMaterial("Iron_Steel", new Color(0.48f, 0.50f, 0.54f, 1f), 0.45f, 0.60f);

            // Timber base deck
            AddPart(root, "Deck", GetUnitBoxMesh(), deckMat, new Vector3(0f, 0f, 0f), new Vector3(1.06f, 0.08f, 0.96f));

            // 4 Support Posts + Pitched Timber Mill Roof
            Vector2[] posts = { new Vector2(-0.36f, -0.26f), new Vector2(0.36f, -0.26f), new Vector2(-0.36f, 0.30f), new Vector2(0.36f, 0.30f) };
            for (int i = 0; i < posts.Length; i++)
            {
                AddPart(root, $"Post_{i}", GetUnitBoxMesh(), timberMat, new Vector3(posts[i].x, 0.08f, posts[i].y), new Vector3(0.09f, 0.48f, 0.09f));
            }
            AddPart(root, "MillBackWall", GetUnitBoxMesh(), deckMat, new Vector3(0f, 0.08f, 0.30f), new Vector3(0.76f, 0.48f, 0.08f));
            AddPart(root, "MillRoof", GetGableRoofMesh(), roofMat, new Vector3(0f, 0.54f, 0.02f), new Vector3(0.92f, 0.36f, 0.78f));

            // Saw Bench + Circular Blade Accent
            AddPart(root, "SawBench", GetUnitBoxMesh(), timberMat, new Vector3(-0.08f, 0.08f, 0.02f), new Vector3(0.46f, 0.18f, 0.22f));
            AddPart(root, "SawBlade", GetCylinder8Mesh(), ironMat, new Vector3(-0.08f, 0.28f, 0.02f), new Vector3(0.24f, 0.03f, 0.24f), Quaternion.Euler(90f, 0f, 0f));

            // Stacked Cut Timber Logs beside mill
            Vector3[] logPositions =
            {
                new Vector3(0.26f, 0.14f, -0.14f),
                new Vector3(0.40f, 0.14f, -0.14f),
                new Vector3(0.33f, 0.24f, -0.14f)
            };
            for (int i = 0; i < logPositions.Length; i++)
            {
                AddPart(root, $"MillLog_{i}", GetCylinder8Mesh(), timberMat, logPositions[i], new Vector3(0.13f, 0.44f, 0.13f), Quaternion.Euler(90f, 0f, 0f));
                AddPart(root, $"MillLogEnd_{i}", GetCylinder8Mesh(), logEndMat, logPositions[i] + new Vector3(0f, 0f, -0.01f), new Vector3(0.11f, 0.02f, 0.11f), Quaternion.Euler(90f, 0f, 0f));
            }

            // Capture Flagpole & Per-Instance Pennant
            AddPart(root, "FlagPole", GetCylinder8Mesh(), ironMat, new Vector3(-0.42f, 0.08f, -0.36f), new Vector3(0.04f, 1.06f, 0.04f));
            GameObject flagObj = AddPart(root, "FlagTop", GetSwallowtailFlagMesh(), GetMaterial("FlagClothBase", Color.white, 0.16f, 0f), new Vector3(-0.42f, 0.90f, -0.36f), new Vector3(0.40f, 0.20f, 0.035f));
            flagRenderer = flagObj.GetComponent<Renderer>();
        }

        private static void BuildRockPortalMine(Transform root, string mineralKey, out Renderer flagRenderer)
        {
            Material rockMat   = GetMaterial("Mine_Rock", new Color(0.38f, 0.39f, 0.41f, 1f), 0.15f, 0f);
            Material rockDark  = GetMaterial("Mine_RockDark", new Color(0.27f, 0.28f, 0.31f, 1f), 0.14f, 0f);
            Material tunnelMat = GetMaterial("Arch_Dark", new Color(0.07f, 0.07f, 0.09f, 1f), 0.06f, 0f);
            Material timberMat = GetMaterial("Wood_Timber", new Color(0.40f, 0.25f, 0.13f, 1f), 0.12f, 0f);
            Material railMat   = GetMaterial("Iron_Steel", new Color(0.50f, 0.52f, 0.56f, 1f), 0.48f, 0.65f);
            Material veinMat   = GetMineralAccentMaterial(mineralKey);

            // Rocky hillside mound behind portal
            AddPart(root, "MineHillMain", GetFacetedRockMesh(31), rockMat, new Vector3(0f, 0f, 0.18f), new Vector3(1.12f, 0.88f, 0.82f));
            AddPart(root, "MineHillLeft", GetFacetedRockMesh(59), rockDark, new Vector3(-0.34f, 0f, 0.08f), new Vector3(0.58f, 0.60f, 0.58f));
            AddPart(root, "MineHillRight", GetFacetedRockMesh(83), rockDark, new Vector3(0.36f, 0f, 0.12f), new Vector3(0.56f, 0.54f, 0.54f));

            // Heavy Timber-Framed Mine Entrance Arch facing -Z
            AddPart(root, "TunnelOpening", GetUnitBoxMesh(), tunnelMat, new Vector3(0f, 0.02f, -0.14f), new Vector3(0.40f, 0.46f, 0.24f));
            AddPart(root, "ArchPostL", GetUnitBoxMesh(), timberMat, new Vector3(-0.23f, 0f, -0.22f), new Vector3(0.09f, 0.52f, 0.11f));
            AddPart(root, "ArchPostR", GetUnitBoxMesh(), timberMat, new Vector3( 0.23f, 0f, -0.22f), new Vector3(0.09f, 0.52f, 0.11f));
            AddPart(root, "ArchBeam",  GetUnitBoxMesh(), timberMat, new Vector3(0f, 0.48f, -0.22f), new Vector3(0.62f, 0.10f, 0.13f));

            // Wooden Railway Sleepers + Steel Tracks leading out of portal
            for (int i = 0; i < 4; i++)
            {
                float z = -0.22f - (i * 0.12f);
                AddPart(root, $"Tie_{i}", GetUnitBoxMesh(), timberMat, new Vector3(0f, 0f, z), new Vector3(0.32f, 0.025f, 0.045f));
            }
            AddPart(root, "RailL", GetUnitBoxMesh(), railMat, new Vector3(-0.10f, 0.025f, -0.40f), new Vector3(0.025f, 0.025f, 0.46f));
            AddPart(root, "RailR", GetUnitBoxMesh(), railMat, new Vector3( 0.10f, 0.025f, -0.40f), new Vector3(0.025f, 0.025f, 0.46f));

            // Ore Cart resting on tracks filled with color-coded mineral payload
            AddPart(root, "OreCartBody", GetUnitBoxMesh(), timberMat, new Vector3(0f, 0.05f, -0.44f), new Vector3(0.26f, 0.17f, 0.30f));
            AddPart(root, "OreCartRim",  GetUnitBoxMesh(), railMat, new Vector3(0f, 0.21f, -0.44f), new Vector3(0.28f, 0.03f, 0.32f));

            bool isCrystalLike = mineralKey == "Gems" || mineralKey == "Crystal";
            Mesh payloadMesh = isCrystalLike ? GetOctaCrystalMesh() : GetFacetedRockMesh(113);
            AddPart(root, "CartPayload", payloadMesh, veinMat, new Vector3(0f, 0.22f, -0.44f), isCrystalLike ? new Vector3(0.16f, 0.22f, 0.16f) : new Vector3(0.24f, 0.16f, 0.24f));

            // Flanking Color-Coded Mineral Veins / Crystals at portal rocks
            AddPart(root, "VeinL", payloadMesh, veinMat, new Vector3(-0.36f, 0.16f, -0.18f), isCrystalLike ? new Vector3(0.14f, 0.26f, 0.14f) : new Vector3(0.20f, 0.18f, 0.20f), Quaternion.Euler(10f, 20f, 18f));
            AddPart(root, "VeinR", payloadMesh, veinMat, new Vector3( 0.38f, 0.12f, -0.16f), isCrystalLike ? new Vector3(0.13f, 0.22f, 0.13f) : new Vector3(0.18f, 0.16f, 0.18f), Quaternion.Euler(-8f, -35f, -15f));

            // Capture Flagpole & Per-Instance Pennant
            AddPart(root, "FlagPole", GetCylinder8Mesh(), railMat, new Vector3(0.36f, 0.28f, 0.12f), new Vector3(0.04f, 0.92f, 0.04f));
            GameObject flagObj = AddPart(root, "FlagTop", GetSwallowtailFlagMesh(), GetMaterial("FlagClothBase", Color.white, 0.16f, 0f), new Vector3(0.36f, 0.98f, 0.12f), new Vector3(0.40f, 0.20f, 0.035f));
            flagRenderer = flagObj.GetComponent<Renderer>();
        }

        // =====================================================================
        // 5. ADVENTURE DWELLING (Props/Dwelling)
        // Seated at localY = 0.10f - heightOffset so worldY sits cleanly at +0.10f
        // =====================================================================
        public static GameObject BuildDwellingVisual(Transform parent, Faction faction, float groundLocalY)
        {
            GameObject overrideInst = TrySpawnOverridePrefab("Props/Dwelling", parent, groundLocalY);
            if (overrideInst != null)
            {
                overrideInst.name = "DwellingVisualRoot";
                return overrideInst;
            }

            GameObject root = new GameObject("DwellingVisualRoot");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0f, groundLocalY, 0f);

            bool isNecro = faction == Faction.Necropolis;
            Material baseMat  = isNecro ? GetMaterial("Necro_Base", new Color(0.17f, 0.18f, 0.21f, 1f), 0.15f, 0f) : GetMaterial("Haven_Plinth", new Color(0.48f, 0.45f, 0.39f, 1f), 0.12f, 0f);
            Material wallMat  = isNecro ? GetMaterial("Necro_Wall", new Color(0.24f, 0.23f, 0.28f, 1f), 0.18f, 0f) : GetMaterial("Dwelling_Plaster", new Color(0.78f, 0.72f, 0.61f, 1f), 0.14f, 0f);
            Material woodMat  = GetMaterial("Wood_Timber", new Color(0.38f, 0.24f, 0.12f, 1f), 0.12f, 0f);
            Material roofMat  = isNecro
                ? GetMaterial("Dwelling_NecroRoof", new Color(0.14f, 0.30f, 0.25f, 1f), 0.20f, 0.05f)
                : GetMaterial("Dwelling_HavenRoof", new Color(0.66f, 0.25f, 0.15f, 1f), 0.18f, 0f);
            Material doorMat  = GetMaterial("Arch_Dark", new Color(0.10f, 0.08f, 0.07f, 1f), 0.08f, 0f);
            Material crestMat = isNecro
                ? GetMaterial("Necro_CoreGlow", new Color(0.22f, 0.90f, 0.48f, 1f), 0.55f, 0.1f, emission: new Color(0.16f, 0.78f, 0.38f))
                : GetMaterial("Haven_Gold", new Color(0.88f, 0.72f, 0.26f, 1f), 0.55f, 0.55f);

            // Stone courtyard platform
            AddPart(root.transform, "Courtyard", GetCylinder8Mesh(), baseMat, new Vector3(0f, 0f, 0f), new Vector3(1.10f, 0.08f, 1.10f));

            // Main fortified barracks / crypt hall
            AddPart(root.transform, "HallBody", GetUnitBoxMesh(), wallMat, new Vector3(-0.08f, 0.08f, 0.02f), new Vector3(0.68f, 0.46f, 0.58f));
            AddPart(root.transform, "HallBeam", GetUnitBoxMesh(), woodMat, new Vector3(-0.08f, 0.50f, 0.02f), new Vector3(0.72f, 0.06f, 0.62f));
            AddPart(root.transform, "HallRoof", GetGableRoofMesh(), roofMat, new Vector3(-0.08f, 0.54f, 0.02f), new Vector3(0.78f, 0.34f, 0.66f));
            AddPart(root.transform, "Doorway",  GetUnitBoxMesh(), doorMat, new Vector3(-0.08f, 0.08f, -0.27f), new Vector3(0.20f, 0.30f, 0.05f));

            // Flanking watchtower / crypt spire
            AddPart(root.transform, "WatchTower", GetCylinder8Mesh(), wallMat, new Vector3(0.32f, 0.08f, 0.14f), new Vector3(0.30f, 0.72f, 0.30f));
            AddPart(root.transform, "TowerRoof",  GetCone8Mesh(), roofMat, new Vector3(0.32f, 0.80f, 0.14f), new Vector3(0.38f, 0.38f, 0.38f));
            AddPart(root.transform, "CrestAccent", GetOctaCrystalMesh(), crestMat, new Vector3(0.32f, 1.18f, 0.14f), new Vector3(0.08f, 0.12f, 0.08f));

            CombineStaticParts(root.transform, isNecro ? "Dwelling_Necro" : "Dwelling_Haven");
            return root;
        }

        // =====================================================================
        // 6. RESOURCE PILES (Props/Resource_<ResourceType>)
        // =====================================================================
        public static GameObject BuildResourcePileVisual(Transform parent, ResourceType resourceType, float groundLocalY = WalkableGroundY)
        {
            return BuildResourcePileVisualByKey(parent, resourceType.ToString(), groundLocalY);
        }

        public static GameObject BuildResourcePileVisualByKey(Transform parent, string resourceKey, float groundLocalY = WalkableGroundY)
        {
            string path = $"Props/Resource_{resourceKey}";
            GameObject overrideInst = TrySpawnOverridePrefab(path, parent, groundLocalY);
            if (overrideInst != null)
            {
                overrideInst.name = "ResourcePileVisual";
                return overrideInst;
            }

            GameObject root = new GameObject("ResourcePileVisual");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0f, groundLocalY, 0f);

            // Subtle earthen/stone base disc seated cleanly at y = 0 (worldY = +0.10f)
            Material padMat = GetMaterial("Pickup_DirtPad", new Color(0.32f, 0.27f, 0.20f, 1f), 0.10f, 0f);
            AddPart(root.transform, "BasePad", GetCylinder8Mesh(), padMat, new Vector3(0f, 0f, 0f), new Vector3(0.76f, 0.03f, 0.76f));

            switch (resourceKey)
            {
                case "Gold":
                    BuildGoldPile(root.transform);
                    break;
                case "Wood":
                    BuildWoodPile(root.transform);
                    break;
                case "Ore":
                    BuildOrePile(root.transform);
                    break;
                case "Gems":
                    BuildGemsPile(root.transform);
                    break;
                case "Crystal":
                    BuildCrystalPile(root.transform);
                    break;
                case "Sulfur":
                    BuildSulfurPile(root.transform);
                    break;
                case "Mercury":
                    BuildMercuryPile(root.transform);
                    break;
                default:
                    BuildGoldPile(root.transform);
                    break;
            }

            CombineStaticParts(root.transform, $"ResourcePile_{resourceKey}");
            return root;
        }

        // =====================================================================
        // 7. ARTIFACT PEDESTAL (Props/Artifact)
        // =====================================================================
        public static GameObject BuildArtifactVisual(Transform parent, Artifacts.ArtifactRarity rarity, float groundLocalY = WalkableGroundY)
        {
            GameObject overrideInst = TrySpawnOverridePrefab("Props/Artifact", parent, groundLocalY);
            if (overrideInst != null)
            {
                overrideInst.name = "ArtifactVisualRoot";
                return overrideInst;
            }

            GameObject root = new GameObject("ArtifactVisualRoot");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0f, groundLocalY, 0f);

            Material stoneBase = GetMaterial("Art_StoneBase", new Color(0.34f, 0.35f, 0.40f, 1f), 0.18f, 0.05f);
            Material trimGold = GetMaterial("Art_TrimGold", new Color(0.92f, 0.75f, 0.24f, 1f), 0.65f, 0.65f);

            Color glowCol = WorldArtifactPickable.GetRarityColor(rarity);
            Material relicMat = GetMaterial($"Art_Relic_{rarity}", glowCol, 0.85f, 0.25f, emission: glowCol * 1.25f);

            AddPart(root.transform, "BaseRing", GetCylinder8Mesh(), stoneBase, new Vector3(0f, 0f, 0f), new Vector3(0.76f, 0.10f, 0.76f));
            AddPart(root.transform, "Column", GetCylinder8Mesh(), stoneBase, new Vector3(0f, 0.10f, 0f), new Vector3(0.36f, 0.34f, 0.36f));
            AddPart(root.transform, "GoldCollar", GetCylinder8Mesh(), trimGold, new Vector3(0f, 0.42f, 0f), new Vector3(0.46f, 0.06f, 0.46f));

            GameObject relic = AddPart(root.transform, "FloatingRelic", GetOctaCrystalMesh(), relicMat, new Vector3(0f, 0.76f, 0f), new Vector3(0.28f, 0.40f, 0.28f));
            relic.AddComponent<ShrineCrystalAnimator>();

            CombineStaticParts(root.transform, "ArtifactPedestal_Base", excludeObj: relic);
            return root;
        }

        // =====================================================================
        // 8. ADVENTURE LANDMARKS (Campfire, Stat Boosters, Learning Stone, Stables)
        // =====================================================================
        public static GameObject BuildLandmarkVisual(Transform parent, WorldLandmarkType type, float groundLocalY = WalkableGroundY)
        {
            GameObject overrideInst = TrySpawnOverridePrefab($"Props/Landmark_{type}", parent, groundLocalY);
            if (overrideInst != null)
            {
                overrideInst.name = "LandmarkVisualRoot";
                return overrideInst;
            }

            GameObject root = new GameObject("LandmarkVisualRoot");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0f, groundLocalY, 0f);

            GameObject animatedPart = null;

            Material stoneBase = GetMaterial("Landmark_StoneBase", new Color(0.42f, 0.43f, 0.46f, 1f), 0.16f, 0.02f);
            Material stoneLight = GetMaterial("Landmark_StoneLight", new Color(0.66f, 0.64f, 0.58f, 1f), 0.18f, 0.02f);
            Material timberMat = GetMaterial("Wood_Timber", new Color(0.40f, 0.25f, 0.13f, 1f), 0.12f, 0f);
            Material plankMat = GetMaterial("Wood_Plank", new Color(0.52f, 0.35f, 0.19f, 1f), 0.14f, 0f);
            Material ironMat = GetMaterial("Iron_Steel", new Color(0.52f, 0.55f, 0.60f, 1f), 0.50f, 0.65f);
            Material goldMat = GetMaterial("Haven_Gold", new Color(0.90f, 0.74f, 0.24f, 1f), 0.62f, 0.62f);

            switch (type)
            {
                case WorldLandmarkType.Campfire:
                {
                    Material ashMat = GetMaterial("Camp_Ash", new Color(0.18f, 0.16f, 0.15f, 1f), 0.08f, 0f);
                    Material flameMat = GetMaterial("Camp_Flame", new Color(1.00f, 0.52f, 0.12f, 1f), 0.65f, 0f, emission: new Color(1.25f, 0.55f, 0.10f));

                    AddPart(root.transform, "AshBed", GetCylinder8Mesh(), ashMat, new Vector3(0f, 0f, 0f), new Vector3(0.68f, 0.04f, 0.68f));
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 60f * Mathf.Deg2Rad;
                        AddPart(root.transform, $"FireStone_{i}", GetFacetedRockMesh(23 + i * 11), stoneBase,
                            new Vector3(Mathf.Cos(a) * 0.30f, 0.02f, Mathf.Sin(a) * 0.30f), new Vector3(0.14f, 0.10f, 0.14f));
                    }
                    AddPart(root.transform, "LogA", GetCylinder8Mesh(), timberMat, new Vector3(0f, 0.08f, 0f), new Vector3(0.10f, 0.52f, 0.10f), Quaternion.Euler(78f, 25f, 0f));
                    AddPart(root.transform, "LogB", GetCylinder8Mesh(), timberMat, new Vector3(0f, 0.08f, 0f), new Vector3(0.10f, 0.52f, 0.10f), Quaternion.Euler(78f, 115f, 0f));
                    AddPart(root.transform, "LogC", GetCylinder8Mesh(), timberMat, new Vector3(0f, 0.09f, 0f), new Vector3(0.09f, 0.46f, 0.09f), Quaternion.Euler(72f, 205f, 0f));

                    animatedPart = AddPart(root.transform, "CampEmber", GetOctaCrystalMesh(), flameMat, new Vector3(0f, 0.34f, 0f), new Vector3(0.20f, 0.34f, 0.20f));
                    animatedPart.AddComponent<ShrineCrystalAnimator>();
                    break;
                }

                case WorldLandmarkType.MercenaryCamp:
                {
                    Material tentMat = GetMaterial("Merc_Canvas", new Color(0.68f, 0.22f, 0.18f, 1f), 0.14f, 0f);
                    AddPart(root.transform, "CampPad", GetCylinder8Mesh(), stoneBase, new Vector3(0f, 0f, 0f), new Vector3(1.04f, 0.06f, 1.04f));
                    AddPart(root.transform, "TentBody", GetUnitBoxMesh(), tentMat, new Vector3(-0.14f, 0.06f, 0.08f), new Vector3(0.56f, 0.36f, 0.52f));
                    AddPart(root.transform, "TentRoof", GetGableRoofMesh(), tentMat, new Vector3(-0.14f, 0.42f, 0.08f), new Vector3(0.62f, 0.30f, 0.56f));
                    AddPart(root.transform, "RackPostL", GetUnitBoxMesh(), timberMat, new Vector3(0.24f, 0.06f, -0.18f), new Vector3(0.07f, 0.48f, 0.07f));
                    AddPart(root.transform, "RackPostR", GetUnitBoxMesh(), timberMat, new Vector3(0.46f, 0.06f, -0.18f), new Vector3(0.07f, 0.48f, 0.07f));
                    AddPart(root.transform, "SwordA", GetUnitBoxMesh(), ironMat, new Vector3(0.35f, 0.30f, -0.22f), new Vector3(0.06f, 0.52f, 0.03f), Quaternion.Euler(0f, 0f, 32f));
                    AddPart(root.transform, "SwordB", GetUnitBoxMesh(), ironMat, new Vector3(0.35f, 0.30f, -0.22f), new Vector3(0.06f, 0.52f, 0.03f), Quaternion.Euler(0f, 0f, -32f));
                    AddPart(root.transform, "BannerPole", GetCylinder8Mesh(), ironMat, new Vector3(-0.42f, 0.06f, -0.28f), new Vector3(0.04f, 1.04f, 0.04f));
                    AddPart(root.transform, "BannerCloth", GetSwallowtailFlagMesh(), tentMat, new Vector3(-0.42f, 0.88f, -0.28f), new Vector3(0.42f, 0.22f, 0.035f));
                    break;
                }

                case WorldLandmarkType.MarlettoTower:
                {
                    Material roofMat = GetMaterial("Tower_BlueSlate", new Color(0.22f, 0.36f, 0.54f, 1f), 0.22f, 0.12f);
                    AddPart(root.transform, "TowerPlinth", GetCylinder8Mesh(), stoneBase, new Vector3(0f, 0f, 0f), new Vector3(0.96f, 0.12f, 0.96f));
                    AddPart(root.transform, "TowerShaft", GetCylinder8Mesh(), stoneLight, new Vector3(0f, 0.12f, 0f), new Vector3(0.68f, 0.88f, 0.68f));
                    AddPart(root.transform, "TowerParapet", GetCylinder8Mesh(), stoneBase, new Vector3(0f, 0.96f, 0f), new Vector3(0.80f, 0.14f, 0.80f));
                    AddPart(root.transform, "TowerCap", GetCone8Mesh(), roofMat, new Vector3(0f, 1.10f, 0f), new Vector3(0.64f, 0.42f, 0.64f));
                    AddPart(root.transform, "ShieldCrest", GetUnitBoxMesh(), ironMat, new Vector3(0f, 0.52f, -0.36f), new Vector3(0.22f, 0.28f, 0.06f));
                    AddPart(root.transform, "ShieldBoss", GetUnitBoxMesh(), goldMat, new Vector3(0f, 0.62f, -0.39f), new Vector3(0.10f, 0.10f, 0.04f));
                    break;
                }

                case WorldLandmarkType.StarAxis:
                {
                    Material darkMarble = GetMaterial("Star_DarkMarble", new Color(0.18f, 0.19f, 0.26f, 1f), 0.38f, 0.15f);
                    Material starGlow = GetMaterial("Star_GoldGlow", new Color(1.00f, 0.84f, 0.26f, 1f), 0.85f, 0.35f, emission: new Color(1.10f, 0.82f, 0.20f));
                    AddPart(root.transform, "AxisDais", GetCylinder8Mesh(), stoneBase, new Vector3(0f, 0f, 0f), new Vector3(1.02f, 0.10f, 1.02f));
                    AddPart(root.transform, "AxisRing", GetCylinder8Mesh(), goldMat, new Vector3(0f, 0.10f, 0f), new Vector3(0.76f, 0.04f, 0.76f));
                    AddPart(root.transform, "ObeliskShaft", GetUnitBoxMesh(), darkMarble, new Vector3(0f, 0.14f, 0f), new Vector3(0.28f, 0.72f, 0.28f));
                    AddPart(root.transform, "ObeliskCollar", GetUnitBoxMesh(), goldMat, new Vector3(0f, 0.82f, 0f), new Vector3(0.36f, 0.06f, 0.36f));

                    animatedPart = AddPart(root.transform, "StarOrb", GetOctaCrystalMesh(), starGlow, new Vector3(0f, 1.12f, 0f), new Vector3(0.28f, 0.42f, 0.28f));
                    animatedPart.AddComponent<ShrineCrystalAnimator>();
                    break;
                }

                case WorldLandmarkType.GardenOfRevelation:
                {
                    Material mossMat = GetMaterial("Garden_Moss", new Color(0.22f, 0.46f, 0.26f, 1f), 0.16f, 0f);
                    Material bloomGlow = GetMaterial("Garden_TealBloom", new Color(0.32f, 0.94f, 0.78f, 1f), 0.80f, 0.12f, emission: new Color(0.24f, 0.95f, 0.75f));
                    AddPart(root.transform, "GardenLawn", GetCylinder8Mesh(), mossMat, new Vector3(0f, 0f, 0f), new Vector3(1.10f, 0.08f, 1.10f));
                    AddPart(root.transform, "BasinRim", GetCylinder8Mesh(), stoneLight, new Vector3(0f, 0.08f, 0f), new Vector3(0.54f, 0.16f, 0.54f));
                    for (int i = 0; i < 4; i++)
                    {
                        float a = (i * 90f + 45f) * Mathf.Deg2Rad;
                        Vector3 p = new Vector3(Mathf.Cos(a) * 0.40f, 0.08f, Mathf.Sin(a) * 0.40f);
                        AddPart(root.transform, $"GardenPillar_{i}", GetCylinder8Mesh(), stoneLight, p, new Vector3(0.11f, 0.66f, 0.11f));
                        AddPart(root.transform, $"GardenCap_{i}", GetUnitBoxMesh(), goldMat, p + new Vector3(0f, 0.66f, 0f), new Vector3(0.15f, 0.05f, 0.15f));
                    }
                    animatedPart = AddPart(root.transform, "ArcaneBloom", GetOctaCrystalMesh(), bloomGlow, new Vector3(0f, 0.72f, 0f), new Vector3(0.24f, 0.34f, 0.24f));
                    animatedPart.AddComponent<ShrineCrystalAnimator>();
                    break;
                }

                case WorldLandmarkType.LearningStone:
                {
                    Material runeGlow = GetMaterial("Learning_RuneBlue", new Color(0.36f, 0.76f, 1.00f, 1f), 0.75f, 0.15f, emission: new Color(0.30f, 0.72f, 1.15f));
                    AddPart(root.transform, "StoneStep1", GetCylinder8Mesh(), stoneBase, new Vector3(0f, 0f, 0f), new Vector3(1.00f, 0.10f, 1.00f));
                    AddPart(root.transform, "StoneStep2", GetCylinder8Mesh(), stoneLight, new Vector3(0f, 0.10f, 0f), new Vector3(0.72f, 0.08f, 0.72f));
                    AddPart(root.transform, "MonolithSlab", GetUnitBoxMesh(), stoneBase, new Vector3(0f, 0.18f, 0f), new Vector3(0.46f, 0.96f, 0.22f));
                    AddPart(root.transform, "MonolithPeak", GetGableRoofMesh(), stoneLight, new Vector3(0f, 1.14f, 0f), new Vector3(0.48f, 0.22f, 0.24f));
                    AddPart(root.transform, "RuneBand1", GetUnitBoxMesh(), runeGlow, new Vector3(0f, 0.48f, 0f), new Vector3(0.48f, 0.06f, 0.24f));
                    AddPart(root.transform, "RuneBand2", GetUnitBoxMesh(), runeGlow, new Vector3(0f, 0.76f, 0f), new Vector3(0.48f, 0.06f, 0.24f));
                    AddPart(root.transform, "RuneCore", GetUnitBoxMesh(), runeGlow, new Vector3(0f, 0.96f, -0.12f), new Vector3(0.14f, 0.16f, 0.04f));
                    break;
                }

                case WorldLandmarkType.Stables:
                default:
                {
                    Material barnRoof = GetMaterial("Stables_Roof", new Color(0.58f, 0.26f, 0.14f, 1f), 0.16f, 0f);
                    Material hayMat = GetMaterial("Stables_Hay", new Color(0.84f, 0.70f, 0.28f, 1f), 0.10f, 0f);
                    AddPart(root.transform, "StablePad", GetUnitBoxMesh(), plankMat, new Vector3(0f, 0f, 0f), new Vector3(1.12f, 0.06f, 0.96f));
                    AddPart(root.transform, "StableBack", GetUnitBoxMesh(), timberMat, new Vector3(0f, 0.06f, 0.34f), new Vector3(0.92f, 0.56f, 0.10f));
                    AddPart(root.transform, "StableWallL", GetUnitBoxMesh(), timberMat, new Vector3(-0.42f, 0.06f, 0.02f), new Vector3(0.10f, 0.56f, 0.68f));
                    AddPart(root.transform, "StableWallR", GetUnitBoxMesh(), timberMat, new Vector3(0.42f, 0.06f, 0.02f), new Vector3(0.10f, 0.56f, 0.68f));
                    AddPart(root.transform, "StableRoof", GetGableRoofMesh(), barnRoof, new Vector3(0f, 0.60f, 0.04f), new Vector3(1.06f, 0.38f, 0.84f));
                    AddPart(root.transform, "HayBale", GetUnitBoxMesh(), hayMat, new Vector3(-0.20f, 0.06f, 0.10f), new Vector3(0.28f, 0.20f, 0.24f));
                    AddPart(root.transform, "FenceL", GetUnitBoxMesh(), plankMat, new Vector3(-0.44f, 0.06f, -0.36f), new Vector3(0.06f, 0.28f, 0.06f));
                    AddPart(root.transform, "FenceR", GetUnitBoxMesh(), plankMat, new Vector3(0.44f, 0.06f, -0.36f), new Vector3(0.06f, 0.28f, 0.06f));
                    AddPart(root.transform, "CrestSign", GetUnitBoxMesh(), goldMat, new Vector3(0f, 0.72f, -0.39f), new Vector3(0.24f, 0.14f, 0.04f));
                    break;
                }
            }

            CombineStaticParts(root.transform, $"Landmark_{type}", excludeObj: animatedPart);
            return root;
        }

        // =====================================================================
        // 9. WORLD MAP MONSTER STACK CREATURE VISUALS
        // Priority: Custom Non-Placeholder Prefab -> ProceduralCreatureVisualBuilder -> Styled Medieval Fallback
        // =====================================================================
        public static GameObject BuildMonsterVisual(Transform parent, CreatureData creatureData, int count)
        {
            return BuildMonsterVisual(parent, creatureData, count, out _, WalkableGroundY, 205f);
        }

        public static GameObject BuildMonsterVisual(
            Transform parent,
            CreatureData creatureData,
            int count,
            out Bounds visualBoundsInParentSpace,
            float groundLocalY = WalkableGroundY,
            float facingYawDeg = 205f)
        {
            visualBoundsInParentSpace = new Bounds(new Vector3(0f, groundLocalY + 0.45f, 0f), new Vector3(0.85f, 0.90f, 0.85f));

            GameObject root = new GameObject("MonsterVisualRoot");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0f, groundLocalY, 0f);
            root.transform.localRotation = Quaternion.Euler(0f, facingYawDeg, 0f);
            root.transform.localScale = Vector3.one;

            string templateKey = ResolveMonsterTemplateKey(creatureData);
            if (_monsterTemplateCache.TryGetValue(templateKey, out CombinedMonsterTemplate cached) &&
                cached != null && cached.Mesh != null && cached.Materials != null && cached.Materials.Length > 0)
            {
                AttachCombinedMonsterMesh(root, cached);
                visualBoundsInParentSpace = OffsetBounds(cached.CreatureBounds, groundLocalY);
                return root;
            }

            // Build source creature hierarchy in an isolated temporary container at origin for exact local bounds & merging
            GameObject tempSource = new GameObject("TempMonsterSource");
            tempSource.transform.position = Vector3.zero;
            tempSource.transform.rotation = Quaternion.identity;
            tempSource.transform.localScale = Vector3.one;

            bool usedCustomPrefab = false;
            bool hasCustomPrefab = creatureData != null && IsRealCustomCreaturePrefab(creatureData.Prefab);
            if (hasCustomPrefab)
            {
                GameObject prefabInst = UnityEngine.Object.Instantiate(creatureData.Prefab, tempSource.transform);
                prefabInst.name = "MonsterCustomModel";
                prefabInst.transform.localPosition = Vector3.zero;
                prefabInst.transform.localRotation = Quaternion.identity;
                prefabInst.transform.localScale = Vector3.one;
                StripNonVisualComponents(prefabInst);
                usedCustomPrefab = true;
            }
            else if (creatureData != null && ProceduralCreatureVisualBuilder.TryBuildVisual(creatureData, tempSource.transform, out _))
            {
                // Built via shared ProceduralCreatureVisualBuilder (Haven, Necropolis, and future factions)
            }
            else
            {
                BuildStyledWarbandFallback(tempSource.transform, creatureData);
            }

            float targetHeight = ResolveMonsterTargetHeight(creatureData);
            float ringScale = ResolveMonsterRingScale(creatureData);

            // Preserve live SkinnedMeshRenderer / Animator hierarchy for Blender rigged prefabs,
            // or non-readable custom meshes that cannot have vertices read on CPU.
            bool isRigged = usedCustomPrefab && HasRigOrAnimator(tempSource);
            bool canCombine = !isRigged && AreAllStaticMeshesReadable(tempSource);

            if (canCombine)
            {
                CombinedMonsterTemplate built = BuildCombinedMonsterTemplate(templateKey, tempSource, targetHeight, ringScale);
                tempSource.SetActive(false);
                SafeDestroy(tempSource);

                if (built != null && built.Mesh != null && built.Materials != null && built.Materials.Length > 0)
                {
                    _monsterTemplateCache[templateKey] = built;
                    AttachCombinedMonsterMesh(root, built);
                    visualBoundsInParentSpace = OffsetBounds(built.CreatureBounds, groundLocalY);
                    return root;
                }
            }

            // Live rigged / non-readable custom prefab path: mount directly under MonsterVisualRoot with exact bounds grounding
            if (tempSource != null)
            {
                Bounds rawBounds = MeasureHierarchyBoundsAtOrigin(tempSource);
                ComputeMonsterFitTransform(rawBounds, targetHeight, out float uniformScale, out Vector3 fitOffset);

                tempSource.name = "MonsterRiggedModel";
                tempSource.transform.SetParent(root.transform, false);
                tempSource.transform.localPosition = fitOffset;
                tempSource.transform.localRotation = Quaternion.identity;
                tempSource.transform.localScale = Vector3.one * uniformScale;

                ConfigureCreatureRendererShadows(tempSource);
                AttachNeutralBaseRingChild(root.transform, ringScale);

                Vector3 fittedSize = rawBounds.size * uniformScale;
                Vector3 fittedCenter = new Vector3(0f, fittedSize.y * 0.5f, 0f);
                Bounds localCreatureBounds = new Bounds(fittedCenter, new Vector3(
                    Mathf.Max(0.45f, fittedSize.x),
                    Mathf.Max(0.65f, fittedSize.y),
                    Mathf.Max(0.45f, fittedSize.z)));
                visualBoundsInParentSpace = OffsetBounds(localCreatureBounds, groundLocalY);
            }

            return root;
        }

        private static string ResolveMonsterTemplateKey(CreatureData creatureData)
        {
            if (creatureData == null) return "Monster_Fallback_Neutral";
            string safeName = string.IsNullOrEmpty(creatureData.CreatureName) ? "Unit" : creatureData.CreatureName;
            return $"Monster_{creatureData.GetInstanceID()}_{safeName}_{creatureData.Tier}_{creatureData.UpgradeRank}";
        }

        private static float ResolveMonsterTargetHeight(CreatureData creatureData)
        {
            if (creatureData == null) return 0.90f;
            if (creatureData.IsLarge)
            {
                return creatureData.Tier >= 7 ? 1.20f : 1.14f;
            }

            switch (Mathf.Clamp(creatureData.Tier, 1, 7))
            {
                case 1: return 0.84f;
                case 2: return 0.88f;
                case 3: return 0.92f;
                case 4: return 1.00f;
                case 5: return 1.04f;
                case 6: return 1.15f;
                default: return 1.20f;
            }
        }

        private static float ResolveMonsterRingScale(CreatureData creatureData)
        {
            if (creatureData != null && (creatureData.IsLarge || creatureData.Tier >= 6))
            {
                return 0.84f;
            }
            return 0.74f;
        }

        private static bool IsRealCustomCreaturePrefab(GameObject prefab)
        {
            if (prefab == null) return false;
            string pName = prefab.name ?? "";
            if (string.Equals(pName, "TroopPrefab", StringComparison.OrdinalIgnoreCase) ||
                pName.IndexOf("Placeholder", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }

            SkinnedMeshRenderer[] skinned = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (skinned != null && skinned.Length > 0) return true;

            MeshRenderer[] meshRenderers = prefab.GetComponentsInChildren<MeshRenderer>(true);
            if (meshRenderers == null || meshRenderers.Length == 0) return false;

            // Reject single-primitive TroopPrefab / default Cube placeholders
            if (meshRenderers.Length == 1 && prefab.transform.childCount == 0)
            {
                if (prefab.TryGetComponent(out CreatureStack _)) return false;
                if (prefab.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null)
                {
                    string meshName = mf.sharedMesh.name ?? "";
                    if (string.Equals(meshName, "Cube", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(meshName, "Capsule", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(meshName, "Sphere", StringComparison.OrdinalIgnoreCase))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private static void StripNonVisualComponents(GameObject instanceRoot)
        {
            if (instanceRoot == null) return;

            Canvas[] canvases = instanceRoot.GetComponentsInChildren<Canvas>(true);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] == null) continue;
                canvases[i].enabled = false;
                if (canvases[i].gameObject != instanceRoot)
                {
                    canvases[i].gameObject.SetActive(false);
                    SafeDestroy(canvases[i].gameObject);
                }
                else
                {
                    SafeDestroy(canvases[i]);
                }
            }

            MonoBehaviour[] scripts = instanceRoot.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < scripts.Length; i++)
            {
                if (scripts[i] == null) continue;
                scripts[i].enabled = false;
                SafeDestroy(scripts[i]);
            }

            Collider[] cols = instanceRoot.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] == null) continue;
                cols[i].enabled = false;
                SafeDestroy(cols[i]);
            }

            Rigidbody[] bodies = instanceRoot.GetComponentsInChildren<Rigidbody>(true);
            for (int i = 0; i < bodies.Length; i++)
            {
                if (bodies[i] != null) SafeDestroy(bodies[i]);
            }

            Camera[] cams = instanceRoot.GetComponentsInChildren<Camera>(true);
            for (int i = 0; i < cams.Length; i++)
            {
                if (cams[i] != null) SafeDestroy(cams[i]);
            }

            AudioListener[] listeners = instanceRoot.GetComponentsInChildren<AudioListener>(true);
            for (int i = 0; i < listeners.Length; i++)
            {
                if (listeners[i] != null) SafeDestroy(listeners[i]);
            }

            AudioSource[] sources = instanceRoot.GetComponentsInChildren<AudioSource>(true);
            for (int i = 0; i < sources.Length; i++)
            {
                if (sources[i] != null) SafeDestroy(sources[i]);
            }

            Light[] lights = instanceRoot.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null) SafeDestroy(lights[i]);
            }
        }

        private static bool HasRigOrAnimator(GameObject root)
        {
            if (root == null) return false;
            SkinnedMeshRenderer[] skinned = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (skinned != null && skinned.Length > 0) return true;
            Animator[] animators = root.GetComponentsInChildren<Animator>(true);
            return animators != null && animators.Length > 0;
        }

        private static bool AreAllStaticMeshesReadable(GameObject root)
        {
            if (root == null) return false;
            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            if (filters == null || filters.Length == 0) return false;

            int validCount = 0;
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter mf = filters[i];
                if (mf == null || !mf.gameObject.activeInHierarchy) continue;
                if (!mf.TryGetComponent(out MeshRenderer mr) || !mr.enabled) continue;
                if (mf.sharedMesh == null) continue;
                if (!mf.sharedMesh.isReadable) return false;
                validCount++;
            }
            return validCount > 0;
        }

        private static void ComputeMonsterFitTransform(Bounds rawBounds, float targetHeight, out float uniformScale, out Vector3 fitOffset)
        {
            float rawH = Mathf.Max(0.05f, rawBounds.size.y);
            float scale = targetHeight / rawH;

            float maxHoriz = Mathf.Max(rawBounds.size.x, rawBounds.size.z);
            if (maxHoriz > 0.001f && maxHoriz * scale > 1.02f)
            {
                scale = 1.02f / maxHoriz;
            }

            uniformScale = Mathf.Clamp(scale, 0.05f, 8.0f);
            fitOffset = new Vector3(
                -rawBounds.center.x * uniformScale,
                -rawBounds.min.y * uniformScale,
                -rawBounds.center.z * uniformScale
            );
        }

        private static CombinedMonsterTemplate BuildCombinedMonsterTemplate(string cacheKey, GameObject sourceRoot, float targetHeight, float ringScale)
        {
            MeshFilter[] filters = sourceRoot.GetComponentsInChildren<MeshFilter>(true);
            if (filters == null || filters.Length == 0) return null;

            Matrix4x4 worldToSource = sourceRoot.transform.worldToLocalMatrix;

            // Pass 1: Measure exact vertex bounds in sourceRoot local space
            Bounds rawBounds = new Bounds();
            bool hasBounds = false;
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter mf = filters[i];
                if (mf == null || !mf.gameObject.activeInHierarchy) continue;
                if (!mf.TryGetComponent(out MeshRenderer mr) || !mr.enabled) continue;
                Mesh src = mf.sharedMesh;
                if (src == null || !src.isReadable) continue;

                Matrix4x4 m = worldToSource * mf.transform.localToWorldMatrix;
                Vector3[] sv = src.vertices;
                for (int v = 0; v < sv.Length; v++)
                {
                    Vector3 pt = m.MultiplyPoint3x4(sv[v]);
                    if (!hasBounds)
                    {
                        rawBounds = new Bounds(pt, Vector3.zero);
                        hasBounds = true;
                    }
                    else
                    {
                        rawBounds.Encapsulate(pt);
                    }
                }
            }

            if (!hasBounds) return null;

            ComputeMonsterFitTransform(rawBounds, targetHeight, out float uniformScale, out Vector3 fitOffset);
            Matrix4x4 fitMatrix = Matrix4x4.TRS(fitOffset, Quaternion.identity, Vector3.one * uniformScale);

            List<Material> materials = new List<Material>(12);
            List<List<int>> subTris = new List<List<int>>(12);
            List<Vector3> verts = new List<Vector3>(512);
            List<Vector3> norms = new List<Vector3>(512);
            List<Vector2> uvs = new List<Vector2>(512);

            Bounds creatureBounds = new Bounds();
            bool hasCreatureBounds = false;

            // Pass 2: Bake all static creature submeshes into one scaled, ground-flush multi-submesh Mesh
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter mf = filters[i];
                if (mf == null || !mf.gameObject.activeInHierarchy) continue;
                if (!mf.TryGetComponent(out MeshRenderer mr) || !mr.enabled) continue;
                Mesh src = mf.sharedMesh;
                if (src == null || !src.isReadable) continue;

                Material[] partMats = mr.sharedMaterials;
                if (partMats == null || partMats.Length == 0) continue;

                Matrix4x4 matLocal = fitMatrix * (worldToSource * mf.transform.localToWorldMatrix);
                Matrix4x4 normMatrix = matLocal.inverse.transpose;
                bool flipWinding = matLocal.determinant < 0f;

                Vector3[] srcVerts = src.vertices;
                Vector3[] srcNorms = src.normals;
                Vector2[] srcUvs = src.uv;
                int baseVert = verts.Count;

                for (int v = 0; v < srcVerts.Length; v++)
                {
                    Vector3 pt = matLocal.MultiplyPoint3x4(srcVerts[v]);
                    verts.Add(pt);
                    if (!hasCreatureBounds)
                    {
                        creatureBounds = new Bounds(pt, Vector3.zero);
                        hasCreatureBounds = true;
                    }
                    else
                    {
                        creatureBounds.Encapsulate(pt);
                    }

                    Vector3 n = (srcNorms != null && v < srcNorms.Length) ? srcNorms[v] : Vector3.up;
                    norms.Add(normMatrix.MultiplyVector(n).normalized);

                    Vector2 uv = (srcUvs != null && v < srcUvs.Length) ? srcUvs[v] : Vector2.zero;
                    uvs.Add(uv);
                }

                int subCount = Mathf.Max(1, src.subMeshCount);
                for (int s = 0; s < subCount; s++)
                {
                    Material subMat = partMats[Mathf.Min(s, partMats.Length - 1)];
                    if (subMat == null) continue;

                    int matIdx = FindOrAddMaterialSlot(materials, subTris, subMat);
                    int[] tris = src.GetTriangles(s);
                    List<int> dstTris = subTris[matIdx];
                    if (flipWinding)
                    {
                        for (int t = 0; t + 2 < tris.Length; t += 3)
                        {
                            dstTris.Add(baseVert + tris[t]);
                            dstTris.Add(baseVert + tris[t + 2]);
                            dstTris.Add(baseVert + tris[t + 1]);
                        }
                    }
                    else
                    {
                        for (int t = 0; t < tris.Length; t++)
                        {
                            dstTris.Add(baseVert + tris[t]);
                        }
                    }
                }
            }

            if (verts.Count == 0 || materials.Count == 0 || !hasCreatureBounds) return null;

            // Pass 3: Append subtle crimson neutral ground ring at y = +0.02f into the same single MeshRenderer
            Mesh ringMesh = WorldHero.GetSharedHollowTeamRingMesh();
            if (ringMesh != null && ringMesh.isReadable)
            {
                Material neutralRingMat = GetNeutralMonsterRingMaterial();
                int ringMatIdx = FindOrAddMaterialSlot(materials, subTris, neutralRingMat);

                Matrix4x4 ringMat = Matrix4x4.TRS(
                    new Vector3(0f, 0.02f, 0f),
                    Quaternion.identity,
                    new Vector3(ringScale, 0.70f, ringScale));

                Vector3[] rv = ringMesh.vertices;
                Vector3[] rn = ringMesh.normals;
                int[] rt = ringMesh.triangles;
                int ringBase = verts.Count;

                for (int v = 0; v < rv.Length; v++)
                {
                    verts.Add(ringMat.MultiplyPoint3x4(rv[v]));
                    norms.Add((rn != null && v < rn.Length) ? rn[v] : Vector3.up);
                    uvs.Add(Vector2.zero);
                }

                List<int> dstRing = subTris[ringMatIdx];
                for (int t = 0; t < rt.Length; t++)
                {
                    dstRing.Add(ringBase + rt[t]);
                }
            }

            Mesh combined = new Mesh { name = $"Mesh_CombinedMonster_{cacheKey}" };
            if (verts.Count > 65535)
            {
                combined.indexFormat = IndexFormat.UInt32;
            }
            combined.SetVertices(verts);
            combined.SetNormals(norms);
            combined.SetUVs(0, uvs);
            combined.subMeshCount = materials.Count;
            for (int m = 0; m < materials.Count; m++)
            {
                combined.SetTriangles(subTris[m], m);
            }
            combined.RecalculateBounds();

            return new CombinedMonsterTemplate
            {
                Mesh = combined,
                Materials = materials.ToArray(),
                CreatureBounds = creatureBounds
            };
        }

        private static int FindOrAddMaterialSlot(List<Material> materials, List<List<int>> subTris, Material mat)
        {
            for (int m = 0; m < materials.Count; m++)
            {
                if (ReferenceEquals(materials[m], mat)) return m;
            }
            materials.Add(mat);
            subTris.Add(new List<int>(128));
            return materials.Count - 1;
        }

        private static Material GetNeutralMonsterRingMaterial()
        {
            return GetMaterial(
                "Monster_NeutralCrimsonRing",
                new Color(0.86f, 0.16f, 0.14f, 1f),
                smoothness: 0.25f,
                metallic: 0.05f,
                emission: new Color(0.68f, 0.10f, 0.09f));
        }

        private static void AttachCombinedMonsterMesh(GameObject root, CombinedMonsterTemplate template)
        {
            if (!root.TryGetComponent(out MeshFilter rootMf))
            {
                rootMf = root.AddComponent<MeshFilter>();
            }
            rootMf.sharedMesh = template.Mesh;

            if (!root.TryGetComponent(out MeshRenderer rootMr))
            {
                rootMr = root.AddComponent<MeshRenderer>();
            }
            rootMr.sharedMaterials = template.Materials;
            rootMr.shadowCastingMode = ShadowCastingMode.On;
            rootMr.receiveShadows = true;
        }

        private static void AttachNeutralBaseRingChild(Transform parent, float ringScale)
        {
            GameObject ringObj = new GameObject("NeutralBaseRing");
            ringObj.transform.SetParent(parent, false);
            ringObj.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            ringObj.transform.localRotation = Quaternion.identity;
            ringObj.transform.localScale = new Vector3(ringScale, 0.70f, ringScale);

            MeshFilter mf = ringObj.AddComponent<MeshFilter>();
            mf.sharedMesh = WorldHero.GetSharedHollowTeamRingMesh();

            MeshRenderer mr = ringObj.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetNeutralMonsterRingMaterial();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static void ConfigureCreatureRendererShadows(GameObject root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                renderers[i].shadowCastingMode = ShadowCastingMode.On;
                renderers[i].receiveShadows = true;
            }
        }

        private static Bounds MeasureHierarchyBoundsAtOrigin(GameObject root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            Bounds combined = new Bounds();
            bool hasBounds = false;

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || !r.enabled || r is ParticleSystemRenderer) continue;

                if (r is SkinnedMeshRenderer smr)
                {
                    bool prevOffscreen = smr.updateWhenOffscreen;
                    smr.updateWhenOffscreen = true;
                    Bounds rb = smr.bounds;
                    smr.updateWhenOffscreen = prevOffscreen;
                    if (!hasBounds) { combined = rb; hasBounds = true; }
                    else combined.Encapsulate(rb);
                }
                else
                {
                    Bounds rb = r.bounds;
                    if (!hasBounds) { combined = rb; hasBounds = true; }
                    else combined.Encapsulate(rb);
                }
            }

            if (!hasBounds)
            {
                return new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(0.6f, 1.0f, 0.6f));
            }
            return combined;
        }

        private static Bounds OffsetBounds(Bounds localBounds, float groundLocalY)
        {
            return new Bounds(
                new Vector3(0f, localBounds.center.y + groundLocalY, 0f),
                localBounds.size);
        }

        /// <summary>
        /// Clean dark-medieval guarded warband statue & banner fallback for factions
        /// without a custom prefab or ProceduralCreatureVisualBuilder silhouette yet.
        /// </summary>
        private static void BuildStyledWarbandFallback(Transform root, CreatureData creatureData)
        {
            Color accent = new Color(0.76f, 0.16f, 0.16f, 1f);
            string facKey = "Neutral";
            if (creatureData != null)
            {
                facKey = creatureData.FactionType.ToString();
                switch (creatureData.FactionType)
                {
                    case Faction.Haven: accent = new Color(0.88f, 0.72f, 0.24f, 1f); break;
                    case Faction.Inferno: accent = new Color(0.90f, 0.24f, 0.12f, 1f); break;
                    case Faction.Necropolis: accent = new Color(0.26f, 0.80f, 0.44f, 1f); break;
                    case Faction.Academy: accent = new Color(0.24f, 0.68f, 0.90f, 1f); break;
                    case Faction.Sylvan: accent = new Color(0.26f, 0.74f, 0.30f, 1f); break;
                    case Faction.Dungeon: accent = new Color(0.56f, 0.24f, 0.76f, 1f); break;
                    case Faction.Fortress: accent = new Color(0.84f, 0.44f, 0.16f, 1f); break;
                    case Faction.Stronghold: accent = new Color(0.76f, 0.38f, 0.18f, 1f); break;
                }
            }

            Material stoneBase = GetMaterial("Warband_Stone", new Color(0.26f, 0.26f, 0.29f, 1f), 0.18f, 0.05f);
            Material darkIron = GetMaterial("Warband_DarkIron", new Color(0.22f, 0.23f, 0.27f, 1f), 0.48f, 0.62f);
            Material steelMat = GetMaterial("Warband_Steel", new Color(0.62f, 0.66f, 0.72f, 1f), 0.56f, 0.64f);
            Material accentMat = GetMaterial($"Warband_Accent_{facKey}", accent, 0.32f, 0.14f);

            // Sculpted dark-iron guardian bust + shield + war standard (bottom anchored at y = 0)
            AddPart(root, "Pedestal", GetCylinder8Mesh(), stoneBase, new Vector3(0f, 0f, 0f), new Vector3(0.54f, 0.10f, 0.54f));
            AddPart(root, "Greaves", GetCylinder8Mesh(), darkIron, new Vector3(0f, 0.10f, 0f), new Vector3(0.30f, 0.30f, 0.26f));
            AddPart(root, "Cuirass", GetUnitBoxMesh(), darkIron, new Vector3(0f, 0.40f, 0f), new Vector3(0.38f, 0.34f, 0.24f));
            AddPart(root, "PauldronL", GetCylinder8Mesh(), steelMat, new Vector3(-0.22f, 0.62f, 0f), new Vector3(0.16f, 0.14f, 0.16f));
            AddPart(root, "PauldronR", GetCylinder8Mesh(), steelMat, new Vector3(0.22f, 0.62f, 0f), new Vector3(0.16f, 0.14f, 0.16f));
            AddPart(root, "Helm", GetCylinder8Mesh(), steelMat, new Vector3(0f, 0.74f, 0f), new Vector3(0.20f, 0.20f, 0.20f));
            AddPart(root, "HelmCrest", GetCone8Mesh(), accentMat, new Vector3(0f, 0.92f, 0f), new Vector3(0.12f, 0.16f, 0.22f));
            AddPart(root, "Shield", GetUnitBoxMesh(), accentMat, new Vector3(-0.22f, 0.36f, 0.14f), new Vector3(0.24f, 0.36f, 0.06f), Quaternion.Euler(0f, -18f, 0f));
            AddPart(root, "HalberdShaft", GetCylinder8Mesh(), darkIron, new Vector3(0.24f, 0.12f, 0.08f), new Vector3(0.04f, 0.98f, 0.04f));
            AddPart(root, "HalberdBlade", GetCone8Mesh(), steelMat, new Vector3(0.24f, 1.06f, 0.12f), new Vector3(0.12f, 0.24f, 0.12f));
            AddPart(root, "WarPennant", GetSwallowtailFlagMesh(), accentMat, new Vector3(0.24f, 0.90f, 0.06f), new Vector3(0.34f, 0.20f, 0.03f));
        }

        /// <summary>
        /// Combines all static child MeshFilters under root (skipping excludeObj and animated children)
        /// into a single shared multi-submesh MeshRenderer, cutting world landmark draw calls by ~85%.
        /// </summary>
        private static void CombineStaticParts(Transform root, string cacheKey, GameObject excludeObj = null)
        {
            if (root == null) return;

            List<GameObject> staticParts = new List<GameObject>(root.childCount);
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child == null) continue;
                GameObject go = child.gameObject;
                if (excludeObj != null && go == excludeObj) continue;
                if (go.TryGetComponent(out ShrineCrystalAnimator _)) continue;
                if (!go.TryGetComponent(out MeshFilter partMf) || partMf.sharedMesh == null || !partMf.sharedMesh.isReadable) continue;
                if (!go.TryGetComponent(out MeshRenderer partMr) || partMr.sharedMaterial == null) continue;
                staticParts.Add(go);
            }

            if (staticParts.Count <= 1) return;

            if (!_combinedTemplateCache.TryGetValue(cacheKey, out CombinedVisualTemplate template) ||
                template == null || template.Mesh == null)
            {
                template = BuildCombinedTemplate(cacheKey, staticParts);
                if (template != null)
                {
                    _combinedTemplateCache[cacheKey] = template;
                }
            }

            if (template == null || template.Mesh == null || template.Materials == null || template.Materials.Length == 0) return;

            for (int i = 0; i < staticParts.Count; i++)
            {
                GameObject part = staticParts[i];
                if (part == null) continue;
                part.SetActive(false);
                part.transform.SetParent(null, false);
                SafeDestroy(part);
            }

            if (!root.gameObject.TryGetComponent(out MeshFilter rootMf))
            {
                rootMf = root.gameObject.AddComponent<MeshFilter>();
            }
            rootMf.sharedMesh = template.Mesh;

            if (!root.gameObject.TryGetComponent(out MeshRenderer rootMr))
            {
                rootMr = root.gameObject.AddComponent<MeshRenderer>();
            }
            rootMr.sharedMaterials = template.Materials;
            rootMr.shadowCastingMode = ShadowCastingMode.On;
            rootMr.receiveShadows = true;
        }

        private static CombinedVisualTemplate BuildCombinedTemplate(string cacheKey, List<GameObject> parts)
        {
            List<Material> materials = new List<Material>(8);
            List<List<int>> subTris = new List<List<int>>(8);
            List<Vector3> verts = new List<Vector3>(256);
            List<Vector3> norms = new List<Vector3>(256);

            for (int i = 0; i < parts.Count; i++)
            {
                GameObject part = parts[i];
                if (part == null) continue;
                if (!part.TryGetComponent(out MeshFilter mf) || !part.TryGetComponent(out MeshRenderer mr)) continue;
                if (mf.sharedMesh == null || !mf.sharedMesh.isReadable || mr.sharedMaterial == null) continue;

                Mesh src = mf.sharedMesh;
                Material mat = mr.sharedMaterial;

                int matIdx = -1;
                for (int m = 0; m < materials.Count; m++)
                {
                    if (ReferenceEquals(materials[m], mat))
                    {
                        matIdx = m;
                        break;
                    }
                }
                if (matIdx < 0)
                {
                    matIdx = materials.Count;
                    materials.Add(mat);
                    subTris.Add(new List<int>(128));
                }

                Matrix4x4 localMatrix = Matrix4x4.TRS(part.transform.localPosition, part.transform.localRotation, part.transform.localScale);
                Matrix4x4 normalMatrix = localMatrix.inverse.transpose;

                Vector3[] srcVerts = src.vertices;
                Vector3[] srcNorms = src.normals;
                int[] srcTris = src.triangles;
                int baseVert = verts.Count;

                for (int v = 0; v < srcVerts.Length; v++)
                {
                    verts.Add(localMatrix.MultiplyPoint3x4(srcVerts[v]));
                    Vector3 n = (srcNorms != null && v < srcNorms.Length) ? srcNorms[v] : Vector3.up;
                    norms.Add(normalMatrix.MultiplyVector(n).normalized);
                }

                List<int> targetTris = subTris[matIdx];
                for (int t = 0; t < srcTris.Length; t++)
                {
                    targetTris.Add(baseVert + srcTris[t]);
                }
            }

            if (verts.Count == 0 || materials.Count == 0) return null;

            Mesh combined = new Mesh { name = $"Mesh_CombinedProp_{cacheKey}" };
            combined.SetVertices(verts);
            combined.SetNormals(norms);
            combined.subMeshCount = materials.Count;
            for (int m = 0; m < materials.Count; m++)
            {
                combined.SetTriangles(subTris[m], m);
            }
            combined.RecalculateBounds();

            return new CombinedVisualTemplate
            {
                Mesh = combined,
                Materials = materials.ToArray()
            };
        }

        private static void BuildGoldPile(Transform root)
        {
            Material goldBar  = GetMaterial("Res_GoldBar", new Color(0.96f, 0.78f, 0.18f, 1f), 0.72f, 0.80f, emission: new Color(0.18f, 0.13f, 0.02f));
            Material goldCoin = GetMaterial("Res_GoldCoin", new Color(0.99f, 0.85f, 0.28f, 1f), 0.68f, 0.75f);

            // Pyramid stack of 3 gleaming gold bars
            AddPart(root, "GoldBar1", GetUnitBoxMesh(), goldBar, new Vector3(-0.12f, 0.03f,  0.04f), new Vector3(0.20f, 0.10f, 0.34f), Quaternion.Euler(0f, 14f, 0f));
            AddPart(root, "GoldBar2", GetUnitBoxMesh(), goldBar, new Vector3( 0.12f, 0.03f,  0.02f), new Vector3(0.20f, 0.10f, 0.34f), Quaternion.Euler(0f, -10f, 0f));
            AddPart(root, "GoldBar3", GetUnitBoxMesh(), goldBar, new Vector3( 0.00f, 0.13f,  0.03f), new Vector3(0.20f, 0.10f, 0.34f), Quaternion.Euler(0f, 4f, 0f));

            // Flanking golden coin stacks
            AddPart(root, "CoinStack1", GetCylinder8Mesh(), goldCoin, new Vector3(-0.22f, 0.03f, -0.18f), new Vector3(0.16f, 0.11f, 0.16f));
            AddPart(root, "CoinStack2", GetCylinder8Mesh(), goldCoin, new Vector3( 0.20f, 0.03f, -0.16f), new Vector3(0.15f, 0.08f, 0.15f));
            AddPart(root, "CoinStack3", GetCylinder8Mesh(), goldCoin, new Vector3( 0.02f, 0.03f, -0.22f), new Vector3(0.14f, 0.06f, 0.14f));
        }

        private static void BuildWoodPile(Transform root)
        {
            Material barkMat = GetMaterial("Wood_Timber", new Color(0.40f, 0.24f, 0.12f, 1f), 0.12f, 0f);
            Material endMat  = GetMaterial("Wood_CutEnd", new Color(0.78f, 0.62f, 0.38f, 1f), 0.10f, 0f);
            Material strapMat = GetMaterial("Leather_Strap", new Color(0.18f, 0.13f, 0.09f, 1f), 0.15f, 0f);

            // Bound pyramid of 5 cut timber logs
            Vector3[] logs =
            {
                new Vector3(-0.18f, 0.10f, -0.26f),
                new Vector3( 0.00f, 0.10f, -0.26f),
                new Vector3( 0.18f, 0.10f, -0.26f),
                new Vector3(-0.09f, 0.24f, -0.26f),
                new Vector3( 0.09f, 0.24f, -0.26f)
            };
            for (int i = 0; i < logs.Length; i++)
            {
                AddPart(root, $"Log_{i}", GetCylinder8Mesh(), barkMat, logs[i], new Vector3(0.16f, 0.54f, 0.16f), Quaternion.Euler(90f, 0f, 0f));
                AddPart(root, $"LogEndF_{i}", GetCylinder8Mesh(), endMat, logs[i] + new Vector3(0f, 0f, -0.005f), new Vector3(0.13f, 0.015f, 0.13f), Quaternion.Euler(90f, 0f, 0f));
                AddPart(root, $"LogEndB_{i}", GetCylinder8Mesh(), endMat, logs[i] + new Vector3(0f, 0f, 0.535f), new Vector3(0.13f, 0.015f, 0.13f), Quaternion.Euler(90f, 0f, 0f));
            }
            AddPart(root, "StrapF", GetUnitBoxMesh(), strapMat, new Vector3(0f, 0.04f, -0.10f), new Vector3(0.56f, 0.26f, 0.04f));
            AddPart(root, "StrapB", GetUnitBoxMesh(), strapMat, new Vector3(0f, 0.04f,  0.12f), new Vector3(0.56f, 0.26f, 0.04f));
        }

        private static void BuildOrePile(Transform root)
        {
            Material oreDark  = GetMaterial("Res_OreDark", new Color(0.32f, 0.35f, 0.40f, 1f), 0.32f, 0.42f);
            Material oreLight = GetMaterial("Res_OreSteel", new Color(0.50f, 0.54f, 0.60f, 1f), 0.44f, 0.55f);

            AddPart(root, "OreChunk1", GetFacetedRockMesh(19), oreDark,  new Vector3(-0.12f, 0.02f,  0.04f), new Vector3(0.42f, 0.34f, 0.38f), Quaternion.Euler(0f, 18f, 0f));
            AddPart(root, "OreChunk2", GetFacetedRockMesh(43), oreLight, new Vector3( 0.16f, 0.02f, -0.06f), new Vector3(0.34f, 0.28f, 0.32f), Quaternion.Euler(0f, 74f, 0f));
            AddPart(root, "OreChunk3", GetFacetedRockMesh(67), oreLight, new Vector3( 0.02f, 0.14f,  0.06f), new Vector3(0.28f, 0.24f, 0.26f), Quaternion.Euler(12f, 140f, 8f));
            AddPart(root, "OreChunk4", GetFacetedRockMesh(97), oreDark,  new Vector3(-0.14f, 0.02f, -0.18f), new Vector3(0.22f, 0.17f, 0.22f), Quaternion.Euler(0f, -45f, 0f));
        }

        private static void BuildGemsPile(Transform root)
        {
            Material rubyMat    = GetMaterial("Res_GemRuby", new Color(0.92f, 0.16f, 0.28f, 1f), 0.78f, 0.15f, emission: new Color(0.50f, 0.06f, 0.12f));
            Material emeraldMat = GetMaterial("Res_GemEmerald", new Color(0.14f, 0.86f, 0.42f, 1f), 0.78f, 0.15f, emission: new Color(0.06f, 0.46f, 0.18f));
            Material cyanMat    = GetMaterial("Res_GemCyan", new Color(0.18f, 0.88f, 0.96f, 1f), 0.80f, 0.15f, emission: new Color(0.08f, 0.48f, 0.56f));

            AddPart(root, "GemCenter", GetOctaCrystalMesh(), cyanMat,    new Vector3( 0.00f, 0.24f,  0.00f), new Vector3(0.24f, 0.44f, 0.24f), Quaternion.Euler(4f, 20f, -6f));
            AddPart(root, "GemRuby",   GetOctaCrystalMesh(), rubyMat,    new Vector3(-0.18f, 0.18f, -0.06f), new Vector3(0.19f, 0.34f, 0.19f), Quaternion.Euler(14f, -30f, 22f));
            AddPart(root, "GemEmer",   GetOctaCrystalMesh(), emeraldMat, new Vector3( 0.18f, 0.18f,  0.05f), new Vector3(0.18f, 0.32f, 0.18f), Quaternion.Euler(-12f, 45f, -24f));
            AddPart(root, "GemSmall",  GetOctaCrystalMesh(), rubyMat,    new Vector3( 0.06f, 0.14f, -0.18f), new Vector3(0.14f, 0.24f, 0.14f), Quaternion.Euler(20f, 15f, -14f));
        }

        private static void BuildCrystalPile(Transform root)
        {
            Material azureMat  = GetMaterial("Res_CrystalAzure", new Color(0.32f, 0.62f, 0.98f, 1f), 0.82f, 0.15f, emission: new Color(0.14f, 0.32f, 0.62f));
            Material violetMat = GetMaterial("Res_CrystalViolet", new Color(0.64f, 0.36f, 0.96f, 1f), 0.82f, 0.15f, emission: new Color(0.28f, 0.14f, 0.54f));

            AddPart(root, "QuartzTall", GetOctaCrystalMesh(), azureMat,  new Vector3(0f, 0.28f, 0f), new Vector3(0.22f, 0.54f, 0.22f));
            AddPart(root, "QuartzL",    GetOctaCrystalMesh(), violetMat, new Vector3(-0.16f, 0.20f, -0.06f), new Vector3(0.16f, 0.38f, 0.16f), Quaternion.Euler(12f, 10f, 24f));
            AddPart(root, "QuartzR",    GetOctaCrystalMesh(), azureMat,  new Vector3( 0.16f, 0.18f,  0.08f), new Vector3(0.15f, 0.34f, 0.15f), Quaternion.Euler(-14f, -20f, -22f));
        }

        private static void BuildSulfurPile(Transform root)
        {
            Material sulfurBright = GetMaterial("Res_SulfurBright", new Color(0.95f, 0.78f, 0.16f, 1f), 0.20f, 0f, emission: new Color(0.14f, 0.10f, 0.01f));
            Material sulfurAmber  = GetMaterial("Res_SulfurAmber", new Color(0.80f, 0.56f, 0.10f, 1f), 0.16f, 0f);

            AddPart(root, "SulfurMound1", GetFacetedRockMesh(131), sulfurBright, new Vector3(-0.08f, 0.02f,  0.02f), new Vector3(0.42f, 0.32f, 0.38f));
            AddPart(root, "SulfurMound2", GetFacetedRockMesh(157), sulfurAmber,  new Vector3( 0.16f, 0.02f, -0.08f), new Vector3(0.32f, 0.24f, 0.30f));
            AddPart(root, "SulfurMound3", GetFacetedRockMesh(181), sulfurBright, new Vector3( 0.04f, 0.14f,  0.06f), new Vector3(0.24f, 0.20f, 0.24f));
        }

        private static void BuildMercuryPile(Transform root)
        {
            Material bronzeMat = GetMaterial("Res_MercuryBronze", new Color(0.68f, 0.52f, 0.26f, 1f), 0.58f, 0.65f);
            Material liquidMat = GetMaterial("Res_MercuryLiquid", new Color(0.72f, 0.88f, 0.98f, 1f), 0.88f, 0.50f, emission: new Color(0.22f, 0.34f, 0.45f));

            Vector2[] flasks = { new Vector2(-0.14f, 0.04f), new Vector2(0.14f, -0.04f), new Vector2(0.02f, -0.14f) };
            float[] scales = { 1.0f, 0.86f, 0.74f };
            for (int i = 0; i < flasks.Length; i++)
            {
                float sc = scales[i];
                Vector3 p = new Vector3(flasks[i].x, 0.03f, flasks[i].y);
                AddPart(root, $"FlaskBody_{i}", GetCylinder8Mesh(), liquidMat, p, new Vector3(0.22f * sc, 0.24f * sc, 0.22f * sc));
                AddPart(root, $"FlaskNeck_{i}", GetCylinder8Mesh(), bronzeMat, p + new Vector3(0f, 0.24f * sc, 0f), new Vector3(0.10f * sc, 0.10f * sc, 0.10f * sc));
                AddPart(root, $"FlaskRing_{i}", GetCylinder8Mesh(), bronzeMat, p + new Vector3(0f, 0.21f * sc, 0f), new Vector3(0.24f * sc, 0.04f * sc, 0.24f * sc));
            }
        }

        private static Material GetMineralAccentMaterial(string mineralKey)
        {
            switch (mineralKey)
            {
                case "Gold":    return GetMaterial("Res_GoldBar", new Color(0.96f, 0.78f, 0.18f, 1f), 0.72f, 0.80f, emission: new Color(0.18f, 0.13f, 0.02f));
                case "Gems":    return GetMaterial("Res_GemCyan", new Color(0.18f, 0.88f, 0.96f, 1f), 0.80f, 0.15f, emission: new Color(0.08f, 0.48f, 0.56f));
                case "Crystal": return GetMaterial("Res_CrystalAzure", new Color(0.32f, 0.62f, 0.98f, 1f), 0.82f, 0.15f, emission: new Color(0.14f, 0.32f, 0.62f));
                case "Sulfur":  return GetMaterial("Res_SulfurBright", new Color(0.95f, 0.78f, 0.16f, 1f), 0.20f, 0f);
                case "Mercury": return GetMaterial("Res_MercuryLiquid", new Color(0.72f, 0.88f, 0.98f, 1f), 0.88f, 0.50f, emission: new Color(0.22f, 0.34f, 0.45f));
                default:        return GetMaterial("Res_OreSteel", new Color(0.50f, 0.54f, 0.60f, 1f), 0.44f, 0.55f);
            }
        }

        // =====================================================================
        // OVERRIDE PREFAB HOOK & PART INSTANTIATION
        // =====================================================================
        private static GameObject TrySpawnOverridePrefab(string resourcePath, Transform parent, float groundLocalY)
        {
            GameObject prefab = Resources.Load<GameObject>(resourcePath);
            if (prefab == null) return null;

            GameObject inst = UnityEngine.Object.Instantiate(prefab, parent);
            inst.transform.localPosition = new Vector3(0f, groundLocalY, 0f);
            inst.transform.localRotation = Quaternion.identity;

            // Strip nested colliders so root entity Collider owns picking; enforce shadows
            Collider[] cols = inst.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null)
                {
                    cols[i].enabled = false;
                    SafeDestroy(cols[i]);
                }
            }

            Renderer[] rens = inst.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rens.Length; i++)
            {
                if (rens[i] == null) continue;
                rens[i].shadowCastingMode = ShadowCastingMode.On;
                rens[i].receiveShadows = true;
            }

            return inst;
        }

        private static GameObject FindOrAttachFlagBanner(Transform root, Vector3 fallbackLocalPos)
        {
            Transform found = FindChildRecursive(root, "OwnerFlag");
            if (found == null) found = FindChildRecursive(root, "FlagTop");
            if (found == null) found = FindChildRecursive(root, "Flag");
            if (found != null && found.TryGetComponent(out Renderer _))
            {
                return found.gameObject;
            }

            Material poleMat = GetMaterial("Iron_Pole", new Color(0.32f, 0.32f, 0.35f, 1f), 0.30f, 0.45f);
            AddPart(root, "FlagPole", GetCylinder8Mesh(), poleMat, fallbackLocalPos - new Vector3(0f, 0.30f, 0f), new Vector3(0.035f, 0.55f, 0.035f));
            return AddPart(root, "OwnerFlag", GetSwallowtailFlagMesh(), GetMaterial("FlagClothBase", Color.white, 0.16f, 0f), fallbackLocalPos, new Vector3(0.46f, 0.22f, 0.035f));
        }

        private static Transform FindChildRecursive(Transform parent, string name)
        {
            foreach (Transform child in parent)
            {
                if (child.name == name) return child;
                Transform nested = FindChildRecursive(child, name);
                if (nested != null) return nested;
            }
            return null;
        }

        private static GameObject AddPart(Transform parent, string partName, Mesh mesh, Material mat, Vector3 localPos, Vector3 localScale, Quaternion? localRot = null)
        {
            GameObject go = new GameObject(partName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot ?? Quaternion.identity;
            go.transform.localScale = localScale;

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
            return go;
        }

        // =====================================================================
        // GUARD 3: SAFE CACHED MATERIAL & MESH FACTORIES (ALIVE CHECKED)
        // =====================================================================
        private static Material GetMaterial(string key, Color color, float smoothness, float metallic, Color? emission = null)
        {
            if (_materialCache.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            Material mat = MaterialUtils.CreateURPLitMaterial($"Mat_WorldProp_{key}", color, mainTex: null, smoothness: smoothness, metallic: metallic);
            if (emission.HasValue && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }

            _materialCache[key] = mat;
            return mat;
        }

        private static Mesh GetOrCreateMesh(string key, Func<Mesh> builder)
        {
            if (_meshCache.TryGetValue(key, out Mesh cached) && cached != null)
            {
                return cached;
            }

            Mesh created = builder();
            _meshCache[key] = created;
            return created;
        }

        private static Mesh GetUnitBoxMesh() => GetOrCreateMesh("UnitBoxBottom", BuildUnitBoxBottomAnchored);
        private static Mesh GetCylinder8Mesh() => GetOrCreateMesh("Cylinder8Bottom", () => BuildCylinderBottomAnchored(8));
        private static Mesh GetCone8Mesh() => GetOrCreateMesh("Cone8Bottom", () => BuildConeBottomAnchored(8));
        private static Mesh GetGableRoofMesh() => GetOrCreateMesh("GableRoof", BuildGableRoofMesh);
        private static Mesh GetArchedLidMesh() => GetOrCreateMesh("ArchedLid", BuildArchedLidMesh);
        private static Mesh GetOctaCrystalMesh() => GetOrCreateMesh("OctaCrystal", BuildOctaCrystalMesh);
        private static Mesh GetSwallowtailFlagMesh() => GetOrCreateMesh("SwallowtailFlag", BuildSwallowtailFlagMesh);
        private static Mesh GetFacetedRockMesh(int seed) => GetOrCreateMesh($"FacetedRock_{seed}", () => BuildFacetedRockMesh(seed));

        private static Mesh BuildUnitBoxBottomAnchored()
        {
            List<Vector3> v = new List<Vector3>(36);
            List<int> t = new List<int>(36);

            Vector3 p000 = new Vector3(-0.5f, 0f, -0.5f);
            Vector3 p100 = new Vector3( 0.5f, 0f, -0.5f);
            Vector3 p110 = new Vector3( 0.5f, 1f, -0.5f);
            Vector3 p010 = new Vector3(-0.5f, 1f, -0.5f);
            Vector3 p001 = new Vector3(-0.5f, 0f,  0.5f);
            Vector3 p101 = new Vector3( 0.5f, 0f,  0.5f);
            Vector3 p111 = new Vector3( 0.5f, 1f,  0.5f);
            Vector3 p011 = new Vector3(-0.5f, 1f,  0.5f);

            AddQuad(v, t, p000, p010, p110, p100); // Front -Z
            AddQuad(v, t, p101, p111, p011, p001); // Back +Z
            AddQuad(v, t, p001, p011, p010, p000); // Left -X
            AddQuad(v, t, p100, p110, p111, p101); // Right +X
            AddQuad(v, t, p010, p011, p111, p110); // Top +Y
            AddQuad(v, t, p001, p000, p100, p101); // Bottom -Y

            return FinalizeMesh("Mesh_Prop_UnitBox", v, t);
        }

        private static Mesh BuildCylinderBottomAnchored(int sides)
        {
            List<Vector3> v = new List<Vector3>();
            List<int> t = new List<int>();
            float step = Mathf.PI * 2f / sides;
            Vector3 topCenter = new Vector3(0f, 1f, 0f);
            Vector3 botCenter = new Vector3(0f, 0f, 0f);

            for (int i = 0; i < sides; i++)
            {
                float a0 = i * step;
                float a1 = (i + 1) * step;
                Vector3 b0 = new Vector3(Mathf.Cos(a0) * 0.5f, 0f, Mathf.Sin(a0) * 0.5f);
                Vector3 b1 = new Vector3(Mathf.Cos(a1) * 0.5f, 0f, Mathf.Sin(a1) * 0.5f);
                Vector3 t0 = new Vector3(b0.x, 1f, b0.z);
                Vector3 t1 = new Vector3(b1.x, 1f, b1.z);

                AddTri(v, t, b0, t0, t1);
                AddTri(v, t, b0, t1, b1);
                AddTri(v, t, topCenter, t1, t0);
                AddTri(v, t, botCenter, b0, b1);
            }

            return FinalizeMesh("Mesh_Prop_Cylinder", v, t);
        }

        private static Mesh BuildConeBottomAnchored(int sides)
        {
            List<Vector3> v = new List<Vector3>();
            List<int> t = new List<int>();
            float step = Mathf.PI * 2f / sides;
            Vector3 tip = new Vector3(0f, 1f, 0f);
            Vector3 botCenter = Vector3.zero;

            for (int i = 0; i < sides; i++)
            {
                float a0 = i * step;
                float a1 = (i + 1) * step;
                Vector3 b0 = new Vector3(Mathf.Cos(a0) * 0.5f, 0f, Mathf.Sin(a0) * 0.5f);
                Vector3 b1 = new Vector3(Mathf.Cos(a1) * 0.5f, 0f, Mathf.Sin(a1) * 0.5f);

                AddTri(v, t, b0, tip, b1);
                AddTri(v, t, botCenter, b0, b1);
            }

            return FinalizeMesh("Mesh_Prop_Cone", v, t);
        }

        private static Mesh BuildGableRoofMesh()
        {
            List<Vector3> v = new List<Vector3>();
            List<int> t = new List<int>();

            Vector3 fl = new Vector3(-0.5f, 0f, -0.5f);
            Vector3 fr = new Vector3( 0.5f, 0f, -0.5f);
            Vector3 ft = new Vector3( 0.0f, 1f, -0.5f);
            Vector3 bl = new Vector3(-0.5f, 0f,  0.5f);
            Vector3 br = new Vector3( 0.5f, 0f,  0.5f);
            Vector3 bt = new Vector3( 0.0f, 1f,  0.5f);

            AddTri(v, t, fl, ft, fr);            // Front gable -Z
            AddTri(v, t, br, bt, bl);            // Back gable +Z
            AddQuad(v, t, bl, bt, ft, fl);       // Left slope
            AddQuad(v, t, fr, ft, bt, br);       // Right slope
            AddQuad(v, t, bl, fl, fr, br);       // Bottom

            return FinalizeMesh("Mesh_Prop_GableRoof", v, t);
        }

        private static Mesh BuildArchedLidMesh()
        {
            // Half-cylinder barrel-vault along X axis, width [-0.5..0.5], depth [-0.5..0.5], height [0..1]
            List<Vector3> v = new List<Vector3>();
            List<int> t = new List<int>();
            const int segs = 6;
            Vector3 lc = new Vector3(-0.5f, 0f, 0f);
            Vector3 rc = new Vector3( 0.5f, 0f, 0f);

            for (int i = 0; i < segs; i++)
            {
                float a0 = Mathf.PI * i / segs;
                float a1 = Mathf.PI * (i + 1) / segs;
                float z0 = -Mathf.Cos(a0) * 0.5f;
                float y0 = Mathf.Sin(a0);
                float z1 = -Mathf.Cos(a1) * 0.5f;
                float y1 = Mathf.Sin(a1);

                Vector3 l0 = new Vector3(-0.5f, y0, z0);
                Vector3 l1 = new Vector3(-0.5f, y1, z1);
                Vector3 r0 = new Vector3( 0.5f, y0, z0);
                Vector3 r1 = new Vector3( 0.5f, y1, z1);

                AddQuad(v, t, l0, l1, r1, r0);
                AddTri(v, t, lc, l1, l0);
                AddTri(v, t, rc, r0, r1);
            }

            return FinalizeMesh("Mesh_Prop_ArchedLid", v, t);
        }

        private static Mesh BuildOctaCrystalMesh()
        {
            List<Vector3> v = new List<Vector3>();
            List<int> t = new List<int>();
            const int sides = 6;
            float step = Mathf.PI * 2f / sides;
            Vector3 top = new Vector3(0f, 0.5f, 0f);
            Vector3 bot = new Vector3(0f, -0.5f, 0f);

            for (int i = 0; i < sides; i++)
            {
                float a0 = i * step;
                float a1 = (i + 1) * step;
                Vector3 m0 = new Vector3(Mathf.Cos(a0) * 0.5f, 0.08f, Mathf.Sin(a0) * 0.5f);
                Vector3 m1 = new Vector3(Mathf.Cos(a1) * 0.5f, 0.08f, Mathf.Sin(a1) * 0.5f);

                AddTri(v, t, m0, top, m1);
                AddTri(v, t, m1, bot, m0);
            }

            return FinalizeMesh("Mesh_Prop_OctaCrystal", v, t);
        }

        private static Mesh BuildSwallowtailFlagMesh()
        {
            // Flag extending along +X from pole at x = 0 to x = 1, centered vertically [-0.5..0.5], thin Z [-0.5..0.5]
            List<Vector3> v = new List<Vector3>();
            List<int> t = new List<int>();

            Vector3 p0 = new Vector3(0f, -0.5f, -0.5f);
            Vector3 p1 = new Vector3(0f,  0.5f, -0.5f);
            Vector3 p2 = new Vector3(1f,  0.42f, -0.5f);
            Vector3 p3 = new Vector3(0.76f, 0f, -0.5f);
            Vector3 p4 = new Vector3(1f, -0.42f, -0.5f);

            Vector3 q0 = new Vector3(0f, -0.5f,  0.5f);
            Vector3 q1 = new Vector3(0f,  0.5f,  0.5f);
            Vector3 q2 = new Vector3(1f,  0.42f,  0.5f);
            Vector3 q3 = new Vector3(0.76f, 0f,  0.5f);
            Vector3 q4 = new Vector3(1f, -0.42f,  0.5f);

            // Front -Z
            AddTri(v, t, p0, p1, p3);
            AddTri(v, t, p1, p2, p3);
            AddTri(v, t, p0, p3, p4);

            // Back +Z
            AddTri(v, t, q0, q3, q1);
            AddTri(v, t, q1, q3, q2);
            AddTri(v, t, q0, q4, q3);

            // Edges
            AddQuad(v, t, p1, q1, q2, p2);
            AddQuad(v, t, p4, q4, q0, p0);
            AddQuad(v, t, p0, q0, q1, p1);

            return FinalizeMesh("Mesh_Prop_SwallowtailFlag", v, t);
        }

        private static Mesh BuildFacetedRockMesh(int seed)
        {
            List<Vector3> v = new List<Vector3>();
            List<int> t = new List<int>();

            float phi = (1f + Mathf.Sqrt(5f)) * 0.5f;
            Vector3[] raw =
            {
                new Vector3(-1,  phi,  0), new Vector3( 1,  phi,  0), new Vector3(-1, -phi,  0), new Vector3( 1, -phi,  0),
                new Vector3( 0, -1,  phi), new Vector3( 0,  1,  phi), new Vector3( 0, -1, -phi), new Vector3( 0,  1, -phi),
                new Vector3( phi,  0, -1), new Vector3( phi,  0,  1), new Vector3(-phi,  0, -1), new Vector3(-phi,  0,  1)
            };

            System.Random rng = new System.Random(seed);
            Vector3[] disp = new Vector3[raw.Length];
            for (int i = 0; i < raw.Length; i++)
            {
                Vector3 n = raw[i].normalized;
                float j = 0.80f + (float)rng.NextDouble() * 0.36f;
                Vector3 p = new Vector3(n.x * 0.5f * j, (n.y * 0.5f + 0.42f) * j, n.z * 0.5f * j);
                if (p.y < 0f) p.y = 0f;
                disp[i] = p;
            }

            int[] faces =
            {
                0,11,5,  0,5,1,   0,1,7,   0,7,10,  0,10,11,
                1,5,9,   5,11,4,  11,10,2, 10,7,6,  7,1,8,
                3,9,4,   3,4,2,   3,2,6,   3,6,8,   3,8,9,
                4,9,5,   2,4,11,  6,2,10,  8,6,7,   9,8,1
            };

            Vector3 center = new Vector3(0f, 0.35f, 0f);
            for (int i = 0; i < faces.Length; i += 3)
            {
                Vector3 a = disp[faces[i]];
                Vector3 b = disp[faces[i + 1]];
                Vector3 c = disp[faces[i + 2]];
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), ((a + b + c) * (1f / 3f)) - center) < 0f)
                {
                    AddTri(v, t, a, c, b);
                }
                else
                {
                    AddTri(v, t, a, b, c);
                }
            }

            return FinalizeMesh($"Mesh_Prop_Rock_{seed}", v, t);
        }

        private static void AddTri(List<Vector3> verts, List<int> tris, Vector3 a, Vector3 b, Vector3 c)
        {
            int i = verts.Count;
            verts.Add(a);
            verts.Add(b);
            verts.Add(c);
            tris.Add(i);
            tris.Add(i + 1);
            tris.Add(i + 2);
        }

        private static void AddQuad(List<Vector3> verts, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            AddTri(verts, tris, a, b, c);
            AddTri(verts, tris, a, c, d);
        }

        private static Mesh FinalizeMesh(string meshName, List<Vector3> verts, List<int> tris)
        {
            Mesh mesh = new Mesh { name = meshName };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }

        /// <summary>
        /// Lightweight idle bob & gentle spin for Spell Shrine arcane crystals.
        /// </summary>
        private class ShrineCrystalAnimator : MonoBehaviour
        {
            private float _baseY;
            private float _phase;

            private void Start()
            {
                _baseY = transform.localPosition.y;
                _phase = (transform.position.x + transform.position.z) * 0.7f;
            }

            private void Update()
            {
                transform.Rotate(0f, 38f * Time.deltaTime, 0f, Space.Self);
                Vector3 p = transform.localPosition;
                p.y = _baseY + Mathf.Sin(Time.time * 2.2f + _phase) * 0.045f;
                transform.localPosition = p;
            }
        }
    }
}
