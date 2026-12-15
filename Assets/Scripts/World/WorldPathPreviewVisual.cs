using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HommClone.World
{
    /// <summary>
    /// Pooled path preview marker renderer using a single shared Quad mesh and MaterialPropertyBlock.
    /// Replaces per-tile WorldTile.PathHighlightQuad GameObjects so large maps incur zero per-tile overhead.
    /// </summary>
    public class WorldPathPreviewVisual : MonoBehaviour
    {
        public static WorldPathPreviewVisual Instance { get; private set; }

        private const float MarkerWorldY = WorldTerrainVisuals.WalkableGroundY + 0.015f;

        private readonly List<MeshRenderer> _pool = new List<MeshRenderer>(64);
        private int _activeCount = 0;
        private Mesh _sharedQuadMesh;
        private MaterialPropertyBlock _sharedPropBlock;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private static readonly Color SafeColor = new Color(0.15f, 0.75f, 1.00f, 0.58f);
        private static readonly Color CombatColor = new Color(1.00f, 0.20f, 0.20f, 0.64f);
        private static readonly Color OutOfRangeColor = new Color(0.45f, 0.48f, 0.55f, 0.54f);
        private static readonly Color InteractGoldColor = new Color(1.00f, 0.82f, 0.22f, 0.72f);

        public static WorldPathPreviewVisual GetOrCreate(Transform parent = null)
        {
            if (Instance != null) return Instance;

            var existing = FindFirstObjectByType<WorldPathPreviewVisual>();
            if (existing != null)
            {
                Instance = existing;
                return Instance;
            }

            GameObject root = new GameObject("[WORLD_PATH_PREVIEW]");
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
            }
            Instance = root.AddComponent<WorldPathPreviewVisual>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _sharedPropBlock = new MaterialPropertyBlock();
            EnsureQuadMesh();
        }

        private void OnDestroy()
        {
            if (_sharedQuadMesh != null)
            {
                if (Application.isPlaying) Destroy(_sharedQuadMesh);
                else DestroyImmediate(_sharedQuadMesh);
                _sharedQuadMesh = null;
            }
            _pool.Clear();
            _activeCount = 0;

            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void ShowPath(WorldGridManager grid, List<Vector2Int> path, List<PathTileState> states)
        {
            ShowPath(grid, path, states, null, false, true);
        }

        public void ShowPath(
            WorldGridManager grid,
            List<Vector2Int> path,
            List<PathTileState> states,
            Vector2Int? interactionTarget,
            bool interactionIsCombat,
            bool interactionInRange)
        {
            bool hasSteps = path != null && states != null && path.Count > 1;
            bool hasInteractMarker = interactionTarget.HasValue && grid != null && grid.IsValidGridPosition(interactionTarget.Value);
            if (grid == null || (!hasSteps && !hasInteractMarker))
            {
                Clear();
                return;
            }

            EnsureQuadMesh();
            if (_sharedPropBlock == null) _sharedPropBlock = new MaterialPropertyBlock();

            Material mat = MaterialUtils.GetPathHighlightMaterial();
            float tileSize = grid.TileSize;
            int stepCount = hasSteps ? Mathf.Min(path.Count - 1, states.Count) : 0;
            int totalMarkers = stepCount + (hasInteractMarker ? 1 : 0);
            EnsurePoolCapacity(totalMarkers, mat);

            for (int i = 0; i < stepCount; i++)
            {
                MeshRenderer mr = _pool[i];
                if (mr == null) continue;

                Vector2Int pos = path[i + 1];
                Vector3 worldPos = grid.GridToWorldPosition(pos);
                worldPos.y = MarkerWorldY;

                Transform t = mr.transform;
                t.position = worldPos;
                float sizeFactor = (i == stepCount - 1 && !hasInteractMarker) ? 0.78f : 0.64f;
                float s = tileSize * sizeFactor;
                t.localScale = new Vector3(s, s, 1f);

                Color c = ResolveStateColor(states[i]);
                _sharedPropBlock.Clear();
                _sharedPropBlock.SetColor(BaseColorId, c);
                _sharedPropBlock.SetColor(ColorId, c);
                mr.SetPropertyBlock(_sharedPropBlock);
                mr.enabled = true;
            }

            if (hasInteractMarker)
            {
                MeshRenderer mr = _pool[stepCount];
                if (mr != null)
                {
                    Vector3 worldPos = grid.GridToWorldPosition(interactionTarget.Value);
                    worldPos.y = MarkerWorldY + 0.004f;

                    Transform t = mr.transform;
                    t.position = worldPos;
                    float s = tileSize * 0.84f;
                    t.localScale = new Vector3(s, s, 1f);

                    Color c = !interactionInRange
                        ? OutOfRangeColor
                        : (interactionIsCombat ? CombatColor : InteractGoldColor);
                    _sharedPropBlock.Clear();
                    _sharedPropBlock.SetColor(BaseColorId, c);
                    _sharedPropBlock.SetColor(ColorId, c);
                    mr.SetPropertyBlock(_sharedPropBlock);
                    mr.enabled = true;
                }
            }

            for (int i = totalMarkers; i < _activeCount; i++)
            {
                if (i < _pool.Count && _pool[i] != null)
                {
                    _pool[i].enabled = false;
                }
            }

            _activeCount = totalMarkers;
        }

        public void Clear()
        {
            for (int i = 0; i < _activeCount && i < _pool.Count; i++)
            {
                if (_pool[i] != null)
                {
                    _pool[i].enabled = false;
                }
            }
            _activeCount = 0;
        }

        private void EnsurePoolCapacity(int required, Material mat)
        {
            while (_pool.Count < required)
            {
                GameObject marker = new GameObject($"PathMarker_{_pool.Count}");
                marker.transform.SetParent(transform, false);
                marker.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

                MeshFilter mf = marker.AddComponent<MeshFilter>();
                mf.sharedMesh = _sharedQuadMesh;

                MeshRenderer mr = marker.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.enabled = false;

                _pool.Add(mr);
            }
        }

        private void EnsureQuadMesh()
        {
            if (_sharedQuadMesh != null) return;

            _sharedQuadMesh = new Mesh { name = "Mesh_PooledPathMarkerQuad" };
            _sharedQuadMesh.vertices = new Vector3[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f)
            };
            _sharedQuadMesh.normals = new Vector3[]
            {
                -Vector3.forward, -Vector3.forward, -Vector3.forward, -Vector3.forward
            };
            _sharedQuadMesh.uv = new Vector2[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0f)
            };
            _sharedQuadMesh.triangles = new int[] { 0, 1, 2, 0, 2, 3 };
            _sharedQuadMesh.RecalculateBounds();
        }

        private static Color ResolveStateColor(PathTileState state)
        {
            switch (state)
            {
                case PathTileState.ReachableCombat: return CombatColor;
                case PathTileState.OutOfRange: return OutOfRangeColor;
                default: return SafeColor;
            }
        }
    }
}
