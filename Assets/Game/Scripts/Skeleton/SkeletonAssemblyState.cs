using System;
using System.Collections.Generic;

namespace DarkFantasy.Skeleton
{
    public enum SkeletonSlot : byte { Skull, LeftArm, RightArm }
    public enum PartLocation : byte { Installed, World, Carried }

    /// <summary>Server-side rules, independent of rig, transport and scene lifetime.</summary>
    public sealed class SkeletonAssemblyState
    {
        public sealed class Part
        {
            public ulong Id { get; }
            public ulong OriginalBody { get; }
            public SkeletonSlot Slot { get; }
            public PartLocation Location { get; internal set; }
            public ulong Target { get; internal set; }
            public uint Revision { get; internal set; }
            internal Part(ulong id, ulong body, SkeletonSlot slot)
            { Id = id; OriginalBody = body; Slot = slot; Location = PartLocation.Installed; Target = body; }
        }

        private readonly Dictionary<ulong, Part> parts = new Dictionary<ulong, Part>();
        private readonly HashSet<ulong> bodies = new HashSet<ulong>();
        public IEnumerable<Part> Parts => parts.Values;
        public void Clear() { parts.Clear(); bodies.Clear(); }
        public bool RegisterBody(ulong body) => bodies.Add(body);
        public Part Get(ulong id) => parts.TryGetValue(id, out var part) ? part : null;
        public Part Installed(ulong body, SkeletonSlot slot)
        {
            foreach (var p in parts.Values)
                if (p.Location == PartLocation.Installed && p.Target == body && p.Slot == slot) return p;
            return null;
        }
        public Part Carried(ulong body)
        {
            foreach (var p in parts.Values)
                if (p.Location == PartLocation.Carried && p.Target == body) return p;
            return null;
        }
        public bool RegisterPart(ulong id, ulong body, SkeletonSlot slot)
        {
            if (!bodies.Contains(body) || !ValidSlot(slot) || parts.ContainsKey(id) || Installed(body, slot) != null) return false;
            parts.Add(id, new Part(id, body, slot)); return true;
        }
        public static bool ValidSlot(SkeletonSlot slot) => slot >= SkeletonSlot.Skull && slot <= SkeletonSlot.RightArm;
        public int ArmCount(ulong body) => (Installed(body, SkeletonSlot.LeftArm) != null ? 1 : 0)
            + (Installed(body, SkeletonSlot.RightArm) != null ? 1 : 0);
        public bool CanWalk(ulong body) => Installed(body, SkeletonSlot.Skull) != null;
        public static bool CanCarry(int arms, int required) => required > 0 && required <= 2 && arms >= required;
        public static bool CanReleaseOwnSkull(Part part, ulong actor)
            => part != null && part.Slot == SkeletonSlot.Skull && part.OriginalBody == actor
                && part.Location == PartLocation.Installed;
        public bool Detach(ulong id, uint revision)
        {
            var p = Get(id);
            if (p == null || p.Revision != revision || p.Location != PartLocation.Installed) return false;
            Move(p, PartLocation.World, 0); return true;
        }
        public bool Take(ulong id, uint revision, ulong actor)
        {
            var p = Get(id);
            if (p == null || p.Revision != revision || p.Location != PartLocation.World || !CanWalk(actor)
                || ArmCount(actor) == 0 || Carried(actor) != null) return false;
            Move(p, PartLocation.Carried, actor); return true;
        }
        public bool Drop(ulong id, uint revision, ulong actor)
        {
            var p = Get(id);
            if (p == null || p.Revision != revision || p.Location != PartLocation.Carried || p.Target != actor) return false;
            Move(p, PartLocation.World, 0); return true;
        }
        public bool Install(ulong id, uint revision, ulong actor, ulong body, bool self)
        {
            var p = Get(id);
            if (p == null || p.Revision != revision || !bodies.Contains(body) || Installed(body, p.Slot) != null) return false;
            if (self)
            {
                if (p.Slot != SkeletonSlot.Skull || p.OriginalBody != actor || p.Location != PartLocation.World) return false;
            }
            else if (p.Location != PartLocation.Carried || p.Target != actor || !CanWalk(actor) || ArmCount(actor) == 0) return false;
            Move(p, PartLocation.Installed, body); return true;
        }
        internal void RestoreCheckpointPart(ulong id, PartLocation location, ulong target)
        {
            if (Get(id) is Part part) Move(part, location, target);
        }
        public void DisconnectCarrier(ulong actor)
        {
            var p = Carried(actor);
            if (p != null) Move(p, PartLocation.World, 0);
        }
        private static void Move(Part p, PartLocation location, ulong target)
        { p.Location = location; p.Target = target; p.Revision++; }
    }
}
