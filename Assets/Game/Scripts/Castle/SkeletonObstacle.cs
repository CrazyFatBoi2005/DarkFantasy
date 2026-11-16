using DarkFantasy.Skeleton;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// The player's own body is taken apart by a tutorial device and has to be put back together. The device is only a server
    /// caller of the trusted API (<see cref="SkeletonWorld.Detach"/>): after the player stood on the pad for a moment the
    /// server detaches the player's skull. The player then steers the loose skull (WASD, Space to hop) to the body and
    /// attaches it with E, exactly as in the skeleton assembly runtime. Completion is read from the confirmed assembly state
    /// (<see cref="SkeletonWorld.Installed"/> reports the skull installed again), never from a client message.
    ///
    /// System limit, stated honestly: the skeleton rules (<c>SkeletonAssemblyState</c>) let a player install an arm only on
    /// ANOTHER body, so a lone player cannot reassemble arms; the lesson is therefore the skull, the part that death and
    /// revival are built on. The obstacle is available only when this player's body has a registered skeleton body and the
    /// scene has a spawned <see cref="SkeletonWorld"/>.
    /// Mistake: the loose skull is outside the obstacle bounds or has been loose for too long; the body returns to the start and
    /// the skull is put back next to it.
    /// </summary>
    public sealed class SkeletonObstacle : TutorialObstacle
    {
        [SerializeField, Tooltip("The pad that triggers the device.")] private TutorialVolume pad;
        [SerializeField, Tooltip("Where the loose skull may legitimately roam.")] private TutorialVolume bounds;
        [SerializeField, Min(.2f)] private float padSeconds = 1f;
        [SerializeField, Min(10f)] private float maxLooseSeconds = 120f;
        [SerializeField, Tooltip("The device's visuals (the glowing disc and its light). They go off when this lesson is skipped for the corridor's player, so a pad that does nothing is not left lit.")] private GameObject[] padVisuals = new GameObject[0];
        private bool padHidden;

        private int stage;
        private float dwell;
        private double detachedAt;

        public int Stage => stage;
        public override int ProgressStage => stage;

        protected override void Update()
        {
            base.Update();
            // The step is skipped for the owner of this corridor (replicated on every peer): hide the pad. A new owner with a working body shows it again.
            var controller = CastleTutorialController.Instance;
            bool skipped = controller != null && controller.IsSpawned && controller.TryOwnerEntry(Corridor, out var entry) && entry.IsSkipped(Step);
            if (skipped == padHidden) return;
            padHidden = skipped;
            for (int i = 0; padVisuals != null && i < padVisuals.Length; i++) if (padVisuals[i] != null) padVisuals[i].SetActive(!skipped);
        }

        public override bool ServerAvailable(NetworkObject player) => CastleBody.TrySkeleton(player, out _, out _);

        public override ObstacleResult ServerTick(CastleTutorialController controller, ulong clientId, NetworkObject player, float dt)
        {
            if (!CastleBody.TrySkeleton(player, out var body, out var world) || body.AshDead) return ObstacleResult.None;
            bool skullOn = world.Installed(body.BodyId, SkeletonSlot.Skull) != null;
            if (stage == 0)
            {
                if (!skullOn) { stage = 1; detachedAt = Time.unscaledTimeAsDouble; return ObstacleResult.None; }   // already loose (resumed after a reset)
                if (pad != null && pad.Contains(player.transform.position))
                {
                    dwell += dt;
                    if (dwell >= padSeconds && world.Detach(body.BodyId, SkeletonSlot.Skull))
                    { stage = 1; dwell = 0f; detachedAt = Time.unscaledTimeAsDouble; }
                }
                else dwell = 0f;
                return ObstacleResult.None;
            }
            if (skullOn) { stage = 0; dwell = 0f; return ObstacleResult.Completed; }
            var skull = world.Part(body.BodyId * 3);
            bool lost = skull != null && skull.Location == PartLocation.World && bounds != null && !bounds.Contains(skull.transform.position);
            bool timedOut = Time.unscaledTimeAsDouble - detachedAt > maxLooseSeconds;
            if (lost || timedOut) { LastMistakeTimedOut = !lost && timedOut; return ObstacleResult.Mistake; }
            return ObstacleResult.None;
        }

        public override void ServerReset(NetworkObject player)
        {
            dwell = 0f;
            if (player == null || !CastleBody.TrySkeleton(player, out var body, out var world)) { stage = 0; return; }
            var skull = world.Part(body.BodyId * 3);
            if (skull != null && skull.Location == PartLocation.World)
            {
                // Put the loose skull back beside the body that was just returned to the start.
                Vector3 position = Start.position + Vector3.up * .6f + Start.forward * 1.2f;
                skull.transform.position = position;
                var rigid = skull.PhysicsBody;
                if (rigid != null && !rigid.isKinematic) { rigid.position = position; rigid.linearVelocity = Vector3.zero; rigid.angularVelocity = Vector3.zero; }
                stage = 1; detachedAt = Time.unscaledTimeAsDouble;
            }
            else stage = 0;
        }
    }
}
