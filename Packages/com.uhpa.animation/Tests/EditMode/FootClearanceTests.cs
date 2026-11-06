using System.Linq;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Baked;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Mathematics;
using UnityEngine;

namespace UHPA.Tests
{
    public sealed class FootClearanceTests
    {
        [TestCase(.01f)]
        [TestCase(1f)]
        [TestCase(2.5f)]
        public void AllFourBakedOffsetsPreserveBoneLocalGeometryAtBindScale(float scale)
        {
            using (var fixture = new HumanoidTestRig(scale))
            {
                var points = Points();
                fixture.Definition.Configure(fixture.Definition.Bones.Select(bone =>
                    bone.Role == BoneRole.LeftFoot || bone.Role == BoneRole.RightFoot ? bone.WithSolePoints(points) : bone.Copy()), "sole-envelope");
                using (var data = UHPARigData.Bake(HumanoidMeasurements.Capture(fixture.Binding)))
                    foreach (bool left in new[] { true, false })
                    {
                        var role = left ? BoneRole.LeftFoot : BoneRole.RightFoot;
                        var limb = left ? data.Body.LeftLeg : data.Body.RightLeg;
                        Assert.That(limb.SolePointsPresent, Is.EqualTo(1));
                        for (int i = 0; i < points.Length; i++)
                        {
                            var expected = Quaternion.Inverse(fixture.Root.transform.rotation)
                                * fixture.Binding[role].TransformVector(points[i]);
                            Assert.That(math.distance(FootClearance.SoleOffset(limb, .2f, i), (float3)expected), Is.LessThan(1e-5f));
                        }
                    }
            }
        }

        [TestCase(-35f)]
        [TestCase(0f)]
        [TestCase(35f)]
        public void LiftKeepsEveryRotatedSolePointAboveItsSlopedPlaneAndPreservesTangentialAnchor(float rollDegrees)
        {
            using (var fixture = new HumanoidTestRig())
            using (var data = UHPARigData.Bake(HumanoidMeasurements.Capture(fixture.Binding)))
            {
                var limb = data.Body.LeftLeg;
                float3 normal = math.normalize(new float3(.1f, 1, .4f));
                float3 plane = new float3(3, 2, -7);
                quaternion rotation = math.mul(quaternion.EulerXYZ(.2f, -.3f, math.radians(rollDegrees)), limb.EndRotationInRoot);
                float3 ankle = plane - normal * .3f;
                const float clearance = .005f;
                float3 lifted = FootClearance.Lift(ankle, rotation, limb, .2f, plane, normal, clearance);
                for (int i = 0; i < 4; i++)
                {
                    float3 point = lifted + math.mul(math.mul(rotation, math.inverse(limb.EndRotationInRoot)),
                        FootClearance.SoleOffset(limb, .2f, i));
                    Assert.That(math.dot(point - plane, normal), Is.GreaterThanOrEqualTo(clearance - 1e-6f));
                }
                Assert.That(FootClearance.MinimumHeight(lifted, rotation, limb, .2f, plane, normal),
                    Is.EqualTo(clearance).Within(1e-6f));
                float3 shift = lifted - ankle;
                Assert.That(math.length(shift - normal * math.dot(shift, normal)), Is.LessThan(1e-6f));
                float3 alreadyClear = lifted + normal * .1f;
                Assert.That(math.distance(FootClearance.Lift(alreadyClear, rotation, limb, .2f, plane, normal, clearance),
                    alreadyClear), Is.LessThan(1e-7f));
            }
        }

        [Test]
        public void UnbakedFallbackHasTheExistingRectangularFootprint()
        {
            var limb = default(UHPALimbData);
            var expected = new[] { new float3(0, 0, -.1f), new float3(0, 0, .1f),
                new float3(.05f, 0, 0), new float3(-.05f, 0, 0) };
            for (int point = 0; point < 4; point++)
                Assert.That(math.distance(FootClearance.SoleOffset(limb, .2f, point), expected[point]), Is.LessThan(1e-7f));
        }

        [Test]
        public void CrossingTheSolePlaneIntroducesNoPositionJump()
        {
            using (var fixture = new HumanoidTestRig())
            using (var data = UHPARigData.Bake(HumanoidMeasurements.Capture(fixture.Binding)))
            {
                var limb = data.Body.RightLeg;
                float3 normal = math.normalize(new float3(0, 1, .2f));
                quaternion rotation = math.mul(quaternion.RotateX(.3f), limb.EndRotationInRoot);
                float3 previous = default;
                const float step = .001f;
                for (int i = 0; i <= 600; i++)
                {
                    float3 ankle = normal * (-.3f + i * step);
                    float3 lifted = FootClearance.Lift(ankle, rotation, limb, .2f, float3.zero, normal, 0);
                    Assert.That(math.all(math.isfinite(lifted)), Is.True);
                    if (i > 0) Assert.That(math.distance(previous, lifted), Is.LessThanOrEqualTo(step + 1e-6f));
                    previous = lifted;
                }
            }
        }

        [Test]
        public void PlantedPivotFollowsTheEvaluatedRollSignThroughWalkRunAndStop()
        {
            using (var fixture = new HumanoidTestRig())
            using (var data = UHPARigData.Bake(HumanoidMeasurements.Capture(fixture.Binding)))
            {
                var body = data.Body;
                var settings = UHPAGaitSettings.Default;
                // Exaggerated slew lag makes requested-phase/actual-angle mismatches observable.
                settings.RollRateDegrees = 90;
                var input = new UHPAGaitInput
                {
                    RootRotation = quaternion.identity, GroundNormal = new float3(0, 1, 0),
                    SupportRotation = quaternion.identity, SupportDeltaRotation = quaternion.identity,
                    DeltaTime = 1f / 60f, HasGroundedSample = 1, Grounded = 1
                };
                var state = new UHPAGaitState();
                int heelSamples = 0, toeSamples = 0;
                for (int frame = 0; frame < 900; frame++)
                {
                    bool run = frame >= 300 && frame < 600;
                    float speed = frame >= 600 ? 0 : math.sqrt((run ? .8f : .2f) * settings.Gravity * body.MinimumLegReach);
                    input.ActualVelocity = new float3(0, 0, speed);
                    input.RootPosition += input.ActualVelocity * input.DeltaTime;
                    input.Running = run ? (byte)1 : (byte)0;
                    GaitCycle.Step(ref state, body, settings, input, out _);
                    foreach (var foot in new[] { state.LeftFoot, state.RightFoot })
                    {
                        if (foot.Planted == 0) continue;
                        var expected = foot.RollRadians > 1e-7f ? UHPAFootPivot.Heel
                            : foot.RollRadians < -1e-7f ? UHPAFootPivot.Toe : UHPAFootPivot.Ankle;
                        Assert.That(foot.Pivot, Is.EqualTo(expected), "frame=" + frame + " roll=" + foot.RollRadians);
                        if (expected == UHPAFootPivot.Heel) heelSamples++;
                        if (expected == UHPAFootPivot.Toe) toeSamples++;
                    }
                }
                Assert.That(heelSamples, Is.GreaterThan(10));
                Assert.That(toeSamples, Is.GreaterThan(10));
                Assert.That(state.Mode, Is.EqualTo(UHPAGaitMode.Idle));
            }
        }

        private static Vector3[] Points() => new[]
        {
            new Vector3(0, -.1f, -.14f), new Vector3(0, -.1f, .13f),
            new Vector3(.06f, -.1f, .09f), new Vector3(-.05f, -.1f, .08f)
        };
    }
}
