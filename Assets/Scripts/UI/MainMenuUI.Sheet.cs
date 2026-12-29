using System;
using System.Collections.Generic;
using HommClone.Network;
using HommClone.World;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HommClone.UI
{
    /// <summary>
    /// The parchment sheet of the main menu, after Heroes of Might and Magic V. Its entries lead to another list on the same
    /// sheet or to one of the panels.
    /// </summary>
    public partial class MainMenuUI
    {
        private enum SheetPage
        {
            Main,
            SinglePlayer,
            MultiPlayer,
            HotSeat,
            Duel,
            OnlineMatch
        }

        private const float SheetWidth = 400f;
        private const float SheetHeight = 400f;
        private const float EntryHeight = 46f;

        private static readonly Color EntryInk = new Color(0.10f, 0.24f, 0.44f);
        private static readonly Color EntryHover = new Color(0.62f, 0.16f, 0.08f);
        private static readonly Color EntryUnusable = new Color(0.42f, 0.36f, 0.28f, 0.6f);

        private SheetPage _sheetPage;
        private RectTransform _sheetEntries;
        private GameObject _creditsPanel;

        private void BuildMenuSheet()
        {
            if (mainPanel == null) return;
            if (mainPanel.TryGetComponent(out LayoutGroup layout)) layout.enabled = false;
            foreach (Button old in new[] { btnCampaign, btnMultiplayer, btnDuel, btnLoad, btnSettings, btnQuit })
            {
                if (old != null) old.gameObject.SetActive(false); // The scene still has the buttons of the former menu
            }

            RectTransform sheet = mainPanel.GetComponent<RectTransform>();
            sheet.anchorMin = sheet.anchorMax = sheet.pivot = new Vector2(1f, 0f);
            sheet.anchoredPosition = new Vector2(-64f, 56f);
            sheet.sizeDelta = new Vector2(SheetWidth, SheetHeight);
            MedievalUITheme.ApplyParchmentPanel(mainPanel.GetComponent<Image>());
            ShowSheet(SheetPage.Main);
        }

        private void ShowSheet(SheetPage page)
        {
            _sheetPage = page;
            if (_sheetEntries != null)
            {
                _sheetEntries.gameObject.SetActive(false);
                Destroy(_sheetEntries.gameObject);
            }
            _sheetEntries = BookParts.Group(mainPanel.transform, "Entries", 0f, 0f, SheetWidth, SheetHeight);

            List<(string label, Action action)> entries = GetEntries(page);
            float height = entries.Count * EntryHeight + (page == SheetPage.Main ? 0f : EntryHeight);
            float y = (SheetHeight - height) * 0.5f;
            if (page != SheetPage.Main)
            {
                TextMeshProUGUI title = BookParts.Text(_sheetEntries, "Title", 52f, y - 6f, SheetWidth - 104f, 34f, GetTitle(page), 24f, MedievalUITheme.WaxCrimsonDark, TextAlignmentOptions.MidlineLeft);
                title.fontStyle = FontStyles.Bold | FontStyles.Italic;
                Image line = BookParts.Picture(_sheetEntries, "Line", 44f, y + 29f, SheetWidth - 88f, 8f, MedievalUITheme.OrnateDividerSprite);
                line.preserveAspect = false;
                y += EntryHeight;
            }
            foreach ((string label, Action action) in entries)
            {
                AddEntry(label, action, y);
                y += EntryHeight;
            }
        }

        private List<(string, Action)> GetEntries(SheetPage page)
        {
            (string, Action) back = ("Back", GoBack);
            switch (page)
            {
                case SheetPage.SinglePlayer:
                    return new List<(string, Action)>
                    {
                        ("New Game", ShowGameSetupPanel), ("Load Game", ShowLoadGamePanel), ("Quick Duel", ShowDuelSetupPanel),
                        ("Challenges", ShowChallengesPanel), ("Bestiary", ShowBestiaryPanel), back
                    };
                case SheetPage.MultiPlayer:
                    return new List<(string, Action)>
                    {
                        ("Hot-seat", () => ShowSheet(SheetPage.HotSeat)), ("Duel", () => ShowSheet(SheetPage.Duel)),
                        ("Online Match", () => ShowSheet(SheetPage.OnlineMatch)), back
                    };
                case SheetPage.HotSeat:
                    return new List<(string, Action)> { ("New Game", ShowGameSetupPanel), ("Load Game", ShowLoadGamePanel), back };
                case SheetPage.Duel:
                    return new List<(string, Action)>
                    {
                        ("On this PC", () => OpenDuelLobby(lobby => lobby.ShowSamePc())),
                        ("Host a duel", () => OpenDuelLobby(lobby => lobby.ShowEntry(isHost: true))),
                        ("Join a duel", () => OpenDuelLobby(lobby => lobby.ShowEntry(isHost: false))), back
                    };
                case SheetPage.OnlineMatch:
                    // A saved match cannot be continued online yet: the other player would have no way back into it
                    return new List<(string, Action)> { ("New Game", ShowMultiplayerPanel), ("Load Game", null), back };
                default:
                    return new List<(string, Action)>
                    {
                        ("Single Player", () => ShowSheet(SheetPage.SinglePlayer)), ("Multi Player", () => ShowSheet(SheetPage.MultiPlayer)),
                        ("Options", ShowSettingsPanel), ("Credits", ShowCreditsPanel), ("Quit", QuitGame)
                    };
            }
        }

        private static string GetTitle(SheetPage page) => page switch
        {
            SheetPage.SinglePlayer => "Single Player",
            SheetPage.MultiPlayer => "Multi Player",
            SheetPage.HotSeat => "Hot-seat",
            SheetPage.OnlineMatch => "Online Match",
            _ => page.ToString()
        };

        /// <param name="action">Null for something that is not possible yet.</param>
        private void AddEntry(string label, Action action, float y)
        {
            TextMeshProUGUI text = BookParts.Text(_sheetEntries, label, 52f, y, SheetWidth - 104f, EntryHeight, label, 31f, Color.white, TextAlignmentOptions.MidlineLeft);
            text.fontStyle = FontStyles.Bold | FontStyles.Italic;
            text.raycastTarget = true;

            Button button = text.gameObject.AddComponent<Button>();
            button.targetGraphic = text;
            button.interactable = action != null;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            ColorBlock colors = button.colors;
            colors.normalColor = colors.selectedColor = EntryInk;
            colors.highlightedColor = colors.pressedColor = EntryHover;
            colors.disabledColor = EntryUnusable;
            colors.fadeDuration = 0f; // A new page would fade in from white
            button.colors = colors;
            if (action != null) button.onClick.AddListener(() =>
            {
                if (Audio.AudioManager.Instance != null) Audio.AudioManager.Instance.PlayButtonClickSound();
                action();
            });
        }

        private void GoBack() => ShowSheet(_sheetPage == SheetPage.HotSeat || _sheetPage == SheetPage.Duel || _sheetPage == SheetPage.OnlineMatch
            ? SheetPage.MultiPlayer
            : SheetPage.Main);

        private void GoBackOnEscape()
        {
            if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame || MedievalUITheme.WasEscapeConsumedThisFrame) return;
            if (mainPanel != null && mainPanel.activeSelf)
            {
                if (_sheetPage != SheetPage.Main) GoBack();
            }
            else if (IsAnySubPanelOpen()) ShowMainPanel();
        }

        private bool IsAnySubPanelOpen()
        {
            foreach (GameObject panel in new[] { gameSetupPanel, loadGamePanel, duelSetupPanel, multiplayerPanel, settingsPanel, _savedMapsPanel, _creditsPanel })
            {
                if (panel != null && panel.activeSelf) return true;
            }
            return false;
        }

        // --- Duels ---

        private void OpenDuelLobby(Action<DuelLobbyUI> show)
        {
            HideAllPanels();
            DuelLobbyUI lobby = DuelLobbyUI.GetOrCreateInstance();
            lobby.Closed = ShowMainPanel;
            show(lobby);
        }

        /// <summary>
        /// After a duel: back to the page where it was chosen. Also tells why an online game came to nothing.
        /// </summary>
        private void ReturnFromDuel()
        {
            GameNetManager net = GameNetManager.Instance;
            if (DuelLauncher.ReturnsToLobby)
            {
                DuelLauncher.ReturnsToLobby = false;
                ShowSheet(SheetPage.Duel);
                if (DuelLauncher.Kind == DuelKind.SamePc) OpenDuelLobby(lobby => lobby.ShowSamePc());
                else if (net != null && net.ReturnToRoom()) OpenDuelLobby(lobby => lobby.ShowRoom());
                else OpenDuelLobby(lobby => lobby.ShowEntry(isHost: false));
                return;
            }
            string failure = net != null ? net.TakeFailureText() : "";
            if (failure.Length > 0) WorldNotificationUI.ShowNotification("ONLINE MATCH", failure, accentColor: new Color(0.95f, 0.35f, 0.25f));
        }

        // --- Credits ---

        private void ShowCreditsPanel()
        {
            HideAllPanels();
            if (_creditsPanel == null) _creditsPanel = CreateCreditsPanel();
            _creditsPanel.SetActive(true);
        }

        private GameObject CreateCreditsPanel()
        {
            var panel = new GameObject("CreditsPanel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(mainPanel.transform.parent, false);
            PlaceCentered(panel.GetComponent<RectTransform>(), Vector2.zero, new Vector2(720f, 440f));
            MedievalUITheme.ApplyParchmentModalBackdrop(panel);

            TextMeshProUGUI title = BookParts.Text(panel.transform, "Heading", 40f, 34f, 640f, 48f, "Credits", 37f, EntryInk, TextAlignmentOptions.Center);
            title.fontStyle = FontStyles.Bold | FontStyles.Italic;
            BookParts.Picture(panel.transform, "Line", 80f, 90f, 560f, 10f, MedievalUITheme.OrnateDividerSprite).preserveAspect = false;
            TextMeshProUGUI text = BookParts.Text(panel.transform, "Text", 60f, 116f, 600f, 210f,
                "A fan-made game after <b>Heroes of Might and Magic V</b>, built from scratch in Unity as a personal project.\n\n" +
                "Heroes of Might and Magic is a trademark of Ubisoft Entertainment. This project is not connected to Ubisoft and is not for sale.",
                21f, MedievalUITheme.InkDark, TextAlignmentOptions.Top);
            text.textWrappingMode = TextWrappingModes.Normal;

            DuelLobbyUI.AddButton(panel.transform, 260f, 352f, 200f, 50f, "Back", ShowMainPanel);
            return panel;
        }
    }
}
