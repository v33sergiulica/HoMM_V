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

        private void Awake()
        {
            InitializeTown();
            SyncWorldPosition();
            CreateVisuals();
        }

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
            CreateVisuals();
            UpdateBannerColor();
        }

        private void CreateVisuals()
        {
            Color baseColor = faction switch
            {
                Faction.Necropolis => new Color(0.18f, 0.16f, 0.20f), // Dark Obsidian
                Faction.Academy => new Color(0.85f, 0.85f, 0.80f),    // Marble
                _ => new Color(0.75f, 0.70f, 0.65f)                  // Haven Stone
            };

            Color towerColor = faction switch
            {
                Faction.Necropolis => new Color(0.25f, 0.22f, 0.26f),
                Faction.Academy => new Color(0.75f, 0.75f, 0.70f),
                _ => new Color(0.60f, 0.55f, 0.50f)
            };

            Color domeColor = faction switch
            {
                Faction.Necropolis => new Color(0.20f, 0.85f, 0.45f), // Toxic Necro Green
                Faction.Academy => new Color(0.20f, 0.60f, 0.90f),    // Azure Sapphire
                _ => new Color(0.90f, 0.80f, 0.30f)                  // Radiant Gold
            };

            // If visual children already exist, refresh their materials/colors
            Transform baseTransform = transform.Find("CastleBase");
            if (baseTransform != null)
            {
                var r = baseTransform.GetComponent<Renderer>();
                if (r != null) MaterialUtils.SetRendererColor(r, baseColor);

                foreach (Transform child in transform)
                {
                    if (child.name.StartsWith("Tower"))
                    {
                        var tr = child.GetComponent<Renderer>();
                        if (tr != null) MaterialUtils.SetRendererColor(tr, towerColor);
                    }
                    else if (child.name == "CentralKeep")
                    {
                        var kr = child.GetComponent<Renderer>();
                        if (kr != null) MaterialUtils.SetRendererColor(kr, domeColor);
                    }
                }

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
                MaterialUtils.SetRendererColor(cRenderer, baseColor);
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
                    MaterialUtils.SetRendererColor(tRenderer, towerColor);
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
                MaterialUtils.SetRendererColor(dRenderer, domeColor);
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
            if (_flagBannerObj != null)
            {
                var fRenderer = _flagBannerObj.GetComponent<MeshRenderer>();
                if (fRenderer != null)
                {
                    Color flagCol = (ownerPlayerIndex == 1) ? new Color(0.15f, 0.45f, 0.95f) :
                                    (ownerPlayerIndex == 2) ? new Color(0.95f, 0.2f, 0.2f) :
                                                              new Color(0.5f, 0.5f, 0.5f);
                    MaterialUtils.SetRendererColor(fRenderer, flagCol);
                }
            }
            SetupFloatingBanner();
        }

        private void SetupFloatingBanner()
        {
            Transform bannerTrans = transform.Find("TownFloatingBanner");
            TMPro.TextMeshPro text = null;
            if (bannerTrans == null)
            {
                GameObject bannerObj = new GameObject("TownFloatingBanner");
                bannerObj.transform.SetParent(transform, false);
                bannerObj.transform.localPosition = new Vector3(0f, 2.7f, 0f);
                text = bannerObj.AddComponent<TMPro.TextMeshPro>();
                text.fontSize = 2.4f;
                text.alignment = TMPro.TextAlignmentOptions.Center;
            }
            else
            {
                text = bannerTrans.GetComponent<TMPro.TextMeshPro>();
            }

            if (text != null)
            {
                string ownerStr = ownerPlayerIndex == 1 ? "<color=#66AAFF>[P1]</color>" : (ownerPlayerIndex == 2 ? "<color=#FF6666>[P2]</color>" : "<color=#AAAAAA>[Neutral]</color>");
                text.text = $"<b><color=#FFD700>{TownName}</color></b>\n<size=70%>{ownerStr}</size>";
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

            var mapMan = FindFirstObjectByType<WorldMapManager>();
            if (mapMan != null)
            {
                mapMan.CheckMatchVictoryDefeatConditions();
            }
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
