using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using HommClone.World;
using HommClone.UI;

namespace HommClone.Towns.UI
{
    /// <summary>
    /// Left-Half Full-Height HoMM V Weathered Parchment Building Tree (43% screen width, 5x6 icon-only grid
    /// with progressive in-place Creature Dwelling upgrades, chunky downward arrows, responsive viewport fit,
    /// and clamped floating dark-iron hover tooltip).
    /// </summary>
    public class TownBuildingTreeUI : MonoBehaviour
    {
        public static TownBuildingTreeUI Instance { get; private set; }

        private GameObject _panelObj;
        private RectTransform _wellViewportRect;
        private RectTransform _treeContainer;
        private TextMeshProUGUI _townLevelText;
        private TextMeshProUGUI _buildLimitText;

        // Floating Dark-Framed Hover Tooltip (matches top of ref_homm5_town_tree.jpg)
        private GameObject _tooltipObj;
        private RectTransform _tooltipRect;
        private TextMeshProUGUI _tooltipTitleText;
        private TextMeshProUGUI _tooltipDescText;
        private Transform _tooltipCostsRow;
        private TextMeshProUGUI _tooltipReqText;
        private TextMeshProUGUI _tooltipStatusText;

        private TownData _currentTown;
        private readonly List<GameObject> _spawnedNodeObjects = new List<GameObject>();
        private readonly List<GameObject> _spawnedTooltipCosts = new List<GameObject>();
        private bool _isVisible = false;
        private Vector2 _lastWellSize = Vector2.zero;

        public bool IsVisible => _isVisible;

        private struct GridSlotEntry
        {
            public int col;
            public int row;
            public TownBuildingDefinition displayBuilding;
            public TownBuildingDefinition baseBuilding;
            public List<TownBuildingDefinition> chain;
            public bool isDwellingSlot;
            public bool isMageGuildSlot;
            public int builtSteps;
            public int totalSteps;
            public bool baseBuilt;
            public bool fullyBuilt;
        }

        public static TownBuildingTreeUI GetOrCreateInstance(Transform parentCanvasTransform = null)
        {
            if (Instance == null)
            {
                var existing = FindFirstObjectByType<TownBuildingTreeUI>();
                if (existing != null)
                {
                    Instance = existing;
                }
                else
                {
                    GameObject obj = new GameObject("TownBuildingTreeUI", typeof(RectTransform));
                    if (parentCanvasTransform != null) obj.transform.SetParent(parentCanvasTransform, false);
                    RectTransform rt = obj.GetComponent<RectTransform>();
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                    Instance = obj.AddComponent<TownBuildingTreeUI>();
                }
            }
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
            Hide();
        }

        private void Update()
        {
            if (!_isVisible || _wellViewportRect == null || _currentTown == null) return;
            Vector2 curSize = _wellViewportRect.rect.size;
            if (curSize.x > 10f && curSize.y > 10f && (Mathf.Abs(curSize.x - _lastWellSize.x) > 2f || Mathf.Abs(curSize.y - _lastWellSize.y) > 2f))
            {
                RefreshTree();
            }
        }

        private void BuildUI()
        {
            if (_panelObj != null) return;

            Canvas parentCanvas = GetComponentInParent<Canvas>();
            if (parentCanvas != null)
            {
                var scaler = parentCanvas.GetComponent<CanvasScaler>();
                if (scaler != null) MedievalUITheme.ConfigureCanvasScaler(scaler);
            }

            if (!TryGetComponent<RectTransform>(out RectTransform selfRect))
            {
                selfRect = gameObject.AddComponent<RectTransform>();
            }
            selfRect.localScale = Vector3.one;
            selfRect.anchorMin = Vector2.zero;
            selfRect.anchorMax = Vector2.one;
            selfRect.offsetMin = Vector2.zero;
            selfRect.offsetMax = Vector2.zero;

            // Strict Left-Half Full-Height Weathered Parchment Scroll (43% width, bottom edge to top header bar)
            // Leaves right 57% of screen open for Town view and Bottom-Right Town Action Panel.
            _panelObj = new GameObject("ParchmentScrollPanel", typeof(RectTransform), typeof(Image), typeof(Shadow));
            _panelObj.transform.SetParent(transform, false);

            RectTransform pRect = _panelObj.GetComponent<RectTransform>();
            pRect.anchorMin = new Vector2(0f, 0f);
            pRect.anchorMax = new Vector2(0.43f, 1f);
            pRect.pivot = new Vector2(0f, 0.5f);
            // The page reaches past the panel on every side
            pRect.offsetMin = new Vector2(ParchmentArt.Overhang + 6f, ParchmentArt.Overhang + 4f);
            pRect.offsetMax = new Vector2(ParchmentArt.Overhang * 0.5f, -56f - ParchmentArt.Overhang);

            MedievalUITheme.ApplyParchmentPanel(_panelObj.GetComponent<Image>(), rolledScroll: true);

            Shadow pShadow = _panelObj.GetComponent<Shadow>();
            pShadow.effectColor = new Color(0f, 0f, 0f, 0.78f);
            pShadow.effectDistance = new Vector2(6f, -8f);

            // 1. Compact Parchment Header Strip (48px tall)
            GameObject topBarObj = new GameObject("TopHeaderStrip", typeof(RectTransform));
            topBarObj.transform.SetParent(_panelObj.transform, false);
            RectTransform tbRect = topBarObj.GetComponent<RectTransform>();
            tbRect.anchorMin = new Vector2(0f, 1f);
            tbRect.anchorMax = new Vector2(1f, 1f);
            tbRect.pivot = new Vector2(0.5f, 1f);
            tbRect.sizeDelta = new Vector2(0f, 48f);
            tbRect.anchoredPosition = new Vector2(0f, -8f);

            GameObject titleObj = new GameObject("TownLevelTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(topBarObj.transform, false);
            RectTransform tRect = titleObj.GetComponent<RectTransform>();
            tRect.anchorMin = new Vector2(0f, 0f);
            tRect.anchorMax = new Vector2(0.54f, 1f);
            tRect.offsetMin = new Vector2(22f, 0f);
            tRect.offsetMax = Vector2.zero;

            _townLevelText = titleObj.GetComponent<TextMeshProUGUI>();
            _townLevelText.fontSize = 20f;
            _townLevelText.fontStyle = FontStyles.Bold;
            _townLevelText.alignment = TextAlignmentOptions.MidlineLeft;
            _townLevelText.color = MedievalUITheme.InkDark;
            _townLevelText.text = "Town Level: 1";
            _townLevelText.raycastTarget = false;

            // Construction Availability Pill Badge
            GameObject limitPill = new GameObject("BuildLimitPill", typeof(RectTransform), typeof(Image));
            limitPill.transform.SetParent(topBarObj.transform, false);
            RectTransform lpRect = limitPill.GetComponent<RectTransform>();
            lpRect.anchorMin = new Vector2(1f, 0.5f);
            lpRect.anchorMax = new Vector2(1f, 0.5f);
            lpRect.pivot = new Vector2(1f, 0.5f);
            lpRect.anchoredPosition = new Vector2(-60f, 0f);
            lpRect.sizeDelta = new Vector2(226f, 28f);
            MedievalUITheme.ApplyIronPanel(limitPill.GetComponent<Image>());

            GameObject limitObj = new GameObject("BuildLimitText", typeof(RectTransform), typeof(TextMeshProUGUI));
            limitObj.transform.SetParent(limitPill.transform, false);
            RectTransform lRect = limitObj.GetComponent<RectTransform>();
            lRect.anchorMin = Vector2.zero;
            lRect.anchorMax = Vector2.one;
            lRect.offsetMin = new Vector2(8f, 0f);
            lRect.offsetMax = new Vector2(-8f, 0f);

            _buildLimitText = limitObj.GetComponent<TextMeshProUGUI>();
            _buildLimitText.fontSize = 11.5f;
            _buildLimitText.alignment = TextAlignmentOptions.Center;
            _buildLimitText.color = MedievalUITheme.EmeraldBright;
            _buildLimitText.text = "1 Construction Available";
            _buildLimitText.raycastTarget = false;

            // Crimson Wax-Seal Close Button
            GameObject closeBtnObj = new GameObject("CloseBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            closeBtnObj.transform.SetParent(topBarObj.transform, false);
            RectTransform cRect = closeBtnObj.GetComponent<RectTransform>();
            cRect.anchorMin = new Vector2(1f, 0.5f);
            cRect.anchorMax = new Vector2(1f, 0.5f);
            cRect.pivot = new Vector2(1f, 0.5f);
            cRect.sizeDelta = new Vector2(34f, 34f);
            cRect.anchoredPosition = new Vector2(-18f, 0f);

            Button closeBtn = closeBtnObj.GetComponent<Button>();
            MedievalUITheme.ApplyCloseButton(closeBtn);
            closeBtn.onClick.AddListener(Hide);

            // 2. Full-Height Recessed Dark Inner Well with RectMask2D + ScrollRect safety
            GameObject scrollObj = new GameObject("TreeScrollWell", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollObj.transform.SetParent(_panelObj.transform, false);
            RectTransform sRect = scrollObj.GetComponent<RectTransform>();
            sRect.anchorMin = Vector2.zero;
            sRect.anchorMax = Vector2.one;
            sRect.offsetMin = new Vector2(18f, 16f);
            sRect.offsetMax = new Vector2(-18f, -58f);

            MedievalUITheme.ApplyInnerWell(scrollObj.GetComponent<Image>());

            ScrollRect scrollRect = scrollObj.GetComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 28f;

            GameObject viewportObj = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewportObj.transform.SetParent(scrollObj.transform, false);
            _wellViewportRect = viewportObj.GetComponent<RectTransform>();
            _wellViewportRect.anchorMin = Vector2.zero;
            _wellViewportRect.anchorMax = Vector2.one;
            _wellViewportRect.offsetMin = new Vector2(4f, 4f);
            _wellViewportRect.offsetMax = new Vector2(-4f, -4f);
            scrollRect.viewport = _wellViewportRect;

            GameObject contentObj = new GameObject("Content", typeof(RectTransform));
            contentObj.transform.SetParent(viewportObj.transform, false);
            _treeContainer = contentObj.GetComponent<RectTransform>();
            _treeContainer.anchorMin = new Vector2(0.5f, 1f);
            _treeContainer.anchorMax = new Vector2(0.5f, 1f);
            _treeContainer.pivot = new Vector2(0.5f, 1f);
            _treeContainer.sizeDelta = new Vector2(766f, 926f);
            _treeContainer.anchoredPosition = Vector2.zero;
            scrollRect.content = _treeContainer;

            // 3. Floating Dark-Iron/Bronze Hover Tooltip Card
            BuildFloatingTooltip();
        }

        private void BuildFloatingTooltip()
        {
            _tooltipObj = new GameObject("BuildingHoverTooltip", typeof(RectTransform), typeof(Image), typeof(Shadow), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            _tooltipObj.transform.SetParent(transform, false);

            _tooltipRect = _tooltipObj.GetComponent<RectTransform>();
            _tooltipRect.anchorMin = new Vector2(0.5f, 0.5f);
            _tooltipRect.anchorMax = new Vector2(0.5f, 0.5f);
            _tooltipRect.pivot = new Vector2(0.5f, 0f);
            _tooltipRect.sizeDelta = new Vector2(368f, 170f);

            Image bg = _tooltipObj.GetComponent<Image>();
            MedievalUITheme.ApplyIronPanel(bg);
            bg.raycastTarget = false;

            Shadow sh = _tooltipObj.GetComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(4f, -6f);

            VerticalLayoutGroup vlg = _tooltipObj.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(16, 16, 12, 12);
            vlg.spacing = 6f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter fitter = _tooltipObj.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _tooltipTitleText = CreateTooltipText(_tooltipObj.transform, "Title", 16f, FontStyles.Bold, MedievalUITheme.GoldHighlight, TextAlignmentOptions.Center);
            _tooltipDescText  = CreateTooltipText(_tooltipObj.transform, "Desc", 12.5f, FontStyles.Normal, MedievalUITheme.IvoryLight, TextAlignmentOptions.Center);

            GameObject costsRowObj = new GameObject("CostsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            costsRowObj.transform.SetParent(_tooltipObj.transform, false);
            var hlg = costsRowObj.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            var cle = costsRowObj.GetComponent<LayoutElement>();
            cle.minHeight = 26f;
            cle.preferredHeight = 26f;
            _tooltipCostsRow = costsRowObj.transform;

            _tooltipReqText    = CreateTooltipText(_tooltipObj.transform, "Reqs", 11.5f, FontStyles.Normal, MedievalUITheme.IvoryMuted, TextAlignmentOptions.Center);
            _tooltipStatusText = CreateTooltipText(_tooltipObj.transform, "Status", 12.5f, FontStyles.Bold, MedievalUITheme.EmeraldBright, TextAlignmentOptions.Center);

            _tooltipObj.SetActive(false);
        }

        private static TextMeshProUGUI CreateTooltipText(Transform parent, string name, float fontSize, FontStyles style, Color color, TextAlignmentOptions align)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.transform.SetParent(parent, false);
            var txt = obj.GetComponent<TextMeshProUGUI>();
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = align;
            txt.textWrappingMode = TextWrappingModes.Normal;
            txt.raycastTarget = false;
            return txt;
        }

        public void Show(TownData town)
        {
            if (TownRecruitmentUI.Instance != null && TownRecruitmentUI.Instance.IsOpen)
            {
                TownRecruitmentUI.Instance.Hide();
            }

            _currentTown = town;
            _panelObj.SetActive(true);
            _isVisible = true;
            HideTooltip();
            Canvas.ForceUpdateCanvases();
            RefreshTree();
            TownScreenUI.Instance?.UpdateCenterEmblemVisibility();
        }

        public void Hide()
        {
            HideTooltip();
            if (_panelObj != null) _panelObj.SetActive(false);
            _isVisible = false;
            TownScreenUI.Instance?.UpdateCenterEmblemVisibility();
        }

        public void Toggle(TownData town)
        {
            if (_isVisible) Hide();
            else Show(town);
        }

        public void RefreshTree()
        {
            if (_currentTown == null) return;

            int currentTownLevel = _currentTown.GetTownLevel();
            string safeTownName = MedievalUITheme.SanitizeAscii(_currentTown.townName);
            _townLevelText.text = $"Town Level: <b>{currentTownLevel}</b>  <size=72%><color={MedievalUITheme.HexInkSoft}>({safeTownName})</color></size>";

            if (_currentTown.hasBuiltToday)
            {
                _buildLimitText.text = $"<color={MedievalUITheme.HexCrimson}><b>1/1 Built Today</b></color>";
            }
            else
            {
                _buildLimitText.text = $"<color={MedievalUITheme.HexEmerald}><b>1 Construction Available</b></color>";
            }

            for (int i = 0; i < _spawnedNodeObjects.Count; i++)
            {
                if (_spawnedNodeObjects[i] != null) Destroy(_spawnedNodeObjects[i]);
            }
            _spawnedNodeObjects.Clear();

            var buildingTree = TownBuildingDatabase.GetBuildingTreeForFaction(_currentTown.faction);
            if (buildingTree == null) return;

            var gdm = GameDataManager.GetOrCreateInstance();
            int townOwner = _currentTown != null ? _currentTown.ownerPlayerIndex : 1;
            var playerRes = gdm?.GetResourcesForPlayer(townOwner);

            // Measure actual inner well viewport so all 5 cols x 6 rows fit with ZERO clipping at any aspect ratio
            float wellW = (_wellViewportRect != null && _wellViewportRect.rect.width > 100f) ? _wellViewportRect.rect.width : 766f;
            float wellH = (_wellViewportRect != null && _wellViewportRect.rect.height > 100f) ? _wellViewportRect.rect.height : 926f;
            _lastWellSize = new Vector2(wellW, wellH);

            const int cols = 5;
            const int rows = 6;
            float vGap = Mathf.Clamp(wellH * 0.036f, 20f, 34f);
            float hGap = Mathf.Clamp(wellW * 0.030f, 16f, 28f);
            float padX = 16f;
            float padY = 14f;

            float maxTileW = (wellW - padX * 2f - hGap * (cols - 1)) / cols;
            float maxTileH = (wellH - padY * 2f - vGap * (rows - 1)) / rows;
            float tileSize = Mathf.Clamp(Mathf.Min(maxTileW, maxTileH), 58f, 122f);

            float totalGridW = cols * tileSize + (cols - 1) * hGap;
            float totalGridH = rows * tileSize + (rows - 1) * vGap;
            float startX = Mathf.Max(padX, (wellW - totalGridW) * 0.5f);
            float startY = Mathf.Max(padY, (wellH - totalGridH) * 0.5f);

            _treeContainer.sizeDelta = new Vector2(wellW, Mathf.Max(wellH, totalGridH + padY * 2f));
            _treeContainer.localScale = Vector3.one;

            // Build the data-driven 5x6 slot list (in-place chains for Mage Guild L1..L5 and Dwellings T1..T7)
            List<GridSlotEntry> slots = Build5x6Slots(buildingTree);

            var slotByCoord = new Dictionary<Vector2Int, GridSlotEntry>(slots.Count);
            var posByCoord = new Dictionary<Vector2Int, Vector2>(slots.Count);

            for (int i = 0; i < slots.Count; i++)
            {
                GridSlotEntry s = slots[i];
                Vector2Int key = new Vector2Int(s.col, s.row);
                slotByCoord[key] = s;

                float px = startX + s.col * (tileSize + hGap);
                float py = -(startY + s.row * (tileSize + vGap));
                posByCoord[key] = new Vector2(px, py);
            }

            // 1. Spawn Vertical Downward Prerequisite Connectors (supporting both adjacent and multi-row vertical spans)
            float arrowW = Mathf.Clamp(vGap * 0.90f, 18f, 32f);
            float arrowH = Mathf.Clamp(vGap * 0.92f, 18f, 32f);
            foreach (var kv in slotByCoord)
            {
                GridSlotEntry dst = kv.Value;
                if (dst.row <= 0) continue;

                TownBuildingDefinition dstPrereqOwner = dst.baseBuilding != null ? dst.baseBuilding : dst.displayBuilding;
                if (dstPrereqOwner == null || dstPrereqOwner.prerequisiteBuildingIds == null || dstPrereqOwner.prerequisiteBuildingIds.Count == 0)
                {
                    continue;
                }

                // Find the closest same-column prerequisite above dst whose path has no blocking tile in between
                int matchedSrcRow = -1;
                GridSlotEntry matchedSrc = default;
                for (int r = dst.row - 1; r >= 0; r--)
                {
                    Vector2Int checkKey = new Vector2Int(dst.col, r);
                    if (!slotByCoord.TryGetValue(checkKey, out GridSlotEntry candidate)) continue;

                    if (SlotSatisfiesAnyPrereq(candidate, dstPrereqOwner.prerequisiteBuildingIds))
                    {
                        matchedSrcRow = r;
                        matchedSrc = candidate;
                        break;
                    }

                    // A non-prerequisite tile occupies this intermediate row; do not draw a shaft through it
                    break;
                }

                if (matchedSrcRow < 0) continue;

                Vector2 srcTL = posByCoord[new Vector2Int(dst.col, matchedSrcRow)];
                Vector2 dstTL = posByCoord[kv.Key];
                bool srcMet = matchedSrc.baseBuilt || matchedSrc.fullyBuilt;
                int rowSpan = dst.row - matchedSrcRow;

                if (rowSpan == 1)
                {
                    Vector2 arrowCenter = new Vector2(dstTL.x + tileSize * 0.5f, dstTL.y + vGap * 0.5f);
                    SpawnChunkyArrow(arrowCenter, MedievalUITheme.ArrowDownChunky, new Vector2(arrowW, arrowH), srcMet);
                }
                else
                {
                    // Multi-row vertical connector shaft from src bottom edge down to dst top edge + chunky downward arrowhead
                    float centerX = dstTL.x + tileSize * 0.5f;
                    float topY = srcTL.y - tileSize + 2f;
                    float arrowCenterY = dstTL.y + arrowH * 0.48f;
                    float shaftBottomY = arrowCenterY + arrowH * 0.25f;
                    float shaftHeight = Mathf.Max(6f, topY - shaftBottomY);

                    SpawnVerticalConnectorShaft(new Vector2(centerX, topY), shaftHeight, srcMet);
                    SpawnChunkyArrow(new Vector2(centerX, arrowCenterY), MedievalUITheme.ArrowDownChunky, new Vector2(arrowW, arrowH), srcMet);
                }
            }

            // 2. Spawn 5x6 Icon Tiles
            foreach (var kv in slotByCoord)
            {
                GridSlotEntry slot = kv.Value;
                if (slot.displayBuilding == null) continue;

                bool isBuilt = slot.fullyBuilt;
                string failReason = "";
                bool canBuild = !isBuilt && _currentTown.CanBuildBuilding(slot.displayBuilding, playerRes, out failReason);
                bool prereqsAndLevelMet = !isBuilt && ArePrereqsAndTownLevelMet(slot.displayBuilding);

                SpawnIconTile(
                    slot,
                    posByCoord[kv.Key],
                    tileSize,
                    isBuilt,
                    canBuild,
                    prereqsAndLevelMet,
                    failReason,
                    playerRes
                );
            }
        }

        private static bool SlotSatisfiesAnyPrereq(GridSlotEntry candidate, List<string> prereqIds)
        {
            if (prereqIds == null || prereqIds.Count == 0) return false;

            if (candidate.chain != null && candidate.chain.Count > 0)
            {
                for (int i = 0; i < candidate.chain.Count; i++)
                {
                    var b = candidate.chain[i];
                    if (b != null && !string.IsNullOrEmpty(b.buildingId) && prereqIds.Contains(b.buildingId))
                    {
                        return true;
                    }
                }
            }

            string baseId = candidate.baseBuilding != null ? candidate.baseBuilding.buildingId : candidate.displayBuilding?.buildingId;
            return !string.IsNullOrEmpty(baseId) && prereqIds.Contains(baseId);
        }

        private bool ArePrereqsAndTownLevelMet(TownBuildingDefinition def)
        {
            if (_currentTown == null || def == null) return false;
            if (_currentTown.GetTownLevel() < def.townLevelRequired) return false;

            if (def.prerequisiteBuildingIds != null)
            {
                for (int i = 0; i < def.prerequisiteBuildingIds.Count; i++)
                {
                    if (!_currentTown.HasBuilding(def.prerequisiteBuildingIds[i]))
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        private static int GetBuildingChainOrder(TownBuildingDefinition def)
        {
            if (def == null) return 0;
            switch (def.buildingType)
            {
                case TownBuildingType.MageGuild1: return 1;
                case TownBuildingType.MageGuild2: return 2;
                case TownBuildingType.MageGuild3: return 3;
                case TownBuildingType.MageGuild4: return 4;
                case TownBuildingType.MageGuild5: return 5;
            }
            if (def.category == TownBuildingCategory.Dwelling)
            {
                return def.isUpgradedDwelling ? 2 : 1;
            }
            return def.townLevelRequired;
        }

        private List<GridSlotEntry> Build5x6Slots(List<TownBuildingDefinition> buildingTree)
        {
            var groupedByCoord = new Dictionary<Vector2Int, List<TownBuildingDefinition>>();
            var orderedCoords = new List<Vector2Int>();

            for (int i = 0; i < buildingTree.Count; i++)
            {
                var b = buildingTree[i];
                if (b == null) continue;

                int c = Mathf.Clamp(b.columnIndex, 0, 4);
                int r = Mathf.Clamp(b.rowIndex, 0, 5);
                Vector2Int key = new Vector2Int(c, r);
                if (!groupedByCoord.TryGetValue(key, out List<TownBuildingDefinition> list))
                {
                    list = new List<TownBuildingDefinition>();
                    groupedByCoord[key] = list;
                    orderedCoords.Add(key);
                }
                list.Add(b);
            }

            var result = new List<GridSlotEntry>(orderedCoords.Count);
            for (int i = 0; i < orderedCoords.Count; i++)
            {
                Vector2Int coord = orderedCoords[i];
                List<TownBuildingDefinition> chain = groupedByCoord[coord];
                chain.Sort((a, b) => GetBuildingChainOrder(a).CompareTo(GetBuildingChainOrder(b)));

                int builtCount = 0;
                TownBuildingDefinition nextUnbuilt = null;
                for (int k = 0; k < chain.Count; k++)
                {
                    bool isStepBuilt = _currentTown.HasBuilding(chain[k].buildingId);
                    if (isStepBuilt)
                    {
                        builtCount++;
                    }
                    else if (nextUnbuilt == null)
                    {
                        nextUnbuilt = chain[k];
                    }
                }

                TownBuildingDefinition baseDef = chain[0];
                TownBuildingDefinition displayDef = nextUnbuilt != null ? nextUnbuilt : chain[chain.Count - 1];
                bool fullyBuilt = builtCount >= chain.Count;
                bool baseBuilt = builtCount > 0;

                result.Add(new GridSlotEntry
                {
                    col = coord.x,
                    row = coord.y,
                    displayBuilding = displayDef,
                    baseBuilding = baseDef,
                    chain = chain,
                    isDwellingSlot = baseDef.category == TownBuildingCategory.Dwelling,
                    isMageGuildSlot = baseDef.category == TownBuildingCategory.Magic,
                    builtSteps = builtCount,
                    totalSteps = chain.Count,
                    baseBuilt = baseBuilt,
                    fullyBuilt = fullyBuilt
                });
            }

            return result;
        }

        private void SpawnIconTile(
            GridSlotEntry slot,
            Vector2 topLeftPos,
            float tileSize,
            bool isBuilt,
            bool canBuild,
            bool prereqsAndLevelMet,
            string failReason,
            PlayerResources playerRes)
        {
            TownBuildingDefinition building = slot.displayBuilding;
            GameObject tileObj = new GameObject($"Tile_{building.buildingId}", typeof(RectTransform), typeof(Image), typeof(Button));
            tileObj.transform.SetParent(_treeContainer, false);
            _spawnedNodeObjects.Add(tileObj);

            RectTransform nRect = tileObj.GetComponent<RectTransform>();
            nRect.localScale = Vector3.one;
            nRect.anchorMin = new Vector2(0f, 1f);
            nRect.anchorMax = new Vector2(0f, 1f);
            nRect.pivot = new Vector2(0f, 1f);
            nRect.sizeDelta = new Vector2(tileSize, tileSize);
            nRect.anchoredPosition = topLeftPos;

            Image frameImg = tileObj.GetComponent<Image>();
            frameImg.type = Image.Type.Sliced;
            frameImg.sprite = isBuilt
                ? MedievalUITheme.TileFrameBuilt
                : (canBuild ? MedievalUITheme.TileFrameBuildable : MedievalUITheme.TileFrameLocked);
            frameImg.color = Color.white;

            if (canBuild)
            {
                Outline glow = tileObj.AddComponent<Outline>();
                glow.effectColor = new Color(0.45f, 0.78f, 1f, 0.85f);
                glow.effectDistance = new Vector2(2.2f, -2.2f);
            }
            else if (!isBuilt && prereqsAndLevelMet)
            {
                // Unlocked by tech & Town Level, but currently cannot afford or daily construction used
                Outline amberGlow = tileObj.AddComponent<Outline>();
                amberGlow.effectColor = new Color(0.86f, 0.62f, 0.22f, 0.75f);
                amberGlow.effectDistance = new Vector2(1.8f, -1.8f);
            }

            // High-Contrast Building Icon filling ~88% of tile
            float inset = Mathf.Clamp(tileSize * 0.055f, 4f, 6f);
            GameObject iconObj = new GameObject("BuildingArt", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(tileObj.transform, false);
            RectTransform icRect = iconObj.GetComponent<RectTransform>();
            icRect.localScale = Vector3.one;
            icRect.anchorMin = Vector2.zero;
            icRect.anchorMax = Vector2.one;
            icRect.offsetMin = new Vector2(inset, inset);
            icRect.offsetMax = new Vector2(-inset, -inset);

            Image icImg = iconObj.GetComponent<Image>();
            icImg.sprite = MedievalUITheme.GetSpecificBuildingIcon(building, _currentTown.faction);
            icImg.preserveAspect = false;
            icImg.raycastTarget = false;

            if (isBuilt)
            {
                icImg.color = new Color(0.86f, 1.00f, 0.86f, 1f);
            }
            else if (canBuild)
            {
                icImg.color = new Color(0.96f, 0.98f, 1.00f, 1f);
            }
            else if (prereqsAndLevelMet)
            {
                icImg.color = new Color(0.76f, 0.70f, 0.60f, 0.96f);
            }
            else
            {
                icImg.color = new Color(0.48f, 0.44f, 0.40f, 0.88f);
            }

            // In-Place Progress Pill Badge (Mage Guild L1..L5, Dwellings BASE/UPG)
            if (slot.isMageGuildSlot && slot.totalSteps > 1)
            {
                string pillText = slot.fullyBuilt ? $"L{slot.totalSteps}" : $"L{slot.builtSteps}/{slot.totalSteps}";
                Color pillColor = slot.fullyBuilt
                    ? MedievalUITheme.GoldHighlight
                    : (slot.builtSteps > 0 ? MedievalUITheme.EmeraldBright : MedievalUITheme.IvoryMuted);
                SpawnCornerProgressPill(tileObj.transform, pillText, pillColor, tileSize);
            }
            else if (slot.isDwellingSlot && slot.baseBuilt)
            {
                string pillText = slot.fullyBuilt ? "UPG" : "BASE";
                Color pillColor = slot.fullyBuilt ? MedievalUITheme.GoldHighlight : MedievalUITheme.EmeraldBright;
                SpawnCornerProgressPill(tileObj.transform, pillText, pillColor, tileSize);
            }

            // Bottom-Right State Badge (Full Built Checkmark or Hard-Locked Padlock)
            if (isBuilt || (!canBuild && !prereqsAndLevelMet))
            {
                float badgeSize = Mathf.Clamp(tileSize * 0.22f, 18f, 25f);
                GameObject badgeObj = new GameObject("StateBadge", typeof(RectTransform), typeof(Image));
                badgeObj.transform.SetParent(tileObj.transform, false);
                RectTransform bRect = badgeObj.GetComponent<RectTransform>();
                bRect.localScale = Vector3.one;
                bRect.anchorMin = new Vector2(1f, 0f);
                bRect.anchorMax = new Vector2(1f, 0f);
                bRect.pivot = new Vector2(1f, 0f);
                bRect.anchoredPosition = new Vector2(-5f, 5f);
                bRect.sizeDelta = new Vector2(badgeSize, badgeSize);

                Image bImg = badgeObj.GetComponent<Image>();
                bImg.sprite = isBuilt ? MedievalUITheme.IconCheck : MedievalUITheme.IconLock;
                bImg.preserveAspect = true;
                bImg.color = isBuilt ? Color.white : new Color(0.85f, 0.78f, 0.68f, 0.88f);
                bImg.raycastTarget = false;
            }

            Button nodeBtn = tileObj.GetComponent<Button>();
            var colors = nodeBtn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.08f, 0.98f, 1f);
            colors.pressedColor = new Color(0.85f, 0.82f, 0.78f, 1f);
            nodeBtn.colors = colors;

            var curSlot = slot;
            nodeBtn.onClick.AddListener(() => OnBuildingNodeClicked(curSlot.displayBuilding));

            EventTrigger trigger = tileObj.AddComponent<EventTrigger>();

            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener((_) => ShowFloatingTooltip(nRect, curSlot, isBuilt, canBuild, failReason, playerRes));
            trigger.triggers.Add(enter);

            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener((_) => HideTooltip());
            trigger.triggers.Add(exit);
        }

        private static void SpawnCornerProgressPill(Transform tileParent, string label, Color textColor, float tileSize)
        {
            float pillH = Mathf.Clamp(tileSize * 0.21f, 16f, 22f);
            float pillW = Mathf.Clamp(12f + label.Length * 7.2f, 32f, tileSize * 0.58f);

            GameObject pillObj = new GameObject("ProgressPill", typeof(RectTransform), typeof(Image));
            pillObj.transform.SetParent(tileParent, false);
            RectTransform pRect = pillObj.GetComponent<RectTransform>();
            pRect.localScale = Vector3.one;
            pRect.anchorMin = new Vector2(1f, 1f);
            pRect.anchorMax = new Vector2(1f, 1f);
            pRect.pivot = new Vector2(1f, 1f);
            pRect.anchoredPosition = new Vector2(-4f, -4f);
            pRect.sizeDelta = new Vector2(pillW, pillH);

            Image pBg = pillObj.GetComponent<Image>();
            pBg.color = new Color(0.06f, 0.06f, 0.08f, 0.90f);
            pBg.raycastTarget = false;

            Outline pOut = pillObj.AddComponent<Outline>();
            pOut.effectColor = new Color(textColor.r, textColor.g, textColor.b, 0.72f);
            pOut.effectDistance = new Vector2(1f, -1f);

            GameObject txtObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(pillObj.transform, false);
            RectTransform tRect = txtObj.GetComponent<RectTransform>();
            tRect.localScale = Vector3.one;
            tRect.anchorMin = Vector2.zero;
            tRect.anchorMax = Vector2.one;
            tRect.offsetMin = Vector2.zero;
            tRect.offsetMax = Vector2.zero;

            TextMeshProUGUI txt = txtObj.GetComponent<TextMeshProUGUI>();
            txt.text = $"<b>{label}</b>";
            txt.fontSize = Mathf.Clamp(pillH * 0.56f, 9.5f, 11.5f);
            txt.color = textColor;
            txt.alignment = TextAlignmentOptions.Center;
            txt.raycastTarget = false;
        }

        private void SpawnVerticalConnectorShaft(Vector2 topCenterPos, float height, bool sourceBuilt)
        {
            GameObject shaftObj = new GameObject("VerticalConnectorShaft", typeof(RectTransform), typeof(Image));
            shaftObj.transform.SetParent(_treeContainer, false);
            _spawnedNodeObjects.Add(shaftObj);

            RectTransform rt = shaftObj.GetComponent<RectTransform>();
            rt.localScale = Vector3.one;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = topCenterPos;
            rt.sizeDelta = new Vector2(6f, height);

            Image img = shaftObj.GetComponent<Image>();
            img.color = sourceBuilt
                ? new Color(0.86f, 0.70f, 0.34f, 0.94f)
                : new Color(0.52f, 0.44f, 0.32f, 0.78f);
            img.raycastTarget = false;

            Outline outline = shaftObj.AddComponent<Outline>();
            outline.effectColor = new Color(0.08f, 0.06f, 0.04f, 0.90f);
            outline.effectDistance = new Vector2(1.2f, -1.2f);
        }

        private void SpawnChunkyArrow(Vector2 centerPos, Sprite arrowSprite, Vector2 size, bool sourceBuilt)
        {
            GameObject arrowObj = new GameObject("ChunkyArrow", typeof(RectTransform), typeof(Image));
            arrowObj.transform.SetParent(_treeContainer, false);
            _spawnedNodeObjects.Add(arrowObj);

            RectTransform aRect = arrowObj.GetComponent<RectTransform>();
            aRect.localScale = Vector3.one;
            aRect.anchorMin = new Vector2(0f, 1f);
            aRect.anchorMax = new Vector2(0f, 1f);
            aRect.pivot = new Vector2(0.5f, 0.5f);
            aRect.sizeDelta = size;
            aRect.anchoredPosition = centerPos;

            Image arrowImg = arrowObj.GetComponent<Image>();
            arrowImg.sprite = arrowSprite;
            arrowImg.preserveAspect = true;
            arrowImg.color = sourceBuilt
                ? Color.white
                : new Color(0.68f, 0.62f, 0.54f, 0.85f);
            arrowImg.raycastTarget = false;
        }

        private void ShowFloatingTooltip(
            RectTransform tileRect,
            GridSlotEntry slot,
            bool isBuilt,
            bool canBuild,
            string failReason,
            PlayerResources playerRes)
        {
            TownBuildingDefinition building = slot.displayBuilding;
            if (_tooltipObj == null || building == null || tileRect == null) return;

            string titlePrefix = "";
            if (slot.isMageGuildSlot && slot.totalSteps > 1)
            {
                if (slot.fullyBuilt)
                {
                    titlePrefix = $"<size=11><color={MedievalUITheme.HexGold}>[Max Level {slot.totalSteps}/{slot.totalSteps}]</color></size>\n";
                }
                else if (slot.builtSteps > 0)
                {
                    titlePrefix = $"<size=11><color={MedievalUITheme.HexEmerald}>[Built Level {slot.builtSteps}/{slot.totalSteps}] Next Upgrade:</color></size>\n";
                }
            }
            else if (slot.isDwellingSlot && slot.baseBuilt && !slot.fullyBuilt)
            {
                titlePrefix = $"<size=11><color={MedievalUITheme.HexEmerald}>[Base Built] Next Upgrade:</color></size>\n";
            }
            else if (slot.isDwellingSlot && slot.fullyBuilt)
            {
                titlePrefix = $"<size=11><color={MedievalUITheme.HexGold}>[Fully Upgraded Dwelling]</color></size>\n";
            }
            _tooltipTitleText.text = $"{titlePrefix}{MedievalUITheme.SanitizeAscii(building.buildingName)}";
            _tooltipDescText.text = MedievalUITheme.SanitizeAscii(building.description);

            for (int i = 0; i < _spawnedTooltipCosts.Count; i++)
            {
                if (_spawnedTooltipCosts[i] != null) Destroy(_spawnedTooltipCosts[i]);
            }
            _spawnedTooltipCosts.Clear();

            int g = building.cost.gold, w = building.cost.wood, o = building.cost.ore, m = building.cost.gems;
            if (g == 0 && w == 0 && o == 0 && m == 0)
            {
                AddTooltipCostChip(MedievalUITheme.IconCheck, "Free", true);
            }
            else
            {
                if (g > 0) AddTooltipCostChip(MedievalUITheme.IconGold, g.ToString("N0"), playerRes == null || playerRes.gold >= g);
                if (w > 0) AddTooltipCostChip(MedievalUITheme.IconWood, w.ToString(), playerRes == null || playerRes.wood >= w);
                if (o > 0) AddTooltipCostChip(MedievalUITheme.IconOre,  o.ToString(), playerRes == null || playerRes.ore >= o);
                if (m > 0) AddTooltipCostChip(MedievalUITheme.IconGems, m.ToString(), playerRes == null || playerRes.gems >= m);
            }

            List<string> reqParts = new List<string>();
            if (building.townLevelRequired > 0)
            {
                bool lvlMet = _currentTown != null && _currentTown.GetTownLevel() >= building.townLevelRequired;
                string col = lvlMet ? MedievalUITheme.HexEmerald : MedievalUITheme.HexCrimson;
                reqParts.Add($"Required town level: <color={col}><b>{building.townLevelRequired}</b></color>");
            }
            if (building.prerequisiteBuildingIds != null && building.prerequisiteBuildingIds.Count > 0)
            {
                List<string> pNames = new List<string>();
                foreach (var pId in building.prerequisiteBuildingIds)
                {
                    var pDef = TownBuildingDatabase.GetBuildingById(pId);
                    bool hasP = _currentTown != null && _currentTown.HasBuilding(pId);
                    string col = hasP ? MedievalUITheme.HexEmerald : MedievalUITheme.HexCrimson;
                    string pName = MedievalUITheme.SanitizeAscii(pDef != null ? pDef.buildingName : pId);
                    pNames.Add($"<color={col}>{pName}</color>");
                }
                reqParts.Add("Requires: " + string.Join(", ", pNames));
            }
            _tooltipReqText.gameObject.SetActive(reqParts.Count > 0);
            _tooltipReqText.text = string.Join("\n", reqParts);

            if (isBuilt)
            {
                _tooltipStatusText.color = MedievalUITheme.GoldHighlight;
                _tooltipStatusText.text = "Already Built";
            }
            else if (canBuild)
            {
                _tooltipStatusText.color = MedievalUITheme.EmeraldBright;
                _tooltipStatusText.text = "Building can be built (Click to construct)";
            }
            else if (_currentTown != null && _currentTown.hasBuiltToday)
            {
                _tooltipStatusText.color = MedievalUITheme.BronzeBright;
                _tooltipStatusText.text = "1/1 Built Today";
            }
            else
            {
                _tooltipStatusText.color = MedievalUITheme.WaxCrimsonBright;
                _tooltipStatusText.text = MedievalUITheme.SanitizeAscii(failReason);
            }

            _tooltipObj.SetActive(true);
            _tooltipObj.transform.SetAsLastSibling();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_tooltipRect);

            // Position cleanly above hovered tile (or below if near top edge), clamped to screen bounds
            RectTransform selfRect = GetComponent<RectTransform>();
            Vector3[] corners = new Vector3[4];
            tileRect.GetWorldCorners(corners);
            Vector3 topCenterWorld = (corners[1] + corners[2]) * 0.5f;
            Vector3 botCenterWorld = (corners[0] + corners[3]) * 0.5f;

            Vector2 localTop = selfRect.InverseTransformPoint(topCenterWorld);
            Vector2 localBot = selfRect.InverseTransformPoint(botCenterWorld);

            float tipH = _tooltipRect.rect.height;
            float tipW = _tooltipRect.rect.width;
            float halfW = selfRect.rect.width * 0.5f;
            float halfH = selfRect.rect.height * 0.5f;

            bool placeBelow = (localTop.y + 12f + tipH) > (halfH - 64f);
            if (placeBelow)
            {
                _tooltipRect.pivot = new Vector2(0.5f, 1f);
                float y = Mathf.Max(-halfH + 16f + tipH, localBot.y - 10f);
                float x = Mathf.Clamp(localBot.x, -halfW + tipW * 0.5f + 16f, halfW - tipW * 0.5f - 16f);
                _tooltipRect.anchoredPosition = new Vector2(x, y);
            }
            else
            {
                _tooltipRect.pivot = new Vector2(0.5f, 0f);
                float y = Mathf.Min(halfH - 64f - tipH, localTop.y + 10f);
                float x = Mathf.Clamp(localTop.x, -halfW + tipW * 0.5f + 16f, halfW - tipW * 0.5f - 16f);
                _tooltipRect.anchoredPosition = new Vector2(x, y);
            }
        }

        private void AddTooltipCostChip(Sprite icon, string amountText, bool affordable)
        {
            if (_tooltipCostsRow == null) return;
            GameObject chip = new GameObject("TipCost", typeof(RectTransform), typeof(Image));
            chip.transform.SetParent(_tooltipCostsRow, false);
            _spawnedTooltipCosts.Add(chip);

            float width = Mathf.Max(58f, 34f + amountText.Length * 8.5f);
            chip.GetComponent<RectTransform>().sizeDelta = new Vector2(width, 24f);
            MedievalUITheme.ApplyInnerWell(chip.GetComponent<Image>());

            GameObject icObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icObj.transform.SetParent(chip.transform, false);
            RectTransform icRect = icObj.GetComponent<RectTransform>();
            icRect.anchorMin = new Vector2(0f, 0.5f);
            icRect.anchorMax = new Vector2(0f, 0.5f);
            icRect.pivot = new Vector2(0f, 0.5f);
            icRect.anchoredPosition = new Vector2(5f, 0f);
            icRect.sizeDelta = new Vector2(16f, 16f);
            Image icImg = icObj.GetComponent<Image>();
            icImg.sprite = icon;
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;

            GameObject txtObj = new GameObject("Amount", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(chip.transform, false);
            RectTransform tRect = txtObj.GetComponent<RectTransform>();
            tRect.anchorMin = Vector2.zero;
            tRect.anchorMax = Vector2.one;
            tRect.offsetMin = new Vector2(24f, 0f);
            tRect.offsetMax = new Vector2(-5f, 0f);
            var txt = txtObj.GetComponent<TextMeshProUGUI>();
            txt.text = $"<b>{amountText}</b>";
            txt.fontSize = 11.5f;
            txt.color = affordable ? MedievalUITheme.GoldHighlight : MedievalUITheme.WaxCrimsonBright;
            txt.alignment = TextAlignmentOptions.MidlineLeft;
            txt.raycastTarget = false;
        }

        private void HideTooltip()
        {
            if (_tooltipObj != null) _tooltipObj.SetActive(false);
        }

        private void OnBuildingNodeClicked(TownBuildingDefinition building)
        {
            if (_currentTown == null || building == null) return;
            var gdm = GameDataManager.GetOrCreateInstance();
            int townOwner = _currentTown != null ? _currentTown.ownerPlayerIndex : 1;
            var playerRes = gdm?.GetResourcesForPlayer(townOwner);

            if (_currentTown.BuildBuilding(building, playerRes))
            {
                if (HommClone.Audio.AudioManager.Instance != null)
                {
                    HommClone.Audio.AudioManager.Instance.PlayNotificationSound();
                }

                HideTooltip();
                RefreshTree();
                var townScreen = TownScreenUI.Instance;
                if (townScreen != null) townScreen.RefreshScreen();

                if (building.category == TownBuildingCategory.Magic)
                {
                    HeroData visitingHero = (townScreen != null && townScreen.ActiveTown == _currentTown)
                        ? townScreen.VisitingHero
                        : null;
                    if (visitingHero != null)
                    {
                        TownScreenUI.NotifyAndTeachMageGuildSpells(_currentTown, visitingHero);
                    }
                }

                var resUI = FindFirstObjectByType<ResourceBarUI>();
                if (resUI != null) resUI.UpdateUI();
            }
            else
            {
                if (HommClone.Audio.AudioManager.Instance != null)
                {
                    HommClone.Audio.AudioManager.Instance.PlayButtonClickSound();
                }
            }
        }
    }
}
