using UnityEngine;
using UnityEngine.Rendering;
using TMPro;
using HommClone.World;

namespace HommClone.Grid
{
    /// <summary>
    /// Represents an individual square tile on the battlefield.
    /// Manages grid coordinates and visual styling (coloring, debug labels).
    /// </summary>
    public class Tile : MonoBehaviour
    {
        public const float ArenaGroundSurfaceY = 0.50f;
        private const float BorderOverlayWorldY = 0.503f;
        private const float HighlightOverlayWorldY = 0.506f;

        [Header("Grid Settings")]
        [SerializeField] private Vector2Int gridPosition;
        
        /// <summary>
        /// The 2D grid coordinate where X maps to world X and Y maps to world Z.
        /// </summary>
        public Vector2Int GridPosition => gridPosition;

        [Header("Tile State")]
        [SerializeField] private bool isObstacle = false;
        public bool IsObstacle => isObstacle;

        [Header("Visual Components")]
        [SerializeField] private TextMeshPro coordinateText;
        [SerializeField] private Renderer tileRenderer;
        [SerializeField] private Color coordinateColor = new Color(0.7f, 0.7f, 0.7f, 0.5f); // Semi-transparent faded gray by default

        private Color _baseColor = Color.white;
        private bool _useContinuousGround = false;
        private Renderer _borderRenderer;
        private Renderer _highlightRenderer;
        private MaterialPropertyBlock _highlightPropBlock;

        private static Texture2D _sharedGridBorderTexture;
        private static Material _sharedGridBorderMaterial;
        private static Material _sharedHighlightMaterial;

        private void OnValidate()
        {
            UpdateCoordinateText();
        }

        /// <summary>
        /// Initializer for the tile's grid coordinate.
        /// </summary>
        public void Initialize(Vector2Int position)
        {
            gridPosition = position;
            UpdateCoordinateText();
            
            // Cache base color from the renderer if available (using sharedMaterial to avoid memory leaks in Edit Mode)
            if (tileRenderer != null)
            {
                if (tileRenderer.sharedMaterial != null)
                {
                    _baseColor = tileRenderer.sharedMaterial.color;
                }
            }
            else
            {
                var r = GetComponentInChildren<Renderer>();
                if (r != null)
                {
                    tileRenderer = r;
                    if (r.sharedMaterial != null)
                    {
                        _baseColor = r.sharedMaterial.color;
                    }
                }
            }
        }

        /// <summary>
        /// Updates whether this tile is blocked by a battlefield obstacle.
        /// </summary>
        public void SetObstacle(bool obstacle)
        {
            isObstacle = obstacle;
            if (_useContinuousGround && _borderRenderer != null)
            {
                _borderRenderer.enabled = !isObstacle;
            }
        }

        /// <summary>
        /// Switches this tile to render over the continuous arena ground plane while keeping its BoxCollider intact.
        /// </summary>
        public void SetUseContinuousGround(bool useContinuousGround)
        {
            _useContinuousGround = useContinuousGround;

            if (tileRenderer == null)
            {
                tileRenderer = GetComponent<MeshRenderer>() ?? GetComponentInChildren<Renderer>();
            }

            if (tileRenderer != null)
            {
                tileRenderer.enabled = !_useContinuousGround;
            }

            if (coordinateText != null)
            {
                coordinateText.gameObject.SetActive(!_useContinuousGround);
            }

            if (_useContinuousGround)
            {
                EnsureGridBorderOverlay();
                if (_borderRenderer != null)
                {
                    _borderRenderer.enabled = !isObstacle;
                }
                EnsureHighlightOverlay();
                if (_highlightRenderer != null)
                {
                    _highlightRenderer.enabled = false;
                }
            }
            else
            {
                if (_borderRenderer != null) _borderRenderer.enabled = false;
                if (_highlightRenderer != null) _highlightRenderer.enabled = false;
            }
        }

        /// <summary>
        /// Updates the TextMeshPro debugging text to show (X, Y) coordinates.
        /// </summary>
        public void UpdateCoordinateText()
        {
            if (coordinateText != null)
            {
                coordinateText.text = $"({gridPosition.x}, {gridPosition.y})";
                coordinateText.color = coordinateColor;
            }
        }

        /// <summary>
        /// Sets the color of the tile's renderer or continuous-ground highlight overlay.
        /// </summary>
        public void SetColor(Color color)
        {
            if (_useContinuousGround)
            {
                Renderer overlay = EnsureHighlightOverlay();
                if (overlay != null)
                {
                    if (_highlightPropBlock == null) _highlightPropBlock = new MaterialPropertyBlock();
                    Color overlayColor = new Color(color.r, color.g, color.b, Mathf.Clamp(color.a, 0.28f, 0.62f));
                    overlay.GetPropertyBlock(_highlightPropBlock);
                    _highlightPropBlock.SetColor("_BaseColor", overlayColor);
                    _highlightPropBlock.SetColor("_Color", overlayColor);
                    overlay.SetPropertyBlock(_highlightPropBlock);
                    overlay.enabled = true;
                }
                return;
            }

            if (tileRenderer != null)
            {
                tileRenderer.material.color = color;
            }
        }

        /// <summary>
        /// Resets the tile's color back to its original base color.
        /// </summary>
        public void ResetColor()
        {
            if (_useContinuousGround)
            {
                if (_highlightRenderer != null)
                {
                    _highlightRenderer.enabled = false;
                }
                return;
            }

            if (tileRenderer != null)
            {
                tileRenderer.material.color = _baseColor;
            }
        }

        private Renderer EnsureGridBorderOverlay()
        {
            if (_borderRenderer != null) return _borderRenderer;

            GameObject quad = CreateOverlayQuad("GridCellBorderQuad", BorderOverlayWorldY, 0.99f, GetSharedGridBorderMaterial());
            _borderRenderer = quad.GetComponent<MeshRenderer>();
            return _borderRenderer;
        }

        private Renderer EnsureHighlightOverlay()
        {
            if (_highlightRenderer != null) return _highlightRenderer;

            GameObject quad = CreateOverlayQuad("TileHighlightQuad", HighlightOverlayWorldY, 0.90f, GetSharedHighlightMaterial());
            _highlightRenderer = quad.GetComponent<MeshRenderer>();
            if (_highlightRenderer != null)
            {
                _highlightRenderer.enabled = false;
            }
            return _highlightRenderer;
        }

        private GameObject CreateOverlayQuad(string quadName, float worldY, float scaleXY, Material sharedMat)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = quadName;
            quad.layer = 2; // Ignore Raycast

            Collider col = quad.GetComponent<Collider>();
            if (col != null)
            {
                col.enabled = false;
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }

            quad.transform.SetParent(transform, false);
            float sy = Mathf.Abs(transform.lossyScale.y) > 0.001f ? transform.lossyScale.y : 1f;
            float localY = (worldY - transform.position.y) / sy;
            quad.transform.localPosition = new Vector3(0f, localY, 0f);
            quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            quad.transform.localScale = new Vector3(scaleXY, scaleXY, 1f);

            MeshRenderer mr = quad.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = sharedMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            return quad;
        }

        private static Material GetSharedGridBorderMaterial()
        {
            if (_sharedGridBorderMaterial != null) return _sharedGridBorderMaterial;

            if (_sharedGridBorderTexture == null)
            {
                const int size = 32;
                const int borderPx = 1;
                Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
                {
                    name = "Tex_BattleGridBorder",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };

                Color32 clear = new Color32(255, 255, 255, 0);
                Color32 edge = new Color32(238, 228, 198, 64);
                Color32[] pixels = new Color32[size * size];

                for (int y = 0; y < size; y++)
                {
                    bool isYEdge = (y < borderPx || y >= size - borderPx);
                    for (int x = 0; x < size; x++)
                    {
                        bool isXEdge = (x < borderPx || x >= size - borderPx);
                        pixels[y * size + x] = (isXEdge || isYEdge) ? edge : clear;
                    }
                }

                tex.SetPixels32(pixels);
                tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
                _sharedGridBorderTexture = tex;
            }

            _sharedGridBorderMaterial = MaterialUtils.CreateURPTransparentUnlitMaterial(
                "Mat_BattleGrid_CellBorder",
                Color.white,
                _sharedGridBorderTexture,
                renderQueue: 3040
            );
            return _sharedGridBorderMaterial;
        }

        private static Material GetSharedHighlightMaterial()
        {
            if (_sharedHighlightMaterial != null) return _sharedHighlightMaterial;

            _sharedHighlightMaterial = MaterialUtils.CreateURPTransparentUnlitMaterial(
                "Mat_BattleGrid_TileHighlight",
                new Color(0.2f, 0.6f, 1f, 0.45f),
                mainTex: null,
                renderQueue: 3050
            );
            return _sharedHighlightMaterial;
        }
    }
}
