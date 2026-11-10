using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy
{
    [RequireComponent(typeof(NetworkObject))]
    public sealed class ArtifactProjectile : NetworkBehaviour
    {
        [SerializeField, Min(.01f)] private float radius = .05f;
        [SerializeField, Min(.01f)] private float lifetime = 10;
        [SerializeField] private LayerMask collisionMask = ~0;
        private readonly NetworkVariable<Vector3> position = new NetworkVariable<Vector3>();
        private readonly HashSet<ulong> hitTargets = new HashSet<ulong>();
        private Vector3 velocity;
        private double expires;
        private bool launched, ended;
        private Transform ignoredRoot;
        private Action<ArtifactTarget,Vector3> impact;
        public bool Flying => launched && !ended;
        public string FingerprintPayload => radius.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+"|"+lifetime.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+"|"+collisionMask.value;
        public bool Launch(Vector3 origin, Vector3 launchVelocity, Transform ignore, Action<ArtifactTarget,Vector3> onImpact)
        {
            if (launched || (IsSpawned && !IsServer) || !ArtifactTargetResolver.Finite(origin) || !ArtifactTargetResolver.Finite(launchVelocity)) return false;
            if (NetworkManager && NetworkManager.IsListening && !IsSpawned) return false;
            transform.position = origin; velocity = launchVelocity; ignoredRoot = ignore; impact = onImpact;
            expires = Time.timeAsDouble + Mathf.Max(.01f,lifetime); launched = true;
            if (IsSpawned) position.Value = origin;
            return true;
        }
        private void FixedUpdate()
        {
            if (IsSpawned && !IsServer) { transform.position = position.Value; return; }
            if (!Flying) return;
            if (Time.timeAsDouble >= expires) { Finish(); return; }
            Vector3 step = velocity * Time.fixedDeltaTime;
            var hits = Physics.SphereCastAll(transform.position, radius, step.normalized, step.magnitude, collisionMask, QueryTriggerInteraction.Ignore);
            Array.Sort(hits,(a,b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform) || (ignoredRoot && h.collider.transform.IsChildOf(ignoredRoot))) continue;
                transform.position = h.point;
                var target = h.collider.GetComponentInParent<ArtifactTarget>();
                if (!target || hitTargets.Add(target.Id))
                {
                    // The callback belongs to the committed activation, not to the disposable source item.
                    try { impact?.Invoke(target,h.point); } finally { Finish(); }
                }
                return;
            }
            transform.position += step;
            if (IsSpawned) position.Value = transform.position;
        }
        public void Finish()
        {
            if (ended) return;
            ended = true; impact = null;
            if (IsSpawned && IsServer) NetworkObject.Despawn(); else Destroy(gameObject);
        }
        public override void OnNetworkDespawn() { ended = true; impact = null; }
    }
}
