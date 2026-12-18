using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using TMPro;
using UnityEngine.SceneManagement;
using HommClone.Creatures;
using HommClone.Towns;
using HommClone.World;

namespace HommClone.UI
{
    /// <summary>
    /// Complete Main Menu and Launcher UI Manager (HoMM V Parchment & Dark-Iron Edition):
    /// - Looping StreamingAssets video backdrop with RenderTexture lifecycle & sunset fallback
    /// - Top-left gilded Title Crest & bottom-left Weathered Parchment Scroll navigation
    /// - New Game Setup, Load Game, Quick Duel, Online/Hotseat Multiplayer, and Settings sub-panels
    /// </summary>
    public class MainMenuUI : MonoBehaviour
    {
        public static MainMenuUI Instance { get; private set; }

        [Header("Panels")]
        [SerializeField] private GameObject mainPanel;
        [SerializeField] private GameObject gameSetupPanel;
        [SerializeField] private GameObject loadGamePanel;
        [SerializeField] private GameObject duelSetupPanel;
        [SerializeField] private GameObject multiplayerPanel;
        [SerializeField] private GameObject settingsPanel;

        [Header("Game Setup Controls")]
        [SerializeField] private TMP_Dropdown mapSizeDropdown;
        [SerializeField] private TMP_Dropdown p1FactionDropdown;
        [SerializeField] private TMP_Dropdown p2FactionDropdown;
        [SerializeField] private TMP_InputField seedInputField;
        [SerializeField] private TMP_Dropdown difficultyDropdown;
        [SerializeField] private TextMeshProUGUI mapDetailsText;

        [Header("Load Game Controls")]
        [SerializeField] private Transform saveListContainer;
        [SerializeField] private GameObject saveEntryPrefab;
        [SerializeField] private TextMeshProUGUI noSavesText;
        [SerializeField] private TextMeshProUGUI selectedSaveDetailsText;
        [SerializeField] private Button loadSelectedSaveButton;
        [SerializeField] private Button deleteSelectedSaveButton;

        [Header("Quick Duel Controls")]
        [SerializeField] private TMP_Dropdown duelPresetDropdown;
        [SerializeField] private TextMeshProUGUI duelDetailsText;

        [Header("Main Navigation Buttons")]
        [SerializeField] private Button btnCampaign;
        [SerializeField] private Button btnMultiplayer;
        [SerializeField] private Button btnDuel;
        [SerializeField] private Button btnLoad;
        [SerializeField] private Button btnSettings;
        [SerializeField] private Button btnQuit;

        [Header("Sub-Panel Action Buttons")]
        [SerializeField] private Button btnStartGame;
        [SerializeField] private Button btnBackSetup;
        [SerializeField] private Button btnRndSeed;
        [SerializeField] private Button btnBackLoad;
        [SerializeField] private Button btnStartDuel;
        [SerializeField] private Button btnBackDuel;
        [SerializeField] private Button btnBackMulti;
        [SerializeField] private Button btnBackSet;

        [Header("Settings Controls")]
        [SerializeField] private Slider masterVolumeSlider;
        [SerializeField] private Slider musicVolumeSlider;
        [SerializeField] private Slider sfxVolumeSlider;
        [SerializeField] private Toggle fullscreenToggle;

        [Header("Multiplayer Controls")]
        [SerializeField] private Button btnHost;
        [SerializeField] private Button btnJoin;
        [SerializeField] private TMP_InputField inputJoinIp;

        private string _selectedSaveFileName = "";
        private int _lastValidMapSizeIndex = 0;
        private int _lastValidP1FactionIndex = 0;
        private int _lastValidP2FactionIndex = 1;
        private int _lastValidDuelPresetIndex = 0;
        private string _mapSizeLockNotice = "";
        private string _factionLockNotice = "";
        private string _duelLockNotice = "";
        private Transform _saveListContentRoot;

        // Dynamically created Phase 7B Map Template, Saved Maps Library, Bestiary & Challenges controls (zero .unity scene edits)
        private TMP_Dropdown _mapTemplateDropdown;
        private Button _btnSavedMaps;
        private Button _btnBestiary;
        private Button _btnChallenges;
        private GameObject _savedMapsPanel;
        private Transform _savedMapsListContent;
        private TextMeshProUGUI _noSavedMapsText;

        // Runtime Video Backdrop state (strictly cleaned up in OnDestroy)
        private VideoPlayer _videoPlayer;
        private RenderTexture _videoRenderTexture;
        private RawImage _videoRawImage;
        private AspectRatioFitter _videoAspectFitter;
        private bool _videoRevealed;

        private void Awake()
        {
            Instance = this;
            EnsureEventSystem();
        }

        private void Start()
        {
            EnsureEventSystem();
            BindAllButtons();
            InitializeGameSetupDefaults();
            InitializeDuelPresets();
            InitializeSettingsDefaults();
            ApplyMedievalVisualOverhaul();
            SetupVideoBackdrop();
            ShowMainPanel();

            // Phase 3: code-driven 3D hero diorama; added after SetupVideoBackdrop so it can override the backdrop
            if (GetComponent<MainMenuDiorama>() == null)
            {
                gameObject.AddComponent<MainMenuDiorama>();
            }

            if (GameDataManager.Instance != null && GameDataManager.Instance.openChallengesOnMainMenuReturn)
            {
                GameDataManager.Instance.openChallengesOnMainMenuReturn = false;
                ShowChallengesPanel();
            }

            if (HommClone.Audio.AudioManager.Instance != null)
            {
                HommClone.Audio.AudioManager.Instance.PlayMenuMusic();
            }
        }

        private void Update()
        {
            // Secondary reveal guard in case platform VideoPlayer backend skips frameReady callback
            if (!_videoRevealed && _videoPlayer != null && _videoRawImage != null && _videoPlayer.isPrepared && _videoPlayer.isPlaying && _videoPlayer.frame > 0)
            {
                RevealVideoBackdrop();
            }
        }

        private void OnDestroy()
        {
            CleanupVideoBackdrop();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        #region Video Backdrop & HoMM V Theme Construction
        private void SetupVideoBackdrop()
        {
            Canvas rootCanvas = GetComponentInParent<Canvas>();
            Transform canvasTransform = rootCanvas != null ? rootCanvas.transform : transform;

            // Ensure fallback dark-fantasy sunset gradient sits at sibling 0
            Transform bgTrans = canvasTransform.Find("Background");
            GameObject bgObj;
            if (bgTrans == null)
            {
                bgObj = new GameObject("Background", typeof(RectTransform), typeof(Image));
                bgObj.transform.SetParent(canvasTransform, false);
            }
            else
            {
                bgObj = bgTrans.gameObject;
            }

            RectTransform bgRect = bgObj.GetComponent<RectTransform>();
            StretchFull(bgRect);
            bgObj.transform.SetSiblingIndex(0);

            Image bgImg = bgObj.GetComponent<Image>() ?? bgObj.AddComponent<Image>();
            bgImg.sprite = MedievalUITheme.FallbackSunsetSprite;
            bgImg.type = Image.Type.Simple;
            bgImg.color = Color.white;
            bgImg.raycastTarget = false;

            int nextSiblingIndex = 1;

            // Verify video file exists before creating VideoPlayer or RenderTexture
            string videoPath = Path.Combine(Application.streamingAssetsPath, "MainMenuBg.mp4");
            if (File.Exists(videoPath))
            {
                GameObject videoHolder = new GameObject("MainMenuVideoHolder", typeof(RectTransform), typeof(RectMask2D));
                videoHolder.transform.SetParent(canvasTransform, false);
                StretchFull(videoHolder.GetComponent<RectTransform>());
                videoHolder.transform.SetSiblingIndex(nextSiblingIndex++);

                GameObject rawObj = new GameObject("VideoRawImage", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
                rawObj.transform.SetParent(videoHolder.transform, false);
                StretchFull(rawObj.GetComponent<RectTransform>());

                _videoRawImage = rawObj.GetComponent<RawImage>();
                _videoRawImage.raycastTarget = false;
                // Keep hidden (alpha 0) until first frame is prepared & decoded so zero flash occurs
                _videoRawImage.color = new Color(1f, 1f, 1f, 0f);

                _videoAspectFitter = rawObj.GetComponent<AspectRatioFitter>();
                _videoAspectFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                _videoAspectFitter.aspectRatio = 16f / 9f;

                _videoRenderTexture = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32);
                _videoRenderTexture.name = "MainMenuBg_RT";
                _videoRenderTexture.wrapMode = TextureWrapMode.Clamp;
                _videoRenderTexture.filterMode = FilterMode.Bilinear;
                _videoRenderTexture.Create();

                RenderTexture prevActive = RenderTexture.active;
                RenderTexture.active = _videoRenderTexture;
                GL.Clear(true, true, Color.clear);
                RenderTexture.active = prevActive;

                _videoPlayer = videoHolder.AddComponent<VideoPlayer>();
                _videoPlayer.playOnAwake = false;
                _videoPlayer.source = VideoSource.Url;
                _videoPlayer.renderMode = VideoRenderMode.RenderTexture;
                _videoPlayer.targetTexture = _videoRenderTexture;
                _videoPlayer.isLooping = true;
                _videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
                _videoPlayer.skipOnDrop = true;
                _videoPlayer.waitForFirstFrame = true;
                _videoPlayer.sendFrameReadyEvents = true;

                _videoPlayer.prepareCompleted += OnVideoPrepared;
                _videoPlayer.frameReady += OnVideoFirstFrameReady;
                _videoPlayer.errorReceived += OnVideoError;

                _videoPlayer.url = videoPath;
                _videoPlayer.Prepare();
            }

            // Subtle dark edge vignette overlay above backdrop/video, behind title and scroll panels
            Transform vigTrans = canvasTransform.Find("VignetteOverlay");
            GameObject vigObj = vigTrans != null
                ? vigTrans.gameObject
                : new GameObject("VignetteOverlay", typeof(RectTransform), typeof(Image));
            vigObj.transform.SetParent(canvasTransform, false);
            StretchFull(vigObj.GetComponent<RectTransform>());
            vigObj.transform.SetSiblingIndex(nextSiblingIndex);

            Image vigImg = vigObj.GetComponent<Image>() ?? vigObj.AddComponent<Image>();
            vigImg.sprite = MedievalUITheme.VignetteOverlaySprite;
            vigImg.type = Image.Type.Simple;
            vigImg.color = Color.white;
            vigImg.raycastTarget = false;
        }

        private void OnVideoPrepared(VideoPlayer source)
        {
            if (_videoRawImage == null || _videoRenderTexture == null) return;
            if (_videoAspectFitter != null && source.height > 0)
            {
                _videoAspectFitter.aspectRatio = (float)source.width / source.height;
            }
            _videoRawImage.texture = _videoRenderTexture;
            source.Play();
        }

        private void OnVideoFirstFrameReady(VideoPlayer source, long frameIdx)
        {
            RevealVideoBackdrop();
            if (source != null)
            {
                source.sendFrameReadyEvents = false;
                source.frameReady -= OnVideoFirstFrameReady;
            }
        }

        private void RevealVideoBackdrop()
        {
            _videoRevealed = true;
            if (_videoRawImage != null)
            {
                _videoRawImage.color = Color.white;
            }
        }

        private void OnVideoError(VideoPlayer source, string message)
        {
            Debug.LogWarning($"[MainMenuUI] Video backdrop fallback active ({message})");
            if (_videoRawImage != null)
            {
                _videoRawImage.color = new Color(1f, 1f, 1f, 0f);
            }
        }

        private void CleanupVideoBackdrop()
        {
            if (_videoPlayer != null)
            {
                _videoPlayer.prepareCompleted -= OnVideoPrepared;
                _videoPlayer.frameReady -= OnVideoFirstFrameReady;
                _videoPlayer.errorReceived -= OnVideoError;
                if (_videoPlayer.isPlaying) _videoPlayer.Stop();
                _videoPlayer.targetTexture = null;
            }

            if (_videoRawImage != null)
            {
                _videoRawImage.texture = null;
            }

            if (_videoRenderTexture != null)
            {
                if (RenderTexture.active == _videoRenderTexture)
                {
                    RenderTexture.active = null;
                }
                _videoRenderTexture.Release();
                Destroy(_videoRenderTexture);
                _videoRenderTexture = null;
            }
        }

        private void ApplyMedievalVisualOverhaul()
        {
            Canvas rootCanvas = GetComponentInParent<Canvas>();
            Transform canvasTransform = rootCanvas != null ? rootCanvas.transform : transform;
            if (rootCanvas != null)
            {
                var scaler = rootCanvas.GetComponent<CanvasScaler>() ?? rootCanvas.gameObject.AddComponent<CanvasScaler>();
                MedievalUITheme.ConfigureCanvasScaler(scaler);
            }

            if (Camera.main != null)
            {
                Camera.main.backgroundColor = new Color(0.05f, 0.04f, 0.04f, 1f);
            }

            // 1. Top-Left Gilded Fantasy Title Crest
            StyleTopLeftTitleCrest(canvasTransform);

            // 2. Bottom-Right Subtle Version Label
            BuildBottomRightVersionLabel(canvasTransform);

            // 3. Bottom-Left Weathered Parchment Scroll Navigation Menu
            StyleMainParchmentMenu();

            // 4. Cohesive HoMM V Parchment + Ornate Dark-Iron/Bronze Sub-Panels
            StyleNewCampaignParchmentPanel();
            StyleMultiplayerParchmentPanel();
            StyleQuickDuelParchmentPanel();
            StyleLoadGameParchmentPanel();
            StyleSettingsParchmentPanel();

            // Sub-Panel Action Buttons
            StyleActionButton(btnStartGame, "START CAMPAIGN", primary: true);
            StyleActionButton(btnBackSetup, "< BACK TO MENU");
            StyleActionButton(btnRndSeed, "RANDOM");

            StyleActionButton(loadSelectedSaveButton, "LOAD SAVE", primary: true);
            StyleActionButton(deleteSelectedSaveButton, "DELETE", destructive: true);
            StyleActionButton(btnBackLoad, "< BACK TO MENU");

            StyleActionButton(btnStartDuel, "ENTER ARENA", primary: true);
            StyleActionButton(btnBackDuel, "< BACK TO MENU");

            StyleActionButton(btnHost, "HOST GAME (PLAYER 1 - HAVEN)", primary: true);
            StyleActionButton(btnJoin, "JOIN GAME (PLAYER 2 - NECROPOLIS)");
            StyleActionButton(btnBackMulti, "< BACK TO MENU");

            StyleActionButton(btnBackSet, "< BACK TO MENU");
        }

        private void StyleQuickDuelParchmentPanel()
        {
            if (duelSetupPanel == null) return;

            LayoutGroup rootLg = duelSetupPanel.GetComponent<LayoutGroup>();
            if (rootLg != null) rootLg.enabled = false;

            PlaceCentered(duelSetupPanel.GetComponent<RectTransform>(), Vector2.zero, new Vector2(980f, 620f));
            MedievalUITheme.ApplyParchmentModalBackdrop(duelSetupPanel);
            StyleParchmentHeader(duelSetupPanel, "QUICK DUEL ARENA", titleY: 250f, dividerY: 214f, dividerWidth: 820f);

            // Matchup Row
            StyleParchmentLabel(FindDirectLabel(duelSetupPanel, "LblPreset", "Matchup"), "Army Matchup:", new Vector2(-275f, 148f), new Vector2(230f, 44f));
            if (duelPresetDropdown != null)
            {
                duelPresetDropdown.transform.SetParent(duelSetupPanel.transform, false);
                PlaceCentered(duelPresetDropdown.GetComponent<RectTransform>(), new Vector2(120f, 148f), new Vector2(560f, 46f));
                MedievalUITheme.StyleParchmentDropdown(duelPresetDropdown);
            }

            // Inset darker parchment army details plaque
            if (duelDetailsText != null)
            {
                Transform existingPlaque = duelSetupPanel.transform.Find("DuelDetails_WellBg");
                GameObject plaqueObj = existingPlaque != null
                    ? existingPlaque.gameObject
                    : new GameObject("DuelDetails_WellBg", typeof(RectTransform), typeof(Image));
                plaqueObj.transform.SetParent(duelSetupPanel.transform, false);
                plaqueObj.transform.SetSiblingIndex(1);
                PlaceCentered(plaqueObj.GetComponent<RectTransform>(), new Vector2(0f, -14f), new Vector2(820f, 244f));

                Image plaqueImg = plaqueObj.GetComponent<Image>() ?? plaqueObj.AddComponent<Image>();
                MedievalUITheme.StyleParchmentInsetBox(plaqueImg);
                plaqueImg.raycastTarget = false;

                duelDetailsText.transform.SetParent(duelSetupPanel.transform, false);
                PlaceCentered(duelDetailsText.rectTransform, new Vector2(0f, -14f), new Vector2(772f, 212f));
                duelDetailsText.color = new Color(0.137f, 0.102f, 0.071f, 1f);
                duelDetailsText.fontSize = 19f;
                duelDetailsText.alignment = TextAlignmentOptions.TopLeft;
                duelDetailsText.raycastTarget = false;
            }

            // Footer Action Buttons
            if (btnBackDuel != null)
            {
                btnBackDuel.transform.SetParent(duelSetupPanel.transform, false);
                PlaceCentered(btnBackDuel.GetComponent<RectTransform>(), new Vector2(-200f, -232f), new Vector2(260f, 54f));
            }
            if (btnStartDuel != null)
            {
                btnStartDuel.transform.SetParent(duelSetupPanel.transform, false);
                PlaceCentered(btnStartDuel.GetComponent<RectTransform>(), new Vector2(190f, -232f), new Vector2(310f, 54f));
            }
        }

        private void StyleLoadGameParchmentPanel()
        {
            if (loadGamePanel == null) return;

            LayoutGroup rootLg = loadGamePanel.GetComponent<LayoutGroup>();
            if (rootLg != null) rootLg.enabled = false;

            PlaceCentered(loadGamePanel.GetComponent<RectTransform>(), Vector2.zero, new Vector2(1080f, 680f));
            MedievalUITheme.ApplyParchmentModalBackdrop(loadGamePanel);
            StyleParchmentHeader(loadGamePanel, "SAVED CHRONICLES", titleY: 278f, dividerY: 242f, dividerWidth: 920f);

            // Left: Inset darker-parchment scrollable save list
            if (saveListContainer != null)
            {
                saveListContainer.SetParent(loadGamePanel.transform, false);
                RectTransform listRect = saveListContainer.GetComponent<RectTransform>();
                PlaceCentered(listRect, new Vector2(-230f, 8f), new Vector2(510f, 410f));

                Image listImg = saveListContainer.GetComponent<Image>() ?? saveListContainer.gameObject.AddComponent<Image>();
                MedievalUITheme.StyleParchmentInsetBox(listImg);

                // Ensure clean ScrollRect + masked Viewport + Content hierarchy while preserving saveListContainer reference
                ScrollRect sr = saveListContainer.GetComponent<ScrollRect>();
                if (sr == null)
                {
                    sr = saveListContainer.gameObject.AddComponent<ScrollRect>();
                    sr.horizontal = false;
                    sr.vertical = true;
                    sr.movementType = ScrollRect.MovementType.Clamped;
                    sr.scrollSensitivity = 28f;
                }

                // Disable any direct VerticalLayoutGroup on outer container so ScrollRect viewport + content control scrolling cleanly
                VerticalLayoutGroup outerVlg = saveListContainer.GetComponent<VerticalLayoutGroup>();
                if (outerVlg != null) outerVlg.enabled = false;

                Transform vpTrans = saveListContainer.Find("SaveListViewport");
                GameObject vpObj = vpTrans != null
                    ? vpTrans.gameObject
                    : new GameObject("SaveListViewport", typeof(RectTransform), typeof(RectMask2D));
                vpObj.transform.SetParent(saveListContainer, false);
                RectTransform vpRect = vpObj.GetComponent<RectTransform>();
                vpRect.anchorMin = Vector2.zero;
                vpRect.anchorMax = Vector2.one;
                vpRect.offsetMin = new Vector2(8f, 8f);
                vpRect.offsetMax = new Vector2(-8f, -8f);
                if (vpObj.GetComponent<RectMask2D>() == null) vpObj.AddComponent<RectMask2D>();
                sr.viewport = vpRect;

                Transform contentTrans = vpObj.transform.Find("SaveListContent");
                GameObject contentObj = contentTrans != null
                    ? contentTrans.gameObject
                    : new GameObject("SaveListContent", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
                contentObj.transform.SetParent(vpObj.transform, false);
                RectTransform ctRect = contentObj.GetComponent<RectTransform>();
                ctRect.anchorMin = new Vector2(0f, 1f);
                ctRect.anchorMax = new Vector2(1f, 1f);
                ctRect.pivot = new Vector2(0.5f, 1f);
                ctRect.anchoredPosition = Vector2.zero;
                ctRect.sizeDelta = Vector2.zero;

                VerticalLayoutGroup ctVlg = contentObj.GetComponent<VerticalLayoutGroup>() ?? contentObj.AddComponent<VerticalLayoutGroup>();
                ctVlg.padding = new RectOffset(6, 6, 6, 6);
                ctVlg.spacing = 8f;
                ctVlg.childAlignment = TextAnchor.UpperCenter;
                ctVlg.childControlHeight = false;
                ctVlg.childControlWidth = true;
                ctVlg.childForceExpandHeight = false;
                ctVlg.childForceExpandWidth = true;

                ContentSizeFitter fitter = contentObj.GetComponent<ContentSizeFitter>() ?? contentObj.AddComponent<ContentSizeFitter>();
                fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

                sr.content = ctRect;
                _saveListContentRoot = contentObj.transform;

                if (noSavesText != null)
                {
                    noSavesText.transform.SetParent(_saveListContentRoot, false);
                    noSavesText.color = new Color(0.35f, 0.27f, 0.18f, 1f);
                    noSavesText.fontSize = 19f;
                    noSavesText.alignment = TextAlignmentOptions.Center;
                    LayoutElement le = noSavesText.GetComponent<LayoutElement>() ?? noSavesText.gameObject.AddComponent<LayoutElement>();
                    le.minHeight = 46f;
                    le.preferredHeight = 46f;
                }
            }

            // Right: Inset darker-parchment selected save details plaque
            if (selectedSaveDetailsText != null)
            {
                Transform existingPlaque = loadGamePanel.transform.Find("SaveDetails_WellBg");
                GameObject plaqueObj = existingPlaque != null
                    ? existingPlaque.gameObject
                    : new GameObject("SaveDetails_WellBg", typeof(RectTransform), typeof(Image));
                plaqueObj.transform.SetParent(loadGamePanel.transform, false);
                plaqueObj.transform.SetSiblingIndex(1);
                PlaceCentered(plaqueObj.GetComponent<RectTransform>(), new Vector2(265f, 8f), new Vector2(430f, 410f));

                Image plaqueImg = plaqueObj.GetComponent<Image>() ?? plaqueObj.AddComponent<Image>();
                MedievalUITheme.StyleParchmentInsetBox(plaqueImg);
                plaqueImg.raycastTarget = false;

                selectedSaveDetailsText.transform.SetParent(loadGamePanel.transform, false);
                PlaceCentered(selectedSaveDetailsText.rectTransform, new Vector2(265f, 8f), new Vector2(388f, 372f));
                selectedSaveDetailsText.color = new Color(0.137f, 0.102f, 0.071f, 1f);
                selectedSaveDetailsText.fontSize = 19f;
                selectedSaveDetailsText.alignment = TextAlignmentOptions.TopLeft;
                selectedSaveDetailsText.raycastTarget = false;
            }

            // Footer Action Buttons (zero overlap)
            if (btnBackLoad != null)
            {
                btnBackLoad.transform.SetParent(loadGamePanel.transform, false);
                PlaceCentered(btnBackLoad.GetComponent<RectTransform>(), new Vector2(-340f, -262f), new Vector2(260f, 54f));
            }
            if (loadSelectedSaveButton != null)
            {
                loadSelectedSaveButton.transform.SetParent(loadGamePanel.transform, false);
                PlaceCentered(loadSelectedSaveButton.GetComponent<RectTransform>(), new Vector2(135f, -262f), new Vector2(240f, 54f));
            }
            if (deleteSelectedSaveButton != null)
            {
                deleteSelectedSaveButton.transform.SetParent(loadGamePanel.transform, false);
                PlaceCentered(deleteSelectedSaveButton.GetComponent<RectTransform>(), new Vector2(375f, -262f), new Vector2(185f, 54f));
            }
        }

        private void StyleSettingsParchmentPanel()
        {
            if (settingsPanel == null) return;

            LayoutGroup rootLg = settingsPanel.GetComponent<LayoutGroup>();
            if (rootLg != null) rootLg.enabled = false;

            PlaceCentered(settingsPanel.GetComponent<RectTransform>(), Vector2.zero, new Vector2(760f, 520f));
            MedievalUITheme.ApplyParchmentModalBackdrop(settingsPanel);
            StyleParchmentHeader(settingsPanel, "GAME SETTINGS", titleY: 200f, dividerY: 164f, dividerWidth: 600f);

            float rowY = 92f;
            const float rowStep = 64f;

            // Master Volume row
            StyleParchmentLabel(FindDirectLabel(settingsPanel, "LblVol", "Volume"), "Master Volume:", new Vector2(-175f, rowY), new Vector2(230f, 44f));
            if (masterVolumeSlider != null)
            {
                masterVolumeSlider.transform.SetParent(settingsPanel.transform, false);
                PlaceCentered(masterVolumeSlider.GetComponent<RectTransform>(), new Vector2(115f, rowY), new Vector2(320f, 26f));
                MedievalUITheme.StyleParchmentSlider(masterVolumeSlider);
                rowY -= rowStep;
            }

            if (musicVolumeSlider != null)
            {
                musicVolumeSlider.transform.SetParent(settingsPanel.transform, false);
                PlaceCentered(musicVolumeSlider.GetComponent<RectTransform>(), new Vector2(115f, rowY), new Vector2(320f, 26f));
                MedievalUITheme.StyleParchmentSlider(musicVolumeSlider);
                rowY -= rowStep;
            }

            if (sfxVolumeSlider != null)
            {
                sfxVolumeSlider.transform.SetParent(settingsPanel.transform, false);
                PlaceCentered(sfxVolumeSlider.GetComponent<RectTransform>(), new Vector2(115f, rowY), new Vector2(320f, 26f));
                MedievalUITheme.StyleParchmentSlider(sfxVolumeSlider);
                rowY -= rowStep;
            }

            // Fullscreen Mode Toggle row
            if (fullscreenToggle != null)
            {
                fullscreenToggle.transform.SetParent(settingsPanel.transform, false);
                PlaceCentered(fullscreenToggle.GetComponent<RectTransform>(), new Vector2(-10f, rowY - 10f), new Vector2(340f, 44f));
                MedievalUITheme.StyleParchmentToggle(fullscreenToggle);
            }

            // Back Button
            if (btnBackSet != null)
            {
                btnBackSet.transform.SetParent(settingsPanel.transform, false);
                PlaceCentered(btnBackSet.GetComponent<RectTransform>(), new Vector2(0f, -188f), new Vector2(270f, 54f));
            }
        }

        private static void PlaceCentered(RectTransform rt, Vector2 anchoredPos, Vector2 size)
        {
            if (rt == null) return;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            rt.localScale = Vector3.one;
        }

        private static void StyleParchmentHeader(GameObject panel, string headerTitle, float titleY, float dividerY, float dividerWidth)
        {
            if (panel == null) return;

            TextMeshProUGUI titleTxt = null;
            Transform titleTrans = panel.transform.Find("Title");
            if (titleTrans != null) titleTxt = titleTrans.GetComponent<TextMeshProUGUI>();
            if (titleTxt == null)
            {
                GameObject tObj = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
                tObj.transform.SetParent(panel.transform, false);
                titleTxt = tObj.GetComponent<TextMeshProUGUI>();
            }

            PlaceCentered(titleTxt.rectTransform, new Vector2(0f, titleY), new Vector2(dividerWidth, 46f));
            titleTxt.text = $"<b>{headerTitle}</b>";
            titleTxt.fontSize = 29f;
            titleTxt.alignment = TextAlignmentOptions.Center;
            titleTxt.color = new Color(0.243f, 0.082f, 0.063f, 1f); // Rich dark crimson-sepia #3E1510
            titleTxt.raycastTarget = false;

            Transform existingDiv = panel.transform.Find("HeaderDivider");
            GameObject divObj = existingDiv != null
                ? existingDiv.gameObject
                : new GameObject("HeaderDivider", typeof(RectTransform), typeof(Image));
            divObj.transform.SetParent(panel.transform, false);
            PlaceCentered(divObj.GetComponent<RectTransform>(), new Vector2(0f, dividerY), new Vector2(dividerWidth, 10f));

            Image divImg = divObj.GetComponent<Image>() ?? divObj.AddComponent<Image>();
            divImg.sprite = MedievalUITheme.OrnateDividerSprite;
            divImg.color = MedievalUITheme.BronzeDark;
            divImg.raycastTarget = false;
        }

        private static void StyleParchmentLabel(TextMeshProUGUI lbl, string fallbackText, Vector2 pos, Vector2 size)
        {
            if (lbl == null) return;
            PlaceCentered(lbl.rectTransform, pos, size);
            if (!string.IsNullOrEmpty(fallbackText)) lbl.text = fallbackText;
            lbl.fontSize = 20f;
            lbl.fontStyle = FontStyles.Bold;
            lbl.alignment = TextAlignmentOptions.MidlineLeft;
            lbl.color = new Color(0.137f, 0.102f, 0.071f, 1f); // Deep sepia ink #231A12
            lbl.raycastTarget = false;
        }

        private void StyleNewCampaignParchmentPanel()
        {
            if (gameSetupPanel == null) return;

            // Disable any conflicting LayoutGroup on panel root (Guard 2)
            LayoutGroup rootLg = gameSetupPanel.GetComponent<LayoutGroup>();
            if (rootLg != null) rootLg.enabled = false;

            PlaceCentered(gameSetupPanel.GetComponent<RectTransform>(), Vector2.zero, new Vector2(980f, 720f));
            MedievalUITheme.ApplyParchmentModalBackdrop(gameSetupPanel);
            StyleParchmentHeader(gameSetupPanel, "NEW CAMPAIGN SETUP", titleY: 306f, dividerY: 270f, dividerWidth: 820f);

            // Clean 6-row vertical stack (50 px pitch, 42 px control height, zero overlap)
            StyleParchmentLabel(FindDirectLabel(gameSetupPanel, "LblSize", "Map Size"), "Map Size:", new Vector2(-260f, 218f), new Vector2(260f, 42f));
            if (mapSizeDropdown != null)
            {
                PlaceCentered(mapSizeDropdown.GetComponent<RectTransform>(), new Vector2(145f, 218f), new Vector2(510f, 42f));
                MedievalUITheme.StyleParchmentDropdown(mapSizeDropdown);
            }

            // Row 2: Dynamically cloned Map Template Dropdown (Bordered Lands / Free Roam)
            EnsureMapTemplateControls();
            TextMeshProUGUI tplLabel = FindDirectLabel(gameSetupPanel, "LblTemplate", "Map Template");
            if (tplLabel != null)
            {
                StyleParchmentLabel(tplLabel, "Map Template:", new Vector2(-260f, 168f), new Vector2(260f, 42f));
            }
            if (_mapTemplateDropdown != null)
            {
                PlaceCentered(_mapTemplateDropdown.GetComponent<RectTransform>(), new Vector2(145f, 168f), new Vector2(510f, 42f));
                MedievalUITheme.StyleParchmentDropdown(_mapTemplateDropdown);
            }

            StyleParchmentLabel(FindDirectLabel(gameSetupPanel, "LblP1", "Player 1"), "Player 1 (Human):", new Vector2(-260f, 118f), new Vector2(260f, 42f));
            if (p1FactionDropdown != null)
            {
                PlaceCentered(p1FactionDropdown.GetComponent<RectTransform>(), new Vector2(145f, 118f), new Vector2(510f, 42f));
                MedievalUITheme.StyleParchmentDropdown(p1FactionDropdown);
            }

            StyleParchmentLabel(FindDirectLabel(gameSetupPanel, "LblP2", "Player 2"), "Player 2 (Opponent):", new Vector2(-260f, 68f), new Vector2(260f, 42f));
            if (p2FactionDropdown != null)
            {
                PlaceCentered(p2FactionDropdown.GetComponent<RectTransform>(), new Vector2(145f, 68f), new Vector2(510f, 42f));
                MedievalUITheme.StyleParchmentDropdown(p2FactionDropdown);
            }

            StyleParchmentLabel(FindDirectLabel(gameSetupPanel, "LblSeed", "Seed"), "World Seed:", new Vector2(-260f, 18f), new Vector2(260f, 42f));
            if (seedInputField != null)
            {
                PlaceCentered(seedInputField.GetComponent<RectTransform>(), new Vector2(77f, 18f), new Vector2(374f, 42f));
                MedievalUITheme.StyleParchmentInputField(seedInputField);
            }
            if (btnRndSeed != null)
            {
                PlaceCentered(btnRndSeed.GetComponent<RectTransform>(), new Vector2(338f, 18f), new Vector2(124f, 42f));
            }

            StyleParchmentLabel(FindDirectLabel(gameSetupPanel, "LblDiff", "Resources"), "Starting Resources:", new Vector2(-260f, -32f), new Vector2(260f, 42f));
            if (difficultyDropdown != null)
            {
                PlaceCentered(difficultyDropdown.GetComponent<RectTransform>(), new Vector2(145f, -32f), new Vector2(510f, 42f));
                MedievalUITheme.StyleParchmentDropdown(difficultyDropdown);
            }

            // Summary info box: inset darker parchment plaque with crisp dark sepia ink
            if (mapDetailsText != null)
            {
                Transform existingPlaque = gameSetupPanel.transform.Find("MapDetails_WellBg");
                GameObject plaqueObj = existingPlaque != null
                    ? existingPlaque.gameObject
                    : new GameObject("MapDetails_WellBg", typeof(RectTransform), typeof(Image));
                plaqueObj.transform.SetParent(gameSetupPanel.transform, false);
                PlaceCentered(plaqueObj.GetComponent<RectTransform>(), new Vector2(0f, -138f), new Vector2(820f, 108f));
                Image plaqueImg = plaqueObj.GetComponent<Image>() ?? plaqueObj.AddComponent<Image>();
                MedievalUITheme.StyleParchmentInsetBox(plaqueImg);
                plaqueImg.raycastTarget = false;

                mapDetailsText.transform.SetParent(gameSetupPanel.transform, false);
                plaqueObj.transform.SetSiblingIndex(1);
                PlaceCentered(mapDetailsText.rectTransform, new Vector2(0f, -138f), new Vector2(784f, 94f));
                mapDetailsText.color = new Color(0.137f, 0.102f, 0.071f, 1f);
                mapDetailsText.fontSize = 17.5f;
                mapDetailsText.alignment = TextAlignmentOptions.Center;
                mapDetailsText.raycastTarget = false;
            }

            // Footer Action Buttons (BACK | SAVED MAPS | START CAMPAIGN)
            if (btnBackSetup != null)
            {
                PlaceCentered(btnBackSetup.GetComponent<RectTransform>(), new Vector2(-295f, -278f), new Vector2(220f, 54f));
            }
            EnsureSavedMapsButtonAndPanel();
            if (_btnSavedMaps != null)
            {
                PlaceCentered(_btnSavedMaps.GetComponent<RectTransform>(), new Vector2(-20f, -278f), new Vector2(240f, 54f));
            }
            if (btnStartGame != null)
            {
                PlaceCentered(btnStartGame.GetComponent<RectTransform>(), new Vector2(275f, -278f), new Vector2(280f, 54f));
            }
        }

        private void EnsureMapTemplateControls()
        {
            if (gameSetupPanel == null) return;

            if (FindDirectLabel(gameSetupPanel, "LblTemplate", "Map Template") == null)
            {
                GameObject lblObj = new GameObject("LblTemplate", typeof(RectTransform), typeof(TextMeshProUGUI));
                lblObj.transform.SetParent(gameSetupPanel.transform, false);
                lblObj.GetComponent<RectTransform>().sizeDelta = new Vector2(260f, 42f);
            }

            if (_mapTemplateDropdown == null && mapSizeDropdown != null)
            {
                Transform existing = gameSetupPanel.transform.Find("MapTemplateDropdown");
                if (existing != null)
                {
                    _mapTemplateDropdown = existing.GetComponent<TMP_Dropdown>();
                }
                else
                {
                    GameObject cloned = Instantiate(mapSizeDropdown.gameObject, gameSetupPanel.transform, false);
                    cloned.name = "MapTemplateDropdown";
                    cloned.GetComponent<RectTransform>().sizeDelta = new Vector2(510f, 42f);
                    _mapTemplateDropdown = cloned.GetComponent<TMP_Dropdown>();
                }
            }
        }

        private void EnsureSavedMapsButtonAndPanel()
        {
            if (gameSetupPanel == null) return;

            if (_btnSavedMaps == null)
            {
                GameObject btnObj = new GameObject("Btn_SavedMaps", typeof(RectTransform), typeof(Image), typeof(Button));
                btnObj.transform.SetParent(gameSetupPanel.transform, false);
                RectTransform bRect = btnObj.GetComponent<RectTransform>();
                bRect.sizeDelta = new Vector2(240f, 54f);

                GameObject txtObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                txtObj.transform.SetParent(btnObj.transform, false);
                RectTransform tRect = txtObj.GetComponent<RectTransform>();
                tRect.anchorMin = Vector2.zero;
                tRect.anchorMax = Vector2.one;
                tRect.offsetMin = Vector2.zero;
                tRect.offsetMax = Vector2.zero;
                TextMeshProUGUI txt = txtObj.GetComponent<TextMeshProUGUI>();
                txt.text = "<b>SAVED MAPS</b>";
                txt.fontSize = 18f;
                txt.alignment = TextAlignmentOptions.Center;
                txt.raycastTarget = false;

                _btnSavedMaps = btnObj.GetComponent<Button>();
                _btnSavedMaps.onClick.RemoveAllListeners();
                _btnSavedMaps.onClick.AddListener(ShowSavedMapsPanel);
                MedievalUITheme.ApplyIronButton(_btnSavedMaps, txt, primaryAccent: false);
            }

            if (_savedMapsPanel == null && gameSetupPanel.transform.parent != null)
            {
                BuildSavedMapsPanel(gameSetupPanel.transform.parent);
            }
        }

        private void BuildSavedMapsPanel(Transform canvasParent)
        {
            _savedMapsPanel = new GameObject("SavedMapsLibraryPanel", typeof(RectTransform), typeof(Image));
            _savedMapsPanel.transform.SetParent(canvasParent, false);
            PlaceCentered(_savedMapsPanel.GetComponent<RectTransform>(), Vector2.zero, new Vector2(920f, 640f));
            MedievalUITheme.ApplyParchmentModalBackdrop(_savedMapsPanel);
            StyleParchmentHeader(_savedMapsPanel, "SAVED MAPS LIBRARY", titleY: 264f, dividerY: 228f, dividerWidth: 780f);

            // Scrollable Inner Well
            GameObject wellObj = new GameObject("SavedMapsScrollWell", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            wellObj.transform.SetParent(_savedMapsPanel.transform, false);
            PlaceCentered(wellObj.GetComponent<RectTransform>(), new Vector2(0f, -8f), new Vector2(800f, 392f));
            MedievalUITheme.StyleParchmentInsetBox(wellObj.GetComponent<Image>());

            ScrollRect sr = wellObj.GetComponent<ScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;

            GameObject vpObj = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            vpObj.transform.SetParent(wellObj.transform, false);
            RectTransform vpRect = vpObj.GetComponent<RectTransform>();
            vpRect.anchorMin = Vector2.zero;
            vpRect.anchorMax = Vector2.one;
            vpRect.offsetMin = new Vector2(8f, 8f);
            vpRect.offsetMax = new Vector2(-8f, -8f);
            sr.viewport = vpRect;

            GameObject contentObj = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentObj.transform.SetParent(vpObj.transform, false);
            RectTransform ctRect = contentObj.GetComponent<RectTransform>();
            ctRect.anchorMin = new Vector2(0f, 1f);
            ctRect.anchorMax = new Vector2(1f, 1f);
            ctRect.pivot = new Vector2(0.5f, 1f);
            ctRect.anchoredPosition = Vector2.zero;
            ctRect.sizeDelta = new Vector2(0f, 0f);

            VerticalLayoutGroup vlg = contentObj.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(6, 6, 6, 6);
            vlg.spacing = 8f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlHeight = false;
            vlg.childControlWidth = true;
            vlg.childForceExpandWidth = true;

            ContentSizeFitter fitter = contentObj.GetComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            sr.content = ctRect;
            _savedMapsListContent = contentObj.transform;

            GameObject emptyObj = new GameObject("NoSavedMapsText", typeof(RectTransform), typeof(TextMeshProUGUI));
            emptyObj.transform.SetParent(contentObj.transform, false);
            emptyObj.GetComponent<RectTransform>().sizeDelta = new Vector2(740f, 64f);
            LayoutElement emptyLe = emptyObj.AddComponent<LayoutElement>();
            emptyLe.minHeight = 64f;
            emptyLe.preferredHeight = 64f;
            _noSavedMapsText = emptyObj.GetComponent<TextMeshProUGUI>();
            _noSavedMapsText.text = "No saved maps yet.\nUse MENU -> SAVE MAP during a match to add maps to your library.";
            _noSavedMapsText.fontSize = 18f;
            _noSavedMapsText.color = new Color(0.28f, 0.21f, 0.14f, 1f);
            _noSavedMapsText.alignment = TextAlignmentOptions.Center;
            _noSavedMapsText.raycastTarget = false;

            // Back Button
            GameObject backObj = new GameObject("Btn_BackSavedMaps", typeof(RectTransform), typeof(Image), typeof(Button));
            backObj.transform.SetParent(_savedMapsPanel.transform, false);
            PlaceCentered(backObj.GetComponent<RectTransform>(), new Vector2(0f, -258f), new Vector2(280f, 52f));

            GameObject backTxtObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            backTxtObj.transform.SetParent(backObj.transform, false);
            RectTransform btRect = backTxtObj.GetComponent<RectTransform>();
            btRect.anchorMin = Vector2.zero;
            btRect.anchorMax = Vector2.one;
            btRect.offsetMin = Vector2.zero;
            btRect.offsetMax = Vector2.zero;
            TextMeshProUGUI backTxt = backTxtObj.GetComponent<TextMeshProUGUI>();
            backTxt.text = "<b>< BACK TO SETUP</b>";
            backTxt.fontSize = 17.5f;
            backTxt.alignment = TextAlignmentOptions.Center;
            backTxt.raycastTarget = false;

            Button backBtn = backObj.GetComponent<Button>();
            backBtn.onClick.AddListener(ShowGameSetupPanel);
            MedievalUITheme.ApplyIronButton(backBtn, backTxt);

            _savedMapsPanel.SetActive(false);
        }

        public void ShowSavedMapsPanel()
        {
            EnsureSavedMapsButtonAndPanel();
            HideAllPanels();
            if (_savedMapsPanel != null)
            {
                _savedMapsPanel.SetActive(true);
                RefreshSavedMapsList();
            }
        }

        private void RefreshSavedMapsList()
        {
            if (_savedMapsListContent == null) return;

            List<GameObject> toRemove = new List<GameObject>();
            foreach (Transform child in _savedMapsListContent)
            {
                if (_noSavedMapsText != null && child.gameObject == _noSavedMapsText.gameObject) continue;
                toRemove.Add(child.gameObject);
            }
            for (int i = 0; i < toRemove.Count; i++) Destroy(toRemove[i]);

            List<SavedMapSummary> maps = SavedMapLibrary.ListSavedMaps();
            if (maps.Count == 0)
            {
                if (_noSavedMapsText != null) _noSavedMapsText.gameObject.SetActive(true);
                return;
            }

            if (_noSavedMapsText != null) _noSavedMapsText.gameObject.SetActive(false);

            for (int i = 0; i < maps.Count; i++)
            {
                SavedMapSummary summary = maps[i];
                GameObject row = new GameObject($"SavedMapRow_{summary.mapId}", typeof(RectTransform), typeof(Image));
                row.transform.SetParent(_savedMapsListContent, false);
                RectTransform rowRect = row.GetComponent<RectTransform>();
                rowRect.sizeDelta = new Vector2(764f, 64f);

                LayoutElement le = row.AddComponent<LayoutElement>();
                le.minHeight = 64f;
                le.preferredHeight = 64f;

                MedievalUITheme.ApplyIronPanel(row.GetComponent<Image>());

                string safeName = SavedMapLibrary.SanitizeDisplayName(summary.mapName, summary.mapId);
                string sizeLabel = WorldZoneGraphGenerator.GetSizeTierShortLabel(summary.sizeTier);
                string tplLabel = WorldZoneGraphGenerator.GetTemplateDisplayName(summary.templateType);

                GameObject infoObj = new GameObject("Info", typeof(RectTransform), typeof(TextMeshProUGUI));
                infoObj.transform.SetParent(row.transform, false);
                RectTransform infoRect = infoObj.GetComponent<RectTransform>();
                infoRect.anchorMin = Vector2.zero;
                infoRect.anchorMax = Vector2.one;
                infoRect.offsetMin = new Vector2(16f, 4f);
                infoRect.offsetMax = new Vector2(-238f, -4f);

                TextMeshProUGUI infoTxt = infoObj.GetComponent<TextMeshProUGUI>();
                infoTxt.text = $"<color={MedievalUITheme.HexGold}><b>{safeName}</b></color>\n<size=80%><color={MedievalUITheme.HexMuted}>{sizeLabel}  |  {tplLabel}  |  Seed {summary.seed}</color></size>";
                infoTxt.fontSize = 16f;
                infoTxt.alignment = TextAlignmentOptions.MidlineLeft;
                infoTxt.raycastTarget = false;

                string capturedId = summary.mapId;

                // PLAY Button
                GameObject playObj = new GameObject("Btn_PlayMap", typeof(RectTransform), typeof(Image), typeof(Button));
                playObj.transform.SetParent(row.transform, false);
                RectTransform playRect = playObj.GetComponent<RectTransform>();
                playRect.anchorMin = new Vector2(1f, 0.5f);
                playRect.anchorMax = new Vector2(1f, 0.5f);
                playRect.pivot = new Vector2(1f, 0.5f);
                playRect.anchoredPosition = new Vector2(-118f, 0f);
                playRect.sizeDelta = new Vector2(104f, 40f);

                GameObject playLblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                playLblObj.transform.SetParent(playObj.transform, false);
                RectTransform plRect = playLblObj.GetComponent<RectTransform>();
                plRect.anchorMin = Vector2.zero;
                plRect.anchorMax = Vector2.one;
                plRect.offsetMin = Vector2.zero;
                plRect.offsetMax = Vector2.zero;
                TextMeshProUGUI playTxt = playLblObj.GetComponent<TextMeshProUGUI>();
                playTxt.text = "<b>PLAY</b>";
                playTxt.fontSize = 15f;
                playTxt.alignment = TextAlignmentOptions.Center;
                playTxt.raycastTarget = false;

                Button playBtn = playObj.GetComponent<Button>();
                playBtn.onClick.AddListener(() => LaunchSavedMap(capturedId));
                MedievalUITheme.ApplyIronButton(playBtn, playTxt, primaryAccent: true);

                // DELETE Button
                GameObject delObj = new GameObject("Btn_DeleteMap", typeof(RectTransform), typeof(Image), typeof(Button));
                delObj.transform.SetParent(row.transform, false);
                RectTransform delRect = delObj.GetComponent<RectTransform>();
                delRect.anchorMin = new Vector2(1f, 0.5f);
                delRect.anchorMax = new Vector2(1f, 0.5f);
                delRect.pivot = new Vector2(1f, 0.5f);
                delRect.anchoredPosition = new Vector2(-12f, 0f);
                delRect.sizeDelta = new Vector2(96f, 40f);

                GameObject delLblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                delLblObj.transform.SetParent(delObj.transform, false);
                RectTransform dlRect = delLblObj.GetComponent<RectTransform>();
                dlRect.anchorMin = Vector2.zero;
                dlRect.anchorMax = Vector2.one;
                dlRect.offsetMin = Vector2.zero;
                dlRect.offsetMax = Vector2.zero;
                TextMeshProUGUI delTxt = delLblObj.GetComponent<TextMeshProUGUI>();
                delTxt.text = "<b>DELETE</b>";
                delTxt.fontSize = 14.5f;
                delTxt.alignment = TextAlignmentOptions.Center;
                delTxt.raycastTarget = false;

                Button delBtn = delObj.GetComponent<Button>();
                delBtn.onClick.AddListener(() =>
                {
                    SavedMapLibrary.DeleteMap(capturedId);
                    RefreshSavedMapsList();
                });
                MedievalUITheme.ApplyIronButton(delBtn, delTxt, destructiveAccent: true);
            }
        }

        private void LaunchSavedMap(string mapId)
        {
            WorldMapBlueprint bp = SavedMapLibrary.LoadMap(mapId);
            if (bp == null)
            {
                Debug.LogWarning($"[MainMenuUI] Failed to load saved map '{mapId}'.");
                RefreshSavedMapsList();
                return;
            }

            Faction p1 = ResolveValidatedFaction(p1FactionDropdown, _lastValidP1FactionIndex, Faction.Haven);
            Faction p2 = ResolveValidatedFaction(p2FactionDropdown, _lastValidP2FactionIndex, Faction.Necropolis);
            bool isHard = difficultyDropdown != null && difficultyDropdown.value == 1;

            var gdm = GameDataManager.GetOrCreateInstance();
            gdm.ResetToNewGame(bp.sizeTier, bp.templateType, bp.seed, p1, p2, GameDataManager.GameMode.Hotseat, isHard, customBlueprint: bp);

            Debug.Log($"[MainMenuUI] Launching Saved Map '{bp.mapName}' ({bp.width}x{bp.height}, {bp.templateType}) as {p1} vs {p2}.");
            SceneManager.LoadScene("WorldMapScene");
        }

        private void StyleMultiplayerParchmentPanel()
        {
            if (multiplayerPanel == null) return;

            // Disable any conflicting LayoutGroup on panel root (Guard 2)
            LayoutGroup rootLg = multiplayerPanel.GetComponent<LayoutGroup>();
            if (rootLg != null) rootLg.enabled = false;

            PlaceCentered(multiplayerPanel.GetComponent<RectTransform>(), Vector2.zero, new Vector2(780f, 560f));
            MedievalUITheme.ApplyParchmentModalBackdrop(multiplayerPanel);
            StyleParchmentHeader(multiplayerPanel, "ONLINE & LAN MULTIPLAYER", titleY: 222f, dividerY: 186f, dividerWidth: 620f);

            // Row 2: Host Game primary button (Y = +122, height 56 -> [+94..+150])
            if (btnHost != null)
            {
                btnHost.transform.SetParent(multiplayerPanel.transform, false);
                PlaceCentered(btnHost.GetComponent<RectTransform>(), new Vector2(0f, 122f), new Vector2(580f, 56f));
            }

            // Row 3: Clean horizontal Host IP Address row (Y = +36, height 48 -> [+12..+60], 34 px clear below Host)
            TextMeshProUGUI ipLabel = FindDirectLabel(multiplayerPanel, "LblIp", "Host IP");
            if (ipLabel == null)
            {
                GameObject lblObj = new GameObject("LblIp", typeof(RectTransform), typeof(TextMeshProUGUI));
                lblObj.transform.SetParent(multiplayerPanel.transform, false);
                ipLabel = lblObj.GetComponent<TextMeshProUGUI>();
            }
            else
            {
                ipLabel.transform.SetParent(multiplayerPanel.transform, false);
            }
            StyleParchmentLabel(ipLabel, "Host IP Address:", new Vector2(-175f, 36f), new Vector2(230f, 48f));

            if (inputJoinIp == null)
            {
                inputJoinIp = multiplayerPanel.GetComponentInChildren<TMP_InputField>(true);
            }
            if (inputJoinIp != null)
            {
                inputJoinIp.transform.SetParent(multiplayerPanel.transform, false);
                PlaceCentered(inputJoinIp.GetComponent<RectTransform>(), new Vector2(122f, 36f), new Vector2(336f, 48f));
                MedievalUITheme.StyleParchmentInputField(inputJoinIp);
                if (string.IsNullOrWhiteSpace(inputJoinIp.text))
                {
                    inputJoinIp.text = PlayerPrefs.GetString("LastMultiplayerIp", "127.0.0.1");
                }
            }

            // Remove any obsolete DynamicIpContainer wrapper left empty after flattening
            Transform dynContainer = multiplayerPanel.transform.Find("DynamicIpContainer");
            if (dynContainer != null)
            {
                Destroy(dynContainer.gameObject);
            }

            // Row 4: Join Game button (Y = -44, height 56 -> [-72..-16], 28 px clear below IP row)
            if (btnJoin != null)
            {
                btnJoin.transform.SetParent(multiplayerPanel.transform, false);
                PlaceCentered(btnJoin.GetComponent<RectTransform>(), new Vector2(0f, -44f), new Vector2(580f, 56f));
            }

            // Row 5: Inset Parchment LAN IP info strip (Y = -124, height 44 -> [-146..-102], 30 px clear below Join)
            EnsureLanIpHintStrip();

            // Row 6: Back to Menu button (Y = -210, height 52 -> [-236..-184], 38 px clear below LAN IP strip)
            if (btnBackMulti != null)
            {
                btnBackMulti.transform.SetParent(multiplayerPanel.transform, false);
                PlaceCentered(btnBackMulti.GetComponent<RectTransform>(), new Vector2(0f, -210f), new Vector2(270f, 52f));
            }
        }

        private void EnsureLanIpHintStrip()
        {
            if (multiplayerPanel == null) return;

            string localIp = "127.0.0.1";
            try
            {
                foreach (var netInterface in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (netInterface.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up &&
                        (netInterface.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Wireless80211 ||
                         netInterface.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Ethernet))
                    {
                        var ipProps = netInterface.GetIPProperties();
                        foreach (var addr in ipProps.UnicastAddresses)
                        {
                            if (addr.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork &&
                                !addr.Address.ToString().StartsWith("127.") &&
                                !addr.Address.ToString().StartsWith("169.254."))
                            {
                                localIp = addr.Address.ToString();
                                break;
                            }
                        }
                        if (localIp != "127.0.0.1") break;
                    }
                }
            }
            catch { }

            Transform boxTrans = multiplayerPanel.transform.Find("LanIpHintBox");
            GameObject boxObj = boxTrans != null
                ? boxTrans.gameObject
                : new GameObject("LanIpHintBox", typeof(RectTransform), typeof(Image));
            boxObj.transform.SetParent(multiplayerPanel.transform, false);
            PlaceCentered(boxObj.GetComponent<RectTransform>(), new Vector2(0f, -124f), new Vector2(580f, 44f));

            Image boxImg = boxObj.GetComponent<Image>() ?? boxObj.AddComponent<Image>();
            MedievalUITheme.StyleParchmentInsetBox(boxImg);
            boxImg.raycastTarget = false;

            Transform oldHint = multiplayerPanel.transform.Find("LanIpHint");
            if (oldHint != null && oldHint.parent == multiplayerPanel.transform)
            {
                oldHint.SetParent(boxObj.transform, false);
            }

            Transform hintTrans = boxObj.transform.Find("LanIpHint");
            GameObject hintObj = hintTrans != null
                ? hintTrans.gameObject
                : new GameObject("LanIpHint", typeof(RectTransform), typeof(TextMeshProUGUI));
            hintObj.transform.SetParent(boxObj.transform, false);
            StretchFull(hintObj.GetComponent<RectTransform>());

            TextMeshProUGUI hintText = hintObj.GetComponent<TextMeshProUGUI>() ?? hintObj.AddComponent<TextMeshProUGUI>();
            hintText.text = $"<color=#3B2A1A><b>Your LAN IP (if Host):</b></color>  <color=#6B1D18><b>{localIp}</b></color>";
            hintText.fontSize = 17f;
            hintText.alignment = TextAlignmentOptions.Center;
            hintText.color = new Color(0.137f, 0.102f, 0.071f, 1f);
            hintText.raycastTarget = false;
        }

        private static TextMeshProUGUI FindDirectLabel(GameObject panel, string exactName, string fallbackContains)
        {
            if (panel == null) return null;
            Transform exact = panel.transform.Find(exactName);
            if (exact != null)
            {
                var exactTxt = exact.GetComponent<TextMeshProUGUI>();
                if (exactTxt != null) return exactTxt;
            }

            var allTexts = panel.GetComponentsInChildren<TextMeshProUGUI>(true);
            for (int i = 0; i < allTexts.Length; i++)
            {
                var t = allTexts[i];
                if (t == null || t.GetComponentInParent<Button>() != null || t.GetComponentInParent<TMP_Dropdown>() != null || t.GetComponentInParent<TMP_InputField>() != null)
                {
                    continue;
                }
                if (t.gameObject.name == "Title" || t.gameObject.name == "LanIpHint") continue;
                if (!string.IsNullOrEmpty(fallbackContains) && !string.IsNullOrEmpty(t.text) &&
                    t.text.IndexOf(fallbackContains, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return t;
                }
            }
            return null;
        }

        private void StyleTopLeftTitleCrest(Transform canvasTransform)
        {
            Transform headerTrans = canvasTransform.Find("HeaderTitle");
            GameObject headerObj = headerTrans != null
                ? headerTrans.gameObject
                : new GameObject("HeaderTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
            headerObj.transform.SetParent(canvasTransform, false);

            RectTransform rt = headerObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(56f, -36f);
            rt.sizeDelta = new Vector2(820f, 130f);

            TextMeshProUGUI txt = headerObj.GetComponent<TextMeshProUGUI>() ?? headerObj.AddComponent<TextMeshProUGUI>();
            txt.alignment = TextAlignmentOptions.TopLeft;
            txt.fontSize = 44f;
            txt.fontStyle = FontStyles.Bold;
            txt.enableVertexGradient = true;
            txt.colorGradient = new VertexGradient(
                new Color(1.00f, 0.94f, 0.68f, 1f),
                new Color(0.98f, 0.88f, 0.52f, 1f),
                new Color(0.74f, 0.52f, 0.20f, 1f),
                new Color(0.68f, 0.46f, 0.16f, 1f)
            );
            txt.color = Color.white;
            txt.text = "HEROES OF MIGHT & MAGIC V\n<size=38%><color=#EAD7A8>T R I B E S   O F   T H E   E A S T   E X T E N S I O N</color></size>";
            txt.raycastTarget = false;

            Outline outline = headerObj.GetComponent<Outline>() ?? headerObj.AddComponent<Outline>();
            outline.effectColor = new Color(0.08f, 0.05f, 0.02f, 0.95f);
            outline.effectDistance = new Vector2(2.2f, -2.2f);

            Shadow shadow = headerObj.GetComponent<Shadow>() ?? headerObj.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.03f, 0.02f, 0.01f, 0.85f);
            shadow.effectDistance = new Vector2(4f, -5f);
        }

        private void BuildBottomRightVersionLabel(Transform canvasTransform)
        {
            Transform verTrans = canvasTransform.Find("VersionLabel");
            GameObject verObj = verTrans != null
                ? verTrans.gameObject
                : new GameObject("VersionLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
            verObj.transform.SetParent(canvasTransform, false);

            RectTransform rt = verObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-36f, 20f);
            rt.sizeDelta = new Vector2(260f, 28f);

            TextMeshProUGUI txt = verObj.GetComponent<TextMeshProUGUI>() ?? verObj.AddComponent<TextMeshProUGUI>();
            string ver = string.IsNullOrEmpty(Application.version) ? "1.0.0" : Application.version;
            txt.text = $"<i>Version {ver}</i>";
            txt.fontSize = 15f;
            txt.alignment = TextAlignmentOptions.BottomRight;
            txt.color = new Color(0.88f, 0.80f, 0.65f, 0.78f);
            txt.raycastTarget = false;

            Shadow shadow = verObj.GetComponent<Shadow>() ?? verObj.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
        }

        private void StyleMainParchmentMenu()
        {
            if (mainPanel == null) return;

            // Dock compactly in Bottom-Left keeping center diorama unobstructed
            RectTransform mpRect = mainPanel.GetComponent<RectTransform>();
            mpRect.anchorMin = new Vector2(0f, 0f);
            mpRect.anchorMax = new Vector2(0f, 0f);
            mpRect.pivot = new Vector2(0f, 0f);
            mpRect.anchoredPosition = new Vector2(56f, 44f);
            mpRect.sizeDelta = new Vector2(390f, 514f);

            Image mpImg = mainPanel.GetComponent<Image>();
            MedievalUITheme.ApplyParchmentPanel(mpImg, rolledScroll: true);

            if (!mainPanel.TryGetComponent<Shadow>(out Shadow mpShadow))
            {
                mpShadow = mainPanel.AddComponent<Shadow>();
            }
            mpShadow.effectColor = new Color(0.03f, 0.02f, 0.01f, 0.72f);
            mpShadow.effectDistance = new Vector2(6f, -8f);

            if (!mainPanel.TryGetComponent<VerticalLayoutGroup>(out VerticalLayoutGroup vLayout))
            {
                vLayout = mainPanel.AddComponent<VerticalLayoutGroup>();
            }
            vLayout.padding = new RectOffset(28, 28, 24, 24);
            vLayout.spacing = 4f;
            vLayout.childAlignment = TextAnchor.MiddleCenter;
            vLayout.childControlHeight = true;
            vLayout.childControlWidth = true;
            vLayout.childForceExpandHeight = false;
            vLayout.childForceExpandWidth = true;

            // Remove old dividers if re-initialized
            var toRemove = new List<GameObject>();
            foreach (Transform child in mainPanel.transform)
            {
                if (child.name == "OrnateDivider") toRemove.Add(child.gameObject);
            }
            for (int i = 0; i < toRemove.Count; i++) Destroy(toRemove[i]);

            EnsureBestiaryMenuButton();
            EnsureChallengesMenuButton();

            Button[] navButtons = { btnCampaign, btnMultiplayer, btnDuel, _btnChallenges, btnLoad, _btnBestiary, btnSettings, btnQuit };
            string[] navLabels =
            {
                "New Campaign (Hotseat)",
                "Online Multiplayer",
                "Quick Duel Arena",
                "Challenges",
                "Load Saved Game",
                "Bestiary",
                "Settings",
                "Exit Game"
            };

            int siblingCursor = 0;
            for (int i = 0; i < navButtons.Length; i++)
            {
                Button btn = navButtons[i];
                if (btn == null) continue;

                btn.transform.SetSiblingIndex(siblingCursor++);
                if (!btn.TryGetComponent<LayoutElement>(out LayoutElement le))
                {
                    le = btn.gameObject.AddComponent<LayoutElement>();
                }
                le.minHeight = 39f;
                le.preferredHeight = 39f;
                le.flexibleHeight = 0f;

                var lbl = btn.GetComponentInChildren<TextMeshProUGUI>(true);
                if (lbl != null)
                {
                    lbl.text = navLabels[i];
                    lbl.fontSize = 18f;
                    lbl.alignment = TextAlignmentOptions.Center;
                }

                MedievalUITheme.ApplyScrollButton(btn, lbl, isDestructive: btn == btnQuit);

                if (i < navButtons.Length - 1)
                {
                    GameObject div = MedievalUITheme.CreateOrnateDivider(mainPanel.transform, 8f);
                    div.transform.SetSiblingIndex(siblingCursor++);
                }
            }
        }

        private void EnsureBestiaryMenuButton()
        {
            if (mainPanel == null) return;

            if (_btnBestiary == null)
            {
                Transform existing = mainPanel.transform.Find("BtnBestiary");
                if (existing != null)
                {
                    existing.TryGetComponent<Button>(out _btnBestiary);
                }
            }

            if (_btnBestiary == null)
            {
                GameObject btnObj = new GameObject("BtnBestiary", typeof(RectTransform), typeof(Image), typeof(Button));
                btnObj.transform.SetParent(mainPanel.transform, false);
                RectTransform bRect = btnObj.GetComponent<RectTransform>();
                bRect.sizeDelta = new Vector2(334f, 42f);
                bRect.localScale = Vector3.one;

                GameObject lblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                lblObj.transform.SetParent(btnObj.transform, false);
                RectTransform lRect = lblObj.GetComponent<RectTransform>();
                lRect.anchorMin = Vector2.zero;
                lRect.anchorMax = Vector2.one;
                lRect.offsetMin = Vector2.zero;
                lRect.offsetMax = Vector2.zero;
                lRect.localScale = Vector3.one;

                TextMeshProUGUI lbl = lblObj.GetComponent<TextMeshProUGUI>();
                lbl.text = "Bestiary";
                lbl.fontSize = 18f;
                lbl.alignment = TextAlignmentOptions.Center;
                lbl.raycastTarget = false;

                _btnBestiary = btnObj.GetComponent<Button>();
            }

            if (_btnBestiary != null)
            {
                _btnBestiary.onClick.RemoveAllListeners();
                _btnBestiary.onClick.AddListener(ShowBestiaryPanel);
            }
        }

        private void EnsureChallengesMenuButton()
        {
            if (mainPanel == null) return;

            if (_btnChallenges == null)
            {
                Transform existing = mainPanel.transform.Find("BtnChallenges");
                if (existing != null)
                {
                    existing.TryGetComponent<Button>(out _btnChallenges);
                }
            }

            if (_btnChallenges == null)
            {
                GameObject btnObj = new GameObject("BtnChallenges", typeof(RectTransform), typeof(Image), typeof(Button));
                btnObj.transform.SetParent(mainPanel.transform, false);
                RectTransform bRect = btnObj.GetComponent<RectTransform>();
                bRect.sizeDelta = new Vector2(334f, 39f);
                bRect.localScale = Vector3.one;

                GameObject lblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                lblObj.transform.SetParent(btnObj.transform, false);
                RectTransform lRect = lblObj.GetComponent<RectTransform>();
                lRect.anchorMin = Vector2.zero;
                lRect.anchorMax = Vector2.one;
                lRect.offsetMin = Vector2.zero;
                lRect.offsetMax = Vector2.zero;
                lRect.localScale = Vector3.one;

                TextMeshProUGUI lbl = lblObj.GetComponent<TextMeshProUGUI>();
                lbl.text = "Challenges";
                lbl.fontSize = 18f;
                lbl.alignment = TextAlignmentOptions.Center;
                lbl.raycastTarget = false;

                _btnChallenges = btnObj.GetComponent<Button>();
            }

            if (_btnChallenges != null)
            {
                _btnChallenges.onClick.RemoveAllListeners();
                _btnChallenges.onClick.AddListener(ShowChallengesPanel);
            }
        }

        private void StyleSubPanel(GameObject panel, string headerTitle)
        {
            if (panel == null) return;
            Image panelImg = panel.GetComponent<Image>();
            MedievalUITheme.ApplyIronPanel(panelImg);

            Shadow panelShadow = panel.GetComponent<Shadow>() ?? panel.AddComponent<Shadow>();
            panelShadow.effectColor = new Color(0f, 0f, 0f, 0.78f);
            panelShadow.effectDistance = new Vector2(8f, -10f);

            var texts = panel.GetComponentsInChildren<TextMeshProUGUI>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                var t = texts[i];
                if (t.GetComponentInParent<Button>() != null) continue;
                if (t.GetComponentInParent<TMP_Dropdown>() != null) continue;
                if (t.GetComponentInParent<TMP_InputField>() != null) continue;

                if (t.gameObject.name == "Title")
                {
                    t.text = $"<b>{headerTitle}</b>";
                    t.color = MedievalUITheme.GoldHighlight;
                    t.fontSize = 29f;

                    // Place ornate bronze divider beneath title if missing
                    if (panel.transform.Find("HeaderDivider") == null)
                    {
                        GameObject div = new GameObject("HeaderDivider", typeof(RectTransform), typeof(Image));
                        div.transform.SetParent(panel.transform, false);
                        RectTransform tRect = t.GetComponent<RectTransform>();
                        RectTransform dRect = div.GetComponent<RectTransform>();
                        dRect.anchorMin = tRect.anchorMin;
                        dRect.anchorMax = tRect.anchorMax;
                        dRect.anchoredPosition = tRect.anchoredPosition + new Vector2(0f, -32f);
                        dRect.sizeDelta = new Vector2(Mathf.Min(640f, tRect.sizeDelta.x), 10f);
                        Image dImg = div.GetComponent<Image>();
                        dImg.sprite = MedievalUITheme.OrnateDividerSprite;
                        dImg.raycastTarget = false;
                    }
                }
                else
                {
                    t.color = MedievalUITheme.IvoryLight;
                }
            }
        }

        private void WrapTextInWell(TextMeshProUGUI txt)
        {
            if (txt == null) return;
            txt.color = MedievalUITheme.IvoryLight;

            Transform parent = txt.transform.parent;
            if (parent == null) return;
            string bgName = txt.gameObject.name + "_WellBg";
            if (parent.Find(bgName) != null) return;

            GameObject well = new GameObject(bgName, typeof(RectTransform), typeof(Image));
            well.transform.SetParent(parent, false);
            well.transform.SetSiblingIndex(txt.transform.GetSiblingIndex());

            RectTransform src = txt.GetComponent<RectTransform>();
            RectTransform dst = well.GetComponent<RectTransform>();
            dst.anchorMin = src.anchorMin;
            dst.anchorMax = src.anchorMax;
            dst.pivot = src.pivot;
            dst.anchoredPosition = src.anchoredPosition;
            dst.sizeDelta = src.sizeDelta + new Vector2(28f, 22f);

            Image img = well.GetComponent<Image>();
            MedievalUITheme.ApplyInnerWell(img);
            img.raycastTarget = false;
        }

        private void StyleToggleControl(Toggle toggle)
        {
            if (toggle == null) return;
            var txt = toggle.GetComponentInChildren<TextMeshProUGUI>(true);
            if (txt != null)
            {
                txt.color = MedievalUITheme.IvoryLight;
            }
            if (toggle.targetGraphic == null)
            {
                GameObject box = new GameObject("CheckBox", typeof(RectTransform), typeof(Image));
                box.transform.SetParent(toggle.transform, false);
                RectTransform brt = box.GetComponent<RectTransform>();
                brt.anchorMin = new Vector2(0f, 0.5f);
                brt.anchorMax = new Vector2(0f, 0.5f);
                brt.anchoredPosition = new Vector2(20f, 0f);
                brt.sizeDelta = new Vector2(28f, 28f);
                Image boxImg = box.GetComponent<Image>();
                MedievalUITheme.ApplyInnerWell(boxImg);
                toggle.targetGraphic = boxImg;

                GameObject mark = new GameObject("Checkmark", typeof(RectTransform), typeof(Image));
                mark.transform.SetParent(box.transform, false);
                RectTransform mrt = mark.GetComponent<RectTransform>();
                mrt.anchorMin = new Vector2(0.12f, 0.12f);
                mrt.anchorMax = new Vector2(0.88f, 0.88f);
                mrt.offsetMin = Vector2.zero;
                mrt.offsetMax = Vector2.zero;
                Image markImg = mark.GetComponent<Image>();
                markImg.sprite = MedievalUITheme.IconCheck;
                markImg.preserveAspect = true;
                toggle.graphic = markImg;

                if (txt != null)
                {
                    txt.GetComponent<RectTransform>().anchoredPosition = new Vector2(45f, 0f);
                }
            }
        }

        private void StyleActionButton(Button btn, string cleanText, bool primary = false, bool destructive = false)
        {
            if (btn == null) return;
            var lbl = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (lbl != null && !string.IsNullOrEmpty(cleanText))
            {
                lbl.text = $"<b>{cleanText}</b>";
                lbl.fontSize = 18f;
            }
            MedievalUITheme.ApplyIronButton(btn, lbl, primaryAccent: primary, destructiveAccent: destructive);
        }

        private static void StretchFull(RectTransform rect)
        {
            if (rect == null) return;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.anchoredPosition = Vector2.zero;
        }
        #endregion

        private void EnsureEventSystem()
        {
            var es = FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>();
            if (es == null)
            {
                var esObj = new GameObject("EventSystem");
                es = esObj.AddComponent<UnityEngine.EventSystems.EventSystem>();
            }

            var standalone = es.GetComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            if (standalone != null)
            {
                Destroy(standalone);
            }

            var newModule = es.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            if (newModule == null)
            {
                es.gameObject.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            }
        }

        private void BindAllButtons()
        {
            if (btnCampaign != null) { btnCampaign.onClick.RemoveAllListeners(); btnCampaign.onClick.AddListener(ShowGameSetupPanel); }
            if (btnMultiplayer != null) { btnMultiplayer.onClick.RemoveAllListeners(); btnMultiplayer.onClick.AddListener(ShowMultiplayerPanel); }
            if (btnDuel != null) { btnDuel.onClick.RemoveAllListeners(); btnDuel.onClick.AddListener(ShowDuelSetupPanel); }
            if (btnLoad != null) { btnLoad.onClick.RemoveAllListeners(); btnLoad.onClick.AddListener(ShowLoadGamePanel); }
            if (btnSettings != null) { btnSettings.onClick.RemoveAllListeners(); btnSettings.onClick.AddListener(ShowSettingsPanel); }
            if (btnQuit != null) { btnQuit.onClick.RemoveAllListeners(); btnQuit.onClick.AddListener(QuitGame); }

            if (btnStartGame != null) { btnStartGame.onClick.RemoveAllListeners(); btnStartGame.onClick.AddListener(StartNewGame); }
            if (btnBackSetup != null) { btnBackSetup.onClick.RemoveAllListeners(); btnBackSetup.onClick.AddListener(ShowMainPanel); }
            if (btnRndSeed != null) { btnRndSeed.onClick.RemoveAllListeners(); btnRndSeed.onClick.AddListener(RandomizeSeed); }

            if (btnBackLoad != null) { btnBackLoad.onClick.RemoveAllListeners(); btnBackLoad.onClick.AddListener(ShowMainPanel); }
            if (loadSelectedSaveButton != null) { loadSelectedSaveButton.onClick.RemoveAllListeners(); loadSelectedSaveButton.onClick.AddListener(LoadSelectedSave); }
            if (deleteSelectedSaveButton != null) { deleteSelectedSaveButton.onClick.RemoveAllListeners(); deleteSelectedSaveButton.onClick.AddListener(DeleteSelectedSave); }

            if (btnStartDuel != null) { btnStartDuel.onClick.RemoveAllListeners(); btnStartDuel.onClick.AddListener(StartQuickDuel); }
            if (btnBackDuel != null) { btnBackDuel.onClick.RemoveAllListeners(); btnBackDuel.onClick.AddListener(ShowMainPanel); }

            if (multiplayerPanel != null)
            {
                var btns = multiplayerPanel.GetComponentsInChildren<Button>(true);
                if (btnHost == null) btnHost = Array.Find(btns, b => b != null && b.name.Contains("Host"));
                if (btnJoin == null) btnJoin = Array.Find(btns, b => b != null && b.name.Contains("Join"));
                if (inputJoinIp == null) inputJoinIp = multiplayerPanel.GetComponentInChildren<TMP_InputField>(true);
            }

            if (btnHost != null) { btnHost.onClick.RemoveAllListeners(); btnHost.onClick.AddListener(StartHostGame); }
            if (btnJoin != null) { btnJoin.onClick.RemoveAllListeners(); btnJoin.onClick.AddListener(StartJoinGame); }
            if (btnBackMulti != null) { btnBackMulti.onClick.RemoveAllListeners(); btnBackMulti.onClick.AddListener(ShowMainPanel); }
            if (btnBackSet != null) { btnBackSet.onClick.RemoveAllListeners(); btnBackSet.onClick.AddListener(ShowMainPanel); }
        }

        public void StartHostGame()
        {
            try
            {
                WorldMapSizeTier sizeTier = ResolveSelectedSizeTier();
                WorldMapTemplateType template = ResolveSelectedTemplate();

                Faction p1 = ResolveValidatedFaction(p1FactionDropdown, _lastValidP1FactionIndex, Faction.Haven);
                Faction p2 = ResolveValidatedFaction(p2FactionDropdown, _lastValidP2FactionIndex, Faction.Necropolis);

                int seed = 12345;
                if (seedInputField != null && int.TryParse(seedInputField.text, out int parsedSeed))
                {
                    seed = parsedSeed;
                }

                bool isHard = difficultyDropdown != null && difficultyDropdown.value == 1;

                var gdm = GameDataManager.GetOrCreateInstance();
                gdm.ResetToNewGame(sizeTier, template, seed, p1, p2, GameDataManager.GameMode.OnlineLan, isHard);

                Network.GameNetManager.GetOrCreateInstance().StartHostMode(7777);
                Debug.Log($"[MainMenuUI] Starting Multiplayer HOST ({sizeTier}, {template}) on port 7777 -> Loading WorldMapScene");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[MainMenuUI] Error launching Host: {ex.Message}");
            }

            SceneManager.LoadScene("WorldMapScene");
        }

        public void StartJoinGame()
        {
            try
            {
                WorldMapSizeTier sizeTier = ResolveSelectedSizeTier();
                WorldMapTemplateType template = ResolveSelectedTemplate();

                Faction p1 = ResolveValidatedFaction(p1FactionDropdown, _lastValidP1FactionIndex, Faction.Haven);
                Faction p2 = ResolveValidatedFaction(p2FactionDropdown, _lastValidP2FactionIndex, Faction.Necropolis);

                int seed = 12345;
                if (seedInputField != null && int.TryParse(seedInputField.text, out int parsedSeed))
                {
                    seed = parsedSeed;
                }

                bool isHard = difficultyDropdown != null && difficultyDropdown.value == 1;

                string ip = (inputJoinIp != null && !string.IsNullOrWhiteSpace(inputJoinIp.text))
                    ? inputJoinIp.text.Trim()
                    : PlayerPrefs.GetString("LastMultiplayerIp", "127.0.0.1");
                if (string.IsNullOrWhiteSpace(ip)) ip = "127.0.0.1";

                var gdm = GameDataManager.GetOrCreateInstance();
                gdm.ResetToNewGame(sizeTier, template, seed, p1, p2, GameDataManager.GameMode.OnlineLan, isHard);

                Network.GameNetManager.GetOrCreateInstance().StartClientMode(ip, 7777);
                Debug.Log($"[MainMenuUI] Starting Multiplayer CLIENT to {ip}:7777 -> Loading WorldMapScene");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[MainMenuUI] Error launching Client: {ex.Message}");
            }

            SceneManager.LoadScene("WorldMapScene");
        }

        #region Navigation
        public void ShowMainPanel()
        {
            HideAllPanels();
            if (mainPanel != null) mainPanel.SetActive(true);
        }

        public void ShowGameSetupPanel()
        {
            HideAllPanels();
            if (gameSetupPanel != null) gameSetupPanel.SetActive(true);
            UpdateMapSetupPreview();
        }

        public void ShowLoadGamePanel()
        {
            HideAllPanels();
            if (loadGamePanel != null) loadGamePanel.SetActive(true);
            RefreshSaveList();
        }

        public void ShowDuelSetupPanel()
        {
            HideAllPanels();
            if (duelSetupPanel != null) duelSetupPanel.SetActive(true);
            UpdateDuelPreview();
        }

        public void ShowMultiplayerPanel()
        {
            HideAllPanels();
            if (multiplayerPanel != null)
            {
                multiplayerPanel.SetActive(true);
                EnsureMultiplayerUIElements();
            }
        }

        private void EnsureMultiplayerUIElements()
        {
            if (multiplayerPanel == null) return;

            var existingInput = inputJoinIp != null ? inputJoinIp : multiplayerPanel.GetComponentInChildren<TMP_InputField>(true);
            if (existingInput != null)
            {
                inputJoinIp = existingInput;
            }
            else
            {
                string savedIp = PlayerPrefs.GetString("LastMultiplayerIp", "127.0.0.1");

                GameObject inputObj = new GameObject("InputJoinIp");
                inputObj.transform.SetParent(multiplayerPanel.transform, false);
                inputObj.AddComponent<RectTransform>();
                var iImg = inputObj.AddComponent<Image>();

                GameObject textAreaObj = new GameObject("TextArea");
                textAreaObj.transform.SetParent(inputObj.transform, false);
                var textAreaRect = textAreaObj.AddComponent<RectTransform>();
                textAreaRect.anchorMin = Vector2.zero;
                textAreaRect.anchorMax = Vector2.one;
                textAreaRect.offsetMin = new Vector2(12, 4);
                textAreaRect.offsetMax = new Vector2(-12, -4);
                textAreaObj.AddComponent<RectMask2D>();

                GameObject placeholderObj = new GameObject("Placeholder");
                placeholderObj.transform.SetParent(textAreaObj.transform, false);
                var phRect = placeholderObj.AddComponent<RectTransform>();
                phRect.anchorMin = Vector2.zero;
                phRect.anchorMax = Vector2.one;
                phRect.sizeDelta = Vector2.zero;
                var phText = placeholderObj.AddComponent<TextMeshProUGUI>();
                phText.text = "e.g. 192.168.1.5";
                phText.fontSize = 18;
                phText.alignment = TextAlignmentOptions.MidlineLeft;

                GameObject textObj = new GameObject("Text");
                textObj.transform.SetParent(textAreaObj.transform, false);
                var tRect = textObj.AddComponent<RectTransform>();
                tRect.anchorMin = Vector2.zero;
                tRect.anchorMax = Vector2.one;
                tRect.sizeDelta = Vector2.zero;
                var tText = textObj.AddComponent<TextMeshProUGUI>();
                tText.fontSize = 19;
                tText.alignment = TextAlignmentOptions.MidlineLeft;

                var inputField = inputObj.AddComponent<TMP_InputField>();
                inputField.textViewport = textAreaRect;
                inputField.textComponent = tText;
                inputField.placeholder = phText;
                inputField.targetGraphic = iImg;
                inputField.text = savedIp;
                inputField.interactable = true;
                inputField.onValueChanged.AddListener((val) =>
                {
                    PlayerPrefs.SetString("LastMultiplayerIp", val.Trim());
                });

                inputJoinIp = inputField;
            }

            StyleMultiplayerParchmentPanel();
        }

        public void ShowBestiaryPanel()
        {
            HideAllPanels();
            BestiaryUI bestiary = BestiaryUI.GetOrCreateInstance();
            if (bestiary != null)
            {
                bestiary.Open(onClosed: ShowMainPanel);
            }
        }

        public void ShowChallengesPanel()
        {
            HideAllPanels();
            ChallengesUI challenges = ChallengesUI.GetOrCreateInstance();
            if (challenges != null)
            {
                challenges.Open(onClosed: ShowMainPanel);
            }
        }

        public void ShowSettingsPanel()
        {
            HideAllPanels();
            if (settingsPanel != null) settingsPanel.SetActive(true);
        }

        public void QuitGame()
        {
            Debug.Log("[MainMenuUI] Quitting application...");
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        private void HideAllPanels()
        {
            if (mainPanel != null) mainPanel.SetActive(false);
            if (gameSetupPanel != null) gameSetupPanel.SetActive(false);
            if (loadGamePanel != null) loadGamePanel.SetActive(false);
            if (duelSetupPanel != null) duelSetupPanel.SetActive(false);
            if (multiplayerPanel != null) multiplayerPanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (_savedMapsPanel != null) _savedMapsPanel.SetActive(false);
        }
        #endregion

        #region Game Setup Logic
        private static readonly Faction[] MenuFactionChoices =
        {
            Faction.Haven,
            Faction.Necropolis,
            Faction.Inferno,
            Faction.Sylvan,
            Faction.Dungeon,
            Faction.Academy,
            Faction.Fortress,
            Faction.Stronghold
        };

        private static bool IsFactionImplemented(Faction faction)
        {
            return TownBuildingDatabase.IsPlayableFaction(faction);
        }

        private static Faction ResolveValidatedFaction(TMP_Dropdown dd, int lastValidIdx, Faction fallback)
        {
            if (dd != null && dd.value >= 0 && dd.value < MenuFactionChoices.Length && IsFactionImplemented(MenuFactionChoices[dd.value]))
            {
                return MenuFactionChoices[dd.value];
            }
            if (lastValidIdx >= 0 && lastValidIdx < MenuFactionChoices.Length && IsFactionImplemented(MenuFactionChoices[lastValidIdx]))
            {
                return MenuFactionChoices[lastValidIdx];
            }
            return fallback;
        }

        private static readonly WorldMapSizeTier[] AllMapSizeTiers =
        {
            WorldMapSizeTier.Tiny,
            WorldMapSizeTier.Small,
            WorldMapSizeTier.Medium,
            WorldMapSizeTier.Large,
            WorldMapSizeTier.ExtraLarge,
            WorldMapSizeTier.Huge,
            WorldMapSizeTier.Impossible
        };

        private WorldMapSizeTier ResolveSelectedSizeTier()
        {
            int idx = mapSizeDropdown != null ? mapSizeDropdown.value : _lastValidMapSizeIndex;
            if (idx >= 0 && idx < AllMapSizeTiers.Length && WorldZoneGraphGenerator.IsSizeTierUnlockedV1(AllMapSizeTiers[idx]))
            {
                return AllMapSizeTiers[idx];
            }
            if (_lastValidMapSizeIndex >= 0 && _lastValidMapSizeIndex < AllMapSizeTiers.Length &&
                WorldZoneGraphGenerator.IsSizeTierUnlockedV1(AllMapSizeTiers[_lastValidMapSizeIndex]))
            {
                return AllMapSizeTiers[_lastValidMapSizeIndex];
            }
            return WorldMapSizeTier.Small;
        }

        private WorldMapTemplateType ResolveSelectedTemplate()
        {
            if (_mapTemplateDropdown != null && _mapTemplateDropdown.value == 1)
            {
                return WorldMapTemplateType.FreeRoam;
            }
            return WorldMapTemplateType.BorderedLands;
        }

        private void OnMapSizeDropdownChanged(int selectedIndex)
        {
            if (selectedIndex < 0 || selectedIndex >= AllMapSizeTiers.Length) return;

            WorldMapSizeTier chosen = AllMapSizeTiers[selectedIndex];
            if (!WorldZoneGraphGenerator.IsSizeTierUnlockedV1(chosen))
            {
                if (mapSizeDropdown != null)
                {
                    mapSizeDropdown.SetValueWithoutNotify(_lastValidMapSizeIndex);
                    mapSizeDropdown.RefreshShownValue();
                }
                _mapSizeLockNotice = $"Note: {WorldZoneGraphGenerator.GetSizeTierShortLabel(chosen)} is locked in V1 [LOCKED].";
                UpdateMapSetupPreview();
                return;
            }

            _lastValidMapSizeIndex = selectedIndex;
            _mapSizeLockNotice = "";
            UpdateMapSetupPreview();
        }

        private void InitializeGameSetupDefaults()
        {
            EnsureMapTemplateControls();

            _lastValidMapSizeIndex = 1; // Small (S) - 96x96 default
            if (mapSizeDropdown != null)
            {
                mapSizeDropdown.ClearOptions();
                Color lockedTint = new Color(0.55f, 0.52f, 0.48f, 1f);
                var sizeOptions = new List<TMP_Dropdown.OptionData>
                {
                    new TMP_Dropdown.OptionData("Tiny (T) - 72x72 [5 Zones]"),
                    new TMP_Dropdown.OptionData("Small (S) - 96x96 [7 Zones]"),
                    new TMP_Dropdown.OptionData("Medium (M) - 136x136 [11 Zones]"),
                    new TMP_Dropdown.OptionData("Large (L) - 176x176 [15 Zones]"),
                    new TMP_Dropdown.OptionData("<color=#7A746C>Extra Large (XL) - 216x216 [LOCKED]</color>", MedievalUITheme.IconLock, lockedTint),
                    new TMP_Dropdown.OptionData("<color=#7A746C>Huge (H) - 256x256 [LOCKED]</color>", MedievalUITheme.IconLock, lockedTint),
                    new TMP_Dropdown.OptionData("<color=#7A746C>Impossible (I) - 320x320 [LOCKED]</color>", MedievalUITheme.IconLock, lockedTint)
                };
                mapSizeDropdown.AddOptions(sizeOptions);
                mapSizeDropdown.SetValueWithoutNotify(_lastValidMapSizeIndex);
                mapSizeDropdown.RefreshShownValue();
                mapSizeDropdown.onValueChanged.RemoveAllListeners();
                mapSizeDropdown.onValueChanged.AddListener(OnMapSizeDropdownChanged);
            }

            if (_mapTemplateDropdown != null)
            {
                _mapTemplateDropdown.ClearOptions();
                _mapTemplateDropdown.AddOptions(new List<string>
                {
                    "Bordered Lands (Guarded Chokepoint Passes)",
                    "Free Roam (Open Passes, Guarded Clusters)"
                });
                _mapTemplateDropdown.SetValueWithoutNotify(0);
                _mapTemplateDropdown.RefreshShownValue();
                _mapTemplateDropdown.onValueChanged.RemoveAllListeners();
                _mapTemplateDropdown.onValueChanged.AddListener(_ => UpdateMapSetupPreview());
            }

            var factionOptions = new List<TMP_Dropdown.OptionData>(MenuFactionChoices.Length);
            int havenIdx = 0;
            int necroIdx = 1;
            Color lockedFactionTint = new Color(0.55f, 0.52f, 0.48f, 1f);

            for (int i = 0; i < MenuFactionChoices.Length; i++)
            {
                Faction f = MenuFactionChoices[i];
                if (f == Faction.Haven) havenIdx = i;
                if (f == Faction.Necropolis) necroIdx = i;

                if (IsFactionImplemented(f))
                {
                    factionOptions.Add(new TMP_Dropdown.OptionData(f.ToString(), MedievalUITheme.GetFactionIcon(f), Color.white));
                }
                else
                {
                    factionOptions.Add(new TMP_Dropdown.OptionData($"<color=#7A746C>{f} [LOCKED]</color>", MedievalUITheme.IconLock, lockedFactionTint));
                }
            }

            _lastValidP1FactionIndex = havenIdx;
            _lastValidP2FactionIndex = necroIdx;

            if (p1FactionDropdown != null)
            {
                p1FactionDropdown.ClearOptions();
                p1FactionDropdown.AddOptions(factionOptions);
                p1FactionDropdown.SetValueWithoutNotify(_lastValidP1FactionIndex);
                p1FactionDropdown.RefreshShownValue();
                p1FactionDropdown.onValueChanged.RemoveAllListeners();
                p1FactionDropdown.onValueChanged.AddListener(idx => OnFactionDropdownChanged(p1FactionDropdown, idx, isPlayer1: true));
            }

            if (p2FactionDropdown != null)
            {
                p2FactionDropdown.ClearOptions();
                p2FactionDropdown.AddOptions(factionOptions);
                p2FactionDropdown.SetValueWithoutNotify(_lastValidP2FactionIndex);
                p2FactionDropdown.RefreshShownValue();
                p2FactionDropdown.onValueChanged.RemoveAllListeners();
                p2FactionDropdown.onValueChanged.AddListener(idx => OnFactionDropdownChanged(p2FactionDropdown, idx, isPlayer1: false));
            }

            if (seedInputField != null)
            {
                seedInputField.text = UnityEngine.Random.Range(10000, 999999).ToString();
            }

            if (difficultyDropdown != null)
            {
                difficultyDropdown.ClearOptions();
                difficultyDropdown.AddOptions(new List<string> { "Normal (2500g, 20 Res)", "Hard (1000g, 10 Res)" });
                difficultyDropdown.value = 0;
            }
        }

        private void OnFactionDropdownChanged(TMP_Dropdown dropdown, int selectedIndex, bool isPlayer1)
        {
            if (selectedIndex < 0 || selectedIndex >= MenuFactionChoices.Length) return;

            Faction chosen = MenuFactionChoices[selectedIndex];
            if (!IsFactionImplemented(chosen))
            {
                int revertIdx = isPlayer1 ? _lastValidP1FactionIndex : _lastValidP2FactionIndex;
                dropdown.SetValueWithoutNotify(revertIdx);
                dropdown.RefreshShownValue();
                _factionLockNotice = $"Note: {chosen} faction preset is not yet available [LOCKED].";
                UpdateMapSetupPreview();
                return;
            }

            if (isPlayer1) _lastValidP1FactionIndex = selectedIndex;
            else _lastValidP2FactionIndex = selectedIndex;
            _factionLockNotice = "";
            UpdateMapSetupPreview();
        }

        public void RandomizeSeed()
        {
            if (seedInputField != null)
            {
                seedInputField.text = UnityEngine.Random.Range(10000, 999999).ToString();
            }
        }

        public void UpdateMapSetupPreview()
        {
            if (mapDetailsText == null) return;
            WorldMapSizeTier tier = ResolveSelectedSizeTier();
            WorldMapTemplateType template = ResolveSelectedTemplate();
            int size = (int)tier;
            int zoneCount = tier == WorldMapSizeTier.Tiny ? 5 : (tier == WorldMapSizeTier.Small ? 7 : (tier == WorldMapSizeTier.Medium ? 11 : 15));
            string templateDesc = template == WorldMapTemplateType.BorderedLands
                ? "Mountain/Forest Zone Borders + Guarded Chokepoints"
                : "Wide Open Zone Passes + Guarded Resource & Relic Alcoves";

            string baseInfo = $"<color=#6B1D18><b>Map Scale:</b></color> <color=#231A12>{WorldZoneGraphGenerator.GetSizeTierShortLabel(tier)} ({size * size:N0} Tiles, {zoneCount} Land Zones)</color>\n" +
                              $"<color=#4A3319><b>Template:</b></color> <color=#231A12>{WorldZoneGraphGenerator.GetTemplateDisplayName(template)} - {templateDesc}</color>\n" +
                              $"<color=#4A3319><b>Homeland Guarantee:</b></color> <color=#231A12>Opposite-Corner Towns, Close Sawmill & Ore Pit, Guarded Clusters</color>";

            string notice = !string.IsNullOrEmpty(_mapSizeLockNotice) ? _mapSizeLockNotice : _factionLockNotice;
            if (!string.IsNullOrEmpty(notice))
            {
                mapDetailsText.text = $"{baseInfo}\n<color=#8C2626><b>{notice}</b></color>";
            }
            else
            {
                mapDetailsText.text = baseInfo;
            }
        }

        public void StartNewGame()
        {
            WorldMapSizeTier sizeTier = ResolveSelectedSizeTier();
            WorldMapTemplateType template = ResolveSelectedTemplate();

            // Guard 3: Defensively validate factions before launching
            Faction p1 = ResolveValidatedFaction(p1FactionDropdown, _lastValidP1FactionIndex, Faction.Haven);
            Faction p2 = ResolveValidatedFaction(p2FactionDropdown, _lastValidP2FactionIndex, Faction.Necropolis);

            int seed = 12345;
            if (seedInputField != null && int.TryParse(seedInputField.text, out int parsedSeed))
            {
                seed = parsedSeed;
            }

            bool isHard = difficultyDropdown != null && difficultyDropdown.value == 1;

            var gdm = GameDataManager.GetOrCreateInstance();
            gdm.ResetToNewGame(sizeTier, template, seed, p1, p2, GameDataManager.GameMode.Hotseat, isHard);

            Debug.Log($"[MainMenuUI] Launching New Game: {sizeTier} {template} ({p1} vs {p2}) Seed: {seed}");
            SceneManager.LoadScene("WorldMapScene");
        }
        #endregion

        #region Load Game Logic
        public void RefreshSaveList()
        {
            _selectedSaveFileName = "";
            if (loadSelectedSaveButton != null)
            {
                loadSelectedSaveButton.interactable = false;
                MedievalUITheme.ApplyIronButton(loadSelectedSaveButton, primaryAccent: true);
            }
            if (deleteSelectedSaveButton != null)
            {
                deleteSelectedSaveButton.interactable = false;
                MedievalUITheme.ApplyIronButton(deleteSelectedSaveButton, destructiveAccent: true);
            }
            if (selectedSaveDetailsText != null)
            {
                selectedSaveDetailsText.text = "<color=#4A3622><i>Select a saved chronicle on the left to inspect its timeline and commanders.</i></color>";
            }

            Transform listRoot = _saveListContentRoot != null ? _saveListContentRoot : saveListContainer;
            if (listRoot == null) return;

            var toDelete = new List<GameObject>();
            foreach (Transform child in listRoot)
            {
                if (noSavesText != null && child.gameObject == noSavesText.gameObject) continue;
                toDelete.Add(child.gameObject);
            }
            for (int i = 0; i < toDelete.Count; i++) Destroy(toDelete[i]);

            var saves = SaveSystem.GetAvailableSaves();
            if (noSavesText != null)
            {
                noSavesText.gameObject.SetActive(saves.Count == 0);
            }

            foreach (var save in saves)
            {
                GameObject entry;
                if (saveEntryPrefab != null)
                {
                    entry = Instantiate(saveEntryPrefab, listRoot);
                }
                else
                {
                    entry = new GameObject($"Save_{save.fileName}", typeof(RectTransform), typeof(LayoutElement), typeof(Image), typeof(Button));
                    entry.transform.SetParent(listRoot, false);
                    var eRect = entry.GetComponent<RectTransform>();
                    eRect.sizeDelta = new Vector2(468f, 52f);

                    var layout = entry.GetComponent<LayoutElement>();
                    layout.minHeight = 52f;
                    layout.preferredHeight = 52f;
                    layout.flexibleHeight = 0f;

                    var bgImg = entry.GetComponent<Image>();
                    bgImg.sprite = null;
                    bgImg.color = new Color(0.953f, 0.906f, 0.792f, 1f); // Warm parchment-cream card #F3E7CA

                    var outline = entry.AddComponent<Outline>();
                    outline.effectColor = MedievalUITheme.BronzeDark;
                    outline.effectDistance = new Vector2(1.4f, -1.4f);

                    var btn = entry.GetComponent<Button>();
                    var cb = btn.colors;
                    cb.normalColor = Color.white;
                    cb.highlightedColor = new Color(0.98f, 0.89f, 0.62f, 1f); // Warm gold hover
                    cb.pressedColor = new Color(0.88f, 0.78f, 0.52f, 1f);
                    cb.selectedColor = new Color(0.97f, 0.87f, 0.58f, 1f);
                    btn.colors = cb;

                    var textObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                    textObj.transform.SetParent(entry.transform, false);
                    var tRect = textObj.GetComponent<RectTransform>();
                    tRect.anchorMin = Vector2.zero;
                    tRect.anchorMax = Vector2.one;
                    tRect.offsetMin = new Vector2(14f, 4f);
                    tRect.offsetMax = new Vector2(-14f, -4f);

                    var txt = textObj.GetComponent<TextMeshProUGUI>();
                    txt.fontSize = 15.5f;
                    txt.color = new Color(0.137f, 0.102f, 0.071f, 1f); // Deep sepia ink #231A12
                    txt.alignment = TextAlignmentOptions.MidlineLeft;
                    txt.raycastTarget = false;
                }

                bool isQuick = (save.saveName == "QuickSave" || save.fileName == "QuickSave");
                string quickTag = isQuick ? " <color=#1F5F2A><b>[QUICK SAVE]</b></color>" : "";

                var textComp = entry.GetComponentInChildren<TextMeshProUGUI>();
                if (textComp != null)
                {
                    string safeName = MedievalUITheme.SanitizeAscii(save.saveName);
                    string safeTime = MedievalUITheme.SanitizeAscii(save.timestamp);
                    textComp.text = $"<color=#231A12><b>{safeName}</b></color>{quickTag}\n<size=78%><color=#4E3D2A>Day {save.day} (W{save.week}/M{save.month}) | {safeTime}</color></size>";
                }

                var buttonComp = entry.GetComponent<Button>();
                if (buttonComp != null)
                {
                    string fName = save.fileName;
                    var meta = save;
                    buttonComp.onClick.AddListener(() => SelectSave(fName, meta));
                }
            }
        }

        private void SelectSave(string fileName, SaveMetadata meta)
        {
            _selectedSaveFileName = fileName;
            if (loadSelectedSaveButton != null)
            {
                loadSelectedSaveButton.interactable = true;
                MedievalUITheme.ApplyIronButton(loadSelectedSaveButton, primaryAccent: true);
            }
            if (deleteSelectedSaveButton != null)
            {
                deleteSelectedSaveButton.interactable = true;
                MedievalUITheme.ApplyIronButton(deleteSelectedSaveButton, destructiveAccent: true);
            }

            if (selectedSaveDetailsText != null)
            {
                bool isQuick = (meta.saveName == "QuickSave" || meta.fileName == "QuickSave");
                string tag = isQuick ? " (Temporary Turn Save)" : " (Permanent)";

                selectedSaveDetailsText.text =
                    $"<color=#6B1D18><b>Chronicle:</b></color> <color=#231A12>{MedievalUITheme.SanitizeAscii(meta.saveName)}{tag}</color>\n" +
                    $"<color=#4A3319><b>Recorded:</b></color> <color=#231A12>{MedievalUITheme.SanitizeAscii(meta.timestamp)}</color>\n" +
                    $"<color=#4A3319><b>Mode:</b></color> <color=#231A12>{meta.gameMode}</color>\n" +
                    $"<color=#4A3319><b>Calendar:</b></color> <color=#231A12>Month {meta.month}, Week {meta.week}, Day {meta.day}</color>\n" +
                    $"<color=#4A3319><b>Player 1:</b></color> <color=#231A12>{MedievalUITheme.SanitizeAscii(meta.p1HeroName)}</color>\n" +
                    $"<color=#4A3319><b>Player 2:</b></color> <color=#231A12>{MedievalUITheme.SanitizeAscii(meta.p2HeroName)}</color>\n" +
                    $"<color=#4A3319><b>Realm Size:</b></color> <color=#231A12>{meta.mapPreset}</color>";
            }
        }

        public void LoadSelectedSave()
        {
            if (string.IsNullOrEmpty(_selectedSaveFileName)) return;
            SaveSystem.LoadGame(_selectedSaveFileName);
        }

        public void DeleteSelectedSave()
        {
            if (string.IsNullOrEmpty(_selectedSaveFileName)) return;
            SaveSystem.DeleteSave(_selectedSaveFileName);
            RefreshSaveList();
        }
        #endregion

        #region Quick Duel Mode
        private static bool IsDuelPresetImplemented(int presetIndex)
        {
            return presetIndex == 0 || presetIndex == 2;
        }

        private void InitializeDuelPresets()
        {
            _lastValidDuelPresetIndex = 0;
            if (duelPresetDropdown != null)
            {
                duelPresetDropdown.ClearOptions();
                duelPresetDropdown.AddOptions(new List<TMP_Dropdown.OptionData>
                {
                    new TMP_Dropdown.OptionData("Haven Crusaders vs Necropolis Undead (Mid Tier)", MedievalUITheme.GetFactionIcon(Faction.Haven), Color.white),
                    new TMP_Dropdown.OptionData("Academy Spellweavers vs Inferno Legion [LOCKED]", MedievalUITheme.IconLock, Color.white),
                    new TMP_Dropdown.OptionData("Epic Showdown (Archangels & Champions vs Bone Dragons)", MedievalUITheme.GetFactionIcon(Faction.Necropolis), Color.white)
                });
                duelPresetDropdown.SetValueWithoutNotify(0);
                duelPresetDropdown.RefreshShownValue();
                duelPresetDropdown.onValueChanged.RemoveAllListeners();
                duelPresetDropdown.onValueChanged.AddListener(OnDuelPresetChanged);
            }
            UpdateDuelPreview();
        }

        private void OnDuelPresetChanged(int idx)
        {
            if (!IsDuelPresetImplemented(idx))
            {
                if (duelPresetDropdown != null)
                {
                    duelPresetDropdown.SetValueWithoutNotify(_lastValidDuelPresetIndex);
                    duelPresetDropdown.RefreshShownValue();
                }
                _duelLockNotice = "Note: Academy vs Inferno preset is not yet available [LOCKED].";
                UpdateDuelPreview();
                return;
            }

            _lastValidDuelPresetIndex = idx;
            _duelLockNotice = "";
            UpdateDuelPreview();
        }

        public void UpdateDuelPreview()
        {
            if (duelDetailsText == null) return;
            int idx = duelPresetDropdown != null ? duelPresetDropdown.value : 0;
            if (!IsDuelPresetImplemented(idx)) idx = _lastValidDuelPresetIndex;

            string body;
            if (idx == 0)
            {
                body = "<color=#6B1D18><b>Player 1 (Haven Crusaders):</b></color>\n<color=#231A12>- 25x Peasant, 15x Archer, 8x Footman, 4x Griffin</color>\n\n" +
                       "<color=#1E5228><b>Player 2 (Necropolis Undead):</b></color>\n<color=#231A12>- 30x Skeleton, 18x Zombie, 6x Vampire, 3x Lich</color>";
            }
            else
            {
                body = "<color=#6B1D18><b>Player 1 (Haven Heavy Vanguard):</b></color>\n<color=#231A12>- 3x Archangel, 6x Cavalier, 15x Priest</color>\n\n" +
                       "<color=#1E5228><b>Player 2 (Necropolis Dread Host):</b></color>\n<color=#231A12>- 4x Bone Dragon, 8x Wraith, 12x Archlich</color>";
            }

            if (!string.IsNullOrEmpty(_duelLockNotice))
            {
                duelDetailsText.text = $"{body}\n\n<color=#8C2626><b>{_duelLockNotice}</b></color>";
            }
            else
            {
                duelDetailsText.text = body;
            }
        }

        public void StartQuickDuel()
        {
            int idx = duelPresetDropdown != null ? duelPresetDropdown.value : 0;
            // Guard 3: Defensively prevent launching a locked duel preset
            if (!IsDuelPresetImplemented(idx))
            {
                idx = IsDuelPresetImplemented(_lastValidDuelPresetIndex) ? _lastValidDuelPresetIndex : 0;
                if (duelPresetDropdown != null)
                {
                    duelPresetDropdown.SetValueWithoutNotify(idx);
                    duelPresetDropdown.RefreshShownValue();
                }
                _duelLockNotice = "Note: Academy vs Inferno preset is not yet available [LOCKED].";
                UpdateDuelPreview();
                return;
            }
            var gdm = GameDataManager.GetOrCreateInstance();
            var allCreatures = SaveSystem.GetAllCreatures();

            gdm.gameMode = GameDataManager.GameMode.QuickDuel;
            gdm.battleLaunchMode = GameDataManager.BattleLaunchMode.QuickDuel;
            gdm.activeChallengeId = "";
            gdm.activeChallengeCurrencySpent = 0;
            gdm.activeChallengeCurrencyName = "Gold";
            gdm.activeChallengeBudget = 0;
            gdm.openChallengesOnMainMenuReturn = false;
            gdm.pendingBattleMonsterPosition = new Vector2Int(-1, -1);
            gdm.ClearPendingSiege();
            gdm.isPvPBattle = true;
            gdm.isReturningFromBattle = false;
            gdm.battleWon = false;
            gdm.activePlayerIndex = 1;

            gdm.player1Hero = new HeroData { heroName = "Commander Christian", faction = idx == 1 ? Faction.Academy : Faction.Haven, attack = 4, defense = 4, spellPower = 3, knowledge = 3, level = 5 };
            gdm.player2Hero = new HeroData { heroName = "Arch-Lich Sandro", faction = idx == 1 ? Faction.Inferno : Faction.Necropolis, attack = 3, defense = 3, spellPower = 5, knowledge = 5, level = 5 };

            gdm.player1Hero.army.Clear();
            gdm.player2Hero.army.Clear();
            gdm.pendingBattleEnemyArmy.Clear();

            if (idx == 0)
            {
                AddArmyUnit(gdm.player1Hero.army, allCreatures, "Peasant", 25, Faction.Haven, 1);
                AddArmyUnit(gdm.player1Hero.army, allCreatures, "Archer", 15, Faction.Haven, 2);
                AddArmyUnit(gdm.player1Hero.army, allCreatures, "Footman", 8, Faction.Haven, 3);
                AddArmyUnit(gdm.player1Hero.army, allCreatures, "Griffin", 4, Faction.Haven, 4);

                AddArmyUnit(gdm.pendingBattleEnemyArmy, allCreatures, "Skeleton", 30, Faction.Necropolis, 1);
                AddArmyUnit(gdm.pendingBattleEnemyArmy, allCreatures, "Zombie", 18, Faction.Necropolis, 2);
                AddArmyUnit(gdm.pendingBattleEnemyArmy, allCreatures, "Vampire", 6, Faction.Necropolis, 4);
                AddArmyUnit(gdm.pendingBattleEnemyArmy, allCreatures, "Lich", 3, Faction.Necropolis, 5);
            }
            else if (idx == 1)
            {
                AddArmyUnit(gdm.player1Hero.army, allCreatures, "Gremlin", 20, Faction.Academy, 1);
                AddArmyUnit(gdm.player1Hero.army, allCreatures, "Gargoyle", 12, Faction.Academy, 2);
                AddArmyUnit(gdm.player1Hero.army, allCreatures, "Golem", 6, Faction.Academy, 3);
                AddArmyUnit(gdm.player1Hero.army, allCreatures, "Mage", 4, Faction.Academy, 4);

                AddArmyUnit(gdm.pendingBattleEnemyArmy, allCreatures, "Imp", 25, Faction.Inferno, 1);
                AddArmyUnit(gdm.pendingBattleEnemyArmy, allCreatures, "Demon", 14, Faction.Inferno, 2);
                AddArmyUnit(gdm.pendingBattleEnemyArmy, allCreatures, "Hellhound", 8, Faction.Inferno, 3);
                AddArmyUnit(gdm.pendingBattleEnemyArmy, allCreatures, "Succubus", 3, Faction.Inferno, 4);
            }
            else
            {
                AddArmyUnit(gdm.player1Hero.army, allCreatures, "Archangel", 3, Faction.Haven, 7);
                AddArmyUnit(gdm.player1Hero.army, allCreatures, "Cavalier", 6, Faction.Haven, 6);
                AddArmyUnit(gdm.player1Hero.army, allCreatures, "Priest", 15, Faction.Haven, 5);

                AddArmyUnit(gdm.pendingBattleEnemyArmy, allCreatures, "Bone Dragon", 4, Faction.Necropolis, 7);
                AddArmyUnit(gdm.pendingBattleEnemyArmy, allCreatures, "Wraith", 8, Faction.Necropolis, 6);
                AddArmyUnit(gdm.pendingBattleEnemyArmy, allCreatures, "Archlich", 12, Faction.Necropolis, 5);
            }

            EnsureFallbackArmy(gdm.player1Hero.army, allCreatures, gdm.player1Hero.faction, 20);
            EnsureFallbackArmy(gdm.pendingBattleEnemyArmy, allCreatures, gdm.player2Hero.faction, 20);

            foreach (var slot in gdm.pendingBattleEnemyArmy)
            {
                if (slot != null && slot.creatureData != null && slot.count > 0)
                {
                    gdm.player2Hero.army.Add(new ArmySlot(slot.creatureData, slot.count));
                }
            }

            Debug.Log($"[MainMenuUI] Starting Quick Duel (Preset {idx}: P1 {gdm.player1Hero.army.Count} stacks vs P2 {gdm.pendingBattleEnemyArmy.Count} stacks) -> Loading BattleScene (SampleScene)!");
            SceneManager.LoadScene("SampleScene");
        }

        private void AddArmyUnit(List<ArmySlot> armyList, List<CreatureData> allCreatures, string creatureName, int count, Faction fallbackFaction, int fallbackTier)
        {
            if (armyList == null || allCreatures == null || allCreatures.Count == 0) return;

            var cData = allCreatures.Find(c => c != null && c.CreatureName.IndexOf(creatureName, StringComparison.OrdinalIgnoreCase) >= 0)
                     ?? allCreatures.Find(c => c != null && c.FactionType == fallbackFaction && c.Tier == fallbackTier);

            if (cData != null && !armyList.Exists(s => s != null && s.creatureData == cData))
            {
                armyList.Add(new ArmySlot(cData, count));
            }
        }

        private void EnsureFallbackArmy(List<ArmySlot> armyList, List<CreatureData> allCreatures, Faction preferredFaction, int defaultCount)
        {
            if (armyList == null || armyList.Count > 0 || allCreatures == null || allCreatures.Count == 0) return;

            var factionUnits = allCreatures.FindAll(c => c != null && c.FactionType == preferredFaction);
            var pool = factionUnits.Count > 0 ? factionUnits : allCreatures;
            int added = 0;
            foreach (var c in pool)
            {
                if (c == null) continue;
                armyList.Add(new ArmySlot(c, Mathf.Max(4, defaultCount / Mathf.Max(1, c.Tier))));
                if (++added >= 3) break;
            }
        }
        #endregion

        #region Settings Logic
        private void InitializeSettingsDefaults()
        {
            if (masterVolumeSlider != null)
            {
                masterVolumeSlider.value = AudioListener.volume;
                masterVolumeSlider.onValueChanged.RemoveListener(OnMasterVolumeChanged);
                masterVolumeSlider.onValueChanged.AddListener(OnMasterVolumeChanged);
            }
            if (fullscreenToggle != null)
            {
                fullscreenToggle.isOn = Screen.fullScreen;
                fullscreenToggle.onValueChanged.RemoveListener(OnFullscreenToggled);
                fullscreenToggle.onValueChanged.AddListener(OnFullscreenToggled);
            }
        }

        public void OnMasterVolumeChanged(float val)
        {
            AudioListener.volume = val;
        }

        public void OnFullscreenToggled(bool isFull)
        {
            Screen.fullScreen = isFull;
        }
        #endregion
    }
}
