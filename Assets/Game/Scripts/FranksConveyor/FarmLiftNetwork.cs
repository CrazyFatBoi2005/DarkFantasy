using System;
using DarkFantasy.EventFocus;
using DarkFantasy.Skeleton;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    [RequireComponent(typeof(NetworkObject))]
    [DefaultExecutionOrder(-310)]
    public sealed class FarmLiftNetwork : NetworkBehaviour
    {
        [SerializeField] private RuneFreightLift lift;
        [SerializeField] private FarmSheepRound round;
        [SerializeField] private ConveyorInteraction[] switches;
        [SerializeField, Min(.05f)] private float departureDelay = .25f;
        private readonly NetworkVariable<Trip> trip = new();
        private uint applied;
        private bool onDeparture;
        public static FarmLiftNetwork Active { get; private set; }
        public RuneFreightLift Lift => lift;
        public string LastRefusal { get; private set; }
        public bool Moving => trip.Value.Id != 0 && trip.Value.Duration > 0 && NetworkManager &&
            NetworkManager.ServerTime.Time < trip.Value.Start + trip.Value.Duration;

        internal void RestoreLanding(bool upper)
        {
            if (!IsSpawned || !IsServer) return;
            trip.Value = new Trip { Id = trip.Value.Id + 1, Up = upper, Start = NetworkManager.ServerTime.Time };
            lift.CancelTrip();
            lift.SetLanding(upper);
        }

        private struct Trip : INetworkSerializable, IEquatable<Trip>
        {
            public uint Id;
            public bool Up;
            public double Start;
            public float Duration;
            public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
            { s.SerializeValue(ref Id); s.SerializeValue(ref Up); s.SerializeValue(ref Start); s.SerializeValue(ref Duration); }
            public bool Equals(Trip other) => Id == other.Id && Up == other.Up && Start.Equals(other.Start) && Duration.Equals(other.Duration);
        }

        public void Configure(RuneFreightLift room, ConveyorInteraction[] controls) { lift=room; switches=controls; }

        public override void OnNetworkSpawn()
        {
            Active = this;
            lift.NetworkDriven = true;
            if (trip.Value.Id != 0)
            {
                var value = trip.Value;
                lift.SetLanding(NetworkManager.ServerTime.Time >= value.Start + value.Duration ? value.Up : !value.Up);
            }
        }

        public override void OnNetworkDespawn()
        {
            lift.NetworkDriven = false;
            if (Active == this) Active = null;
            applied = 0; onDeparture = false;
        }

        public void Request(ConveyorInteraction control)
        {
            int index = Array.IndexOf(switches, control);
            if (IsSpawned && index >= 0) RequestRpc(index);
        }

        public bool CanRequest(ConveyorInteraction control, ConveyorPlayerInteraction actor)
            => Refusal(control, actor) == null;

        private string Refusal(ConveyorInteraction control, ConveyorPlayerInteraction actor)
        {
            if (!lift || !lift.Cabin || !control || !control.isActiveAndEnabled || switches == null || Array.IndexOf(switches, control) < 0
                || Moving || lift.IsMoving) return "switch or trip unavailable";
            if (!actor || PlayerActionLocks.Blocks(actor) || actor.TryGetComponent<SkeletonBody>(out var body) && !body.CanInteract)
                return "actor unavailable";
            bool cabinControl = control.transform.IsChildOf(lift.Cabin);
            if (cabinControl && !lift.ContainsPlayer(actor.transform.position)) return "player is outside cabin";
            if (!actor.CanReach(control.transform, control.GetComponentInChildren<Collider>(),
                checkSight: !cabinControl, ignorePlayers: true)) return "switch out of reach or blocked";
            bool up = GoesUp(control);
            if (!control.MayRequestTrip(up) || !up && round && !round.Ready && (!round.CheckpointLevel || !round.CheckpointLevel.LowerPreviewActive)) return "intake incomplete";
            return lift.TravelSeconds(up) < .05f ? "already at landing" : null;
        }

        private bool GoesUp(ConveyorInteraction control)
            => control.Action == FarmAction.LiftToggle ? !lift.AtUpper : control.Action == FarmAction.LiftUp;

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestRpc(int index, RpcParams rpc = default)
        {
            LastRefusal = null;
            if (index < 0 || index >= switches.Length) { LastRefusal = "switch unavailable"; return; }
            if (!NetworkManager.ConnectedClients.TryGetValue(rpc.Receive.SenderClientId, out var client)
                || !client.PlayerObject || !client.PlayerObject.TryGetComponent<ConveyorPlayerInteraction>(out var actor)) return;
            var control = switches[index];
            LastRefusal = Refusal(control, actor);
            if (LastRefusal != null) return;
            bool up = GoesUp(control);
            float seconds = lift.TravelSeconds(up);
            trip.Value = new Trip { Id = trip.Value.Id + 1, Up = up, Start = NetworkManager.ServerTime.Time + departureDelay, Duration = seconds };
        }

        public static float TripProgress(double now,double start,float duration) => Mathf.Clamp01((float)((now-start)/duration));

        private void Update()
        {
            if (!IsSpawned || trip.Value.Id == 0) return;
            var value = trip.Value;
            if (applied != value.Id) { applied = value.Id; onDeparture = false; }
            var now = NetworkManager.ServerTime.Time;
            if (now < value.Start) return;
            var t = value.Duration > 0 ? TripProgress(now,value.Start,value.Duration) : 1f;
            if (!onDeparture)
            {
                onDeparture = true;
                if (t >= 1f)
                {
                    if (value.Duration <= 0) lift.CancelTrip();
                    lift.SetLanding(value.Up);
                    return;
                }
                lift.BeginTrip(value.Up);
            }
            if (lift.IsMoving) lift.MoveCabin(Vector3.Lerp(lift.Landing(!value.Up),lift.Landing(value.Up),t));
        }
    }
}
