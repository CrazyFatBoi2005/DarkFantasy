using System;
using System.Collections.Generic;

namespace DarkFantasy
{
    public interface IArtifactExecution
    {
        bool Validate(out string reason);
        void Commit(ulong activationId);
    }
    public readonly struct ArtifactUseRequest
    {
        public readonly ulong ActorId, Sequence;
        public readonly ArtifactUseMode Mode;
        public ArtifactUseRequest(ulong actorId, ulong sequence, ArtifactUseMode mode) { ActorId = actorId; Sequence = sequence; Mode = mode; }
    }
    public enum ArtifactUseStatus { Applied, Rejected, Replay, EffectFailed }
    public readonly struct ArtifactUseResult
    {
        public readonly ArtifactUseStatus Status;
        public readonly ulong ActivationId;
        public readonly string Reason;
        public bool Committed => Status == ArtifactUseStatus.Applied || Status == ArtifactUseStatus.EffectFailed;
        public ArtifactUseResult(ArtifactUseStatus status, ulong activationId = 0, string reason = null) { Status = status; ActivationId = activationId; Reason = reason; }
    }
    public sealed class ArtifactInstanceState
    {
        internal readonly int[] charges = new int[2];
        internal readonly double[] readyAt = new double[2];
        internal readonly double[] rechargeAt = new double[2];
        internal readonly Dictionary<ulong, Receipt> receipts = new Dictionary<ulong, Receipt>();
        internal bool busy;
        internal bool activationReserved;
        internal ulong nextActivation = 1;
        public ulong InstanceId { get; }
        public ArtifactDefinition Definition { get; }
        public uint Revision { get; internal set; }
        public int Charges(ArtifactUseMode mode) => charges[Definition.ChargePool(mode)];
        public double ReadyAt(ArtifactUseMode mode) => readyAt[Definition.CooldownPool(mode)];
        public ArtifactInstanceState(ulong instanceId, ArtifactDefinition definition)
        {
            if (definition == null || !definition.Validate(out _)) throw new ArgumentException("Invalid artifact definition");
            InstanceId = instanceId; Definition = definition;
            charges[0] = definition.ChargeSettings(0).Capacity;
            charges[1] = definition.ChargeSettings(1).Capacity;
        }
        public bool Exhausted
        {
            get
            {
                foreach (ArtifactUseMode mode in new[] { ArtifactUseMode.Primary, ArtifactUseMode.Self })
                    if (Definition.ModeEnabled(mode))
                    {
                        var pool = Definition.ChargeSettings(Definition.ChargePool(mode));
                        if (pool.Unlimited || pool.Rechargeable || Charges(mode) >= Definition.Cost(mode)) return false;
                    }
                return true;
            }
        }
        internal readonly struct Receipt
        {
            public readonly ulong Sequence; public readonly ArtifactUseResult Result;
            public Receipt(ulong sequence, ArtifactUseResult result) { Sequence = sequence; Result = result; }
        }
    }
    public sealed class ArtifactUseService
    {
        public const int MaximumRememberedActors = 1024;
        private readonly ArtifactCooldownGroups groups;
        public ArtifactCooldownGroups CooldownGroups => groups;
        public ArtifactUseService(ArtifactCooldownGroups groups = null) { this.groups = groups ?? new ArtifactCooldownGroups(); }
        public bool CanUse(ArtifactInstanceState state, ArtifactUseMode mode, ulong actorId, double now, out string reason)
        {
            if (!CanUse(state, mode, now, out reason)) return false;
            if (now < groups.ReadyAt(actorId, state.Definition.CooldownGroup)) { reason = "Shared cooldown"; return false; }
            return true;
        }
        public void StartCooldown(ArtifactInstanceState state, ArtifactUseMode mode, ulong actorId, double now)
        {
            double until = now + state.Definition.Resolve(mode).CooldownSeconds;
            state.readyAt[state.Definition.CooldownPool(mode)] = until;
            groups.Expire(now);
            groups.Set(actorId, state.Definition.CooldownGroup, until);
            state.Revision++;
        }
        public bool CanUse(ArtifactInstanceState state, ArtifactUseMode mode, double now, out string reason)
        {
            reason = null;
            if (!ArtifactUseProfile.FiniteNonnegative(now)) reason = "Invalid time";
            else if (mode != ArtifactUseMode.Primary && mode != ArtifactUseMode.Self) reason = "Invalid mode";
            else if (!state.Definition.ModeEnabled(mode)) reason = "Mode disabled";
            else if (state.busy || state.activationReserved) reason = "Activation in progress";
            else if (now < state.ReadyAt(mode)) reason = "Cooldown";
            else if (!state.Definition.ChargeSettings(state.Definition.ChargePool(mode)).Unlimited && state.Charges(mode) < state.Definition.Cost(mode)) reason = "Insufficient charges";
            return reason == null;
        }
        public ArtifactUseResult TryUse(ArtifactInstanceState state, ArtifactUseRequest request, double now, IArtifactExecution execution)
        {
            if (state.receipts.TryGetValue(request.ActorId, out var receipt) && request.Sequence <= receipt.Sequence)
                return request.Sequence == receipt.Sequence ? receipt.Result : new ArtifactUseResult(ArtifactUseStatus.Replay, reason: "Stale sequence");
            if (!state.receipts.ContainsKey(request.ActorId) && state.receipts.Count >= MaximumRememberedActors)
                return new ArtifactUseResult(ArtifactUseStatus.Rejected, reason: "Session actor limit reached");
            ArtifactUseResult result;
            string reason = null;
            if (request.Sequence == 0 || execution == null || !CanUse(state, request.Mode, request.ActorId, now, out reason))
                result = new ArtifactUseResult(ArtifactUseStatus.Rejected, reason: request.Sequence == 0 ? "Invalid sequence" : execution == null ? "Missing execution" : reason);
            else
            {
                state.busy = true;
                try
                {
                    if (!execution.Validate(out reason)) result = new ArtifactUseResult(ArtifactUseStatus.Rejected, reason: reason);
                    else
                    {
                        var id = state.nextActivation++;
                        var profile = state.Definition.Resolve(request.Mode);
                        Spend(state, request.Mode, state.Definition.Cost(request.Mode), now, false);
                        if (profile.Activation != ArtifactActivationKind.Channel || profile.CooldownStart != ArtifactCooldownStart.ChannelEnd)
                            StartCooldown(state, request.Mode, request.ActorId, now);
                        try { execution.Commit(id); result = new ArtifactUseResult(ArtifactUseStatus.Applied, id); }
                        catch (Exception error) { result = new ArtifactUseResult(ArtifactUseStatus.EffectFailed, id, error.Message); }
                    }
                }
                catch (Exception error) { result = new ArtifactUseResult(ArtifactUseStatus.Rejected, reason: error.Message); }
                finally { state.busy = false; }
            }
            state.receipts[request.ActorId] = new ArtifactInstanceState.Receipt(request.Sequence, result);
            return result;
        }
        internal static void Spend(ArtifactInstanceState state, ArtifactUseMode mode, int cost, double now, bool cooldown)
        {
            var pool = state.Definition.ChargePool(mode); var settings = state.Definition.ChargeSettings(pool);
            if (!settings.Unlimited) state.charges[pool] -= cost;
            if (cooldown) state.readyAt[state.Definition.CooldownPool(mode)] = now + state.Definition.Resolve(mode).CooldownSeconds;
            if (settings.Rechargeable && settings.RechargeSeconds > 0 && state.rechargeAt[pool] == 0) state.rechargeAt[pool] = now + settings.RechargeSeconds;
            state.Revision++;
        }
        public int Recharge(ArtifactInstanceState state, ArtifactUseMode mode, int amount)
        {
            var pool = state.Definition.ChargePool(mode); var settings = state.Definition.ChargeSettings(pool);
            if (amount <= 0 || settings.Unlimited || !settings.Rechargeable) return 0;
            var accepted = Math.Min(amount, settings.Capacity - state.charges[pool]);
            state.charges[pool] += accepted; if (accepted > 0) state.Revision++;
            if (state.charges[pool] == settings.Capacity) state.rechargeAt[pool] = 0;
            return accepted;
        }
        public void UpdateRecharge(ArtifactInstanceState state, double now)
        {
            if (!ArtifactUseProfile.FiniteNonnegative(now)) return;
            for (int pool = 0; pool < (state.Definition.SeparateCharges ? 2 : 1); pool++)
            {
                var settings = state.Definition.ChargeSettings(pool);
                if (state.rechargeAt[pool] <= 0 || now < state.rechargeAt[pool] || settings.RechargeSeconds <= 0) continue;
                var count = (int)Math.Min(settings.Capacity, 1 + Math.Floor((now - state.rechargeAt[pool]) / settings.RechargeSeconds));
                state.rechargeAt[pool] += count * settings.RechargeSeconds;
                Recharge(state, pool == 0 ? ArtifactUseMode.Primary : ArtifactUseMode.Self, count);
            }
        }
    }
}
