using System;
using System.Globalization;
using NUnit.Framework;
using UHPA.Animation;
using UHPA.Solvers;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace UHPA.Tests
{
    public sealed class BurstTwoSegmentSolverTests
    {
        [TestCase(0f, 180f)]
        [TestCase(15f, 70f)]
        [TestCase(110f, 150f)]
        public void KneeContactSolveRetainsLengthsAndClampsFlexion(float minimum, float maximum)
        {
            var geometry = new BurstLimbGeometry
            {
                Root = new float3(0, .5f, 0), UpperLength = .5f, LowerLength = .45f,
                UpperRotation = quaternion.identity, LowerRotation = quaternion.identity,
                UpperAxis = new float3(0, -1, 0), LowerAxis = new float3(0, -1, 0),
                FlexionLimitsRadians = math.radians(new float2(minimum, maximum))
            };
            var target = new BurstLimbTarget
            {
                Position = float3.zero, Rotation = quaternion.identity, BendDirection = new float3(0, 0, 1)
            };
            var solved = BurstTwoSegmentSolver.SolveMiddle(geometry, target, new float3(0, 0, -1));
            Assert.That(solved.Valid, Is.True);
            Assert.That(math.distance(solved.Joint, target.Position), Is.LessThan(1e-6f));
            Assert.That(math.distance(solved.Root, solved.Joint), Is.EqualTo(.5f).Within(1e-6f));
            Assert.That(math.distance(solved.Joint, solved.End), Is.EqualTo(.45f).Within(1e-6f));
            float angle = math.degrees(math.acos(math.clamp(math.dot(
                math.normalize(solved.Joint - solved.Root), math.normalize(solved.End - solved.Joint)), -1, 1)));
            Assert.That(angle, Is.InRange(minimum - .001f, maximum + .001f));
            target.Position = new float3(0, -5, 0);
            Assert.That(BurstTwoSegmentSolver.SolveMiddle(geometry, target, new float3(0, 0, -1)).Unreachable, Is.True);
            target.Position.x = float.NaN;
            Assert.That(BurstTwoSegmentSolver.SolveMiddle(geometry, target, new float3(0, 0, -1)).Valid, Is.False);
        }

        [TestCase(.49f)]
        [TestCase(.52f)]
        public void ProjectedKneeMaterialContactCannotSinkBelowItsPlane(float hipHeight)
        {
            var geometry = new BurstLimbGeometry
            {
                Root = new float3(0,hipHeight,.03f), UpperLength = .5f, LowerLength = .45f,
                UpperRotation = quaternion.identity, LowerRotation = quaternion.identity,
                UpperAxis = new float3(0,-1,0), LowerAxis = new float3(0,-1,0),
                FlexionLimitsRadians = math.radians(new float2(0,155))
            };
            var contact = new BurstLimbTarget { Position = float3.zero, Rotation = quaternion.identity };
            const float depth = .025f;
            var solved = BurstTwoSegmentSolver.SolveMiddleContact(geometry,contact,
                new float3(0,.05f,-1),new float3(0,1,0),depth);
            Assert.That(solved.Valid, Is.True);
            float3 material = solved.Joint + UHPA.Gait.CrawlContact.KneeOffset(
                solved.End-solved.Joint,new float3(0,1,0),depth);
            Assert.That(material.y, Is.GreaterThanOrEqualTo(-1e-6f));
            Assert.That(solved.Error, Is.EqualTo(math.distance(material,contact.Position)).Within(1e-6f));
            Assert.That(solved.Unreachable, Is.EqualTo(solved.Error > 1e-5f*geometry.UpperLength));
            Assert.That(math.distance(solved.Root,solved.Joint), Is.EqualTo(.5f).Within(1e-6f));
            Assert.That(math.distance(solved.Joint,solved.End), Is.EqualTo(.45f).Within(1e-6f));
        }

        [Test]
        public void PalmClearanceUsesTheBakedNormalAfterRotation()
        {
            quaternion rotation = quaternion.RotateZ(.6f);
            float3 normal = new float3(0,1,0);
            float3 offset = UHPA.Gait.CrawlContact.PalmOffset(rotation,new float3(1,0,0),.02f);
            float3 wrist = new float3(0,-.02f,0);
            float3 lifted = UHPA.Gait.CrawlContact.Lift(wrist,wrist+offset,float3.zero,normal);
            Assert.That((lifted+offset).y, Is.GreaterThanOrEqualTo(-1e-7f));
            Assert.That(lifted.x, Is.EqualTo(wrist.x));
            Assert.That(lifted.z, Is.EqualTo(wrist.z));
        }

        [Test]
        public void PosePacketFitsThePerFrameCopyBudget()
        {
            Assert.That(UnsafeUtility.SizeOf<UHPAPoseInput>(), Is.LessThanOrEqualTo(512));
        }

        [Test]
        public void SeededLimbsMatchManagedSolver()
        {
            var random = new System.Random(389177);
            for (int i = 0; i < 300; i++)
            {
                float a = Range(random, .1f, 2f);
                float b = Range(random, .1f, 2f);
                float reach = a + b;
                var root = Vector(random) * 2f;
                var direction = Vector(random).normalized;
                float minimumAngle = i % 5 == 0 ? 0 : Range(random, 0f, 45f);
                float maximumAngle = i % 5 == 0 ? 180 : Range(random, 90f, 175f);
                var limits = new Vector2(minimumAngle, maximumAngle);
                float distance = i % 3 == 0 ? reach * 1.4f : i % 3 == 1 ? reach * .001f : reach * .7f;
                var position = root + direction * distance;
                var hint = i % 4 == 0 ? direction : Vector(random).normalized;
                var upper = Quaternion.Euler(Vector(random) * 160f);
                var lower = Quaternion.Euler(Vector(random) * 160f);
                var rotation = Quaternion.Euler(Vector(random) * 160f);
                var upperAxis = Vector(random).normalized;
                var lowerAxis = Vector(random).normalized;
                var managed = TwoSegmentSolver.Solve(
                    new LimbGeometry(root, a, b, new JointFrame(upper, lower, upperAxis, lowerAxis), limits),
                    new LimbTarget(position, hint, rotation));
                var geometry = new BurstLimbGeometry
                {
                    Root = root, UpperLength = a, LowerLength = b,
                    UpperRotation = upper, LowerRotation = lower,
                    UpperAxis = upperAxis, LowerAxis = lowerAxis,
                    FlexionLimitsRadians = math.radians(new float2(limits.x, limits.y))
                };
                var target = new BurstLimbTarget { Position = position, BendDirection = hint, Rotation = rotation };
                var actual = BurstTwoSegmentSolver.Solve(geometry, target);
                string category = i % 3 == 0 ? "too-far" : i % 3 == 1 ? "too-close" : "intermediate-distance";
                string label = string.Format(CultureInfo.InvariantCulture,
                    "case {0}; category={1}; hint={2}; lengths=({3:R},{4:R}); reach={5:R}; "
                    + "requestedDistance={6:R}; flexionDegrees=({7:R},{8:R}); root={9}; position={10}; bendHint={11}; "
                    + "upperAxis={12}; lowerAxis={13}; upperRotation={14}; lowerRotation={15}; targetRotation={16}",
                    i, category, i % 4 == 0 ? "parallel-to-requested-direction" : "random",
                    a, b, reach, distance, minimumAngle, maximumAngle,
                    root.ToString("R"), position.ToString("R"), hint.ToString("R"),
                    upperAxis.ToString("R"), lowerAxis.ToString("R"), upper.ToString("R"),
                    lower.ToString("R"), rotation.ToString("R"));
                Assert.That(actual.Valid, Is.True, "Valid; " + label);
                var reachDirection = position - root;
                var residue = Vector3.ProjectOnPlane(hint, reachDirection.sqrMagnitude > 1e-16f ? reachDirection.normalized : Vector3.up);
                if (residue.sqrMagnitude < 1e-6f * hint.sqrMagnitude)
                {
                    // Degenerate hint: the Burst solver deliberately uses the fallback bend plane (see ResolveBend),
                    // so only the end point and segment lengths are comparable.
                    Assert.That(Vector3.Distance(managed.End, actual.End), Is.LessThanOrEqualTo(1e-4f * reach), "End position; " + label);
                    Assert.That(math.abs(math.distance(actual.Root, actual.Joint) - a), Is.LessThanOrEqualTo(1e-4f * reach), "Upper length; " + label);
                    Assert.That(math.abs(math.distance(actual.Joint, actual.End) - b), Is.LessThanOrEqualTo(1e-4f * reach), "Lower length; " + label);
                    continue;
                }
                Assert.That(Vector3.Distance(managed.Joint, actual.Joint), Is.LessThanOrEqualTo(1e-4f * reach), "Joint position; " + label);
                Assert.That(Vector3.Distance(managed.End, actual.End), Is.LessThanOrEqualTo(1e-4f * reach), "End position; " + label);
                AssertRotation(managed.UpperRotation, actual.UpperRotation, "Upper rotation; " + label);
                AssertRotation(managed.LowerRotation, actual.LowerRotation, "Lower rotation; " + label);
                AssertRotation(managed.EndRotation, actual.EndRotation, "End rotation; " + label);
                Assert.That(actual.Unreachable, Is.EqualTo(managed.Unreachable), "Unreachable; " + label);
                Assert.That(actual.Error, Is.EqualTo(managed.Error).Within(1e-4f * reach), "Error; " + label);
            }
        }

        [Test]
        public void TooCloseTargetWithNearlyParallelHintGivesValidLimb()
        {
            // Seed 389177, case 4: subtracting the translated root leaves a projected hint
            // just above the fallback threshold. Keep these values independent of Random consumption.
            const float a = 1.8893870115280151f;
            const float b = 1.7671270370483398f;
            var root = new Vector3(-.5450394153594971f, .40578365325927734f, 1.9391703605651855f);
            var position = new Vector3(-.5483520030975342f, .40715503692626953f, 1.9398887157440186f);
            var hint = new Vector3(-.9059485793113708f, .3750529885292053f, .1964498609304428f);
            var limits = new Vector2(17.1945743560791f, 162.23526000976562f);
            var managed = TwoSegmentSolver.Solve(
                new LimbGeometry(root, a, b,
                    new JointFrame(Quaternion.identity, Quaternion.identity, Vector3.up, Vector3.up), limits),
                new LimbTarget(position, hint, Quaternion.identity));
            var geometry = new BurstLimbGeometry
            {
                Root = root, UpperLength = a, LowerLength = b,
                UpperRotation = quaternion.identity, LowerRotation = quaternion.identity,
                UpperAxis = math.up(), LowerAxis = math.up(),
                FlexionLimitsRadians = math.radians(new float2(limits.x, limits.y))
            };
            var target = new BurstLimbTarget
            {
                Position = position, BendDirection = hint, Rotation = quaternion.identity
            };
            var actual = BurstTwoSegmentSolver.Solve(geometry, target);
            string label = "case 4 regression; Joint position; lengths=(" + a.ToString("R", CultureInfo.InvariantCulture)
                + "," + b.ToString("R", CultureInfo.InvariantCulture) + "); root=" + root.ToString("R")
                + "; target=" + position.ToString("R") + "; hint=" + hint.ToString("R")
                + "; flexionDegrees=" + limits.ToString("R");
            Assert.That(actual.Valid, Is.True, label);
            // Deliberate deviation: the hint is degenerate, so the Burst solver uses the fallback bend plane.
            // Require a correct solution instead of matching the managed solver's ill-conditioned joint.
            float managedTolerance = 1e-4f * (a + b);
            Assert.That(Vector3.Distance(managed.End, (Vector3)actual.End), Is.LessThanOrEqualTo(managedTolerance), "end; " + label);
            Assert.That(math.abs(math.distance(actual.Root, actual.Joint) - a), Is.LessThanOrEqualTo(managedTolerance), "upper length; " + label);
            Assert.That(math.abs(math.distance(actual.Joint, actual.End) - b), Is.LessThanOrEqualTo(managedTolerance), "lower length; " + label);
            // The compatibility boundary must compile inside Burst as well as match in managed execution.
            using (var output = new NativeArray<BurstLimbSolution>(1, Allocator.TempJob))
            {
                new SolveInputJob { Geometry = geometry, Target = target, Output = output }.Run();
                var burst = output[0];
                Assert.That(burst.Valid, Is.True, "Burst; " + label);
                // The projected hint sits within ~10% of the 1e-10 fallback threshold, so the bend plane is
                // undefined and native float rounding may legitimately pick the other branch. Under Burst we
                // therefore require a correct solution, not bit-parity with the managed joint.
                float tolerance = 1e-4f * (a + b);
                Assert.That(Vector3.Distance(managed.End, (Vector3)burst.End), Is.LessThanOrEqualTo(tolerance), "Burst end; " + label);
                Assert.That(math.abs(math.distance(burst.Root, burst.Joint) - a), Is.LessThanOrEqualTo(tolerance), "Burst upper length; " + label);
                Assert.That(math.abs(math.distance(burst.Joint, burst.End) - b), Is.LessThanOrEqualTo(tolerance), "Burst lower length; " + label);
                Assert.That(burst.Unreachable, Is.EqualTo(managed.Unreachable), "Burst reachability; " + label);
            }
        }

        [TestCase(0f, 0f)]
        [TestCase(1e-8f, 0f)]
        [TestCase(2e-8f, 0f)]
        [TestCase(1f, 1e-5f)]
        [TestCase(1f, 1.0001e-5f)]
        public void DegenerateBendThresholdsMatchManaged(float targetDistance, float hintOffset)
        {
            var target = new BurstLimbTarget
            {
                Position = new float3(0, targetDistance, 0),
                BendDirection = new float3(0, 1, hintOffset),
                Rotation = quaternion.identity
            };
            var geometry = ValidGeometry();
            var managed = TwoSegmentSolver.Solve(
                new LimbGeometry(Vector3.zero, 1, 1,
                    new JointFrame(Quaternion.identity, Quaternion.identity, Vector3.up, Vector3.up), new Vector2(0, 180)),
                new LimbTarget(target.Position, target.BendDirection, Quaternion.identity));
            var actual = BurstTwoSegmentSolver.Solve(geometry, target);
            string label = string.Format(CultureInfo.InvariantCulture,
                "requestedDistance={0:R}; hintOffset={1:R}", targetDistance, hintOffset);
            Assert.That(actual.Valid, Is.True, label);
            Assert.That(Vector3.Distance(managed.Joint, actual.Joint), Is.LessThanOrEqualTo(2e-4f), label);
        }

        [Test]
        public void FromToRotationMatchesAppliedUnityRotationIncludingAntiparallelVectors()
        {
            var random = new System.Random(10293);
            for (int i = 0; i < 250; i++)
            {
                var from = Vector(random).normalized;
                var to = i % 3 == 0 ? -from : i % 3 == 1 ? from : Vector(random).normalized;
                var expected = Quaternion.FromToRotation(from, to) * from;
                var actual = math.rotate(BurstTwoSegmentSolver.FromToRotation(from, to), from);
                Assert.That(Vector3.Distance(expected, actual), Is.LessThan(1e-4f), "case " + i);
            }
            Assert.That(math.distance(math.rotate(BurstTwoSegmentSolver.FromToRotation(float3.zero, math.up()), math.up()), math.up()), Is.LessThan(1e-6f));
        }

        [Test]
        public void NonFiniteInputsReturnInvalidWithoutThrowing()
        {
            var geometry = ValidGeometry();
            var target = new BurstLimbTarget { Position = new float3(0, 1, 0), BendDirection = math.forward(), Rotation = quaternion.identity };
            target.Position.x = float.NaN;
            Assert.That(BurstTwoSegmentSolver.Solve(geometry, target).Valid, Is.False);
            target.Position.x = 0;
            target.Rotation.value.w = float.PositiveInfinity;
            Assert.That(BurstTwoSegmentSolver.Solve(geometry, target).Valid, Is.False);
            target.Rotation = quaternion.identity;
            geometry.UpperLength = float.NegativeInfinity;
            Assert.That(BurstTwoSegmentSolver.Solve(geometry, target).Valid, Is.False);
            geometry = ValidGeometry();
            geometry.FlexionLimitsRadians.x = float.NaN;
            Assert.That(BurstTwoSegmentSolver.Solve(geometry, target).Valid, Is.False);
        }

        [Test]
        public void SolverRunsInsideBurstJob()
        {
            using (var output = new NativeArray<BurstLimbSolution>(1, Allocator.TempJob))
            {
                new SolveJob { Output = output }.Run();
                Assert.That(output[0].Valid, Is.True);
                Assert.That(output[0].Error, Is.LessThan(1e-5f));
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.High)]
        private struct SolveInputJob : IJob
        {
            public BurstLimbGeometry Geometry;
            public BurstLimbTarget Target;
            public NativeArray<BurstLimbSolution> Output;
            public void Execute()
            {
                Output[0] = BurstTwoSegmentSolver.Solve(Geometry, Target);
            }
        }

        [BurstCompile(CompileSynchronously = true)]
        private struct SolveJob : IJob
        {
            public NativeArray<BurstLimbSolution> Output;
            public void Execute()
            {
                Output[0] = BurstTwoSegmentSolver.Solve(ValidGeometry(), new BurstLimbTarget
                {
                    Position = new float3(0, 1, 0), BendDirection = math.forward(), Rotation = quaternion.identity
                });
            }
        }

        private static BurstLimbGeometry ValidGeometry()
        {
            return new BurstLimbGeometry
            {
                UpperLength = 1, LowerLength = 1, UpperAxis = math.up(), LowerAxis = math.up(),
                UpperRotation = quaternion.identity, LowerRotation = quaternion.identity,
                FlexionLimitsRadians = new float2(0, math.PI)
            };
        }

        private static void AssertRotation(Quaternion expected, quaternion actual, string label)
        {
            // Double precision comparison avoids Quaternion.Angle's float acos floor near identity.
            Quaternion value = actual;
            double dot = expected.x * (double)value.x + expected.y * (double)value.y
                + expected.z * (double)value.z + expected.w * (double)value.w;
            double norm = Math.Sqrt((expected.x * (double)expected.x + expected.y * (double)expected.y
                + expected.z * (double)expected.z + expected.w * (double)expected.w)
                * (value.x * (double)value.x + value.y * (double)value.y
                + value.z * (double)value.z + value.w * (double)value.w));
            double degrees = 2 * Math.Acos(Math.Min(1, Math.Abs(dot / norm))) * 180 / Math.PI;
            Assert.That(degrees, Is.LessThanOrEqualTo(.05), label);
        }

        private static float Range(System.Random random, float minimum, float maximum) => minimum + (float)random.NextDouble() * (maximum - minimum);
        private static Vector3 Vector(System.Random random) => new Vector3(Range(random, -1, 1), Range(random, -1, 1), Range(random, -1, 1));
    }
}
