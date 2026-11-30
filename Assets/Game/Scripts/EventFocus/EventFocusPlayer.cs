using System;
using System.Collections.Generic;
using DarkFantasy.Locomotion;
using UnityEngine;

namespace DarkFantasy.EventFocus
{
    public enum FocusAudience : byte { All, Radius, Initiator }

    [DefaultExecutionOrder(10000), DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerActionLocks))]
    public sealed class EventFocusPlayer : MonoBehaviour
    {
        [Header("View and cue")]
        [SerializeField] private Camera view;
        [SerializeField] private AudioClip cue;
        [SerializeField] private bool cueEnabled = true;
        [SerializeField, Range(0f, 1f)] private float cueVolume = .15f;
        private readonly HashSet<string> seen = new HashSet<string>();
        private IDisposable lease;
        private Transform target;
        private Vector3 point, localAim;
        private int localAimFrame = -1;
        private bool tracksTarget;
        private Unity.Netcode.NetworkObject targetIdentity;
        private bool tracksNetworkTarget;
        private float turnSpeed;
        [Tooltip("Short settling tail after the rapid turn; a project tuning value, not a recovered Buckshot constant.")]
        [SerializeField, Min(0f)] private float turnSettleSeconds = .055f;
        private double expires;
        private bool simulationClock;
        private Quaternion rotation;
        private AudioSource audioSource;
        private AudioClip fallbackCue;
        public string ActiveEventId { get; private set; }
        public bool IsFocusing => lease != null;
        public Camera View => view;

        // Camera modes may change their position/parent freely; focus owns only final rotation.
        public void SetView(Camera currentView) { view = currentView; }
        private void Awake() { if (view == null) view = GetComponentInChildren<Camera>(true); }
        public static bool Includes(FocusAudience audience, ulong player, ulong initiator,
            Vector3 position, Vector3 centre, float radius)
        {
            switch (audience)
            {
                case FocusAudience.All: return true;
                case FocusAudience.Initiator: return player == initiator;
                case FocusAudience.Radius: return radius >= 0f && (position - centre).sqrMagnitude <= radius * radius;
                default: return false;
            }
        }
        public static Quaternion Turn(Quaternion current, Vector3 direction, float speed, float dt, float settleSeconds = .055f)
        {
            if (direction.sqrMagnitude < .000001f || dt <= 0f || speed <= 0f) return current;
            var desired = Quaternion.LookRotation(direction, Vector3.up);
            float angle = Quaternion.Angle(current, desired);
            if (angle < .01f) return desired;
            if (settleSeconds <= 0f) return Quaternion.RotateTowards(current, desired, speed * dt);
            // Integrate constant speed followed by exponential settling, independent of frame rate.
            float tail = speed * settleSeconds;
            float fastTime = Mathf.Min(dt, Mathf.Max(0f, angle - tail) / speed);
            float remaining = (angle - speed * fastTime) * Mathf.Exp(-(dt - fastTime) / settleSeconds);
            return Quaternion.RotateTowards(current, desired, angle - remaining);
        }
        internal static double Clock(bool useSimulationClock)
        {
            if (!useSimulationClock) return Time.realtimeSinceStartupAsDouble;
            var network = Unity.Netcode.NetworkManager.Singleton;
            return network && network.IsListening ? network.ServerTime.Time : Time.timeAsDouble;
        }

        public bool Begin(string eventId, Transform lookTarget, Vector3 fallbackPoint, float degreesPerSecond,
            float timeout, bool useSimulationClock = false, bool playCue = true)
        {
            var net = GetComponent<DarkFantasy.Net.NetPlayer>();
            if (!isActiveAndEnabled || string.IsNullOrWhiteSpace(eventId) || seen.Contains(eventId)
                || view == null || !view.isActiveAndEnabled || (net != null && net.IsSpawned && !net.IsOwner)
                || !float.IsFinite(degreesPerSecond) || degreesPerSecond <= 0f
                || !float.IsFinite(timeout) || timeout <= 0f) return false;
            bool wasFocusing = IsFocusing;
            if (!wasFocusing) rotation = view.transform.rotation;
            lease?.Dispose();
            lease = GetComponent<PlayerActionLocks>().Acquire();
            seen.Add(eventId);
            ActiveEventId = eventId;
            target = lookTarget; tracksTarget = lookTarget != null; point = fallbackPoint;
            localAimFrame = -1;
            targetIdentity = lookTarget != null ? lookTarget.GetComponent<Unity.Netcode.NetworkObject>() : null;
            tracksNetworkTarget = targetIdentity != null && targetIdentity.IsSpawned;
            turnSpeed = degreesPerSecond;
            simulationClock = useSimulationClock;
            expires = Clock(simulationClock) + timeout;
            GetComponent<DarkFantasy.Checks.ImmersiveDiceCheck>()?.Cancel();
            GetComponent<DarkFantasy.Items.ItemHands>()?.CancelForEventFocus();
            GetComponent<DarkFantasy.Inspection.QuestSheetViewer>()?.CloseNow();
            GetComponent<DarkFantasy.Equipment.PlayerEquipmentPanel>()?.CloseForMenu();
            if (playCue) PlayCue();
            else if (audioSource) audioSource.Stop();
            return true;
        }
        public bool Complete(string eventId)
        {
            // A replaced event can complete later without releasing its successor's lease.
            if (!IsFocusing || ActiveEventId != eventId) return false;
            lease.Dispose(); lease = null; ActiveEventId = null; target = null;
            if (audioSource != null) audioSource.Stop();
            return true;
        }
        public void Cancel() { if (IsFocusing) Complete(ActiveEventId); }

        internal bool HasOnlyOwnLock(string eventId) => IsFocusing && ActiveEventId == eventId &&
            GetComponent<PlayerActionLocks>().IsOnlyLease(lease);

        internal void CompleteForTarget(Transform focusTarget)
        {
            if (focusTarget && target == focusTarget) Cancel();
        }

        internal void AimAtDuring(Transform focusTarget, Vector3 worldPoint)
        {
            if (!IsFocusing || target != focusTarget) return;
            localAim = worldPoint;
            localAimFrame = Time.frameCount;
        }
        private void LateUpdate()
        {
            if (!IsFocusing) return;
            var net = GetComponent<DarkFantasy.Net.NetPlayer>();
            if (view == null || !view.isActiveAndEnabled || (tracksTarget && (target == null || !target.gameObject.activeInHierarchy))
                || (tracksNetworkTarget && (targetIdentity == null || !targetIdentity.IsSpawned))
                || Clock(simulationClock) >= expires || (net != null && net.IsSpawned && !net.IsOwner))
            { Cancel(); return; }
            Vector3 aim = localAimFrame == Time.frameCount ? localAim : tracksTarget ? target.position : point;
            rotation = Turn(rotation, aim - view.transform.position,
                turnSpeed, Time.unscaledDeltaTime, turnSettleSeconds);
            GetComponent<PlayerRagdoll>()?.SetEventFocusLook(rotation);
            GetComponent<DarkFantasy.Skeleton.SkeletonBody>()?.SetEventFocusLook(rotation);
            var mover = GetComponent<PlayerBodyMover>();
            if (mover != null) mover.SetEventFocusLook(rotation);
            var simple = GetComponent<FirstPersonController>();
            if (simple != null) simple.SetEventFocusLook(rotation);
            view.transform.rotation = rotation;
        }
        private void PlayCue()
        {
            if (audioSource != null) audioSource.Stop();
            if (!cueEnabled || cueVolume <= 0f) return;
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                DarkFantasy.Audio.GameAudioSettings.RouteSfx(audioSource);
                audioSource.playOnAwake = false; audioSource.spatialBlend = 0f;
            }
            if (cue == null && fallbackCue == null)
            {
                const int sampleRate = 22050, count = 2205;
                var samples = new float[count];
                for (int i = 0; i < count; i++)
                {
                    float t = (float)i / sampleRate;
                    samples[i] = Mathf.Sin(2f * Mathf.PI * (650f * t + 1800f * t * t))
                        * Mathf.Exp(-t * 55f) * Mathf.Min(1f, i / 32f);
                }
                fallbackCue = AudioClip.Create("Event focus cue", count, 1, sampleRate, false);
                fallbackCue.SetData(samples, 0);
            }
            if (Application.isPlaying) audioSource.PlayOneShot(cue != null ? cue : fallbackCue, cueVolume);
        }
        private void OnDisable() { Cancel(); }
        private void OnDestroy()
        {
            if (fallbackCue == null) return;
            if (Application.isPlaying) Destroy(fallbackCue); else DestroyImmediate(fallbackCue);
        }
    }
}
