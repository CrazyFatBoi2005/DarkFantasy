#if UNITY_EDITOR
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Animation;
using UHPA.Baked;
using UHPA.Diagnostics;
using UHPA.Gait;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace UHPA.Playground.Tests
{
    [PrebuildSetup("UHPA.Playground.Tests.ArmClearancePlayModeSetup")]
    [PostBuildCleanup("UHPA.Playground.Tests.ArmClearancePlayModeSetup")]
    public sealed class FootClearancePipelineTests
    {
        [TestCase("GloomSprout", "walk")]
        [TestCase("GloomSprout", "run")]
        [TestCase("GloomSprout", "stop")]
        [TestCase("GloomSprout", "turn")]
        [TestCase("zombie-rigged", "walk")]
        [TestCase("zombie-rigged", "run")]
        [TestCase("zombie-rigged", "stop")]
        [TestCase("zombie-rigged", "turn")]
        [TestCase("IndependentMannequin", "walk")]
        [TestCase("IndependentMannequin", "run")]
        [TestCase("IndependentMannequin", "stop")]
        [TestCase("IndependentMannequin", "turn")]
        public void EvaluatedSoleLandmarksStayAboveFloorWithoutSpendingStanceSlideBudget(string body, string route)
        {
            var definition = AssetDatabase.LoadAssetAtPath<RigDefinition>(
                "Assets/UHPAPlayground/Tests/Generated/ArmClearance-" + body + "-Play.asset");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/UHPAPlayground/Fixtures/LabBodies/" + body + "-lab.prefab");
            var limits = AssetDatabase.LoadAssetAtPath<RigQualityLimits>(
                "Assets/UHPAPlayground/Data/Profiles/QualityLimits-v1.asset");
            Assert.That(definition, Is.Not.Null, "Prebuild setup must prepare calibrated throwaway profiles.");
            Assert.That(prefab, Is.Not.Null);
            Assert.That(limits, Is.Not.Null);
            var actor = Object.Instantiate(prefab);
            try
            {
                actor.SetActive(false);
                var visual = actor.transform.Find("Visual");
                Assert.That(visual, Is.Not.Null);
                Assert.That(RigBinder.TryBind(visual, definition, out var binding, out _), Is.True);
                var character = visual.gameObject.AddComponent<UHPACharacter>();
                character.Initialize(definition);
                character.AutomaticUpdate = false;
                actor.SetActive(true);
                Assert.That(character.Graph, Is.Not.Null);
                character.Graph.SetManualUpdate(true);
                var data = character.RigData;
                var reference = data.Body;
                var left = new SoleTrace(binding[BoneRole.LeftFoot], data.Bones[(int)BoneRole.LeftFoot]);
                var right = new SoleTrace(binding[BoneRole.RightFoot], data.Bones[(int)BoneRole.RightFoot]);
                var source = new UHPAGaitMotionSource(data, UHPAGaitSettings.Default);
                character.SetMotionSource(source);
                const float dt = 1f / 60f;
                for (int frame = 0; frame < 360; frame++)
                {
                    bool running = route == "run";
                    float speed = math.sqrt((running ? .8f : .2f) * 9.81f * reference.MinimumLegReach);
                    if (route == "stop" && frame >= 180) speed = 0;
                    // Showcase station 3: turn in place 180° over 2 s, hold 1.5 s,
                    // return over 2 s, then hold. Translation stays zero throughout.
                    float yawRate = route == "turn" ? (frame < 120 ? math.radians(90)
                        : frame < 210 ? 0 : frame < 330 ? math.radians(-90) : 0) : 0;
                    if (route == "turn") speed = 0;
                    visual.rotation *= Quaternion.Euler(0, math.degrees(yawRate) * dt, 0);
                    visual.position += visual.forward * speed * dt;
                    var input = new UHPAGaitInput
                    {
                        RootPosition = visual.position, RootRotation = visual.rotation,
                        ActualVelocity = (float3)visual.forward * speed, YawRate = yawRate,
                        DeltaTime = dt, Running = running ? (byte)1 : (byte)0,
                        GroundPoint = new float3(visual.position.x, 0, visual.position.z),
                        GroundNormal = new float3(0, 1, 0), Grounded = 1, HasGroundedSample = 1,
                        SupportRotation = quaternion.identity, SupportDeltaRotation = quaternion.identity
                    };
                    source.SetInput(input);
                    character.Tick(dt);
                    character.Graph.Evaluate(dt);
                    string sample = body + "/" + route + " frame=" + frame;
                    float penetrationTolerance = .003f * reference.MinimumLegReach;
                    left.Sample(source.State.LeftFoot, penetrationTolerance, sample + " L");
                    right.Sample(source.State.RightFoot, penetrationTolerance, sample + " R");
                    Assert.That(character.Diagnostics.NonFiniteInputCount, Is.Zero, sample);
                    if (route == "run" && frame >= 120)
                        Assert.That(source.State.Mode, Is.EqualTo(UHPAGaitMode.Run), "The run case must exercise running.");
                }
                float slideTolerance = limits.RelativeContactError * reference.Height;
                Assert.That(left.PlantedSamples, Is.GreaterThan(30));
                Assert.That(right.PlantedSamples, Is.GreaterThan(30));
                Assert.That(left.MaxSlide, Is.LessThanOrEqualTo(slideTolerance), body + "/" + route + " left stance slide");
                Assert.That(right.MaxSlide, Is.LessThanOrEqualTo(slideTolerance), body + "/" + route + " right stance slide");
                TestContext.WriteLine(body + "/" + route + " minSoleHeight L/R=" + left.MinimumHeight + "/" + right.MinimumHeight
                    + " m; penetration L/R=" + Mathf.Max(0, -left.MinimumHeight) + "/" + Mathf.Max(0, -right.MinimumHeight)
                    + " m; maxSlide L/R=" + left.MaxSlide + "/" + right.MaxSlide + " m");
                if (route == "stop")
                    Assert.That(source.State.Mode, Is.EqualTo(UHPAGaitMode.Idle), "The stop case must reach idle.");
            }
            finally { Object.DestroyImmediate(actor); }
        }

        private sealed class SoleTrace
        {
            private readonly Transform foot;
            private readonly Vector3[] landmarks;
            private readonly Vector3 contact;
            private bool tracking;
            private int step;
            private UHPAFootPivot pivot;
            private Vector3 anchor;
            public float MaxSlide { get; private set; }
            public int PlantedSamples { get; private set; }
            public float MinimumHeight { get; private set; } = float.PositiveInfinity;

            public SoleTrace(Transform foot, UHPABoneData bone)
            {
                Assert.That(bone.HasSole, Is.EqualTo(1), "Clearance matrix must use calibrated geometry.");
                this.foot = foot;
                landmarks = new[] { (Vector3)bone.SoleHeel, (Vector3)bone.SoleToe,
                    (Vector3)bone.SoleInner, (Vector3)bone.SoleOuter };
                contact = bone.SupportOffsetLocal;
            }

            public void Sample(UHPAFootGaitState state, float floorTolerance, string sample)
            {
                for (int point = 0; point < landmarks.Length; point++)
                {
                    float height = foot.TransformPoint(landmarks[point]).y;
                    MinimumHeight = Mathf.Min(MinimumHeight, height);
                    Assert.That(height, Is.GreaterThanOrEqualTo(-floorTolerance), sample + " sole point=" + point);
                }
                if (state.Planted == 0) { tracking = false; return; }
                Vector3 pointLocal = state.Pivot == UHPAFootPivot.Heel ? landmarks[0]
                    : state.Pivot == UHPAFootPivot.Toe ? landmarks[1] : contact;
                Vector3 world = foot.TransformPoint(pointLocal);
                if (!tracking || step != state.StepCount || pivot != state.Pivot)
                {
                    anchor = world;
                    step = state.StepCount;
                    pivot = state.Pivot;
                    tracking = true;
                }
                else
                {
                    MaxSlide = Mathf.Max(MaxSlide, Vector3.ProjectOnPlane(world - anchor, Vector3.up).magnitude);
                    PlantedSamples++;
                }
            }
        }
    }
}
#endif
