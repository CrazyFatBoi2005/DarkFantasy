using System;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    internal enum NightCaptureStage : byte { Ready, Grabbed, Escorting, Confined, Resolved }
    internal enum NightCaptureCommand : byte { Climb, RaiseLadder, TakeKey, OpenCell }

    public sealed partial class FarmSheepRound
    {
        private readonly NetworkVariable<NightCaptureState> nightCapture = new();
        internal NightCaptureState NightCapture => nightCapture.Value;
        private readonly NetworkVariable<NightLadderPose> nightLadderPose = new();
        internal NightLadderPose LadderPose => nightLadderPose.Value;

        internal struct NightLadderPose : INetworkSerializable, IEquatable<NightLadderPose>
        {
            public double Started;
            public Vector3 Position;
            public Quaternion Rotation;
            public bool Landed;

            public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
            {
                serializer.SerializeValue(ref Started);
                serializer.SerializeValue(ref Position);
                serializer.SerializeValue(ref Rotation);
                serializer.SerializeValue(ref Landed);
            }

            public bool Equals(NightLadderPose other) => Started.Equals(other.Started) && Position.Equals(other.Position)
                && Rotation.Equals(other.Rotation) && Landed == other.Landed;
        }

        internal void PublishNightLadder(NightLadderPose pose)
        {
            if (IsSpawned && IsServer) nightLadderPose.Value = pose;
        }

        internal struct NightCaptureState : INetworkSerializable, IEquatable<NightCaptureState>
        {
            public NightCaptureStage Stage;
            public ulong Captive;
            public double Started, KnockoutStarted, LadderDropStarted;
            public Vector3 GrabbedPosition;
            public bool LadderFallen;
            public bool CellKeyTaken;

            public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
            {
                serializer.SerializeValue(ref Stage);
                serializer.SerializeValue(ref Captive);
                serializer.SerializeValue(ref Started);
                serializer.SerializeValue(ref KnockoutStarted);
                serializer.SerializeValue(ref LadderDropStarted);
                serializer.SerializeValue(ref GrabbedPosition);
                serializer.SerializeValue(ref LadderFallen);
                serializer.SerializeValue(ref CellKeyTaken);
            }

            public bool Equals(NightCaptureState other) =>
                Stage == other.Stage && Captive == other.Captive && Started.Equals(other.Started)
                && KnockoutStarted.Equals(other.KnockoutStarted) && LadderDropStarted.Equals(other.LadderDropStarted)
                && GrabbedPosition.Equals(other.GrabbedPosition)
                && LadderFallen == other.LadderFallen && CellKeyTaken == other.CellKeyTaken;
        }

        internal void PublishNightCapture(NightCaptureState state)
        {
            if (IsSpawned && IsServer) nightCapture.Value = state;
        }

        internal Transform NightCapturePlayer(ulong id) => Player(id);

        internal void RequestNightCapture(NightCaptureCommand command)
        {
            if (IsSpawned && !IsServer) NightCaptureRpc(command);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void NightCaptureRpc(NightCaptureCommand command, RpcParams rpc = default)
        {
            if (!CheckpointLevel) return;
            Transform player = Player(rpc.Receive.SenderClientId);
            if (player && player.TryGetComponent<ConveyorPlayerInteraction>(out var actor))
                CheckpointLevel.UseNightCapture(command, actor);
        }
    }
}
