using System.Collections.Generic;
using UnityEngine;

namespace HommClone.World
{
    /// <summary>
    /// Represents a one-time pickable resource pile on the World Map.
    /// Collected when the hero steps on or interacts with the tile.
    /// </summary>
    public class WorldResourcePickable : MonoBehaviour
    {
        [Header("Resource Configuration")]
        [SerializeField] private ResourceType resourceType = ResourceType.Gold;
        [SerializeField] private int amount = 500;
        [SerializeField] private Vector2Int gridPosition;

        private ResourceType _builtVisualResourceType;
        private bool _hasBuiltVisual;

        public ResourceType ResourceType => resourceType;
        public int Amount => amount;
        public Vector2Int GridPosition => gridPosition;

        private void OnEnable()
        {
            WorldEntityRegistry.Instance?.RegisterPickable(this);
        }

        private void OnDisable()
        {
            WorldEntityRegistry.Instance?.UnregisterPickable(this);
        }

        private void OnDestroy()
        {
            WorldEntityRegistry.Instance?.UnregisterPickable(this);
        }

        private void Start()
        {
            WorldEntityRegistry.GetOrCreateInstance()?.RegisterPickable(this);
            var gameData = GameDataManager.GetOrCreateInstance();
            if (gameData != null && gameData.IsPickableCollected(gridPosition))
            {
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
                return;
            }

            var grid = FindFirstObjectByType<WorldGridManager>();
            if (grid != null)
            {
                transform.position = grid.GetTileWorldPosition(gridPosition);
            }
            SetupResourceVisuals();
        }

        public void Initialize(ResourceType type, int qty, Vector2Int pos)
        {
            resourceType = type;
            amount = qty;
            gridPosition = pos;

            var gameData = GameDataManager.GetOrCreateInstance();
            if (gameData != null && gameData.IsPickableCollected(gridPosition))
            {
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
                return;
            }

            var grid = FindFirstObjectByType<WorldGridManager>();
            if (grid != null)
            {
                transform.position = grid.GetTileWorldPosition(gridPosition);
            }

            SetupResourceVisuals();
        }

        public void Collect(int playerIndex)
        {
            var gameData = GameDataManager.GetOrCreateInstance();
            if (gameData != null)
            {
                gameData.MarkPickableCollected(gridPosition);
                var targetRes = (playerIndex == 1) ? gameData.player1Resources : gameData.player2Resources;
                if (targetRes != null)
                {
                    switch (resourceType)
                    {
                        case ResourceType.Gold: targetRes.gold += amount; break;
                        case ResourceType.Wood: targetRes.wood += amount; break;
                        case ResourceType.Ore: targetRes.ore += amount; break;
                        case ResourceType.Gems: targetRes.gems += amount; break;
                    }
                }

                Debug.Log($"[WorldResource] Player {playerIndex} collected +{amount} {resourceType}!");

                Color resColor = (resourceType == ResourceType.Gold) ? new Color(1f, 0.85f, 0.3f) :
                                 (resourceType == ResourceType.Wood) ? new Color(0.85f, 0.65f, 0.4f) :
                                 (resourceType == ResourceType.Ore) ? new Color(0.7f, 0.75f, 0.85f) : new Color(0.4f, 0.9f, 0.95f);

                UI.WorldNotificationUI.ShowNotification(
                    "RESOURCE COLLECTED",
                    $"Player {playerIndex} collected <b>+{amount:N0} {resourceType}</b>!",
                    accentColor: resColor
                );
            }

            UI.ResourceBarUI.GetOrCreateInstance().UpdateUI();
            WorldMapManager.Instance?.UpdateUI();

            // Deactivate immediately so OnDisable unregisters from WorldEntityRegistry on the same frame
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void SetupResourceVisuals()
        {
            // Ensure clean root BoxCollider for direct raycast picking on the 3D resource pile
            if (GetComponent<Collider>() == null)
            {
                var boxCol = gameObject.AddComponent<BoxCollider>();
                boxCol.center = new Vector3(0f, 0.30f, 0f);
                boxCol.size = new Vector3(0.85f, 0.60f, 0.85f);
            }

            if (_hasBuiltVisual && _builtVisualResourceType == resourceType && transform.Find("ResourcePileVisual") != null)
            {
                SetupFloatingBanner();
                return;
            }

            CreateFallbackVisual();
        }

        private void CreateFallbackVisual()
        {
            // Clear old non-banner visuals
            List<GameObject> toDestroy = new List<GameObject>();
            foreach (Transform child in transform)
            {
                if (child != null && child.name != "ResourceFloatingBanner") toDestroy.Add(child.gameObject);
            }
            foreach (var c in toDestroy)
            {
                c.SetActive(false);
                if (Application.isPlaying) Destroy(c);
                else DestroyImmediate(c);
            }

            WorldPropVisuals.BuildResourcePileVisual(transform, resourceType, groundLocalY: WorldPropVisuals.WalkableGroundY);
            _builtVisualResourceType = resourceType;
            _hasBuiltVisual = true;

            SetupFloatingBanner();
        }

        private void SetupFloatingBanner()
        {
            Transform bannerTrans = transform.Find("ResourceFloatingBanner");
            TMPro.TextMeshPro text = null;
            if (bannerTrans == null)
            {
                GameObject bannerObj = new GameObject("ResourceFloatingBanner");
                bannerObj.transform.SetParent(transform, false);
                bannerObj.transform.localPosition = new Vector3(0f, 0.7f, 0f);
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
                string rColorHex = resourceType == ResourceType.Gold ? "#FFD700" : (resourceType == ResourceType.Gems ? "#55FFFF" : (resourceType == ResourceType.Wood ? "#D2B48C" : "#CCCCCC"));
                text.text = $"<b><color={rColorHex}>+{amount} {resourceType}</color></b>";
            }
        }
    }
}
