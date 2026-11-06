using Unity.Mathematics;
using UHPA.Anatomy;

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

        internal UHPABoneData(BoneRole role)
        {
            this = default;
            Role = (int)role;
        }

        internal UHPABoneData(BoneDefinition bone)
        {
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
        }
    }
}
