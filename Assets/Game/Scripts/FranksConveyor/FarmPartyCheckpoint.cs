using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    public enum FarmCheckpoint
    {
        Arrival, HouseEntered, YardDone, LowerLanding, DayBatchDone, SheepFreed, UpperLanding, BeforeEscapeHouse
    }

    // A networked farm uses this transaction only on the server.
    public sealed class FarmPartyCheckpoint<TWorld> where TWorld : class
    {
        private readonly List<Transform> members = new();
        private readonly List<Pose> poses = new();
        private readonly Dictionary<Transform, (FarmCheckpoint checkpoint, Pose pose)> admittedSpawns = new();
        private TWorld world;
        private bool restoring;

        public IReadOnlyList<Transform> Members => members;
        public FarmCheckpoint Current { get; private set; }
        public bool HasCheckpoint => world != null;
        internal TWorld World => world;

        public bool Register(Transform member)
        {
            if (!member || HasCheckpoint || members.Contains(member)) return false;
            members.Add(member);
            return true;
        }

        internal bool Enroll(Transform member)
        {
            if (!HasCheckpoint) return Register(member);
            if (restoring || !member || members.Contains(member)) return false;
            members.Add(member);
            poses.Add(SnapshotPose(member, Current));
            return true;
        }

        internal void RemoveMemberAt(int index)
        {
            var member = members[index];
            if ((object)member != null) admittedSpawns.Remove(member);
            members.RemoveAt(index);
            if (HasCheckpoint) poses.RemoveAt(index);
        }

        internal void RecordArrivalSpawn(Transform member, Pose pose)
        {
            if (!member || (HasCheckpoint && Current != FarmCheckpoint.Arrival)) return;
            RecordJoiningSpawn(member, pose);
        }

        // Admission and enrollment can arrive in either order. Keep the server-approved slot for this checkpoint.
        internal void RecordJoiningSpawn(Transform member, Pose pose)
        {
            if (!member) return;
            admittedSpawns[member] = (HasCheckpoint ? Current : FarmCheckpoint.Arrival, pose);
            if (!HasCheckpoint) return;
            int index = members.IndexOf(member);
            if (index >= 0) poses[index] = pose;
        }

        private Pose SnapshotPose(Transform member, FarmCheckpoint checkpoint) =>
            member && admittedSpawns.TryGetValue(member, out var spawn) && spawn.checkpoint == checkpoint ? spawn.pose :
            member ? new Pose(member.position, member.rotation) : Pose.identity;

        public static bool IsWholeTeamDead(int present, int dead) => present > 0 && dead == present;

        public bool Capture(FarmCheckpoint checkpoint, Func<TWorld> capture)
        {
            if (restoring || members.Count == 0 || (HasCheckpoint && checkpoint <= Current)) return false;
            var next = capture();
            if (next == null) return false;
            poses.Clear();
            foreach (var member in members)
                poses.Add(SnapshotPose(member, checkpoint));
            world = next;
            Current = checkpoint;
            return true;
        }

        public bool Restore(Transform defeated, Action<TWorld> restoreWorld, Action<Transform, Pose> place)
        {
            if (!defeated || !members.Contains(defeated) || !HasCheckpoint || restoring) return false;
            restoring = true;
            try
            {
                restoreWorld(world);
                for (int index = 0; index < members.Count; index++)
                    if (members[index]) place(members[index], poses[index]);
                return true;
            }
            finally { restoring = false; }
        }
    }
}
