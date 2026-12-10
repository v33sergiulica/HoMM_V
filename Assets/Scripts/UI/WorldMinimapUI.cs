using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using HommClone.Towns;
using HommClone.World;

namespace HommClone.UI
{
    /// <summary>
    /// Ornate HoMM V-style bottom-left World Map Minimap:
    /// - Live terrain + Fog of War texture (Unexplored #050507, Explored 45%, Visible 100%)
    /// - Crisp hero, town, and mine pips (enemy heroes strictly only when Visible)
    /// - Live tilted cream-white camera frustum quadrilateral clipped inside a RectMask2D
    /// - Left-click and drag panning of the WorldCameraController focal point
    /// </summary>
    public class WorldMinimapUI : MonoBehaviour
    {
        public static WorldMinimapUI Instance { get; private set; }

        public const float MinimapOffsetX = 14f;
        public const float MinimapOffsetY = 14f;
        public const float MinimapSize = 210f;
        private const float FrameInset = 10f; // 190x190 inner viewport
        private const int PixelsPerTile = 4;

        private GameObject _canvasObj;
        private RectTransform _canvasRect;
        private GameObject _clusterRoot;
        private RectTransform _mapViewportRect;
        private RawImage _mapRawImage;
        private MinimapViewportBoxGraphic _frustumBox;
        private MinimapPointerHandler _pointerHandler;

        private Texture2D _minimapTexture;
        private Color32[] _pixelBuffer;
        private int _texGridWidth = -1;
        private int _texGridHeight = -1;

        private WorldGridManager _gridManager;
        private WorldFogOfWarManager _subscribedFog;
        private WorldCameraController _cameraController;
        private bool _dirty = true;
        private float _movingRefreshTimer = 0f;

        public RectTransform ClusterRootRect => _clusterRoot != null ? _clusterRoot.GetComponent<RectTransform>() : null;
        public RectTransform HudCanvasRect => _canvasRect;

        public static WorldMinimapUI GetOrCreateInstance()
        {
            if (Instance != null) return Instance;

            var existing = FindFirstObjectByType<WorldMinimapUI>();
            if (existing != null)
            {
                Instance = existing;
                return Instance;
            }

            GameObject obj = new GameObject("WorldMinimapUI");
            Instance = obj.AddComponent<WorldMinimapUI>();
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
            BuildUI();
        }

        private void OnDestroy()
        {
            UnsubscribeFog();
            if (_cameraController != null)
            {
                _cameraController.SetExternalUiDragActive(false);
            }
            if (_minimapTexture != null)
            {
                if (Application.isPlaying) Destroy(_minimapTexture);
                else DestroyImmediate(_minimapTexture);
                _minimapTexture = null;
            }
            _pixelBuffer = null;

            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void RequestRefresh()
        {
            _dirty = true;
        }

        private void BuildUI()
        {
            if (_canvasObj != null) return;

            _canvasObj = new GameObject("WorldBottomLeftHudCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvasObj.transform.SetParent(transform, false);

            Canvas canvas = _canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 25;

            MedievalUITheme.ConfigureCanvasScaler(_canvasObj.GetComponent<CanvasScaler>());
            _canvasRect = _canvasObj.GetComponent<RectTransform>();

            // Shared bottom-left cluster root (hides cleanly whenever any modal is open)
            _clusterRoot = new GameObject("BottomLeftHudCluster", typeof(RectTransform));
            _clusterRoot.transform.SetParent(_canvasObj.transform, false);
            RectTransform cr = _clusterRoot.GetComponent<RectTransform>();
            cr.anchorMin = Vector2.zero;
            cr.anchorMax = Vector2.one;
            cr.offsetMin = Vector2.zero;
            cr.offsetMax = Vector2.zero;

            // Ornate Minimap Frame (210x210 at offsetMin 14,14)
            GameObject frameObj = new GameObject("MinimapOrnateFrame", typeof(RectTransform), typeof(Image), typeof(Shadow));
            frameObj.transform.SetParent(_clusterRoot.transform, false);
            RectTransform frameRect = frameObj.GetComponent<RectTransform>();
            frameRect.anchorMin = Vector2.zero;
            frameRect.anchorMax = Vector2.zero;
            frameRect.pivot = Vector2.zero;
            frameRect.anchoredPosition = new Vector2(MinimapOffsetX, MinimapOffsetY);
            frameRect.sizeDelta = new Vector2(MinimapSize, MinimapSize);

            Image frameImg = frameObj.GetComponent<Image>();
            frameImg.sprite = MedievalUITheme.MinimapFrameSprite;
            frameImg.type = Image.Type.Sliced;
            frameImg.color = Color.white;
            frameImg.raycastTarget = true;

            Shadow frameShadow = frameObj.GetComponent<Shadow>();
            frameShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            frameShadow.effectDistance = new Vector2(4f, -5f);

            Outline frameOutline = frameObj.AddComponent<Outline>();
            frameOutline.effectColor = MedievalUITheme.BronzeDark;
            frameOutline.effectDistance = new Vector2(1.5f, -1.5f);

            // Inner 190x190 Viewport with RectMask2D (Guard 2: clips camera frustum trapezoid cleanly inside ornate frame)
            GameObject viewportObj = new GameObject("MinimapViewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
            viewportObj.transform.SetParent(frameObj.transform, false);
            _mapViewportRect = viewportObj.GetComponent<RectTransform>();
            _mapViewportRect.anchorMin = Vector2.zero;
            _mapViewportRect.anchorMax = Vector2.one;
            _mapViewportRect.offsetMin = new Vector2(FrameInset, FrameInset);
            _mapViewportRect.offsetMax = new Vector2(-FrameInset, -FrameInset);

            Image vpBg = viewportObj.GetComponent<Image>();
            vpBg.color = new Color(0.020f, 0.020f, 0.027f, 1f); // #050507
            vpBg.raycastTarget = true;

            _pointerHandler = viewportObj.AddComponent<MinimapPointerHandler>();
            _pointerHandler.Initialize(this, _mapViewportRect);

            // Live Terrain + FoW Texture RawImage
            GameObject mapImgObj = new GameObject("MinimapTexture", typeof(RectTransform), typeof(RawImage));
            mapImgObj.transform.SetParent(viewportObj.transform, false);
            RectTransform mapImgRect = mapImgObj.GetComponent<RectTransform>();
            mapImgRect.anchorMin = Vector2.zero;
            mapImgRect.anchorMax = Vector2.one;
            mapImgRect.offsetMin = Vector2.zero;
            mapImgRect.offsetMax = Vector2.zero;

            _mapRawImage = mapImgObj.GetComponent<RawImage>();
            _mapRawImage.color = Color.white;
            _mapRawImage.raycastTarget = false;

            // Live Camera Viewport Frustum Box (clipped by RectMask2D)
            GameObject boxObj = new GameObject("MinimapCameraFrustum", typeof(RectTransform), typeof(CanvasRenderer), typeof(MinimapViewportBoxGraphic));
            boxObj.transform.SetParent(viewportObj.transform, false);
            RectTransform boxRect = boxObj.GetComponent<RectTransform>();
            boxRect.anchorMin = Vector2.zero;
            boxRect.anchorMax = Vector2.one;
            boxRect.offsetMin = Vector2.zero;
            boxRect.offsetMax = Vector2.zero;

            _frustumBox = boxObj.GetComponent<MinimapViewportBoxGraphic>();
            _frustumBox.color = new Color(0.96f, 0.94f, 0.88f, 0.92f); // Crisp bright cream-white
            _frustumBox.raycastTarget = false;
        }

        private void LateUpdate()
        {
            bool modalOpen = MedievalUITheme.IsAnyModalOpen();
            if (_clusterRoot != null && _clusterRoot.activeSelf == modalOpen)
            {
                _clusterRoot.SetActive(!modalOpen);
                if (modalOpen && _cameraController != null)
                {
                    _cameraController.SetExternalUiDragActive(false);
                }
            }
            if (modalOpen) return;

            EnsureFogSubscription();

            if (_gridManager == null) _gridManager = FindFirstObjectByType<WorldGridManager>();
            if (_gridManager == null || _gridManager.Width <= 0 || _gridManager.Height <= 0) return;

            if (_texGridWidth != _gridManager.Width || _texGridHeight != _gridManager.Height)
            {
                _dirty = true;
            }

            // Gently refresh pips while any hero is moving so the friendly hero dot glides smoothly
            var mapMgr = WorldMapManager.Instance;
            var activeHero = mapMgr != null ? mapMgr.GetActiveWorldHero() : null;
            if (activeHero != null && activeHero.IsMoving)
            {
                _movingRefreshTimer += Time.deltaTime;
                if (_movingRefreshTimer >= 0.12f)
                {
                    _movingRefreshTimer = 0f;
                    _dirty = true;
                }
            }
            else
            {
                _movingRefreshTimer = 0f;
            }

            if (_dirty)
            {
                _dirty = false;
                RebuildMinimapTexture();
            }

            UpdateCameraFrustumBox();
        }

        private void EnsureFogSubscription()
        {
            var fog = WorldFogOfWarManager.Instance;
            if (fog != null && fog != _subscribedFog)
            {
                UnsubscribeFog();
                _subscribedFog = fog;
                _subscribedFog.OnFogOfWarRefreshed += HandleFogRefreshed;
                _dirty = true;
            }
        }

        private void UnsubscribeFog()
        {
            if (_subscribedFog != null)
            {
                _subscribedFog.OnFogOfWarRefreshed -= HandleFogRefreshed;
                _subscribedFog = null;
            }
        }

        private void HandleFogRefreshed()
        {
            _dirty = true;
        }

        private void RebuildMinimapTexture()
        {
            if (_gridManager == null) return;
            int w = _gridManager.Width;
            int h = _gridManager.Height;
            if (w <= 0 || h <= 0) return;

            int texW = w * PixelsPerTile;
            int texH = h * PixelsPerTile;

            if (_minimapTexture == null || _texGridWidth != w || _texGridHeight != h)
            {
                if (_minimapTexture != null)
                {
                    if (Application.isPlaying) Destroy(_minimapTexture);
                    else DestroyImmediate(_minimapTexture);
                }

                _texGridWidth = w;
                _texGridHeight = h;
                _minimapTexture = new Texture2D(texW, texH, TextureFormat.RGBA32, mipChain: false)
                {
                    name = "Tex_WorldMinimap_Live",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                _pixelBuffer = new Color32[texW * texH];
                if (_mapRawImage != null)
                {
                    _mapRawImage.texture = _minimapTexture;
                }
            }

            var fog = WorldFogOfWarManager.Instance;
            Color32 unexploredCol = new Color32(5, 5, 7, 255); // #050507

            for (int x = 0; x < w; x++)
            {
                for (int y = 0; y < h; y++)
                {
                    Vector2Int pos = new Vector2Int(x, y);
                    TileFogState fogState = fog != null ? fog.GetTileFogState(pos) : TileFogState.Visible;

                    Color32 col;
                    if (fogState == TileFogState.Unexplored)
                    {
                        col = unexploredCol;
                    }
                    else
                    {
                        WorldTile tile = _gridManager.GetTileAt(pos);
                        WorldTileType tType = tile != null ? tile.TileType : WorldTileType.Grass;
                        Color32 baseCol = GetTerrainMinimapColor(tType);
                        if (fogState == TileFogState.Explored)
                        {
                            // ~45% brightness for explored shroud
                            col = new Color32(
                                (byte)(baseCol.r * 0.45f),
                                (byte)(baseCol.g * 0.45f),
                                (byte)(baseCol.b * 0.45f),
                                255
                            );
                        }
                        else
                        {
                            col = baseCol;
                        }
                    }

                    FillTileBlock(x, y, texW, col);
                }
            }

            int localPlayer = GetLocalPlayerIndex();

            // 1. Owned / Explored Mines (2x2 muted accent pips)
            WorldMine[] mines = FindObjectsByType<WorldMine>(FindObjectsSortMode.None);
            for (int i = 0; i < mines.Length; i++)
            {
                WorldMine mine = mines[i];
                if (mine == null) continue;
                TileFogState fs = fog != null ? fog.GetTileFogState(mine.GridPosition) : TileFogState.Visible;
                if (fs == TileFogState.Unexplored) continue;

                Color32 mineCol = mine.OwnerPlayerIndex == localPlayer
                    ? new Color32(110, 195, 245, 255)
                    : (mine.OwnerPlayerIndex > 0 ? new Color32(205, 85, 85, 255) : new Color32(198, 166, 98, 255));
                if (fs == TileFogState.Explored)
                {
                    mineCol = new Color32((byte)(mineCol.r * 0.72f), (byte)(mineCol.g * 0.72f), (byte)(mineCol.b * 0.72f), 255);
                }
                DrawPipCentered(mine.GridPosition, texW, texH, radius: 1, mineCol);
            }

            // 2. Towns (3x3 / 4x4 pips when Explored/Visible or owned)
            WorldTown[] towns = FindObjectsByType<WorldTown>(FindObjectsSortMode.None);
            for (int i = 0; i < towns.Length; i++)
            {
                WorldTown town = towns[i];
                if (town == null) continue;
                TileFogState fs = fog != null ? fog.GetTileFogState(town.GridPosition) : TileFogState.Visible;
                if (town.OwnerPlayerIndex != localPlayer && fs == TileFogState.Unexplored) continue;

                Color32 outerCol;
                Color32 innerCol;
                if (town.OwnerPlayerIndex == localPlayer)
                {
                    outerCol = new Color32(45, 130, 245, 255);  // Royal Blue
                    innerCol = new Color32(248, 215, 112, 255); // Gold core
                }
                else if (town.OwnerPlayerIndex > 0)
                {
                    outerCol = new Color32(215, 48, 48, 255);   // Crimson
                    innerCol = new Color32(255, 165, 150, 255);
                }
                else
                {
                    outerCol = new Color32(160, 165, 175, 255); // Neutral Silver
                    innerCol = new Color32(230, 232, 236, 255);
                }

                DrawPipCentered(town.GridPosition, texW, texH, radius: 2, outerCol);
                DrawPipCentered(town.GridPosition, texW, texH, radius: 1, innerCol);
            }

            // 3. Heroes (Friendly: bright gold/cyan; Enemy: crimson ONLY when Visible)
            WorldHero[] heroes = FindObjectsByType<WorldHero>(FindObjectsSortMode.None);
            for (int i = 0; i < heroes.Length; i++)
            {
                WorldHero hero = heroes[i];
                if (hero == null || !hero.gameObject.activeInHierarchy) continue;
                bool isFriendly = hero.PlayerIndex == localPlayer;
                TileFogState fs = fog != null ? fog.GetTileFogState(hero.GridPosition) : TileFogState.Visible;
                if (!isFriendly && fs != TileFogState.Visible) continue;

                Color32 outerCol = isFriendly ? new Color32(250, 214, 72, 255) : new Color32(235, 38, 42, 255);
                Color32 coreCol  = isFriendly ? new Color32(95, 242, 255, 255) : new Color32(255, 185, 170, 255);

                DrawPipCentered(hero.GridPosition, texW, texH, radius: 2, outerCol);
                DrawPipCentered(hero.GridPosition, texW, texH, radius: 1, coreCol);
            }

            _minimapTexture.SetPixels32(_pixelBuffer);
            _minimapTexture.Apply(updateMipmaps: false, makeNoLongerReadable: false);
        }

        private void FillTileBlock(int gx, int gy, int texW, Color32 col)
        {
            int px0 = gx * PixelsPerTile;
            int py0 = gy * PixelsPerTile;
            for (int dy = 0; dy < PixelsPerTile; dy++)
            {
                int row = (py0 + dy) * texW + px0;
                for (int dx = 0; dx < PixelsPerTile; dx++)
                {
                    _pixelBuffer[row + dx] = col;
                }
            }
        }

        private void DrawPipCentered(Vector2Int gridPos, int texW, int texH, int radius, Color32 col)
        {
            int cx = gridPos.x * PixelsPerTile + (PixelsPerTile / 2);
            int cy = gridPos.y * PixelsPerTile + (PixelsPerTile / 2);
            for (int dy = -radius; dy < radius; dy++)
            {
                int py = cy + dy;
                if (py < 0 || py >= texH) continue;
                int row = py * texW;
                for (int dx = -radius; dx < radius; dx++)
                {
                    int px = cx + dx;
                    if (px < 0 || px >= texW) continue;
                    _pixelBuffer[row + px] = col;
                }
            }
        }

        private static Color32 GetTerrainMinimapColor(WorldTileType type)
        {
            switch (type)
            {
                case WorldTileType.Grass:    return new Color32(76, 122, 46, 255);
                case WorldTileType.Dirt:     return new Color32(104, 83, 61, 255);
                case WorldTileType.Road:     return new Color32(178, 160, 126, 255);
                case WorldTileType.Water:    return new Color32(36, 102, 148, 255);
                case WorldTileType.Mountain: return new Color32(42, 60, 38, 255);
                default:                     return new Color32(76, 122, 46, 255);
            }
        }

        private void UpdateCameraFrustumBox()
        {
            if (_frustumBox == null || _gridManager == null) return;
            if (_cameraController == null) _cameraController = FindFirstObjectByType<WorldCameraController>();
            if (_cameraController == null) return;

            if (_cameraController.TryProjectViewportToGround(out Vector3 bl, out Vector3 tl, out Vector3 tr, out Vector3 br))
            {
                Vector2 uvBL = WorldToMinimapUV(bl);
                Vector2 uvTL = WorldToMinimapUV(tl);
                Vector2 uvTR = WorldToMinimapUV(tr);
                Vector2 uvBR = WorldToMinimapUV(br);
                _frustumBox.SetQuadUVs(uvBL, uvTL, uvTR, uvBR);
            }
        }

        private Vector2 WorldToMinimapUV(Vector3 worldPos)
        {
            float tileSize = _gridManager.TileSize;
            float spanX = _gridManager.Width * tileSize;
            float spanZ = _gridManager.Height * tileSize;
            if (spanX <= 0.001f || spanZ <= 0.001f) return new Vector2(0.5f, 0.5f);

            float minX = -0.5f * tileSize;
            float minZ = -0.5f * tileSize;
            float u = (worldPos.x - minX) / spanX;
            float v = (worldPos.z - minZ) / spanZ;
            return new Vector2(u, v);
        }

        internal void PanCameraToMinimapUV(Vector2 uv)
        {
            if (_gridManager == null) _gridManager = FindFirstObjectByType<WorldGridManager>();
            if (_gridManager == null) return;
            if (_cameraController == null) _cameraController = FindFirstObjectByType<WorldCameraController>();
            if (_cameraController == null) return;

            float tileSize = _gridManager.TileSize;
            float minX = -0.5f * tileSize;
            float minZ = -0.5f * tileSize;
            float worldX = minX + Mathf.Clamp01(uv.x) * (_gridManager.Width * tileSize);
            float worldZ = minZ + Mathf.Clamp01(uv.y) * (_gridManager.Height * tileSize);

            _cameraController.FocusOnWorldPoint(new Vector3(worldX, 0.10f, worldZ), snap: true);
        }

        internal void SetDragging(bool dragging)
        {
            if (_cameraController == null) _cameraController = FindFirstObjectByType<WorldCameraController>();
            _cameraController?.SetExternalUiDragActive(dragging);
        }

        private static int GetLocalPlayerIndex()
        {
            var net = Network.GameNetManager.Instance;
            if (net != null && net.CurrentMode != Network.NetGameMode.Hotseat)
            {
                return net.LocalPlayerIndex > 0 ? net.LocalPlayerIndex : 1;
            }
            var gdm = GameDataManager.Instance;
            int active = gdm != null ? gdm.activePlayerIndex : 1;
            return active > 0 ? active : 1;
        }

        /// <summary>
        /// Click & drag handler for the 190x190 minimap viewport.
        /// </summary>
        private class MinimapPointerHandler : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
        {
            private WorldMinimapUI _owner;
            private RectTransform _rect;
            private bool _isDragging;

            public void Initialize(WorldMinimapUI owner, RectTransform rect)
            {
                _owner = owner;
                _rect = rect;
            }

            public void OnPointerDown(PointerEventData eventData)
            {
                if (eventData.button != PointerEventData.InputButton.Left) return;
                _isDragging = true;
                _owner?.SetDragging(true);
                ForwardPan(eventData);
            }

            public void OnDrag(PointerEventData eventData)
            {
                if (!_isDragging || eventData.button != PointerEventData.InputButton.Left) return;
                ForwardPan(eventData);
            }

            public void OnPointerUp(PointerEventData eventData)
            {
                if (eventData.button != PointerEventData.InputButton.Left) return;
                _isDragging = false;
                _owner?.SetDragging(false);
            }

            private void OnDisable()
            {
                if (_isDragging)
                {
                    _isDragging = false;
                    _owner?.SetDragging(false);
                }
            }

            private void ForwardPan(PointerEventData eventData)
            {
                if (_owner == null || _rect == null) return;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_rect, eventData.position, eventData.pressEventCamera, out Vector2 local))
                {
                    Rect r = _rect.rect;
                    if (r.width > 1f && r.height > 1f)
                    {
                        float u = (local.x - r.xMin) / r.width;
                        float v = (local.y - r.yMin) / r.height;
                        _owner.PanCameraToMinimapUV(new Vector2(u, v));
                    }
                }
            }
        }

        /// <summary>
        /// Draws a crisp 4-edge cream-white quadrilateral (camera frustum footprint on ground)
        /// inside the RectMask2D-clipped minimap viewport.
        /// </summary>
        private class MinimapViewportBoxGraphic : MaskableGraphic
        {
            private Vector2 _uv0;
            private Vector2 _uv1;
            private Vector2 _uv2;
            private Vector2 _uv3;
            private bool _hasQuad;
            private const float LineThickness = 1.9f;

            public void SetQuadUVs(Vector2 bl, Vector2 tl, Vector2 tr, Vector2 br)
            {
                if (_hasQuad
                    && (bl - _uv0).sqrMagnitude < 0.000004f
                    && (tl - _uv1).sqrMagnitude < 0.000004f
                    && (tr - _uv2).sqrMagnitude < 0.000004f
                    && (br - _uv3).sqrMagnitude < 0.000004f)
                {
                    return;
                }

                _uv0 = bl;
                _uv1 = tl;
                _uv2 = tr;
                _uv3 = br;
                _hasQuad = true;
                SetVerticesDirty();
            }

            protected override void OnPopulateMesh(VertexHelper vh)
            {
                vh.Clear();
                if (!_hasQuad) return;

                Rect r = rectTransform.rect;
                Vector2 p0 = new Vector2(Mathf.LerpUnclamped(r.xMin, r.xMax, _uv0.x), Mathf.LerpUnclamped(r.yMin, r.yMax, _uv0.y));
                Vector2 p1 = new Vector2(Mathf.LerpUnclamped(r.xMin, r.xMax, _uv1.x), Mathf.LerpUnclamped(r.yMin, r.yMax, _uv1.y));
                Vector2 p2 = new Vector2(Mathf.LerpUnclamped(r.xMin, r.xMax, _uv2.x), Mathf.LerpUnclamped(r.yMin, r.yMax, _uv2.y));
                Vector2 p3 = new Vector2(Mathf.LerpUnclamped(r.xMin, r.xMax, _uv3.x), Mathf.LerpUnclamped(r.yMin, r.yMax, _uv3.y));

                Color32 c = color;
                AddSegment(vh, p0, p1, LineThickness, c);
                AddSegment(vh, p1, p2, LineThickness, c);
                AddSegment(vh, p2, p3, LineThickness, c);
                AddSegment(vh, p3, p0, LineThickness, c);
            }

            private static void AddSegment(VertexHelper vh, Vector2 a, Vector2 b, float thickness, Color32 col)
            {
                Vector2 dir = b - a;
                float len = dir.magnitude;
                if (len < 0.001f) return;

                Vector2 perp = new Vector2(-dir.y, dir.x) * (thickness * 0.5f / len);
                int idx = vh.currentVertCount;

                vh.AddVert(a - perp, col, Vector2.zero);
                vh.AddVert(a + perp, col, Vector2.zero);
                vh.AddVert(b + perp, col, Vector2.zero);
                vh.AddVert(b - perp, col, Vector2.zero);

                vh.AddTriangle(idx, idx + 1, idx + 2);
                vh.AddTriangle(idx, idx + 2, idx + 3);
            }
        }
    }
}
