using System;
using UHPA.Anatomy;
using UHPA.Locomotion;
using Unity.Collections;

namespace UHPA.Baked
{
    /// <summary>
    /// Shared calibration snapshot. Jobs copy Body and read Bones with [ReadOnly].
    /// The native array is exposed for job scheduling only: callers must not write or dispose it.
    /// Complete every reader before releasing or disposing this snapshot.
    /// </summary>
    public sealed class UHPARigData : IDisposable
    {
        private NativeArray<UHPABoneData> bones;

        public UHPABodyData Body { get; }
        public NativeArray<UHPABoneData> Bones => bones;
        public RigDefinition Definition { get; }
        public int Revision { get; }
        public string Fingerprint { get; }
        public bool IsCreated => bones.IsCreated;

        private UHPARigData(HumanoidMeasurements measurements)
        {
            Definition = measurements.Rig.Definition;
            Revision = Definition.Revision;
            Fingerprint = Definition.Fingerprint;
            Body = new UHPABodyData(measurements);
            bones = new NativeArray<UHPABoneData>(Enum.GetValues(typeof(BoneRole)).Length,
                Allocator.Persistent, NativeArrayOptions.ClearMemory);
            try
            {
                for (int i = 0; i < bones.Length; i++)
                    bones[i] = new UHPABoneData((BoneRole)i);
                foreach (var bone in Definition.Bones)
                    bones[(int)bone.Role] = new UHPABoneData(bone, measurements);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        /// <summary>Bake once from the existing capture path; no independent anatomy inference.</summary>
        public static UHPARigData Bake(HumanoidMeasurements measurements)
        {
            if (measurements == null)
                throw new ArgumentNullException(nameof(measurements));
            return new UHPARigData(measurements);
        }

        public void Dispose()
        {
            if (!bones.IsCreated)
                return;
            bones.Dispose();
            bones = default;
        }
    }
}
