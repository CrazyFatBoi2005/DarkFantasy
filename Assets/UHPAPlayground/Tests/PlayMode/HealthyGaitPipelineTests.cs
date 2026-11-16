#if UNITY_EDITOR
using System;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Profiling;
using Unity.Mathematics;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UHPA.Playground.Tests
{
    public sealed class HealthyGaitPipelineTests
    {
        private const float DeltaTime = 1f / 60f;

        [TestCase(0)] [TestCase(1)] [TestCase(2)]
        public void RestingArmsHangBesideThighsAfterSixtyEvaluations(int body)
        {
            using (var fixture = new Fixture(body, 0))
            {
                var demo = fixture.Demo;
                var palmReference = IndependentPalmMeasurement.CaptureDigitlessReference(demo.Rig);
                for (int i = 0; i < 60; i++) demo.Tick(DeltaTime);
                Assert.That(demo.Character.Diagnostics.EvaluationCount, Is.GreaterThanOrEqualTo(60));
                foreach (bool left in new[] { true, false })
                {
                    var shoulder = demo.Rig[left ? BoneRole.LeftUpperArm : BoneRole.RightUpperArm];
                    var elbow = demo.Rig[left ? BoneRole.LeftLowerArm : BoneRole.RightLowerArm];
                    var hand = demo.Rig[left ? BoneRole.LeftHand : BoneRole.RightHand];
                    var hip = demo.Rig[left ? BoneRole.LeftUpperLeg : BoneRole.RightUpperLeg];
                    var root = demo.Character.transform;
                    // 35 deg: wide clothing (zombie tunic) needs ~28 deg of abduction to clear the calibrated silhouette;
                    // still well below the ~45 deg bind A-pose this test guards against.
                    Assert.That(Vector3.Angle(elbow.position - shoulder.position, -root.up), Is.LessThan(35f));
                    float side = left ? -1 : 1;
                    Assert.That(side * Vector3.Dot(hand.position - root.position, root.right),
                        Is.GreaterThan(side * Vector3.Dot(hip.position - root.position, root.right)));
                    Vector3 normal = IndependentPalmMeasurement.PosedNormal(hand, palmReference[left ? 0 : 1], side, out _);
                    Assert.That(normal.sqrMagnitude, Is.GreaterThan(.99f));
                    Assert.That(Vector3.Angle(normal, -side * root.right), Is.LessThan(35f),
                        "Idle palms must face toward the body's midline, independent of imported bone axes.");
                }
                Assert.That(demo.Character.Diagnostics.NonFiniteInputCount, Is.Zero);
            }
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)]
        public void WalkingHandsSwingOppositeToSameSideLegs(int body)
        {
            using (var fixture = new Fixture(body, 1))
            {
                var demo = fixture.Demo;
                var anatomy = HumanoidMeasurements.Capture(demo.Rig);
                float[] minHand = { float.PositiveInfinity, float.PositiveInfinity };
                float[] maxHand = { float.NegativeInfinity, float.NegativeInfinity };
                double[] sumHand = new double[2], sumLeg = new double[2], sumProduct = new double[2];
                double[] sumHandSquared = new double[2], sumLegSquared = new double[2];
                int count = 0;
                for (int i = 0; i < 270 && demo.Running; i++)
                {
                    UnityEngine.Physics.SyncTransforms();
                    demo.Tick(DeltaTime);
                    if (i < 90) continue;
                    var diagnostics = demo.Character.Diagnostics;
                    Assert.That(diagnostics.NonFiniteInputCount, Is.Zero);
                    Assert.That(diagnostics.ArmUnreachableCount, Is.Zero,
                        $"Arm clamp: maxArmError={diagnostics.MaxArmError}, totalMaxLimbError={diagnostics.MaxLimbError}, totalUnreachable={diagnostics.UnreachableCount}");
                    Assert.That(diagnostics.MaxArmError, Is.LessThan(1e-4f * demo.Rig.Height));
                    for (int side = 0; side < 2; side++)
                    {
                        bool left = side == 0;
                        var shoulder = demo.Rig[left ? BoneRole.LeftUpperArm : BoneRole.RightUpperArm];
                        var hand = demo.Rig[left ? BoneRole.LeftHand : BoneRole.RightHand];
                        var hip = demo.Rig[left ? BoneRole.LeftUpperLeg : BoneRole.RightUpperLeg];
                        var foot = demo.Rig[left ? BoneRole.LeftFoot : BoneRole.RightFoot];
                        var inverseRoot = Quaternion.Inverse(demo.Character.transform.rotation);
                        float h = (inverseRoot * (hand.position - shoulder.position)).z;
                        float l = (inverseRoot * (foot.position - hip.position)).z;
                        var arm = left ? anatomy.LeftArm : anatomy.RightArm;
                        Assert.That(Vector3.Distance(hand.position, shoulder.position),
                            Is.LessThanOrEqualTo(UHPA.Gait.ArmClearanceTargets.MaximumReachFraction * arm.Reach + 1e-5f));
                        minHand[side] = Mathf.Min(minHand[side], h);
                        maxHand[side] = Mathf.Max(maxHand[side], h);
                        sumHand[side] += h; sumLeg[side] += l; sumProduct[side] += h * l;
                        sumHandSquared[side] += h * h; sumLegSquared[side] += l * l;
                    }
                    count++;
                }
                Assert.That(count, Is.GreaterThan(120));
                for (int side = 0; side < 2; side++)
                {
                    double hVariance = sumHandSquared[side] - sumHand[side] * sumHand[side] / count;
                    double lVariance = sumLegSquared[side] - sumLeg[side] * sumLeg[side] / count;
                    Assert.That(hVariance, Is.GreaterThan(1e-5));
                    Assert.That(lVariance, Is.GreaterThan(1e-5));
                    double correlation = (sumProduct[side] - sumHand[side] * sumLeg[side] / count)
                        / Math.Sqrt(hVariance * lVariance);
                    var arm = side == 0 ? anatomy.LeftArm : anatomy.RightArm;
                    float distance = Mathf.Sqrt(arm.UpperLength * arm.UpperLength + arm.LowerLength * arm.LowerLength
                        + 2f * arm.UpperLength * arm.LowerLength * Mathf.Cos(15f * Mathf.Deg2Rad));
                    float expectedSpan = 2f * distance * Mathf.Cos(5f * Mathf.Deg2Rad)
                        * Mathf.Sin(UHPA.Gait.GaitMath.MinimumWalkingArmDegrees * Mathf.Deg2Rad);
                    // Require half the geometric 6° span, allowing torso motion and imported shoulder offsets.
                    // Pearson r is amplitude-independent; duty/foot roll distort the leg waveform, so test its sign.
                    Assert.That(maxHand[side] - minHand[side], Is.GreaterThan(.5f * expectedSpan),
                        "Root-space hand excursion must contain a visible walking swing.");
                    Assert.That(correlation, Is.LessThan(0), "Evaluated root-space same-side hand/leg antiphase.");
                }
            }
        }

        [TestCase(0, 1)] [TestCase(0, 3)]
        [TestCase(1, 1)] [TestCase(1, 3)]
        [TestCase(2, 1)] [TestCase(2, 3)]
        public void WalkingAndRunningKeepHipsAndHeadAboveGroundEveryFrame(int body, int route)
        {
            using (var fixture = new Fixture(body, route))
            {
                var demo = fixture.Demo;
                var root = demo.Character.transform;
                var reference = demo.Character.RigData.Body;
                // The owned fixture floor has its top at world y=0. Use the baked, unposed rest bones.
                float restHipHeight = (root.position + root.rotation * (Vector3)reference.HipsReference).y;
                float restHeadHeight = (root.position + root.rotation * (Vector3)reference.HeadReference).y;
                float drop = UHPAGaitSettings.Default.MaxPelvisDropFraction;
                Assert.That(restHipHeight, Is.GreaterThan(0));
                Assert.That(restHeadHeight, Is.GreaterThan(restHipHeight));
                int frames = 0;
                for (int i = 0; i < 500 && demo.Running; i++)
                {
                    UnityEngine.Physics.SyncTransforms();
                    demo.Tick(DeltaTime);
                    var state = demo.GaitSource.State;
                    string sample = $"body={body}, route={route}, frame={i}, phase={state.Phase}, pelvis={state.PelvisOffsetInRoot}";
                    float hips = demo.Rig[BoneRole.Hips].position.y;
                    float head = demo.Rig[BoneRole.Head].position.y;
                    Assert.That(hips, Is.InRange((1f - drop - .05f) * restHipHeight, 1.05f * restHipHeight), sample);
                    Assert.That(head, Is.GreaterThanOrEqualTo(.8f * restHeadHeight), sample);
                    frames++;
                }
                Assert.That(frames, Is.GreaterThanOrEqualTo(480));
            }
        }

        [TestCase(0, 1)] [TestCase(0, 3)] [TestCase(0, 2)] [TestCase(0, 6)]
        [TestCase(1, 1)] [TestCase(1, 3)] [TestCase(1, 2)] [TestCase(1, 6)]
        [TestCase(2, 1)] [TestCase(2, 3)] [TestCase(2, 2)] [TestCase(2, 6)]
        public void HealthyRoutesEvaluateFinitePosesWithStablePlantedContacts(int body, int route)
        {
            using (var fixture = new Fixture(body, route))
            {
                var demo = fixture.Demo;
                var measurements = HumanoidMeasurements.Capture(demo.Rig);
                var left = new ContactTrace(demo.Rig[BoneRole.LeftFoot], measurements.LeftLeg, demo.GaitSource.LeftPivots, demo.Rig.Height);
                var right = new ContactTrace(demo.Rig[BoneRole.RightFoot], measurements.RightLeg, demo.GaitSource.RightPivots, demo.Rig.Height);
                int before = demo.Character.Diagnostics.EvaluationCount;
                for (int i = 0; i < 500 && demo.Running; i++)
                {
                    UnityEngine.Physics.SyncTransforms();
                    demo.Tick(DeltaTime);
                    var state = demo.GaitSource.State;
                    left.Sample(state.LeftFoot);
                    right.Sample(state.RightFoot);
                    if (route == 3 && state.Mode == UHPAGaitMode.Run
                        && state.Transition == UHPAGaitTransition.Moving)
                    {
                        var diagnostic = demo.Character.Diagnostics;
                        if (state.LeftFoot.Planted != 0)
                            Assert.That(diagnostic.LeftLegUnreachableCount, Is.Zero,
                                $"Left run support: error={diagnostic.MaxLeftLegError}, totalError={diagnostic.MaxLimbError}");
                        if (state.RightFoot.Planted != 0)
                            Assert.That(diagnostic.RightLegUnreachableCount, Is.Zero,
                                $"Right run support: error={diagnostic.MaxRightLegError}, totalError={diagnostic.MaxLimbError}");
                        if (state.Phase >= state.DutyFactor && math.frac(state.Phase + .5f) >= state.DutyFactor)
                        {
                            Assert.That(state.LeftFoot.Planted, Is.Zero);
                            Assert.That(state.RightFoot.Planted, Is.Zero);
                        }
                    }
                    Assert.That(demo.LastFailure, Is.Null);
                    Assert.That(demo.Character.Diagnostics.NonFiniteInputCount, Is.Zero);
                    Assert.That(state.NonFiniteInputCount, Is.Zero);
                }
                Assert.That(demo.Complete, Is.True);
                Assert.That(demo.Character.Diagnostics.EvaluationCount - before, Is.GreaterThanOrEqualTo(480));
                Assert.That(left.SampleCount, Is.GreaterThan(30), "Left planted contact was actually observed.");
                Assert.That(right.SampleCount, Is.GreaterThan(30), "Right planted contact was actually observed.");
                float tolerance = fixture.Matrix.Limits.RelativeContactError * demo.Rig.Height;
                Assert.That(left.MaxSlide, Is.LessThanOrEqualTo(tolerance), "Left planted bone contact slide in world metres.");
                Assert.That(right.MaxSlide, Is.LessThanOrEqualTo(tolerance), "Right planted bone contact slide in world metres.");
                if (route == 1)
                {
                    Assert.That(demo.GaitSource.Output.LeftStepCount, Is.GreaterThanOrEqualTo(3));
                    Assert.That(demo.GaitSource.Output.RightStepCount, Is.GreaterThanOrEqualTo(3));
                }
                if (route == 2)
                {
                    Assert.That(demo.GaitSource.Output.LeftFoot.Planted, Is.EqualTo(1));
                    Assert.That(demo.GaitSource.Output.RightFoot.Planted, Is.EqualTo(1));
                }
                UnityEngine.TestTools.LogAssert.NoUnexpectedReceived();
            }
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)]
        public void CharacterTickAndGaitSourceAllocateNothingAfterWarmup(int body)
        {
            using (var fixture = new Fixture(body, 1))
            {
                var character = fixture.Demo.Character;
                // Warm every gait branch with a full route before measuring only the requested Tick+source path.
                for (int i = 0; i < 500 && fixture.Demo.Running; i++) fixture.Demo.Tick(DeltaTime);
                for (int i = 0; i < 60; i++) character.Tick(DeltaTime);
                var source = fixture.Demo.GaitSource;
                var samples = new UHPAGaitInput[800];
                var sampleInput = source.State.PreviousInput;
                float reach = HumanoidMeasurements.Capture(fixture.Demo.Rig).MinimumLegReach;
                for (int i = 0; i < samples.Length; i++)
                {
                    sampleInput.ActualVelocity = i < 200 ? new float3(0, 0, reach) : i < 400 ? new float3(0, 0, 2.5f * reach) : float3.zero;
                    sampleInput.RootPosition += sampleInput.ActualVelocity * DeltaTime;
                    sampleInput.Running = (byte)(i >= 200 && i < 400 ? 1 : 0);
                    sampleInput.YawRate = i >= 400 && i < 600 ? math.radians(45f) : 0;
                    sampleInput.RootRotation = math.mul(quaternion.RotateY(sampleInput.YawRate * DeltaTime), sampleInput.RootRotation);
                    samples[i] = sampleInput;
                }
                // Exercise the same moving/stop samples once to warm all measured branches.
                for (int repeat = 0; repeat < 2; repeat++)
                    for (int i = 0; i < samples.Length; i++)
                        TickSample(fixture.Demo, samples[i]);
                long bytes = 0, calls = 0;
                var options = ProfilerRecorderOptions.StartImmediately | ProfilerRecorderOptions.CollectOnlyOnCurrentThread;
                using (var recorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC.Alloc", 65536, options))
                {
                    bool valid = recorder.Valid;
                    long before = valid ? 0 : GC.GetAllocatedBytesForCurrentThread();
                    for (int i = 0; i < samples.Length; i++)
                    {
                        TickSample(fixture.Demo, samples[i]);
                    }
                    if (!valid) bytes = GC.GetAllocatedBytesForCurrentThread() - before;
                    recorder.Stop();
                    if (valid)
                        for (int i = 0; i < recorder.Count; i++)
                        {
                            var sample = recorder.GetSample(i);
                            bytes += sample.Value;
                            calls += sample.Count;
                        }
                }
                Assert.That(bytes, Is.Zero, "UHPACharacter.Tick + UHPAGaitMotionSource managed allocations.");
                Assert.That(calls, Is.Zero);
            }
        }

        private static void TickSample(LabHealthyDemo demo, in UHPAGaitInput sample)
        {
            demo.Character.transform.SetPositionAndRotation(sample.RootPosition, sample.RootRotation);
            demo.GaitSource.SetInput(sample);
            demo.Character.Tick(DeltaTime);
        }

        private sealed class ContactTrace
        {
            private readonly Transform foot;
            private readonly Vector3 contactOffset, heelOffset, toeOffset;
            private bool tracking;
            private int step;
            private UHPAFootPivot pivot;
            private Vector3 anchor;
            public float MaxSlide { get; private set; }
            public int SampleCount { get; private set; }

            public ContactTrace(Transform foot, in LimbAnatomy limb, in UHPAFootPivotOverride pivots, float height)
            {
                this.foot = foot;
                contactOffset = limb.SupportOffsetMetres;
                var inverse = Quaternion.Inverse(limb.EndRotationInRoot);
                Vector3 heel = pivots.HasValue != 0 ? (Vector3)pivots.HeelOffsetInRoot : Vector3.back * (.5f * .15f * height);
                Vector3 toe = pivots.HasValue != 0 ? (Vector3)pivots.ToeOffsetInRoot : Vector3.forward * (.5f * .15f * height);
                heelOffset = inverse * (limb.ContactReference - limb.EndReference + heel);
                toeOffset = inverse * (limb.ContactReference - limb.EndReference + toe);
            }

            public void Sample(in UHPAFootGaitState state)
            {
                if (state.Planted == 0) { tracking = false; return; }
                Vector3 offset = state.Pivot == UHPAFootPivot.Heel ? heelOffset : state.Pivot == UHPAFootPivot.Toe ? toeOffset : contactOffset;
                // Read the evaluated bone, never the planner's anchor. Rolling changes the fixed material
                // point, so restart only when the actual pivot or planted interval changes.
                Vector3 point = foot.position + foot.rotation * offset;
                if (!tracking || step != state.StepCount || pivot != state.Pivot)
                {
                    anchor = point;
                    step = state.StepCount;
                    pivot = state.Pivot;
                    tracking = true;
                }
                else
                {
                    MaxSlide = Mathf.Max(MaxSlide, Vector3.ProjectOnPlane(point - anchor, Vector3.up).magnitude);
                    SampleCount++;
                }
            }
        }

        private sealed class Fixture : IDisposable
        {
            private readonly GameObject floor, host;
            public readonly DamageRiskMatrix Matrix;
            public readonly LabHealthyDemo Demo;

            public Fixture(int body, int route)
            {
                Matrix = UnityEditor.AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>("Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset");
                Assert.That(Matrix, Is.Not.Null);
                floor = new GameObject("Owned new-gait floor");
                floor.transform.position = new Vector3(100, -.5f, 0);
                floor.AddComponent<BoxCollider>().size = new Vector3(30, 1, 30);
                host = new GameObject("Owned new-gait test");
                Demo = host.AddComponent<LabHealthyDemo>();
                Demo.ManualStepping = true;
                Demo.enabled = false;
                Demo.Configure(Matrix, new Vector3(100, .01f, -3));
                Demo.SelectPipeline(true);
                Demo.Select(body, route);
                UnityEngine.Physics.SyncTransforms();
                try
                {
                    Demo.StartRun();
                    Assert.That(Demo.Running, Is.True, Demo.LastFailure);
                    Assert.That(Demo.Character, Is.Not.Null);
                    Assert.That(Demo.Character.Graph, Is.Not.Null);
                    Assert.That(Demo.GaitSource, Is.Not.Null);
                }
                catch
                {
                    Dispose();
                    throw;
                }
            }

            public void Dispose()
            {
                Demo.StopRun();
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(floor);
            }
        }
    }
}
#endif
