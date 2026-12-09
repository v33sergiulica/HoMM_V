using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;
using HommClone.Heroes;
using HommClone.World;

namespace HommClone.UI
{
    /// <summary>
    /// HoMM V Weathered-Parchment & Dark-Iron Adventure Skill Tree UI.
    /// Opened from HeroCharacterSheetUI's Skill Tree button to spend adventure skill tokens
    /// on movement, pathfinding, scouting, and stealth branches.
    /// </summary>
    public class AdventureSkillTreeUI : MonoBehaviour
    {
        public static AdventureSkillTreeUI Instance { get; private set; }

        private GameObject _panel;
        private TextMeshProUGUI _titleText;
        private TextMeshProUGUI _tokenText;
        private Transform _nodeContainer;
        private GameObject _tooltipObj;
        private TextMeshProUGUI _tooltipText;

        private HeroData _currentHero;
        private bool _returnToHeroSheet = false;

        private readonly Dictionary<string, GameObject> _nodeUIObjects = new Dictionary<string, GameObject>();

        public bool IsOpen => _panel != null && _panel.activeSelf;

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

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!IsOpen || Keyboard.current == null) return;
            if (Keyboard.current.escapeKey.wasPressedThisFrame && !MedievalUITheme.WasEscapeConsumedThisFrame)
            {
                MedievalUITheme.ConsumeEscapeThisFrame();
                Hide();
            }
        }

        public static AdventureSkillTreeUI GetOrCreateInstance()
        {
            if (Instance == null)
            {
                var existing = FindFirstObjectByType<AdventureSkillTreeUI>();
                if (existing != null)
                {
                    Instance = existing;
                }
                else
                {
                    GameObject uiObj = new GameObject("AdventureSkillTreeUI");
                    Instance = uiObj.AddComponent<AdventureSkillTreeUI>();
                }
            }
            return Instance;
        }

        private void BuildUI()
        {
            if (_panel != null) return;

            GameObject canvasObj = new GameObject("AdventureSkillTree_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObj.transform.SetParent(transform, false);

            Canvas canvas = canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 101;
            MedievalUITheme.ConfigureCanvasScaler(canvasObj.GetComponent<CanvasScaler>());

            // Full-screen dim backdrop (_panel preserves SetActive semantics)
            _panel = new GameObject("AdventureSkillTreeRoot", typeof(RectTransform), typeof(Image), typeof(Button));
            _panel.transform.SetParent(canvasObj.transform, false);
            StretchFull(_panel.GetComponent<RectTransform>());
            _panel.GetComponent<Image>().color = new Color(0.03f, 0.02f, 0.02f, 0.74f);
            _panel.GetComponent<Button>().onClick.AddListener(Hide);

            // Centered HoMM V Weathered Parchment Card (860x580)
            GameObject dialogCard = new GameObject("AdventureSkillTreePanel", typeof(RectTransform), typeof(Image), typeof(Shadow));
            dialogCard.transform.SetParent(_panel.transform, false);
            RectTransform panelRect = dialogCard.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = Vector2.zero;
            panelRect.sizeDelta = new Vector2(860f, 580f);

            MedievalUITheme.ApplyParchmentPanel(dialogCard.GetComponent<Image>(), rolledScroll: true);
            Shadow sh = dialogCard.GetComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.84f);
            sh.effectDistance = new Vector2(6f, -8f);

            // Header Strip
            GameObject headerStrip = new GameObject("HeaderStrip", typeof(RectTransform));
            headerStrip.transform.SetParent(dialogCard.transform, false);
            RectTransform hsRect = headerStrip.GetComponent<RectTransform>();
            hsRect.anchorMin = new Vector2(0f, 1f);
            hsRect.anchorMax = new Vector2(1f, 1f);
            hsRect.pivot = new Vector2(0.5f, 1f);
            hsRect.anchoredPosition = new Vector2(0f, -14f);
            hsRect.sizeDelta = new Vector2(0f, 44f);

            GameObject titleObj = new GameObject("TitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(headerStrip.transform, false);
            RectTransform titleRect = titleObj.GetComponent<RectTransform>();
            titleRect.anchorMin = Vector2.zero;
            titleRect.anchorMax = Vector2.one;
            titleRect.offsetMin = new Vector2(26f, 0f);
            titleRect.offsetMax = new Vector2(-68f, 0f);

            _titleText = titleObj.GetComponent<TextMeshProUGUI>();
            _titleText.fontSize = 22f;
            _titleText.fontStyle = FontStyles.Bold;
            _titleText.alignment = TextAlignmentOptions.MidlineLeft;
            _titleText.color = MedievalUITheme.InkDark;
            _titleText.text = "Adventure & Navigation Skill Tree";
            _titleText.raycastTarget = false;

            // Crimson Wax-Seal Close Button (Top-Right)
            GameObject closeBtnObj = new GameObject("CloseButton", typeof(RectTransform), typeof(Image), typeof(Button));
            closeBtnObj.transform.SetParent(headerStrip.transform, false);
            RectTransform closeRect = closeBtnObj.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(1f, 0.5f);
            closeRect.anchorMax = new Vector2(1f, 0.5f);
            closeRect.pivot = new Vector2(1f, 0.5f);
            closeRect.anchoredPosition = new Vector2(-22f, 0f);
            closeRect.sizeDelta = new Vector2(36f, 36f);

            Button closeBtn = closeBtnObj.GetComponent<Button>();
            MedievalUITheme.ApplyCloseButton(closeBtn);
            closeBtn.onClick.AddListener(Hide);

            // Token Counter Ribbon (Dark-Iron Pill)
            GameObject tokenPill = new GameObject("TokenBanner", typeof(RectTransform), typeof(Image));
            tokenPill.transform.SetParent(dialogCard.transform, false);
            RectTransform tpRect = tokenPill.GetComponent<RectTransform>();
            tpRect.anchorMin = new Vector2(0f, 1f);
            tpRect.anchorMax = new Vector2(1f, 1f);
            tpRect.pivot = new Vector2(0.5f, 1f);
            tpRect.anchoredPosition = new Vector2(0f, -62f);
            tpRect.sizeDelta = new Vector2(-44f, 36f);
            MedievalUITheme.ApplyIronPanel(tokenPill.GetComponent<Image>());

            GameObject tokenObj = new GameObject("TokenText", typeof(RectTransform), typeof(TextMeshProUGUI));
            tokenObj.transform.SetParent(tokenPill.transform, false);
            StretchFull(tokenObj.GetComponent<RectTransform>());
            _tokenText = tokenObj.GetComponent<TextMeshProUGUI>();
            _tokenText.fontSize = 14.5f;
            _tokenText.alignment = TextAlignmentOptions.Center;
            _tokenText.color = MedievalUITheme.IvoryLight;
            _tokenText.text = "Available Skill Tokens: 0";
            _tokenText.raycastTarget = false;

            // Recessed Dark Inner Well for Skill Tree Nodes
            GameObject containerObj = new GameObject("NodeContainer", typeof(RectTransform), typeof(Image));
            containerObj.transform.SetParent(dialogCard.transform, false);
            _nodeContainer = containerObj.transform;

            RectTransform containerRect = containerObj.GetComponent<RectTransform>();
            containerRect.anchorMin = Vector2.zero;
            containerRect.anchorMax = Vector2.one;
            containerRect.offsetMin = new Vector2(22f, 24f);
            containerRect.offsetMax = new Vector2(-22f, -108f);
            MedievalUITheme.ApplyInnerWell(containerObj.GetComponent<Image>());

            // Floating Tooltip Popup
            BuildTooltipUI(dialogCard.transform);
        }

        private void BuildTooltipUI(Transform parent)
        {
            _tooltipObj = new GameObject("SkillTooltip", typeof(RectTransform), typeof(Image), typeof(Shadow));
            _tooltipObj.transform.SetParent(parent, false);

            RectTransform ttRect = _tooltipObj.GetComponent<RectTransform>();
            ttRect.anchorMin = new Vector2(0.5f, 0.5f);
            ttRect.anchorMax = new Vector2(0.5f, 0.5f);
            ttRect.pivot = new Vector2(0.5f, 0f);
            ttRect.sizeDelta = new Vector2(310f, 108f);

            Image ttImg = _tooltipObj.GetComponent<Image>();
            MedievalUITheme.ApplyIronPanel(ttImg);
            ttImg.raycastTarget = false;

            Shadow sh = _tooltipObj.GetComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(3f, -5f);

            GameObject txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(_tooltipObj.transform, false);
            RectTransform txtRect = txtObj.GetComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = new Vector2(14f, 10f);
            txtRect.offsetMax = new Vector2(-14f, -10f);

            _tooltipText = txtObj.GetComponent<TextMeshProUGUI>();
            _tooltipText.fontSize = 12.5f;
            _tooltipText.color = MedievalUITheme.IvoryLight;
            _tooltipText.alignment = TextAlignmentOptions.TopLeft;
            _tooltipText.textWrappingMode = TextWrappingModes.Normal;
            _tooltipText.raycastTarget = false;

            _tooltipObj.SetActive(false);
        }

        public void Show(HeroData hero = null, bool returnToHeroSheet = false)
        {
            if (hero == null)
            {
                var manager = GameDataManager.GetOrCreateInstance();
                hero = manager != null ? manager.GetActiveHero() : null;
            }
            if (hero == null) return;

            _currentHero = hero;
            _returnToHeroSheet = returnToHeroSheet;
            if (_currentHero.unlockedAdventureSkills == null)
            {
                _currentHero.unlockedAdventureSkills = new List<string>();
            }

            if (_panel == null) BuildUI();
            _panel.SetActive(true);
            HideTooltip();
            RefreshUI();
        }

        public void Hide()
        {
            bool shouldReturn = _returnToHeroSheet;
            _returnToHeroSheet = false;

            if (_panel != null) _panel.SetActive(false);
            if (_tooltipObj != null) _tooltipObj.SetActive(false);

            if (shouldReturn && _currentHero != null)
            {
                HeroCharacterSheetUI.GetOrCreateInstance().ShowWindow(_currentHero);
            }
        }

        public void RefreshUI()
        {
            if (_currentHero == null) return;

            int tokens = _currentHero.adventureSkillTokens;
            string safeHero = MedievalUITheme.SanitizeAscii(_currentHero.heroName);
            string tokCol = tokens > 0 ? MedievalUITheme.HexEmerald : MedievalUITheme.HexMuted;
            _tokenText.text = $"<color={MedievalUITheme.HexGold}><b>{safeHero}</b></color>   |   Available Skill Tokens: <color={tokCol}><b>{tokens}</b></color>";

            foreach (Transform child in _nodeContainer)
            {
                Destroy(child.gameObject);
            }
            _nodeUIObjects.Clear();

            var allNodes = AdventureSkillTree.GetAllNodes();
            if (allNodes == null) return;

            // Grid: 3 Columns (X: 0, 1, 2), 3 Rows (Y: 0, 1, 2) cleanly centered in 816x448 well
            const float cardW = 224f;
            const float cardH = 112f;
            const float colPitch = 264f;
            const float rowPitch = 136f;
            Vector2 startPos = new Vector2(-colPitch, rowPitch);

            var posById = new Dictionary<string, Vector2>();
            foreach (var node in allNodes)
            {
                if (node == null) continue;
                posById[node.id] = new Vector2(startPos.x + node.uiGridPos.x * colPitch, startPos.y - node.uiGridPos.y * rowPitch);
            }

            // 1. Spawn chunky bronze rightward arrows connecting prerequisites
            foreach (var node in allNodes)
            {
                if (node == null || string.IsNullOrEmpty(node.prerequisiteId)) continue;
                if (!posById.TryGetValue(node.prerequisiteId, out Vector2 srcPos)) continue;
                Vector2 dstPos = posById[node.id];

                GameObject arrowObj = new GameObject($"Arrow_{node.id}", typeof(RectTransform), typeof(Image));
                arrowObj.transform.SetParent(_nodeContainer, false);
                RectTransform aRect = arrowObj.GetComponent<RectTransform>();
                aRect.anchorMin = new Vector2(0.5f, 0.5f);
                aRect.anchorMax = new Vector2(0.5f, 0.5f);
                aRect.pivot = new Vector2(0.5f, 0.5f);
                aRect.anchoredPosition = (srcPos + dstPos) * 0.5f;
                aRect.sizeDelta = new Vector2(36f, 24f);
                Image aImg = arrowObj.GetComponent<Image>();
                aImg.sprite = MedievalUITheme.ArrowRightChunky;
                aImg.preserveAspect = true;
                aImg.raycastTarget = false;
            }

            // 2. Spawn themed Adventure Skill Node cards with procedural icons
            foreach (var node in allNodes)
            {
                if (node == null) continue;
                Vector2 nodePos = posById[node.id];

                GameObject nodeObj = new GameObject($"Node_{node.id}", typeof(RectTransform), typeof(Image), typeof(Button));
                nodeObj.transform.SetParent(_nodeContainer, false);
                _nodeUIObjects[node.id] = nodeObj;

                RectTransform nRect = nodeObj.GetComponent<RectTransform>();
                nRect.anchorMin = new Vector2(0.5f, 0.5f);
                nRect.anchorMax = new Vector2(0.5f, 0.5f);
                nRect.pivot = new Vector2(0.5f, 0.5f);
                nRect.sizeDelta = new Vector2(cardW, cardH);
                nRect.anchoredPosition = nodePos;

                bool isUnlocked = _currentHero.unlockedAdventureSkills.Contains(node.id);
                bool hasPrereq = string.IsNullOrEmpty(node.prerequisiteId) || _currentHero.unlockedAdventureSkills.Contains(node.prerequisiteId);
                bool canAfford = tokens >= node.tokenCost;
                bool isAvailable = !isUnlocked && hasPrereq && canAfford;

                Image bgImg = nodeObj.GetComponent<Image>();
                bgImg.type = Image.Type.Sliced;
                bgImg.sprite = isUnlocked
                    ? MedievalUITheme.TileFrameBuilt
                    : (isAvailable ? MedievalUITheme.TileFrameBuildable : MedievalUITheme.DarkIronPanelSprite);
                bgImg.color = (!isUnlocked && !isAvailable) ? new Color(0.72f, 0.68f, 0.64f, 0.88f) : Color.white;

                // Left Procedural Icon Well (58x58)
                GameObject iconWell = new GameObject("IconWell", typeof(RectTransform), typeof(Image));
                iconWell.transform.SetParent(nodeObj.transform, false);
                RectTransform iwRect = iconWell.GetComponent<RectTransform>();
                iwRect.anchorMin = new Vector2(0f, 0.5f);
                iwRect.anchorMax = new Vector2(0f, 0.5f);
                iwRect.pivot = new Vector2(0f, 0.5f);
                iwRect.anchoredPosition = new Vector2(12f, 0f);
                iwRect.sizeDelta = new Vector2(58f, 58f);
                MedievalUITheme.ApplyInnerWell(iconWell.GetComponent<Image>());

                GameObject iconImgObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconImgObj.transform.SetParent(iconWell.transform, false);
                RectTransform iiRect = iconImgObj.GetComponent<RectTransform>();
                iiRect.anchorMin = Vector2.zero;
                iiRect.anchorMax = Vector2.one;
                iiRect.offsetMin = new Vector2(4f, 4f);
                iiRect.offsetMax = new Vector2(-4f, -4f);
                Image icImg = iconImgObj.GetComponent<Image>();
                icImg.sprite = MedievalUITheme.GetAdventureSkillIcon(node.id);
                icImg.preserveAspect = true;
                icImg.color = (!isUnlocked && !isAvailable) ? new Color(0.60f, 0.56f, 0.52f, 0.85f) : Color.white;
                icImg.raycastTarget = false;

                // Top-Right State Badge (Checkmark or Lock)
                if (isUnlocked || !isAvailable)
                {
                    GameObject stBadge = new GameObject("StateBadge", typeof(RectTransform), typeof(Image));
                    stBadge.transform.SetParent(nodeObj.transform, false);
                    RectTransform sbRect = stBadge.GetComponent<RectTransform>();
                    sbRect.anchorMin = new Vector2(1f, 1f);
                    sbRect.anchorMax = new Vector2(1f, 1f);
                    sbRect.pivot = new Vector2(1f, 1f);
                    sbRect.anchoredPosition = new Vector2(-8f, -8f);
                    sbRect.sizeDelta = new Vector2(18f, 18f);
                    Image sbImg = stBadge.GetComponent<Image>();
                    sbImg.sprite = isUnlocked ? MedievalUITheme.IconCheck : MedievalUITheme.IconLock;
                    sbImg.preserveAspect = true;
                    sbImg.raycastTarget = false;
                }

                // Text Block (Right of icon)
                GameObject labelObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                labelObj.transform.SetParent(nodeObj.transform, false);
                RectTransform lRect = labelObj.GetComponent<RectTransform>();
                lRect.anchorMin = Vector2.zero;
                lRect.anchorMax = Vector2.one;
                lRect.offsetMin = new Vector2(78f, 10f);
                lRect.offsetMax = new Vector2(-28f, -10f);

                var label = labelObj.GetComponent<TextMeshProUGUI>();
                label.fontSize = 13f;
                label.alignment = TextAlignmentOptions.TopLeft;
                label.textWrappingMode = TextWrappingModes.Normal;
                label.raycastTarget = false;

                string titleHex = isUnlocked ? MedievalUITheme.HexGold : (isAvailable ? MedievalUITheme.HexEmerald : MedievalUITheme.HexMuted);
                string safeName = MedievalUITheme.SanitizeAscii(node.name);
                string safeDesc = MedievalUITheme.SanitizeAscii(node.description);
                label.text = $"<color={titleHex}><b>{safeName}</b></color>\n<size=10.5><color={MedievalUITheme.HexIvory}>{safeDesc}</color></size>";

                // Bottom-Right Roman Numeral Token Cost Badge
                GameObject badgeObj = new GameObject("CostBadge", typeof(RectTransform), typeof(TextMeshProUGUI));
                badgeObj.transform.SetParent(nodeObj.transform, false);
                RectTransform bRect = badgeObj.GetComponent<RectTransform>();
                bRect.anchorMin = new Vector2(1f, 0f);
                bRect.anchorMax = new Vector2(1f, 0f);
                bRect.pivot = new Vector2(1f, 0f);
                bRect.anchoredPosition = new Vector2(-8f, 6f);
                bRect.sizeDelta = new Vector2(36f, 20f);

                var bText = badgeObj.GetComponent<TextMeshProUGUI>();
                bText.fontSize = 13f;
                bText.fontStyle = FontStyles.Bold;
                bText.alignment = TextAlignmentOptions.BottomRight;
                bText.color = isUnlocked ? MedievalUITheme.GoldHighlight : (isAvailable ? MedievalUITheme.EmeraldBright : MedievalUITheme.IvoryMuted);
                bText.text = node.tokenCost == 1 ? "I" : (node.tokenCost == 2 ? "II" : "III");
                bText.raycastTarget = false;

                Button btn = nodeObj.GetComponent<Button>();
                btn.onClick.RemoveAllListeners();
                btn.interactable = isAvailable;
                if (isAvailable)
                {
                    var curNode = node;
                    btn.onClick.AddListener(() => UnlockNode(curNode));
                }

                var trigger = nodeObj.AddComponent<UnityEngine.EventSystems.EventTrigger>();
                var entryEnter = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter };
                var hoverNode = node;
                entryEnter.callback.AddListener((_) => ShowTooltip(hoverNode, nodePos));
                trigger.triggers.Add(entryEnter);

                var entryExit = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerExit };
                entryExit.callback.AddListener((_) => HideTooltip());
                trigger.triggers.Add(entryExit);
            }
        }

        private void UnlockNode(AdventureSkillNode node)
        {
            if (_currentHero == null || node == null) return;
            if (_currentHero.adventureSkillTokens < node.tokenCost) return;

            _currentHero.adventureSkillTokens -= node.tokenCost;
            _currentHero.unlockedAdventureSkills.Add(node.id);
            _currentHero.currentMovementPoints = _currentHero.GetEffectiveMaxMovementPoints();

            Debug.Log($"[AdventureSkillTree] Hero '{_currentHero.heroName}' unlocked '{node.name}'!");
            RefreshUI();
        }

        private void ShowTooltip(AdventureSkillNode node, Vector2 nodePos)
        {
            if (_tooltipObj == null || node == null) return;

            string reqName = string.IsNullOrEmpty(node.prerequisiteId)
                ? "None"
                : MedievalUITheme.SanitizeAscii(AdventureSkillTree.GetNodeById(node.prerequisiteId)?.name ?? "None");
            string safeName = MedievalUITheme.SanitizeAscii(node.name);
            string safeDesc = MedievalUITheme.SanitizeAscii(node.description);
            _tooltipText.text = $"<color={MedievalUITheme.HexGold}><b>{safeName}</b></color>  <size=11><color={MedievalUITheme.HexBronze}>(Cost: {node.tokenCost} Token{(node.tokenCost == 1 ? "" : "s")})</color></size>\n" +
                                $"<color={MedievalUITheme.HexIvory}>{safeDesc}</color>\n" +
                                $"<color={MedievalUITheme.HexMuted}>Prerequisite: {reqName}</color>";

            RectTransform ttRect = _tooltipObj.GetComponent<RectTransform>();
            float yOffset = nodePos.y > 40f ? -110f : 72f;
            ttRect.pivot = nodePos.y > 40f ? new Vector2(0.5f, 1f) : new Vector2(0.5f, 0f);
            ttRect.anchoredPosition = new Vector2(Mathf.Clamp(nodePos.x, -250f, 250f), nodePos.y + yOffset - 36f);
            _tooltipObj.SetActive(true);
            _tooltipObj.transform.SetAsLastSibling();
        }

        private void HideTooltip()
        {
            if (_tooltipObj != null) _tooltipObj.SetActive(false);
        }

        private static void StretchFull(RectTransform rect)
        {
            if (rect == null) return;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
