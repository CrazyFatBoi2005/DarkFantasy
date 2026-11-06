using Unity.Mathematics;
using UHPA.Anatomy;
using UHPA.Locomotion;
using UnityEngine;

namespace UHPA.Baked
{
    /// <summary>Profile-local calibration. Missing optional roles have Present == 0.</summary>
    public readonly struct UHPABoneData
    {
        public readonly byte Present;
        public readonly int Role;
        public readonly float3 RestLocalPosition;
        public readonly float3 PrimaryAxis;
        public readonly float3 BendAxis;
        public readonly float3 SupportOffsetLocal;
        public readonly quaternion RestLocalRotation;
        public readonly float2 FlexionLimitsRadians;
        public readonly float4 PhysicsSphere;
        public readonly float3 SoleHeel;
        public readonly float3 SoleToe;
        public readonly float3 SoleInner;
        public readonly float3 SoleOuter;
        public readonly byte HasSole;
        // Metric offsets from the calibrated contact, preserving nonuniform import scale at bake time.
        public readonly float3 SoleHeelOffsetInRoot;
        public readonly float3 SoleToeOffsetInRoot;

        internal UHPABoneData(BoneRole role)
        {
            this = default;
            Role = (int)role;
        }

        internal UHPABoneData(BoneDefinition bone, HumanoidMeasurements measurements)
        {
            this = default;
            Present = 1;
            Role = (int)bone.Role;
            RestLocalPosition = new float3(bone.RestPosition.x, bone.RestPosition.y, bone.RestPosition.z);
            PrimaryAxis = new float3(bone.PrimaryAxis.x, bone.PrimaryAxis.y, bone.PrimaryAxis.z);
            BendAxis = new float3(bone.BendAxis.x, bone.BendAxis.y, bone.BendAxis.z);
            SupportOffsetLocal = new float3(bone.SupportOffset.x, bone.SupportOffset.y, bone.SupportOffset.z);
            RestLocalRotation = new quaternion(
                bone.RestRotation.x, bone.RestRotation.y,
                bone.RestRotation.z, bone.RestRotation.w);
            FlexionLimitsRadians = math.radians(new float2(bone.FlexionLimits.x, bone.FlexionLimits.y));
            PhysicsSphere = new float4(
                bone.PhysicsCenter.x, bone.PhysicsCenter.y,
                bone.PhysicsCenter.z, bone.PhysicsRadius);
            bool foot = bone.Role == BoneRole.LeftFoot || bone.Role == BoneRole.RightFoot;
            if (!foot)
                return;
            var points = bone.SolePoints;
            if (points.Count == 4)
            {
                SoleHeel = ToFloat3(points[0]);
                SoleToe = ToFloat3(points[1]);
                SoleInner = ToFloat3(points[2]);
                SoleOuter = ToFloat3(points[3]);
                var soleJoint = measurements.Rig[bone.Role];
                var inverseRoot = Quaternion.Inverse(measurements.Rig.Root.rotation);
                SoleHeelOffsetInRoot = ToFloat3(inverseRoot * soleJoint.TransformVector(points[0] - bone.SupportOffset));
                SoleToeOffsetInRoot = ToFloat3(inverseRoot * soleJoint.TransformVector(points[1] - bone.SupportOffset));
                HasSole = 1;
                return;
            }

            // Approximate an uncalibrated sole at contact height. TransformVector's inverse
            // keeps the 0.15H length in world metres even for rotated/scaled import bones.
            // HasSole stays zero: these pivots must not be mistaken for mesh calibration.
            var joint = measurements.Rig[bone.Role];
            float length = .15f * measurements.Height;
            var forward = joint.InverseTransformVector(measurements.Rig.Root.forward * length);
            var lateral = joint.InverseTransformVector(measurements.Rig.Root.right * length);
            float medialSign = bone.Role == BoneRole.LeftFoot ? 1f : -1f;
            SoleHeel = ToFloat3(bone.SupportOffset - .5f * forward);
            SoleToe = ToFloat3(bone.SupportOffset + .5f * forward);
            SoleInner = ToFloat3(bone.SupportOffset + medialSign * .25f * lateral);
            SoleOuter = ToFloat3(bone.SupportOffset - medialSign * .25f * lateral);
        }
        private static float3 ToFloat3(Vector3 point) => new float3(point.x, point.y, point.z);
    }
}
