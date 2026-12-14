using UnityEngine;
using HommClone.World;

namespace HommClone.World
{
    public class WorldTreasureChest : MonoBehaviour
    {
        [Header("Treasure Chest Position & Rewards")]
        [SerializeField] private Vector2Int gridPosition = new Vector2Int(0, 0);
        [SerializeField] private int goldAmount = 2000;
        [SerializeField] private int xpAmount = 1000;

        public Vector2Int GridPosition
        {
            get => gridPosition;
            set => gridPosition = value;
        }

        public int GoldAmount => goldAmount;
        public int XpAmount => xpAmount;

        private void Awake()
        {
            EnsureCollider();
            SetupChestVisuals();
        }

        private void EnsureCollider()
        {
            if (GetComponent<Collider>() == null)
            {
                var col = gameObject.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, 0.5f, 0f);
                col.size = new Vector3(1f, 1f, 1f);
            }
        }

        public void Initialize(Vector2Int pos, int goldValue = 2000, int expValue = 1000)
        {
            gridPosition = pos;
            goldAmount = goldValue;
            xpAmount = expValue;
            EnsureCollider();
            SetupChestVisuals();

            var manager = GameDataManager.GetOrCreateInstance();
            if (manager != null && manager.IsChestCollected(gridPosition))
            {
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
                return;
            }

            var grid = FindFirstObjectByType<WorldGridManager>();
            if (grid != null)
            {
                transform.position = grid.GridToWorldPosition(gridPosition);
            }
        }

        private void SetupChestVisuals()
        {
            if (transform.Find("ChestVisualRoot") != null)
            {
                SetupFloatingBanner();
                return;
            }

            // Clear any raw placeholder visual children while preserving floating banner
            var toDestroy = new System.Collections.Generic.List<GameObject>();
            foreach (Transform child in transform)
            {
                if (child != null && child.name != "ChestFloatingBanner")
                {
                    toDestroy.Add(child.gameObject);
                }
            }
            for (int i = 0; i < toDestroy.Count; i++)
            {
                toDestroy[i].SetActive(false);
                if (Application.isPlaying) Destroy(toDestroy[i]);
                else DestroyImmediate(toDestroy[i]);
            }

            WorldPropVisuals.BuildTreasureChestVisual(transform, groundLocalY: WorldPropVisuals.WalkableGroundY);
            SetupFloatingBanner();
        }

        private void SetupFloatingBanner()
        {
            Transform bannerTrans = transform.Find("ChestFloatingBanner");
            TMPro.TextMeshPro text = null;
            if (bannerTrans == null)
            {
                GameObject bannerObj = new GameObject("ChestFloatingBanner");
                bannerObj.transform.SetParent(transform, false);
                bannerObj.transform.localPosition = new Vector3(0f, 0.75f, 0f);
                text = bannerObj.AddComponent<TMPro.TextMeshPro>();
                text.fontSize = 2.0f;
                text.alignment = TMPro.TextAlignmentOptions.Center;
                text.color = Color.white;
            }
            else
            {
                text = bannerTrans.GetComponent<TMPro.TextMeshPro>();
            }

            if (text != null)
            {
                text.text = "<b><color=#FFE066>Treasure Chest</color></b>";
            }
        }

        private void OnEnable()
        {
            WorldEntityRegistry.Instance?.RegisterChest(this);
        }

        private void OnDisable()
        {
            WorldEntityRegistry.Instance?.UnregisterChest(this);
        }

        private void OnDestroy()
        {
            WorldEntityRegistry.Instance?.UnregisterChest(this);
        }

        private void Start()
        {
            WorldEntityRegistry.GetOrCreateInstance()?.RegisterChest(this);
            EnsureCollider();

            var manager = GameDataManager.GetOrCreateInstance();
            if (manager != null && manager.IsChestCollected(gridPosition))
            {
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
                return;
            }

            // Auto-align 3D world position to grid coordinate if grid manager exists
            var grid = FindFirstObjectByType<WorldGridManager>();
            if (grid != null)
            {
                transform.position = grid.GridToWorldPosition(gridPosition);
            }
        }

        /// <summary>
        /// Triggered when hero steps onto the treasure chest tile.
        /// Opens the Treasure Chest Choice UI window.
        /// </summary>
        public void Interact(HeroData hero)
        {
            var chestUI = UI.TreasureChestUI.Instance;
            if (chestUI == null)
            {
                GameObject obj = new GameObject("TreasureChestUI");
                chestUI = obj.AddComponent<UI.TreasureChestUI>();
            }

            chestUI.ShowChestChoice(hero, goldAmount, xpAmount, onChoiceMade: () =>
            {
                var manager = GameDataManager.GetOrCreateInstance();
                if (manager != null) manager.MarkChestCollected(gridPosition);

                Debug.Log($"[WorldTreasureChest] Chest at {gridPosition} collected and opened!");
                gameObject.SetActive(false);
                Destroy(gameObject);
            });
        }
    }
}
