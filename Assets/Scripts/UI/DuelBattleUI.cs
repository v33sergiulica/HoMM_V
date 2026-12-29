using HommClone.Creatures;
using HommClone.Interaction;
using HommClone.Network;
using HommClone.Turns;
using HommClone.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HommClone.UI
{
    /// <summary>
    /// What an online duel needs in battle: the time that is left for a turn, and a window while the connection is
    /// interrupted or when the duel cannot go on.
    /// </summary>
    public sealed class DuelBattleUI : MonoBehaviour
    {
        private const int SortingOrder = 130; // Above the pages of heroes and creatures
        private const int HurrySeconds = 10;

        private Canvas _canvas;
        private GameObject _clock;
        private TextMeshProUGUI _clockText;
        private GameObject _window;
        private TextMeshProUGUI _windowText;
        private DuelStop _shownStop;
        private TurnManager _battle;
        private ITimelineParticipant _timedUnit;
        private int _timedTurn;
        private float _timeLeft;

        private static GameNetManager Net => GameNetManager.Instance;

        /// <summary>
        /// Belongs to the battle scene and goes with it.
        /// </summary>
        public static void Create()
        {
            new GameObject("DuelBattleUI").AddComponent<DuelBattleUI>();
            MultiplayerChatUI.GetOrCreateInstance();
        }

        private void Awake()
        {
            var canvasObject = new GameObject("DuelBattle_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            _canvas = canvasObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = SortingOrder;
            MedievalUITheme.ConfigureCanvasScaler(canvasObject.GetComponent<CanvasScaler>());
            _battle = FindFirstObjectByType<TurnManager>();
            CreateClock();
        }

        private void Update()
        {
            if (Net == null) return;
            ShowConnection();
            RunClock();
        }

        // --- Connection ---

        private void ShowConnection()
        {
            if (Net.DuelStop != DuelStop.None)
            {
                if (_shownStop == Net.DuelStop) return;
                _shownStop = Net.DuelStop;
                ShowStop();
            }
            else if (_shownStop == DuelStop.None && Net.IsDuelRunning && Net.IsReconnecting)
            {
                if (_window == null)
                {
                    OpenWindow("Connection interrupted", 300f);
                    DuelLobbyUI.AddButton(_window.transform.GetChild(0), 210f, 226f, 200f, 50f, "Leave", () => Leave(toLobby: false), isDestructive: true);
                }
                _windowText.text = $"Waiting for {Net.PeerDisplayName} to come back.\nThe battle goes on where it stopped.\n\n<b>{Net.ReconnectSecondsLeft} s</b>";
            }
            else if (_shownStop == DuelStop.None) CloseWindow();
        }

        private void ShowStop()
        {
            string name = Net.PeerDisplayName;
            string title = "You win!";
            string text = $"{name} has left the duel.";
            if (Net.DuelStop == DuelStop.OutOfSync)
            {
                title = "The duel has to stop";
                text = "The two PCs no longer show the same battle, so it would not be fair to go on. Nobody wins. You can start again from the lobby.";
            }
            else if (Net.DuelStop == DuelStop.ConnectionLost)
            {
                // Without a network of its own it is this PC that has gone
                bool isOwnFault = !System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable();
                if (isOwnFault) title = "Connection lost";
                text = isOwnFault ? "This PC has no network connection any more." : $"{name} did not come back within {GameNetManager.ReconnectSeconds:0} seconds.";
            }
            OpenWindow(title, 270f);
            _windowText.text = text;
            Transform page = _window.transform.GetChild(0);
            DuelLobbyUI.AddButton(page, 90f, 196f, 200f, 50f, "Main menu", () => Leave(toLobby: false));
            DuelLobbyUI.AddButton(page, 330f, 196f, 200f, 50f, "Lobby", () => Leave(toLobby: true));
        }

        private void OpenWindow(string title, float height)
        {
            CloseWindow();
            _window = new GameObject("Window", typeof(RectTransform), typeof(Image));
            _window.transform.SetParent(_canvas.transform, false);
            WorldDockUI.Stretch(_window.GetComponent<RectTransform>(), 0f);
            _window.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f); // Also keeps clicks away from the battle

            const float width = 620f;
            Image page = BookParts.Picture(_window.transform, "Page", 0f, 0f, width, height, null);
            page.rectTransform.anchorMin = page.rectTransform.anchorMax = page.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            page.rectTransform.anchoredPosition = Vector2.zero;
            MedievalUITheme.ApplyParchmentPanel(page);
            TextMeshProUGUI heading = BookParts.Text(page.transform, "Heading", 30f, 24f, width - 60f, 44f, title, 33f, new Color(0.10f, 0.24f, 0.44f), TextAlignmentOptions.Center);
            heading.fontStyle = FontStyles.Bold | FontStyles.Italic;
            _windowText = BookParts.Text(page.transform, "Text", 40f, 78f, width - 80f, height - 160f, "", 20f, MedievalUITheme.InkDark, TextAlignmentOptions.Center);
            _windowText.textWrappingMode = TextWrappingModes.Normal;
        }

        private void CloseWindow()
        {
            if (_window == null) return;
            Destroy(_window);
            _window = null;
        }

        private static void Leave(bool toLobby)
        {
            DuelLauncher.ReturnsToLobby = toLobby;
            var battleUI = FindFirstObjectByType<BattleUIManager>();
            if (battleUI != null) battleUI.ReturnToWorldMap();
        }

        // --- Time ---

        private void CreateClock()
        {
            Image panel = BookParts.Picture(_canvas.transform, "Clock", 0f, 0f, 130f, 40f, null);
            RectTransform rect = panel.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -62f);
            MedievalUITheme.ApplyIronPanel(panel);
            _clockText = BookParts.Text(rect, "Time", 0f, 0f, 130f, 40f, "", 21f, MedievalUITheme.IvoryLight, TextAlignmentOptions.Center);
            _clockText.fontStyle = FontStyles.Bold;
            _clock = panel.gameObject;
            _clock.SetActive(false);
        }

        /// <summary>
        /// Both players see the clock, but only the one whose turn it is may lose the turn by it.
        /// </summary>
        private void RunClock()
        {
            ITimelineParticipant unit = _battle != null && Net.IsDuelRunning ? _battle.ActiveUnit : null;
            bool isTimed = unit != null && Net.TurnSeconds > 0 && !(unit is CreatureStack stack && stack.ActsOnItsOwn);
            if (_clock.activeSelf != isTimed) _clock.SetActive(isTimed);
            if (!isTimed)
            {
                _timedUnit = null;
                return;
            }
            if (_timedUnit != unit || _timedTurn != _battle.TurnNumber)
            {
                _timedUnit = unit;
                _timedTurn = _battle.TurnNumber;
                _timeLeft = Net.TurnSeconds;
            }

            BattleInteractionManager interaction = BattleInteractionManager.Instance;
            bool isWaiting = !Net.IsPeerPresent || (interaction != null && interaction.IsBusy);
            if (!isWaiting) _timeLeft = Mathf.Max(0f, _timeLeft - Time.unscaledDeltaTime);
            int seconds = Mathf.CeilToInt(_timeLeft);
            _clockText.text = $"{seconds / 60}:{seconds % 60:00}";
            _clockText.color = seconds <= HurrySeconds ? MedievalUITheme.WaxCrimsonBright : MedievalUITheme.IvoryLight;

            if (_timeLeft > 0f || isWaiting || unit.PlayerIndex != Net.LocalPlayerIndex) return;
            var battleUI = FindFirstObjectByType<BattleUIManager>();
            if (battleUI != null) battleUI.LoseTurn();
        }
    }
}
