using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using Unity.Profiling;
using UnityEngine;

namespace UHPA.Contacts.Batched
{
    /// <summary>
    /// Main-thread collection/parse, worker-thread casts. Host syncs transforms once before Schedule,
    /// then keeps physics geometry unchanged until Complete and parsing finish.
    /// Clear → Add for every body → Schedule once → Complete → GetResult for every slot.
    /// Owner/surface registration and capacity growth allocate; warm these before measuring frames.
    /// </summary>
    public sealed class UHPASurfaceQueryBatch : IDisposable, ISupportFrameSource
    {
        private struct Metadata
        {
            public int Owner;
            public SupportProbeRequest Request;
            public SupportProbeFailure Failure;
            public float OriginRetraction;
        }

        private static readonly ProfilerMarker ScheduleMarker = new ProfilerMarker("UHPA.SurfaceQuery.Schedule");
        private static readonly ProfilerMarker ParseMarker = new ProfilerMarker("UHPA.SurfaceQuery.Parse");
        private readonly PhysicsScene physicsScene;
        private readonly int layerMask;
        private readonly int minCommandsPerJob;
        private readonly ISupportFrameResolver resolver;
        private readonly bool ownsResolver;
        private readonly Predicate<Collider> ignoreCollider;
        private readonly Dictionary<int, HashSet<EntityId>> owners = new Dictionary<int, HashSet<EntityId>>();
        private readonly Collider[] originBuffer;
        private NativeArray<RaycastCommand> commands;
        private NativeArray<RaycastHit> hits;
        private Metadata[] metadata;
        private JobHandle handle;
        private int nextOwner;
        private bool scheduled, completed, growthLogged;

        public int Count { get; private set; }
        public int Capacity => metadata.Length;
        public int MaxHits { get; }
        public bool IsDisposed { get; private set; }

        public UHPASurfaceQueryBatch(PhysicsScene physicsScene, int initialCapacity = 128,
            int maxHits = 4, ISupportFrameResolver resolver = null,
            int layerMask = UnityEngine.Physics.DefaultRaycastLayers, int minCommandsPerJob = 32,
            int originCapacity = 32, Predicate<Collider> ignoreCollider = null)
        {
            if (initialCapacity < 1 || maxHits < 1 || minCommandsPerJob < 1 || originCapacity < 1)
                throw new ArgumentOutOfRangeException(nameof(initialCapacity));
            this.physicsScene = physicsScene;
            this.layerMask = layerMask;
            this.minCommandsPerJob = minCommandsPerJob;
            MaxHits = maxHits;
            ownsResolver = resolver == null;
            this.resolver = resolver ?? new PhysicsSupportFrameResolver();
            this.ignoreCollider = ignoreCollider;
            metadata = new Metadata[initialCapacity];
            originBuffer = new Collider[originCapacity];
            commands = new NativeArray<RaycastCommand>(initialCapacity, Allocator.Persistent);
            hits = new NativeArray<RaycastHit>(checked(initialCapacity * maxHits), Allocator.Persistent);
        }

        public int RegisterOwner(IReadOnlyList<Collider> selfColliders)
        {
            EnsureCollecting();
            var ignored = new HashSet<EntityId>();
            if (selfColliders != null)
                for (int i = 0; i < selfColliders.Count; i++)
                    if (selfColliders[i] != null) ignored.Add(selfColliders[i].GetEntityId());
            int token = checked(++nextOwner);
            owners.Add(token, ignored);
            return token;
        }

        public void UnregisterOwner(int token)
        {
            EnsureCollecting();
            owners.Remove(token);
        }

        public int Add(int ownerToken, in SupportProbeRequest request)
        {
            EnsureCollecting();
            if (!owners.ContainsKey(ownerToken)) throw new ArgumentException("Unknown owner token.", nameof(ownerToken));
            if (Count == Capacity) Grow();
            int slot = Count++;
            metadata[slot] = new Metadata { Owner = ownerToken, Request = request };
            return slot;
        }

        /// <summary>Starts collected floor probes below a low overhang, keeping their original lower endpoint.</summary>
        public void LimitDownwardOrigins(float maximumY)
        {
            EnsureCollecting();
            for (int i = 0; i < Count; i++)
            {
                var entry = metadata[i];
                var request = entry.Request;
                if (request.IsValid && request.RayDirection.y < -.999f && request.RayOrigin.y > maximumY)
                {
                    entry.OriginRetraction = (request.RayOrigin.y - maximumY) / -request.RayDirection.y;
                    metadata[i] = entry;
                }
            }
        }

        public JobHandle Schedule(JobHandle dependsOn = default)
        {
            EnsureCollecting();
            using (ScheduleMarker.Auto())
            {
                bool validScene = physicsScene.IsValid();
                for (int i = 0; i < Count; i++)
                {
                    var entry = metadata[i];
                    var request = entry.Request;
                    Vector3 origin = request.RayOrigin + request.RayDirection * entry.OriginRetraction;
                    float distance = request.RayDistance - entry.OriginRetraction;
                    entry.Failure = !request.IsValid ? SupportProbeFailure.InvalidRequest :
                        !validScene || !owners.ContainsKey(entry.Owner) ? SupportProbeFailure.QueryUnavailable :
                        distance <= 0f ? SupportProbeFailure.NoSurface :
                        CheckOrigin(origin, distance, request.MaxJointDistance, owners[entry.Owner]);
                    metadata[i] = entry;
                    // SupportProbeRequest describes a line. Unity documents a zero-radius sphere
                    // cast as undefined, so it cannot preserve this request's point/normal contract.
                    var parameters = new QueryParameters(entry.Failure == SupportProbeFailure.None ? layerMask : 0,
                        false, QueryTriggerInteraction.Ignore, UnityEngine.Physics.queriesHitBackfaces);
                    commands[i] = new RaycastCommand(physicsScene,
                        request.IsValid ? origin : Vector3.zero,
                        request.IsValid ? request.RayDirection : Vector3.down, parameters,
                        distance > 0f ? distance : 1f);
                }
                scheduled = true;
                handle = Count == 0 || !validScene ? dependsOn : RaycastCommand.ScheduleBatch(
                    commands.GetSubArray(0, Count), hits.GetSubArray(0, Count * MaxHits),
                    minCommandsPerJob, MaxHits, dependsOn);
                return handle;
            }
        }

        public void Complete()
        {
            ThrowIfDisposed();
            if (!scheduled) throw new InvalidOperationException("Schedule before Complete.");
            handle.Complete();
            completed = true;
        }

        public SupportProbeResult GetResult(int slot)
        {
            ThrowIfDisposed();
            if (!completed) throw new InvalidOperationException("Complete before reading results.");
            if ((uint)slot >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(slot));
            using (ParseMarker.Auto())
            {
                var entry = metadata[slot];
                if (entry.Failure != SupportProbeFailure.None) return SupportProbeResult.Rejected(entry.Failure);
                if (!owners.TryGetValue(entry.Owner, out var ignored))
                    return SupportProbeResult.Rejected(SupportProbeFailure.QueryUnavailable);
                int start = slot * MaxHits;
                int count = 0;
                // Stop at the first sentinel: later unused hits may still contain last frame's data.
                while (count < MaxHits && hits[start + count].collider != null) count++;
                if (count == MaxHits) return SupportProbeResult.Rejected(SupportProbeFailure.BufferFull);
                for (int i = 1; i < count; i++)
                {
                    var value = hits[start + i];
                    int j = i - 1;
                    while (j >= 0 && hits[start + j].distance > value.distance)
                    {
                        hits[start + j + 1] = hits[start + j];
                        j--;
                    }
                    hits[start + j + 1] = value;
                }
                for (int i = 0; i < count; i++)
                {
                    var hit = hits[start + i];
                    var collider = hit.collider;
                    if (IsIgnored(collider, ignored)) continue;
                    // Reconstruct on the query line as the legacy query does for wide boxes.
                    var point = entry.Request.RayOrigin + entry.Request.RayDirection * (hit.distance + entry.OriginRetraction);
                    return SupportProbeValidator.Evaluate(entry.Request,
                        new SupportHit(resolver.Resolve(collider), point, hit.normal));
                }
                return SupportProbeResult.Rejected(SupportProbeFailure.NoSurface);
            }
        }

        private bool IsIgnored(Collider collider, HashSet<EntityId> ignored)
            => ignored.Contains(collider.GetEntityId()) || (ignoreCollider?.Invoke(collider) ?? false);

        private SupportProbeFailure CheckOrigin(Vector3 origin, float distance, float maxJointDistance, HashSet<EntityId> ignored)
        {
            float margin = Mathf.Clamp(Mathf.Min(distance, maxJointDistance) * 1e-5f, 1e-5f, .001f);
            int count = physicsScene.OverlapSphere(origin, margin, originBuffer, layerMask, QueryTriggerInteraction.Ignore);
            if (count >= originBuffer.Length) return SupportProbeFailure.BufferFull;
            for (int i = 0; i < count; i++)
                if (originBuffer[i] != null && !IsIgnored(originBuffer[i], ignored))
                    return SupportProbeFailure.OriginObstructed;
            return SupportProbeFailure.None;
        }

        public bool TryGetFrame(ulong id, out SupportFrame frame)
        {
            frame = default;
            return !IsDisposed && resolver.TryGetFrame(id, out frame);
        }

        public void Clear()
        {
            ThrowIfDisposed();
            if (scheduled && !completed) Complete();
            Count = 0;
            scheduled = completed = false;
            handle = default;
        }

        private void Grow()
        {
            int capacity = checked(Capacity * 2);
            var nextCommands = new NativeArray<RaycastCommand>(capacity, Allocator.Persistent);
            var nextHits = new NativeArray<RaycastHit>(checked(capacity * MaxHits), Allocator.Persistent);
            commands.Dispose();
            hits.Dispose();
            commands = nextCommands;
            hits = nextHits;
            Array.Resize(ref metadata, capacity);
            if (growthLogged) return;
            growthLogged = true;
            Debug.LogWarning("UHPA surface query capacity grew. Pre-size the shared batch to avoid frame allocations.");
        }

        private void ThrowIfDisposed()
        {
            if (IsDisposed) throw new ObjectDisposedException(nameof(UHPASurfaceQueryBatch));
        }

        private void EnsureCollecting()
        {
            ThrowIfDisposed();
            if (scheduled) throw new InvalidOperationException("Clear before collecting the next batch.");
        }

        public void Dispose()
        {
            if (IsDisposed) return;
            if (scheduled) handle.Complete();
            commands.Dispose();
            hits.Dispose();
            owners.Clear();
            Array.Clear(originBuffer, 0, originBuffer.Length);
            if (ownsResolver && resolver is IDisposable disposable) disposable.Dispose();
            IsDisposed = true;
        }
    }
}
