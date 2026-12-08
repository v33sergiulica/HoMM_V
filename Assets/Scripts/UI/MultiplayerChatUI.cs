using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using HommClone.Network;

namespace HommClone.UI
{
    /// <summary>
    /// In-game multiplayer text chat system with animated message log,
    /// player faction color tags, and Enter-key input focus.
    /// </summary>
    public class MultiplayerChatUI : MonoBehaviour
    {
        public static MultiplayerChatUI Instance { get; private set; }

        private GameObject _canvasObj;
        private CanvasGroup _chatGroup;
        private TMP_InputField _chatInput;
        private TextMeshProUGUI _chatLogText;
        private ScrollRect _scrollRect;

        private List<string> _messages = new List<string>();
        private const int MaxMessages = 50;
        private bool _isOpen = false;
        private Coroutine _autoHideCoroutine;

        public bool IsChatFocused => _chatInput != null && _chatInput.isFocused;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            UpdateChatVisibility();
        }

        private void Start()
        {
            CreateChatUI();
            UpdateChatVisibility();
        }

        public static MultiplayerChatUI GetOrCreateInstance()
        {
            if (Instance == null)
            {
                var existing = FindFirstObjectByType<MultiplayerChatUI>();
                if (existing != null)
                {
                    Instance = existing;
                }
                else
                {
                    GameObject obj = new GameObject("MultiplayerChatUI");
                    Instance = obj.AddComponent<MultiplayerChatUI>();
                }
            }
            return Instance;
        }

        private bool ShouldShowChat()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            if (!string.IsNullOrEmpty(sceneName) && sceneName.IndexOf("MainMenu", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }

            var net = GameNetManager.Instance;
            if (net == null || net.CurrentMode == NetGameMode.Hotseat)
            {
                return false;
            }

            if (Towns.UI.TownScreenUI.Instance != null && Towns.UI.TownScreenUI.Instance.IsOpen)
            {
                return false;
            }

            if (Towns.UI.TownRecruitmentUI.Instance != null && Towns.UI.TownRecruitmentUI.Instance.IsOpen)
            {
                return false;
            }

            return true;
        }

        private void UpdateChatVisibility()
        {
            bool visible = ShouldShowChat();
            if (_canvasObj != null && _canvasObj.activeSelf != visible)
            {
                if (!visible && _isOpen)
                {
                    CloseChat();
                }
                _canvasObj.SetActive(visible);
            }
        }

        private void Update()
        {
            UpdateChatVisibility();
            if (!ShouldShowChat()) return;
            if (Keyboard.current == null) return;

            // Press Enter to focus chat input
            if (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame)
            {
                if (!_isOpen)
                {
                    OpenChat();
                }
                else
                {
                    SubmitMessage();
                }
            }
            // Press Escape to cancel / close chat
            else if (Keyboard.current.escapeKey.wasPressedThisFrame && _isOpen)
            {
                CloseChat();
            }
        }

        private void EnsureEventSystem()
        {
            if (UnityEngine.EventSystems.EventSystem.current == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<UnityEngine.EventSystems.EventSystem>();
                es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            }
        }

        private void CreateChatUI()
        {
            EnsureEventSystem();
            if (_canvasObj != null) Destroy(_canvasObj);

            _canvasObj = new GameObject("ChatCanvas");
            _canvasObj.transform.SetParent(transform, false);

            var canvas = _canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50; // Above general HUD, below TownScreenUI (95) and modals

            var scaler = _canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            _canvasObj.AddComponent<GraphicRaycaster>();
            _chatGroup = _canvasObj.AddComponent<CanvasGroup>();

            // Container in Bottom-Left
            GameObject container = new GameObject("ChatContainer");
            container.transform.SetParent(_canvasObj.transform, false);
            var contRect = container.AddComponent<RectTransform>();
            contRect.anchorMin = new Vector2(0f, 0f);
            contRect.anchorMax = new Vector2(0f, 0f);
            contRect.pivot = new Vector2(0f, 0f);
            contRect.anchoredPosition = new Vector2(25f, 65f);
            contRect.sizeDelta = new Vector2(420f, 220f);

            var contImg = container.AddComponent<Image>();
            contImg.color = new Color(0.04f, 0.05f, 0.08f, 0.70f);

            // Chat Message Log (Scrollable)
            GameObject scrollObj = new GameObject("ChatScrollView");
            scrollObj.transform.SetParent(container.transform, false);
            var scrollRectTransform = scrollObj.AddComponent<RectTransform>();
            scrollRectTransform.anchorMin = new Vector2(0f, 0f);
            scrollRectTransform.anchorMax = new Vector2(1f, 1f);
            scrollRectTransform.offsetMin = new Vector2(10f, 45f);
            scrollRectTransform.offsetMax = new Vector2(-10f, -10f);

            _scrollRect = scrollObj.AddComponent<ScrollRect>();
            _scrollRect.horizontal = false;
            _scrollRect.vertical = true;
            _scrollRect.movementType = ScrollRect.MovementType.Clamped;

            // Viewport
            GameObject viewport = new GameObject("Viewport");
            viewport.transform.SetParent(scrollObj.transform, false);
            var vpRect = viewport.AddComponent<RectTransform>();
            vpRect.anchorMin = Vector2.zero;
            vpRect.anchorMax = Vector2.one;
            vpRect.sizeDelta = Vector2.zero;
            viewport.AddComponent<RectMask2D>();
            _scrollRect.viewport = vpRect;

            // Content
            GameObject content = new GameObject("Content");
            content.transform.SetParent(viewport.transform, false);
            var cRect = content.AddComponent<RectTransform>();
            cRect.anchorMin = new Vector2(0f, 0f);
            cRect.anchorMax = new Vector2(1f, 1f);
            cRect.pivot = new Vector2(0f, 0f);
            cRect.sizeDelta = Vector2.zero;
            _scrollRect.content = cRect;

            // Text Mesh Pro Log
            GameObject logObj = new GameObject("LogText");
            logObj.transform.SetParent(content.transform, false);
            _chatLogText = logObj.AddComponent<TextMeshProUGUI>();
            _chatLogText.fontSize = 14;
            _chatLogText.alignment = TextAlignmentOptions.BottomLeft;
            _chatLogText.color = Color.white;
            _chatLogText.lineSpacing = 1.2f;

            var logRect = logObj.GetComponent<RectTransform>();
            logRect.anchorMin = Vector2.zero;
            logRect.anchorMax = Vector2.one;
            logRect.sizeDelta = Vector2.zero;

            // Chat Input Field Container
            GameObject inputObj = new GameObject("ChatInputField");
            inputObj.transform.SetParent(container.transform, false);
            var inRect = inputObj.AddComponent<RectTransform>();
            inRect.anchorMin = new Vector2(0f, 0f);
            inRect.anchorMax = new Vector2(1f, 0f);
            inRect.pivot = new Vector2(0.5f, 0f);
            inRect.anchoredPosition = new Vector2(0f, 8f);
            inRect.sizeDelta = new Vector2(-20f, 32f);

            var inBg = inputObj.AddComponent<Image>();
            inBg.color = new Color(0.12f, 0.14f, 0.18f, 0.95f);

            // Text Area Viewport for Input Field
            GameObject textAreaObj = new GameObject("TextArea");
            textAreaObj.transform.SetParent(inputObj.transform, false);
            var textAreaRect = textAreaObj.AddComponent<RectTransform>();
            textAreaRect.anchorMin = Vector2.zero;
            textAreaRect.anchorMax = Vector2.one;
            textAreaRect.offsetMin = new Vector2(8f, 2f);
            textAreaRect.offsetMax = new Vector2(-8f, -2f);
            textAreaObj.AddComponent<RectMask2D>();

            // Text Component
            GameObject textObj = new GameObject("Text");
            textObj.transform.SetParent(textAreaObj.transform, false);
            var textComp = textObj.AddComponent<TextMeshProUGUI>();
            textComp.fontSize = 14;
            textComp.color = Color.white;
            textComp.alignment = TextAlignmentOptions.MidlineLeft;
            var tRect = textObj.GetComponent<RectTransform>();
            tRect.anchorMin = Vector2.zero;
            tRect.anchorMax = Vector2.one;
            tRect.sizeDelta = Vector2.zero;

            // Placeholder Component
            GameObject phObj = new GameObject("Placeholder");
            phObj.transform.SetParent(textAreaObj.transform, false);
            var phComp = phObj.AddComponent<TextMeshProUGUI>();
            phComp.fontSize = 14;
            phComp.color = new Color(0.6f, 0.6f, 0.65f, 0.6f);
            phComp.text = "Press Enter to chat...";
            phComp.alignment = TextAlignmentOptions.MidlineLeft;
            var phRect = phObj.GetComponent<RectTransform>();
            phRect.anchorMin = Vector2.zero;
            phRect.anchorMax = Vector2.one;
            phRect.sizeDelta = Vector2.zero;

            _chatInput = inputObj.AddComponent<TMP_InputField>();
            _chatInput.targetGraphic = inBg;
            _chatInput.textViewport = textAreaRect;
            _chatInput.textComponent = textComp;
            _chatInput.placeholder = phComp;
            _chatInput.characterLimit = 120;
            _chatInput.interactable = true;
            _chatInput.onSubmit.AddListener((val) => SubmitMessage());

            // Add Welcome System Message
            AddSystemMessage("Multiplayer Chat connected. Press [Enter] or click 💬 to chat.");
            SetChatFaded(true);

            // Chat Toggle Button (for mouse users)
            GameObject toggleBtnObj = new GameObject("ChatToggleBtn");
            toggleBtnObj.transform.SetParent(_canvasObj.transform, false);
            var toggleRect = toggleBtnObj.AddComponent<RectTransform>();
            toggleRect.anchorMin = new Vector2(0f, 0f);
            toggleRect.anchorMax = new Vector2(0f, 0f);
            toggleRect.pivot = new Vector2(0f, 0f);
            toggleRect.anchoredPosition = new Vector2(25f, 25f);
            toggleRect.sizeDelta = new Vector2(90f, 32f);

            var toggleImg = toggleBtnObj.AddComponent<Image>();
            toggleImg.color = new Color(0.12f, 0.15f, 0.22f, 0.85f);

            var toggleBtn = toggleBtnObj.AddComponent<Button>();
            toggleBtn.onClick.AddListener(() =>
            {
                if (!_isOpen) OpenChat();
                else CloseChat();
            });

            GameObject toggleTxtObj = new GameObject("Label");
            toggleTxtObj.transform.SetParent(toggleBtnObj.transform, false);
            var toggleTxt = toggleTxtObj.AddComponent<TextMeshProUGUI>();
            toggleTxt.text = "💬 Chat";
            toggleTxt.fontSize = 13;
            toggleTxt.color = Color.white;
            toggleTxt.alignment = TextAlignmentOptions.Center;
            var tLblRect = toggleTxtObj.GetComponent<RectTransform>();
            tLblRect.anchorMin = Vector2.zero;
            tLblRect.anchorMax = Vector2.one;
            tLblRect.sizeDelta = Vector2.zero;
        }

        public void OpenChat()
        {
            EnsureEventSystem();
            _isOpen = true;
            SetChatFaded(false);
            if (_chatInput != null)
            {
                _chatInput.gameObject.SetActive(true);
                _chatInput.interactable = true;
                _chatInput.Select();
                _chatInput.ActivateInputField();
                if (UnityEngine.EventSystems.EventSystem.current != null)
                {
                    UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(_chatInput.gameObject);
                }
            }
        }

        public void CloseChat()
        {
            _isOpen = false;
            if (_chatInput != null)
            {
                _chatInput.DeactivateInputField();
                _chatInput.text = "";
            }
            if (_autoHideCoroutine != null) StopCoroutine(_autoHideCoroutine);
            _autoHideCoroutine = StartCoroutine(AutoHideChatCoroutine());
        }

        public void SubmitMessage()
        {
            if (_chatInput == null) return;
            string text = _chatInput.text.Trim();
            if (!string.IsNullOrEmpty(text))
            {
                var net = GameNetManager.Instance;
                int localPlayer = (net != null && net.IsConnected) ? net.LocalPlayerIndex : 1;
                string senderName = localPlayer == 1 ? "Lord Christian" : "Sandro";

                // Broadcast over network
                if (net != null && net.IsConnected)
                {
                    net.BroadcastChatMessage(text);
                }

                // Add to local chat
                AddChatMessage(localPlayer, senderName, text);
            }
            CloseChat();
        }

        public void ReceiveRemoteMessage(int senderIndex, string senderName, string message)
        {
            AddChatMessage(senderIndex, senderName, message);
            SetChatFaded(false);
            if (_autoHideCoroutine != null) StopCoroutine(_autoHideCoroutine);
            _autoHideCoroutine = StartCoroutine(AutoHideChatCoroutine());
        }

        public void AddChatMessage(int playerIndex, string name, string text)
        {
            string colTag = playerIndex == 1 ? "<color=#00D2FF>" : "<color=#FF5555>";
            string formatted = $"{colTag}<b>[{name}]</b>:</color> {text}";
            AppendLog(formatted);
        }

        public void AddSystemMessage(string text)
        {
            string formatted = $"<color=#FFD700><b>[SYSTEM]</b></color> <i>{text}</i>";
            AppendLog(formatted);
        }

        private void AppendLog(string message)
        {
            _messages.Add(message);
            if (_messages.Count > MaxMessages)
            {
                _messages.RemoveAt(0);
            }

            if (_chatLogText != null)
            {
                _chatLogText.text = string.Join("\n", _messages);
            }

            // Auto scroll to bottom
            if (_scrollRect != null)
            {
                Canvas.ForceUpdateCanvases();
                _scrollRect.verticalNormalizedPosition = 0f;
            }
        }

        private void SetChatFaded(bool faded)
        {
            if (_chatGroup != null)
            {
                _chatGroup.alpha = faded ? 0.35f : 1f;
            }
        }

        private IEnumerator AutoHideChatCoroutine()
        {
            yield return new WaitForSeconds(8f);
            float elapsed = 0f;
            while (elapsed < 1f && !_isOpen)
            {
                if (_chatGroup != null)
                {
                    _chatGroup.alpha = Mathf.Lerp(1f, 0.35f, elapsed);
                }
                elapsed += Time.deltaTime;
                yield return null;
            }
            if (!_isOpen && _chatGroup != null) _chatGroup.alpha = 0.35f;
        }
    }
}
