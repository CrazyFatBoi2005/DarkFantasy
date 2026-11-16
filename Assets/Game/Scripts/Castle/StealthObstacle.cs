using DarkFantasy.Stealth;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Pass a watcher that uses the real vision system. The server's <see cref="NpcVision"/> (line of sight, field of view,
    /// the sneak dice roll and the detection meter of <c>DetectionMemory</c>) decides: reaching <c>DetectionStage.Detected</c>
    /// for this player is the mistake; reaching the volume at the far end undetected completes the step. The sneaking state of
    /// a remote body is reported by its owner (<see cref="CastlePlayerKit"/>) because the server copy has no input.
    /// </summary>
    public sealed class StealthObstacle : TutorialObstacle
    {
        [SerializeField] private NpcVision vision;
        [SerializeField, Tooltip("The whole stealth area; detections elsewhere are ignored.")] private TutorialVolume area;
        [SerializeField] private TutorialVolume finish;

        private StealthTarget detected;
        private double reenableAt;
        private bool subscribed;

        protected override void OnEnable()
        {
            base.OnEnable();
            Subscribe();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (vision != null && subscribed) vision.StageChanged -= OnStage;
            subscribed = false;
        }

        private void Subscribe()
        {
            if (vision == null || subscribed) return;
            vision.StageChanged += OnStage;
            subscribed = true;
        }

        private void OnStage(StealthTarget target, DetectionStage stage)
        {
            if (stage == DetectionStage.Detected) detected = target;
        }

        protected override void Update()
        {
            base.Update();
            if (reenableAt > 0d && Time.unscaledTimeAsDouble >= reenableAt && vision != null) { vision.enabled = true; reenableAt = 0d; }
        }

        public override ObstacleResult ServerTick(CastleTutorialController controller, ulong clientId, NetworkObject player, float dt)
        {
            Subscribe();
            Vector3 p = player.transform.position;
            if (detected != null)
            {
                bool mine = detected.gameObject == player.gameObject;
                detected = null;
                if (mine && area != null && area.Contains(p)) return ObstacleResult.Mistake;
            }
            return finish != null && finish.Contains(p) ? ObstacleResult.Completed : ObstacleResult.None;
        }

        public override void ServerReset(NetworkObject player)
        {
            detected = null;
            // Switching the vision off clears every memory of the meter, so the player starts unseen after the return.
            if (vision != null && Application.isPlaying) { vision.enabled = false; reenableAt = Time.unscaledTimeAsDouble + .2d; }
        }
    }
}
