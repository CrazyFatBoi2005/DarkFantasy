using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// A low practice ledge followed by a running jump over the moat. Both stations read the real
    /// body position on the server. Falling into the moat retries from its run-up.
    /// </summary>
    public sealed class JumpObstacle : TutorialObstacle
    {
        [SerializeField] private TutorialVolume pit, landing, practiceLanding;
        [SerializeField] private Transform sprintStart;
        private int stage;

        public override int ProgressStage => stage;
        public override Transform RetryPoint => stage > 0 && sprintStart != null ? sprintStart : Start;

        internal bool HasFallen(Vector3 position) => pit != null && pit.Contains(position);

        public override void ServerReset(NetworkObject player) => stage = 0;
        public override void ServerRetry(NetworkObject player) { }

        public override ObstacleResult ServerTick(CastleTutorialController controller, ulong clientId, NetworkObject player, float dt)
        {
            Vector3 p = player.transform.position;
            if (stage == 0 && practiceLanding != null && practiceLanding.Contains(p)) stage = 1;
            if (HasFallen(p)) return ObstacleResult.Mistake;
            if (landing == null || !landing.Contains(p)) return ObstacleResult.None;
            return practiceLanding == null || stage > 0 ? ObstacleResult.Completed : ObstacleResult.Mistake;
        }
    }
}
