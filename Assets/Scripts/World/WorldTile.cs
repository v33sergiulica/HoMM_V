using UnityEngine;

namespace HommClone.World
{
    public enum WorldTileType
    {
        Grass,
        Dirt,
        Road,
        Water,
        Mountain
    }

    public enum WorldObjectType
    {
        None,
        Hero,
        Castle,
        ResourcePile,
        Mine,
        EnemyStack
    }

    public enum PathTileState
    {
        ReachableSafe,    // Green: Within MP, no combat
        ReachableCombat,  // Red: Within MP, but requires/triggers battle encounter
        OutOfRange        // Grey: Beyond remaining MP
    }

    public enum TileFogState
    {
        Unexplored, // Pitch black / shrouded
        Explored,   // Dim / terrain known, dynamic enemy hidden
        Visible     // Fully lit & in direct sight
    }

    /// <summary>
    /// Represents a single tile node on the World Map grid.
    /// Manages terrain type, movement cost, path highlights, and world objects.
    /// </summary>
    public class WorldTile : MonoBehaviour
    {
        [Header("Tile State")]
        [SerializeField] private Vector2Int gridPosition;
        [SerializeField] private WorldTileType tileType = WorldTileType.Grass;
        [SerializeField] private WorldObjectType objectType = WorldObjectType.None;

        private Renderer _tileRenderer;
        private Color _baseColor;
        private TileFogState _fogState = TileFogState.Visible;

        public Vector2Int GridPosition => gridPosition;
        public WorldTileType TileType => tileType;
        public WorldObjectType ObjectType { get => objectType; set => objectType = value; }
        public TileFogState FogState => _fogState;

        public bool IsPassable => tileType != WorldTileType.Water && tileType != WorldTileType.Mountain;

        /// <summary>
        /// Movement Point cost per tile traversal.
        /// </summary>
        public float MovementCost
        {
            get
            {
                switch (tileType)
                {
                    case WorldTileType.Road: return 0.75f;
                    case WorldTileType.Grass: return 1.0f;
                    case WorldTileType.Dirt: return 1.25f;
                    case WorldTileType.Water: return 999f;
                    case WorldTileType.Mountain: return 999f;
                    default: return 1.0f;
                }
            }
        }

        private void Awake()
        {
            EnsureComponents();
        }

        private void Start()
        {
            EnsureComponents();
            SetFogState(_fogState);
        }

        private void OnValidate()
        {
            EnsureComponents();
            ApplyTerrainStyling();
        }

        public void Initialize(Vector2Int pos, WorldTileType type)
        {
            gridPosition = pos;
            tileType = type;

            EnsureComponents();
            ApplyTerrainStyling();
        }

        private void EnsureComponents()
        {
            if (_tileRenderer == null) _tileRenderer = GetComponent<Renderer>();
            if (_tileRenderer == null) _tileRenderer = GetComponentInChildren<Renderer>();

            // Ensure collider exists for physics raycasting
            if (GetComponent<Collider>() == null && GetComponentInChildren<Collider>() == null)
            {
                gameObject.AddComponent<BoxCollider>();
            }
        }

        public void ApplyTerrainStyling()
        {
            EnsureComponents();
            if (_tileRenderer != null)
            {
                Material terrainMat = MaterialUtils.GetTerrainMaterial(tileType);
                _tileRenderer.sharedMaterial = terrainMat;
            }
        }

        public void HighlightAsPath(PathTileState state)
        {
            if (!IsPassable) return;
            Color pathColor = new Color(0.15f, 0.75f, 1f, 1f); // Vibrant Royal Cyan-Blue
            switch (state)
            {
                case PathTileState.ReachableSafe:
                    pathColor = new Color(0.15f, 0.75f, 1f, 1f); // Vibrant Royal Cyan-Blue
                    break;
                case PathTileState.ReachableCombat:
                    pathColor = new Color(1.0f, 0.2f, 0.2f, 1f); // Crimson Flame Red
                    break;
                case PathTileState.OutOfRange:
                    pathColor = new Color(0.45f, 0.48f, 0.55f, 1f); // Neutral Dim Slate
                    break;
            }

            EnsureComponents();
            if (_tileRenderer != null)
            {
                MaterialPropertyBlock block = new MaterialPropertyBlock();
                _tileRenderer.GetPropertyBlock(block);
                block.SetColor("_BaseColor", pathColor);
                block.SetColor("_Color", pathColor);
                _tileRenderer.SetPropertyBlock(block);
            }
        }

        public void HighlightAsPath(bool inRange)
        {
            HighlightAsPath(inRange ? PathTileState.ReachableSafe : PathTileState.OutOfRange);
        }

        public void HighlightHover(bool isValid)
        {
            if (!IsPassable) return;
            Color hoverColor = isValid ? new Color(0.2f, 0.85f, 1f, 1f) : new Color(1f, 0.25f, 0.25f, 1f);
            
            EnsureComponents();
            if (_tileRenderer != null)
            {
                MaterialPropertyBlock block = new MaterialPropertyBlock();
                _tileRenderer.GetPropertyBlock(block);
                block.SetColor("_BaseColor", hoverColor);
                block.SetColor("_Color", hoverColor);
                _tileRenderer.SetPropertyBlock(block);
            }
        }

        public void SetFogState(TileFogState state)
        {
            _fogState = state;
            EnsureComponents();
            if (_tileRenderer != null)
            {
                MaterialPropertyBlock block = new MaterialPropertyBlock();
                _tileRenderer.GetPropertyBlock(block);

                Color tint = state switch
                {
                    TileFogState.Unexplored => new Color(0.02f, 0.02f, 0.03f, 1f),
                    TileFogState.Explored => new Color(0.85f, 0.85f, 0.88f, 1f),
                    _ => Color.white
                };

                block.SetColor("_BaseColor", tint);
                block.SetColor("_Color", tint);
                _tileRenderer.SetPropertyBlock(block);
            }
        }

        public void ResetHighlight()
        {
            ApplyTerrainStyling();
            SetFogState(_fogState);
        }
    }
}
