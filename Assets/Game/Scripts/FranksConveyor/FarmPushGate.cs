using System;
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
        [SerializeField, Min(.25f)] private float pressureDepth = .73f;
        [SerializeField, Min(.04f)] private float openingResponse = .17f;
        [SerializeField, Min(.1f)] private float closingResponse = .54f;

        private struct FootSample
        {
            public Vector3 Position;
            public float Time;
        }

        private readonly NetworkVariable<float> target = new();
        private readonly Dictionary<ulong, FootSample> lastFeet = new();
        private IReadOnlyList<FarmSheepActor> sheep = Array.Empty<FarmSheepActor>();
        private float visibleAngle;
        private float angularVelocity;
        private float lastOpenAngle;
        private float audibleTarget;
        private bool sampledAudioTarget;

        public bool Open => target.Value != 0f || !IsClosed;
        public bool IsClosed => Mathf.Abs(visibleAngle) < .5f;
        internal float CheckpointAngle => target.Value;

        public void Configure(Transform left, Transform right, float gateWidth)
        {
            leftLeaf = left;
            rightLeaf = right;
            width = gateWidth;
        }

        internal void SetFlock(IReadOnlyList<FarmSheepActor> animals) => sheep = animals;

        internal void RestoreAngle(float angle)
        {
            if (!IsServer) return;
            target.Value = Mathf.Clamp(angle, -swing, swing);
            lastOpenAngle = target.Value;
            lastFeet.Clear();
        }

        // Freight proof seeds the last few animals after the two primary deliveries.
        internal void CloseForProof() => RestoreAngle(0f);

        public override void OnNetworkDespawn()
        {
            lastFeet.Clear();
            lastOpenAngle = 0f;
            angularVelocity = 0f;
            sampledAudioTarget = false;
        }

        private void Update()
        {
            if (!IsSpawned) return;
            if (IsServer) UpdateTarget();

            var destination = target.Value;
            if (sampledAudioTarget && (audibleTarget == 0f) != (destination == 0f))
                FarmAudio.World("Gate", transform.position);
            audibleTarget = destination;
            sampledAudioTarget = true;
            var response = destination == 0f ? closingResponse : openingResponse;
            visibleAngle = Mathf.SmoothDamp(visibleAngle, destination, ref angularVelocity,
                response, Mathf.Infinity, Time.deltaTime);
            if (Mathf.Abs(destination - visibleAngle) < .15f && Mathf.Abs(angularVelocity) < .8f)
            {
                visibleAngle = destination;
                angularVelocity = 0f;
            }
            leftLeaf.localRotation = Quaternion.Euler(0f, -visibleAngle, 0f);
            rightLeaf.localRotation = Quaternion.Euler(0f, visibleAngle, 0f);
        }

        private void UpdateTarget()
        {
            float now = Time.time;
            bool occupied = false;
            foreach (var client in NetworkManager.ConnectedClientsList)
            {
                var player = client.PlayerObject;
                if (!player) continue;
                var foot = transform.InverseTransformPoint(player.transform.position);
                occupied |= BlocksReturn(foot, width, lastOpenAngle);
                if (!lastFeet.TryGetValue(client.ClientId, out var last))
                {
                    lastFeet[client.ClientId] = new FootSample { Position = foot, Time = now };
                    continue;
                }
                if ((foot - last.Position).sqrMagnitude < .000001f) continue;
                lastFeet[client.ClientId] = new FootSample { Position = foot, Time = now };
                if (!SkeletonBody.AllowsBodyInput(player) || PlayerActionLocks.Blocks(player)) continue;
                int push = PushDirection(last.Position, foot, width, pressureDepth);
                if (push == 0) continue;
                float speed = Mathf.Abs(foot.z - last.Position.z) / Mathf.Clamp(now - last.Time, .015f, .18f);
                OpenFromPressure(push, speed);
            }

            if (!Open || lastOpenAngle == 0f) return;
            for (int i = 0; !occupied && i < sheep.Count; i++)
            {
                var animal = sheep[i];
                if (animal && animal.gameObject.activeInHierarchy)
                    occupied = BlocksReturn(transform.InverseTransformPoint(animal.transform.position), width, lastOpenAngle);
            }
            if (occupied)
            {
                if (target.Value == 0f) target.Value = lastOpenAngle;
            }
            else
                target.Value = 0f;
        }

        internal bool TryPushFromSheep(Vector3 position, Vector3 direction, float speed)
        {
            if (!IsSpawned || !IsServer) return false;

            var foot = transform.InverseTransformPoint(position);
            var next = foot + transform.InverseTransformDirection(direction) * .1f;
            int push = PushDirection(foot, next, width, pressureDepth);
            if (push == 0) return false;

            OpenFromPressure(push, speed);
            return Mathf.Abs(visibleAngle) < Mathf.Abs(target.Value) * .8f;
        }

        private void OpenFromPressure(int push, float speed)
        {
            // Keep the current swing side until both leaves reach their closed stops.
            if (Open && lastOpenAngle != 0f) push = lastOpenAngle > 0f ? 1 : -1;
            float candidate = push * Mathf.Lerp(swing * .76f, swing, Mathf.InverseLerp(.45f, 2.35f, speed));
            if (target.Value == 0f || Mathf.Abs(candidate) > Mathf.Abs(target.Value) + 3f)
            {
                lastOpenAngle = candidate;
                target.Value = candidate;
            }
        }

        internal bool CanTieClearOfLeaves(Vector3 position)
        {
            var foot = transform.InverseTransformPoint(position);
            return !BlocksReturn(foot, width, swing) && !BlocksReturn(foot, width, -swing);
        }

        private static bool InHeight(float foot) => foot is > -.7f and < 1.1f;

        public static int PushDirection(Vector3 previous, Vector3 current, float width, float reach)
        {
            if (!InHeight(current.y) || current.x < .22f || current.x > width - .22f || Mathf.Abs(current.z) > reach)
                return 0;
            var delta = new Vector2(current.x - previous.x, current.z - previous.z);
            if (delta.sqrMagnitude is < .000001f or > 1f) return 0;
            int side = previous.z >= 0f ? 1 : -1;
            return -side * delta.y >= delta.magnitude * .58f ? -side : 0;
        }

        public static bool BlocksReturn(Vector3 foot, float width, float openAngle)
        {
            if (!InHeight(foot.y) || foot.x < -.34f || foot.x > width + .34f) return false;
            if (Mathf.Abs(foot.z) <= .88f) return true;
            if (foot.z * openAngle <= 0f) return false;

            // The two leaves sweep arcs around their outer hinges. Include body clearance on those arcs.
            float fromHinge = Mathf.Min(Mathf.Abs(foot.x), Mathf.Abs(foot.x - width));
            float radius = width * .5f + .34f;
            return fromHinge * fromHinge + foot.z * foot.z <= radius * radius;
        }
    }
}
