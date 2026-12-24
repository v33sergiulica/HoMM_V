using UnityEngine;
using UnityEngine.Rendering;
using TMPro;
using HommClone.World;

namespace HommClone.Grid
{
    /// <summary>
    /// Represents an individual square tile on the battlefield.
    /// Manages grid coordinates and 4-layer tactical visual overlays (Base Grid, Primary Range,
    /// Concentric Secondary Inspected Range, and Hover/Path/Attack Focus) via MaterialPropertyBlock.
    /// </summary>
    public class Tile : MonoBehaviour
    {
        public const float ArenaGroundSurfaceY = 0.50f;
        private const float BaseBorderWorldY = 0.502f;
        private const float PrimaryRangeWorldY = 0.505f;
        private const float SecondaryRangeWorldY = 0.508f;
        private const float FocusOverlayWorldY = 0.511f;
        private const float FireWorldY = 0.514f;
        private const float CloudWorldY = 0.516f;
        private const float MineSize = 0.8f;

        private const float BaseBorderScale = 0.995f;
        private const float PrimaryRangeScale = 0.965f;
        private const float SecondaryRangeScale = 0.845f;
        private const float FocusCellScale = 0.93f;
        private const float FocusPathStepScale = 0.68f;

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
        private Renderer _secondaryRangeRenderer;
        private Renderer _focusRenderer;
        private Renderer _fireRenderer;
        private Renderer _cloudRenderer;
        private GameObject _mine;

        private MaterialPropertyBlock _highlightPropBlock;
        private MaterialPropertyBlock _secondaryPropBlock;
        private MaterialPropertyBlock _focusPropBlock;
        private MaterialPropertyBlock _firePropBlock;
        private MaterialPropertyBlock _cloudPropBlock;

        private static Texture2D _sharedGridBorderTexture;
        private static Texture2D _sharedPrimaryFrameTexture;
        private static Texture2D _sharedSecondaryFrameTexture;
        private static Texture2D _sharedFocusFrameTexture;

        private static Material _sharedGridBorderMaterial;
        private static Material _sharedHighlightMaterial;
        private static Material _sharedSecondaryRangeMaterial;
        private static Material _sharedFocusMaterial;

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
                if (_secondaryRangeRenderer != null)
                {
                    _secondaryRangeRenderer.enabled = false;
                }
                if (_focusRenderer != null)
                {
                    _focusRenderer.enabled = false;
                }
            }
            else
            {
                if (_borderRenderer != null) _borderRenderer.enabled = false;
                if (_highlightRenderer != null) _highlightRenderer.enabled = false;
                if (_secondaryRangeRenderer != null) _secondaryRangeRenderer.enabled = false;
                if (_focusRenderer != null) _focusRenderer.enabled = false;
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
        /// Sets the color of the tile's renderer or Layer 1 continuous-ground bordered overlay
        /// (used by Deployment zones, Spell targeting, and legacy callers).
        /// </summary>
        public void SetColor(Color color)
        {
            if (_useContinuousGround)
            {
                // Preserve crisp HoMM V bordered readability since border/fill alpha ratio is baked in the texture
                Color frameTint = new Color(color.r, color.g, color.b, Mathf.Clamp(color.a * 1.85f, 0.78f, 1.0f));
                SetPrimaryRangeHighlight(frameTint);
                return;
            }

            if (tileRenderer != null)
            {
                tileRenderer.material.color = color;
            }
        }

        /// <summary>
        /// Layer 1: Highlights this cell with the crisp outer bordered frame + soft translucent fill.
        /// </summary>
        public void SetPrimaryRangeHighlight(Color color)
        {
            if (!_useContinuousGround)
            {
                if (tileRenderer != null) tileRenderer.material.color = color;
                return;
            }

            Renderer overlay = EnsureHighlightOverlay();
            ApplyLayerTint(overlay, ref _highlightPropBlock, color);
        }

        /// <summary>
        /// Clears Layer 1 primary range highlight without affecting Layer 2 or Layer 3.
        /// </summary>
        public void ClearPrimaryRangeHighlight()
        {
            if (_highlightRenderer != null)
            {
                _highlightRenderer.enabled = false;
            }
        }

        /// <summary>
        /// Layer 2: Highlights this cell with a concentric inset bordered frame + subtle tint
        /// (designed for secondary inspected/hovered troop range without erasing Layer 1).
        /// </summary>
        public void SetSecondaryRangeHighlight(Color color)
        {
            if (!_useContinuousGround)
            {
                if (tileRenderer != null) tileRenderer.material.color = color;
                return;
            }

            Renderer overlay = EnsureSecondaryRangeOverlay();
            ApplyLayerTint(overlay, ref _secondaryPropBlock, color);
        }

        /// <summary>
        /// Clears Layer 2 secondary inspected range highlight without affecting Layer 1 or Layer 3.
        /// </summary>
        public void ClearSecondaryRangeHighlight()
        {
            if (_secondaryRangeRenderer != null)
            {
                _secondaryRangeRenderer.enabled = false;
            }
        }

        /// <summary>
        /// Layer 3: Highlights this cell with a bold tactical frame for hover destination,
        /// path steps (compact 0.68 scale when isPathStep is true), or attack targets.
        /// </summary>
        public void SetFocusHighlight(Color color, bool isPathStep = false)
        {
            if (!_useContinuousGround)
            {
                if (tileRenderer != null) tileRenderer.material.color = color;
                return;
            }

            Renderer overlay = EnsureFocusOverlay();
            if (overlay != null)
            {
                float targetScale = isPathStep ? FocusPathStepScale : FocusCellScale;
                overlay.transform.localScale = new Vector3(targetScale, targetScale, 1f);
            }
            ApplyLayerTint(overlay, ref _focusPropBlock, color);
        }

        /// <summary>
        /// Clears Layer 3 hover/path/attack focus highlight without affecting Layer 1 or Layer 2.
        /// </summary>
        public void ClearFocusHighlight()
        {
            if (_focusRenderer != null)
            {
                _focusRenderer.enabled = false;
            }
        }

        /// <summary>
        /// Marks a tile that burns whoever ends its turn on it. Not a highlight: it stays until the fire goes out.
        /// </summary>
        public void SetBurning(bool isBurning)
        {
            if (!isBurning)
            {
                if (_fireRenderer != null) _fireRenderer.enabled = false;
                return;
            }
            if (_fireRenderer == null)
            {
                GameObject quad = CreateOverlayQuad("TileFireQuad", FireWorldY, FocusPathStepScale, GetSharedFocusMaterial());
                _fireRenderer = quad.GetComponent<MeshRenderer>();
            }
            ApplyLayerTint(_fireRenderer, ref _firePropBlock, new Color(1f, 0.38f, 0.05f, 0.95f));
        }

        /// <summary>
        /// Marks a tile under a thundercloud, which stays until the cloud is gone.
        /// </summary>
        public void SetClouded(bool isClouded)
        {
            if (!isClouded)
            {
                if (_cloudRenderer != null) _cloudRenderer.enabled = false;
                return;
            }
            if (_cloudRenderer == null)
            {
                GameObject quad = CreateOverlayQuad("TileCloudQuad", CloudWorldY, FocusPathStepScale, GetSharedFocusMaterial());
                _cloudRenderer = quad.GetComponent<MeshRenderer>();
            }
            ApplyLayerTint(_cloudRenderer, ref _cloudPropBlock, new Color(0.38f, 0.48f, 0.95f, 0.9f));
        }

        /// <summary>
        /// Shows a mine to the player who laid it, until it goes off.
        /// </summary>
        public void SetMined(bool isMined)
        {
            if (_mine != null) _mine.SetActive(isMined);
            else if (isMined)
            {
                _mine = Creatures.ProceduralCreatureVisualBuilder.BuildMine(transform);
                _mine.transform.position = new Vector3(transform.position.x, ArenaGroundSurfaceY, transform.position.z);
                Vector3 scale = transform.lossyScale; // Tiles may be flattened cubes
                _mine.transform.localScale = new Vector3(MineSize / scale.x, MineSize / scale.y, MineSize / scale.z);
            }
        }

        /// <summary>
        /// Resets all active tactical highlight layers (Layers 1, 2, and 3) in O(1) while keeping
        /// the subtle base grid border intact on non-obstacle tiles.
        /// </summary>
        public void ResetColor()
        {
            if (_useContinuousGround)
            {
                if (_highlightRenderer != null) _highlightRenderer.enabled = false;
                if (_secondaryRangeRenderer != null) _secondaryRangeRenderer.enabled = false;
                if (_focusRenderer != null) _focusRenderer.enabled = false;
                return;
            }

            if (tileRenderer != null)
            {
                tileRenderer.material.color = _baseColor;
            }
        }

        private static void ApplyLayerTint(Renderer overlay, ref MaterialPropertyBlock propBlock, Color color)
        {
            if (overlay == null) return;

            if (propBlock == null) propBlock = new MaterialPropertyBlock();
            overlay.GetPropertyBlock(propBlock);
            propBlock.SetColor("_BaseColor", color);
            propBlock.SetColor("_Color", color);
            overlay.SetPropertyBlock(propBlock);
            overlay.enabled = true;
        }

        private Renderer EnsureGridBorderOverlay()
        {
            if (_borderRenderer != null) return _borderRenderer;

            GameObject quad = CreateOverlayQuad("GridCellBorderQuad", BaseBorderWorldY, BaseBorderScale, GetSharedGridBorderMaterial());
            _borderRenderer = quad.GetComponent<MeshRenderer>();
            return _borderRenderer;
        }

        private Renderer EnsureHighlightOverlay()
        {
            if (_highlightRenderer != null) return _highlightRenderer;

            GameObject quad = CreateOverlayQuad("TilePrimaryRangeQuad", PrimaryRangeWorldY, PrimaryRangeScale, GetSharedHighlightMaterial());
            _highlightRenderer = quad.GetComponent<MeshRenderer>();
            if (_highlightRenderer != null)
            {
                _highlightRenderer.enabled = false;
            }
            return _highlightRenderer;
        }

        private Renderer EnsureSecondaryRangeOverlay()
        {
            if (_secondaryRangeRenderer != null) return _secondaryRangeRenderer;

            GameObject quad = CreateOverlayQuad("TileSecondaryRangeQuad", SecondaryRangeWorldY, SecondaryRangeScale, GetSharedSecondaryRangeMaterial());
            _secondaryRangeRenderer = quad.GetComponent<MeshRenderer>();
            if (_secondaryRangeRenderer != null)
            {
                _secondaryRangeRenderer.enabled = false;
            }
            return _secondaryRangeRenderer;
        }

        private Renderer EnsureFocusOverlay()
        {
            if (_focusRenderer != null) return _focusRenderer;

            GameObject quad = CreateOverlayQuad("TileFocusQuad", FocusOverlayWorldY, FocusCellScale, GetSharedFocusMaterial());
            _focusRenderer = quad.GetComponent<MeshRenderer>();
            if (_focusRenderer != null)
            {
                _focusRenderer.enabled = false;
            }
            return _focusRenderer;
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

        private static Texture2D BuildCellFrameTexture(
            string texName,
            int size,
            int borderPx,
            Color32 borderColor,
            Color32 fillColor,
            int cornerAccentPx = 0)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = texName,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color32[] pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                int dy = Mathf.Min(y, size - 1 - y);
                for (int x = 0; x < size; x++)
                {
                    int dx = Mathf.Min(x, size - 1 - x);
                    bool isBorder = (dx < borderPx || dy < borderPx);
                    bool isCornerAccent = cornerAccentPx > 0 &&
                                          ((dx < cornerAccentPx && dy < borderPx + 2) ||
                                           (dy < cornerAccentPx && dx < borderPx + 2));

                    pixels[y * size + x] = (isBorder || isCornerAccent) ? borderColor : fillColor;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return tex;
        }

        private static Material GetSharedGridBorderMaterial()
        {
            if (_sharedGridBorderMaterial != null) return _sharedGridBorderMaterial;

            if (_sharedGridBorderTexture == null)
            {
                _sharedGridBorderTexture = BuildCellFrameTexture(
                    "Tex_BattleGridBorder_Base",
                    size: 64,
                    borderPx: 1,
                    borderColor: new Color32(235, 228, 205, 30),
                    fillColor: new Color32(255, 255, 255, 0)
                );
            }

            _sharedGridBorderMaterial = MaterialUtils.CreateURPTransparentUnlitMaterial(
                "Mat_BattleGrid_CellBorder",
                Color.white,
                _sharedGridBorderTexture,
                renderQueue: 3035
            );
            return _sharedGridBorderMaterial;
        }

        private static Material GetSharedHighlightMaterial()
        {
            if (_sharedHighlightMaterial != null) return _sharedHighlightMaterial;

            if (_sharedPrimaryFrameTexture == null)
            {
                _sharedPrimaryFrameTexture = BuildCellFrameTexture(
                    "Tex_BattleGrid_PrimaryFrame",
                    size: 64,
                    borderPx: 3,
                    borderColor: new Color32(255, 255, 255, 240),
                    fillColor: new Color32(255, 255, 255, 41)
                );
            }

            _sharedHighlightMaterial = MaterialUtils.CreateURPTransparentUnlitMaterial(
                "Mat_BattleGrid_PrimaryRange",
                Color.white,
                _sharedPrimaryFrameTexture,
                renderQueue: 3045
            );
            return _sharedHighlightMaterial;
        }

        private static Material GetSharedSecondaryRangeMaterial()
        {
            if (_sharedSecondaryRangeMaterial != null) return _sharedSecondaryRangeMaterial;

            if (_sharedSecondaryFrameTexture == null)
            {
                _sharedSecondaryFrameTexture = BuildCellFrameTexture(
                    "Tex_BattleGrid_SecondaryFrame",
                    size: 64,
                    borderPx: 3,
                    borderColor: new Color32(255, 255, 255, 242),
                    fillColor: new Color32(255, 255, 255, 28)
                );
            }

            _sharedSecondaryRangeMaterial = MaterialUtils.CreateURPTransparentUnlitMaterial(
                "Mat_BattleGrid_SecondaryRange",
                Color.white,
                _sharedSecondaryFrameTexture,
                renderQueue: 3052
            );
            return _sharedSecondaryRangeMaterial;
        }

        private static Material GetSharedFocusMaterial()
        {
            if (_sharedFocusMaterial != null) return _sharedFocusMaterial;

            if (_sharedFocusFrameTexture == null)
            {
                _sharedFocusFrameTexture = BuildCellFrameTexture(
                    "Tex_BattleGrid_FocusFrame",
                    size: 64,
                    borderPx: 4,
                    borderColor: new Color32(255, 255, 255, 250),
                    fillColor: new Color32(255, 255, 255, 71),
                    cornerAccentPx: 10
                );
            }

            _sharedFocusMaterial = MaterialUtils.CreateURPTransparentUnlitMaterial(
                "Mat_BattleGrid_FocusOverlay",
                Color.white,
                _sharedFocusFrameTexture,
                renderQueue: 3060
            );
            return _sharedFocusMaterial;
        }
    }
}
