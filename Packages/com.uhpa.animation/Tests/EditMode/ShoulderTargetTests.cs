using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using NUnit.Framework;
using UHPA.Animation;
using UHPA.Anatomy;
using UHPA.Baked;
using UHPA.Locomotion;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace UHPA.Tests
{
    public sealed class ShoulderTargetTests
    {
        [Test]
        public void ShoulderPayloadIsLosslessAndKeepsOriginalPacketLayout()
        {
            Assert.That(UnsafeUtility.SizeOf<UHPALimbTarget>(), Is.EqualTo(96));
            Assert.That(UnsafeUtility.SizeOf<UHPAPoseInput>(), Is.EqualTo(508));
            Assert.That(Marshal.OffsetOf<UHPALimbTarget>(nameof(UHPALimbTarget.AuxiliaryTargetMode)).ToInt32(), Is.EqualTo(14));
            Assert.That(Marshal.OffsetOf<UHPALimbTarget>(nameof(UHPALimbTarget.Rotation)).ToInt32(), Is.EqualTo(16));
            var point = math.asfloat(new uint3(0x3f123457u, 0xbf765431u, 0x3eabcdefu));
            float weight = math.asfloat(0x3f234567u);
            var original = new UHPALimbTarget { Rotation = quaternion.identity, LowerBaseFollowWeight = .73123455f };
            var target = original.WithShoulderTarget(point, weight);
            Assert.That(target.UsesShoulderTarget, Is.True);
            Assert.That(math.all(math.asuint(target.ShoulderPosition) == math.asuint(point)), Is.True);
            Assert.That(math.asuint(target.ShoulderTargetWeight), Is.EqualTo(math.asuint(weight)));
            Assert.That(math.asuint(target.LowerBaseFollowWeight), Is.EqualTo(math.asuint(original.LowerBaseFollowWeight)));
            Assert.That(original.AuxiliaryTargetMode, Is.EqualTo(UHPALimbAuxiliaryTargetMode.MiddleContact));
            Assert.That(original.ShoulderTargetWeight, Is.Zero);
        }

        [Test]
        public void InvalidTagsLegShoulderTargetsAndNonFinitePayloadsAreRejected()
        {
            using (var rig = new HumanoidTestRig())
            {
                var packet = Packet(rig.Binding);
                Assert.That(packet.IsFinite, Is.True);
                packet.LeftArm.AuxiliaryTargetMode = (UHPALimbAuxiliaryTargetMode)2;
                Assert.That(packet.IsFinite, Is.False);
                packet.LeftArm.SetShoulderTarget(new float3(.1f, .2f, .3f), 1);
                Assert.That(packet.IsFinite, Is.True);
                packet.LeftLeg = packet.LeftArm;
                Assert.That(packet.IsFinite, Is.False);
                packet.LeftLeg = new UHPALimbTarget { Rotation = quaternion.identity };
                packet.LeftArm.ShoulderPosition = new float3(float.NaN, 0, 0);
                Assert.That(packet.IsFinite, Is.False);
                packet.LeftArm.SetShoulderTarget(float3.zero, float.PositiveInfinity);
                Assert.That(packet.IsFinite, Is.False);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BakedOptionalClavicleAndNeckReferencesUseActualMappedPivots(bool shoulders)
        {
            using (var fixture = new ShoulderRig(shoulders))
            using (var baked = UHPARigData.Bake(HumanoidMeasurements.Capture(fixture.Binding)))
            {
                var body = baked.Body;
                Assert.That(body.HasLeftClavicle, Is.EqualTo(shoulders));
                Assert.That(body.HasRightClavicle, Is.EqualTo(shoulders));
                AssertPoint(body.NeckReference, InRoot(fixture.Binding, fixture.Binding[BoneRole.Neck].position));
                if (shoulders)
                {
                    AssertPoint(body.LeftClavicleReference, InRoot(fixture.Binding, fixture.Binding[BoneRole.LeftShoulder].position));
                    AssertPoint(body.RightClavicleReference, InRoot(fixture.Binding, fixture.Binding[BoneRole.RightShoulder].position));
                }
            }
            using (var fixture = new HumanoidTestRig())
            using (var baked = UHPARigData.Bake(HumanoidMeasurements.Capture(fixture.Binding)))
                AssertPoint(baked.Body.NeckReference, baked.Body.HeadReference);
        }

        [TestCase(false, 1f)]
        [TestCase(true, 1f)]
        [TestCase(true, 2.5f)]
        public void NativeArmOriginFollowsMappedClavicleAfterTorsoOffsetsWithoutStretch(bool right, float scale)
        {
            using (var fixture = new ShoulderRig(true, scale))
            using (var baked = UHPARigData.Bake(HumanoidMeasurements.Capture(fixture.Binding)))
            {
                var binding = fixture.Binding;
                BoneRole shoulderRole = right ? BoneRole.RightShoulder : BoneRole.LeftShoulder;
                BoneRole upperRole = right ? BoneRole.RightUpperArm : BoneRole.LeftUpperArm;
                BoneRole middleRole = right ? BoneRole.RightLowerArm : BoneRole.LeftLowerArm;
                BoneRole endRole = right ? BoneRole.RightHand : BoneRole.LeftHand;
                var packet = Packet(binding);
                packet.PelvisOffset = new float3(.04f, .06f, .03f);
                packet.PelvisRotation = quaternion.RotateZ(.12f);
                packet.SpineRotation = quaternion.RotateX(.23f);
                packet.ChestRotation = quaternion.RotateY(-.19f);
                var ownedRoles = new[] { BoneRole.Hips, BoneRole.Spine, BoneRole.Chest };
                var localPositions = ownedRoles.Select(role => binding[role].localPosition).ToArray();
                var localRotations = ownedRoles.Select(role => binding[role].localRotation).ToArray();
                binding[BoneRole.Hips].position += (Vector3)math.rotate(packet.RootRotation, packet.PelvisOffset);
                ApplyOffset(binding, BoneRole.Hips, packet.PelvisRotation);
                ApplyOffset(binding, BoneRole.Spine, packet.SpineRotation);
                ApplyOffset(binding, BoneRole.Chest, packet.ChestRotation);
                Vector3 expectedPivot = binding[shoulderRole].position;
                Vector3 incomingOrigin = binding[upperRole].position;
                Vector3 swingAxis = binding.Root.forward;
                Vector3 desiredOrigin = expectedPivot + Quaternion.AngleAxis(right ? -43 : 43, swingAxis) * (incomingOrigin - expectedPivot);
                float clavicleLength = Vector3.Distance(expectedPivot, incomingOrigin);
                for (int i = 0; i < ownedRoles.Length; i++)
                {
                    binding[ownedRoles[i]].localPosition = localPositions[i];
                    binding[ownedRoles[i]].localRotation = localRotations[i];
                }
                var arm = new UHPALimbTarget
                {
                    Position = InRoot(binding, desiredOrigin + binding.Root.forward * .25f + binding.Root.up * -.2f),
                    Rotation = quaternion.identity, BendHint = new float3(0, 0, 1), Weight = 1,
                    LowerBaseFollowWeight = 1
                }.WithShoulderTarget(InRoot(binding, desiredOrigin), 1);
                if (right) packet.RightArm = arm; else packet.LeftArm = arm;
                using (var graph = Graph(fixture))
                {
                    graph.SetInput(packet);
                    graph.Evaluate(1f / 60f);
                    Assert.That(graph.Diagnostics.EvaluationCount, Is.GreaterThan(0));
                    Assert.That(graph.Diagnostics.NonFiniteInputCount, Is.Zero);
                    AssertPoint(binding[shoulderRole].position, expectedPivot);
                    AssertPoint(binding[upperRole].position, desiredOrigin);
                    Assert.That(Vector3.Distance(binding[upperRole].position, incomingOrigin), Is.GreaterThan(clavicleLength * .3f));
                    Assert.That(Vector3.Distance(binding[shoulderRole].position, binding[upperRole].position), Is.EqualTo(clavicleLength).Within(2e-5f));
                    var limb = right ? baked.Body.RightArm : baked.Body.LeftArm;
                    Assert.That(Vector3.Distance(binding[upperRole].position, binding[middleRole].position), Is.EqualTo(limb.UpperLength).Within(2e-5f));
                    Assert.That(Vector3.Distance(binding[middleRole].position, binding[endRole].position), Is.EqualTo(limb.LowerLength).Within(2e-5f));
                }
            }
        }

        [Test]
        public void NativeShoulderAndProceduralWeightsBlendOnceAndZeroDisablesMotion()
        {
            using (var fixture = new ShoulderRig(true))
            {
                var binding = fixture.Binding;
                var shoulder = binding[BoneRole.LeftShoulder];
                Quaternion baseline = shoulder.localRotation;
                var packet = Packet(binding);
                Vector3 desired = shoulder.position + Quaternion.AngleAxis(60, binding.Root.forward)
                    * (binding[BoneRole.LeftUpperArm].position - shoulder.position);
                packet.LeftArm = Arm(binding).WithShoulderTarget(InRoot(binding, desired), .5f);
                using (var graph = Graph(fixture))
                {
                    graph.SetInput(packet); graph.Evaluate(1f / 60f);
                    Quaternion full = shoulder.localRotation;
                    Assert.That(Quaternion.Angle(baseline, full), Is.EqualTo(30).Within(.05f));
                    packet.ProceduralWeight = .5f;
                    graph.SetInput(packet); graph.Evaluate(1f / 60f);
                    Assert.That(Quaternion.Angle(shoulder.localRotation, Quaternion.Slerp(baseline, full, .5f)), Is.LessThan(.05f));
                    packet.ProceduralWeight = 1;
                    packet.LeftArm.ShoulderTargetWeight = 0;
                    graph.SetInput(packet); graph.Evaluate(1f / 60f);
                    Assert.That(Quaternion.Angle(shoulder.localRotation, baseline), Is.LessThan(.05f));
                }
            }
        }

        [Test]
        public void MissingOptionalShoulderPreservesTheOriginalArmSolution()
        {
            using (var fixture = new ShoulderRig(false))
            {
                var binding = fixture.Binding;
                var packet = Packet(binding);
                packet.LeftArm = Arm(binding);
                using (var graph = Graph(fixture))
                {
                    graph.SetInput(packet); graph.Evaluate(1f / 60f);
                    Vector3 origin = binding[BoneRole.LeftUpperArm].position;
                    Vector3 hand = binding[BoneRole.LeftHand].position;
                    Quaternion upper = binding[BoneRole.LeftUpperArm].rotation;
                    packet.LeftArm.SetShoulderTarget(new float3(20, -30, 40), 1);
                    graph.SetInput(packet); graph.Evaluate(1f / 60f);
                    AssertPoint(binding[BoneRole.LeftUpperArm].position, origin);
                    AssertPoint(binding[BoneRole.LeftHand].position, hand);
                    Assert.That(Quaternion.Angle(binding[BoneRole.LeftUpperArm].rotation, upper), Is.LessThan(.05f));
                    Assert.That(graph.Diagnostics.NonFiniteInputCount, Is.Zero);
                }
            }
        }

        [Test]
        public void LegacyMiddleContactStillPinsTheKneeAndNeverMovesAClavicle()
        {
            using (var fixture = new ShoulderRig(true))
            {
                var binding = fixture.Binding;
                var packet = Packet(binding);
                Vector3 hip = binding[BoneRole.LeftUpperLeg].position;
                Vector3 knee = binding[BoneRole.LeftLowerLeg].position;
                Vector3 desired = hip + Quaternion.AngleAxis(20, binding.Root.right) * (knee - hip);
                Quaternion collar = binding[BoneRole.LeftShoulder].localRotation;
                packet.LeftLeg = new UHPALimbTarget
                {
                    Position = InRoot(binding, binding[BoneRole.LeftFoot].position), Rotation = quaternion.identity,
                    BendHint = new float3(0, 0, 1), Weight = 1, MiddleTargetWeight = 1,
                    MiddlePosition = InRoot(binding, desired), TrailingDirection = new float3(0, 0, -1)
                };
                Assert.That(packet.LeftLeg.UsesShoulderTarget, Is.False);
                using (var graph = Graph(fixture))
                {
                    graph.SetInput(packet); graph.Evaluate(1f / 60f);
                    AssertPoint(binding[BoneRole.LeftLowerLeg].position, desired);
                    Assert.That(Quaternion.Angle(binding[BoneRole.LeftShoulder].localRotation, collar), Is.LessThan(.05f));
                    Assert.That(graph.Diagnostics.NonFiniteInputCount, Is.Zero);
                }
            }
        }

        [Test]
        public void TaggedPayloadAndBodyRemainBlittableInsideBurst()
        {
            using (var fixture = new ShoulderRig(true))
            using (var baked = UHPARigData.Bake(HumanoidMeasurements.Capture(fixture.Binding)))
            using (var result = new NativeArray<float4>(1, Allocator.TempJob))
            {
                var packet = Packet(fixture.Binding);
                packet.LeftArm = Arm(fixture.Binding).WithShoulderTarget(new float3(.12345679f, -.23456789f, .34567891f), .7654321f);
                new ReadShoulderJob { Body = baked.Body, Input = packet, Result = result }.Run();
                Assert.That(math.all(result[0] == new float4(packet.LeftArm.ShoulderPosition, packet.LeftArm.ShoulderTargetWeight)), Is.True);
                Assert.That(UnsafeUtility.IsBlittable<UHPAPoseInput>(), Is.True);
                Assert.That(UnsafeUtility.IsBlittable<UHPABodyData>(), Is.True);
            }
        }

        [BurstCompile(CompileSynchronously = true)]
        private struct ReadShoulderJob : IJob
        {
            public UHPABodyData Body;
            public UHPAPoseInput Input;
            public NativeArray<float4> Result;
            public void Execute()
            {
                Result[0] = Input.IsFinite && Body.HasLeftClavicle
                    ? new float4(Input.LeftArm.ShoulderPosition, Input.LeftArm.ShoulderTargetWeight) : new float4(-1);
            }
        }

        private static UHPALimbTarget Arm(RigBinding binding) => new UHPALimbTarget
        {
            Position = InRoot(binding, binding[BoneRole.LeftHand].position), Rotation = quaternion.identity,
            BendHint = new float3(0, 0, 1), Weight = 1, LowerBaseFollowWeight = 1
        };
        private static UHPAPoseInput Packet(RigBinding binding) => new UHPAPoseInput
        {
            RootPosition = binding.Root.position, RootRotation = binding.Root.rotation, PelvisRotation = quaternion.identity,
            ProceduralWeight = 1,
            LeftLeg = new UHPALimbTarget { Rotation = quaternion.identity }, RightLeg = new UHPALimbTarget { Rotation = quaternion.identity },
            LeftArm = new UHPALimbTarget { Rotation = quaternion.identity }, RightArm = new UHPALimbTarget { Rotation = quaternion.identity }
        };
        private static float3 InRoot(RigBinding binding, Vector3 point) => Quaternion.Inverse(binding.Root.rotation) * (point - binding.Root.position);
        private static void ApplyOffset(RigBinding binding, BoneRole role, quaternion offset)
        {
            Quaternion root = binding.Root.rotation;
            binding[role].rotation = root * (Quaternion)offset * Quaternion.Inverse(root) * binding[role].rotation;
        }
        private static void AssertPoint(float3 actual, float3 expected) => Assert.That(math.distance(actual, expected), Is.LessThan(2e-5f));
        private static UHPAAnimationGraph Graph(ShoulderRig fixture)
        {
            var graph = new UHPAAnimationGraph(fixture.Animator, fixture.Binding, fixture.Baked);
            graph.SetManualUpdate(true); graph.Play(); return graph;
        }

        private sealed class ShoulderRig : IDisposable
        {
            private readonly HumanoidTestRig original;
            public RigBinding Binding { get; }
            public Animator Animator { get; }
            public UHPARigData Baked { get; }
            public ShoulderRig(bool shoulders, float scale = 1)
            {
                original = new HumanoidTestRig(scale);
                var root = original.Binding.Root;
                var joints = original.Binding.Bones.ToDictionary(pair => pair.Key, pair => pair.Value);
                Transform Add(BoneRole role, Vector3 point, Transform parent)
                {
                    var node = new GameObject("arbitrary_" + joints.Count).transform;
                    node.SetParent(parent, false);
                    node.SetPositionAndRotation(root.position + root.rotation * point * scale, root.rotation * Quaternion.Euler(11, -17, 23));
                    joints.Add(role, node); return node;
                }
                var chest = Add(BoneRole.Chest, new Vector3(0, 1.42f, 0), joints[BoneRole.Spine]);
                foreach (var role in new[] { BoneRole.LeftUpperArm, BoneRole.RightUpperArm, BoneRole.Head }) joints[role].SetParent(chest, true);
                var neck = Add(BoneRole.Neck, new Vector3(0, 1.64f, 0), chest);
                joints[BoneRole.Head].SetParent(neck, true);
                if (shoulders)
                {
                    foreach (bool right in new[] { false, true })
                    {
                        var upperRole = right ? BoneRole.RightUpperArm : BoneRole.LeftUpperArm;
                        var collar = Add(right ? BoneRole.RightShoulder : BoneRole.LeftShoulder,
                            new Vector3(right ? .11f : -.11f, 1.46f, 0), chest);
                        // A real imported chain may contain unnamed, unmapped helpers between roles.
                        var helper = new GameObject("unmapped_import_node").transform;
                        helper.SetParent(collar, false);
                        helper.localRotation = Quaternion.Euler(-14, 32, 9);
                        joints[upperRole].SetParent(helper, true);
                    }
                }
                string Path(Transform node)
                {
                    var parts = new List<string>();
                    while (node != root) { parts.Add(node.name); node = node.parent; }
                    parts.Reverse(); return string.Join("/", parts);
                }
                original.Definition.Configure(joints.Select(pair => new BoneDefinition(pair.Key, Path(pair.Value),
                    pair.Value.localPosition, pair.Value.localRotation)), "optional-shoulder-native-fixture");
                if (!RigBinder.TryBind(root, original.Definition, out var binding, out var report))
                    throw new InvalidOperationException(string.Join(";", report.Issues.Select(issue => issue.Message)));
                Binding = binding;
                Baked = UHPARigData.Bake(HumanoidMeasurements.Capture(binding));
                Animator = root.gameObject.AddComponent<Animator>();
                Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            public void Dispose() { Baked.Dispose(); original.Dispose(); }
        }
    }
}
