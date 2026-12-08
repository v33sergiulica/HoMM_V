using System.Collections.Generic;
using NUnit.Framework;
using HommClone.Network.Sync;

namespace HommClone.Tests.EditMode
{
    public class WorldBattleSyncTests
    {
        [Test]
        public void HeroMoveCodec_RoundTrip_PreservesExactOrderedPathAndRemainingMp()
        {
            var path = new List<GridStep>
            {
                new GridStep(3, 2),
                new GridStep(4, 2),
                new GridStep(5, 2),
                new GridStep(5, 3),
                new GridStep(6, 3)
            };

            byte[] encoded = HeroMoveCodec.Encode(2, 9.75f, path);
            bool ok = HeroMoveCodec.TryDecode(encoded, out HeroMovePayload decoded);

            Assert.IsTrue(ok);
            Assert.IsNotNull(decoded);
            Assert.AreEqual(2, decoded.PlayerIndex);
            Assert.AreEqual(9.75f, decoded.RemainingMovementPoints, 0.0001f);
            Assert.AreEqual(path.Count, decoded.Path.Count);
            for (int i = 0; i < path.Count; i++)
            {
                Assert.AreEqual(path[i], decoded.Path[i]);
            }
        }

        [Test]
        public void HeroMoveCodec_RejectsMalformedPayloadsAndOutOfTurnAuthority()
        {
            var validPath = new List<GridStep> { new GridStep(1, 1), new GridStep(1, 2) };
            byte[] validBytes = HeroMoveCodec.Encode(1, 10f, validPath);

            // Truncated payload must fail
            byte[] truncated = new byte[validBytes.Length - 3];
            System.Array.Copy(validBytes, truncated, truncated.Length);
            Assert.IsFalse(HeroMoveCodec.TryDecode(truncated, out _));
            Assert.IsFalse(HeroMoveCodec.TryDecode(null, out _));
            Assert.IsFalse(HeroMoveCodec.TryDecode(new byte[4], out _));

            // Authority checks: remote mover must match active turn and must not be local player
            Assert.IsTrue(HeroMoveCodec.IsAuthorizedMover(packetPlayerIndex: 2, localPlayerIndex: 1, activeTurnPlayerIndex: 2));
            Assert.IsTrue(HeroMoveCodec.IsAuthorizedMover(packetPlayerIndex: 1, localPlayerIndex: 2, activeTurnPlayerIndex: 1));
            Assert.IsFalse(HeroMoveCodec.IsAuthorizedMover(packetPlayerIndex: 2, localPlayerIndex: 1, activeTurnPlayerIndex: 1));
            Assert.IsFalse(HeroMoveCodec.IsAuthorizedMover(packetPlayerIndex: 1, localPlayerIndex: 1, activeTurnPlayerIndex: 1));
            Assert.IsFalse(HeroMoveCodec.IsAuthorizedMover(packetPlayerIndex: 0, localPlayerIndex: 1, activeTurnPlayerIndex: 0));
        }

        [Test]
        public void SceneReadyCodec_RoundTrip_EncodesPlayerIndexAndSceneId()
        {
            byte[] battleReady = SceneReadyCodec.Encode(2, NetSceneId.Battle);
            Assert.IsTrue(SceneReadyCodec.TryDecode(battleReady, out int pIdx, out NetSceneId scene));
            Assert.AreEqual(2, pIdx);
            Assert.AreEqual(NetSceneId.Battle, scene);

            byte[] worldReady = SceneReadyCodec.Encode(1, NetSceneId.WorldMap);
            Assert.IsTrue(SceneReadyCodec.TryDecode(worldReady, out pIdx, out scene));
            Assert.AreEqual(1, pIdx);
            Assert.AreEqual(NetSceneId.WorldMap, scene);

            Assert.IsFalse(SceneReadyCodec.TryDecode(new byte[] { 1, 2 }, out _, out _));
        }

        [Test]
        public void BattleHandshake_BuffersUntilBothControllersReady_FlushesFifo_AndSuppressesDuplicateSceneReady()
        {
            var sm = new SceneHandshakeStateMachine<string, string>();
            var flushed = new List<string>();

            // Packets arriving while SampleScene is loading
            Assert.IsFalse(sm.EnqueueOrDispatchBattle("Deploy_P1", flushed.Add));
            Assert.IsFalse(sm.EnqueueOrDispatchBattle("Deploy_P2", flushed.Add));
            Assert.IsFalse(sm.EnqueueOrDispatchBattle("Action_Move_1", flushed.Add));
            Assert.AreEqual(0, flushed.Count);
            Assert.AreEqual(3, sm.BufferedBattlePacketCount);

            // Only BattleSetupManager ready -> must NOT flush or emit SceneReady yet
            bool sendReady1 = sm.MarkBattleSetupReady(flushed.Add);
            Assert.IsFalse(sendReady1);
            Assert.IsFalse(sm.IsBattleSceneReady);
            Assert.AreEqual(0, flushed.Count);

            // BattleInteractionManager also ready -> emits SceneReady ONCE and flushes strictly FIFO
            bool sendReady2 = sm.MarkBattleInteractionReady(flushed.Add);
            Assert.IsTrue(sendReady2);
            Assert.IsTrue(sm.IsBattleSceneReady);
            Assert.AreEqual(0, sm.BufferedBattlePacketCount);
            CollectionAssert.AreEqual(new[] { "Deploy_P1", "Deploy_P2", "Action_Move_1" }, flushed);

            // Duplicate ready call on the same scene load must NOT emit a second SceneReady packet
            Assert.IsFalse(sm.MarkBattleInteractionReady(flushed.Add));
            Assert.IsFalse(sm.MarkBattleSetupReady(flushed.Add));
        }

        [Test]
        public void BattleHandshake_StopsFlushingImmediately_WhenDispatchedPacketTriggersSceneUnload()
        {
            var sm = new SceneHandshakeStateMachine<string, string>();
            var executed = new List<string>();

            sm.EnqueueOrDispatchBattle("Action_FinalHit", null);
            sm.EnqueueOrDispatchBattle("Action_ReturnToWorld", null);
            sm.EnqueueOrDispatchBattle("Stale_PostExitPacket", null);

            sm.MarkBattleSetupReady(null);
            sm.MarkBattleInteractionReady(pkt =>
            {
                executed.Add(pkt);
                if (pkt == "Action_ReturnToWorld")
                {
                    sm.BeginTransitionToWorld();
                }
            });

            // Must stop right at ReturnToWorld and never dispatch Stale_PostExitPacket
            CollectionAssert.AreEqual(new[] { "Action_FinalHit", "Action_ReturnToWorld" }, executed);
            Assert.IsFalse(sm.IsBattleSceneReady);
            Assert.AreEqual(0, sm.BufferedBattlePacketCount);
        }

        [Test]
        public void SceneTransitions_ClearExitedSceneBuffer_KeepDestinationPackets_AndResetAllClearsEverything()
        {
            var sm = new SceneHandshakeStateMachine<string, string>();
            var worldFlushed = new List<string>();

            // Stale world packet queued right before entering battle, plus early battle packet arriving during load
            sm.EnqueueOrDispatchWorld("Stale_HeroMove", null);
            sm.BeginTransitionToBattle();
            sm.EnqueueOrDispatchBattle("Early_Deploy_P1", null);
            sm.MarkWorldUnloaded();

            Assert.AreEqual(0, sm.BufferedWorldPacketCount);
            Assert.AreEqual(1, sm.BufferedBattlePacketCount);

            // Early world packet arriving while returning from battle must survive MarkBattleSetupUnloaded
            sm.BeginTransitionToWorld();
            sm.EnqueueOrDispatchWorld("Early_PostBattle_Move", null);
            sm.MarkBattleSetupUnloaded();
            sm.MarkBattleInteractionUnloaded();

            Assert.AreEqual(0, sm.BufferedBattlePacketCount);
            Assert.AreEqual(1, sm.BufferedWorldPacketCount);

            bool shouldSendWorldReady = sm.MarkWorldReady(worldFlushed.Add);
            Assert.IsTrue(shouldSendWorldReady);
            Assert.IsFalse(sm.MarkWorldReady(worldFlushed.Add)); // no duplicate SceneReady on same load
            CollectionAssert.AreEqual(new[] { "Early_PostBattle_Move" }, worldFlushed);

            // Disconnect / StopNetworking clears all queues and readiness
            sm.EnqueueOrDispatchBattle("Orphan_Battle", null);
            sm.RecordRemoteSceneReady(NetSceneId.WorldMap);
            sm.ResetAll();

            Assert.IsFalse(sm.IsWorldSceneReady);
            Assert.IsFalse(sm.IsBattleSceneReady);
            Assert.AreEqual(NetSceneId.None, sm.RemoteReadyScene);
            Assert.AreEqual(0, sm.BufferedWorldPacketCount);
            Assert.AreEqual(0, sm.BufferedBattlePacketCount);
        }
    }
}
