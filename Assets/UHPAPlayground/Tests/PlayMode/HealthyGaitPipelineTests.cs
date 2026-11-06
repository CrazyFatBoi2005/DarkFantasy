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
