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
        private bool _isInitialized;
        private Faction _builtVisualFaction;
        private bool _hasBuiltVisual;

        public const float WorldTownVisualScale = 1.92f;

        public string TownId => townId;
        public string TownName => _townData != null ? _townData.townName : townName;
        public Faction Faction => _townData != null ? _townData.faction : faction;
        public int OwnerPlayerIndex => _townData != null ? _townData.ownerPlayerIndex : ownerPlayerIndex;
        public Vector2Int GridPosition => gridPosition;
        public Vector2Int EntrancePosition => new Vector2Int(gridPosition.x, Mathf.Max(0, gridPosition.y - 2));
        public TownData Data => _townData;

        /// <summary>
        /// Returns true when pos falls inside this town's solid 3x3 world-map footprint ([cx-1..cx+1, cy-1..cy+1]).
        /// </summary>
        public bool ContainsFootprintTile(Vector2Int pos)
        {
            return Mathf.Abs(pos.x - gridPosition.x) <= 1 && Mathf.Abs(pos.y - gridPosition.y) <= 1;
        }

        /// <summary>
        /// Returns the primary walkable front-gate approach tile (cx, cy - 2), or falls back to the nearest
        /// passable perimeter tile just outside the 3x3 body if the default south approach is out of bounds or blocked.
        /// </summary>
        public Vector2Int GetBestApproachPosition(WorldGridManager grid)
        {
            Vector2Int front = EntrancePosition;
            if (grid == null || (grid.IsValidGridPosition(front) && grid.IsPassable(front) && !ContainsFootprintTile(front)))
            {
                return front;
            }

            Vector2Int[] preferredOffsets =
            {
                new Vector2Int( 0, -2),
                new Vector2Int(-1, -2),
                new Vector2Int( 1, -2),
                new Vector2Int(-2, -1),
                new Vector2Int( 2, -1),
                new Vector2Int(-2,  0),
                new Vector2Int( 2,  0),
                new Vector2Int( 0,  2),
                new Vector2Int(-1,  2),
                new Vector2Int( 1,  2),
                new Vector2Int(-2,  1),
                new Vector2Int( 2,  1)
            };

            for (int i = 0; i < preferredOffsets.Length; i++)
            {
                Vector2Int cand = gridPosition + preferredOffsets[i];
                if (grid.IsValidGridPosition(cand) && grid.IsPassable(cand) && !ContainsFootprintTile(cand))
                {
                    return cand;
                }
            }

            return front;
        }

        private void OnEnable()
        {
            WorldEntityRegistry.Instance?.RegisterTown(this);
        }

        private void OnDisable()
        {
            WorldEntityRegistry.Instance?.UnregisterTown(this);
        }

        private void OnDestroy()
        {
            WorldEntityRegistry.Instance?.UnregisterTown(this);
        }

        private void Start()
        {
            WorldEntityRegistry.GetOrCreateInstance()?.RegisterTown(this);
            if (_isInitialized) return;
            _isInitialized = true;
            InitializeTown();
            SyncWorldPosition();
            CreateVisuals();
        }

        public void RefreshFromGameData()
        {
            _isInitialized = true;
            InitializeTown();
            SyncWorldPosition();
            CreateVisuals();
            UpdateBannerColor();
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
            _isInitialized = true;

            SyncWorldPosition();
            InitializeTown();
            CreateVisuals();
            UpdateBannerColor();
        }

        private void CreateVisuals()
        {
            Faction resolvedFaction = Faction;

            if (_hasBuiltVisual && _builtVisualFaction == resolvedFaction && transform.Find("TownVisualRoot") != null)
            {
                UpdateBannerColor();
                return;
            }

            // Clear any previous placeholder or stale faction visual children (preserving floating banner)
            List<GameObject> oldVisuals = new List<GameObject>();
            foreach (Transform child in transform)
            {
                if (child != null && child.name != "TownFloatingBanner")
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

            GameObject visualRoot = WorldPropVisuals.BuildTownVisual(transform, resolvedFaction, out _flagBannerObj, groundLocalY: WorldPropVisuals.WalkableGroundY);
            if (visualRoot != null)
            {
                visualRoot.transform.localScale = Vector3.one * WorldTownVisualScale;
            }
            _builtVisualFaction = resolvedFaction;
            _hasBuiltVisual = true;

            // 3x3 tile footprint collider (3 * 1.20 = 3.60 wide/deep; stops at z = -1.71, cleanly clear of hero at EntrancePosition z = -2.40)
            BoxCollider boxCol;
            if (!TryGetComponent<BoxCollider>(out boxCol))
            {
                boxCol = gameObject.AddComponent<BoxCollider>();
            }
            boxCol.center = new Vector3(0f, 2.20f, 0f);
            boxCol.size = new Vector3(3.42f, 4.40f, 3.42f);

            UpdateBannerColor();
        }

        public void UpdateBannerColor()
        {
            if (_flagBannerObj != null)
            {
                var fRenderer = _flagBannerObj.GetComponent<Renderer>();
                if (fRenderer != null)
                {
                    WorldPropVisuals.ApplyOwnerFlagColor(fRenderer, OwnerPlayerIndex);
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
                bannerObj.transform.localPosition = new Vector3(0f, 4.85f, 0f);
                text = bannerObj.AddComponent<TMPro.TextMeshPro>();
                text.fontSize = 3.8f;
                text.alignment = TMPro.TextAlignmentOptions.Center;
            }
            else
            {
                bannerTrans.localPosition = new Vector3(0f, 4.85f, 0f);
                bannerTrans.TryGetComponent<TMPro.TextMeshPro>(out text);
            }

            if (text != null)
            {
                text.fontSize = 3.8f;
                text.alignment = TMPro.TextAlignmentOptions.Center;
                text.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                text.overflowMode = TMPro.TextOverflowModes.Overflow;
                string ownerStr = ownerPlayerIndex == 1 ? "<color=#72B8FF>[P1]</color>" : (ownerPlayerIndex == 2 ? "<color=#FF7272>[P2]</color>" : "<color=#D0D0D4>[Neutral]</color>");
                text.text = $"<b><color=#FFE074>{TownName}</color></b>\n<size=68%>{ownerStr}</size>";
                WorldPropVisuals.ApplyHighContrastWorldLabelStyle(text, outlineWidth: 0.30f);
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
                if (_townData != null && _townData.garrisonArmy != null && _townData.garrisonArmy.Exists(s => s != null && s.creatureData != null && s.count > 0))
                {
                    var mapManager = WorldMapManager.Instance ?? FindFirstObjectByType<WorldMapManager>();
                    if (mapManager != null)
                    {
                        mapManager.TriggerSiegeBattle(TownId, gridPosition, activePlayer, _townData.garrisonArmy);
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
