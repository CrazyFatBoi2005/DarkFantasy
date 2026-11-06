using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace UHPA.Contacts.Batched
{
    /// <summary>
    /// World-scoped rigid support frames, shared by all bodies. Unity main thread only.
    /// First resolution of a new collider allocates; resolve known surfaces during warm-up.
    /// Preserves LabSupportFrameRegistry identity/revision policy without a playground dependency.
    /// </summary>
    public sealed class PhysicsSupportFrameResolver : ISupportFrameResolver, IDisposable
    {
        private static long nextGlobalId;

        private sealed class Entry
        {
            public Collider Collider;
            public Transform Owner;
            public ulong Id;
            public uint Revision = 1;
            public bool Initialized, Available, Retired;
            public Shape Shape;
            public Pose LastPose;
        }

        private readonly struct Shape
        {
            public readonly Vector3 Position, X, Y, Z;

            public Shape(Vector3 position, Vector3 x, Vector3 y, Vector3 z)
            {
                Position = position;
                X = x;
                Y = y;
                Z = z;
            }

            public bool Finite => IsFinite(Position) && IsFinite(X) && IsFinite(Y) && IsFinite(Z);
            public bool Matches(in Shape other) => Close(Position, other.Position) && Close(X, other.X) && Close(Y, other.Y) && Close(Z, other.Z);
            private static bool Close(Vector3 a, Vector3 b) => Near(a.x, b.x) && Near(a.y, b.y) && Near(a.z, b.z);
            private static bool Near(float a, float b) => Math.Abs((double)a - b) <= 1e-4 * Math.Max(1, Math.Max(Math.Abs((double)a), Math.Abs((double)b)));
        }

        private readonly Dictionary<Collider, Entry> byCollider = new Dictionary<Collider, Entry>();
        private readonly Dictionary<ulong, Entry> byId = new Dictionary<ulong, Entry>();
        private readonly Func<Collider, Transform> ownerResolver;
        public bool IsDisposed { get; private set; }

        /// <param name="ownerResolver">Optional host pivot selection (for example a platform marker). Defaults to the collider transform.</param>
        public PhysicsSupportFrameResolver(Func<Collider, Transform> ownerResolver = null)
        {
            this.ownerResolver = ownerResolver;
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static bool IsFinite(Vector3 value) => Finite(value.x) && Finite(value.y) && Finite(value.z);
        private Transform Owner(Collider collider) => ownerResolver == null ? collider.transform : ownerResolver(collider);

        private static Shape CaptureShape(Transform owner, Transform collider)
        {
            var inverse = Quaternion.Inverse(owner.rotation);
            var matrix = collider.localToWorldMatrix;
            return new Shape(inverse * (collider.position - owner.position),
                inverse * matrix.MultiplyVector(Vector3.right),
                inverse * matrix.MultiplyVector(Vector3.up),
                inverse * matrix.MultiplyVector(Vector3.forward));
        }

        private static void Advance(Entry entry)
        {
            if (entry.Revision == uint.MaxValue) entry.Retired = true;
            else entry.Revision++;
        }

        private static SupportFrame Unavailable(Entry entry)
        {
            if (entry.Available)
            {
                Advance(entry);
                entry.Available = false;
            }
            return new SupportFrame(entry.Id, entry.Revision, entry.LastPose, false);
        }

        private SupportFrame Update(Entry entry)
        {
            var collider = entry.Collider;
            if (entry.Retired || collider == null || !collider.enabled || !collider.gameObject.activeInHierarchy)
                return Unavailable(entry);
            var owner = Owner(collider);
            var scale = collider.transform.lossyScale;
            if (owner == null || !owner.gameObject.activeInHierarchy || !IsFinite(owner.position) ||
                !IsFinite(scale) || scale.x <= 0 || scale.y <= 0 || scale.z <= 0)
                return Unavailable(entry);
            var shape = CaptureShape(owner, collider.transform);
            if (!shape.Finite) return Unavailable(entry);
            bool changed = entry.Initialized && (entry.Owner != owner || !entry.Shape.Matches(shape));
            if (changed) Advance(entry);
            if (entry.Retired) return Unavailable(entry);
            // Keep the revision's captured geometry; tiny per-sample edits must accumulate into a detectable change.
            if (!entry.Initialized || changed || !entry.Available)
            {
                entry.Owner = owner;
                entry.Shape = shape;
            }
            entry.Initialized = true;
            entry.LastPose = new Pose(owner.position, owner.rotation);
            entry.Available = true;
            return new SupportFrame(entry.Id, entry.Revision, entry.LastPose);
        }

        public SupportFrame Resolve(Collider collider)
        {
            if (IsDisposed || collider == null) return default;
            if (!byCollider.TryGetValue(collider, out var entry) || !ReferenceEquals(entry.Collider, collider) || entry.Retired)
            {
                ulong id = unchecked((ulong)Interlocked.Increment(ref nextGlobalId));
                if (id == 0) throw new InvalidOperationException("Support identity space exhausted.");
                entry = new Entry { Collider = collider, Id = id };
                byCollider[collider] = entry;
                byId.Add(id, entry);
            }
            return Update(entry);
        }

        public bool TryGetFrame(ulong id, out SupportFrame frame)
        {
            frame = default;
            if (IsDisposed || !byId.TryGetValue(id, out var entry)) return false;
            frame = Update(entry);
            return frame.Available;
        }

        /// <summary>Call after changing collider geometry without changing its transform, for example BoxCollider.size.</summary>
        public void Invalidate(Collider collider)
        {
            if (IsDisposed || collider == null || !byCollider.TryGetValue(collider, out var entry) || !ReferenceEquals(entry.Collider, collider)) return;
            Advance(entry);
            entry.Initialized = false;
        }

        public void Dispose()
        {
            if (IsDisposed) return;
            IsDisposed = true;
            byCollider.Clear();
            byId.Clear();
        }
    }
}
