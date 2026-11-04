using System;
using System.Collections.Generic;
using UnityEngine;
namespace DarkFantasy.Stealth
{
    [DefaultExecutionOrder(500), DisallowMultipleComponent]
    public sealed class NpcVision : MonoBehaviour
    {
        [Header("Eyes — calibrated to the authored head axes")]
        [SerializeField] private Transform head;
        [SerializeField] private Quaternion headBasis = Quaternion.identity;
        [SerializeField] private Vector3 eyeOffset;
        [Header("Sight")]
        [SerializeField, Min(.1f)] private float range = 12f;
        [SerializeField, Range(1f, 175f)] private float horizontalAngle = 90f;
        [SerializeField, Range(1f, 175f)] private float verticalAngle = 70f;
        [SerializeField] private LayerMask obstructionMask = ~0;
        [SerializeField, Range(.02f, .2f)] private float sampleInterval = .05f;
        [Header("Provisional balance")]
        [SerializeField] private int attention;
        [SerializeField] private int baseDifficulty = 10;
        [SerializeField, Min(.1f)] private float fillSeconds = 5f;
        [SerializeField, Range(0f, .2f)] private float statRateStep = .06f;
        private readonly Dictionary<StealthTarget, DetectionMemory> memories = new Dictionary<StealthTarget, DetectionMemory>();
        private readonly List<StealthTarget> stale = new List<StealthTarget>();
        private readonly List<KeyValuePair<StealthTarget, DetectionStage>> notifications = new List<KeyValuePair<StealthTarget, DetectionStage>>();
        private readonly Collider[] eyeOverlaps = new Collider[32];
        [SerializeField, Min(.001f)] private float eyeClearance = .015f;
        private readonly RaycastHit[] hits = new RaycastHit[32];
        private float nextSample, lastSample;
        public Vector3 Eye => head != null ? head.TransformPoint(eyeOffset) : transform.position + Vector3.up * 1.4f;
        public Quaternion ViewRotation => head != null ? head.rotation * headBasis : transform.rotation;
        public float Range => range;
        public float HorizontalAngle => horizontalAngle;
        public float VerticalAngle => verticalAngle;
        public int Attention => attention;
        public IReadOnlyDictionary<StealthTarget, DetectionMemory> Memories => memories;
        public event Action<StealthTarget, DetectionStage> StageChanged;
        public bool HasAuthority => Unity.Netcode.NetworkManager.Singleton == null
            || !Unity.Netcode.NetworkManager.Singleton.IsListening || Unity.Netcode.NetworkManager.Singleton.IsServer;
        /// <summary>Editor authoring only: the skeleton must face root-forward in its neutral pose.</summary>
        public void ConfigureNeutralHead(Transform bone)
        {
            head = bone;
            headBasis = head != null ? Quaternion.Inverse(head.rotation) * transform.rotation : Quaternion.identity;
            eyeOffset = Vector3.zero;
        }
        private void OnEnable() { nextSample = Time.time; lastSample = Time.time; }
        private void OnDisable() { memories.Clear(); }
        private void LateUpdate()
        {
            if (!HasAuthority || Time.timeScale <= 0f || Time.time < nextSample) return;
            float now = Time.time, dt = now - lastSample;
            nextSample = now + sampleInterval; lastSample = now;
            stale.Clear();
            notifications.Clear();
            foreach (var pair in memories) if (pair.Key == null || !pair.Key.isActiveAndEnabled) stale.Add(pair.Key);
            foreach (var target in stale) memories.Remove(target);
            foreach (var target in StealthTarget.Active)
            {
                if (target == null || target.transform.IsChildOf(transform) || target.gameObject.scene != gameObject.scene) continue;
                DetectionMemory memory;
                if (!memories.TryGetValue(target, out memory)) { memory = new DetectionMemory(); memories.Add(target, memory); }
                bool visible = CanSee(target);
                bool sneaking = target.IsSneaking;
                memory.Observe(visible, sneaking);
                if (memory.NeedsCheck(now, visible, sneaking))
                {
                    var result = target.Roll(UnityEngine.Random.Range(1, 21), UnityEngine.Random.Range(1, 21),
                        baseDifficulty + attention, memory.Disadvantage);
                    memory.RecordCheck(now, UnityEngine.Random.Range(2f, 3f), result.Natural, result.Total, result.Difficulty);
                }
                var before = memory.Stage;
                memory.Advance(dt, sneaking, target.transform.position, fillSeconds,
                    DetectionMemory.DetectionRate(attention, target.Modifier, statRateStep));
                if (memory.Stage != before) notifications.Add(new KeyValuePair<StealthTarget, DetectionStage>(target, memory.Stage));
            }
            // Subscribers can despawn targets; dispatch after registry iteration.
            foreach (var change in notifications) if (change.Key != null) StageChanged?.Invoke(change.Key, change.Value);
        }
        public bool CanSee(StealthTarget target)
        {
            if (target == null) return false;
            for (int i = 0; i < 5; i++)
            {
                var point = target.Sample(i);
                if (Contains(Eye, ViewRotation, point, range, horizontalAngle, verticalAngle)
                    && !Blocked(Eye, point, target.transform)) return true;
            }
            return false;
        }
        public bool Blocked(Vector3 origin, Vector3 point, Transform targetRoot = null)
        {
            if (EyeEmbedded(origin, targetRoot)) return true;
            Vector3 delta = point - origin;
            float distance = delta.magnitude;
            if (distance <= .001f) return false;
            int count = Physics.RaycastNonAlloc(origin, delta / distance, hits, distance, obstructionMask, QueryTriggerInteraction.Ignore);
            if (count == hits.Length) return true;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.collider == null || hit.transform.IsChildOf(transform)
                    || targetRoot != null && hit.transform.IsChildOf(targetRoot)) continue;
                if (hit.distance < distance - .002f) return true;
            }
            return false;
        }
        public Vector3 ClipRay(Vector3 direction)
        {
            if (EyeEmbedded(Eye, null)) return Eye;
            int count = Physics.RaycastNonAlloc(Eye, direction, hits, range, obstructionMask, QueryTriggerInteraction.Ignore);
            float distance = range;
            for (int i = 0; i < count; i++)
                if (hits[i].collider != null && !hits[i].transform.IsChildOf(transform))
                    distance = Mathf.Min(distance, hits[i].distance);
            return Eye + direction * distance;
        }
        private bool EyeEmbedded(Vector3 origin, Transform targetRoot)
        {
            // Outgoing rays do not report a collider containing their origin.
            int count = Physics.OverlapSphereNonAlloc(origin, eyeClearance, eyeOverlaps, obstructionMask, QueryTriggerInteraction.Ignore);
            if (count == eyeOverlaps.Length) return true;
            for (int i = 0; i < count; i++)
                if (eyeOverlaps[i] != null && !eyeOverlaps[i].transform.IsChildOf(transform)
                    && (targetRoot == null || !eyeOverlaps[i].transform.IsChildOf(targetRoot))) return true;
            return false;
        }
        public static bool Contains(Vector3 origin, Quaternion rotation, Vector3 point,
            float distance, float horizontal, float vertical)
        {
            Vector3 local = Quaternion.Inverse(rotation) * (point - origin);
            if (local.z <= 0f || local.sqrMagnitude > distance * distance) return false;
            return Mathf.Abs(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg) <= horizontal * .5f
                && Mathf.Abs(Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg) <= vertical * .5f;
        }
    }
}
