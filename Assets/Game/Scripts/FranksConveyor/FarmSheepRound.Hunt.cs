using System;
using DarkFantasy.Frank;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    public sealed partial class FarmSheepRound
    {
        private readonly NetworkVariable<HuntState> huntState = new();
        private float nextHuntSnapshot;

        internal struct HuntState : INetworkSerializable, IEquatable<HuntState>
        {
            public ConveyorPhase Phase;
            public int CargoGeneration;
            public FrankHuntStage Stage;
            public FrankAttack Attack;
            public double AttackStarted;
            public bool HasKey, DoorOpen, HasSheep, FrankActive, MissedGrab, SheepDelivered, LeftCaptive;
            public ulong Carrier, Victim;
            public Vector3 FrankPosition, SheepPosition;
            public Quaternion FrankRotation;

            public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
            {
                serializer.SerializeValue(ref Phase);
                serializer.SerializeValue(ref CargoGeneration);
                serializer.SerializeValue(ref Stage);
                serializer.SerializeValue(ref Attack);
                serializer.SerializeValue(ref AttackStarted);
                serializer.SerializeValue(ref HasKey);
                serializer.SerializeValue(ref DoorOpen);
                serializer.SerializeValue(ref HasSheep);
                serializer.SerializeValue(ref SheepDelivered);
                serializer.SerializeValue(ref LeftCaptive);
                serializer.SerializeValue(ref FrankActive);
                serializer.SerializeValue(ref Carrier);
                serializer.SerializeValue(ref Victim);
                serializer.SerializeValue(ref MissedGrab);
                serializer.SerializeValue(ref FrankPosition);
                serializer.SerializeValue(ref FrankRotation);
                serializer.SerializeValue(ref SheepPosition);
            }

            public bool Equals(HuntState other) => CargoGeneration == other.CargoGeneration && Phase == other.Phase && Stage == other.Stage &&
                Attack == other.Attack && AttackStarted.Equals(other.AttackStarted) &&
                HasKey == other.HasKey && DoorOpen == other.DoorOpen && HasSheep == other.HasSheep &&
                SheepDelivered == other.SheepDelivered && LeftCaptive == other.LeftCaptive &&
                FrankActive == other.FrankActive && Carrier == other.Carrier &&
                Victim == other.Victim && MissedGrab == other.MissedGrab &&
                FrankPosition.Equals(other.FrankPosition) && FrankRotation.Equals(other.FrankRotation) &&
                SheepPosition.Equals(other.SheepPosition);
        }

        internal void PublishHunt(ConveyorLevel level)
        {
            if (!IsSpawned) return;
            if (!IsServer)
            {
                var state = huntState.Value;
                if (state.CargoGeneration == level.CargoState.Generation && (state.Phase >= ConveyorPhase.Escape || level.Phase >= ConveyorPhase.Escape))
                    level.ApplyHuntState(state, Player(state.Carrier), Player(state.Victim));
                return;
            }
            if (Time.time < nextHuntSnapshot) return;
            nextHuntSnapshot = Time.time + .08f;
            var next = level.CaptureHuntState();
            if (next.Phase >= ConveyorPhase.Escape || huntState.Value.Phase >= ConveyorPhase.Escape)
                huntState.Value = next;
        }

        internal void RequestEscapeInteraction(FarmAction action)
        {
            if (IsSpawned && !IsServer) EscapeInteractionRpc(action);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void EscapeInteractionRpc(FarmAction action, RpcParams rpc = default)
        {
            if (CheckpointLevel) CheckpointLevel.RemoteEscapeInteraction(action, Player(rpc.Receive.SenderClientId));
        }

        internal void SendWorldFarmCue(FarmCue cue, Vector3 position)
        {
            if (IsSpawned && IsServer) WorldFarmCueRpc(cue, position);
        }

        [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server)]
        private void WorldFarmCueRpc(FarmCue cue, Vector3 position)
        {
            if (CheckpointLevel) CheckpointLevel.PresentFarmCue(cue, position);
        }

        internal void SendPersonalFarmCue(FarmCue cue, ulong client)
        {
            if (IsSpawned && IsServer) PersonalFarmCueRpc(cue, RpcTarget.Single(client, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void PersonalFarmCueRpc(FarmCue cue, RpcParams rpc = default)
        {
            if (CheckpointLevel) CheckpointLevel.PresentFarmCue(cue, Vector3.zero);
        }

        internal void SendFrankContact(Vector3 feet, Vector3 impact, ulong victimId)
        {
            if (IsSpawned && IsServer) FrankContactRpc(feet, impact, victimId);
        }

        [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server)]
        private void FrankContactRpc(Vector3 feet, Vector3 impact, ulong victimId)
        {
            if (CheckpointLevel) CheckpointLevel.PlayFrankContact(feet, impact, victimId);
        }

        internal void PlayEscapeBleat(Vector3 position, byte variant)
        {
            if (IsSpawned && IsServer) EscapeBleatRpc(position, variant);
        }

        [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server)]
        private void EscapeBleatRpc(Vector3 position, byte variant)
        {
            if (CheckpointLevel) CheckpointLevel.PlayRemoteBleat(position, variant);
        }
    }
}
