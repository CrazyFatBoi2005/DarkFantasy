using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// A low passage: the free height under the beam is above the crouched capsule and below the standing one
    /// (<see cref="CastleDimensions.CrouchClearance"/>), the side walls and a high ceiling above the beam leave no way around. The
    /// owner's own CharacterController therefore cannot enter without the real crouch (<c>CrawlCapsule</c>, held Ctrl).
    /// Completion: the body is in the volume past the passage. There is no failure state.
    /// </summary>
    public sealed class CrouchObstacle : TutorialObstacle
    {
        [SerializeField] private TutorialVolume landing;

        public override ObstacleResult ServerTick(CastleTutorialController controller, ulong clientId, NetworkObject player, float dt) =>
            landing != null && landing.Contains(player.transform.position) ? ObstacleResult.Completed : ObstacleResult.None;
    }
}
