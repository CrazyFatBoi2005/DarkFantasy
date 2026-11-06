using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace UHPA.Playground
{
    /// <summary>Lab-only global clock lease. The portable package never changes project time settings.</summary>
    public sealed class LabPhysicsClock : IDisposable
    {
        public const float ValidatedMaximumStep = .001f;
        private static readonly Dictionary<int, float> leases = new Dictionary<int, float>();
        private static int sequence;
        private static float original, applied;
        private readonly int id;
        private bool disposed;
        private LabPhysicsClock(float maximumStep)
        {
            if (leases.Count == 0 || !Mathf.Approximately(Time.fixedDeltaTime, applied))
                original = Time.fixedDeltaTime;
            id = ++sequence;
            leases.Add(id, maximumStep);
            applied = Mathf.Min(original, leases.Values.Min());
            Time.fixedDeltaTime = applied;
            applied = Time.fixedDeltaTime; // Unity may quantize the requested float; track the value actually applied.
        }
        public static LabPhysicsClock Acquire(float maximumStep = ValidatedMaximumStep)
        {
            if (maximumStep <= 0 || float.IsNaN(maximumStep) || float.IsInfinity(maximumStep))
                throw new ArgumentOutOfRangeException(nameof(maximumStep));
            return new LabPhysicsClock(maximumStep);
        }
        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            bool stillOwned = Mathf.Approximately(Time.fixedDeltaTime, applied);
            leases.Remove(id);
            if (!stillOwned)
                return; // Preserve a deliberate external clock change.
            applied = leases.Count == 0 ? original : Mathf.Min(original, leases.Values.Min());
            Time.fixedDeltaTime = applied;
            applied = Time.fixedDeltaTime; // Unity may quantize the requested float; track the value actually applied.
        }
    }
}
