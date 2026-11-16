using System.Collections.Generic;
using DarkFantasy.Net;
using DarkFantasy.Skeleton;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// The tiny sortie area of the standalone test scene, standing in for a level. It owns no economy: it only plays the part of a
    /// level towards the castle hooks.
    /// <list type="bullet">
    /// <item>Depart pad: when the whole team stands on it and <see cref="CastleHooks.DepartureAllowed"/> is true, the sortie starts
    /// (<see cref="CastleHooks.Departed"/>) and everybody is moved to the sortie spawn.</item>
    /// <item>Checkpoint pad: <see cref="CastleHooks.CheckpointSaved"/>; the lab also remembers positions and the skeleton world.</item>
    /// <item>Die pad: kills the player standing on it through the real death (<c>SkeletonBody.TryDie</c>) when the body has a skeleton
    /// system; otherwise the death is only simulated and the pad says so in the log.</item>
    /// <item>Succeed pad: <see cref="CastleHooks.ReportSortieSucceeded"/>.</item>
    /// </list>
    /// When everybody is out and the level has a checkpoint, the lab restores its own world to it (positions, revival) and calls
    /// <see cref="CastleHooks.CheckpointRestored"/>, like a level with a checkpoint system does. Without a checkpoint the castle
    /// runtime detects the real wipe itself and uses <see cref="CastleSessionRuntime.ReturnHandler"/> (set here) to bring the team back.
    /// </summary>
    public sealed class CastleLabSortie : MonoBehaviour
    {
        [SerializeField] private TutorialVolume departPad, checkpointPad, diePad, succeedPad;
        [SerializeField] private Transform sortieSpawn, castleReturn;
        [SerializeField, Min(.5f)] private float restoreDelaySeconds = 2f;

        private NetworkManager manager;
        private CastleSessionRuntime runtime;
        private bool departed, subscribed;
        private SkeletonWorld.Checkpoint departureSkeleton, padSkeleton;
        private readonly Dictionary<ulong, Pose> padPoses = new Dictionary<ulong, Pose>();
        private readonly HashSet<ulong> simulatedOut = new HashSet<ulong>();
        private double allOutSince = double.NaN;

        public bool Departed => departed;
        public string LastEvent { get; private set; } = string.Empty;

        private void Update()
        {
            manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsListening || !manager.IsServer) { departed = false; return; }
            runtime = CastleSessionRuntime.Find(manager);
            var controller = CastleTutorialController.Instance;
            if (runtime == null || controller == null || !controller.IsSpawned) return;
            if (!subscribed) { subscribed = true; controller.ServerStepCompleted += (id, step) => Log($"client {id} completed {step}"); controller.ServerMistake += (id, step) => Log($"client {id} made a mistake at {step}, back to its start"); controller.ServerObstacleEntered += (id, step) => Log($"client {id} reached the start of {step}"); }
            GiveClasses();
            if (!departed) { TryDepart(); return; }
            if (runtime.State == null || !runtime.State.InSortie) { departed = false; return; }
            TickPads();
            TickRestore();
        }

        /// <summary>
        /// The lab has no hub class choice (the equipment rules allow it only in the hub). A body without a class is given the first one, so the hub's
        /// "choose a class before leaving" prompt does not hang over the tutorial. In the hub this prompt is real behaviour.
        /// </summary>
        private void GiveClasses()
        {
            var ids = manager.ConnectedClientsIds;
            for (int i = 0; i < ids.Count; i++)
            {
                var player = CastleBody.PlayerOf(manager, ids[i]);
                var equipment = player != null ? player.GetComponent<DarkFantasy.Equipment.NetworkEquipment>() : null;
                if (equipment == null || !equipment.Ready || equipment.HasClass || equipment.Catalog == null || equipment.Catalog.ClassCount == 0) continue;
                var snapshot = equipment.Snapshot;
                snapshot.ClassId = equipment.Catalog.ClassAt(0).Id;
                if (equipment.ServerRestore(snapshot)) Log($"client {ids[i]} was given class {snapshot.ClassId} (the lab has no class choice)");
            }
        }

        private void Log(string text) { LastEvent = text; Debug.Log("[CastleLab] " + text); }

        private bool AllInside(TutorialVolume volume)
        {
            var ids = manager.ConnectedClientsIds;
            if (volume == null || ids.Count == 0) return false;
            for (int i = 0; i < ids.Count; i++)
            {
                var player = CastleBody.PlayerOf(manager, ids[i]);
                if (player == null || !volume.Contains(player.transform.position)) return false;
            }
            return true;
        }

        private void TryDepart()
        {
            if (!AllInside(departPad) || !CastleHooks.DepartureAllowed(manager)) return;
            CastleHooks.Departed(manager);
            runtime.ReturnHandler = ReturnToCastle;
            var world = CastleBody.World;
            departureSkeleton = world != null && world.Authority ? world.CaptureCheckpoint() : null;
            padSkeleton = null; padPoses.Clear(); simulatedOut.Clear(); allOutSince = double.NaN;
            departed = true;
            MoveAll(sortieSpawn);
            Log("sortie started: the departure is the first checkpoint");
        }

        private void MoveAll(Transform at)
        {
            if (at == null) return;
            var ids = manager.ConnectedClientsIds;
            for (int i = 0; i < ids.Count; i++)
            {
                var player = CastleBody.PlayerOf(manager, ids[i]);
                var net = player != null ? player.GetComponent<NetPlayer>() : null;
                if (net != null && net.IsSpawned) net.Teleport(at.position + at.right * (i - (ids.Count - 1) * .5f) * 1.6f, at.rotation);
            }
        }

        private void TickPads()
        {
            var ids = manager.ConnectedClientsIds;
            for (int i = 0; i < ids.Count; i++)
            {
                var player = CastleBody.PlayerOf(manager, ids[i]);
                if (player == null) continue;
                Vector3 p = player.transform.position;
                if (checkpointPad != null && checkpointPad.Contains(p) && CastleHooks.CheckpointSaved("lab-pad"))
                {
                    padPoses.Clear();
                    for (int k = 0; k < ids.Count; k++)
                    {
                        var other = CastleBody.PlayerOf(manager, ids[k]);
                        if (other != null) padPoses[ids[k]] = new Pose(other.transform.position, other.transform.rotation);
                    }
                    var world = CastleBody.World;
                    padSkeleton = world != null && world.Authority ? world.CaptureCheckpoint() : null;
                    Log("checkpoint saved at the pad");
                }
                if (diePad != null && diePad.Contains(p)) Kill(ids[i], player);
                if (succeedPad != null && succeedPad.Contains(p) && CastleHooks.ReportSortieSucceeded()) Log("sortie succeeded: loot is committed, the team returns");
            }
        }

        private void Kill(ulong id, NetworkObject player)
        {
            if (CastleBody.TrySkeleton(player, out var body, out _))
            {
                if (!body.AshDead && body.TryDie()) Log($"client {id} died (real ash death)");
            }
            else if (simulatedOut.Add(id)) Log($"client {id} would die here, but this body has no skeleton system: death is only simulated");
        }

        private bool EveryoneOut()
        {
            var ids = manager.ConnectedClientsIds;
            if (ids.Count == 0) return false;
            for (int i = 0; i < ids.Count; i++)
            {
                bool dead = CastleBody.IsAshDead(CastleBody.PlayerOf(manager, ids[i]), out bool known);
                if (!(known && dead) && !simulatedOut.Contains(ids[i])) return false;
            }
            return true;
        }

        private void TickRestore()
        {
            if (!EveryoneOut()) { allOutSince = double.NaN; return; }
            if (double.IsNaN(allOutSince)) allOutSince = Time.unscaledTimeAsDouble;
            if (Time.unscaledTimeAsDouble - allOutSince < restoreDelaySeconds) return;
            allOutSince = double.NaN;
            if (runtime.State.LevelHasCheckpoints)
            {
                var world = CastleBody.World;
                if (world != null && world.Authority && padSkeleton != null) world.RestoreCheckpoint(padSkeleton);
                var ids = manager.ConnectedClientsIds;
                for (int i = 0; i < ids.Count; i++)
                {
                    var player = CastleBody.PlayerOf(manager, ids[i]);
                    var net = player != null ? player.GetComponent<NetPlayer>() : null;
                    if (net != null && padPoses.TryGetValue(ids[i], out var pose)) net.Teleport(pose.position, pose.rotation);
                }
                simulatedOut.Clear();
                CastleHooks.CheckpointRestored();
                Log("the lab level restored its world to the checkpoint and told the castle");
            }
            else if (simulatedOut.Count > 0 && CastleHooks.ReportTeamDown()) Log("simulated wipe reported to the castle (the level has no checkpoint)");
        }

        /// <summary>Brings the team back to the castle part of the lab and revives it. Used by the castle runtime as the return handler.</summary>
        private bool ReturnToCastle()
        {
            var world = CastleBody.World;
            if (world != null && world.Authority && departureSkeleton != null) world.RestoreCheckpoint(departureSkeleton);
            MoveAll(castleReturn);
            simulatedOut.Clear(); padPoses.Clear(); padSkeleton = null; allOutSince = double.NaN;
            departed = false;
            Log("the team is back in the castle");
            return true;
        }
    }
}
