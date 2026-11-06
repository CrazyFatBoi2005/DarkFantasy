using System;
using Unity.Collections;
using Unity.Mathematics;

namespace UHPA.Baked
{
    /// <summary>
    /// Owns instance state only. Jobs read Rig.Body/Rig.Bones read-only and update this body's state.
    /// Complete jobs before disposing; the caller must separately release its registry lease.
    /// </summary>
    public sealed class UHPABodyRuntime : IDisposable
    {
        private NativeArray<UHPALimbState> limbs;

        /// <summary>Borrowed calibration; this container never disposes or releases it.</summary>
        public UHPARigData Rig { get; }
        /// <summary>Mutable pelvis, gait and diagnostic state for this instance.</summary>
        public UHPABodyState State;
        /// <summary>Owned contact states in LimbId order, independent of every other instance.</summary>
        public NativeArray<UHPALimbState> Limbs => limbs;

        public UHPABodyRuntime(UHPARigData rig)
        {
            if (rig == null)
                throw new ArgumentNullException(nameof(rig));
            if (!rig.IsCreated)
                throw new ObjectDisposedException(nameof(rig));
            Rig = rig;
            State = new UHPABodyState { PelvisRotationOffset = quaternion.identity };
            limbs = new NativeArray<UHPALimbState>(4, Allocator.Persistent,
                NativeArrayOptions.ClearMemory);
        }

        public void Dispose()
        {
            if (!limbs.IsCreated)
                return;
            limbs.Dispose();
            limbs = default;
        }
    }
}
