using DarkFantasy.Items;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Pick up a real item, put it down on the marked pedestal, then hit the target with a real throw. Every stage is read
    /// from the real item system on the server:
    /// <list type="number">
    /// <item>pick up: the stone's carrier snapshot names this player (the server accepted the take request);</item>
    /// <item>put down: the last release was a put-down (not a throw) by this player, the stone is at rest inside the pedestal volume;</item>
    /// <item>throw: the last release was a throw by this player and the armed stone entered the target volume
    /// (a physics trigger on the server, see <see cref="TutorialThrowTarget"/>).</item>
    /// </list>
    /// Mistake: the stone left the arena (lost). The stone is put back and the player returns to the start of the obstacle.
    /// A throw that misses is not a mistake; the stone stays in the enclosed arena and can be picked up again.
    /// </summary>
    public sealed class PickupThrowObstacle : TutorialObstacle
    {
        [SerializeField] private NetworkArtifactCarry stone;
        [SerializeField] private TutorialStoneTracker tracker;
        [SerializeField, Tooltip("Small volume just above the pedestal top.")] private TutorialVolume pedestal;
        [SerializeField, Tooltip("Everything the stone may legitimately reach in this obstacle. Outside it the stone counts as lost.")] private TutorialVolume arena;
        [SerializeField, Min(.1f)] private float restSeconds = .4f;

        private int stage;
        private float restTimer;
        private bool hit;

        /// <summary>0 pick up, 1 put down, 2 throw. Server only; exposed for tests and diagnostics.</summary>
        public int Stage => stage;
        public override int ProgressStage => stage;
        public TutorialStoneTracker Tracker => tracker;

        public override bool ServerAvailable(NetworkObject player) => stone != null && tracker != null && stone.IsSpawned;

        public void ServerStoneHit(TutorialStoneTracker who)
        {
            if (who != tracker || stage != 2) return;
            hit = true; hitBy = who.LastReleaser; hitWasThrow = who.LastReleaseWasThrow;
        }
        private ulong hitBy = ArtifactCarryRegistry.Nobody;
        private bool hitWasThrow;

        public override ObstacleResult ServerTick(CastleTutorialController controller, ulong clientId, NetworkObject player, float dt)
        {
            if (stone == null || tracker == null || !stone.IsSpawned) return ObstacleResult.None;
            ulong me = player.NetworkObjectId;
            var snapshot = stone.Snapshot;
            bool held = snapshot.Carrier == me;
            if (snapshot.Carrier == ArtifactCarryRegistry.Nobody && arena != null && !arena.Contains(stone.transform.position))
                return ObstacleResult.Mistake;
            switch (stage)
            {
                case 0:
                    if (held) stage = 1;
                    break;
                case 1:
                    if (!held && snapshot.Carrier == ArtifactCarryRegistry.Nobody && tracker.LastReleaser == me && !tracker.LastReleaseWasThrow
                        && pedestal != null && pedestal.Contains(stone.transform.position) && AtRest())
                    {
                        restTimer += dt;
                        if (restTimer >= restSeconds) { stage = 2; restTimer = 0f; hit = false; }
                    }
                    else restTimer = 0f;
                    break;
                case 2:
                    if (hit && hitBy == me && hitWasThrow) return ObstacleResult.Completed;
                    hit = false;
                    break;
            }
            return ObstacleResult.None;
        }

        private bool AtRest()
        {
            var body = stone.GetComponent<Rigidbody>();
            return body == null || body.linearVelocity.sqrMagnitude < .04f;
        }

        public override void ServerReset(NetworkObject player)
        {
            stage = 0; restTimer = 0f; hit = false; hitBy = ArtifactCarryRegistry.Nobody;
            if (tracker != null) tracker.ResetToHome();
        }
    }
}
