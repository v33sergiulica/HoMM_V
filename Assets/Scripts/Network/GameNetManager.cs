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
        ChatMessage = 9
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
        ReturnToWorld = 8
    }

    [System.Serializable]
    public class NetBattleActionData
    {
        public NetBattleActionType actionType;
        public int sourcePlayerIndex;
        public Vector2Int unitPos;
        public Vector2Int targetPos;
        public Vector2Int attackFromPos;
        public string spellName;
        public List<Vector2Int> path = new List<Vector2Int>();
    }

    /// <summary>
    /// High-performance, rock-solid TCP Network Manager for Turn-Based Multiplayer.
    /// Handles Host/Client connection, full GameState JSON synchronization, hero movements, and turn dispatching.
    /// Uses length-prefixed TCP streams with main-thread action dispatching for 100% reliability.
    /// </summary>
    public class GameNetManager : MonoBehaviour
    {
        public static GameNetManager Instance { get; private set; }

        [Header("Game Mode State")]
        [SerializeField] private NetGameMode _currentMode = NetGameMode.Hotseat;
        [SerializeField] private int _localPlayerIndex = 1;

        public NetGameMode CurrentMode => _currentMode;
        public int LocalPlayerIndex => _localPlayerIndex;
        public bool IsConnected { get; private set; } = false;
        public string TargetHostIp { get; private set; } = "127.0.0.1";
        public ushort TargetPort { get; private set; } = 7777;

        // TCP Networking
        private TcpListener _serverListener;
        private TcpClient _socketClient;
        private NetworkStream _netStream;
        private CancellationTokenSource _cancelSource;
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
                    Debug.LogError($"[GameNetManager] Error executing network action on main thread: {ex.Message}");
                }
            }
        }

        private void OnDestroy()
        {
            StopNetworking();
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
                return active == 2;
            }

            return true;
        }

        public void SetModeHotseat()
        {
            _currentMode = NetGameMode.Hotseat;
            _localPlayerIndex = 1;
            StopNetworking();
        }

        #region Host Mode (Server)
        public void StartHostMode(ushort port = 7777)
        {
            StopNetworking();
            _currentMode = NetGameMode.Host;
            _localPlayerIndex = 1;
            TargetPort = port;
            _cancelSource = new CancellationTokenSource();

            Task.Run(() => ServerListenLoop(port, _cancelSource.Token));
            Debug.Log($"[GameNetManager] Started TCP Server on port {port}. Waiting for Player 2...");
        }

        private async Task ServerListenLoop(ushort port, CancellationToken token)
        {
            try
            {
                _serverListener = new TcpListener(IPAddress.Any, port);
                _serverListener.Start();

                while (!token.IsCancellationRequested)
                {
                    TcpClient client = await _serverListener.AcceptTcpClientAsync();
                    Debug.Log($"[GameNetManager] Client connected from: {client.Client.RemoteEndPoint}");

                    _socketClient = client;
                    _netStream = client.GetStream();

                    _mainThreadQueue.Enqueue(() =>
                    {
                        IsConnected = true;
                        WorldNotificationUI.ShowNotification("MULTIPLAYER", "Player 2 (Necropolis) connected!", accentColor: new Color(0.2f, 0.9f, 0.4f));
                        UpdateTurnWaitingScreen();
                        BroadcastTurnToAll();
                    });

                    _ = Task.Run(() => SocketReadLoop(_netStream, token));
                }
            }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                {
                    Debug.LogWarning($"[GameNetManager] Server listen loop notice: {ex.Message}");
                }
            }
        }
        #endregion

        #region Client Mode
        public void StartClientMode(string ip = "127.0.0.1", ushort port = 7777)
        {
            StopNetworking();
            _currentMode = NetGameMode.Client;
            _localPlayerIndex = 2;
            TargetHostIp = string.IsNullOrWhiteSpace(ip) ? "127.0.0.1" : ip.Trim();
            TargetPort = port;
            _cancelSource = new CancellationTokenSource();

            Task.Run(() => ClientConnectLoop(TargetHostIp, port, _cancelSource.Token));
            Debug.Log($"[GameNetManager] Connecting to Host at {TargetHostIp}:{port} as Player 2...");
        }

        private async Task ClientConnectLoop(string ip, ushort port, CancellationToken token)
        {
            int attempts = 0;
            ip = ip.Trim();
            _mainThreadQueue.Enqueue(() =>
            {
                WorldNotificationUI.ShowNotification("CONNECTING", $"Connecting to Host at {ip}:{port}...", accentColor: new Color(0.2f, 0.7f, 1f));
            });

            while (!token.IsCancellationRequested && !IsConnected && attempts < 30)
            {
                attempts++;
                try
                {
                    var client = new TcpClient();
                    if (IPAddress.TryParse(ip, out IPAddress ipAddr))
                    {
                        await client.ConnectAsync(ipAddr, port);
                    }
                    else
                    {
                        await client.ConnectAsync(ip, port);
                    }

                    _socketClient = client;
                    _netStream = client.GetStream();

                    _mainThreadQueue.Enqueue(() =>
                    {
                        IsConnected = true;
                        WorldNotificationUI.ShowNotification("CONNECTED", $"Connected to Host (Player 1) at {ip}:{port}!", accentColor: new Color(0.2f, 0.9f, 0.4f));
                        UpdateTurnWaitingScreen();
                        var fog = World.WorldFogOfWarManager.Instance;
                        if (fog != null) fog.RefreshFogOfWar();
                    });

                    _ = Task.Run(() => SocketReadLoop(_netStream, token));
                    return;
                }
                catch (Exception ex)
                {
                    if (attempts == 1 || attempts % 5 == 0)
                    {
                        string err = ex.Message;
                        _mainThreadQueue.Enqueue(() =>
                        {
                            WorldNotificationUI.ShowNotification("RETRYING...", $"Attempt {attempts}/30 connecting to {ip}:{port}\n({err})", accentColor: new Color(1f, 0.7f, 0.2f));
                        });
                    }
                    await Task.Delay(1000, token);
                }
            }

            if (!IsConnected)
            {
                _mainThreadQueue.Enqueue(() =>
                {
                    WorldNotificationUI.ShowNotification("CONNECTION FAILED", $"Could not reach Host at {ip}:{port}.\nPlease verify the Host IP and Firewall.", accentColor: new Color(0.9f, 0.2f, 0.2f));
                });
            }
        }
        #endregion

        #region Socket Reading & Packet Processing
        private async Task SocketReadLoop(NetworkStream stream, CancellationToken token)
        {
            byte[] headerBuffer = new byte[5]; // 1 byte packet type + 4 bytes length

            try
            {
                while (!token.IsCancellationRequested && stream != null && stream.CanRead)
                {
                    // Read 5-byte header
                    if (!await ReadExactBytesAsync(stream, headerBuffer, 5, token)) break;

                    NetPacketType packetType = (NetPacketType)headerBuffer[0];
                    int payloadLength = BitConverter.ToInt32(headerBuffer, 1);

                    if (payloadLength < 0 || payloadLength > 10 * 1024 * 1024)
                    {
                        Debug.LogError($"[GameNetManager] Invalid payload size received: {payloadLength}");
                        break;
                    }

                    byte[] payload = new byte[payloadLength];
                    if (payloadLength > 0)
                    {
                        if (!await ReadExactBytesAsync(stream, payload, payloadLength, token)) break;
                    }

                    // Process Packet
                    ProcessIncomingPacket(packetType, payload);
                }
            }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                {
                    Debug.LogWarning($"[GameNetManager] Socket disconnect notice: {ex.Message}");
                }
            }
            finally
            {
                _mainThreadQueue.Enqueue(() =>
                {
                    IsConnected = false;
                    UpdateTurnWaitingScreen();
                });
            }
        }

        private async Task<bool> ReadExactBytesAsync(NetworkStream stream, byte[] buffer, int count, CancellationToken token)
        {
            int totalRead = 0;
            while (totalRead < count)
            {
                int read = await stream.ReadAsync(buffer, totalRead, count - totalRead, token);
                if (read == 0) return false;
                totalRead += read;
            }
            return true;
        }

        private void ProcessIncomingPacket(NetPacketType type, byte[] payload)
        {
            switch (type)
            {
                case NetPacketType.SyncGameState:
                    string stateJson = Encoding.UTF8.GetString(payload);
                    _mainThreadQueue.Enqueue(() =>
                    {
                        Debug.Log($"[GameNetManager] Received Full Game State JSON ({stateJson.Length} chars). Applying...");
                        SaveSystem.ApplyGameStateFromJson(stateJson);
                        UpdateTurnWaitingScreen();
                    });
                    break;

                case NetPacketType.RequestEndTurn:
                    string clientJson = Encoding.UTF8.GetString(payload);
                    _mainThreadQueue.Enqueue(() =>
                    {
                        Debug.Log($"[GameNetManager] Server received Request End Turn from Client ({clientJson.Length} chars). Processing day advancement...");
                        if (!string.IsNullOrEmpty(clientJson))
                        {
                            SaveSystem.ApplyGameStateFromJson(clientJson);
                        }

                        var gdm = GameDataManager.GetOrCreateInstance();
                        if (gdm != null)
                        {
                            // Advance day, give income, and switch active player to Player 1
                            gdm.ProcessDaySkip();
                            gdm.ProcessDailyIncome();
                            gdm.activePlayerIndex = 1;
                            if (gdm.player1Hero != null)
                            {
                                gdm.player1Hero.maxMovementPoints = gdm.player1Hero.GetEffectiveMaxMovementPoints();
                                gdm.player1Hero.currentMovementPoints = gdm.player1Hero.maxMovementPoints;
                            }
                        }

                        var mapMan = WorldMapManager.Instance ?? FindFirstObjectByType<WorldMapManager>();
                        if (mapMan != null)
                        {
                            mapMan.FocusCameraOnActiveHero();
                            mapMan.UpdateUI();
                        }

                        // Broadcast new turn state to all clients!
                        BroadcastTurnToAll();
                    });
                    break;

                case NetPacketType.HeroMove:
                    using (var ms = new MemoryStream(payload))
                    using (var br = new BinaryReader(ms))
                    {
                        int pIndex = br.ReadInt32();
                        int targetX = br.ReadInt32();
                        int targetY = br.ReadInt32();
                        Vector2Int targetPos = new Vector2Int(targetX, targetY);

                        _mainThreadQueue.Enqueue(() =>
                        {
                            WorldHero[] allHeroes = FindObjectsByType<WorldHero>(FindObjectsSortMode.None);
                            foreach (var h in allHeroes)
                            {
                                if (h != null && h.PlayerIndex == pIndex)
                                {
                                    h.MoveTo(targetPos);
                                    break;
                                }
                            }
                        });
                    }
                    break;

                case NetPacketType.StartPvPBattle:
                    _mainThreadQueue.Enqueue(() =>
                    {
                        Debug.Log("[GameNetManager] Received Start PvP Battle from opponent! Loading Battle Scene...");
                        var gdm = GameDataManager.GetOrCreateInstance();
                        if (gdm != null)
                        {
                            gdm.isPvPBattle = true;
                        }
                        var mapMan = WorldMapManager.Instance ?? FindFirstObjectByType<WorldMapManager>();
                        string targetScene = mapMan != null && !string.IsNullOrEmpty(mapMan.BattleSceneName) ? mapMan.BattleSceneName : "SampleScene";
                        SceneManager.LoadScene(targetScene);
                    });
                    break;

                case NetPacketType.BattleAction:
                    string json = Encoding.UTF8.GetString(payload);
                    _mainThreadQueue.Enqueue(() =>
                    {
                        try
                        {
                            var actionData = JsonUtility.FromJson<NetBattleActionData>(json);
                            if (actionData != null)
                            {
                                var bim = FindFirstObjectByType<HommClone.Interaction.BattleInteractionManager>();
                                if (bim != null)
                                {
                                    bim.ExecuteRemoteBattleAction(actionData);
                                }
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
                        try
                        {
                            var deployData = JsonUtility.FromJson<NetDeploymentSyncData>(deployJson);
                            if (deployData != null)
                            {
                                var setup = FindFirstObjectByType<HommClone.Turns.BattleSetupManager>();
                                if (setup != null)
                                {
                                    setup.ApplyRemoteDeployment(deployData);
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            Debug.LogError($"[GameNetManager] Error parsing DeploymentSync payload: {ex.Message}");
                        }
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
        private readonly SemaphoreSlim _sendLock = new SemaphoreSlim(1, 1);

        private void SendPacket(NetPacketType type, byte[] payload = null)
        {
            if (!IsConnected || _netStream == null || !_netStream.CanWrite)
            {
                return;
            }

            payload = payload ?? Array.Empty<byte>();
            byte[] header = new byte[5];
            header[0] = (byte)type;
            byte[] lenBytes = BitConverter.GetBytes(payload.Length);
            Array.Copy(lenBytes, 0, header, 1, 4);

            byte[] fullPacket = new byte[5 + payload.Length];
            Array.Copy(header, 0, fullPacket, 0, 5);
            if (payload.Length > 0)
            {
                Array.Copy(payload, 0, fullPacket, 5, payload.Length);
            }

            Task.Run(async () =>
            {
                await _sendLock.WaitAsync();
                try
                {
                    if (_netStream != null && _netStream.CanWrite)
                    {
                        await _netStream.WriteAsync(fullPacket, 0, fullPacket.Length);
                        await _netStream.FlushAsync();
                        Debug.Log($"[GameNetManager] Successfully sent packet {type} ({fullPacket.Length} bytes).");
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[GameNetManager] Error sending packet {type}: {ex.Message}");
                }
                finally
                {
                    _sendLock.Release();
                }
            });
        }

        public void BroadcastTurnToAll()
        {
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
                string clientJson = SaveSystem.GetCurrentGameStateJson();
                byte[] payload = Encoding.UTF8.GetBytes(clientJson);
                SendPacket(NetPacketType.RequestEndTurn, payload);

                // Immediately switch client local state to waiting mode for Player 1
                var gdm = GameDataManager.GetOrCreateInstance();
                if (gdm != null)
                {
                    gdm.activePlayerIndex = 1;
                }
                UpdateTurnWaitingScreen();
                Debug.Log("[GameNetManager] Client sent Request End Turn packet to Host.");
            }
        }

        public void BroadcastHeroMove(int playerIndex, Vector2Int targetPos)
        {
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write(playerIndex);
                bw.Write(targetPos.x);
                bw.Write(targetPos.y);
                SendPacket(NetPacketType.HeroMove, ms.ToArray());
            }
        }

        public void BroadcastStartPvPBattle()
        {
            SendPacket(NetPacketType.StartPvPBattle);
            Debug.Log("[GameNetManager] Broadcasted Start PvP Battle to opponent.");
        }

        public void BroadcastBattleAction(NetBattleActionData action)
        {
            if (action == null) return;
            action.sourcePlayerIndex = _localPlayerIndex;
            string json = JsonUtility.ToJson(action);
            byte[] payload = Encoding.UTF8.GetBytes(json);
            SendPacket(NetPacketType.BattleAction, payload);
            Debug.Log($"[GameNetManager] Broadcasted BattleAction '{action.actionType}' to opponent.");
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
            string sender = _localPlayerIndex == 1 ? "Lord Christian" : "Sandro";
            var chatData = new NetChatMessageData { senderPlayerIndex = _localPlayerIndex, senderName = sender, message = message };
            string json = JsonUtility.ToJson(chatData);
            byte[] payload = Encoding.UTF8.GetBytes(json);
            SendPacket(NetPacketType.ChatMessage, payload);
            Debug.Log($"[GameNetManager] Broadcasted ChatMessage from P{_localPlayerIndex}: '{message}'.");
        }

        public void NotifyClientSceneReady()
        {
            if (_currentMode == NetGameMode.Client && IsConnected)
            {
                Debug.Log("[GameNetManager] Client scene ready.");
            }
        }
        #endregion

        public void StopNetworking()
        {
            try
            {
                IsConnected = false;
                _cancelSource?.Cancel();

                _netStream?.Close();
                _socketClient?.Close();
                _serverListener?.Stop();

                _netStream = null;
                _socketClient = null;
                _serverListener = null;
                _cancelSource = null;
            }
            catch { }
        }

        public void UpdateTurnWaitingScreen()
        {
            var overlay = TurnWaitingOverlayUI.GetOrCreateInstance();
            var gdm = GameDataManager.GetOrCreateInstance();
            if (gdm == null || overlay == null) return;

            if (_currentMode == NetGameMode.Hotseat)
            {
                overlay.HideWaiting();
                return;
            }

            if (!IsMyTurn())
            {
                overlay.ShowWaiting(gdm.activePlayerIndex, gdm.currentDay, gdm.currentWeek, gdm.currentMonth);
            }
            else
            {
                overlay.HideWaiting();
                var announce = TurnAnnouncementUI.Instance ?? FindFirstObjectByType<TurnAnnouncementUI>();
                if (announce != null)
                {
                    announce.AnnounceTurn(gdm.activePlayerIndex, gdm.currentDay);
                }
            }
        }
    }
}
