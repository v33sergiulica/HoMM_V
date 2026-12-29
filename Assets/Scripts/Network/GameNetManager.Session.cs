using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using HommClone.Combat.Sync;
using HommClone.World;
using UnityEngine;

namespace HommClone.Network
{
    /// <summary>
    /// What the two players came together for.
    /// </summary>
    public enum NetSessionKind
    {
        OnlineMatch,
        Duel
    }

    public enum DuelStop
    {
        None,
        OpponentLeft,
        ConnectionLost,
        OutOfSync
    }

    /// <summary>
    /// The first thing both games tell each other. They only play if they are the same.
    /// </summary>
    [Serializable]
    public class NetHelloData
    {
        public int protocol;
        public string version;
        public int rules;
        public int sessionKind;
        public string playerName;
        public int roomId;   // Chosen by the host; a player who comes back knows it
        public int duelId;   // The battle this game knows of
        public int received; // How many of its messages have arrived
    }

    /// <summary>
    /// What the host has chosen for the next duel.
    /// </summary>
    [Serializable]
    public class NetDuelRoomData
    {
        public int duelIndex;
        public bool isSwapped;
        public int turnSeconds;
        public bool isHostReady;
        public int duelId; // Only set to start the battle
    }

    [Serializable]
    public class NetTurnCheckData
    {
        public int turn;
        public int state;
    }

    /// <summary>
    /// Who is at the other end and whether they are still there, and the room in which two players arrange duels.
    /// The messages of a duel are numbered and kept, so that a lost connection only interrupts it.
    /// </summary>
    public partial class GameNetManager
    {
        public const ushort DefaultPort = 7777;
        public const float ReconnectSeconds = 60f;
        public const int MaxNameLength = 20;
        public const int MaxChatLength = 200;

        private const int MaxChatLines = 50;
        private const int ProtocolNumber = 2; // Raise it whenever the messages change
        private const int HeartbeatMilliseconds = 1000;
        private const int SilenceMilliseconds = 8000;
        private const float HelloSeconds = 30f; // The other game may be loading the map first
        private const string NameKey = "MultiplayerName";
        private const int NumberedHeader = 9; // Duel, number, kind of message

        private NetSessionKind _sessionKind;
        private bool _isPeerVerified;
        private bool _hasPeerLeft;
        private float _helloDeadline;
        private float _reconnectUntil;
        private long _lastHeard;
        private static readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();
        private int _roomId;
        private static string _localName; // Two copies of the game on one PC share what is saved

        // The battle of the duel. It is kept after its end, in case the other game has missed the last messages
        private int _duelId;
        private bool _isAtBattle; // From its start until the player leaves its result
        private int _receivedInDuel;
        private readonly List<byte[]> _sentInDuel = new List<byte[]>();
        private readonly Dictionary<int, int> _ownTurnStates = new Dictionary<int, int>();
        private readonly Dictionary<int, int> _remoteTurnStates = new Dictionary<int, int>();
        private string _lastTurnDescription = "";
        private readonly List<(string, string, bool)> _chatLog = new List<(string, string, bool)>();

        /// <summary>
        /// Something about the room, the other player or the duel is different now.
        /// </summary>
        public event Action RoomChanged;
        public event Action ChatChanged;

        /// <summary>
        /// What was said in this session: name, text, and whether it came from the other player.
        /// </summary>
        public IReadOnlyList<(string sender, string text, bool isRemote)> ChatLog => _chatLog;

        public bool IsDuelSession => _currentMode != NetGameMode.Hotseat && _sessionKind == NetSessionKind.Duel;

        /// <summary>
        /// Whether the other player is there and has the same game.
        /// </summary>
        public bool IsPeerPresent => _isConnected && _isPeerVerified;
        public string PeerName { get; private set; } = "";

        private string FailureText { get; set; } = "";
        public int DuelIndex { get; private set; }
        public bool IsDuelSwapped { get; private set; }
        public int TurnSeconds { get; private set; }
        public bool IsLocalReady { get; private set; }
        public bool IsRemoteReady { get; private set; }
        public bool IsDuelRunning { get; private set; }
        public DuelStop DuelStop { get; private set; }

        /// <summary>
        /// Whether the connection broke off and may come back.
        /// </summary>
        public bool IsReconnecting => IsDuelSession && !IsPeerPresent && !_hasPeerLeft && _reconnectUntil > 0f;
        public int ReconnectSecondsLeft => Mathf.Max(0, Mathf.CeilToInt(_reconnectUntil - Time.unscaledTime));

        /// <summary>
        /// How this player is called online.
        /// </summary>
        public static string LocalName
        {
            get => _localName ??= CleanName(PlayerPrefs.GetString(NameKey, ""));
            set
            {
                _localName = CleanName(value);
                PlayerPrefs.SetString(NameKey, _localName);
            }
        }

        public string LocalDisplayName => LocalName.Length > 0 ? LocalName : $"Player {_localPlayerIndex}";
        public string PeerDisplayName => PeerName.Length > 0 ? PeerName : $"Player {3 - _localPlayerIndex}";

        /// <summary>
        /// Text without line breaks and without the tags that would format it.
        /// </summary>
        private static string CleanText(string text, int maxLength)
        {
            if (text == null) return "";
            text = text.Replace('<', '(').Replace('>', ')').Replace('\n', ' ').Replace('\r', ' ').Trim();
            return text.Length > maxLength ? text.Substring(0, maxLength) : text;
        }

        private void AddToChat(string sender, string text, bool isRemote)
        {
            _chatLog.Add((sender, text, isRemote));
            if (_chatLog.Count > MaxChatLines) _chatLog.RemoveAt(0);
            ChatChanged?.Invoke();
        }

        private static string CleanName(string name) => CleanText(name, MaxNameLength);

        // --- Session ---

        private void BeginSession(NetSessionKind kind)
        {
            _sessionKind = kind;
            FailureText = "";
            _roomId = _currentMode == NetGameMode.Host ? GenerateNonZeroBattleSeed() : 0;
            DuelIndex = 0;
            IsDuelSwapped = false;
            TurnSeconds = 0;
            Application.runInBackground = true; // Otherwise the game stands still while its window is not in front
        }

        private void ResetSession()
        {
            _isPeerVerified = false;
            _hasPeerLeft = false;
            _reconnectUntil = 0f;
            _roomId = 0;
            _chatLog.Clear();
            PeerName = "";
            IsLocalReady = false;
            IsRemoteReady = false;
            ForgetDuel();
            Application.runInBackground = false;
        }

        private void ForgetDuel()
        {
            _duelId = 0;
            _receivedInDuel = 0;
            _sentInDuel.Clear();
            _ownTurnStates.Clear();
            _remoteTurnStates.Clear();
            IsDuelRunning = false;
            DuelStop = DuelStop.None;
            _isAtBattle = false;
        }

        /// <summary>
        /// Ends the session, for a reason that the player should read.
        /// </summary>
        private void Fail(string reason)
        {
            bool wasDuel = IsDuelSession;
            Debug.LogWarning($"[GameNetManager] {reason}");
            SetModeHotseat();
            FailureText = reason;
            if (wasDuel) RoomChanged?.Invoke();
            else
            {
                UpdateTurnWaitingScreen(announceIfMyTurn: false);
                UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenuScene"); // It shows the reason
            }
        }

        /// <summary>
        /// The reason why the last session failed, once.
        /// </summary>
        public string TakeFailureText()
        {
            string text = FailureText;
            FailureText = "";
            return text;
        }

        /// <summary>
        /// Tells the other player that this one leaves on purpose, so that they need not wait.
        /// </summary>
        private void SayGoodbye()
        {
            if (!IsDuelSession || !IsPeerPresent) return;
            ConcurrentQueue<OutboundPacket> queue = _outboundQueue;
            bool hasFinished = _duelId != 0 && !IsDuelRunning && DuelStop == DuelStop.None;
            SendPacket(NetPacketType.Goodbye, new[] { (byte)(hasFinished ? 1 : 0) });
            for (int i = 0; i < 30 && queue != null && !queue.IsEmpty; i++) Thread.Sleep(10);
            Thread.Sleep(30); // The last message is still being written when the queue is empty
        }

        private void OnApplicationQuit() => StopNetworking();

        /// <summary>
        /// Looks after the connection: a silent player counts as gone, and nobody is waited for forever.
        /// </summary>
        private void WatchConnection()
        {
            if (_isConnected)
            {
                if (!_isPeerVerified && Time.unscaledTime > _helloDeadline) HandleUnfitPeer("The other player's game is a different version, or not this game at all.");
                else if (Clock.ElapsedMilliseconds - Interlocked.Read(ref _lastHeard) > SilenceMilliseconds)
                {
                    HandlePeerDisconnected(_activeSessionId, "The other player does not answer any more.", notifyUser: true);
                }
                return;
            }

            if (_reconnectUntil <= 0f || Time.unscaledTime < _reconnectUntil || !IsDuelSession) return;
            _reconnectUntil = 0f;
            if (IsDuelRunning) StopDuel(DuelStop.ConnectionLost);
            else if (_currentMode == NetGameMode.Client && !_isAtBattle) Fail("The connection to the host was lost.");
            else RoomChanged?.Invoke();
        }

        // --- Meeting ---

        private void HandlePeerConnected(int sessionId)
        {
            if (_activeSessionId != sessionId) return;
            LastDisconnectReason = string.Empty;
            _isPeerVerified = false;
            _helloDeadline = Time.unscaledTime + HelloSeconds;
            SendJson(NetPacketType.Hello, new NetHelloData
            {
                protocol = ProtocolNumber,
                version = Application.version,
                rules = GameRules.Fingerprint,
                sessionKind = (int)_sessionKind,
                playerName = LocalName,
                roomId = _roomId,
                duelId = _duelId,
                received = _receivedInDuel
            });
        }

        private void HandleHello(NetHelloData hello)
        {
            if (!_isConnected || _isPeerVerified) return;
            string problem = FindProblem(hello);
            if (problem != null)
            {
                HandleUnfitPeer(problem);
                return;
            }

            bool isSameRoom = _roomId != 0 && hello.roomId == _roomId;
            if (_currentMode == NetGameMode.Client && _roomId != 0 && !isSameRoom)
            {
                // The host is back, but with a game that knows nothing of this duel
                if (IsDuelRunning) StopDuel(DuelStop.OpponentLeft);
                ForgetDuelUnlessStopped();
            }
            if (_currentMode == NetGameMode.Host && !isSameRoom) ForgetDuelUnlessStopped();
            if (_currentMode == NetGameMode.Client) _roomId = hello.roomId;

            _isPeerVerified = true;
            _hasPeerLeft = false;
            _reconnectUntil = 0f;
            PeerName = CleanName(hello.playerName);

            if (_sessionKind == NetSessionKind.OnlineMatch) WelcomeToWorld();
            else WelcomeToDuel(hello);
            RoomChanged?.Invoke();
        }

        /// <summary>
        /// Why the two cannot play together, or null.
        /// </summary>
        private string FindProblem(NetHelloData hello)
        {
            if (hello == null || hello.protocol != ProtocolNumber || hello.version != Application.version)
            {
                return $"The two games have different versions: {Application.version} here, {CleanText(hello?.version, 20)} there.";
            }
            if (hello.rules != GameRules.Fingerprint) return "The two games have different creatures, spells or duels. Both players need the same copy of the game.";
            if (hello.sessionKind != (int)_sessionKind)
            {
                return hello.sessionKind == (int)NetSessionKind.Duel ? "The other player wants to play a duel, not an online match." : "The other player wants to play an online match, not a duel.";
            }
            if (_currentMode == NetGameMode.Host && IsDuelRunning && hello.roomId != _roomId) return "The host is in the middle of a duel.";
            return null;
        }

        /// <summary>
        /// The host stays open for somebody else, whoever wanted to join is sent back.
        /// </summary>
        private void HandleUnfitPeer(string problem)
        {
            if (_currentMode == NetGameMode.Client)
            {
                Fail(problem);
                return;
            }
            Debug.LogWarning($"[GameNetManager] Turned a player away: {problem}");
            _helloDeadline = float.MaxValue;
            SendPacket(NetPacketType.Refusal, Encoding.UTF8.GetBytes(problem));
            StartCoroutine(DropPeer(_activeSessionId));
        }

        private IEnumerator DropPeer(int sessionId)
        {
            yield return new WaitForSecondsRealtime(1f); // The refusal has to arrive first
            HandlePeerDisconnected(sessionId, "Turned away.", notifyUser: false);
        }

        private void WelcomeToWorld()
        {
            if (_currentMode == NetGameMode.Host)
            {
                UI.WorldNotificationUI.ShowNotification("MULTIPLAYER", $"{PeerDisplayName} connected!", accentColor: new Color(0.2f, 0.9f, 0.4f));
                UpdateTurnWaitingScreen();
                BroadcastTurnToAll();
            }
            else
            {
                UI.WorldNotificationUI.ShowNotification("CONNECTED", $"Connected to the host at {TargetHostIp}:{TargetPort}!", accentColor: new Color(0.2f, 0.9f, 0.4f));
                UpdateTurnWaitingScreen();
                var fog = WorldFogOfWarManager.Instance;
                if (fog != null) fog.RefreshFogOfWar();
            }
            if (_sceneHandshake.IsWorldSceneReady) SendSceneReady(Sync.NetSceneId.WorldMap);
            else if (_sceneHandshake.IsBattleSceneReady) SendSceneReady(Sync.NetSceneId.Battle);
        }

        private void WelcomeToDuel(NetHelloData hello)
        {
            bool knowsDuel = _duelId != 0 && hello.duelId == _duelId;
            if (_currentMode == NetGameMode.Host)
            {
                if (IsDuelRunning && !knowsDuel) SendRoom(_duelId); // The start of the battle got lost
                else SendRoom();
            }
            else SendReady();

            int received = knowsDuel ? hello.received : 0;
            for (int i = received; i < _sentInDuel.Count; i++) SendPacket(NetPacketType.Numbered, _sentInDuel[i]);
        }

        /// <param name="hasFinished">Whether the duel was over for the other player. Then its last actions are here too, and it ends by itself.</param>
        private void HandleGoodbye(bool hasFinished)
        {
            if (!IsDuelSession) return;
            _hasPeerLeft = true;
            IsRemoteReady = false;
            if (IsDuelRunning && !hasFinished) StopDuel(DuelStop.OpponentLeft);
            else if (_currentMode == NetGameMode.Client && !_isAtBattle)
            {
                Fail("The host has left.");
                return;
            }
            HandlePeerDisconnected(_activeSessionId, "The other player has left.", notifyUser: false);
        }

        /// <summary>
        /// The connection of a duel broke off: nothing is thrown away, and both sides try to find each other again.
        /// </summary>
        private void HandleDuelLinkLost()
        {
            bool knewPeer = _isPeerVerified || _reconnectUntil > 0f;
            _isPeerVerified = false;
            IsRemoteReady = false;
            if (_hasPeerLeft) _reconnectUntil = 0f;
            else if (knewPeer)
            {
                IsLocalReady = false;
                if (_reconnectUntil <= 0f) _reconnectUntil = Time.unscaledTime + ReconnectSeconds;
                if (_currentMode == NetGameMode.Client) Reconnect();
            }
            else if (_currentMode == NetGameMode.Client && !_isAtBattle)
            {
                Fail("The host did not let you in.");
                return;
            }
            RoomChanged?.Invoke();
        }

        // --- Room ---

        /// <summary>
        /// The host chooses the next duel. Whoever was ready has to agree again.
        /// </summary>
        public void ArrangeDuel(int duelIndex, bool isSwapped, int turnSeconds)
        {
            if (_currentMode != NetGameMode.Host || IsDuelRunning) return;
            DuelIndex = duelIndex;
            IsDuelSwapped = isSwapped;
            TurnSeconds = turnSeconds;
            IsLocalReady = false;
            IsRemoteReady = false;
            SendRoom();
            RoomChanged?.Invoke();
        }

        public void SetReady(bool isReady)
        {
            if (!IsDuelSession || !IsPeerPresent || IsDuelRunning) return;
            IsLocalReady = isReady;
            if (_currentMode == NetGameMode.Host)
            {
                SendRoom();
                StartDuelIfReady();
            }
            else SendReady();
            RoomChanged?.Invoke();
        }

        /// <summary>
        /// Back from a battle. Returns whether there still is a room.
        /// </summary>
        public bool ReturnToRoom()
        {
            if (!IsDuelSession) return false;
            _isAtBattle = false;
            DuelStop stop = DuelStop;
            if (stop != DuelStop.None) ForgetDuel();
            if (_currentMode == NetGameMode.Host || IsPeerPresent || IsReconnecting) return true;
            Fail(!_hasPeerLeft ? "The connection to the host was lost." : "The host has left.");
            return false;
        }

        private void SendRoom(int duelId = 0) => SendJson(NetPacketType.DuelRoom, new NetDuelRoomData
        {
            duelIndex = DuelIndex, isSwapped = IsDuelSwapped, turnSeconds = TurnSeconds, isHostReady = IsLocalReady, duelId = duelId
        });

        private void SendReady() => SendPacket(NetPacketType.DuelReady, new[] { (byte)(IsLocalReady ? 1 : 0) });

        private void HandleRoom(NetDuelRoomData room)
        {
            if (_currentMode != NetGameMode.Client || !IsDuelSession || room == null) return;
            if (room.duelIndex < 0 || room.duelIndex >= QuickDuelCatalog.Duels.Length) return;
            bool isOtherDuel = room.duelIndex != DuelIndex || room.isSwapped != IsDuelSwapped || room.turnSeconds != TurnSeconds;
            DuelIndex = room.duelIndex;
            IsDuelSwapped = room.isSwapped;
            TurnSeconds = room.turnSeconds;
            IsRemoteReady = room.isHostReady;
            if (room.duelId != 0)
            {
                BeginDuel(room.duelId);
                return;
            }
            if (isOtherDuel && IsLocalReady)
            {
                IsLocalReady = false;
                SendReady();
            }
            RoomChanged?.Invoke();
        }

        private void HandleReady(bool isReady)
        {
            if (_currentMode != NetGameMode.Host || !IsDuelSession || IsDuelRunning) return;
            IsRemoteReady = isReady;
            StartDuelIfReady();
            RoomChanged?.Invoke();
        }

        private void StartDuelIfReady()
        {
            if (!IsLocalReady || !IsRemoteReady || !IsPeerPresent) return;
            int duelId = GenerateNonZeroBattleSeed();
            SendRoom(duelId);
            BeginDuel(duelId);
        }

        // --- Duel ---

        /// <param name="duelId">Also the seed of the battle, which makes it the same on both sides.</param>
        private void BeginDuel(int duelId)
        {
            ForgetDuel();
            _duelId = duelId;
            _isAtBattle = true;
            IsDuelRunning = true;
            IsLocalReady = false;
            IsRemoteReady = false;
            ResetBattleActionSequence();
            _sceneHandshake.BeginTransitionToWorld(); // Nothing goes to the battle of the last duel any more
            _sceneHandshake.BeginTransitionToBattle();
            BattleRng.InitializeShared(duelId);
            DuelLauncher.Launch(DuelKind.Online, DuelIndex, IsDuelSwapped, duelId);
            RoomChanged?.Invoke();
        }

        /// <summary>
        /// The battle was fought to its end. What is still under way is delivered nevertheless.
        /// </summary>
        public void EndDuel() => IsDuelRunning = false;

        /// <summary>
        /// The battle cannot be fought to its end.
        /// </summary>
        private void StopDuel(DuelStop reason)
        {
            if (DuelStop != DuelStop.None) return;
            Debug.LogWarning($"[GameNetManager] The duel stops: {reason}.");
            IsDuelRunning = false;
            DuelStop = reason;
            RoomChanged?.Invoke();
        }

        private void ForgetDuelUnlessStopped()
        {
            if (DuelStop == DuelStop.None) ForgetDuel();
        }

        /// <summary>
        /// The two battles are no longer the same, so neither can go on. Tells the other player too.
        /// </summary>
        public void ReportOutOfSync(string details)
        {
            if (!IsDuelSession || _duelId == 0 || DuelStop != DuelStop.None) return;
            Debug.LogError($"[GameNetManager] The two battles differ: {details}");
            SendPacket(NetPacketType.OutOfSync);
            StopDuel(DuelStop.OutOfSync);
        }

        /// <summary>
        /// Compares the battle with the one of the other player. Both call it at the start of every turn.
        /// </summary>
        /// <param name="description">Everything that has to be the same.</param>
        public void CheckTurn(int turn, string description)
        {
            if (!IsDuelSession || _duelId == 0) return;
            int state = GameRules.Hash(description);
            _lastTurnDescription = description;
            _ownTurnStates[turn] = state;
            SendJson(NetPacketType.TurnCheck, new NetTurnCheckData { turn = turn, state = state });
            CompareTurn(turn);
        }

        private void CompareTurn(int turn)
        {
            if (!_ownTurnStates.TryGetValue(turn, out int own) || !_remoteTurnStates.TryGetValue(turn, out int remote)) return;
            _ownTurnStates.Remove(turn);
            _remoteTurnStates.Remove(turn);
            if (own != remote) ReportOutOfSync($"turn {turn} is {own:x8} here and {remote:x8} there. Now here: {_lastTurnDescription}");
        }

        // --- Messages ---

        private static bool IsNumbered(NetPacketType type) =>
            type == NetPacketType.BattleAction || type == NetPacketType.DeploymentSync || type == NetPacketType.TurnCheck;

        private void SendJson(NetPacketType type, object data) => SendPacket(type, Encoding.UTF8.GetBytes(JsonUtility.ToJson(data)));

        /// <summary>
        /// Keeps a message of the duel and sends it if somebody is there. Otherwise it goes out when they are back.
        /// </summary>
        private void SendNumbered(NetPacketType type, byte[] payload)
        {
            payload ??= Array.Empty<byte>();
            var numbered = new byte[NumberedHeader + payload.Length];
            BitConverter.GetBytes(_duelId).CopyTo(numbered, 0);
            BitConverter.GetBytes(_sentInDuel.Count + 1).CopyTo(numbered, 4);
            numbered[8] = (byte)type;
            payload.CopyTo(numbered, NumberedHeader);
            _sentInDuel.Add(numbered);
            if (IsPeerPresent) SendPacket(NetPacketType.Numbered, numbered);
        }

        private void ReceiveNumbered(byte[] numbered)
        {
            if (!IsDuelSession || numbered.Length < NumberedHeader || BitConverter.ToInt32(numbered, 0) != _duelId) return;
            int number = BitConverter.ToInt32(numbered, 4);
            if (number <= _receivedInDuel) return; // Sent twice around a lost connection
            if (number != _receivedInDuel + 1)
            {
                ReportOutOfSync($"message {number} arrived after message {_receivedInDuel}.");
                return;
            }
            var type = (NetPacketType)numbered[8];
            if (!IsNumbered(type)) return;
            _receivedInDuel = number;
            var payload = new byte[numbered.Length - NumberedHeader];
            Array.Copy(numbered, NumberedHeader, payload, 0, payload.Length);
            ProcessIncomingPacket(type, payload);
        }

        /// <summary>
        /// Messages about the session. Returns whether it was one.
        /// </summary>
        private bool ProcessSessionPacket(NetPacketType type, byte[] payload)
        {
            Interlocked.Exchange(ref _lastHeard, Clock.ElapsedMilliseconds);
            switch (type)
            {
                case NetPacketType.Heartbeat:
                    return true;
                case NetPacketType.Hello:
                    Enqueue<NetHelloData>(payload, HandleHello);
                    return true;
                case NetPacketType.Refusal:
                    string reason = CleanText(Encoding.UTF8.GetString(payload), 200);
                    _mainThreadQueue.Enqueue(() => { if (_currentMode == NetGameMode.Client) Fail(reason); });
                    return true;
                case NetPacketType.Goodbye:
                    bool hasFinished = payload.Length > 0 && payload[0] == 1;
                    _mainThreadQueue.Enqueue(() => HandleGoodbye(hasFinished));
                    return true;
                case NetPacketType.DuelRoom:
                    Enqueue<NetDuelRoomData>(payload, HandleRoom);
                    return true;
                case NetPacketType.DuelReady:
                    bool isReady = payload.Length > 0 && payload[0] == 1;
                    _mainThreadQueue.Enqueue(() => HandleReady(isReady));
                    return true;
                case NetPacketType.OutOfSync:
                    _mainThreadQueue.Enqueue(() => { if (IsDuelSession && _duelId != 0) StopDuel(DuelStop.OutOfSync); });
                    return true;
                case NetPacketType.Numbered:
                    _mainThreadQueue.Enqueue(() => ReceiveNumbered(payload));
                    return true;
                case NetPacketType.TurnCheck:
                    Enqueue<NetTurnCheckData>(payload, check =>
                    {
                        if (check == null) return;
                        _remoteTurnStates[check.turn] = check.state;
                        CompareTurn(check.turn);
                    });
                    return true;
                default:
                    return false;
            }
        }

        private void Enqueue<T>(byte[] payload, Action<T> handler) where T : class
        {
            string json = Encoding.UTF8.GetString(payload);
            _mainThreadQueue.Enqueue(() => handler(JsonUtility.FromJson<T>(json)));
        }

        /// <summary>
        /// This PC's address in the local network, for the other player to type in.
        /// </summary>
        public static string FindLocalAddress()
        {
            string fallback = "127.0.0.1";
            try
            {
                foreach (var adapter in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (adapter.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up ||
                        adapter.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;
                    var properties = adapter.GetIPProperties();
                    foreach (var entry in properties.UnicastAddresses)
                    {
                        string address = entry.Address.ToString();
                        if (entry.Address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork || address.StartsWith("127.") || address.StartsWith("169.254.")) continue;
                        if (properties.GatewayAddresses.Count > 0) return address; // Leads somewhere, unlike the networks of virtual machines
                        fallback = address;
                    }
                }
            }
            catch (System.Net.NetworkInformation.NetworkInformationException ex)
            {
                Debug.LogWarning($"[GameNetManager] Cannot read this PC's address: {ex.Message}");
            }
            return fallback;
        }
    }
}
