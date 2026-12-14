using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;
using HommClone.World;

namespace HommClone.UI
{
    /// <summary>
    /// HoMM V medieval right-click inspection card for World Map objects
    /// (Landmarks, Mines, Towns, Shrines, Dwellings, Artifacts, Pickables, Chests, Heroes).
    /// Sizes dynamically to content with zero wasted vertical space.
    /// </summary>
    public class WorldObjectInfoUI : MonoBehaviour
    {
        public static WorldObjectInfoUI Instance { get; private set; }

        private const float CardWidth = 400f;
        private const float OuterPad = 12f;
        private const float HeaderHeight = 56f;
        private const float DividerHeight = 10f;
        private const float WellPad = 14f;
        private const float IconSize = 54f;
        private const float BadgeHeight = 26f;

        private GameObject _canvasObj;
        private GameObject _panel;
        private RectTransform _panelRect;
        private Image _panelBg;
        private Outline _panelOutline;

        private TextMeshProUGUI _categoryText;
        private TextMeshProUGUI _titleText;

        private RectTransform _wellRect;
        private GameObject _iconFrameObj;
        private RectTransform _iconFrameRect;
        private Image _iconImg;
        private Outline _iconOutline;
        private TextMeshProUGUI _descText;
        private RectTransform _descRect;

        private GameObject _badgeObj;
        private RectTransform _badgeRect;
        private Image _badgeBg;
        private Outline _badgeOutline;
        private TextMeshProUGUI _badgeText;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            BuildUI();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (!IsShowing) return;

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                HideInfo();
                MedievalUITheme.ConsumeEscapeThisFrame();
            }
        }

        public static WorldObjectInfoUI GetOrCreateInstance()
        {
            if (Instance == null)
            {
                var existing = FindFirstObjectByType<WorldObjectInfoUI>();
                if (existing != null)
                {
                    Instance = existing;
                }
                else
                {
                    GameObject obj = new GameObject("WorldObjectInfoUI_Manager");
                    Instance = obj.AddComponent<WorldObjectInfoUI>();
                }
            }
            return Instance;
        }

        public bool IsShowing => _canvasObj != null && _canvasObj.activeSelf && _panel != null && _panel.activeSelf;

        public void ShowCard(WorldObjectInfo.ObjectInfoCardData data)
        {
            var monUI = MonsterInspectionUI.Instance;
            if (monUI != null && monUI.IsOpen)
            {
                monUI.HideWindow();
            }

            if (_canvasObj == null || _panel == null) BuildUI();

            // Activate before measuring TMP text metrics so OnEnable/font initialization has run on first open
            _canvasObj.SetActive(true);
            _panel.SetActive(true);

            Color accent = data.AccentColor.a > 0.01f ? data.AccentColor : MedievalUITheme.GoldHighlight;
            string safeTitle = MedievalUITheme.SanitizeAscii(string.IsNullOrEmpty(data.Title) ? "World Structure" : data.Title);
            string safeCat = MedievalUITheme.SanitizeAscii(string.IsNullOrEmpty(data.Category) ? "ADVENTURE MAP" : data.Category);
            string safeDesc = MedievalUITheme.SanitizeAscii(data.Description ?? "");

            _categoryText.text = safeCat.ToUpperInvariant();
            _titleText.text = $"<b>{safeTitle}</b>";
            _titleText.color = MedievalUITheme.GoldHighlight;
            _panelOutline.effectColor = Color.Lerp(MedievalUITheme.GoldHighlight, accent, 0.35f);

            bool hasIcon = data.Icon != null;
            _iconFrameObj.SetActive(hasIcon);
            if (hasIcon)
            {
                _iconImg.sprite = data.Icon;
                _iconImg.color = Color.white;
                _iconOutline.effectColor = accent;
            }

            float innerWellWidth = CardWidth - OuterPad * 2f;
            float descLeft = hasIcon ? (WellPad + IconSize + 14f) : WellPad;
            float descWidth = innerWellWidth - descLeft - WellPad;

            _descText.text = safeDesc;
            _descText.ForceMeshUpdate();
            Vector2 pref = _descText.GetPreferredValues(safeDesc, descWidth, 0f);
            float textHeight = Mathf.Max(24f, Mathf.Ceil(pref.y + 4f));
            float minWellContentH = hasIcon ? Mathf.Max(IconSize, textHeight) : textHeight;
            float wellHeight = Mathf.Clamp(minWellContentH + WellPad * 2f, 64f, 260f);

            // Position inner well tightly beneath header + divider
            float wellTopY = -(OuterPad + HeaderHeight + DividerHeight + 6f);
            _wellRect.anchoredPosition = new Vector2(0f, wellTopY);
            _wellRect.sizeDelta = new Vector2(innerWellWidth, wellHeight);

            if (hasIcon)
            {
                _iconFrameRect.anchoredPosition = new Vector2(WellPad, 0f);
            }

            _descRect.anchorMin = new Vector2(0f, 0.5f);
            _descRect.anchorMax = new Vector2(0f, 0.5f);
            _descRect.pivot = new Vector2(0f, 0.5f);
            _descRect.anchoredPosition = new Vector2(descLeft, 0f);
            _descRect.sizeDelta = new Vector2(descWidth, Mathf.Min(textHeight, wellHeight - WellPad * 2f + 4f));

            // Optional Status / Owner Pill
            bool hasBadge = !string.IsNullOrEmpty(data.BadgeText);
            _badgeObj.SetActive(hasBadge);
            float badgeBlockH = 0f;
            if (hasBadge)
            {
                string safeBadge = MedievalUITheme.SanitizeAscii(data.BadgeText).ToUpperInvariant();
                _badgeText.text = $"<b>{safeBadge}</b>";
                _badgeText.color = Color.Lerp(data.BadgeColor, Color.white, 0.35f);
                _badgeBg.color = new Color(data.BadgeColor.r * 0.24f, data.BadgeColor.g * 0.24f, data.BadgeColor.b * 0.24f, 0.94f);
                _badgeOutline.effectColor = new Color(data.BadgeColor.r, data.BadgeColor.g, data.BadgeColor.b, 0.85f);

                _badgeText.ForceMeshUpdate();
                float pillW = Mathf.Clamp(_badgeText.preferredWidth + 28f, 124f, innerWellWidth - 16f);
                float badgeTopY = wellTopY - wellHeight - 10f;
                _badgeRect.anchoredPosition = new Vector2(0f, badgeTopY);
                _badgeRect.sizeDelta = new Vector2(pillW, BadgeHeight);
                badgeBlockH = 10f + BadgeHeight;
            }

            float totalHeight = OuterPad + HeaderHeight + DividerHeight + 6f + wellHeight + badgeBlockH + OuterPad + 4f;
            _panelRect.sizeDelta = new Vector2(CardWidth, totalHeight);
            _panelRect.anchoredPosition = new Vector2(0f, 36f);

            _canvasObj.SetActive(true);
            _panel.SetActive(true);
        }

        public void ShowInfo(string title, string description, Sprite icon = null, Color? accentColor = null)
        {
            ShowCard(new WorldObjectInfo.ObjectInfoCardData
            {
                Title = title,
                Category = "ADVENTURE MAP",
                Description = description,
                BadgeText = "",
                BadgeColor = MedievalUITheme.GoldHighlight,
                Icon = icon,
                AccentColor = accentColor.HasValue ? accentColor.Value : MedievalUITheme.GoldHighlight
            });
        }

        public void HideInfo()
        {
            if (_panel != null) _panel.SetActive(false);
            if (_canvasObj != null) _canvasObj.SetActive(false);
        }

        private void BuildUI()
        {
            if (_canvasObj != null) return;

            _canvasObj = new GameObject("WorldObjectInfo_Canvas");
            _canvasObj.transform.SetParent(transform, false);

            Canvas canvas = _canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 112;

            CanvasScaler scaler = _canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            _canvasObj.AddComponent<GraphicRaycaster>();

            // Click-outside dismiss backdrop (left-click & right-click)
            GameObject dismissObj = new GameObject("DismissBackdrop", typeof(RectTransform), typeof(Image));
            dismissObj.transform.SetParent(_canvasObj.transform, false);
            RectTransform dRect = dismissObj.GetComponent<RectTransform>();
            dRect.anchorMin = Vector2.zero;
            dRect.anchorMax = Vector2.one;
            dRect.offsetMin = Vector2.zero;
            dRect.offsetMax = Vector2.zero;
            dRect.localScale = Vector3.one;

            Image dImg = dismissObj.GetComponent<Image>();
            dImg.color = new Color(0f, 0f, 0f, 0.24f);
            dImg.raycastTarget = true;

            EventTrigger dTrigger = dismissObj.AddComponent<EventTrigger>();
            EventTrigger.Entry ptrDown = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            ptrDown.callback.AddListener(_ => HideInfo());
            dTrigger.triggers.Add(ptrDown);

            // Outer Beveled Dark-Iron Card
            _panel = new GameObject("InfoPanel", typeof(RectTransform), typeof(Image));
            _panel.transform.SetParent(_canvasObj.transform, false);

            _panelRect = _panel.GetComponent<RectTransform>();
            _panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            _panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            _panelRect.pivot = new Vector2(0.5f, 0.5f);
            _panelRect.anchoredPosition = new Vector2(0f, 36f);
            _panelRect.sizeDelta = new Vector2(CardWidth, 190f);
            _panelRect.localScale = Vector3.one;

            _panelBg = _panel.GetComponent<Image>();
            MedievalUITheme.ApplyIronPanel(_panelBg);
            _panelBg.raycastTarget = true;

            _panelOutline = _panel.AddComponent<Outline>();
            _panelOutline.effectColor = MedievalUITheme.GoldHighlight;
            _panelOutline.effectDistance = new Vector2(1.8f, -1.8f);

            Shadow panelShadow = _panel.AddComponent<Shadow>();
            panelShadow.effectColor = new Color(0f, 0f, 0f, 0.72f);
            panelShadow.effectDistance = new Vector2(0f, -6f);

            // Subtle Ornate Corner Accents (4 brass rivets)
            AddCornerRivet(_panel.transform, new Vector2(0f, 1f), new Vector2(7f, -7f));
            AddCornerRivet(_panel.transform, new Vector2(0f, 0f), new Vector2(7f, 7f));
            AddCornerRivet(_panel.transform, new Vector2(1f, 0f), new Vector2(-7f, 7f));

            // Title Header Bar
            GameObject headerBar = new GameObject("HeaderBar", typeof(RectTransform), typeof(Image));
            headerBar.transform.SetParent(_panel.transform, false);
            RectTransform hbRect = headerBar.GetComponent<RectTransform>();
            hbRect.anchorMin = new Vector2(0f, 1f);
            hbRect.anchorMax = new Vector2(1f, 1f);
            hbRect.pivot = new Vector2(0.5f, 1f);
            hbRect.anchoredPosition = new Vector2(0f, -OuterPad);
            hbRect.sizeDelta = new Vector2(-(OuterPad * 2f), HeaderHeight);
            hbRect.localScale = Vector3.one;

            Image hbImg = headerBar.GetComponent<Image>();
            hbImg.color = new Color(0.05f, 0.05f, 0.07f, 0.55f);
            hbImg.raycastTarget = false;

            // Category Tag (top of header)
            GameObject catObj = new GameObject("CategoryText", typeof(RectTransform), typeof(TextMeshProUGUI));
            catObj.transform.SetParent(headerBar.transform, false);
            RectTransform catRect = catObj.GetComponent<RectTransform>();
            catRect.anchorMin = new Vector2(0f, 1f);
            catRect.anchorMax = new Vector2(1f, 1f);
            catRect.pivot = new Vector2(0.5f, 1f);
            catRect.anchoredPosition = new Vector2(-8f, -5f);
            catRect.sizeDelta = new Vector2(-40f, 18f);
            catRect.localScale = Vector3.one;

            _categoryText = catObj.GetComponent<TextMeshProUGUI>();
            _categoryText.fontSize = 10.5f;
            _categoryText.fontStyle = FontStyles.Bold;
            _categoryText.alignment = TextAlignmentOptions.Center;
            _categoryText.color = MedievalUITheme.BronzeBright;
            _categoryText.raycastTarget = false;

            // Title Text
            GameObject titleObj = new GameObject("TitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(headerBar.transform, false);
            RectTransform titleRect = titleObj.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0f, 0f);
            titleRect.anchorMax = new Vector2(1f, 0f);
            titleRect.pivot = new Vector2(0.5f, 0f);
            titleRect.anchoredPosition = new Vector2(-8f, 6f);
            titleRect.sizeDelta = new Vector2(-40f, 28f);
            titleRect.localScale = Vector3.one;

            _titleText = titleObj.GetComponent<TextMeshProUGUI>();
            _titleText.fontSize = 17.5f;
            _titleText.alignment = TextAlignmentOptions.Center;
            _titleText.color = MedievalUITheme.GoldHighlight;
            _titleText.textWrappingMode = TextWrappingModes.NoWrap;
            _titleText.overflowMode = TextOverflowModes.Ellipsis;
            _titleText.raycastTarget = false;

            // Ornate Gold Divider Rule
            GameObject divObj = MedievalUITheme.CreateOrnateDivider(_panel.transform, DividerHeight);
            RectTransform divRect = divObj.GetComponent<RectTransform>();
            divRect.anchorMin = new Vector2(0.5f, 1f);
            divRect.anchorMax = new Vector2(0.5f, 1f);
            divRect.pivot = new Vector2(0.5f, 1f);
            divRect.anchoredPosition = new Vector2(0f, -(OuterPad + HeaderHeight + 1f));
            divRect.sizeDelta = new Vector2(CardWidth - OuterPad * 2f - 8f, DividerHeight);
            divRect.localScale = Vector3.one;

            // Wax-Seal Close Button (28 x 28) in top-right corner
            GameObject closeObj = new GameObject("CloseBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            closeObj.transform.SetParent(_panel.transform, false);
            RectTransform closeRect = closeObj.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(1f, 1f);
            closeRect.anchorMax = new Vector2(1f, 1f);
            closeRect.pivot = new Vector2(1f, 1f);
            closeRect.anchoredPosition = new Vector2(-7f, -7f);
            closeRect.sizeDelta = new Vector2(28f, 28f);
            closeRect.localScale = Vector3.one;

            Button closeBtn = closeObj.GetComponent<Button>();
            closeBtn.onClick.AddListener(HideInfo);
            MedievalUITheme.ApplyCloseButton(closeBtn);

            // Recessed Inner Well
            GameObject wellObj = new GameObject("InnerWell", typeof(RectTransform), typeof(Image));
            wellObj.transform.SetParent(_panel.transform, false);
            _wellRect = wellObj.GetComponent<RectTransform>();
            _wellRect.anchorMin = new Vector2(0.5f, 1f);
            _wellRect.anchorMax = new Vector2(0.5f, 1f);
            _wellRect.pivot = new Vector2(0.5f, 1f);
            _wellRect.anchoredPosition = new Vector2(0f, -(OuterPad + HeaderHeight + DividerHeight + 6f));
            _wellRect.sizeDelta = new Vector2(CardWidth - OuterPad * 2f, 92f);
            _wellRect.localScale = Vector3.one;

            Image wellImg = wellObj.GetComponent<Image>();
            MedievalUITheme.ApplyInnerWell(wellImg);
            wellImg.raycastTarget = false;

            // Left Framed Icon
            _iconFrameObj = new GameObject("IconFrame", typeof(RectTransform), typeof(Image));
            _iconFrameObj.transform.SetParent(wellObj.transform, false);
            _iconFrameRect = _iconFrameObj.GetComponent<RectTransform>();
            _iconFrameRect.anchorMin = new Vector2(0f, 0.5f);
            _iconFrameRect.anchorMax = new Vector2(0f, 0.5f);
            _iconFrameRect.pivot = new Vector2(0f, 0.5f);
            _iconFrameRect.anchoredPosition = new Vector2(WellPad, 0f);
            _iconFrameRect.sizeDelta = new Vector2(IconSize, IconSize);
            _iconFrameRect.localScale = Vector3.one;

            Image iconFrameBg = _iconFrameObj.GetComponent<Image>();
            iconFrameBg.color = new Color(0.06f, 0.06f, 0.08f, 1f);
            iconFrameBg.raycastTarget = false;

            _iconOutline = _iconFrameObj.AddComponent<Outline>();
            _iconOutline.effectColor = MedievalUITheme.GoldHighlight;
            _iconOutline.effectDistance = new Vector2(1.5f, -1.5f);

            GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(_iconFrameObj.transform, false);
            RectTransform iconRect = iconObj.GetComponent<RectTransform>();
            iconRect.anchorMin = Vector2.zero;
            iconRect.anchorMax = Vector2.one;
            iconRect.offsetMin = new Vector2(4f, 4f);
            iconRect.offsetMax = new Vector2(-4f, -4f);
            iconRect.localScale = Vector3.one;

            _iconImg = iconObj.GetComponent<Image>();
            _iconImg.preserveAspect = true;
            _iconImg.raycastTarget = false;

            // Warm Ivory Description Text
            GameObject descObj = new GameObject("DescText", typeof(RectTransform), typeof(TextMeshProUGUI));
            descObj.transform.SetParent(wellObj.transform, false);
            _descRect = descObj.GetComponent<RectTransform>();
            _descRect.localScale = Vector3.one;

            _descText = descObj.GetComponent<TextMeshProUGUI>();
            _descText.fontSize = 15f;
            _descText.lineSpacing = 4f;
            _descText.alignment = TextAlignmentOptions.MidlineLeft;
            _descText.color = MedievalUITheme.IvoryLight;
            _descText.textWrappingMode = TextWrappingModes.Normal;
            _descText.raycastTarget = false;

            // Status / Owner Pill Badge
            _badgeObj = new GameObject("StatusBadge", typeof(RectTransform), typeof(Image));
            _badgeObj.transform.SetParent(_panel.transform, false);
            _badgeRect = _badgeObj.GetComponent<RectTransform>();
            _badgeRect.anchorMin = new Vector2(0.5f, 1f);
            _badgeRect.anchorMax = new Vector2(0.5f, 1f);
            _badgeRect.pivot = new Vector2(0.5f, 1f);
            _badgeRect.anchoredPosition = new Vector2(0f, -160f);
            _badgeRect.sizeDelta = new Vector2(160f, BadgeHeight);
            _badgeRect.localScale = Vector3.one;

            _badgeBg = _badgeObj.GetComponent<Image>();
            _badgeBg.color = new Color(0.10f, 0.22f, 0.14f, 0.94f);
            _badgeBg.raycastTarget = false;

            _badgeOutline = _badgeObj.AddComponent<Outline>();
            _badgeOutline.effectColor = new Color(0.28f, 0.78f, 0.44f, 0.85f);
            _badgeOutline.effectDistance = new Vector2(1.2f, -1.2f);

            GameObject badgeTxtObj = new GameObject("BadgeText", typeof(RectTransform), typeof(TextMeshProUGUI));
            badgeTxtObj.transform.SetParent(_badgeObj.transform, false);
            RectTransform btRect = badgeTxtObj.GetComponent<RectTransform>();
            btRect.anchorMin = Vector2.zero;
            btRect.anchorMax = Vector2.one;
            btRect.offsetMin = new Vector2(10f, 0f);
            btRect.offsetMax = new Vector2(-10f, 0f);
            btRect.localScale = Vector3.one;

            _badgeText = badgeTxtObj.GetComponent<TextMeshProUGUI>();
            _badgeText.fontSize = 12f;
            _badgeText.alignment = TextAlignmentOptions.Center;
            _badgeText.color = MedievalUITheme.IvoryLight;
            _badgeText.raycastTarget = false;

            _panel.SetActive(false);
            _canvasObj.SetActive(false);
        }

        private static void AddCornerRivet(Transform parent, Vector2 anchor, Vector2 anchoredPos)
        {
            GameObject rivet = new GameObject("CornerRivet", typeof(RectTransform), typeof(Image));
            rivet.transform.SetParent(parent, false);
            RectTransform rt = rivet.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(6f, 6f);
            rt.localRotation = Quaternion.Euler(0f, 0f, 45f);
            rt.localScale = Vector3.one;

            Image img = rivet.GetComponent<Image>();
            img.color = MedievalUITheme.BronzeBright;
            img.raycastTarget = false;
        }
    }
}
