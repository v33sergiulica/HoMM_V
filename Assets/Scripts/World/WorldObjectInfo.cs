using UnityEngine;
using HommClone.UI;

namespace HommClone.World
{
    /// <summary>
    /// Component attached to any World Map object (mines, shrines, chests, resources, structures)
    /// to provide custom Inspector-editable right-click descriptions and structured inspection card metadata.
    /// </summary>
    [DisallowMultipleComponent]
    public class WorldObjectInfo : MonoBehaviour
    {
        public struct ObjectInfoCardData
        {
            public string Title;
            public string Category;
            public string Description;
            public string BadgeText;
            public Color BadgeColor;
            public Sprite Icon;
            public Color AccentColor;
        }

        [Header("Right-Click Info Tooltip (Inspector Editable)")]
        [SerializeField] private string title;
        [TextArea(3, 6)]
        [SerializeField] private string description;
        [SerializeField] private Sprite icon;
        [SerializeField] private Color headerColor = new Color(1f, 0.85f, 0.3f);

        public string Title { get => title; set => title = value; }
        public string Description { get => description; set => description = value; }
        public Sprite Icon { get => icon; set => icon = value; }
        public Color HeaderColor { get => headerColor; set => headerColor = value; }

        private static readonly Color BadgeEmerald = new Color(0.24f, 0.78f, 0.44f, 1f);
        private static readonly Color BadgeAmberMuted = new Color(0.76f, 0.58f, 0.28f, 1f);
        private static readonly Color BadgeP1Blue = new Color(0.28f, 0.64f, 0.96f, 1f);
        private static readonly Color BadgeP2Crimson = new Color(0.90f, 0.30f, 0.28f, 1f);
        private static readonly Color BadgeSilverNeutral = new Color(0.66f, 0.69f, 0.74f, 1f);

        private static T FindOnSelfOrParent<T>(GameObject obj) where T : Component
        {
            if (obj == null) return null;
            T comp = obj.GetComponentInParent<T>();
            if (comp == null) obj.TryGetComponent(out comp);
            return comp;
        }

        private static Sprite ResolveResourceIcon(ResourceType type)
        {
            switch (type)
            {
                case ResourceType.Gold: return MedievalUITheme.IconGold;
                case ResourceType.Wood: return MedievalUITheme.IconWood;
                case ResourceType.Ore: return MedievalUITheme.IconOre;
                case ResourceType.Gems: return MedievalUITheme.IconGems;
                default: return MedievalUITheme.IconGold;
            }
        }

        private static Sprite ResolveLandmarkIcon(WorldLandmarkType type)
        {
            switch (type)
            {
                case WorldLandmarkType.Campfire: return MedievalUITheme.IconTreasureChest;
                case WorldLandmarkType.MercenaryCamp: return MedievalUITheme.IconStatAttack;
                case WorldLandmarkType.MarlettoTower: return MedievalUITheme.IconStatDefense;
                case WorldLandmarkType.StarAxis: return MedievalUITheme.IconStatSpellPower;
                case WorldLandmarkType.GardenOfRevelation: return MedievalUITheme.IconStatKnowledge;
                case WorldLandmarkType.LearningStone: return MedievalUITheme.IconExpStar;
                case WorldLandmarkType.Stables: return MedievalUITheme.IconMovement;
                default: return MedievalUITheme.IconExpStar;
            }
        }

        /// <summary>
        /// Retrieves structured HoMM V inspection card metadata (Title, Category, Description, Status/Owner Badge, Icon, Accent).
        /// </summary>
        public static ObjectInfoCardData GetObjectCardData(GameObject obj)
        {
            ObjectInfoCardData card = new ObjectInfoCardData
            {
                Title = "World Structure",
                Category = "ADVENTURE MAP",
                Description = "An interactive structure on the adventure map.",
                BadgeText = "",
                BadgeColor = BadgeSilverNeutral,
                Icon = null,
                AccentColor = MedievalUITheme.GoldHighlight
            };

            if (obj == null) return card;

            // 1. Explicit WorldObjectInfo override attached in Inspector
            WorldObjectInfo customInfo = FindOnSelfOrParent<WorldObjectInfo>(obj);
            if (customInfo != null && !string.IsNullOrEmpty(customInfo.Title))
            {
                card.Title = customInfo.Title;
                card.Category = "LANDMARK";
                card.Description = customInfo.Description;
                card.Icon = customInfo.Icon;
                card.AccentColor = customInfo.HeaderColor;
                return card;
            }

            // 2. Resource Mines
            WorldMine mine = FindOnSelfOrParent<WorldMine>(obj);
            if (mine != null)
            {
                card.Title = mine.MineType == ResourceType.Wood ? "Sawmill" : $"{mine.MineType} Mine";
                card.Category = "RESOURCE MINE";
                card.Description = $"Produces <b>+{mine.DailyIncome:N0} {mine.MineType}</b> each day for the controlling kingdom.";
                card.Icon = ResolveResourceIcon(mine.MineType);

                if (mine.OwnerPlayerIndex == 1)
                {
                    card.BadgeText = "OWNED BY PLAYER 1";
                    card.BadgeColor = BadgeP1Blue;
                    card.AccentColor = BadgeP1Blue;
                }
                else if (mine.OwnerPlayerIndex == 2)
                {
                    card.BadgeText = "OWNED BY PLAYER 2";
                    card.BadgeColor = BadgeP2Crimson;
                    card.AccentColor = BadgeP2Crimson;
                }
                else
                {
                    card.BadgeText = "UNCLAIMED";
                    card.BadgeColor = BadgeSilverNeutral;
                    card.AccentColor = MedievalUITheme.GoldHighlight;
                }
                return card;
            }

            // 3. Loose Resource Pickables
            WorldResourcePickable pickable = FindOnSelfOrParent<WorldResourcePickable>(obj);
            if (pickable != null)
            {
                Color resColor = (pickable.ResourceType == ResourceType.Gold) ? MedievalUITheme.GoldHighlight :
                                 (pickable.ResourceType == ResourceType.Wood) ? new Color(0.84f, 0.62f, 0.36f, 1f) :
                                 (pickable.ResourceType == ResourceType.Ore) ? new Color(0.72f, 0.77f, 0.85f, 1f) :
                                 new Color(0.38f, 0.88f, 0.94f, 1f);
                card.Title = $"{pickable.ResourceType} Cache";
                card.Category = "LOOSE RESOURCES";
                card.Description = $"Contains <b>+{pickable.Amount:N0} {pickable.ResourceType}</b> ready to be gathered by a passing hero.";
                card.BadgeText = "UNCLAIMED PICKUP";
                card.BadgeColor = BadgeEmerald;
                card.Icon = ResolveResourceIcon(pickable.ResourceType);
                card.AccentColor = resColor;
                return card;
            }

            // 4. Treasure Chests
            WorldTreasureChest chest = FindOnSelfOrParent<WorldTreasureChest>(obj);
            if (chest != null)
            {
                card.Title = "Treasure Chest";
                card.Category = "ADVENTURE TREASURE";
                card.Description = "An ancient chest offering a choice between <b>Gold</b> for the treasury or <b>Experience</b> for the hero.";
                card.BadgeText = "UNCLAIMED";
                card.BadgeColor = BadgeEmerald;
                card.Icon = MedievalUITheme.IconTreasureChest;
                card.AccentColor = MedievalUITheme.GoldHighlight;
                return card;
            }

            // 5. Artifact Pedestals
            WorldArtifactPickable artifact = FindOnSelfOrParent<WorldArtifactPickable>(obj);
            if (artifact != null)
            {
                var data = artifact.ArtifactData;
                if (data != null)
                {
                    Color rarityCol = WorldArtifactPickable.GetRarityColor(data.rarity);
                    card.Title = data.name;
                    card.Category = $"ARTIFACT - {data.slotType.ToString().ToUpperInvariant()}";
                    card.Description = data.description;
                    card.BadgeText = $"{data.rarity.ToString().ToUpperInvariant()} ARTIFACT";
                    card.BadgeColor = rarityCol;
                    card.Icon = MedievalUITheme.GetArtifactSlotIcon(data.slotType);
                    card.AccentColor = rarityCol;
                }
                else
                {
                    card.Title = "Ancient Artifact";
                    card.Category = "ADVENTURE RELIC";
                    card.Description = "A mysterious relic waiting to be claimed by a passing hero.";
                    card.BadgeText = "UNCLAIMED RELIC";
                    card.BadgeColor = new Color(0.76f, 0.48f, 1.00f, 1f);
                    card.Icon = MedievalUITheme.IconArtifacts;
                    card.AccentColor = new Color(0.76f, 0.48f, 1.00f, 1f);
                }
                return card;
            }

            // 6. Adventure Landmarks (Campfire, Stat Boosters, Learning Stone, Stables)
            WorldAdventureLandmark landmark = FindOnSelfOrParent<WorldAdventureLandmark>(obj);
            if (landmark != null)
            {
                var gdm = GameDataManager.Instance;
                int activePlayer = gdm != null ? gdm.activePlayerIndex : 1;
                bool visited = landmark.IsVisitedByPlayer(activePlayer, gdm);

                card.Title = WorldAdventureLandmark.GetDisplayName(landmark.LandmarkType);
                card.Category = landmark.LandmarkType == WorldLandmarkType.Campfire ? "ADVENTURE CACHE" : "ADVENTURE LANDMARK";
                card.AccentColor = WorldAdventureLandmark.GetAccentColor(landmark.LandmarkType);
                card.Icon = ResolveLandmarkIcon(landmark.LandmarkType);
                card.Description = landmark.LandmarkType == WorldLandmarkType.Campfire
                    ? $"Contains <b>+{landmark.CampfireGoldAmount:N0} Gold</b> and <b>+{landmark.CampfireResourceAmount} {landmark.CampfireResourceType}</b> (one-time pickup)."
                    : WorldAdventureLandmark.GetBonusDescription(landmark.LandmarkType);

                if (landmark.LandmarkType == WorldLandmarkType.Campfire)
                {
                    card.BadgeText = "UNCLAIMED";
                    card.BadgeColor = BadgeEmerald;
                }
                else if (landmark.LandmarkType == WorldLandmarkType.Stables)
                {
                    card.BadgeText = visited ? "VISITED THIS WEEK" : "NOT VISITED";
                    card.BadgeColor = visited ? BadgeAmberMuted : BadgeEmerald;
                }
                else
                {
                    card.BadgeText = visited ? "VISITED" : "NOT VISITED";
                    card.BadgeColor = visited ? BadgeAmberMuted : BadgeEmerald;
                }
                return card;
            }

            // 7. Magic Spell Shrines
            WorldSpellShrine shrine = FindOnSelfOrParent<WorldSpellShrine>(obj);
            if (shrine != null)
            {
                var gdm = GameDataManager.Instance;
                HeroData activeHero = gdm != null ? gdm.GetActiveHero() : null;
                bool alreadyKnown = shrine.SpellToTeach != null && activeHero != null &&
                                    activeHero.KnowsSpell(shrine.SpellToTeach);

                card.Category = "ARCANE SHRINE";
                if (shrine.SpellToTeach != null)
                {
                    card.Title = $"Shrine of {shrine.SpellToTeach.SpellName}";
                    card.Description = $"Teaches <b>{shrine.SpellToTeach.SpellName}</b> ({shrine.SpellToTeach.School} Magic, <b>{shrine.SpellToTeach.ManaCost} MP</b>) to any visiting hero.";
                    Sprite spellSprite = Spells.SpellCatalog.ResolveSpellIcon(shrine.SpellToTeach);
                    card.Icon = spellSprite != null ? spellSprite : MedievalUITheme.IconStatSpellPower;
                    card.AccentColor = (shrine.SpellToTeach.School == Spells.MagicSchool.Light) ? MedievalUITheme.GoldHighlight :
                                       (shrine.SpellToTeach.School == Spells.MagicSchool.Dark) ? new Color(0.75f, 0.45f, 1f, 1f) :
                                       new Color(0.95f, 0.38f, 0.32f, 1f);
                    card.BadgeText = alreadyKnown ? "VISITED" : "NOT VISITED";
                    card.BadgeColor = alreadyKnown ? BadgeAmberMuted : BadgeEmerald;
                }
                else
                {
                    card.Title = "Magic Shrine";
                    card.Description = "An ancient altar that imparts arcane spell knowledge to visiting heroes.";
                    card.Icon = MedievalUITheme.IconStatSpellPower;
                    card.AccentColor = new Color(0.55f, 0.82f, 1f, 1f);
                }
                return card;
            }

            // 8. Adventure Dwellings
            WorldAdventureDwelling dw = FindOnSelfOrParent<WorldAdventureDwelling>(obj);
            if (dw != null)
            {
                string cName = dw.CreatureData != null ? dw.CreatureData.CreatureName : "Troops";
                card.Title = dw.DwellingName;
                card.Category = "CREATURE DWELLING";
                card.Description = $"Recruit <b>{cName}</b> for <b>{dw.CostPerUnit:N0} Gold</b> each.\nWeekly Growth: <b>+{dw.WeeklyGrowth}</b>";
                card.Icon = dw.CreatureData != null ? MedievalUITheme.LoadRealCreaturePortrait(dw.CreatureData) : null;
                card.AccentColor = BadgeEmerald;
                card.BadgeText = dw.AvailableCount > 0 ? $"{dw.AvailableCount} AVAILABLE" : "EMPTY THIS WEEK";
                card.BadgeColor = dw.AvailableCount > 0 ? BadgeEmerald : BadgeAmberMuted;
                return card;
            }

            // 9. Monster Stacks (fallback if queried through WorldObjectInfo directly; right-click uses MonsterInspectionUI)
            WorldMonsterStack monster = FindOnSelfOrParent<WorldMonsterStack>(obj);
            if (monster != null)
            {
                string cName = monster.CreatureData != null ? monster.CreatureData.CreatureName : "Hostile Stack";
                card.Title = cName;
                card.Category = "NEUTRAL GUARD";
                card.Description = MonsterInspectionUI.GetVagueDescriptor(monster.Count);
                card.Icon = monster.CreatureData != null ? MedievalUITheme.LoadRealCreaturePortrait(monster.CreatureData) : null;
                card.AccentColor = BadgeP2Crimson;
                return card;
            }

            // 10. Heroes
            WorldHero hero = FindOnSelfOrParent<WorldHero>(obj);
            if (hero != null)
            {
                bool isP1 = hero.PlayerIndex == 1;
                card.Category = isP1 ? "PLAYER 1 HERO" : "PLAYER 2 HERO";
                card.AccentColor = isP1 ? BadgeP1Blue : BadgeP2Crimson;
                card.BadgeColor = card.AccentColor;
                if (hero.Data != null)
                {
                    card.Title = hero.Data.heroName;
                    card.Description = $"Attack: <b>{hero.Data.attack}</b>  |  Defense: <b>{hero.Data.defense}</b>\nSpell Power: <b>{hero.Data.spellPower}</b>  |  Knowledge: <b>{hero.Data.knowledge}</b>\nArmy Stacks: <b>{hero.Data.army.Count}</b>";
                    card.BadgeText = $"LEVEL {hero.Data.level}";
                    card.Icon = MedievalUITheme.GetHeroPortraitOrDefault(hero.Data);
                }
                else
                {
                    card.Title = hero.HeroName;
                    card.Description = $"Player {hero.PlayerIndex} Hero exploring the realm.";
                    card.BadgeText = isP1 ? "PLAYER 1" : "PLAYER 2";
                }
                return card;
            }

            // 11. Towns
            Towns.WorldTown town = FindOnSelfOrParent<Towns.WorldTown>(obj);
            if (town != null)
            {
                int lvl = town.Data != null ? town.Data.GetTownLevel() : 1;
                int income = town.Data != null ? town.Data.GetDailyIncome() : 500;
                card.Title = town.TownName;
                card.Category = $"{town.Faction.ToString().ToUpperInvariant()} CITADEL - LVL {lvl}";
                card.Description = $"Daily Income: <b>+{income:N0} Gold</b>\nFortified bastion for recruitment and construction.";
                card.Icon = MedievalUITheme.GetFactionIcon(town.Faction);

                if (town.OwnerPlayerIndex == 1)
                {
                    card.BadgeText = "OWNED BY PLAYER 1";
                    card.BadgeColor = BadgeP1Blue;
                    card.AccentColor = BadgeP1Blue;
                }
                else if (town.OwnerPlayerIndex == 2)
                {
                    card.BadgeText = "OWNED BY PLAYER 2";
                    card.BadgeColor = BadgeP2Crimson;
                    card.AccentColor = BadgeP2Crimson;
                }
                else
                {
                    card.BadgeText = "UNCLAIMED TOWN";
                    card.BadgeColor = BadgeSilverNeutral;
                    card.AccentColor = MedievalUITheme.GoldHighlight;
                }
                return card;
            }

            // 12. Terrain Tiles
            WorldTile tile = FindOnSelfOrParent<WorldTile>(obj);
            if (tile != null)
            {
                card.Title = $"{tile.TileType} Terrain";
                card.Category = "TERRAIN";
                card.Description = $"Movement Cost: <b>{tile.MovementCost:F2} MP</b>";
                card.AccentColor = BadgeSilverNeutral;
                return card;
            }

            return card;
        }

        /// <summary>
        /// Legacy signature preserved for backward compatibility.
        /// </summary>
        public static void GetObjectInfo(GameObject obj, out string outTitle, out string outDesc, out Sprite outIcon, out Color outHeaderColor)
        {
            ObjectInfoCardData card = GetObjectCardData(obj);
            outTitle = card.Title;
            outDesc = string.IsNullOrEmpty(card.BadgeText) ? card.Description : $"{card.Description}\n\n{card.BadgeText}";
            outIcon = card.Icon;
            outHeaderColor = card.AccentColor;
        }
    }
}
