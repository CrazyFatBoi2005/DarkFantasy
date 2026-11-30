using System;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    internal enum StationCommand : byte { Bell, Rest, Dock, Species, Pen, Submit, Release, Inspect, Catalogue, Repeat, Signal, Stamp, Handoff }

    public sealed partial class FarmSheepRound
    {
        private struct ShiftState : INetworkSerializable, IEquatable<ShiftState>
        {
            public bool Ready, Preview;
            public CargoSnapshot Cargo;
            public LowerShiftStory Story;
            public ConveyorPhase Phase;
            public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
            {
                s.SerializeValue(ref Ready);
                s.SerializeValue(ref Preview);
                s.SerializeValue(ref Cargo);
                s.SerializeValue(ref Story);
                s.SerializeValue(ref Phase);
            }
            public bool Equals(ShiftState o) => Ready == o.Ready && Preview == o.Preview && Phase == o.Phase && Cargo.Equals(o.Cargo) && Story.Equals(o.Story);
        }

        private readonly NetworkVariable<ShiftState> shift = new();
        private ShiftState appliedShift;
        internal void SyncShift(ConveyorLevel level, bool force = false)
        {
            if (!IsSpawned || !level) return;
            if (IsServer)
            {
                var next = new ShiftState { Ready = true, Preview = level.LowerPreviewActive,
                    Cargo = level.CargoState, Phase = level.Phase, Story = level.ShiftEvents ? level.ShiftEvents.State : default };
                if (!next.Equals(shift.Value)) shift.Value = next;
                return;
            }
            var current = shift.Value;
            if (current.Ready && (force || !current.Equals(appliedShift)))
            {
                level.ApplyShift(current.Cargo, current.Phase, current.Preview);
                if (level.ShiftEvents) level.ShiftEvents.Receive(current.Story);
                appliedShift = current;
            }
        }

        internal void RequestStation(StationCommand command, int direction, CargoSnapshot seen)
        {
            if (IsSpawned) StationRpc(command, direction, seen.Generation, seen.Species, seen.Pen, seen.Dock, seen.ManifestFields);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void StationRpc(StationCommand command, int direction, int generation, int species, int pen, int observedDock,
            PaperManifestFields observedFields, RpcParams rpc = default)
        {
            var sender = rpc.Receive.SenderClientId;
            var member = Player(sender);
            if (!CheckpointLevel || !member || !member.TryGetComponent<ConveyorPlayerInteraction>(out var actor)) return;
            var result = CheckpointLevel.ExecuteStation(command, direction, generation, species, pen, observedDock, observedFields, actor, sender);
            if (result == ManifestResult.Accepted) CheckpointLevel.ConfirmShiftAction(command, direction, sender, actor);
            SyncShift(CheckpointLevel);
            int feedbackGeneration = result == ManifestResult.Accepted ? CheckpointLevel.CargoState.Generation : generation;
            StationFeedbackRpc(command, result, direction, feedbackGeneration, RpcTarget.Single(sender, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void StationFeedbackRpc(StationCommand command, ManifestResult result, int delta, int generation, RpcParams rpc = default)
        {
            if (CheckpointLevel && CheckpointLevel.CargoState.Generation <= generation) CheckpointLevel.StationFeedback(command, result, delta);
        }

        internal void SendStationAccepted(StationCommand command, int delta)
        {
            if (IsServer && IsSpawned) AcceptedStationRpc(command, delta, CheckpointLevel.CargoState.Generation);
        }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void AcceptedStationRpc(StationCommand command, int delta, int generation)
        {
            if (CheckpointLevel && CheckpointLevel.CargoState.Generation <= generation) CheckpointLevel.ShowAcceptedStation(command, delta);
        }

        internal void BeginShiftIncident(LowerShiftStory state)
        {
            if (IsServer && IsSpawned) ShiftIncidentRpc(state);
        }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void ShiftIncidentRpc(LowerShiftStory state)
        {
            if (CheckpointLevel && CheckpointLevel.ShiftEvents) CheckpointLevel.ShiftEvents.ObserveStart(state);
        }

        internal void SkipShiftIncident(int generation) => SkipShiftIncidentRpc(generation);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SkipShiftIncidentRpc(int generation, RpcParams rpc = default)
        {
            if (!CheckpointLevel || !CheckpointLevel.ShiftEvents) return;
            CheckpointLevel.ShiftEvents.CancelBy(rpc.Receive.SenderClientId, generation);
            SyncShift(CheckpointLevel);
        }

        internal void SpeakToShift(LowerShiftCue cue, int generation)
        {
            if (IsServer && IsSpawned) WorkerLineRpc(cue, generation);
        }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void WorkerLineRpc(LowerShiftCue cue, int generation)
        {
            if (CheckpointLevel && CheckpointLevel.ShiftEvents && CheckpointLevel.CargoState.Generation <= generation)
                CheckpointLevel.ShiftEvents.HearWorker(cue);
        }

        internal bool ConnectedInspector(ulong id) => Player(id);

        internal void RingShiftBell()
        {
            if (IsServer && IsSpawned) ShiftBellRpc();
        }

        [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server)]
        private void ShiftBellRpc()
        {
            if (CheckpointLevel) CheckpointLevel.PlayShiftBell();
        }
    }
}
