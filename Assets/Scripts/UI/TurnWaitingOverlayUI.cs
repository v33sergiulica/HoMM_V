using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using Unity.Netcode;
using HommClone.World;
using HommClone.Network;

namespace HommClone.UI
{
    /// <summary>
    /// Full-screen black waiting overlay screen.
    /// Displayed during Multiplayer when it is not the local player's turn.
    /// Blocks all map interaction, prevents revealing enemy movement, and indicates whose turn it is.
    /// </summary>
    public class TurnWaitingOverlayUI : MonoBehaviour
    {
        public static TurnWaitingOverlayUI Instance { get; private set; }

        private GameObject _canvasObj;
        private CanvasGroup _canvasGroup;
        private TextMeshProUGUI _titleText;
        private TextMeshProUGUI _playerStatusText;
        private TextMeshProUGUI _timelineText;
        private TextMeshProUGUI _spinnerDotText;
        private TextMeshProUGUI _netStatusText;
        private Button _btnForcePass;

        private bool _isShowing = false;
        private Coroutine _spinnerCoroutine;

        public bool IsShowing => _isShowing;

        public static TurnWaitingOverlayUI GetOrCreateInstance()
        {
            if (Instance == null)
            {
                Instance = FindFirstObjectByType<TurnWaitingOverlayUI>();
                if (Instance == null)
                {
                    GameObject go = new GameObject("TurnWaitingOverlayUI");
                    Instance = go.AddComponent<TurnWaitingOverlayUI>();
                }
            }
            return Instance;
        }

        private void Awake()
        {
            if (Instance == null) Instance = this;
            else if (Instance != this) { Destroy(gameObject); return; }
        }

        private void Start()
        {
            CreateOverlayUI();
        }

        private void Update()
        {
            if (_isShowing && _netStatusText != null)
            {
                UpdateNetworkStatusText();
            }
        }

        private void UpdateNetworkStatusText()
        {
            var net = GameNetManager.Instance;
            if (net == null) return;

            string status = "";
            if (net.CurrentMode == NetGameMode.Host)
            {
                status = net.IsConnected
                    ? $"<color=#00FF88>● HOST (Port {net.TargetPort})</color> | Player 2 Connected!"
                    : $"<color=#FFAA00>● HOST (Port {net.TargetPort})</color> | Waiting for Player 2 to join...";
            }
            else if (net.CurrentMode == NetGameMode.Client)
            {
                status = net.IsConnected 
                    ? "<color=#00FF88>● CONNECTED TO HOST (Player 1)</color>" 
                    : $"<color=#FFAA00>○ CONNECTING TO HOST ({net.TargetHostIp}:{net.TargetPort})...</color>";
            }
            else
            {
                status = "<color=#AAAAAA>HOTSEAT MODE (Single PC)</color>";
            }

            _netStatusText.text = $"<size=80%>{status}</size>";
        }

        private void CreateOverlayUI()
        {
            if (_canvasObj != null) return;

            _canvasObj = new GameObject("TurnWaitingOverlay_Canvas");
            _canvasObj.transform.SetParent(transform, false);

            Canvas canvas = _canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 95; // Above adventure HUD, below system modal

            CanvasScaler scaler = _canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            _canvasObj.AddComponent<GraphicRaycaster>();
            _canvasGroup = _canvasObj.AddComponent<CanvasGroup>();

            // Full-screen backdrop
            GameObject backdrop = new GameObject("Backdrop");
            backdrop.transform.SetParent(_canvasObj.transform, false);
            var bRect = backdrop.AddComponent<RectTransform>();
            bRect.anchorMin = Vector2.zero;
            bRect.anchorMax = Vector2.one;
            bRect.sizeDelta = Vector2.zero;

            var bgImg = backdrop.AddComponent<Image>();
            bgImg.color = new Color(0.01f, 0.01f, 0.02f, 1f); // 100% Solid dark black backdrop

            // Center Info Card
            GameObject cardObj = new GameObject("Card");
            cardObj.transform.SetParent(backdrop.transform, false);
            var cRect = cardObj.AddComponent<RectTransform>();
            cRect.anchorMin = new Vector2(0.5f, 0.5f);
            cRect.anchorMax = new Vector2(0.5f, 0.5f);
            cRect.sizeDelta = new Vector2(820, 480);

            var cImg = cardObj.AddComponent<Image>();
            cImg.color = new Color(0.06f, 0.08f, 0.12f, 0.95f);

            var vLayout = cardObj.AddComponent<VerticalLayoutGroup>();
            vLayout.padding = new RectOffset(40, 40, 30, 30);
            vLayout.spacing = 14;
            vLayout.childAlignment = TextAnchor.MiddleCenter;
            vLayout.childControlWidth = true;
            vLayout.childControlHeight = false;

            // 1. Spinner Indicator
            _spinnerDotText = CreateText("Spinner", cardObj.transform, "<b>[ . . . ]</b>", 28, 36);
            _spinnerDotText.color = new Color(0.9f, 0.75f, 0.2f);
            _spinnerDotText.alignment = TextAlignmentOptions.Center;

            // 2. Main Title
            _titleText = CreateText("Title", cardObj.transform, "<b><color=#FFD700>WAITING FOR OPPONENT</color></b>", 34, 46);
            _titleText.alignment = TextAlignmentOptions.Center;

            // 3. Player Status Text
            _playerStatusText = CreateText("Status", cardObj.transform, "<color=#44AAFF><b>[ PLAYER 1 - HAVEN ]</b></color> is planning their turn...", 22, 38);
            _playerStatusText.alignment = TextAlignmentOptions.Center;

            // 4. Timeline (Day / Week / Month)
            _timelineText = CreateText("Timeline", cardObj.transform, "<color=#AAAAAA>Day 1 (Month 1, Week 1)</color>", 18, 28);
            _timelineText.alignment = TextAlignmentOptions.Center;

            // 5. Network Status Badge
            _netStatusText = CreateText("NetStatus", cardObj.transform, "<color=#00FF88>● SERVER HOST (Port 7777)</color>", 17, 26);
            _netStatusText.alignment = TextAlignmentOptions.Center;

            // 6. Tactical Tip
            var tipText = CreateText("Tip", cardObj.transform, "<size=80%><color=#778899>Tip: Think about resource allocation and building priorities for your next turn.</color></size>", 15, 26);
            tipText.alignment = TextAlignmentOptions.Center;

            // 7. Force Turn / Pass Button (Emergency Override)
            GameObject btnObj = new GameObject("BtnForceTurn");
            btnObj.transform.SetParent(cardObj.transform, false);
            var btnRect = btnObj.AddComponent<RectTransform>();
            btnRect.sizeDelta = new Vector2(340, 44);
            var btnLayout = btnObj.AddComponent<LayoutElement>();
            btnLayout.minHeight = 44;
            btnLayout.preferredHeight = 44;
            btnLayout.flexibleWidth = 0;

            var btnImg = btnObj.AddComponent<Image>();
            btnImg.color = new Color(0.25f, 0.45f, 0.65f, 0.9f);

            _btnForcePass = btnObj.AddComponent<Button>();
            _btnForcePass.onClick.AddListener(OnForcePassClicked);

            var btnTxt = CreateText("Label", btnObj.transform, "<b>[ CLAIM TURN / FORCE PASS ]</b>", 17, 44);
            btnTxt.alignment = TextAlignmentOptions.Center;
            btnTxt.color = Color.white;

            // Default hidden
            _canvasGroup.alpha = 0f;
            _canvasGroup.blocksRaycasts = false;
            _canvasGroup.interactable = false;
            _canvasObj.SetActive(false);
        }

        private void OnForcePassClicked()
        {
            Debug.Log("[TurnWaitingOverlayUI] Force Pass clicked! Switching turn to local player...");
            var gdm = GameDataManager.GetOrCreateInstance();
            var net = GameNetManager.GetOrCreateInstance();
            if (gdm != null && net != null)
            {
                gdm.activePlayerIndex = net.LocalPlayerIndex;
                net.BroadcastTurnToAll();

                var mapMan = WorldMapManager.Instance ?? FindFirstObjectByType<WorldMapManager>();
                if (mapMan != null)
                {
                    mapMan.FocusCameraOnActiveHero();
                    mapMan.UpdateUI();
                }

                HideWaiting();
            }
        }

        public void ShowWaiting(int activePlayerIndex, int day, int week, int month)
        {
            if (_canvasObj == null) CreateOverlayUI();

            _isShowing = true;
            _canvasObj.SetActive(true);

            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 1f;
                _canvasGroup.blocksRaycasts = true;
                _canvasGroup.interactable = true;
            }

            string pTag = activePlayerIndex == 1 
                ? "<color=#44AAFF><b>[ PLAYER 1 - HAVEN ]</b></color>" 
                : "<color=#FF5555><b>[ PLAYER 2 - NECROPOLIS ]</b></color>";

            if (_playerStatusText != null)
            {
                _playerStatusText.text = $"{pTag} is making their move...";
            }

            if (_timelineText != null)
            {
                _timelineText.text = $"<color=#88DDFF>Day {day}</color> <size=85%>(Month {month}, Week {week})</size>";
            }

            UpdateNetworkStatusText();

            if (_spinnerCoroutine != null) StopCoroutine(_spinnerCoroutine);
            _spinnerCoroutine = StartCoroutine(SpinnerRoutine());
        }

        public void HideWaiting()
        {
            _isShowing = false;

            if (_spinnerCoroutine != null)
            {
                StopCoroutine(_spinnerCoroutine);
                _spinnerCoroutine = null;
            }

            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 0f;
                _canvasGroup.blocksRaycasts = false;
                _canvasGroup.interactable = false;
            }

            if (_canvasObj != null)
            {
                _canvasObj.SetActive(false);
            }
        }

        private IEnumerator SpinnerRoutine()
        {
            int step = 0;
            string[] dots = new string[] { "[ .     ]", "[ . .   ]", "[ . . . ]", "[   . . ]", "[     . ]" };
            while (_isShowing)
            {
                if (_spinnerDotText != null)
                {
                    _spinnerDotText.text = $"<b>{dots[step % dots.Length]}</b>";
                }
                step++;
                yield return new WaitForSecondsRealtime(0.4f);
            }
        }

        private static TextMeshProUGUI CreateText(string name, Transform parent, string text, float fontSize, float minHeight)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.sizeDelta = new Vector2(740, minHeight);

            var layout = go.AddComponent<LayoutElement>();
            layout.minHeight = minHeight;
            layout.preferredHeight = minHeight;
            layout.flexibleHeight = 0;

            var txt = go.AddComponent<TextMeshProUGUI>();
            txt.text = text;
            txt.fontSize = fontSize;
            txt.color = Color.white;
            txt.raycastTarget = false;
            return txt;
        }
    }
}
