using System.Collections.Generic;
using UnityEngine;
using HommClone.Creatures;
using TMPro;

namespace HommClone.World
{
    /// <summary>
    /// Represents an adventure map recruitment structure (e.g. Peasant Hut, Archer Tower, Skeleton Crypt).
    /// Heroes can visit this dwelling on the World Map to recruit neutral or faction reinforcements.
    /// </summary>
    public class WorldAdventureDwelling : MonoBehaviour
    {
        [Header("Dwelling Configuration")]
        [SerializeField] private string dwellingName = "Adventure Dwelling";
        [SerializeField] private CreatureData creatureData;
        [SerializeField] private int availableCount = 15;
        [SerializeField] private int weeklyGrowth = 15;
        [SerializeField] private int goldCostPerUnit = 22;
        [SerializeField] private Vector2Int gridPosition;

        [Header("Visuals")]
        [SerializeField] private float heightOffset = 0.3f;

        private TextMeshPro _bannerText;

        public string DwellingName => dwellingName;
        public CreatureData CreatureData => creatureData;
        public int AvailableCount => availableCount;
        public int WeeklyGrowth => weeklyGrowth;
        public int CostPerUnit => goldCostPerUnit;
        public Vector2Int GridPosition => gridPosition;

        private void OnEnable()
        {
            WorldEntityRegistry.Instance?.RegisterDwelling(this);
        }

        private void OnDisable()
        {
            WorldEntityRegistry.Instance?.UnregisterDwelling(this);
        }

        private void OnDestroy()
        {
            WorldEntityRegistry.Instance?.UnregisterDwelling(this);
        }

        private void Start()
        {
            WorldEntityRegistry.GetOrCreateInstance()?.RegisterDwelling(this);
            var grid = FindFirstObjectByType<WorldGridManager>();
            if (grid != null)
            {
                Vector3 wPos = grid.GetTileWorldPosition(gridPosition);
                wPos.y += heightOffset;
                transform.position = wPos;
            }
            CreateDwellingVisuals();
        }

        public void Initialize(CreatureData creature, int initialCount, int growth, int cost, Vector2Int pos, string name = null)
        {
            this.creatureData = creature;
            this.availableCount = initialCount;
            this.weeklyGrowth = growth;
            this.goldCostPerUnit = cost;
            this.gridPosition = pos;
            this.dwellingName = name ?? (creature != null ? $"{creature.CreatureName} Outpost" : "Adventure Dwelling");

            var grid = FindFirstObjectByType<WorldGridManager>();
            if (grid != null)
            {
                Vector3 wPos = grid.GetTileWorldPosition(gridPosition);
                wPos.y += heightOffset;
                transform.position = wPos;
            }

            CreateDwellingVisuals();
        }

        public void SetAvailableCount(int count)
        {
            availableCount = Mathf.Max(0, count);
            UpdateBannerText();
        }

        public void ProcessWeeklyGrowth()
        {
            availableCount += weeklyGrowth;
            GameDataManager.GetOrCreateInstance()?.SaveDwellingCount(gridPosition, availableCount);
            UpdateBannerText();
        }

        public bool Recruit(HeroData hero, int count, out string message)
        {
            if (hero == null)
            {
                message = "No hero present to receive troops!";
                return false;
            }

            if (count <= 0)
            {
                message = "Invalid recruitment count!";
                return false;
            }

            if (count > availableCount)
            {
                message = $"Only {availableCount} units available!";
                return false;
            }

            var gdm = GameDataManager.GetOrCreateInstance();
            int ownerIndex = (hero == gdm?.player2Hero) ? 2 : 1;
            var playerRes = gdm?.GetResourcesForPlayer(ownerIndex);

            int totalCost = count * goldCostPerUnit;
            if (playerRes == null || playerRes.gold < totalCost)
            {
                message = $"Not enough Gold! Requires {totalCost:N0} Gold.";
                return false;
            }

            // Deduct Gold and available count
            playerRes.gold -= totalCost;
            availableCount = Mathf.Max(0, availableCount - count);
            gdm?.SaveDwellingCount(gridPosition, availableCount);
            UpdateBannerText();

            // Add troops to hero army
            AddUnitsToHero(hero, creatureData, count);

            if (HommClone.Audio.AudioManager.Instance != null)
            {
                HommClone.Audio.AudioManager.Instance.PlayNotificationSound();
            }

            message = $"Recruited {count}x {creatureData?.CreatureName ?? "troops"} for {totalCost} Gold!";
            Debug.Log($"[WorldAdventureDwelling] Hero '{hero.heroName}' recruited {count}x {creatureData?.CreatureName} from '{dwellingName}'.");
            return true;
        }

        private void AddUnitsToHero(HeroData hero, CreatureData creature, int count)
        {
            if (hero == null || hero.army == null || creature == null || count <= 0) return;

            foreach (var slot in hero.army)
            {
                if (slot != null && slot.creatureData != null && slot.creatureData.CreatureName == creature.CreatureName)
                {
                    slot.count += count;
                    return;
                }
            }

            for (int i = 0; i < hero.army.Count; i++)
            {
                if (hero.army[i] == null || hero.army[i].creatureData == null || hero.army[i].count <= 0)
                {
                    hero.army[i] = new ArmySlot(creature, count);
                    return;
                }
            }

            if (hero.army.Count < 7)
            {
                hero.army.Add(new ArmySlot(creature, count));
            }
        }

        private void CreateDwellingVisuals()
        {
            // Ensure clean root BoxCollider for direct clicking/raycasting
            if (GetComponent<Collider>() == null)
            {
                var boxCol = gameObject.AddComponent<BoxCollider>();
                boxCol.center = new Vector3(0f, 0.55f - heightOffset, 0f);
                boxCol.size = new Vector3(1.1f, 1.1f, 1.1f);
            }

            // Remove old visual children
            var oldChildren = new List<GameObject>();
            foreach (Transform child in transform)
            {
                if (child != null) oldChildren.Add(child.gameObject);
            }
            for (int i = 0; i < oldChildren.Count; i++)
            {
                oldChildren[i].SetActive(false);
                if (Application.isPlaying) Destroy(oldChildren[i]);
                else DestroyImmediate(oldChildren[i]);
            }

            Faction faction = creatureData != null ? creatureData.FactionType : Faction.Haven;
            float groundLocalY = WorldPropVisuals.WalkableGroundY - heightOffset;
            WorldPropVisuals.BuildDwellingVisual(transform, faction, groundLocalY);

            // Floating 3D Text Banner
            GameObject bannerObj = new GameObject("DwellingBanner");
            bannerObj.transform.SetParent(transform, false);
            bannerObj.transform.localPosition = new Vector3(0f, 1.45f - heightOffset, 0f);

            var text = bannerObj.AddComponent<TextMeshPro>();
            _bannerText = text;
            text.fontSize = 2.2f;
            text.alignment = TextAlignmentOptions.Center;
            text.color = Color.white;
            UpdateBannerText();
        }

        private void UpdateBannerText()
        {
            if (_bannerText == null) return;
            string cName = creatureData != null ? creatureData.CreatureName : "Troops";
            _bannerText.text = $"<b><color=#FFD700>{cName}</color></b>\n<size=65%><color=#88FF88>[{availableCount} Available]</color></size>";
        }
    }
}
