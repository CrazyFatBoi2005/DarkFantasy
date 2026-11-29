using System;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    internal enum StationCommand : byte { Bell, Rest, Dock, Species, Pen, Submit, Release }

    public sealed partial class FarmSheepRound
    {
        private struct ShiftState : INetworkSerializable, IEquatable<ShiftState>
        {
            public bool Ready, Preview;
            public CargoSnapshot Cargo;
            public ConveyorPhase Phase;
            public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
            {
                s.SerializeValue(ref Ready);
                s.SerializeValue(ref Preview);
                s.SerializeValue(ref Cargo);
                s.SerializeValue(ref Phase);
            }
            public bool Equals(ShiftState o) => Ready == o.Ready && Preview == o.Preview && Phase == o.Phase && Cargo.Equals(o.Cargo);
        }

        private readonly NetworkVariable<ShiftState> shift = new();
        private ShiftState appliedShift;
        internal void SyncShift(ConveyorLevel level, bool force = false)
        {
            if (!IsSpawned || !level) return;
            if (IsServer)
            {
                var next = new ShiftState { Ready = true, Preview = level.LowerPreviewActive,
                    Cargo = level.CargoState, Phase = level.Phase };
                if (!next.Equals(shift.Value)) shift.Value = next;
                return;
            }
            var current = shift.Value;
            if (current.Ready && (force || !current.Equals(appliedShift)))
            {
                level.ApplyShift(current.Cargo, current.Phase, current.Preview);
                appliedShift = current;
            }
        }

        internal void RequestStation(StationCommand command, int direction, CargoSnapshot seen)
        {
            if (IsSpawned) StationRpc(command, direction, seen.Generation, seen.Species, seen.Pen);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void StationRpc(StationCommand command, int direction, int generation, int species, int pen, RpcParams rpc = default)
        {
            var sender = rpc.Receive.SenderClientId;
            var member = Player(sender);
            if (!CheckpointLevel || !member || !member.TryGetComponent<ConveyorPlayerInteraction>(out var actor)) return;
            var result = CheckpointLevel.ExecuteStation(command, direction, generation, species, pen, actor);
            SyncShift(CheckpointLevel);
            StationFeedbackRpc(command, result, RpcTarget.Single(sender, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void StationFeedbackRpc(StationCommand command, ManifestResult result, RpcParams rpc = default)
        {
            if (CheckpointLevel) CheckpointLevel.StationFeedback(command, result);
        }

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
