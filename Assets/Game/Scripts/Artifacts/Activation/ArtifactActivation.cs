using System;

namespace DarkFantasy
{
    public sealed class ArtifactActivation
    {
        private readonly ArtifactUseService service;
        private ArtifactInstanceState state;
        private ArtifactUseRequest request;
        private IArtifactExecution execution;
        private double started, nextTick;
        private ulong activationId;
        public bool Active { get; private set; }
        public bool Committed { get; private set; }
        public ArtifactUseResult LastResult { get; private set; }
        public ArtifactActivation(ArtifactUseService service) { this.service = service; }
        public bool Begin(ArtifactInstanceState instance, ArtifactUseRequest use, double now, IArtifactExecution plan)
        {
            if (use.Sequence == 0 || (instance.receipts.TryGetValue(use.ActorId, out var previous) && use.Sequence <= previous.Sequence)) return false;
            if (Active || plan == null || !service.CanUse(instance, use.Mode, use.ActorId, now, out _)) return false;
            state = instance; request = use; execution = plan; started = now; state.activationReserved = true; Active = true; Committed = false;
            LastResult = default;
            if (instance.Definition.Resolve(use.Mode).Activation != ArtifactActivationKind.Preparation) Update(now, true, true);
            return true;
        }
        public void Update(double now, bool held, bool permitted)
        {
            if (!Active) return;
            if (!ArtifactUseProfile.FiniteNonnegative(now) || now < started || !permitted || !held) { Cancel(now); return; }
            var profile = state.Definition.Resolve(request.Mode);
            if (!Committed)
            {
                if (profile.Activation == ArtifactActivationKind.Preparation && now < started + profile.PreparationSeconds) return;
                state.activationReserved = false;
                LastResult = service.TryUse(state, request, now, execution);
                if (!LastResult.Committed) { Active = false; return; }
                Committed = true; activationId = LastResult.ActivationId;
                if (LastResult.Status == ArtifactUseStatus.EffectFailed) { if (profile.Activation == ArtifactActivationKind.Channel && profile.CooldownStart == ArtifactCooldownStart.ChannelEnd) service.StartCooldown(state, request.Mode, request.ActorId, now); Active = false; return; }
                if (profile.Activation != ArtifactActivationKind.Channel) { Active = false; return; }
                state.activationReserved = true;
                nextTick = now + profile.ChannelInterval;
            }
            if (now - started >= profile.ChannelMaximumSeconds) { Cancel(now); return; }
            // Bound catch-up so a stalled frame cannot execute unlimited work.
            for (int count = 0; Active && now >= nextTick && count < 8; count++)
            {
                var charge = state.Definition.ChargeSettings(state.Definition.ChargePool(request.Mode));
                bool valid;
                try { valid = execution.Validate(out _); }
                catch (Exception error) { LastResult = new ArtifactUseResult(ArtifactUseStatus.Rejected, reason: error.Message); Cancel(now); break; }
                if ((!charge.Unlimited && state.Charges(request.Mode) < profile.ChannelTickCost) || !valid) { Cancel(now); break; }
                ArtifactUseService.Spend(state, request.Mode, profile.ChannelTickCost, nextTick, false);
                try { activationId = state.nextActivation++; execution.Commit(activationId); LastResult = new ArtifactUseResult(ArtifactUseStatus.Applied, activationId); }
                catch (Exception error) { LastResult = new ArtifactUseResult(ArtifactUseStatus.EffectFailed, activationId, error.Message); Cancel(now); break; }
                nextTick += profile.ChannelInterval;
            }
        }
        public void Cancel(double now)
        {
            if (!Active) return;
            var profile = state.Definition.Resolve(request.Mode);
            if (Committed && profile.CooldownStart == ArtifactCooldownStart.ChannelEnd && ArtifactUseProfile.FiniteNonnegative(now))
            { service.StartCooldown(state, request.Mode, request.ActorId, now); }
            if (!Committed) LastResult = new ArtifactUseResult(ArtifactUseStatus.Rejected, reason: "Preparation cancelled");
            state.activationReserved = false;
            Active = false;
        }
    }
}
