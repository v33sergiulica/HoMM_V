using UnityEngine;
using HommClone.World;

namespace HommClone.World
{
    /// <summary>
    /// Component attached to any World Map object (mines, shrines, chests, resources, structures)
    /// to provide custom Inspector-editable right-click descriptions.
    /// </summary>
    [DisallowMultipleComponent]
    public class WorldObjectInfo : MonoBehaviour
    {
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

        /// <summary>
        /// Retrieves the custom info, or generates a rich fallback info description for any world object.
        /// </summary>
        public static void GetObjectInfo(GameObject obj, out string outTitle, out string outDesc, out Sprite outIcon, out Color outHeaderColor)
        {
            outTitle = "World Structure";
            outDesc = "An interactive structure on the world map.";
            outIcon = null;
            outHeaderColor = new Color(1f, 0.85f, 0.3f);

            if (obj == null) return;

            // 1. Explicit WorldObjectInfo override attached in Inspector
            WorldObjectInfo customInfo = obj.GetComponentInParent<WorldObjectInfo>() ?? obj.GetComponent<WorldObjectInfo>();
            if (customInfo != null && !string.IsNullOrEmpty(customInfo.Title))
            {
                outTitle = customInfo.Title;
                outDesc = customInfo.Description;
                outIcon = customInfo.Icon;
                outHeaderColor = customInfo.HeaderColor;
                return;
            }

            // 2. Automatic Fallback info based on component type
            WorldMine mine = obj.GetComponentInParent<WorldMine>() ?? obj.GetComponent<WorldMine>();
            if (mine != null)
            {
                outTitle = $"{mine.MineType} Mine";
                string ownerStr = (mine.OwnerPlayerIndex == 1) ? "<color=#55CCFF>Player 1</color>" :
                                  (mine.OwnerPlayerIndex == 2) ? "<color=#FF5555>Player 2</color>" : "<color=#AAAAAA>Unclaimed</color>";
                outDesc = $"Generates <b>+{mine.DailyIncome} {mine.MineType}</b> per day for the controlling player.\n\nOwner: {ownerStr}";
                outHeaderColor = (mine.OwnerPlayerIndex == 1) ? new Color(0.3f, 0.7f, 1f) :
                                 (mine.OwnerPlayerIndex == 2) ? new Color(1f, 0.35f, 0.35f) : new Color(1f, 0.85f, 0.3f);
                return;
            }

            WorldResourcePickable pickable = obj.GetComponentInParent<WorldResourcePickable>() ?? obj.GetComponent<WorldResourcePickable>();
            if (pickable != null)
            {
                outTitle = $"{pickable.ResourceType} Pile";
                outDesc = $"A heap of <b>+{pickable.Amount:N0} {pickable.ResourceType}</b>.\n\nStepping on this tile collects the resources for your kingdom.";
                outHeaderColor = (pickable.ResourceType == ResourceType.Gold) ? new Color(1f, 0.85f, 0.3f) :
                                 (pickable.ResourceType == ResourceType.Wood) ? new Color(0.85f, 0.65f, 0.4f) :
                                 (pickable.ResourceType == ResourceType.Ore) ? new Color(0.7f, 0.75f, 0.85f) : new Color(0.4f, 0.9f, 0.95f);
                return;
            }

            WorldTreasureChest chest = obj.GetComponentInParent<WorldTreasureChest>() ?? obj.GetComponent<WorldTreasureChest>();
            if (chest != null)
            {
                outTitle = "Treasure Chest";
                outDesc = "An ancient chest containing valuable Gold or Experience Points for the hero who claims it.";
                outHeaderColor = new Color(1f, 0.85f, 0.3f);
                return;
            }

            WorldArtifactPickable artifact = obj.GetComponentInParent<WorldArtifactPickable>() ?? obj.GetComponent<WorldArtifactPickable>();
            if (artifact != null)
            {
                var data = artifact.ArtifactData;
                if (data != null)
                {
                    outTitle = $"{data.name} ({data.rarity})";
                    outDesc = $"{data.description}\n\nSlot: <b>{data.slotType}</b>\nStep onto this pedestal to claim the artifact.";
                    outHeaderColor = WorldArtifactPickable.GetRarityColor(data.rarity);
                }
                else
                {
                    outTitle = "Ancient Artifact";
                    outDesc = "A mysterious relic waiting to be claimed by a passing hero.";
                    outHeaderColor = new Color(0.75f, 0.55f, 1f);
                }
                return;
            }

            WorldAdventureLandmark landmark = obj.GetComponentInParent<WorldAdventureLandmark>();
            if (landmark == null) landmark = obj.GetComponent<WorldAdventureLandmark>();
            if (landmark != null)
            {
                var gdm = GameDataManager.Instance;
                int activePlayer = gdm != null ? gdm.activePlayerIndex : 1;
                bool visited = landmark.IsVisitedByPlayer(activePlayer, gdm);

                outTitle = WorldAdventureLandmark.GetDisplayName(landmark.LandmarkType);
                outHeaderColor = WorldAdventureLandmark.GetAccentColor(landmark.LandmarkType);

                string bonusDesc = landmark.LandmarkType == WorldLandmarkType.Campfire
                    ? $"Contains +{landmark.CampfireGoldAmount:N0} Gold and +{landmark.CampfireResourceAmount} {landmark.CampfireResourceType} (one-time pickup)."
                    : WorldAdventureLandmark.GetBonusDescription(landmark.LandmarkType);

                string statusLine;
                if (landmark.LandmarkType == WorldLandmarkType.Campfire)
                {
                    statusLine = "Status: <color=#88FF88>Unclaimed</color>";
                }
                else if (landmark.LandmarkType == WorldLandmarkType.Stables)
                {
                    statusLine = visited
                        ? "Status: <color=#BBBBBB>Visited (this week)</color>"
                        : "Status: <color=#88FF88>Not Visited</color>";
                }
                else
                {
                    statusLine = visited
                        ? "Status: <color=#BBBBBB>Visited</color>"
                        : "Status: <color=#88FF88>Not Visited</color>";
                }

                outDesc = $"{bonusDesc}\n\n{statusLine}";
                return;
            }

            WorldSpellShrine shrine = obj.GetComponentInParent<WorldSpellShrine>() ?? obj.GetComponent<WorldSpellShrine>();
            if (shrine != null)
            {
                if (shrine.SpellToTeach != null)
                {
                    outTitle = $"Magic Shrine ({shrine.SpellToTeach.SpellName})";
                    outDesc = $"Teaches the visiting hero the spell <b>{shrine.SpellToTeach.SpellName}</b> [{shrine.SpellToTeach.School} Magic].\n\nMana Cost: {shrine.SpellToTeach.ManaCost} MP";
                    outIcon = shrine.SpellToTeach.Icon;
                    outHeaderColor = (shrine.SpellToTeach.School == Spells.MagicSchool.Light) ? new Color(1f, 0.85f, 0.3f) :
                                     (shrine.SpellToTeach.School == Spells.MagicSchool.Dark) ? new Color(0.75f, 0.45f, 1f) : new Color(1f, 0.35f, 0.35f);
                }
                else
                {
                    outTitle = "Magic Shrine";
                    outDesc = "A magical monument that imparts spell knowledge to heroes who step upon its altar.";
                    outHeaderColor = new Color(0.6f, 0.85f, 1f);
                }
                return;
            }

            WorldAdventureDwelling dw = obj.GetComponentInParent<WorldAdventureDwelling>() ?? obj.GetComponent<WorldAdventureDwelling>();
            if (dw != null)
            {
                string cName = dw.CreatureData != null ? dw.CreatureData.CreatureName : "Troops";
                outTitle = $"{dw.DwellingName}";
                outDesc = $"A recruitment dwelling on the adventure map.\n\nAvailable: <b>{dw.AvailableCount} {cName}</b>\nCost: <b>{dw.CostPerUnit} Gold</b> each\nWeekly Growth: <b>+{dw.WeeklyGrowth}</b>";
                outIcon = dw.CreatureData != null ? UI.MedievalUITheme.LoadRealCreaturePortrait(dw.CreatureData) : null;
                outHeaderColor = new Color(0.3f, 0.9f, 0.5f);
                return;
            }

            WorldMonsterStack monster = obj.GetComponentInParent<WorldMonsterStack>() ?? obj.GetComponent<WorldMonsterStack>();
            if (monster != null)
            {
                if (monster.CreatureData != null)
                {
                    outTitle = $"{monster.Count}x {monster.CreatureData.CreatureName}";
                    outDesc = $"Tier {monster.CreatureData.Tier} Creature Stack.\n\nAtk: <b>{monster.CreatureData.Attack}</b> | Def: <b>{monster.CreatureData.Defense}</b> | HP: <b>{monster.CreatureData.MaxHealth}</b>\nDmg: <b>{monster.CreatureData.MinDamage}-{monster.CreatureData.MaxDamage}</b> | Init: <b>{monster.CreatureData.Initiative}</b>";
                    outIcon = UI.MedievalUITheme.LoadRealCreaturePortrait(monster.CreatureData);
                }
                else
                {
                    outTitle = $"{monster.Count}x Monsters";
                    outDesc = "A hostile wandering army guarding this territory.";
                }
                outHeaderColor = new Color(1f, 0.4f, 0.4f);
                return;
            }

            WorldHero hero = obj.GetComponentInParent<WorldHero>() ?? obj.GetComponent<WorldHero>();
            if (hero != null)
            {
                if (hero.Data != null)
                {
                    outTitle = $"{hero.Data.heroName} (Level {hero.Data.level})";
                    outDesc = $"Player {hero.PlayerIndex} Hero.\n\nAtk: <b>{hero.Data.attack}</b> | Def: <b>{hero.Data.defense}</b>\nSpell Power: <b>{hero.Data.spellPower}</b> | Knowledge: <b>{hero.Data.knowledge}</b>\nArmy Stacks: <b>{hero.Data.army.Count}</b>";
                    outIcon = UI.MedievalUITheme.GetHeroPortraitOrDefault(hero.Data);
                }
                else
                {
                    outTitle = hero.HeroName;
                    outDesc = $"Player {hero.PlayerIndex} Hero exploring the realm.";
                }
                outHeaderColor = (hero.PlayerIndex == 1) ? new Color(0.3f, 0.7f, 1f) : new Color(1f, 0.35f, 0.35f);
                return;
            }

            Towns.WorldTown town = obj.GetComponentInParent<Towns.WorldTown>() ?? obj.GetComponent<Towns.WorldTown>();
            if (town != null)
            {
                int lvl = town.Data != null ? town.Data.GetTownLevel() : 1;
                int income = town.Data != null ? town.Data.GetDailyIncome() : 500;
                string ownerStr = (town.OwnerPlayerIndex == 1) ? "<color=#55CCFF>Player 1</color>" :
                                  (town.OwnerPlayerIndex == 2) ? "<color=#FF5555>Player 2</color>" : "<color=#AAAAAA>Neutral</color>";
                outTitle = $"{town.TownName} (Level {lvl})";
                outDesc = $"Faction: <b>{town.Faction}</b>\nOwner: {ownerStr}\nDaily Income: <b>+{income} Gold</b>\n\n<i>Click to enter the town, manage buildings, and recruit armies!</i>";
                outHeaderColor = (town.OwnerPlayerIndex == 1) ? new Color(0.3f, 0.7f, 1f) :
                                 (town.OwnerPlayerIndex == 2) ? new Color(1f, 0.35f, 0.35f) : new Color(1f, 0.85f, 0.3f);
                return;
            }

            WorldTile tile = obj.GetComponentInParent<WorldTile>() ?? obj.GetComponent<WorldTile>();
            if (tile != null)
            {
                outTitle = $"{tile.TileType} Terrain";
                outDesc = $"Terrain Type: <b>{tile.TileType}</b>\nMovement Cost: <b>{tile.MovementCost:F2} MP</b>";
                outHeaderColor = new Color(0.85f, 0.85f, 0.85f);
                return;
            }
        }
    }
}
