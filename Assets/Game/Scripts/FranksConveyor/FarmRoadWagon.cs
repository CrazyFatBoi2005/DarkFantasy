using System.Collections.Generic;
using DarkFantasy.Locomotion;
using DarkFantasy.Net;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    [RequireComponent(typeof(NetworkObject))]
    public sealed class FarmRoadWagon : NetworkBehaviour
    {
        private HorseFootsteps footsteps;
        [SerializeField] private Transform vehicle;
        [SerializeField] private Vector3[] route;
        [SerializeField] private float speed = 4.2f;
        [SerializeField] private Transform draughtHorse;
        [SerializeField] private Transform horseHead;
        [SerializeField] private Transform[] horseLegs;
        [SerializeField] private Transform[] horseShins;
        [SerializeField] private Animator riggedHorse;
        [SerializeField] private AnimationClip riggedWalk;
        private readonly NetworkVariable<double> starts = new(-1);
        private readonly HashSet<ulong> hitPlayers = new();
        private float[] lengths;
        private float previousDistance;

        public void Configure(Transform model, Vector3[] path)
        { vehicle = model; route = path; }

        public void ConfigureHorse(Transform horse, Transform head, Transform[] legs, Transform[] shins)
        { draughtHorse = horse; horseHead = head; horseLegs = legs; horseShins = shins; }

        public void ConfigureRiggedHorse(Animator horse, AnimationClip walk)
        { riggedHorse = horse; riggedWalk = walk; }

        public static Vector2 HoofAngles(float travelled, int leg)
        {
            // Diagonal pairs share one trot cycle, sampled by travelled distance on every client.
            float phase = travelled * (2 * Mathf.PI / 2.55f) + (leg is 0 or 3 ? 0 : Mathf.PI);
            float swing = Mathf.Sin(phase);
            return new Vector2(26 * swing, (leg < 2 ? -36 : 38) * Mathf.Max(0, Mathf.Cos(phase)));
        }

        private void AnimateHorse(float distance)
        {
            if (riggedHorse && riggedWalk)
            {
                float steppedDistance = Mathf.Floor(distance / speed * 8) * speed / 8;
                float phase = Mathf.Repeat(steppedDistance / 2.55f, 1);
                riggedWalk.SampleAnimation(riggedHorse.gameObject, phase * riggedWalk.length);
                return;
            }
            if (!draughtHorse) return;
            float frameDistance = Mathf.Floor(distance / speed * 8) * speed / 8;
            horseHead.localRotation = Quaternion.Euler(-3 * Mathf.Sin(frameDistance * 4.93f), 0, 0);
            for (int i = 0; i < horseLegs.Length; i++)
            {
                Vector2 pose = HoofAngles(frameDistance, i);
                horseLegs[i].localRotation = Quaternion.Euler(pose.x, 0, 0);
                horseShins[i].localRotation = Quaternion.Euler(pose.y, 0, 0);
            }
        }

        private void Awake()
        {
            CacheRoute();
            vehicle.gameObject.SetActive(false);
        }

        private void CacheRoute()
        {
            lengths = new float[route.Length];
            for (int i = 1; i < route.Length; i++)
                lengths[i] = lengths[i - 1] + Vector3.Distance(route[i - 1], route[i]);
        }

        public override void OnNetworkDespawn()
        {
            hitPlayers.Clear();
            previousDistance = 0;
            vehicle.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!IsSpawned) return;
            double now = NetworkManager.ServerTime.Time;
            if (IsServer && starts.Value < 0)
            {
                foreach (var player in NetPlayer.All)
                    if (player && player.transform.position.z is > -94 and < -68)
                    { starts.Value = now + .25; break; }
            }

            float distance = starts.Value < 0 ? -1 : (float)(now - starts.Value) * speed;
            bool visible = distance >= 0 && distance < lengths[^1];
            if (vehicle.gameObject.activeSelf != visible) vehicle.gameObject.SetActive(visible);
            if (!visible) return;

            Vector3 before = draughtHorse ? draughtHorse.position : Vector3.zero;
            ApplyVisual(distance, out var position, out var direction);
            if (draughtHorse) footsteps.Advance(draughtHorse.gameObject, before, .62f);
            if (!IsServer) return;
            float reach = 1.85f + Mathf.Min(distance - previousDistance, 1.2f);
            previousDistance = distance;
            foreach (var player in NetPlayer.All)
            {
                if (!player || hitPlayers.Contains(player.OwnerClientId)) continue;
                var offset = Quaternion.Inverse(vehicle.rotation) * (player.transform.position - position);
                bool hitCart = Mathf.Abs(offset.x) <= 1.3f && Mathf.Abs(offset.y) <= 1.4f && Mathf.Abs(offset.z) <= reach;
                bool hitHorse = draughtHorse && Mathf.Abs(offset.x) <= .65f && Mathf.Abs(offset.y) <= 1.65f
                    && Mathf.Abs(offset.z - draughtHorse.localPosition.z) <= 1.24f + (reach - 1.85f);
                if (!hitCart && !hitHorse) continue;
                if (!player.TryGetComponent<PlayerImpactReceiver>(out var impact) || !impact.Ragdoll
                    || !impact.Ragdoll.GetHeadSphere(out var contact, out _)) continue;
                hitPlayers.Add(player.OwnerClientId);
                Vector3 impulse = (vehicle.right * (offset.x < 0 ? -.8f : .8f) + direction * .6f + Vector3.up * .12f) * 9;
                player.ReportStoneImpact(impulse, contact, true);
            }
        }
        public void ApplyVisual(float distance, out Vector3 position, out Vector3 direction)
        {
            if (lengths == null) CacheRoute();
            int i = System.Array.BinarySearch(lengths, distance);
            i = Mathf.Clamp(i < 0 ? ~i : i, 1, route.Length - 1);
            position = Vector3.Lerp(route[i - 1], route[i], Mathf.InverseLerp(lengths[i - 1], lengths[i], distance));
            direction = (route[i] - route[i - 1]).normalized;
            vehicle.SetPositionAndRotation(position + Vector3.up * (.035f * Mathf.Sin(distance * 6)),
                Quaternion.LookRotation(direction) * Quaternion.Euler(.9f * Mathf.Sin(distance * 3.5f), 0, 1.7f * Mathf.Sin(distance * 2.5f)));
            AnimateHorse(distance);
        }
    }
}
