using Unity.Mathematics;
using UHPA.Locomotion;
using UHPA.Anatomy;
using UnityEngine;

namespace UHPA.Baked
{
    /// <summary>Metric limb measurements; reference points use the root rotation frame, without imported scale.</summary>
    public readonly struct UHPALimbData
    {
        public readonly int UpperRole;
        public readonly int MiddleRole;
        public readonly int EndRole;
        public readonly float UpperLength;
        public readonly float LowerLength;
        public readonly float Reach;
        // Metric depth of the knee/shin material point; profile calibration wins over the reach fallback.
        public readonly float MiddleContactDepth;
        public readonly float3 UpperReference;
        public readonly float3 MiddleReference;
        public readonly float3 EndReference;
        public readonly float3 ContactReference;
        public readonly float3 SupportOffsetMetres;
        public readonly float3 UpperAxisLocal;
        public readonly float3 LowerAxisLocal;
        public readonly float3 BendDirectionInRoot;
        public readonly quaternion UpperRotationInRoot;
        public readonly quaternion MiddleRotationInRoot;
        public readonly quaternion EndRotationInRoot;
        public readonly quaternion EndRotationRelativeToMiddle;
        public readonly float2 FlexionLimitsRadians;
        // Anatomical directions inferred once from the reference A/T pose, in hand-local rotation space.
        public readonly float3 PalmNormalLocal, PalmThumbAxisLocal, PalmInnerAxisLocal;

        public readonly byte SolePointsPresent;
        public readonly float3 SoleHeelOffsetInRoot, SoleToeOffsetInRoot, SoleInnerOffsetInRoot, SoleOuterOffsetInRoot;

        internal UHPALimbData(LimbAnatomy limb, HumanoidMeasurements measurements = null)
        {
            this = default;
            UpperRole = (int)limb.UpperRole;
            MiddleRole = (int)limb.MiddleRole;
            EndRole = (int)limb.EndRole;
            UpperLength = limb.UpperLength;
            LowerLength = limb.LowerLength;
            Reach = limb.Reach;
            MiddleContactDepth = .025f * limb.Reach;
            if (measurements != null)
            {
                foreach (var mapping in measurements.Rig.Definition.Bones)
                {
                    if (mapping.Role != limb.MiddleRole) continue;
                    var middleJoint = measurements.Rig[limb.MiddleRole];
                    float offsetDepth = middleJoint.TransformVector(mapping.SupportOffset).magnitude;
                    float radius = mapping.PhysicsRadius * math.cmax(math.abs((float3)middleJoint.lossyScale));
                    if (math.max(offsetDepth, radius) > 0f) MiddleContactDepth = math.max(offsetDepth, radius);
                    break;
                }
            }
            UpperReference = new float3(limb.UpperReference.x, limb.UpperReference.y, limb.UpperReference.z);
            MiddleReference = new float3(limb.MiddleReference.x, limb.MiddleReference.y, limb.MiddleReference.z);
            EndReference = new float3(limb.EndReference.x, limb.EndReference.y, limb.EndReference.z);
            ContactReference = new float3(limb.ContactReference.x, limb.ContactReference.y, limb.ContactReference.z);
            SupportOffsetMetres = new float3(
                limb.SupportOffsetMetres.x, limb.SupportOffsetMetres.y,
                limb.SupportOffsetMetres.z);
            UpperAxisLocal = new float3(limb.UpperAxis.x, limb.UpperAxis.y, limb.UpperAxis.z);
            LowerAxisLocal = new float3(limb.LowerAxis.x, limb.LowerAxis.y, limb.LowerAxis.z);
            BendDirectionInRoot = new float3(limb.BendDirection.x, limb.BendDirection.y, limb.BendDirection.z);
            UpperRotationInRoot = new quaternion(
                limb.UpperRotationInRoot.x, limb.UpperRotationInRoot.y,
                limb.UpperRotationInRoot.z, limb.UpperRotationInRoot.w);
            MiddleRotationInRoot = new quaternion(
                limb.MiddleRotationInRoot.x, limb.MiddleRotationInRoot.y,
                limb.MiddleRotationInRoot.z, limb.MiddleRotationInRoot.w);
            EndRotationInRoot = new quaternion(
                limb.EndRotationInRoot.x, limb.EndRotationInRoot.y,
                limb.EndRotationInRoot.z, limb.EndRotationInRoot.w);
            EndRotationRelativeToMiddle = new quaternion(
                limb.EndRotationRelativeToMiddle.x, limb.EndRotationRelativeToMiddle.y,
                limb.EndRotationRelativeToMiddle.z, limb.EndRotationRelativeToMiddle.w);
            FlexionLimitsRadians = math.radians(new float2(limb.FlexionLimits.x, limb.FlexionLimits.y));
            if (limb.EndRole == BoneRole.LeftHand || limb.EndRole == BoneRole.RightHand)
            {
                float side = limb.EndRole == BoneRole.LeftHand ? -1f : 1f;
                float3 medial = new float3(-side,0,0);
                float3 forearm = math.normalizesafe(EndReference-MiddleReference,new float3(side,0,0));
                float3 down = new float3(0,-1,0);
                float3 normal = down-forearm*math.dot(down,forearm);
                if (math.lengthsq(normal) < 1e-6f)
                    normal = medial-forearm*math.dot(medial,forearm);
                normal = math.normalizesafe(normal,new float3(0,0,1));
                // A-pose palms face down/medially; reject the opposite normal using the anatomical inner axis.
                if (math.dot(normal,medial) < -1e-5f) normal = -normal;
                quaternion inverseHand = math.inverse(EndRotationInRoot);
                PalmNormalLocal = math.rotate(inverseHand,normal);
                PalmThumbAxisLocal = math.rotate(inverseHand,side*math.normalizesafe(math.cross(normal,forearm)));
                PalmInnerAxisLocal = math.rotate(inverseHand,medial);
            }
            if (measurements != null && (limb.EndRole == BoneRole.LeftFoot || limb.EndRole == BoneRole.RightFoot))
            {
                foreach (var mapping in measurements.Rig.Definition.Bones)
                {
                    if (mapping.Role != limb.EndRole) continue;
                    var sole = new UHPABoneData(mapping, measurements);
                    var joint = measurements.Rig[limb.EndRole];
                    var inverseRoot = Quaternion.Inverse(measurements.Rig.Root.rotation);
                    float3 Offset(float3 local) => (float3)(inverseRoot * joint.TransformVector((Vector3)local));
                    SoleHeelOffsetInRoot = Offset(sole.SoleHeel);
                    SoleToeOffsetInRoot = Offset(sole.SoleToe);
                    SoleInnerOffsetInRoot = Offset(sole.SoleInner);
                    SoleOuterOffsetInRoot = Offset(sole.SoleOuter);
                    SolePointsPresent = 1;
                    break;
                }
            }
        }
    }
}
