using System.Collections.Generic;
using UnityEngine;

namespace HommClone.World
{
    /// <summary>
    /// Unified HoMM V adventure-map landmark types handled by WorldAdventureLandmark.
    /// </summary>
    public enum WorldLandmarkType
    {
        Campfire = 0,
        MercenaryCamp = 1,
        MarlettoTower = 2,
        StarAxis = 3,
        GardenOfRevelation = 4,
        LearningStone = 5,
        Stables = 6
    }

    /// <summary>
    /// Unified HoMM V adventure-map landmark MonoBehaviour covering Campfire (one-time pickup),
    /// permanent once-per-hero stat boosters (MercenaryCamp, MarlettoTower, StarAxis, GardenOfRevelation),
    /// LearningStone (+1000 XP), and Stables (+6 weekly movement points for the current turn).
    /// Persists visits via GameDataManager.visitedLandmarks using compact deterministic keys.
    /// </summary>
    public class WorldAdventureLandmark : MonoBehaviour
    {
        [Header("Landmark Configuration")]
        [SerializeField] private WorldLandmarkType landmarkType = WorldLandmarkType.Campfire;
        [SerializeField] private Vector2Int gridPosition;
        [SerializeField] private int campfireGoldAmount = 500;
        [SerializeField] private ResourceType campfireResourceType = ResourceType.Wood;
        [SerializeField] private int campfireResourceAmount = 3;

        private bool _hasBuiltVisual;
        private WorldLandmarkType _builtVisualType;

        public WorldLandmarkType LandmarkType => landmarkType;
        public Vector2Int GridPosition => gridPosition;
        public int CampfireGoldAmount => campfireGoldAmount;
        public ResourceType CampfireResourceType => campfireResourceType;
        public int CampfireResourceAmount => campfireResourceAmount;

        public static string GetVisitKey(WorldLandmarkType type, Vector2Int pos, int playerIndex, int weekNumber)
        {
            if (type == WorldLandmarkType.Campfire)
            {
                return $"campfire:{pos.x},{pos.y}";
            }
            if (type == WorldLandmarkType.Stables)
            {
                int safeWeek = weekNumber > 0 ? weekNumber : 1;
                return $"stables:{pos.x},{pos.y}:{playerIndex}:{safeWeek}";
            }
            return $"hero:{pos.x},{pos.y}:{playerIndex}";
        }

        public static string GetDisplayName(WorldLandmarkType type)
        {
            switch (type)
            {
                case WorldLandmarkType.Campfire: return "Campfire";
                case WorldLandmarkType.MercenaryCamp: return "Mercenary Camp";
                case WorldLandmarkType.MarlettoTower: return "Marletto Tower";
                case WorldLandmarkType.StarAxis: return "Star Axis";
                case WorldLandmarkType.GardenOfRevelation: return "Garden of Revelation";
                case WorldLandmarkType.LearningStone: return "Learning Stone";
                case WorldLandmarkType.Stables: return "Stables";
                default: return "Adventure Landmark";
            }
        }

        public static string GetBonusDescription(WorldLandmarkType type)
        {
            switch (type)
            {
                case WorldLandmarkType.Campfire: return "One-time cache: +400-700 Gold and +2-4 resources.";
                case WorldLandmarkType.MercenaryCamp: return "Grants +1 permanent Attack (once per hero).";
                case WorldLandmarkType.MarlettoTower: return "Grants +1 permanent Defense (once per hero).";
                case WorldLandmarkType.StarAxis: return "Grants +1 permanent Spell Power (once per hero).";
                case WorldLandmarkType.GardenOfRevelation: return "Grants +1 permanent Knowledge (once per hero).";
                case WorldLandmarkType.LearningStone: return "Grants +1,000 Experience (once per hero).";
                case WorldLandmarkType.Stables: return "Grants +6 Movement Points for this turn (once per week).";
                default: return "Grants an adventure bonus.";
            }
        }

        public static Color GetAccentColor(WorldLandmarkType type)
        {
            switch (type)
            {
                case WorldLandmarkType.Campfire: return new Color(1.00f, 0.56f, 0.18f, 1f);
                case WorldLandmarkType.MercenaryCamp: return new Color(0.95f, 0.34f, 0.28f, 1f);
                case WorldLandmarkType.MarlettoTower: return new Color(0.64f, 0.78f, 0.96f, 1f);
                case WorldLandmarkType.StarAxis: return new Color(0.98f, 0.82f, 0.28f, 1f);
                case WorldLandmarkType.GardenOfRevelation: return new Color(0.36f, 0.92f, 0.74f, 1f);
                case WorldLandmarkType.LearningStone: return new Color(0.45f, 0.74f, 1.00f, 1f);
                case WorldLandmarkType.Stables: return new Color(0.88f, 0.68f, 0.36f, 1f);
                default: return new Color(0.95f, 0.85f, 0.45f, 1f);
            }
        }

        public bool IsVisitedByPlayer(int playerIndex, GameDataManager gdm = null)
        {
            if (gdm == null) gdm = GameDataManager.Instance;
            if (gdm == null) return false;
            string key = GetVisitKey(landmarkType, gridPosition, playerIndex, gdm.currentWeek);
            return gdm.IsLandmarkVisited(key);
        }

        private void OnEnable()
        {
            if (WorldEntityRegistry.Instance != null)
            {
                WorldEntityRegistry.Instance.RegisterLandmark(this);
            }
        }

        private void OnDisable()
        {
            if (WorldEntityRegistry.Instance != null)
            {
                WorldEntityRegistry.Instance.UnregisterLandmark(this);
            }
        }

        private void OnDestroy()
        {
            if (WorldEntityRegistry.Instance != null)
            {
                WorldEntityRegistry.Instance.UnregisterLandmark(this);
            }
        }

        private void Start()
        {
            var reg = WorldEntityRegistry.GetOrCreateInstance();
            if (reg != null) reg.RegisterLandmark(this);

            var gdm = GameDataManager.GetOrCreateInstance();
            if (landmarkType == WorldLandmarkType.Campfire && gdm != null &&
                gdm.IsLandmarkVisited(GetVisitKey(WorldLandmarkType.Campfire, gridPosition, 0, gdm.currentWeek)))
            {
                gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
                return;
            }

            var grid = FindFirstObjectByType<WorldGridManager>();
            if (grid != null)
            {
                transform.position = grid.GetTileWorldPosition(gridPosition);
            }

            SetupVisuals();
        }

        public void Initialize(WorldLandmarkType type, Vector2Int pos, int goldAmt = 500, ResourceType bonusRes = ResourceType.Wood, int bonusResAmt = 3)
        {
            landmarkType = type;
            gridPosition = pos;
            campfireGoldAmount = Mathf.Clamp(goldAmt > 0 ? goldAmt : 500, 400, 700);
            campfireResourceType = bonusRes == ResourceType.Gold ? ResourceType.Wood : bonusRes;
            campfireResourceAmount = Mathf.Clamp(bonusResAmt > 0 ? bonusResAmt : 3, 2, 4);

            var gdm = GameDataManager.GetOrCreateInstance();
            if (landmarkType == WorldLandmarkType.Campfire && gdm != null &&
                gdm.IsLandmarkVisited(GetVisitKey(WorldLandmarkType.Campfire, gridPosition, 0, gdm.currentWeek)))
            {
                gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
                return;
            }

            var grid = FindFirstObjectByType<WorldGridManager>();
            if (grid != null)
            {
                transform.position = grid.GetTileWorldPosition(gridPosition);
            }

            SetupVisuals();
        }

        public void Interact(HeroData hero, int playerIndex)
        {
            var gdm = GameDataManager.GetOrCreateInstance();
            if (hero == null && gdm != null)
            {
                hero = playerIndex == 1 ? gdm.player1Hero : gdm.player2Hero;
            }

            int week = gdm != null ? gdm.currentWeek : 1;
            string visitKey = GetVisitKey(landmarkType, gridPosition, playerIndex, week);
            string displayName = GetDisplayName(landmarkType);
            Color accent = GetAccentColor(landmarkType);

            if (gdm != null && gdm.IsLandmarkVisited(visitKey))
            {
                string alreadyMsg = landmarkType == WorldLandmarkType.Stables
                    ? $"<b>{displayName}</b>: Already visited this week (returns next week)."
                    : $"<b>{displayName}</b>: Already visited by {(hero != null ? hero.heroName : "this hero")}.";

                UI.WorldNotificationUI.ShowNotification(
                    displayName.ToUpperInvariant(),
                    alreadyMsg,
                    accentColor: new Color(0.70f, 0.70f, 0.72f, 1f)
                );
                return;
            }

            if (gdm != null)
            {
                gdm.MarkLandmarkVisited(visitKey);
            }

            string heroName = hero != null ? hero.heroName : $"Player {playerIndex}";
            string resultMsg = "";
            bool shouldRemoveObject = false;

            switch (landmarkType)
            {
                case WorldLandmarkType.Campfire:
                {
                    if (gdm != null)
                    {
                        var res = playerIndex == 1 ? gdm.player1Resources : gdm.player2Resources;
                        if (res != null)
                        {
                            res.gold += campfireGoldAmount;
                            switch (campfireResourceType)
                            {
                                case ResourceType.Wood: res.wood += campfireResourceAmount; break;
                                case ResourceType.Ore: res.ore += campfireResourceAmount; break;
                                case ResourceType.Gems: res.gems += campfireResourceAmount; break;
                                default: res.wood += campfireResourceAmount; break;
                            }
                        }
                    }
                    resultMsg = $"<b>{heroName}</b> searched the Campfire and found <b>+{campfireGoldAmount:N0} Gold</b> and <b>+{campfireResourceAmount} {campfireResourceType}</b>!";
                    shouldRemoveObject = true;
                    break;
                }

                case WorldLandmarkType.MercenaryCamp:
                {
                    if (hero != null) hero.attack += 1;
                    resultMsg = $"<b>{heroName}</b> trained at the Mercenary Camp and gained <b>+1 permanent Attack</b>!";
                    break;
                }

                case WorldLandmarkType.MarlettoTower:
                {
                    if (hero != null) hero.defense += 1;
                    resultMsg = $"<b>{heroName}</b> studied fortifications at Marletto Tower and gained <b>+1 permanent Defense</b>!";
                    break;
                }

                case WorldLandmarkType.StarAxis:
                {
                    if (hero != null) hero.spellPower += 1;
                    resultMsg = $"<b>{heroName}</b> aligned with the Star Axis and gained <b>+1 permanent Spell Power</b>!";
                    break;
                }

                case WorldLandmarkType.GardenOfRevelation:
                {
                    if (hero != null) hero.knowledge += 1;
                    resultMsg = $"<b>{heroName}</b> meditated in the Garden of Revelation and gained <b>+1 permanent Knowledge</b>!";
                    break;
                }

                case WorldLandmarkType.LearningStone:
                {
                    resultMsg = $"<b>{heroName}</b> read the runes of the Learning Stone and gained <b>+1,000 Experience</b>!";
                    if (hero != null)
                    {
                        bool leveledUp = hero.GainXP(1000, out LevelUpInfo lvlInfo);
                        if (leveledUp)
                        {
                            var levelUpUI = UI.HeroLevelUpUI.GetOrCreateInstance();
                            if (levelUpUI != null)
                            {
                                levelUpUI.ShowLevelUp(hero, lvlInfo, onClose: () =>
                                {
                                    if (WorldMapManager.Instance != null) WorldMapManager.Instance.UpdateUI();
                                });
                            }
                        }
                    }
                    break;
                }

                case WorldLandmarkType.Stables:
                {
                    if (hero != null)
                    {
                        float maxCap = hero.GetEffectiveMaxMovementPoints() + 6f;
                        hero.currentMovementPoints = Mathf.Min(hero.currentMovementPoints + 6f, maxCap);
                    }
                    resultMsg = $"<b>{heroName}</b> mounted fresh horses at the Stables and gained <b>+6 Movement Points</b> for this turn!";
                    break;
                }
            }

            if (HommClone.Audio.AudioManager.Instance != null)
            {
                HommClone.Audio.AudioManager.Instance.PlayNotificationSound();
            }

            UI.WorldNotificationUI.ShowNotification(
                displayName.ToUpperInvariant(),
                resultMsg,
                accentColor: accent
            );

            UI.ResourceBarUI.GetOrCreateInstance()?.UpdateUI();
            if (WorldMapManager.Instance != null)
            {
                WorldMapManager.Instance.UpdateUI();
            }

            Debug.Log($"[WorldAdventureLandmark] {displayName} at {gridPosition} visited by P{playerIndex} (key={visitKey}).");

            if (shouldRemoveObject)
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
            }
        }

        private void SetupVisuals()
        {
            if (!TryGetComponent(out Collider _))
            {
                var box = gameObject.AddComponent<BoxCollider>();
                bool isLow = landmarkType == WorldLandmarkType.Campfire;
                box.center = new Vector3(0f, isLow ? 0.35f : 0.65f, 0f);
                box.size = new Vector3(0.95f, isLow ? 0.70f : 1.30f, 0.95f);
            }

            if (_hasBuiltVisual && _builtVisualType == landmarkType && transform.Find("LandmarkVisualRoot") != null)
            {
                SetupFloatingBanner();
                return;
            }

            List<GameObject> oldVisuals = new List<GameObject>();
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child != null && child.name != "LandmarkFloatingBanner")
                {
                    oldVisuals.Add(child.gameObject);
                }
            }
            for (int i = 0; i < oldVisuals.Count; i++)
            {
                oldVisuals[i].SetActive(false);
                oldVisuals[i].transform.SetParent(null, false);
                if (Application.isPlaying) Destroy(oldVisuals[i]);
                else DestroyImmediate(oldVisuals[i]);
            }

            WorldPropVisuals.BuildLandmarkVisual(transform, landmarkType, groundLocalY: WorldPropVisuals.WalkableGroundY);
            _hasBuiltVisual = true;
            _builtVisualType = landmarkType;
            SetupFloatingBanner();
        }

        private void SetupFloatingBanner()
        {
            Transform bannerTrans = transform.Find("LandmarkFloatingBanner");
            TMPro.TextMeshPro text;
            if (bannerTrans == null)
            {
                GameObject bannerObj = new GameObject("LandmarkFloatingBanner");
                bannerObj.transform.SetParent(transform, false);
                float bannerY = landmarkType == WorldLandmarkType.Campfire ? 0.80f : 1.55f;
                bannerObj.transform.localPosition = new Vector3(0f, bannerY, 0f);
                text = bannerObj.AddComponent<TMPro.TextMeshPro>();
                text.fontSize = 1.9f;
                text.alignment = TMPro.TextAlignmentOptions.Center;
                text.color = Color.white;
            }
            else
            {
                text = bannerTrans.GetComponent<TMPro.TextMeshPro>();
            }

            if (text != null)
            {
                string hex = ColorUtility.ToHtmlStringRGB(GetAccentColor(landmarkType));
                text.text = $"<b><color=#{hex}>{GetDisplayName(landmarkType)}</color></b>";
            }
        }
    }
}
