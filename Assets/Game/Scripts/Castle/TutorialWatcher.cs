using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// The watcher of the stealth obstacle: a greybox sentry that turns its head back and forth. Its facing is a pure function of
    /// the server clock, so the server (where the real <c>NpcVision</c> runs) and every client see the same direction without
    /// replicating anything.
    /// </summary>
    public sealed class TutorialWatcher : MonoBehaviour
    {
        [SerializeField, Range(0f, 90f), Tooltip("Half of the sweep, degrees either side of the neutral facing.")] private float sweepDegrees = 55f;
        [SerializeField, Min(1f)] private float periodSeconds = 9f;
        [SerializeField] private float phaseSeconds;

        private Quaternion neutral;

        public float SweepDegrees => sweepDegrees;
        public float PeriodSeconds => periodSeconds;

        private void Awake() => neutral = transform.rotation;

        /// <summary>Yaw offset in degrees at a given clock value (pure, testable).</summary>
        public static float YawAt(double time, float periodSeconds, float sweepDegrees, float phaseSeconds) =>
            (float)(System.Math.Sin((time + phaseSeconds) * 2.0 * System.Math.PI / System.Math.Max(.1, periodSeconds)) * sweepDegrees);

        private void Update()
        {
            var manager = NetworkManager.Singleton;
            double now = manager != null && manager.IsListening ? manager.ServerTime.Time : Time.timeAsDouble;
            transform.rotation = neutral * Quaternion.Euler(0f, YawAt(now, periodSeconds, sweepDegrees, phaseSeconds), 0f);
        }
    }
}
