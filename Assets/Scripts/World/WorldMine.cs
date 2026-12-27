using UnityEngine;
using HommClone.Grid;

namespace HommClone.World
{
    public enum ResourceType
    {
        Gold,
        Wood,
        Ore,
        Gems
    }

    /// <summary>
    /// Represents a conquerable resource mine (factory) on the World Map.
    /// Generates resources every Day Skip for its owner player.
    /// </summary>
    public class WorldMine : MonoBehaviour
    {
        [Header("Mine Configuration")]
        [SerializeField] private ResourceType mineType = ResourceType.Gold;
        [SerializeField] private int dailyIncome = 1000;
        [SerializeField] private Vector2Int gridPosition;
        [SerializeField] private int ownerPlayerIndex = 0; // 0 = Unclaimed Neutral, 1 = Player 1, 2 = Player 2

        [Header("Visuals")]
        [SerializeField] private Renderer flagRenderer;

        private ResourceType _builtVisualMineType;
        private bool _hasBuiltVisual;

        public ResourceType MineType => mineType;
        public ResourceType Type => mineType;
        public int DailyIncome => dailyIncome;
        public int Income => dailyIncome;
        public Vector2Int GridPosition => gridPosition;
        public int OwnerPlayerIndex => ownerPlayerIndex;

        private void OnEnable()
        {
            WorldEntityRegistry.Instance?.RegisterMine(this);
        }

        private void OnDisable()
        {
            WorldEntityRegistry.Instance?.UnregisterMine(this);
        }

        private void OnDestroy()
        {
            WorldEntityRegistry.Instance?.UnregisterMine(this);
        }

        private void Start()
        {
            WorldEntityRegistry.GetOrCreateInstance()?.RegisterMine(this);
            var grid = FindFirstObjectByType<WorldGridManager>();
            if (grid != null)
            {
                transform.position = grid.GetTileWorldPosition(gridPosition);
            }

            var gameData = GameDataManager.Instance;
            if (gameData != null)
            {
                ownerPlayerIndex = gameData.GetSavedMineOwner(gridPosition, ownerPlayerIndex);
            }

            SetupMineVisuals();
            UpdateFlagColor();
        }

        public void Initialize(ResourceType type, int income, Vector2Int pos, int owner = 0)
        {
            mineType = type;
            dailyIncome = income;
            gridPosition = pos;
            ownerPlayerIndex = owner;

            var gameData = GameDataManager.Instance;
            if (gameData != null)
            {
                ownerPlayerIndex = gameData.GetSavedMineOwner(gridPosition, ownerPlayerIndex);
            }

            // Align to 3D world grid position
            var grid = FindFirstObjectByType<WorldGridManager>();
            if (grid != null)
            {
                transform.position = grid.GetTileWorldPosition(gridPosition);
            }

            SetupMineVisuals();
            UpdateFlagColor();
        }

        public void SetOwner(int playerIndex)
        {
            ownerPlayerIndex = playerIndex;
            UpdateFlagColor();
        }

        public void ClaimMine(int playerIndex)
        {
            ownerPlayerIndex = playerIndex;
            
            var gameData = GameDataManager.Instance;
            if (gameData != null)
            {
                gameData.SaveMineOwner(gridPosition, playerIndex);
            }

            UpdateFlagColor();

            Debug.Log($"[WorldMine] Mine at {gridPosition} claimed by Player {playerIndex}! Daily Income: +{dailyIncome} {mineType}");

            Color mineColor = (playerIndex == 1) ? new Color(0.3f, 0.65f, 1f) : new Color(1f, 0.35f, 0.35f);
            UI.WorldNotificationUI.ShowNotification(
                "MINE CAPTURED",
                $"Player {playerIndex} captured <b>{mineType} Mine</b> (<b>+{dailyIncome}/day</b>)!",
                accentColor: mineColor
            );

            UI.ResourceBarUI.GetOrCreateInstance().UpdateUI();
            WorldMapManager.Instance?.UpdateUI();
        }

        public void UpdateFlagColor()
        {
            if (flagRenderer != null)
            {
                WorldPropVisuals.ApplyOwnerFlagColor(flagRenderer, ownerPlayerIndex);
            }

            SetupFloatingBanner();
        }

        private void SetupFloatingBanner()
        {
            Transform bannerTrans = transform.Find("MineFloatingBanner");
            TMPro.TextMeshPro text = null;
            if (bannerTrans == null)
            {
                GameObject bannerObj = new GameObject("MineFloatingBanner");
                bannerObj.transform.SetParent(transform, false);
                bannerObj.transform.localPosition = new Vector3(0f, 1.4f, 0f);
                text = bannerObj.AddComponent<TMPro.TextMeshPro>();
                text.fontSize = 2.2f;
                text.alignment = TMPro.TextAlignmentOptions.Center;
            }
            else
            {
                text = bannerTrans.GetComponent<TMPro.TextMeshPro>();
            }

            if (text != null)
            {
                string ownerStr = ownerPlayerIndex == 1 ? "<color=#66AAFF>[P1]</color>" : (ownerPlayerIndex == 2 ? "<color=#FF6666>[P2]</color>" : "<color=#AAAAAA>[Neutral]</color>");
                string incomeStr = mineType == ResourceType.Gold ? $"+{dailyIncome}g" : $"+{dailyIncome} {mineType}";
                text.text = $"<b><color=#FFD700>{DisplayName}</color></b> {ownerStr}\n<size=70%><color=#88FF88>({incomeStr}/day)</color></size>";
            }
        }

        public string DisplayName => mineType switch
        {
            ResourceType.Wood => "Sawmill",
            ResourceType.Ore => "Ore Pit",
            _ => $"{mineType} Mine"
        };

        private void SetupMineVisuals()
        {
            // Ensure clean root BoxCollider for direct raycast picking on the 3D mine
            if (GetComponent<Collider>() == null)
            {
                var boxCol = gameObject.AddComponent<BoxCollider>();
                boxCol.center = new Vector3(0f, 0.55f, 0f);
                boxCol.size = new Vector3(1.05f, 1.1f, 1.05f);
            }

            if (_hasBuiltVisual && _builtVisualMineType == mineType && transform.Find("MineVisualRoot") != null)
            {
                UpdateFlagColor();
                return;
            }

            CreateFallbackMineModel();
        }

        private void CreateFallbackMineModel()
        {
            // Remove old placeholder visual children while preserving floating banner
            var oldVisuals = new System.Collections.Generic.List<GameObject>();
            foreach (Transform child in transform)
            {
                if (child != null && child.name != "MineFloatingBanner")
                {
                    oldVisuals.Add(child.gameObject);
                }
            }
            for (int i = 0; i < oldVisuals.Count; i++)
            {
                oldVisuals[i].SetActive(false);
                if (Application.isPlaying) Destroy(oldVisuals[i]);
                else DestroyImmediate(oldVisuals[i]);
            }

            WorldPropVisuals.BuildMineVisual(transform, mineType, out flagRenderer, groundLocalY: WorldPropVisuals.WalkableGroundY);
            _builtVisualMineType = mineType;
            _hasBuiltVisual = true;

            UpdateFlagColor();
        }
    }
}
