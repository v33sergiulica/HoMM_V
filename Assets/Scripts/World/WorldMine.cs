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

        public ResourceType MineType => mineType;
        public ResourceType Type => mineType;
        public int DailyIncome => dailyIncome;
        public int Income => dailyIncome;
        public Vector2Int GridPosition => gridPosition;
        public int OwnerPlayerIndex => ownerPlayerIndex;

        private void Start()
        {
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
            if (flagRenderer == null)
            {
                var ren = GetComponentInChildren<Renderer>();
                if (ren != null) flagRenderer = ren;
            }

            if (flagRenderer != null)
            {
                Color c = Color.gray; // Unclaimed neutral
                if (ownerPlayerIndex == 1) c = new Color(0.1f, 0.5f, 0.95f); // Player 1 Blue
                else if (ownerPlayerIndex == 2) c = new Color(0.95f, 0.2f, 0.2f); // Player 2 Red

                MaterialUtils.SetRendererColor(flagRenderer, c);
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
                string mTitle = mineType == ResourceType.Wood ? "Sawmill" : (mineType == ResourceType.Ore ? "Ore Pit" : $"{mineType} Mine");
                string ownerStr = ownerPlayerIndex == 1 ? "<color=#66AAFF>[P1]</color>" : (ownerPlayerIndex == 2 ? "<color=#FF6666>[P2]</color>" : "<color=#AAAAAA>[Neutral]</color>");
                string incomeStr = mineType == ResourceType.Gold ? $"+{dailyIncome}g" : $"+{dailyIncome} {mineType}";
                text.text = $"<b><color=#FFD700>{mTitle}</color></b> {ownerStr}\n<size=70%><color=#88FF88>({incomeStr}/day)</color></size>";
            }
        }

        private void SetupMineVisuals()
        {
            Color bColor = mineType switch
            {
                ResourceType.Gold => new Color(0.9f, 0.75f, 0.2f),   // Gold Yellow
                ResourceType.Wood => new Color(0.55f, 0.35f, 0.15f), // Brown Wood
                ResourceType.Ore => new Color(0.45f, 0.45f, 0.5f),   // Steel Grey
                ResourceType.Gems => new Color(0.2f, 0.8f, 0.75f),   // Cyan Crystal
                _ => Color.gray
            };

            Transform bTrans = transform.Find("MineBuilding");
            if (bTrans != null)
            {
                var bRen = bTrans.GetComponent<Renderer>();
                if (bRen != null) MaterialUtils.SetRendererColor(bRen, bColor);

                Transform pole = transform.Find("FlagPole");
                if (pole != null)
                {
                    var pRen = pole.GetComponent<Renderer>();
                    if (pRen != null) MaterialUtils.SetRendererColor(pRen, new Color(0.4f, 0.4f, 0.4f));

                    Transform flag = pole.Find("FlagTop");
                    if (flag != null) flagRenderer = flag.GetComponent<Renderer>();
                }

                UpdateFlagColor();
                return;
            }

            CreateFallbackMineModel();
        }

        private void CreateFallbackMineModel()
        {
            // Base Building Box
            GameObject building = GameObject.CreatePrimitive(PrimitiveType.Cube);
            building.name = "MineBuilding";
            building.transform.SetParent(transform, false);
            building.transform.localPosition = new Vector3(0f, 0.4f, 0f);
            building.transform.localScale = new Vector3(0.8f, 0.8f, 0.8f);

            Color bColor = Color.gray;
            switch (mineType)
            {
                case ResourceType.Gold: bColor = new Color(0.9f, 0.75f, 0.2f); break; // Gold Yellow
                case ResourceType.Wood: bColor = new Color(0.55f, 0.35f, 0.15f); break; // Brown Wood
                case ResourceType.Ore: bColor = new Color(0.45f, 0.45f, 0.5f); break; // Steel Grey
                case ResourceType.Gems: bColor = new Color(0.2f, 0.8f, 0.75f); break; // Cyan Crystal
            }

            var bRen = building.GetComponent<Renderer>();
            if (bRen != null) MaterialUtils.SetRendererColor(bRen, bColor);

            // Flag Pole
            GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "FlagPole";
            pole.transform.SetParent(transform, false);
            pole.transform.localPosition = new Vector3(0.3f, 0.5f, 0.3f);
            pole.transform.localScale = new Vector3(0.04f, 0.2f, 0.04f);
            var pRen = pole.GetComponent<Renderer>();
            if (pRen != null) MaterialUtils.SetRendererColor(pRen, new Color(0.4f, 0.4f, 0.4f));

            // Flag Top
            GameObject flag = GameObject.CreatePrimitive(PrimitiveType.Cube);
            flag.name = "FlagTop";
            flag.transform.SetParent(pole.transform, false);
            flag.transform.localPosition = new Vector3(0f, 0.7f, 0.2f);
            flag.transform.localScale = new Vector3(0.1f, 0.25f, 0.4f);

            flagRenderer = flag.GetComponent<Renderer>();
            UpdateFlagColor();
        }
    }
}
