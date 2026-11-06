using System;
using Unity.Mathematics;
using UHPA.Locomotion;

namespace UHPA.Baked
{
    /// <summary>Immutable reference body copied into jobs; no Transform or managed references.</summary>
    public readonly struct UHPABodyData
    {
        public readonly float Height;
        public readonly float MinimumLegReach;
        public readonly float3 HipsReference;
        public readonly float3 HeadReference;
        public readonly float3 RootScaleAtBind;
        public readonly quaternion HipsRotationInRoot;
        public readonly quaternion SpineRotationInRoot;
        public readonly quaternion HeadRotationInRoot;
        public readonly UHPArmClearanceData LeftArmClearance, RightArmClearance;
        public readonly UHPALimbData LeftLeg;
        public readonly UHPALimbData RightLeg;
        public readonly UHPALimbData LeftArm;
        public readonly UHPALimbData RightArm;

        internal UHPABodyData(HumanoidMeasurements measurements)
        {
            LeftArmClearance = new UHPArmClearanceData(measurements.Rig.Definition.LeftArmClearance);
            RightArmClearance = new UHPArmClearanceData(measurements.Rig.Definition.RightArmClearance);
            Height = measurements.Height;
            MinimumLegReach = measurements.MinimumLegReach;
            HipsReference = new float3(
                measurements.HipsReference.x, measurements.HipsReference.y,
                measurements.HipsReference.z);
            HeadReference = new float3(
                measurements.HeadReference.x, measurements.HeadReference.y,
                measurements.HeadReference.z);
            RootScaleAtBind = new float3(
                measurements.RootScaleAtBind.x, measurements.RootScaleAtBind.y,
                measurements.RootScaleAtBind.z);
            HipsRotationInRoot = new quaternion(
                measurements.HipsRotationInRoot.x, measurements.HipsRotationInRoot.y,
                measurements.HipsRotationInRoot.z, measurements.HipsRotationInRoot.w);
            SpineRotationInRoot = new quaternion(
                measurements.SpineRotationInRoot.x, measurements.SpineRotationInRoot.y,
                measurements.SpineRotationInRoot.z, measurements.SpineRotationInRoot.w);
            HeadRotationInRoot = new quaternion(
                measurements.HeadRotationInRoot.x, measurements.HeadRotationInRoot.y,
                measurements.HeadRotationInRoot.z, measurements.HeadRotationInRoot.w);
            LeftLeg = new UHPALimbData(measurements.LeftLeg, measurements);
            RightLeg = new UHPALimbData(measurements.RightLeg, measurements);
            LeftArm = new UHPALimbData(measurements.LeftArm, measurements);
            RightArm = new UHPALimbData(measurements.RightArm, measurements);
        }

        // Taking the body by reference avoids a copy and keeps the returned limb tied to its owner.
        public static ref readonly UHPALimbData GetLimb(in UHPABodyData body, LimbId id)
        {
            switch (id)
            {
                case LimbId.LeftLeg: return ref body.LeftLeg;
                case LimbId.RightLeg: return ref body.RightLeg;
                case LimbId.LeftArm: return ref body.LeftArm;
                case LimbId.RightArm: return ref body.RightArm;
                default: throw new ArgumentOutOfRangeException(nameof(id));
            }
        }
    }
}
