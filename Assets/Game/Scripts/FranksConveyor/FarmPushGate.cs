using System.Collections.Generic;
using DarkFantasy.EventFocus;
using DarkFantasy.Skeleton;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    [RequireComponent(typeof(NetworkObject))]
    public sealed class FarmPushGate : NetworkBehaviour
    {
        [SerializeField] private Transform leftLeaf, rightLeaf;
        [SerializeField, Min(.5f)] private float width = 3.18f;
        [SerializeField, Range(65f, 95f)] private float swing = 88f;
        [SerializeField, Min(30f)] private float degreesPerSecond = 260f;
        [SerializeField, Min(.25f), Tooltip("How close the player's capsule has to approach the face of the gate.")]
        private float pressureDepth = .73f;

        // Zero is shut; the sign tells both peers which side the two leaves swing towards.
        private readonly NetworkVariable<sbyte> direction = new();
        private readonly Dictionary<ulong, Vector3> lastFeet = new();
        private float visibleAngle;
        public bool Open => direction.Value != 0;
        public bool IsClosed => Mathf.Abs(visibleAngle) < .5f;
        internal sbyte CheckpointDirection => direction.Value;

        public void Configure(Transform left, Transform right, float gateWidth)
        {
            leftLeaf = left;
            rightLeaf = right;
            width = gateWidth;
        }

        internal void SetDirection(sbyte openDirection)
        {
            if (IsServer) direction.Value = (sbyte)Mathf.Clamp(openDirection, -1, 1);
        }

        // Used by the scene's freight regression to seed its starting gate positions.
        internal void SetOpen(bool open) => SetDirection(open ? (sbyte)1 : (sbyte)0);

        public override void OnNetworkDespawn() => lastFeet.Clear();

        private void Update()
        {
            if (!IsSpawned) return;
            if (IsServer) SamplePlayers();
            visibleAngle = Mathf.MoveTowards(visibleAngle, direction.Value * swing, Time.deltaTime * degreesPerSecond);
            leftLeaf.localRotation = Quaternion.Euler(0f, -visibleAngle, 0f);
            rightLeaf.localRotation = Quaternion.Euler(0f, visibleAngle, 0f);
        }

        private void SamplePlayers()
        {
            foreach (var client in NetworkManager.ConnectedClientsList)
            {
                var player = client.PlayerObject;
                if (!player) continue;
                var current = transform.InverseTransformPoint(player.transform.position);
                bool sampled = lastFeet.TryGetValue(client.ClientId, out var previous);
                lastFeet[client.ClientId] = current;
                if (!sampled || !SkeletonBody.AllowsBodyInput(player) || PlayerActionLocks.Blocks(player)) continue;
                var next = PushDirection(previous, current, width, pressureDepth, direction.Value);
                if (next == direction.Value) continue;
                if (next != 0 ? IsClosed : Mathf.Abs(visibleAngle) > swing - 8f && DoorwayClear())
                    direction.Value = next;
            }
        }

        private bool DoorwayClear()
        {
            foreach (var client in NetworkManager.ConnectedClientsList)
            {
                if (!client.PlayerObject) continue;
                var p = transform.InverseTransformPoint(client.PlayerObject.transform.position);
                if (p.x >= -.22f && p.x <= width + .22f && Mathf.Abs(p.z) < pressureDepth + .08f && InHeight(p.y))
                    return false;
            }
            return true;
        }

        private static bool InHeight(float foot) => foot is > -.7f and < 1.1f;

        public static sbyte PushDirection(Vector3 previous, Vector3 current, float width, float reach, sbyte openDirection)
        {
            var delta = current - previous;
            var motion = new Vector2(delta.x, delta.z);
            // Ignore stationary contact and replication jumps so idling or respawning cannot open a gate.
            if (!InHeight(current.y) || motion.sqrMagnitude is < .000001f or > 1f) return openDirection;
            if (openDirection == 0)
            {
                if (current.x < .22f || current.x > width - .22f || Mathf.Abs(current.z) > reach) return 0;
                var side = previous.z >= 0f ? 1f : -1f;
                if (-side * delta.z >= motion.magnitude * .58f) return (sbyte)-side;
                return 0;
            }

            // On the opened side, push the back of either leaf sideways. A player walking straight
            // through the middle never closes it, and unattended gates do not close on their own.
            var alongLeaf = current.z * openDirection;
            if (alongLeaf < reach + .20f || alongLeaf > width * .5f + .33f) return openDirection;
            bool pushLeft = current.x is >= -.62f and <= .12f && delta.x >= motion.magnitude * .62f;
            bool pushRight = current.x >= width - .12f && current.x <= width + .62f && -delta.x >= motion.magnitude * .62f;
            return pushLeft || pushRight ? (sbyte)0 : openDirection;
        }
    }
}
