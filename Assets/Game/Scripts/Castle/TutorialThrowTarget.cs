using System.Collections.Generic;
using DarkFantasy.Items;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Throw-hit target (needs a trigger collider). Thrown stones are client-simulated props, so the hit is
    /// detected on the thrower's machine and reported by RPC; the server only checks the sender is near this
    /// target. That is the single non-authoritative step and it stays so until projectiles are networked.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class TutorialThrowTarget : MonoBehaviour
    {
        public static readonly List<TutorialThrowTarget> All = new List<TutorialThrowTarget>();
        [SerializeField, Tooltip("Unique per target in the scene.")] private int targetId;
        [SerializeField] private TutorialStep step = TutorialStep.PickupThrow;
        [SerializeField, Min(2f), Tooltip("Server rejects reports from players farther than this from the target.")] private float acceptRadius = 30f;
        [SerializeField, Min(.1f)] private float cooldown = 1f;
        private float readyAt;

        public int TargetId => targetId;
        public TutorialStep Step => step;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => All.Clear();

        public static TutorialThrowTarget Find(int id)
        {
            for (int i = 0; i < All.Count; i++) if (All[i] != null && All[i].targetId == id) return All[i];
            return null;
        }

        public bool AcceptsReportFrom(Vector3 playerPosition) =>
            (playerPosition - transform.position).sqrMagnitude <= acceptRadius * acceptRadius;

        private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        private void OnDisable() => All.Remove(this);

        private void OnTriggerEnter(Collider other)
        {
            if (Time.time < readyAt) return;
            var stone = other.GetComponentInParent<ThrownStone>();
            if (stone == null || !stone.Armed) return;
            var controller = CastleTutorialController.Instance;
            if (controller == null || !controller.IsSpawned) return;
            readyAt = Time.time + cooldown;
            controller.RequestThrowHit(targetId);
        }
    }
}
