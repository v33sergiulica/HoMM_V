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
    /// In-game multiplayer text chat system with dark-iron & bronze HoMM V styling,
    /// procedural chat icon badge (zero Unicode missing-glyph boxes), and Enter-key focus.
    /// </summary>
    public class MultiplayerChatUI : MonoBehaviour
    {
        public static MultiplayerChatUI Instance { get; private set; }

        private const float BattleHudHeight = 184f;
        private const float MessageSeconds = 8f;

        private GameObject _canvasObj;
        private RectTransform _corner;
        private GameObject _box;
        private float _boxShownUntil;
        private CanvasGroup _chatGroup;
        private TMP_InputField _chatInput;
        private TextMeshProUGUI _chatLogText;
        private ScrollRect _scrollRect;

        private readonly List<string> _messages = new List<string>();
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
            if (_corner == null) return;

            // The corner belongs to the battle's own bar, and the box would cover the battlefield
            bool isInBattle = Turns.BattleSetupManager.Instance != null;
            _corner.anchoredPosition = new Vector2(0f, isInBattle ? BattleHudHeight : 0f);
            bool isBoxShown = !isInBattle || _isOpen || Time.unscaledTime < _boxShownUntil;
            if (_box.activeSelf != isBoxShown) _box.SetActive(isBoxShown);
        }

        private void Update()
        {
            UpdateChatVisibility();
            if (!ShouldShowChat()) return;
            if (Keyboard.current == null) return;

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

            _canvasObj = new GameObject("ChatCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            _canvasObj.transform.SetParent(transform, false);

            var canvas = _canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;

            MedievalUITheme.ConfigureCanvasScaler(_canvasObj.GetComponent<CanvasScaler>());
            _chatGroup = _canvasObj.GetComponent<CanvasGroup>();

            _corner = new GameObject("Corner", typeof(RectTransform)).GetComponent<RectTransform>();
            _corner.SetParent(_canvasObj.transform, false);
            _corner.anchorMin = _corner.anchorMax = _corner.pivot = _corner.sizeDelta = Vector2.zero;

            // Container in Bottom-Left
            GameObject container = new GameObject("ChatContainer", typeof(RectTransform), typeof(Image));
            container.transform.SetParent(_corner, false);
            _box = container;
            var contRect = container.GetComponent<RectTransform>();
            contRect.anchorMin = new Vector2(0f, 0f);
            contRect.anchorMax = new Vector2(0f, 0f);
            contRect.pivot = new Vector2(0f, 0f);
            contRect.anchoredPosition = new Vector2(24f, 66f);
            contRect.sizeDelta = new Vector2(410f, 210f);

            var contImg = container.GetComponent<Image>();
            MedievalUITheme.ApplyIronPanel(contImg);
            contImg.color = new Color(1f, 1f, 1f, 0.88f);

            // Chat Message Log (Scrollable)
            GameObject scrollObj = new GameObject("ChatScrollView", typeof(RectTransform), typeof(ScrollRect));
            scrollObj.transform.SetParent(container.transform, false);
            var scrollRectTransform = scrollObj.GetComponent<RectTransform>();
            scrollRectTransform.anchorMin = new Vector2(0f, 0f);
            scrollRectTransform.anchorMax = new Vector2(1f, 1f);
            scrollRectTransform.offsetMin = new Vector2(12f, 46f);
            scrollRectTransform.offsetMax = new Vector2(-12f, -12f);

            _scrollRect = scrollObj.GetComponent<ScrollRect>();
            _scrollRect.horizontal = false;
            _scrollRect.vertical = true;
            _scrollRect.movementType = ScrollRect.MovementType.Clamped;

            GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewport.transform.SetParent(scrollObj.transform, false);
            var vpRect = viewport.GetComponent<RectTransform>();
            vpRect.anchorMin = Vector2.zero;
            vpRect.anchorMax = Vector2.one;
            vpRect.sizeDelta = Vector2.zero;
            _scrollRect.viewport = vpRect;

            GameObject content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(viewport.transform, false);
            var cRect = content.GetComponent<RectTransform>();
            cRect.anchorMin = new Vector2(0f, 0f);
            cRect.anchorMax = new Vector2(1f, 1f);
            cRect.pivot = new Vector2(0f, 0f);
            cRect.sizeDelta = Vector2.zero;
            _scrollRect.content = cRect;

            GameObject logObj = new GameObject("LogText", typeof(RectTransform), typeof(TextMeshProUGUI));
            logObj.transform.SetParent(content.transform, false);
            _chatLogText = logObj.GetComponent<TextMeshProUGUI>();
            _chatLogText.fontSize = 13.5f;
            _chatLogText.alignment = TextAlignmentOptions.BottomLeft;
            _chatLogText.color = MedievalUITheme.IvoryLight;
            _chatLogText.lineSpacing = 1.2f;

            var logRect = logObj.GetComponent<RectTransform>();
            logRect.anchorMin = Vector2.zero;
            logRect.anchorMax = Vector2.one;
            logRect.sizeDelta = Vector2.zero;

            // Chat Input Field Container
            GameObject inputObj = new GameObject("ChatInputField", typeof(RectTransform), typeof(Image));
            inputObj.transform.SetParent(container.transform, false);
            var inRect = inputObj.GetComponent<RectTransform>();
            inRect.anchorMin = new Vector2(0f, 0f);
            inRect.anchorMax = new Vector2(1f, 0f);
            inRect.pivot = new Vector2(0.5f, 0f);
            inRect.anchoredPosition = new Vector2(0f, 10f);
            inRect.sizeDelta = new Vector2(-24f, 32f);

            var inBg = inputObj.GetComponent<Image>();
            MedievalUITheme.ApplyInnerWell(inBg);

            GameObject textAreaObj = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D));
            textAreaObj.transform.SetParent(inputObj.transform, false);
            var textAreaRect = textAreaObj.GetComponent<RectTransform>();
            textAreaRect.anchorMin = Vector2.zero;
            textAreaRect.anchorMax = Vector2.one;
            textAreaRect.offsetMin = new Vector2(8f, 2f);
            textAreaRect.offsetMax = new Vector2(-8f, -2f);

            GameObject textObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            textObj.transform.SetParent(textAreaObj.transform, false);
            var textComp = textObj.GetComponent<TextMeshProUGUI>();
            textComp.fontSize = 13.5f;
            textComp.color = MedievalUITheme.IvoryLight;
            textComp.alignment = TextAlignmentOptions.MidlineLeft;
            var tRect = textObj.GetComponent<RectTransform>();
            tRect.anchorMin = Vector2.zero;
            tRect.anchorMax = Vector2.one;
            tRect.sizeDelta = Vector2.zero;

            GameObject phObj = new GameObject("Placeholder", typeof(RectTransform), typeof(TextMeshProUGUI));
            phObj.transform.SetParent(textAreaObj.transform, false);
            var phComp = phObj.GetComponent<TextMeshProUGUI>();
            phComp.fontSize = 13.5f;
            phComp.color = new Color(0.74f, 0.68f, 0.58f, 0.55f);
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
            _chatInput.onSubmit.AddListener((_) => SubmitMessage());

            // Clean ASCII welcome message (zero Unicode emoji missing-glyph boxes)
            AddSystemMessage("Multiplayer Chat connected. Press [Enter] or click [Chat] to message.");
            SetChatFaded(true);

            // Chat Toggle Button with procedural Chat Scroll icon
            GameObject toggleBtnObj = new GameObject("ChatToggleBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            toggleBtnObj.transform.SetParent(_corner, false);
            var toggleRect = toggleBtnObj.GetComponent<RectTransform>();
            toggleRect.anchorMin = new Vector2(0f, 0f);
            toggleRect.anchorMax = new Vector2(0f, 0f);
            toggleRect.pivot = new Vector2(0f, 0f);
            toggleRect.anchoredPosition = new Vector2(24f, 24f);
            toggleRect.sizeDelta = new Vector2(104f, 34f);

            var toggleBtn = toggleBtnObj.GetComponent<Button>();
            toggleBtn.onClick.AddListener(() =>
            {
                if (!_isOpen) OpenChat();
                else CloseChat();
            });

            GameObject toggleTxtObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            toggleTxtObj.transform.SetParent(toggleBtnObj.transform, false);
            var toggleTxt = toggleTxtObj.GetComponent<TextMeshProUGUI>();
            toggleTxt.text = "<b>Chat</b>";
            toggleTxt.fontSize = 13.5f;
            toggleTxt.alignment = TextAlignmentOptions.Center;
            var tLblRect = toggleTxtObj.GetComponent<RectTransform>();
            tLblRect.anchorMin = Vector2.zero;
            tLblRect.anchorMax = Vector2.one;
            tLblRect.sizeDelta = Vector2.zero;

            MedievalUITheme.ApplyIronButton(toggleBtn, toggleTxt);
            MedievalUITheme.AttachButtonLeftIcon(toggleBtn, MedievalUITheme.IconChat, 18f, 10f);
        }

        public void OpenChat()
        {
            EnsureEventSystem();
            _isOpen = true;
            if (_box != null) _box.SetActive(true);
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
                _boxShownUntil = Time.unscaledTime + MessageSeconds;
                var net = GameNetManager.Instance;
                if (net != null)
                {
                    net.BroadcastChatMessage(text);
                    AddChatMessage(net.LocalPlayerIndex, net.LocalDisplayName, text);
                }
            }
            CloseChat();
        }

        public void ReceiveRemoteMessage(int senderIndex, string senderName, string message)
        {
            AddChatMessage(senderIndex, senderName, message);
            _boxShownUntil = Time.unscaledTime + MessageSeconds;
            SetChatFaded(false);
            if (_autoHideCoroutine != null) StopCoroutine(_autoHideCoroutine);
            _autoHideCoroutine = StartCoroutine(AutoHideChatCoroutine());
        }

        public void AddChatMessage(int playerIndex, string name, string text)
        {
            string colTag = playerIndex == 1 ? $"<color={MedievalUITheme.HexAzure}>" : $"<color={MedievalUITheme.HexCrimson}>";
            string formatted = $"{colTag}<b>[{MedievalUITheme.SanitizeAscii(name)}]</b>:</color> {MedievalUITheme.SanitizeAscii(text)}";
            AppendLog(formatted);
        }

        public void AddSystemMessage(string text)
        {
            string formatted = $"<color={MedievalUITheme.HexGold}><b>[SYSTEM]</b></color> <i>{MedievalUITheme.SanitizeAscii(text)}</i>";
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
                _chatGroup.alpha = faded ? 0.42f : 1f;
            }
        }

        private IEnumerator AutoHideChatCoroutine()
        {
            yield return new WaitForSeconds(MessageSeconds);
            float elapsed = 0f;
            while (elapsed < 1f && !_isOpen)
            {
                if (_chatGroup != null)
                {
                    _chatGroup.alpha = Mathf.Lerp(1f, 0.42f, elapsed);
                }
                elapsed += Time.deltaTime;
                yield return null;
            }
            if (!_isOpen && _chatGroup != null) _chatGroup.alpha = 0.42f;
        }
    }
}
