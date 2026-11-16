using NUnit.Framework;
using UHPA.Baked;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Mathematics;

namespace UHPA.Tests
{
    public sealed class ObstacleKneeBendTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void AbductedReachCrossesTheOldHingeWithoutBendDirectionFlips(bool left)
        {
            using (var rig = new HumanoidTestRig())
            using (var baked = UHPARigData.Bake(HumanoidMeasurements.Capture(rig.Binding)))
            {
                var limb = left ? baked.Body.LeftLeg : baked.Body.RightLeg;
                quaternion pelvis = math.mul(quaternion.RotateY(.4f), quaternion.RotateZ(.12f));
                float3 previous = float3.zero;
                for (int k = 0; k <= 100; k++)
                {
                    float t = math.lerp(-.02f, .02f, k / 100f);
                    float3 reach = math.mul(pelvis, new float3(left ? -.3f : .3f, t, t * .6f));
                    float3 bend = GaitCycle.ObstacleKneeBend(limb, reach, pelvis);
                    Assert.That(math.all(math.isfinite(bend)), Is.True);
                    Assert.That(math.length(bend), Is.EqualTo(1f).Within(1e-5f));
                    Assert.That(math.abs(math.dot(math.normalize(reach), bend)), Is.LessThan(1e-5f));
                    if (k > 0)
                        Assert.That(math.degrees(math.acos(math.clamp(math.dot(previous, bend), -1f, 1f))), Is.LessThan(1f));
                    previous = bend;
                }
            }
        }

        [Test]
        public void TransportPreservesBindBendAndHasDeterministicAntipodalFallback()
        {
            using (var rig = new HumanoidTestRig())
            using (var baked = UHPARigData.Bake(HumanoidMeasurements.Capture(rig.Binding)))
            {
                var limb = baked.Body.LeftLeg;
                quaternion pelvis = quaternion.RotateY(.7f);
                float3 reach = limb.EndReference - limb.UpperReference;
                float3 axis = math.normalize(reach);
                float3 expected = math.mul(pelvis, math.normalize(limb.BendDirectionInRoot
                    - axis * math.dot(limb.BendDirectionInRoot, axis)));
                float3 bind = GaitCycle.ObstacleKneeBend(limb, math.mul(pelvis, reach), pelvis);
                Assert.That(math.distance(bind, expected), Is.LessThan(1e-5f));
                float3 opposite = GaitCycle.ObstacleKneeBend(limb, -reach, quaternion.identity);
                Assert.That(math.all(math.isfinite(opposite)), Is.True);
                Assert.That(math.length(opposite), Is.EqualTo(1f).Within(1e-5f));
                Assert.That(math.abs(math.dot(opposite, axis)), Is.LessThan(1e-5f));
                Assert.That(GaitCycle.ObstacleKneeBend(limb, -reach, quaternion.identity), Is.EqualTo(opposite));
            }
        }
    }
}
