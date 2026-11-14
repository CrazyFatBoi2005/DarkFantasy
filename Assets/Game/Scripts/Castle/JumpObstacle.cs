using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// A gap that cannot be walked across (wider than four capsule radii, narrower than a walking jump, see
    /// <see cref="CastleDimensions.GapWidth"/>). Completion: the player stands in the landing volume on the far side, read from the
    /// replicated body position. Mistake: the body is inside the pit volume. The mover's own physics is what makes jumping
    /// the only way over.
    /// </summary>
    public sealed class JumpObstacle : TutorialObstacle
    {
        [SerializeField] private TutorialVolume pit, landing;

        public override ObstacleResult ServerTick(CastleTutorialController controller, ulong clientId, NetworkObject player, float dt)
        {
            Vector3 p = player.transform.position;
            if (pit != null && pit.Contains(p)) return ObstacleResult.Mistake;
            return landing != null && landing.Contains(p) ? ObstacleResult.Completed : ObstacleResult.None;
        }
    }
}
