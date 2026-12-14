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
            public TownBuildingDefinition baseBuilding; // For progressive dwelling tiles (to check prereqs & Base-built badge)
            public bool isDwellingSlot;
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

            RectTransform selfRect = GetComponent<RectTransform>() ?? gameObject.AddComponent<RectTransform>();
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
            pRect.offsetMin = new Vector2(16f, 10f);
            pRect.offsetMax = new Vector2(0f, -60f);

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
            float hGap = Mathf.Clamp(wellW * 0.028f, 14f, 26f);
            float centerExtraGap = Mathf.Clamp(wellW * 0.018f, 8f, 16f); // Subtle divider gap between Col 2 (Magic) and Col 3 (Dwellings)
            float padX = 14f;
            float padY = 14f;

            float maxTileW = (wellW - padX * 2f - hGap * (cols - 1) - centerExtraGap) / cols;
            float maxTileH = (wellH - padY * 2f - vGap * (rows - 1)) / rows;
            float tileSize = Mathf.Clamp(Mathf.Min(maxTileW, maxTileH), 58f, 122f);

            float totalGridW = cols * tileSize + (cols - 1) * hGap + centerExtraGap;
            float totalGridH = rows * tileSize + (rows - 1) * vGap;
            float startX = Mathf.Max(padX, (wellW - totalGridW) * 0.5f);
            float startY = Mathf.Max(padY, (wellH - totalGridH) * 0.5f);

            _treeContainer.sizeDelta = new Vector2(wellW, Mathf.Max(wellH, totalGridH + padY * 2f));

            // Build the 5x6 slot list (with progressive in-place upgrades for Dwellings T1-T7)
            List<GridSlotEntry> slots = Build5x6Slots(buildingTree);

            // Index slots by (col, row) and by base buildingId so we draw chunky downward arrows ONLY for real same-column prerequisites
            var slotByCoord = new Dictionary<Vector2Int, GridSlotEntry>(slots.Count);
            var posByCoord = new Dictionary<Vector2Int, Vector2>(slots.Count);

            for (int i = 0; i < slots.Count; i++)
            {
                GridSlotEntry s = slots[i];
                Vector2Int key = new Vector2Int(s.col, s.row);
                slotByCoord[key] = s;

                float extraX = s.col >= 3 ? centerExtraGap : 0f;
                float px = startX + s.col * (tileSize + hGap) + extraX;
                float py = -(startY + s.row * (tileSize + vGap));
                posByCoord[key] = new Vector2(px, py);
            }

            // Subtle vertical tarnished-bronze hairline separating Civic/Magic (Cols 0-2) from Dwellings (Cols 3-4)
            float dividerX = startX + 3f * tileSize + 2f * hGap + (hGap + centerExtraGap) * 0.5f;
            SpawnVerticalDivider(new Vector2(dividerX, -startY), new Vector2(2f, totalGridH));

            // 1. Spawn Chunky HoMM V Downward Arrows strictly for real same-column prerequisites
            float arrowW = Mathf.Clamp(vGap * 0.92f, 20f, 34f);
            float arrowH = Mathf.Clamp(vGap * 0.96f, 20f, 34f);
            foreach (var kv in slotByCoord)
            {
                GridSlotEntry dst = kv.Value;
                if (dst.row <= 0) continue;
                Vector2Int aboveKey = new Vector2Int(dst.col, dst.row - 1);
                if (!slotByCoord.TryGetValue(aboveKey, out GridSlotEntry src)) continue;

                // Check if dst's base building (or display building) directly requires src's base building (or display building)
                TownBuildingDefinition dstPrereqOwner = dst.baseBuilding ?? dst.displayBuilding;
                string srcBaseId = src.baseBuilding != null ? src.baseBuilding.buildingId : src.displayBuilding?.buildingId;
                bool isDirectPrereq = dstPrereqOwner != null &&
                                      dstPrereqOwner.prerequisiteBuildingIds != null &&
                                      !string.IsNullOrEmpty(srcBaseId) &&
                                      dstPrereqOwner.prerequisiteBuildingIds.Contains(srcBaseId);

                if (isDirectPrereq)
                {
                    Vector2 dstTL = posByCoord[kv.Key];
                    Vector2 arrowCenter = new Vector2(dstTL.x + tileSize * 0.5f, dstTL.y + vGap * 0.5f);
                    SpawnChunkyArrow(arrowCenter, MedievalUITheme.ArrowDownChunky, new Vector2(arrowW, arrowH));
                }
            }

            // 2. Spawn 5x6 Pure Icon-Only Building Tiles
            foreach (var kv in slotByCoord)
            {
                GridSlotEntry slot = kv.Value;
                if (slot.displayBuilding == null) continue;

                bool isBuilt = slot.isDwellingSlot ? slot.fullyBuilt : _currentTown.HasBuilding(slot.displayBuilding.buildingId);
                string failReason = "";
                bool canBuild = !isBuilt && _currentTown.CanBuildBuilding(slot.displayBuilding, playerRes, out failReason);

                SpawnIconTile(
                    slot,
                    posByCoord[kv.Key],
                    tileSize,
                    isBuilt,
                    canBuild,
                    failReason,
                    playerRes
                );
            }
        }

        private List<GridSlotEntry> Build5x6Slots(List<TownBuildingDefinition> buildingTree)
        {
            var result = new List<GridSlotEntry>(26);
            var dwellingBaseByTier = new Dictionary<int, TownBuildingDefinition>();
            var dwellingUpgByTier = new Dictionary<int, TownBuildingDefinition>();

            foreach (var b in buildingTree)
            {
                if (b == null) continue;

                if (b.category == TownBuildingCategory.Dwelling)
                {
                    int tier = Mathf.Clamp(b.associatedCreatureTier, 1, 7);
                    if (b.isUpgradedDwelling) dwellingUpgByTier[tier] = b;
                    else dwellingBaseByTier[tier] = b;
                    continue;
                }

                // Exact 5x6 placement for non-dwelling buildings:
                // Col 0: VillageHall(0), TownHall(1), CityHall(2), Capitol(3), Tavern(4), Blacksmith(5)
                // Col 1: Fort(0), Citadel(1), Castle(2), Marketplace(3), ResourceSilo(4), FactionSpecial1(5)
                // Col 2: MageGuild1(0) .. MageGuild5(4)
                int c = 0, r = 0;
                switch (b.buildingType)
                {
                    case TownBuildingType.VillageHall:    c = 0; r = 0; break;
                    case TownBuildingType.TownHall:       c = 0; r = 1; break;
                    case TownBuildingType.CityHall:       c = 0; r = 2; break;
                    case TownBuildingType.Capitol:        c = 0; r = 3; break;
                    case TownBuildingType.Tavern:         c = 0; r = 4; break;
                    case TownBuildingType.Blacksmith:     c = 0; r = 5; break;

                    case TownBuildingType.Fort:           c = 1; r = 0; break;
                    case TownBuildingType.Citadel:        c = 1; r = 1; break;
                    case TownBuildingType.Castle:         c = 1; r = 2; break;
                    case TownBuildingType.Marketplace:    c = 1; r = 3; break;
                    case TownBuildingType.ResourceSilo:   c = 1; r = 4; break;
                    case TownBuildingType.FactionSpecial1:c = 1; r = 5; break;

                    case TownBuildingType.MageGuild1:     c = 2; r = 0; break;
                    case TownBuildingType.MageGuild2:     c = 2; r = 1; break;
                    case TownBuildingType.MageGuild3:     c = 2; r = 2; break;
                    case TownBuildingType.MageGuild4:     c = 2; r = 3; break;
                    case TownBuildingType.MageGuild5:     c = 2; r = 4; break;
                    default:                              c = 2; r = 5; break;
                }

                bool built = _currentTown.HasBuilding(b.buildingId);
                result.Add(new GridSlotEntry
                {
                    col = c,
                    row = r,
                    displayBuilding = b,
                    baseBuilding = b,
                    isDwellingSlot = false,
                    baseBuilt = built,
                    fullyBuilt = built
                });
            }

            // Progressive In-Place Creature Dwellings:
            // Col 3: T1(r0), T2(r1), T3(r2), T4(r3)
            // Col 4: T5(r0), T6(r1), T7(r2)
            for (int tier = 1; tier <= 7; tier++)
            {
                dwellingBaseByTier.TryGetValue(tier, out var baseDef);
                dwellingUpgByTier.TryGetValue(tier, out var upgDef);
                if (baseDef == null && upgDef == null) continue;

                bool hasBase = baseDef != null && _currentTown.HasBuilding(baseDef.buildingId);
                bool hasUpg  = upgDef != null && _currentTown.HasBuilding(upgDef.buildingId);

                TownBuildingDefinition activeDisplay = (!hasBase || upgDef == null) ? (baseDef ?? upgDef) : upgDef;
                bool fullyBuilt = (upgDef != null) ? (hasBase && hasUpg) : hasBase;

                int dCol = tier <= 4 ? 3 : 4;
                int dRow = tier <= 4 ? (tier - 1) : (tier - 5);

                result.Add(new GridSlotEntry
                {
                    col = dCol,
                    row = dRow,
                    displayBuilding = activeDisplay,
                    baseBuilding = baseDef ?? upgDef,
                    isDwellingSlot = true,
                    baseBuilt = hasBase,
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
            string failReason,
            PlayerResources playerRes)
        {
            TownBuildingDefinition building = slot.displayBuilding;
            GameObject tileObj = new GameObject($"Tile_{building.buildingId}", typeof(RectTransform), typeof(Image), typeof(Button));
            tileObj.transform.SetParent(_treeContainer, false);
            _spawnedNodeObjects.Add(tileObj);

            RectTransform nRect = tileObj.GetComponent<RectTransform>();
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

            // Large High-Contrast Procedural Icon filling ~88% of tile (thin 5-6px border)
            float inset = Mathf.Clamp(tileSize * 0.055f, 4f, 6f);
            GameObject iconObj = new GameObject("BuildingArt", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(tileObj.transform, false);
            RectTransform icRect = iconObj.GetComponent<RectTransform>();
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
                icImg.color = new Color(0.84f, 1.00f, 0.84f, 1f);
            }
            else if (canBuild)
            {
                icImg.color = new Color(0.94f, 0.97f, 1.00f, 1f);
            }
            else
            {
                icImg.color = new Color(0.54f, 0.50f, 0.44f, 0.90f);
            }

            // Progressive Dwelling Base-Built indicator (top-right emerald check when Base is built and Upgrade is pending)
            if (slot.isDwellingSlot && slot.baseBuilt && !slot.fullyBuilt)
            {
                float bSize = Mathf.Clamp(tileSize * 0.21f, 18f, 24f);
                GameObject baseBadge = new GameObject("BaseBuiltBadge", typeof(RectTransform), typeof(Image));
                baseBadge.transform.SetParent(tileObj.transform, false);
                RectTransform bbRect = baseBadge.GetComponent<RectTransform>();
                bbRect.anchorMin = new Vector2(1f, 1f);
                bbRect.anchorMax = new Vector2(1f, 1f);
                bbRect.pivot = new Vector2(1f, 1f);
                bbRect.anchoredPosition = new Vector2(-5f, -5f);
                bbRect.sizeDelta = new Vector2(bSize, bSize);
                Image bbImg = baseBadge.GetComponent<Image>();
                bbImg.sprite = MedievalUITheme.IconCheck;
                bbImg.preserveAspect = true;
                bbImg.raycastTarget = false;
            }

            // Bottom-Right State Badge (Full Built Checkmark or Locked Padlock)
            if (isBuilt || !canBuild)
            {
                float badgeSize = Mathf.Clamp(tileSize * 0.22f, 18f, 25f);
                GameObject badgeObj = new GameObject("StateBadge", typeof(RectTransform), typeof(Image));
                badgeObj.transform.SetParent(tileObj.transform, false);
                RectTransform bRect = badgeObj.GetComponent<RectTransform>();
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

        private void SpawnVerticalDivider(Vector2 topCenterPos, Vector2 size)
        {
            GameObject div = new GameObject("GridDivider", typeof(RectTransform), typeof(Image));
            div.transform.SetParent(_treeContainer, false);
            _spawnedNodeObjects.Add(div);

            RectTransform rt = div.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = topCenterPos;
            rt.sizeDelta = size;

            Image img = div.GetComponent<Image>();
            img.color = new Color(0.62f, 0.48f, 0.25f, 0.45f);
            img.raycastTarget = false;
        }

        private void SpawnChunkyArrow(Vector2 centerPos, Sprite arrowSprite, Vector2 size)
        {
            GameObject arrowObj = new GameObject("ChunkyArrow", typeof(RectTransform), typeof(Image));
            arrowObj.transform.SetParent(_treeContainer, false);
            _spawnedNodeObjects.Add(arrowObj);

            RectTransform aRect = arrowObj.GetComponent<RectTransform>();
            aRect.anchorMin = new Vector2(0f, 1f);
            aRect.anchorMax = new Vector2(0f, 1f);
            aRect.pivot = new Vector2(0.5f, 0.5f);
            aRect.sizeDelta = size;
            aRect.anchoredPosition = centerPos;

            Image arrowImg = arrowObj.GetComponent<Image>();
            arrowImg.sprite = arrowSprite;
            arrowImg.preserveAspect = true;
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

            string titlePrefix = (slot.isDwellingSlot && slot.baseBuilt && !slot.fullyBuilt)
                ? $"<size=11><color={MedievalUITheme.HexEmerald}>[Base Built] Upgrade:</color></size>\n"
                : "";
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
