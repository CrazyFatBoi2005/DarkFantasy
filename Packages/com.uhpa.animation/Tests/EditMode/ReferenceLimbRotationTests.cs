using NUnit.Framework;
using UHPA.Animation;
using UHPA.Solvers;
using Unity.Mathematics;

namespace UHPA.Tests
{
    public sealed class ReferenceLimbRotationTests
    {
        [Test]
        public void FollowingTheUpperFrameAvoidsLowerRollWithoutChangingContactGeometry()
        {
            // Synthetic geometry, not mantle tuning: the elbow stays fixed while a small wrist arc
            // crosses the antiparallel direction of the imported lower axis. Independent lower swing
            // turns its roll by 90° here although the requested forearm moves by only about 1.15°.
            var geometry = new BurstLimbGeometry
            {
                Root = float3.zero, UpperLength = .45f, LowerLength = .4f,
                UpperRotation = quaternion.identity, LowerRotation = quaternion.identity,
                UpperAxis = new float3(0, -1, 0), LowerAxis = new float3(0, -1, 0),
                FlexionLimitsRadians = math.radians(new float2(0, 155))
            };
            float elbowAngle = math.radians(35f);
            float3 expectedJoint = geometry.UpperLength * new float3(0, -math.cos(elbowAngle), math.sin(elbowAngle));
            quaternion previousDefault = quaternion.identity, previousFollow = quaternion.identity;
            float3 previousDirection = float3.zero;
            float maximumDefaultTurn = 0f, maximumFollowTurn = 0f, maximumInputTurn = 0f;
            bool first = true;
            foreach (float x in new[] { -.02f, 0f, .02f })
            {
                float3 direction = math.normalize(new float3(x, 1f, .02f));
                float3 expectedEnd = expectedJoint + geometry.LowerLength * direction;
                float3 reach = math.normalize(expectedEnd - geometry.Root);
                var target = new BurstLimbTarget
                {
                    Position = expectedEnd, Rotation = quaternion.identity,
                    BendDirection = expectedJoint - geometry.Root - reach * math.dot(expectedJoint - geometry.Root, reach)
                };
                var original = BurstTwoSegmentSolver.Solve(geometry, target);
                var explicitZero = target;
                explicitZero.LowerBaseFollowWeight = 0f;
                var unchanged = BurstTwoSegmentSolver.Solve(geometry, explicitZero);
                target.LowerBaseFollowWeight = 1f;
                var followed = BurstTwoSegmentSolver.Solve(geometry, target);
                Assert.That(original.Valid && unchanged.Valid && followed.Valid, Is.True);
                Assert.That(math.all(math.isfinite(followed.LowerRotation.value)), Is.True);
                Assert.That(math.distance(original.LowerRotation.value, unchanged.LowerRotation.value), Is.Zero,
                    "omitting the option must preserve the zero-weight behavior");

                var managed = TwoSegmentSolver.Solve(
                    new LimbGeometry(geometry.Root, geometry.UpperLength, geometry.LowerLength,
                        new JointFrame(UnityEngine.Quaternion.identity, UnityEngine.Quaternion.identity,
                            geometry.UpperAxis, geometry.LowerAxis), new UnityEngine.Vector2(0, 155)),
                    new LimbTarget(expectedEnd, target.BendDirection, UnityEngine.Quaternion.identity));
                Assert.That(math.distance(original.Joint, (float3)managed.Joint), Is.LessThan(1e-5f));
                Assert.That(math.distance(original.End, (float3)managed.End), Is.LessThan(1e-5f));
                Assert.That(math.abs(math.dot(original.LowerRotation.value, ((quaternion)managed.LowerRotation).value)),
                    Is.GreaterThan(1f - 1e-4f), "zero weight retains the existing managed rotation oracle");

                Assert.That(math.distance(followed.Joint, original.Joint), Is.Zero);
                Assert.That(math.distance(followed.End, original.End), Is.Zero);
                Assert.That(math.distance(followed.Joint, expectedJoint), Is.LessThan(1e-6f));
                Assert.That(math.distance(followed.End, expectedEnd), Is.LessThan(1e-6f));
                Assert.That(followed.Error, Is.EqualTo(original.Error));
                Assert.That(followed.Unreachable, Is.EqualTo(original.Unreachable));
                Assert.That(math.distance(followed.UpperRotation.value, original.UpperRotation.value), Is.Zero);
                Assert.That(math.distance(followed.EndRotation.value, original.EndRotation.value), Is.Zero);
                Assert.That(math.distance(math.rotate(followed.LowerRotation, geometry.LowerAxis), direction), Is.LessThan(1e-5f));
                if (!first)
                {
                    maximumDefaultTurn = math.max(maximumDefaultTurn, RotationDegrees(previousDefault, original.LowerRotation));
                    maximumFollowTurn = math.max(maximumFollowTurn, RotationDegrees(previousFollow, followed.LowerRotation));
                    maximumInputTurn = math.max(maximumInputTurn, math.degrees(math.acos(math.clamp(
                        math.dot(previousDirection, direction), -1f, 1f))));
                }
                previousDefault = original.LowerRotation;
                previousFollow = followed.LowerRotation;
                previousDirection = direction;
                first = false;
            }
            Assert.That(maximumDefaultTurn, Is.GreaterThan(60f), "the fixture must exercise the original antiparallel roll");
            // A fivefold bound on this small input arc separates the carried frame from the original
            // 90° roll, without imposing a game animation speed or a particular absolute limb rotation.
            Assert.That(maximumFollowTurn, Is.LessThan(5f * maximumInputTurn));
        }

        private static float RotationDegrees(quaternion a, quaternion b)
            => math.degrees(2f * math.acos(math.clamp(math.abs(math.dot(a.value, b.value)), 0f, 1f)));
    }
}
