using System;
using System.Collections.Generic;
using UHPA.Body;
using UHPA.Capabilities;
namespace UHPA.Transitions
{
    public sealed class DamageTransitionController
    {
        private readonly TransitionPolicy policy; private readonly HashSet<ulong> events = new HashSet<ulong>();
        private ulong sequence, recoveryAction; private float fallSeconds; private HandReleaseRequest? pendingHands;
        public BodyState State
        {
            get; private set;
        }
        public TransitionMode Mode { get; private set; } = TransitionMode.Normal;
        public DamageTransitionController(BodyState initial, TransitionPolicy transitionPolicy)
        {
            State = initial;
            policy = transitionPolicy ?? throw new ArgumentNullException(nameof(transitionPolicy));
        }
        public TransitionEffects ApplyDamage(in DamageEvent damage)
        {
            if (events.Contains(damage.EventId) || damage.Revision <= State.Revision)
                return Effects("Duplicate or stale damage ignored.");
            events.Add(damage.EventId);
            var available = State.Available & ~damage.LostLimbs;
            State = new BodyState(available, State.OccupiedHands, damage.Revision);
            var capabilities = CapabilityResolver.Evaluate(State);
            bool alreadyFalling = Mode == TransitionMode.Falling || Mode == TransitionMode.WaitingRecovery;
            recoveryAction = 0;
            pendingHands = null;
            if (capabilities.Motion == BodyMotion.Unsupported)
            {
                Mode = TransitionMode.Unsupported;
                return new TransitionEffects(State, Mode, ++sequence, cancel: true, reason: capabilities.Reason);
            }
            HandMask unavailableHands = HandMask.None;
            if ((available & LimbAvailability.LeftArm) == 0)
                unavailableHands |= HandMask.Left;
            if ((available & LimbAvailability.RightArm) == 0)
                unavailableHands |= HandMask.Right;
            var release = (capabilities.RequiredHands | unavailableHands) & State.OccupiedHands;
            if (release != HandMask.None)
                pendingHands = new HandReleaseRequest(++sequence, State.Revision, release);
            if (!alreadyFalling)
                fallSeconds = 0;
            Mode = TransitionMode.Falling;
            return new TransitionEffects(State, Mode, ++sequence, cancel: true, release: pendingHands, physics: !alreadyFalling, reason: capabilities.Reason);
        }
        public TransitionEffects Tick(float dt, in BodyFeedback feedback)
        {
            if (dt < 0 || float.IsNaN(dt) || float.IsInfinity(dt))
                throw new ArgumentOutOfRangeException(nameof(dt));
            if (feedback.HandAck.HasValue && pendingHands.HasValue)
            {
                var ack = feedback.HandAck.Value;
                var request = pendingHands.Value;
                if (ack.ActionId == request.ActionId && ack.BodyRevision == State.Revision)
                {
                    State = new BodyState(State.Available, State.OccupiedHands & ~ack.ReleasedHands, State.Revision);
                    if ((State.OccupiedHands & request.Hands) == 0)
                        pendingHands = null;
                }
            }
            if (Mode == TransitionMode.Falling || Mode == TransitionMode.WaitingRecovery)
            {
                fallSeconds += dt;
                if (fallSeconds < policy.MinimumFallSeconds || !feedback.PhysicsSettled)
                    return Effects();
                Mode = TransitionMode.WaitingRecovery;
                var capabilities = CapabilityResolver.Evaluate(State);
                if (capabilities.Motion == BodyMotion.SafePose)
                {
                    Mode = TransitionMode.SafePose;
                    return Effects(capabilities.Reason);
                }
                if (capabilities.SupportBlocked || !feedback.SupportValid || !feedback.RecoveryAllowed)
                    return Effects("Recovery waits for valid free supports and game permission.");
                Mode = TransitionMode.Recovering;
                recoveryAction = ++sequence;
                return new TransitionEffects(State, Mode, recoveryAction, recovery: true);
            }
            if (Mode == TransitionMode.Recovering)
            {
                if (!feedback.SupportValid)
                {
                    Mode = TransitionMode.SafePose;
                    return Effects("Support lost during recovery.");
                }
                if (feedback.BodyRevision == State.Revision && feedback.RecoveryActionId == recoveryAction)
                {
                    if (feedback.RecoveryFailed)
                    {
                        Mode = TransitionMode.SafePose;
                        return Effects("Recovery planner rejected the pose.");
                    }
                    if (feedback.RecoveryCompleted)
                        Mode = CapabilityResolver.Evaluate(State).Motion == BodyMotion.Walk ? TransitionMode.Normal : TransitionMode.Crawling;
                }
            }
            return Effects();
        }
        private TransitionEffects Effects(string reason = null) => new TransitionEffects(State, Mode, reason: reason);
    }
}
