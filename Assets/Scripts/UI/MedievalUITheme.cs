using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using HommClone.Artifacts;
using HommClone.Creatures;
using HommClone.Heroes;
using HommClone.Towns;
using HommClone.World;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace HommClone.UI
{
    /// <summary>
    /// Centralized Heroes of Might & Magic V medieval-fantasy uGUI stylesheet and
    /// runtime procedural sprite/icon generator with automatic Resources/UI/ art override lookup.
    /// </summary>
    public static class MedievalUITheme
    {
        // =====================================================================
        // PALETTE CONSTANTS
        // =====================================================================
        public static readonly Color ParchmentLight  = new Color(0.867f, 0.788f, 0.643f, 1f); // #DEC9A4
        public static readonly Color ParchmentMid    = new Color(0.784f, 0.682f, 0.502f, 1f); // #C8AE80
        public static readonly Color ParchmentDark   = new Color(0.635f, 0.522f, 0.349f, 1f); // #A28559
        public static readonly Color ParchmentEdge   = new Color(0.412f, 0.302f, 0.184f, 1f); // #694D2F

        public static readonly Color IronDark        = new Color(0.110f, 0.094f, 0.078f, 0.97f); // #1C1814
        public static readonly Color IronMid         = new Color(0.165f, 0.137f, 0.114f, 0.97f); // #2A231D
        public static readonly Color IronLight       = new Color(0.243f, 0.204f, 0.169f, 1f);    // #3E342B
        public static readonly Color InnerWellBg     = new Color(0.086f, 0.071f, 0.059f, 0.96f); // #16120F

        public static readonly Color BronzeBright    = new Color(0.855f, 0.706f, 0.412f, 1f); // #DAB469
        public static readonly Color BronzeMid       = new Color(0.722f, 0.573f, 0.290f, 1f); // #B8924A
        public static readonly Color BronzeDark      = new Color(0.478f, 0.361f, 0.180f, 1f); // #7A5C2E
        public static readonly Color GoldHighlight   = new Color(0.965f, 0.835f, 0.475f, 1f); // #F6D579

        public static readonly Color WaxCrimson       = new Color(0.549f, 0.149f, 0.149f, 1f); // #8C2626
        public static readonly Color WaxCrimsonBright = new Color(0.710f, 0.212f, 0.212f, 1f); // #B53636
        public static readonly Color WaxCrimsonDark   = new Color(0.361f, 0.090f, 0.090f, 1f); // #5C1717

        public static readonly Color InkDark         = new Color(0.122f, 0.086f, 0.055f, 1f); // #1F160E
        public static readonly Color InkMuted        = new Color(0.310f, 0.231f, 0.149f, 1f); // #4F3B26
        public static readonly Color IvoryLight      = new Color(0.949f, 0.902f, 0.808f, 1f); // #F2E6CE
        public static readonly Color IvoryMuted      = new Color(0.745f, 0.686f, 0.584f, 1f); // #BEAF95

        public static readonly Color EmeraldBuilt    = new Color(0.165f, 0.325f, 0.176f, 1f);
        public static readonly Color EmeraldBright   = new Color(0.380f, 0.780f, 0.420f, 1f);
        public static readonly Color AzureBuildable  = new Color(0.145f, 0.282f, 0.435f, 1f);
        public static readonly Color AzureGlow       = new Color(0.420f, 0.780f, 0.980f, 1f);
        public static readonly Color SepiaLocked     = new Color(0.145f, 0.125f, 0.108f, 0.94f);

        // Rich-text hex tokens
        public const string HexGold    = "#F5D378";
        public const string HexBronze  = "#D8B268";
        public const string HexIvory   = "#F2E6CE";
        public const string HexMuted   = "#BEAF95";
        public const string HexInk     = "#1F160E";
        public const string HexInkSoft = "#4A3622";
        public const string HexEmerald = "#6EE078";
        public const string HexAzure   = "#72CCFF";
        public const string HexCrimson = "#EB6565";
        public const string HexWood    = "#DFA05B";
        public const string HexOre     = "#C5CFD8";
        public const string HexGems    = "#64E8F5";

        private static readonly Dictionary<string, Sprite> _spriteCache = new Dictionary<string, Sprite>(96);
        private static Dictionary<int, CreatureData> _dwellingCreatureCache;

        // =====================================================================
        // CANVAS & TEXT SANITIZATION HELPERS
        // =====================================================================
        public static void ConfigureCanvasScaler(CanvasScaler scaler)
        {
            if (scaler == null) return;
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
        }

        /// <summary>
        /// Guarantees zero missing-glyph boxes in default TMP fonts by stripping unsupported Unicode/emojis.
        /// </summary>
        public static string SanitizeAscii(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            var sb = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (char.IsSurrogate(c)) continue;
                if (c == '\u2022' || c == '\u00B7') { sb.Append('|'); continue; }
                if (c == '\u2715' || c == '\u2716' || c == '\u00D7') { sb.Append('X'); continue; }
                if (c == '\u25C0' || c == '\u25C4') { sb.Append('<'); continue; }
                if (c == '\u25B6' || c == '\u25BA') { sb.Append('>'); continue; }
                if (c < 0x024F) sb.Append(c);
            }
            return sb.ToString();
        }

        // =====================================================================
        // OVERRIDE HOOK + CACHED SPRITE ACCESSORS
        // =====================================================================
        private static readonly Dictionary<string, Sprite> _overrideSpriteCache = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private static readonly HashSet<string> _missingOverrideKeys = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>
        /// Checks Assets/Resources/UI/&lt;assetName&gt; and Assets/Resources/UI/Towns/&lt;assetName&gt; first
        /// so custom painted art automatically overrides procedural assets. Supports both Sprite
        /// and default Texture2D PNG imports via cached Sprite.Create fallback.
        /// </summary>
        public static Sprite LoadOverrideSprite(string assetName)
        {
            if (string.IsNullOrEmpty(assetName)) return null;

            if (_overrideSpriteCache.TryGetValue(assetName, out Sprite cached) && cached != null)
            {
                return cached;
            }
            if (_missingOverrideKeys.Contains(assetName))
            {
                return null;
            }

            Sprite found = TryLoadSpriteOrTexture("UI/" + assetName);
            if (found == null)
            {
                found = TryLoadSpriteOrTexture("UI/Towns/" + assetName);
            }

            if (found != null)
            {
                _overrideSpriteCache[assetName] = found;
                return found;
            }

            _missingOverrideKeys.Add(assetName);
            return null;
        }

        private static Sprite TryLoadSpriteOrTexture(string resourcePath)
        {
            Sprite sp = Resources.Load<Sprite>(resourcePath);
            if (sp != null) return sp;

            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null) return null;

            Sprite wrapped = Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                100f);
            wrapped.name = "Wrapped_" + tex.name;
            return wrapped;
        }

        internal static Sprite GetOrCreateSprite(string assetName, Func<Sprite> generator)
        {
            if (_spriteCache.TryGetValue(assetName, out Sprite cached) && cached != null)
            {
                return cached;
            }

            Sprite overrideSprite = LoadOverrideSprite(assetName);
            if (overrideSprite != null)
            {
                _spriteCache[assetName] = overrideSprite;
                return overrideSprite;
            }

            Sprite generated = generator();
            if (generated != null)
            {
                generated.name = assetName;
                _spriteCache[assetName] = generated;
            }
            return generated;
        }

        private static Sprite CreateClampedSprite(Texture2D tex, Vector4 border)
        {
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply(false, false);
            return Sprite.Create(
                tex,
                new Rect(0, 0, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                border
            );
        }

        // 9-Slice Chrome Properties
        public static Sprite ParchmentScrollSprite => GetOrCreateSprite("Panel_ParchmentScroll", BuildParchmentScrollSprite);
        public static Sprite ParchmentCardSprite   => GetOrCreateSprite("Panel_ParchmentCard", BuildParchmentCardSprite);
        public static Sprite DarkIronPanelSprite   => GetOrCreateSprite("Panel_DarkIron", BuildDarkIronPanelSprite);
        public static Sprite BronzeFrameSprite     => GetOrCreateSprite("Panel_BronzeFrame", BuildBronzeFrameSprite);
        public static Sprite InnerWellSprite       => GetOrCreateSprite("Panel_InnerWell", BuildInnerWellSprite);
        public static Sprite MinimapFrameSprite    => GetOrCreateSprite("Frame_Minimap", BuildMinimapFrameSprite);

        public static Sprite BtnScrollNormal       => GetOrCreateSprite("Btn_Scroll_Normal", () => BuildScrollButtonSprite(0));
        public static Sprite BtnScrollHover        => GetOrCreateSprite("Btn_Scroll_Hover", () => BuildScrollButtonSprite(1));
        public static Sprite BtnScrollPressed      => GetOrCreateSprite("Btn_Scroll_Pressed", () => BuildScrollButtonSprite(2));
        public static Sprite BtnScrollDisabled     => GetOrCreateSprite("Btn_Scroll_Disabled", () => BuildScrollButtonSprite(3));

        public static Sprite BtnIronNormal         => GetOrCreateSprite("Btn_Iron_Normal", () => BuildIronButtonSprite(0, false));
        public static Sprite BtnIronHover          => GetOrCreateSprite("Btn_Iron_Hover", () => BuildIronButtonSprite(1, false));
        public static Sprite BtnIronPressed        => GetOrCreateSprite("Btn_Iron_Pressed", () => BuildIronButtonSprite(2, false));
        public static Sprite BtnIronDisabled       => GetOrCreateSprite("Btn_Iron_Disabled", () => BuildIronButtonSprite(3, false));

        public static Sprite BtnAccentNormal       => GetOrCreateSprite("Btn_Accent_Normal", () => BuildIronButtonSprite(0, true));
        public static Sprite BtnAccentHover        => GetOrCreateSprite("Btn_Accent_Hover", () => BuildIronButtonSprite(1, true));
        public static Sprite BtnAccentPressed      => GetOrCreateSprite("Btn_Accent_Pressed", () => BuildIronButtonSprite(2, true));

        public static Sprite BtnWaxSealNormal      => GetOrCreateSprite("Btn_WaxSeal_Normal", () => BuildWaxSealSprite(0));
        public static Sprite BtnWaxSealHover       => GetOrCreateSprite("Btn_WaxSeal_Hover", () => BuildWaxSealSprite(1));
        public static Sprite BtnWaxSealPressed     => GetOrCreateSprite("Btn_WaxSeal_Pressed", () => BuildWaxSealSprite(2));

        public static Sprite OrnateDividerSprite   => GetOrCreateSprite("Divider_Ornate", BuildOrnateDividerSprite);
        public static Sprite ArrowDownSprite       => GetOrCreateSprite("Arrow_Down", () => BuildArrowSprite(0));
        public static Sprite ArrowRightSprite      => GetOrCreateSprite("Arrow_Right", () => BuildArrowSprite(1));
        public static Sprite ArrowBranchSprite     => GetOrCreateSprite("Arrow_Branch", () => BuildArrowSprite(2));
        public static Sprite ArrowDownChunky       => GetOrCreateSprite("Arrow_Down_Chunky", () => BuildChunkyArrowSprite(true));
        public static Sprite ArrowRightChunky      => GetOrCreateSprite("Arrow_Right_Chunky", () => BuildChunkyArrowSprite(false));

        // HoMM V Building Tree Tile State Frames (thin 5-6px borders so icon fills ~88% of 116x116 tile)
        public static Sprite TileFrameBuilt        => GetOrCreateSprite("Tile_Frame_Built", () => BuildBuildingTileFrameSprite(0));
        public static Sprite TileFrameBuildable    => GetOrCreateSprite("Tile_Frame_Buildable", () => BuildBuildingTileFrameSprite(1));
        public static Sprite TileFrameLocked       => GetOrCreateSprite("Tile_Frame_Locked", () => BuildBuildingTileFrameSprite(2));

        public static Sprite FallbackSunsetSprite  => GetOrCreateSprite("Bg_FallbackSunset", BuildFallbackSunsetSprite);
        public static Sprite VignetteOverlaySprite => GetOrCreateSprite("Overlay_Vignette", BuildVignetteOverlaySprite);

        // Mini-Icons
        public static Sprite IconGold              => GetOrCreateSprite("Icon_Gold", BuildIconGold);
        public static Sprite IconWood              => GetOrCreateSprite("Icon_Wood", BuildIconWood);
        public static Sprite IconOre               => GetOrCreateSprite("Icon_Ore", BuildIconOre);
        public static Sprite IconGems              => GetOrCreateSprite("Icon_Gems", BuildIconGems);
        public static Sprite IconCalendar          => GetOrCreateSprite("Icon_Calendar", BuildIconCalendar);

        public static Sprite IconClose             => GetOrCreateSprite("Icon_Close", BuildIconClose);
        public static Sprite IconChevronLeft       => GetOrCreateSprite("Icon_ChevronLeft", () => BuildIconChevron(true));
        public static Sprite IconChevronRight      => GetOrCreateSprite("Icon_ChevronRight", () => BuildIconChevron(false));
        public static Sprite IconDropdownChevron   => GetOrCreateSprite("Icon_DropdownChevron", BuildIconDropdownChevron);
        public static Sprite IconLock              => GetOrCreateSprite("Icon_Lock", BuildIconLock);
        public static Sprite IconCheck             => GetOrCreateSprite("Icon_Check", BuildIconCheck);
        public static Sprite IconBuild             => GetOrCreateSprite("Icon_Build", BuildIconBuild);
        public static Sprite IconRecruit           => GetOrCreateSprite("Icon_Recruit", BuildIconRecruit);
        public static Sprite IconExitTown          => GetOrCreateSprite("Icon_ExitTown", BuildIconExitTown);
        public static Sprite IconMenu              => GetOrCreateSprite("Icon_Menu", BuildIconMenu);
        public static Sprite IconChat              => GetOrCreateSprite("Icon_Chat", BuildIconChat);

        // Hero Character Sheet Stats & Action Buttons (64x64 RGBA, Resources/UI/<Name> overrideable)
        public static Sprite IconStatAttack        => GetOrCreateSprite("Icon_Stat_Attack", BuildIconStatAttack);
        public static Sprite IconStatDefense       => GetOrCreateSprite("Icon_Stat_Defense", BuildIconStatDefense);
        public static Sprite IconStatSpellPower    => GetOrCreateSprite("Icon_Stat_SpellPower", BuildIconStatSpellPower);
        public static Sprite IconStatKnowledge     => GetOrCreateSprite("Icon_Stat_Knowledge", BuildIconStatKnowledge);
        public static Sprite IconStatMorale        => GetOrCreateSprite("Icon_Stat_Morale", BuildIconStatMorale);
        public static Sprite IconStatLuck          => GetOrCreateSprite("Icon_Stat_Luck", BuildIconStatLuck);
        public static Sprite IconMovement          => GetOrCreateSprite("Icon_Stat_Movement", BuildIconMovement);

        public static Sprite IconArtifacts         => GetOrCreateSprite("Icon_Artifacts", BuildIconArtifacts);
        public static Sprite IconSkills            => GetOrCreateSprite("Icon_Skills", BuildIconSkills);
        public static Sprite IconSkillTree         => GetOrCreateSprite("Icon_SkillTree", BuildIconSkillTree);
        public static Sprite IconTreasureChest     => GetOrCreateSprite("Icon_TreasureChest", BuildIconTreasureChest);
        public static Sprite IconExpStar           => GetOrCreateSprite("Icon_ExpStar", BuildIconExpStar);
        public static Sprite IconUpgradeBadgeA     => GetOrCreateSprite("Icon_UpgradeBadge_A", () => BuildIconUpgradeBadge(false));
        public static Sprite IconUpgradeBadgeB     => GetOrCreateSprite("Icon_UpgradeBadge_B", () => BuildIconUpgradeBadge(true));

        // Runtime upgrade-rank helpers (0 = Base, 1 = Upgrade A, 2 = Upgrade B)
        private static readonly Dictionary<int, int> _fallbackUpgradeRankByInstance = new Dictionary<int, int>();
        private static readonly HashSet<int> _knownBaseCreatureInstances = new HashSet<int>();

        public static void MarkKnownBaseCreature(CreatureData creature)
        {
            if (creature == null) return;
            int id = creature.GetInstanceID();
            _knownBaseCreatureInstances.Add(id);
            _fallbackUpgradeRankByInstance.Remove(id);
        }

        public static void RegisterFallbackUpgradeRank(CreatureData creature, int rank)
        {
            if (creature == null || rank <= 0) return;
            int id = creature.GetInstanceID();
            if (_knownBaseCreatureInstances.Contains(id)) return;
            if (IsKnownBaseAssetName(creature)) return;
            _fallbackUpgradeRankByInstance[id] = Mathf.Clamp(rank, 1, 2);
        }

        private static bool IsKnownBaseAssetName(CreatureData creature)
        {
            if (creature == null) return false;
            string n = (creature.name ?? "").Trim().ToLowerInvariant();
            string cn = (creature.CreatureName ?? "").Trim().ToLowerInvariant();
            string[] baseNames =
            {
                "peasant", "archer", "footman", "griffin", "priest", "cavalier", "angel",
                "skeleton", "zombie", "walking dead", "ghost", "vampire", "lich", "wight", "bone dragon"
            };
            for (int i = 0; i < baseNames.Length; i++)
            {
                if (n == baseNames[i] || cn == baseNames[i]) return true;
            }
            return false;
        }

        /// <summary>
        /// Identifies a creature's upgrade tier without modifying CreatureData ScriptableObjects:
        /// 0 = Base, 1 = Upgrade Variant A, 2 = Upgrade Variant B.
        /// Delegates to ProceduralCreatureVisualBuilder.GetEffectiveUpgradeRank for canonical
        /// cross-faction accuracy across all 7 playable factions.
        /// </summary>
        public static int GetUpgradeRank(CreatureData creature)
        {
            if (creature == null) return 0;

            int id = creature.GetInstanceID();
            if (_fallbackUpgradeRankByInstance.TryGetValue(id, out int registeredRank))
            {
                return registeredRank;
            }

            int canonical = ProceduralCreatureVisualBuilder.GetEffectiveUpgradeRank(creature);
            if (canonical > 0) return canonical;

            if (_knownBaseCreatureInstances.Contains(id) || IsKnownBaseAssetName(creature))
            {
                return 0;
            }

            return 0;
        }

        public static int GetCreatureUpgradeRank(CreatureData creature) => GetUpgradeRank(creature);

        /// <summary>
        /// Loads a creature's real assigned Sprite or custom Resources override, falling back to
        /// RuntimePortraitStudio's cached 256x256 3D headshot of the unit's actual 3D model
        /// (leaving DefaultTroop blank).
        /// </summary>
        public static Sprite LoadRealCreaturePortrait(CreatureData creature)
        {
            if (creature == null) return null;
            if (creature.Icon != null) return creature.Icon;

            string trimmedAsset = (creature.name ?? "").Trim();
            if (string.Equals(trimmedAsset, "DefaultTroop", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            if (!string.IsNullOrEmpty(trimmedAsset))
            {
                string cleanAsset = trimmedAsset.Replace(" ", "_");
                Sprite byAsset = LoadOverrideSprite("Creature_" + cleanAsset) ?? Resources.Load<Sprite>("Creatures/" + cleanAsset);
                if (byAsset != null) return byAsset;
            }

            if (!string.IsNullOrEmpty(creature.CreatureName))
            {
                string cleanName = creature.CreatureName.Trim().Replace(" ", "_");
                Sprite byName = LoadOverrideSprite("Creature_" + cleanName) ?? Resources.Load<Sprite>("Creatures/" + cleanName);
                if (byName != null) return byName;
            }

            if (Application.isPlaying)
            {
                Sprite studioPortrait = RuntimePortraitStudio.GetOrRenderCreaturePortrait(creature);
                if (studioPortrait != null) return studioPortrait;
            }

            return null;
        }

        // Default Hero Assets (HeroSerge 3D model + HeroSergeIcon UI portrait with Texture2D wrapper & Editor fallback)
        private static Sprite _cachedDefaultHeroPortrait;
        private static bool _searchedDefaultHeroPortrait;
        private static GameObject _cachedDefaultHeroPrefab;
        private static bool _searchedDefaultHeroPrefab;

        public static Sprite DefaultHeroPortrait
        {
            get
            {
                if (_cachedDefaultHeroPortrait != null) return _cachedDefaultHeroPortrait;
                if (_searchedDefaultHeroPortrait) return null;
                _searchedDefaultHeroPortrait = true;

                Sprite spr = Resources.Load<Sprite>("UI/HeroSergeIcon");
                if (spr == null)
                {
                    Texture2D tex = Resources.Load<Texture2D>("UI/HeroSergeIcon");
                    if (tex != null)
                    {
                        spr = Sprite.Create(
                            tex,
                            new Rect(0f, 0f, tex.width, tex.height),
                            new Vector2(0.5f, 0.5f),
                            100f,
                            0,
                            SpriteMeshType.FullRect
                        );
                        spr.name = "HeroSergeIcon_RuntimeSprite";
                    }
                }
#if UNITY_EDITOR
                if (spr == null)
                {
                    spr = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/Heroes/HeroSergeIcon.png");
                    if (spr == null)
                    {
                        Texture2D editorTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/Sprites/Heroes/HeroSergeIcon.png");
                        if (editorTex != null)
                        {
                            spr = Sprite.Create(
                                editorTex,
                                new Rect(0f, 0f, editorTex.width, editorTex.height),
                                new Vector2(0.5f, 0.5f),
                                100f,
                                0,
                                SpriteMeshType.FullRect
                            );
                            spr.name = "HeroSergeIcon_EditorSprite";
                        }
                    }
                }
#endif
                if (spr == null && Application.isPlaying)
                {
                    spr = RuntimePortraitStudio.GetOrRenderHeroPortrait(null);
                }

                _cachedDefaultHeroPortrait = spr;
                return _cachedDefaultHeroPortrait;
            }
        }

        public static GameObject LoadDefaultHeroModelPrefab()
        {
            if (_cachedDefaultHeroPrefab != null) return _cachedDefaultHeroPrefab;
            if (_searchedDefaultHeroPrefab) return null;
            _searchedDefaultHeroPrefab = true;

            GameObject prefab = Resources.Load<GameObject>("Heroes/HeroSerge");
#if UNITY_EDITOR
            if (prefab == null)
            {
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/HeroSerge.glb");
            }
#endif
            _cachedDefaultHeroPrefab = prefab;
            return _cachedDefaultHeroPrefab;
        }

        public static Sprite GetHeroPortraitOrDefault(Sprite customPortrait, Faction fallbackFaction)
        {
            if (customPortrait != null) return customPortrait;
            Sprite defaultPortrait = DefaultHeroPortrait;
            if (defaultPortrait != null) return defaultPortrait;
            if (Application.isPlaying)
            {
                Sprite studioPortrait = RuntimePortraitStudio.GetOrRenderHeroPortrait(null);
                if (studioPortrait != null) return studioPortrait;
            }
            return GetFactionIcon(fallbackFaction);
        }

        public static Sprite GetHeroPortraitOrDefault(HeroData hero)
        {
            if (hero == null) return GetHeroPortraitOrDefault((Sprite)null, Faction.Haven);
            if (hero.heroPortrait != null) return hero.heroPortrait;
            if (hero.heroPrefab != null && Application.isPlaying)
            {
                Sprite customStudioPortrait = RuntimePortraitStudio.GetOrRenderHeroPortrait(hero);
                if (customStudioPortrait != null) return customStudioPortrait;
            }
            return GetHeroPortraitOrDefault((Sprite)null, hero.faction);
        }

        // Centralized Modal-Open Gate (blocks World Camera pan/slide/zoom while any modal or hero UI is active)
        public static bool IsAnyModalOpen()
        {
            if (HeroCharacterSheetUI.Instance != null && HeroCharacterSheetUI.Instance.IsOpen) return true;
            if (AdventureSkillTreeUI.Instance != null && AdventureSkillTreeUI.Instance.IsOpen) return true;
            if (HeroSkillsAbilitiesUI.Instance != null && HeroSkillsAbilitiesUI.Instance.IsOpen) return true;
            if (HeroEquipmentUI.Instance != null && HeroEquipmentUI.Instance.IsOpen) return true;
            if (TreasureChestUI.Instance != null && TreasureChestUI.Instance.IsOpen) return true;
            if (HeroLevelUpUI.Instance != null && HeroLevelUpUI.Instance.IsOpen) return true;
            if (Towns.UI.TownScreenUI.Instance != null && Towns.UI.TownScreenUI.Instance.IsOpen) return true;
            if (WorldInGameMenuUI.Instance != null && WorldInGameMenuUI.Instance.IsMenuOpen) return true;
            if (MultiplayerChatUI.Instance != null && MultiplayerChatUI.Instance.IsChatFocused) return true;
            return false;
        }

        // Same-frame Escape consumption guard so closing a modal never opens World Pause Menu or closes parent sheet on the same frame
        private static int _lastEscapeConsumedFrame = -1;
        public static void ConsumeEscapeThisFrame() => _lastEscapeConsumedFrame = Time.frameCount;
        public static bool WasEscapeConsumedThisFrame => _lastEscapeConsumedFrame == Time.frameCount;

        public static Sprite GetArtifactSlotIcon(ArtifactSlotType slotType)
        {
            string key = $"Icon_Slot_{slotType}";
            return GetOrCreateSprite(key, () => BuildIconArtifactSlot(slotType));
        }

        public static Sprite GetSecondarySkillIcon(SecondarySkillType skillType)
        {
            string key = $"Icon_Skill_{skillType}";
            return GetOrCreateSprite(key, () => BuildIconSecondarySkill(skillType));
        }

        public static Sprite GetPerkIcon(HeroPerk perk)
        {
            if (perk == null) return IconSkills;
            if (perk.Icon != null) return perk.Icon;
            string key = $"Icon_Perk_{perk.PerkId}";
            return GetOrCreateSprite(key, () => BuildIconPerk(perk));
        }

        public static Sprite GetAdventureSkillIcon(string nodeId)
        {
            if (string.IsNullOrEmpty(nodeId)) return IconSkillTree;
            if (nodeId.StartsWith("logistics")) return GetOrCreateSprite("Icon_Adv_Move", () => BuildIconAdventureNode(0));
            if (nodeId.StartsWith("pathfinding")) return GetOrCreateSprite("Icon_Adv_Path", () => BuildIconAdventureNode(1));
            if (nodeId.StartsWith("scouting")) return GetOrCreateSprite("Icon_Adv_Scout", () => BuildIconAdventureNode(2));
            if (nodeId.StartsWith("stealth")) return GetOrCreateSprite("Icon_Adv_Stealth", () => BuildIconAdventureNode(3));
            return IconSkillTree;
        }

        public static Sprite GetBuildingIcon(TownBuildingCategory category, int tier = 0)
        {
            switch (category)
            {
                case TownBuildingCategory.Economy:       return GetOrCreateSprite("Icon_Bldg_Economy", () => BuildIconBuilding(0));
                case TownBuildingCategory.Fortification: return GetOrCreateSprite("Icon_Bldg_Fort", () => BuildIconBuilding(1));
                case TownBuildingCategory.Magic:         return GetOrCreateSprite("Icon_Bldg_Magic", () => BuildIconBuilding(2));
                case TownBuildingCategory.Dwelling:      return GetCreaturePlaceholderIcon(Faction.Haven, Mathf.Clamp(tier, 1, 7));
                default:                                 return GetOrCreateSprite("Icon_Bldg_Utility", () => BuildIconBuilding(3));
            }
        }

        /// <summary>
        /// Returns a signature UI accent color for each faction (used for dwelling icon borders,
        /// heraldic trims, and atmospheric town backdrops).
        /// </summary>
        public static Color GetFactionAccentColor(Faction faction)
        {
            switch (faction)
            {
                case Faction.Haven:      return new Color(0.94f, 0.78f, 0.28f, 1f); // Radiant Gold
                case Faction.Necropolis: return new Color(0.32f, 0.86f, 0.52f, 1f); // Toxic Emerald
                case Faction.Inferno:    return new Color(0.96f, 0.42f, 0.14f, 1f); // Blazing Magma
                case Faction.Sylvan:     return new Color(0.34f, 0.82f, 0.44f, 1f); // Forest Emerald
                case Faction.Dungeon:    return new Color(0.68f, 0.34f, 0.96f, 1f); // Royal Amethyst
                case Faction.Academy:    return new Color(0.30f, 0.78f, 0.98f, 1f); // Arcane Cobalt-Cyan
                case Faction.Fortress:   return new Color(0.86f, 0.60f, 0.24f, 1f); // Dwarven Forge Bronze
                default:                 return new Color(0.76f, 0.70f, 0.56f, 1f); // Neutral Steel-Gold
            }
        }

        private static void EnsureDwellingCreatureCache()
        {
            if (_dwellingCreatureCache != null) return;
            _dwellingCreatureCache = new Dictionary<int, CreatureData>(160);

            CreatureData[] all = Resources.LoadAll<CreatureData>("");
            if (all == null) return;

            for (int i = 0; i < all.Length; i++)
            {
                CreatureData c = all[i];
                if (c == null) continue;
                // Town dwellings only cover Tiers 1-7; ignore Tier 8+ boss/special units cleanly
                if (c.Tier < 1 || c.Tier > 7) continue;
                int tier = c.Tier;
                int rank = Mathf.Clamp(GetUpgradeRank(c), 0, 2);
                int key = ((int)c.FactionType << 6) | (tier << 2) | rank;
                if (!_dwellingCreatureCache.ContainsKey(key))
                {
                    _dwellingCreatureCache[key] = c;
                }
            }
        }

        /// <summary>
        /// Resolves the miniature creature portrait for a faction's Tier 1-7 dwelling (Base or Upgraded).
        /// Uses assigned CreatureData.Icon, custom Creature_* PNG, or RuntimePortraitStudio 3D headshot.
        /// </summary>
        public static Sprite GetDwellingCreaturePortrait(Faction faction, int tier, bool isUpgraded)
        {
            EnsureDwellingCreatureCache();
            int clampedTier = Mathf.Clamp(tier, 1, 7);
            int targetRank = isUpgraded ? 1 : 0;
            int key = ((int)faction << 6) | (clampedTier << 2) | targetRank;

            CreatureData matched = null;
            if (!_dwellingCreatureCache.TryGetValue(key, out matched) || matched == null)
            {
                // Fallback to rank 0 if upgraded variant was not found
                int fallbackKey = ((int)faction << 6) | (clampedTier << 2);
                _dwellingCreatureCache.TryGetValue(fallbackKey, out matched);
            }

            return matched != null ? LoadRealCreaturePortrait(matched) : null;
        }

        /// <summary>
        /// Checks strict PNG override priority for a Town Building icon across Resources/UI and Resources/UI/Towns:
        /// 1. Icon_Bldg_&lt;buildingId&gt;  2. Icon_Bldg_&lt;Faction&gt;_&lt;Type&gt;  3. Icon_Bldg_&lt;Type&gt;.
        /// </summary>
        public static bool TryLoadCustomBuildingIconOverride(TownBuildingDefinition building, Faction faction, out Sprite overrideSprite)
        {
            overrideSprite = null;
            if (building == null) return false;

            if (!string.IsNullOrEmpty(building.buildingId))
            {
                overrideSprite = LoadOverrideSprite("Icon_Bldg_" + building.buildingId);
                if (overrideSprite != null) return true;
            }

            overrideSprite = LoadOverrideSprite($"Icon_Bldg_{faction}_{building.buildingType}");
            if (overrideSprite != null) return true;

            overrideSprite = LoadOverrideSprite($"Icon_Bldg_{building.buildingType}");
            return overrideSprite != null;
        }

        /// <summary>
        /// Returns a distinct, high-contrast procedural icon (or real creature portrait for Dwellings)
        /// for every TownBuildingType & Faction, always checking Icon_Bldg_&lt;buildingId&gt;,
        /// Icon_Bldg_&lt;Faction&gt;_&lt;Type&gt;, and Icon_Bldg_&lt;Type&gt; PNG overrides first.
        /// </summary>
        public static Sprite GetSpecificBuildingIcon(TownBuildingDefinition building, Faction faction)
        {
            if (building == null) return GetBuildingIcon(TownBuildingCategory.Utility);

            string idKey = !string.IsNullOrEmpty(building.buildingId) ? ("Icon_Bldg_" + building.buildingId) : "";
            string factionKey = $"Icon_Bldg_{faction}_{building.buildingType}";
            string cacheKey = !string.IsNullOrEmpty(idKey) ? idKey : factionKey;

            if (_spriteCache.TryGetValue(cacheKey, out Sprite cached) && cached != null)
            {
                return cached;
            }

            if (TryLoadCustomBuildingIconOverride(building, faction, out Sprite overrideSpecific))
            {
                _spriteCache[cacheKey] = overrideSpecific;
                return overrideSpecific;
            }

            Sprite generated = BuildSpecificBuildingIcon(building, faction);
            if (generated != null)
            {
                generated.name = cacheKey;
                _spriteCache[cacheKey] = generated;
            }
            return generated;
        }

        /// <summary>
        /// Returns a 64x64 heraldic faction crest icon for all 7 playable factions + Neutrals,
        /// checking LoadOverrideSprite("Icon_Faction_" + faction) strictly first.
        /// </summary>
        public static Sprite GetFactionCrestIcon(Faction faction)
        {
            string key = "Icon_Faction_" + faction;
            return GetOrCreateSprite(key, () => BuildIconFaction(faction));
        }

        public static Sprite GetFactionIcon(Faction faction)
        {
            return GetFactionCrestIcon(faction);
        }

        public static Sprite GetTownPortraitSprite(Faction faction)
        {
            string key = "TownPortrait_" + faction;
            return GetOrCreateSprite(key, () => BuildTownPortraitSprite(faction));
        }

        /// <summary>
        /// Returns a cached 512x256 faction-themed procedural horizon/sky silhouette texture
        /// used as the atmospheric Town Screen fallback when no TownBg_&lt;Faction&gt;.mp4 or PNG exists.
        /// </summary>
        public static Sprite GetTownBackdropFallbackSprite(Faction faction)
        {
            string key = "TownBackdropFallback_" + faction;
            return GetOrCreateSprite(key, () => BuildTownBackdropFallbackSprite(faction));
        }

        public static Sprite GetCreaturePlaceholderIcon(Faction faction, int tier, bool isUpgraded = false)
        {
            int clamped = Mathf.Clamp(tier, 1, 7);
            string key = isUpgraded ? $"Icon_Creature_{faction}_T{clamped}_Up" : $"Icon_Creature_{faction}_T{clamped}";
            return GetOrCreateSprite(key, () => BuildIconCreatureTier(faction, clamped, isUpgraded));
        }

        // =====================================================================
        // HIGH-LEVEL STYLING HELPERS
        // =====================================================================
        public static void ApplyParchmentPanel(Image img, bool rolledScroll = true)
        {
            if (img == null) return;
            img.sprite = rolledScroll ? ParchmentScrollSprite : ParchmentCardSprite;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
        }

        public static void ApplyIronPanel(Image img)
        {
            if (img == null) return;
            img.sprite = DarkIronPanelSprite;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
        }

        public static void ApplyInnerWell(Image img)
        {
            if (img == null) return;
            img.sprite = InnerWellSprite;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
        }

        public static void ApplyBronzeFrame(Image img)
        {
            if (img == null) return;
            img.sprite = BronzeFrameSprite;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
        }

        public static void ApplyScrollButton(Button btn, TextMeshProUGUI label = null, bool isDestructive = false)
        {
            if (btn == null) return;
            Image img = btn.GetComponent<Image>();
            if (img != null)
            {
                img.sprite = BtnScrollNormal;
                img.type = Image.Type.Sliced;
                img.color = Color.white;
            }

            btn.transition = Selectable.Transition.SpriteSwap;
            btn.spriteState = new SpriteState
            {
                highlightedSprite = BtnScrollHover,
                selectedSprite = BtnScrollHover,
                pressedSprite = BtnScrollPressed,
                disabledSprite = BtnScrollDisabled
            };

            if (label == null) label = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null)
            {
                label.color = isDestructive ? WaxCrimsonDark : InkDark;
                label.fontStyle = FontStyles.Bold;
                label.raycastTarget = false;
            }
        }

        public static void ApplyIronButton(Button btn, TextMeshProUGUI label = null, bool primaryAccent = false, bool destructiveAccent = false)
        {
            if (btn == null) return;
            Image img = btn.GetComponent<Image>();

            if (destructiveAccent)
            {
                if (img != null)
                {
                    img.sprite = BtnWaxSealNormal;
                    img.type = Image.Type.Sliced;
                    img.color = Color.white;
                }
                btn.transition = Selectable.Transition.SpriteSwap;
                btn.spriteState = new SpriteState
                {
                    highlightedSprite = BtnWaxSealHover,
                    selectedSprite = BtnWaxSealHover,
                    pressedSprite = BtnWaxSealPressed,
                    disabledSprite = BtnIronDisabled
                };
            }
            else if (primaryAccent)
            {
                if (img != null)
                {
                    img.sprite = BtnAccentNormal;
                    img.type = Image.Type.Sliced;
                    img.color = Color.white;
                }
                btn.transition = Selectable.Transition.SpriteSwap;
                btn.spriteState = new SpriteState
                {
                    highlightedSprite = BtnAccentHover,
                    selectedSprite = BtnAccentHover,
                    pressedSprite = BtnAccentPressed,
                    disabledSprite = BtnIronDisabled
                };
            }
            else
            {
                if (img != null)
                {
                    img.sprite = BtnIronNormal;
                    img.type = Image.Type.Sliced;
                    img.color = Color.white;
                }
                btn.transition = Selectable.Transition.SpriteSwap;
                btn.spriteState = new SpriteState
                {
                    highlightedSprite = BtnIronHover,
                    selectedSprite = BtnIronHover,
                    pressedSprite = BtnIronPressed,
                    disabledSprite = BtnIronDisabled
                };
            }

            if (label == null) label = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null)
            {
                label.color = btn.interactable ? (primaryAccent ? GoldHighlight : IvoryLight) : new Color(0.55f, 0.50f, 0.44f, 0.8f);
                label.fontStyle = FontStyles.Bold;
                label.raycastTarget = false;
            }
        }

        public static void ApplyCloseButton(Button btn)
        {
            if (btn == null) return;
            Image bg = btn.GetComponent<Image>();
            if (bg != null)
            {
                bg.sprite = BtnWaxSealNormal;
                bg.type = Image.Type.Simple;
                bg.preserveAspect = true;
                bg.color = Color.white;
            }

            btn.transition = Selectable.Transition.SpriteSwap;
            btn.spriteState = new SpriteState
            {
                highlightedSprite = BtnWaxSealHover,
                selectedSprite = BtnWaxSealHover,
                pressedSprite = BtnWaxSealPressed,
                disabledSprite = BtnWaxSealPressed
            };

            // Hide or clear any legacy TMP close-glyph text so zero missing-glyph boxes ever appear
            var legacyTexts = btn.GetComponentsInChildren<TextMeshProUGUI>(true);
            for (int i = 0; i < legacyTexts.Length; i++)
            {
                legacyTexts[i].text = "";
                legacyTexts[i].gameObject.SetActive(false);
            }

            Transform existingIcon = btn.transform.Find("CloseGlyphIcon");
            Image iconImg;
            if (existingIcon == null)
            {
                GameObject iconObj = new GameObject("CloseGlyphIcon", typeof(RectTransform), typeof(Image));
                iconObj.transform.SetParent(btn.transform, false);
                RectTransform rt = iconObj.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.22f, 0.22f);
                rt.anchorMax = new Vector2(0.78f, 0.78f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                iconImg = iconObj.GetComponent<Image>();
            }
            else
            {
                iconImg = existingIcon.GetComponent<Image>();
            }

            if (iconImg != null)
            {
                iconImg.sprite = IconClose;
                iconImg.preserveAspect = true;
                iconImg.color = IvoryLight;
                iconImg.raycastTarget = false;
            }
        }

        public static GameObject CreateOrnateDivider(Transform parent, float height = 10f)
        {
            GameObject div = new GameObject("OrnateDivider", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            div.transform.SetParent(parent, false);
            Image img = div.GetComponent<Image>();
            img.sprite = OrnateDividerSprite;
            img.preserveAspect = false;
            img.color = Color.white;
            img.raycastTarget = false;

            LayoutElement le = div.GetComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;
            le.flexibleHeight = 0f;
            return div;
        }

        public static Image AttachButtonLeftIcon(Button btn, Sprite iconSprite, float iconSize = 22f, float leftPadding = 12f)
        {
            if (btn == null || iconSprite == null) return null;
            Transform existing = btn.transform.Find("BtnIcon");
            Image iconImg;
            if (existing == null)
            {
                GameObject go = new GameObject("BtnIcon", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(btn.transform, false);
                RectTransform rt = go.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0f, 0.5f);
                rt.anchorMax = new Vector2(0f, 0.5f);
                rt.pivot = new Vector2(0f, 0.5f);
                rt.anchoredPosition = new Vector2(leftPadding, 0f);
                rt.sizeDelta = new Vector2(iconSize, iconSize);
                iconImg = go.GetComponent<Image>();
            }
            else
            {
                iconImg = existing.GetComponent<Image>();
            }
            iconImg.sprite = iconSprite;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            var lbl = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (lbl != null)
            {
                RectTransform lrt = lbl.GetComponent<RectTransform>();
                lrt.anchorMin = Vector2.zero;
                lrt.anchorMax = Vector2.one;
                lrt.offsetMin = new Vector2(leftPadding + iconSize + 6f, 0f);
                lrt.offsetMax = new Vector2(-8f, 0f);
            }
            return iconImg;
        }

        public static void StyleDropdown(TMP_Dropdown dd)
        {
            if (dd == null) return;
            Image bg = dd.GetComponent<Image>();
            if (bg != null) ApplyInnerWell(bg);

            if (dd.captionText != null)
            {
                dd.captionText.color = IvoryLight;
                dd.captionText.fontSize = 18f;
            }
            if (dd.itemText != null)
            {
                dd.itemText.color = IvoryLight;
                dd.itemText.fontSize = 17f;
            }

            ApplyDropdownArrowAndCheckmark(dd, BronzeBright, GoldHighlight);

            if (dd.template != null)
            {
                Image tplImg = dd.template.GetComponent<Image>();
                if (tplImg != null) ApplyIronPanel(tplImg);
                var itemImgs = dd.template.GetComponentsInChildren<Image>(true);
                for (int i = 0; i < itemImgs.Length; i++)
                {
                    Image im = itemImgs[i];
                    if (im.gameObject == dd.template.gameObject) continue;
                    if (im.gameObject.name.IndexOf("Checkmark", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    im.color = new Color(0.14f, 0.12f, 0.10f, 0.96f);
                }
            }
        }

        public static void ApplyParchmentModalBackdrop(GameObject panel)
        {
            if (panel == null) return;

            Image outerImg = panel.GetComponent<Image>() ?? panel.AddComponent<Image>();
            ApplyIronPanel(outerImg);

            Outline outerOutline = panel.GetComponent<Outline>() ?? panel.AddComponent<Outline>();
            outerOutline.effectColor = BronzeMid;
            outerOutline.effectDistance = new Vector2(2f, -2f);

            Shadow panelShadow = panel.GetComponent<Shadow>() ?? panel.AddComponent<Shadow>();
            panelShadow.effectColor = new Color(0f, 0f, 0f, 0.82f);
            panelShadow.effectDistance = new Vector2(8f, -10f);

            Transform existingSheet = panel.transform.Find("ParchmentInnerSheet");
            GameObject sheetObj = existingSheet != null
                ? existingSheet.gameObject
                : new GameObject("ParchmentInnerSheet", typeof(RectTransform), typeof(Image));
            sheetObj.transform.SetParent(panel.transform, false);
            sheetObj.transform.SetSiblingIndex(0);

            RectTransform sheetRect = sheetObj.GetComponent<RectTransform>();
            sheetRect.anchorMin = Vector2.zero;
            sheetRect.anchorMax = Vector2.one;
            sheetRect.offsetMin = new Vector2(12f, 12f);
            sheetRect.offsetMax = new Vector2(-12f, -12f);

            Image sheetImg = sheetObj.GetComponent<Image>();
            ApplyParchmentPanel(sheetImg, rolledScroll: false);
            sheetImg.color = new Color(1.04f, 1.00f, 0.94f, 1f); // Warm aged parchment #E8D9B5
            sheetImg.raycastTarget = false;

            Outline innerBorder = sheetObj.GetComponent<Outline>() ?? sheetObj.AddComponent<Outline>();
            innerBorder.effectColor = BronzeDark;
            innerBorder.effectDistance = new Vector2(1.5f, -1.5f);
        }

        public static void StyleParchmentInsetBox(Image img)
        {
            if (img == null) return;
            img.sprite = ParchmentCardSprite;
            img.type = Image.Type.Sliced;
            img.color = new Color(0.89f, 0.82f, 0.68f, 0.98f); // Inset darker parchment

            Outline outline = img.GetComponent<Outline>() ?? img.gameObject.AddComponent<Outline>();
            outline.effectColor = BronzeDark;
            outline.effectDistance = new Vector2(1.4f, -1.4f);
        }

        public static void StyleParchmentDropdown(TMP_Dropdown dd)
        {
            if (dd == null) return;

            Color inkSepia = new Color(0.137f, 0.102f, 0.071f, 1f);     // #231A12
            Color creamBg  = new Color(0.953f, 0.906f, 0.792f, 1f);     // #F3E7CA
            Color arrowInk = new Color(0.290f, 0.200f, 0.098f, 1f);     // #4A3319
            Color listBg   = new Color(0.918f, 0.859f, 0.722f, 1f);     // #EADBB8
            Color hoverGold = new Color(0.957f, 0.843f, 0.518f, 1f);    // #F4D784

            Image bg = dd.GetComponent<Image>();
            if (bg != null)
            {
                bg.sprite = null;
                bg.type = Image.Type.Simple;
                bg.color = creamBg;
            }

            Outline ddOutline = dd.GetComponent<Outline>() ?? dd.gameObject.AddComponent<Outline>();
            ddOutline.effectColor = BronzeDark;
            ddOutline.effectDistance = new Vector2(1.6f, -1.6f);

            var cb = dd.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.03f, 1.01f, 0.96f, 1f);
            cb.pressedColor = new Color(0.90f, 0.84f, 0.70f, 1f);
            cb.selectedColor = Color.white;
            dd.colors = cb;

            if (dd.captionText != null)
            {
                dd.captionText.color = inkSepia;
                dd.captionText.fontSize = 18.5f;
                dd.captionText.fontStyle = FontStyles.Bold;
                dd.captionText.alignment = TextAlignmentOptions.MidlineLeft;
                RectTransform capRect = dd.captionText.rectTransform;
                capRect.anchorMin = Vector2.zero;
                capRect.anchorMax = Vector2.one;
                capRect.offsetMin = new Vector2(14f, 2f);
                capRect.offsetMax = new Vector2(-38f, -2f);
            }

            ApplyDropdownArrowAndCheckmark(dd, arrowInk, WaxCrimsonDark);

            if (dd.itemText != null)
            {
                dd.itemText.color = inkSepia;
                dd.itemText.fontSize = 17.5f;
                dd.itemText.fontStyle = FontStyles.Normal;
                dd.itemText.alignment = TextAlignmentOptions.MidlineLeft;
            }

            bool hasOptionIcons = false;
            if (dd.options != null)
            {
                for (int i = 0; i < dd.options.Count; i++)
                {
                    if (dd.options[i] != null && dd.options[i].image != null)
                    {
                        hasOptionIcons = true;
                        break;
                    }
                }
            }

            if (dd.template != null)
            {
                Image tplImg = dd.template.GetComponent<Image>();
                if (tplImg != null)
                {
                    tplImg.sprite = null;
                    tplImg.type = Image.Type.Simple;
                    tplImg.color = listBg;
                }

                Outline tplOut = dd.template.GetComponent<Outline>() ?? dd.template.gameObject.AddComponent<Outline>();
                tplOut.effectColor = BronzeDark;
                tplOut.effectDistance = new Vector2(2f, -2f);

                Shadow tplShad = dd.template.GetComponent<Shadow>() ?? dd.template.gameObject.AddComponent<Shadow>();
                tplShad.effectColor = new Color(0f, 0f, 0f, 0.55f);
                tplShad.effectDistance = new Vector2(3f, -5f);

                Toggle itemToggle = dd.template.GetComponentInChildren<Toggle>(true);
                if (itemToggle != null)
                {
                    var tcb = itemToggle.colors;
                    tcb.normalColor = new Color(0.945f, 0.894f, 0.776f, 1f);
                    tcb.highlightedColor = hoverGold;
                    tcb.pressedColor = new Color(0.88f, 0.75f, 0.42f, 1f);
                    tcb.selectedColor = new Color(0.95f, 0.87f, 0.62f, 1f);
                    itemToggle.colors = tcb;

                    if (itemToggle.targetGraphic is Image itemBg)
                    {
                        itemBg.sprite = null;
                        itemBg.color = Color.white;
                    }

                    RectTransform itemRt = itemToggle.GetComponent<RectTransform>();
                    if (itemRt != null && itemRt.sizeDelta.y < 38f)
                    {
                        itemRt.sizeDelta = new Vector2(itemRt.sizeDelta.x, 40f);
                    }

                    // Guard 3: Clean icon sizing & padding inside dropdown item template so lock/faction icons never overlap text
                    if (hasOptionIcons)
                    {
                        Image itemIconImg = dd.itemImage;
                        if (itemIconImg == null)
                        {
                            Transform existingIcon = itemToggle.transform.Find("ItemIcon");
                            GameObject iconObj = existingIcon != null
                                ? existingIcon.gameObject
                                : new GameObject("ItemIcon", typeof(RectTransform), typeof(Image));
                            iconObj.transform.SetParent(itemToggle.transform, false);
                            itemIconImg = iconObj.GetComponent<Image>();
                            dd.itemImage = itemIconImg;
                        }

                        if (itemIconImg != null)
                        {
                            RectTransform icRect = itemIconImg.rectTransform;
                            icRect.anchorMin = new Vector2(0f, 0.5f);
                            icRect.anchorMax = new Vector2(0f, 0.5f);
                            icRect.pivot = new Vector2(0f, 0.5f);
                            icRect.anchoredPosition = new Vector2(28f, 0f);
                            icRect.sizeDelta = new Vector2(20f, 20f);
                            itemIconImg.preserveAspect = true;
                            itemIconImg.color = Color.white;
                            itemIconImg.raycastTarget = false;
                        }

                        if (dd.itemText != null)
                        {
                            RectTransform lblRect = dd.itemText.rectTransform;
                            lblRect.anchorMin = Vector2.zero;
                            lblRect.anchorMax = Vector2.one;
                            lblRect.offsetMin = new Vector2(56f, 2f);
                            lblRect.offsetMax = new Vector2(-12f, -2f);
                        }
                    }
                    else if (dd.itemText != null)
                    {
                        RectTransform lblRect = dd.itemText.rectTransform;
                        lblRect.anchorMin = Vector2.zero;
                        lblRect.anchorMax = Vector2.one;
                        lblRect.offsetMin = new Vector2(30f, 2f);
                        lblRect.offsetMax = new Vector2(-12f, -2f);
                    }
                }

                // Style scrollbar cleanly if present inside dropdown template
                Scrollbar sb = dd.template.GetComponentInChildren<Scrollbar>(true);
                if (sb != null)
                {
                    Image sbBg = sb.GetComponent<Image>();
                    if (sbBg != null) sbBg.color = new Color(0.80f, 0.72f, 0.56f, 1f);
                    if (sb.handleRect != null)
                    {
                        Image hImg = sb.handleRect.GetComponent<Image>();
                        if (hImg != null) hImg.color = BronzeDark;
                    }
                }
            }
        }

        private static void ApplyDropdownArrowAndCheckmark(TMP_Dropdown dd, Color arrowColor, Color checkColor)
        {
            if (dd == null) return;

            Transform arrowTrans = dd.transform.Find("Arrow");
            if (arrowTrans != null)
            {
                Image arrowImg = arrowTrans.GetComponent<Image>();
                if (arrowImg != null)
                {
                    arrowImg.sprite = IconDropdownChevron;
                    arrowImg.type = Image.Type.Simple;
                    arrowImg.preserveAspect = true;
                    arrowImg.color = arrowColor;
                    arrowImg.raycastTarget = false;

                    RectTransform aRect = arrowImg.rectTransform;
                    aRect.anchorMin = new Vector2(1f, 0.5f);
                    aRect.anchorMax = new Vector2(1f, 0.5f);
                    aRect.pivot = new Vector2(0.5f, 0.5f);
                    aRect.anchoredPosition = new Vector2(-20f, 0f);
                    aRect.sizeDelta = new Vector2(18f, 18f);
                }
            }

            if (dd.template != null)
            {
                var imgs = dd.template.GetComponentsInChildren<Image>(true);
                for (int i = 0; i < imgs.Length; i++)
                {
                    if (imgs[i] != null && imgs[i].gameObject.name.IndexOf("Checkmark", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        imgs[i].sprite = IconCheck;
                        imgs[i].type = Image.Type.Simple;
                        imgs[i].preserveAspect = true;
                        imgs[i].color = checkColor;
                    }
                }
            }
        }

        public static void StyleParchmentInputField(TMP_InputField input)
        {
            if (input == null) return;

            Color inkSepia        = new Color(0.137f, 0.102f, 0.071f, 1f);    // #231A12
            Color creamBg         = new Color(0.953f, 0.906f, 0.792f, 1f);    // #F3E7CA
            Color placeholderInk  = new Color(0.431f, 0.357f, 0.271f, 0.85f); // #6E5B45
            Color selectionGold   = new Color(0.86f, 0.70f, 0.28f, 0.42f);

            Image bg = input.GetComponent<Image>();
            if (bg != null)
            {
                bg.sprite = null;
                bg.type = Image.Type.Simple;
                bg.color = creamBg;
            }

            Outline inOutline = input.GetComponent<Outline>() ?? input.gameObject.AddComponent<Outline>();
            inOutline.effectColor = BronzeDark;
            inOutline.effectDistance = new Vector2(1.6f, -1.6f);

            // Guard 1: High-contrast sepia caret, translucent gold selection, and muted sepia placeholder
            input.customCaretColor = true;
            input.caretColor = inkSepia;
            input.caretWidth = 2;
            input.selectionColor = selectionGold;

            if (input.textComponent != null)
            {
                input.textComponent.color = inkSepia;
                input.textComponent.fontSize = 19f;
                input.textComponent.fontStyle = FontStyles.Bold;
                input.textComponent.alignment = TextAlignmentOptions.MidlineLeft;
            }
            if (input.placeholder is TextMeshProUGUI ph)
            {
                ph.color = placeholderInk;
                ph.fontSize = 18f;
                ph.alignment = TextAlignmentOptions.MidlineLeft;
            }
        }

        public static void StyleInputField(TMP_InputField input)
        {
            if (input == null) return;
            Image bg = input.GetComponent<Image>();
            if (bg != null) ApplyInnerWell(bg);
            if (input.textComponent != null)
            {
                input.textComponent.color = GoldHighlight;
            }
            if (input.placeholder is TextMeshProUGUI ph)
            {
                ph.color = new Color(0.70f, 0.63f, 0.52f, 0.55f);
            }
        }

        public static void StyleSlider(Slider slider)
        {
            if (slider == null) return;
            Image bg = slider.GetComponent<Image>();
            if (bg != null) ApplyInnerWell(bg);
            var colors = slider.colors;
            colors.normalColor = BronzeBright;
            colors.highlightedColor = GoldHighlight;
            colors.pressedColor = BronzeDark;
            slider.colors = colors;
        }

        public static void StyleParchmentSlider(Slider slider)
        {
            if (slider == null) return;

            // Clean recessed parchment track
            Image bg = slider.GetComponent<Image>();
            if (bg != null)
            {
                bg.sprite = null;
                bg.type = Image.Type.Simple;
                bg.color = new Color(0.80f, 0.71f, 0.54f, 1f);
            }

            Outline trackOutline = slider.GetComponent<Outline>() ?? slider.gameObject.AddComponent<Outline>();
            trackOutline.effectColor = BronzeDark;
            trackOutline.effectDistance = new Vector2(1.4f, -1.4f);

            // Ensure visible Fill Area if scene-built slider only had a bare Image
            if (slider.fillRect == null)
            {
                GameObject fillArea = new GameObject("FillArea", typeof(RectTransform));
                fillArea.transform.SetParent(slider.transform, false);
                RectTransform faRt = fillArea.GetComponent<RectTransform>();
                faRt.anchorMin = Vector2.zero;
                faRt.anchorMax = Vector2.one;
                faRt.offsetMin = new Vector2(4f, 4f);
                faRt.offsetMax = new Vector2(-4f, -4f);

                GameObject fillObj = new GameObject("Fill", typeof(RectTransform), typeof(Image));
                fillObj.transform.SetParent(fillArea.transform, false);
                RectTransform fRt = fillObj.GetComponent<RectTransform>();
                fRt.anchorMin = Vector2.zero;
                fRt.anchorMax = Vector2.one;
                fRt.offsetMin = Vector2.zero;
                fRt.offsetMax = Vector2.zero;
                Image fImg = fillObj.GetComponent<Image>();
                fImg.color = BronzeMid;
                fImg.raycastTarget = false;
                slider.fillRect = fRt;
            }
            else
            {
                Image fImg = slider.fillRect.GetComponent<Image>();
                if (fImg != null) fImg.color = BronzeMid;
            }

            // Ensure visible bronze/gold sliding handle knob
            if (slider.handleRect == null)
            {
                GameObject handleArea = new GameObject("HandleSlideArea", typeof(RectTransform));
                handleArea.transform.SetParent(slider.transform, false);
                RectTransform haRt = handleArea.GetComponent<RectTransform>();
                haRt.anchorMin = Vector2.zero;
                haRt.anchorMax = Vector2.one;
                haRt.offsetMin = new Vector2(10f, 0f);
                haRt.offsetMax = new Vector2(-10f, 0f);

                GameObject handleObj = new GameObject("Handle", typeof(RectTransform), typeof(Image));
                handleObj.transform.SetParent(handleArea.transform, false);
                RectTransform hRt = handleObj.GetComponent<RectTransform>();
                hRt.sizeDelta = new Vector2(20f, 32f);
                Image hImg = handleObj.GetComponent<Image>();
                hImg.color = GoldHighlight;
                Outline hOut = handleObj.AddComponent<Outline>();
                hOut.effectColor = new Color(0.24f, 0.16f, 0.08f, 1f);
                hOut.effectDistance = new Vector2(1.5f, -1.5f);
                slider.handleRect = hRt;
                slider.targetGraphic = hImg;
            }
            else
            {
                Image hImg = slider.handleRect.GetComponent<Image>();
                if (hImg != null) hImg.color = GoldHighlight;
            }

            var colors = slider.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.06f, 1.02f, 0.92f, 1f);
            colors.pressedColor = BronzeBright;
            slider.colors = colors;
        }

        public static void StyleParchmentToggle(Toggle toggle)
        {
            if (toggle == null) return;

            Color inkSepia = new Color(0.137f, 0.102f, 0.071f, 1f); // #231A12
            Color creamBg  = new Color(0.953f, 0.906f, 0.792f, 1f); // #F3E7CA

            Transform existingBox = toggle.transform.Find("CheckBox");
            GameObject boxObj = existingBox != null
                ? existingBox.gameObject
                : new GameObject("CheckBox", typeof(RectTransform), typeof(Image));
            boxObj.transform.SetParent(toggle.transform, false);
            RectTransform brt = boxObj.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0f, 0.5f);
            brt.anchorMax = new Vector2(0f, 0.5f);
            brt.pivot = new Vector2(0f, 0.5f);
            brt.anchoredPosition = new Vector2(6f, 0f);
            brt.sizeDelta = new Vector2(28f, 28f);

            Image boxImg = boxObj.GetComponent<Image>() ?? boxObj.AddComponent<Image>();
            boxImg.sprite = null;
            boxImg.color = creamBg;
            Outline boxOut = boxObj.GetComponent<Outline>() ?? boxObj.AddComponent<Outline>();
            boxOut.effectColor = BronzeDark;
            boxOut.effectDistance = new Vector2(1.6f, -1.6f);
            toggle.targetGraphic = boxImg;

            Transform existingMark = boxObj.transform.Find("Checkmark");
            GameObject markObj = existingMark != null
                ? existingMark.gameObject
                : new GameObject("Checkmark", typeof(RectTransform), typeof(Image));
            markObj.transform.SetParent(boxObj.transform, false);
            RectTransform mrt = markObj.GetComponent<RectTransform>();
            mrt.anchorMin = new Vector2(0.12f, 0.12f);
            mrt.anchorMax = new Vector2(0.88f, 0.88f);
            mrt.offsetMin = Vector2.zero;
            mrt.offsetMax = Vector2.zero;

            Image markImg = markObj.GetComponent<Image>() ?? markObj.AddComponent<Image>();
            markImg.sprite = IconCheck;
            markImg.preserveAspect = true;
            markImg.color = WaxCrimsonDark;
            markImg.raycastTarget = false;
            toggle.graphic = markImg;

            var txt = toggle.GetComponentInChildren<TextMeshProUGUI>(true);
            if (txt != null)
            {
                txt.color = inkSepia;
                txt.fontSize = 20f;
                txt.fontStyle = FontStyles.Bold;
                txt.alignment = TextAlignmentOptions.MidlineLeft;
                RectTransform tRt = txt.rectTransform;
                tRt.anchorMin = Vector2.zero;
                tRt.anchorMax = Vector2.one;
                tRt.offsetMin = new Vector2(46f, 0f);
                tRt.offsetMax = Vector2.zero;
            }
        }

        // =====================================================================
        // PROCEDURAL 9-SLICE CHROME GENERATORS
        // =====================================================================
        private static float HashNoise(int x, int y)
        {
            int n = x * 374761393 + y * 668265263;
            n = (n ^ (n >> 13)) * 1274126177;
            return ((n ^ (n >> 16)) & 0x7FFF) / 32767f;
        }

        private static float SmoothNoise(float x, float y)
        {
            int ix = Mathf.FloorToInt(x);
            int iy = Mathf.FloorToInt(y);
            float fx = x - ix;
            float fy = y - iy;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = HashNoise(ix, iy);
            float b = HashNoise(ix + 1, iy);
            float c = HashNoise(ix, iy + 1);
            float d = HashNoise(ix + 1, iy + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        private static Sprite BuildParchmentScrollSprite()
        {
            int w = 96, h = 96;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color[w * h];

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float grain = SmoothNoise(x * 0.25f, y * 0.25f) * 0.08f + SmoothNoise(x * 0.08f, y * 0.08f) * 0.06f - 0.07f;
                    float edgeDistX = Mathf.Min(x, w - 1 - x) / 18f;
                    float edgeDistY = Mathf.Min(y, h - 1 - y) / 20f;
                    float edgeVignette = Mathf.Clamp01(Mathf.Min(edgeDistX, edgeDistY));

                    Color col = Color.Lerp(ParchmentDark, ParchmentLight, Mathf.Clamp01(edgeVignette * 0.85f + 0.15f));
                    col.r = Mathf.Clamp01(col.r + grain);
                    col.g = Mathf.Clamp01(col.g + grain * 0.9f);
                    col.b = Mathf.Clamp01(col.b + grain * 0.75f);

                    // Top & bottom curled scroll roll cylinder shading (rows 0..13 and h-14..h-1)
                    int topDist = h - 1 - y;
                    int botDist = y;
                    int rollDist = Mathf.Min(topDist, botDist);
                    if (rollDist < 13)
                    {
                        float t = rollDist / 12f; // 0 at outer lip, 1 at crease
                        float cyl = Mathf.Sin(t * Mathf.PI);
                        col = Color.Lerp(ParchmentEdge, ParchmentLight * 1.06f, cyl * 0.85f);
                        if (rollDist == 12 || rollDist == 11)
                            col = Color.Lerp(col, ParchmentEdge, 0.55f); // Roll crease shadow
                    }

                    // Ornate dark bronze-ink outer & inner rules
                    int bx = Mathf.Min(x, w - 1 - x);
                    int by = Mathf.Min(y, h - 1 - y);
                    int bMin = Mathf.Min(bx, by);

                    if (bMin <= 1) col = new Color(0.22f, 0.15f, 0.09f, 0.98f);
                    else if (bMin == 2 || bMin == 3) col = BronzeMid;
                    else if (bMin == 4) col = ParchmentEdge;
                    else if (bx == 8 && by >= 13 || (by == 15 && bx >= 8))
                        col = Color.Lerp(col, BronzeDark, 0.45f);

                    pixels[y * w + x] = col;
                }
            }
            tex.SetPixels(pixels);
            return CreateClampedSprite(tex, new Vector4(18, 20, 18, 20));
        }

        private static Sprite BuildParchmentCardSprite()
        {
            int w = 64, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color[w * h];

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float grain = SmoothNoise(x * 0.28f, y * 0.28f) * 0.08f - 0.04f;
                    int bx = Mathf.Min(x, w - 1 - x);
                    int by = Mathf.Min(y, h - 1 - y);
                    int bMin = Mathf.Min(bx, by);

                    float vig = Mathf.Clamp01(bMin / 14f);
                    Color col = Color.Lerp(ParchmentMid * 0.88f, ParchmentLight, vig);
                    col.r = Mathf.Clamp01(col.r + grain);
                    col.g = Mathf.Clamp01(col.g + grain * 0.9f);
                    col.b = Mathf.Clamp01(col.b + grain * 0.75f);

                    if (bMin <= 1) col = ParchmentEdge;
                    else if (bMin == 2) col = BronzeMid;
                    else if (bMin == 5) col = Color.Lerp(col, BronzeDark, 0.55f);

                    pixels[y * w + x] = col;
                }
            }
            tex.SetPixels(pixels);
            return CreateClampedSprite(tex, new Vector4(12, 12, 12, 12));
        }

        private static Sprite BuildDarkIronPanelSprite()
        {
            int w = 64, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color[w * h];

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float grain = SmoothNoise(x * 0.35f, y * 0.35f) * 0.03f - 0.015f;
                    float vGrad = (float)y / (h - 1);
                    Color col = Color.Lerp(IronDark, IronMid, vGrad * 0.75f);
                    col.r = Mathf.Clamp01(col.r + grain);
                    col.g = Mathf.Clamp01(col.g + grain);
                    col.b = Mathf.Clamp01(col.b + grain);

                    int bx = Mathf.Min(x, w - 1 - x);
                    int by = Mathf.Min(y, h - 1 - y);
                    int bMin = Mathf.Min(bx, by);

                    if (bMin == 0) col = new Color(0.05f, 0.04f, 0.03f, 1f);
                    else if (bMin == 1 || bMin == 2)
                    {
                        bool topOrLeft = (y >= h - 3) || (x <= 2);
                        col = topOrLeft ? BronzeBright : BronzeDark;
                    }
                    else if (bMin == 3) col = new Color(0.07f, 0.05f, 0.04f, 1f);
                    else if (bMin == 5) col = Color.Lerp(col, BronzeDark, 0.45f);

                    // Corner bronze rivets
                    if ((bx >= 4 && bx <= 7) && (by >= 4 && by <= 7))
                    {
                        float d = Vector2.Distance(new Vector2(bx, by), new Vector2(5.5f, 5.5f));
                        if (d < 1.9f) col = d < 1.1f ? GoldHighlight : BronzeDark;
                    }

                    pixels[y * w + x] = col;
                }
            }
            tex.SetPixels(pixels);
            return CreateClampedSprite(tex, new Vector4(14, 14, 14, 14));
        }

        private static Sprite BuildBronzeFrameSprite()
        {
            int w = 64, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color[w * h];

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int bx = Mathf.Min(x, w - 1 - x);
                    int by = Mathf.Min(y, h - 1 - y);
                    int bMin = Mathf.Min(bx, by);

                    Color col = new Color(0f, 0f, 0f, 0f);
                    if (bMin == 0) col = new Color(0.08f, 0.06f, 0.04f, 0.95f);
                    else if (bMin >= 1 && bMin <= 3)
                    {
                        bool hi = (y > h - 5) || (x < 4);
                        col = hi ? BronzeBright : BronzeMid;
                    }
                    else if (bMin == 4) col = BronzeDark;

                    pixels[y * w + x] = col;
                }
            }
            tex.SetPixels(pixels);
            return CreateClampedSprite(tex, new Vector4(12, 12, 12, 12));
        }

        private static Sprite BuildInnerWellSprite()
        {
            int w = 64, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color[w * h];

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int bx = Mathf.Min(x, w - 1 - x);
                    int by = Mathf.Min(y, h - 1 - y);
                    int bMin = Mathf.Min(bx, by);

                    Color col = InnerWellBg;
                    if (bMin == 0)
                    {
                        bool bottomOrRight = (y == 0) || (x == w - 1);
                        col = bottomOrRight ? BronzeDark * 0.9f : new Color(0.03f, 0.02f, 0.02f, 1f);
                    }
                    else if (bMin == 1)
                    {
                        col = BronzeDark * 0.65f;
                    }
                    else if (y >= h - 5 || x <= 4)
                    {
                        col = Color.Lerp(new Color(0.03f, 0.025f, 0.02f, 0.98f), col, Mathf.Min(h - 1 - y, x) / 5f);
                    }

                    pixels[y * w + x] = col;
                }
            }
            tex.SetPixels(pixels);
            return CreateClampedSprite(tex, new Vector4(10, 10, 10, 10));
        }

        private static Sprite BuildScrollButtonSprite(int state)
        {
            // 0 = Normal, 1 = Hover, 2 = Pressed, 3 = Disabled
            int w = 64, h = 40;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color[w * h];

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int bx = Mathf.Min(x, w - 1 - x);
                    int by = Mathf.Min(y, h - 1 - y);
                    int bMin = Mathf.Min(bx, by);

                    Color col;
                    if (state == 0)
                    {
                        col = new Color(0.32f, 0.22f, 0.12f, 0.10f);
                        if (bMin == 1) col = new Color(0.45f, 0.32f, 0.18f, 0.35f);
                    }
                    else if (state == 1)
                    {
                        float centerGlow = 1f - Mathf.Abs((y / (float)(h - 1)) - 0.5f) * 1.4f;
                        col = Color.Lerp(new Color(0.76f, 0.54f, 0.20f, 0.35f), new Color(0.96f, 0.78f, 0.36f, 0.58f), Mathf.Clamp01(centerGlow));
                        if (bMin == 0 || bMin == 1) col = BronzeDark;
                        else if (bx <= 5 && Mathf.Abs(y - h / 2) <= 4) col = BronzeMid;
                    }
                    else if (state == 2)
                    {
                        col = new Color(0.42f, 0.28f, 0.14f, 0.48f);
                        if (bMin <= 1) col = InkDark;
                    }
                    else
                    {
                        col = new Color(0.3f, 0.26f, 0.20f, 0.08f);
                    }

                    pixels[y * w + x] = col;
                }
            }
            tex.SetPixels(pixels);
            return CreateClampedSprite(tex, new Vector4(10, 10, 10, 10));
        }

        private static Sprite BuildIronButtonSprite(int state, bool accent)
        {
            int w = 64, h = 44;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color[w * h];

            Color baseBot = accent ? new Color(0.14f, 0.24f, 0.15f, 1f) : new Color(0.13f, 0.11f, 0.09f, 1f);
            Color baseTop = accent ? new Color(0.24f, 0.40f, 0.24f, 1f) : new Color(0.24f, 0.20f, 0.16f, 1f);
            Color rimCol  = BronzeMid;

            if (state == 1) // Hover
            {
                baseBot = accent ? new Color(0.20f, 0.35f, 0.20f, 1f) : new Color(0.22f, 0.18f, 0.13f, 1f);
                baseTop = accent ? new Color(0.34f, 0.54f, 0.32f, 1f) : new Color(0.36f, 0.29f, 0.20f, 1f);
                rimCol = GoldHighlight;
            }
            else if (state == 2) // Pressed
            {
                baseBot = new Color(0.09f, 0.08f, 0.07f, 1f);
                baseTop = new Color(0.14f, 0.12f, 0.10f, 1f);
                rimCol = BronzeDark;
            }
            else if (state == 3) // Disabled
            {
                baseBot = new Color(0.12f, 0.11f, 0.10f, 0.70f);
                baseTop = new Color(0.16f, 0.15f, 0.14f, 0.70f);
                rimCol = new Color(0.35f, 0.30f, 0.24f, 0.55f);
            }

            for (int y = 0; y < h; y++)
            {
                float t = (float)y / (h - 1);
                for (int x = 0; x < w; x++)
                {
                    int bx = Mathf.Min(x, w - 1 - x);
                    int by = Mathf.Min(y, h - 1 - y);
                    int bMin = Mathf.Min(bx, by);

                    Color col = Color.Lerp(baseBot, baseTop, t);
                    if (bMin == 0) col = new Color(0.05f, 0.04f, 0.03f, col.a);
                    else if (bMin == 1 || bMin == 2)
                    {
                        bool hi = (y >= h - 3) || (x <= 2);
                        col = hi ? rimCol : Color.Lerp(rimCol, Color.black, 0.42f);
                    }
                    else if (bMin == 3) col = Color.Lerp(col, Color.black, 0.45f);

                    pixels[y * w + x] = col;
                }
            }
            tex.SetPixels(pixels);
            return CreateClampedSprite(tex, new Vector4(10, 10, 10, 10));
        }

        private static Sprite BuildWaxSealSprite(int state)
        {
            int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            var pixels = new Color[s * s];

            Color core = state == 1 ? WaxCrimsonBright : (state == 2 ? WaxCrimsonDark : WaxCrimson);
            Color rim  = state == 1 ? GoldHighlight : BronzeMid;
            Vector2 center = new Vector2(31.5f, 31.5f);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    int bx = Mathf.Min(x, s - 1 - x);
                    int by = Mathf.Min(y, s - 1 - y);
                    int bMin = Mathf.Min(bx, by);

                    // Rounded beveled crimson seal plaque (works both Simple and 9-Sliced)
                    float cornerDist = 0f;
                    int r = 10;
                    if (bx < r && by < r)
                    {
                        cornerDist = Vector2.Distance(new Vector2(bx, by), new Vector2(r, r)) - r;
                    }

                    if (cornerDist > 0.8f)
                    {
                        pixels[y * s + x] = Color.clear;
                        continue;
                    }

                    float alpha = Mathf.Clamp01(0.8f - cornerDist);
                    float light = Mathf.Clamp01((y - x * 0.3f) / s + 0.25f);
                    Color col = Color.Lerp(WaxCrimsonDark, core * 1.15f, light);

                    float edgeMetric = cornerDist > -3f ? -cornerDist : bMin;
                    if (edgeMetric < 1.2f) col = new Color(0.12f, 0.04f, 0.04f, 1f);
                    else if (edgeMetric < 3.2f) col = rim;
                    else if (edgeMetric < 4.5f) col = WaxCrimsonDark;

                    // Subtle inner wax ring
                    float distCenter = Vector2.Distance(new Vector2(x, y), center);
                    if (Mathf.Abs(distCenter - 21f) < 1.3f)
                    {
                        col = Color.Lerp(col, rim, 0.45f);
                    }

                    col.a = alpha;
                    pixels[y * s + x] = col;
                }
            }
            tex.SetPixels(pixels);
            return CreateClampedSprite(tex, new Vector4(14, 14, 14, 14));
        }

        private static Sprite BuildOrnateDividerSprite()
        {
            int w = 128, h = 12;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color[w * h];
            float cy = (h - 1) * 0.5f;
            float cx = (w - 1) * 0.5f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Abs(x - cx) / cx; // 0 center -> 1 tip
                    float dy = Mathf.Abs(y - cy);
                    float lineAlpha = Mathf.Clamp01(1.4f - dy) * Mathf.Clamp01((1f - dx) * 1.35f);

                    // Central diamond flourish
                    float diamond = (Mathf.Abs(x - cx) * 0.65f + dy);
                    float dAlpha = Mathf.Clamp01(4.2f - diamond);

                    float a = Mathf.Max(lineAlpha * 0.85f, dAlpha);
                    Color c = dAlpha > 0.2f ? GoldHighlight : BronzeDark;
                    c.a = a;
                    pixels[y * w + x] = c;
                }
            }
            tex.SetPixels(pixels);
            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildArrowSprite(int dir)
        {
            // 0 = Down, 1 = Right, 2 = L-Branch (down then right)
            int s = 48;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            ClearTex(tex);

            if (dir == 0) // Downward arrow
            {
                DrawCapsule(tex, new Vector2(24, 43), new Vector2(24, 17), 4.8f, BronzeDark);
                DrawCapsule(tex, new Vector2(24, 43), new Vector2(24, 17), 3.0f, BronzeBright);
                DrawTriangle(tex, new Vector2(24, 4), new Vector2(11, 21), new Vector2(37, 21), BronzeDark);
                DrawTriangle(tex, new Vector2(24, 7), new Vector2(14, 19), new Vector2(34, 19), GoldHighlight);
            }
            else if (dir == 1) // Rightward arrow
            {
                DrawCapsule(tex, new Vector2(5, 24), new Vector2(31, 24), 4.5f, BronzeDark);
                DrawCapsule(tex, new Vector2(5, 24), new Vector2(31, 24), 2.8f, BronzeBright);
                DrawTriangle(tex, new Vector2(44, 24), new Vector2(27, 11), new Vector2(27, 37), BronzeDark);
                DrawTriangle(tex, new Vector2(41, 24), new Vector2(29, 14), new Vector2(29, 34), GoldHighlight);
            }
            else // Branch
            {
                DrawCapsule(tex, new Vector2(14, 44), new Vector2(14, 24), 3.5f, BronzeMid);
                DrawCapsule(tex, new Vector2(14, 24), new Vector2(33, 24), 3.5f, BronzeMid);
                DrawTriangle(tex, new Vector2(43, 24), new Vector2(29, 14), new Vector2(29, 34), GoldHighlight);
            }

            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildFallbackSunsetSprite()
        {
            int w = 256, h = 144;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color[w * h];

            Color horizon = new Color(0.45f, 0.18f, 0.08f, 1f);
            Color midSky  = new Color(0.20f, 0.09f, 0.09f, 1f);
            Color topSky  = new Color(0.06f, 0.05f, 0.08f, 1f);
            Color ground  = new Color(0.05f, 0.04f, 0.04f, 1f);

            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                for (int x = 0; x < w; x++)
                {
                    float nx = (float)x / (w - 1);
                    float cloud = SmoothNoise(x * 0.04f, y * 0.09f) * 0.18f;
                    Color col;
                    if (ny < 0.18f)
                    {
                        col = Color.Lerp(ground, horizon * 0.5f, ny / 0.18f);
                    }
                    else if (ny < 0.55f)
                    {
                        float t = (ny - 0.18f) / 0.37f;
                        col = Color.Lerp(horizon, midSky, t);
                        float sunGlow = Mathf.Exp(-Vector2.SqrMagnitude(new Vector2((nx - 0.52f) * 1.4f, (ny - 0.28f) * 2.2f)) * 7f);
                        col += new Color(0.45f, 0.24f, 0.07f, 0f) * sunGlow;
                    }
                    else
                    {
                        col = Color.Lerp(midSky, topSky, (ny - 0.55f) / 0.45f);
                    }
                    col.r = Mathf.Clamp01(col.r + cloud * 0.5f);
                    col.g = Mathf.Clamp01(col.g + cloud * 0.25f);
                    col.a = 1f;
                    pixels[y * w + x] = col;
                }
            }
            tex.SetPixels(pixels);
            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildVignetteOverlaySprite()
        {
            int w = 256, h = 144;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color[w * h];

            for (int y = 0; y < h; y++)
            {
                float ny = ((float)y / (h - 1)) * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = ((float)x / (w - 1)) * 2f - 1f;
                    float dist = Mathf.Sqrt(nx * nx * 0.85f + ny * ny * 0.95f);
                    float a = Mathf.SmoothStep(0.02f, 0.72f, Mathf.Clamp01((dist - 0.38f) / 0.92f));
                    pixels[y * w + x] = new Color(0.04f, 0.03f, 0.03f, a);
                }
            }
            tex.SetPixels(pixels);
            return CreateClampedSprite(tex, Vector4.zero);
        }

        // =====================================================================
        // PROCEDURAL 64x64 ANTI-ALIASED MINI-ICONS
        // =====================================================================
        private static void ClearTex(Texture2D tex)
        {
            var clear = new Color[tex.width * tex.height];
            tex.SetPixels(clear);
        }

        private static void BlendPixel(Texture2D tex, int x, int y, Color src, float coverage)
        {
            if (x < 0 || x >= tex.width || y < 0 || y >= tex.height || coverage <= 0f) return;
            float sa = Mathf.Clamp01(src.a * coverage);
            Color dst = tex.GetPixel(x, y);
            float outA = sa + dst.a * (1f - sa);
            if (outA <= 0.0001f) return;
            Color outCol = (src * sa + dst * dst.a * (1f - sa)) / outA;
            outCol.a = outA;
            tex.SetPixel(x, y, outCol);
        }

        private static void DrawDisc(Texture2D tex, Vector2 center, float radius, Color col)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt(center.x - radius - 2));
            int maxX = Mathf.Min(tex.width - 1, Mathf.CeilToInt(center.x + radius + 2));
            int minY = Mathf.Max(0, Mathf.FloorToInt(center.y - radius - 2));
            int maxY = Mathf.Min(tex.height - 1, Mathf.CeilToInt(center.y + radius + 2));
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), center);
                    float cov = Mathf.Clamp01(radius + 0.6f - d);
                    BlendPixel(tex, x, y, col, cov);
                }
            }
        }

        private static void DrawRing(Texture2D tex, Vector2 center, float radius, float thickness, Color col)
        {
            float half = thickness * 0.5f;
            int minX = Mathf.Max(0, Mathf.FloorToInt(center.x - radius - half - 2));
            int maxX = Mathf.Min(tex.width - 1, Mathf.CeilToInt(center.x + radius + half + 2));
            int minY = Mathf.Max(0, Mathf.FloorToInt(center.y - radius - half - 2));
            int maxY = Mathf.Min(tex.height - 1, Mathf.CeilToInt(center.y + radius + half + 2));
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float d = Mathf.Abs(Vector2.Distance(new Vector2(x, y), center) - radius);
                    float cov = Mathf.Clamp01(half + 0.6f - d);
                    BlendPixel(tex, x, y, col, cov);
                }
            }
        }

        private static void DrawCapsule(Texture2D tex, Vector2 a, Vector2 b, float radius, Color col)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - radius - 2));
            int maxX = Mathf.Min(tex.width - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + radius + 2));
            int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - radius - 2));
            int maxY = Mathf.Min(tex.height - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + radius + 2));
            Vector2 ab = b - a;
            float abLenSq = Mathf.Max(0.0001f, Vector2.Dot(ab, ab));

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    Vector2 p = new Vector2(x, y);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / abLenSq);
                    float d = Vector2.Distance(p, a + ab * t);
                    float cov = Mathf.Clamp01(radius + 0.6f - d);
                    BlendPixel(tex, x, y, col, cov);
                }
            }
        }

        private static void DrawBox(Texture2D tex, Rect rect, Color col)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt(rect.xMin - 1));
            int maxX = Mathf.Min(tex.width - 1, Mathf.CeilToInt(rect.xMax + 1));
            int minY = Mathf.Max(0, Mathf.FloorToInt(rect.yMin - 1));
            int maxY = Mathf.Min(tex.height - 1, Mathf.CeilToInt(rect.yMax + 1));
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = Mathf.Min(x - rect.xMin, rect.xMax - x);
                    float dy = Mathf.Min(y - rect.yMin, rect.yMax - y);
                    float cov = Mathf.Clamp01(Mathf.Min(dx, dy) + 0.6f);
                    BlendPixel(tex, x, y, col, cov);
                }
            }
        }

        private static float EdgeFn(Vector2 a, Vector2 b, Vector2 c)
        {
            return (c.x - a.x) * (b.y - a.y) - (c.y - a.y) * (b.x - a.x);
        }

        private static void DrawTriangle(Texture2D tex, Vector2 v0, Vector2 v1, Vector2 v2, Color col)
        {
            if (EdgeFn(v0, v1, v2) < 0f) { Vector2 tmp = v1; v1 = v2; v2 = tmp; }
            int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(v0.x, Mathf.Min(v1.x, v2.x)) - 2));
            int maxX = Mathf.Min(tex.width - 1, Mathf.CeilToInt(Mathf.Max(v0.x, Mathf.Max(v1.x, v2.x)) + 2));
            int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(v0.y, Mathf.Min(v1.y, v2.y)) - 2));
            int maxY = Mathf.Min(tex.height - 1, Mathf.CeilToInt(Mathf.Max(v0.y, Mathf.Max(v1.y, v2.y)) + 2));

            float l01 = Mathf.Max(1f, Vector2.Distance(v0, v1));
            float l12 = Mathf.Max(1f, Vector2.Distance(v1, v2));
            float l20 = Mathf.Max(1f, Vector2.Distance(v2, v0));

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    Vector2 p = new Vector2(x, y);
                    float e0 = EdgeFn(v0, v1, p) / l01;
                    float e1 = EdgeFn(v1, v2, p) / l12;
                    float e2 = EdgeFn(v2, v0, p) / l20;
                    float cov = Mathf.Clamp01(Mathf.Min(e0, Mathf.Min(e1, e2)) + 0.6f);
                    BlendPixel(tex, x, y, col, cov);
                }
            }
        }

        private static Sprite BuildIconGold()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);
            Color darkGold = new Color(0.45f, 0.29f, 0.06f, 1f);
            Color midGold  = new Color(0.88f, 0.66f, 0.16f, 1f);
            Color hiGold   = new Color(1.00f, 0.90f, 0.48f, 1f);

            // Back coin stack
            for (int i = 0; i < 4; i++)
            {
                float y = 16 + i * 7;
                DrawDisc(tex, new Vector2(23, y), 13f, darkGold);
                DrawDisc(tex, new Vector2(23, y + 1.5f), 11f, midGold);
                DrawRing(tex, new Vector2(23, y + 1.5f), 9f, 1.6f, hiGold);
            }
            // Front gleaming coin
            DrawDisc(tex, new Vector2(41, 25), 16f, darkGold);
            DrawDisc(tex, new Vector2(41, 26), 14f, midGold);
            DrawRing(tex, new Vector2(41, 26), 11f, 2f, hiGold);
            DrawDisc(tex, new Vector2(38, 29), 3.5f, hiGold);
            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconWood()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);
            Color barkDark = new Color(0.28f, 0.16f, 0.08f, 1f);
            Color barkMid  = new Color(0.52f, 0.32f, 0.16f, 1f);
            Color coreWood = new Color(0.84f, 0.65f, 0.38f, 1f);

            Vector2[] starts = { new Vector2(12, 18), new Vector2(20, 16), new Vector2(16, 32) };
            Vector2[] ends   = { new Vector2(44, 24), new Vector2(52, 22), new Vector2(48, 38) };

            for (int i = 0; i < 3; i++)
            {
                DrawCapsule(tex, starts[i], ends[i], 9.5f, barkDark);
                DrawCapsule(tex, starts[i], ends[i], 7.5f, barkMid);
                DrawDisc(tex, ends[i], 8.2f, barkDark);
                DrawDisc(tex, ends[i], 6.4f, coreWood);
                DrawRing(tex, ends[i], 3.4f, 1.2f, barkMid);
            }
            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconOre()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);
            Color darkRock = new Color(0.22f, 0.25f, 0.30f, 1f);
            Color midSteel = new Color(0.54f, 0.60f, 0.68f, 1f);
            Color hiSilver = new Color(0.85f, 0.90f, 0.96f, 1f);

            DrawTriangle(tex, new Vector2(10, 14), new Vector2(54, 14), new Vector2(34, 52), darkRock);
            DrawTriangle(tex, new Vector2(10, 14), new Vector2(28, 46), new Vector2(34, 52), midSteel);
            DrawTriangle(tex, new Vector2(13, 16), new Vector2(34, 16), new Vector2(26, 44), midSteel);
            DrawTriangle(tex, new Vector2(34, 16), new Vector2(51, 16), new Vector2(35, 48), darkRock * 1.3f);
            DrawTriangle(tex, new Vector2(24, 24), new Vector2(36, 22), new Vector2(32, 47), hiSilver);
            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconGems()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);
            Color deepCyan = new Color(0.06f, 0.36f, 0.52f, 1f);
            Color midCyan  = new Color(0.18f, 0.76f, 0.92f, 1f);
            Color hiCyan   = new Color(0.75f, 0.98f, 1.00f, 1f);

            // Center tall crystal
            DrawTriangle(tex, new Vector2(32, 56), new Vector2(18, 28), new Vector2(46, 28), deepCyan);
            DrawTriangle(tex, new Vector2(32, 8),  new Vector2(46, 28), new Vector2(18, 28), deepCyan);
            DrawTriangle(tex, new Vector2(32, 53), new Vector2(21, 28), new Vector2(33, 28), hiCyan);
            DrawTriangle(tex, new Vector2(32, 53), new Vector2(33, 28), new Vector2(43, 28), midCyan);
            DrawTriangle(tex, new Vector2(32, 11), new Vector2(43, 28), new Vector2(21, 28), midCyan * 0.85f);
            // Side shard
            DrawTriangle(tex, new Vector2(14, 40), new Vector2(9, 20), new Vector2(22, 20), midCyan);
            DrawTriangle(tex, new Vector2(50, 38), new Vector2(42, 18), new Vector2(55, 20), midCyan);
            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconCalendar()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);
            DrawBox(tex, new Rect(14, 50, 36, 6), BronzeBright);
            DrawBox(tex, new Rect(14, 8, 36, 6), BronzeBright);
            DrawTriangle(tex, new Vector2(18, 50), new Vector2(46, 50), new Vector2(32, 31), BronzeDark);
            DrawTriangle(tex, new Vector2(32, 33), new Vector2(46, 14), new Vector2(18, 14), BronzeDark);
            DrawTriangle(tex, new Vector2(22, 46), new Vector2(42, 46), new Vector2(32, 34), GoldHighlight);
            DrawTriangle(tex, new Vector2(21, 15), new Vector2(43, 15), new Vector2(32, 26), GoldHighlight);
            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconClose()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);
            Color shadow = new Color(0.18f, 0.04f, 0.04f, 0.9f);
            DrawCapsule(tex, new Vector2(14, 13), new Vector2(50, 49), 6.2f, shadow);
            DrawCapsule(tex, new Vector2(14, 49), new Vector2(50, 13), 6.2f, shadow);
            DrawCapsule(tex, new Vector2(14, 14), new Vector2(50, 50), 4.4f, IvoryLight);
            DrawCapsule(tex, new Vector2(14, 50), new Vector2(50, 14), 4.4f, IvoryLight);
            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconChevron(bool left)
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);
            float tipX = left ? 18f : 46f;
            float tailX = left ? 42f : 22f;
            DrawCapsule(tex, new Vector2(tailX, 50), new Vector2(tipX, 32), 6.0f, BronzeDark);
            DrawCapsule(tex, new Vector2(tipX, 32), new Vector2(tailX, 14), 6.0f, BronzeDark);
            DrawCapsule(tex, new Vector2(tailX, 50), new Vector2(tipX, 32), 4.0f, GoldHighlight);
            DrawCapsule(tex, new Vector2(tipX, 32), new Vector2(tailX, 14), 4.0f, GoldHighlight);
            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconLock()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);
            Color iron = new Color(0.62f, 0.56f, 0.48f, 1f);
            Color dark = new Color(0.20f, 0.17f, 0.14f, 1f);
            DrawRing(tex, new Vector2(32, 38), 11f, 5.5f, iron);
            DrawBox(tex, new Rect(15, 10, 34, 27), dark);
            DrawBox(tex, new Rect(17, 12, 30, 23), iron);
            DrawDisc(tex, new Vector2(32, 25), 3.5f, dark);
            DrawBox(tex, new Rect(30.5f, 16, 3, 8), dark);
            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconCheck()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);
            DrawDisc(tex, new Vector2(32, 32), 26f, new Color(0.10f, 0.28f, 0.12f, 1f));
            DrawRing(tex, new Vector2(32, 32), 25f, 3.2f, GoldHighlight);
            DrawCapsule(tex, new Vector2(18, 31), new Vector2(28, 20), 4.5f, EmeraldBright);
            DrawCapsule(tex, new Vector2(28, 20), new Vector2(47, 43), 4.5f, EmeraldBright);
            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconBuild()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);
            // Wooden handle + forged hammer head
            DrawCapsule(tex, new Vector2(13, 13), new Vector2(40, 40), 4.2f, new Color(0.58f, 0.36f, 0.16f, 1f));
            DrawCapsule(tex, new Vector2(28, 50), new Vector2(50, 28), 7.8f, BronzeDark);
            DrawCapsule(tex, new Vector2(29, 49), new Vector2(49, 29), 5.8f, GoldHighlight);
            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconRecruit()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);
            Color steel = new Color(0.84f, 0.88f, 0.94f, 1f);
            // Crossed swords + center shield
            DrawCapsule(tex, new Vector2(12, 14), new Vector2(52, 52), 3.2f, steel);
            DrawCapsule(tex, new Vector2(52, 14), new Vector2(12, 52), 3.2f, steel);
            DrawDisc(tex, new Vector2(32, 30), 14f, BronzeDark);
            DrawDisc(tex, new Vector2(32, 31), 11.5f, GoldHighlight);
            DrawBox(tex, new Rect(30.5f, 22, 3f, 17f), BronzeDark);
            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconExitTown()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);
            // Arched town gate + exit arrow
            DrawDisc(tex, new Vector2(30, 38), 16f, BronzeMid);
            DrawBox(tex, new Rect(14, 10, 32, 28), BronzeMid);
            DrawDisc(tex, new Vector2(30, 38), 12f, IronDark);
            DrawBox(tex, new Rect(18, 10, 24, 28), IronDark);
            DrawCapsule(tex, new Vector2(26, 28), new Vector2(48, 28), 3.4f, GoldHighlight);
            DrawTriangle(tex, new Vector2(56, 28), new Vector2(44, 19), new Vector2(44, 37), GoldHighlight);
            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconMenu()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);
            // Ornate bronze gear wheel
            for (int i = 0; i < 8; i++)
            {
                float ang = i * Mathf.PI * 0.25f;
                Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                DrawCapsule(tex, new Vector2(32, 32) + dir * 14f, new Vector2(32, 32) + dir * 24f, 4.2f, BronzeMid);
            }
            DrawDisc(tex, new Vector2(32, 32), 18f, BronzeBright);
            DrawDisc(tex, new Vector2(32, 32), 8f, IronDark);
            DrawRing(tex, new Vector2(32, 32), 13f, 2.2f, GoldHighlight);
            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconChat()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);
            DrawBox(tex, new Rect(10, 20, 44, 30), BronzeMid);
            DrawBox(tex, new Rect(13, 23, 38, 24), ParchmentLight);
            DrawTriangle(tex, new Vector2(18, 20), new Vector2(30, 20), new Vector2(15, 9), BronzeMid);
            DrawBox(tex, new Rect(19, 38, 26, 3), InkDark);
            DrawBox(tex, new Rect(19, 30, 18, 3), InkDark);
            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconBuilding(int kind)
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);
            if (kind == 0) // Economy Hall / Crown
            {
                DrawBox(tex, new Rect(12, 12, 40, 8), BronzeMid);
                DrawBox(tex, new Rect(16, 20, 6, 20), IvoryLight);
                DrawBox(tex, new Rect(29, 20, 6, 20), IvoryLight);
                DrawBox(tex, new Rect(42, 20, 6, 20), IvoryLight);
                DrawTriangle(tex, new Vector2(10, 40), new Vector2(54, 40), new Vector2(32, 54), GoldHighlight);
            }
            else if (kind == 1) // Fortification Castle Tower
            {
                DrawBox(tex, new Rect(16, 10, 32, 34), BronzeMid);
                DrawBox(tex, new Rect(14, 44, 8, 10), GoldHighlight);
                DrawBox(tex, new Rect(28, 44, 8, 10), GoldHighlight);
                DrawBox(tex, new Rect(42, 44, 8, 10), GoldHighlight);
                DrawBox(tex, new Rect(27, 10, 10, 15), IronDark);
            }
            else if (kind == 2) // Magic Guild Arcane Orb & Spire
            {
                DrawDisc(tex, new Vector2(32, 34), 17f, AzureBuildable);
                DrawRing(tex, new Vector2(32, 34), 17f, 3f, AzureGlow);
                DrawDisc(tex, new Vector2(28, 38), 6f, new Color(0.8f, 0.95f, 1f, 1f));
                DrawBox(tex, new Rect(20, 10, 24, 7), BronzeBright);
            }
            else // Utility Anvil / Scales
            {
                DrawBox(tex, new Rect(18, 12, 28, 8), BronzeDark);
                DrawBox(tex, new Rect(26, 20, 12, 12), BronzeMid);
                DrawBox(tex, new Rect(14, 32, 34, 12), IvoryMuted);
                DrawTriangle(tex, new Vector2(48, 32), new Vector2(58, 38), new Vector2(48, 44), IvoryMuted);
            }
            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconFaction(Faction faction)
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            ClearTex(tex);

            Color rimOuter = new Color(0.08f, 0.08f, 0.10f, 1f);
            Color rimMetal;
            Color fieldTop;
            Color fieldBot;
            Color accent = GetFactionAccentColor(faction);

            switch (faction)
            {
                case Faction.Haven:
                    rimMetal = GoldHighlight;
                    fieldTop = new Color(0.14f, 0.28f, 0.56f, 1f);
                    fieldBot = new Color(0.07f, 0.14f, 0.30f, 1f);
                    break;
                case Faction.Necropolis:
                    rimMetal = new Color(0.54f, 0.62f, 0.58f, 1f);
                    fieldTop = new Color(0.10f, 0.22f, 0.17f, 1f);
                    fieldBot = new Color(0.05f, 0.10f, 0.09f, 1f);
                    break;
                case Faction.Inferno:
                    rimMetal = new Color(0.74f, 0.42f, 0.20f, 1f);
                    fieldTop = new Color(0.38f, 0.10f, 0.08f, 1f);
                    fieldBot = new Color(0.14f, 0.04f, 0.04f, 1f);
                    break;
                case Faction.Sylvan:
                    rimMetal = new Color(0.84f, 0.72f, 0.34f, 1f);
                    fieldTop = new Color(0.10f, 0.34f, 0.18f, 1f);
                    fieldBot = new Color(0.05f, 0.16f, 0.09f, 1f);
                    break;
                case Faction.Dungeon:
                    rimMetal = new Color(0.56f, 0.54f, 0.68f, 1f);
                    fieldTop = new Color(0.24f, 0.10f, 0.38f, 1f);
                    fieldBot = new Color(0.09f, 0.05f, 0.16f, 1f);
                    break;
                case Faction.Academy:
                    rimMetal = GoldHighlight;
                    fieldTop = new Color(0.12f, 0.22f, 0.46f, 1f);
                    fieldBot = new Color(0.06f, 0.10f, 0.24f, 1f);
                    break;
                case Faction.Fortress:
                    rimMetal = new Color(0.82f, 0.58f, 0.24f, 1f);
                    fieldTop = new Color(0.18f, 0.26f, 0.40f, 1f);
                    fieldBot = new Color(0.10f, 0.12f, 0.18f, 1f);
                    break;
                default:
                    rimMetal = BronzeBright;
                    fieldTop = new Color(0.24f, 0.22f, 0.20f, 1f);
                    fieldBot = new Color(0.11f, 0.10f, 0.10f, 1f);
                    break;
            }

            // Heraldic shield medallion base with dark metallic rim
            Vector2 center = new Vector2(32f, 32f);
            DrawDisc(tex, center, 29.5f, rimOuter);
            DrawDisc(tex, center, 27.5f, rimMetal);
            DrawDisc(tex, center, 24.5f, rimOuter);
            for (int y = 0; y < s; y++)
            {
                float t = Mathf.Clamp01((y - 8f) / 48f);
                Color grad = Color.Lerp(fieldBot, fieldTop, t);
                for (int x = 0; x < s; x++)
                {
                    if (Vector2.Distance(new Vector2(x, y), center) <= 23.0f)
                    {
                        tex.SetPixel(x, y, grad);
                    }
                }
            }

            switch (faction)
            {
                case Faction.Haven:
                    // Radiant 8-ray golden sun crest
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI * 0.25f;
                        Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        DrawCapsule(tex, center, center + d * 19.5f, 2.2f, GoldHighlight);
                    }
                    DrawDisc(tex, center, 10.5f, BronzeDark);
                    DrawDisc(tex, center, 8.2f, GoldHighlight);
                    DrawDisc(tex, center, 4.0f, IvoryLight);
                    break;

                case Faction.Necropolis:
                    // Ivory skull with glowing toxic-green eye sockets
                    DrawDisc(tex, new Vector2(32, 36), 13.0f, IvoryLight);
                    DrawBox(tex, new Rect(24, 17, 16, 11), IvoryLight);
                    DrawBox(tex, new Rect(27, 17, 2, 5), rimOuter);
                    DrawBox(tex, new Rect(31, 17, 2, 5), rimOuter);
                    DrawBox(tex, new Rect(35, 17, 2, 5), rimOuter);
                    DrawDisc(tex, new Vector2(27, 36), 4.0f, rimOuter);
                    DrawDisc(tex, new Vector2(37, 36), 4.0f, rimOuter);
                    DrawDisc(tex, new Vector2(27, 36), 2.1f, accent);
                    DrawDisc(tex, new Vector2(37, 36), 2.1f, accent);
                    break;

                case Faction.Inferno:
                    // Curled demon horns cradling a blazing magma flame
                    DrawCapsule(tex, new Vector2(22, 28), new Vector2(14, 46), 3.0f, new Color(0.55f, 0.42f, 0.34f, 1f));
                    DrawCapsule(tex, new Vector2(14, 46), new Vector2(21, 51), 2.2f, IvoryLight);
                    DrawCapsule(tex, new Vector2(42, 28), new Vector2(50, 46), 3.0f, new Color(0.55f, 0.42f, 0.34f, 1f));
                    DrawCapsule(tex, new Vector2(50, 46), new Vector2(43, 51), 2.2f, IvoryLight);
                    DrawTriangle(tex, new Vector2(32, 52), new Vector2(19, 18), new Vector2(45, 18), new Color(0.95f, 0.28f, 0.08f, 1f));
                    DrawTriangle(tex, new Vector2(32, 46), new Vector2(24, 20), new Vector2(40, 20), GoldHighlight);
                    DrawDisc(tex, new Vector2(32, 24), 6.5f, IvoryLight);
                    break;

                case Faction.Sylvan:
                    // Golden stag antlers framing an emerald elven leaf
                    DrawCapsule(tex, new Vector2(32, 22), new Vector2(18, 38), 2.4f, GoldHighlight);
                    DrawCapsule(tex, new Vector2(18, 38), new Vector2(16, 49), 2.0f, GoldHighlight);
                    DrawCapsule(tex, new Vector2(22, 34), new Vector2(23, 46), 1.8f, GoldHighlight);
                    DrawCapsule(tex, new Vector2(32, 22), new Vector2(46, 38), 2.4f, GoldHighlight);
                    DrawCapsule(tex, new Vector2(46, 38), new Vector2(48, 49), 2.0f, GoldHighlight);
                    DrawCapsule(tex, new Vector2(42, 34), new Vector2(41, 46), 1.8f, GoldHighlight);
                    DrawTriangle(tex, new Vector2(32, 48), new Vector2(23, 28), new Vector2(41, 28), accent);
                    DrawTriangle(tex, new Vector2(32, 16), new Vector2(41, 28), new Vector2(23, 28), new Color(0.18f, 0.62f, 0.34f, 1f));
                    DrawCapsule(tex, new Vector2(32, 18), new Vector2(32, 42), 1.3f, IvoryLight);
                    break;

                case Faction.Dungeon:
                    // Swept dark-elf obsidian dragon wings & glowing amethyst fang crystal
                    DrawTriangle(tex, new Vector2(32, 28), new Vector2(12, 47), new Vector2(18, 22), new Color(0.14f, 0.13f, 0.20f, 1f));
                    DrawTriangle(tex, new Vector2(32, 28), new Vector2(52, 47), new Vector2(46, 22), new Color(0.14f, 0.13f, 0.20f, 1f));
                    DrawTriangle(tex, new Vector2(32, 50), new Vector2(22, 30), new Vector2(42, 30), accent);
                    DrawTriangle(tex, new Vector2(32, 14), new Vector2(42, 30), new Vector2(22, 30), new Color(0.46f, 0.16f, 0.78f, 1f));
                    DrawDisc(tex, new Vector2(32, 32), 4.2f, IvoryLight);
                    break;

                case Faction.Academy:
                    // Golden astrolabe ring & glowing cyan arcane star
                    DrawRing(tex, center, 15.5f, 2.6f, GoldHighlight);
                    DrawTriangle(tex, new Vector2(32, 51), new Vector2(25, 32), new Vector2(39, 32), accent);
                    DrawTriangle(tex, new Vector2(32, 13), new Vector2(39, 32), new Vector2(25, 32), accent);
                    DrawTriangle(tex, new Vector2(13, 32), new Vector2(32, 25), new Vector2(32, 39), accent);
                    DrawTriangle(tex, new Vector2(51, 32), new Vector2(32, 39), new Vector2(32, 25), accent);
                    DrawDisc(tex, center, 5.2f, IvoryLight);
                    break;

                case Faction.Fortress:
                    // Dwarven bronze warhammer & glowing magma anvil rune
                    DrawBox(tex, new Rect(29, 15, 6, 30), BronzeDark);
                    DrawBox(tex, new Rect(17, 36, 30, 13), new Color(0.74f, 0.78f, 0.84f, 1f));
                    DrawBox(tex, new Rect(17, 36, 30, 3), GoldHighlight);
                    DrawBox(tex, new Rect(17, 46, 30, 3), GoldHighlight);
                    DrawBox(tex, new Rect(21, 16, 22, 6), new Color(0.44f, 0.46f, 0.52f, 1f));
                    DrawDisc(tex, new Vector2(32, 42), 4.2f, new Color(1.00f, 0.52f, 0.12f, 1f));
                    DrawDisc(tex, new Vector2(32, 42), 2.0f, GoldHighlight);
                    break;

                default:
                    // Neutral crossed silver blades & bronze star
                    DrawCapsule(tex, new Vector2(18, 18), new Vector2(46, 46), 2.8f, IvoryLight);
                    DrawCapsule(tex, new Vector2(46, 18), new Vector2(18, 46), 2.8f, IvoryLight);
                    DrawDisc(tex, center, 6.2f, GoldHighlight);
                    break;
            }

            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconCreatureTier(Faction faction, int tier, bool isUpgraded = false)
        {
            var tex = new Texture2D(96, 96, TextureFormat.RGBA32, false);
            ClearTex(tex);

            bool necro = faction == Faction.Necropolis;
            Color bgBot, bgTop, primary, secondary, accent;
            if (faction == Faction.Haven || faction == Faction.Necropolis)
            {
                bgBot = necro ? new Color(0.08f, 0.13f, 0.10f, 1f) : new Color(0.11f, 0.14f, 0.21f, 1f);
                bgTop = necro ? new Color(0.16f, 0.25f, 0.19f, 1f) : new Color(0.20f, 0.25f, 0.36f, 1f);
                primary = necro ? new Color(0.70f, 0.96f, 0.76f, 1f) : GoldHighlight;
                secondary = necro ? new Color(0.86f, 0.88f, 0.82f, 1f) : IvoryLight;
                accent = necro ? new Color(0.32f, 0.85f, 0.48f, 1f) : new Color(0.42f, 0.72f, 0.98f, 1f);
            }
            else
            {
                ResolveFactionBuildingColors(faction, out bgBot, out bgTop, out secondary, out _, out accent, out primary);
            }
            Color darkInk = new Color(0.06f, 0.05f, 0.04f, 1f);

            // Subtle radial/vertical vignette tile backing
            for (int y = 0; y < 96; y++)
            {
                float ty = y / 95f;
                for (int x = 0; x < 96; x++)
                {
                    float dx = (x - 47.5f) / 48f;
                    float dy = (y - 47.5f) / 48f;
                    float glow = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 0.9f);
                    Color c = Color.Lerp(bgBot, bgTop, ty * 0.65f + glow * 0.45f);
                    if (isUpgraded) c = Color.Lerp(c, new Color(0.34f, 0.24f, 0.08f, 1f), 0.28f);
                    tex.SetPixel(x, y, c);
                }
            }

            if (necro)
            {
                switch (tier)
                {
                    case 1: // Skeleton Skull & Crossed Bones
                        DrawCapsule(tex, new Vector2(20, 22), new Vector2(76, 60), 4.5f, secondary);
                        DrawCapsule(tex, new Vector2(76, 22), new Vector2(20, 60), 4.5f, secondary);
                        DrawDisc(tex, new Vector2(48, 56), 21f, darkInk);
                        DrawDisc(tex, new Vector2(48, 56), 18.5f, secondary);
                        DrawBox(tex, new Rect(36, 27, 24, 18), secondary);
                        DrawDisc(tex, new Vector2(40, 56), 5.5f, darkInk);
                        DrawDisc(tex, new Vector2(56, 56), 5.5f, darkInk);
                        DrawDisc(tex, new Vector2(40, 56), 2.5f, accent);
                        DrawDisc(tex, new Vector2(56, 56), 2.5f, accent);
                        DrawBox(tex, new Rect(46, 42, 4, 7), darkInk);
                        break;
                    case 2: // Zombie Clawed Tomb Hand rising from grave
                        DrawBox(tex, new Rect(14, 14, 68, 12), new Color(0.24f, 0.20f, 0.16f, 1f));
                        DrawCapsule(tex, new Vector2(48, 22), new Vector2(48, 50), 9f, primary * 0.78f);
                        DrawCapsule(tex, new Vector2(39, 46), new Vector2(28, 74), 4.2f, primary);
                        DrawCapsule(tex, new Vector2(46, 50), new Vector2(44, 82), 4.4f, primary);
                        DrawCapsule(tex, new Vector2(54, 49), new Vector2(60, 79), 4.2f, primary);
                        DrawCapsule(tex, new Vector2(60, 44), new Vector2(74, 65), 3.8f, primary);
                        DrawRing(tex, new Vector2(48, 54), 28f, 2.5f, new Color(0.32f, 0.85f, 0.48f, 0.35f));
                        break;
                    case 3: // Ghost Wisp & Scythe
                        DrawDisc(tex, new Vector2(46, 58), 22f, new Color(0.45f, 0.88f, 0.82f, 0.85f));
                        DrawTriangle(tex, new Vector2(24, 58), new Vector2(68, 58), new Vector2(46, 14), new Color(0.35f, 0.78f, 0.72f, 0.75f));
                        DrawDisc(tex, new Vector2(39, 60), 4.2f, darkInk);
                        DrawDisc(tex, new Vector2(53, 60), 4.2f, darkInk);
                        DrawCapsule(tex, new Vector2(72, 16), new Vector2(68, 82), 3.2f, BronzeMid);
                        DrawTriangle(tex, new Vector2(68, 82), new Vector2(34, 78), new Vector2(68, 66), IvoryLight);
                        break;
                    case 4: // Vampire Crimson Bat Wings & Chalice
                        DrawTriangle(tex, new Vector2(48, 44), new Vector2(10, 76), new Vector2(20, 32), new Color(0.65f, 0.12f, 0.16f, 1f));
                        DrawTriangle(tex, new Vector2(48, 44), new Vector2(86, 76), new Vector2(76, 32), new Color(0.65f, 0.12f, 0.16f, 1f));
                        DrawTriangle(tex, new Vector2(48, 46), new Vector2(16, 72), new Vector2(28, 38), new Color(0.88f, 0.22f, 0.24f, 1f));
                        DrawTriangle(tex, new Vector2(48, 46), new Vector2(80, 72), new Vector2(68, 38), new Color(0.88f, 0.22f, 0.24f, 1f));
                        DrawDisc(tex, new Vector2(48, 54), 13f, secondary);
                        DrawTriangle(tex, new Vector2(42, 46), new Vector2(45, 46), new Vector2(43.5f, 36), IvoryLight);
                        DrawTriangle(tex, new Vector2(51, 46), new Vector2(54, 46), new Vector2(52.5f, 36), IvoryLight);
                        break;
                    case 5: // Lich Arcane Skull Staff & Death Cloud
                        DrawDisc(tex, new Vector2(48, 64), 24f, new Color(0.20f, 0.72f, 0.36f, 0.45f));
                        DrawCapsule(tex, new Vector2(48, 12), new Vector2(48, 68), 4.2f, BronzeBright);
                        DrawRing(tex, new Vector2(48, 66), 16f, 3.8f, primary);
                        DrawDisc(tex, new Vector2(48, 66), 10f, secondary);
                        DrawDisc(tex, new Vector2(44, 67), 2.5f, accent);
                        DrawDisc(tex, new Vector2(52, 67), 2.5f, accent);
                        break;
                    case 6: // Wight / Wraith Hooded Reaper Blade
                        DrawTriangle(tex, new Vector2(48, 84), new Vector2(18, 22), new Vector2(78, 22), new Color(0.16f, 0.20f, 0.22f, 1f));
                        DrawTriangle(tex, new Vector2(48, 76), new Vector2(28, 36), new Vector2(68, 36), darkInk);
                        DrawDisc(tex, new Vector2(42, 58), 3.4f, accent);
                        DrawDisc(tex, new Vector2(54, 58), 3.4f, accent);
                        DrawCapsule(tex, new Vector2(20, 18), new Vector2(78, 74), 4.2f, secondary);
                        break;
                    default: // Tier 7 Bone Dragon Horned Skull & Wings
                        DrawTriangle(tex, new Vector2(48, 42), new Vector2(8, 82), new Vector2(16, 26), secondary * 0.78f);
                        DrawTriangle(tex, new Vector2(48, 42), new Vector2(88, 82), new Vector2(80, 26), secondary * 0.78f);
                        DrawTriangle(tex, new Vector2(48, 20), new Vector2(28, 62), new Vector2(68, 62), secondary);
                        DrawCapsule(tex, new Vector2(36, 62), new Vector2(22, 84), 4.2f, primary);
                        DrawCapsule(tex, new Vector2(60, 62), new Vector2(74, 84), 4.2f, primary);
                        DrawDisc(tex, new Vector2(40, 48), 4f, accent);
                        DrawDisc(tex, new Vector2(56, 48), 4f, accent);
                        break;
                }
            }
            else
            {
                switch (tier)
                {
                    case 1: // Peasant / Conscript Pitchfork & Buckler
                        DrawDisc(tex, new Vector2(38, 44), 20f, BronzeDark);
                        DrawDisc(tex, new Vector2(38, 44), 16f, BronzeBright);
                        DrawDisc(tex, new Vector2(38, 44), 6f, darkInk);
                        DrawCapsule(tex, new Vector2(64, 14), new Vector2(64, 62), 3.6f, new Color(0.68f, 0.45f, 0.22f, 1f));
                        DrawCapsule(tex, new Vector2(54, 60), new Vector2(74, 60), 3.2f, secondary);
                        DrawCapsule(tex, new Vector2(54, 60), new Vector2(54, 80), 2.8f, secondary);
                        DrawCapsule(tex, new Vector2(64, 60), new Vector2(64, 82), 2.8f, secondary);
                        DrawCapsule(tex, new Vector2(74, 60), new Vector2(74, 80), 2.8f, secondary);
                        break;
                    case 2: // Archer / Marksman Longbow & Arrow
                        DrawRing(tex, new Vector2(34, 48), 26f, 5.2f, BronzeBright);
                        DrawBox(tex, new Rect(34, 18, 34, 60), bgTop); // Open arc on right
                        DrawCapsule(tex, new Vector2(34, 22), new Vector2(34, 74), 2.0f, secondary);
                        DrawCapsule(tex, new Vector2(22, 48), new Vector2(76, 48), 3.4f, secondary);
                        DrawTriangle(tex, new Vector2(84, 48), new Vector2(66, 37), new Vector2(66, 59), primary);
                        break;
                    case 3: // Footman / Swordsman Kite Shield & Broadsword
                        DrawCapsule(tex, new Vector2(48, 12), new Vector2(48, 84), 5.0f, secondary);
                        DrawCapsule(tex, new Vector2(28, 30), new Vector2(68, 30), 4.5f, primary);
                        DrawTriangle(tex, new Vector2(48, 16), new Vector2(22, 66), new Vector2(74, 66), BronzeDark);
                        DrawTriangle(tex, new Vector2(48, 22), new Vector2(27, 62), new Vector2(69, 62), accent);
                        DrawBox(tex, new Rect(45, 28, 6, 30), primary);
                        DrawBox(tex, new Rect(35, 45, 26, 6), primary);
                        break;
                    case 4: // Griffin Spread Golden Wings & Crest
                        DrawTriangle(tex, new Vector2(48, 38), new Vector2(8, 78), new Vector2(22, 28), primary);
                        DrawTriangle(tex, new Vector2(48, 38), new Vector2(88, 78), new Vector2(74, 28), primary);
                        DrawTriangle(tex, new Vector2(48, 42), new Vector2(18, 66), new Vector2(32, 34), secondary);
                        DrawTriangle(tex, new Vector2(48, 42), new Vector2(78, 66), new Vector2(64, 34), secondary);
                        DrawDisc(tex, new Vector2(48, 56), 13f, secondary);
                        DrawTriangle(tex, new Vector2(48, 50), new Vector2(64, 54), new Vector2(48, 60), BronzeBright);
                        break;
                    case 5: // Priest / Zealot Radiant Sun Staff & Cross
                        DrawDisc(tex, new Vector2(48, 60), 22f, new Color(1f, 0.85f, 0.35f, 0.30f));
                        DrawBox(tex, new Rect(43, 14, 10, 68), primary);
                        DrawBox(tex, new Rect(24, 52, 48, 10), primary);
                        DrawDisc(tex, new Vector2(48, 57), 11f, secondary);
                        DrawRing(tex, new Vector2(48, 57), 18f, 3.2f, primary);
                        break;
                    case 6: // Cavalier / Champion Knight Helm & Jousting Lance
                        DrawCapsule(tex, new Vector2(14, 16), new Vector2(82, 82), 4.6f, secondary);
                        DrawTriangle(tex, new Vector2(72, 72), new Vector2(54, 72), new Vector2(66, 56), accent);
                        DrawDisc(tex, new Vector2(44, 48), 20f, BronzeDark);
                        DrawDisc(tex, new Vector2(44, 48), 17f, secondary);
                        DrawBox(tex, new Rect(30, 44, 28, 7), darkInk);
                        DrawTriangle(tex, new Vector2(44, 66), new Vector2(26, 84), new Vector2(56, 78), primary);
                        break;
                    default: // Tier 7 Angel / Archangel Feathered Wings, Halo & Flaming Blade
                        DrawRing(tex, new Vector2(48, 78), 12f, 3.5f, GoldHighlight);
                        DrawTriangle(tex, new Vector2(48, 44), new Vector2(8, 82), new Vector2(18, 22), secondary);
                        DrawTriangle(tex, new Vector2(48, 44), new Vector2(88, 82), new Vector2(78, 22), secondary);
                        DrawTriangle(tex, new Vector2(48, 46), new Vector2(18, 72), new Vector2(28, 30), primary);
                        DrawTriangle(tex, new Vector2(48, 46), new Vector2(78, 72), new Vector2(68, 30), primary);
                        DrawCapsule(tex, new Vector2(48, 12), new Vector2(48, 66), 4.2f, GoldHighlight);
                        DrawCapsule(tex, new Vector2(36, 30), new Vector2(60, 30), 3.6f, BronzeBright);
                        break;
                }
            }

            if (isUpgraded)
            {
                // Unmistakable gilded double-chevron upgrade crest in top-left corner
                DrawDisc(tex, new Vector2(18, 78), 13f, darkInk);
                DrawDisc(tex, new Vector2(18, 78), 11f, BronzeDark);
                DrawRing(tex, new Vector2(18, 78), 10.5f, 2.2f, GoldHighlight);
                DrawCapsule(tex, new Vector2(12, 74), new Vector2(18, 82), 2.5f, GoldHighlight);
                DrawCapsule(tex, new Vector2(18, 82), new Vector2(24, 74), 2.5f, GoldHighlight);
                DrawCapsule(tex, new Vector2(13, 69), new Vector2(18, 75), 2.0f, IvoryLight);
                DrawCapsule(tex, new Vector2(18, 75), new Vector2(23, 69), 2.0f, IvoryLight);
            }

            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildChunkyArrowSprite(bool down)
        {
            int w = down ? 48 : 64;
            int h = down ? 64 : 48;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            ClearTex(tex);

            Color inkBorder = new Color(0.24f, 0.16f, 0.08f, 1f);
            Color fillMid   = new Color(0.76f, 0.63f, 0.36f, 1f);
            Color fillHi    = new Color(0.92f, 0.80f, 0.50f, 1f);

            if (down)
            {
                // Thick HoMM V parchment-gold downward arrow
                DrawBox(tex, new Rect(15, 24, 18, 38), inkBorder);
                DrawTriangle(tex, new Vector2(24, 3), new Vector2(5, 28), new Vector2(43, 28), inkBorder);
                DrawBox(tex, new Rect(18, 25, 12, 35), fillMid);
                DrawBox(tex, new Rect(19, 26, 5, 33), fillHi);
                DrawTriangle(tex, new Vector2(24, 7), new Vector2(10, 26), new Vector2(38, 26), fillHi);
            }
            else
            {
                // Thick HoMM V parchment-gold rightward arrow
                DrawBox(tex, new Rect(2, 15, 38, 18), inkBorder);
                DrawTriangle(tex, new Vector2(61, 24), new Vector2(36, 5), new Vector2(36, 43), inkBorder);
                DrawBox(tex, new Rect(4, 18, 35, 12), fillMid);
                DrawBox(tex, new Rect(5, 24, 33, 5), fillHi);
                DrawTriangle(tex, new Vector2(57, 24), new Vector2(38, 10), new Vector2(38, 38), fillHi);
            }

            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildBuildingTileFrameSprite(int state)
        {
            // 0 = Built (emerald/gold), 1 = Buildable (royal-blue/gilded glow), 2 = Locked (muted stone/sepia)
            int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            var pixels = new Color[s * s];

            Color bgCenter, bgEdge, rimHi, rimLo;
            if (state == 0) // Built
            {
                bgCenter = new Color(0.14f, 0.34f, 0.14f, 1f);
                bgEdge   = new Color(0.07f, 0.19f, 0.08f, 1f);
                rimHi    = new Color(0.55f, 0.90f, 0.45f, 1f);
                rimLo    = new Color(0.24f, 0.52f, 0.20f, 1f);
            }
            else if (state == 1) // Buildable (bright royal-blue / gilded glow matching ref_homm5_town_tree.jpg)
            {
                bgCenter = new Color(0.22f, 0.38f, 0.82f, 1f);
                bgEdge   = new Color(0.11f, 0.20f, 0.56f, 1f);
                rimHi    = new Color(0.70f, 0.88f, 1.00f, 1f);
                rimLo    = new Color(0.32f, 0.52f, 0.96f, 1f);
            }
            else // Locked / Unavailable (muted sepia stone)
            {
                bgCenter = new Color(0.24f, 0.21f, 0.17f, 0.98f);
                bgEdge   = new Color(0.14f, 0.12f, 0.10f, 0.98f);
                rimHi    = new Color(0.46f, 0.38f, 0.27f, 1f);
                rimLo    = new Color(0.24f, 0.19f, 0.14f, 1f);
            }

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    int bx = Mathf.Min(x, s - 1 - x);
                    int by = Mathf.Min(y, s - 1 - y);
                    int bMin = Mathf.Min(bx, by);

                    float dx = (x - 31.5f) / 32f;
                    float dy = (y - 31.5f) / 32f;
                    float radial = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    Color col = Color.Lerp(bgEdge, bgCenter, radial);

                    // Crisp 5px beveled frame (thin border so icon art fills ~88% of 116x116 tile)
                    if (bMin == 0) col = new Color(0.06f, 0.05f, 0.04f, 1f);
                    else if (bMin == 1 || bMin == 2)
                    {
                        bool topLeft = (y >= s - 3) || (x <= 2);
                        col = topLeft ? rimHi : rimLo;
                    }
                    else if (bMin == 3)
                    {
                        col = state == 1 ? GoldHighlight : (state == 0 ? BronzeBright : new Color(0.12f, 0.10f, 0.08f, 1f));
                    }
                    else if (bMin == 4)
                    {
                        col = new Color(0.08f, 0.06f, 0.05f, 0.92f);
                    }

                    pixels[y * s + x] = col;
                }
            }
            tex.SetPixels(pixels);
            return CreateClampedSprite(tex, new Vector4(8, 8, 8, 8));
        }

        private static void ResolveFactionBuildingColors(Faction faction, out Color bgBot, out Color bgTop, out Color stone, out Color roof, out Color arcane, out Color glow)
        {
            switch (faction)
            {
                case Faction.Necropolis:
                    bgBot  = new Color(0.09f, 0.12f, 0.11f, 1f);
                    bgTop  = new Color(0.17f, 0.23f, 0.20f, 1f);
                    stone  = new Color(0.62f, 0.66f, 0.64f, 1f);
                    roof   = new Color(0.20f, 0.44f, 0.34f, 1f);
                    arcane = new Color(0.32f, 0.86f, 0.52f, 1f);
                    glow   = new Color(0.74f, 1.00f, 0.84f, 1f);
                    break;
                case Faction.Inferno:
                    bgBot  = new Color(0.14f, 0.06f, 0.05f, 1f);
                    bgTop  = new Color(0.28f, 0.11f, 0.08f, 1f);
                    stone  = new Color(0.36f, 0.30f, 0.30f, 1f);
                    roof   = new Color(0.84f, 0.26f, 0.08f, 1f);
                    arcane = new Color(0.98f, 0.44f, 0.10f, 1f);
                    glow   = new Color(1.00f, 0.86f, 0.44f, 1f);
                    break;
                case Faction.Sylvan:
                    bgBot  = new Color(0.08f, 0.14f, 0.09f, 1f);
                    bgTop  = new Color(0.16f, 0.28f, 0.16f, 1f);
                    stone  = new Color(0.76f, 0.66f, 0.44f, 1f);
                    roof   = new Color(0.18f, 0.56f, 0.28f, 1f);
                    arcane = new Color(0.34f, 0.88f, 0.56f, 1f);
                    glow   = new Color(0.96f, 0.94f, 0.66f, 1f);
                    break;
                case Faction.Dungeon:
                    bgBot  = new Color(0.10f, 0.07f, 0.16f, 1f);
                    bgTop  = new Color(0.20f, 0.12f, 0.32f, 1f);
                    stone  = new Color(0.42f, 0.40f, 0.48f, 1f);
                    roof   = new Color(0.56f, 0.22f, 0.84f, 1f);
                    arcane = new Color(0.70f, 0.32f, 0.98f, 1f);
                    glow   = new Color(0.92f, 0.72f, 1.00f, 1f);
                    break;
                case Faction.Academy:
                    bgBot  = new Color(0.09f, 0.12f, 0.20f, 1f);
                    bgTop  = new Color(0.18f, 0.24f, 0.38f, 1f);
                    stone  = new Color(0.86f, 0.76f, 0.56f, 1f);
                    roof   = new Color(0.16f, 0.40f, 0.82f, 1f);
                    arcane = new Color(0.28f, 0.84f, 1.00f, 1f);
                    glow   = new Color(0.82f, 0.98f, 1.00f, 1f);
                    break;
                case Faction.Fortress:
                    bgBot  = new Color(0.11f, 0.12f, 0.16f, 1f);
                    bgTop  = new Color(0.20f, 0.23f, 0.30f, 1f);
                    stone  = new Color(0.60f, 0.62f, 0.66f, 1f);
                    roof   = new Color(0.76f, 0.48f, 0.18f, 1f);
                    arcane = new Color(0.98f, 0.56f, 0.16f, 1f);
                    glow   = new Color(1.00f, 0.88f, 0.56f, 1f);
                    break;
                default:
                    bgBot  = new Color(0.15f, 0.13f, 0.10f, 1f);
                    bgTop  = new Color(0.27f, 0.22f, 0.16f, 1f);
                    stone  = new Color(0.84f, 0.78f, 0.66f, 1f);
                    roof   = new Color(0.64f, 0.24f, 0.16f, 1f);
                    arcane = new Color(0.24f, 0.62f, 0.98f, 1f);
                    glow   = new Color(0.74f, 0.94f, 1.00f, 1f);
                    break;
            }
        }

        private static Sprite BuildSpecificBuildingIcon(TownBuildingDefinition building, Faction faction)
        {
            if (building.category == TownBuildingCategory.Dwelling)
            {
                return BuildIconCreatureTier(faction, Mathf.Clamp(building.associatedCreatureTier, 1, 7), building.isUpgradedDwelling);
            }

            var tex = new Texture2D(96, 96, TextureFormat.RGBA32, false);
            ClearTex(tex);

            ResolveFactionBuildingColors(faction, out Color bgBot, out Color bgTop, out Color stone, out Color roof, out Color arcane, out Color glow);
            Color dark = new Color(0.09f, 0.07f, 0.06f, 1f);

            for (int y = 0; y < 96; y++)
            {
                float t = y / 95f;
                for (int x = 0; x < 96; x++)
                {
                    tex.SetPixel(x, y, Color.Lerp(bgBot, bgTop, t));
                }
            }

            switch (building.buildingType)
            {
                case TownBuildingType.VillageHall:
                    DrawBox(tex, new Rect(18, 16, 60, 34), stone);
                    DrawTriangle(tex, new Vector2(10, 50), new Vector2(86, 50), new Vector2(48, 78), roof);
                    DrawBox(tex, new Rect(40, 16, 16, 22), dark);
                    DrawBox(tex, new Rect(24, 30, 10, 12), BronzeBright);
                    DrawBox(tex, new Rect(62, 30, 10, 12), BronzeBright);
                    break;

                case TownBuildingType.TownHall:
                    DrawBox(tex, new Rect(12, 14, 72, 10), BronzeDark);
                    DrawBox(tex, new Rect(18, 24, 10, 32), stone);
                    DrawBox(tex, new Rect(36, 24, 10, 32), stone);
                    DrawBox(tex, new Rect(50, 24, 10, 32), stone);
                    DrawBox(tex, new Rect(68, 24, 10, 32), stone);
                    DrawTriangle(tex, new Vector2(10, 56), new Vector2(86, 56), new Vector2(48, 82), BronzeBright);
                    DrawDisc(tex, new Vector2(48, 66), 6f, GoldHighlight);
                    break;

                case TownBuildingType.CityHall:
                    DrawBox(tex, new Rect(10, 14, 76, 10), BronzeMid);
                    DrawBox(tex, new Rect(16, 24, 64, 28), stone);
                    DrawDisc(tex, new Vector2(48, 52), 24f, BronzeBright);
                    DrawBox(tex, new Rect(22, 24, 6, 24), dark);
                    DrawBox(tex, new Rect(45, 24, 6, 24), dark);
                    DrawBox(tex, new Rect(68, 24, 6, 24), dark);
                    DrawCapsule(tex, new Vector2(48, 74), new Vector2(48, 88), 3f, GoldHighlight);
                    break;

                case TownBuildingType.Capitol:
                    // Grand golden imperial crown over palace
                    DrawBox(tex, new Rect(12, 12, 72, 24), stone);
                    DrawBox(tex, new Rect(20, 14, 8, 18), dark);
                    DrawBox(tex, new Rect(44, 14, 8, 18), dark);
                    DrawBox(tex, new Rect(68, 14, 8, 18), dark);
                    DrawBox(tex, new Rect(16, 38, 64, 12), GoldHighlight);
                    DrawTriangle(tex, new Vector2(16, 50), new Vector2(36, 50), new Vector2(20, 80), GoldHighlight);
                    DrawTriangle(tex, new Vector2(34, 50), new Vector2(62, 50), new Vector2(48, 86), GoldHighlight);
                    DrawTriangle(tex, new Vector2(60, 50), new Vector2(80, 50), new Vector2(76, 80), GoldHighlight);
                    DrawDisc(tex, new Vector2(48, 60), 6f, WaxCrimsonBright);
                    break;

                case TownBuildingType.Fort:
                    DrawBox(tex, new Rect(14, 14, 68, 44), stone);
                    for (int i = 0; i < 4; i++) DrawBox(tex, new Rect(14 + i * 19, 58, 11, 12), stone);
                    DrawDisc(tex, new Vector2(48, 34), 12f, dark);
                    DrawBox(tex, new Rect(36, 14, 24, 20), dark);
                    break;

                case TownBuildingType.Citadel:
                    DrawBox(tex, new Rect(12, 14, 72, 34), stone * 0.9f);
                    DrawBox(tex, new Rect(32, 14, 32, 62), stone);
                    DrawBox(tex, new Rect(28, 74, 10, 10), GoldHighlight);
                    DrawBox(tex, new Rect(43, 74, 10, 10), GoldHighlight);
                    DrawBox(tex, new Rect(58, 74, 10, 10), GoldHighlight);
                    DrawBox(tex, new Rect(41, 14, 14, 22), dark);
                    DrawBox(tex, new Rect(45, 50, 6, 14), dark);
                    break;

                case TownBuildingType.Castle:
                    DrawBox(tex, new Rect(10, 14, 22, 58), stone);
                    DrawBox(tex, new Rect(64, 14, 22, 58), stone);
                    DrawBox(tex, new Rect(30, 14, 36, 66), stone * 1.05f);
                    DrawTriangle(tex, new Vector2(8, 72), new Vector2(34, 72), new Vector2(21, 88), roof);
                    DrawTriangle(tex, new Vector2(62, 72), new Vector2(88, 72), new Vector2(75, 88), roof);
                    DrawTriangle(tex, new Vector2(28, 80), new Vector2(68, 80), new Vector2(48, 94), GoldHighlight);
                    DrawDisc(tex, new Vector2(48, 32), 11f, dark);
                    DrawBox(tex, new Rect(37, 14, 22, 18), dark);
                    break;

                case TownBuildingType.MageGuild1:
                case TownBuildingType.MageGuild2:
                case TownBuildingType.MageGuild3:
                case TownBuildingType.MageGuild4:
                case TownBuildingType.MageGuild5:
                {
                    int lvl = (building.buildingType - TownBuildingType.MageGuild1) + 1;
                    float towerH = 26f + lvl * 8f;
                    DrawBox(tex, new Rect(34, 12, 28, towerH), stone);
                    DrawDisc(tex, new Vector2(48, 12 + towerH + 10f), 14f + lvl * 1.2f, arcane);
                    DrawRing(tex, new Vector2(48, 12 + towerH + 10f), 14f + lvl * 1.2f, 3f, glow);
                    DrawDisc(tex, new Vector2(44, 12 + towerH + 14f), 4.5f, IvoryLight);
                    // Distinct glowing rune pips along base matching Guild Level 1-5
                    float startX = 48f - (lvl - 1) * 8.5f;
                    for (int i = 0; i < lvl; i++)
                    {
                        DrawDisc(tex, new Vector2(startX + i * 17f, 20f), 5.2f, dark);
                        DrawDisc(tex, new Vector2(startX + i * 17f, 20f), 3.6f, GoldHighlight);
                    }
                    break;
                }

                case TownBuildingType.Tavern:
                    // Frothy medieval tavern tankard
                    DrawRing(tex, new Vector2(68, 44), 13f, 6f, BronzeMid);
                    DrawBox(tex, new Rect(22, 16, 44, 52), new Color(0.68f, 0.42f, 0.16f, 1f));
                    DrawBox(tex, new Rect(22, 26, 44, 6), BronzeBright);
                    DrawBox(tex, new Rect(22, 52, 44, 6), BronzeBright);
                    DrawDisc(tex, new Vector2(34, 70), 11f, IvoryLight);
                    DrawDisc(tex, new Vector2(48, 74), 12f, IvoryLight);
                    DrawDisc(tex, new Vector2(58, 69), 10f, IvoryLight);
                    break;

                case TownBuildingType.Blacksmith:
                    // Forged anvil + hammer
                    DrawBox(tex, new Rect(24, 16, 48, 10), BronzeDark);
                    DrawBox(tex, new Rect(34, 26, 28, 14), BronzeMid);
                    DrawBox(tex, new Rect(14, 40, 56, 16), new Color(0.72f, 0.76f, 0.82f, 1f));
                    DrawTriangle(tex, new Vector2(70, 40), new Vector2(88, 52), new Vector2(70, 56), new Color(0.72f, 0.76f, 0.82f, 1f));
                    DrawCapsule(tex, new Vector2(28, 64), new Vector2(64, 82), 4.2f, new Color(0.68f, 0.42f, 0.18f, 1f));
                    DrawCapsule(tex, new Vector2(54, 86), new Vector2(74, 70), 7.5f, GoldHighlight);
                    break;

                case TownBuildingType.Marketplace:
                    // Golden merchant balance scales
                    DrawBox(tex, new Rect(26, 14, 44, 8), BronzeBright);
                    DrawBox(tex, new Rect(45, 22, 6, 56), BronzeBright);
                    DrawCapsule(tex, new Vector2(18, 68), new Vector2(78, 68), 3.6f, GoldHighlight);
                    DrawCapsule(tex, new Vector2(20, 68), new Vector2(14, 44), 2.0f, IvoryLight);
                    DrawCapsule(tex, new Vector2(20, 68), new Vector2(28, 44), 2.0f, IvoryLight);
                    DrawCapsule(tex, new Vector2(76, 68), new Vector2(68, 44), 2.0f, IvoryLight);
                    DrawCapsule(tex, new Vector2(76, 68), new Vector2(82, 44), 2.0f, IvoryLight);
                    DrawDisc(tex, new Vector2(21, 42), 11f, GoldHighlight);
                    DrawDisc(tex, new Vector2(75, 42), 11f, GoldHighlight);
                    break;

                case TownBuildingType.ResourceSilo:
                    // Stacked logs + steel ore + crystal storehouse
                    DrawBox(tex, new Rect(14, 14, 68, 12), BronzeDark);
                    DrawCapsule(tex, new Vector2(18, 34), new Vector2(52, 34), 7f, new Color(0.62f, 0.38f, 0.18f, 1f));
                    DrawCapsule(tex, new Vector2(24, 48), new Vector2(56, 48), 7f, new Color(0.76f, 0.52f, 0.26f, 1f));
                    DrawTriangle(tex, new Vector2(46, 26), new Vector2(84, 26), new Vector2(66, 60), new Color(0.72f, 0.78f, 0.86f, 1f));
                    DrawTriangle(tex, new Vector2(48, 84), new Vector2(36, 58), new Vector2(60, 58), new Color(0.32f, 0.88f, 0.98f, 1f));
                    break;

                case TownBuildingType.FactionSpecial1:
                    if (faction == Faction.Necropolis)
                    {
                        // Necromancy Amplifier: glowing emerald skull obelisk
                        DrawTriangle(tex, new Vector2(48, 88), new Vector2(24, 16), new Vector2(72, 16), new Color(0.24f, 0.30f, 0.28f, 1f));
                        DrawRing(tex, new Vector2(48, 52), 26f, 3.2f, arcane);
                        DrawDisc(tex, new Vector2(48, 52), 14f, IvoryLight);
                        DrawDisc(tex, new Vector2(43, 53), 3.5f, arcane);
                        DrawDisc(tex, new Vector2(53, 53), 3.5f, arcane);
                    }
                    else if (faction == Faction.Inferno)
                    {
                        // Infernal Loom: blazing horned rift portal
                        DrawRing(tex, new Vector2(48, 48), 28f, 6f, roof);
                        DrawDisc(tex, new Vector2(48, 48), 20f, new Color(0.95f, 0.38f, 0.08f, 0.9f));
                        DrawDisc(tex, new Vector2(48, 48), 11f, GoldHighlight);
                        DrawCapsule(tex, new Vector2(24, 64), new Vector2(14, 84), 4.2f, stone);
                        DrawCapsule(tex, new Vector2(72, 64), new Vector2(82, 84), 4.2f, stone);
                    }
                    else if (faction == Faction.Sylvan)
                    {
                        // Mystic Pond: luminous emerald grove basin
                        DrawDisc(tex, new Vector2(48, 36), 28f, stone);
                        DrawDisc(tex, new Vector2(48, 36), 22f, arcane);
                        DrawDisc(tex, new Vector2(48, 38), 12f, glow);
                        DrawTriangle(tex, new Vector2(48, 84), new Vector2(34, 52), new Vector2(62, 52), roof);
                    }
                    else if (faction == Faction.Dungeon)
                    {
                        // Altar of Elements: glowing amethyst prism monolith
                        DrawBox(tex, new Rect(18, 16, 60, 14), stone);
                        DrawTriangle(tex, new Vector2(48, 86), new Vector2(26, 46), new Vector2(70, 46), arcane);
                        DrawTriangle(tex, new Vector2(48, 22), new Vector2(70, 46), new Vector2(26, 46), roof);
                        DrawDisc(tex, new Vector2(48, 48), 8f, glow);
                    }
                    else if (faction == Faction.Academy)
                    {
                        // Artifact Merchant: gilded arcane relic ring & sapphire gem
                        DrawRing(tex, new Vector2(48, 46), 24f, 6.5f, GoldHighlight);
                        DrawTriangle(tex, new Vector2(48, 84), new Vector2(34, 62), new Vector2(62, 62), arcane);
                        DrawDisc(tex, new Vector2(48, 66), 7f, glow);
                    }
                    else if (faction == Faction.Fortress)
                    {
                        // Runic Shrine: forged rune anvil & blazing crest
                        DrawBox(tex, new Rect(22, 16, 52, 14), stone);
                        DrawBox(tex, new Rect(30, 30, 36, 36), new Color(0.28f, 0.30f, 0.34f, 1f));
                        DrawRing(tex, new Vector2(48, 48), 18f, 3.6f, arcane);
                        DrawTriangle(tex, new Vector2(48, 72), new Vector2(36, 42), new Vector2(60, 42), GoldHighlight);
                    }
                    else
                    {
                        // Haven Training Grounds: radiant crossed swords & knight shield
                        DrawCapsule(tex, new Vector2(18, 18), new Vector2(78, 78), 4.5f, IvoryLight);
                        DrawCapsule(tex, new Vector2(78, 18), new Vector2(18, 78), 4.5f, IvoryLight);
                        DrawBox(tex, new Rect(32, 30, 32, 26), GoldHighlight);
                        DrawTriangle(tex, new Vector2(32, 30), new Vector2(64, 30), new Vector2(48, 14), GoldHighlight);
                        DrawBox(tex, new Rect(36, 33, 24, 20), new Color(0.18f, 0.36f, 0.72f, 1f));
                    }
                    break;

                default:
                    DrawDisc(tex, new Vector2(48, 48), 24f, BronzeBright);
                    break;
            }

            return CreateClampedSprite(tex, Vector4.zero);
        }

        // =====================================================================
        // HERO STAT, BUTTON, SECONDARY SKILL, PERK & ADVENTURE NODE ICONS (64x64)
        // =====================================================================
        private static void FillMedallionBackdrop(Texture2D tex, Color edgeCol, Color centerCol)
        {
            int s = tex.width;
            float half = (s - 1) * 0.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    tex.SetPixel(x, y, Color.Lerp(edgeCol, centerCol, r));
                }
            }
        }

        private static Sprite BuildIconStatAttack()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);
            Color blade = new Color(0.92f, 0.94f, 0.98f, 1f);
            Color hilt = GoldHighlight;
            Color crimson = new Color(0.86f, 0.26f, 0.22f, 1f);
            DrawDisc(tex, new Vector2(32, 32), 26f, new Color(0.28f, 0.10f, 0.09f, 0.95f));
            DrawRing(tex, new Vector2(32, 32), 25f, 2.6f, BronzeBright);
            DrawCapsule(tex, new Vector2(16, 16), new Vector2(48, 48), 3.2f, blade);
            DrawCapsule(tex, new Vector2(48, 16), new Vector2(16, 48), 3.2f, blade);
            DrawCapsule(tex, new Vector2(15, 25), new Vector2(25, 15), 2.8f, hilt);
            DrawCapsule(tex, new Vector2(39, 15), new Vector2(49, 25), 2.8f, hilt);
            DrawDisc(tex, new Vector2(32, 32), 4.5f, crimson);
            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconStatDefense()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);
            DrawDisc(tex, new Vector2(32, 32), 26f, new Color(0.10f, 0.19f, 0.30f, 0.95f));
            DrawRing(tex, new Vector2(32, 32), 25f, 2.6f, BronzeBright);
            DrawBox(tex, new Rect(18, 28, 28, 20), BronzeBright);
            DrawTriangle(tex, new Vector2(18, 28), new Vector2(46, 28), new Vector2(32, 11), BronzeBright);
            DrawBox(tex, new Rect(21, 30, 22, 16), new Color(0.24f, 0.48f, 0.78f, 1f));
            DrawTriangle(tex, new Vector2(21, 30), new Vector2(43, 30), new Vector2(32, 15), new Color(0.18f, 0.38f, 0.64f, 1f));
            DrawBox(tex, new Rect(30.5f, 18, 3f, 26f), GoldHighlight);
            DrawBox(tex, new Rect(22, 34, 20, 3f), GoldHighlight);
            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconStatSpellPower()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);
            DrawDisc(tex, new Vector2(32, 32), 26f, new Color(0.22f, 0.11f, 0.30f, 0.95f));
            DrawRing(tex, new Vector2(32, 32), 25f, 2.6f, BronzeBright);
            DrawTriangle(tex, new Vector2(32, 54), new Vector2(16, 24), new Vector2(48, 24), new Color(0.68f, 0.32f, 0.96f, 1f));
            DrawTriangle(tex, new Vector2(32, 11), new Vector2(46, 28), new Vector2(18, 28), new Color(0.52f, 0.22f, 0.80f, 1f));
            DrawDisc(tex, new Vector2(32, 31), 9f, new Color(0.92f, 0.74f, 1f, 1f));
            DrawDisc(tex, new Vector2(32, 31), 4.5f, IvoryLight);
            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconStatKnowledge()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);
            DrawDisc(tex, new Vector2(32, 32), 26f, new Color(0.10f, 0.24f, 0.28f, 0.95f));
            DrawRing(tex, new Vector2(32, 32), 25f, 2.6f, BronzeBright);
            // Open gilded tome
            DrawBox(tex, new Rect(14, 18, 36, 28), BronzeDark);
            DrawBox(tex, new Rect(16, 20, 15, 24), ParchmentLight);
            DrawBox(tex, new Rect(33, 20, 15, 24), ParchmentLight);
            DrawBox(tex, new Rect(31, 18, 2, 28), BronzeBright);
            DrawBox(tex, new Rect(19, 36, 9, 2), InkDark);
            DrawBox(tex, new Rect(19, 30, 9, 2), InkDark);
            DrawBox(tex, new Rect(36, 36, 9, 2), InkDark);
            DrawBox(tex, new Rect(36, 30, 9, 2), InkDark);
            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconStatMorale()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);
            DrawDisc(tex, new Vector2(32, 32), 26f, new Color(0.11f, 0.26f, 0.14f, 0.95f));
            DrawRing(tex, new Vector2(32, 32), 25f, 2.6f, BronzeBright);
            // War banner pennant
            DrawCapsule(tex, new Vector2(20, 13), new Vector2(20, 52), 2.6f, GoldHighlight);
            DrawTriangle(tex, new Vector2(21, 50), new Vector2(21, 24), new Vector2(51, 38), EmeraldBright);
            DrawTriangle(tex, new Vector2(23, 45), new Vector2(23, 29), new Vector2(43, 38), GoldHighlight);
            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconStatLuck()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);
            DrawDisc(tex, new Vector2(32, 32), 26f, new Color(0.24f, 0.21f, 0.08f, 0.95f));
            DrawRing(tex, new Vector2(32, 32), 25f, 2.6f, BronzeBright);
            // Four-leaf golden clover
            Color leaf = new Color(0.42f, 0.88f, 0.45f, 1f);
            DrawDisc(tex, new Vector2(25, 40), 9.5f, leaf);
            DrawDisc(tex, new Vector2(39, 40), 9.5f, leaf);
            DrawDisc(tex, new Vector2(25, 26), 9.5f, leaf);
            DrawDisc(tex, new Vector2(39, 26), 9.5f, leaf);
            DrawDisc(tex, new Vector2(32, 33), 5.5f, GoldHighlight);
            DrawCapsule(tex, new Vector2(32, 26), new Vector2(32, 12), 2.4f, EmeraldBright);
            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconMovement()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);
            // Winged travel boot / compass arrow
            DrawDisc(tex, new Vector2(32, 32), 26f, new Color(0.14f, 0.22f, 0.14f, 0.95f));
            DrawRing(tex, new Vector2(32, 32), 25f, 2.5f, BronzeBright);
            DrawBox(tex, new Rect(22, 16, 12, 30), BronzeMid);
            DrawBox(tex, new Rect(22, 16, 26, 11), BronzeBright);
            DrawTriangle(tex, new Vector2(12, 42), new Vector2(26, 36), new Vector2(26, 48), GoldHighlight);
            DrawTriangle(tex, new Vector2(14, 34), new Vector2(24, 30), new Vector2(24, 38), IvoryLight);
            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconArtifacts()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);
            // Golden chalice / jeweled crown emblem
            DrawBox(tex, new Rect(20, 12, 24, 6), BronzeBright);
            DrawBox(tex, new Rect(29, 18, 6, 14), BronzeMid);
            DrawTriangle(tex, new Vector2(16, 50), new Vector2(48, 50), new Vector2(32, 26), GoldHighlight);
            DrawBox(tex, new Rect(16, 46, 32, 6), GoldHighlight);
            DrawDisc(tex, new Vector2(32, 42), 5.5f, WaxCrimsonBright);
            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconSkills()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);
            // Crossed sword and gilded spell scroll
            DrawBox(tex, new Rect(14, 16, 26, 34), ParchmentMid);
            DrawBox(tex, new Rect(12, 46, 30, 5), BronzeBright);
            DrawBox(tex, new Rect(12, 13, 30, 5), BronzeBright);
            DrawCapsule(tex, new Vector2(18, 16), new Vector2(52, 52), 3.2f, IvoryLight);
            DrawCapsule(tex, new Vector2(40, 26), new Vector2(50, 16), 2.8f, GoldHighlight);
            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconSkillTree()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);
            // Branching gilded skill tree nodes
            DrawCapsule(tex, new Vector2(32, 14), new Vector2(32, 34), 3.0f, BronzeBright);
            DrawCapsule(tex, new Vector2(32, 34), new Vector2(16, 48), 2.6f, BronzeBright);
            DrawCapsule(tex, new Vector2(32, 34), new Vector2(48, 48), 2.6f, BronzeBright);
            DrawCapsule(tex, new Vector2(32, 34), new Vector2(32, 52), 2.6f, BronzeBright);
            DrawDisc(tex, new Vector2(32, 14), 7.5f, GoldHighlight);
            DrawDisc(tex, new Vector2(32, 34), 6.5f, BronzeBright);
            DrawDisc(tex, new Vector2(16, 48), 6.5f, EmeraldBright);
            DrawDisc(tex, new Vector2(32, 52), 6.5f, GoldHighlight);
            DrawDisc(tex, new Vector2(48, 48), 6.5f, AzureGlow);
            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconSecondarySkill(SecondarySkillType skillType)
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);

            switch (skillType)
            {
                case SecondarySkillType.Offense:
                    FillMedallionBackdrop(tex, new Color(0.24f, 0.08f, 0.07f, 1f), new Color(0.46f, 0.14f, 0.10f, 1f));
                    DrawCapsule(tex, new Vector2(12, 12), new Vector2(52, 52), 4.0f, IvoryLight);
                    DrawCapsule(tex, new Vector2(52, 12), new Vector2(12, 52), 4.0f, IvoryLight);
                    DrawCapsule(tex, new Vector2(12, 24), new Vector2(24, 12), 3.2f, GoldHighlight);
                    DrawCapsule(tex, new Vector2(40, 12), new Vector2(52, 24), 3.2f, GoldHighlight);
                    break;

                case SecondarySkillType.Armorer:
                    FillMedallionBackdrop(tex, new Color(0.10f, 0.16f, 0.26f, 1f), new Color(0.20f, 0.34f, 0.52f, 1f));
                    DrawBox(tex, new Rect(14, 28, 36, 24), BronzeBright);
                    DrawTriangle(tex, new Vector2(14, 28), new Vector2(50, 28), new Vector2(32, 8), BronzeBright);
                    DrawBox(tex, new Rect(18, 30, 28, 19), new Color(0.32f, 0.44f, 0.58f, 1f));
                    DrawTriangle(tex, new Vector2(18, 30), new Vector2(46, 30), new Vector2(32, 13), new Color(0.22f, 0.32f, 0.44f, 1f));
                    DrawBox(tex, new Rect(30, 16, 4, 30), GoldHighlight);
                    DrawBox(tex, new Rect(20, 35, 24, 4), GoldHighlight);
                    break;

                case SecondarySkillType.Leadership:
                    FillMedallionBackdrop(tex, new Color(0.26f, 0.18f, 0.06f, 1f), new Color(0.48f, 0.34f, 0.11f, 1f));
                    DrawBox(tex, new Rect(14, 14, 36, 9), GoldHighlight);
                    DrawTriangle(tex, new Vector2(14, 23), new Vector2(28, 23), new Vector2(16, 48), GoldHighlight);
                    DrawTriangle(tex, new Vector2(24, 23), new Vector2(40, 23), new Vector2(32, 54), GoldHighlight);
                    DrawTriangle(tex, new Vector2(36, 23), new Vector2(50, 23), new Vector2(48, 48), GoldHighlight);
                    DrawDisc(tex, new Vector2(32, 31), 5f, WaxCrimsonBright);
                    break;

                case SecondarySkillType.Luck:
                    FillMedallionBackdrop(tex, new Color(0.08f, 0.24f, 0.12f, 1f), new Color(0.18f, 0.44f, 0.22f, 1f));
                    DrawDisc(tex, new Vector2(24, 41), 11f, EmeraldBright);
                    DrawDisc(tex, new Vector2(40, 41), 11f, EmeraldBright);
                    DrawDisc(tex, new Vector2(24, 25), 11f, EmeraldBright);
                    DrawDisc(tex, new Vector2(40, 25), 11f, EmeraldBright);
                    DrawDisc(tex, new Vector2(32, 33), 6.5f, GoldHighlight);
                    DrawCapsule(tex, new Vector2(32, 26), new Vector2(32, 8), 2.8f, GoldHighlight);
                    break;

                case SecondarySkillType.LightMagic:
                    FillMedallionBackdrop(tex, new Color(0.28f, 0.22f, 0.08f, 1f), new Color(0.56f, 0.44f, 0.16f, 1f));
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI * 0.25f;
                        Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        DrawCapsule(tex, new Vector2(32, 32), new Vector2(32, 32) + d * 24f, 2.8f, GoldHighlight);
                    }
                    DrawDisc(tex, new Vector2(32, 32), 13f, IvoryLight);
                    DrawRing(tex, new Vector2(32, 32), 15f, 2.5f, GoldHighlight);
                    break;

                case SecondarySkillType.DarkMagic:
                    FillMedallionBackdrop(tex, new Color(0.14f, 0.07f, 0.22f, 1f), new Color(0.32f, 0.14f, 0.48f, 1f));
                    DrawDisc(tex, new Vector2(30, 32), 19f, new Color(0.76f, 0.48f, 1f, 1f));
                    DrawDisc(tex, new Vector2(38, 35), 16f, new Color(0.18f, 0.09f, 0.28f, 1f));
                    DrawDisc(tex, new Vector2(44, 22), 4.5f, WaxCrimsonBright);
                    DrawDisc(tex, new Vector2(40, 46), 3.5f, IvoryLight);
                    break;

                case SecondarySkillType.DestructiveMagic:
                    FillMedallionBackdrop(tex, new Color(0.28f, 0.08f, 0.04f, 1f), new Color(0.58f, 0.20f, 0.06f, 1f));
                    DrawDisc(tex, new Vector2(32, 24), 16f, new Color(0.95f, 0.36f, 0.08f, 1f));
                    DrawTriangle(tex, new Vector2(16, 26), new Vector2(48, 26), new Vector2(32, 56), new Color(1f, 0.52f, 0.10f, 1f));
                    DrawTriangle(tex, new Vector2(22, 24), new Vector2(42, 24), new Vector2(32, 46), GoldHighlight);
                    DrawDisc(tex, new Vector2(32, 24), 7f, IvoryLight);
                    break;

                case SecondarySkillType.SummoningMagic: // A star in a summoning circle
                    FillMedallionBackdrop(tex, new Color(0.05f, 0.20f, 0.14f, 1f), new Color(0.12f, 0.42f, 0.28f, 1f));
                    DrawRing(tex, new Vector2(32, 32), 22f, 2.5f, EmeraldBright);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = (0.25f + i * 0.4f) * Mathf.PI * 2f * 0.5f + Mathf.PI * 0.25f;
                        float b = a + Mathf.PI * 0.8f;
                        DrawCapsule(tex, new Vector2(32, 32) + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 20f, new Vector2(32, 32) + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * 20f, 2.2f, GoldHighlight);
                    }
                    DrawDisc(tex, new Vector2(32, 32), 4.5f, IvoryLight);
                    break;

                default: // Logistics fallback for any legacy reference
                    FillMedallionBackdrop(tex, new Color(0.12f, 0.20f, 0.12f, 1f), new Color(0.24f, 0.38f, 0.22f, 1f));
                    DrawCapsule(tex, new Vector2(14, 32), new Vector2(44, 32), 4.5f, GoldHighlight);
                    DrawTriangle(tex, new Vector2(54, 32), new Vector2(36, 18), new Vector2(36, 46), GoldHighlight);
                    break;
            }

            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconPerk(HeroPerk perk)
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);

            string id = perk != null && !string.IsNullOrEmpty(perk.PerkId) ? perk.PerkId.ToLowerInvariant() : "";
            bool isOffense = perk != null && perk.ParentSkill == SecondarySkillType.Offense;
            FillMedallionBackdrop(
                tex,
                isOffense ? new Color(0.26f, 0.09f, 0.07f, 1f) : new Color(0.22f, 0.16f, 0.07f, 1f),
                isOffense ? new Color(0.46f, 0.18f, 0.11f, 1f) : new Color(0.42f, 0.30f, 0.12f, 1f)
            );

            if (id.Contains("archery") || id.Contains("sharpshooter"))
            {
                DrawRing(tex, new Vector2(24, 32), 18f, 3.6f, GoldHighlight);
                DrawCapsule(tex, new Vector2(14, 32), new Vector2(50, 32), 2.8f, IvoryLight);
                DrawTriangle(tex, new Vector2(56, 32), new Vector2(44, 24), new Vector2(44, 40), GoldHighlight);
                if (id.Contains("sharpshooter")) DrawRing(tex, new Vector2(48, 32), 10f, 2.2f, WaxCrimsonBright);
            }
            else if (id.Contains("tactics"))
            {
                // Tactical grid & advance arrows
                DrawBox(tex, new Rect(12, 12, 16, 16), BronzeMid);
                DrawBox(tex, new Rect(36, 12, 16, 16), BronzeMid);
                DrawBox(tex, new Rect(12, 36, 16, 16), GoldHighlight);
                DrawBox(tex, new Rect(36, 36, 16, 16), AzureGlow);
            }
            else if (id.Contains("frenzy") || id.Contains("retribution") || id.Contains("fervent"))
            {
                // Blazing sword strike
                DrawTriangle(tex, new Vector2(14, 18), new Vector2(50, 18), new Vector2(32, 54), new Color(1f, 0.45f, 0.12f, 1f));
                DrawCapsule(tex, new Vector2(32, 10), new Vector2(32, 52), 3.4f, IvoryLight);
                DrawCapsule(tex, new Vector2(22, 22), new Vector2(42, 22), 3.0f, GoldHighlight);
            }
            else if (id.Contains("fear"))
            {
                // Dread eye / horned skull
                DrawDisc(tex, new Vector2(32, 34), 17f, new Color(0.55f, 0.22f, 0.72f, 1f));
                DrawDisc(tex, new Vector2(26, 36), 4.5f, IronDark);
                DrawDisc(tex, new Vector2(38, 36), 4.5f, IronDark);
                DrawDisc(tex, new Vector2(26, 36), 2.2f, WaxCrimsonBright);
                DrawDisc(tex, new Vector2(38, 36), 2.2f, WaxCrimsonBright);
            }
            else if (id.Contains("rallying") || id.Contains("vanguard"))
            {
                // Radiant shield & star
                DrawBox(tex, new Rect(18, 28, 28, 20), GoldHighlight);
                DrawTriangle(tex, new Vector2(18, 28), new Vector2(46, 28), new Vector2(32, 10), GoldHighlight);
                DrawDisc(tex, new Vector2(32, 34), 7f, EmeraldBright);
            }
            else
            {
                // Momentum / general heroic star crest
                DrawCapsule(tex, new Vector2(12, 32), new Vector2(44, 32), 4f, GoldHighlight);
                DrawTriangle(tex, new Vector2(54, 32), new Vector2(36, 18), new Vector2(36, 46), IvoryLight);
            }

            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconAdventureNode(int kind)
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);

            if (kind == 0) // Movement / Logistics branch
            {
                FillMedallionBackdrop(tex, new Color(0.10f, 0.20f, 0.12f, 1f), new Color(0.20f, 0.36f, 0.20f, 1f));
                DrawBox(tex, new Rect(22, 14, 12, 32), BronzeMid);
                DrawBox(tex, new Rect(22, 14, 26, 12), GoldHighlight);
                DrawTriangle(tex, new Vector2(10, 44), new Vector2(24, 36), new Vector2(24, 50), IvoryLight);
            }
            else if (kind == 1) // PathFinding branch (compass rose)
            {
                FillMedallionBackdrop(tex, new Color(0.20f, 0.15f, 0.08f, 1f), new Color(0.36f, 0.28f, 0.14f, 1f));
                DrawRing(tex, new Vector2(32, 32), 20f, 3.0f, BronzeBright);
                DrawTriangle(tex, new Vector2(32, 54), new Vector2(25, 32), new Vector2(39, 32), GoldHighlight);
                DrawTriangle(tex, new Vector2(32, 10), new Vector2(39, 32), new Vector2(25, 32), IvoryMuted);
                DrawDisc(tex, new Vector2(32, 32), 4.5f, WaxCrimsonBright);
            }
            else if (kind == 2) // Scouting (spyglass / eagle eye)
            {
                FillMedallionBackdrop(tex, new Color(0.08f, 0.18f, 0.26f, 1f), new Color(0.16f, 0.34f, 0.48f, 1f));
                DrawRing(tex, new Vector2(32, 32), 18f, 3.2f, AzureGlow);
                DrawDisc(tex, new Vector2(32, 32), 11f, IvoryLight);
                DrawDisc(tex, new Vector2(32, 32), 5.5f, IronDark);
                DrawDisc(tex, new Vector2(29, 35), 2.5f, AzureGlow);
            }
            else // Stealth (shadow hood / dagger)
            {
                FillMedallionBackdrop(tex, new Color(0.12f, 0.10f, 0.18f, 1f), new Color(0.24f, 0.18f, 0.36f, 1f));
                DrawTriangle(tex, new Vector2(32, 54), new Vector2(12, 16), new Vector2(52, 16), new Color(0.32f, 0.28f, 0.42f, 1f));
                DrawTriangle(tex, new Vector2(32, 46), new Vector2(20, 22), new Vector2(44, 22), IronDark);
                DrawDisc(tex, new Vector2(27, 34), 3.0f, AzureGlow);
                DrawDisc(tex, new Vector2(37, 34), 3.0f, AzureGlow);
            }

            return CreateClampedSprite(tex, Vector4.zero);
        }

        // =====================================================================
        // EQUIPMENT SLOT SILHOUETTES & TREASURE CHEST ICONS (64x64 RGBA)
        // =====================================================================
        private static Sprite BuildIconTreasureChest()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);
            FillMedallionBackdrop(tex, new Color(0.20f, 0.13f, 0.06f, 1f), new Color(0.38f, 0.25f, 0.10f, 1f));

            // Chest base (oak wood)
            DrawBox(tex, new Rect(11, 13, 42, 24), new Color(0.42f, 0.24f, 0.10f, 1f));
            // Curved arched lid
            DrawBox(tex, new Rect(11, 35, 42, 11), new Color(0.54f, 0.32f, 0.13f, 1f));
            DrawDisc(tex, new Vector2(20, 44), 9f, new Color(0.54f, 0.32f, 0.13f, 1f));
            DrawDisc(tex, new Vector2(44, 44), 9f, new Color(0.54f, 0.32f, 0.13f, 1f));
            DrawBox(tex, new Rect(20, 44, 24, 9), new Color(0.54f, 0.32f, 0.13f, 1f));

            // Tarnished bronze straps & trim
            DrawBox(tex, new Rect(11, 33, 42, 4), BronzeBright);
            DrawBox(tex, new Rect(11, 13, 42, 3), BronzeMid);
            DrawBox(tex, new Rect(15, 13, 4, 38), BronzeMid);
            DrawBox(tex, new Rect(45, 13, 4, 38), BronzeMid);

            // Golden lock clasp & radiant gleam
            DrawBox(tex, new Rect(27, 26, 10, 13), GoldHighlight);
            DrawDisc(tex, new Vector2(32, 31), 2.4f, IronDark);
            DrawDisc(tex, new Vector2(32, 48), 3.0f, IvoryLight);

            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconExpStar()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);
            FillMedallionBackdrop(tex, new Color(0.08f, 0.16f, 0.28f, 1f), new Color(0.16f, 0.34f, 0.56f, 1f));

            // Open tome base
            DrawBox(tex, new Rect(12, 14, 19, 24), ParchmentMid);
            DrawBox(tex, new Rect(33, 14, 19, 24), ParchmentLight);
            DrawBox(tex, new Rect(30, 13, 4, 26), BronzeDark);

            // Radiant Experience Star rising above the tome
            DrawTriangle(tex, new Vector2(32, 57), new Vector2(25, 36), new Vector2(39, 36), GoldHighlight);
            DrawTriangle(tex, new Vector2(32, 24), new Vector2(25, 45), new Vector2(39, 45), GoldHighlight);
            DrawTriangle(tex, new Vector2(14, 41), new Vector2(32, 34), new Vector2(32, 48), AzureGlow);
            DrawTriangle(tex, new Vector2(50, 41), new Vector2(32, 34), new Vector2(32, 48), AzureGlow);
            DrawDisc(tex, new Vector2(32, 41), 6.5f, IvoryLight);

            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconArtifactSlot(ArtifactSlotType slotType)
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);
            Color silLight = new Color(0.76f, 0.69f, 0.56f, 0.92f);
            Color silMid   = new Color(0.56f, 0.48f, 0.36f, 0.90f);
            Color silDark  = new Color(0.24f, 0.20f, 0.16f, 0.95f);

            switch (slotType)
            {
                case ArtifactSlotType.Head:
                    // Knight Great Helm
                    DrawDisc(tex, new Vector2(32, 38), 16f, silLight);
                    DrawBox(tex, new Rect(16, 16, 32, 22), silLight);
                    DrawBox(tex, new Rect(20, 29, 24, 4), silDark);
                    DrawBox(tex, new Rect(30, 17, 4, 16), silDark);
                    DrawCapsule(tex, new Vector2(32, 54), new Vector2(32, 40), 2.5f, BronzeBright);
                    break;

                case ArtifactSlotType.Neck:
                    // Ornate Amulet Pendant
                    DrawRing(tex, new Vector2(32, 40), 14f, 2.4f, silMid);
                    DrawTriangle(tex, new Vector2(32, 32), new Vector2(22, 20), new Vector2(42, 20), BronzeBright);
                    DrawTriangle(tex, new Vector2(32, 10), new Vector2(22, 20), new Vector2(42, 20), BronzeBright);
                    DrawDisc(tex, new Vector2(32, 20), 5.5f, AzureGlow);
                    break;

                case ArtifactSlotType.Body:
                    // Plate Cuirass Breastplate
                    DrawBox(tex, new Rect(16, 22, 32, 26), silLight);
                    DrawDisc(tex, new Vector2(15, 44), 7f, silMid);
                    DrawDisc(tex, new Vector2(49, 44), 7f, silMid);
                    DrawTriangle(tex, new Vector2(18, 22), new Vector2(46, 22), new Vector2(32, 11), silMid);
                    DrawDisc(tex, new Vector2(32, 48), 7f, silDark);
                    DrawCapsule(tex, new Vector2(32, 16), new Vector2(32, 42), 1.8f, silDark);
                    break;

                case ArtifactSlotType.RightHand:
                    // Broadsword
                    DrawCapsule(tex, new Vector2(15, 15), new Vector2(50, 50), 3.6f, silLight);
                    DrawTriangle(tex, new Vector2(54, 54), new Vector2(44, 52), new Vector2(52, 44), IvoryLight);
                    DrawCapsule(tex, new Vector2(16, 30), new Vector2(30, 16), 3.2f, BronzeBright);
                    DrawDisc(tex, new Vector2(13, 13), 4.0f, GoldHighlight);
                    break;

                case ArtifactSlotType.LeftHand:
                    // Kite Shield
                    DrawBox(tex, new Rect(15, 29, 34, 21), silLight);
                    DrawTriangle(tex, new Vector2(15, 29), new Vector2(49, 29), new Vector2(32, 10), silLight);
                    DrawBox(tex, new Rect(20, 31, 24, 15), silMid);
                    DrawTriangle(tex, new Vector2(20, 31), new Vector2(44, 31), new Vector2(32, 16), silMid);
                    DrawDisc(tex, new Vector2(32, 34), 5.0f, BronzeBright);
                    break;

                case ArtifactSlotType.RingLeft:
                case ArtifactSlotType.RingRight:
                    // Signet Ring (Left leans left gem, Right leans right gem)
                    float gemX = slotType == ArtifactSlotType.RingLeft ? 28f : 36f;
                    DrawRing(tex, new Vector2(32, 28), 15f, 4.2f, BronzeBright);
                    DrawDisc(tex, new Vector2(gemX, 44), 7.5f, slotType == ArtifactSlotType.RingLeft ? AzureGlow : GoldHighlight);
                    DrawDisc(tex, new Vector2(gemX - 1.5f, 46), 2.5f, IvoryLight);
                    break;

                case ArtifactSlotType.Cape:
                    // Flowing Heraldic Mantle / Cloak
                    DrawTriangle(tex, new Vector2(32, 54), new Vector2(12, 12), new Vector2(52, 12), silMid);
                    DrawTriangle(tex, new Vector2(32, 49), new Vector2(19, 15), new Vector2(45, 15), silLight);
                    DrawBox(tex, new Rect(21, 46, 22, 6), BronzeBright);
                    DrawDisc(tex, new Vector2(32, 49), 4.0f, GoldHighlight);
                    break;

                case ArtifactSlotType.Feet:
                    // Pair of Armored Greaves / Boots
                    DrawBox(tex, new Rect(13, 18, 12, 30), silLight);
                    DrawBox(tex, new Rect(13, 14, 18, 9), silMid);
                    DrawBox(tex, new Rect(36, 18, 12, 30), silLight);
                    DrawBox(tex, new Rect(36, 14, 18, 9), silMid);
                    DrawBox(tex, new Rect(13, 44, 12, 4), BronzeBright);
                    DrawBox(tex, new Rect(36, 44, 12, 4), BronzeBright);
                    break;

                case ArtifactSlotType.Pocket:
                default:
                    // Leather Belt Pouch / Relic Tome
                    DrawBox(tex, new Rect(15, 13, 34, 34), silMid);
                    DrawBox(tex, new Rect(19, 17, 26, 26), silLight);
                    DrawBox(tex, new Rect(15, 44, 34, 6), BronzeBright);
                    DrawDisc(tex, new Vector2(32, 30), 6.0f, GoldHighlight);
                    break;
            }

            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconUpgradeBadge(bool isVariantB)
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ClearTex(tex);

            Color bgInner = isVariantB ? new Color(0.08f, 0.18f, 0.32f, 1f) : new Color(0.26f, 0.17f, 0.05f, 1f);
            Color bgRing  = isVariantB ? new Color(0.45f, 0.80f, 1.00f, 1f) : GoldHighlight;
            Color mainCol = isVariantB ? new Color(0.84f, 0.94f, 1.00f, 1f) : GoldHighlight;
            Color subCol  = isVariantB ? AzureGlow : IvoryLight;

            DrawDisc(tex, new Vector2(32, 32), 27f, bgRing);
            DrawDisc(tex, new Vector2(32, 32), 22f, bgInner);

            if (!isVariantB)
            {
                // Upgrade A: Bold gilded upward chevron + star crown
                DrawCapsule(tex, new Vector2(18, 24), new Vector2(32, 40), 4.2f, mainCol);
                DrawCapsule(tex, new Vector2(46, 24), new Vector2(32, 40), 4.2f, mainCol);
                DrawDisc(tex, new Vector2(32, 47), 4.2f, subCol);
            }
            else
            {
                // Upgrade B: Bright silver-azure double stacked chevrons (Tribes of the East alternate upgrade)
                DrawCapsule(tex, new Vector2(18, 19), new Vector2(32, 33), 3.6f, subCol);
                DrawCapsule(tex, new Vector2(46, 19), new Vector2(32, 33), 3.6f, subCol);
                DrawCapsule(tex, new Vector2(18, 31), new Vector2(32, 46), 3.8f, mainCol);
                DrawCapsule(tex, new Vector2(46, 31), new Vector2(32, 46), 3.8f, mainCol);
            }

            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildMinimapFrameSprite()
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            Color32[] px = new Color32[s * s];

            Color outerRim   = new Color(0.08f, 0.07f, 0.06f, 1f);
            Color silverEdge = new Color(0.58f, 0.56f, 0.52f, 1f);
            Color bronzeTrim = new Color(0.72f, 0.57f, 0.30f, 1f);
            Color ironBody   = new Color(0.14f, 0.12f, 0.10f, 1f);
            Color innerBevel = new Color(0.32f, 0.25f, 0.16f, 1f);
            Color wellDark   = new Color(0.05f, 0.04f, 0.04f, 0.98f);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    int d = Mathf.Min(Mathf.Min(x, s - 1 - x), Mathf.Min(y, s - 1 - y));
                    Color c;
                    if (d <= 1) c = outerRim;
                    else if (d == 2) c = silverEdge;
                    else if (d <= 4) c = ironBody;
                    else if (d == 5) c = bronzeTrim;
                    else if (d <= 7) c = ironBody;
                    else if (d == 8) c = innerBevel;
                    else c = wellDark;

                    // Subtle metallic corner filigree rivets
                    bool inCorner = (x < 10 || x >= s - 10) && (y < 10 || y >= s - 10);
                    if (inCorner && d >= 2 && d <= 7)
                    {
                        float cx = x < s / 2 ? 5f : s - 6f;
                        float cy = y < s / 2 ? 5f : s - 6f;
                        float r = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy));
                        if (r < 2.3f) c = GoldHighlight;
                        else if (r < 3.4f) c = BronzeDark;
                    }

                    px[y * s + x] = c;
                }
            }

            tex.SetPixels32(px);
            return CreateClampedSprite(tex, new Vector4(12f, 12f, 12f, 12f));
        }

        private static Sprite BuildTownPortraitSprite(Faction faction)
        {
            const int s = 128;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);

            Color skyTop, skyBottom, groundCol, wallLight, wallMid, wallDark, roofCol, glowCol;
            switch (faction)
            {
                case Faction.Necropolis:
                    skyTop    = new Color(0.08f, 0.13f, 0.14f, 1f);
                    skyBottom = new Color(0.16f, 0.26f, 0.22f, 1f);
                    groundCol = new Color(0.13f, 0.14f, 0.12f, 1f);
                    wallLight = new Color(0.34f, 0.38f, 0.40f, 1f);
                    wallMid   = new Color(0.22f, 0.25f, 0.27f, 1f);
                    wallDark  = new Color(0.11f, 0.13f, 0.15f, 1f);
                    roofCol   = new Color(0.14f, 0.44f, 0.36f, 1f);
                    glowCol   = new Color(0.38f, 0.94f, 0.68f, 1f);
                    break;
                case Faction.Inferno:
                    skyTop    = new Color(0.20f, 0.06f, 0.05f, 1f);
                    skyBottom = new Color(0.62f, 0.22f, 0.08f, 1f);
                    groundCol = new Color(0.14f, 0.09f, 0.08f, 1f);
                    wallLight = new Color(0.30f, 0.22f, 0.22f, 1f);
                    wallMid   = new Color(0.18f, 0.14f, 0.14f, 1f);
                    wallDark  = new Color(0.09f, 0.07f, 0.08f, 1f);
                    roofCol   = new Color(0.76f, 0.24f, 0.08f, 1f);
                    glowCol   = new Color(1.00f, 0.56f, 0.12f, 1f);
                    break;
                case Faction.Sylvan:
                    skyTop    = new Color(0.10f, 0.24f, 0.18f, 1f);
                    skyBottom = new Color(0.32f, 0.56f, 0.34f, 1f);
                    groundCol = new Color(0.14f, 0.30f, 0.13f, 1f);
                    wallLight = new Color(0.74f, 0.64f, 0.40f, 1f);
                    wallMid   = new Color(0.50f, 0.40f, 0.24f, 1f);
                    wallDark  = new Color(0.26f, 0.20f, 0.12f, 1f);
                    roofCol   = new Color(0.14f, 0.54f, 0.26f, 1f);
                    glowCol   = new Color(0.94f, 0.90f, 0.52f, 1f);
                    break;
                case Faction.Dungeon:
                    skyTop    = new Color(0.08f, 0.05f, 0.16f, 1f);
                    skyBottom = new Color(0.28f, 0.14f, 0.44f, 1f);
                    groundCol = new Color(0.12f, 0.10f, 0.16f, 1f);
                    wallLight = new Color(0.34f, 0.32f, 0.42f, 1f);
                    wallMid   = new Color(0.20f, 0.19f, 0.26f, 1f);
                    wallDark  = new Color(0.10f, 0.09f, 0.14f, 1f);
                    roofCol   = new Color(0.54f, 0.20f, 0.82f, 1f);
                    glowCol   = new Color(0.76f, 0.42f, 1.00f, 1f);
                    break;
                case Faction.Academy:
                    skyTop    = new Color(0.12f, 0.18f, 0.38f, 1f);
                    skyBottom = new Color(0.68f, 0.54f, 0.32f, 1f);
                    groundCol = new Color(0.54f, 0.44f, 0.28f, 1f);
                    wallLight = new Color(0.88f, 0.78f, 0.58f, 1f);
                    wallMid   = new Color(0.70f, 0.60f, 0.42f, 1f);
                    wallDark  = new Color(0.38f, 0.32f, 0.24f, 1f);
                    roofCol   = new Color(0.14f, 0.38f, 0.80f, 1f);
                    glowCol   = new Color(0.34f, 0.88f, 1.00f, 1f);
                    break;
                case Faction.Fortress:
                    skyTop    = new Color(0.14f, 0.20f, 0.32f, 1f);
                    skyBottom = new Color(0.42f, 0.46f, 0.54f, 1f);
                    groundCol = new Color(0.28f, 0.30f, 0.34f, 1f);
                    wallLight = new Color(0.58f, 0.60f, 0.64f, 1f);
                    wallMid   = new Color(0.40f, 0.42f, 0.46f, 1f);
                    wallDark  = new Color(0.20f, 0.21f, 0.24f, 1f);
                    roofCol   = new Color(0.74f, 0.48f, 0.18f, 1f);
                    glowCol   = new Color(1.00f, 0.56f, 0.14f, 1f);
                    break;
                default:
                    skyTop    = new Color(0.18f, 0.28f, 0.44f, 1f);
                    skyBottom = new Color(0.55f, 0.45f, 0.30f, 1f);
                    groundCol = new Color(0.19f, 0.30f, 0.13f, 1f);
                    wallLight = new Color(0.76f, 0.72f, 0.64f, 1f);
                    wallMid   = new Color(0.58f, 0.54f, 0.47f, 1f);
                    wallDark  = new Color(0.36f, 0.32f, 0.27f, 1f);
                    roofCol   = new Color(0.18f, 0.36f, 0.68f, 1f);
                    glowCol   = GoldHighlight;
                    break;
            }

            // Gradient sky + grounded hillside backdrop
            Color32[] bg = new Color32[s * s];
            for (int y = 0; y < s; y++)
            {
                float t = y / (float)(s - 1);
                Color rowCol = y < 28 ? Color.Lerp(groundCol * 0.8f, groundCol, y / 28f) : Color.Lerp(skyBottom, skyTop, (t - 0.22f) / 0.78f);
                Color32 c32 = rowCol;
                int row = y * s;
                for (int x = 0; x < s; x++) bg[row + x] = c32;
            }
            tex.SetPixels32(bg);

            // Sun / pale moon aura behind citadel
            DrawDisc(tex, new Vector2(64f, 84f), 26f, new Color(glowCol.r, glowCol.g, glowCol.b, 0.22f));
            DrawDisc(tex, new Vector2(64f, 84f), 14f, new Color(glowCol.r, glowCol.g, glowCol.b, 0.36f));

            // Rear central keep + spire/dome
            DrawBox(tex, new Rect(46, 26, 36, 56), wallLight);
            DrawBox(tex, new Rect(64, 26, 18, 56), wallMid);
            if (faction == Faction.Academy || faction == Faction.Sylvan)
            {
                DrawDisc(tex, new Vector2(64, 84), 22f, roofCol);
            }
            else
            {
                DrawTriangle(tex, new Vector2(64, 114), new Vector2(44, 82), new Vector2(84, 82), roofCol);
            }
            DrawCapsule(tex, new Vector2(64, 108), new Vector2(64, 121), 1.6f, glowCol);

            // Flanking left & right fortress towers
            DrawBox(tex, new Rect(20, 24, 22, 46), wallLight);
            DrawBox(tex, new Rect(31, 24, 11, 46), wallMid);
            DrawTriangle(tex, new Vector2(31, 92), new Vector2(18, 70), new Vector2(44, 70), roofCol);

            DrawBox(tex, new Rect(86, 24, 22, 46), wallLight);
            DrawBox(tex, new Rect(97, 24, 11, 46), wallMid);
            DrawTriangle(tex, new Vector2(97, 92), new Vector2(84, 70), new Vector2(110, 70), roofCol);

            // Outer curtain wall + battlements
            DrawBox(tex, new Rect(14, 20, 100, 26), wallMid);
            DrawBox(tex, new Rect(14, 20, 100, 5), wallDark);
            for (int bx = 16; bx <= 104; bx += 12)
            {
                DrawBox(tex, new Rect(bx, 46, 7, 6), wallLight);
            }

            // Arched main castle gate + glowing windows
            DrawBox(tex, new Rect(55, 20, 18, 17), wallDark);
            DrawDisc(tex, new Vector2(64, 37), 9f, wallDark);
            DrawBox(tex, new Rect(60, 56, 8, 12), glowCol);
            DrawBox(tex, new Rect(28, 50, 6, 9), glowCol);
            DrawBox(tex, new Rect(94, 50, 6, 9), glowCol);

            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildTownBackdropFallbackSprite(Faction faction)
        {
            const int w = 512;
            const int h = 256;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);

            Color skyZenith, skyMid, skyHorizon, farMount, nearHill, groundBot, sunCol, citadelCol, windowGlow;
            switch (faction)
            {
                case Faction.Necropolis:
                    skyZenith  = new Color(0.05f, 0.08f, 0.09f, 1f);
                    skyMid     = new Color(0.10f, 0.17f, 0.16f, 1f);
                    skyHorizon = new Color(0.18f, 0.30f, 0.25f, 1f);
                    farMount   = new Color(0.09f, 0.13f, 0.13f, 1f);
                    nearHill   = new Color(0.06f, 0.09f, 0.09f, 1f);
                    groundBot  = new Color(0.04f, 0.05f, 0.05f, 1f);
                    sunCol     = new Color(0.56f, 0.94f, 0.72f, 1f);
                    citadelCol = new Color(0.07f, 0.10f, 0.11f, 1f);
                    windowGlow = new Color(0.36f, 0.98f, 0.62f, 1f);
                    break;
                case Faction.Inferno:
                    skyZenith  = new Color(0.11f, 0.03f, 0.03f, 1f);
                    skyMid     = new Color(0.32f, 0.09f, 0.05f, 1f);
                    skyHorizon = new Color(0.76f, 0.28f, 0.08f, 1f);
                    farMount   = new Color(0.16f, 0.07f, 0.06f, 1f);
                    nearHill   = new Color(0.10f, 0.05f, 0.05f, 1f);
                    groundBot  = new Color(0.06f, 0.03f, 0.03f, 1f);
                    sunCol     = new Color(1.00f, 0.54f, 0.14f, 1f);
                    citadelCol = new Color(0.08f, 0.05f, 0.06f, 1f);
                    windowGlow = new Color(1.00f, 0.58f, 0.12f, 1f);
                    break;
                case Faction.Sylvan:
                    skyZenith  = new Color(0.07f, 0.17f, 0.15f, 1f);
                    skyMid     = new Color(0.14f, 0.30f, 0.22f, 1f);
                    skyHorizon = new Color(0.42f, 0.58f, 0.34f, 1f);
                    farMount   = new Color(0.09f, 0.22f, 0.13f, 1f);
                    nearHill   = new Color(0.06f, 0.15f, 0.08f, 1f);
                    groundBot  = new Color(0.04f, 0.09f, 0.05f, 1f);
                    sunCol     = new Color(0.96f, 0.92f, 0.62f, 1f);
                    citadelCol = new Color(0.08f, 0.14f, 0.09f, 1f);
                    windowGlow = new Color(0.98f, 0.94f, 0.66f, 1f);
                    break;
                case Faction.Dungeon:
                    skyZenith  = new Color(0.04f, 0.03f, 0.09f, 1f);
                    skyMid     = new Color(0.12f, 0.07f, 0.22f, 1f);
                    skyHorizon = new Color(0.32f, 0.16f, 0.48f, 1f);
                    farMount   = new Color(0.10f, 0.07f, 0.16f, 1f);
                    nearHill   = new Color(0.06f, 0.05f, 0.11f, 1f);
                    groundBot  = new Color(0.04f, 0.03f, 0.07f, 1f);
                    sunCol     = new Color(0.76f, 0.42f, 1.00f, 1f);
                    citadelCol = new Color(0.06f, 0.05f, 0.10f, 1f);
                    windowGlow = new Color(0.76f, 0.38f, 1.00f, 1f);
                    break;
                case Faction.Academy:
                    skyZenith  = new Color(0.08f, 0.13f, 0.28f, 1f);
                    skyMid     = new Color(0.24f, 0.28f, 0.46f, 1f);
                    skyHorizon = new Color(0.74f, 0.56f, 0.32f, 1f);
                    farMount   = new Color(0.34f, 0.28f, 0.20f, 1f);
                    nearHill   = new Color(0.22f, 0.18f, 0.13f, 1f);
                    groundBot  = new Color(0.12f, 0.10f, 0.08f, 1f);
                    sunCol     = new Color(0.46f, 0.90f, 1.00f, 1f);
                    citadelCol = new Color(0.18f, 0.16f, 0.15f, 1f);
                    windowGlow = new Color(0.36f, 0.92f, 1.00f, 1f);
                    break;
                case Faction.Fortress:
                    skyZenith  = new Color(0.08f, 0.12f, 0.20f, 1f);
                    skyMid     = new Color(0.18f, 0.24f, 0.34f, 1f);
                    skyHorizon = new Color(0.48f, 0.44f, 0.42f, 1f);
                    farMount   = new Color(0.19f, 0.22f, 0.28f, 1f);
                    nearHill   = new Color(0.12f, 0.13f, 0.16f, 1f);
                    groundBot  = new Color(0.07f, 0.07f, 0.09f, 1f);
                    sunCol     = new Color(1.00f, 0.58f, 0.22f, 1f);
                    citadelCol = new Color(0.10f, 0.11f, 0.14f, 1f);
                    windowGlow = new Color(1.00f, 0.52f, 0.12f, 1f);
                    break;
                default: // Haven
                    skyZenith  = new Color(0.11f, 0.19f, 0.34f, 1f);
                    skyMid     = new Color(0.28f, 0.34f, 0.46f, 1f);
                    skyHorizon = new Color(0.72f, 0.56f, 0.34f, 1f);
                    farMount   = new Color(0.17f, 0.22f, 0.24f, 1f);
                    nearHill   = new Color(0.11f, 0.17f, 0.11f, 1f);
                    groundBot  = new Color(0.06f, 0.09f, 0.06f, 1f);
                    sunCol     = new Color(1.00f, 0.84f, 0.46f, 1f);
                    citadelCol = new Color(0.12f, 0.13f, 0.14f, 1f);
                    windowGlow = new Color(1.00f, 0.84f, 0.44f, 1f);
                    break;
            }

            Color32[] px = new Color32[w * h];
            float seedOff = ((int)faction + 1) * 1.73f;
            float sunX = w * 0.50f;
            float sunY = h * 0.56f;

            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);

                    // 3-stop atmospheric sky gradient
                    Color col = ny < 0.48f
                        ? Color.Lerp(skyHorizon, skyMid, Mathf.Clamp01((ny - 0.18f) / 0.30f))
                        : Color.Lerp(skyMid, skyZenith, Mathf.Clamp01((ny - 0.48f) / 0.52f));

                    // Soft horizon celestial / volcanic glow behind citadel
                    float dx = (x - sunX) / (w * 0.36f);
                    float dy = (y - sunY) / (h * 0.42f);
                    float glow = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    col = Color.Lerp(col, sunCol, glow * glow * 0.42f);

                    // Subtle cloud / mist bands
                    float band = Mathf.Sin(nx * 14f + seedOff + ny * 9f) * Mathf.Cos(nx * 6f - seedOff);
                    if (ny > 0.36f && band > 0.35f)
                    {
                        col = Color.Lerp(col, skyHorizon, (band - 0.35f) * 0.16f);
                    }

                    // Far mountain ridge silhouette
                    float farH = 0.34f
                        + Mathf.Sin(nx * 7.2f + seedOff) * 0.08f
                        + Mathf.Sin(nx * 19.5f - seedOff * 1.7f) * 0.035f
                        + Mathf.Abs(Mathf.Sin(nx * 11.3f + seedOff * 0.5f)) * (faction == Faction.Fortress || faction == Faction.Inferno ? 0.09f : 0.03f);
                    if (ny < farH)
                    {
                        col = Color.Lerp(farMount, skyHorizon, Mathf.Clamp01((farH - ny) * 0.8f) * 0.15f);
                        if (faction == Faction.Fortress && (farH - ny) < 0.022f && farH > 0.42f)
                        {
                            col = Color.Lerp(col, new Color(0.84f, 0.88f, 0.94f, 1f), 0.65f); // Snow-dusted peaks
                        }
                    }

                    // Near rolling hills / canyon foreground
                    float nearH = 0.25f
                        + Mathf.Sin(nx * 5.0f - seedOff * 0.9f) * 0.045f
                        + Mathf.Sin(nx * 13.0f + seedOff * 2.1f) * 0.018f;
                    if (ny < nearH)
                    {
                        float gt = Mathf.Clamp01(ny / Mathf.Max(0.01f, nearH));
                        col = Color.Lerp(groundBot, nearHill, gt);
                    }

                    // Dark edge vignette so HUD header, bottom wheel & panels read with maximum contrast
                    float vx = (nx - 0.5f) * 2f;
                    float vy = (ny - 0.5f) * 2f;
                    float vig = Mathf.Clamp01(1f - (vx * vx * 0.34f + vy * vy * 0.42f));
                    col *= Mathf.Lerp(0.46f, 1.0f, vig);
                    col.a = 1f;

                    px[row + x] = col;
                }
            }
            tex.SetPixels32(px);

            // Distant centered faction citadel skyline silhouette with warm glowing windows
            DrawBox(tex, new Rect(184, 58, 144, 34), citadelCol);
            DrawBox(tex, new Rect(222, 62, 68, 66), citadelCol);
            DrawBox(tex, new Rect(168, 56, 26, 58), citadelCol);
            DrawBox(tex, new Rect(318, 56, 26, 58), citadelCol);

            if (faction == Faction.Academy)
            {
                DrawDisc(tex, new Vector2(256, 128), 32f, citadelCol);
                DrawDisc(tex, new Vector2(181, 114), 14f, citadelCol);
                DrawDisc(tex, new Vector2(331, 114), 14f, citadelCol);
                DrawRing(tex, new Vector2(256, 166), 16f, 2.2f, windowGlow);
            }
            else if (faction == Faction.Sylvan)
            {
                DrawDisc(tex, new Vector2(256, 136), 44f, citadelCol);
                DrawDisc(tex, new Vector2(214, 124), 26f, citadelCol);
                DrawDisc(tex, new Vector2(298, 124), 26f, citadelCol);
            }
            else if (faction == Faction.Inferno)
            {
                DrawTriangle(tex, new Vector2(256, 186), new Vector2(226, 124), new Vector2(286, 124), citadelCol);
                DrawCapsule(tex, new Vector2(224, 122), new Vector2(204, 168), 5f, citadelCol);
                DrawCapsule(tex, new Vector2(288, 122), new Vector2(308, 168), 5f, citadelCol);
                DrawBox(tex, new Rect(200, 42, 112, 5), windowGlow); // Glowing lava river along base
            }
            else if (faction == Faction.Dungeon)
            {
                DrawTriangle(tex, new Vector2(256, 188), new Vector2(232, 122), new Vector2(280, 122), citadelCol);
                DrawTriangle(tex, new Vector2(181, 164), new Vector2(164, 112), new Vector2(198, 112), citadelCol);
                DrawTriangle(tex, new Vector2(331, 164), new Vector2(314, 112), new Vector2(348, 112), citadelCol);
                DrawTriangle(tex, new Vector2(126, 112), new Vector2(114, 58), new Vector2(138, 58), windowGlow * 0.72f);
                DrawTriangle(tex, new Vector2(386, 112), new Vector2(374, 58), new Vector2(398, 58), windowGlow * 0.72f);
            }
            else
            {
                DrawTriangle(tex, new Vector2(256, 184), new Vector2(224, 126), new Vector2(288, 126), citadelCol);
                DrawTriangle(tex, new Vector2(181, 152), new Vector2(166, 114), new Vector2(196, 114), citadelCol);
                DrawTriangle(tex, new Vector2(331, 152), new Vector2(316, 114), new Vector2(346, 114), citadelCol);
            }

            // Warm citadel window lights
            DrawBox(tex, new Rect(252, 92, 8, 16), windowGlow);
            DrawBox(tex, new Rect(234, 86, 6, 12), windowGlow);
            DrawBox(tex, new Rect(272, 86, 6, 12), windowGlow);
            DrawBox(tex, new Rect(178, 80, 5, 10), windowGlow);
            DrawBox(tex, new Rect(329, 80, 5, 10), windowGlow);

            return CreateClampedSprite(tex, Vector4.zero);
        }

        private static Sprite BuildIconDropdownChevron()
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            ClearTex(tex);

            // Crisp downward chevron V-arrow (white for flexible Image.color tinting)
            DrawCapsule(tex, new Vector2(14f, 42f), new Vector2(32f, 20f), 4.6f, Color.white);
            DrawCapsule(tex, new Vector2(50f, 42f), new Vector2(32f, 20f), 4.6f, Color.white);

            return CreateClampedSprite(tex, Vector4.zero);
        }
    }
}
