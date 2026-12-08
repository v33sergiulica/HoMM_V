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

        private void Start()
        {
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
            // Remove old visual children
            foreach (Transform child in transform)
            {
                if (Application.isPlaying) Destroy(child.gameObject);
                else DestroyImmediate(child.gameObject);
            }

            // Base Stone Platform
            GameObject baseObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            baseObj.transform.SetParent(transform, false);
            baseObj.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            baseObj.transform.localScale = new Vector3(0.9f, 0.1f, 0.9f);
            MaterialUtils.SetRendererColor(baseObj.GetComponent<Renderer>(), new Color(0.4f, 0.38f, 0.35f));

            // Dwelling Watchtower / Tent Roof
            GameObject roofObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            roofObj.transform.SetParent(transform, false);
            roofObj.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            roofObj.transform.localScale = new Vector3(0.65f, 0.4f, 0.65f);

            Color factionColor = creatureData != null && creatureData.FactionType == Faction.Necropolis
                ? new Color(0.18f, 0.22f, 0.18f) // Necro dark green
                : new Color(0.7f, 0.25f, 0.15f); // Haven terracotta roof

            MaterialUtils.SetRendererColor(roofObj.GetComponent<Renderer>(), factionColor);

            // Floating 3D Text Banner
            GameObject bannerObj = new GameObject("DwellingBanner");
            bannerObj.transform.SetParent(transform, false);
            bannerObj.transform.localPosition = new Vector3(0f, 1.1f, 0f);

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
