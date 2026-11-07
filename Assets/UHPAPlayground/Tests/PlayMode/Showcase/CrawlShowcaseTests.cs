#if UNITY_EDITOR
using System;
using System.Collections;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Diagnostics;
using UHPA.Gait;
using Unity.Mathematics;
using UHPA.Playground.Showcase;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace UHPA.Playground.Tests.Showcase
{
    public sealed class CrawlShowcaseTests
    {
        private Scene scene;
        private const float Dt = 1f / 60f;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
        }

        private GaitShowcaseDirector Build()
        {
            var setup = Type.GetType("UHPA.Playground.Editor.GaitShowcaseSceneSetup, UHPA.Playground.Showcase.Editor", true);
            scene = (Scene)setup.GetMethod("BuildScene", new[] { typeof(bool) }).Invoke(null, new object[] { true });
            GaitShowcaseDirector director = null;
            foreach (var root in scene.GetRootGameObjects())
                if ((director = root.GetComponentInChildren<GaitShowcaseDirector>()) != null) break;
            Assert.That(director, Is.Not.Null);
            director.ManualStepping = true;
            director.Initialize();
            return director;
        }

        [UnityTest]
        public IEnumerator ThreeBodiesAndHeldVariantsKeepEvaluatedSupportsForFiveSeconds()
        {
            var director = Build();
            var limits = UnityEditor.AssetDatabase.LoadAssetAtPath<RigQualityLimits>(
                "Assets/UHPAPlayground/Data/Profiles/QualityLimits-v1.asset");
            Assert.That(limits, Is.Not.Null);
            var bodies = new GaitShowcaseLoop[6];
            int count = 0;
            foreach (var actor in director.Bodies)
                if (actor.StationIndex == 8) bodies[count++] = actor;
            Assert.That(count, Is.EqualTo(6));
            var before = new int[count];
            var maxReach = new float[count];
            var armClamps = new int[count];
            var anchors = new Vector3[count, 4];
            var previousPlanted = new bool[count, 4];
            var previousHip = new Vector3[count];
            var olderHip = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                Assert.That(bodies[i].IsBound, Is.True, bodies[i].Failure);
                before[i] = bodies[i].Character.Diagnostics.EvaluationCount;
            }
            for (int frame = 0; frame < 300; frame++)
            {
                UnityEngine.Physics.SyncTransforms();
                director.Tick(Dt);
                for (int i = 0; i < count; i++)
                {
                    var actor = bodies[i];
                    var output = actor.GaitSource.Output;
                    Assert.That(actor.Character.Diagnostics.NonFiniteInputCount, Is.Zero, actor.name);
                    Assert.That(output.NonFiniteInputCount, Is.Zero, actor.name);
                    // Entry from standing: 0.4 s blend, then the temporally damped body solve settles over
                    // about one crawl cycle; contact checks start after that (1.5 s).
                    if (frame < 90) continue;
                    Assert.That(output.Mode, Is.EqualTo(UHPAGaitMode.Crawl), actor.name);
                    var body = actor.Character.RigData.Body;
                    armClamps[i] += actor.Character.Diagnostics.ArmUnreachableCount;
                    // A reach clamp is a defect only if it moves the hand visibly: hold the arm IK
                    // residual to the same tolerance as every support contact.
                    Assert.That(actor.Character.Diagnostics.MaxArmError, Is.LessThanOrEqualTo(limits.RelativeContactError * actor.BodyHeight),
                        actor.name + " arm reach error, frame " + frame + ", clamps " + actor.Character.Diagnostics.ArmUnreachableCount);
                    for (int side=0;side<2;side++)
                    {
                        if (side==1 && actor.RightHandItem) continue;
                        var arm = side==0 ? body.LeftArm : body.RightArm;
                        var shoulder = actor.Rig[side==0 ? BoneRole.LeftUpperArm : BoneRole.RightUpperArm];
                        var wrist = actor.Rig[side==0 ? BoneRole.LeftHand : BoneRole.RightHand];
                        float ratio = Vector3.Distance(wrist.position,shoulder.position)/arm.Reach;
                        maxReach[i] = Mathf.Max(maxReach[i],ratio);
                        Assert.That(ratio,Is.LessThanOrEqualTo(CrawlBodySolver.MaximumArmDistance(arm) / arm.Reach + .005f),actor.name + " palm reach ratio");
                    }
                    var hips = actor.Rig[BoneRole.Hips];
                    var pelvisDelta = Quaternion.Inverse(actor.Rig.Root.rotation) * hips.rotation
                        * Quaternion.Inverse((Quaternion)body.HipsRotationInRoot);
                    Assert.That(Mathf.DeltaAngle(0, pelvisDelta.eulerAngles.x), Is.InRange(50f, 90f), actor.name + " solved pelvis pitch");
                    float hipHeight = actor.Rig.Root.InverseTransformDirection(hips.position - actor.Rig.Root.position).y;
                    // Root-frame pelvis must move smoothly: a snap when a knee plants or lifts shows up
                    // as a large second difference; the smooth swing surge stays well below it.
                    Vector3 hipLocal = actor.Rig.Root.InverseTransformPoint(hips.position);
                    if (frame > 91)
                        Assert.That((hipLocal - 2f * previousHip[i] + olderHip[i]).magnitude, Is.LessThanOrEqualTo(.06f * actor.LegReach),
                            actor.name + " pelvis snap, frame " + frame);
                    olderHip[i] = previousHip[i];
                    previousHip[i] = hipLocal;
                    for (int side = 0; side < 2; side++)
                    {
                        // Kneeling shin lies close to the floor (top of the foot down), not a raised frog foot.
                        var kneeBone = actor.Rig[side == 0 ? BoneRole.LeftLowerLeg : BoneRole.RightLowerLeg];
                        var ankle = actor.Rig[side == 0 ? BoneRole.LeftFoot : BoneRole.RightFoot];
                        var crawlState = actor.GaitSource.State.Crawl;
                        if ((side == 0 ? crawlState.LeftKnee.Planted : crawlState.RightKnee.Planted) == 0) continue;
                        Vector3 shin = ankle.position - kneeBone.position;
                        Assert.That(Vector3.Angle(shin, Vector3.ProjectOnPlane(shin, Vector3.up)), Is.LessThanOrEqualTo(30f),
                            actor.name + " shin pitch, side " + side);
                    }
                    Assert.That(hipHeight, Is.LessThanOrEqualTo(.6f * body.HipsReference.y), actor.name);
                    for (int support = 0; support < 4; support++)
                    {
                        var target = Support(output, support);
                        if (target.Weight <= 0) { previousPlanted[i, support] = false; continue; }
                        var evaluated = EvaluatedSupport(actor, support);
                        var crawl = actor.GaitSource.State.Crawl;
                        var supportState = support == 0 ? crawl.LeftKnee : support == 1 ? crawl.RightKnee
                            : support == 2 ? crawl.LeftPalm : crawl.RightPalm;
                        string supportName = support == 0 ? "left knee/shin" : support == 1 ? "right knee/shin"
                            : support == 2 ? "left palm" : "right palm";
                        string context = $"{actor.name}, support={supportName}, frame={frame}, phase={crawl.Phase:R}, "
                            + $"supportPhase={supportState.Phase:R}, swing={supportState.SwingProgress:R}, planted={target.Planted}, "
                            + $"evaluated={evaluated:R}, target={target.ContactPosition}, "
                            + $"armClamps={actor.Character.Diagnostics.ArmUnreachableCount}, armError={actor.Character.Diagnostics.MaxArmError:R}";
                        Assert.That(evaluated.y, Is.GreaterThanOrEqualTo(-.003f * actor.LegReach), context + " floor");
                        if (target.Planted != 0)
                        {
                            if (previousPlanted[i, support])
                                Assert.That(Vector3.Distance(evaluated, anchors[i, support]),
                                    Is.LessThanOrEqualTo(limits.RelativeContactError * actor.BodyHeight), context + " support slide");
                            else anchors[i, support] = evaluated;
                            Assert.That(Vector3.Distance(evaluated, (Vector3)target.ContactPosition),
                                Is.LessThanOrEqualTo(limits.RelativeContactError * actor.BodyHeight), context + " contact error");
                        }
                        previousPlanted[i, support] = target.Planted != 0;
                    }
                    if (actor.RightHandItem)
                    {
                        Assert.That(output.RightPalm.Weight, Is.Zero);
                        // Carry pose: wrist tucked below the shoulder and clear of the floor.
                        var wrist = actor.Rig[BoneRole.RightHand];
                        var shoulder = actor.Rig[BoneRole.RightUpperArm];
                        float armReach = body.RightArm.Reach;
                        Assert.That(wrist.position.y, Is.GreaterThanOrEqualTo(.12f * armReach), actor.name + " carried hand floor");
                        Assert.That(wrist.position.y, Is.LessThan(shoulder.position.y), actor.name + " carried hand below shoulder");
                        Vector3 forward = actor.Rig.Root.forward;
                        Assert.That(Vector3.Dot(wrist.position - shoulder.position, forward), Is.LessThan(.1f * armReach),
                            actor.name + " carried hand not thrust forward");
                    }
                }
            }
            for (int i = 0; i < count; i++)
            {
                Assert.That(bodies[i].Character.Diagnostics.EvaluationCount - before[i], Is.GreaterThanOrEqualTo(300));
                Debug.Log($"{bodies[i].name}: max palm reach ratio={maxReach[i]:R}, arm Unreachable={armClamps[i]}");
            }
            // Errors and exceptions already fail the test; informational logs (e.g. TMP font upgrade notes) are allowed.
            yield return null;
        }

        private static UHPAFootGaitOutput Support(in UHPAGaitOutput output, int index)
        {
            switch (index)
            {
                case 0: return output.LeftKnee;
                case 1: return output.RightKnee;
                case 2: return output.LeftPalm;
                default: return output.RightPalm;
            }
        }

        private static Vector3 EvaluatedSupport(GaitShowcaseLoop actor, int index)
        {
            bool left = (index & 1) == 0;
            if (index < 2)
            {
                var knee = actor.Rig[left ? BoneRole.LeftLowerLeg : BoneRole.RightLowerLeg];
                var foot = actor.Rig[left ? BoneRole.LeftFoot : BoneRole.RightFoot];
                var leg = left ? actor.Character.RigData.Body.LeftLeg : actor.Character.RigData.Body.RightLeg;
                var output = actor.GaitSource.Output;
                var anchor = (Vector3)(left ? output.LeftKnee.ContactPosition : output.RightKnee.ContactPosition);
                return (Vector3)CrawlContact.RollingKneeContact(knee.position, foot.position, anchor,
                    new float3(0,1,0), leg.MiddleContactDepth, CrawlContact.KneeRollFraction * leg.LowerLength);
            }
            var hand = actor.Rig[left ? BoneRole.LeftHand : BoneRole.RightHand];
            var arm = left ? actor.Character.RigData.Body.LeftArm : actor.Character.RigData.Body.RightArm;
            return hand.position + hand.TransformDirection((Vector3)arm.PalmNormalLocal)
                * CrawlContact.PalmDepth(arm, actor.Character.RigData.Body, UHPAGaitSettings.Default);
        }

        [UnityTest]
        public IEnumerator WarmCrawlPipelineDoesNotAllocate()
        {
            var director = Build();
            for (int i = 0; i < 120; i++) { UnityEngine.Physics.SyncTransforms(); director.Tick(Dt); }
            long calls;
            bool recorderValid;
            var options = ProfilerRecorderOptions.SumAllSamplesInFrame | ProfilerRecorderOptions.CollectOnlyOnCurrentThread;
            using (var recorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC.Alloc", 65536, options))
            {
                recorderValid = recorder.Valid;
                for (int frame = 0; frame < 300; frame++)
                {
                    UnityEngine.Physics.SyncTransforms();
                    for (int i = 0; i < director.Bodies.Length; i++)
                        if (director.Bodies[i].StationIndex == 8) director.Bodies[i].Tick(Dt);
                }
                recorder.Stop();
                calls = 0;
                for (int i = 0; i < recorder.Count; i++) calls += recorder.GetSample(i).Count;
            }
            Assert.That(recorderValid, Is.True, "GC.Alloc recorder is required for the allocation acceptance check.");
            Assert.That(calls, Is.Zero, "Warm crawl movement, pose fill and animation graph evaluation must allocate zero managed objects.");
            yield return null;
        }
    }
}
#endif
