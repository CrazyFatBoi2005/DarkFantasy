using System;
using NUnit.Framework;
using UHPA.Animation;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using UHPA.Baked;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Mathematics;

namespace UHPA.Tests
{
    public sealed class WallAvoidanceTests
    {
        private HumanoidTestRig rig;
        private UHPARigData baked;
        private UHPAGaitSettings settings;
        [SetUp] public void Setup()
        {
            rig = new HumanoidTestRig();
            baked = UHPARigData.Bake(HumanoidMeasurements.Capture(rig.Binding));
            settings = UHPAGaitSettings.Default;
        }
        [TearDown] public void Cleanup() { baked?.Dispose(); rig?.Dispose(); }
        private static UHPAGroundHit Plane(float3 point, float3 normal) => new UHPAGroundHit { Point = point, Normal = normal, Valid = 1 };

        [TestCase(0f)] [TestCase(35f)] [TestCase(90f)]
        public void CompleteSoleStopsBeforeFaceAtEveryHeading(float yaw)
        {
            var body = baked.Body;
            var leg = body.LeftLeg;
            var wall = new UHPAWallPlanes { Front = Plane(new float3(0, 0, .3f), new float3(0, 0, -1)) };
            var rotation = math.mul(quaternion.RotateY(math.radians(yaw)), leg.EndRotationInRoot);
            float margin = settings.WallFootClearanceFraction * body.MinimumLegReach;
            float length = settings.FootLengthHeightFraction * body.Height;
            float3 ankle = WallAvoidance.ConstrainSole(new float3(0, .1f, .8f), rotation, leg, length, wall, margin);
            quaternion sole = math.mul(rotation, math.inverse(leg.EndRotationInRoot));
            for (int k = 0; k < 4; k++)
                Assert.That(math.dot(ankle + math.rotate(sole, FootClearance.SoleOffset(leg, length, k)) - wall.Front.Point,
                    wall.Front.Normal), Is.GreaterThanOrEqualTo(margin - 1e-6f));
        }

        [Test] public void SideWallAndFrontWallAreBothRespected()
        {
            var wall = new UHPAWallPlanes
            {
                Front = Plane(new float3(0, 0, 1), new float3(0, 0, -1)),
                Right = Plane(new float3(.2f, 0, 0), new float3(-1, 0, 0))
            };
            float3 p = WallAvoidance.ConstrainPoint(new float3(.5f, .8f, 2), wall, .03f);
            Assert.That(p.x, Is.EqualTo(.17f).Within(1e-6f));
            Assert.That(p.z, Is.EqualTo(.97f).Within(1e-6f));
            Assert.That(p.y, Is.EqualTo(.8f));
        }

        [Test] public void ObliqueCornerDoesNotReopenAnEarlierPlane()
        {
            var walls = new UHPAWallPlanes
            {
                Front = Plane(float3.zero, new float3(0, 0, -1)),
                Right = Plane(float3.zero, math.normalize(new float3(-1, 0, 1)))
            };
            float3 result = WallAvoidance.ConstrainPoint(new float3(1, 0, 1), walls, .03f);
            for (int i = 0; i < 2; i++)
            {
                var plane = i == 0 ? walls.Front : walls.Right;
                Assert.That(math.dot(result - plane.Point, plane.Normal), Is.GreaterThanOrEqualTo(.03f - 3e-5f));
            }
        }

        [Test] public void PartialLastMovementFrameStillTriggersTheWallBrace()
        {
            float speed = math.sqrt(.2f * settings.Gravity * baked.Body.MinimumLegReach);
            var input = StopInput(speed, out var before);
            input.ActualVelocity = new float3(0, 0, speed * .7f);
            var brace = default(UHPAWallBraceState);
            WallAvoidance.AdvanceBrace(ref brace, before, input, baked.Body, settings, false);
            before = input;
            input.ActualVelocity = float3.zero;
            WallAvoidance.AdvanceBrace(ref brace, before, input, baked.Body, settings, false);
            Assert.That(brace.Active, Is.EqualTo(1));
        }

        [Test] public void InvalidWallObservationPreservesTheEntireLastAcceptedPose()
        {
            var input = new UHPAGaitInput
            {
                RootRotation = quaternion.identity, GroundNormal = new float3(0, 1, 0),
                SupportRotation = quaternion.identity, SupportDeltaRotation = quaternion.identity, DeltaTime = 1f / 60f
            };
            var state = default(UHPAGaitState);
            GaitCycle.Step(ref state, baked.Body, settings, input, out var before);
            input.Walls = new UHPAWallSample { Valid = 1, Hands = new UHPAWallPlanes
                { Left = Plane(new float3(float.NaN, 0, 0), new float3(1, 0, 0)) } };
            GaitCycle.Step(ref state, baked.Body, settings, input, out var after);
            Assert.That(after, Is.EqualTo(before));
            Assert.That(state.NonFiniteInputCount, Is.EqualTo(1));
        }

        [Test] public void MissingObservationsLeavePoseUntouched()
        {
            float3 p = new float3(1, 2, 3);
            Assert.That(WallAvoidance.ConstrainPoint(p, default, .03f), Is.EqualTo(p));
            Assert.That(WallAvoidance.Landing(p, quaternion.identity, baked.Body.LeftLeg, baked.Body, settings, default), Is.EqualTo(p));
        }

        private UHPAGaitInput StopInput(float speed, out UHPAGaitInput before)
        {
            var arm = baked.Body.LeftArm;
            var input = new UHPAGaitInput
            {
                RootRotation = quaternion.identity, DeltaTime = 1f / 60,
                Walls = new UHPAWallSample { Valid = 1, Chest = new UHPAWallPlanes
                { Front = Plane(new float3(0, arm.UpperReference.y, arm.UpperReference.z + .5f * arm.Reach), new float3(0, 0, -1)) } }
            };
            before = input;
            before.ActualVelocity = new float3(0, 0, speed);
            return input;
        }

        [TestCase(30)] [TestCase(60)] [TestCase(120)]
        public void WalkStopBracesOnceAndReleasesOnTime(int hz)
        {
            float speed = math.sqrt(.2f * settings.Gravity * baked.Body.MinimumLegReach);
            var input = StopInput(speed, out var before);
            input.DeltaTime = 1f / hz;
            var brace = default(UHPAWallBraceState);
            WallAvoidance.AdvanceBrace(ref brace, before, input, baked.Body, settings, false);
            Assert.That(brace.Active, Is.EqualTo(1));
            float3 palm = brace.Palm;
            float peak = 0;
            for (int i = 0; i < hz; i++)
            {
                WallAvoidance.AdvanceBrace(ref brace, input, input, baked.Body, settings, false);
                peak = math.max(peak, brace.Weight);
                if (brace.Active != 0) Assert.That(brace.Palm, Is.EqualTo(palm));
                if ((i + 1f) / hz > settings.WallBraceReachSeconds + settings.WallBraceSeconds + settings.WallBraceReturnSeconds + 1f / hz) Assert.That(brace.Active, Is.Zero);
            }
            Assert.That(peak, Is.GreaterThan(.99f));
            Assert.That(brace.Active, Is.Zero);
        }

        [Test] public void SlowApproachParallelMotionAndHeldHandsNeverBrace()
        {
            float speed = math.sqrt(.2f * settings.Gravity * baked.Body.MinimumLegReach);
            var input = StopInput(speed * .6f, out var before);
            var brace = default(UHPAWallBraceState);
            WallAvoidance.AdvanceBrace(ref brace, before, input, baked.Body, settings, false);
            Assert.That(brace.Active, Is.Zero);
            before.ActualVelocity = new float3(speed, 0, 0);
            WallAvoidance.AdvanceBrace(ref brace, before, input, baked.Body, settings, false);
            Assert.That(brace.Active, Is.Zero);
            before.ActualVelocity = new float3(0, 0, speed);
            input.LeftHandHeld = input.RightHandHeld = 1;
            WallAvoidance.AdvanceBrace(ref brace, before, input, baked.Body, settings, false);
            Assert.That(brace.Active, Is.Zero);
        }

        [Test] public void LosingTheApproachFaceCannotArmALaterSlowStop()
        {
            float speed = math.sqrt(.2f * settings.Gravity * baked.Body.MinimumLegReach);
            var input = StopInput(speed, out var before);
            input.ActualVelocity = before.ActualVelocity;
            var brace = default(UHPAWallBraceState);
            WallAvoidance.AdvanceBrace(ref brace, before, input, baked.Body, settings, false);
            Assert.That(brace.Armed, Is.EqualTo(1));
            before = input;
            input.Walls = new UHPAWallSample { Valid = 1 };
            WallAvoidance.AdvanceBrace(ref brace, before, input, baked.Body, settings, false);
            Assert.That(brace.Armed, Is.Zero);
            input = StopInput(.6f * speed, out before);
            WallAvoidance.AdvanceBrace(ref brace, before, input, baked.Body, settings, false);
            Assert.That(brace.Active, Is.Zero);
        }

        [Test] public void WallRulesAndHandAdapterExecuteInBurst()
        {
            var input = StopInput(math.sqrt(.2f * settings.Gravity * baked.Body.MinimumLegReach), out var before);
            input.GroundNormal = new float3(0, 1, 0);
            input.SupportRotation = input.SupportDeltaRotation = quaternion.identity;
            // The inputs travel in a native array: two inline UHPAGaitInput copies made the job struct 10,200 bytes,
            // which Mono cannot pass by value to Schedule (JIT abort).
            using (var inputs = new NativeArray<UHPAGaitInput>(new[] { before, input }, Allocator.TempJob))
            using (var results = new NativeArray<float4>(1, Allocator.TempJob))
            {
                new WallSmokeJob { Body = baked.Body, Settings = settings, Inputs = inputs, Results = results }.Schedule().Complete();
                Assert.That(math.all(math.isfinite(results[0])), Is.True);
                Assert.That(results[0].z, Is.EqualTo(1f).Within(.0001f));
                Assert.That(results[0].w, Is.EqualTo(1f));
            }
        }

        [Test] public void RepeatedWallGaitAndSoleRulesAllocateNoManagedMemory()
        {
            var input = StopInput(0f, out _);
            input.GroundNormal = new float3(0, 1, 0);
            input.SupportRotation = input.SupportDeltaRotation = quaternion.identity;
            var state = default(UHPAGaitState);
            for (int i = 0; i < 10; i++) GaitCycle.Step(ref state, baked.Body, settings, input, out _);
            long start = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) GaitCycle.Step(ref state, baked.Body, settings, input, out _);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - start;
            Assert.That(allocated, Is.Zero);
        }

        [Test] public void WallPalmFacesSurfaceWithFingersUpForEitherArm()
        {
            for (int i = 0; i < 2; i++)
            {
                var arm = i == 0 ? baked.Body.LeftArm : baked.Body.RightArm;
                float side = i == 0 ? -1f : 1f;
                var normal = math.normalize(new float3(.3f, 0, -1));
                var q = WallAvoidance.PalmOnWall(arm, normal, side);
                Assert.That(math.dot(math.rotate(q, arm.PalmNormalLocal), -normal), Is.GreaterThan(.999f));
                Assert.That(math.dot(math.rotate(q, -side * math.cross(arm.PalmNormalLocal, arm.PalmThumbAxisLocal)), new float3(0, 1, 0)), Is.GreaterThan(.99f));
            }
        }
    }
    [BurstCompile(CompileSynchronously = true)]
    internal struct WallSmokeJob : IJob
    {
        public UHPABodyData Body;
        public UHPAGaitSettings Settings;
        [ReadOnly] public NativeArray<UHPAGaitInput> Inputs;
        [WriteOnly] public NativeArray<float4> Results;
        public void Execute()
        {
            var Before = Inputs[0];
            var Input = Inputs[1];
            var state = default(UHPAGaitState);
            GaitCycle.Step(ref state, Body, Settings, Input, out var output);
            var brace = default(UHPAWallBraceState);
            WallAvoidance.AdvanceBrace(ref brace, Before, Input, Body, Settings, false);
            for (int i = 0; i < 12; i++) WallAvoidance.AdvanceBrace(ref brace, Input, Input, Body, Settings, false);
            float swing = 1f;
            var hand = WallAvoidance.Hand(new UHPALimbTarget
                { Position = Body.LeftArm.EndReference - Body.LeftArm.UpperReference, PositionRelativeToUpper = 1, Weight = 1f },
                output.LeftHand, Body.LeftArm, Body, Settings, Input, output, brace, -1f, ref swing);
            Results[0] = new float4(output.LeftFoot.Position.z, hand.Position.z, brace.Weight, brace.Active);
        }
    }

}
