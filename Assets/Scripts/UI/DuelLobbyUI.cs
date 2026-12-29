using System;
using System.Collections.Generic;
using HommClone.Creatures;
using HommClone.Network;
using HommClone.World;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HommClone.UI
{
    /// <summary>
    /// Where two players arrange a duel: which one, who leads which army, and that both are ready. On one PC there is nothing
    /// to agree on; online the host chooses, and the page shows the other player, the connection and a chat.
    /// </summary>
    public sealed class DuelLobbyUI : MonoBehaviour
    {
        private enum Page
        {
            None,
            Entry,
            SamePc,
            Room
        }

        private const int SortingOrder = 60; // Above the menu, below the page of a creature
        private const float RoomWidth = 1200f;
        private const float RoomHeight = 850f;
        private const float SamePcHeight = 690f;
        private const float SideWidth = 545f;
        private const float SideHeight = 402f;
        private const string AddressKey = "LastMultiplayerIp";

        private static readonly Color HeadingInk = new Color(0.10f, 0.24f, 0.44f);
        private static readonly int[] TurnTimes = { 0, 30, 60, 90 };

        public static DuelLobbyUI Instance { get; private set; }

        private Canvas _canvas;
        private RectTransform _pageRoot;
        private RectTransform _choice; // Everything that depends on the chosen duel
        private Page _page;
        private bool _isHosting;
        private int _duelIndex;
        private bool _isSwapped;

        private TMP_InputField _nameInput;
        private TMP_InputField _addressInput;
        private TMP_InputField _chatInput;
        private TextMeshProUGUI _chatText;
        private ScrollRect _chatScroll;
        private TextMeshProUGUI _status;
        private Button _joinButton;

        /// <summary>
        /// Called when the page is left for the menu.
        /// </summary>
        public Action Closed { get; set; }
        public bool IsOpen => _page != Page.None;

        private static GameNetManager Net => GameNetManager.GetOrCreateInstance();

        public static DuelLobbyUI GetOrCreateInstance()
        {
            if (Instance == null) Instance = new GameObject("DuelLobbyUI").AddComponent<DuelLobbyUI>();
            return Instance;
        }

        private void Awake()
        {
            var canvasObject = new GameObject("DuelLobby_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            _canvas = canvasObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = SortingOrder;
            MedievalUITheme.ConfigureCanvasScaler(canvasObject.GetComponent<CanvasScaler>());
            canvasObject.SetActive(false);

            Net.RoomChanged += HandleRoomChanged;
            Net.ChatChanged += HandleChat;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            GameNetManager net = GameNetManager.Instance;
            if (net == null) return;
            net.RoomChanged -= HandleRoomChanged;
            net.ChatChanged -= HandleChat;
        }

        private void Update()
        {
            if (_page == Page.Room) ShowRoomStatus(); // Counts the seconds while the connection is interrupted
            if (_page == Page.None || Keyboard.current == null) return;
            if (_page == Page.Room)
            {
                if ((Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame) && !BookScreen.IsAnyOpen) SendChat();
                return;
            }
            if (!Keyboard.current.escapeKey.wasPressedThisFrame || MedievalUITheme.WasEscapeConsumedThisFrame || BookScreen.IsAnyOpen) return;
            MedievalUITheme.ConsumeEscapeThisFrame();
            Leave();
        }

        // --- Pages ---

        /// <summary>
        /// Asks for the name, and for the address of the host unless this player is the host.
        /// </summary>
        public void ShowEntry(bool isHost)
        {
            _isHosting = isHost;
            OpenPage(Page.Entry, isHost ? "Host a duel" : "Join a duel", 700f, isHost ? 350f : 430f);
            float y = 112f;
            AddLabel(_pageRoot, "Your name", 60f, y, 200f);
            _nameInput = AddInput(_pageRoot, 270f, y, 370f, GameNetManager.LocalName, isHost ? "Player 1" : "Player 2", GameNetManager.MaxNameLength);
            if (!isHost)
            {
                y += 66f;
                AddLabel(_pageRoot, "Host's address", 60f, y, 200f);
                _addressInput = AddInput(_pageRoot, 270f, y, 370f, PlayerPrefs.GetString(AddressKey, ""), "192.168.0.10", 60);
            }
            y += 62f;
            _status = AddNote(_pageRoot, 60f, y, 580f, 80f, isHost ? "The other player joins with this PC's address, which the next page shows." : "The host sees the address on their page and can tell it to you.");
            AddButton(_pageRoot, 60f, y + 94f, 200f, 52f, "Back", Leave);
            _joinButton = AddButton(_pageRoot, 440f, y + 94f, 200f, 52f, isHost ? "Open" : "Join", isHost ? OpenRoom : Join);
            string failure = Net.TakeFailureText();
            if (failure.Length > 0) ShowProblem(failure);
        }

        public void ShowSamePc()
        {
            _duelIndex = DuelLauncher.DuelIndex;
            _isSwapped = DuelLauncher.IsSwapped;
            OpenPage(Page.SamePc, "Duel on this PC", RoomWidth, SamePcHeight);
            _status = AddNote(_pageRoot, 40f, SamePcHeight - 74f, 340f, 50f, "Player 1 places troops first, then Player 2.");
            ShowChoice();
        }

        public void ShowRoom()
        {
            OpenPage(Page.Room, "Duel lobby", RoomWidth, RoomHeight);
            _status = AddNote(_pageRoot, 400f, 26f, 760f, 50f, "");
            _status.alignment = TextAlignmentOptions.MidlineRight;
            AddChat();
            AddAddress();
            ShowChoice();
            ShowChatLog();
        }

        private void OpenPage(Page page, string title, float width, float height)
        {
            if (_pageRoot != null)
            {
                _pageRoot.gameObject.SetActive(false);
                Destroy(_pageRoot.gameObject);
            }
            _choice = null;
            _page = page;
            _canvas.gameObject.SetActive(true);

            Image background = BookParts.Picture(_canvas.transform, "Page", 0f, 0f, width, height, null);
            MedievalUITheme.ApplyParchmentPanel(background);
            background.raycastTarget = true;
            _pageRoot = background.rectTransform;
            _pageRoot.anchorMin = _pageRoot.anchorMax = _pageRoot.pivot = new Vector2(0.5f, 0.5f);
            _pageRoot.anchoredPosition = Vector2.zero;
            TextMeshProUGUI heading = BookParts.Text(_pageRoot, "Heading", 44f, 26f, 600f, 48f, title, 37f, HeadingInk, TextAlignmentOptions.MidlineLeft);
            heading.fontStyle = FontStyles.Bold | FontStyles.Italic;
        }

        private void Leave()
        {
            if (Net.IsDuelSession) Net.SetModeHotseat();
            Net.TakeFailureText();
            _page = Page.None;
            _canvas.gameObject.SetActive(false);
            Closed?.Invoke();
        }

        // --- Coming together ---

        private void OpenRoom()
        {
            GameNetManager.LocalName = _nameInput.text;
            Net.StartHostMode(GameNetManager.DefaultPort, NetSessionKind.Duel);
            ShowRoom();
        }

        private void Join()
        {
            string address = _addressInput.text.Trim();
            if (address.Length == 0)
            {
                ShowProblem("Type in the address of the host first.");
                return;
            }
            GameNetManager.LocalName = _nameInput.text;
            PlayerPrefs.SetString(AddressKey, address);
            _joinButton.interactable = false;
            _status.color = MedievalUITheme.InkDark;
            _status.text = $"Looking for the host at {MedievalUITheme.SanitizeAscii(address)}...";
            Net.StartClientMode(address, GameNetManager.DefaultPort, NetSessionKind.Duel);
        }

        private void ShowProblem(string text)
        {
            _status.color = MedievalUITheme.WaxCrimsonDark;
            _status.text = MedievalUITheme.SanitizeAscii(text);
        }

        private void HandleRoomChanged()
        {
            if (_page == Page.None || _page == Page.SamePc) return;
            if (!Net.IsDuelSession)
            {
                if (_page == Page.Room) ShowEntry(_isHosting);
                else
                {
                    _joinButton.interactable = true;
                    string failure = Net.TakeFailureText();
                    if (failure.Length > 0) ShowProblem(failure);
                }
                return;
            }
            if (_page == Page.Entry && Net.IsPeerPresent) ShowRoom();
            else if (_page == Page.Room) ShowChoice();
        }

        private void ShowRoomStatus()
        {
            string text;
            Color color = MedievalUITheme.InkDark;
            if (Net.IsPeerPresent) text = $"Connected to {Net.PeerDisplayName}. Both have the same game version.";
            else if (Net.IsReconnecting)
            {
                text = $"The connection to {Net.PeerDisplayName} is interrupted. Trying again for {Net.ReconnectSecondsLeft} s...";
                color = MedievalUITheme.WaxCrimsonDark;
            }
            else text = "Waiting for another player to join...";
            if (_status.text == text) return;
            _status.text = text;
            _status.color = color;
        }

        // --- The duel and its sides ---

        private bool CanChoose => _page == Page.SamePc || Net.CurrentMode == NetGameMode.Host;

        private void ShowChoice()
        {
            bool isRoom = _page == Page.Room;
            if (isRoom)
            {
                _duelIndex = Net.DuelIndex;
                _isSwapped = Net.IsDuelSwapped;
            }
            if (_choice != null)
            {
                _choice.gameObject.SetActive(false);
                Destroy(_choice.gameObject);
            }
            _choice = BookParts.Group(_pageRoot, "Choice", 0f, 0f, 0f, 0f);

            QuickDuel duel = QuickDuelCatalog.Duels[_duelIndex];
            const float row = 92f;
            const float nameWidth = 640f;
            Image box = BookParts.Picture(_choice, "DuelBox", 102f, row, nameWidth, 48f, null);
            MedievalUITheme.StyleParchmentInsetBox(box);
            BookParts.FitLine(AddCentered(_choice, 112f, row, nameWidth - 20f, 48f, duel.name, 21f));
            if (CanChoose)
            {
                AddButton(_choice, 40f, row, 54f, 48f, "<", () => ChooseDuel(-1));
                AddButton(_choice, 750f, row, 54f, 48f, ">", () => ChooseDuel(1));
            }
            if (isRoom)
            {
                string time = Net.TurnSeconds == 0 ? "Turn time: no limit" : $"Turn time: {Net.TurnSeconds} s";
                if (CanChoose) AddButton(_choice, 900f, row, 260f, 48f, time, ChangeTurnTime);
                else AddCentered(_choice, 900f, row, 260f, 48f, time, 19f);
            }

            AddSide(1, 40f, 158f, _isSwapped ? duel.enemy : duel.player);
            AddSide(2, RoomWidth - 40f - SideWidth, 158f, _isSwapped ? duel.player : duel.enemy);

            float bottom = _pageRoot.sizeDelta.y - 78f;
            if (CanChoose) AddButton(_choice, 500f, bottom, 200f, 52f, "Swap sides", SwapSides);
            if (isRoom)
            {
                AddButton(_choice, 40f, bottom, 200f, 52f, "Leave", Leave, isDestructive: true);
                Button ready = AddButton(_choice, 960f, bottom, 200f, 52f, Net.IsLocalReady ? "Not ready" : "Ready", () => Net.SetReady(!Net.IsLocalReady));
                ready.interactable = Net.IsPeerPresent;
            }
            else
            {
                AddButton(_choice, 740f, bottom, 200f, 52f, "Back", Leave);
                AddButton(_choice, 960f, bottom, 200f, 52f, "Fight", () => DuelLauncher.Launch(DuelKind.SamePc, _duelIndex, _isSwapped));
            }
        }

        private void ChooseDuel(int step)
        {
            int count = QuickDuelCatalog.Duels.Length;
            int index = _duelIndex;
            do index = (index + step + count) % count;
            while (QuickDuelCatalog.Duels[index].isLocked);
            Choose(index, _isSwapped);
        }

        private void SwapSides() => Choose(_duelIndex, !_isSwapped);

        private void Choose(int index, bool isSwapped)
        {
            if (_page == Page.Room)
            {
                Net.ArrangeDuel(index, isSwapped, Net.TurnSeconds);
                return;
            }
            _duelIndex = index;
            _isSwapped = isSwapped;
            ShowChoice();
        }

        private void ChangeTurnTime()
        {
            int next = (Array.IndexOf(TurnTimes, Net.TurnSeconds) + 1) % TurnTimes.Length;
            Net.ArrangeDuel(_duelIndex, _isSwapped, TurnTimes[next]);
        }

        private void AddSide(int player, float x, float y, QuickDuelSide side)
        {
            RectTransform section = BookParts.Section(_choice, $"Side{player}", x, y, SideWidth, SideHeight);
            Color playerColor = player == 1 ? new Color(0.42f, 0.68f, 1f) : new Color(1f, 0.47f, 0.42f);
            TextMeshProUGUI who = BookParts.Text(section, "Player", 20f, 10f, 340f, 32f, DescribePlayer(player), 22f, playerColor, TextAlignmentOptions.MidlineLeft);
            who.fontStyle = FontStyles.Bold | FontStyles.Italic;
            BookParts.FitLine(who);
            if (_page == Page.Room) AddReadiness(section, player);

            HeroData hero = side.CreateHero();
            BookSlot.Create(section, "Hero", 20f, 50f, 108f, BookArt.Slot).Show(MedievalUITheme.GetHeroPortraitOrDefault(hero));
            BookParts.Picture(section, "Faction", 142f, 52f, 30f, 30f, MedievalUITheme.GetFactionIcon(side.faction));
            BookParts.Text(section, "HeroName", 180f, 50f, 340f, 34f, side.heroName, 24f, BookParts.Heading, TextAlignmentOptions.MidlineLeft).fontStyle = FontStyles.Bold;
            BookParts.Text(section, "Title", 142f, 86f, 380f, 26f, $"{side.faction}, level {side.level}", 18f, BookParts.Label, TextAlignmentOptions.MidlineLeft);
            BookParts.Text(section, "Stats", 142f, 114f, 380f, 44f,
                $"Attack <color=white>{side.attack}</color>   Defense <color=white>{side.defense}</color>\nSpell Power <color=white>{side.spellPower}</color>   Knowledge <color=white>{side.knowledge}</color>",
                17f, BookParts.Label, TextAlignmentOptions.TopLeft);

            AddArmy(section, side, hero);

            string spells = side.spells.Length > 0 ? side.DescribeSpells() : "none";
            TextMeshProUGUI spellText = BookParts.Text(section, "Spells", 20f, 346f, SideWidth - 40f, 46f, $"<color=white>Spells:</color> {spells}", 15f, BookParts.Label, TextAlignmentOptions.TopLeft);
            spellText.textWrappingMode = TextWrappingModes.Normal;
            spellText.enableAutoSizing = true;
            spellText.fontSizeMax = 15f;
            spellText.fontSizeMin = 10f;
        }

        private void AddArmy(RectTransform section, QuickDuelSide side, HeroData hero)
        {
            const float size = 82f;
            const float gap = 8f;
            List<ArmySlot> army = side.CreateArmy(SaveSystem.GetAllCreatures());
            var troops = new List<TroopEntry>();
            foreach (ArmySlot slot in army) troops.Add(new TroopEntry { Place = troops.Count, Creature = slot.creatureData, Count = slot.count.ToString(), Hero = hero });

            RectTransform places = BookParts.Group(section, "Army", 0f, 168f, SideWidth, size * 2f + gap);
            for (int i = 0; i < 7; i++)
            {
                Vector2 place = BookParts.GetArmyPlace(i, size, gap, SideWidth);
                BookSlot slot = BookSlot.Create(places, $"Troop{i}", place.x, place.y, size, BookArt.Slot);
                if (i >= troops.Count) continue;
                CreatureData creature = troops[i].Creature;
                slot.Show(MedievalUITheme.LoadRealCreaturePortrait(creature) ?? creature.Icon);
                slot.SetCorner(troops[i].Count, 19f);
                int index = i;
                slot.Clicked = slot.RightClicked = () => CreatureInfoUI.GetOrCreateInstance().Show(troops, index, null);
            }
        }

        private string DescribePlayer(int player)
        {
            if (_page == Page.SamePc) return $"Player {player}";
            if (player == Net.LocalPlayerIndex) return $"{Net.LocalDisplayName} (you)";
            return Net.IsPeerPresent || Net.IsReconnecting ? Net.PeerDisplayName : "Nobody yet";
        }

        private void AddReadiness(RectTransform section, int player)
        {
            bool isLocal = player == Net.LocalPlayerIndex;
            if (!isLocal && !Net.IsPeerPresent) return;
            bool isReady = isLocal ? Net.IsLocalReady : Net.IsRemoteReady;
            BookParts.Text(section, "Readiness", SideWidth - 180f, 10f, 160f, 32f, isReady ? "Ready" : "Not ready", 20f,
                isReady ? BookParts.Better : BookParts.Label, TextAlignmentOptions.MidlineRight).fontStyle = FontStyles.Bold;
        }

        // --- Chat and address ---

        private void AddChat()
        {
            RectTransform section = BookParts.Section(_pageRoot, "Chat", 40f, 572f, 730f, 186f);
            RectTransform view = BookParts.Group(section, "View", 16f, 12f, 698f, 116f);
            view.gameObject.AddComponent<RectMask2D>();
            view.gameObject.AddComponent<Image>().color = Color.clear; // Catches the mouse wheel
            _chatText = BookParts.Text(view, "Lines", 0f, 0f, 690f, 0f, "", 17f, BookParts.Heading, TextAlignmentOptions.TopLeft);
            _chatText.textWrappingMode = TextWrappingModes.Normal;
            _chatText.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _chatScroll = view.gameObject.AddComponent<ScrollRect>();
            _chatScroll.content = _chatText.rectTransform;
            _chatScroll.horizontal = false;
            _chatScroll.movementType = ScrollRect.MovementType.Clamped;
            _chatScroll.scrollSensitivity = 24f;
            _chatInput = AddInput(section, 16f, 136f, 574f, "", "Say something...", GameNetManager.MaxChatLength);
            Button send = AddButton(section, 602f, 136f, 112f, 40f, "Send", SendChat);
            MedievalUITheme.ApplyIronButton(send, send.GetComponentInChildren<TextMeshProUGUI>()); // Ink cannot be read on leather
        }

        private void SendChat()
        {
            string text = _chatInput.text.Trim();
            if (text.Length == 0) return;
            _chatInput.text = "";
            _chatInput.ActivateInputField();
            Net.BroadcastChatMessage(text);
        }

        private void HandleChat()
        {
            if (_page == Page.Room) ShowChatLog();
        }

        private void ShowChatLog()
        {
            var lines = new List<string>();
            foreach ((string sender, string text, bool isRemote) in Net.ChatLog) lines.Add($"<color={(isRemote ? "#FF8A7A" : "#8CC4FF")}><b>{sender}:</b></color> {text}");
            _chatText.text = MedievalUITheme.SanitizeAscii(string.Join("\n", lines));
            Canvas.ForceUpdateCanvases();
            _chatScroll.verticalNormalizedPosition = 0f;
        }

        private void AddAddress()
        {
            Image box = BookParts.Picture(_pageRoot, "Address", 790f, 572f, 370f, 186f, null);
            MedievalUITheme.StyleParchmentInsetBox(box);
            bool isHost = Net.CurrentMode == NetGameMode.Host;
            AddCentered(box.transform, 10f, 14f, 350f, 28f, isHost ? "Address for the other player" : "Host's address", 18f);
            TextMeshProUGUI address = AddCentered(box.transform, 10f, 44f, 350f, 44f, isHost ? GameNetManager.FindLocalAddress() : Net.TargetHostIp, 30f);
            address.color = MedievalUITheme.WaxCrimsonDark;
            BookParts.FitLine(address);
            AddNote(box.transform, 20f, 94f, 330f, 84f, isHost
                ? $"Works for PCs in the same network. Over the internet, your router has to forward port {GameNetManager.DefaultPort} to this PC, and the other player needs your public address."
                : "The host chooses the duel. Right-click a troop to see its page.").fontSize = 15f;
        }

        // --- Parts ---

        internal static Button AddButton(Transform parent, float x, float y, float width, float height, string label, Action clicked, bool isDestructive = false)
        {
            Image image = BookParts.Picture(parent, label, x, y, width, height, null);
            image.raycastTarget = true;
            Button button = image.gameObject.AddComponent<Button>();
            TextMeshProUGUI text = BookParts.Text(image.transform, "Label", 6f, 0f, width - 12f, height, label, 20f, Color.white, TextAlignmentOptions.Center);
            BookParts.FitLine(text);
            MedievalUITheme.ApplyScrollButton(button, text, isDestructive);
            button.onClick.AddListener(() =>
            {
                if (Audio.AudioManager.Instance != null) Audio.AudioManager.Instance.PlayButtonClickSound();
                clicked();
            });
            return button;
        }

        private static TextMeshProUGUI AddCentered(Transform parent, float x, float y, float width, float height, string text, float size)
        {
            TextMeshProUGUI label = BookParts.Text(parent, "Text", x, y, width, height, text, size, MedievalUITheme.InkDark, TextAlignmentOptions.Center);
            label.fontStyle = FontStyles.Bold;
            return label;
        }

        private static void AddLabel(Transform parent, string text, float x, float y, float width) =>
            BookParts.Text(parent, text, x, y, width, 44f, text, 22f, MedievalUITheme.InkDark, TextAlignmentOptions.MidlineLeft).fontStyle = FontStyles.Bold;

        private static TextMeshProUGUI AddNote(Transform parent, float x, float y, float width, float height, string text)
        {
            TextMeshProUGUI note = BookParts.Text(parent, "Note", x, y, width, height, text, 18f, MedievalUITheme.InkDark, TextAlignmentOptions.MidlineLeft);
            note.textWrappingMode = TextWrappingModes.Normal;
            return note;
        }

        private static TMP_InputField AddInput(Transform parent, float x, float y, float width, string text, string hint, int maxLength)
        {
            const float height = 40f;
            Image background = BookParts.Picture(parent, "Input", x, y, width, height, null);
            background.raycastTarget = true;
            var input = background.gameObject.AddComponent<TMP_InputField>();
            RectTransform area = BookParts.Group(background.transform, "Text Area", 12f, 0f, width - 24f, height);
            area.gameObject.AddComponent<RectMask2D>();
            TextMeshProUGUI placeholder = BookParts.Text(area, "Placeholder", 0f, 0f, width - 24f, height, hint, 18f, Color.white, TextAlignmentOptions.MidlineLeft);
            placeholder.fontStyle = FontStyles.Italic;
            TextMeshProUGUI content = BookParts.Text(area, "Text", 0f, 0f, width - 24f, height, "", 19f, Color.white, TextAlignmentOptions.MidlineLeft);
            content.textWrappingMode = TextWrappingModes.NoWrap;
            content.richText = false;
            input.textViewport = area;
            input.textComponent = content;
            input.placeholder = placeholder;
            input.targetGraphic = background;
            input.characterLimit = maxLength;
            input.lineType = TMP_InputField.LineType.SingleLine;
            MedievalUITheme.StyleParchmentInputField(input);
            input.text = text;
            return input;
        }
    }
}
