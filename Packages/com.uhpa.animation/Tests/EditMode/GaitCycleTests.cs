using System;
using System.Reflection;
using System.Collections.Generic;
using NUnit.Framework;
using UHPA.Baked;
using UHPA.Animation;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using GaitMath = UHPA.Gait.GaitMath;

namespace UHPA.Tests
{
    public sealed class GaitCycleTests
    {
        private HumanoidTestRig rig;
        private UHPARigData baked;
        private UHPABodyData body;
        private UHPAGaitSettings settings;

        [SetUp]
        public void SetUp()
        {
            rig = new HumanoidTestRig();
            baked = UHPARigData.Bake(HumanoidMeasurements.Capture(rig.Binding));
            body = baked.Body;
            settings = UHPAGaitSettings.Default;
        }

        [TearDown]
        public void TearDown()
        {
            baked?.Dispose();
            rig?.Dispose();
        }

        private static UHPAGaitInput Input(float dt = 1f / 120f)
        {
            return new UHPAGaitInput
            {
                RootRotation = quaternion.identity,
                GroundNormal = new float3(0, 1, 0),
                SupportRotation = quaternion.identity,
                SupportDeltaRotation = quaternion.identity,
                DeltaTime = dt
            };
        }

        [Test]
        public void CalibratedHeelOverrideKeepsItsMaterialPivotFixed()
        {
            var input = Input(.001f);
            input.LeftPivots = new UHPAFootPivotOverride
            {
                HasValue = 1,
                HeelOffsetInRoot = new float3(.02f, 0, -.23f),
                ToeOffsetInRoot = new float3(.01f, 0, .17f)
            };
            var state = new UHPAGaitState();
            GaitCycle.Initialize(ref state, body, settings, input);
            state.LeftFoot.RollRadians = .1f;
            state.LeftFoot.Pivot = UHPAFootPivot.Heel;
            GaitCycle.Step(ref state, body, settings, input, out var output);
            quaternion surface = math.mul(state.LeftFoot.ContactRotation, math.inverse(body.LeftLeg.EndRotationInRoot));
            float3 ankleToHeel = input.LeftPivots.HeelOffsetInRoot
                - (body.LeftLeg.EndReference - body.LeftLeg.ContactReference);
            quaternion relativeRoll = math.mul(output.LeftFoot.Rotation, math.inverse(body.LeftLeg.EndRotationInRoot));
            float3 actualHeel = output.LeftFoot.Position + math.mul(relativeRoll, ankleToHeel);
            float3 expectedHeel = output.LeftFoot.ContactPosition + math.mul(surface, input.LeftPivots.HeelOffsetInRoot);
            Assert.That(math.distance(actualHeel, expectedHeel), Is.LessThan(1e-5f));
        }

        [Test]
        public void ReusedMotionSourceMatchesFreshSource()
        {
            var reused = new UHPAGaitMotionSource(baked, settings);
            var pose = new UHPAPoseInput();
            var input = Input();
            for (int frame = 0; frame < 120; frame++)
            {
                input.RootPosition.z += .01f;
                input.ActualVelocity.z = 1.2f;
                reused.SetInput(input);
                reused.Fill(ref pose, input.DeltaTime);
            }
            reused.Reset();
            var fresh = new UHPAGaitMotionSource(baked, settings);
            var expected = new UHPAPoseInput();
            input = Input();
            input.RootPosition = new float3(2, 0, -3);
            input.RootRotation = quaternion.RotateY(.4f);
            reused.SetInput(input);
            fresh.SetInput(input);
            reused.Fill(ref pose, input.DeltaTime);
            fresh.Fill(ref expected, input.DeltaTime);
            // Keep the large blittable state out of NUnit's generic by-value assertion argument.
            Assert.That((object)reused.State, Is.EqualTo((object)fresh.State));
            Assert.That(reused.Output, Is.EqualTo(fresh.Output));
            Assert.That(pose, Is.EqualTo(expected));

        }

        [Test]
        public void MotionSourceConvertsFeetToControllerRootFrame()
        {
            var source = new UHPAGaitMotionSource(baked, settings);
            var input = Input();
            input.RootPosition = new float3(7, 0, -4);
            input.RootRotation = quaternion.RotateY(.7f);
            source.SetInput(input);
            var pose = new UHPAPoseInput();
            source.Fill(ref pose, input.DeltaTime);
            Assert.That(pose.IsFinite, Is.True);
            Assert.That(math.distance(input.RootPosition + math.mul(input.RootRotation, pose.LeftLeg.Position),
                source.Output.LeftFoot.Position), Is.LessThan(1e-5f));
            Assert.That(math.distance(input.RootPosition + math.mul(input.RootRotation, pose.RightLeg.Position),
                source.Output.RightFoot.Position), Is.LessThan(1e-5f));
            Assert.That(pose.LeftLeg.BendHint.z, Is.EqualTo(1));
            CheckArmHints(source.Output, pose, body);
        }

        [TestCase(15f)]
        [TestCase(85f)]
        public void NeutralHandsHangClearOfHipsWithRelaxedElbowAndReachReserve(float elbowDegrees)
        {
            settings.WalkElbowDegrees = settings.RunElbowDegrees = elbowDegrees;
            var source = new UHPAGaitMotionSource(baked, settings);
            source.SetInput(Input());
            var pose = new UHPAPoseInput();
            source.Fill(ref pose, Input().DeltaTime);
            CheckHang(source.Output.LeftHand, body.LeftArm, body.LeftLeg, -1f);
            CheckHang(source.Output.RightHand, body.RightArm, body.RightLeg, 1f);
            CheckArmHints(source.Output, pose, body);
            foreach (var target in new[] { pose.LeftArm, pose.RightArm })
            {
                Assert.That(target.Weight, Is.EqualTo(1));
                Assert.That(target.RotationRelativeToLower, Is.EqualTo(1));
                Assert.That(target.PositionRelativeToUpper, Is.EqualTo(1));
                Assert.That(math.length(target.Position), Is.LessThanOrEqualTo(UHPA.Gait.ArmClearanceTargets.MaximumReachFraction * body.LeftArm.Reach + 1e-6f));
            }
            Assert.That(math.all(math.isfinite(pose.LeftArm.Rotation.value)), Is.True);
            Assert.That(math.length(pose.LeftArm.Rotation.value), Is.EqualTo(1).Within(1e-5f));
            Assert.That(math.all(math.isfinite(pose.RightArm.Rotation.value)), Is.True);
            Assert.That(math.length(pose.RightArm.Rotation.value), Is.EqualTo(1).Within(1e-5f));
            var held = Input();
            held.LeftHandHeld = held.RightHandHeld = 1;
            source.SetInput(held);
            source.Fill(ref pose, held.DeltaTime);
            Assert.That(pose.LeftArm.Weight, Is.Zero);
            Assert.That(pose.RightArm.Weight, Is.Zero);
        }

        private static void CheckHang(in UHPAHandGaitOutput hand, in UHPALimbData arm,
            in UHPALimbData leg, float side)
        {
            float3 upper = hand.ElbowInRoot - arm.UpperReference;
            float3 lower = hand.TargetInRoot - hand.ElbowInRoot;
            Assert.That(-upper.y / math.length(upper), Is.GreaterThanOrEqualTo(.9f));
            Assert.That(math.length(upper), Is.EqualTo(arm.UpperLength).Within(1e-5f));
            Assert.That(math.length(lower), Is.EqualTo(arm.LowerLength).Within(1e-5f));
            Assert.That(hand.TargetInRoot.z, Is.GreaterThan(arm.UpperReference.z));
            Assert.That(side * hand.TargetInRoot.x, Is.GreaterThanOrEqualTo(
                math.abs(leg.UpperReference.x) + .06f * arm.Reach - 1e-6f));
            Assert.That(side * (hand.TargetInRoot.x - hand.ElbowInRoot.x), Is.GreaterThanOrEqualTo(-1e-6f));
            float rotation = math.atan2(upper.z * lower.y - upper.y * lower.z, math.dot(upper.yz, lower.yz));
            Assert.That(rotation, Is.GreaterThanOrEqualTo(hand.ElbowRadians - 1e-5f));
            Assert.That(math.distance(hand.TargetInRoot, arm.UpperReference), Is.LessThanOrEqualTo(UHPA.Gait.ArmClearanceTargets.MaximumReachFraction * arm.Reach + 1e-6f));
        }

        [TestCase(UHPAGaitMode.Idle, 0f, 0f)]
        [TestCase(UHPAGaitMode.Idle, .02f, 0f)]
        [TestCase(UHPAGaitMode.Walk, 0f, 0f)]
        [TestCase(UHPAGaitMode.Walk, .01361367f, 6f)]
        [TestCase(UHPAGaitMode.Walk, .01700118f, 6f)]
        [TestCase(UHPAGaitMode.Walk, .03320811f, 6f)]
        [TestCase(UHPAGaitMode.Walk, .125f, 9f)]
        [TestCase(UHPAGaitMode.Walk, .25f, 18f)]
        [TestCase(UHPAGaitMode.Walk, .5f, 18f)]
        [TestCase(UHPAGaitMode.Run, .6f, 35f)]
        public void ArmAmplitudeKeepsRestAndSpecWithVisibleLowFroudeWalking(
            UHPAGaitMode mode, float froude, float expectedDegrees)
        {
            Assert.That(math.degrees(GaitMath.ArmAmplitudeRadians(mode, froude, settings)),
                Is.EqualTo(expectedDegrees).Within(1e-4f));
        }

        [Test]
        public void WalkingHandsRotateOnlyAboutRootRightAndRespectOwnership()
        {
            var neutral = new UHPAGaitMotionSource(baked, settings);
            var swinging = new UHPAGaitMotionSource(baked, settings);
            var input = Input();
            input.ActualVelocity = new float3(0, 0, 1.2f);
            var pose = new UHPAPoseInput();
            var neutralPose = new UHPAPoseInput();
            float maxSwing = 0;
            for (int i = 0; i < 360; i++)
            {
                input.RootPosition += input.ActualVelocity * input.DeltaTime;
                input.LeftHandHeld = (byte)(i >= 180 ? 1 : 0);
                input.RightHandHeld = (byte)(i < 180 ? 1 : 0);
                neutral.SetInput(Input()); swinging.SetInput(input);
                neutral.Fill(ref neutralPose, input.DeltaTime); swinging.Fill(ref pose, input.DeltaTime);
                CheckSwing(neutral.Output.LeftHand, swinging.Output.LeftHand, body.LeftArm);
                CheckSwing(neutral.Output.RightHand, swinging.Output.RightHand, body.RightArm);
                maxSwing = math.max(maxSwing, math.abs(swinging.Output.LeftHand.ShoulderRadians));
                Assert.That(pose.LeftArm.Weight, Is.EqualTo(input.LeftHandHeld != 0 ? 0 : 1));
                Assert.That(pose.RightArm.Weight, Is.EqualTo(input.RightHandHeld != 0 ? 0 : 1));
                CheckArmHints(swinging.Output, pose, body);
            }
            Assert.That(maxSwing, Is.GreaterThan(.05f), "The test must observe real swing.");
        }

        private static void CheckArmHints(in UHPAGaitOutput output, in UHPAPoseInput pose, in UHPABodyData body)
        {
            quaternion carried = math.mul(math.mul(quaternion.RotateY(output.TorsoCounterYawRadians),
                quaternion.RotateX(output.TorsoLeanRadians)), output.PelvisRotation);
            Assert.That(math.distance(pose.LeftArm.BendHint,
                math.mul(carried, output.LeftHand.ElbowInRoot - body.LeftArm.UpperReference)), Is.LessThan(1e-6f));
            Assert.That(math.distance(pose.RightArm.BendHint,
                math.mul(carried, output.RightHand.ElbowInRoot - body.RightArm.UpperReference)), Is.LessThan(1e-6f));
        }

        private static void CheckSwing(in UHPAHandGaitOutput neutral, in UHPAHandGaitOutput swinging,
            in UHPALimbData arm)
        {
            float3 expected = arm.UpperReference + math.mul(quaternion.RotateX(-swinging.ShoulderRadians),
                neutral.TargetInRoot - arm.UpperReference);
            Assert.That(math.distance(expected, swinging.TargetInRoot), Is.LessThan(1e-5f));
            Assert.That(swinging.TargetInRoot.x, Is.EqualTo(neutral.TargetInRoot.x).Within(1e-6f));
        }

        [Test]
        public void ContractsAreBlittable()
        {
            Assert.That(UnsafeUtility.IsBlittable<UHPACrawlState>(), Is.True, nameof(UHPACrawlState));
            Assert.That(UnsafeUtility.IsBlittable<UHPALimbTarget>(), Is.True, nameof(UHPALimbTarget));
            Assert.That(UnsafeUtility.IsBlittable<UHPAPoseInput>(), Is.True, nameof(UHPAPoseInput));
            Assert.That(UnsafeUtility.IsBlittable<UHPAGaitState>(), Is.True, nameof(UHPAGaitState));
            Assert.That(UnsafeUtility.IsBlittable<UHPAGaitInput>(), Is.True, nameof(UHPAGaitInput));
            Assert.That(UnsafeUtility.IsBlittable<UHPAGaitOutput>(), Is.True, nameof(UHPAGaitOutput));
            Assert.That(UnsafeUtility.IsBlittable<UHPAGaitSettings>(), Is.True, nameof(UHPAGaitSettings));
        }

        [Test]
        public void ProfileCaptureClampsAndCountsEveryInvalidField()
        {
            var profile = ScriptableObject.CreateInstance<UHPAGaitProfile>();
            try
            {
                Assert.That(UHPAGaitValidation.Validate(ref settings), Is.Zero);
                Assert.That(profile.Capture(), Is.EqualTo(settings));
                var fields = typeof(UHPAGaitProfile).GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
                int invalid = 0;
                foreach (var field in fields)
                {
                    if (field.FieldType != typeof(float)) continue;
                    Assert.That(field.GetCustomAttribute<UnityEngine.RangeAttribute>(), Is.Not.Null, field.Name);
                    Assert.That(field.GetCustomAttribute<TooltipAttribute>(), Is.Not.Null, field.Name);
                    field.SetValue(profile, float.NaN);
                    invalid++;
                }
                Assert.That(profile.Capture(), Is.EqualTo(settings));
                Assert.That(profile.LastValidationClampCount, Is.EqualTo(invalid));
            }
            finally { UnityEngine.Object.DestroyImmediate(profile); }
        }

        [Test]
        public void SettingsValidationClampsRangesAndOrders()
        {
            settings.Gravity = float.PositiveInfinity;
            settings.RunEnterFroude = .1f;
            settings.RunExitFroude = 2f;
            settings.WalkFrequencyMin = 3f;
            settings.WalkFrequencyMax = .5f;
            settings.FootLiftFraction = -4f;
            Assert.That(UHPAGaitValidation.Validate(ref settings), Is.EqualTo(4));
            Assert.That(settings.Gravity, Is.EqualTo(9.81f));
            Assert.That(settings.RunExitFroude, Is.EqualTo(.1f));
            Assert.That(settings.WalkFrequencyMin, Is.EqualTo(.5f));
            Assert.That(settings.FootLiftFraction, Is.EqualTo(.001f));
            Assert.That(UHPAGaitValidation.Validate(ref settings), Is.Zero);
        }

        [Test]
        public void FroudeSweepRespectsStrideFrequencyAndDutyRanges()
        {
            float length = body.MinimumLegReach;
            for (int i = 0; i <= 600; i++)
            {
                float fr = i * .01f;
                float speed = math.sqrt(fr * settings.Gravity * length);
                foreach (bool running in new[] { false, true })
                {
                    GaitMath.StrideAndFrequency(speed, fr, length, running, new float3(0, 0, speed),
                        settings, out float stride, out float frequency);
                    Assert.That(stride / length, Is.InRange(running ? .8f : .4f, running ? 3.00001f : 2.00001f));
                    Assert.That(frequency, Is.InRange(running ? 1.2f : .6f, running ? 1.8f : 1.2f));
                    Assert.That(GaitMath.Duty(fr, running, settings), Is.InRange(running ? .3f : .55f, running ? .42f : .65f));
                    GaitMath.StrideAndFrequency(speed, fr, length, running, new float3(speed, 0, 0),
                        settings, out float lateral, out _);
                    if (speed > 0f) Assert.That(lateral / length, Is.LessThanOrEqualTo(.60001f));
                    GaitMath.StrideAndFrequency(speed, fr, length, running, new float3(0, 0, -speed),
                        settings, out float backward, out _);
                    if (speed > 0f) Assert.That(backward, Is.EqualTo(stride * .7f).Within(1e-5f));
                }
            }
        }

        [Test]
        public void SwingHasStationaryEndpointsAndPeakAtPointFour()
        {
            // One-sided finite differences converge slowly at zero for the exact power-sine formula.
            const float epsilon = 1e-7f;
            Assert.That(GaitMath.SmootherStep(epsilon) / epsilon, Is.LessThan(1e-5f));
            Assert.That((1f - GaitMath.SmootherStep(1f - .001f)) / .001f, Is.LessThan(.002f));
            Assert.That(GaitMath.SwingLift(epsilon, .4f) / epsilon, Is.LessThan(.01f));
            Assert.That(GaitMath.SwingLift(1f - .0001f, .4f) / .0001f, Is.LessThan(.002f));
            float peak = 0f, max = -1f;
            for (int i = 0; i <= 1000; i++)
            {
                float u = i / 1000f;
                float lift = GaitMath.SwingLift(u, .4f);
                if (lift > max) { max = lift; peak = u; }
            }
            Assert.That(peak, Is.EqualTo(.4f).Within(.002f));
            Assert.That(max, Is.EqualTo(1f).Within(1e-6f));
            Assert.That(GaitMath.SwingLift(0f, .4f), Is.Zero);
            Assert.That(GaitMath.SwingLift(1f, .4f), Is.Zero);
        }

        // An analytic path avoids a different Euler root integrator at each tested frame rate.
        private static void Profile(float t, out float distance, out float speed, out float yaw)
        {
            if (t < .75f) { speed = 1.2f * t / .75f; distance = .5f * speed * t; }
            else if (t < 1.75f) { speed = 1.2f; distance = .45f + 1.2f * (t - .75f); }
            else if (t < 2.25f)
            {
                float x = t - 1.75f;
                speed = 1.2f + 3.2f * x;
                distance = 1.65f + 1.2f * x + 1.6f * x * x;
            }
            else if (t < 3.25f) { speed = 2.8f; distance = 2.65f + 2.8f * (t - 2.25f); }
            else if (t < 4f)
            {
                float x = t - 3.25f;
                speed = 2.8f * (1f - x / .75f);
                distance = 5.45f + 2.8f * x - (1.4f / .75f) * x * x;
            }
            else { speed = 0f; distance = 6.5f; }
            yaw = math.clamp(t - 5f, 0f, .5f) * 1.6f;
        }

        private UHPAGaitState[] RunProfile(int hz, out List<float3> leftLandings, out List<float3> rightLandings)
        {
            var state = new UHPAGaitState();
            var input = Input(1f / hz);
            GaitCycle.Initialize(ref state, body, settings, input);
            var samples = new UHPAGaitState[180];
            leftLandings = new List<float3>();
            rightLandings = new List<float3>();
            for (int frame = 1; frame <= hz * 6; frame++)
            {
                float t = (float)frame / hz;
                Profile(t, out float distance, out float speed, out float yaw);
                input.RootPosition = new float3(0, 0, distance);
                input.RootRotation = quaternion.RotateY(yaw);
                input.ActualVelocity = new float3(0, 0, speed);
                input.YawRate = t > 5f && t <= 5.5f ? 1.6f : 0f;
                input.Running = (byte)(t >= 2.25f && t < 3.25f ? 1 : 0);
                int leftBefore = state.LeftFoot.StepCount, rightBefore = state.RightFoot.StepCount;
                GaitCycle.Step(ref state, body, settings, input, out _);
                if (state.LeftFoot.StepCount > leftBefore) leftLandings.Add(state.LeftFoot.LastPlantPosition);
                if (state.RightFoot.StepCount > rightBefore) rightLandings.Add(state.RightFoot.LastPlantPosition);
                if (frame % (hz / 30) == 0) samples[frame / (hz / 30) - 1] = state;
            }
            return samples;
        }

        [Test]
        public void SixSecondProfileMatchesAtThirtySixtyAndOneTwentyHz()
        {
            var reference = RunProfile(120, out var referenceLeft, out var referenceRight);
            foreach (int hz in new[] { 30, 60 })
            {
                var actual = RunProfile(hz, out var left, out var right);
                Assert.That(actual[179].LeftFoot.StepCount, Is.EqualTo(reference[179].LeftFoot.StepCount));
                Assert.That(actual[179].RightFoot.StepCount, Is.EqualTo(reference[179].RightFoot.StepCount));
                Assert.That(left.Count, Is.EqualTo(actual[179].LeftFoot.StepCount));
                Assert.That(right.Count, Is.EqualTo(actual[179].RightFoot.StepCount));
                Assert.That(left.Count, Is.EqualTo(referenceLeft.Count));
                Assert.That(right.Count, Is.EqualTo(referenceRight.Count));
                for (int step = 0; step < left.Count; step++)
                    Assert.That(math.distance(left[step], referenceLeft[step]), Is.LessThanOrEqualTo(.01f * body.MinimumLegReach));
                for (int step = 0; step < right.Count; step++)
                    Assert.That(math.distance(right[step], referenceRight[step]), Is.LessThanOrEqualTo(.01f * body.MinimumLegReach));
                for (int i = 0; i < actual.Length; i++)
                {
                    Assert.That(actual[i].Mode, Is.EqualTo(reference[i].Mode), $"mode {hz}Hz at {i}");
                    Assert.That(actual[i].DutyFactor, Is.EqualTo(reference[i].DutyFactor).Within(.01f));

                }
            }
            Assert.That(reference[179].LeftFoot.StepCount + reference[179].RightFoot.StepCount, Is.GreaterThan(4));
            Assert.That(reference[179].ResetCount, Is.Zero);
        }

        [Test]
        public void RollChangesByAtMostTwoDegreesAtOneTwentyHz()
        {
            var state = new UHPAGaitState();
            var input = Input();
            GaitCycle.Initialize(ref state, body, settings, input);
            float left = 0f, right = 0f;
            for (int frame = 1; frame <= 720; frame++)
            {
                Profile(frame / 120f, out float distance, out float speed, out float yaw);
                input.RootPosition = new float3(0, 0, distance);
                input.RootRotation = quaternion.RotateY(yaw);
                input.ActualVelocity = new float3(0, 0, speed);
                GaitCycle.Step(ref state, body, settings, input, out _);
                Assert.That(math.degrees(math.abs(state.LeftFoot.RollRadians - left)), Is.LessThanOrEqualTo(2.0001f));
                Assert.That(math.degrees(math.abs(state.RightFoot.RollRadians - right)), Is.LessThanOrEqualTo(2.0001f));
                left = state.LeftFoot.RollRadians;
                right = state.RightFoot.RollRadians;
            }
        }

        [TestCase(1f)]
        [TestCase(-1f)]
        public void SidewaysFeetDoNotCross(float direction)
        {
            var state = new UHPAGaitState();
            var input = Input();
            GaitCycle.Initialize(ref state, body, settings, input);
            float width = math.distance(body.LeftLeg.UpperReference, body.RightLeg.UpperReference);
            for (int i = 1; i <= 600; i++)
            {
                input.RootPosition.x = direction * i * input.DeltaTime * .6f;
                input.ActualVelocity.x = direction * .6f;
                GaitCycle.Step(ref state, body, settings, input, out var output);
                Assert.That(output.RightFoot.ContactPosition.x - output.LeftFoot.ContactPosition.x,
                    Is.GreaterThanOrEqualTo(.5f * width - 1e-5f));
            }
        }

        [Test]
        public void PlantedMaterialContactDoesNotSlideOnStaticPlane()
        {
            var state = new UHPAGaitState();
            var input = Input();
            GaitCycle.Initialize(ref state, body, settings, input);
            for (int i = 1; i <= 600; i++)
            {
                var previous = state;
                input.RootPosition.z = i * input.DeltaTime;
                input.ActualVelocity.z = 1f;
                GaitCycle.Step(ref state, body, settings, input, out _);
                AssertAnchor(previous.LeftFoot, state.LeftFoot);
                AssertAnchor(previous.RightFoot, state.RightFoot);
            }
            Assert.That(state.LeftFoot.StepCount, Is.GreaterThan(0));
            Assert.That(state.RightFoot.StepCount, Is.GreaterThan(0));
        }

        private void AssertAnchor(UHPAFootGaitState previous, UHPAFootGaitState current)
        {
            if (previous.Planted == 0 || current.Planted == 0 || previous.StepCount != current.StepCount) return;
            Assert.That(math.distance(previous.ContactPosition, current.ContactPosition), Is.LessThanOrEqualTo(1e-4f * body.MinimumLegReach));
        }

        [Test]
        public void MovingAndRotatingSupportKeepsLocalAnchorsAndDoesNotDriveGait()
        {
            var state = new UHPAGaitState();
            var input = Input();
            input.SupportId = 17;
            input.HasSupportTransport = 1;
            float3 rootLocal = new float3(2, 0, 1);
            input.RootPosition = rootLocal;
            GaitCycle.Initialize(ref state, body, settings, input);
            float3 left = state.LeftFoot.AnchorLocalPosition;
            float3 right = state.RightFoot.AnchorLocalPosition;
            for (int i = 1; i <= 480; i++)
            {
                float3 beforePosition = input.SupportPosition;
                quaternion beforeRotation = input.SupportRotation;
                float3 beforeRoot = input.RootPosition;
                input.SupportPosition = new float3(i * input.DeltaTime * .3f, 0, 0);
                input.SupportRotation = quaternion.RotateY(i * input.DeltaTime * .5f);
                input.SupportDeltaRotation = math.mul(input.SupportRotation, math.inverse(beforeRotation));
                input.SupportDeltaPosition = input.SupportPosition - math.mul(input.SupportDeltaRotation, beforePosition);
                input.RootPosition = input.SupportPosition + math.mul(input.SupportRotation, rootLocal);
                input.RootRotation = input.SupportRotation;
                input.ActualVelocity = input.SupportVelocity = (input.RootPosition - beforeRoot) / input.DeltaTime;
                input.YawRate = input.SupportYawRate = .5f;
                input.GroundPoint = input.SupportPosition;
                GaitCycle.Step(ref state, body, settings, input, out var output);
                Assert.That(math.distance(math.mul(math.inverse(input.SupportRotation), output.LeftFoot.ContactPosition
                    - input.SupportPosition), left), Is.LessThanOrEqualTo(1e-4f * body.MinimumLegReach));
                Assert.That(math.distance(math.mul(math.inverse(input.SupportRotation), output.RightFoot.ContactPosition
                    - input.SupportPosition), right), Is.LessThanOrEqualTo(1e-4f * body.MinimumLegReach));
                Assert.That(output.Mode, Is.EqualTo(UHPAGaitMode.Idle));
                Assert.That(output.LeftFoot.Planted, Is.EqualTo(1));
                Assert.That(output.RightFoot.Planted, Is.EqualTo(1));
            }
            Assert.That(state.LeftFoot.StepCount + state.RightFoot.StepCount, Is.Zero);
            Assert.That(state.ResetCount, Is.Zero);
            Assert.That(state.Phase, Is.Zero);
        }

        [Test]
        public void StopFinishesWithBothFeetNearNeutral()
        {
            var state = new UHPAGaitState();
            var input = Input();
            GaitCycle.Initialize(ref state, body, settings, input);
            for (int i = 1; i <= 1200; i++)
            {
                input.RootPosition.z = math.min(i, 240) * input.DeltaTime * 2.5f;
                input.ActualVelocity.z = i < 240 ? 2.5f : 0f;
                input.Running = (byte)(i < 240 ? 1 : 0);
                GaitCycle.Step(ref state, body, settings, input, out _);
            }
            Assert.That(state.Transition, Is.EqualTo(UHPAGaitTransition.Rest));
            Assert.That(state.LeftFoot.Planted, Is.EqualTo(1));
            Assert.That(state.RightFoot.Planted, Is.EqualTo(1));
            Assert.That(math.distance(state.LeftFoot.ContactPosition, input.RootPosition + body.LeftLeg.ContactReference),
                Is.LessThanOrEqualTo(settings.SettleFraction * body.MinimumLegReach + 1e-5f));
            Assert.That(math.distance(state.RightFoot.ContactPosition, input.RootPosition + body.RightLeg.ContactReference),
                Is.LessThanOrEqualTo(settings.SettleFraction * body.MinimumLegReach + 1e-5f));
        }

        [Test]
        public void WalkingOffAfterATurnKeepsTheOpenSwing()
        {
            // Walk, stop, turn 180 deg on the spot, then walk off after a varying pause (the gait showcase
            // route). A settle step still in the air must continue its swing; restarting the cycle used to put
            // that foot's phase into stance and plant it at once (swing progress 0.06 -> 1 in a frame).
            float speed = math.sqrt(.2f * settings.Gravity * body.MinimumLegReach);
            float dt = 1f / 120f;
            int turnFrames = (int)(1.25f / dt);
            for (int pause = 6; pause <= 120; pause += 6)
            {
                var state = new UHPAGaitState();
                var input = Input(dt);
                GaitCycle.Initialize(ref state, body, settings, input);
                float3 position = 0f;
                float yaw = 0f;
                int stopAt = 240, turnAt = stopAt + 120, walkAt = turnAt + turnFrames + pause;
                for (int i = 1; i <= walkAt + 240; i++)
                {
                    bool walking = i < stopAt || i >= walkAt;
                    bool turning = i >= turnAt && i < turnAt + turnFrames;
                    float yawRate = turning ? math.PI / (turnFrames * dt) : 0f;
                    yaw += yawRate * dt;
                    var rotation = quaternion.RotateY(yaw);
                    float3 velocity = walking ? math.mul(rotation, new float3(0, 0, speed)) : 0f;
                    position += velocity * dt;
                    input.RootPosition = position;
                    input.RootRotation = rotation;
                    input.ActualVelocity = velocity;
                    input.YawRate = yawRate;
                    var before = state;
                    GaitCycle.Step(ref state, body, settings, input, out _);
                    foreach (bool left in new[] { true, false })
                    {
                        var was = left ? before.LeftFoot : before.RightFoot;
                        var now = left ? state.LeftFoot : state.RightFoot;
                        if (was.Planted == 0 && now.Planted != 0)
                            Assert.That(was.SwingProgress, Is.GreaterThan(.5f), $"pause {pause} frame {i}: swing planted early");
                    }
                }
            }
        }

        [Test]
        public void RootJumpResetsSoftlyAndAlwaysEmitsFinitePose()
        {
            var state = new UHPAGaitState();
            var input = Input();
            GaitCycle.Initialize(ref state, body, settings, input);
            float3 before = state.LastOutput.LeftFoot.Position;
            input.RootPosition.z += body.MinimumLegReach;
            GaitCycle.Step(ref state, body, settings, input, out var output);
            Assert.That(state.ResetCount, Is.EqualTo(1));
            Assert.That(state.Transition, Is.EqualTo(UHPAGaitTransition.Resetting));
            Assert.That(math.distance(output.LeftFoot.Position, before), Is.LessThan(body.MinimumLegReach * .1f));
            for (int i = 0; i < 30; i++) GaitCycle.Step(ref state, body, settings, input, out output);
            Assert.That(state.ResetCount, Is.EqualTo(1));
            Assert.That(output.LeftFoot.Planted, Is.EqualTo(1));
            Assert.That(math.all(math.isfinite(output.LeftFoot.Position)), Is.True);
            Assert.That(math.all(math.isfinite(output.PelvisRotation.value)), Is.True);
        }

        [Test]
        public void InvalidInputPreservesEntireLastOutputAndIncrementsStateCounter()
        {
            var state = new UHPAGaitState();
            var input = Input();
            GaitCycle.Initialize(ref state, body, settings, input);
            GaitCycle.Step(ref state, body, settings, input, out var valid);
            input.ActualVelocity.x = float.NaN;
            GaitCycle.Step(ref state, body, settings, input, out var invalid);
            Assert.That(invalid, Is.EqualTo(valid));
            Assert.That(state.NonFiniteInputCount, Is.EqualTo(1));
            input = Input();
            input.LeftGroundHit = new UHPAGroundHit { Valid = 1, Point = new float3(float.PositiveInfinity), Normal = new float3(0, 1, 0) };
            GaitCycle.Step(ref state, body, settings, input, out invalid);
            Assert.That(invalid, Is.EqualTo(valid));
            Assert.That(state.NonFiniteInputCount, Is.EqualTo(2));
        }

        [Test]
        public void IndependentHitsProjectContactsAndHeldHandsHaveZeroWeight()
        {
            var state = new UHPAGaitState();
            var input = Input();
            input.LeftGroundHit = new UHPAGroundHit { Valid = 1, Point = new float3(0, .05f, 0), Normal = new float3(0, 1, 0) };
            input.RightGroundHit = new UHPAGroundHit { Valid = 1, Point = new float3(0, -.03f, 0), Normal = new float3(0, 1, 0) };
            input.LeftHandHeld = 1;
            GaitCycle.Initialize(ref state, body, settings, input);
            Assert.That(state.LastOutput.LeftFoot.ContactPosition.y, Is.EqualTo(.05f).Within(1e-6f));
            Assert.That(state.LastOutput.RightFoot.ContactPosition.y, Is.EqualTo(-.03f).Within(1e-6f));
            Assert.That(state.LastOutput.LeftHand.Weight, Is.Zero);
            Assert.That(state.LastOutput.RightHand.Weight, Is.EqualTo(1));
        }

        [Test]
        public void StartUsesTrailingFootAndTieUsesLeft()
        {
            var state = new UHPAGaitState();
            var input = Input();
            GaitCycle.Initialize(ref state, body, settings, input);
            input.ActualVelocity.z = 1f;
            for (int i = 0; i < 40 && state.Transition == UHPAGaitTransition.Rest; i++)
            {
                input.RootPosition.z += input.DeltaTime;
                GaitCycle.Step(ref state, body, settings, input, out _);
            }
            Assert.That(state.LeftFoot.Planted, Is.Zero);
            Assert.That(state.RightFoot.Planted, Is.EqualTo(1));
            GaitCycle.Initialize(ref state, body, settings, Input());
            state.RightFoot.ContactPosition.z -= .1f;
            for (int i = 0; i < 40 && state.Transition == UHPAGaitTransition.Rest; i++)
            {
                input.RootPosition.z += input.DeltaTime;
                GaitCycle.Step(ref state, body, settings, input, out _);
            }
            Assert.That(state.RightFoot.Planted, Is.Zero);
            Assert.That(state.LeftFoot.Planted, Is.EqualTo(1));
        }

        [Test]
        public void PhaseAdvanceTakesTheLargerOfTravelAndTurningDemand()
        {
            float stride = 1.2f * body.MinimumLegReach;
            float hipArc = GaitMath.HipWidth(body) * .5f;
            // Walking a curve: travel dominates, the turn adds only its hip arc (cadence unchanged).
            float distance = .1f * body.MinimumLegReach, yaw = .02f;
            Assert.That(GaitMath.PhaseAdvance(distance, yaw, body, stride), Is.EqualTo((distance + yaw * hipArc) / stride).Within(1e-6f));
            // Turning on the spot: one step per TurnStepRadians, two steps per cycle.
            Assert.That(GaitMath.PhaseAdvance(0f, math.PI, body, stride), Is.EqualTo(.5f * math.PI / GaitMath.TurnStepRadians).Within(1e-5f));
        }

        [Test]
        public void HalfTurnOnTheSpotTakesTwoToThreeStepsWithoutCrossingOrSlipping()
        {
            // Young adults turn 180 deg in 2-3 steps (GaitMath.TurnStepRadians). The stance feet stay on
            // their own sides of the body and planted material contacts do not slide.
            var state = new UHPAGaitState();
            var input = Input();
            GaitCycle.Initialize(ref state, body, settings, input);
            float rate = math.radians(144f), yaw = 0f;
            int liftoffs = 0;
            var previous = state;
            for (int i = 0; i < 400; i++)
            {
                bool turning = yaw < math.PI;
                input.YawRate = turning ? rate : 0f;
                if (turning) yaw = math.min(math.PI, yaw + rate * input.DeltaTime);
                input.RootRotation = quaternion.RotateY(yaw);
                GaitCycle.Step(ref state, body, settings, input, out _);
                foreach (bool left in new[] { true, false })
                {
                    var foot = left ? state.LeftFoot : state.RightFoot;
                    var before = left ? previous.LeftFoot : previous.RightFoot;
                    if (turning && before.Planted != 0 && foot.Planted == 0) liftoffs++;
                    if (foot.Planted != 0 && before.Planted != 0 && foot.StepCount == before.StepCount)
                        Assert.That(math.distance(foot.ContactPosition, before.ContactPosition), Is.LessThan(1e-5f), "planted slip");
                }
                if (state.LeftFoot.Planted != 0 && state.RightFoot.Planted != 0)
                {
                    var inverse = math.inverse(input.RootRotation);
                    float lx = math.mul(inverse, state.LeftFoot.ContactPosition - input.RootPosition).x;
                    float rx = math.mul(inverse, state.RightFoot.ContactPosition - input.RootPosition).x;
                    Assert.That(lx, Is.LessThan(rx), $"feet crossed at frame {i}");
                }
                previous = state;
            }
            Assert.That(liftoffs, Is.InRange(2, 3));
        }

        [Test]
        public void TurnWaitsForHeadingThresholdAndTargetsNeutralAtTouchdown()
        {
            var state = new UHPAGaitState();
            var input = Input();
            GaitCycle.Initialize(ref state, body, settings, input);
            input.RootRotation = quaternion.RotateY(math.radians(10f));
            input.YawRate = .2f;
            GaitCycle.Step(ref state, body, settings, input, out _);
            Assert.That(state.LeftFoot.Planted, Is.EqualTo(1));
            Assert.That(state.RightFoot.Planted, Is.EqualTo(1));
            for (int i = 0; i < 240 && state.LeftFoot.Planted != 0; i++)
            {
                input.RootRotation = math.mul(quaternion.RotateY(input.DeltaTime * .5f), input.RootRotation);
                input.YawRate = .5f;
                GaitCycle.Step(ref state, body, settings, input, out _);
            }
            Assert.That(state.LeftFoot.Planted, Is.Zero);
            // The foot aims at the neutral stance of the body as it will face at touchdown: the rest of
            // the swing lasts its share of one turning cycle (two steps of GaitMath.TurnStepRadians).
            float remaining = (1f - state.LeftFoot.SwingProgress) * (1f - state.DutyFactor)
                * 2f * GaitMath.TurnStepRadians / input.YawRate;
            float3 expected = math.mul(math.mul(quaternion.RotateY(input.YawRate * remaining), input.RootRotation),
                body.LeftLeg.ContactReference);
            expected.y = 0f;
            Assert.That(math.distance(state.LeftFoot.LandingTarget, expected), Is.LessThan(.001f * body.MinimumLegReach));
        }

        [Test]
        public void OffsetVisualOriginKeepsTheSamePelvisHeightThroughFlightAndRest()
        {
            const float shift = .9261f;
            rig.Binding[UHPA.Anatomy.BoneRole.Hips].position += Vector3.up * shift;
            using (var shifted = UHPARigData.Bake(HumanoidMeasurements.Capture(rig.Binding)))
            {
                var originalState = new UHPAGaitState();
                var shiftedState = new UHPAGaitState();
                var input = Input();
                int flightSamples = 0;
                for (int i = 0; i < 1200; i++)
                {
                    float speed = i >= 120 && i < 720 ? math.sqrt(.8f * settings.Gravity * body.MinimumLegReach) : 0f;
                    input.ActualVelocity = new float3(0, 0, speed);
                    input.RootPosition += input.ActualVelocity * input.DeltaTime;
                    input.Running = (byte)(speed > 0f ? 1 : 0);
                    var moved = input;
                    moved.RootPosition.y -= shift;
                    GaitCycle.Step(ref originalState, body, settings, input, out var a);
                    GaitCycle.Step(ref shiftedState, shifted.Body, settings, moved, out var b);
                    Assert.That(math.distance(a.PelvisOffsetInRoot, b.PelvisOffsetInRoot), Is.LessThan(1e-4f));
                    Assert.That(math.distance(a.LeftFoot.Position, b.LeftFoot.Position), Is.LessThan(1e-4f));
                    if (originalState.LeftFoot.Planted == 0 && originalState.RightFoot.Planted == 0) flightSamples++;
                }
                Assert.That(flightSamples, Is.GreaterThan(10));
            }
        }

        [Test]
        public void SoleClearanceUsesEachFeetAuthoritativeProbePlane()
        {
            var input = Input();
            var state = new UHPAGaitState();
            GaitCycle.Step(ref state, body, settings, input, out _);
            var contact = state.LeftFoot.ContactPosition;
            input.LeftGroundHit = new UHPAGroundHit
            { Point = new float3(0, .01f * body.MinimumLegReach, 0), Normal = input.GroundNormal, Valid = 1 };
            input.RightGroundHit = new UHPAGroundHit
            { Point = float3.zero, Normal = input.GroundNormal, Valid = 1 };
            GaitCycle.Step(ref state, body, settings, input, out var output);
            Assert.That(FootClearance.MinimumHeight(output.LeftFoot.Position, output.LeftFoot.Rotation,
                body.LeftLeg, settings.FootLengthHeightFraction * body.Height,
                input.LeftGroundHit.Point, input.LeftGroundHit.Normal), Is.GreaterThanOrEqualTo(-1e-5f));
            Assert.That(FootClearance.MinimumHeight(output.RightFoot.Position, output.RightFoot.Rotation,
                body.RightLeg, settings.FootLengthHeightFraction * body.Height,
                input.RightGroundHit.Point, input.RightGroundHit.Normal), Is.GreaterThanOrEqualTo(-1e-5f));
            Assert.That(math.distance(contact, state.LeftFoot.ContactPosition), Is.LessThan(1e-5f));
        }

        [Test]
        public void PelvisCountsPerFootSupportHeightOnceDuringWalking()
        {
            var baseline = new UHPAGaitState();
            var raised = new UHPAGaitState();
            var input = Input();
            float height = .02f * body.MinimumLegReach;
            for (int i = 0; i < 600; i++)
            {
                input.ActualVelocity = i >= 60 && i < 420
                    ? new float3(0, 0, math.sqrt(.2f * settings.Gravity * body.MinimumLegReach)) : float3.zero;
                input.RootPosition += input.ActualVelocity * input.DeltaTime;
                var sample = input;
                sample.GroundPoint.y += height;
                sample.LeftGroundHit = sample.RightGroundHit = new UHPAGroundHit
                { Point = sample.GroundPoint, Normal = sample.GroundNormal, Valid = 1 };
                GaitCycle.Step(ref baseline, body, settings, input, out var a);
                GaitCycle.Step(ref raised, body, settings, sample, out var b);
                Assert.That(b.PelvisOffsetInRoot.y - a.PelvisOffsetInRoot.y,
                    Is.EqualTo(height).Within(1e-4f), "support height must be added once");
            }
        }

        [Test]
        public void ExcessiveRunStrideRaisesCadenceWithoutExceedingPelvisDropBudget()
        {
            var state = new UHPAGaitState();
            var input = Input();
            float speed = math.sqrt(3f * settings.Gravity * body.MinimumLegReach);
            int raisedCadence = 0;
            for (int i = 0; i < 1200; i++)
            {
                input.ActualVelocity = new float3(0, 0, speed);
                input.Running = 1;
                input.RootPosition += input.ActualVelocity * input.DeltaTime;
                GaitCycle.Step(ref state, body, settings, input, out var output);
                float ground = GaitMath.GroundHeightInRoot(body, input);
                Assert.That(output.PelvisOffsetInRoot.y,
                    Is.GreaterThanOrEqualTo(ground - settings.MaxPelvisDropFraction * body.MinimumLegReach - 1e-5f));
                if (i < 240) continue;
                if (state.Frequency > settings.RunFrequencyMax) raisedCadence++;
                Assert.That(state.Stride, Is.LessThan(settings.RunStrideMaxFraction * body.MinimumLegReach));
                foreach (bool left in new[] { true, false })
                {
                    var foot = left ? state.LeftFoot : state.RightFoot;
                    if (foot.Planted == 0) continue;
                    var leg = left ? body.LeftLeg : body.RightLeg;
                    var target = left ? output.LeftFoot : output.RightFoot;
                    float3 hip = input.RootPosition + body.HipsReference + output.PelvisOffsetInRoot
                        + math.mul(output.PelvisRotation, leg.UpperReference - body.HipsReference);
                    Assert.That(math.distance(hip, target.Position), Is.LessThanOrEqualTo(leg.Reach + 1e-5f));
                }
            }
            Assert.That(raisedCadence, Is.GreaterThan(100));
        }

        [TestCase(.8f)]
        [TestCase(3f)]
        public void RunningPelvisHeightHasNoContactSwitchSnaps(float froude)
        {
            // Peak vertical ground reaction in running is ~2.5-3 body weights (Cavanagh & Lafortune 1980),
            // so the body's vertical acceleration stays near 2 g. Planted-only reach bounds snapped at ~150 g.
            var state = new UHPAGaitState();
            var input = Input();
            float speed = math.sqrt(froude * settings.Gravity * body.MinimumLegReach);
            float older = 0, previous = 0, worst = 0;
            for (int i = 0; i < 1200; i++)
            {
                input.ActualVelocity = new float3(0, 0, speed);
                input.Running = 1;
                input.RootPosition += input.ActualVelocity * input.DeltaTime;
                GaitCycle.Step(ref state, body, settings, input, out var output);
                float y = output.PelvisOffsetInRoot.y;
                if (i >= 242)
                    worst = math.max(worst, math.abs(y - 2f * previous + older) / (input.DeltaTime * input.DeltaTime));
                older = previous;
                previous = y;
            }
            Assert.That(worst, Is.LessThanOrEqualTo(3f * settings.Gravity));
        }

        [Test]
        public void WalkRunTransitionsKeepPelvisHeightAndArmSwingContinuous()
        {
            // Accelerate from a slow walk into a run and back; duty factor eases across 0.5 after each
            // mode switch, so the walk/run blends must stay continuous through switch and easing.
            var state = new UHPAGaitState();
            var input = Input();
            GaitCycle.Initialize(ref state, body, settings, input);
            float older = 0, previous = 0, worst = 0;
            float armOlder = 0, armPrevious = 0, armWorst = 0;
            int runFrames = 0, frames = 1440;
            for (int i = 0; i < frames; i++)
            {
                float t = (float)i / frames;
                float froude = math.lerp(.2f, 1.2f, math.sin(math.PI * t));
                float speed = math.sqrt(froude * settings.Gravity * body.MinimumLegReach);
                input.ActualVelocity = new float3(0, 0, speed);
                input.RootPosition += input.ActualVelocity * input.DeltaTime;
                GaitCycle.Step(ref state, body, settings, input, out var output);
                if (state.Mode == UHPAGaitMode.Run) runFrames++;
                float y = output.PelvisOffsetInRoot.y, arm = state.LeftArmRadians;
                // Frames with running weight (duty below 0.5) cover both switches and the duty easing;
                // walking-only frames are covered by the walking tests.
                if (i >= 2 && state.DutyFactor < .5f)
                    worst = math.max(worst, math.abs(y - 2f * previous + older) / (input.DeltaTime * input.DeltaTime));
                if (i >= 242)
                    armWorst = math.max(armWorst, math.abs(arm - 2f * armPrevious + armOlder) / (input.DeltaTime * input.DeltaTime));
                older = previous;
                previous = y;
                armOlder = armPrevious;
                armPrevious = arm;
            }
            Assert.That(runFrames, Is.GreaterThan(120));
            // Switch snaps were ~1850 m/s2 (pelvis) and a one-frame 18->35 deg arm amplitude step. The
            // transition may not be rougher than steady gait on either side: the running bound (3 g)
            // or steady walking just below the run threshold, whose double-support leg swap is a
            // separate walking-model limitation; arm swing no rougher than steady walking or running.
            var walking = SteadyAcceleration(.9f * settings.RunExitFroude, false);
            var running = SteadyAcceleration(1.2f, true);
            Assert.That(worst, Is.LessThanOrEqualTo(math.max(3f * settings.Gravity, walking.x)));
            // Humans switch walk/run within one step (Segers et al. 2006): the amplitude change dA may
            // take a SmootherStep over one running step T, adding at most 5.77 dA/T^2 + 2 w 1.875 dA/T
            // (product rule on -A(t) sin(w t)) to steady swing. Slowest cadence: longest T, tightest bound.
            float frequency = settings.RunFrequencyMin;
            float step = .5f / frequency, omega = 2f * math.PI * frequency;
            float change = math.radians(settings.RunArmDegrees) - GaitMath.ArmAmplitudeRadians(UHPAGaitMode.Walk, settings.RunEnterFroude, settings);
            float oneStep = 5.77f * change / (step * step) + 2f * omega * 1.875f * change / step;
            Assert.That(armWorst, Is.LessThanOrEqualTo(math.max(walking.y, running.y) + oneStep));
        }

        /// <summary>Worst pelvis-height (x, m/s2) and arm-swing (y, rad/s2) accelerations in steady gait.</summary>
        private float2 SteadyAcceleration(float froude, bool run)
        {
            var state = new UHPAGaitState();
            var input = Input();
            GaitCycle.Initialize(ref state, body, settings, input);
            float speed = math.sqrt(froude * settings.Gravity * body.MinimumLegReach);
            float older = 0, previous = 0, armOlder = 0, armPrevious = 0;
            float2 worst = 0;
            float dt2 = input.DeltaTime * input.DeltaTime;
            for (int i = 0; i < 1200; i++)
            {
                input.ActualVelocity = new float3(0, 0, speed);
                input.Running = (byte)(run ? 1 : 0);
                input.RootPosition += input.ActualVelocity * input.DeltaTime;
                GaitCycle.Step(ref state, body, settings, input, out var output);
                float y = output.PelvisOffsetInRoot.y, arm = state.LeftArmRadians;
                if (i >= 242)
                    worst = math.max(worst, new float2(math.abs(y - 2f * previous + older), math.abs(arm - 2f * armPrevious + armOlder)) / dt2);
                older = previous; previous = y;
                armOlder = armPrevious; armPrevious = arm;
            }
            return worst;
        }

        [Test]
        public void RunningLandingLeadsTheRootAtTouchdownAndKeepsPlantedLegsReachable()
        {
            var state = new UHPAGaitState();
            var input = Input();
            float speed = math.sqrt(.8f * settings.Gravity * body.MinimumLegReach);
            int landings = 0, plantedSamples = 0, flightSamples = 0;
            for (int i = 0; i < 1200; i++)
            {
                input.ActualVelocity = new float3(0, 0, speed);
                input.Running = 1;
                input.RootPosition += input.ActualVelocity * input.DeltaTime;
                var previous = state;
                GaitCycle.Step(ref state, body, settings, input, out var output);
                if (i < 240) continue;
                CheckPlantedReach(state.LeftFoot, previous.LeftFoot, body.LeftLeg, output.LeftFoot,
                    body, output, input, settings, ref plantedSamples);
                CheckPlantedReach(state.RightFoot, previous.RightFoot, body.RightLeg, output.RightFoot,
                    body, output, input, settings, ref plantedSamples);
                if (state.LeftFoot.Planted == 0 && state.RightFoot.Planted == 0) flightSamples++;
                if (state.LeftFoot.StepCount == previous.LeftFoot.StepCount) continue;
                float actualLead = state.LeftFoot.ContactPosition.z - input.RootPosition.z - body.LeftLeg.ContactReference.z;
                float predictedLead = .5f * state.DutyFactor * state.Stride;
                // One integration/sample interval and startup smoothing can shift touchdown slightly.
                Assert.That(actualLead, Is.EqualTo(predictedLead).Within(.06f * body.MinimumLegReach));
                landings++;
            }
            Assert.That(landings, Is.GreaterThan(3));
            Assert.That(plantedSamples, Is.GreaterThan(100));
            Assert.That(flightSamples, Is.GreaterThan(10));
        }

        private static void CheckPlantedReach(in UHPAFootGaitState foot, in UHPAFootGaitState previous,
            in UHPALimbData leg, in UHPAFootGaitOutput target, in UHPABodyData body,
            in UHPAGaitOutput output, in UHPAGaitInput input, in UHPAGaitSettings settings,
            ref int samples)
        {
            if (foot.Planted == 0) return;
            if (previous.Planted != 0 && previous.StepCount == foot.StepCount)
                Assert.That(math.distance(foot.ContactPosition, previous.ContactPosition), Is.LessThan(1e-5f));
            float3 hip = input.RootPosition + body.HipsReference + output.PelvisOffsetInRoot
                + math.mul(output.PelvisRotation, leg.UpperReference - body.HipsReference);
            Assert.That(math.distance(hip, target.Position),
                Is.LessThanOrEqualTo(settings.LegExtensionLimit * body.MinimumLegReach + 1e-5f));
            samples++;
        }

        [Test]
        public void FrozenLandingAnchorMovesOnlyWithItsSupport()
        {
            var state = new UHPAGaitState();
            var input = Input();
            input.SupportId = 23;
            input.HasSupportTransport = 1;
            GaitCycle.Initialize(ref state, body, settings, input);
            for (int i = 0; i < 600 && (state.LeftFoot.TargetFrozen == 0 || state.LeftFoot.Planted != 0); i++)
            {
                input.RootPosition.z += input.DeltaTime;
                input.ActualVelocity.z = 1f;
                GaitCycle.Step(ref state, body, settings, input, out _);
            }
            Assert.That(state.LeftFoot.TargetFrozen, Is.EqualTo(1));
            Assert.That(state.LeftFoot.Planted, Is.Zero);
            float3 frozen = state.LeftFoot.LandingLocalPosition;
            float3 liftoff = state.LeftFoot.LiftoffLocalPosition;
            input.SupportPosition = new float3(.01f, 0, 0);
            input.SupportRotation = quaternion.RotateY(.01f);
            input.SupportDeltaPosition = input.SupportPosition;
            input.SupportDeltaRotation = input.SupportRotation;
            input.SupportVelocity = new float3(1.2f, 0, 0);
            input.ActualVelocity += input.SupportVelocity;
            input.RootPosition = input.SupportPosition + math.mul(input.SupportRotation, input.RootPosition);
            input.RootRotation = input.SupportRotation;
            GaitCycle.Step(ref state, body, settings, input, out _);
            Assert.That(state.LeftFoot.Planted, Is.Zero);
            Assert.That(math.distance(state.LeftFoot.LandingLocalPosition, frozen), Is.LessThan(1e-5f));
            Assert.That(math.distance(state.LeftFoot.LiftoffLocalPosition, liftoff), Is.LessThan(1e-5f));
            Assert.That(math.distance(state.LeftFoot.LandingTarget,
                input.SupportPosition + math.mul(input.SupportRotation, frozen)), Is.LessThan(1e-5f));
        }

        [Test]
        public void FirstInvalidSampleIsCountedOnceAndOverflowIsRejected()
        {
            var state = new UHPAGaitState();
            var input = Input();
            input.ActualVelocity.x = float.NaN;
            GaitCycle.Step(ref state, body, settings, input, out var fallback);
            Assert.That(state.NonFiniteInputCount, Is.EqualTo(1));
            Assert.That(math.all(math.isfinite(fallback.LeftFoot.Position)), Is.True);
            input = Input();
            input.ActualVelocity = new float3(float.MaxValue);
            GaitCycle.Step(ref state, body, settings, input, out var overflow);
            Assert.That(overflow, Is.EqualTo(fallback));
            Assert.That(state.NonFiniteInputCount, Is.EqualTo(2));
        }

        [Test]
        public void RunModeUsesHysteresisAndControllerOverride()
        {
            var state = new UHPAGaitState();
            var input = Input();
            GaitCycle.Initialize(ref state, body, settings, input);
            float[] speeds = { .5f, .6f, .5f, .4f };
            UHPAGaitMode[] expectedModes = { UHPAGaitMode.Walk, UHPAGaitMode.Run, UHPAGaitMode.Run, UHPAGaitMode.Walk };
            for (int sample = 0; sample < speeds.Length; sample++)
            {
                float fr = speeds[sample];
                float speed = math.sqrt(fr * settings.Gravity * body.MinimumLegReach);
                for (int frame = 0; frame < 240; frame++)
                {
                    input.ActualVelocity.z = speed;
                    input.RootPosition.z += speed * input.DeltaTime;
                    GaitCycle.Step(ref state, body, settings, input, out _);
                }
                Assert.That(state.Mode, Is.EqualTo(expectedModes[sample]));
            }
            input.Running = 1;
            GaitCycle.Step(ref state, body, settings, input, out _);
            Assert.That(state.Mode, Is.EqualTo(UHPAGaitMode.Run));
        }

        [Test]
        public void HeelRollKeepsTheFallbackHeelPivotFixed()
        {
            var state = new UHPAGaitState();
            var input = Input();
            GaitCycle.Initialize(ref state, body, settings, input);
            for (int i = 0; i < 1000; i++)
            {
                input.ActualVelocity.z = 1f;
                input.RootPosition.z += input.DeltaTime;
                GaitCycle.Step(ref state, body, settings, input, out var output);
                if (state.LeftFoot.Planted == 0 || state.LeftFoot.Pivot != UHPAFootPivot.Heel
                    || state.LeftFoot.RollRadians <= .001f || state.LeftFoot.StepCount == 0) continue;
                float3 heelInRoot = body.LeftLeg.ContactReference - new float3(0, 0, .5f * settings.FootLengthHeightFraction * body.Height);
                quaternion frame = math.mul(state.LeftFoot.ContactRotation, math.inverse(body.LeftLeg.EndRotationInRoot));
                float3 expected = state.LeftFoot.ContactPosition + math.mul(frame, heelInRoot - body.LeftLeg.ContactReference);
                float3 actual = output.LeftFoot.Position + math.mul(math.mul(output.LeftFoot.Rotation,
                    math.inverse(body.LeftLeg.EndRotationInRoot)), heelInRoot - body.LeftLeg.EndReference);
                Assert.That(math.distance(actual, expected), Is.LessThan(1e-5f));
                return;
            }
            Assert.Fail("No heel strike was observed.");
        }

        [Test]
        public void AnkleTargetsStayContinuousAcrossLiftoffAndLanding()
        {
            var state = new UHPAGaitState();
            var input = Input(1f / 2400f);
            GaitCycle.Initialize(ref state, body, settings, input);
            var previous = state.LastOutput;
            int liftoffs = 0, landings = 0;
            for (int frame = 1; frame <= 9600; frame++)
            {
                float speed = frame < 4800 ? 1.2f : 2.8f;
                input.ActualVelocity.z = speed;
                input.RootPosition.z += speed * input.DeltaTime;
                input.Running = (byte)(frame < 4800 ? 0 : 1);
                GaitCycle.Step(ref state, body, settings, input, out var output);
                // At tiny dt, several-centimetre pivot jumps cannot hide behind ordinary swing speed.
                Assert.That(math.distance(previous.LeftFoot.Position, output.LeftFoot.Position),
                    Is.LessThan(.01f * body.MinimumLegReach), $"left ankle at {frame}");
                Assert.That(math.distance(previous.RightFoot.Position, output.RightFoot.Position),
                    Is.LessThan(.01f * body.MinimumLegReach), $"right ankle at {frame}");
                if (previous.LeftFoot.Planted != 0 && output.LeftFoot.Planted == 0) liftoffs++;
                if (previous.LeftFoot.Planted == 0 && output.LeftFoot.Planted != 0) landings++;
                previous = output;
            }
            Assert.That(liftoffs, Is.GreaterThanOrEqualTo(2));
            Assert.That(landings, Is.GreaterThanOrEqualTo(2));
        }

        [Test]
        public void RootJumpDuringToeOffPreservesTheRenderedAnkle()
        {
            var state = new UHPAGaitState();
            var input = Input();
            GaitCycle.Initialize(ref state, body, settings, input);
            for (int frame = 0; frame < 1200; frame++)
            {
                input.ActualVelocity.z = 1.2f;
                input.RootPosition.z += 1.2f * input.DeltaTime;
                GaitCycle.Step(ref state, body, settings, input, out var before);
                if (state.LeftFoot.Planted == 0 || state.LeftFoot.RollRadians > -.2f) continue;
                input.RootPosition.z += body.MinimumLegReach;
                GaitCycle.Step(ref state, body, settings, input, out var after);
                Assert.That(state.ResetCount, Is.EqualTo(1));
                Assert.That(math.distance(after.LeftFoot.Position, before.LeftFoot.Position),
                    Is.LessThan(.005f * body.MinimumLegReach));
                return;
            }
            Assert.Fail("No toe-off pose was observed.");
        }

        [Test]
        public void GaitKernelRunsInBurstJob()
        {
            using (var results = new NativeArray<UHPAGaitOutput>(1, Allocator.TempJob))
            {
                new GaitSmokeJob { Body = body, Settings = settings, Results = results }.Schedule().Complete();
                Assert.That(math.all(math.isfinite(results[0].LeftFoot.Position)), Is.True);
                Assert.That(results[0].LeftFoot.Weight, Is.EqualTo(1));
                Assert.That(results[0].ResetCount, Is.Zero);
            }
        }
    }

    [BurstCompile(CompileSynchronously = true)]
    internal struct GaitSmokeJob : IJob
    {
        public UHPABodyData Body;
        public UHPAGaitSettings Settings;
        [WriteOnly] public NativeArray<UHPAGaitOutput> Results;

        public void Execute()
        {
            var state = new UHPAGaitState();
            var input = new UHPAGaitInput
            {
                RootRotation = quaternion.identity,
                GroundNormal = new float3(0, 1, 0),
                DeltaTime = 1f / 60f
            };
            GaitCycle.Initialize(ref state, Body, Settings, input);
            UHPAGaitOutput output = default;
            for (int i = 0; i < 60; i++)
            {
                input.RootPosition.z += .01f;
                input.ActualVelocity.z = .6f;
                GaitCycle.Step(ref state, Body, Settings, input, out output);
            }
            Results[0] = output;
        }
    }
}
