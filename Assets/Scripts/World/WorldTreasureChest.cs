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
            if (transform.childCount > 0)
            {
                return;
            }

            var allObjects = Resources.FindObjectsOfTypeAll<GameObject>();
            GameObject chestPrefab = System.Array.Find(allObjects, go => go != null && (go.name == "Mesh_Chest_01_Mobile" || go.name == "Mesh_Chest_01_PBR"));
            if (chestPrefab != null)
            {
                GameObject inst = Instantiate(chestPrefab, transform);
                inst.name = "ChestModel";
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localScale = Vector3.one * 0.8f;
                return;
            }

            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "ChestModel";
            box.transform.SetParent(transform, false);
            box.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            box.transform.localScale = new Vector3(0.6f, 0.5f, 0.45f);
            var rBox = box.GetComponent<Renderer>();
            if (rBox != null) MaterialUtils.SetRendererColor(rBox, new Color(0.55f, 0.35f, 0.15f));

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

        private void Start()
        {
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
                Destroy(gameObject);
            });
        }
    }
}
