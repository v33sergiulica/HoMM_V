using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using UnityEngine.InputSystem;
using TMPro;
using HommClone.Creatures;
using HommClone.World;
using HommClone.UI;

namespace HommClone.Towns.UI
{
    /// <summary>
    /// Master Town Screen orchestrator in Heroes of Might and Magic V style.
    /// Owns an opaque solid medieval backdrop (plus Resources/UI/TownBg_&lt;Faction&gt; art layer),
    /// hides ScreenSpace World Map HUD canvases while open, and coordinates mutually exclusive
    /// Building Tree and Creature Recruitment overlays.
    /// </summary>
    public class TownScreenUI : MonoBehaviour
    {
        public static TownScreenUI Instance { get; private set; }

        private GameObject _canvasObj;
        private GameObject _mainPanelObj;
        private Image _solidBackdropImg;
        private Image _customTownBgImg;
        private GameObject _videoHolderObj;
        private VideoPlayer _townVideoPlayer;
        private RenderTexture _townVideoRenderTexture;
        private RawImage _townVideoRawImage;
        private AspectRatioFitter _townVideoAspectFitter;
        private string _loadedVideoPath = "";
        private bool _townVideoRevealed = false;
        private bool _videoPausedByUser = false;
        private GameObject _actionWheelPanelObj;
        private GameObject _centerEmblemObj;
        private Image _centerEmblemIcon;
        private TextMeshProUGUI _centerEmblemText;

        private Image _townFactionIcon;
        private TextMeshProUGUI _townTitleText;
        private TextMeshProUGUI _ownerBadgeText;
        private TextMeshProUGUI _goldValText;
        private TextMeshProUGUI _woodValText;
        private TextMeshProUGUI _oreValText;
        private TextMeshProUGUI _gemsValText;

        // Streamlined Bottom Army Bars
        private GameObject _bottomArmyPanelObj;
        private Transform _garrisonSlotsContainer;
        private Transform _heroSlotsContainer;
        private GameObject _heroArmyRowObj;
        private GameObject _noHeroNoticeObj;
        private TextMeshProUGUI _heroNameLabel;
        private Image _heroPortraitImg;

        // Sub-interfaces (strictly mutually exclusive)
        private TownBuildingTreeUI _buildingTreeUI;
        private TownRecruitmentUI _recruitmentUI;

        // Cached ScreenSpace World HUD canvases disabled while Town Screen is open
        private readonly List<Canvas> _hiddenWorldCanvases = new List<Canvas>();

        private TownData _activeTown;
        private HeroData _visitingHero;
        private readonly List<TownData> _allPlayerTowns = new List<TownData>();
        private int _currentTownIndex = 0;

        public bool IsOpen => _canvasObj != null && _canvasObj.activeSelf;
        public TownData ActiveTown => _activeTown;
        public HeroData VisitingHero => _visitingHero;

        public static TownScreenUI GetOrCreateInstance()
        {
            if (Instance == null)
            {
                var existing = FindFirstObjectByType<TownScreenUI>();
                if (existing != null)
                {
                    Instance = existing;
                }
                else
                {
                    GameObject obj = new GameObject("TownScreenUI_Manager");
                    Instance = obj.AddComponent<TownScreenUI>();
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
            CloseTownScreen();
        }

        private void OnDestroy()
        {
            CleanupTownVideo();
            RestoreWorldHudCanvases();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            // Secondary reveal guard if platform VideoPlayer backend skips frameReady callback
            if (IsOpen && !_townVideoRevealed && _townVideoPlayer != null && _townVideoRawImage != null &&
                _townVideoPlayer.isPrepared && _townVideoPlayer.isPlaying && _townVideoPlayer.frame > 0)
            {
                RevealTownVideo();
            }

            if (!IsOpen || Keyboard.current == null) return;

            if (Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (_buildingTreeUI != null && _buildingTreeUI.IsVisible)
                {
                    _buildingTreeUI.Hide();
                    UpdateCenterEmblemVisibility();
                }
                else if (_recruitmentUI != null && _recruitmentUI.IsOpen)
                {
                    _recruitmentUI.Hide();
                    UpdateCenterEmblemVisibility();
                }
                else
                {
                    CloseTownScreen();
                }
            }
        }

        private void BuildUI()
        {
            if (_canvasObj != null) return;

            _canvasObj = new GameObject("TownScreenCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvasObj.transform.SetParent(transform, false);

            Canvas canvas = _canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 95;

            MedievalUITheme.ConfigureCanvasScaler(_canvasObj.GetComponent<CanvasScaler>());

            // 1. Opaque Full-Screen Solid Dark Medieval Slate/Obsidian Backdrop (completely hides 3D World Map)
            _mainPanelObj = new GameObject("TownBackdropRoot", typeof(RectTransform), typeof(Image));
            _mainPanelObj.transform.SetParent(_canvasObj.transform, false);
            StretchFull(_mainPanelObj.GetComponent<RectTransform>());

            _solidBackdropImg = _mainPanelObj.GetComponent<Image>();
            _solidBackdropImg.color = new Color(0.082f, 0.071f, 0.063f, 1f); // Opaque #151210
            _solidBackdropImg.raycastTarget = true;

            // 2. Optional Painted Art Layer (Resources/UI/TownBg_<Faction>)
            GameObject customBgObj = new GameObject("CustomTownArtLayer", typeof(RectTransform), typeof(Image));
            customBgObj.transform.SetParent(_mainPanelObj.transform, false);
            StretchFull(customBgObj.GetComponent<RectTransform>());
            _customTownBgImg = customBgObj.GetComponent<Image>();
            _customTownBgImg.color = Color.white;
            _customTownBgImg.raycastTarget = false;
            customBgObj.SetActive(false);

            // 2b. Flash-Free Muted Looping Animated Town Hall Video Layer (StreamingAssets/TownBg_<Faction>.mp4)
            _videoHolderObj = new GameObject("TownVideoHolder", typeof(RectTransform), typeof(RectMask2D), typeof(VideoPlayer));
            _videoHolderObj.transform.SetParent(_mainPanelObj.transform, false);
            StretchFull(_videoHolderObj.GetComponent<RectTransform>());

            _townVideoPlayer = _videoHolderObj.GetComponent<VideoPlayer>();
            if (_townVideoPlayer == null)
            {
                _townVideoPlayer = _videoHolderObj.AddComponent<VideoPlayer>();
            }
            ConfigureTownVideoPlayer(_townVideoPlayer);

            GameObject rawVideoObj = new GameObject("TownVideoRawImage", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            rawVideoObj.transform.SetParent(_videoHolderObj.transform, false);
            StretchFull(rawVideoObj.GetComponent<RectTransform>());

            _townVideoRawImage = rawVideoObj.GetComponent<RawImage>();
            _townVideoRawImage.raycastTarget = true; // Click anywhere on open town video background to stop/pause in place
            _townVideoRawImage.color = new Color(1f, 1f, 1f, 0f); // Hidden (alpha 0) until prepared & decoded

            Button videoClickBtn = rawVideoObj.AddComponent<Button>();
            videoClickBtn.transition = Selectable.Transition.None;
            videoClickBtn.onClick.AddListener(OnTownVideoBackdropClicked);

            _townVideoAspectFitter = rawVideoObj.GetComponent<AspectRatioFitter>();
            _townVideoAspectFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            _townVideoAspectFitter.aspectRatio = 16f / 9f;

            // 3. Soft Atmospheric Vignette Layer
            GameObject vigObj = new GameObject("TownVignette", typeof(RectTransform), typeof(Image));
            vigObj.transform.SetParent(_mainPanelObj.transform, false);
            StretchFull(vigObj.GetComponent<RectTransform>());
            Image vigImg = vigObj.GetComponent<Image>();
            vigImg.sprite = MedievalUITheme.VignetteOverlaySprite;
            vigImg.color = new Color(1f, 1f, 1f, 0.72f);
            vigImg.raycastTarget = false;

            // 4. Clean Center Town Crest Plaque (visible on clean Town entry when no modal is open)
            BuildCenterTownEmblem();

            // 5. Top Town Header Bar (Y: 1024..1080, height 56px)
            BuildTopHeader();

            // 6. Streamlined Bottom 7-Slot Army Bar (X: 38..1459, Y: 12..148, height 136px)
            BuildBottomArmyBars();

            // 7. Streamlined Bottom-Right Town Action Panel (X: 1482..1882, Y: 12..148, size 400x136)
            BuildBottomRightActionPanel();

            // 8. Mutually Exclusive Sub-Panels attached to TownScreenCanvas
            // Place Recruitment inside _mainPanelObj directly beneath ActionWheelPanel so its backdrop covers the Town video
            // and blocks clicks to the video while keeping the Top Header Bar (56px) and Bottom-Right Action Panel visible & clickable.
            _buildingTreeUI = TownBuildingTreeUI.GetOrCreateInstance(_canvasObj.transform);
            _recruitmentUI = TownRecruitmentUI.GetOrCreateInstance(_mainPanelObj.transform);
            if (_recruitmentUI != null && _actionWheelPanelObj != null)
            {
                _recruitmentUI.transform.SetParent(_mainPanelObj.transform, false);
                _recruitmentUI.transform.SetSiblingIndex(_actionWheelPanelObj.transform.GetSiblingIndex());
            }

            BuildTooltip();
        }

        private void BuildCenterTownEmblem()
        {
            _centerEmblemObj = new GameObject("CenterTownCrest", typeof(RectTransform));
            _centerEmblemObj.transform.SetParent(_mainPanelObj.transform, false);
            RectTransform rt = _centerEmblemObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.54f);
            rt.anchorMax = new Vector2(0.5f, 0.54f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(560f, 220f);
            rt.anchoredPosition = Vector2.zero;

            GameObject icObj = new GameObject("CrestIcon", typeof(RectTransform), typeof(Image));
            icObj.transform.SetParent(_centerEmblemObj.transform, false);
            RectTransform icRt = icObj.GetComponent<RectTransform>();
            icRt.anchorMin = new Vector2(0.5f, 1f);
            icRt.anchorMax = new Vector2(0.5f, 1f);
            icRt.pivot = new Vector2(0.5f, 1f);
            icRt.anchoredPosition = new Vector2(0f, -8f);
            icRt.sizeDelta = new Vector2(96f, 96f);
            _centerEmblemIcon = icObj.GetComponent<Image>();
            _centerEmblemIcon.preserveAspect = true;
            _centerEmblemIcon.color = new Color(1f, 1f, 1f, 0.85f);
            _centerEmblemIcon.raycastTarget = false;

            GameObject divObj = new GameObject("Divider", typeof(RectTransform), typeof(Image));
            divObj.transform.SetParent(_centerEmblemObj.transform, false);
            RectTransform dRt = divObj.GetComponent<RectTransform>();
            dRt.anchorMin = new Vector2(0.5f, 0.5f);
            dRt.anchorMax = new Vector2(0.5f, 0.5f);
            dRt.anchoredPosition = new Vector2(0f, -12f);
            dRt.sizeDelta = new Vector2(360f, 10f);
            Image dImg = divObj.GetComponent<Image>();
            dImg.sprite = MedievalUITheme.OrnateDividerSprite;
            dImg.raycastTarget = false;

            GameObject txtObj = new GameObject("CrestLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(_centerEmblemObj.transform, false);
            RectTransform tRt = txtObj.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0f, 0f);
            tRt.anchorMax = new Vector2(1f, 0f);
            tRt.pivot = new Vector2(0.5f, 0f);
            tRt.anchoredPosition = new Vector2(0f, 14f);
            tRt.sizeDelta = new Vector2(0f, 78f);
            _centerEmblemText = txtObj.GetComponent<TextMeshProUGUI>();
            _centerEmblemText.alignment = TextAlignmentOptions.Center;
            _centerEmblemText.fontSize = 26f;
            _centerEmblemText.color = MedievalUITheme.GoldHighlight;
            _centerEmblemText.raycastTarget = false;
        }

        public void UpdateCenterEmblemVisibility()
        {
            bool recruitmentOpen = _recruitmentUI != null && _recruitmentUI.IsOpen;
            bool anyModalOpen = (_buildingTreeUI != null && _buildingTreeUI.IsVisible) || recruitmentOpen;

            // Pause Town video while Recruitment is open; resume only when returning to Town/BuildingTree if user hasn't clicked-to-stop
            if (recruitmentOpen)
            {
                PauseTownVideo(hideLayer: false);
            }
            else if (IsOpen && !_videoPausedByUser && _townVideoPlayer != null &&
                     _townVideoPlayer.isPrepared && !_townVideoPlayer.isPlaying &&
                     !string.IsNullOrEmpty(_loadedVideoPath) && _videoHolderObj != null && _videoHolderObj.activeSelf)
            {
                _townVideoPlayer.Play();
            }

            // Temporarily hide Bottom Garrison/Hero Army Bar while Building Tree or Recruitment is open
            // so the left-half parchment scroll extends cleanly to the bottom edge with zero collision.
            if (_bottomArmyPanelObj != null)
            {
                _bottomArmyPanelObj.SetActive(!anyModalOpen);
            }

            if (_centerEmblemObj != null)
            {
                bool hasCustomArt = _customTownBgImg != null && _customTownBgImg.gameObject.activeSelf;
                bool hasActiveVideo = _townVideoRevealed && _videoHolderObj != null && _videoHolderObj.activeSelf;
                _centerEmblemObj.SetActive(!anyModalOpen && !hasCustomArt && !hasActiveVideo);
            }
        }

        private void OnTownVideoBackdropClicked()
        {
            if (_recruitmentUI != null && _recruitmentUI.IsOpen) return;
            if (_townVideoPlayer != null && _townVideoPlayer.isPlaying)
            {
                _videoPausedByUser = true;
                _townVideoPlayer.Pause();
            }
        }

        /// <summary>
        /// Strictly resolves the Town background video for the exact faction ONLY (no cross-faction fallback).
        /// </summary>
        private static string ResolveTownVideoPath(Faction faction)
        {
            string streamingDir = Application.streamingAssetsPath;
            if (string.IsNullOrEmpty(streamingDir)) return null;

            string factionCandidate = Path.Combine(streamingDir, $"TownBg_{faction}.mp4");
            if (File.Exists(factionCandidate)) return factionCandidate;

            return null;
        }

        private void ConfigureTownVideoPlayer(VideoPlayer vp)
        {
            if (vp == null) return;
            vp.playOnAwake = false;
            vp.source = VideoSource.Url;
            vp.renderMode = VideoRenderMode.RenderTexture;
            vp.isLooping = true;
            vp.audioOutputMode = VideoAudioOutputMode.None;
            vp.skipOnDrop = true;
            vp.waitForFirstFrame = true;

            vp.prepareCompleted -= OnTownVideoPrepared;
            vp.frameReady -= OnTownVideoFirstFrameReady;
            vp.errorReceived -= OnTownVideoError;

            vp.prepareCompleted += OnTownVideoPrepared;
            vp.frameReady += OnTownVideoFirstFrameReady;
            vp.errorReceived += OnTownVideoError;
        }

        private void PlayOrPrepareTownVideo(Faction faction, bool forceRestart = false)
        {
            string videoPath = ResolveTownVideoPath(faction);
            if (string.IsNullOrEmpty(videoPath))
            {
                // Guard 1: Fully stop & hide previous faction's video so Haven's last frame never freezes behind Necropolis
                StopAndHideTownVideo();
                return;
            }

            if (_videoHolderObj == null) return;
            if (!_videoHolderObj.activeSelf)
            {
                _videoHolderObj.SetActive(true);
            }
            if (!_videoHolderObj.activeInHierarchy)
            {
                return;
            }

            if (_townVideoRenderTexture == null)
            {
                _townVideoRenderTexture = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32);
                _townVideoRenderTexture.name = "TownBg_RT";
                _townVideoRenderTexture.wrapMode = TextureWrapMode.Clamp;
                _townVideoRenderTexture.filterMode = FilterMode.Bilinear;
                _townVideoRenderTexture.Create();

                RenderTexture prevActive = RenderTexture.active;
                RenderTexture.active = _townVideoRenderTexture;
                GL.Clear(true, true, Color.clear);
                RenderTexture.active = prevActive;
            }

            // Use explicit Unity == null checks (never C# ?? on UnityEngine.Object) so VideoPlayer is guaranteed attached
            if (_townVideoPlayer == null)
            {
                _townVideoPlayer = _videoHolderObj.GetComponent<VideoPlayer>();
                if (_townVideoPlayer == null)
                {
                    _townVideoPlayer = _videoHolderObj.AddComponent<VideoPlayer>();
                }
            }
            if (_townVideoPlayer == null) return;

            ConfigureTownVideoPlayer(_townVideoPlayer);
            _townVideoPlayer.targetTexture = _townVideoRenderTexture;

            // Mid-session RefreshScreen (e.g., after building construction): keep current playing or user-paused state intact
            if (!forceRestart && _loadedVideoPath == videoPath)
            {
                if (_townVideoPlayer.isPrepared)
                {
                    if (_townVideoRawImage != null)
                    {
                        _townVideoRawImage.texture = _townVideoRenderTexture;
                        if (_townVideoRevealed) _townVideoRawImage.color = Color.white;
                    }
                    bool recruitmentOpen = _recruitmentUI != null && _recruitmentUI.IsOpen;
                    if (!recruitmentOpen && !_videoPausedByUser && !_townVideoPlayer.isPlaying)
                    {
                        _townVideoPlayer.Play();
                    }
                    UpdateCenterEmblemVisibility();
                }
                return;
            }

            // Clean restart on OpenTownScreen / SwitchTown so reopening always plays reliably from frame 0
            _loadedVideoPath = videoPath;
            _townVideoRevealed = false;
            _videoPausedByUser = false;
            if (_townVideoRawImage != null)
            {
                _townVideoRawImage.color = new Color(1f, 1f, 1f, 0f);
            }

            _townVideoPlayer.Stop();
            _townVideoPlayer.frame = 0;
            _townVideoPlayer.time = 0.0;
            _townVideoPlayer.sendFrameReadyEvents = true;
            _townVideoPlayer.url = videoPath;
            _townVideoPlayer.Prepare();
        }

        private void OnTownVideoPrepared(VideoPlayer source)
        {
            if (_townVideoRawImage == null || _townVideoRenderTexture == null) return;
            if (_townVideoAspectFitter != null && source.height > 0)
            {
                _townVideoAspectFitter.aspectRatio = (float)source.width / source.height;
            }
            _townVideoRawImage.texture = _townVideoRenderTexture;
            bool recruitmentOpen = _recruitmentUI != null && _recruitmentUI.IsOpen;
            if (IsOpen && !_videoPausedByUser && !recruitmentOpen)
            {
                source.Play();
            }
        }

        private void StopAndHideTownVideo()
        {
            _loadedVideoPath = "";
            _townVideoRevealed = false;
            _videoPausedByUser = false;

            if (_townVideoPlayer != null)
            {
                _townVideoPlayer.Stop();
                _townVideoPlayer.url = string.Empty;
            }

            if (_townVideoRawImage != null)
            {
                _townVideoRawImage.color = new Color(1f, 1f, 1f, 0f);
                _townVideoRawImage.texture = null;
            }

            if (_townVideoRenderTexture != null)
            {
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = _townVideoRenderTexture;
                GL.Clear(true, true, Color.clear);
                RenderTexture.active = prev;
            }

            if (_videoHolderObj != null)
            {
                _videoHolderObj.SetActive(false);
            }

            UpdateCenterEmblemVisibility();
        }

        private void OnTownVideoFirstFrameReady(VideoPlayer source, long frameIdx)
        {
            RevealTownVideo();
            if (source != null)
            {
                source.sendFrameReadyEvents = false;
            }
        }

        private void RevealTownVideo()
        {
            _townVideoRevealed = true;
            if (_townVideoRawImage != null)
            {
                _townVideoRawImage.color = Color.white;
            }
            UpdateCenterEmblemVisibility();
        }

        private void OnTownVideoError(VideoPlayer source, string message)
        {
            Debug.LogWarning($"[TownScreenUI] Town video backdrop fallback active ({message})");
            _townVideoRevealed = false;
            if (_townVideoRawImage != null)
            {
                _townVideoRawImage.color = new Color(1f, 1f, 1f, 0f);
            }
            UpdateCenterEmblemVisibility();
        }

        private void PauseTownVideo(bool hideLayer)
        {
            if (_townVideoPlayer != null && _townVideoPlayer.isPlaying)
            {
                _townVideoPlayer.Pause();
            }
            if (hideLayer)
            {
                _townVideoRevealed = false;
                if (_townVideoRawImage != null) _townVideoRawImage.color = new Color(1f, 1f, 1f, 0f);
                if (_videoHolderObj != null) _videoHolderObj.SetActive(false);
            }
        }

        private void CleanupTownVideo()
        {
            if (_townVideoPlayer != null)
            {
                _townVideoPlayer.prepareCompleted -= OnTownVideoPrepared;
                _townVideoPlayer.frameReady -= OnTownVideoFirstFrameReady;
                _townVideoPlayer.errorReceived -= OnTownVideoError;
                if (_townVideoPlayer.isPlaying) _townVideoPlayer.Stop();
                _townVideoPlayer.targetTexture = null;
            }

            if (_townVideoRawImage != null)
            {
                _townVideoRawImage.texture = null;
            }

            if (_townVideoRenderTexture != null)
            {
                if (RenderTexture.active == _townVideoRenderTexture)
                {
                    RenderTexture.active = null;
                }
                _townVideoRenderTexture.Release();
                Destroy(_townVideoRenderTexture);
                _townVideoRenderTexture = null;
            }
        }

        private GameObject _tooltipObj;
        private TextMeshProUGUI _tooltipText;

        private void BuildTooltip()
        {
            _tooltipObj = new GameObject("TownTooltipPanel", typeof(RectTransform), typeof(Image));
            _tooltipObj.transform.SetParent(_canvasObj.transform, false);
            RectTransform tRect = _tooltipObj.GetComponent<RectTransform>();
            tRect.anchorMin = Vector2.zero;
            tRect.anchorMax = Vector2.zero;
            tRect.pivot = new Vector2(0f, 1f);
            tRect.sizeDelta = new Vector2(270f, 140f);

            Image bg = _tooltipObj.GetComponent<Image>();
            MedievalUITheme.ApplyIronPanel(bg);
            bg.raycastTarget = false;

            GameObject txtObj = new GameObject("TooltipText", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(_tooltipObj.transform, false);
            RectTransform txtRect = txtObj.GetComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = new Vector2(12f, 10f);
            txtRect.offsetMax = new Vector2(-12f, -10f);

            _tooltipText = txtObj.GetComponent<TextMeshProUGUI>();
            _tooltipText.fontSize = 12.5f;
            _tooltipText.color = MedievalUITheme.IvoryLight;
            _tooltipText.alignment = TextAlignmentOptions.TopLeft;
            _tooltipText.richText = true;
            _tooltipText.raycastTarget = false;

            _tooltipObj.SetActive(false);
        }

        public void ShowTooltip(Vector2 position, string content)
        {
            if (_tooltipObj == null) return;
            _tooltipText.text = MedievalUITheme.SanitizeAscii(content);
            _tooltipObj.SetActive(true);
            _tooltipObj.transform.SetAsLastSibling();

            RectTransform rt = _tooltipObj.GetComponent<RectTransform>();
            Vector2 offset = new Vector2(18f, 155f);
            if (position.y > Screen.height * 0.45f) offset.y = -18f;
            rt.position = position + offset;
        }

        public void HideTooltip()
        {
            if (_tooltipObj != null) _tooltipObj.SetActive(false);
        }

        private void BuildTopHeader()
        {
            GameObject headerObj = new GameObject("HeaderBar", typeof(RectTransform), typeof(Image));
            headerObj.transform.SetParent(_mainPanelObj.transform, false);
            RectTransform hRect = headerObj.GetComponent<RectTransform>();
            hRect.anchorMin = new Vector2(0f, 1f);
            hRect.anchorMax = new Vector2(1f, 1f);
            hRect.pivot = new Vector2(0.5f, 1f);
            hRect.sizeDelta = new Vector2(0f, 56f);
            hRect.anchoredPosition = Vector2.zero;

            MedievalUITheme.ApplyIronPanel(headerObj.GetComponent<Image>());

            GameObject iconObj = new GameObject("FactionCrest", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(headerObj.transform, false);
            RectTransform iRect = iconObj.GetComponent<RectTransform>();
            iRect.anchorMin = new Vector2(0f, 0.5f);
            iRect.anchorMax = new Vector2(0f, 0.5f);
            iRect.pivot = new Vector2(0f, 0.5f);
            iRect.anchoredPosition = new Vector2(22f, 0f);
            iRect.sizeDelta = new Vector2(34f, 34f);
            _townFactionIcon = iconObj.GetComponent<Image>();
            _townFactionIcon.sprite = MedievalUITheme.GetFactionIcon(Faction.Haven);
            _townFactionIcon.preserveAspect = true;
            _townFactionIcon.raycastTarget = false;

            GameObject titleObj = new GameObject("TownTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(headerObj.transform, false);
            RectTransform tRect = titleObj.GetComponent<RectTransform>();
            tRect.anchorMin = new Vector2(0f, 0f);
            tRect.anchorMax = new Vector2(0.46f, 1f);
            tRect.offsetMin = new Vector2(66f, 0f);
            tRect.offsetMax = Vector2.zero;

            _townTitleText = titleObj.GetComponent<TextMeshProUGUI>();
            _townTitleText.fontSize = 20.5f;
            _townTitleText.fontStyle = FontStyles.Bold;
            _townTitleText.alignment = TextAlignmentOptions.MidlineLeft;
            _townTitleText.color = MedievalUITheme.GoldHighlight;
            _townTitleText.text = "Haven Citadel";
            _townTitleText.raycastTarget = false;

            GameObject resRow = new GameObject("ResourcesRibbon", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            resRow.transform.SetParent(headerObj.transform, false);
            RectTransform rRect = resRow.GetComponent<RectTransform>();
            rRect.anchorMin = new Vector2(0.46f, 0f);
            rRect.anchorMax = new Vector2(1f, 1f);
            rRect.offsetMin = Vector2.zero;
            rRect.offsetMax = new Vector2(-24f, 0f);

            HorizontalLayoutGroup hlg = resRow.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 14f;
            hlg.childAlignment = TextAnchor.MiddleRight;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            GameObject ownerPill = new GameObject("OwnerPill", typeof(RectTransform), typeof(Image));
            ownerPill.transform.SetParent(resRow.transform, false);
            ownerPill.GetComponent<RectTransform>().sizeDelta = new Vector2(82f, 32f);
            MedievalUITheme.ApplyInnerWell(ownerPill.GetComponent<Image>());

            GameObject ownerTxtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            ownerTxtObj.transform.SetParent(ownerPill.transform, false);
            StretchFull(ownerTxtObj.GetComponent<RectTransform>());
            _ownerBadgeText = ownerTxtObj.GetComponent<TextMeshProUGUI>();
            _ownerBadgeText.fontSize = 13f;
            _ownerBadgeText.alignment = TextAlignmentOptions.Center;
            _ownerBadgeText.text = "<b>PLAYER 1</b>";
            _ownerBadgeText.raycastTarget = false;

            _goldValText = CreateHeaderResourceChip(resRow.transform, "GoldChip", MedievalUITheme.IconGold, 136f);
            _woodValText = CreateHeaderResourceChip(resRow.transform, "WoodChip", MedievalUITheme.IconWood, 112f);
            _oreValText  = CreateHeaderResourceChip(resRow.transform, "OreChip",  MedievalUITheme.IconOre,  112f);
            _gemsValText = CreateHeaderResourceChip(resRow.transform, "GemsChip", MedievalUITheme.IconGems, 112f);
        }

        private TextMeshProUGUI CreateHeaderResourceChip(Transform parent, string name, Sprite icon, float width)
        {
            GameObject chip = new GameObject(name, typeof(RectTransform), typeof(Image));
            chip.transform.SetParent(parent, false);
            chip.GetComponent<RectTransform>().sizeDelta = new Vector2(width, 32f);
            MedievalUITheme.ApplyInnerWell(chip.GetComponent<Image>());

            GameObject icObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icObj.transform.SetParent(chip.transform, false);
            RectTransform icRect = icObj.GetComponent<RectTransform>();
            icRect.anchorMin = new Vector2(0f, 0.5f);
            icRect.anchorMax = new Vector2(0f, 0.5f);
            icRect.pivot = new Vector2(0f, 0.5f);
            icRect.anchoredPosition = new Vector2(8f, 0f);
            icRect.sizeDelta = new Vector2(20f, 20f);
            Image icImg = icObj.GetComponent<Image>();
            icImg.sprite = icon;
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;

            GameObject txtObj = new GameObject("Val", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(chip.transform, false);
            RectTransform tRect = txtObj.GetComponent<RectTransform>();
            tRect.anchorMin = Vector2.zero;
            tRect.anchorMax = Vector2.one;
            tRect.offsetMin = new Vector2(32f, 0f);
            tRect.offsetMax = new Vector2(-8f, 0f);

            var txt = txtObj.GetComponent<TextMeshProUGUI>();
            txt.fontSize = 13.5f;
            txt.alignment = TextAlignmentOptions.MidlineLeft;
            txt.color = MedievalUITheme.IvoryLight;
            txt.raycastTarget = false;
            return txt;
        }

        private void BuildBottomArmyBars()
        {
            // Streamlined proportional 7-slot Garrison & Visiting Hero bar: X [38..1459], Y [12..148] (height 136px)
            GameObject bottomPanel = new GameObject("BottomArmyPanel", typeof(RectTransform), typeof(Image));
            _bottomArmyPanelObj = bottomPanel;
            bottomPanel.transform.SetParent(_mainPanelObj.transform, false);
            RectTransform bpRect = bottomPanel.GetComponent<RectTransform>();
            bpRect.anchorMin = new Vector2(0.02f, 0f);
            bpRect.anchorMax = new Vector2(0.76f, 0f);
            bpRect.pivot = new Vector2(0.5f, 0f);
            bpRect.sizeDelta = new Vector2(0f, 136f);
            bpRect.anchoredPosition = new Vector2(0f, 12f);

            MedievalUITheme.ApplyIronPanel(bottomPanel.GetComponent<Image>());

            // 1. Garrison Row (Top Half)
            GameObject gBadge = new GameObject("GarrisonTitleBox", typeof(RectTransform), typeof(Image));
            gBadge.transform.SetParent(bottomPanel.transform, false);
            RectTransform gbRect = gBadge.GetComponent<RectTransform>();
            gbRect.anchorMin = new Vector2(0f, 0.53f);
            gbRect.anchorMax = new Vector2(0f, 0.93f);
            gbRect.offsetMin = new Vector2(12f, 0f);
            gbRect.offsetMax = new Vector2(132f, 0f);
            MedievalUITheme.ApplyInnerWell(gBadge.GetComponent<Image>());

            GameObject gLabelObj = new GameObject("GarrisonLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
            gLabelObj.transform.SetParent(gBadge.transform, false);
            StretchFull(gLabelObj.GetComponent<RectTransform>());
            var glTxt = gLabelObj.GetComponent<TextMeshProUGUI>();
            glTxt.text = $"<color={MedievalUITheme.HexGold}><b>GARRISON</b></color>";
            glTxt.fontSize = 12f;
            glTxt.alignment = TextAlignmentOptions.Center;
            glTxt.raycastTarget = false;

            GameObject gContainer = new GameObject("GarrisonSlots", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            gContainer.transform.SetParent(bottomPanel.transform, false);
            RectTransform gcRect = gContainer.GetComponent<RectTransform>();
            gcRect.anchorMin = new Vector2(0f, 0.53f);
            gcRect.anchorMax = new Vector2(1f, 0.93f);
            gcRect.offsetMin = new Vector2(142f, 0f);
            gcRect.offsetMax = new Vector2(-12f, 0f);

            var glLayout = gContainer.GetComponent<HorizontalLayoutGroup>();
            glLayout.spacing = 6f;
            glLayout.childControlHeight = true;
            glLayout.childControlWidth = true;
            glLayout.childForceExpandWidth = true;
            glLayout.childForceExpandHeight = true;
            _garrisonSlotsContainer = gContainer.transform;

            // 2. Visiting Hero Row (Bottom Half)
            _heroArmyRowObj = new GameObject("HeroArmyRow", typeof(RectTransform));
            _heroArmyRowObj.transform.SetParent(bottomPanel.transform, false);
            RectTransform hrRect = _heroArmyRowObj.GetComponent<RectTransform>();
            hrRect.anchorMin = new Vector2(0f, 0.07f);
            hrRect.anchorMax = new Vector2(1f, 0.47f);
            hrRect.offsetMin = Vector2.zero;
            hrRect.offsetMax = Vector2.zero;

            GameObject hBadge = new GameObject("HeroTitleBox", typeof(RectTransform), typeof(Image));
            hBadge.transform.SetParent(_heroArmyRowObj.transform, false);
            RectTransform hbRect = hBadge.GetComponent<RectTransform>();
            hbRect.anchorMin = new Vector2(0f, 0f);
            hbRect.anchorMax = new Vector2(0f, 1f);
            hbRect.offsetMin = new Vector2(12f, 0f);
            hbRect.offsetMax = new Vector2(132f, 0f);
            MedievalUITheme.ApplyInnerWell(hBadge.GetComponent<Image>());

            GameObject portraitObj = new GameObject("HeroPortrait", typeof(RectTransform), typeof(Image));
            portraitObj.transform.SetParent(hBadge.transform, false);
            RectTransform prRect = portraitObj.GetComponent<RectTransform>();
            prRect.anchorMin = new Vector2(0f, 0.5f);
            prRect.anchorMax = new Vector2(0f, 0.5f);
            prRect.pivot = new Vector2(0f, 0.5f);
            prRect.anchoredPosition = new Vector2(5f, 0f);
            prRect.sizeDelta = new Vector2(32f, 32f);
            _heroPortraitImg = portraitObj.GetComponent<Image>();
            _heroPortraitImg.preserveAspect = true;
            _heroPortraitImg.gameObject.SetActive(false);

            GameObject hLabelObj = new GameObject("HeroLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
            hLabelObj.transform.SetParent(hBadge.transform, false);
            RectTransform hlRect = hLabelObj.GetComponent<RectTransform>();
            hlRect.anchorMin = Vector2.zero;
            hlRect.anchorMax = Vector2.one;
            hlRect.offsetMin = new Vector2(6f, 2f);
            hlRect.offsetMax = new Vector2(-6f, -2f);
            _heroNameLabel = hLabelObj.GetComponent<TextMeshProUGUI>();
            _heroNameLabel.text = $"<color={MedievalUITheme.HexAzure}><b>HERO</b></color>";
            _heroNameLabel.fontSize = 11f;
            _heroNameLabel.alignment = TextAlignmentOptions.Center;
            _heroNameLabel.raycastTarget = false;

            GameObject hContainer = new GameObject("HeroSlots", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            hContainer.transform.SetParent(_heroArmyRowObj.transform, false);
            RectTransform hcRect = hContainer.GetComponent<RectTransform>();
            hcRect.anchorMin = Vector2.zero;
            hcRect.anchorMax = Vector2.one;
            hcRect.offsetMin = new Vector2(142f, 0f);
            hcRect.offsetMax = new Vector2(-12f, 0f);

            var hlLayout = hContainer.GetComponent<HorizontalLayoutGroup>();
            hlLayout.spacing = 6f;
            hlLayout.childControlHeight = true;
            hlLayout.childControlWidth = true;
            hlLayout.childForceExpandWidth = true;
            hlLayout.childForceExpandHeight = true;
            _heroSlotsContainer = hContainer.transform;

            _noHeroNoticeObj = new GameObject("NoVisitingHeroRow", typeof(RectTransform), typeof(Image));
            _noHeroNoticeObj.transform.SetParent(bottomPanel.transform, false);
            RectTransform nhRect = _noHeroNoticeObj.GetComponent<RectTransform>();
            nhRect.anchorMin = new Vector2(0f, 0.08f);
            nhRect.anchorMax = new Vector2(1f, 0.45f);
            nhRect.offsetMin = new Vector2(12f, 0f);
            nhRect.offsetMax = new Vector2(-12f, 0f);
            MedievalUITheme.ApplyInnerWell(_noHeroNoticeObj.GetComponent<Image>());

            GameObject nhTxtObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            nhTxtObj.transform.SetParent(_noHeroNoticeObj.transform, false);
            StretchFull(nhTxtObj.GetComponent<RectTransform>());
            var nhTxt = nhTxtObj.GetComponent<TextMeshProUGUI>();
            nhTxt.text = $"<color={MedievalUITheme.HexMuted}><i>No Visiting Hero at Town Gates - Recruited units enter the Town Garrison</i></color>";
            nhTxt.fontSize = 12f;
            nhTxt.alignment = TextAlignmentOptions.Center;
            nhTxt.raycastTarget = false;
        }

        private void BuildBottomRightActionPanel()
        {
            // Streamlined Bottom-Right Action Panel: X [1482..1882], Y [12..148] (400x136, 23px clear right of Army Bar)
            GameObject wheelPanel = new GameObject("ActionWheelPanel", typeof(RectTransform), typeof(Image));
            _actionWheelPanelObj = wheelPanel;
            wheelPanel.transform.SetParent(_mainPanelObj.transform, false);
            RectTransform wRect = wheelPanel.GetComponent<RectTransform>();
            wRect.anchorMin = new Vector2(1f, 0f);
            wRect.anchorMax = new Vector2(1f, 0f);
            wRect.pivot = new Vector2(1f, 0f);
            wRect.sizeDelta = new Vector2(400f, 136f);
            wRect.anchoredPosition = new Vector2(-38f, 12f);

            MedievalUITheme.ApplyIronPanel(wheelPanel.GetComponent<Image>());

            // Top Row: Build | Recruit
            CreateActionButton(
                wheelPanel.transform,
                "Build",
                MedievalUITheme.IconBuild,
                iconOnLeft: true,
                pos: new Vector2(-94f, 28f),
                size: new Vector2(180f, 44f),
                onClick: ShowBuildingTreeToggle
            );

            CreateActionButton(
                wheelPanel.transform,
                "Recruit",
                MedievalUITheme.IconRecruit,
                iconOnLeft: true,
                pos: new Vector2(94f, 28f),
                size: new Vector2(180f, 44f),
                onClick: ShowRecruitmentToggle
            );

            // Bottom Row: < Prev | Next > | Exit Town
            CreateActionButton(
                wheelPanel.transform,
                "Prev",
                MedievalUITheme.IconChevronLeft,
                iconOnLeft: true,
                pos: new Vector2(-135f, -28f),
                size: new Vector2(98f, 44f),
                onClick: () => SwitchTown(-1)
            );

            CreateActionButton(
                wheelPanel.transform,
                "Next",
                MedievalUITheme.IconChevronRight,
                iconOnLeft: false,
                pos: new Vector2(-31f, -28f),
                size: new Vector2(98f, 44f),
                onClick: () => SwitchTown(1)
            );

            CreateActionButton(
                wheelPanel.transform,
                "Exit Town",
                MedievalUITheme.IconExitTown,
                iconOnLeft: true,
                pos: new Vector2(104f, -28f),
                size: new Vector2(160f, 44f),
                onClick: CloseTownScreen,
                destructive: true
            );
        }

        private GameObject CreateActionButton(
            Transform parent,
            string label,
            Sprite iconSprite,
            bool iconOnLeft,
            Vector2 pos,
            Vector2 size,
            System.Action onClick,
            bool destructive = false)
        {
            GameObject btnObj = new GameObject($"Btn_{label.Replace(" ", "")}", typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);

            RectTransform bRect = btnObj.GetComponent<RectTransform>();
            bRect.anchorMin = new Vector2(0.5f, 0.5f);
            bRect.anchorMax = new Vector2(0.5f, 0.5f);
            bRect.pivot = new Vector2(0.5f, 0.5f);
            bRect.sizeDelta = size;
            bRect.anchoredPosition = pos;

            GameObject txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(btnObj.transform, false);
            RectTransform tRect = txtObj.GetComponent<RectTransform>();
            tRect.anchorMin = Vector2.zero;
            tRect.anchorMax = Vector2.one;
            tRect.offsetMin = new Vector2(iconOnLeft ? 32f : 8f, 0f);
            tRect.offsetMax = new Vector2(iconOnLeft ? -8f : -32f, 0f);

            TextMeshProUGUI txt = txtObj.GetComponent<TextMeshProUGUI>();
            txt.text = $"<b>{label}</b>";
            txt.fontSize = 14f;
            txt.alignment = TextAlignmentOptions.Center;
            txt.raycastTarget = false;

            if (iconSprite != null)
            {
                GameObject icObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                icObj.transform.SetParent(btnObj.transform, false);
                RectTransform icRect = icObj.GetComponent<RectTransform>();
                float ax = iconOnLeft ? 0f : 1f;
                icRect.anchorMin = new Vector2(ax, 0.5f);
                icRect.anchorMax = new Vector2(ax, 0.5f);
                icRect.pivot = new Vector2(ax, 0.5f);
                icRect.anchoredPosition = new Vector2(iconOnLeft ? 10f : -10f, 0f);
                icRect.sizeDelta = new Vector2(20f, 20f);
                Image icImg = icObj.GetComponent<Image>();
                icImg.sprite = iconSprite;
                icImg.preserveAspect = true;
                icImg.raycastTarget = false;
            }

            Button btn = btnObj.GetComponent<Button>();
            MedievalUITheme.ApplyIronButton(btn, txt, destructiveAccent: destructive);

            btn.onClick.AddListener(() =>
            {
                if (HommClone.Audio.AudioManager.Instance != null)
                {
                    HommClone.Audio.AudioManager.Instance.PlayButtonClickSound();
                }
                onClick?.Invoke();
            });

            return btnObj;
        }

        public void ShowBuildingTree()
        {
            if (_activeTown == null) return;
            if (_recruitmentUI != null)
            {
                if (_recruitmentUI.IsOpen) _recruitmentUI.Hide();
                _recruitmentUI.DeactivatePreviewRig();
            }
            if (_buildingTreeUI != null) _buildingTreeUI.Show(_activeTown);
            UpdateCenterEmblemVisibility();
        }

        public void ShowRecruitment()
        {
            if (_activeTown == null) return;
            if (_buildingTreeUI != null && _buildingTreeUI.IsVisible) _buildingTreeUI.Hide();
            if (_recruitmentUI != null) _recruitmentUI.Show(_activeTown, _visitingHero);
            UpdateCenterEmblemVisibility();
        }

        private void ShowBuildingTreeToggle()
        {
            if (_activeTown == null || _buildingTreeUI == null) return;
            if (_buildingTreeUI.IsVisible)
            {
                _buildingTreeUI.Hide();
                UpdateCenterEmblemVisibility();
            }
            else
            {
                ShowBuildingTree();
            }
        }

        private void ShowRecruitmentToggle()
        {
            if (_activeTown == null || _recruitmentUI == null) return;
            if (_recruitmentUI.IsOpen)
            {
                _recruitmentUI.Hide();
                UpdateCenterEmblemVisibility();
            }
            else
            {
                ShowRecruitment();
            }
        }

        public void OpenTownScreen(TownData town, HeroData visitingHero = null)
        {
            // Immediately silence any hero walking/footstep loop before opening Town UI
            if (HommClone.Audio.AudioManager.Instance != null)
            {
                HommClone.Audio.AudioManager.Instance.StopMoveSound();
            }
            WorldHero[] activeHeroes = FindObjectsByType<WorldHero>(FindObjectsSortMode.None);
            if (activeHeroes != null)
            {
                for (int i = 0; i < activeHeroes.Length; i++)
                {
                    if (activeHeroes[i] != null) activeHeroes[i].StopWalkingAudio();
                }
            }

            _activeTown = town;
            _visitingHero = visitingHero;
            _selectedTransferSlotIndex = -1;

            var manager = GameDataManager.GetOrCreateInstance();
            _allPlayerTowns.Clear();
            if (manager != null && manager.worldTowns != null && town != null)
            {
                _allPlayerTowns.AddRange(manager.worldTowns.FindAll(t => t != null && t.ownerPlayerIndex == town.ownerPlayerIndex));
            }
            if (town != null && !_allPlayerTowns.Contains(town)) _allPlayerTowns.Add(town);
            _currentTownIndex = Mathf.Max(0, _allPlayerTowns.IndexOf(town));

            // Strictly hide all modals on Town entry -- player enters cleanly to Town view
            if (_buildingTreeUI != null) _buildingTreeUI.Hide();
            if (_recruitmentUI != null) _recruitmentUI.Hide();

            HideWorldHudCanvases();
            _canvasObj.SetActive(true);
            RefreshScreen();
            if (_activeTown != null) PlayOrPrepareTownVideo(_activeTown.faction, forceRestart: true);
            UpdateCenterEmblemVisibility();
            NotifyAndTeachMageGuildSpells(_activeTown, _visitingHero);
        }

        public static void NotifyAndTeachMageGuildSpells(TownData town, HeroData visitingHero)
        {
            if (town == null || visitingHero == null) return;
            int guildLevel = town.GetMageGuildLevel();
            if (guildLevel <= 0) return;

            var learned = town.TeachMageGuildSpellsToHero(visitingHero);
            if (learned == null || learned.Count == 0) return;

            var names = new List<string>(learned.Count);
            Sprite firstIcon = null;
            for (int i = 0; i < learned.Count; i++)
            {
                var sp = learned[i];
                if (sp == null) continue;
                names.Add(MedievalUITheme.SanitizeAscii(sp.SpellName));
                if (firstIcon == null)
                {
                    firstIcon = HommClone.Spells.SpellCatalog.ResolveSpellIcon(sp);
                }
            }

            if (names.Count == 0) return;

            string safeHero = MedievalUITheme.SanitizeAscii(string.IsNullOrEmpty(visitingHero.heroName) ? "Hero" : visitingHero.heroName);
            string spellSummary = string.Join(", ", names);
            Debug.Log($"[MageGuild] '{town.townName}' (Level {guildLevel}) taught {spellSummary} to '{safeHero}'.");

            HommClone.UI.WorldNotificationUI.ShowNotification(
                $"MAGE GUILD LEVEL {guildLevel}",
                $"<b>{safeHero}</b> learned: <b>{spellSummary}</b>",
                icon: firstIcon != null ? firstIcon : MedievalUITheme.IconStatSpellPower,
                accentColor: MedievalUITheme.GoldHighlight
            );
        }

        public void CloseTownScreen()
        {
            HideTooltip();
            if (_buildingTreeUI != null) _buildingTreeUI.Hide();
            if (_recruitmentUI != null)
            {
                _recruitmentUI.Hide();
                _recruitmentUI.DeactivatePreviewRig();
            }
            if (_townVideoPlayer != null) _townVideoPlayer.Stop();
            _videoPausedByUser = false;
            if (_canvasObj != null) _canvasObj.SetActive(false);
            RestoreWorldHudCanvases();
        }

        private void HideWorldHudCanvases()
        {
            ResourceBarUI.Instance?.SetVisible(false);
            WorldInGameMenuUI.Instance?.SetHudVisible(false);

            // Only disable active ScreenSpace World HUD canvases (radial wheel, hero portrait, etc.)
            // Strictly skip WorldSpace canvases, TownScreenUI, BuildingTree, Recruitment, toasts, and turn overlays.
            var allCanvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            for (int i = 0; i < allCanvases.Length; i++)
            {
                Canvas c = allCanvases[i];
                if (c == null || !c.enabled || !c.isRootCanvas) continue;
                if (c.renderMode == RenderMode.WorldSpace) continue;
                if (_canvasObj != null && c.gameObject == _canvasObj) continue;
                if (IsExcludedFromWorldHudHide(c)) continue;

                c.enabled = false;
                if (!_hiddenWorldCanvases.Contains(c))
                {
                    _hiddenWorldCanvases.Add(c);
                }
            }
        }

        private static bool IsExcludedFromWorldHudHide(Canvas c)
        {
            if (c.GetComponentInParent<TownScreenUI>() != null || c.GetComponentInChildren<TownScreenUI>(true) != null) return true;
            if (c.GetComponentInParent<TownBuildingTreeUI>() != null || c.GetComponentInChildren<TownBuildingTreeUI>(true) != null) return true;
            if (c.GetComponentInParent<TownRecruitmentUI>() != null || c.GetComponentInChildren<TownRecruitmentUI>(true) != null) return true;
            if (c.GetComponentInParent<WorldNotificationUI>() != null || c.GetComponentInChildren<WorldNotificationUI>(true) != null) return true;
            if (c.GetComponentInParent<TurnAnnouncementUI>() != null || c.GetComponentInChildren<TurnAnnouncementUI>(true) != null) return true;
            if (c.GetComponentInParent<TurnWaitingOverlayUI>() != null || c.GetComponentInChildren<TurnWaitingOverlayUI>(true) != null) return true;
            if (c.GetComponentInParent<ResourceBarUI>() != null || c.GetComponentInParent<WorldInGameMenuUI>() != null || c.GetComponentInParent<MultiplayerChatUI>() != null) return true;

            string n = c.name;
            if (string.IsNullOrEmpty(n)) return false;
            if (n.IndexOf("Town", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("Notification", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("Toast", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("TurnAnnouncement", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("TurnWaiting", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("ResourceBar", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("InGameMenu", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("Chat", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;

            return false;
        }

        private void RestoreWorldHudCanvases()
        {
            for (int i = 0; i < _hiddenWorldCanvases.Count; i++)
            {
                if (_hiddenWorldCanvases[i] != null)
                {
                    _hiddenWorldCanvases[i].enabled = true;
                }
            }
            _hiddenWorldCanvases.Clear();

            ResourceBarUI.Instance?.SetVisible(true);
            WorldInGameMenuUI.Instance?.SetHudVisible(true);
        }

        public void SwitchTown(int direction)
        {
            if (_allPlayerTowns == null || _allPlayerTowns.Count <= 1) return;

            _currentTownIndex = (_currentTownIndex + direction + _allPlayerTowns.Count) % _allPlayerTowns.Count;
            _activeTown = _allPlayerTowns[_currentTownIndex];
            _selectedTransferSlotIndex = -1;

            RefreshScreen();
            if (_activeTown != null) PlayOrPrepareTownVideo(_activeTown.faction, forceRestart: true);
            if (_buildingTreeUI != null && _buildingTreeUI.IsVisible)
            {
                _buildingTreeUI.Show(_activeTown);
            }
            else if (_recruitmentUI != null && _recruitmentUI.IsOpen)
            {
                _recruitmentUI.Show(_activeTown, _visitingHero);
            }
            UpdateCenterEmblemVisibility();
        }

        public void RefreshScreen()
        {
            if (_activeTown == null) return;

            // Opaque faction-tinted dark medieval obsidian backdrop (100% solid)
            if (_solidBackdropImg != null)
            {
                switch (_activeTown.faction)
                {
                    case Faction.Necropolis: _solidBackdropImg.color = new Color(0.055f, 0.078f, 0.072f, 1f); break;
                    case Faction.Inferno:    _solidBackdropImg.color = new Color(0.098f, 0.045f, 0.042f, 1f); break;
                    case Faction.Sylvan:     _solidBackdropImg.color = new Color(0.050f, 0.088f, 0.056f, 1f); break;
                    case Faction.Dungeon:    _solidBackdropImg.color = new Color(0.068f, 0.048f, 0.105f, 1f); break;
                    case Faction.Academy:    _solidBackdropImg.color = new Color(0.068f, 0.082f, 0.120f, 1f); break;
                    case Faction.Fortress:   _solidBackdropImg.color = new Color(0.072f, 0.078f, 0.095f, 1f); break;
                    default:                 _solidBackdropImg.color = new Color(0.090f, 0.078f, 0.067f, 1f); break;
                }
            }

            // Custom painted Town Backdrop hook: Resources/UI(/Towns)/TownBg_<Faction> -> cached 512x256 faction horizon fallback
            // (StreamingAssets/TownBg_<Faction>.mp4 still renders on top whenever an .mp4 exists)
            if (_customTownBgImg != null)
            {
                Sprite customTownBg = MedievalUITheme.LoadOverrideSprite("TownBg_" + _activeTown.faction);
                if (customTownBg == null)
                {
                    customTownBg = MedievalUITheme.GetTownBackdropFallbackSprite(_activeTown.faction);
                }

                if (customTownBg != null)
                {
                    _customTownBgImg.sprite = customTownBg;
                    _customTownBgImg.preserveAspect = false;
                    _customTownBgImg.gameObject.SetActive(true);
                }
                else
                {
                    _customTownBgImg.gameObject.SetActive(false);
                }
            }

            PlayOrPrepareTownVideo(_activeTown.faction, forceRestart: false);

            if (_townFactionIcon != null)
            {
                _townFactionIcon.sprite = MedievalUITheme.GetFactionCrestIcon(_activeTown.faction);
            }

            int lvl = _activeTown.GetTownLevel();
            string safeTownName = MedievalUITheme.SanitizeAscii(_activeTown.townName);
            _townTitleText.text = $"<b>{safeTownName}</b>  <size=72%><color={MedievalUITheme.HexEmerald}>[Town Level {lvl}]</color></size>";

            if (_centerEmblemIcon != null)
            {
                _centerEmblemIcon.sprite = MedievalUITheme.GetFactionCrestIcon(_activeTown.faction);
            }
            if (_centerEmblemText != null)
            {
                _centerEmblemText.text = $"<b>{safeTownName}</b>\n<size=14><color={MedievalUITheme.HexMuted}>{_activeTown.faction} Stronghold  |  Select Build or Recruit below</color></size>";
            }

            var gdm = GameDataManager.GetOrCreateInstance();
            int ownerIndex = (_visitingHero != null && gdm != null)
                ? (_visitingHero == gdm.player2Hero ? 2 : 1)
                : (_activeTown != null ? _activeTown.ownerPlayerIndex : 1);

            var res = gdm?.GetResourcesForPlayer(ownerIndex);
            if (res != null)
            {
                if (_ownerBadgeText != null)
                {
                    string col = ownerIndex == 2 ? MedievalUITheme.HexCrimson : MedievalUITheme.HexAzure;
                    _ownerBadgeText.text = $"<color={col}><b>PLAYER {ownerIndex}</b></color>";
                }
                if (_goldValText != null) _goldValText.text = $"<color={MedievalUITheme.HexGold}><b>{res.gold:N0}</b></color>";
                if (_woodValText != null) _woodValText.text = $"<color={MedievalUITheme.HexWood}><b>{res.wood:N0}</b></color>";
                if (_oreValText  != null) _oreValText.text  = $"<color={MedievalUITheme.HexOre}><b>{res.ore:N0}</b></color>";
                if (_gemsValText != null) _gemsValText.text = $"<color={MedievalUITheme.HexGems}><b>{res.gems:N0}</b></color>";
            }

            RenderArmySlots(_garrisonSlotsContainer, _activeTown.garrisonArmy, isGarrison: true);

            if (_visitingHero != null)
            {
                _heroArmyRowObj.SetActive(true);
                if (_noHeroNoticeObj != null) _noHeroNoticeObj.SetActive(false);

                string safeHero = MedievalUITheme.SanitizeAscii(_visitingHero.heroName);
                Sprite heroPort = MedievalUITheme.GetHeroPortraitOrDefault(_visitingHero.heroPortrait, _visitingHero.faction);
                bool hasPortrait = heroPort != null;
                if (_heroPortraitImg != null)
                {
                    _heroPortraitImg.sprite = heroPort;
                    _heroPortraitImg.gameObject.SetActive(hasPortrait);
                }

                RectTransform hlRect = _heroNameLabel.GetComponent<RectTransform>();
                hlRect.offsetMin = new Vector2(hasPortrait ? 40f : 6f, 2f);
                _heroNameLabel.text = $"<color={MedievalUITheme.HexAzure}><b>{safeHero}</b></color>";

                RenderArmySlots(_heroSlotsContainer, _visitingHero.army, isGarrison: false);
            }
            else
            {
                _heroArmyRowObj.SetActive(false);
                if (_noHeroNoticeObj != null) _noHeroNoticeObj.SetActive(true);
            }

            UpdateCenterEmblemVisibility();
        }

        private void RenderArmySlots(Transform container, List<ArmySlot> army, bool isGarrison)
        {
            if (container == null) return;
            foreach (Transform child in container) Destroy(child.gameObject);

            for (int i = 0; i < 7; i++)
            {
                ArmySlot slot = (army != null && i < army.Count) ? army[i] : null;
                bool occupied = slot != null && slot.creatureData != null && slot.count > 0;
                bool isSelectedForTransfer = (_selectedTransferSlotIndex == i && _selectedIsGarrison == isGarrison);

                GameObject slotObj = new GameObject($"Slot_{i}", typeof(RectTransform), typeof(Image), typeof(Button));
                slotObj.transform.SetParent(container, false);

                int upgRank = occupied ? MedievalUITheme.GetUpgradeRank(slot.creatureData) : 0;

                Image sImg = slotObj.GetComponent<Image>();
                if (occupied)
                {
                    MedievalUITheme.ApplyIronPanel(sImg);
                    if (upgRank == 1) sImg.color = new Color(1.08f, 1.02f, 0.88f, 1f);
                    else if (upgRank == 2) sImg.color = new Color(0.90f, 1.02f, 1.12f, 1f);
                }
                else
                {
                    MedievalUITheme.ApplyInnerWell(sImg);
                }

                if (isSelectedForTransfer)
                {
                    Outline selBorder = slotObj.AddComponent<Outline>();
                    selBorder.effectColor = Color.white;
                    selBorder.effectDistance = new Vector2(2.6f, -2.6f);
                }
                else if (occupied && upgRank > 0)
                {
                    Outline upgBorder = slotObj.AddComponent<Outline>();
                    upgBorder.effectColor = upgRank == 2
                        ? new Color(0.56f, 0.86f, 1.00f, 0.96f) // Silver-Azure Upgrade B frame
                        : MedievalUITheme.GoldHighlight;         // Gilded-Gold Upgrade A frame
                    upgBorder.effectDistance = new Vector2(1.8f, -1.8f);
                }

                if (occupied)
                {
                    GameObject iconObj = new GameObject("UnitIcon", typeof(RectTransform), typeof(Image));
                    iconObj.transform.SetParent(slotObj.transform, false);
                    RectTransform icRect = iconObj.GetComponent<RectTransform>();
                    icRect.anchorMin = new Vector2(0f, 0.5f);
                    icRect.anchorMax = new Vector2(0f, 0.5f);
                    icRect.pivot = new Vector2(0f, 0.5f);
                    icRect.anchoredPosition = new Vector2(5f, 0f);
                    icRect.sizeDelta = new Vector2(44f, 44f);
                    Image icImg = iconObj.GetComponent<Image>();
                    Sprite realIcon = MedievalUITheme.LoadRealCreaturePortrait(slot.creatureData);
                    icImg.sprite = realIcon != null
                        ? realIcon
                        : MedievalUITheme.GetCreaturePlaceholderIcon(slot.creatureData.FactionType, slot.creatureData.Tier, upgRank > 0);
                    icImg.preserveAspect = true;
                    icImg.raycastTarget = false;

                    if (upgRank > 0)
                    {
                        GameObject badgeObj = new GameObject("UpgradeBadge", typeof(RectTransform), typeof(Image));
                        badgeObj.transform.SetParent(slotObj.transform, false);
                        RectTransform bRect = badgeObj.GetComponent<RectTransform>();
                        bRect.anchorMin = new Vector2(1f, 1f);
                        bRect.anchorMax = new Vector2(1f, 1f);
                        bRect.pivot = new Vector2(1f, 1f);
                        bRect.anchoredPosition = new Vector2(-3f, -3f);
                        bRect.sizeDelta = new Vector2(17f, 17f);
                        Image bImg = badgeObj.GetComponent<Image>();
                        bImg.sprite = upgRank == 2 ? MedievalUITheme.IconUpgradeBadgeB : MedievalUITheme.IconUpgradeBadgeA;
                        bImg.preserveAspect = true;
                        bImg.raycastTarget = false;
                    }

                    GameObject txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                    txtObj.transform.SetParent(slotObj.transform, false);
                    RectTransform tRect = txtObj.GetComponent<RectTransform>();
                    tRect.anchorMin = Vector2.zero;
                    tRect.anchorMax = Vector2.one;
                    tRect.offsetMin = new Vector2(53f, 2f);
                    tRect.offsetMax = new Vector2(upgRank > 0 ? -18f : -5f, -2f);

                    TextMeshProUGUI txt = txtObj.GetComponent<TextMeshProUGUI>();
                    txt.fontSize = 11.5f;
                    txt.alignment = TextAlignmentOptions.MidlineLeft;
                    txt.raycastTarget = false;

                    string cleanName = MedievalUITheme.SanitizeAscii(slot.creatureData.CreatureName);
                    string shortName = cleanName.Length > 12 ? cleanName.Substring(0, 11) + "." : cleanName;
                    string nameHex = upgRank == 2
                        ? MedievalUITheme.HexAzure
                        : (upgRank == 1 ? MedievalUITheme.HexGold : MedievalUITheme.HexIvory);
                    txt.text = $"<color={nameHex}><b>{shortName}</b></color>\n<color={MedievalUITheme.HexGold}><b>x{slot.count}</b></color>";
                }
                else
                {
                    GameObject txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                    txtObj.transform.SetParent(slotObj.transform, false);
                    StretchFull(txtObj.GetComponent<RectTransform>());

                    TextMeshProUGUI txt = txtObj.GetComponent<TextMeshProUGUI>();
                    txt.fontSize = 10.5f;
                    txt.alignment = TextAlignmentOptions.Center;
                    txt.raycastTarget = false;
                    txt.text = "<color=#4E453B>-</color>";
                }

                int slotIdx = i;
                Button slotBtn = slotObj.GetComponent<Button>();
                slotBtn.onClick.AddListener(() => OnArmySlotClicked(slotIdx, isGarrison));

                UnityEngine.EventSystems.EventTrigger trigger = slotObj.AddComponent<UnityEngine.EventSystems.EventTrigger>();

                var pointerClick = new UnityEngine.EventSystems.EventTrigger.Entry
                {
                    eventID = UnityEngine.EventSystems.EventTriggerType.PointerClick
                };
                pointerClick.callback.AddListener((data) =>
                {
                    var pData = (UnityEngine.EventSystems.PointerEventData)data;
                    if (pData.button == UnityEngine.EventSystems.PointerEventData.InputButton.Right && occupied)
                    {
                        var c = slot.creatureData;
                        int rank = MedievalUITheme.GetUpgradeRank(c);
                        string upgTag = rank == 2
                            ? $" <color={MedievalUITheme.HexAzure}>[Upgrade B]</color>"
                            : (rank == 1 ? $" <color={MedievalUITheme.HexGold}>[Upgrade A]</color>" : $" <color={MedievalUITheme.HexMuted}>[Base]</color>");
                        string abText = (c.Abilities != null && c.Abilities.Count > 0)
                            ? string.Join(", ", c.Abilities.ConvertAll(a => a != null ? a.AbilityName : ""))
                            : "None";

                        string info = $"<b><color={MedievalUITheme.HexGold}>{c.CreatureName}</color></b>{upgTag} (x{slot.count})\n" +
                                      $"<size=11.5>Atk: <b>{c.Attack}</b> | Def: <b>{c.Defense}</b> | HP: <b>{c.MaxHealth}</b>\n" +
                                      $"Dmg: <b>{c.MinDamage}-{c.MaxDamage}</b> | Spd: <b>{c.Speed}</b> | Init: <b>{c.Initiative}</b>\n\n" +
                                      $"<b>Abilities:</b> <color={MedievalUITheme.HexAzure}>{abText}</color></size>";
                        ShowTooltip(slotObj.GetComponent<RectTransform>().position, info);
                    }
                });
                trigger.triggers.Add(pointerClick);

                var pointerExit = new UnityEngine.EventSystems.EventTrigger.Entry
                {
                    eventID = UnityEngine.EventSystems.EventTriggerType.PointerExit
                };
                pointerExit.callback.AddListener((_) => HideTooltip());
                trigger.triggers.Add(pointerExit);
            }
        }

        private int _selectedTransferSlotIndex = -1;
        private bool _selectedIsGarrison = false;

        private void OnArmySlotClicked(int slotIndex, bool isGarrison)
        {
            if (_visitingHero == null) return;

            if (_selectedTransferSlotIndex == -1)
            {
                _selectedTransferSlotIndex = slotIndex;
                _selectedIsGarrison = isGarrison;
                RefreshScreen();
            }
            else
            {
                List<ArmySlot> sourceArmy = _selectedIsGarrison ? _activeTown.garrisonArmy : _visitingHero.army;
                List<ArmySlot> destArmy = isGarrison ? _activeTown.garrisonArmy : _visitingHero.army;

                if (sourceArmy != null && destArmy != null)
                {
                    while (sourceArmy.Count <= _selectedTransferSlotIndex) sourceArmy.Add(null);
                    while (destArmy.Count <= slotIndex) destArmy.Add(null);

                    ArmySlot temp = sourceArmy[_selectedTransferSlotIndex];
                    sourceArmy[_selectedTransferSlotIndex] = destArmy[slotIndex];
                    destArmy[slotIndex] = temp;
                }

                _selectedTransferSlotIndex = -1;
                RefreshScreen();
            }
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
