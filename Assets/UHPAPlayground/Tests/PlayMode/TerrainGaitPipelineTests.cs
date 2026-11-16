#if UNITY_EDITOR
using System;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Baked;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace UHPA.Playground.Tests
{
    public sealed class TerrainGaitPipelineTests
    {
        private const float DeltaTime = 1f / 60f;

        [TestCase(0, 0)] [TestCase(0, 1)] [TestCase(0, 2)] [TestCase(0, 3)]
        [TestCase(1, 0)] [TestCase(1, 1)] [TestCase(1, 2)] [TestCase(1, 3)]
        [TestCase(2, 0)] [TestCase(2, 1)] [TestCase(2, 2)] [TestCase(2, 3)]
        public void ThreeBodiesWalkEverySlopeWithStableWorldContactsAndClearSoles(int body, int slope)
        {
            using (var fixture = new Fixture(body, 1, true, slope))
                VerifyRoute(fixture, false);
        }

        [TestCase(0, 0)] [TestCase(0, 1)] [TestCase(0, 2)] [TestCase(0, 3)]
        [TestCase(1, 0)] [TestCase(1, 1)] [TestCase(1, 2)] [TestCase(1, 3)]
        [TestCase(2, 0)] [TestCase(2, 1)] [TestCase(2, 2)] [TestCase(2, 3)]
        public void ThreeBodiesWalkAndRestInEveryPlatformModeWithoutMaterialSlip(int body, int mode)
        {
            for (int route = 0; route <= 1; route++)
                using (var fixture = new Fixture(body, route, false, mode))
                {
                    var initialPosition = fixture.Platform.transform.position;
                    var initialRotation = fixture.Platform.transform.rotation;
                    VerifyRoute(fixture, true);
                    float travel = Vector3.Distance(initialPosition, fixture.Platform.transform.position);
                    float rotation = Quaternion.Angle(initialRotation, fixture.Platform.transform.rotation);
                    if (mode == 1 || mode == 3) Assert.That(travel, Is.GreaterThan(.001f));
                    else Assert.That(travel, Is.LessThan(1e-6f));
                    if (mode == 2 || mode == 3) Assert.That(rotation, Is.GreaterThan(1f));
                    else Assert.That(rotation, Is.LessThan(.001f));
                }
        }

        private static void VerifyRoute(Fixture fixture, bool platformSpace)
        {
            var demo = fixture.Demo;
            var body = demo.Character.RigData.Body;
            var left = new SoleTrace(demo.Rig[BoneRole.LeftFoot], body.LeftLeg, demo.Rig.Height);
            var right = new SoleTrace(demo.Rig[BoneRole.RightFoot], body.RightLeg, demo.Rig.Height);
            int before = demo.Character.Diagnostics.EvaluationCount;
            for (int frame = 0; frame < 500 && demo.Running; frame++)
            {
                demo.Tick(DeltaTime);
                Assert.That(demo.LastFailure, Is.Null);
                var state = demo.GaitSource.State;
                Assert.That(demo.Character.Diagnostics.NonFiniteInputCount, Is.Zero);
                Assert.That(state.NonFiniteInputCount, Is.Zero);
                Assert.That(state.PreviousInput.LeftGroundHit.Valid, Is.EqualTo(1));
                Assert.That(state.PreviousInput.RightGroundHit.Valid, Is.EqualTo(1));
                Assert.That(state.PreviousInput.SupportId, Is.Not.Zero);
                left.Sample(state.LeftFoot, fixture.Platform.transform, platformSpace, frame, fixture.SlopeIndex);
                right.Sample(state.RightFoot, fixture.Platform.transform, platformSpace, frame, fixture.SlopeIndex);
                Assert.That(left.FramePenetration, Is.LessThanOrEqualTo(.003f * body.MinimumLegReach),
                    "Left foot: " + left.FrameDescription + "; IK error=" + demo.Character.Diagnostics.MaxLeftLegError);
                Assert.That(right.FramePenetration, Is.LessThanOrEqualTo(.003f * body.MinimumLegReach),
                    "Right foot: " + right.FrameDescription + "; IK error=" + demo.Character.Diagnostics.MaxRightLegError);
            }
            Assert.That(demo.Complete, Is.True);
            Assert.That(demo.Character.Diagnostics.EvaluationCount - before, Is.GreaterThanOrEqualTo(480));
            float tolerance = fixture.Matrix.Limits.RelativeContactError * demo.Rig.Height;
            foreach (var trace in new[] { left, right })
            {
                Assert.That(trace.SampleCount, Is.GreaterThan(30), "Observe actual planted bone contacts.");
                Assert.That(trace.MaxSlide, Is.LessThanOrEqualTo(tolerance),
                    platformSpace ? "Contact slide in platform metres." : "Contact slide in world metres.");
                Assert.That(trace.MaxPenetration, Is.LessThanOrEqualTo(.003f * body.MinimumLegReach),
                    "Every evaluated sole point must clear the actual surface plane. " + trace.WorstDescription);
            }
            if (demo.ActiveRoute == 0)
                Assert.That(demo.StepCount, Is.Zero, "Support motion alone must not cause walking.");
            else
                Assert.That(demo.StepCount, Is.GreaterThan(2));
            LogAssert.NoUnexpectedReceived();
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)]
        public void SoleTraceMatchesCalibratedBoneLocalPointsAfterSlopeInitialization(int body)
        {
            using (var fixture = new Fixture(body, 1, true, 0))
            {
                var demo = fixture.Demo;
                for (int side = 0; side < 2; side++)
                {
                    var role = side == 0 ? BoneRole.LeftFoot : BoneRole.RightFoot;
                    var foot = demo.Rig[role];
                    var baked = side == 0 ? demo.Character.RigData.Body.LeftLeg : demo.Character.RigData.Body.RightLeg;
                    var bone = demo.Character.RigData.Bones[(int)role];
                    var trace = new SoleTrace(foot, baked, demo.Rig.Height);
                    for (int point = 0; point < 4; point++)
                    {
                        Vector3 local = point == 0 ? bone.SoleHeel : point == 1 ? bone.SoleToe
                            : point == 2 ? bone.SoleInner : bone.SoleOuter;
                        Assert.That(Vector3.Distance(trace.SolePoint(point), foot.TransformPoint(local)),
                            Is.LessThan(5e-5f * demo.Rig.Height), "The measurement must follow the calibrated material point, including slope rotation.");
                    }
                }
            }
        }

        [TestCase(0, true)] [TestCase(1, true)] [TestCase(2, true)]
        [TestCase(0, false)] [TestCase(1, false)] [TestCase(2, false)]
        public void SupportedNewPipelineFullTickAllocatesNothingAfterWarmup(int body, bool slope)
        {
            using (var fixture = new Fixture(body, 1, slope, 3))
            {
                var demo = fixture.Demo;
                // Warm the complete walking/settling route, including the surface batch and native graph.
                for (int frame = 0; frame < 500 && demo.Running; frame++) demo.Tick(DeltaTime);
                Assert.That(demo.LastFailure, Is.Null);
                demo.StartRun();
                Assert.That(demo.Running, Is.True, demo.LastFailure);
                for (int frame = 0; frame < 90; frame++) demo.Tick(DeltaTime);
                long bytes = 0, calls = 0;
                var options = ProfilerRecorderOptions.StartImmediately | ProfilerRecorderOptions.CollectOnlyOnCurrentThread;
                using (var recorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC.Alloc", 65536, options))
                {
                    bool valid = recorder.Valid;
                    long before = valid ? 0 : GC.GetAllocatedBytesForCurrentThread();
                    // Remain inside the active route; include walking, stopping and platform transport.
                    for (int frame = 0; frame < 360; frame++) demo.Tick(DeltaTime);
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
                Assert.That(demo.LastFailure, Is.Null);
                Assert.That(demo.Running, Is.True, "The measured interval must execute the pipeline.");
                Assert.That(bytes, Is.Zero, "Full supported LabHealthyDemo.Tick managed allocations.");
                Assert.That(calls, Is.Zero);
            }
        }

        private sealed class SoleTrace
        {
            private readonly Transform foot;
            private readonly Vector3 center, heel, toe, inner, outer;
            private bool tracking;
            private int step;
            private UHPAFootPivot pivot;
            private Vector3 anchor;
            public float MaxSlide { get; private set; }
            public float MaxPenetration { get; private set; }
            public int SampleCount { get; private set; }
            public float FramePenetration { get; private set; }
            public string FrameDescription { get; private set; }
            public string WorstDescription { get; private set; }

            public SoleTrace(Transform foot, in UHPALimbData baked, float height)
            {
                this.foot = foot;
                center = baked.SupportOffsetMetres;
                // Sole offsets were baked in the bind root frame. Recapturing anatomy after StartRun
                // uses the already slope-aligned foot rotation and incorrectly removes that slope.
                var inverseBind = math.inverse(baked.EndRotationInRoot);
                heel = math.mul(inverseBind, FootClearance.SoleOffset(baked, .15f * height, 0));
                toe = math.mul(inverseBind, FootClearance.SoleOffset(baked, .15f * height, 1));
                inner = math.mul(inverseBind, FootClearance.SoleOffset(baked, .15f * height, 2));
                outer = math.mul(inverseBind, FootClearance.SoleOffset(baked, .15f * height, 3));
            }

            public Vector3 SolePoint(int point)
            {
                var offset = point == 0 ? heel : point == 1 ? toe : point == 2 ? inner : outer;
                return foot.position + foot.rotation * offset;
            }

            public void Sample(in UHPAFootGaitState state, Transform platform, bool platformSpace, int frame, int slopeIndex)
            {
                var normal = platform.up;
                float minimum = Vector3.Dot(foot.position + foot.rotation * center - platform.position, normal);
                int worst = -1;
                for (int solePoint = 0; solePoint < 4; solePoint++)
                {
                    float distance = Vector3.Dot(SolePoint(solePoint) - platform.position, normal);
                    if (distance < minimum) { minimum = distance; worst = solePoint; }
                }
                FramePenetration = Mathf.Max(0, -minimum);
                string pointName = worst == 0 ? "heel" : worst == 1 ? "toe" : worst == 2 ? "inner" : worst == 3 ? "outer" : "center";
                FrameDescription = "frame=" + frame + " slopeIndex=" + slopeIndex + " point=" + pointName
                    + " phase=" + (state.Planted != 0 ? "stance" : "swing") + " pivot=" + state.Pivot
                    + " signedDistance=" + minimum.ToString("F9") + " m";
                if (FramePenetration >= MaxPenetration)
                {
                    MaxPenetration = FramePenetration;
                    WorstDescription = FrameDescription;
                }
                if (state.Planted == 0) { tracking = false; return; }
                var offset = state.Pivot == UHPAFootPivot.Heel ? heel : state.Pivot == UHPAFootPivot.Toe ? toe : center;
                var point = foot.position + foot.rotation * offset;
                if (platformSpace) point = platform.InverseTransformPoint(point);
                if (!tracking || step != state.StepCount || pivot != state.Pivot)
                {
                    anchor = point;
                    step = state.StepCount;
                    pivot = state.Pivot;
                    tracking = true;
                }
                else
                {
                    MaxSlide = Mathf.Max(MaxSlide, Vector3.ProjectOnPlane(point - anchor,
                        platformSpace ? Vector3.up : normal).magnitude);
                    SampleCount++;
                }
            }

        }

        private sealed class Fixture : IDisposable
        {
            private readonly GameObject host;
            public readonly GameObject Platform;
            public readonly DamageRiskMatrix Matrix;
            public readonly LabHealthyDemo Demo;
            public readonly int SlopeIndex;

            public Fixture(int body, int route, bool slope, int mode)
            {
                SlopeIndex = slope ? mode : -1;
                Matrix = UnityEditor.AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>("Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset");
                Assert.That(Matrix, Is.Not.Null);
                Platform = new GameObject("Owned new-pipeline terrain");
                Platform.transform.position = new Vector3(160, 0, 0);
                Platform.AddComponent<LabSurfaceIdentity>();
                var collider = Platform.AddComponent<BoxCollider>();
                collider.center = Vector3.down * .25f;
                collider.size = new Vector3(30, .5f, 30);
                host = new GameObject("Owned new-pipeline terrain test");
                Demo = host.AddComponent<LabHealthyDemo>();
                Demo.ManualStepping = true;
                Demo.enabled = false;
                Demo.Configure(Matrix, new Vector3(160, .01f, 0));
                Demo.SelectPipeline(true);
                Demo.Select(body, route);
                if (slope) { Demo.ConfigureSlopeClinic(Platform.transform); Demo.SelectSlope(mode); }
                else { Demo.ConfigurePlatform(Platform.transform); Demo.SelectPlatformMode(mode); }
                UnityEngine.Physics.SyncTransforms();
                try
                {
                    Demo.StartRun();
                    Assert.That(Demo.Running, Is.True, Demo.LastFailure);
                    Assert.That(Demo.Character, Is.Not.Null);
                    Assert.That(Demo.GaitSource, Is.Not.Null);
                }
                catch { Dispose(); throw; }
            }

            public void Dispose()
            {
                Demo.StopRun();
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(Platform);
            }
        }
    }
}
#endif
