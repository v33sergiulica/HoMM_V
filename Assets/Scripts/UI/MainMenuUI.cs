using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using TMPro;
using UnityEngine.SceneManagement;
using HommClone.Creatures;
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
            ApplyMedievalVisualOverhaul();
            SetupVideoBackdrop();
            ShowMainPanel();
            InitializeGameSetupDefaults();
            InitializeDuelPresets();
            InitializeSettingsDefaults();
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

            // 4. Cohesive Dark-Iron + Tarnished-Bronze + Parchment Sub-Panels
            StyleSubPanel(gameSetupPanel, "NEW CAMPAIGN SETUP");
            StyleSubPanel(loadGamePanel, "SAVED CHRONICLES");
            StyleSubPanel(duelSetupPanel, "QUICK DUEL ARENA");
            StyleSubPanel(multiplayerPanel, "ONLINE & LAN MULTIPLAYER");
            StyleSubPanel(settingsPanel, "GAME SETTINGS");

            // Setup controls
            MedievalUITheme.StyleDropdown(mapSizeDropdown);
            MedievalUITheme.StyleDropdown(p1FactionDropdown);
            MedievalUITheme.StyleDropdown(p2FactionDropdown);
            MedievalUITheme.StyleDropdown(difficultyDropdown);
            MedievalUITheme.StyleDropdown(duelPresetDropdown);
            MedievalUITheme.StyleInputField(seedInputField);
            MedievalUITheme.StyleInputField(inputJoinIp);
            MedievalUITheme.StyleSlider(masterVolumeSlider);
            MedievalUITheme.StyleSlider(musicVolumeSlider);
            MedievalUITheme.StyleSlider(sfxVolumeSlider);
            StyleToggleControl(fullscreenToggle);

            // Recessed inner wells for preview/detail areas
            WrapTextInWell(mapDetailsText);
            WrapTextInWell(selectedSaveDetailsText);
            WrapTextInWell(duelDetailsText);
            if (saveListContainer != null)
            {
                var listImg = saveListContainer.GetComponent<Image>();
                if (listImg != null) MedievalUITheme.ApplyInnerWell(listImg);

                // Ensure ScrollRect + RectMask2D on save list container if not already masked
                if (saveListContainer.GetComponent<RectMask2D>() == null && saveListContainer.GetComponent<Mask>() == null)
                {
                    saveListContainer.gameObject.AddComponent<RectMask2D>();
                }
            }
            if (noSavesText != null)
            {
                noSavesText.color = MedievalUITheme.IvoryMuted;
            }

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
            rt.sizeDelta = new Vector2(680f, 138f);

            TextMeshProUGUI txt = headerObj.GetComponent<TextMeshProUGUI>() ?? headerObj.AddComponent<TextMeshProUGUI>();
            txt.alignment = TextAlignmentOptions.TopLeft;
            txt.fontSize = 62f;
            txt.fontStyle = FontStyles.Bold;
            txt.enableVertexGradient = true;
            txt.colorGradient = new VertexGradient(
                new Color(1.00f, 0.94f, 0.68f, 1f),
                new Color(0.98f, 0.88f, 0.52f, 1f),
                new Color(0.74f, 0.52f, 0.20f, 1f),
                new Color(0.68f, 0.46f, 0.16f, 1f)
            );
            txt.color = Color.white;
            txt.text = "HEROES V\n<size=34%><color=#EAD7A8>O F   M I G H T   &   M A G I C</color></size>";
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

            // Dock compactly in Bottom-Left (X: 56..446, Y: 48..488) keeping center knight-vs-demon fight unobstructed
            RectTransform mpRect = mainPanel.GetComponent<RectTransform>();
            mpRect.anchorMin = new Vector2(0f, 0f);
            mpRect.anchorMax = new Vector2(0f, 0f);
            mpRect.pivot = new Vector2(0f, 0f);
            mpRect.anchoredPosition = new Vector2(56f, 48f);
            mpRect.sizeDelta = new Vector2(390f, 438f);

            Image mpImg = mainPanel.GetComponent<Image>();
            MedievalUITheme.ApplyParchmentPanel(mpImg, rolledScroll: true);

            Shadow mpShadow = mainPanel.GetComponent<Shadow>() ?? mainPanel.AddComponent<Shadow>();
            mpShadow.effectColor = new Color(0.03f, 0.02f, 0.01f, 0.72f);
            mpShadow.effectDistance = new Vector2(6f, -8f);

            VerticalLayoutGroup vLayout = mainPanel.GetComponent<VerticalLayoutGroup>() ?? mainPanel.AddComponent<VerticalLayoutGroup>();
            vLayout.padding = new RectOffset(28, 28, 28, 28);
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

            Button[] navButtons = { btnCampaign, btnMultiplayer, btnDuel, btnLoad, btnSettings, btnQuit };
            string[] navLabels =
            {
                "New Campaign (Hotseat)",
                "Online Multiplayer",
                "Quick Duel Arena",
                "Load Saved Game",
                "Settings",
                "Exit Game"
            };

            int siblingCursor = 0;
            for (int i = 0; i < navButtons.Length; i++)
            {
                Button btn = navButtons[i];
                if (btn == null) continue;

                btn.transform.SetSiblingIndex(siblingCursor++);
                LayoutElement le = btn.GetComponent<LayoutElement>() ?? btn.gameObject.AddComponent<LayoutElement>();
                le.minHeight = 45f;
                le.preferredHeight = 45f;
                le.flexibleHeight = 0f;

                var lbl = btn.GetComponentInChildren<TextMeshProUGUI>(true);
                if (lbl != null)
                {
                    lbl.text = navLabels[i];
                    lbl.fontSize = 18.5f;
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
                int sizeIdx = mapSizeDropdown != null ? mapSizeDropdown.value : 1;
                WorldMapPreset preset = sizeIdx == 0 ? WorldMapPreset.Small : (sizeIdx == 1 ? WorldMapPreset.Medium : WorldMapPreset.Large);

                Faction p1 = p1FactionDropdown != null ? (Faction)p1FactionDropdown.value : Faction.Haven;
                Faction p2 = p2FactionDropdown != null ? (Faction)p2FactionDropdown.value : Faction.Necropolis;

                int seed = 12345;
                if (seedInputField != null && int.TryParse(seedInputField.text, out int parsedSeed))
                {
                    seed = parsedSeed;
                }

                bool isHard = difficultyDropdown != null && difficultyDropdown.value == 1;

                var gdm = GameDataManager.GetOrCreateInstance();
                gdm.ResetToNewGame(preset, seed, p1, p2, GameDataManager.GameMode.OnlineLan, isHard);

                Network.GameNetManager.GetOrCreateInstance().StartHostMode(7777);
                Debug.Log("[MainMenuUI] Starting Multiplayer HOST on port 7777 -> Loading WorldMapScene");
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
                int sizeIdx = mapSizeDropdown != null ? mapSizeDropdown.value : 1;
                WorldMapPreset preset = sizeIdx == 0 ? WorldMapPreset.Small : (sizeIdx == 1 ? WorldMapPreset.Medium : WorldMapPreset.Large);

                Faction p1 = p1FactionDropdown != null ? (Faction)p1FactionDropdown.value : Faction.Haven;
                Faction p2 = p2FactionDropdown != null ? (Faction)p2FactionDropdown.value : Faction.Necropolis;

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
                gdm.ResetToNewGame(preset, seed, p1, p2, GameDataManager.GameMode.OnlineLan, isHard);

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

            var existingInput = multiplayerPanel.GetComponentInChildren<TMP_InputField>(true);
            if (existingInput != null)
            {
                inputJoinIp = existingInput;
                MedievalUITheme.StyleInputField(inputJoinIp);
            }
            else
            {
                GameObject ipContainer = new GameObject("DynamicIpContainer");
                ipContainer.transform.SetParent(multiplayerPanel.transform, false);
                var rect = ipContainer.AddComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = new Vector2(0f, 20f);
                rect.sizeDelta = new Vector2(520f, 48f);

                GameObject lblObj = new GameObject("IpLabel");
                lblObj.transform.SetParent(ipContainer.transform, false);
                var lRect = lblObj.AddComponent<RectTransform>();
                lRect.anchorMin = new Vector2(0f, 0f);
                lRect.anchorMax = new Vector2(0.38f, 1f);
                lRect.sizeDelta = Vector2.zero;
                var lText = lblObj.AddComponent<TextMeshProUGUI>();
                lText.text = "Host IP Address:";
                lText.fontSize = 20;
                lText.alignment = TextAlignmentOptions.MidlineLeft;
                lText.color = MedievalUITheme.IvoryLight;

                string savedIp = PlayerPrefs.GetString("LastMultiplayerIp", "127.0.0.1");

                GameObject inputObj = new GameObject("IpInputField");
                inputObj.transform.SetParent(ipContainer.transform, false);
                var iRect = inputObj.AddComponent<RectTransform>();
                iRect.anchorMin = new Vector2(0.38f, 0f);
                iRect.anchorMax = new Vector2(1f, 1f);
                iRect.sizeDelta = Vector2.zero;
                var iImg = inputObj.AddComponent<Image>();
                MedievalUITheme.ApplyInnerWell(iImg);

                GameObject textAreaObj = new GameObject("TextArea");
                textAreaObj.transform.SetParent(inputObj.transform, false);
                var textAreaRect = textAreaObj.AddComponent<RectTransform>();
                textAreaRect.anchorMin = Vector2.zero;
                textAreaRect.anchorMax = Vector2.one;
                textAreaRect.offsetMin = new Vector2(10, 4);
                textAreaRect.offsetMax = new Vector2(-10, -4);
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
                phText.color = new Color(0.70f, 0.63f, 0.52f, 0.5f);
                phText.alignment = TextAlignmentOptions.MidlineLeft;

                GameObject textObj = new GameObject("Text");
                textObj.transform.SetParent(textAreaObj.transform, false);
                var tRect = textObj.AddComponent<RectTransform>();
                tRect.anchorMin = Vector2.zero;
                tRect.anchorMax = Vector2.one;
                tRect.sizeDelta = Vector2.zero;
                var tText = textObj.AddComponent<TextMeshProUGUI>();
                tText.fontSize = 18;
                tText.color = MedievalUITheme.GoldHighlight;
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

            if (multiplayerPanel.transform.Find("LanIpHint") == null)
            {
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

                GameObject hintObj = new GameObject("LanIpHint");
                hintObj.transform.SetParent(multiplayerPanel.transform, false);
                var hintRect = hintObj.AddComponent<RectTransform>();
                hintRect.anchorMin = new Vector2(0.5f, 0.5f);
                hintRect.anchorMax = new Vector2(0.5f, 0.5f);
                hintRect.anchoredPosition = new Vector2(0f, -118f);
                hintRect.sizeDelta = new Vector2(560f, 28f);
                var hintText = hintObj.AddComponent<TextMeshProUGUI>();
                hintText.text = $"<color={MedievalUITheme.HexMuted}>Your LAN IP (if Host): <color={MedievalUITheme.HexGold}><b>{localIp}</b></color></color>";
                hintText.fontSize = 15;
                hintText.alignment = TextAlignmentOptions.Center;
                hintText.raycastTarget = false;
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
        }
        #endregion

        #region Game Setup Logic
        private void InitializeGameSetupDefaults()
        {
            if (mapSizeDropdown != null)
            {
                mapSizeDropdown.ClearOptions();
                mapSizeDropdown.AddOptions(new List<string> { "Small (18x18) - Fast Duel", "Medium (26x26) - Standard", "Large (36x36) - Epic Campaign" });
                mapSizeDropdown.value = 1;
                mapSizeDropdown.onValueChanged.AddListener(_ => UpdateMapSetupPreview());
            }

            var factionOptions = new List<string>();
            foreach (Faction f in Enum.GetValues(typeof(Faction)))
            {
                factionOptions.Add(f.ToString());
            }

            if (p1FactionDropdown != null)
            {
                p1FactionDropdown.ClearOptions();
                p1FactionDropdown.AddOptions(factionOptions);
                p1FactionDropdown.value = 0;
            }

            if (p2FactionDropdown != null)
            {
                p2FactionDropdown.ClearOptions();
                p2FactionDropdown.AddOptions(factionOptions);
                p2FactionDropdown.value = 2;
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
            int sizeIdx = mapSizeDropdown != null ? mapSizeDropdown.value : 1;
            WorldMapPreset preset = sizeIdx == 0 ? WorldMapPreset.Small : (sizeIdx == 1 ? WorldMapPreset.Medium : WorldMapPreset.Large);
            int size = (int)preset;

            mapDetailsText.text = $"<color={MedievalUITheme.HexGold}><b>Map Dimensions:</b></color> {size}x{size} Tiles ({size * size} Total)\n" +
                                  $"<color={MedievalUITheme.HexBronze}><b>Guaranteed Landmarks:</b></color> 2 Faction Citadels, 6 Resource Mines, 2 Dwellings, Arcane Shrines";
        }

        public void StartNewGame()
        {
            int sizeIdx = mapSizeDropdown != null ? mapSizeDropdown.value : 1;
            WorldMapPreset preset = sizeIdx == 0 ? WorldMapPreset.Small : (sizeIdx == 1 ? WorldMapPreset.Medium : WorldMapPreset.Large);

            Faction p1 = p1FactionDropdown != null ? (Faction)p1FactionDropdown.value : Faction.Haven;
            Faction p2 = p2FactionDropdown != null ? (Faction)p2FactionDropdown.value : Faction.Necropolis;

            int seed = 12345;
            if (seedInputField != null && int.TryParse(seedInputField.text, out int parsedSeed))
            {
                seed = parsedSeed;
            }

            bool isHard = difficultyDropdown != null && difficultyDropdown.value == 1;

            var gdm = GameDataManager.GetOrCreateInstance();
            gdm.ResetToNewGame(preset, seed, p1, p2, GameDataManager.GameMode.Hotseat, isHard);

            Debug.Log($"[MainMenuUI] Launching New Game: {preset} ({p1} vs {p2}) Seed: {seed}");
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
                selectedSaveDetailsText.text = $"<color={MedievalUITheme.HexMuted}>Select a saved chronicle on the left to inspect its timeline and commanders.</color>";
            }

            if (saveListContainer == null) return;

            var toDelete = new List<GameObject>();
            foreach (Transform child in saveListContainer)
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

            var vlg = saveListContainer.GetComponent<VerticalLayoutGroup>();
            if (vlg != null)
            {
                vlg.spacing = 6;
                vlg.padding = new RectOffset(10, 10, 10, 10);
                vlg.childControlHeight = false;
                vlg.childControlWidth = true;
                vlg.childForceExpandHeight = false;
                vlg.childForceExpandWidth = true;
            }

            foreach (var save in saves)
            {
                GameObject entry;
                if (saveEntryPrefab != null)
                {
                    entry = Instantiate(saveEntryPrefab, saveListContainer);
                }
                else
                {
                    entry = new GameObject($"Save_{save.fileName}", typeof(RectTransform), typeof(LayoutElement), typeof(Image), typeof(Button));
                    entry.transform.SetParent(saveListContainer, false);
                    var eRect = entry.GetComponent<RectTransform>();
                    eRect.sizeDelta = new Vector2(540, 46);

                    var layout = entry.GetComponent<LayoutElement>();
                    layout.minHeight = 46;
                    layout.preferredHeight = 46;
                    layout.flexibleHeight = 0;

                    var btn = entry.GetComponent<Button>();

                    var textObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                    textObj.transform.SetParent(entry.transform, false);
                    var tRect = textObj.GetComponent<RectTransform>();
                    tRect.anchorMin = Vector2.zero;
                    tRect.anchorMax = Vector2.one;
                    tRect.offsetMin = new Vector2(16f, 0f);
                    tRect.offsetMax = new Vector2(-16f, 0f);

                    var txt = textObj.GetComponent<TextMeshProUGUI>();
                    txt.fontSize = 15.5f;
                    txt.alignment = TextAlignmentOptions.MidlineLeft;
                    txt.raycastTarget = false;

                    MedievalUITheme.ApplyIronButton(btn, txt);
                }

                bool isQuick = (save.saveName == "QuickSave" || save.fileName == "QuickSave");
                string quickTag = isQuick ? $" <color={MedievalUITheme.HexEmerald}>[QUICK SAVE]</color>" : "";

                var textComp = entry.GetComponentInChildren<TextMeshProUGUI>();
                if (textComp != null)
                {
                    string safeName = MedievalUITheme.SanitizeAscii(save.saveName);
                    string safeTime = MedievalUITheme.SanitizeAscii(save.timestamp);
                    textComp.text = $"<b>{safeName}</b>{quickTag}  <size=78%><color={MedievalUITheme.HexMuted}>Day {save.day} (W{save.week}/M{save.month}) | {safeTime}</color></size>";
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
                    $"<color={MedievalUITheme.HexGold}><b>Chronicle:</b></color> {MedievalUITheme.SanitizeAscii(meta.saveName)}{tag}\n" +
                    $"<color={MedievalUITheme.HexBronze}><b>Recorded:</b></color> {MedievalUITheme.SanitizeAscii(meta.timestamp)}\n" +
                    $"<color={MedievalUITheme.HexBronze}><b>Mode:</b></color> {meta.gameMode}\n" +
                    $"<color={MedievalUITheme.HexBronze}><b>Calendar:</b></color> Month {meta.month}, Week {meta.week}, Day {meta.day}\n" +
                    $"<color={MedievalUITheme.HexBronze}><b>Player 1:</b></color> {MedievalUITheme.SanitizeAscii(meta.p1HeroName)}\n" +
                    $"<color={MedievalUITheme.HexBronze}><b>Player 2:</b></color> {MedievalUITheme.SanitizeAscii(meta.p2HeroName)}\n" +
                    $"<color={MedievalUITheme.HexBronze}><b>Realm Size:</b></color> {meta.mapPreset}";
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
        private void InitializeDuelPresets()
        {
            if (duelPresetDropdown != null)
            {
                duelPresetDropdown.ClearOptions();
                duelPresetDropdown.AddOptions(new List<string>
                {
                    "Haven Crusaders vs Necropolis Undead (Mid Tier)",
                    "Academy Spellweavers vs Inferno Legion (Magic vs Brute)",
                    "Epic Showdown (Archangels & Champions vs Bone Dragons)"
                });
                duelPresetDropdown.value = 0;
                duelPresetDropdown.onValueChanged.AddListener(_ => UpdateDuelPreview());
            }
            UpdateDuelPreview();
        }

        public void UpdateDuelPreview()
        {
            if (duelDetailsText == null) return;
            int idx = duelPresetDropdown != null ? duelPresetDropdown.value : 0;

            if (idx == 0)
            {
                duelDetailsText.text = $"<color={MedievalUITheme.HexGold}><b>Player 1 (Haven Crusaders):</b></color>\n- 25x Peasant, 15x Archer, 8x Footman, 4x Griffin\n\n" +
                                       $"<color={MedievalUITheme.HexEmerald}><b>Player 2 (Necropolis Undead):</b></color>\n- 30x Skeleton, 18x Zombie, 6x Vampire, 3x Lich";
            }
            else if (idx == 1)
            {
                duelDetailsText.text = $"<color={MedievalUITheme.HexAzure}><b>Player 1 (Academy Spellweavers):</b></color>\n- 20x Gremlin, 12x Gargoyle, 6x Iron Golem, 4x Mage\n\n" +
                                       $"<color={MedievalUITheme.HexCrimson}><b>Player 2 (Inferno Legion):</b></color>\n- 25x Imp, 14x Horned Demon, 8x Hellhound, 3x Succubus";
            }
            else
            {
                duelDetailsText.text = $"<color={MedievalUITheme.HexGold}><b>Player 1 (Haven Heavy Vanguard):</b></color>\n- 3x Archangel, 6x Cavalier, 15x Priest\n\n" +
                                       $"<color={MedievalUITheme.HexEmerald}><b>Player 2 (Necropolis Dread Host):</b></color>\n- 4x Bone Dragon, 8x Wraith, 12x Archlich";
            }
        }

        public void StartQuickDuel()
        {
            int idx = duelPresetDropdown != null ? duelPresetDropdown.value : 0;
            var gdm = GameDataManager.GetOrCreateInstance();
            var allCreatures = SaveSystem.GetAllCreatures();

            gdm.gameMode = GameDataManager.GameMode.QuickDuel;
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
