using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Animation;
using UHPA.Baked;
using UHPA.Editor.Calibration;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Mathematics;
using UnityEngine;

namespace UHPA.Tests
{
    public sealed class ArmClearanceTests
    {
        [Test]
        public void WideTunicExcludesArmDescendantsAndKeepsHandAndElbowOutsideClothes()
        {
            using (var rig = new HumanoidTestRig())
            {
                var mesh = new Mesh { name = "Owned synthetic tunic" };
                try
                {
                    var root = rig.Root.transform;
                    var descendant = new GameObject("Unmapped hand deformation bone").transform;
                    descendant.SetParent(rig.Binding[BoneRole.LeftHand], false);
                    var bones = new[] { rig.Binding[BoneRole.Hips], descendant, rig.Binding[BoneRole.RightHand] };
                    var vertices = new List<Vector3>();
                    var weights = new List<BoneWeight>();
                    // Eight rings make the independent expected bound exact in every band.
                    for (int band = 0; band < 8; band++)
                        foreach (float x in new[] { -.38f, .38f })
                            foreach (float z in new[] { -.25f, .25f })
                            {
                                vertices.Add(new Vector3(x, 1.5f - band * .11f, z));
                                weights.Add(new BoneWeight { boneIndex0 = 0, weight0 = 1 });
                            }
                    // Arm geometry is wider than the tunic, but must not influence its own side.
                    vertices.Add(new Vector3(-2, 1.2f, 0));
                    vertices.Add(new Vector3(2, 1.2f, 0));
                    weights.Add(new BoneWeight { boneIndex0 = 1, weight0 = 1 });
                    weights.Add(new BoneWeight { boneIndex0 = 2, weight0 = 1 });
                    mesh.SetVertices(vertices);
                    mesh.boneWeights = weights.ToArray();
                    mesh.bindposes = bones.Select(b => b.worldToLocalMatrix * root.localToWorldMatrix).ToArray();
                    var triangles = new List<int>();
                    for (int band = 0; band < 7; band++)
                        for (int edge = 0; edge < 4; edge++)
                        {
                            int a = band * 4 + edge, b = band * 4 + (edge + 1) % 4;
                            triangles.AddRange(new[] { a, b, a + 4, b, b + 4, a + 4 });
                        }
                    mesh.triangles = triangles.ToArray();
                    mesh.RecalculateBounds();
                    var skin = rig.Root.AddComponent<SkinnedMeshRenderer>();
                    skin.bones = bones; skin.rootBone = root; skin.sharedMesh = mesh;
                    string before = JsonUtility.ToJson(rig.Definition);
                    var report = ArmClearanceCalibrator.Calibrate(rig.Root, rig.Definition);
                    Assert.That(report.Success, Is.True, string.Join("; ", report.Warnings));
                    Assert.That(JsonUtility.ToJson(rig.Definition), Is.EqualTo(before));
                    rig.Definition.SetArmClearance(report.Left, report.Right);
                    using (var baked = UHPARigData.Bake(HumanoidMeasurements.Capture(rig.Binding)))
                    {
                        var source = new UHPAGaitMotionSource(baked, UHPAGaitSettings.Default);
                        source.SetInput(Input());
                        var pose = new UHPAPoseInput();
                        source.Fill(ref pose, 1f / 60f);
                        Check(source.Output.LeftHand, baked.Body.LeftArm, -1);
                        Check(source.Output.RightHand, baked.Body.RightArm, 1);
                        for (int i = 0; i < 32; i++) source.Fill(ref pose, 1f / 60f);
                        long beforeAllocation = GC.GetAllocatedBytesForCurrentThread();
                        for (int i = 0; i < 1000; i++) source.Fill(ref pose, 1f / 60f);
                        long allocated = GC.GetAllocatedBytesForCurrentThread() - beforeAllocation;
                        Assert.That(allocated, Is.Zero, "Calibrated idle source must not allocate after warmup.");
                        foreach (var profile in new[] { baked.Body.LeftArmClearance, baked.Body.RightArmClearance })
                            Assert.That(profile.Sample(1.2f).x, Is.EqualTo(.38f).Within(1e-4f));
                    }
                }
                finally { UnityEngine.Object.DestroyImmediate(mesh); }
            }
        }

        [Test]
        public void UncalibratedHandTargetRemainsTheSkeletonHeuristic()
        {
            using (var rig = new HumanoidTestRig())
            using (var baked = UHPARigData.Bake(HumanoidMeasurements.Capture(rig.Binding)))
            {
                var source = new UHPAGaitMotionSource(baked, UHPAGaitSettings.Default);
                source.SetInput(Input());
                var pose = new UHPAPoseInput();
                source.Fill(ref pose, 1f / 60f);
                foreach (bool left in new[] { true, false })
                {
                    var arm = left ? baked.Body.LeftArm : baked.Body.RightArm;
                    var leg = left ? baked.Body.LeftLeg : baked.Body.RightLeg;
                    var hand = left ? source.Output.LeftHand : source.Output.RightHand;
                    float side = left ? -1 : 1;
                    float x = side * (math.max(math.abs(arm.UpperReference.x), math.abs(leg.UpperReference.x)) + .06f * arm.Reach);
                    float distance = math.min(.98f * arm.Reach, math.sqrt(arm.UpperLength * arm.UpperLength
                        + arm.LowerLength * arm.LowerLength + 2 * arm.UpperLength * arm.LowerLength * math.cos(hand.ElbowRadians)));
                    float vertical = math.sqrt(distance * distance - math.square(x - arm.UpperReference.x));
                    float3 expected = arm.UpperReference + new float3(x - arm.UpperReference.x,
                        -vertical * math.cos(math.radians(5)), vertical * math.sin(math.radians(5)));
                    Assert.That(math.distance(hand.TargetInRoot, expected), Is.LessThan(1e-6f));
                    Assert.That(math.distance(left ? pose.LeftArm.BendHint : pose.RightArm.BendHint, new float3(0, 0, -1)), Is.LessThan(1e-6f));
                }
            }
        }

        private static void Check(UHPAHandGaitOutput hand, UHPALimbData arm, float side)
        {
            float clearance = .07f * arm.Reach;
            Assert.That(side * hand.TargetInRoot.x, Is.GreaterThanOrEqualTo(.38f + clearance - 1e-4f));
            Assert.That(side * hand.ElbowInRoot.x, Is.GreaterThanOrEqualTo(.38f + clearance - 1e-4f));
            Assert.That(math.distance(hand.TargetInRoot, arm.UpperReference), Is.LessThanOrEqualTo(.98f * arm.Reach + 1e-6f));
        }
        private static UHPAGaitInput Input() => new UHPAGaitInput
        {
            RootRotation = quaternion.identity, GroundNormal = new float3(0, 1, 0),
            SupportRotation = quaternion.identity, SupportDeltaRotation = quaternion.identity,
            DeltaTime = 1f / 60f
        };
    }
}
