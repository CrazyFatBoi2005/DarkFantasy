using NUnit.Framework;
using UHPA.Animation;
using UHPA.Anatomy;
using UHPA.Baked;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Mathematics;
using UnityEngine;

namespace UHPA.Tests
{
    public sealed class ReferenceEntryReachTests
    {
        [Test]
        public void PreplantWristStaysWithinReachOfTheReturnedBlendedShoulder()
        {
            using var rig = new HumanoidTestRig();
            // Observed mannequin arm geometry, in metres; this reproduces an unequal-segment arm
            // whose minimum folded span the old world-displacement entry crossed.
            foreach (bool left in new[] { true, false })
            {
                float side = left ? -1f : 1f;
                Set(left ? BoneRole.LeftUpperArm : BoneRole.RightUpperArm, new Vector3(side * .31f, 1.49f, 0));
                Set(left ? BoneRole.LeftLowerArm : BoneRole.RightLowerArm, new Vector3(side * .58f, 1.22f, .015f));
                Set(left ? BoneRole.LeftHand : BoneRole.RightHand, new Vector3(side * .8f, 1f, .035f));
            }
            void Set(BoneRole role, Vector3 point)
                => rig.Binding[role].position = rig.Root.transform.position + rig.Root.transform.rotation * point;

            using var baked = UHPARigData.Bake(HumanoidMeasurements.Capture(rig.Binding));
            var body = baked.Body;
            var settings = UHPAGaitSettings.Default;
            var source = new UHPAGaitMotionSource(baked, settings);
            const float dt = .008342f; // Actual HOLD BVH frame interval.
            var input = new UHPAGaitInput
            {
                RootRotation = quaternion.identity, GroundNormal = new float3(0, 1, 0),
                SupportRotation = quaternion.identity, SupportDeltaRotation = quaternion.identity,
                Grounded = 1, HasGroundedSample = 1, DeltaTime = dt
            };
            var pose = new UHPAPoseInput();
            for (int i = 0; i < 30; i++)
            {
                source.SetInput(input);
                source.Fill(ref pose, dt);
            }
            float height = MantleReference.HighHeightOverLeg * body.MinimumLegReach;
            float capsule = .15f * body.Height;
            float face = capsule + .05f * body.MinimumLegReach;
            var query = new UHPAMantleQueryInput
            {
                RootRotation = quaternion.identity, Grounded = 1, CapsuleRadius = capsule
            };
            var edge = new float3(0, height, face);
            var result = new UHPAMantleResult
            {
                Allowed = 1, Class = UHPAMantleClass.PullPress, Height = height,
                EdgePoint = edge, Into = new float3(0, 0, 1), Right = new float3(1, 0, 0),
                TopNormal = new float3(0, 1, 0), FaceNormal = new float3(0, 0, -1),
                LeftPalm = edge + new float3(-UHPAMantleQuery.HandSpreadFraction * body.Height, 0, UHPAMantleQuery.HalfPalm(body)),
                RightPalm = edge + new float3(UHPAMantleQuery.HandSpreadFraction * body.Height, 0, UHPAMantleQuery.HalfPalm(body))
            };
            Assert.That(MantleCycle.TryPlan(result, body, settings, query, out var plan), Is.True);
            int samples = (int)math.ceil(plan.Times.HandPlant * plan.Duration / dt);
            int blendedFrames = 0;
            var previousWrists = new[] { WorldWrist(body, pose, true), WorldWrist(body, pose, false) };
            // The previous I15 750–1140 audit window measured .0470093822 L per 60 Hz hand step.
            // Reuse the physical oracle's explicit threefold retarget allowance at this sample interval.
            float maximumHandStep = 3f * .047009382209f * 60f * dt * body.MinimumLegReach;
            for (int frame = 0; frame < samples; frame++)
            {
                float time = plan.Times.HandPlant * frame / samples;
                MantleCycle.SampleRoot(plan, time, out input.RootPosition, out input.RootRotation);
                input.Mantle = new UHPAMantleCommand { Active = 1, Time = time, Plan = plan };
                source.SetInput(input);
                source.Fill(ref pose, dt);
                Assert.That(pose.IsFinite, Is.True);
                if (time > 0f) blendedFrames++;
                foreach (bool left in new[] { true, false })
                {
                    var arm = left ? body.LeftArm : body.RightArm;
                    var target = left ? pose.LeftArm : pose.RightArm;
                    // Independently reconstruct the evaluated shoulder from the actual returned packet,
                    // as the animation job applies pelvis, spine, then chest offsets to the bind chain.
                    float3 shoulder = Shoulder(body, pose, arm);
                    float span = math.length(target.PositionRelativeToUpper != 0 ? target.Position : target.Position - shoulder);
                    float a = arm.UpperLength, b = arm.LowerLength;
                    float minimum = math.sqrt(math.max(0f, a*a + b*b + 2f*a*b*math.cos(arm.FlexionLimitsRadians.y)));
                    float maximum = math.sqrt(math.max(0f, a*a + b*b + 2f*a*b*math.cos(arm.FlexionLimitsRadians.x)));
                    float tolerance = 1e-5f * arm.Reach;
                    Assert.That(span, Is.GreaterThanOrEqualTo(minimum - tolerance),
                        $"{(left ? "left" : "right")} wrist collapsed inside the actual shoulder minimum at t={time:F4}");
                    Assert.That(span, Is.LessThanOrEqualTo(maximum + tolerance),
                        $"{(left ? "left" : "right")} wrist exceeded the actual shoulder reach at t={time:F4}");
                    int side = left ? 0 : 1;
                    float3 worldWrist = WorldWrist(body, pose, left);
                    Assert.That(math.distance(worldWrist, previousWrists[side]), Is.LessThanOrEqualTo(maximumHandStep),
                        $"{(left ? "left" : "right")} entry wrist exceeded the source-derived speed allowance at t={time:F4}");
                    previousWrists[side] = worldWrist;
                }
            }
            Assert.That(blendedFrames, Is.GreaterThan(1), "the regression must sample the entry blend before plant");
        }

        private static float3 Shoulder(in UHPABodyData body, in UHPAPoseInput pose, in UHPALimbData arm)
        {
            quaternion spine = math.mul(UHPAPoseInput.RotationOffset(pose.SpineRotation), pose.PelvisRotation);
            quaternion chest = math.mul(UHPAPoseInput.RotationOffset(pose.ChestRotation), spine);
            return body.HipsReference + pose.PelvisOffset
                + math.rotate(pose.PelvisRotation, body.SpineReference - body.HipsReference)
                + math.rotate(spine, body.ChestReference - body.SpineReference)
                + math.rotate(chest, arm.UpperReference - body.ChestReference);
        }

        private static float3 WorldWrist(in UHPABodyData body, in UHPAPoseInput pose, bool left)
        {
            var arm = left ? body.LeftArm : body.RightArm;
            var target = left ? pose.LeftArm : pose.RightArm;
            float3 rootPosition = target.PositionRelativeToUpper != 0 ? Shoulder(body, pose, arm) + target.Position : target.Position;
            return pose.RootPosition + math.rotate(pose.RootRotation, rootPosition);
        }
    }
}
