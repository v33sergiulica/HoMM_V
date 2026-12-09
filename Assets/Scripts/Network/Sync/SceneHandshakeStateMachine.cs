using System;
using System.Collections.Generic;
using System.IO;

namespace HommClone.Network.Sync
{
    public enum NetSceneId : byte
    {
        None = 0,
        WorldMap = 1,
        Battle = 2
    }

    public static class SceneReadyCodec
    {
        private const int FrameByteSize = 5; // playerIndex (4) + sceneId (1)

        public static byte[] Encode(int playerIndex, NetSceneId sceneId)
        {
            if (playerIndex != 1 && playerIndex != 2)
                throw new ArgumentOutOfRangeException(nameof(playerIndex), "Player index must be 1 or 2.");
            if (sceneId != NetSceneId.WorldMap && sceneId != NetSceneId.Battle)
                throw new ArgumentOutOfRangeException(nameof(sceneId), "SceneId must be WorldMap or Battle.");

            using (var ms = new MemoryStream(FrameByteSize))
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write(playerIndex);
                bw.Write((byte)sceneId);
                return ms.ToArray();
            }
        }

        public static bool TryDecode(byte[] payload, out int playerIndex, out NetSceneId sceneId)
        {
            playerIndex = 0;
            sceneId = NetSceneId.None;
            if (payload == null || payload.Length != FrameByteSize)
            {
                return false;
            }

            try
            {
                using (var ms = new MemoryStream(payload, writable: false))
                using (var br = new BinaryReader(ms))
                {
                    int pIdx = br.ReadInt32();
                    byte rawScene = br.ReadByte();
                    if ((pIdx != 1 && pIdx != 2) || (rawScene != (byte)NetSceneId.WorldMap && rawScene != (byte)NetSceneId.Battle))
                    {
                        return false;
                    }

                    playerIndex = pIdx;
                    sceneId = (NetSceneId)rawScene;
                    return true;
                }
            }
            catch
            {
                playerIndex = 0;
                sceneId = NetSceneId.None;
                return false;
            }
        }
    }

    /// <summary>
    /// Pure FIFO scene-readiness and packet-buffering state machine.
    /// Guarantees packets arriving before target scene controllers finish Start() are buffered
    /// and flushed in exact arrival order, prevents duplicate SceneReady emissions per scene load,
    /// and halts flushing immediately if a dispatched packet unloads/transitions the active scene.
    /// </summary>
    public sealed class SceneHandshakeStateMachine<TWorldPacket, TBattlePacket>
    {
        public const int MaxBufferedPacketsPerScene = 256;

        private readonly Queue<TWorldPacket> _worldQueue = new Queue<TWorldPacket>();
        private readonly Queue<TBattlePacket> _battleQueue = new Queue<TBattlePacket>();

        private bool _hasSentWorldReadyForCurrentLoad;
        private bool _hasSentBattleReadyForCurrentLoad;
        private bool _isFlushingWorld;
        private bool _isFlushingBattle;

        public bool IsWorldSceneReady { get; private set; }
        public bool IsBattleSetupReady { get; private set; }
        public bool IsBattleInteractionReady { get; private set; }
        public bool IsBattleSceneReady => IsBattleSetupReady && IsBattleInteractionReady;
        public NetSceneId RemoteReadyScene { get; private set; } = NetSceneId.None;

        public int BufferedWorldPacketCount => _worldQueue.Count;
        public int BufferedBattlePacketCount => _battleQueue.Count;

        public bool EnqueueOrDispatchWorld(TWorldPacket packet, Action<TWorldPacket> dispatcher)
        {
            if (IsWorldSceneReady && !_isFlushingWorld && _worldQueue.Count == 0)
            {
                dispatcher?.Invoke(packet);
                return true;
            }

            if (_worldQueue.Count >= MaxBufferedPacketsPerScene)
            {
                _worldQueue.Dequeue();
            }
            _worldQueue.Enqueue(packet);

            if (IsWorldSceneReady && !_isFlushingWorld)
            {
                FlushWorldQueue(dispatcher);
            }
            return false;
        }

        public bool EnqueueOrDispatchBattle(TBattlePacket packet, Action<TBattlePacket> dispatcher)
        {
            if (IsBattleSceneReady && !_isFlushingBattle && _battleQueue.Count == 0)
            {
                dispatcher?.Invoke(packet);
                return true;
            }

            if (_battleQueue.Count >= MaxBufferedPacketsPerScene)
            {
                _battleQueue.Dequeue();
            }
            _battleQueue.Enqueue(packet);

            if (IsBattleSceneReady && !_isFlushingBattle)
            {
                FlushBattleQueue(dispatcher);
            }
            return false;
        }

        /// <summary>
        /// Marks WorldMapScene ready, flushes buffered world packets in FIFO order,
        /// and returns true ONLY on the first ready notification for this scene load.
        /// </summary>
        public bool MarkWorldReady(Action<TWorldPacket> dispatcher)
        {
            IsWorldSceneReady = true;
            bool shouldSendSceneReady = !_hasSentWorldReadyForCurrentLoad;
            _hasSentWorldReadyForCurrentLoad = true;

            FlushWorldQueue(dispatcher);
            return shouldSendSceneReady;
        }

        public void MarkWorldUnloaded()
        {
            IsWorldSceneReady = false;
            _hasSentWorldReadyForCurrentLoad = false;
            _worldQueue.Clear();
        }

        /// <summary>
        /// Marks BattleSetupManager ready. Once BOTH BattleSetupManager and BattleInteractionManager
        /// are ready, flushes buffered battle packets in FIFO order and returns true ONCE per battle load.
        /// </summary>
        public bool MarkBattleSetupReady(Action<TBattlePacket> dispatcher)
        {
            IsBattleSetupReady = true;
            return TryCompleteBattleReadyAndFlush(dispatcher);
        }

        /// <summary>
        /// Marks BattleInteractionManager ready. Once BOTH BattleSetupManager and BattleInteractionManager
        /// are ready, flushes buffered battle packets in FIFO order and returns true ONCE per battle load.
        /// </summary>
        public bool MarkBattleInteractionReady(Action<TBattlePacket> dispatcher)
        {
            IsBattleInteractionReady = true;
            return TryCompleteBattleReadyAndFlush(dispatcher);
        }

        public void MarkBattleSetupUnloaded()
        {
            IsBattleSetupReady = false;
            _hasSentBattleReadyForCurrentLoad = false;
            _battleQueue.Clear();
        }

        public void MarkBattleInteractionUnloaded()
        {
            IsBattleInteractionReady = false;
            _hasSentBattleReadyForCurrentLoad = false;
            _battleQueue.Clear();
        }

        public void BeginTransitionToBattle()
        {
            IsWorldSceneReady = false;
            _hasSentWorldReadyForCurrentLoad = false;
            _worldQueue.Clear();
            if (RemoteReadyScene == NetSceneId.WorldMap)
            {
                RemoteReadyScene = NetSceneId.None;
            }
        }

        public void BeginTransitionToWorld()
        {
            IsBattleSetupReady = false;
            IsBattleInteractionReady = false;
            _hasSentBattleReadyForCurrentLoad = false;
            _battleQueue.Clear();
            if (RemoteReadyScene == NetSceneId.Battle)
            {
                RemoteReadyScene = NetSceneId.None;
            }
        }

        public void RecordRemoteSceneReady(NetSceneId sceneId)
        {
            RemoteReadyScene = sceneId;
        }

        public void ResetAll()
        {
            IsWorldSceneReady = false;
            IsBattleSetupReady = false;
            IsBattleInteractionReady = false;
            _hasSentWorldReadyForCurrentLoad = false;
            _hasSentBattleReadyForCurrentLoad = false;
            RemoteReadyScene = NetSceneId.None;
            _worldQueue.Clear();
            _battleQueue.Clear();
        }

        private bool TryCompleteBattleReadyAndFlush(Action<TBattlePacket> dispatcher)
        {
            if (!IsBattleSceneReady)
            {
                return false;
            }

            bool shouldSendSceneReady = !_hasSentBattleReadyForCurrentLoad;
            _hasSentBattleReadyForCurrentLoad = true;

            FlushBattleQueue(dispatcher);
            return shouldSendSceneReady;
        }

        private void FlushWorldQueue(Action<TWorldPacket> dispatcher)
        {
            if (_isFlushingWorld) return;
            _isFlushingWorld = true;
            try
            {
                while (IsWorldSceneReady && _worldQueue.Count > 0)
                {
                    TWorldPacket next = _worldQueue.Dequeue();
                    dispatcher?.Invoke(next);
                }
            }
            finally
            {
                _isFlushingWorld = false;
            }
        }

        private void FlushBattleQueue(Action<TBattlePacket> dispatcher)
        {
            if (_isFlushingBattle) return;
            _isFlushingBattle = true;
            try
            {
                while (IsBattleSceneReady && _battleQueue.Count > 0)
                {
                    TBattlePacket next = _battleQueue.Dequeue();
                    dispatcher?.Invoke(next);
                }
            }
            finally
            {
                _isFlushingBattle = false;
            }
        }
    }
}
