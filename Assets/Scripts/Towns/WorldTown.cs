using System.Collections.Generic;
using UnityEngine;
using HommClone.Creatures;
using HommClone.World;

namespace HommClone.Towns
{
    public class WorldTown : MonoBehaviour
    {
        [SerializeField] private string townId = "town_p1";
        [SerializeField] private string townName = "Haven Citadel";
        [SerializeField] private Faction faction = Faction.Haven;
        [SerializeField] private int ownerPlayerIndex = 1; // 1 = P1, 2 = P2, 0 = Neutral
        [SerializeField] private Vector2Int gridPosition = new Vector2Int(5, 5);

        private TownData _townData;
        private GameObject _flagBannerObj;

        public string TownId => townId;
        public string TownName => _townData != null ? _townData.townName : townName;
        public Faction Faction => _townData != null ? _townData.faction : faction;
        public int OwnerPlayerIndex => _townData != null ? _townData.ownerPlayerIndex : ownerPlayerIndex;
        public Vector2Int GridPosition => gridPosition;
        public Vector2Int EntrancePosition => new Vector2Int(gridPosition.x, Mathf.Max(0, gridPosition.y - 1));
        public TownData Data => _townData;

        private void Start()
        {
            InitializeTown();
            SyncWorldPosition();
            CreateVisuals();
        }

        public void SyncWorldPosition()
        {
            var gridManager = FindFirstObjectByType<WorldGridManager>();
            if (gridManager != null)
            {
                transform.position = gridManager.GridToWorldPosition(gridPosition);
            }
            else
            {
                transform.position = new Vector3(gridPosition.x * 1.2f, 0f, gridPosition.y * 1.2f);
            }
        }

        public void InitializeTown()
        {
            var manager = GameDataManager.GetOrCreateInstance();
            if (manager != null)
            {
                _townData = manager.GetTownById(townId);
                if (_townData == null)
                {
                    _townData = manager.GetTownAtPosition(gridPosition);
                }

                if (_townData == null)
                {
                    _townData = new TownData(townId, townName, faction, ownerPlayerIndex, gridPosition);
                    manager.worldTowns.Add(_townData);
                }
                else
                {
                    this.townId = _townData.townId;
                    this.townName = _townData.townName;
                    this.faction = _townData.faction;
                    this.ownerPlayerIndex = _townData.ownerPlayerIndex;
                    this.gridPosition = _townData.gridPosition;
                }
            }
        }

        public void SetPositionAndOwner(Vector2Int pos, int owner, string tId = null, string tName = null, Faction f = Faction.Haven)
        {
            this.gridPosition = pos;
            this.ownerPlayerIndex = owner;
            if (!string.IsNullOrEmpty(tId)) this.townId = tId;
            if (!string.IsNullOrEmpty(tName)) this.townName = tName;
            this.faction = f;

            SyncWorldPosition();
            InitializeTown();
            UpdateBannerColor();
        }

        private void CreateVisuals()
        {
            // If there is already a visual child or mesh renderer, keep it
            if (GetComponentInChildren<MeshRenderer>() != null)
            {
                UpdateBannerColor();
                return;
            }

            // Create 3D Castle Visual Model placeholder
            GameObject castleModel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            castleModel.name = "CastleBase";
            castleModel.transform.SetParent(transform, false);
            castleModel.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            castleModel.transform.localScale = new Vector3(1.6f, 1.2f, 1.6f);

            var cRenderer = castleModel.GetComponent<MeshRenderer>();
            if (cRenderer != null)
            {
                cRenderer.material.color = new Color(0.75f, 0.7f, 0.65f); // Stone color
            }

            // 4 Corner Towers
            Vector3[] towerOffsets = new Vector3[]
            {
                new Vector3(-0.7f, 1.1f, -0.7f),
                new Vector3(0.7f, 1.1f, -0.7f),
                new Vector3(-0.7f, 1.1f, 0.7f),
                new Vector3(0.7f, 1.1f, 0.7f)
            };

            foreach (var offset in towerOffsets)
            {
                GameObject tower = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                tower.name = "Tower";
                tower.transform.SetParent(transform, false);
                tower.transform.localPosition = offset;
                tower.transform.localScale = new Vector3(0.45f, 1.1f, 0.45f);

                var tRenderer = tower.GetComponent<MeshRenderer>();
                if (tRenderer != null)
                {
                    tRenderer.material.color = new Color(0.6f, 0.55f, 0.5f);
                }
            }

            // Central Keep / Dome
            GameObject dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "CentralKeep";
            dome.transform.SetParent(transform, false);
            dome.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            dome.transform.localScale = new Vector3(0.9f, 0.9f, 0.9f);
            var dRenderer = dome.GetComponent<MeshRenderer>();
            if (dRenderer != null)
            {
                dRenderer.material.color = faction == Faction.Academy ? new Color(0.2f, 0.6f, 0.9f) : new Color(0.85f, 0.75f, 0.3f);
            }

            // Player Flag Banner on Central Tower
            _flagBannerObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _flagBannerObj.name = "OwnerFlag";
            _flagBannerObj.transform.SetParent(transform, false);
            _flagBannerObj.transform.localPosition = new Vector3(0f, 2.2f, 0f);
            _flagBannerObj.transform.localScale = new Vector3(0.1f, 0.5f, 0.7f);

            // Setup Collider for World Raycast interaction
            var boxCol = GetComponent<BoxCollider>();
            if (boxCol == null) boxCol = gameObject.AddComponent<BoxCollider>();
            boxCol.center = new Vector3(0f, 1f, 0f);
            boxCol.size = new Vector3(2.2f, 2.5f, 2.2f);

            UpdateBannerColor();
        }

        public void UpdateBannerColor()
        {
            if (_flagBannerObj == null) return;
            var fRenderer = _flagBannerObj.GetComponent<MeshRenderer>();
            if (fRenderer != null)
            {
                if (ownerPlayerIndex == 1) fRenderer.material.color = new Color(0.15f, 0.45f, 0.95f); // Player 1 Blue
                else if (ownerPlayerIndex == 2) fRenderer.material.color = new Color(0.95f, 0.2f, 0.2f); // Player 2 Red
                else fRenderer.material.color = new Color(0.5f, 0.5f, 0.5f); // Neutral Gray
            }
        }

        public void ClaimTown(int newOwner)
        {
            this.ownerPlayerIndex = newOwner;
            if (_townData != null)
            {
                _townData.ownerPlayerIndex = newOwner;
            }
            UpdateBannerColor();
            Debug.Log($"[WorldTown] '{TownName}' has been claimed by Player {newOwner}!");
        }

        public void Interact(HeroData visitingHero)
        {
            var manager = GameDataManager.GetOrCreateInstance();
            int activePlayer = manager != null ? manager.activePlayerIndex : 1;

            if (_townData == null) InitializeTown();

            // Friendly Town -> Open Town Screen!
            if (ownerPlayerIndex == activePlayer || ownerPlayerIndex == 0)
            {
                if (ownerPlayerIndex == 0) ClaimTown(activePlayer);

                var townScreen = UI.TownScreenUI.GetOrCreateInstance();
                if (townScreen != null)
                {
                    townScreen.OpenTownScreen(_townData, visitingHero);
                }
            }
            else
            {
                // Enemy Town -> Siege / Battle Trigger!
                Debug.Log($"[WorldTown] Hero entered enemy town '{TownName}' (Player {ownerPlayerIndex})! Initiating Siege Battle...");
                // Transfer garrison into temporary enemy battle encounter if not empty
                if (_townData != null && _townData.garrisonArmy != null && _townData.garrisonArmy.Exists(s => s != null && s.count > 0))
                {
                    if (manager != null)
                    {
                        manager.pendingBattleEnemyArmy = new List<ArmySlot>(_townData.garrisonArmy);
                        manager.pendingBattleMonsterPosition = gridPosition;
                    }
                    var mapManager = FindFirstObjectByType<WorldMapManager>();
                    if (mapManager != null)
                    {
                        mapManager.TriggerCustomBattle(manager.pendingBattleEnemyArmy, gridPosition, () =>
                        {
                            ClaimTown(activePlayer);
                        });
                    }
                }
                else
                {
                    // Unprotected enemy town -> Direct capture!
                    ClaimTown(activePlayer);
                    var townScreen = UI.TownScreenUI.GetOrCreateInstance();
                    if (townScreen != null)
                    {
                        townScreen.OpenTownScreen(_townData, visitingHero);
                    }
                }
            }
        }
    }
}
