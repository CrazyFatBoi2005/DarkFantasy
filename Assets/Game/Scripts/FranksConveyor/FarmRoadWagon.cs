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
        [SerializeField] private Transform vehicle;
        [SerializeField] private Vector3[] route;
        [SerializeField] private float speed = 4.2f;
        private readonly NetworkVariable<double> starts = new(-1);
        private readonly HashSet<ulong> hitPlayers = new();
        private float[] lengths;
        private float previousDistance;

        public void Configure(Transform model, Vector3[] path)
        { vehicle = model; route = path; }

        private void Awake()
        {
            lengths = new float[route.Length];
            for (int i = 1; i < route.Length; i++)
                lengths[i] = lengths[i - 1] + Vector3.Distance(route[i - 1], route[i]);
            vehicle.gameObject.SetActive(false);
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

            int i = System.Array.BinarySearch(lengths, distance);
            i = Mathf.Clamp(i < 0 ? ~i : i, 1, route.Length - 1);
            var position = Vector3.Lerp(route[i - 1], route[i], Mathf.InverseLerp(lengths[i - 1], lengths[i], distance));
            var direction = (route[i] - route[i - 1]).normalized;
            vehicle.SetPositionAndRotation(position + Vector3.up * (.035f * Mathf.Sin(distance * 6)),
                Quaternion.LookRotation(direction) * Quaternion.Euler(.9f * Mathf.Sin(distance * 3.5f), 0, 1.7f * Mathf.Sin(distance * 2.5f)));
            if (!IsServer) return;
            float reach = 1.85f + Mathf.Min(distance - previousDistance, 1.2f);
            previousDistance = distance;
            foreach (var player in NetPlayer.All)
            {
                if (!player || hitPlayers.Contains(player.OwnerClientId)) continue;
                var offset = Quaternion.Inverse(vehicle.rotation) * (player.transform.position - position);
                if (Mathf.Abs(offset.x) > 1.3f || Mathf.Abs(offset.y) > 1.4f || Mathf.Abs(offset.z) > reach) continue;
                if (!player.TryGetComponent<PlayerImpactReceiver>(out var impact) || !impact.Ragdoll
                    || !impact.Ragdoll.GetHeadSphere(out var contact, out _)) continue;
                hitPlayers.Add(player.OwnerClientId);
                Vector3 impulse = (vehicle.right * (offset.x < 0 ? -.8f : .8f) + direction * .6f + Vector3.up * .12f) * 9;
                player.ReportStoneImpact(impulse, contact, true);
            }
        }
    }
}
