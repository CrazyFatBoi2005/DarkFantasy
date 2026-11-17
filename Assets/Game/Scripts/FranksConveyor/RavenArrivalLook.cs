using System.Collections.Generic;
using DarkFantasy.Dialogue;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    [DefaultExecutionOrder(450), RequireComponent(typeof(NetworkObject))]
    public sealed class RavenArrivalLook : NetworkBehaviour
    {
        public const string SourceId = "farm.arrival.raven";
        [SerializeField] private Transform swivel;
        private readonly NetworkVariable<Vector3> pose = new();
        private readonly List<NetworkObject> candidates = new();
        private readonly HashSet<ulong> watched = new();
        private readonly System.Random random = new();
        private NetworkObject target;
        private float targetAt, tiltAt, tilt;
        private long lastSample = -1;

        internal static RavenArrivalLook VisibleRaven { get; private set; }
        internal Transform Head => swivel;
        internal Transform VisualRoot { get; private set; }
        internal Renderer[] FeatherMeshes { get; private set; }

        private void OnEnable()
        {
            VisibleRaven = this;
            var model = VisualRoot = transform.Find("Raven_V19");
            FeatherMeshes = model
                ? System.Array.FindAll(model.GetComponentsInChildren<Renderer>(), r => r is MeshRenderer or SkinnedMeshRenderer)
                : System.Array.Empty<Renderer>();
            if (model && model.GetComponentInChildren<ParticleSystem>() is { } cuff)
                cuff.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void OnDisable()
        {
            if (VisibleRaven == this) VisibleRaven = null;
        }

        private void LateUpdate()
        {
            if (!swivel || !IsSpawned) return;
            long sample = (long)(Time.unscaledTimeAsDouble * 8);
            if (IsServer && sample != lastSample)
            {
                float now = Time.unscaledTime;
                lastSample = sample;
                if (now >= targetAt || !target || !target.IsSpawned)
                {
                    targetAt = now + Range(.58f, 1.08f);
                    ChooseTarget();
                }
                if (now >= tiltAt)
                {
                    tiltAt = now + Range(.22f, .44f);
                    tilt = Range(10, 25) * (tilt > 0 ? -1 : 1);
                }
                var subject = target;
                var director = DialogueDirector.Instance;
                if (director && director.TryGetSoloParticipant(SourceId, out ulong clientId)
                    && NetworkManager.ConnectedClients.TryGetValue(clientId, out var member) && member.PlayerObject)
                    subject = member.PlayerObject;
                var direction = subject && subject.IsSpawned
                    ? transform.InverseTransformDirection(subject.transform.position + Vector3.up * 1.4f - swivel.position)
                    : Vector3.forward;
                pose.Value = Angles(direction, tilt);
            }

            // Visual clips already move the parent joint. During the arrival encounter, replace that
            // authored look with the shared live pose, leaving body, wings and accessories untouched.
            swivel.parent.localRotation = Quaternion.identity;
            swivel.localRotation = Rotation(pose.Value);
        }

        private void ChooseTarget()
        {
            candidates.Clear();
            foreach (var member in NetworkManager.ConnectedClientsList)
            {
                var body = member.PlayerObject;
                if (body && body.IsSpawned)
                    candidates.Add(body);
            }

            if (candidates.Count == 0)
            {
                target = null;
                watched.Clear();
                return;
            }
            if (!candidates.Exists(body => !watched.Contains(body.OwnerClientId)))
            {
                watched.Clear();
                if (target && candidates.Count > 1) watched.Add(target.OwnerClientId);
            }
            candidates.RemoveAll(body => watched.Contains(body.OwnerClientId));
            target = candidates[random.Next(candidates.Count)];
            watched.Add(target.OwnerClientId);
        }

        private float Range(float min, float max) => min + (max - min) * (float)random.NextDouble();

        public static Vector3 Angles(Vector3 direction, float tilt)
        {
            float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(direction.y, new Vector2(direction.x, direction.z).magnitude) * Mathf.Rad2Deg;
            return new Vector3(Mathf.Clamp(pitch, -43, 43), yaw, tilt);
        }

        public static Quaternion Rotation(Vector3 angles)
            => Quaternion.AngleAxis(angles.y, Vector3.up) * Quaternion.AngleAxis(angles.x, Vector3.right)
                * Quaternion.AngleAxis(angles.z, Vector3.forward);
    }
}
