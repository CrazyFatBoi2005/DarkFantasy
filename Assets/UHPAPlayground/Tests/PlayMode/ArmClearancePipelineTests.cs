#if UNITY_EDITOR
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Animation;
using UHPA.Baked;
using UHPA.Gait;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace UHPA.Playground.Tests
{
    [PrebuildSetup("UHPA.Playground.Tests.ArmClearancePlayModeSetup")]
    [PostBuildCleanup("UHPA.Playground.Tests.ArmClearancePlayModeSetup")]
    public sealed class ArmClearancePipelineTests
    {
        [TestCase("GloomSprout")]
        [TestCase("zombie-rigged")]
        [TestCase("IndependentMannequin")]
        public void ThreeSecondsOfWalkingKeepEvaluatedHandAndForearmClearAndReachable(string body)
        {
            string path = "Assets/UHPAPlayground/Tests/Generated/ArmClearance-" + body + "-Play.asset";
            var definition = AssetDatabase.LoadAssetAtPath<RigDefinition>(path);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UHPAPlayground/Fixtures/LabBodies/" + body + "-lab.prefab");
            Assert.That(definition, Is.Not.Null, "EditMode prebuild setup must prepare throwaway calibrated candidates.");
            Assert.That(prefab, Is.Not.Null);
            var actor = Object.Instantiate(prefab);
            try
            {
                actor.SetActive(false);
                var visual = actor.transform.Find("Visual");
                Assert.That(visual, Is.Not.Null);
                Assert.That(RigBinder.TryBind(visual, definition, out var binding, out _), Is.True);
                // Lab fixtures ship in reference pose. Binding before animation captures its bind frame.
                var character = visual.gameObject.AddComponent<UHPACharacter>();
                character.Initialize(definition);
                character.AutomaticUpdate = false;
                actor.SetActive(true);
                Assert.That(character.Graph, Is.Not.Null);
                character.Graph.SetManualUpdate(true);
                var baked = character.RigData.Body;
                Assert.That(baked.LeftArmClearance.IsCalibrated, Is.True);
                Assert.That(baked.RightArmClearance.IsCalibrated, Is.True);
                var source = new UHPAGaitMotionSource(character.RigData, UHPAGaitSettings.Default);
                character.SetMotionSource(source);
                const float dt = 1f / 60f;
                for (int frame = 0; frame < 180; frame++)
                {
                    float speed = baked.MinimumLegReach;
                    visual.position += visual.forward * speed * dt;
                    var input = new UHPAGaitInput
                    {
                        RootPosition = visual.position, RootRotation = visual.rotation,
                        ActualVelocity = (float3)visual.forward * speed, DeltaTime = dt,
                        GroundPoint = new float3(visual.position.x, 0, visual.position.z),
                        GroundNormal = new float3(0, 1, 0), Grounded = 1, HasGroundedSample = 1,
                        SupportRotation = quaternion.identity, SupportDeltaRotation = quaternion.identity
                    };
                    source.SetInput(input);
                    character.Tick(dt);
                    character.Graph.Evaluate(dt);
                    foreach (bool left in new[] { true, false })
                    {
                        float side = left ? -1 : 1;
                        var arm = left ? baked.LeftArm : baked.RightArm;
                        var profile = left ? baked.LeftArmClearance : baked.RightArmClearance;
                        var shoulder = binding[left ? BoneRole.LeftUpperArm : BoneRole.RightUpperArm];
                        var elbow = binding[left ? BoneRole.LeftLowerArm : BoneRole.RightLowerArm];
                        var hand = binding[left ? BoneRole.LeftHand : BoneRole.RightHand];
                        float midline = (baked.LeftArm.UpperReference.x + baked.RightArm.UpperReference.x) * .5f;
                        // Remove the evaluated shoulder translation and carried torso rotation: the
                        // silhouette and targets share the same bind-root body frame.
                        quaternion carried = math.mul(math.mul(quaternion.RotateY(source.Output.TorsoCounterYawRadians),
                            quaternion.RotateX(source.Output.TorsoLeanRadians)), source.Output.PelvisRotation);
                        var inverse = math.inverse(math.mul((quaternion)visual.rotation, carried));
                        float3 handLocal = arm.UpperReference + math.mul(inverse, (float3)(hand.position - shoulder.position));
                        float3 elbowLocal = arm.UpperReference + math.mul(inverse, (float3)(elbow.position - shoulder.position));
                        string sample = body + "/" + (left ? "L" : "R") + " frame=" + frame;
                        CheckBound(handLocal, profile, arm.Reach, midline, side, sample + " hand");
                        CheckBound(elbowLocal, profile, arm.Reach, midline, side, sample + " elbow");
                        // Also inspect the interior of the evaluated forearm, not just planner targets.
                        for (int point = 1; point < 4; point++)
                            CheckBound(math.lerp(elbowLocal, handLocal, point * .25f), profile,
                                arm.Reach, midline, side, sample + " forearm");
                        Assert.That(Vector3.Distance(hand.position, shoulder.position),
                            Is.LessThanOrEqualTo(.98f * arm.Reach + 1e-4f), sample);
                    }
                    Assert.That(character.Diagnostics.ArmUnreachableCount, Is.Zero, body + " frame=" + frame);
                    Assert.That(character.Diagnostics.NonFiniteInputCount, Is.Zero);
                }
                Assert.That(character.Diagnostics.EvaluationCount, Is.GreaterThanOrEqualTo(180));
            }
            finally { Object.DestroyImmediate(actor); }
        }

        private static void CheckBound(float3 point, UHPArmClearanceData profile, float reach,
            float midline, float side, string sample)
        {
            float3 bound = profile.Sample(point.y);
            float outside = math.max(0, math.max(point.z - bound.y, bound.z - point.z));
            // Outside the front/back extent the arm may smoothly return toward the skeleton.
            // Distance to the extruded band remains separated even as lateral pressure relaxes.
            float lateralGap = math.max(0, side * (point.x - midline) - bound.x);
            Assert.That(math.length(new float2(lateralGap, outside)),
                Is.GreaterThanOrEqualTo(.07f * reach - 2e-4f), sample);
        }
    }
}
#endif
