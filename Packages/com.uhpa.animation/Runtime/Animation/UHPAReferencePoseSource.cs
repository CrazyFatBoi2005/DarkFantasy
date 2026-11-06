using Unity.Mathematics;
using UHPA.Baked;

namespace UHPA.Animation
{
    public sealed class UHPAReferencePoseSource : IUHPAMotionSource
    {
        private readonly UHPAPoseInput reference;

        public UHPAReferencePoseSource(UHPARigData rig)
        {
            var body = rig.Body;
            reference = new UHPAPoseInput
            {
                RootRotation = quaternion.identity,
                PelvisRotation = quaternion.identity,
                SpineRotation = quaternion.identity, ChestRotation = quaternion.identity,
                NeckRotation = quaternion.identity, HeadRotation = quaternion.identity,
                ProceduralWeight = 1,
                LeftLeg = Target(body.LeftLeg, 1), RightLeg = Target(body.RightLeg, 1),
                LeftArm = Target(body.LeftArm, 0), RightArm = Target(body.RightArm, 0)
            };
        }

        public void Fill(ref UHPAPoseInput input, float deltaTime)
        {
            input = reference;
        }

        private static UHPALimbTarget Target(in UHPALimbData limb, float weight)
        {
            return new UHPALimbTarget
            {
                // ContactReference is the sole point; the solver consumes the end-bone origin.
                Position = weight > 0
                    ? limb.ContactReference - math.rotate(limb.EndRotationInRoot, limb.SupportOffsetMetres)
                    : limb.EndReference,
                Rotation = limb.EndRotationInRoot,
                BendHint = limb.BendDirectionInRoot,
                Weight = weight
            };
        }
    }
}
