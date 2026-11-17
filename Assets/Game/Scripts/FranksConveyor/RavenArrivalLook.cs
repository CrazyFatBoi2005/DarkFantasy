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
        private const int PoseRate = 8;
        internal static readonly Vector3[] EyePositions =
        {
            new(.0703f, .121f, .139f), new(-.0737f, .121f, .134f), new(-.0017f, .169f, .163f),
        };

        [SerializeField] private Transform swivel;
        [Header("Gaze")]
        [SerializeField, Tooltip("Minimum and maximum seconds between ambient head poses.")]
        private Vector2 gazeHoldSeconds = new(2f, 4f);
        [SerializeField, Tooltip("Random variation around the player in degrees: pitch, yaw, and roll.")]
        private Vector3 poseSpread = new(3.5f, 4.5f, 10f);
        [SerializeField, Min(0), Tooltip("Follow the same player early if they move this far across the raven's view.")]
        private float trackingAngle = 12f;
        private readonly NetworkVariable<Vector3> pose = new();
        private readonly List<NetworkObject> candidates = new();
        private readonly HashSet<ulong> watched = new();
        private readonly System.Random random = new();
        private NetworkObject target, lastSubject;
        private Vector3 aimOffset, trackedDirection;
        private long nextPoseSample, lastSample = -1;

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

        public override void OnNetworkSpawn()
        {
            target = lastSubject = null;
            watched.Clear();
            nextPoseSample = 0;
            lastSample = -1;
        }

        private void LateUpdate()
        {
            if (!swivel || !IsSpawned) return;
            long sample = (long)(Time.unscaledTimeAsDouble * PoseRate);
            if (IsServer && sample != lastSample)
            {
                lastSample = sample;
                UpdateGaze(sample);
            }

            // Replace the authored head look without affecting the body, wings or accessories.
            swivel.parent.localRotation = Quaternion.identity;
            swivel.localRotation = Rotation(pose.Value);
        }

        private void UpdateGaze(long sample)
        {
            bool refresh = sample >= nextPoseSample;
            var director = DialogueDirector.Instance;
            NetworkObject speaker = null;
            if (director && director.TryGetSoloParticipant(SourceId, out ulong clientId)
                && NetworkManager.ConnectedClients.TryGetValue(clientId, out var member)
                && member.PlayerObject && member.PlayerObject.IsSpawned)
                speaker = member.PlayerObject;

            if (!speaker && (refresh || !target || !target.IsSpawned))
                ChooseTarget();
            var subject = speaker ? speaker : target;
            if (!subject)
            {
                lastSubject = null;
                return;
            }

            var direction = transform.InverseTransformDirection(
                subject.transform.position + Vector3.up * 1.4f - swivel.position);
            if (refresh || subject != lastSubject)
            {
                int minSteps = Mathf.Max(1, Mathf.CeilToInt(gazeHoldSeconds.x * PoseRate));
                int maxSteps = Mathf.Max(minSteps, Mathf.FloorToInt(gazeHoldSeconds.y * PoseRate));
                nextPoseSample = sample + random.Next(minSteps, maxSteps + 1);
                aimOffset = new Vector3(Jitter(poseSpread.x), Jitter(poseSpread.y), Jitter(poseSpread.z));
                lastSubject = subject;
            }
            // A walking player stays in view; small shifts and the idle animation do not create another snap.
            else if (Vector3.Angle(trackedDirection, direction) < trackingAngle)
            {
                return;
            }

            trackedDirection = direction;
            var angles = Angles(direction, aimOffset.z);
            angles.x = Mathf.Clamp(angles.x + aimOffset.x, -43, 43);
            angles.y += aimOffset.y;
            pose.Value = angles;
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

        private float Jitter(float degrees) => degrees * (2f * (float)random.NextDouble() - 1f);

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
