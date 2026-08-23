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
    /// Left-side Parchment Scroll displaying the DAG Building Upgrade Tree for the active Town,
    /// matching the Heroes of Might and Magic V Town Screen design.
    /// </summary>
    public class TownBuildingTreeUI : MonoBehaviour
    {
        public static TownBuildingTreeUI Instance { get; private set; }

        private GameObject _panelObj;
        private RectTransform _treeContainer;
        private TextMeshProUGUI _townLevelText;
        private TextMeshProUGUI _buildLimitText;

        private GameObject _tooltipObj;
        private TextMeshProUGUI _tooltipText;

        private TownData _currentTown;
        private List<GameObject> _spawnedNodeObjects = new List<GameObject>();
        private bool _isVisible = false;

        public bool IsVisible => _isVisible;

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

        private void BuildUI()
        {
            if (_panelObj != null) return;

            // Ensure parent TownBuildingTreeUI has stretched RectTransform on Canvas
            RectTransform selfRect = GetComponent<RectTransform>();
            if (selfRect == null) selfRect = gameObject.AddComponent<RectTransform>();
            selfRect.anchorMin = Vector2.zero;
            selfRect.anchorMax = Vector2.one;
            selfRect.offsetMin = Vector2.zero;
            selfRect.offsetMax = Vector2.zero;

            // Main Parchment Panel anchored to fill entire screen width with margin for right-side action buttons
            _panelObj = new GameObject("ParchmentScrollPanel", typeof(RectTransform), typeof(Image));
            _panelObj.transform.SetParent(transform, false);

            RectTransform pRect = _panelObj.GetComponent<RectTransform>();
            pRect.anchorMin = new Vector2(0f, 0f);
            pRect.anchorMax = new Vector2(1f, 1f);
            pRect.pivot = new Vector2(0f, 0.5f);
            pRect.offsetMin = new Vector2(25f, 25f);
            pRect.offsetMax = new Vector2(-280f, -25f);

            Image pImg = _panelObj.GetComponent<Image>();
            pImg.color = new Color(0.12f, 0.09f, 0.07f, 0.98f); // Solid rich aged leather parchment tone

            Outline pBorder = _panelObj.AddComponent<Outline>();
            pBorder.effectColor = new Color(0.85f, 0.72f, 0.35f, 0.95f); // Gold filigree border
            pBorder.effectDistance = new Vector2(3.5f, -3.5f);

            // Top Header Parchment Rolled Edge Visual
            GameObject topBarObj = new GameObject("TopRollBar", typeof(RectTransform), typeof(Image));
            topBarObj.transform.SetParent(_panelObj.transform, false);
            RectTransform tbRect = topBarObj.GetComponent<RectTransform>();
            tbRect.anchorMin = new Vector2(0f, 1f);
            tbRect.anchorMax = new Vector2(1f, 1f);
            tbRect.pivot = new Vector2(0.5f, 1f);
            tbRect.sizeDelta = new Vector2(0f, 65f);
            tbRect.anchoredPosition = Vector2.zero;
            topBarObj.GetComponent<Image>().color = new Color(0.24f, 0.17f, 0.11f, 0.98f);

            // Town Level Title
            GameObject titleObj = new GameObject("TownLevelTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(topBarObj.transform, false);
            RectTransform tRect = titleObj.GetComponent<RectTransform>();
            tRect.anchorMin = Vector2.zero;
            tRect.anchorMax = Vector2.one;
            tRect.offsetMin = new Vector2(20f, 0f);
            tRect.offsetMax = new Vector2(-260f, 0f);

            _townLevelText = titleObj.GetComponent<TextMeshProUGUI>();
            _townLevelText.fontSize = 21;
            _townLevelText.fontStyle = FontStyles.Bold;
            _townLevelText.alignment = TextAlignmentOptions.MidlineLeft;
            _townLevelText.color = new Color(1f, 0.88f, 0.4f); // Golden Yellow
            _townLevelText.text = "Town Level: 1";
            _townLevelText.raycastTarget = false;

            // Daily Build Status Sub-label
            GameObject limitObj = new GameObject("BuildLimitText", typeof(RectTransform), typeof(TextMeshProUGUI));
            limitObj.transform.SetParent(topBarObj.transform, false);
            RectTransform lRect = limitObj.GetComponent<RectTransform>();
            lRect.anchorMin = Vector2.zero;
            lRect.anchorMax = Vector2.one;
            lRect.offsetMin = new Vector2(280f, 0f);
            lRect.offsetMax = new Vector2(-60f, 0f);

            _buildLimitText = limitObj.GetComponent<TextMeshProUGUI>();
            _buildLimitText.fontSize = 13.5f;
            _buildLimitText.alignment = TextAlignmentOptions.MidlineRight;
            _buildLimitText.color = new Color(0.85f, 0.85f, 0.85f);
            _buildLimitText.text = "<color=#66FF66>1 Construction Available Today</color>";
            _buildLimitText.raycastTarget = false;

            // Close Button
            GameObject closeBtnObj = new GameObject("CloseBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            closeBtnObj.transform.SetParent(topBarObj.transform, false);
            RectTransform cRect = closeBtnObj.GetComponent<RectTransform>();
            cRect.anchorMin = new Vector2(1f, 0.5f);
            cRect.anchorMax = new Vector2(1f, 0.5f);
            cRect.pivot = new Vector2(1f, 0.5f);
            cRect.sizeDelta = new Vector2(36f, 36f);
            cRect.anchoredPosition = new Vector2(-15f, 0f);

            closeBtnObj.GetComponent<Image>().color = new Color(0.85f, 0.25f, 0.25f);
            GameObject cTextObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            cTextObj.transform.SetParent(closeBtnObj.transform, false);
            RectTransform ctRect = cTextObj.GetComponent<RectTransform>();
            ctRect.anchorMin = Vector2.zero;
            ctRect.anchorMax = Vector2.one;
            ctRect.offsetMin = Vector2.zero;
            ctRect.offsetMax = Vector2.zero;
            var cTxt = cTextObj.GetComponent<TextMeshProUGUI>();
            cTxt.text = "✕";
            cTxt.alignment = TextAlignmentOptions.Center;
            cTxt.fontSize = 20;
            cTxt.raycastTarget = false;

            closeBtnObj.GetComponent<Button>().onClick.AddListener(Hide);

            // Scroll View for DAG Columns
            GameObject scrollObj = new GameObject("TreeScrollView", typeof(RectTransform), typeof(ScrollRect));
            scrollObj.transform.SetParent(_panelObj.transform, false);
            RectTransform sRect = scrollObj.GetComponent<RectTransform>();
            sRect.anchorMin = Vector2.zero;
            sRect.anchorMax = Vector2.one;
            sRect.offsetMin = new Vector2(15f, 15f);
            sRect.offsetMax = new Vector2(-15f, -75f);

            ScrollRect scrollRect = scrollObj.GetComponent<ScrollRect>();
            scrollRect.horizontal = true;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;

            // Viewport with RectMask2D (flawless non-stencil clipping)
            GameObject viewportObj = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewportObj.transform.SetParent(scrollObj.transform, false);
            RectTransform vRect = viewportObj.GetComponent<RectTransform>();
            vRect.anchorMin = Vector2.zero;
            vRect.anchorMax = Vector2.one;
            vRect.offsetMin = Vector2.zero;
            vRect.offsetMax = Vector2.zero;
            vRect.sizeDelta = Vector2.zero;
            scrollRect.viewport = vRect;

            // Content Container
            GameObject contentObj = new GameObject("Content", typeof(RectTransform));
            contentObj.transform.SetParent(viewportObj.transform, false);
            _treeContainer = contentObj.GetComponent<RectTransform>();
            _treeContainer.anchorMin = new Vector2(0f, 1f);
            _treeContainer.anchorMax = new Vector2(0f, 1f);
            _treeContainer.pivot = new Vector2(0f, 1f);
            _treeContainer.sizeDelta = new Vector2(1600f, 850f);
            _treeContainer.anchoredPosition = Vector2.zero;
            scrollRect.content = _treeContainer;

            // Tooltip Window
            BuildTooltip();
        }

        private void BuildTooltip()
        {
            _tooltipObj = new GameObject("BuildingTooltip", typeof(RectTransform), typeof(Image));
            _tooltipObj.transform.SetParent(_panelObj.transform, false);

            RectTransform tRect = _tooltipObj.GetComponent<RectTransform>();
            tRect.sizeDelta = new Vector2(340f, 210f);
            tRect.pivot = new Vector2(0f, 1f);

            Image tImg = _tooltipObj.GetComponent<Image>();
            tImg.color = new Color(0.08f, 0.06f, 0.05f, 0.98f);

            Outline tBorder = _tooltipObj.AddComponent<Outline>();
            tBorder.effectColor = new Color(0.85f, 0.72f, 0.35f, 0.95f);
            tBorder.effectDistance = new Vector2(2f, -2f);

            GameObject textObj = new GameObject("TooltipText", typeof(RectTransform), typeof(TextMeshProUGUI));
            textObj.transform.SetParent(_tooltipObj.transform, false);
            RectTransform txRect = textObj.GetComponent<RectTransform>();
            txRect.anchorMin = Vector2.zero;
            txRect.anchorMax = Vector2.one;
            txRect.offsetMin = new Vector2(12f, 12f);
            txRect.offsetMax = new Vector2(-12f, -12f);

            _tooltipText = textObj.GetComponent<TextMeshProUGUI>();
            _tooltipText.fontSize = 12.5f;
            _tooltipText.color = Color.white;
            _tooltipText.alignment = TextAlignmentOptions.TopLeft;

            _tooltipObj.SetActive(false);
        }

        public void Show(TownData town)
        {
            _currentTown = town;
            _panelObj.SetActive(true);
            _isVisible = true;
            RefreshTree();
        }

        public void Hide()
        {
            if (_panelObj != null) _panelObj.SetActive(false);
            if (_tooltipObj != null) _tooltipObj.SetActive(false);
            _isVisible = false;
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
            _townLevelText.text = $"Town Level: <b>{currentTownLevel}</b>  <size=65%><color=#D0C090>({_currentTown.townName})</color></size>";

            if (_currentTown.hasBuiltToday)
            {
                _buildLimitText.text = "<color=#FF6666>1/1 Built Today (Wait for tomorrow)</color>";
            }
            else
            {
                _buildLimitText.text = "<color=#66FF66>1 Construction Available Today</color>";
            }

            // Clear old visual nodes
            foreach (var obj in _spawnedNodeObjects)
            {
                if (obj != null) Destroy(obj);
            }
            _spawnedNodeObjects.Clear();

            var buildingTree = TownBuildingDatabase.GetBuildingTreeForFaction(_currentTown.faction);
            if (buildingTree == null) return;

            var gdm = GameDataManager.GetOrCreateInstance();
            int townOwner = _currentTown != null ? _currentTown.ownerPlayerIndex : 1;
            var playerRes = gdm?.GetResourcesForPlayer(townOwner);

            float colSpacing = 130f;
            float rowSpacing = 135f;
            float xOffset = 25f;
            float yOffset = -25f;

            // Spawn Building Nodes
            foreach (var building in buildingTree)
            {
                if (building == null) continue;

                Vector2 nodePos = new Vector2(xOffset + building.columnIndex * colSpacing, yOffset - building.rowIndex * rowSpacing);

                // If this building has prerequisites in the same column, spawn a downward connection arrow!
                if (building.rowIndex > 0)
                {
                    SpawnConnectorArrow(new Vector2(nodePos.x + 41f, nodePos.y + 80f));
                }

                GameObject nodeObj = new GameObject($"Node_{building.buildingId}", typeof(RectTransform), typeof(Image), typeof(Button));
                nodeObj.transform.SetParent(_treeContainer, false);
                _spawnedNodeObjects.Add(nodeObj);

                RectTransform nRect = nodeObj.GetComponent<RectTransform>();
                nRect.anchorMin = new Vector2(0f, 1f);
                nRect.anchorMax = new Vector2(0f, 1f);
                nRect.pivot = new Vector2(0f, 1f);
                nRect.sizeDelta = new Vector2(82f, 82f);
                nRect.anchoredPosition = nodePos;

                Image nodeBg = nodeObj.GetComponent<Image>();
                Outline nodeOutline = nodeObj.AddComponent<Outline>();

                bool isBuilt = _currentTown.HasBuilding(building.buildingId);
                bool canBuild = _currentTown.CanBuildBuilding(building, playerRes, out string failReason);

                // Styling based on state (Matching HoMM V Upgrade Tree Colors)
                if (isBuilt)
                {
                    nodeBg.color = new Color(0.16f, 0.28f, 0.14f, 1.0f); // Built Greenish Gold Opaque
                    nodeOutline.effectColor = new Color(0.9f, 0.8f, 0.3f, 0.95f);
                    nodeOutline.effectDistance = new Vector2(2f, -2f);
                }
                else if (canBuild)
                {
                    // Glowing Highlighted (Available to build)
                    nodeBg.color = new Color(0.12f, 0.28f, 0.48f, 1.0f); // Electric Blue/Cyan Glow Opaque
                    nodeOutline.effectColor = new Color(0.3f, 0.8f, 1f, 1f);
                    nodeOutline.effectDistance = new Vector2(3f, -3f);
                }
                else
                {
                    // Locked / Requirements not met
                    nodeBg.color = new Color(0.15f, 0.13f, 0.11f, 1.0f); // Dark Solid Charcoal
                    nodeOutline.effectColor = new Color(0.35f, 0.3f, 0.25f, 0.6f);
                    nodeOutline.effectDistance = new Vector2(1.5f, -1.5f);
                }

                // Text / Icon Symbol
                GameObject textObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                textObj.transform.SetParent(nodeObj.transform, false);
                RectTransform txRect = textObj.GetComponent<RectTransform>();
                txRect.anchorMin = Vector2.zero;
                txRect.anchorMax = Vector2.one;
                txRect.offsetMin = new Vector2(4f, 4f);
                txRect.offsetMax = new Vector2(-4f, -4f);

                TextMeshProUGUI label = textObj.GetComponent<TextMeshProUGUI>();
                label.alignment = TextAlignmentOptions.Center;
                label.fontSize = 11f;
                label.fontStyle = FontStyles.Bold;
                label.textWrappingMode = TextWrappingModes.Normal;
                label.raycastTarget = false;

                string statusBadge = isBuilt ? "<color=#66FF66>✓</color> " : (canBuild ? "<color=#88DDFF>★</color> " : "<color=#888888>🔒</color> ");
                label.text = $"{statusBadge}<size=18>{building.iconSymbol}</size>\n<size=9.5><b>{building.buildingName}</b></size>";

                // Click to Build Listener
                Button nodeBtn = nodeObj.GetComponent<Button>();
                var curBuilding = building;
                nodeBtn.onClick.AddListener(() =>
                {
                    OnBuildingNodeClicked(curBuilding);
                });

                // Hover Tooltip Trigger
                AddTooltipTrigger(nodeObj, building, isBuilt, canBuild, failReason);
            }
        }

        private void SpawnConnectorArrow(Vector2 pos)
        {
            GameObject arrowObj = new GameObject("Arrow", typeof(RectTransform), typeof(TextMeshProUGUI));
            arrowObj.transform.SetParent(_treeContainer, false);
            _spawnedNodeObjects.Add(arrowObj);

            RectTransform aRect = arrowObj.GetComponent<RectTransform>();
            aRect.anchorMin = new Vector2(0f, 1f);
            aRect.anchorMax = new Vector2(0f, 1f);
            aRect.pivot = new Vector2(0.5f, 0.5f);
            aRect.sizeDelta = new Vector2(30f, 30f);
            aRect.anchoredPosition = pos;

            TextMeshProUGUI arrowTxt = arrowObj.GetComponent<TextMeshProUGUI>();
            arrowTxt.alignment = TextAlignmentOptions.Center;
            arrowTxt.fontSize = 18;
            arrowTxt.color = new Color(0.7f, 0.55f, 0.3f, 0.85f);
            arrowTxt.raycastTarget = false;
            arrowTxt.text = "▼";
        }

        private void OnBuildingNodeClicked(TownBuildingDefinition building)
        {
            if (_currentTown == null || building == null) return;
            var gdm = GameDataManager.GetOrCreateInstance();
            int townOwner = _currentTown != null ? _currentTown.ownerPlayerIndex : 1;
            var playerRes = gdm?.GetResourcesForPlayer(townOwner);

            if (_currentTown.BuildBuilding(building, playerRes))
            {
                // Play build sound effect
                if (HommClone.Audio.AudioManager.Instance != null)
                {
                    HommClone.Audio.AudioManager.Instance.PlayNotificationSound();
                }

                // Update UI everywhere
                RefreshTree();
                var townScreen = TownScreenUI.Instance;
                if (townScreen != null) townScreen.RefreshScreen();

                var resUI = FindFirstObjectByType<HommClone.UI.ResourceBarUI>();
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

        private void AddTooltipTrigger(GameObject obj, TownBuildingDefinition building, bool isBuilt, bool canBuild, string failReason)
        {
            var trigger = obj.AddComponent<EventTrigger>();

            var enter = new EventTrigger.Entry();
            enter.eventID = EventTriggerType.PointerEnter;
            enter.callback.AddListener((data) => ShowTooltip(building, isBuilt, canBuild, failReason));
            trigger.triggers.Add(enter);

            var exit = new EventTrigger.Entry();
            exit.eventID = EventTriggerType.PointerExit;
            exit.callback.AddListener((data) => HideTooltip());
            trigger.triggers.Add(exit);
        }

        private void ShowTooltip(TownBuildingDefinition building, bool isBuilt, bool canBuild, string failReason)
        {
            if (building == null || _tooltipObj == null) return;

            string statusString = "";
            if (isBuilt)
            {
                statusString = "<color=#FFD700><b>Building has already been constructed</b></color>";
            }
            else if (canBuild)
            {
                statusString = "<color=#55FF55><b>Building can be built</b></color>";
            }
            else
            {
                statusString = $"<color=#FF5555><b>Cannot build: {failReason}</b></color>";
            }

            string reqLvl = building.townLevelRequired > 0 ? $"\n<color=#FFCC00>Required Town Level: {building.townLevelRequired}</color>" : "";
            string prereqs = "";
            if (building.prerequisiteBuildingIds != null && building.prerequisiteBuildingIds.Count > 0)
            {
                List<string> pNames = new List<string>();
                foreach (var pId in building.prerequisiteBuildingIds)
                {
                    var pDef = TownBuildingDatabase.GetBuildingById(pId);
                    bool hasP = _currentTown != null && _currentTown.HasBuilding(pId);
                    string color = hasP ? "#66FF66" : "#FF6666";
                    pNames.Add($"<color={color}>{(pDef != null ? pDef.buildingName : pId)}</color>");
                }
                prereqs = $"\nPrerequisites: {string.Join(", ", pNames)}";
            }

            _tooltipText.text = $"<size=15><b>{building.iconSymbol} {building.buildingName}</b></size>\n" +
                               $"<color=#CCCCCC><size=11>{building.description}</size></color>\n\n" +
                               $"<b>Cost:</b> {building.cost.GetFormattedCost()}" +
                               $"{reqLvl}{prereqs}\n\n" +
                               $"{statusString}";

            _tooltipObj.SetActive(true);
        }

        private void HideTooltip()
        {
            if (_tooltipObj != null) _tooltipObj.SetActive(false);
        }
    }
}
