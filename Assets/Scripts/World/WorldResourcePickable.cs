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

        public ResourceType ResourceType => resourceType;
        public int Amount => amount;
        public Vector2Int GridPosition => gridPosition;

        private void Start()
        {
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

            // Destroy pickup object upon collection
            Destroy(gameObject);
        }

        private void SetupResourceVisuals()
        {
            Color rColor = resourceType switch
            {
                ResourceType.Gold => new Color(1f, 0.85f, 0.1f),
                ResourceType.Wood => new Color(0.6f, 0.35f, 0.1f),
                ResourceType.Ore => new Color(0.5f, 0.5f, 0.55f),
                ResourceType.Gems => new Color(0.2f, 0.9f, 0.9f),
                _ => Color.yellow
            };

            Transform pTrans = transform.Find("ResourcePileVisual");
            if (pTrans != null)
            {
                var ren = pTrans.GetComponent<Renderer>();
                if (ren != null) MaterialUtils.SetRendererColor(ren, rColor);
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
                if (child.name != "ResourceFloatingBanner") toDestroy.Add(child.gameObject);
            }
            foreach (var c in toDestroy)
            {
                if (Application.isPlaying) Destroy(c);
                else DestroyImmediate(c);
            }

            GameObject model = new GameObject("ResourcePileVisual");
            model.transform.SetParent(transform, false);

            switch (resourceType)
            {
                case ResourceType.Gold:
                    // 3 Stacked Shiny Gold Coins
                    for (int i = 0; i < 3; i++)
                    {
                        GameObject coin = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        coin.name = $"Coin_{i}";
                        coin.transform.SetParent(model.transform, false);
                        coin.transform.localPosition = new Vector3((i - 1) * 0.12f, 0.08f + (i * 0.06f), (i % 2) * 0.08f);
                        coin.transform.localScale = new Vector3(0.35f, 0.05f, 0.35f);
                        MaterialUtils.SetRendererColor(coin.GetComponent<Renderer>(), new Color(1f, 0.85f, 0.15f));
                    }
                    break;

                case ResourceType.Wood:
                    // Bundle of Timber Logs
                    for (int i = 0; i < 3; i++)
                    {
                        GameObject log = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        log.name = $"Log_{i}";
                        log.transform.SetParent(model.transform, false);
                        log.transform.localPosition = new Vector3((i - 1) * 0.11f, 0.1f + (i == 2 ? 0.12f : 0f), 0f);
                        log.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                        log.transform.localScale = new Vector3(0.16f, 0.28f, 0.16f);
                        MaterialUtils.SetRendererColor(log.GetComponent<Renderer>(), new Color(0.55f, 0.32f, 0.12f));
                    }
                    break;

                case ResourceType.Ore:
                    // Iron/Steel Ore Chunks
                    for (int i = 0; i < 2; i++)
                    {
                        GameObject rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        rock.name = $"Ore_{i}";
                        rock.transform.SetParent(model.transform, false);
                        rock.transform.localPosition = new Vector3((i - 0.5f) * 0.18f, 0.14f, 0f);
                        rock.transform.localRotation = Quaternion.Euler(25f * (i + 1), 45f * (i + 1), 30f);
                        rock.transform.localScale = new Vector3(0.28f, 0.28f, 0.28f);
                        MaterialUtils.SetRendererColor(rock.GetComponent<Renderer>(), new Color(0.35f, 0.38f, 0.42f));
                    }
                    break;

                case ResourceType.Gems:
                    // Radiant Cyan Diamond Crystal
                    GameObject gem = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    gem.name = "GemCrystal";
                    gem.transform.SetParent(model.transform, false);
                    gem.transform.localPosition = new Vector3(0f, 0.25f, 0f);
                    gem.transform.localRotation = Quaternion.Euler(45f, 45f, 45f);
                    gem.transform.localScale = new Vector3(0.35f, 0.35f, 0.35f);
                    MaterialUtils.SetRendererColor(gem.GetComponent<Renderer>(), new Color(0.1f, 0.95f, 0.95f));
                    break;
            }

            // Remove primitive child colliders
            foreach (var col in model.GetComponentsInChildren<Collider>())
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }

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
