using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using HommClone.World;
using HommClone.UI;
using HommClone.Network.Framing;
using HommClone.Network.Sync;
using HommClone.Combat.Sync;

namespace HommClone.Network
{
    public enum NetGameMode
    {
        Hotseat,
        Host,
        Client
    }

    public enum NetPacketType : byte
    {
        SyncGameState = 1,
        RequestEndTurn = 2,
        HeroMove = 3,
        Heartbeat = 4,
        StartPvPBattle = 5,
        BattleAction = 6,
        DeploymentSync = 7,
        MatchFinished = 8,
        ChatMessage = 9,
        SceneReady = 10,
        Hello = 11,
        Refusal = 12,
        Goodbye = 13,
        DuelRoom = 14,
        DuelReady = 15,
        TurnCheck = 16,
        OutOfSync = 17,
        Numbered = 18 // Another message together with its number in the duel
    }

    [System.Serializable]
    public class NetChatMessageData
    {
        public int senderPlayerIndex;
        public string senderName;
        public string message;
    }

    [System.Serializable]
    public class NetMatchResultData
    {
        public int winnerPlayerIndex;
        public string reason;
    }

    [System.Serializable]
    public class NetPlacedUnit
    {
        public string creatureName;
        public int count;
        public int posX;
        public int posY;
        public int playerIndex;
    }

    [System.Serializable]
    public class NetDeploymentSyncData
    {
        public int deployingPlayerIndex; // 1 or 2
        public List<NetPlacedUnit> placedUnits = new List<NetPlacedUnit>();
    }

    public enum NetBattleActionType : byte
    {
        Move = 1,
        MeleeAttack = 2,
        RangedAttack = 3,
        HeroAttack = 4,
        CastSpell = 5,
        Wait = 6,
        Defend = 7,
        ReturnToWorld = 8,
        UseAbility = 9,
        Flee = 10
    }

    [System.Serializable]
    public class NetBattleActionData
    {
        public int sequenceId;
        public NetBattleActionType actionType;
        public int sourcePlayerIndex;
        public Vector2Int unitPos;
        public Vector2Int targetPos;
        public Vector2Int attackFromPos;
        public string spellName;
        public List<Vector2Int> path = new List<Vector2Int>();
    }

    [System.Serializable]
    public class NetStartPvPBattleData
    {
        public int initiatorPlayerIndex;
        public int battleRngSeed;
        public string gameStateJson;
    }

    /// <summary>
    /// High-performance, rock-solid TCP Network Manager for Turn-Based Multiplayer.
    /// Handles Host/Client connection, full GameState JSON synchronization, hero movements, and turn dispatching.
    /// Uses length-prefixed TCP streams with main-thread action dispatching for 100% reliability.
    /// </summary>
    public partial class GameNetManager : MonoBehaviour
    {
        public static GameNetManager Instance { get; private set; }

        [Header("Game Mode State")]
        [SerializeField] private NetGameMode _currentMode = NetGameMode.Hotseat;
        [SerializeField] private int _localPlayerIndex = 1;

        private readonly struct OutboundPacket
        {
            public readonly NetPacketType Type;
            public readonly byte[] Frame;

            public OutboundPacket(NetPacketType type, byte[] frame)
            {
                Type = type;
                Frame = frame;
            }
        }

        public NetGameMode CurrentMode => _currentMode;
        public int LocalPlayerIndex => _localPlayerIndex;

        /// <summary>
        /// Whether this game is played online with somebody. In a duel that is still true while the connection is interrupted.
        /// </summary>
        public bool IsConnected => _isConnected || (IsDuelSession && _duelId != 0);
        public bool IsEndTurnRequestPending => _isEndTurnRequestPending;
        public bool HasReceivedInitialHostSync => _hasReceivedInitialHostSync;
        public bool HasPendingHostStateSync => !string.IsNullOrEmpty(_pendingHostStateJson);
        public string LastDisconnectReason { get; private set; } = string.Empty;
        public event Action<string> OnDisconnected;
        public string TargetHostIp { get; private set; } = "127.0.0.1";
        public ushort TargetPort { get; private set; } = DefaultPort;

        // Client end-turn confirmation & initial sync tracking
        private bool _isEndTurnRequestPending = false;
        private float _endTurnRequestSentTime = 0f;
        private const float EndTurnRequestTimeoutSeconds = 8f;
        private const int ConnectAttempts = 30;
        private const int DuelConnectAttempts = 8;
        private const int ConnectMilliseconds = 3000;
        private bool _hasReceivedInitialHostSync = false;
        private string _pendingHostStateJson = null;

        // Scene readiness handshake & FIFO packet buffering across WorldMap <-> Battle transitions
        private readonly struct BufferedBattlePacket
        {
            public readonly bool IsDeployment;
            public readonly NetDeploymentSyncData Deployment;
            public readonly NetBattleActionData Action;

            private BufferedBattlePacket(bool isDeployment, NetDeploymentSyncData deployment, NetBattleActionData action)
            {
                IsDeployment = isDeployment;
                Deployment = deployment;
                Action = action;
            }

            public static BufferedBattlePacket FromDeployment(NetDeploymentSyncData deployment)
                => new BufferedBattlePacket(true, deployment, null);

            public static BufferedBattlePacket FromAction(NetBattleActionData action)
                => new BufferedBattlePacket(false, null, action);
        }

        private readonly SceneHandshakeStateMachine<HeroMovePayload, BufferedBattlePacket> _sceneHandshake =
            new SceneHandshakeStateMachine<HeroMovePayload, BufferedBattlePacket>();

        private WorldMapManager _registeredWorldMap;
        private HommClone.Turns.BattleSetupManager _registeredBattleSetup;
        private HommClone.Interaction.BattleInteractionManager _registeredBattleInteraction;
        private int _outboundBattleSequenceId = 0;
        private bool _suppressReturnToWorldBroadcast = false;

        public NetSceneId RemotePeerReadyScene => _sceneHandshake.RemoteReadyScene;
        public int LastOutboundBattleSequenceId => _outboundBattleSequenceId;

        public void ResetBattleActionSequence()
        {
            _outboundBattleSequenceId = 0;
            _suppressReturnToWorldBroadcast = false;
        }

        public void SetSuppressReturnToWorldBroadcast(bool suppress)
        {
            _suppressReturnToWorldBroadcast = suppress;
        }

        private static int GenerateNonZeroBattleSeed()
        {
            int seed = Guid.NewGuid().GetHashCode();
            return seed != 0 ? seed : 1;
        }

        // TCP Networking
        private readonly object _connectionLock = new object();
        private volatile bool _isConnected = false;
        private volatile int _activeSessionId = 0;
        private bool _hasActivePeer = false;
        private TcpListener _serverListener;
        private TcpClient _socketClient;
        private NetworkStream _netStream;
        private CancellationTokenSource _cancelSource;
        private CancellationTokenSource _peerCancelSource;
        private ConcurrentQueue<OutboundPacket> _outboundQueue;
        private SemaphoreSlim _sendSignal;
        private readonly ConcurrentQueue<Action> _mainThreadQueue = new ConcurrentQueue<Action>();

        public static GameNetManager GetOrCreateInstance()
        {
            if (Instance == null)
            {
                Instance = FindFirstObjectByType<GameNetManager>();
                if (Instance == null)
                {
                    GameObject go = new GameObject("GameNetManager");
                    Instance = go.AddComponent<GameNetManager>();
                    DontDestroyOnLoad(go);
                }
            }
            return Instance;
        }

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else if (Instance != this)
            {
                Destroy(gameObject);
            }
        }

        private void Update()
        {
            // Execute all received network actions safely on Unity's Main Thread
            while (_mainThreadQueue.TryDequeue(out var action))
            {
                try
                {
                    action?.Invoke();
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[GameNetManager] Error executing network action on main thread: {ex}");
                }
            }

            WatchConnection();

            if (_isEndTurnRequestPending && _currentMode == NetGameMode.Client)
            {
                if (!_isConnected)
                {
                    _isEndTurnRequestPending = false;
                    UpdateTurnWaitingScreen(announceIfMyTurn: false);
                }
                else if (Time.unscaledTime - _endTurnRequestSentTime >= EndTurnRequestTimeoutSeconds)
                {
                    _isEndTurnRequestPending = false;
                    Debug.LogWarning("[GameNetManager] End Turn request timed out waiting for Host confirmation.");
                    WorldNotificationUI.ShowNotification(
                        "END TURN TIMEOUT",
                        "Host did not confirm End Turn in time. Please try again.",
                        accentColor: new Color(1f, 0.7f, 0.2f));
                    UpdateTurnWaitingScreen(announceIfMyTurn: false);
                }
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                StopNetworking();
                Instance = null;
            }
        }

        public bool IsMyTurn()
        {
            var gdm = GameDataManager.GetOrCreateInstance();
            int active = gdm != null ? gdm.activePlayerIndex : 1;

            if (_currentMode == NetGameMode.Hotseat)
            {
                return true; // Hotseat allows local input for the active player
            }

            if (_currentMode == NetGameMode.Host)
            {
                return active == 1;
            }

            if (_currentMode == NetGameMode.Client)
            {
                return active == 2 && !_isEndTurnRequestPending;
            }

            return true;
        }

        public void SetModeHotseat()
        {
            StopNetworking(); // While it is still known whom to say goodbye to
            _currentMode = NetGameMode.Hotseat;
            _localPlayerIndex = 1;
        }

        #region Host Mode (Server)
        public void StartHostMode(ushort port, NetSessionKind kind = NetSessionKind.OnlineMatch)
        {
            StopNetworking();
            _currentMode = NetGameMode.Host;
            BeginSession(kind);
            _localPlayerIndex = 1;
            TargetPort = port;
            LastDisconnectReason = string.Empty;

            var modeCts = new CancellationTokenSource();
            lock (_connectionLock)
            {
                _cancelSource = modeCts;
            }

            Task.Run(() => ServerListenLoop(port, modeCts.Token));
            Debug.Log($"[GameNetManager] Started TCP Server on port {port}. Waiting for Player 2...");
        }

        private async Task ServerListenLoop(ushort port, CancellationToken token)
        {
            TcpListener listener = null;
            try
            {
                listener = new TcpListener(IPAddress.Any, port);
                lock (_connectionLock)
                {
                    if (token.IsCancellationRequested)
                    {
                        return;
                    }
                    _serverListener = listener;
                }

                listener.Start();

                while (!token.IsCancellationRequested)
                {
                    TcpClient client = await listener.AcceptTcpClientAsync();
                    if (token.IsCancellationRequested)
                    {
                        try { client.Close(); } catch { }
                        break;
                    }

                    string remoteEndpoint = client.Client?.RemoteEndPoint?.ToString() ?? "unknown";
                    if (!TryAttachPeerConnection(
                        client,
                        token,
                        out int sessionId,
                        out NetworkStream stream,
                        out ConcurrentQueue<OutboundPacket> queue,
                        out SemaphoreSlim signal,
                        out CancellationToken peerToken))
                    {
                        Debug.LogWarning($"[GameNetManager] Rejecting extra client connection from {remoteEndpoint}: a peer is already connected.");
                        try { client.Close(); } catch { }
                        continue;
                    }

                    Debug.Log($"[GameNetManager] Client connected from: {remoteEndpoint} (session {sessionId})");

                    _mainThreadQueue.Enqueue(() => HandlePeerConnected(sessionId));

                    _ = Task.Run(() => SocketWriteLoop(sessionId, stream, queue, signal, peerToken));
                    _ = Task.Run(() => SocketReadLoop(sessionId, stream, peerToken));
                }
            }
            catch (ObjectDisposedException)
            {
                // Listener stopped cleanly via StopNetworking
            }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                {
                    Debug.LogWarning($"[GameNetManager] Server listen loop notice: {ex.Message}");
                }
            }
            finally
            {
                try { listener?.Stop(); } catch { }
            }
        }
        #endregion

        #region Client Mode
        public void StartClientMode(string ip, ushort port, NetSessionKind kind = NetSessionKind.OnlineMatch)
        {
            StopNetworking();
            _currentMode = NetGameMode.Client;
            BeginSession(kind);
            _localPlayerIndex = 2;
            TargetHostIp = string.IsNullOrWhiteSpace(ip) ? "127.0.0.1" : ip.Trim();
            TargetPort = port;
            LastDisconnectReason = string.Empty;

            var modeCts = new CancellationTokenSource();
            lock (_connectionLock)
            {
                _cancelSource = modeCts;
            }

            bool isDuel = kind == NetSessionKind.Duel;
            Task.Run(() => ClientConnectLoop(TargetHostIp, port, isDuel ? DuelConnectAttempts : ConnectAttempts, isDuel, modeCts.Token));
            Debug.Log($"[GameNetManager] Connecting to Host at {TargetHostIp}:{port} as Player 2...");
        }

        private void Reconnect()
        {
            CancellationTokenSource modeCts = _cancelSource;
            if (modeCts == null) return;
            string ip = TargetHostIp;
            ushort port = TargetPort;
            CancellationToken token = modeCts.Token;
            Task.Run(() => ClientConnectLoop(ip, port, int.MaxValue, isQuiet: true, token));
        }

        /// <param name="isQuiet">Whether the pages of the duel tell the player how it goes, instead of notifications.</param>
        private async Task ClientConnectLoop(string ip, ushort port, int maxAttempts, bool isQuiet, CancellationToken token)
        {
            int attempts = 0;
            bool connected = false;
            ip = ip.Trim();
            if (!isQuiet) _mainThreadQueue.Enqueue(() =>
            {
                WorldNotificationUI.ShowNotification("CONNECTING", $"Connecting to Host at {ip}:{port}...", accentColor: new Color(0.2f, 0.7f, 1f));
            });

            while (!token.IsCancellationRequested && !connected && attempts < maxAttempts)
            {
                attempts++;
                TcpClient client = null;
                try
                {
                    client = new TcpClient();
                    Task connecting = IPAddress.TryParse(ip, out IPAddress ipAddr) ? client.ConnectAsync(ipAddr, port) : client.ConnectAsync(ip, port);
                    if (await Task.WhenAny(connecting, Task.Delay(ConnectMilliseconds, token)) != connecting)
                    {
                        _ = connecting.ContinueWith(late => late.Exception, TaskContinuationOptions.OnlyOnFaulted); // Fails when the client is closed
                        token.ThrowIfCancellationRequested();
                        throw new TimeoutException("No answer.");
                    }
                    await connecting;

                    if (token.IsCancellationRequested)
                    {
                        try { client.Close(); } catch { }
                        return;
                    }

                    if (!TryAttachPeerConnection(
                        client,
                        token,
                        out int sessionId,
                        out NetworkStream stream,
                        out ConcurrentQueue<OutboundPacket> queue,
                        out SemaphoreSlim signal,
                        out CancellationToken peerToken))
                    {
                        try { client.Close(); } catch { }
                        return;
                    }

                    connected = true;

                    _mainThreadQueue.Enqueue(() => HandlePeerConnected(sessionId));

                    _ = Task.Run(() => SocketWriteLoop(sessionId, stream, queue, signal, peerToken));
                    _ = Task.Run(() => SocketReadLoop(sessionId, stream, peerToken));
                    return;
                }
                catch (OperationCanceledException)
                {
                    try { client?.Close(); } catch { }
                    return;
                }
                catch (Exception ex)
                {
                    try { client?.Close(); } catch { }
                    if (token.IsCancellationRequested) return;

                    if (!isQuiet && (attempts == 1 || attempts % 5 == 0))
                    {
                        string err = ex.Message;
                        _mainThreadQueue.Enqueue(() =>
                        {
                            WorldNotificationUI.ShowNotification("RETRYING...", $"Attempt {attempts}/{maxAttempts} connecting to {ip}:{port}\n({err})", accentColor: new Color(1f, 0.7f, 0.2f));
                        });
                    }

                    try
                    {
                        await Task.Delay(1000, token);
                    }
                    catch (OperationCanceledException)
                    {
                        return;
                    }
                }
            }

            if (!connected && !token.IsCancellationRequested)
            {
                if (isQuiet)
                {
                    _mainThreadQueue.Enqueue(() => Fail($"Nobody answers at {ip}. Is the address right, is the host waiting, and does their firewall allow the game?"));
                    return;
                }
                _mainThreadQueue.Enqueue(() =>
                {
                    WorldNotificationUI.ShowNotification("CONNECTION FAILED", $"Could not reach Host at {ip}:{port}.\nPlease verify the Host IP and Firewall.", accentColor: new Color(0.9f, 0.2f, 0.2f));
                });
            }
        }
        #endregion

        private bool TryAttachPeerConnection(
            TcpClient client,
            CancellationToken modeToken,
            out int sessionId,
            out NetworkStream stream,
            out ConcurrentQueue<OutboundPacket> queue,
            out SemaphoreSlim signal,
            out CancellationToken peerToken)
        {
            sessionId = 0;
            stream = null;
            queue = null;
            signal = null;
            peerToken = CancellationToken.None;

            lock (_connectionLock)
            {
                if (modeToken.IsCancellationRequested || _hasActivePeer)
                {
                    return false;
                }

                stream = client.GetStream();
                queue = new ConcurrentQueue<OutboundPacket>();
                signal = new SemaphoreSlim(0);
                var peerCts = CancellationTokenSource.CreateLinkedTokenSource(modeToken);

                _activeSessionId++;
                sessionId = _activeSessionId;
                _hasActivePeer = true;
                Interlocked.Exchange(ref _lastHeard, Clock.ElapsedMilliseconds);
                _isConnected = true;
                _socketClient = client;
                _netStream = stream;
                _peerCancelSource = peerCts;
                _outboundQueue = queue;
                _sendSignal = signal;
                peerToken = peerCts.Token;
                return true;
            }
        }

        private void HandlePeerDisconnected(int sessionId, string reason, bool notifyUser)
        {
            NetworkStream streamToClose = null;
            TcpClient clientToClose = null;
            CancellationTokenSource peerCtsToDispose = null;
            ConcurrentQueue<OutboundPacket> queueToDrain = null;
            bool wasActiveSession = false;

            lock (_connectionLock)
            {
                if (sessionId == _activeSessionId && _hasActivePeer)
                {
                    wasActiveSession = true;
                    _hasActivePeer = false;
                    _isConnected = false;

                    streamToClose = _netStream;
                    clientToClose = _socketClient;
                    peerCtsToDispose = _peerCancelSource;
                    queueToDrain = _outboundQueue;

                    _netStream = null;
                    _socketClient = null;
                    _peerCancelSource = null;
                    _outboundQueue = null;
                    _sendSignal = null;
                }
            }

            if (!wasActiveSession) return;

            if (queueToDrain != null)
            {
                while (queueToDrain.TryDequeue(out _)) { }
            }

            try { peerCtsToDispose?.Cancel(); } catch { }
            try { streamToClose?.Close(); } catch { }
            try { clientToClose?.Close(); } catch { }
            try { peerCtsToDispose?.Dispose(); } catch { }

            string safeReason = string.IsNullOrEmpty(reason) ? "Disconnected." : reason;
            _mainThreadQueue.Enqueue(() =>
            {
                if (_activeSessionId != sessionId) return;

                if (IsDuelSession)
                {
                    LastDisconnectReason = safeReason;
                    HandleDuelLinkLost();
                    return;
                }

                _isPeerVerified = false;
                _isEndTurnRequestPending = false;
                ResetBattleActionSequence();
                ResetSceneHandshakeRetainingLiveControllers();
                LastDisconnectReason = safeReason;
                UpdateTurnWaitingScreen(announceIfMyTurn: false);

                if (notifyUser)
                {
                    WorldNotificationUI.ShowNotification(
                        "DISCONNECTED",
                        safeReason,
                        accentColor: new Color(0.95f, 0.35f, 0.25f));
                }

                OnDisconnected?.Invoke(safeReason);
            });
        }

        #region Socket Reading & Packet Processing
        private async Task SocketReadLoop(int sessionId, NetworkStream stream, CancellationToken token)
        {
            string disconnectReason = "Peer closed the connection.";
            bool unexpectedDisconnect = false;

            try
            {
                while (!token.IsCancellationRequested && stream != null && stream.CanRead)
                {
                    NetFramedPacket? packet = await NetPacketFramer.ReadPacketAsync(stream, token);
                    if (!packet.HasValue)
                    {
                        if (!token.IsCancellationRequested)
                        {
                            disconnectReason = "Remote peer disconnected.";
                            unexpectedDisconnect = true;
                        }
                        break;
                    }

                    ProcessIncomingPacket((NetPacketType)packet.Value.PacketType, packet.Value.Payload);
                }
            }
            catch (OperationCanceledException)
            {
                // Clean cancellation on StopNetworking or write-side disconnect
            }
            catch (ObjectDisposedException)
            {
                // Stream closed cleanly
            }
            catch (InvalidDataException ex)
            {
                disconnectReason = ex.Message;
                unexpectedDisconnect = !token.IsCancellationRequested;
                Debug.LogError($"[GameNetManager] {ex.Message}");
            }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                {
                    disconnectReason = ex.Message;
                    unexpectedDisconnect = true;
                    Debug.LogWarning($"[GameNetManager] Socket disconnect notice: {ex.Message}");
                }
            }
            finally
            {
                HandlePeerDisconnected(sessionId, disconnectReason, notifyUser: unexpectedDisconnect);
            }
        }

        private void ProcessIncomingPacket(NetPacketType type, byte[] payload)
        {
            if (ProcessSessionPacket(type, payload)) return;
            switch (type)
            {
                case NetPacketType.SyncGameState:
                    string stateJson = Encoding.UTF8.GetString(payload);
                    _mainThreadQueue.Enqueue(() =>
                    {
                        if (_currentMode != NetGameMode.Client)
                        {
                            Debug.LogWarning("[GameNetManager] Ignoring SyncGameState packet because this peer is not a Client.");
                            return;
                        }

                        _isEndTurnRequestPending = false;
                        _hasReceivedInitialHostSync = true;

                        var mapGen = WorldMapGenerator.Instance ?? FindFirstObjectByType<WorldMapGenerator>();
                        if (mapGen == null)
                        {
                            _pendingHostStateJson = stateJson;
                            Debug.Log($"[GameNetManager] Buffered Full Game State JSON ({stateJson.Length} chars) until WorldMapScene is ready.");
                            return;
                        }

                        _pendingHostStateJson = null;
                        Debug.Log($"[GameNetManager] Received Full Game State JSON ({stateJson.Length} chars). Applying...");
                        SaveSystem.ApplyGameStateFromJson(stateJson);
                        UpdateTurnWaitingScreen();
                    });
                    break;

                case NetPacketType.RequestEndTurn:
                    string clientJson = Encoding.UTF8.GetString(payload);
                    _mainThreadQueue.Enqueue(() =>
                    {
                        if (_currentMode != NetGameMode.Host)
                        {
                            Debug.LogWarning("[GameNetManager] Ignoring RequestEndTurn packet because this peer is not the Host.");
                            return;
                        }

                        var gdm = GameDataManager.GetOrCreateInstance();
                        if (gdm == null) return;

                        if (gdm.activePlayerIndex != 2)
                        {
                            Debug.LogWarning($"[GameNetManager] Rejecting RequestEndTurn from Client: activePlayerIndex is {gdm.activePlayerIndex}, expected 2. Re-syncing authoritative state.");
                            BroadcastTurnToAll();
                            return;
                        }

                        Debug.Log($"[GameNetManager] Host received Request End Turn from Client ({clientJson.Length} chars). Merging P2 state and advancing day...");
                        if (!string.IsNullOrEmpty(clientJson))
                        {
                            SaveSystem.MergeClientTurnStateFromJson(clientJson, 2);
                        }

                        // Advance day (includes single ProcessDailyIncome) and switch active player to Player 1
                        gdm.ProcessDaySkip();
                        gdm.activePlayerIndex = 1;
                        if (gdm.player1Hero != null)
                        {
                            gdm.player1Hero.maxMovementPoints = gdm.player1Hero.GetEffectiveMaxMovementPoints();
                            gdm.player1Hero.currentMovementPoints = gdm.player1Hero.maxMovementPoints;
                        }

                        var mapMan = WorldMapManager.Instance ?? FindFirstObjectByType<WorldMapManager>();
                        if (mapMan != null)
                        {
                            mapMan.FocusCameraOnActiveHero();
                            mapMan.UpdateUI();
                        }

                        // Broadcast new authoritative turn state to Client
                        BroadcastTurnToAll();
                    });
                    break;

                case NetPacketType.HeroMove:
                    if (!HeroMoveCodec.TryDecode(payload, out HeroMovePayload movePayload))
                    {
                        Debug.LogWarning("[GameNetManager] Dropping malformed HeroMove packet.");
                        break;
                    }

                    _mainThreadQueue.Enqueue(() =>
                    {
                        if (_currentMode == NetGameMode.Hotseat) return;

                        var gdm = GameDataManager.GetOrCreateInstance();
                        int activeTurn = gdm != null ? gdm.activePlayerIndex : 1;
                        if (!HeroMoveCodec.IsAuthorizedMover(movePayload.PlayerIndex, _localPlayerIndex, activeTurn))
                        {
                            Debug.LogWarning($"[GameNetManager] Rejecting unauthorized HeroMove for P{movePayload.PlayerIndex} (local P{_localPlayerIndex}, active turn P{activeTurn}).");
                            return;
                        }

                        _sceneHandshake.EnqueueOrDispatchWorld(movePayload, DispatchRemoteHeroMove);
                    });
                    break;

                case NetPacketType.StartPvPBattle:
                    string pvpPayloadJson = (payload != null && payload.Length > 0) ? Encoding.UTF8.GetString(payload) : string.Empty;
                    _mainThreadQueue.Enqueue(() =>
                    {
                        if (_currentMode == NetGameMode.Hotseat) return;

                        var gdm = GameDataManager.GetOrCreateInstance();
                        if (gdm == null) return;

                        int syncedBattleSeed = 0;
                        if (!string.IsNullOrEmpty(pvpPayloadJson))
                        {
                            NetStartPvPBattleData pvpData = null;
                            try
                            {
                                pvpData = JsonUtility.FromJson<NetStartPvPBattleData>(pvpPayloadJson);
                            }
                            catch (Exception ex)
                            {
                                Debug.LogError($"[GameNetManager] Error parsing StartPvPBattle payload: {ex.Message}");
                                return;
                            }

                            if (pvpData == null || !HeroMoveCodec.IsAuthorizedMover(pvpData.initiatorPlayerIndex, _localPlayerIndex, gdm.activePlayerIndex))
                            {
                                Debug.LogWarning($"[GameNetManager] Rejecting unauthorized StartPvPBattle packet (initiator P{pvpData?.initiatorPlayerIndex ?? 0}, local P{_localPlayerIndex}, active P{gdm.activePlayerIndex}).");
                                return;
                            }

                            syncedBattleSeed = pvpData.battleRngSeed;

                            if (!string.IsNullOrEmpty(pvpData.gameStateJson))
                            {
                                bool isFromClient = (_currentMode == NetGameMode.Host);
                                SaveSystem.ApplyPreBattleSyncFromJson(pvpData.gameStateJson, isFromClient, clientPlayerIndex: 2);
                                if (_currentMode == NetGameMode.Client)
                                {
                                    _hasReceivedInitialHostSync = true;
                                    _pendingHostStateJson = null;
                                }
                            }
                        }

                        if (syncedBattleSeed == 0)
                        {
                            syncedBattleSeed = GenerateNonZeroBattleSeed();
                        }

                        gdm.SetPendingBattleRngSeed(syncedBattleSeed);
                        BattleRng.InitializeShared(syncedBattleSeed);
                        ResetBattleActionSequence();

                        Debug.Log($"[GameNetManager] Received Start PvP Battle with pre-battle sync (RNG seed {syncedBattleSeed})! Loading Battle Scene...");
                        gdm.ClearPendingSiege();
                        gdm.isPvPBattle = true;
                        _sceneHandshake.BeginTransitionToBattle();

                        var mapMan = _registeredWorldMap ?? WorldMapManager.Instance ?? FindFirstObjectByType<WorldMapManager>();
                        string targetScene = mapMan != null && !string.IsNullOrEmpty(mapMan.BattleSceneName) ? mapMan.BattleSceneName : "SampleScene";
                        SceneManager.LoadScene(targetScene);
                    });
                    break;

                case NetPacketType.BattleAction:
                    string json = Encoding.UTF8.GetString(payload);
                    _mainThreadQueue.Enqueue(() =>
                    {
                        if (_currentMode == NetGameMode.Hotseat) return;
                        try
                        {
                            var actionData = JsonUtility.FromJson<NetBattleActionData>(json);
                            if (actionData != null)
                            {
                                _sceneHandshake.EnqueueOrDispatchBattle(
                                    BufferedBattlePacket.FromAction(actionData),
                                    DispatchBufferedBattlePacket);
                            }
                        }
                        catch (Exception ex)
                        {
                            Debug.LogError($"[GameNetManager] Error parsing BattleAction payload: {ex.Message}");
                        }
                    });
                    break;

                case NetPacketType.DeploymentSync:
                    string deployJson = Encoding.UTF8.GetString(payload);
                    _mainThreadQueue.Enqueue(() =>
                    {
                        if (_currentMode == NetGameMode.Hotseat) return;
                        try
                        {
                            var deployData = JsonUtility.FromJson<NetDeploymentSyncData>(deployJson);
                            if (deployData != null && deployData.deployingPlayerIndex != _localPlayerIndex)
                            {
                                _sceneHandshake.EnqueueOrDispatchBattle(
                                    BufferedBattlePacket.FromDeployment(deployData),
                                    DispatchBufferedBattlePacket);
                            }
                        }
                        catch (Exception ex)
                        {
                            Debug.LogError($"[GameNetManager] Error parsing DeploymentSync payload: {ex.Message}");
                        }
                    });
                    break;

                case NetPacketType.SceneReady:
                    if (!SceneReadyCodec.TryDecode(payload, out int readyPlayerIndex, out NetSceneId readyScene))
                    {
                        Debug.LogWarning("[GameNetManager] Dropping malformed SceneReady packet.");
                        break;
                    }

                    _mainThreadQueue.Enqueue(() =>
                    {
                        if (_currentMode == NetGameMode.Hotseat || readyPlayerIndex == _localPlayerIndex) return;
                        _sceneHandshake.RecordRemoteSceneReady(readyScene);
                        Debug.Log($"[GameNetManager] Handshake ACK: Remote Player {readyPlayerIndex} is ready in scene '{readyScene}'.");
                    });
                    break;

                case NetPacketType.MatchFinished:
                    string matchJson = Encoding.UTF8.GetString(payload);
                    _mainThreadQueue.Enqueue(() =>
                    {
                        try
                        {
                            var matchData = JsonUtility.FromJson<NetMatchResultData>(matchJson);
                            if (matchData != null)
                            {
                                bool isLocalWinner = (_localPlayerIndex == matchData.winnerPlayerIndex);
                                var resultUI = HommClone.UI.MatchResultUI.GetOrCreateInstance();
                                resultUI.ShowResult(isLocalWinner, matchData.winnerPlayerIndex, matchData.reason);
                            }
                        }
                        catch (Exception ex)
                        {
                            Debug.LogError($"[GameNetManager] Error parsing MatchFinished payload: {ex.Message}");
                        }
                    });
                    break;

                case NetPacketType.ChatMessage:
                    string chatJson = Encoding.UTF8.GetString(payload);
                    _mainThreadQueue.Enqueue(() =>
                    {
                        try
                        {
                            var chatData = JsonUtility.FromJson<NetChatMessageData>(chatJson);
                            if (chatData != null)
                            {
                                chatData.senderName = CleanName(chatData.senderName);
                                chatData.message = CleanText(chatData.message, MaxChatLength);
                                AddToChat(chatData.senderName, chatData.message, isRemote: true);
                                var chatUI = HommClone.UI.MultiplayerChatUI.GetOrCreateInstance();
                                chatUI.ReceiveRemoteMessage(chatData.senderPlayerIndex, chatData.senderName, chatData.message);
                            }
                        }
                        catch (Exception ex)
                        {
                            Debug.LogError($"[GameNetManager] Error parsing ChatMessage payload: {ex.Message}");
                        }
                    });
                    break;
            }
        }
        #endregion

        #region Packet Sending
        private void SendPacket(NetPacketType type, byte[] payload = null)
        {
            if (IsDuelSession && IsNumbered(type))
            {
                SendNumbered(type, payload);
                return;
            }

            if (!_isConnected)
            {
                return;
            }

            byte[] fullPacket = NetPacketFramer.Encode((byte)type, payload);

            lock (_connectionLock)
            {
                if (!_hasActivePeer || _outboundQueue == null || _sendSignal == null || _netStream == null || !_netStream.CanWrite)
                {
                    return;
                }

                _outboundQueue.Enqueue(new OutboundPacket(type, fullPacket));
                _sendSignal.Release();
            }
        }

        private async Task SocketWriteLoop(
            int sessionId,
            NetworkStream stream,
            ConcurrentQueue<OutboundPacket> queue,
            SemaphoreSlim signal,
            CancellationToken token)
        {
            string disconnectReason = null;
            byte[] heartbeat = NetPacketFramer.Encode((byte)NetPacketType.Heartbeat, null);

            try
            {
                while (!token.IsCancellationRequested)
                {
                    // With nothing to say, a sign of life. The main thread may be busy loading a scene, this one is not
                    if (!await signal.WaitAsync(HeartbeatMilliseconds, token))
                    {
                        await stream.WriteAsync(heartbeat, 0, heartbeat.Length, token);
                        continue;
                    }

                    while (!token.IsCancellationRequested && queue.TryDequeue(out var packet))
                    {
                        await stream.WriteAsync(packet.Frame, 0, packet.Frame.Length, token);
                        await stream.FlushAsync(token);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Clean cancellation on disconnect or StopNetworking
            }
            catch (ObjectDisposedException)
            {
                // Stream closed cleanly
            }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                {
                    disconnectReason = $"Send failed: {ex.Message}";
                    Debug.LogWarning($"[GameNetManager] Error sending packet: {ex.Message}");
                }
            }
            finally
            {
                if (disconnectReason != null)
                {
                    HandlePeerDisconnected(sessionId, disconnectReason, notifyUser: true);
                }

                while (queue.TryDequeue(out _)) { }
                try { signal.Dispose(); } catch { }
            }
        }

        public void BroadcastTurnToAll()
        {
            if (_currentMode == NetGameMode.Client)
            {
                Debug.LogWarning("[GameNetManager] Client cannot broadcast authoritative game state.");
                return;
            }

            string json = SaveSystem.GetCurrentGameStateJson();
            if (string.IsNullOrEmpty(json)) return;

            byte[] payload = Encoding.UTF8.GetBytes(json);
            SendPacket(NetPacketType.SyncGameState, payload);

            UpdateTurnWaitingScreen();
            Debug.Log($"[GameNetManager] Broadcasted Game State JSON ({json.Length} chars) to Client.");
        }

        public void RequestEndTurn()
        {
            if (_currentMode == NetGameMode.Host || _currentMode == NetGameMode.Hotseat)
            {
                var mapMan = WorldMapManager.Instance ?? FindFirstObjectByType<WorldMapManager>();
                if (mapMan != null)
                {
                    mapMan.OnEndTurnClicked();
                }
            }
            else if (_currentMode == NetGameMode.Client)
            {
                if (!_isConnected)
                {
                    WorldNotificationUI.ShowNotification(
                        "NOT CONNECTED",
                        "Cannot end turn while disconnected from Host.",
                        accentColor: new Color(0.95f, 0.35f, 0.25f));
                    return;
                }

                if (_isEndTurnRequestPending)
                {
                    return;
                }

                var gdm = GameDataManager.GetOrCreateInstance();
                if (gdm == null || gdm.activePlayerIndex != 2)
                {
                    Debug.LogWarning("[GameNetManager] Client cannot request End Turn when it is not Player 2's turn.");
                    return;
                }

                string clientJson = SaveSystem.GetCurrentGameStateJson();
                if (string.IsNullOrEmpty(clientJson)) return;

                _isEndTurnRequestPending = true;
                _endTurnRequestSentTime = Time.unscaledTime;

                byte[] payload = Encoding.UTF8.GetBytes(clientJson);
                SendPacket(NetPacketType.RequestEndTurn, payload);

                // Do not flip activePlayerIndex locally; wait for Host's authoritative SyncGameState
                UpdateTurnWaitingScreen();
                Debug.Log("[GameNetManager] Client sent Request End Turn packet to Host; awaiting confirmation.");
            }
        }

        public void BroadcastHeroMove(int playerIndex, IReadOnlyList<Vector2Int> path, float remainingMovementPoints)
        {
            if (!_isConnected || _currentMode == NetGameMode.Hotseat) return;
            if (path == null || path.Count == 0) return;

            var steps = new GridStep[path.Count];
            for (int i = 0; i < path.Count; i++)
            {
                steps[i] = new GridStep(path[i].x, path[i].y);
            }

            byte[] payload = HeroMoveCodec.Encode(playerIndex, remainingMovementPoints, steps);
            SendPacket(NetPacketType.HeroMove, payload);
        }

        public void BroadcastStartPvPBattle()
        {
            if (!_isConnected || _currentMode == NetGameMode.Hotseat) return;
            if (!IsMyTurn())
            {
                Debug.LogWarning("[GameNetManager] Cannot broadcast StartPvPBattle when it is not the local player's turn.");
                return;
            }

            int battleSeed = GenerateNonZeroBattleSeed();
            var gdm = GameDataManager.GetOrCreateInstance();
            if (gdm != null)
            {
                gdm.SetPendingBattleRngSeed(battleSeed);
            }
            BattleRng.InitializeShared(battleSeed);
            ResetBattleActionSequence();

            string snapshotJson = SaveSystem.GetCurrentGameStateJson();
            var pvpData = new NetStartPvPBattleData
            {
                initiatorPlayerIndex = _localPlayerIndex,
                battleRngSeed = battleSeed,
                gameStateJson = snapshotJson
            };
            string json = JsonUtility.ToJson(pvpData);
            byte[] payload = Encoding.UTF8.GetBytes(json);

            _sceneHandshake.BeginTransitionToBattle();
            SendPacket(NetPacketType.StartPvPBattle, payload);
            Debug.Log($"[GameNetManager] Broadcasted Start PvP Battle with authoritative pre-battle state ({json.Length} chars, RNG seed {battleSeed}) to opponent.");
        }

        public void BroadcastBattleAction(NetBattleActionData action)
        {
            if (action == null) return;
            if (action.actionType == NetBattleActionType.ReturnToWorld && _suppressReturnToWorldBroadcast)
            {
                _sceneHandshake.BeginTransitionToWorld();
                return;
            }

            action.sourcePlayerIndex = _localPlayerIndex;
            action.sequenceId = ++_outboundBattleSequenceId;
            string json = JsonUtility.ToJson(action);
            byte[] payload = Encoding.UTF8.GetBytes(json);
            SendPacket(NetPacketType.BattleAction, payload);
            if (action.actionType == NetBattleActionType.ReturnToWorld)
            {
                _sceneHandshake.BeginTransitionToWorld();
            }
            Debug.Log($"[GameNetManager] Broadcasted BattleAction '{action.actionType}' (seq {action.sequenceId}) to opponent.");
        }

        public void BroadcastDeploymentSync(NetDeploymentSyncData data)
        {
            if (data == null) return;
            string json = JsonUtility.ToJson(data);
            byte[] payload = Encoding.UTF8.GetBytes(json);
            SendPacket(NetPacketType.DeploymentSync, payload);
            Debug.Log($"[GameNetManager] Broadcasted DeploymentSync for Player {data.deployingPlayerIndex} ({data.placedUnits.Count} units).");
        }

        public void BroadcastMatchFinished(int winnerPlayerIndex, string reason)
        {
            var matchData = new NetMatchResultData { winnerPlayerIndex = winnerPlayerIndex, reason = reason };
            string json = JsonUtility.ToJson(matchData);
            byte[] payload = Encoding.UTF8.GetBytes(json);
            SendPacket(NetPacketType.MatchFinished, payload);
            Debug.Log($"[GameNetManager] Broadcasted MatchFinished: Winner Player {winnerPlayerIndex}.");
        }

        public void BroadcastChatMessage(string message)
        {
            message = CleanText(message, MaxChatLength);
            AddToChat(LocalDisplayName, message, isRemote: false);
            var chatData = new NetChatMessageData { senderPlayerIndex = _localPlayerIndex, senderName = LocalDisplayName, message = message };
            string json = JsonUtility.ToJson(chatData);
            byte[] payload = Encoding.UTF8.GetBytes(json);
            SendPacket(NetPacketType.ChatMessage, payload);
            Debug.Log($"[GameNetManager] Broadcasted ChatMessage from P{_localPlayerIndex}: '{message}'.");
        }

        private void SendSceneReady(NetSceneId sceneId)
        {
            if (!_isConnected || _currentMode == NetGameMode.Hotseat) return;
            if (_localPlayerIndex != 1 && _localPlayerIndex != 2) return;

            byte[] payload = SceneReadyCodec.Encode(_localPlayerIndex, sceneId);
            SendPacket(NetPacketType.SceneReady, payload);
            Debug.Log($"[GameNetManager] Sent SceneReady ({sceneId}) as Player {_localPlayerIndex}.");
        }

        private void DispatchRemoteHeroMove(HeroMovePayload move)
        {
            if (move == null || move.Path == null || move.Path.Count == 0) return;

            var vectorPath = new List<Vector2Int>(move.Path.Count);
            for (int i = 0; i < move.Path.Count; i++)
            {
                vectorPath.Add(new Vector2Int(move.Path[i].X, move.Path[i].Y));
            }

            WorldHero[] allHeroes = FindObjectsByType<WorldHero>(FindObjectsSortMode.None);
            foreach (var h in allHeroes)
            {
                if (h != null && h.PlayerIndex == move.PlayerIndex)
                {
                    h.ReplayRemotePath(vectorPath, move.RemainingMovementPoints);
                    return;
                }
            }

            // Fallback: update HeroData directly if scene WorldHero avatar does not exist
            var gdm = GameDataManager.GetOrCreateInstance();
            HeroData targetData = (gdm != null) ? (move.PlayerIndex == 1 ? gdm.player1Hero : gdm.player2Hero) : null;
            if (targetData != null)
            {
                targetData.worldPosition = vectorPath[vectorPath.Count - 1];
                targetData.currentMovementPoints = move.RemainingMovementPoints;
            }
        }

        private void DispatchBufferedBattlePacket(BufferedBattlePacket packet)
        {
            if (packet.IsDeployment)
            {
                if (packet.Deployment == null) return;
                var setup = _registeredBattleSetup ?? HommClone.Turns.BattleSetupManager.Instance ?? FindFirstObjectByType<HommClone.Turns.BattleSetupManager>();
                if (setup != null)
                {
                    setup.ApplyRemoteDeployment(packet.Deployment);
                }
            }
            else
            {
                if (packet.Action == null) return;
                if (packet.Action.actionType == NetBattleActionType.ReturnToWorld)
                {
                    // Halt further buffered battle packet flushing before unloading SampleScene
                    _sceneHandshake.BeginTransitionToWorld();
                }

                var bim = _registeredBattleInteraction ?? HommClone.Interaction.BattleInteractionManager.Instance ?? FindFirstObjectByType<HommClone.Interaction.BattleInteractionManager>();
                if (bim != null)
                {
                    bim.ExecuteRemoteBattleAction(packet.Action);
                }
            }
        }

        private void ResetSceneHandshakeRetainingLiveControllers()
        {
            _sceneHandshake.ResetAll();
            if (_registeredWorldMap != null)
            {
                _sceneHandshake.MarkWorldReady(null);
            }
            else
            {
                if (_registeredBattleSetup != null) _sceneHandshake.MarkBattleSetupReady(null);
                if (_registeredBattleInteraction != null) _sceneHandshake.MarkBattleInteractionReady(null);
            }
        }

        public void NotifyWorldSceneReady(WorldMapManager manager = null)
        {
            if (manager != null)
            {
                _registeredWorldMap = manager;
            }

            if (_currentMode == NetGameMode.Client && !string.IsNullOrEmpty(_pendingHostStateJson))
            {
                string pendingJson = _pendingHostStateJson;
                _pendingHostStateJson = null;
                Debug.Log($"[GameNetManager] Applying buffered Host Game State JSON ({pendingJson.Length} chars) on WorldMapScene ready.");
                SaveSystem.ApplyGameStateFromJson(pendingJson);
                UpdateTurnWaitingScreen();
            }

            bool shouldSendAck = _sceneHandshake.MarkWorldReady(DispatchRemoteHeroMove);
            if (shouldSendAck && IsConnected && _currentMode != NetGameMode.Hotseat)
            {
                SendSceneReady(NetSceneId.WorldMap);
            }
        }

        public void NotifyWorldSceneUnloaded(WorldMapManager manager = null)
        {
            if (manager != null && _registeredWorldMap != null && _registeredWorldMap != manager)
            {
                return;
            }
            _registeredWorldMap = null;
            _sceneHandshake.MarkWorldUnloaded();
        }

        public void NotifyBattleSetupReady(HommClone.Turns.BattleSetupManager setup)
        {
            _registeredBattleSetup = setup;
            bool shouldSendAck = _sceneHandshake.MarkBattleSetupReady(DispatchBufferedBattlePacket);
            if (shouldSendAck && IsConnected && _currentMode != NetGameMode.Hotseat)
            {
                SendSceneReady(NetSceneId.Battle);
            }
        }

        public void NotifyBattleSetupUnloaded(HommClone.Turns.BattleSetupManager setup)
        {
            if (setup != null && _registeredBattleSetup != null && _registeredBattleSetup != setup)
            {
                return;
            }
            _registeredBattleSetup = null;
            _sceneHandshake.MarkBattleSetupUnloaded();
        }

        public void NotifyBattleInteractionReady(HommClone.Interaction.BattleInteractionManager interaction)
        {
            _registeredBattleInteraction = interaction;
            bool shouldSendAck = _sceneHandshake.MarkBattleInteractionReady(DispatchBufferedBattlePacket);
            if (shouldSendAck && IsConnected && _currentMode != NetGameMode.Hotseat)
            {
                SendSceneReady(NetSceneId.Battle);
            }
        }

        public void NotifyBattleInteractionUnloaded(HommClone.Interaction.BattleInteractionManager interaction)
        {
            if (interaction != null && _registeredBattleInteraction != null && _registeredBattleInteraction != interaction)
            {
                return;
            }
            _registeredBattleInteraction = null;
            _sceneHandshake.MarkBattleInteractionUnloaded();
        }

        public void NotifyClientSceneReady()
        {
            NotifyWorldSceneReady(null);
        }
        #endregion

        public void StopNetworking()
        {
            CancellationTokenSource modeCts;
            CancellationTokenSource peerCts;
            NetworkStream stream;
            TcpClient client;
            TcpListener listener;
            ConcurrentQueue<OutboundPacket> queue;
            bool hadPeer;

            SayGoodbye();
            lock (_connectionLock)
            {
                hadPeer = _hasActivePeer;
                _activeSessionId++;
                _hasActivePeer = false;
                _isConnected = false;

                modeCts = _cancelSource;
                peerCts = _peerCancelSource;
                stream = _netStream;
                client = _socketClient;
                listener = _serverListener;
                queue = _outboundQueue;

                _cancelSource = null;
                _peerCancelSource = null;
                _netStream = null;
                _socketClient = null;
                _serverListener = null;
                _outboundQueue = null;
                _sendSignal = null;
            }

            if (queue != null)
            {
                while (queue.TryDequeue(out _)) { }
            }

            try { peerCts?.Cancel(); } catch { }
            try { modeCts?.Cancel(); } catch { }
            try { stream?.Close(); } catch { }
            try { client?.Close(); } catch { }
            try { listener?.Stop(); } catch { }
            try { peerCts?.Dispose(); } catch { }
            try { modeCts?.Dispose(); } catch { }

            while (_mainThreadQueue.TryDequeue(out _)) { }
            ResetSession();
            _isEndTurnRequestPending = false;
            _hasReceivedInitialHostSync = false;
            _pendingHostStateJson = null;
            ResetBattleActionSequence();
            ResetSceneHandshakeRetainingLiveControllers();

            if (hadPeer)
            {
                LastDisconnectReason = "Networking stopped locally.";
            }
        }

        public void UpdateTurnWaitingScreen(bool announceIfMyTurn = true)
        {
            var overlay = TurnWaitingOverlayUI.GetOrCreateInstance();
            var gdm = GameDataManager.GetOrCreateInstance();
            if (gdm == null || overlay == null) return;

            if (_currentMode == NetGameMode.Hotseat || IsDuelSession)
            {
                overlay.HideWaiting();
                return;
            }

            if (_currentMode == NetGameMode.Client && _isEndTurnRequestPending)
            {
                overlay.ShowPendingTurnConfirmation(gdm.currentDay, gdm.currentWeek, gdm.currentMonth);
                return;
            }

            if (!IsMyTurn())
            {
                overlay.ShowWaiting(gdm.activePlayerIndex, gdm.currentDay, gdm.currentWeek, gdm.currentMonth);
            }
            else
            {
                overlay.HideWaiting();
                if (announceIfMyTurn)
                {
                    var announce = TurnAnnouncementUI.Instance ?? FindFirstObjectByType<TurnAnnouncementUI>();
                    if (announce != null)
                    {
                        announce.AnnounceTurn(gdm.activePlayerIndex, gdm.currentDay);
                    }
                }
            }
        }
    }
}
