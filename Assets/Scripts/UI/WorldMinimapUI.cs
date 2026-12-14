using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using HommClone.Towns;
using HommClone.World;

namespace HommClone.UI
{
    /// <summary>
    /// Ornate HoMM V-style bottom-left World Map Minimap optimized for 72x72..176x176+ maps:
    /// - 1 px/tile terrain + Fog of War texture with incremental dirty-rect GPU uploads
    /// - Resolution-independent crisp UI markers for Towns, Heroes, and Mines (never sub-pixel alias)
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

        private GameObject _canvasObj;
        private RectTransform _canvasRect;
        private GameObject _clusterRoot;
        private RectTransform _mapViewportRect;
        private RawImage _mapRawImage;
        private RectTransform _markersRoot;
        private MinimapViewportBoxGraphic _frustumBox;
        private MinimapPointerHandler _pointerHandler;

        private Texture2D _minimapTexture;
        private Color32[] _pixelBuffer;
        private Color32[] _dirtyBlockBuffer;
        private int _texGridWidth = -1;
        private int _texGridHeight = -1;

        private readonly List<MarkerVisual> _markerPool = new List<MarkerVisual>(64);
        private int _activeMarkerCount = 0;

        private WorldGridManager _gridManager;
        private WorldFogOfWarManager _subscribedFog;
        private WorldCameraController _cameraController;

        private bool _fullTextureDirty = true;
        private bool _hasPendingDirtyRect = false;
        private int _pendingMinX, _pendingMinY, _pendingMaxX, _pendingMaxY;
        private bool _markersDirty = true;
        private int _lastRegistryVersion = -1;
        private float _movingMarkerTimer = 0f;

        private struct MarkerVisual
        {
            public GameObject root;
            public RectTransform rect;
            public Image outerImg;
            public Image innerImg;
        }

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
            _dirtyBlockBuffer = null;
            _markerPool.Clear();
            _activeMarkerCount = 0;

            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void RequestRefresh()
        {
            _fullTextureDirty = true;
            _markersDirty = true;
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

            // Inner 190x190 Viewport with RectMask2D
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

            // Live 1px/tile Terrain + FoW Texture RawImage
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

            // Resolution-independent UI markers overlay (Towns, Mines, Heroes)
            GameObject markersObj = new GameObject("MinimapMarkersLayer", typeof(RectTransform));
            markersObj.transform.SetParent(viewportObj.transform, false);
            _markersRoot = markersObj.GetComponent<RectTransform>();
            _markersRoot.anchorMin = Vector2.zero;
            _markersRoot.anchorMax = Vector2.one;
            _markersRoot.offsetMin = Vector2.zero;
            _markersRoot.offsetMax = Vector2.zero;

            // Live Camera Viewport Frustum Box (clipped by RectMask2D)
            GameObject boxObj = new GameObject("MinimapCameraFrustum", typeof(RectTransform), typeof(CanvasRenderer), typeof(MinimapViewportBoxGraphic));
            boxObj.transform.SetParent(viewportObj.transform, false);
            RectTransform boxRect = boxObj.GetComponent<RectTransform>();
            boxRect.anchorMin = Vector2.zero;
            boxRect.anchorMax = Vector2.one;
            boxRect.offsetMin = Vector2.zero;
            boxRect.offsetMax = Vector2.zero;

            _frustumBox = boxObj.GetComponent<MinimapViewportBoxGraphic>();
            _frustumBox.color = new Color(0.96f, 0.94f, 0.88f, 0.92f);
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
                _fullTextureDirty = true;
                _markersDirty = true;
            }

            var reg = WorldEntityRegistry.Instance;
            if (reg != null && reg.Version != _lastRegistryVersion)
            {
                _lastRegistryVersion = reg.Version;
                _markersDirty = true;
            }

            var mapMgr = WorldMapManager.Instance;
            var activeHero = mapMgr != null ? mapMgr.GetActiveWorldHero() : null;
            if (activeHero != null && activeHero.IsMoving)
            {
                _movingMarkerTimer += Time.deltaTime;
                if (_movingMarkerTimer >= 0.05f)
                {
                    _movingMarkerTimer = 0f;
                    _markersDirty = true;
                }
            }
            else
            {
                _movingMarkerTimer = 0f;
            }

            if (_fullTextureDirty)
            {
                _fullTextureDirty = false;
                _hasPendingDirtyRect = false;
                RebuildMinimapTextureRect(0, 0, _gridManager.Width - 1, _gridManager.Height - 1, forceFull: true);
                _markersDirty = true;
            }
            else if (_hasPendingDirtyRect)
            {
                _hasPendingDirtyRect = false;
                RebuildMinimapTextureRect(_pendingMinX, _pendingMinY, _pendingMaxX, _pendingMaxY, forceFull: false);
                _markersDirty = true;
            }

            if (_markersDirty)
            {
                _markersDirty = false;
                RefreshMinimapMarkers();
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
                _subscribedFog.OnFogOfWarDirtyRect += HandleFogDirtyRect;
                _fullTextureDirty = true;
                _markersDirty = true;
            }
        }

        private void UnsubscribeFog()
        {
            if (_subscribedFog != null)
            {
                _subscribedFog.OnFogOfWarRefreshed -= HandleFogRefreshed;
                _subscribedFog.OnFogOfWarDirtyRect -= HandleFogDirtyRect;
                _subscribedFog = null;
            }
        }

        private void HandleFogRefreshed()
        {
            _fullTextureDirty = true;
            _markersDirty = true;
        }

        private void HandleFogDirtyRect(int minX, int minY, int maxX, int maxY)
        {
            if (_fullTextureDirty) return;
            if (!_hasPendingDirtyRect)
            {
                _hasPendingDirtyRect = true;
                _pendingMinX = minX;
                _pendingMinY = minY;
                _pendingMaxX = maxX;
                _pendingMaxY = maxY;
            }
            else
            {
                if (minX < _pendingMinX) _pendingMinX = minX;
                if (minY < _pendingMinY) _pendingMinY = minY;
                if (maxX > _pendingMaxX) _pendingMaxX = maxX;
                if (maxY > _pendingMaxY) _pendingMaxY = maxY;
            }
            _markersDirty = true;
        }

        private void RebuildMinimapTextureRect(int minX, int minY, int maxX, int maxY, bool forceFull)
        {
            if (_gridManager == null) return;
            int w = _gridManager.Width;
            int h = _gridManager.Height;
            if (w <= 0 || h <= 0) return;

            bool newlyAllocated = false;
            if (_minimapTexture == null || _texGridWidth != w || _texGridHeight != h)
            {
                if (_minimapTexture != null)
                {
                    if (Application.isPlaying) Destroy(_minimapTexture);
                    else DestroyImmediate(_minimapTexture);
                }

                _texGridWidth = w;
                _texGridHeight = h;
                _minimapTexture = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
                {
                    name = "Tex_WorldMinimap_Live",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                _pixelBuffer = new Color32[w * h];
                if (_mapRawImage != null)
                {
                    _mapRawImage.texture = _minimapTexture;
                }
                newlyAllocated = true;
            }

            var fog = WorldFogOfWarManager.Instance;
            bool fogEnabled = fog != null && fog.EnableFogOfWar;
            bool[] exploredFlat = fogEnabled ? fog.GetActiveExploredFlatGrid(w, h) : null;
            Color32 unexploredCol = new Color32(5, 5, 7, 255); // #050507

            bool doFull = forceFull || newlyAllocated || (minX <= 0 && minY <= 0 && maxX >= w - 1 && maxY >= h - 1);
            if (doFull)
            {
                for (int y = 0; y < h; y++)
                {
                    int row = y * w;
                    for (int x = 0; x < w; x++)
                    {
                        int idx = row + x;
                        if (fogEnabled && exploredFlat != null && !exploredFlat[idx])
                        {
                            _pixelBuffer[idx] = unexploredCol;
                        }
                        else
                        {
                            _pixelBuffer[idx] = GetTerrainMinimapColor(_gridManager.GetTileType(x, y));
                        }
                    }
                }

                _minimapTexture.SetPixels32(_pixelBuffer);
                _minimapTexture.Apply(updateMipmaps: false, makeNoLongerReadable: false);
                return;
            }

            minX = Mathf.Clamp(minX, 0, w - 1);
            minY = Mathf.Clamp(minY, 0, h - 1);
            maxX = Mathf.Clamp(maxX, 0, w - 1);
            maxY = Mathf.Clamp(maxY, 0, h - 1);

            int bw = maxX - minX + 1;
            int bh = maxY - minY + 1;
            int blockLen = bw * bh;
            if (_dirtyBlockBuffer == null || _dirtyBlockBuffer.Length != blockLen)
            {
                _dirtyBlockBuffer = new Color32[blockLen];
            }

            for (int by = 0; by < bh; by++)
            {
                int y = minY + by;
                int row = y * w;
                int outRow = by * bw;
                for (int bx = 0; bx < bw; bx++)
                {
                    int x = minX + bx;
                    int idx = row + x;
                    Color32 col = (fogEnabled && exploredFlat != null && !exploredFlat[idx])
                        ? unexploredCol
                        : GetTerrainMinimapColor(_gridManager.GetTileType(x, y));

                    _pixelBuffer[idx] = col;
                    _dirtyBlockBuffer[outRow + bx] = col;
                }
            }

            _minimapTexture.SetPixels32(minX, minY, bw, bh, _dirtyBlockBuffer);
            _minimapTexture.Apply(updateMipmaps: false, makeNoLongerReadable: false);
        }

        private void RefreshMinimapMarkers()
        {
            if (_markersRoot == null || _gridManager == null) return;
            int w = _gridManager.Width;
            int h = _gridManager.Height;
            if (w <= 0 || h <= 0) return;

            var fog = WorldFogOfWarManager.Instance;
            int localPlayer = GetLocalPlayerIndex();
            var reg = WorldEntityRegistry.GetOrCreateInstance();
            reg.EnsureSceneSyncedOnce();

            int used = 0;

            // 1. Explored Mines (crisp 5x5 px pips)
            var mines = reg.Mines;
            for (int i = 0; i < mines.Count; i++)
            {
                WorldMine mine = mines[i];
                if (mine == null) continue;
                TileFogState fs = fog != null ? fog.GetTileFogState(mine.GridPosition) : TileFogState.Visible;
                if (fs == TileFogState.Unexplored) continue;

                Color outerCol = mine.OwnerPlayerIndex == localPlayer
                    ? new Color(0.24f, 0.62f, 0.96f, 1f)
                    : (mine.OwnerPlayerIndex > 0 ? new Color(0.84f, 0.25f, 0.25f, 1f) : new Color(0.78f, 0.65f, 0.36f, 1f));
                Color innerCol = Color.Lerp(outerCol, Color.white, 0.35f);

                Vector2 uv = GridToMinimapUV(mine.GridPosition, w, h);
                SetMarker(used++, uv, sizePx: 5f, outerCol, innerCol);
            }

            // 2. Towns (crisp 9x9 px markers)
            var towns = reg.Towns;
            for (int i = 0; i < towns.Count; i++)
            {
                WorldTown town = towns[i];
                if (town == null) continue;
                TileFogState fs = fog != null ? fog.GetTileFogState(town.GridPosition) : TileFogState.Visible;
                if (town.OwnerPlayerIndex != localPlayer && fs == TileFogState.Unexplored) continue;

                Color outerCol;
                Color innerCol;
                if (town.OwnerPlayerIndex == localPlayer)
                {
                    outerCol = new Color(0.18f, 0.51f, 0.96f, 1f);
                    innerCol = new Color(0.97f, 0.84f, 0.44f, 1f);
                }
                else if (town.OwnerPlayerIndex > 0)
                {
                    outerCol = new Color(0.84f, 0.19f, 0.19f, 1f);
                    innerCol = new Color(1.00f, 0.65f, 0.59f, 1f);
                }
                else
                {
                    outerCol = new Color(0.63f, 0.65f, 0.69f, 1f);
                    innerCol = new Color(0.90f, 0.91f, 0.93f, 1f);
                }

                Vector2 uv = GridToMinimapUV(town.GridPosition, w, h);
                SetMarker(used++, uv, sizePx: 9f, outerCol, innerCol);
            }

            // 3. Heroes (crisp 8x8 px markers; enemy strictly only when Visible)
            var heroes = reg.Heroes;
            for (int i = 0; i < heroes.Count; i++)
            {
                WorldHero hero = heroes[i];
                if (hero == null || !hero.gameObject.activeInHierarchy) continue;
                bool isFriendly = hero.PlayerIndex == localPlayer;
                TileFogState fs = fog != null ? fog.GetTileFogState(hero.GridPosition) : TileFogState.Visible;
                if (!isFriendly && fs != TileFogState.Visible) continue;

                Color outerCol = isFriendly ? new Color(0.98f, 0.84f, 0.28f, 1f) : new Color(0.92f, 0.15f, 0.16f, 1f);
                Color innerCol = isFriendly ? new Color(0.37f, 0.95f, 1.00f, 1f) : new Color(1.00f, 0.73f, 0.67f, 1f);

                Vector2 uv = WorldToMinimapUV(hero.transform.position);
                SetMarker(used++, uv, sizePx: 8f, outerCol, innerCol);
            }

            for (int i = used; i < _activeMarkerCount && i < _markerPool.Count; i++)
            {
                if (_markerPool[i].root != null)
                {
                    _markerPool[i].root.SetActive(false);
                }
            }
            _activeMarkerCount = used;
        }

        private void SetMarker(int index, Vector2 uv, float sizePx, Color outerColor, Color innerColor)
        {
            while (_markerPool.Count <= index)
            {
                GameObject mObj = new GameObject($"MinimapPip_{_markerPool.Count}", typeof(RectTransform), typeof(Image));
                mObj.transform.SetParent(_markersRoot, false);
                RectTransform mr = mObj.GetComponent<RectTransform>();
                mr.pivot = new Vector2(0.5f, 0.5f);

                Image outerImg = mObj.GetComponent<Image>();
                outerImg.raycastTarget = false;

                GameObject coreObj = new GameObject("Core", typeof(RectTransform), typeof(Image));
                coreObj.transform.SetParent(mObj.transform, false);
                RectTransform coreRect = coreObj.GetComponent<RectTransform>();
                coreRect.anchorMin = new Vector2(0.22f, 0.22f);
                coreRect.anchorMax = new Vector2(0.78f, 0.78f);
                coreRect.offsetMin = Vector2.zero;
                coreRect.offsetMax = Vector2.zero;

                Image innerImg = coreObj.GetComponent<Image>();
                innerImg.raycastTarget = false;

                _markerPool.Add(new MarkerVisual
                {
                    root = mObj,
                    rect = mr,
                    outerImg = outerImg,
                    innerImg = innerImg
                });
            }

            MarkerVisual mv = _markerPool[index];
            if (!mv.root.activeSelf) mv.root.SetActive(true);

            Vector2 clamped = new Vector2(Mathf.Clamp01(uv.x), Mathf.Clamp01(uv.y));
            mv.rect.anchorMin = clamped;
            mv.rect.anchorMax = clamped;
            mv.rect.anchoredPosition = Vector2.zero;
            mv.rect.sizeDelta = new Vector2(sizePx, sizePx);
            mv.outerImg.color = outerColor;
            mv.innerImg.color = innerColor;
        }

        private static Vector2 GridToMinimapUV(Vector2Int pos, int width, int height)
        {
            return new Vector2((pos.x + 0.5f) / width, (pos.y + 0.5f) / height);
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
