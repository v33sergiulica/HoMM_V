using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using HommClone.Creatures;
using HommClone.World;
using HommClone.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace HommClone.Towns.UI
{
    /// <summary>
    /// HoMM V: Tribes of the East "Hire Creatures" Left-Docked Parchment Scroll (38% width).
    /// Displays all 7 creature tiers stacked top-to-bottom as:
    /// [Square Dwelling Icon]  [Base Square | Upgrade A Square | Upgrade B Square]  [Avail / +Weekly]
    /// Renders a live transparent-background 3D model preview of the selected creature over the open
    /// right 62% of the animated Town Hall background via an isolated off-screen RenderTexture rig.
    /// </summary>
    public class TownRecruitmentUI : MonoBehaviour
    {
        public static TownRecruitmentUI Instance { get; private set; }
        public bool IsOpen => _modalObj != null && _modalObj.activeSelf;

        /// <summary>
        /// Fired whenever the player selects a creature square (or null when recruitment closes/clears).
        /// Wired directly to the live 3D creature preview rig on the open right half of the Town Screen.
        /// </summary>
        public event Action<CreatureData> OnCreatureSelectedForPreview;

        private GameObject _modalObj;
        private TextMeshProUGUI _subtitleText;
        private RectTransform _wellViewportRect;
        private Transform _dwellingListContainer;

        // Top-Center Gilded Selected Creature Title & Transparent 3D Preview Display in Open Right Area
        private Image _recruitmentBackdropImg;
        private Image _recruitmentBackdropArtImg;
        private AspectRatioFitter _recruitmentBackdropArtFitter;
        private TextMeshProUGUI _openStageCreatureTitleText;
        private Material _openStageTitleFontMaterial;
        private GameObject _previewStageContainerObj;
        private RawImage _previewStageRawImage;

        // Isolated Off-Screen 3D Creature Preview Rig (at Y = -500f on Layer 29, strictly cleaned up in OnDestroy)
        private const int PreviewRigLayer = 29;
        private static readonly Vector3 OffscreenRigOrigin = new Vector3(0f, -500f, 0f);
        private GameObject _previewRigRoot;
        private Transform _previewTurntablePivot;
        private Camera _previewCamera;
        private RenderTexture _previewRenderTexture;
        private GameObject _activePreviewClone;
        private readonly List<Material> _runtimePreviewMaterials = new List<Material>();
        private bool _isDraggingPreview = false;

        // Cached Single Default Fallback Troop & 3D Prefab (eliminates random / TestTroop* fallbacks)
        private static CreatureData _cachedSingleDefaultTroop;
        private static GameObject _cachedSingleDefaultTroopPrefab;

        // Compact Pinned Recruit Footer inside the Left Scroll
        private GameObject _footerPurchaseGroup;
        private GameObject _footerEmptyGroup;
        private Image _footerPortraitImg;
        private TextMeshProUGUI _footerNameText;
        private TextMeshProUGUI _footerQtyText;
        private Button _btnDec;
        private Button _btnInc;
        private Button _btnMax;
        private Button _btnRecruit;
        private TextMeshProUGUI _btnRecruitLabel;

        // Sleek Floating Dark-Iron Stat & Ability Tooltip (opens beside left scroll on hover or right-click)
        private GameObject _statTooltipObj;
        private RectTransform _statTooltipRect;
        private Image _statTooltipPortrait;
        private TextMeshProUGUI _statTooltipTitle;
        private TextMeshProUGUI _statTooltipBody;

        private TownData _currentTown;
        private HeroData _visitingHero;
        private readonly List<GameObject> _spawnedRowObjects = new List<GameObject>();
        private readonly List<TroopEntry> _shownTroops = new List<TroopEntry>(); // For the pages of the creatures
        private Vector2 _lastWellSize = Vector2.zero;

        // Current selected square state (variantIndex: 0 = Base, 1 = Upgrade A, 2 = Upgrade B)
        private int _selectedTier = -1;
        private bool _selectedIsUpgraded = false;
        private int _selectedVariantIndex = 0;
        private TownBuildingDefinition _selectedDwelling;
        private CreatureData _selectedCreature;
        private int _selectedCostPerUnit = 0;
        private int _selectedAvailablePool = 0;
        private int _selectedQuantity = 0;

        public static TownRecruitmentUI GetOrCreateInstance(Transform parentCanvas = null)
        {
            if (Instance == null)
            {
                var existing = FindFirstObjectByType<TownRecruitmentUI>();
                if (existing != null)
                {
                    Instance = existing;
                }
                else
                {
                    GameObject obj = new GameObject("TownRecruitmentUI", typeof(RectTransform));
                    if (parentCanvas != null) obj.transform.SetParent(parentCanvas, false);
                    RectTransform rt = obj.GetComponent<RectTransform>();
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                    Instance = obj.AddComponent<TownRecruitmentUI>();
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
            OnCreatureSelectedForPreview += HandleCreaturePreviewSelected;
            BuildUI();
            Hide();
        }

        private void OnDisable()
        {
            DeactivatePreviewRig();
        }

        private void OnDestroy()
        {
            OnCreatureSelectedForPreview -= HandleCreaturePreviewSelected;
            DestroyPreviewRigAndRenderTexture();
            if (_openStageTitleFontMaterial != null)
            {
                if (_openStageCreatureTitleText != null)
                {
                    _openStageCreatureTitleText.fontSharedMaterial = null;
                }
                Destroy(_openStageTitleFontMaterial);
                _openStageTitleFontMaterial = null;
            }
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!IsOpen)
            {
                if (_previewRigRoot != null && _previewRigRoot.activeSelf)
                {
                    DeactivatePreviewRig();
                }
                return;
            }

            // Guard: immediately deactivate 3D preview if Building Tree was opened over Recruitment
            if (TownBuildingTreeUI.Instance != null && TownBuildingTreeUI.Instance.IsVisible)
            {
                DeactivatePreviewRig();
                return;
            }

            // Gentle heroic idle turntable rotation when not actively dragging
            if (!_isDraggingPreview && _previewTurntablePivot != null && _activePreviewClone != null &&
                _previewRigRoot != null && _previewRigRoot.activeSelf)
            {
                _previewTurntablePivot.Rotate(0f, -15f * Time.unscaledDeltaTime, 0f, Space.Self);
            }

            if (_wellViewportRect == null || _currentTown == null) return;
            Vector2 curSize = _wellViewportRect.rect.size;
            if (curSize.x > 10f && curSize.y > 10f &&
                (Mathf.Abs(curSize.x - _lastWellSize.x) > 2f || Mathf.Abs(curSize.y - _lastWellSize.y) > 2f))
            {
                RefreshList();
            }
        }

        protected virtual void InvokeCreaturePreviewHook(CreatureData creature)
        {
            OnCreatureSelectedForPreview?.Invoke(creature);
        }

        private void BuildUI()
        {
            if (_modalObj != null) return;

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

            _modalObj = new GameObject("RecruitmentContainer", typeof(RectTransform));
            _modalObj.transform.SetParent(transform, false);
            RectTransform mRect = _modalObj.GetComponent<RectTransform>();
            mRect.anchorMin = Vector2.zero;
            mRect.anchorMax = Vector2.one;
            mRect.offsetMin = Vector2.zero;
            mRect.offsetMax = Vector2.zero;

            // 0. Dedicated Recruitment Backdrop (hides Town Hall video behind Recruitment, blocks clicks to video underneath,
            // offset -56px from top so the Top Resource/Town Header Bar stays cleanly visible, overrideable via
            // Resources/UI[/Towns]/RecruitBg_<Faction> -> RecruitBg_Default -> RecruitBg)
            GameObject recruitBgObj = new GameObject("RecruitmentBackdrop", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            recruitBgObj.transform.SetParent(_modalObj.transform, false);
            RectTransform rbgRect = recruitBgObj.GetComponent<RectTransform>();
            rbgRect.localScale = Vector3.one;
            rbgRect.anchorMin = Vector2.zero;
            rbgRect.anchorMax = Vector2.one;
            rbgRect.offsetMin = Vector2.zero;
            rbgRect.offsetMax = new Vector2(0f, -56f);

            _recruitmentBackdropImg = recruitBgObj.GetComponent<Image>();
            _recruitmentBackdropImg.color = new Color(0.078f, 0.071f, 0.063f, 1f); // Clean dark #141210 blank backdrop
            _recruitmentBackdropImg.raycastTarget = true;

            // Aspect-preserving cover art child so 16:9 RecruitBg PNGs fill cleanly without stretching or top-bar bleed
            GameObject recruitArtObj = new GameObject("RecruitmentBackdropArt", typeof(RectTransform), typeof(Image), typeof(AspectRatioFitter));
            recruitArtObj.transform.SetParent(recruitBgObj.transform, false);
            RectTransform artRect = recruitArtObj.GetComponent<RectTransform>();
            artRect.localScale = Vector3.one;
            StretchFull(artRect);

            _recruitmentBackdropArtImg = recruitArtObj.GetComponent<Image>();
            _recruitmentBackdropArtImg.color = Color.white;
            _recruitmentBackdropArtImg.raycastTarget = false;

            _recruitmentBackdropArtFitter = recruitArtObj.GetComponent<AspectRatioFitter>();
            _recruitmentBackdropArtFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            _recruitmentBackdropArtFitter.aspectRatio = 16f / 9f;
            recruitArtObj.SetActive(false);

            // 1. Tighter Left-Side Vertical Parchment Scroll (38% width, bottom edge to top header bar)
            // Leaves >60% of the right half open for the animated Town Hall video & live 3D creature preview.
            GameObject panelObj = new GameObject("RecruitmentParchmentPanel", typeof(RectTransform), typeof(Image), typeof(Shadow));
            panelObj.transform.SetParent(_modalObj.transform, false);
            RectTransform pRect = panelObj.GetComponent<RectTransform>();
            pRect.anchorMin = new Vector2(0f, 0f);
            pRect.anchorMax = new Vector2(0.38f, 1f);
            pRect.pivot = new Vector2(0f, 0.5f);
            // The page reaches past the panel on every side
            pRect.offsetMin = new Vector2(ParchmentArt.Overhang + 6f, ParchmentArt.Overhang + 4f);
            pRect.offsetMax = new Vector2(ParchmentArt.Overhang * 0.5f, -56f - ParchmentArt.Overhang);

            MedievalUITheme.ApplyParchmentPanel(panelObj.GetComponent<Image>(), rolledScroll: true);

            Shadow pShadow = panelObj.GetComponent<Shadow>();
            pShadow.effectColor = new Color(0f, 0f, 0f, 0.80f);
            pShadow.effectDistance = new Vector2(6f, -8f);

            // Header Strip (48px tall)
            GameObject headerObj = new GameObject("HeaderStrip", typeof(RectTransform));
            headerObj.transform.SetParent(panelObj.transform, false);
            RectTransform hRect = headerObj.GetComponent<RectTransform>();
            hRect.anchorMin = new Vector2(0f, 1f);
            hRect.anchorMax = new Vector2(1f, 1f);
            hRect.pivot = new Vector2(0.5f, 1f);
            hRect.sizeDelta = new Vector2(0f, 48f);
            hRect.anchoredPosition = new Vector2(0f, -8f);

            GameObject titleObj = new GameObject("TitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(headerObj.transform, false);
            RectTransform tRect = titleObj.GetComponent<RectTransform>();
            tRect.anchorMin = new Vector2(0f, 0.42f);
            tRect.anchorMax = new Vector2(1f, 1f);
            tRect.offsetMin = new Vector2(22f, 0f);
            tRect.offsetMax = new Vector2(-60f, 0f);

            TextMeshProUGUI titleTxt = titleObj.GetComponent<TextMeshProUGUI>();
            titleTxt.text = "<b><i>Hire Creatures</i></b>";
            titleTxt.fontSize = 20.5f;
            titleTxt.color = MedievalUITheme.InkDark;
            titleTxt.alignment = TextAlignmentOptions.MidlineLeft;
            titleTxt.raycastTarget = false;

            GameObject subObj = new GameObject("SubtitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
            subObj.transform.SetParent(headerObj.transform, false);
            RectTransform subRect = subObj.GetComponent<RectTransform>();
            subRect.anchorMin = new Vector2(0f, 0f);
            subRect.anchorMax = new Vector2(1f, 0.44f);
            subRect.offsetMin = new Vector2(22f, 0f);
            subRect.offsetMax = new Vector2(-60f, 0f);

            _subtitleText = subObj.GetComponent<TextMeshProUGUI>();
            _subtitleText.text = "Base | Upgrade A | Upgrade B";
            _subtitleText.fontSize = 11f;
            _subtitleText.color = MedievalUITheme.InkMuted;
            _subtitleText.alignment = TextAlignmentOptions.MidlineLeft;
            _subtitleText.textWrappingMode = TextWrappingModes.NoWrap;
            _subtitleText.overflowMode = TextOverflowModes.Ellipsis;
            _subtitleText.raycastTarget = false;

            // Crimson Wax-Seal Close Button
            GameObject closeBtnObj = new GameObject("CloseBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            closeBtnObj.transform.SetParent(headerObj.transform, false);
            RectTransform cRect = closeBtnObj.GetComponent<RectTransform>();
            cRect.anchorMin = new Vector2(1f, 0.5f);
            cRect.anchorMax = new Vector2(1f, 0.5f);
            cRect.pivot = new Vector2(1f, 0.5f);
            cRect.sizeDelta = new Vector2(34f, 34f);
            cRect.anchoredPosition = new Vector2(-18f, 0f);

            Button closeBtn = closeBtnObj.GetComponent<Button>();
            MedievalUITheme.ApplyCloseButton(closeBtn);
            closeBtn.onClick.AddListener(Hide);

            // 2. Recessed Dark Stone Inner Well for 7 Stacked Tier Rows (RectMask2D + ScrollRect safety)
            GameObject scrollObj = new GameObject("BarracksScrollWell", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollObj.transform.SetParent(panelObj.transform, false);
            RectTransform sRect = scrollObj.GetComponent<RectTransform>();
            sRect.anchorMin = Vector2.zero;
            sRect.anchorMax = Vector2.one;
            sRect.offsetMin = new Vector2(16f, 118f);
            sRect.offsetMax = new Vector2(-16f, -58f);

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
            _wellViewportRect.offsetMin = new Vector2(6f, 6f);
            _wellViewportRect.offsetMax = new Vector2(-6f, -6f);
            scrollRect.viewport = _wellViewportRect;

            GameObject contentObj = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentObj.transform.SetParent(viewportObj.transform, false);
            _dwellingListContainer = contentObj.transform;

            RectTransform ctContentRect = contentObj.GetComponent<RectTransform>();
            ctContentRect.anchorMin = new Vector2(0f, 1f);
            ctContentRect.anchorMax = new Vector2(1f, 1f);
            ctContentRect.pivot = new Vector2(0.5f, 1f);
            ctContentRect.anchoredPosition = Vector2.zero;
            ctContentRect.sizeDelta = Vector2.zero;

            var layout = contentObj.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 6f;
            layout.padding = new RectOffset(2, 2, 2, 2);
            layout.childControlHeight = false;
            layout.childControlWidth = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var fitter = contentObj.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scrollRect.content = ctContentRect;

            // 3. Compact Pinned Recruit Footer inside Left Scroll
            BuildPinnedRecruitFooter(panelObj.transform);

            // 4. Transparent 3D Creature Preview Display in the Open Right Area (clear of Top Bar & Bottom-Right Action Panel)
            BuildOpenStagePreviewDisplay();

            // 5. Gilded Selected Creature Title at Top-Center of the Open Right Area ("Arch Devil" style)
            BuildOpenStageCreatureHeader();

            // 6. Floating Dark-Iron Stat & Ability Tooltip (opens beside left scroll on hover or right-click)
            BuildFloatingStatTooltip();
        }

        private void BuildOpenStagePreviewDisplay()
        {
            _previewStageContainerObj = new GameObject("OpenStage3DPreviewBounds", typeof(RectTransform));
            _previewStageContainerObj.transform.SetParent(_modalObj.transform, false);
            RectTransform containerRect = _previewStageContainerObj.GetComponent<RectTransform>();
            containerRect.anchorMin = new Vector2(0.38f, 0f);
            containerRect.anchorMax = new Vector2(1f, 1f);
            // Inset below top title (-118px) and cleanly above bottom-right Town Action Panel (+154px)
            containerRect.offsetMin = new Vector2(24f, 154f);
            containerRect.offsetMax = new Vector2(-24f, -118f);

            GameObject rawObj = new GameObject("Creature3DPreviewRawImage", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            rawObj.transform.SetParent(_previewStageContainerObj.transform, false);
            RectTransform rawRect = rawObj.GetComponent<RectTransform>();
            rawRect.anchorMin = Vector2.zero;
            rawRect.anchorMax = Vector2.one;
            rawRect.offsetMin = Vector2.zero;
            rawRect.offsetMax = Vector2.zero;

            _previewStageRawImage = rawObj.GetComponent<RawImage>();
            _previewStageRawImage.color = Color.white;
            _previewStageRawImage.raycastTarget = true; // Allows optional mouse-drag turntable rotation

            AspectRatioFitter arf = rawObj.GetComponent<AspectRatioFitter>();
            arf.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            arf.aspectRatio = 1f;

            // Optional drag-to-rotate turntable interaction
            EventTrigger dragTrigger = rawObj.AddComponent<EventTrigger>();

            var beginDrag = new EventTrigger.Entry { eventID = EventTriggerType.BeginDrag };
            beginDrag.callback.AddListener((_) => _isDraggingPreview = true);
            dragTrigger.triggers.Add(beginDrag);

            var drag = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
            drag.callback.AddListener((ev) =>
            {
                if (_previewTurntablePivot != null && ev is PointerEventData ped)
                {
                    _previewTurntablePivot.Rotate(0f, -ped.delta.x * 0.45f, 0f, Space.Self);
                }
            });
            dragTrigger.triggers.Add(drag);

            var endDrag = new EventTrigger.Entry { eventID = EventTriggerType.EndDrag };
            endDrag.callback.AddListener((_) => _isDraggingPreview = false);
            dragTrigger.triggers.Add(endDrag);

            _previewStageContainerObj.SetActive(false);
        }

        private void BuildOpenStageCreatureHeader()
        {
            GameObject stageTitleObj = new GameObject("OpenStageCreatureTitle", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(Shadow));
            stageTitleObj.transform.SetParent(_modalObj.transform, false);
            RectTransform stRect = stageTitleObj.GetComponent<RectTransform>();
            stRect.localScale = Vector3.one;
            stRect.anchorMin = new Vector2(0.38f, 1f);
            stRect.anchorMax = new Vector2(1f, 1f);
            stRect.pivot = new Vector2(0.5f, 1f);
            stRect.anchoredPosition = new Vector2(0f, -72f);
            stRect.sizeDelta = new Vector2(-40f, 54f);

            _openStageCreatureTitleText = stageTitleObj.GetComponent<TextMeshProUGUI>();
            _openStageCreatureTitleText.fontSize = 28f;
            _openStageCreatureTitleText.fontStyle = FontStyles.Bold | FontStyles.Italic;
            _openStageCreatureTitleText.color = new Color(1.00f, 0.92f, 0.66f, 1f); // Bright warm ivory-gold
            _openStageCreatureTitleText.alignment = TextAlignmentOptions.Center;
            _openStageCreatureTitleText.extraPadding = true;
            _openStageCreatureTitleText.raycastTarget = false;
            _openStageCreatureTitleText.text = "";

            ApplyOpenStageTitleOutlineMaterial();

            Shadow sh = stageTitleObj.GetComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(2f, -3f);
        }

        private void ApplyOpenStageTitleOutlineMaterial()
        {
            if (_openStageCreatureTitleText == null) return;

            if (_openStageTitleFontMaterial == null)
            {
                Material baseMat = _openStageCreatureTitleText.fontSharedMaterial;
                if (baseMat == null && _openStageCreatureTitleText.font != null)
                {
                    baseMat = _openStageCreatureTitleText.font.material;
                }
                if (baseMat == null) return;

                _openStageTitleFontMaterial = new Material(baseMat)
                {
                    name = "Mat_RecruitStageTitleTMP_Outlined"
                };

                if (_openStageTitleFontMaterial.HasProperty(ShaderUtilities.ID_FaceColor))
                {
                    _openStageTitleFontMaterial.SetColor(ShaderUtilities.ID_FaceColor, Color.white);
                }
                if (_openStageTitleFontMaterial.HasProperty(ShaderUtilities.ID_OutlineWidth))
                {
                    _openStageTitleFontMaterial.EnableKeyword("OUTLINE_ON");
                    _openStageTitleFontMaterial.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.28f);
                }
                if (_openStageTitleFontMaterial.HasProperty(ShaderUtilities.ID_OutlineColor))
                {
                    _openStageTitleFontMaterial.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(10, 9, 12, 255));
                }
                if (_openStageTitleFontMaterial.HasProperty(ShaderUtilities.ID_OutlineSoftness))
                {
                    _openStageTitleFontMaterial.SetFloat(ShaderUtilities.ID_OutlineSoftness, 0.04f);
                }
                if (_openStageTitleFontMaterial.HasProperty(ShaderUtilities.ID_UnderlayColor))
                {
                    _openStageTitleFontMaterial.EnableKeyword("UNDERLAY_ON");
                    _openStageTitleFontMaterial.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.90f));
                    if (_openStageTitleFontMaterial.HasProperty(ShaderUtilities.ID_UnderlayOffsetX))
                    {
                        _openStageTitleFontMaterial.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.55f);
                    }
                    if (_openStageTitleFontMaterial.HasProperty(ShaderUtilities.ID_UnderlayOffsetY))
                    {
                        _openStageTitleFontMaterial.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.65f);
                    }
                    if (_openStageTitleFontMaterial.HasProperty(ShaderUtilities.ID_UnderlayDilate))
                    {
                        _openStageTitleFontMaterial.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.45f);
                    }
                    if (_openStageTitleFontMaterial.HasProperty(ShaderUtilities.ID_UnderlaySoftness))
                    {
                        _openStageTitleFontMaterial.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.28f);
                    }
                }
            }

            _openStageCreatureTitleText.fontSharedMaterial = _openStageTitleFontMaterial;
        }

        #region Isolated Off-Screen Transparent 3D Creature Preview Rig
        private void EnsurePreviewRigCreated()
        {
            if (_previewRenderTexture == null)
            {
                _previewRenderTexture = new RenderTexture(768, 768, 24, RenderTextureFormat.ARGB32);
                _previewRenderTexture.name = "TownCreaturePreview_RT";
                _previewRenderTexture.wrapMode = TextureWrapMode.Clamp;
                _previewRenderTexture.filterMode = FilterMode.Bilinear;
                _previewRenderTexture.Create();

                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = _previewRenderTexture;
                GL.Clear(true, true, Color.clear);
                RenderTexture.active = prev;
            }

            if (_previewRigRoot == null)
            {
                _previewRigRoot = new GameObject("TownCreaturePreviewRig_Offscreen");
                _previewRigRoot.layer = PreviewRigLayer;
                _previewRigRoot.transform.position = OffscreenRigOrigin;
                _previewRigRoot.transform.rotation = Quaternion.identity;

                GameObject pivotObj = new GameObject("TurntablePivot");
                pivotObj.layer = PreviewRigLayer;
                pivotObj.transform.SetParent(_previewRigRoot.transform, false);
                pivotObj.transform.localPosition = Vector3.zero;
                pivotObj.transform.localRotation = Quaternion.Euler(0f, -25f, 0f);
                _previewTurntablePivot = pivotObj.transform;

                // Dedicated Transparent-Alpha Preview Camera (strictly Layer 29 isolated)
                GameObject camObj = new GameObject("PreviewCamera", typeof(Camera));
                camObj.layer = PreviewRigLayer;
                camObj.transform.SetParent(_previewRigRoot.transform, false);
                camObj.transform.localPosition = new Vector3(0f, 0.22f, -4.35f);
                camObj.transform.LookAt(OffscreenRigOrigin + new Vector3(0f, 0.02f, 0f));

                _previewCamera = camObj.GetComponent<Camera>();
                _previewCamera.cullingMask = 1 << PreviewRigLayer;
                _previewCamera.clearFlags = CameraClearFlags.SolidColor;
                _previewCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
                _previewCamera.allowHDR = false; // Preserves 0.0 alpha channel in ARGB32 under URP
                _previewCamera.allowMSAA = false;
                _previewCamera.fieldOfView = 33f;
                _previewCamera.nearClipPlane = 0.1f;
                _previewCamera.farClipPlane = 25f;
                _previewCamera.targetTexture = _previewRenderTexture;

                ConfigureUrpTransparentPreviewCamera(_previewCamera);

                // Local-only 3-point stage lighting (range 16f at Y=-500f never reaches World Map at Y=0f)
                CreatePreviewPointLight("KeyLight", new Vector3(-2.3f, 2.7f, -2.8f), new Color(1.00f, 0.94f, 0.84f), 3.4f, 16f);
                CreatePreviewPointLight("FillLight", new Vector3(2.5f, 1.5f, -2.3f), new Color(0.84f, 0.90f, 1.00f), 1.9f, 16f);
                CreatePreviewPointLight("RimLight", new Vector3(0.3f, 2.3f, 2.6f), new Color(1.00f, 0.78f, 0.46f), 2.5f, 16f);
            }

            if (_previewStageRawImage != null)
            {
                _previewStageRawImage.texture = _previewRenderTexture;
            }
        }

        private void CreatePreviewPointLight(string lightName, Vector3 localPos, Color color, float intensity, float range)
        {
            GameObject lightObj = new GameObject(lightName, typeof(Light));
            lightObj.layer = PreviewRigLayer;
            lightObj.transform.SetParent(_previewRigRoot.transform, false);
            lightObj.transform.localPosition = localPos;
            Light l = lightObj.GetComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            l.cullingMask = 1 << PreviewRigLayer;
        }

        private static void ConfigureUrpTransparentPreviewCamera(Camera cam)
        {
            if (cam == null) return;
            Type urpDataType = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (urpDataType == null) return;

            Component urpData = cam.GetComponent(urpDataType) ?? cam.gameObject.AddComponent(urpDataType);
            if (urpData == null) return;

            PropertyInfo postProcProp = urpDataType.GetProperty("renderPostProcessing", BindingFlags.Public | BindingFlags.Instance);
            if (postProcProp != null && postProcProp.CanWrite)
            {
                postProcProp.SetValue(urpData, false);
            }
        }

        private void HandleCreaturePreviewSelected(CreatureData creature)
        {
            if (creature == null || !IsOpen || (TownBuildingTreeUI.Instance != null && TownBuildingTreeUI.Instance.IsVisible))
            {
                DeactivatePreviewRig();
                return;
            }

            EnsurePreviewRigCreated();
            ClearActivePreviewClone();

            if (_previewTurntablePivot == null)
            {
                DeactivatePreviewRig();
                return;
            }

            _previewRigRoot.SetActive(true);
            if (_previewCamera != null) _previewCamera.enabled = true;
            _isDraggingPreview = false;
            _previewTurntablePivot.localRotation = Quaternion.Euler(0f, -25f, 0f);

            // 1. Custom visual prefab always takes priority (e.g. PeasantMesh.prefab)
            if (creature.Prefab != null)
            {
                _activePreviewClone = Instantiate(creature.Prefab, _previewTurntablePivot);
                _activePreviewClone.name = "PreviewCreatureClone";
                _activePreviewClone.transform.localPosition = Vector3.zero;
                // Face +Z model forward toward camera at Z = -4.35f
                _activePreviewClone.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                _activePreviewClone.transform.localScale = Vector3.one;

                SanitizePreviewClone(_activePreviewClone);
                FixPreviewMaterialsForUrp(_activePreviewClone);
            }
            else
            {
                // 2. Procedural Haven & Necropolis low-poly 3D model fallback when Prefab == null
                bool builtProcedural = false;
                if (!IsDefaultPlaceholderTroop(creature))
                {
                    GameObject procClone = new GameObject("PreviewProceduralClone");
                    procClone.transform.SetParent(_previewTurntablePivot, false);
                    procClone.transform.localPosition = Vector3.zero;
                    // Face +Z procedural model forward toward camera at Z = -4.35f
                    procClone.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                    procClone.transform.localScale = Vector3.one;

                    if (ProceduralCreatureVisualBuilder.TryBuildVisual(creature, procClone.transform, out _))
                    {
                        _activePreviewClone = procClone;
                        builtProcedural = true;
                    }
                    else
                    {
                        procClone.SetActive(false);
                        Destroy(procClone);
                    }
                }

                // 3. Single default fallback only for factions without procedural or custom models
                if (!builtProcedural)
                {
                    GameObject sourcePrefab = ResolvePreviewModelPrefab(creature);
                    if (sourcePrefab == null)
                    {
                        DeactivatePreviewRig();
                        return;
                    }

                    _activePreviewClone = Instantiate(sourcePrefab, _previewTurntablePivot);
                    _activePreviewClone.name = "PreviewCreatureClone";
                    _activePreviewClone.transform.localPosition = Vector3.zero;
                    _activePreviewClone.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                    _activePreviewClone.transform.localScale = Vector3.one;

                    SanitizePreviewClone(_activePreviewClone);
                    FixPreviewMaterialsForUrp(_activePreviewClone);
                }
            }

            SetPreviewLayerRecursively(_activePreviewClone, PreviewRigLayer);
            FramePreviewCloneInFrustum(_activePreviewClone);

            if (_previewStageContainerObj != null)
            {
                _previewStageContainerObj.SetActive(true);
            }
        }

        private static void SetPreviewLayerRecursively(GameObject root, int layer)
        {
            if (root == null) return;
            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                if (transforms[i] != null) transforms[i].gameObject.layer = layer;
            }
        }

        /// <summary>
        /// Strips all gameplay scripts, physics colliders/rigidbodies, audio sources, child Canvases,
        /// and 3D stack-count TMP labels so the instantiated preview model is 100% pure visual.
        /// </summary>
        private static void SanitizePreviewClone(GameObject cloneRoot)
        {
            if (cloneRoot == null) return;

            // Guard 1: Immediately hide & destroy any child Canvas objects (HP bars, unit HUDs)
            Canvas[] canvases = cloneRoot.GetComponentsInChildren<Canvas>(true);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] == null) continue;
                canvases[i].enabled = false;
                if (canvases[i].gameObject != cloneRoot)
                {
                    canvases[i].gameObject.SetActive(false);
                    Destroy(canvases[i].gameObject);
                }
                else
                {
                    Destroy(canvases[i]);
                }
            }

            // Hide & destroy floating 3D TMP stack-count text objects (e.g., "Text (TMP)" on TroopPrefab/PeasantPrefab)
            TMP_Text[] tmpTexts = cloneRoot.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < tmpTexts.Length; i++)
            {
                if (tmpTexts[i] == null) continue;
                if (tmpTexts[i].gameObject != cloneRoot)
                {
                    tmpTexts[i].gameObject.SetActive(false);
                    Destroy(tmpTexts[i].gameObject);
                }
                else
                {
                    tmpTexts[i].enabled = false;
                    Destroy(tmpTexts[i]);
                }
            }

            TextMesh[] legacyTexts = cloneRoot.GetComponentsInChildren<TextMesh>(true);
            for (int i = 0; i < legacyTexts.Length; i++)
            {
                if (legacyTexts[i] == null) continue;
                if (legacyTexts[i].gameObject != cloneRoot)
                {
                    legacyTexts[i].gameObject.SetActive(false);
                    Destroy(legacyTexts[i].gameObject);
                }
                else
                {
                    Destroy(legacyTexts[i]);
                }
            }

            // Strip gameplay MonoBehaviours (CreatureStack, AI, etc.) while keeping Animator / Animation / Renderers intact
            MonoBehaviour[] scripts = cloneRoot.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < scripts.Length; i++)
            {
                if (scripts[i] == null) continue;
                scripts[i].enabled = false;
                Destroy(scripts[i]);
            }

            Collider[] colliders = cloneRoot.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null) Destroy(colliders[i]);
            }

            Rigidbody[] bodies = cloneRoot.GetComponentsInChildren<Rigidbody>(true);
            for (int i = 0; i < bodies.Length; i++)
            {
                if (bodies[i] != null) Destroy(bodies[i]);
            }

            AudioSource[] audios = cloneRoot.GetComponentsInChildren<AudioSource>(true);
            for (int i = 0; i < audios.Length; i++)
            {
                if (audios[i] != null) Destroy(audios[i]);
            }
        }

        private void FramePreviewCloneInFrustum(GameObject cloneRoot)
        {
            if (cloneRoot == null || _previewTurntablePivot == null) return;

            // Only query active renderers (deactivated Canvas / TMP_Text children are automatically excluded)
            Renderer[] renderers = cloneRoot.GetComponentsInChildren<Renderer>(false);
            if (renderers == null || renderers.Length == 0) return;

            Bounds combined = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                combined.Encapsulate(renderers[i].bounds);
            }

            float maxExtent = Mathf.Max(combined.size.y, Mathf.Max(combined.size.x, combined.size.z));
            if (maxExtent > 0.001f)
            {
                const float targetWorldSpan = 2.05f;
                float uniformScale = targetWorldSpan / maxExtent;
                cloneRoot.transform.localScale = Vector3.one * uniformScale;

                Bounds scaled = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                {
                    scaled.Encapsulate(renderers[i].bounds);
                }

                Vector3 offsetToPivot = _previewTurntablePivot.position - scaled.center;
                cloneRoot.transform.position += offsetToPivot;
            }
        }

        private static GameObject ResolvePreviewModelPrefab(CreatureData creature)
        {
            if (creature != null && creature.Prefab != null)
            {
                return creature.Prefab;
            }
            return LoadSingleDefaultTroopPrefab();
        }

        /// <summary>
        /// Replaces null, missing/error, or non-URP materials (e.g. TroopPrefab's null material or Built-in Standard)
        /// on the spawned preview clone with a clean runtime URP Lit material so no unit ever renders magenta/purple.
        /// </summary>
        private void FixPreviewMaterialsForUrp(GameObject cloneRoot)
        {
            if (cloneRoot == null) return;

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                ?? Shader.Find("Sprites/Default");
            if (urpLit == null) return;

            Renderer[] renderers = cloneRoot.GetComponentsInChildren<Renderer>(false);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;

                Material[] mats = r.materials;
                if (mats == null || mats.Length == 0)
                {
                    mats = new Material[1];
                }

                bool modified = false;
                for (int j = 0; j < mats.Length; j++)
                {
                    Material src = mats[j];
                    bool needsFix = src == null || src.shader == null;
                    if (!needsFix)
                    {
                        string shaderName = src.shader.name ?? "";
                        if (shaderName == "Hidden/InternalErrorShader" ||
                            shaderName == "Standard" ||
                            shaderName.StartsWith("Legacy Shaders/", StringComparison.OrdinalIgnoreCase) ||
                            shaderName.StartsWith("Mobile/", StringComparison.OrdinalIgnoreCase) ||
                            (!shaderName.StartsWith("Universal Render Pipeline/", StringComparison.OrdinalIgnoreCase) &&
                             !shaderName.Contains("URP") &&
                             !shaderName.StartsWith("Shader Graphs/", StringComparison.OrdinalIgnoreCase)))
                        {
                            needsFix = true;
                        }
                    }

                    if (!needsFix) continue;

                    Material fixedMat = new Material(urpLit);
                    fixedMat.name = "PreviewURP_RuntimeMat";

                    Texture mainTex = null;
                    Color baseCol = new Color(0.74f, 0.69f, 0.59f, 1f); // Clean warm medieval stone/parchment fallback
                    if (src != null)
                    {
                        if (src.HasProperty("_BaseMap")) mainTex = src.GetTexture("_BaseMap");
                        else if (src.HasProperty("_MainTex")) mainTex = src.GetTexture("_MainTex");

                        if (src.HasProperty("_BaseColor")) baseCol = src.GetColor("_BaseColor");
                        else if (src.HasProperty("_Color")) baseCol = src.GetColor("_Color");
                    }

                    if (mainTex != null && fixedMat.HasProperty("_BaseMap"))
                    {
                        fixedMat.SetTexture("_BaseMap", mainTex);
                    }
                    if (fixedMat.HasProperty("_BaseColor"))
                    {
                        fixedMat.SetColor("_BaseColor", baseCol);
                    }
                    else if (fixedMat.HasProperty("_Color"))
                    {
                        fixedMat.SetColor("_Color", baseCol);
                    }

                    mats[j] = fixedMat;
                    _runtimePreviewMaterials.Add(fixedMat);
                    modified = true;
                }

                if (modified)
                {
                    r.materials = mats;
                }
            }
        }

        private void ClearActivePreviewClone()
        {
            if (_activePreviewClone != null)
            {
                _activePreviewClone.SetActive(false);
                Destroy(_activePreviewClone);
                _activePreviewClone = null;
            }

            for (int i = 0; i < _runtimePreviewMaterials.Count; i++)
            {
                if (_runtimePreviewMaterials[i] != null)
                {
                    Destroy(_runtimePreviewMaterials[i]);
                }
            }
            _runtimePreviewMaterials.Clear();
        }

        /// <summary>
        /// Immediately hides the preview RawImage, destroys the active preview clone,
        /// and disables the off-screen preview Camera/Rig (zero background rendering cost).
        /// </summary>
        public void DeactivatePreviewRig()
        {
            _isDraggingPreview = false;
            ClearActivePreviewClone();
            if (_previewStageContainerObj != null) _previewStageContainerObj.SetActive(false);
            if (_previewCamera != null) _previewCamera.enabled = false;
            if (_previewRigRoot != null) _previewRigRoot.SetActive(false);
        }

        private void DestroyPreviewRigAndRenderTexture()
        {
            DeactivatePreviewRig();

            if (_previewCamera != null)
            {
                _previewCamera.targetTexture = null;
                _previewCamera = null;
            }

            if (_previewStageRawImage != null)
            {
                _previewStageRawImage.texture = null;
            }

            if (_previewRigRoot != null)
            {
                Destroy(_previewRigRoot);
                _previewRigRoot = null;
                _previewTurntablePivot = null;
            }

            if (_previewRenderTexture != null)
            {
                if (RenderTexture.active == _previewRenderTexture)
                {
                    RenderTexture.active = null;
                }
                _previewRenderTexture.Release();
                Destroy(_previewRenderTexture);
                _previewRenderTexture = null;
            }
        }
        #endregion

        private void BuildPinnedRecruitFooter(Transform parent)
        {
            GameObject footerObj = new GameObject("RecruitFooter", typeof(RectTransform), typeof(Image));
            footerObj.transform.SetParent(parent, false);
            RectTransform fRect = footerObj.GetComponent<RectTransform>();
            fRect.anchorMin = new Vector2(0f, 0f);
            fRect.anchorMax = new Vector2(1f, 0f);
            fRect.pivot = new Vector2(0.5f, 0f);
            fRect.offsetMin = new Vector2(16f, 14f);
            fRect.offsetMax = new Vector2(-16f, 110f);

            MedievalUITheme.ApplyIronPanel(footerObj.GetComponent<Image>());

            // A. Active Purchase Controls Group (proportioned cleanly for 38% scroll width)
            _footerPurchaseGroup = new GameObject("PurchaseGroup", typeof(RectTransform));
            _footerPurchaseGroup.transform.SetParent(footerObj.transform, false);
            StretchFull(_footerPurchaseGroup.GetComponent<RectTransform>());

            GameObject portBox = new GameObject("SelPortraitBox", typeof(RectTransform), typeof(Image));
            portBox.transform.SetParent(_footerPurchaseGroup.transform, false);
            RectTransform pbRect = portBox.GetComponent<RectTransform>();
            pbRect.anchorMin = new Vector2(0f, 0.5f);
            pbRect.anchorMax = new Vector2(0f, 0.5f);
            pbRect.pivot = new Vector2(0f, 0.5f);
            pbRect.anchoredPosition = new Vector2(10f, 0f);
            pbRect.sizeDelta = new Vector2(58f, 58f);
            MedievalUITheme.ApplyInnerWell(portBox.GetComponent<Image>());

            GameObject portImgObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            portImgObj.transform.SetParent(portBox.transform, false);
            RectTransform piRect = portImgObj.GetComponent<RectTransform>();
            piRect.anchorMin = Vector2.zero;
            piRect.anchorMax = Vector2.one;
            piRect.offsetMin = new Vector2(4f, 4f);
            piRect.offsetMax = new Vector2(-4f, -4f);
            _footerPortraitImg = portImgObj.GetComponent<Image>();
            _footerPortraitImg.preserveAspect = true;
            _footerPortraitImg.raycastTarget = false;

            GameObject nameObj = new GameObject("SelNameText", typeof(RectTransform), typeof(TextMeshProUGUI));
            nameObj.transform.SetParent(_footerPurchaseGroup.transform, false);
            RectTransform nRect = nameObj.GetComponent<RectTransform>();
            nRect.anchorMin = new Vector2(0f, 0f);
            nRect.anchorMax = new Vector2(1f, 1f);
            nRect.offsetMin = new Vector2(76f, 6f);
            nRect.offsetMax = new Vector2(-334f, -6f);
            _footerNameText = nameObj.GetComponent<TextMeshProUGUI>();
            _footerNameText.fontSize = 12.5f;
            _footerNameText.color = MedievalUITheme.IvoryLight;
            _footerNameText.alignment = TextAlignmentOptions.MidlineLeft;
            _footerNameText.textWrappingMode = TextWrappingModes.NoWrap;
            _footerNameText.overflowMode = TextOverflowModes.Ellipsis;
            _footerNameText.raycastTarget = false;

            // Stepper Controls on Right: [-] [Qty / TotalGold] [+] [Max] [Recruit]
            GameObject qtyBox = new GameObject("QtyReadout", typeof(RectTransform), typeof(Image));
            qtyBox.transform.SetParent(_footerPurchaseGroup.transform, false);
            RectTransform qbRect = qtyBox.GetComponent<RectTransform>();
            qbRect.anchorMin = new Vector2(1f, 0.5f);
            qbRect.anchorMax = new Vector2(1f, 0.5f);
            qbRect.pivot = new Vector2(1f, 0.5f);
            qbRect.anchoredPosition = new Vector2(-206f, 0f);
            qbRect.sizeDelta = new Vector2(82f, 48f);
            MedievalUITheme.ApplyInnerWell(qtyBox.GetComponent<Image>());

            GameObject qtyTxtObj = new GameObject("QtyText", typeof(RectTransform), typeof(TextMeshProUGUI));
            qtyTxtObj.transform.SetParent(qtyBox.transform, false);
            StretchFull(qtyTxtObj.GetComponent<RectTransform>());
            _footerQtyText = qtyTxtObj.GetComponent<TextMeshProUGUI>();
            _footerQtyText.fontSize = 12f;
            _footerQtyText.alignment = TextAlignmentOptions.Center;
            _footerQtyText.raycastTarget = false;

            _btnDec = CreateFooterButton(_footerPurchaseGroup.transform, "-", new Vector2(-292f, 0f), new Vector2(32f, 42f), () => AdjustSelectedQty(-1));
            _btnInc = CreateFooterButton(_footerPurchaseGroup.transform, "+", new Vector2(-168f, 0f), new Vector2(32f, 42f), () => AdjustSelectedQty(1));
            _btnMax = CreateFooterButton(_footerPurchaseGroup.transform, "Max", new Vector2(-114f, 0f), new Vector2(48f, 42f), SetSelectedQtyMax);
            _btnRecruit = CreateFooterButton(_footerPurchaseGroup.transform, "Recruit", new Vector2(-10f, 0f), new Vector2(98f, 46f), ExecuteSelectedRecruitment, primary: true);
            _btnRecruitLabel = _btnRecruit.GetComponentInChildren<TextMeshProUGUI>(true);

            // B. Empty State Group (when 0 dwellings are constructed)
            _footerEmptyGroup = new GameObject("EmptyFooterGroup", typeof(RectTransform));
            _footerEmptyGroup.transform.SetParent(footerObj.transform, false);
            StretchFull(_footerEmptyGroup.GetComponent<RectTransform>());

            GameObject emptyTxtObj = new GameObject("EmptyNotice", typeof(RectTransform), typeof(TextMeshProUGUI));
            emptyTxtObj.transform.SetParent(_footerEmptyGroup.transform, false);
            RectTransform etRect = emptyTxtObj.GetComponent<RectTransform>();
            etRect.anchorMin = new Vector2(0f, 0f);
            etRect.anchorMax = new Vector2(1f, 1f);
            etRect.offsetMin = new Vector2(14f, 8f);
            etRect.offsetMax = new Vector2(-204f, -8f);
            var etTxt = emptyTxtObj.GetComponent<TextMeshProUGUI>();
            etTxt.text = $"<color={MedievalUITheme.HexGold}><b>No Dwellings Built Yet</b></color>\n<size=11><color={MedievalUITheme.HexMuted}>Build a Fort & dwellings to recruit troops.</color></size>";
            etTxt.fontSize = 13f;
            etTxt.alignment = TextAlignmentOptions.MidlineLeft;
            etTxt.raycastTarget = false;

            Button openTreeBtn = CreateFooterButton(_footerEmptyGroup.transform, "Build Tree", new Vector2(-12f, 0f), new Vector2(182f, 44f), () =>
            {
                TownData town = _currentTown;
                Hide();
                if (TownScreenUI.Instance != null) TownScreenUI.Instance.ShowBuildingTree();
                else if (TownBuildingTreeUI.Instance != null && town != null) TownBuildingTreeUI.Instance.Show(town);
            }, primary: true);
            MedievalUITheme.AttachButtonLeftIcon(openTreeBtn, MedievalUITheme.IconBuild, 18f, 10f);

            _footerEmptyGroup.SetActive(false);
        }

        private Button CreateFooterButton(Transform parent, string label, Vector2 rightPos, Vector2 size, Action onClick, bool primary = false)
        {
            GameObject btnObj = new GameObject($"Btn_{label.Replace(" ", "")}", typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);
            RectTransform bRect = btnObj.GetComponent<RectTransform>();
            bRect.anchorMin = new Vector2(1f, 0.5f);
            bRect.anchorMax = new Vector2(1f, 0.5f);
            bRect.pivot = new Vector2(1f, 0.5f);
            bRect.anchoredPosition = rightPos;
            bRect.sizeDelta = size;

            GameObject txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(btnObj.transform, false);
            StretchFull(txtObj.GetComponent<RectTransform>());
            var txt = txtObj.GetComponent<TextMeshProUGUI>();
            txt.text = $"<b>{label}</b>";
            txt.fontSize = 12.5f;
            txt.alignment = TextAlignmentOptions.Center;
            txt.raycastTarget = false;

            Button btn = btnObj.GetComponent<Button>();
            MedievalUITheme.ApplyIronButton(btn, txt, primaryAccent: primary);
            btn.onClick.AddListener(() => onClick?.Invoke());
            return btn;
        }

        private void BuildFloatingStatTooltip()
        {
            _statTooltipObj = new GameObject("CreatureFloatingTooltip", typeof(RectTransform), typeof(Image), typeof(Shadow));
            _statTooltipObj.transform.SetParent(_modalObj.transform, false);
            _statTooltipRect = _statTooltipObj.GetComponent<RectTransform>();
            _statTooltipRect.anchorMin = new Vector2(0.38f, 0.5f);
            _statTooltipRect.anchorMax = new Vector2(0.38f, 0.5f);
            _statTooltipRect.pivot = new Vector2(0f, 0.5f);
            _statTooltipRect.anchoredPosition = new Vector2(16f, 0f);
            _statTooltipRect.sizeDelta = new Vector2(332f, 266f);

            Image bg = _statTooltipObj.GetComponent<Image>();
            MedievalUITheme.ApplyIronPanel(bg);
            bg.raycastTarget = false;

            Shadow sh = _statTooltipObj.GetComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(4f, -6f);

            GameObject portBox = new GameObject("PortraitBox", typeof(RectTransform), typeof(Image));
            portBox.transform.SetParent(_statTooltipObj.transform, false);
            RectTransform pbRect = portBox.GetComponent<RectTransform>();
            pbRect.anchorMin = new Vector2(0f, 1f);
            pbRect.anchorMax = new Vector2(0f, 1f);
            pbRect.pivot = new Vector2(0f, 1f);
            pbRect.anchoredPosition = new Vector2(14f, -14f);
            pbRect.sizeDelta = new Vector2(60f, 60f);
            MedievalUITheme.ApplyInnerWell(portBox.GetComponent<Image>());

            GameObject portImg = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
            portImg.transform.SetParent(portBox.transform, false);
            RectTransform piRect = portImg.GetComponent<RectTransform>();
            piRect.anchorMin = Vector2.zero;
            piRect.anchorMax = Vector2.one;
            piRect.offsetMin = new Vector2(4f, 4f);
            piRect.offsetMax = new Vector2(-4f, -4f);
            _statTooltipPortrait = portImg.GetComponent<Image>();
            _statTooltipPortrait.preserveAspect = true;
            _statTooltipPortrait.raycastTarget = false;

            GameObject titleObj = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(_statTooltipObj.transform, false);
            RectTransform tRect = titleObj.GetComponent<RectTransform>();
            tRect.anchorMin = new Vector2(0f, 1f);
            tRect.anchorMax = new Vector2(1f, 1f);
            tRect.pivot = new Vector2(0f, 1f);
            tRect.offsetMin = new Vector2(84f, -74f);
            tRect.offsetMax = new Vector2(-14f, -14f);
            _statTooltipTitle = titleObj.GetComponent<TextMeshProUGUI>();
            _statTooltipTitle.fontSize = 15f;
            _statTooltipTitle.color = MedievalUITheme.GoldHighlight;
            _statTooltipTitle.alignment = TextAlignmentOptions.MidlineLeft;
            _statTooltipTitle.raycastTarget = false;

            GameObject bodyWell = new GameObject("StatsWell", typeof(RectTransform), typeof(Image));
            bodyWell.transform.SetParent(_statTooltipObj.transform, false);
            RectTransform bwRect = bodyWell.GetComponent<RectTransform>();
            bwRect.anchorMin = Vector2.zero;
            bwRect.anchorMax = Vector2.one;
            bwRect.offsetMin = new Vector2(14f, 14f);
            bwRect.offsetMax = new Vector2(-14f, -84f);
            MedievalUITheme.ApplyInnerWell(bodyWell.GetComponent<Image>());

            GameObject bodyObj = new GameObject("Body", typeof(RectTransform), typeof(TextMeshProUGUI));
            bodyObj.transform.SetParent(bodyWell.transform, false);
            RectTransform bRect = bodyObj.GetComponent<RectTransform>();
            bRect.anchorMin = Vector2.zero;
            bRect.anchorMax = Vector2.one;
            bRect.offsetMin = new Vector2(12f, 8f);
            bRect.offsetMax = new Vector2(-12f, -8f);
            _statTooltipBody = bodyObj.GetComponent<TextMeshProUGUI>();
            _statTooltipBody.fontSize = 12.5f;
            _statTooltipBody.lineSpacing = 3.5f;
            _statTooltipBody.color = MedievalUITheme.IvoryLight;
            _statTooltipBody.alignment = TextAlignmentOptions.TopLeft;
            _statTooltipBody.textWrappingMode = TextWrappingModes.Normal;
            _statTooltipBody.raycastTarget = false;

            _statTooltipObj.SetActive(false);
        }

        private void ShowFloatingStatTooltip(
            RectTransform sourceCard,
            CreatureData creature,
            TownBuildingDefinition dwelling,
            int tier,
            int variantIndex,
            bool isUnlocked,
            string lockHint,
            int costPerUnit,
            int availablePool,
            int weeklyGrowth)
        {
            if (_statTooltipObj == null) return;

            Faction faction = _currentTown != null
                ? _currentTown.faction
                : (creature != null ? creature.FactionType : Faction.Haven);

            if (_statTooltipPortrait != null)
            {
                Sprite realPort = ResolveSquarePortraitSprite(creature);
                _statTooltipPortrait.gameObject.SetActive(realPort != null);
                if (realPort != null) _statTooltipPortrait.sprite = realPort;
            }

            string variantLabel = variantIndex == 2
                ? "Upgrade B"
                : (variantIndex == 1 ? "Upgrade A" : "Base");
            string variantHex = variantIndex == 2
                ? MedievalUITheme.HexAzure
                : (variantIndex == 1 ? MedievalUITheme.HexGold : MedievalUITheme.HexMuted);

            string cName = FormatCreatureTitle(creature, tier, variantIndex);
            _statTooltipTitle.text =
                $"<b>{cName}</b>\n" +
                $"<size=11.5><color={MedievalUITheme.HexMuted}>{faction} - Tier {tier}</color>  <color={variantHex}>[{variantLabel}]</color></size>";

            string statusLine = isUnlocked
                ? $"<color={MedievalUITheme.HexEmerald}>Available to Recruit</color>"
                : $"<color={MedievalUITheme.HexCrimson}>{lockHint}</color>";

            if (creature != null)
            {
                string abText = (creature.Abilities != null && creature.Abilities.Count > 0)
                    ? string.Join(", ", creature.Abilities.ConvertAll(a => a != null ? MedievalUITheme.SanitizeAscii(a.AbilityName) : ""))
                    : "None";

                _statTooltipBody.text =
                    $"<color={MedievalUITheme.HexBronze}>Attack:</color> <b>{creature.Attack}</b>     <color={MedievalUITheme.HexBronze}>Defense:</color> <b>{creature.Defense}</b>\n" +
                    $"<color={MedievalUITheme.HexBronze}>Damage:</color> <b>{creature.MinDamage}-{creature.MaxDamage}</b>   <color={MedievalUITheme.HexBronze}>Max HP:</color> <b>{creature.MaxHealth}</b>\n" +
                    $"<color={MedievalUITheme.HexBronze}>Speed:</color> <b>{creature.Speed}</b>       <color={MedievalUITheme.HexBronze}>Initiative:</color> <b>{creature.Initiative}</b>\n" +
                    $"<color={MedievalUITheme.HexBronze}>Cost:</color> <color={MedievalUITheme.HexGold}><b>{costPerUnit:N0}g</b></color>   <color={MedievalUITheme.HexBronze}>Pool:</color> <color={MedievalUITheme.HexEmerald}><b>{availablePool}</b> (+{weeklyGrowth}/wk)</color>\n" +
                    $"<color={MedievalUITheme.HexBronze}>Status:</color> {statusLine}\n" +
                    $"<color={MedievalUITheme.HexGold}><b>Abilities:</b></color> <color={MedievalUITheme.HexAzure}>{abText}</color>";
            }
            else
            {
                _statTooltipBody.text =
                    $"<color={MedievalUITheme.HexBronze}>Tier:</color> <b>{tier} ({variantLabel})</b>\n" +
                    $"<color={MedievalUITheme.HexBronze}>Cost:</color> <color={MedievalUITheme.HexGold}><b>{costPerUnit:N0} Gold</b></color>\n" +
                    $"<color={MedievalUITheme.HexBronze}>Pool:</color> <color={MedievalUITheme.HexEmerald}><b>{availablePool}</b> (+{weeklyGrowth}/wk)</color>\n" +
                    $"<color={MedievalUITheme.HexBronze}>Status:</color> {statusLine}";
            }

            PositionTooltipBesideCard(sourceCard);
        }

        private void ShowDwellingTooltip(RectTransform sourceCard, TownBuildingDefinition baseDw, TownBuildingDefinition upgDw, int tier, bool hasBase, bool hasUpg, int sharedPool, int weeklyGrowth)
        {
            if (_statTooltipObj == null) return;

            TownBuildingDefinition shown = (hasUpg && upgDw != null) ? upgDw : (baseDw ?? upgDw);
            Faction faction = _currentTown != null ? _currentTown.faction : Faction.Haven;

            if (_statTooltipPortrait != null)
            {
                Sprite dwIcon = MedievalUITheme.GetSpecificBuildingIcon(shown, faction);
                _statTooltipPortrait.gameObject.SetActive(dwIcon != null);
                _statTooltipPortrait.sprite = dwIcon;
            }

            string dwName = shown != null ? MedievalUITheme.SanitizeAscii(shown.buildingName) : $"Tier {tier} Dwelling";
            string stateTxt = hasUpg
                ? $"<color={MedievalUITheme.HexEmerald}>Upgraded Dwelling Built (Base + Upgrade A & B Unlocked)</color>"
                : (hasBase
                    ? $"<color={MedievalUITheme.HexGold}>Base Dwelling Built (Upgrade Dwelling for A & B)</color>"
                    : $"<color={MedievalUITheme.HexCrimson}>Not Constructed Yet</color>");

            _statTooltipTitle.text = $"<b>{dwName}</b>\n<size=11.5><color={MedievalUITheme.HexMuted}>{faction} - Tier {tier} Dwelling</color></size>";
            _statTooltipBody.text =
                $"{(shown != null ? MedievalUITheme.SanitizeAscii(shown.description) : "")}\n\n" +
                $"<color={MedievalUITheme.HexBronze}>Available Pool:</color> <color={MedievalUITheme.HexEmerald}><b>{sharedPool}</b> (+{weeklyGrowth}/week)</color>\n" +
                $"<color={MedievalUITheme.HexBronze}>Status:</color> {stateTxt}";

            PositionTooltipBesideCard(sourceCard);
        }

        private void PositionTooltipBesideCard(RectTransform sourceCard)
        {
            _statTooltipObj.SetActive(true);
            _statTooltipObj.transform.SetAsLastSibling();

            if (sourceCard != null)
            {
                RectTransform modalRect = _modalObj.GetComponent<RectTransform>();
                Vector3 localPos = modalRect.InverseTransformPoint(sourceCard.position);
                float halfH = modalRect.rect.height * 0.5f;
                float halfTipH = _statTooltipRect.sizeDelta.y * 0.5f;
                float clampedY = Mathf.Clamp(localPos.y, -halfH + halfTipH + 20f, halfH - halfTipH - 70f);
                _statTooltipRect.anchoredPosition = new Vector2(16f, clampedY);
            }
        }

        private void HideFloatingStatTooltip()
        {
            if (_statTooltipObj != null) _statTooltipObj.SetActive(false);
        }

        public void Show(TownData town, HeroData visitingHero = null)
        {
            if (TownBuildingTreeUI.Instance != null && TownBuildingTreeUI.Instance.IsVisible)
            {
                TownBuildingTreeUI.Instance.Hide();
            }

            _currentTown = town;
            _visitingHero = visitingHero;
            _selectedTier = -1;
            _selectedIsUpgraded = false;
            _selectedVariantIndex = 0;
            UpdateRecruitmentBackdrop();
            _modalObj.SetActive(true);
            HideFloatingStatTooltip();
            Canvas.ForceUpdateCanvases();
            RefreshList();
            TownScreenUI.Instance?.UpdateCenterEmblemVisibility();
        }

        private void UpdateRecruitmentBackdrop()
        {
            if (_recruitmentBackdropImg == null) return;

            Sprite customBg = null;
            if (_currentTown != null)
            {
                customBg = MedievalUITheme.LoadOverrideSprite("RecruitBg_" + _currentTown.faction);
            }
            if (customBg == null)
            {
                customBg = MedievalUITheme.LoadOverrideSprite("RecruitBg_Default");
            }
            if (customBg == null)
            {
                customBg = MedievalUITheme.LoadOverrideSprite("RecruitBg");
            }

            if (customBg != null && _recruitmentBackdropArtImg != null)
            {
                _recruitmentBackdropArtImg.sprite = customBg;
                _recruitmentBackdropArtImg.color = Color.white;
                if (_recruitmentBackdropArtFitter != null && customBg.rect.height > 1f)
                {
                    _recruitmentBackdropArtFitter.aspectRatio = customBg.rect.width / customBg.rect.height;
                }
                _recruitmentBackdropArtImg.gameObject.SetActive(true);
            }
            else if (_recruitmentBackdropArtImg != null)
            {
                _recruitmentBackdropArtImg.sprite = null;
                _recruitmentBackdropArtImg.gameObject.SetActive(false);
            }

            _recruitmentBackdropImg.sprite = null;
            _recruitmentBackdropImg.color = new Color(0.078f, 0.071f, 0.063f, 1f); // Clean blank #141210
        }

        public void Hide()
        {
            HideFloatingStatTooltip();
            DeactivatePreviewRig();
            if (_openStageCreatureTitleText != null) _openStageCreatureTitleText.text = "";
            if (_modalObj != null) _modalObj.SetActive(false);
            InvokeCreaturePreviewHook(null);
            TownScreenUI.Instance?.UpdateCenterEmblemVisibility();
        }

        public void RefreshList()
        {
            HideFloatingStatTooltip();
            for (int i = 0; i < _spawnedRowObjects.Count; i++)
            {
                if (_spawnedRowObjects[i] != null) Destroy(_spawnedRowObjects[i]);
            }
            _spawnedRowObjects.Clear();
            _shownTroops.Clear();

            if (_currentTown == null) return;

            if (_subtitleText != null)
            {
                string dest = _visitingHero != null
                    ? $"Target: Visiting Hero ({MedievalUITheme.SanitizeAscii(_visitingHero.heroName)})"
                    : $"Target: Town Garrison ({MedievalUITheme.SanitizeAscii(_currentTown.townName)})";
                _subtitleText.text = dest;
            }

            var allCreatures = GetSafeAllCreatures();
            var buildingTree = TownBuildingDatabase.GetBuildingTreeForFaction(_currentTown.faction);
            var gdm = GameDataManager.GetOrCreateInstance();
            int recruitOwner = (_visitingHero != null && gdm != null)
                ? (_visitingHero == gdm.player2Hero ? 2 : 1)
                : (_currentTown != null ? _currentTown.ownerPlayerIndex : 1);
            var playerRes = gdm?.GetResourcesForPlayer(recruitOwner);

            // Responsive row height so all 7 tiers fit top-to-bottom with zero clipping
            float wellW = (_wellViewportRect != null && _wellViewportRect.rect.width > 100f) ? _wellViewportRect.rect.width : 665f;
            float wellH = (_wellViewportRect != null && _wellViewportRect.rect.height > 100f) ? _wellViewportRect.rect.height : 816f;
            _lastWellSize = new Vector2(wellW, wellH);

            const float rowSpacing = 6f;
            float rowHeight = Mathf.Clamp((wellH - 4f - 6f * rowSpacing) / 7f, 64f, 106f);

            int builtCount = 0;
            bool selectionStillValid = false;
            int firstSelectableTier = -1;
            int firstSelectableVariant = 0;
            TownBuildingDefinition firstSelectableDwelling = null;
            CreatureData firstSelectableCreature = null;
            int firstSelectableCost = 0;
            int firstSelectablePool = 0;

            CreatureData defaultFallbackTroop = LoadSingleDefaultTroop();

            for (int tier = 1; tier <= 7; tier++)
            {
                TownBuildingDefinition baseDw = null;
                TownBuildingDefinition upgDw = null;
                if (buildingTree != null)
                {
                    foreach (var b in buildingTree)
                    {
                        if (b == null || b.category != TownBuildingCategory.Dwelling || b.associatedCreatureTier != tier) continue;
                        if (b.isUpgradedDwelling) upgDw = b;
                        else baseDw = b;
                    }
                }

                bool hasBase = baseDw != null && _currentTown.HasBuilding(baseDw.buildingId);
                bool hasUpg  = upgDw != null && _currentTown.HasBuilding(upgDw.buildingId);
                if (hasBase || hasUpg) builtCount++;

                // Shared tier pool when upgraded dwelling is built; base pool when only base is built
                int baseRes = _currentTown.GetDwellingReserve(tier, false);
                int upgRes  = _currentTown.GetDwellingReserve(tier, true);
                int sharedPool = hasUpg ? (baseRes + upgRes) : baseRes;

                CreatureData baseCreature = FindBaseCreatureForTier(allCreatures, tier);
                if (baseCreature != null && baseCreature != defaultFallbackTroop)
                {
                    MedievalUITheme.MarkKnownBaseCreature(baseCreature);
                }

                CreatureData upgCreatureA = ResolveUpgradedCreature(_currentTown, tier, 1, baseCreature, null, allCreatures);
                CreatureData upgCreatureB = ResolveUpgradedCreature(_currentTown, tier, 2, baseCreature, upgCreatureA, allCreatures);

                int baseCost = GetCreatureGoldCost(baseCreature, tier, false);
                int upgCostA = GetCreatureGoldCost(upgCreatureA, tier, true);
                int upgCostB = GetCreatureGoldCost(upgCreatureB, tier, true);
                int weeklyGrowth = (upgDw != null && hasUpg) ? upgDw.baseWeeklyGrowth : (baseDw != null ? baseDw.baseWeeklyGrowth : 0);

                if (hasBase && firstSelectableTier == -1)
                {
                    firstSelectableTier = tier;
                    firstSelectableVariant = hasUpg ? 1 : 0;
                    firstSelectableDwelling = hasUpg ? upgDw : baseDw;
                    firstSelectableCreature = hasUpg ? upgCreatureA : baseCreature;
                    firstSelectableCost = hasUpg ? upgCostA : baseCost;
                    firstSelectablePool = sharedPool;
                }

                if (_selectedTier == tier)
                {
                    if (_selectedVariantIndex == 0 && hasBase)
                    {
                        selectionStillValid = true;
                        _selectedDwelling = baseDw;
                        _selectedCreature = baseCreature;
                        _selectedCostPerUnit = baseCost;
                        _selectedAvailablePool = sharedPool;
                    }
                    else if (_selectedVariantIndex == 1 && hasUpg)
                    {
                        selectionStillValid = true;
                        _selectedDwelling = upgDw;
                        _selectedCreature = upgCreatureA;
                        _selectedCostPerUnit = upgCostA;
                        _selectedAvailablePool = sharedPool;
                    }
                    else if (_selectedVariantIndex == 2 && hasUpg)
                    {
                        selectionStillValid = true;
                        _selectedDwelling = upgDw;
                        _selectedCreature = upgCreatureB;
                        _selectedCostPerUnit = upgCostB;
                        _selectedAvailablePool = sharedPool;
                    }
                }

                BuildTierRow(
                    tier,
                    wellW,
                    rowHeight,
                    baseDw,
                    upgDw,
                    hasBase,
                    hasUpg,
                    baseCreature,
                    upgCreatureA,
                    upgCreatureB,
                    baseCost,
                    upgCostA,
                    upgCostB,
                    sharedPool,
                    weeklyGrowth
                );
            }

            if (builtCount == 0)
            {
                _selectedTier = -1;
                _selectedCreature = null;
                if (_footerPurchaseGroup != null) _footerPurchaseGroup.SetActive(false);
                if (_footerEmptyGroup != null) _footerEmptyGroup.SetActive(true);
                if (_openStageCreatureTitleText != null) _openStageCreatureTitleText.text = "";
                DeactivatePreviewRig();
                InvokeCreaturePreviewHook(null);
            }
            else
            {
                if (_footerPurchaseGroup != null) _footerPurchaseGroup.SetActive(true);
                if (_footerEmptyGroup != null) _footerEmptyGroup.SetActive(false);

                if (!selectionStillValid && firstSelectableTier != -1)
                {
                    SelectSquare(
                        firstSelectableTier,
                        firstSelectableVariant,
                        firstSelectableDwelling,
                        firstSelectableCreature,
                        firstSelectableCost,
                        firstSelectablePool,
                        rebuildHighlight: true
                    );
                }
                else
                {
                    RefreshFooterUI(playerRes);
                    UpdateOpenStageHeaderAndPreview();
                }
            }
        }

        private void BuildTierRow(
            int tier,
            float wellWidth,
            float rowHeight,
            TownBuildingDefinition baseDw,
            TownBuildingDefinition upgDw,
            bool hasBase,
            bool hasUpg,
            CreatureData baseCreature,
            CreatureData upgCreatureA,
            CreatureData upgCreatureB,
            int baseCost,
            int upgCostA,
            int upgCostB,
            int sharedPool,
            int weeklyGrowth)
        {
            GameObject rowObj = new GameObject($"TierRow_T{tier}", typeof(RectTransform), typeof(LayoutElement), typeof(Image));
            rowObj.transform.SetParent(_dwellingListContainer, false);
            _spawnedRowObjects.Add(rowObj);

            rowObj.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, rowHeight);
            LayoutElement le = rowObj.GetComponent<LayoutElement>();
            le.minHeight = rowHeight;
            le.preferredHeight = rowHeight;

            Image rowBg = rowObj.GetComponent<Image>();
            rowBg.color = (hasBase || hasUpg)
                ? new Color(0.15f, 0.13f, 0.11f, 0.72f)
                : new Color(0.10f, 0.09f, 0.08f, 0.45f);

            // Responsive square size so [Dwelling] + [Base | UpgA | UpgB] + [Avail/+Weekly] fit any viewport width
            float maxSquareByHeight = rowHeight - 10f;
            float maxSquareByWidth = (wellWidth - 150f) / 4f;
            float sqSize = Mathf.Clamp(Mathf.Min(maxSquareByHeight, maxSquareByWidth), 46f, 88f);
            const float sqGap = 8f;

            // 1. LEFT: Square Dwelling Icon
            float xCursor = 10f;
            GameObject dwTile = new GameObject("DwellingSquare", typeof(RectTransform), typeof(Image));
            dwTile.transform.SetParent(rowObj.transform, false);
            RectTransform dwRect = dwTile.GetComponent<RectTransform>();
            dwRect.anchorMin = new Vector2(0f, 0.5f);
            dwRect.anchorMax = new Vector2(0f, 0.5f);
            dwRect.pivot = new Vector2(0f, 0.5f);
            dwRect.anchoredPosition = new Vector2(xCursor, 0f);
            dwRect.sizeDelta = new Vector2(sqSize, sqSize);
            Image dwFrame = dwTile.GetComponent<Image>();
            dwFrame.type = Image.Type.Sliced;
            dwFrame.sprite = hasUpg
                ? MedievalUITheme.TileFrameBuilt
                : (hasBase ? MedievalUITheme.BronzeFrameSprite : MedievalUITheme.InnerWellSprite);
            dwFrame.color = (hasBase || hasUpg) ? Color.white : new Color(0.62f, 0.58f, 0.54f, 0.75f);

            GameObject dwIconObj = new GameObject("DwIcon", typeof(RectTransform), typeof(Image));
            dwIconObj.transform.SetParent(dwTile.transform, false);
            RectTransform dwiRect = dwIconObj.GetComponent<RectTransform>();
            dwiRect.anchorMin = Vector2.zero;
            dwiRect.anchorMax = Vector2.one;
            dwiRect.offsetMin = new Vector2(5f, 5f);
            dwiRect.offsetMax = new Vector2(-5f, -5f);
            Image dwiImg = dwIconObj.GetComponent<Image>();
            TownBuildingDefinition activeDw = (hasUpg && upgDw != null) ? upgDw : (baseDw ?? upgDw);
            dwiImg.sprite = MedievalUITheme.GetSpecificBuildingIcon(activeDw, _currentTown.faction);
            dwiImg.preserveAspect = true;
            dwiImg.color = (hasBase || hasUpg) ? Color.white : new Color(0.45f, 0.42f, 0.38f, 0.65f);
            dwiImg.raycastTarget = false;

            EventTrigger dwTrigger = dwTile.AddComponent<EventTrigger>();
            var dwEnter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            dwEnter.callback.AddListener((_) => ShowDwellingTooltip(dwRect, baseDw, upgDw, tier, hasBase, hasUpg, sharedPool, weeklyGrowth));
            dwTrigger.triggers.Add(dwEnter);
            var dwExit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            dwExit.callback.AddListener((_) => HideFloatingStatTooltip());
            dwTrigger.triggers.Add(dwExit);

            // 2. CENTER: 3 Pure Square Portrait Tiles Side-by-Side (Base | Upgrade A | Upgrade B)
            xCursor += sqSize + 16f;

            // Base Square
            BuildPortraitSquare(
                rowObj.transform,
                xPos: xCursor,
                sqSize: sqSize,
                tier: tier,
                variantIndex: 0,
                isUnlocked: hasBase,
                lockHint: "Build Base Dwelling Required",
                dwelling: baseDw,
                creature: baseCreature,
                costPerUnit: baseCost,
                availablePool: sharedPool,
                weeklyGrowth: weeklyGrowth
            );
            xCursor += sqSize + sqGap;

            // Upgrade Variant A Square
            BuildPortraitSquare(
                rowObj.transform,
                xPos: xCursor,
                sqSize: sqSize,
                tier: tier,
                variantIndex: 1,
                isUnlocked: hasUpg,
                lockHint: hasBase ? "Upgrade Dwelling Required" : "Build Dwelling Required",
                dwelling: upgDw,
                creature: upgCreatureA,
                costPerUnit: upgCostA,
                availablePool: sharedPool,
                weeklyGrowth: weeklyGrowth
            );
            xCursor += sqSize + sqGap;

            // Upgrade Variant B Square
            BuildPortraitSquare(
                rowObj.transform,
                xPos: xCursor,
                sqSize: sqSize,
                tier: tier,
                variantIndex: 2,
                isUnlocked: hasUpg,
                lockHint: hasBase ? "Upgrade Dwelling Required" : "Build Dwelling Required",
                dwelling: upgDw,
                creature: upgCreatureB,
                costPerUnit: upgCostB,
                availablePool: sharedPool,
                weeklyGrowth: weeklyGrowth
            );
            xCursor += sqSize + 12f;

            // 3. RIGHT: Clean "Available / +Weekly" Readout (matching "17 / +34" in HoMM V reference)
            GameObject growthObj = new GameObject("PoolGrowthReadout", typeof(RectTransform), typeof(TextMeshProUGUI));
            growthObj.transform.SetParent(rowObj.transform, false);
            RectTransform grRect = growthObj.GetComponent<RectTransform>();
            grRect.anchorMin = new Vector2(0f, 0f);
            grRect.anchorMax = new Vector2(1f, 1f);
            grRect.offsetMin = new Vector2(xCursor, 4f);
            grRect.offsetMax = new Vector2(-8f, -4f);

            TextMeshProUGUI grTxt = growthObj.GetComponent<TextMeshProUGUI>();
            grTxt.fontSize = 14.5f;
            grTxt.fontStyle = FontStyles.Italic;
            grTxt.alignment = TextAlignmentOptions.MidlineLeft;
            grTxt.textWrappingMode = TextWrappingModes.NoWrap;
            grTxt.raycastTarget = false;

            if (hasBase || hasUpg)
            {
                grTxt.text = $"<color={MedievalUITheme.HexIvory}>{sharedPool}</color> <color={MedievalUITheme.HexMuted}>/ +{weeklyGrowth}</color>";
            }
            else
            {
                int baseGrowth = baseDw != null ? baseDw.baseWeeklyGrowth : 0;
                grTxt.text = $"<color=#6A6054>0 / +{baseGrowth}</color>";
            }
        }

        private static Sprite ResolveSquarePortraitSprite(CreatureData creature)
        {
            if (creature == null) return null;
            // DefaultTroop is the universal placeholder for missing troop assets - keep its square portrait clean and blank
            if (IsDefaultPlaceholderTroop(creature)) return null;
            if (creature.Icon != null) return creature.Icon;
            return MedievalUITheme.LoadRealCreaturePortrait(creature);
        }

        private static bool IsDefaultPlaceholderTroop(CreatureData creature)
        {
            if (creature == null) return true;
            string n = (creature.name ?? "").Trim();
            return string.Equals(n, "DefaultTroop", StringComparison.OrdinalIgnoreCase);
        }

        private void BuildPortraitSquare(
            Transform parent,
            float xPos,
            float sqSize,
            int tier,
            int variantIndex,
            bool isUnlocked,
            string lockHint,
            TownBuildingDefinition dwelling,
            CreatureData creature,
            int costPerUnit,
            int availablePool,
            int weeklyGrowth)
        {
            bool isSelected = isUnlocked && _selectedTier == tier && _selectedVariantIndex == variantIndex;

            GameObject sqObj = new GameObject($"UnitSq_T{tier}_V{variantIndex}", typeof(RectTransform), typeof(Image), typeof(Button));
            sqObj.transform.SetParent(parent, false);
            RectTransform sqRect = sqObj.GetComponent<RectTransform>();
            sqRect.anchorMin = new Vector2(0f, 0.5f);
            sqRect.anchorMax = new Vector2(0f, 0.5f);
            sqRect.pivot = new Vector2(0f, 0.5f);
            sqRect.anchoredPosition = new Vector2(xPos, 0f);
            sqRect.sizeDelta = new Vector2(sqSize, sqSize);

            // Recessed portrait well backing (clean default blank slot when creature has no real PNG assigned)
            Image sqBg = sqObj.GetComponent<Image>();
            MedievalUITheme.ApplyInnerWell(sqBg);
            if (isSelected)
            {
                sqBg.color = new Color(1.25f, 1.12f, 0.85f, 1f);
            }
            else if (isUnlocked)
            {
                sqBg.color = new Color(0.95f, 0.92f, 0.88f, 1f);
            }
            else
            {
                sqBg.color = new Color(0.55f, 0.50f, 0.46f, 0.72f);
            }

            // Border Trim: Golden Selection Border (like reference) OR Subtle Upgrade / Bronze Trim
            Outline border = sqObj.AddComponent<Outline>();
            if (isSelected)
            {
                border.effectColor = MedievalUITheme.GoldHighlight;
                border.effectDistance = new Vector2(2.6f, -2.6f);
            }
            else if (isUnlocked)
            {
                border.effectColor = variantIndex == 2
                    ? new Color(0.52f, 0.82f, 0.98f, 0.80f)
                    : (variantIndex == 1 ? new Color(0.86f, 0.70f, 0.36f, 0.80f) : new Color(0.55f, 0.44f, 0.26f, 0.70f));
                border.effectDistance = new Vector2(1.5f, -1.5f);
            }
            else
            {
                border.effectColor = new Color(0.28f, 0.24f, 0.20f, 0.55f);
                border.effectDistance = new Vector2(1.2f, -1.2f);
            }

            // Real Creature PNG/Sprite ONLY (if missing/null or DefaultTroop fallback, leave clean blank recessed square)
            Sprite realPortrait = ResolveSquarePortraitSprite(creature);
            if (realPortrait != null)
            {
                GameObject portImgObj = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
                portImgObj.transform.SetParent(sqObj.transform, false);
                RectTransform piRect = portImgObj.GetComponent<RectTransform>();
                piRect.anchorMin = Vector2.zero;
                piRect.anchorMax = Vector2.one;
                piRect.offsetMin = new Vector2(4f, 4f);
                piRect.offsetMax = new Vector2(-4f, -4f);
                Image pImg = portImgObj.GetComponent<Image>();
                pImg.sprite = realPortrait;
                pImg.preserveAspect = true;
                pImg.color = isUnlocked ? Color.white : new Color(0.45f, 0.42f, 0.38f, 0.72f);
                pImg.raycastTarget = false;
            }

            // Top-Right Upgrade Badge (Upgrade A = Gilded Chevron, Upgrade B = Silver-Azure Double Chevron)
            if (variantIndex > 0)
            {
                GameObject upgBadgeObj = new GameObject("UpgradeBadge", typeof(RectTransform), typeof(Image));
                upgBadgeObj.transform.SetParent(sqObj.transform, false);
                RectTransform ubRect = upgBadgeObj.GetComponent<RectTransform>();
                ubRect.anchorMin = new Vector2(1f, 1f);
                ubRect.anchorMax = new Vector2(1f, 1f);
                ubRect.pivot = new Vector2(1f, 1f);
                ubRect.anchoredPosition = new Vector2(-3f, -3f);
                ubRect.sizeDelta = new Vector2(17f, 17f);
                Image ubImg = upgBadgeObj.GetComponent<Image>();
                ubImg.sprite = variantIndex == 2 ? MedievalUITheme.IconUpgradeBadgeB : MedievalUITheme.IconUpgradeBadgeA;
                ubImg.preserveAspect = true;
                ubImg.color = isUnlocked ? Color.white : new Color(0.55f, 0.52f, 0.48f, 0.65f);
                ubImg.raycastTarget = false;
            }

            if (isUnlocked)
            {
                // Bottom-Right Available Count Overlay (matching "17" in bottom-right of each portrait square)
                GameObject cntBg = new GameObject("CountOverlayBg", typeof(RectTransform), typeof(Image));
                cntBg.transform.SetParent(sqObj.transform, false);
                RectTransform cbRect = cntBg.GetComponent<RectTransform>();
                cbRect.anchorMin = new Vector2(1f, 0f);
                cbRect.anchorMax = new Vector2(1f, 0f);
                cbRect.pivot = new Vector2(1f, 0f);
                cbRect.anchoredPosition = new Vector2(-3f, 3f);
                cbRect.sizeDelta = new Vector2(Mathf.Min(34f, sqSize * 0.52f), 17f);
                Image cbImg = cntBg.GetComponent<Image>();
                cbImg.color = new Color(0.05f, 0.04f, 0.03f, 0.82f);
                cbImg.raycastTarget = false;

                GameObject cntObj = new GameObject("CountTxt", typeof(RectTransform), typeof(TextMeshProUGUI));
                cntObj.transform.SetParent(cntBg.transform, false);
                StretchFull(cntObj.GetComponent<RectTransform>());
                TextMeshProUGUI cntTxt = cntObj.GetComponent<TextMeshProUGUI>();
                cntTxt.text = $"<b>{availablePool}</b>";
                cntTxt.fontSize = 11.5f;
                cntTxt.color = availablePool > 0 ? Color.white : MedievalUITheme.IvoryMuted;
                cntTxt.alignment = TextAlignmentOptions.MidlineRight;
                cntTxt.margin = new Vector4(2f, 0f, 3f, 0f);
                cntTxt.raycastTarget = false;
            }
            else
            {
                // Subtle Lock Overlay in Bottom-Left when dwelling/upgrade is unbuilt
                GameObject lockObj = new GameObject("LockOverlay", typeof(RectTransform), typeof(Image));
                lockObj.transform.SetParent(sqObj.transform, false);
                RectTransform lRect = lockObj.GetComponent<RectTransform>();
                lRect.anchorMin = new Vector2(0f, 0f);
                lRect.anchorMax = new Vector2(0f, 0f);
                lRect.pivot = new Vector2(0f, 0f);
                lRect.anchoredPosition = new Vector2(4f, 4f);
                lRect.sizeDelta = new Vector2(16f, 16f);
                Image lImg = lockObj.GetComponent<Image>();
                lImg.sprite = MedievalUITheme.IconLock;
                lImg.preserveAspect = true;
                lImg.color = new Color(0.82f, 0.76f, 0.68f, 0.72f);
                lImg.raycastTarget = false;
            }

            // Single Left-Click Selection -> highlights square, updates footer, shows gilded title & live 3D model
            Button btn = sqObj.GetComponent<Button>();
            btn.interactable = isUnlocked;
            if (isUnlocked)
            {
                btn.onClick.AddListener(() =>
                {
                    SelectSquare(tier, variantIndex, dwelling, creature, costPerUnit, availablePool, rebuildHighlight: true);
                });
            }

            // Short stats while hovering, the page of the creature on a right click
            EventTrigger trigger = sqObj.AddComponent<EventTrigger>();

            var pEnter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            pEnter.callback.AddListener((_) =>
            {
                ShowFloatingStatTooltip(sqRect, creature, dwelling, tier, variantIndex, isUnlocked, lockHint, costPerUnit, availablePool, weeklyGrowth);
            });
            trigger.triggers.Add(pEnter);

            if (creature != null && !IsDefaultPlaceholderTroop(creature))
            {
                int index = _shownTroops.Count;
                _shownTroops.Add(new TroopEntry
                {
                    Place = index,
                    Creature = creature,
                    CountLabel = "To hire",
                    Count = isUnlocked ? availablePool.ToString() : "0",
                    Note = isUnlocked ? $"{costPerUnit:N0} Gold each, {weeklyGrowth} more every week" : lockHint,
                    Hero = _visitingHero
                });
                RightClickArea.Add(sqObj, () =>
                {
                    HideFloatingStatTooltip();
                    CreatureInfoUI.GetOrCreateInstance().Show(_shownTroops, index, null);
                });
            }

            var pExit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            pExit.callback.AddListener((_) => HideFloatingStatTooltip());
            trigger.triggers.Add(pExit);
        }

        private void SelectSquare(
            int tier,
            int variantIndex,
            TownBuildingDefinition dwelling,
            CreatureData creature,
            int costPerUnit,
            int availablePool,
            bool rebuildHighlight)
        {
            _selectedTier = tier;
            _selectedVariantIndex = variantIndex;
            _selectedIsUpgraded = variantIndex > 0;
            _selectedDwelling = dwelling;
            _selectedCreature = creature;
            _selectedCostPerUnit = costPerUnit;
            _selectedAvailablePool = availablePool;

            var playerRes = GetActivePlayerResources();
            int maxAfford = GetMaxAffordable(playerRes);
            _selectedQuantity = maxAfford > 0 ? maxAfford : 0;

            if (rebuildHighlight)
            {
                RefreshList();
            }
            else
            {
                RefreshFooterUI(playerRes);
                UpdateOpenStageHeaderAndPreview();
            }
        }

        private void UpdateOpenStageHeaderAndPreview()
        {
            if (_openStageCreatureTitleText != null)
            {
                if (_openStageTitleFontMaterial == null)
                {
                    ApplyOpenStageTitleOutlineMaterial();
                }

                if (_selectedTier > 0)
                {
                    _openStageCreatureTitleText.text = FormatCreatureTitle(_selectedCreature, _selectedTier, _selectedVariantIndex);
                }
                else
                {
                    _openStageCreatureTitleText.text = "";
                }
            }

            InvokeCreaturePreviewHook(_selectedTier > 0 ? (_selectedCreature ?? LoadSingleDefaultTroop()) : null);
        }

        private static string FormatCreatureTitle(CreatureData creature, int tier, int variantIndex)
        {
            bool isDefault = IsDefaultPlaceholderTroop(creature);
            string rawName = (creature != null && !string.IsNullOrEmpty(creature.CreatureName) &&
                              !string.Equals(creature.CreatureName, "New Creature", StringComparison.OrdinalIgnoreCase))
                ? MedievalUITheme.SanitizeAscii(creature.CreatureName)
                : (isDefault ? $"Default Troop (T{tier})" : $"Tier {tier} Unit");

            if (variantIndex == 1 && (isDefault || MedievalUITheme.GetUpgradeRank(creature) == 0))
            {
                return $"{rawName} - Upgrade A";
            }
            if (variantIndex == 2 && (isDefault || MedievalUITheme.GetUpgradeRank(creature) < 2))
            {
                return $"{rawName} - Upgrade B";
            }
            return rawName;
        }

        private PlayerResources GetActivePlayerResources()
        {
            var gdm = GameDataManager.GetOrCreateInstance();
            int recruitOwner = (_visitingHero != null && gdm != null)
                ? (_visitingHero == gdm.player2Hero ? 2 : 1)
                : (_currentTown != null ? _currentTown.ownerPlayerIndex : 1);
            return gdm?.GetResourcesForPlayer(recruitOwner);
        }

        private int GetMaxAffordable(PlayerResources playerRes)
        {
            if (_selectedAvailablePool <= 0) return 0;
            if (_selectedCostPerUnit <= 0 || playerRes == null) return _selectedAvailablePool;
            return Mathf.Min(_selectedAvailablePool, playerRes.gold / _selectedCostPerUnit);
        }

        private void AdjustSelectedQty(int delta)
        {
            var playerRes = GetActivePlayerResources();
            int maxAfford = GetMaxAffordable(playerRes);
            _selectedQuantity = Mathf.Clamp(_selectedQuantity + delta, 0, maxAfford);
            RefreshFooterUI(playerRes);
        }

        private void SetSelectedQtyMax()
        {
            var playerRes = GetActivePlayerResources();
            _selectedQuantity = GetMaxAffordable(playerRes);
            RefreshFooterUI(playerRes);
        }

        private void RefreshFooterUI(PlayerResources playerRes)
        {
            if (_selectedTier <= 0) return;

            int maxAfford = GetMaxAffordable(playerRes);
            _selectedQuantity = Mathf.Clamp(_selectedQuantity, 0, maxAfford);

            if (_footerPortraitImg != null)
            {
                Sprite realPortrait = ResolveSquarePortraitSprite(_selectedCreature);
                _footerPortraitImg.gameObject.SetActive(realPortrait != null);
                if (realPortrait != null) _footerPortraitImg.sprite = realPortrait;
            }

            string cName = FormatCreatureTitle(_selectedCreature, _selectedTier, _selectedVariantIndex);
            string nameHex = _selectedVariantIndex == 2
                ? MedievalUITheme.HexAzure
                : (_selectedVariantIndex == 1 ? MedievalUITheme.HexGold : MedievalUITheme.HexIvory);
            string targetStr = _visitingHero != null
                ? $"-> Hero ({MedievalUITheme.SanitizeAscii(_visitingHero.heroName)})"
                : "-> Town Garrison";

            if (_footerNameText != null)
            {
                _footerNameText.text =
                    $"<color={nameHex}><b>{cName}</b></color>\n" +
                    $"<size=10.5><color={MedievalUITheme.HexMuted}>{targetStr}</color></size>\n" +
                    $"<size=11><color={MedievalUITheme.HexEmerald}>Avail: {_selectedAvailablePool}</color> | <color={MedievalUITheme.HexGold}>{_selectedCostPerUnit:N0}g</color></size>";
            }

            int totalGold = _selectedQuantity * _selectedCostPerUnit;
            if (_footerQtyText != null)
            {
                _footerQtyText.text =
                    $"<color={MedievalUITheme.HexIvory}><b>x{_selectedQuantity}</b></color>\n" +
                    $"<size=10.5><color={MedievalUITheme.HexGold}>{totalGold:N0}g</color></size>";
            }

            bool canAdjust = maxAfford > 0;
            if (_btnDec != null) { _btnDec.interactable = canAdjust && _selectedQuantity > 0; MedievalUITheme.ApplyIronButton(_btnDec); }
            if (_btnInc != null) { _btnInc.interactable = canAdjust && _selectedQuantity < maxAfford; MedievalUITheme.ApplyIronButton(_btnInc); }
            if (_btnMax != null) { _btnMax.interactable = canAdjust; MedievalUITheme.ApplyIronButton(_btnMax); }

            if (_btnRecruit != null)
            {
                _btnRecruit.interactable = _selectedQuantity > 0 && maxAfford >= _selectedQuantity;
                if (_btnRecruitLabel != null)
                {
                    _btnRecruitLabel.text = _selectedAvailablePool == 0 ? "<b>Sold Out</b>" : $"<b>Recruit ({_selectedQuantity})</b>";
                }
                MedievalUITheme.ApplyIronButton(_btnRecruit, _btnRecruitLabel, primaryAccent: true);
            }
        }

        private void ExecuteSelectedRecruitment()
        {
            if (_currentTown == null || _selectedTier <= 0 || _selectedQuantity <= 0) return;

            var playerRes = GetActivePlayerResources();
            if (playerRes == null) return;

            int count = _selectedQuantity;

            // Guarantee non-null CreatureData using the single consistent DefaultTroop fallback
            CreatureData creatureToRecruit = _selectedCreature;
            if (creatureToRecruit == null)
            {
                var allCreatures = GetSafeAllCreatures();
                CreatureData baseFallback = FindBaseCreatureForTier(allCreatures, _selectedTier);
                if (_selectedVariantIndex == 1)
                {
                    creatureToRecruit = ResolveUpgradedCreature(_currentTown, _selectedTier, 1, baseFallback, null, allCreatures);
                }
                else if (_selectedVariantIndex == 2)
                {
                    CreatureData upgA = ResolveUpgradedCreature(_currentTown, _selectedTier, 1, baseFallback, null, allCreatures);
                    creatureToRecruit = ResolveUpgradedCreature(_currentTown, _selectedTier, 2, baseFallback, upgA, allCreatures);
                }
                else
                {
                    creatureToRecruit = baseFallback;
                }
            }

            if (creatureToRecruit == null)
            {
                creatureToRecruit = LoadSingleDefaultTroop();
            }

            if (creatureToRecruit == null)
            {
                Debug.LogWarning("[TownRecruitmentUI] No valid CreatureData asset available to recruit.");
                return;
            }

            int unitCost = GetCreatureGoldCost(creatureToRecruit, _selectedTier, _selectedVariantIndex > 0);
            int totalCost = count * unitCost;
            if (playerRes.gold < totalCost)
            {
                Debug.LogWarning("[TownRecruitmentUI] Not enough gold to recruit units!");
                return;
            }

            if (_selectedVariantIndex > 0 && creatureToRecruit.UpgradeRank == 0)
            {
                MedievalUITheme.RegisterFallbackUpgradeRank(creatureToRecruit, _selectedVariantIndex);
            }

            if (!DeductSharedTierReserve(_currentTown, _selectedTier, _selectedIsUpgraded, count))
            {
                Debug.LogWarning("[TownRecruitmentUI] Not enough dwelling reserves!");
                return;
            }

            playerRes.gold -= totalCost;

            if (_visitingHero != null)
            {
                AddArmyUnits(_visitingHero.army, creatureToRecruit, count);
                Debug.Log($"[TownRecruitmentUI] Recruited {count}x {creatureToRecruit.CreatureName} (Variant {_selectedVariantIndex}) into Hero '{_visitingHero.heroName}'!");
            }
            else
            {
                AddArmyUnits(_currentTown.garrisonArmy, creatureToRecruit, count);
                Debug.Log($"[TownRecruitmentUI] Recruited {count}x {creatureToRecruit.CreatureName} (Variant {_selectedVariantIndex}) into Garrison of '{_currentTown.townName}'!");
            }

            if (HommClone.Audio.AudioManager.Instance != null)
            {
                HommClone.Audio.AudioManager.Instance.PlayNotificationSound();
            }

            RefreshList();
            TownScreenUI.Instance?.RefreshScreen();
            var resUI = FindFirstObjectByType<ResourceBarUI>();
            if (resUI != null) resUI.UpdateUI();
        }

        private static bool DeductSharedTierReserve(TownData town, int tier, bool preferUpgradedBucket, int count)
        {
            if (town == null || count <= 0) return false;

            int primaryAvail = town.GetDwellingReserve(tier, preferUpgradedBucket);
            int secondaryAvail = town.GetDwellingReserve(tier, !preferUpgradedBucket);
            if (primaryAvail + secondaryAvail < count) return false;

            int takePrimary = Mathf.Min(primaryAvail, count);
            int takeSecondary = count - takePrimary;

            if (takePrimary > 0 && !town.DeductDwellingReserve(tier, preferUpgradedBucket, takePrimary)) return false;
            if (takeSecondary > 0 && !town.DeductDwellingReserve(tier, !preferUpgradedBucket, takeSecondary)) return false;
            return true;
        }

        private void AddArmyUnits(List<ArmySlot> army, CreatureData creature, int count)
        {
            if (army == null || creature == null || count <= 0) return;

            foreach (var slot in army)
            {
                if (slot != null && slot.creatureData != null && slot.creatureData == creature)
                {
                    slot.count += count;
                    return;
                }
            }

            for (int i = 0; i < army.Count; i++)
            {
                if (army[i] == null || army[i].creatureData == null || army[i].count <= 0)
                {
                    army[i] = new ArmySlot(creature, count);
                    return;
                }
            }

            if (army.Count < 7)
            {
                army.Add(new ArmySlot(creature, count));
            }
        }

        private static List<CreatureData> GetSafeAllCreatures()
        {
            var result = new List<CreatureData>();
            var fromSave = SaveSystem.GetAllCreatures();
            if (fromSave != null)
            {
                for (int i = 0; i < fromSave.Count; i++)
                {
                    if (fromSave[i] != null && !result.Contains(fromSave[i])) result.Add(fromSave[i]);
                }
            }
            if (result.Count == 0)
            {
                var loaded = Resources.FindObjectsOfTypeAll<CreatureData>();
                if (loaded != null)
                {
                    for (int i = 0; i < loaded.Length; i++)
                    {
                        if (loaded[i] != null && !result.Contains(loaded[i])) result.Add(loaded[i]);
                    }
                }
            }
            return result;
        }

        /// <summary>
        /// Loads the single designated default fallback troop (Resources/Creatures/DefaultTroop.asset,
        /// with Editor fallback to Assets/Prefabs/CreaturePrefabs/DefaultTroop.asset, and final safety net Peasant).
        /// Never selects random creatures or TestTroop* assets.
        /// </summary>
        public static CreatureData LoadSingleDefaultTroop()
        {
            if (_cachedSingleDefaultTroop != null) return _cachedSingleDefaultTroop;

            _cachedSingleDefaultTroop = Resources.Load<CreatureData>("Creatures/DefaultTroop");
#if UNITY_EDITOR
            if (_cachedSingleDefaultTroop == null)
            {
                _cachedSingleDefaultTroop = AssetDatabase.LoadAssetAtPath<CreatureData>("Assets/Resources/Creatures/DefaultTroop.asset")
                    ?? AssetDatabase.LoadAssetAtPath<CreatureData>("Assets/Prefabs/CreaturePrefabs/DefaultTroop.asset");
            }
#endif
            if (_cachedSingleDefaultTroop == null)
            {
                _cachedSingleDefaultTroop = Resources.Load<CreatureData>("Creatures/Haven/Tier_1/Peasant");
            }

            return _cachedSingleDefaultTroop;
        }

        /// <summary>
        /// Loads the single designated default 3D troop model prefab when a CreatureData has no Prefab assigned
        /// (Resources/Creatures/TroopPrefab, falling back to Peasant.Prefab or HeroSerge).
        /// </summary>
        private static GameObject LoadSingleDefaultTroopPrefab()
        {
            if (_cachedSingleDefaultTroopPrefab != null) return _cachedSingleDefaultTroopPrefab;

            _cachedSingleDefaultTroopPrefab = Resources.Load<GameObject>("Creatures/TroopPrefab");
#if UNITY_EDITOR
            if (_cachedSingleDefaultTroopPrefab == null)
            {
                _cachedSingleDefaultTroopPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Creatures/TroopPrefab.prefab")
                    ?? AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/CreaturePrefabs/TroopPrefab.prefab");
            }
#endif
            if (_cachedSingleDefaultTroopPrefab == null)
            {
                CreatureData peasant = Resources.Load<CreatureData>("Creatures/Haven/Tier_1/Peasant");
                if (peasant != null && peasant.Prefab != null)
                {
                    _cachedSingleDefaultTroopPrefab = peasant.Prefab;
                }
            }
            if (_cachedSingleDefaultTroopPrefab == null)
            {
                _cachedSingleDefaultTroopPrefab = MedievalUITheme.LoadDefaultHeroModelPrefab();
            }

            return _cachedSingleDefaultTroopPrefab;
        }

        private static bool IsExcludedTestOrPlaceholderAsset(CreatureData c)
        {
            if (c == null) return true;
            string n = (c.name ?? "").ToLowerInvariant();
            string cn = (c.CreatureName ?? "").ToLowerInvariant();
            if (n.Contains("testtroop") || cn.Contains("testtroop")) return true;
            if (n == "defaulttroop") return true;
            return false;
        }

        private CreatureData FindBaseCreatureForTier(List<CreatureData> pool, int tier)
        {
            Faction targetFaction = _currentTown != null ? _currentTown.faction : Faction.Haven;

            if (pool != null && pool.Count > 0)
            {
                var matches = pool.FindAll(c =>
                    c != null &&
                    !IsExcludedTestOrPlaceholderAsset(c) &&
                    c.FactionType == targetFaction &&
                    c.Tier == tier);

                if (matches.Count > 0)
                {
                    // Prefer canonical Base (rank 0) creature before alphabetical fallback
                    var rankZero = matches.FindAll(c => ProceduralCreatureVisualBuilder.GetEffectiveUpgradeRank(c) == 0);
                    if (rankZero.Count > 0)
                    {
                        rankZero.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
                        return rankZero[0];
                    }

                    matches.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
                    return matches[0];
                }

                if (targetFaction == Faction.Necropolis && tier == 1)
                {
                    var skel = pool.Find(c =>
                        c != null &&
                        !IsExcludedTestOrPlaceholderAsset(c) &&
                        (c.CreatureName.ToLowerInvariant().Contains("skeleton") || c.name.ToLowerInvariant().Contains("skeleton")));
                    if (skel != null) return skel;
                }
            }

            // Consistent single default fallback (no cross-faction or random creature selection)
            return LoadSingleDefaultTroop();
        }

        /// <summary>
        /// Null-safe dual-upgrade resolver for Upgrade Variant A (variantIndex = 1) and Upgrade Variant B (variantIndex = 2).
        /// Uses a real distinct upgraded CreatureData asset of the exact faction & tier if present;
        /// otherwise consistently returns the single designated DefaultTroop (never random or TestTroop* assets).
        /// </summary>
        public static CreatureData ResolveUpgradedCreature(
            TownData town,
            int tier,
            int variantIndex,
            CreatureData baseCreature,
            CreatureData excludeCreature = null,
            List<CreatureData> allCreatures = null)
        {
            if (baseCreature != null)
            {
                CreatureData directVariant = variantIndex == 1
                    ? baseCreature.UpgradeVariantA
                    : (variantIndex == 2 ? baseCreature.UpgradeVariantB : null);

                if (directVariant != null &&
                    !IsExcludedTestOrPlaceholderAsset(directVariant) &&
                    directVariant != excludeCreature)
                {
                    return directVariant;
                }
            }

            var pool = allCreatures ?? GetSafeAllCreatures();
            Faction faction = town != null ? town.faction : Faction.Haven;

            if (pool != null && pool.Count > 0)
            {
                var exactSiblings = pool.FindAll(c =>
                    c != null &&
                    !IsExcludedTestOrPlaceholderAsset(c) &&
                    c != baseCreature &&
                    c != excludeCreature &&
                    c.FactionType == faction &&
                    c.Tier == tier);

                if (exactSiblings.Count > 0)
                {
                    // Prefer canonical UpgradeRank match for this variant slot before alphabetical fallback
                    var rankMatches = exactSiblings.FindAll(c => ProceduralCreatureVisualBuilder.GetEffectiveUpgradeRank(c) == variantIndex);
                    if (rankMatches.Count > 0)
                    {
                        rankMatches.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
                        return rankMatches[0];
                    }

                    exactSiblings.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
                    // Fallback only when explicit links and UpgradeRank are absent
                    CreatureData pickedExact = exactSiblings[0];
                    MedievalUITheme.RegisterFallbackUpgradeRank(pickedExact, variantIndex);
                    return pickedExact;
                }
            }

            CreatureData singleDefault = LoadSingleDefaultTroop();
            return singleDefault != null ? singleDefault : baseCreature;
        }

        private int GetCreatureGoldCost(CreatureData creature, int tier, bool isUpgraded)
        {
            if (creature != null && creature.GoldCost > 0)
            {
                return creature.GoldCost;
            }
            return GetCreatureGoldCost(tier, isUpgraded);
        }

        private int GetCreatureGoldCost(int tier, bool isUpgraded)
        {
            int baseCost = tier switch
            {
                1 => 22,
                2 => 45,
                3 => 85,
                4 => 160,
                5 => 350,
                6 => 850,
                7 => 2500,
                _ => 50
            };
            return isUpgraded ? Mathf.CeilToInt(baseCost * 1.4f) : baseCost;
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
