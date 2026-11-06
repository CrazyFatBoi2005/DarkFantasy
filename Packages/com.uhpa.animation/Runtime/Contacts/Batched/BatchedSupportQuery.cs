using System;
using System.Collections.Generic;
using UnityEngine;

namespace UHPA.Contacts.Batched
{
    /// <summary>
    /// Compatibility adapter: each Probe schedules and completes its own batch. For the fast path
    /// collect all owners' requests directly in one UHPASurfaceQueryBatch instead.
    /// Borrows the supplied batch exclusively for synchronous Probe calls; never interleave collection.
    /// </summary>
    public sealed class BatchedSupportQuery : ISupportQuery, IDisposable
    {
        private readonly UHPASurfaceQueryBatch batch;
        private readonly int owner;
        private bool disposed;

        public BatchedSupportQuery(UHPASurfaceQueryBatch batch, IReadOnlyList<Collider> selfColliders = null)
        {
            this.batch = batch ?? throw new ArgumentNullException(nameof(batch));
            owner = batch.RegisterOwner(selfColliders);
        }

        public SupportProbeResult Probe(in SupportProbeRequest request)
        {
            if (disposed || batch.IsDisposed) return SupportProbeResult.Rejected(SupportProbeFailure.QueryUnavailable);
            batch.Clear();
            int slot = batch.Add(owner, request);
            batch.Schedule();
            batch.Complete();
            var result = batch.GetResult(slot);
            batch.Clear();
            return result;
        }

        public bool TryGetFrame(ulong id, out SupportFrame frame)
        {
            frame = default;
            return !disposed && batch.TryGetFrame(id, out frame);
        }

        public void Dispose()
        {
            if (disposed) return;
            if (!batch.IsDisposed) batch.UnregisterOwner(owner);
            disposed = true;
        }
    }
}
