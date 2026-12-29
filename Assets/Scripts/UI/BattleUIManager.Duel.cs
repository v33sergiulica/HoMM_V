using HommClone.Network;
using HommClone.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HommClone.UI
{
    /// <summary>
    /// What is different at the end of a duel: it can be fought again, and led back to where it was chosen.
    /// </summary>
    public partial class BattleUIManager
    {
        private Button _rematchButton;
        private TextMeshProUGUI _rematchLabel;
        private TextMeshProUGUI _rematchStatus;

        /// <summary>
        /// The time for this turn is over.
        /// </summary>
        public void LoseTurn()
        {
            CloseDialog();
            HideSpellBook();
            LogCombatEvent("The time is up.");
            EndTurnWith(NetBattleActionType.Defend);
        }

        private void AddDuelButtons(Transform window)
        {
            _rematchButton = AddResultButton(window, "REMATCH", new Vector2(-272f, 16f), 120f, Rematch);
            _rematchLabel = _rematchButton.GetComponentInChildren<TextMeshProUGUI>();
            if (DuelLauncher.Kind != DuelKind.AgainstComputer) AddResultButton(window, "LOBBY", new Vector2(-150f, 16f), 110f, ReturnToLobby);
            if (DuelLauncher.Kind != DuelKind.Online) return;

            _rematchStatus = BookParts.Text(window, "RematchStatus", 24f, 0f, 160f, 44f, "", 13f, MedievalUITheme.IvoryLight, TextAlignmentOptions.MidlineLeft);
            RectTransform rect = _rematchStatus.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(24f, 13f);
            _rematchStatus.textWrappingMode = TextWrappingModes.Normal;
            GameNetManager.Instance.RoomChanged += ShowRematchState;
            ShowRematchState();
        }

        private static Button AddResultButton(Transform window, string label, Vector2 position, float width, UnityEngine.Events.UnityAction clicked)
        {
            var buttonObject = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(window, false);
            RectTransform rect = buttonObject.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(width, 38f);
            TextMeshProUGUI text = BookParts.Text(rect, "Label", 0f, 0f, width, 38f, label, 14f, MedievalUITheme.IvoryLight, TextAlignmentOptions.Center);
            Button button = buttonObject.GetComponent<Button>();
            MedievalUITheme.ApplyIronButton(button, text);
            button.onClick.AddListener(clicked);
            return button;
        }

        private static void ReturnToLobby()
        {
            DuelLauncher.ReturnsToLobby = true;
            var battleUI = FindFirstObjectByType<BattleUIManager>();
            if (battleUI != null) battleUI.ReturnToWorldMap();
        }

        /// <summary>
        /// Online both have to want it: the duel starts once the other player is ready as well.
        /// </summary>
        private static void Rematch()
        {
            if (DuelLauncher.Kind != DuelKind.Online) DuelLauncher.Repeat();
            else GameNetManager.Instance.SetReady(!GameNetManager.Instance.IsLocalReady);
        }

        private void ShowRematchState()
        {
            GameNetManager net = GameNetManager.Instance;
            if (_rematchButton == null || net == null) return;
            _rematchButton.interactable = net.IsPeerPresent;
            _rematchLabel.text = net.IsLocalReady ? "CANCEL" : "REMATCH";
            if (!net.IsPeerPresent) _rematchStatus.text = net.IsReconnecting ? "The connection is interrupted." : "The other player has left.";
            else if (net.IsLocalReady) _rematchStatus.text = $"Waiting for {net.PeerDisplayName}...";
            else _rematchStatus.text = net.IsRemoteReady ? $"{net.PeerDisplayName} wants a rematch." : "";
        }

        private void ForgetRematch()
        {
            GameNetManager net = GameNetManager.Instance;
            if (net != null) net.RoomChanged -= ShowRematchState;
        }
    }
}
