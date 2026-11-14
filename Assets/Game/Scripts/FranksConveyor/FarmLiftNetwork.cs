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
        [SerializeField, Min(1)] private float switchReach = 3.8f;
        [SerializeField, Min(.05f)] private float departureDelay = .25f;
        private readonly NetworkVariable<Trip> trip = new();
        private uint applied;
        private bool onDeparture;
        public static FarmLiftNetwork Active { get; private set; }
        public RuneFreightLift Lift => lift;
        public string LastRefusal { get; private set; }
        public bool Moving => trip.Value.Id != 0 && NetworkManager && NetworkManager.ServerTime.Time < trip.Value.Start + trip.Value.Duration;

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

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestRpc(int index, RpcParams rpc = default)
        {
            LastRefusal = null;
            if (index < 0 || index >= switches.Length || Moving || lift.IsMoving) { LastRefusal = "switch or trip unavailable"; return; }
            if (!NetworkManager.ConnectedClients.TryGetValue(rpc.Receive.SenderClientId,out var client) || !client.PlayerObject) return;
            var player = client.PlayerObject;
            var control = switches[index];
            if (!control || !control.isActiveAndEnabled || PlayerActionLocks.Blocks(player)
                || !SkeletonBody.AllowsBodyInput(player)) { LastRefusal = "actor or switch unavailable"; return; }
            var eye = player.transform.position + Vector3.up * 1.2f;
            var collider = control.GetComponentInChildren<Collider>();
            var target = collider ? collider.ClosestPoint(eye) : control.transform.position;
            var offset = target-eye;
            if (offset.sqrMagnitude > switchReach*switchReach) { LastRefusal = "out of reach"; return; }
            bool cabinControl = control.transform.IsChildOf(lift.Cabin);
            if (cabinControl)
            {
                if (!lift.ContainsPlayer(player.transform.position)) { LastRefusal = "player is outside cabin"; return; }
            }
            else foreach (var hit in Physics.RaycastAll(eye,offset.normalized,Mathf.Max(0,offset.magnitude-.035f),~0,QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(player.transform) && !hit.transform.IsChildOf(control.transform)
                    && !hit.collider.GetComponentInParent<DarkFantasy.Net.NetPlayer>())
                { LastRefusal = "blocked by " + hit.collider.name; return; }
            bool up = control.Action == FarmAction.LiftToggle ? !lift.AtUpper : control.Action == FarmAction.LiftUp;
            if (!control.MayRequestTrip(up) || !up && round && !round.Ready) { LastRefusal = "intake incomplete"; return; }
            float seconds = lift.TravelSeconds(up);
            if (seconds < .05f) return;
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
            var t = TripProgress(now,value.Start,value.Duration);
            if (!onDeparture)
            {
                onDeparture = true;
                if (t >= 1f) { lift.SetLanding(value.Up); return; }
                lift.BeginTrip(value.Up);
            }
            if (lift.IsMoving) lift.MoveCabin(Vector3.Lerp(lift.Landing(!value.Up),lift.Landing(value.Up),t));
        }
    }
}
