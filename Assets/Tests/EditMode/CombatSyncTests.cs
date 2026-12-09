using System.Collections.Generic;
using NUnit.Framework;
using HommClone.Combat.Sync;

namespace HommClone.Tests.EditMode
{
    public class CombatSyncTests
    {
        private sealed class FakeBattleAction
        {
            public string Name;
            public int SourcePlayerIndex;
            public bool StartsAsyncAnimation;
            public bool TriggersBattleExit;

            public FakeBattleAction(string name, int sourcePlayerIndex, bool startsAsyncAnimation = false, bool triggersBattleExit = false)
            {
                Name = name;
                SourcePlayerIndex = sourcePlayerIndex;
                StartsAsyncAnimation = startsAsyncAnimation;
                TriggersBattleExit = triggersBattleExit;
            }
        }

        [Test]
        public void BattleRng_IdenticalSeeds_ProduceIdenticalSequences()
        {
            var rngA = new BattleRng(424242);
            var rngB = new BattleRng(424242);

            for (int i = 0; i < 64; i++)
            {
                Assert.AreEqual(rngA.NextInt(20, 61), rngB.NextInt(20, 61));
                Assert.AreEqual(rngA.NextInt(100), rngB.NextInt(100));
                Assert.AreEqual(rngA.NextFloat(), rngB.NextFloat());
                Assert.AreEqual(rngA.NextFloat(-5f, 12.5f), rngB.NextFloat(-5f, 12.5f));
            }

            Assert.AreEqual(rngA.RollCount, rngB.RollCount);
            Assert.AreEqual(256, rngA.RollCount);
        }

        [Test]
        public void BattleRng_ResetAndReseed_ReplayExpectedStreams()
        {
            var rng = new BattleRng(98765);
            var firstRun = new List<int>();
            for (int i = 0; i < 16; i++)
            {
                firstRun.Add(rng.NextInt(10, 51));
            }

            Assert.AreEqual(16, rng.RollCount);

            rng.Reset();
            Assert.AreEqual(0, rng.RollCount);
            Assert.AreEqual(98765, rng.CurrentSeed);
            for (int i = 0; i < 16; i++)
            {
                Assert.AreEqual(firstRun[i], rng.NextInt(10, 51));
            }

            rng.Reseed(11111);
            Assert.AreEqual(0, rng.RollCount);
            Assert.AreEqual(11111, rng.CurrentSeed);
            var reference = new BattleRng(11111);
            for (int i = 0; i < 16; i++)
            {
                Assert.AreEqual(reference.NextInt(10, 51), rng.NextInt(10, 51));
            }
        }

        [Test]
        public void BattleRng_BoundsAndDegenerateRanges_AreSafeAndMatchUnityRangeSemantics()
        {
            var rng = new BattleRng(777);

            // Exact [minInclusive, maxExclusive) semantics matching Random.Range(MinDamage * count, (MaxDamage * count) + 1)
            bool sawMin = false;
            bool sawMaxInclusive = false;
            for (int i = 0; i < 500; i++)
            {
                int dmg = rng.NextInt(10, 14); // should yield 10, 11, 12, or 13 — never 14
                Assert.GreaterOrEqual(dmg, 10);
                Assert.Less(dmg, 14);
                if (dmg == 10) sawMin = true;
                if (dmg == 13) sawMaxInclusive = true;

                float unitFloat = rng.NextFloat();
                Assert.GreaterOrEqual(unitFloat, 0f);
                Assert.Less(unitFloat, 1f);

                float rangedFloat = rng.NextFloat(2.5f, 7.5f);
                Assert.GreaterOrEqual(rangedFloat, 2.5f);
                Assert.LessOrEqual(rangedFloat, 7.5f);
            }
            Assert.IsTrue(sawMin);
            Assert.IsTrue(sawMaxInclusive);

            // Fixed-damage creature stack (MinDamage == MaxDamage => NextInt(20, 21) == 20)
            Assert.AreEqual(20, rng.NextInt(20, 21));

            // Degenerate min >= max never throws and returns minInclusive while advancing RollCount
            int rollsBefore = rng.RollCount;
            Assert.DoesNotThrow(() =>
            {
                Assert.AreEqual(15, rng.NextInt(15, 15));
                Assert.AreEqual(25, rng.NextInt(25, 10));
                Assert.AreEqual(0, rng.NextInt(0));
                Assert.AreEqual(0, rng.NextInt(-5));
                Assert.AreEqual(4f, rng.NextFloat(4f, 4f));
                Assert.AreEqual(8f, rng.NextFloat(8f, 3f));
            });
            Assert.AreEqual(rollsBefore + 6, rng.RollCount);
        }

        [Test]
        public void BattleActionStateMachine_InOrderExecution_AndDuplicateStaleOutOfOrderRejection()
        {
            var sm = new BattleActionStateMachine<FakeBattleAction>();
            var executed = new List<string>();
            var rejections = new List<BattleActionRejectReason>();

            Assert.AreEqual(1, sm.NextOutboundSequenceId());
            Assert.AreEqual(2, sm.NextOutboundSequenceId());

            // In-order seq 1 executes immediately when idle
            var r1 = sm.ReceiveRemoteAction(
                1, 2, 1,
                new FakeBattleAction("Move_1", 2),
                _ => BattleActionRejectReason.None,
                a => executed.Add(a.Name),
                (_, _, reason) => rejections.Add(reason));
            Assert.IsFalse(r1.IsRejected);
            Assert.IsTrue(r1.WasExecuted);

            // Duplicate seq 1 rejected
            var rDup = sm.ReceiveRemoteAction(
                1, 2, 1,
                new FakeBattleAction("Move_1_Dup", 2),
                _ => BattleActionRejectReason.None,
                a => executed.Add(a.Name),
                (_, _, reason) => rejections.Add(reason));
            Assert.AreEqual(BattleActionRejectReason.DuplicateOrStaleSequence, rDup.RejectReason);

            // Invalid/non-positive seq 0 rejected
            var rZero = sm.ReceiveRemoteAction(
                0, 2, 1,
                new FakeBattleAction("Invalid_0", 2),
                _ => BattleActionRejectReason.None,
                a => executed.Add(a.Name),
                (_, _, reason) => rejections.Add(reason));
            Assert.AreEqual(BattleActionRejectReason.InvalidSequenceId, rZero.RejectReason);

            // Out-of-order gap seq 3 (before seq 2) rejected
            var rGap = sm.ReceiveRemoteAction(
                3, 2, 1,
                new FakeBattleAction("OutOfOrder_3", 2),
                _ => BattleActionRejectReason.None,
                a => executed.Add(a.Name),
                (_, _, reason) => rejections.Add(reason));
            Assert.AreEqual(BattleActionRejectReason.OutOfOrderSequence, rGap.RejectReason);

            // Expected seq 2 still succeeds cleanly
            var r2 = sm.ReceiveRemoteAction(
                2, 2, 1,
                new FakeBattleAction("Attack_2", 2),
                _ => BattleActionRejectReason.None,
                a => executed.Add(a.Name),
                (_, _, reason) => rejections.Add(reason));
            Assert.IsFalse(r2.IsRejected);
            Assert.IsTrue(r2.WasExecuted);

            // Stale seq 1 after seq 2 rejected
            var rStale = sm.ReceiveRemoteAction(
                1, 2, 1,
                new FakeBattleAction("Stale_1", 2),
                _ => BattleActionRejectReason.None,
                a => executed.Add(a.Name),
                (_, _, reason) => rejections.Add(reason));
            Assert.AreEqual(BattleActionRejectReason.DuplicateOrStaleSequence, rStale.RejectReason);

            CollectionAssert.AreEqual(new[] { "Move_1", "Attack_2" }, executed);
            CollectionAssert.AreEqual(
                new[]
                {
                    BattleActionRejectReason.DuplicateOrStaleSequence,
                    BattleActionRejectReason.InvalidSequenceId,
                    BattleActionRejectReason.OutOfOrderSequence,
                    BattleActionRejectReason.DuplicateOrStaleSequence
                },
                rejections);
        }

        [Test]
        public void BattleActionStateMachine_WrongTurnAndInvalidSender_AreRejectedWithoutBrickingNextTurn()
        {
            var sm = new BattleActionStateMachine<FakeBattleAction>();
            var executed = new List<string>();
            int activeTurnPlayer = 1; // Host P1's turn initially

            // Packet claiming to come from local player (P1) rejected as InvalidSender
            var selfSend = sm.ReceiveRemoteAction(
                1, 1, 1,
                new FakeBattleAction("SpoofSelf", 1),
                _ => BattleActionRejectReason.None,
                a => executed.Add(a.Name));
            Assert.AreEqual(BattleActionRejectReason.InvalidSender, selfSend.RejectReason);
            Assert.AreEqual(0, sm.LastAcceptedInboundSequenceId);

            // Remote P2 sends seq 1 during P1's turn -> rejected as WrongTurn without executing
            var wrongTurn = sm.ReceiveRemoteAction(
                1, 2, 1,
                new FakeBattleAction("PrematureP2Move", 2),
                a => a.SourcePlayerIndex == activeTurnPlayer ? BattleActionRejectReason.None : BattleActionRejectReason.WrongTurn,
                a => executed.Add(a.Name));
            Assert.AreEqual(BattleActionRejectReason.WrongTurn, wrongTurn.RejectReason);
            Assert.AreEqual(0, executed.Count);

            // Turn advances to P2; P2's next valid packet (seq 2) executes normally
            activeTurnPlayer = 2;
            var validTurn = sm.ReceiveRemoteAction(
                2, 2, 1,
                new FakeBattleAction("ValidP2Move", 2),
                a => a.SourcePlayerIndex == activeTurnPlayer ? BattleActionRejectReason.None : BattleActionRejectReason.WrongTurn,
                a => executed.Add(a.Name));
            Assert.IsFalse(validTurn.IsRejected);
            Assert.IsTrue(validTurn.WasExecuted);
            CollectionAssert.AreEqual(new[] { "ValidP2Move" }, executed);
        }

        [Test]
        public void BattleActionStateMachine_BusyLock_BuffersFifoAndDrainsSequentiallyWithoutConcurrency()
        {
            var sm = new BattleActionStateMachine<FakeBattleAction>();
            var executed = new List<string>();
            int activeTurnPlayer = 1; // Currently animating P1's turn (+0.8s local cinematic camera)
            sm.SetBusy(true);

            // Remote P2 finishes earlier and sends seq 1 (async attack), seq 2 (sync Wait), seq 3 (async move)
            var q1 = sm.ReceiveRemoteAction(
                1, 2, 1,
                new FakeBattleAction("P2_Attack_1", 2, startsAsyncAnimation: true),
                a => a.SourcePlayerIndex == activeTurnPlayer ? BattleActionRejectReason.None : BattleActionRejectReason.WrongTurn,
                a =>
                {
                    executed.Add(a.Name);
                    if (a.StartsAsyncAnimation) sm.SetBusy(true);
                });

            // Duplicate seq 1 arriving while still busy is rejected immediately and never double-queued
            var q1Dup = sm.ReceiveRemoteAction(
                1, 2, 1,
                new FakeBattleAction("P2_Attack_1_Dup", 2, startsAsyncAnimation: true),
                _ => BattleActionRejectReason.None,
                a => executed.Add(a.Name));

            var q2 = sm.ReceiveRemoteAction(
                2, 2, 1,
                new FakeBattleAction("P2_Wait_2", 2, startsAsyncAnimation: false),
                a => a.SourcePlayerIndex == activeTurnPlayer ? BattleActionRejectReason.None : BattleActionRejectReason.WrongTurn,
                a =>
                {
                    executed.Add(a.Name);
                    if (a.StartsAsyncAnimation) sm.SetBusy(true);
                });

            var q3 = sm.ReceiveRemoteAction(
                3, 2, 1,
                new FakeBattleAction("P2_Move_3", 2, startsAsyncAnimation: true),
                a => a.SourcePlayerIndex == activeTurnPlayer ? BattleActionRejectReason.None : BattleActionRejectReason.WrongTurn,
                a =>
                {
                    executed.Add(a.Name);
                    if (a.StartsAsyncAnimation) sm.SetBusy(true);
                });

            Assert.IsTrue(q1.WasQueued);
            Assert.AreEqual(BattleActionRejectReason.DuplicateOrStaleSequence, q1Dup.RejectReason);
            Assert.IsTrue(q2.WasQueued);
            Assert.IsTrue(q3.WasQueued);
            Assert.AreEqual(3, sm.PendingCount);
            Assert.AreEqual(0, executed.Count);

            // P1's animation finishes -> turn transitions to P2 -> busy clears -> drain executes ONLY seq 1 (which re-locks IsBusy)
            activeTurnPlayer = 2;
            sm.SetBusy(false);
            int drainedFirst = sm.DrainReadyActions(
                a => a.SourcePlayerIndex == activeTurnPlayer ? BattleActionRejectReason.None : BattleActionRejectReason.WrongTurn,
                a =>
                {
                    executed.Add(a.Name);
                    if (a.StartsAsyncAnimation) sm.SetBusy(true);
                });

            Assert.AreEqual(1, drainedFirst);
            Assert.IsTrue(sm.IsBusy);
            Assert.AreEqual(2, sm.PendingCount);
            CollectionAssert.AreEqual(new[] { "P2_Attack_1" }, executed);

            // seq 1's animation finishes -> drain executes sync seq 2 (IsBusy stays false) AND immediately starts async seq 3 in FIFO order
            sm.SetBusy(false);
            int drainedSecond = sm.DrainReadyActions(
                a => a.SourcePlayerIndex == activeTurnPlayer ? BattleActionRejectReason.None : BattleActionRejectReason.WrongTurn,
                a =>
                {
                    executed.Add(a.Name);
                    if (a.StartsAsyncAnimation) sm.SetBusy(true);
                });

            Assert.AreEqual(2, drainedSecond);
            Assert.IsTrue(sm.IsBusy);
            Assert.AreEqual(0, sm.PendingCount);
            CollectionAssert.AreEqual(new[] { "P2_Attack_1", "P2_Wait_2", "P2_Move_3" }, executed);
        }

        [Test]
        public void BattleActionStateMachine_ResetOnBattleEndOrDisconnect_ClearsQueueAndCounters()
        {
            var sm = new BattleActionStateMachine<FakeBattleAction>();
            var executed = new List<string>();

            Assert.AreEqual(1, sm.NextOutboundSequenceId());
            sm.SetBusy(true);

            sm.ReceiveRemoteAction(
                1, 2, 1,
                new FakeBattleAction("ReturnToWorld", 2, triggersBattleExit: true),
                _ => BattleActionRejectReason.None,
                a => executed.Add(a.Name));
            sm.ReceiveRemoteAction(
                2, 2, 1,
                new FakeBattleAction("TrailingStalePacket", 2),
                _ => BattleActionRejectReason.None,
                a => executed.Add(a.Name));

            Assert.AreEqual(2, sm.PendingCount);

            // If ReturnToWorld clears queue mid-drain, trailing packet does not execute
            sm.SetBusy(false);
            sm.DrainReadyActions(
                _ => BattleActionRejectReason.None,
                a =>
                {
                    executed.Add(a.Name);
                    if (a.TriggersBattleExit) sm.ClearPendingQueue();
                });

            CollectionAssert.AreEqual(new[] { "ReturnToWorld" }, executed);
            Assert.AreEqual(0, sm.PendingCount);

            // Full reset on new battle / disconnect resets sequence IDs back to 0 -> next battle starts cleanly at seq 1
            sm.SetBusy(true);
            sm.Reset();
            Assert.IsFalse(sm.IsBusy);
            Assert.AreEqual(0, sm.PendingCount);
            Assert.AreEqual(0, sm.LastOutboundSequenceId);
            Assert.AreEqual(0, sm.LastAcceptedInboundSequenceId);
            Assert.AreEqual(1, sm.NextOutboundSequenceId());

            var freshBattleFirst = sm.ReceiveRemoteAction(
                1, 2, 1,
                new FakeBattleAction("NewBattle_FirstMove", 2),
                _ => BattleActionRejectReason.None,
                a => executed.Add(a.Name));
            Assert.IsFalse(freshBattleFirst.IsRejected);
            Assert.IsTrue(freshBattleFirst.WasExecuted);
        }
    }
}
