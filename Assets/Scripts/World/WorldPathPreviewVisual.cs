using System.Collections.Generic;
using HommClone.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace HommClone.World
{
    /// <summary>
    /// The tile where the hero spends a night on a long path.
    /// </summary>
    public readonly struct PathDayEnd
    {
        public readonly Vector2Int Tile;
        public readonly int Day;

        public PathDayEnd(Vector2Int tile, int day)
        {
            Tile = tile;
            Day = day;
        }
    }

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
        private Material _dotMaterial;
        private readonly List<Transform> _dayMarkers = new List<Transform>();
        private int _shownDayMarkers;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private static readonly Color SafeColor = new Color(0.35f, 0.85f, 1.00f, 0.95f);
        private static readonly Color CombatColor = new Color(1.00f, 0.25f, 0.20f, 0.95f);
        private static readonly Color OutOfRangeColor = new Color(0.72f, 0.75f, 0.80f, 0.70f);
        private static readonly Color InteractGoldColor = new Color(1.00f, 0.82f, 0.22f, 0.95f);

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
            if (_dotMaterial != null) Destroy(_dotMaterial);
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

            Material mat = GetDotMaterial();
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
            HideDaysFrom(0);
        }

        /// <summary>
        /// A glowing spot; the colour comes from each marker.
        /// </summary>
        private Material GetDotMaterial()
        {
            if (_dotMaterial != null) return _dotMaterial;
            var painter = new ShapePainter(128);
            painter.Fill(p => ShapePainter.Circle(p, 0f, 0f, 0.56f), new Color(1f, 1f, 1f, 0.55f), 0f, 0.75f);
            painter.Fill(p => ShapePainter.Circle(p, 0f, 0f, 0.36f), Color.white, 0f, 0.14f);
            _dotMaterial = MaterialUtils.CreateURPTransparentUnlitMaterial("Mat_WorldPathDot", Color.white, painter.ToSprite().texture);
            return _dotMaterial;
        }

        // --- Days ---

        /// <summary>
        /// Marks where the hero spends each night, and the day of arrival. Nothing is marked on a path for one day.
        /// </summary>
        public void ShowDays(WorldGridManager grid, List<PathDayEnd> ends, Vector2Int target, int arrivalDay)
        {
            int count = 0;
            if (grid != null && arrivalDay > 1)
            {
                foreach (PathDayEnd end in ends) PlaceDay(count++, grid.GridToWorldPosition(end.Tile), end.Day, 0.75f, false);
                PlaceDay(count++, grid.GridToWorldPosition(target), arrivalDay, 1.5f, true);
            }
            HideDaysFrom(count);
            _shownDayMarkers = count;
        }

        private void HideDaysFrom(int first)
        {
            for (int i = first; i < _dayMarkers.Count; i++) _dayMarkers[i].gameObject.SetActive(false);
            _shownDayMarkers = Mathf.Min(_shownDayMarkers, first);
        }

        private void PlaceDay(int index, Vector3 position, int day, float height, bool isArrival)
        {
            if (index == _dayMarkers.Count) _dayMarkers.Add(CreateDayMarker(index));
            Transform marker = _dayMarkers[index];
            marker.position = new Vector3(position.x, MarkerWorldY + height, position.z);
            marker.localScale = Vector3.one * (isArrival ? 0.62f : 0.48f);
            marker.GetComponentInChildren<TextMeshPro>(true).text = day.ToString();
            marker.gameObject.SetActive(true);
        }

        private Transform CreateDayMarker(int index)
        {
            var marker = new GameObject($"PathDay_{index}");
            marker.transform.SetParent(transform, false);
            var disc = marker.AddComponent<SpriteRenderer>();
            disc.sprite = CommandWheelArt.DayMarker;
            disc.sortingOrder = 20;

            var textObject = new GameObject("Day");
            textObject.transform.SetParent(marker.transform, false);
            textObject.transform.localPosition = new Vector3(0f, 0f, -0.01f);
            var text = textObject.AddComponent<TextMeshPro>();
            text.rectTransform.sizeDelta = Vector2.one;
            text.fontSize = 6.2f;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.color = Color.white;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.sortingOrder = 21;
            return marker.transform;
        }

        private void LateUpdate()
        {
            if (_shownDayMarkers == 0 || Camera.main == null) return;
            Quaternion facing = Camera.main.transform.rotation;
            for (int i = 0; i < _shownDayMarkers; i++) _dayMarkers[i].rotation = facing;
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
