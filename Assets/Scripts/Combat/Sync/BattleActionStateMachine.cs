using System;
using System.Collections.Generic;

namespace HommClone.Combat.Sync
{
    public enum BattleActionRejectReason
    {
        None = 0,
        NullPayload = 1,
        InvalidSender = 2,
        InvalidSequenceId = 3,
        DuplicateOrStaleSequence = 4,
        OutOfOrderSequence = 5,
        NotInCombatPhase = 6,
        WrongTurn = 7,
        InvalidActor = 8,
        InvalidTarget = 9,
        InvalidActionState = 10,
        QueueOverflow = 11
    }

    public readonly struct BattleActionAcceptOutcome
    {
        public readonly BattleActionRejectReason RejectReason;
        public readonly bool WasQueued;
        public readonly bool WasExecuted;

        public bool IsRejected => RejectReason != BattleActionRejectReason.None;

        public BattleActionAcceptOutcome(BattleActionRejectReason rejectReason, bool wasQueued, bool wasExecuted)
        {
            RejectReason = rejectReason;
            WasQueued = wasQueued;
            WasExecuted = wasExecuted;
        }
    }

    public sealed class BattleActionStateMachine<TPayload> where TPayload : class
    {
        public const int DefaultMaxPendingActions = 128;

        private readonly struct QueuedRemoteAction
        {
            public readonly int SequenceId;
            public readonly int SourcePlayerIndex;
            public readonly TPayload Payload;

            public QueuedRemoteAction(int sequenceId, int sourcePlayerIndex, TPayload payload)
            {
                SequenceId = sequenceId;
                SourcePlayerIndex = sourcePlayerIndex;
                Payload = payload;
            }
        }

        private readonly int _maxPendingActions;
        private readonly Queue<QueuedRemoteAction> _pendingQueue;
        private bool _isDraining;
        private int _resetVersion;

        public int LastOutboundSequenceId { get; private set; }
        public int LastAcceptedInboundSequenceId { get; private set; }
        public bool IsBusy { get; private set; }
        public int PendingCount => _pendingQueue.Count;

        public BattleActionStateMachine(int maxPendingActions = DefaultMaxPendingActions)
        {
            _maxPendingActions = maxPendingActions > 0 ? maxPendingActions : DefaultMaxPendingActions;
            _pendingQueue = new Queue<QueuedRemoteAction>();
        }

        public int NextOutboundSequenceId()
        {
            LastOutboundSequenceId++;
            return LastOutboundSequenceId;
        }

        public void ResetOutboundSequence()
        {
            LastOutboundSequenceId = 0;
        }

        public void SetBusy(bool isBusy)
        {
            IsBusy = isBusy;
        }

        public void Reset()
        {
            _resetVersion++;
            _pendingQueue.Clear();
            LastOutboundSequenceId = 0;
            LastAcceptedInboundSequenceId = 0;
            IsBusy = false;
        }

        public void ClearPendingQueue()
        {
            _resetVersion++;
            _pendingQueue.Clear();
        }

        public BattleActionAcceptOutcome ReceiveRemoteAction(
            int sequenceId,
            int sourcePlayerIndex,
            int localPlayerIndex,
            TPayload payload,
            Func<TPayload, BattleActionRejectReason> stateValidator,
            Action<TPayload> executor,
            Action<int, TPayload, BattleActionRejectReason> onRejected = null)
        {
            if (payload == null)
            {
                onRejected?.Invoke(sequenceId, null, BattleActionRejectReason.NullPayload);
                return new BattleActionAcceptOutcome(BattleActionRejectReason.NullPayload, wasQueued: false, wasExecuted: false);
            }

            if ((sourcePlayerIndex != 1 && sourcePlayerIndex != 2) || sourcePlayerIndex == localPlayerIndex)
            {
                onRejected?.Invoke(sequenceId, payload, BattleActionRejectReason.InvalidSender);
                return new BattleActionAcceptOutcome(BattleActionRejectReason.InvalidSender, wasQueued: false, wasExecuted: false);
            }

            if (sequenceId <= 0)
            {
                onRejected?.Invoke(sequenceId, payload, BattleActionRejectReason.InvalidSequenceId);
                return new BattleActionAcceptOutcome(BattleActionRejectReason.InvalidSequenceId, wasQueued: false, wasExecuted: false);
            }

            if (sequenceId <= LastAcceptedInboundSequenceId)
            {
                onRejected?.Invoke(sequenceId, payload, BattleActionRejectReason.DuplicateOrStaleSequence);
                return new BattleActionAcceptOutcome(BattleActionRejectReason.DuplicateOrStaleSequence, wasQueued: false, wasExecuted: false);
            }

            if (sequenceId != LastAcceptedInboundSequenceId + 1)
            {
                onRejected?.Invoke(sequenceId, payload, BattleActionRejectReason.OutOfOrderSequence);
                return new BattleActionAcceptOutcome(BattleActionRejectReason.OutOfOrderSequence, wasQueued: false, wasExecuted: false);
            }

            if (IsBusy || _isDraining || _pendingQueue.Count > 0)
            {
                if (_pendingQueue.Count >= _maxPendingActions)
                {
                    onRejected?.Invoke(sequenceId, payload, BattleActionRejectReason.QueueOverflow);
                    return new BattleActionAcceptOutcome(BattleActionRejectReason.QueueOverflow, wasQueued: false, wasExecuted: false);
                }

                LastAcceptedInboundSequenceId = sequenceId;
                _pendingQueue.Enqueue(new QueuedRemoteAction(sequenceId, sourcePlayerIndex, payload));
                return new BattleActionAcceptOutcome(BattleActionRejectReason.None, wasQueued: true, wasExecuted: false);
            }

            LastAcceptedInboundSequenceId = sequenceId;

            BattleActionRejectReason validation = stateValidator != null
                ? stateValidator(payload)
                : BattleActionRejectReason.None;

            if (validation != BattleActionRejectReason.None)
            {
                onRejected?.Invoke(sequenceId, payload, validation);
                return new BattleActionAcceptOutcome(validation, wasQueued: false, wasExecuted: false);
            }

            executor?.Invoke(payload);
            return new BattleActionAcceptOutcome(BattleActionRejectReason.None, wasQueued: false, wasExecuted: true);
        }

        public int DrainReadyActions(
            Func<TPayload, BattleActionRejectReason> stateValidator,
            Action<TPayload> executor,
            Action<int, TPayload, BattleActionRejectReason> onRejected = null)
        {
            if (_isDraining || IsBusy || _pendingQueue.Count == 0)
            {
                return 0;
            }

            int executedCount = 0;
            int activeVersion = _resetVersion;
            _isDraining = true;

            try
            {
                while (!IsBusy && _pendingQueue.Count > 0 && _resetVersion == activeVersion)
                {
                    QueuedRemoteAction next = _pendingQueue.Dequeue();

                    BattleActionRejectReason validation = stateValidator != null
                        ? stateValidator(next.Payload)
                        : BattleActionRejectReason.None;

                    if (validation != BattleActionRejectReason.None)
                    {
                        onRejected?.Invoke(next.SequenceId, next.Payload, validation);
                        continue;
                    }

                    executor?.Invoke(next.Payload);
                    executedCount++;
                }
            }
            finally
            {
                _isDraining = false;
            }

            return executedCount;
        }
    }
}
