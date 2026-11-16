using System;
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
    public sealed class VaultGeometryTests
    {
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void CapsuleSeparatingBoundsKeepSmallIntrusionsOnEveryWallFace(int side)
        {
            var obstacle = new UHPAVaultObstacle
            {
                EdgePoint = new float3(0, 1, 3), Into = new float3(0, 0, 1),
                Right = new float3(1, 0, 0), FloorHeight = 0, Depth = .2f
            };
            var a = new float3(0, .4f, 3.1f);
            var b = new float3(0, .6f, 3.1f);
            float3 inward;
            if (side < 2)
            {
                a.z = b.z = side == 0 ? 3f - .11f : 3.2f + .11f;
                inward = new float3(0, 0, side == 0 ? .02f : -.02f);
            }
            else
            {
                a.z = 3.05f; b.z = 3.15f;
                a.y = b.y = side == 2 ? -.11f : 1.11f;
                inward = new float3(0, side == 2 ? .02f : -.02f, 0);
            }
            Assert.That(VaultCycle.Penetration(obstacle, a, b, .1f), Is.Zero);
            Assert.That(VaultCycle.Penetration(obstacle, a, b, .05f, .1f), Is.Zero);
            Assert.That(VaultCycle.Penetration(obstacle, a + inward, b + inward, .1f), Is.EqualTo(.01f).Within(1e-6f));
            Assert.That(VaultCycle.Penetration(obstacle, a + inward, b + inward, .05f, .1f), Is.EqualTo(.01f).Within(1e-6f));
        }

        [TestCase(1f, .85f, 2f, .2f)]
        [TestCase(1f, 1.2f, 3f, .3f)]
        [TestCase(.5f, .5f, 1f, .15f)]
        public void LoadingJoinsCapturedHeightToBallisticLaunchWithoutVelocityOrAccelerationSteps(
            float start, float launch, float speed, float duration)
        {
            const float gravity = 9.81f;
            float Height(float t) => VaultCycle.LoadingHeight(start, launch, speed, gravity, duration, t);
            Assert.That(Height(0f), Is.EqualTo(start).Within(1e-6f));
            Assert.That(Height(duration), Is.EqualTo(launch).Within(2e-6f));
            Assert.That(Height(-duration), Is.EqualTo(start).Within(1e-6f));
            Assert.That(Height(2f * duration), Is.EqualTo(launch).Within(2e-6f));

            // One-sided six-point stencils are exact for a quintic in exact arithmetic. They test the
            // join contract without duplicating the production polynomial or differentiating its code.
            double step = duration / 20d;
            Assert.That(EndpointVelocity(Height, 0d, step), Is.EqualTo(0d).Within(.005d));
            Assert.That(EndpointVelocity(Height, duration, -step), Is.EqualTo(speed).Within(.005d));
            Assert.That(EndpointAcceleration(Height, 0d, step), Is.EqualTo(0d).Within(.1d));
            Assert.That(EndpointAcceleration(Height, duration, -step), Is.EqualTo(-gravity).Within(.1d));
        }

        [TestCase(1f, .85f, 2f, 9.81f, .2f)]
        [TestCase(1f, 1.2f, 3f, 9.81f, .3f)]
        [TestCase(.5f, .5f, 1f, 9.81f, .15f)]
        public void LoadingAccelerationBudgetMatchesTheNumericallyObservedMaximum(
            float start, float launch, float speed, float gravity, float duration)
        {
            float Height(float t) => VaultCycle.LoadingHeight(start, launch, speed, gravity, duration, t);
            double step = duration / 40d;
            double observed = Math.Max(Math.Abs(EndpointAcceleration(Height, 0d, step)),
                Math.Abs(EndpointAcceleration(Height, duration, -step)));
            for (int sample = 0; sample <= 256; sample++)
            {
                double t = 2d * step + (duration - 4d * step) * sample / 256d;
                // Five-point central second derivative; also exact through polynomial degree five.
                double acceleration = (-Height((float)(t + 2d * step)) + 16d * Height((float)(t + step))
                    - 30d * Height((float)t) + 16d * Height((float)(t - step))
                    - Height((float)(t - 2d * step))) / (12d * step * step);
                observed = Math.Max(observed, Math.Abs(acceleration));
            }
            float bound = VaultCycle.LoadingPeakAcceleration(start, launch, speed, gravity, duration);
            Assert.That(bound, Is.EqualTo(observed).Within(Math.Max(.1d, observed * .005d)),
                "planner's acceleration budget must describe the trajectory it actually evaluates");
        }

        [Test]
        public void LoadingAccelerationFindsAnInteriorMaximumWhenTheCubicTermVanishes()
        {
            // Boundary data for y = 5t^3 - 3t^4: y(1)=2, y'(1)=3, y''(1)=-6.
            // Its acceleration 30t - 36t² peaks at t=5/12, with value 25/4 > |-6|.
            Assert.That(VaultCycle.LoadingPeakAcceleration(0f, 2f, 3f, 6f, 1f),
                Is.EqualTo(6.25f).Within(1e-5f));
            Assert.That(VaultCycle.LoadingPeakAcceleration(0f, 0f, 0f, 0f, 1f), Is.Zero);
        }

        [TestCase(.24f)]
        [TestCase(.48f)]
        public void TuckAdaptsToMeasuredSolesAndKeepsThemAboveThePelvisEnvelope(float soleLength)
        {
            using (var rig = new HumanoidTestRig())
            {
                CalibrateSoles(rig, soleLength);
                using (var baked = UHPARigData.Bake(HumanoidMeasurements.Capture(rig.Binding)))
                {
                    var body = baked.Body;
                    var settings = UHPAGaitSettings.Default;
                    float3 tuck = VaultCycle.TuckOffset(body, settings);
                    Assert.That(math.all(math.isfinite(tuck)), Is.True);
                    Assert.That(math.length(tuck), Is.LessThanOrEqualTo(body.MinimumLegReach + 1e-6f));
                    Assert.That(tuck.x, Is.GreaterThanOrEqualTo(settings.VaultTuckSideFraction * body.MinimumLegReach));
                    var pelvis = math.mul(quaternion.RotateY(math.radians(settings.VaultPelvisYawDegrees)),
                        quaternion.RotateZ(math.radians(settings.VaultPelvisRollDegrees)));
                    var foot = pelvis;
                    foreach (var leg in new[] { body.LeftLeg, body.RightLeg })
                    {
                        float3 ankle = math.mul(pelvis, leg.UpperReference - body.HipsReference + tuck);
                        for (int point = 0; point < 4; point++)
                        {
                            float bottom = (ankle + math.mul(foot, FootClearance.SoleOffset(leg,
                                settings.FootLengthHeightFraction * body.Height, point))).y;
                            Assert.That(bottom, Is.GreaterThanOrEqualTo(-settings.VaultPelvisRadiusFraction * body.Height - 1e-5f),
                                $"measured sole point {point} lies below the pelvis clearance envelope");
                        }
                    }
                }
            }
        }

        [TestCase(0f)]
        [TestCase(45f)]
        public void OversizedSolesCannotProduceAnUnreachableTuck(float roll)
        {
            using (var rig = new HumanoidTestRig())
            {
                CalibrateSoles(rig, 2f);
                using (var baked = UHPARigData.Bake(HumanoidMeasurements.Capture(rig.Binding)))
                {
                    var settings = UHPAGaitSettings.Default;
                    settings.VaultPelvisRollDegrees = roll;
                    float3 tuck = VaultCycle.TuckOffset(baked.Body, settings);
                    Assert.That(math.all(math.isfinite(tuck)), Is.True);
                    Assert.That(math.length(tuck), Is.LessThanOrEqualTo(baked.Body.MinimumLegReach + 1e-6f));
                    Assert.That(math.all(math.isfinite(VaultCycle.TuckDepthBounds(baked.Body, settings))), Is.True);
                }
            }
        }

        [TestCase(.3f)]
        [TestCase(.595f)]
        public void LateFullFoldJoinsContinuouslyAndReturnsToNeutralAtTouchdown(float crossStart)
        {
            // Both clearance and support finish before full fold. The second case also catches
            // the former touchdown-minus-0.01 cap placing release before the fold endpoint.
            var state = new UHPAVaultState
            {
                ToeOff = .1f, CrossStart = crossStart, CrossEnd = .2f,
                HandRelease = .25f, Touchdown = .6f
            };
            var method = typeof(GaitCycle).GetMethod("VaultStyle", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            Assert.That(method, Is.Not.Null);
            float Sample(float time) => (float)method.Invoke(null, new object[] { state, time });

            // These are numerical sampling tolerances, not motion tuning values.
            const float epsilon = 1e-5f;
            Assert.That(Sample(crossStart - epsilon), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(Sample(crossStart), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(Sample(crossStart + epsilon), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(Sample(state.Touchdown), Is.EqualTo(0f).Within(1e-6f));
        }

        private static double EndpointVelocity(Func<float, float> height, double time, double step)
            => (-137d * height((float)time) + 300d * height((float)(time + step))
                - 300d * height((float)(time + 2d * step)) + 200d * height((float)(time + 3d * step))
                - 75d * height((float)(time + 4d * step)) + 12d * height((float)(time + 5d * step))) / (60d * step);

        private static double EndpointAcceleration(Func<float, float> height, double time, double step)
            => (45d * height((float)time) - 154d * height((float)(time + step))
                + 214d * height((float)(time + 2d * step)) - 156d * height((float)(time + 3d * step))
                + 61d * height((float)(time + 4d * step)) - 10d * height((float)(time + 5d * step))) / (12d * step * step);

        private static void CalibrateSoles(HumanoidTestRig rig, float length)
        {
            rig.Definition.Configure(rig.Definition.Bones.Select(bone =>
            {
                if (bone.Role != BoneRole.LeftFoot && bone.Role != BoneRole.RightFoot) return bone.Copy();
                var foot = rig.Binding[bone.Role];
                Vector3 Local(Vector3 offset) => foot.InverseTransformVector(rig.Root.transform.rotation * offset);
                return bone.WithSolePoints(new[]
                {
                    Local(new Vector3(0f, -.1f, -.5f * length)),
                    Local(new Vector3(0f, -.1f, .5f * length)),
                    Local(new Vector3(-.25f * length, -.1f, 0f)),
                    Local(new Vector3(.25f * length, -.1f, 0f))
                });
            }).ToArray(), "vault-measured-sole-fixture");
        }
    }
}
