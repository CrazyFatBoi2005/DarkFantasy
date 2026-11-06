#if UNITY_EDITOR
using System;
using NUnit.Framework;
using UHPA.Animation;
using UHPA.Anatomy;
using UHPA.Locomotion;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UHPA.Playground.Tests
{
    public sealed class UHPACharacterStandingTests
    {
        private const float DeltaTime = 1f / 60f;

        [TestCase("GloomSprout")]
        [TestCase("IndependentMannequin")]
        [TestCase("zombie-rigged")]
        public void ReferencePoseHasNoDriftAndNoSteadyStateAllocations(string name)
        {
            using (var fixture = new StandingFixture(name))
            {
                for (int frame = 1; frame <= 60; frame++)
                    fixture.Step();
                fixture.Snapshot();

                // Current-thread marker samples are collected immediately even though these manual
                // evaluations share one Unity frame. No frame-end aggregate needs to be flushed.
                var options = ProfilerRecorderOptions.StartImmediately
                    | ProfilerRecorderOptions.CollectOnlyOnCurrentThread;
                long recordedBytes = 0;
                long recordedCalls = 0;
                long allocated;
                bool recorderAvailable;
                using (var recorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC.Alloc", 65536, options))
                {
                    recorderAvailable = recorder.Valid;
                    long before = recorderAvailable ? 0 : GC.GetAllocatedBytesForCurrentThread();
                    for (int frame = 61; frame <= 600; frame++)
                        fixture.Step();
                    allocated = recorderAvailable ? 0 : GC.GetAllocatedBytesForCurrentThread() - before;
                    recorder.Stop();
                    if (recorderAvailable)
                    {
                        for (int i = 0; i < recorder.Count; i++)
                        {
                            var sample = recorder.GetSample(i);
                            recordedBytes += sample.Value;
                            recordedCalls += sample.Count;
                        }
                    }
                }

                fixture.AssertStable();
                fixture.AssertFeetAtReference();
                if (recorderAvailable)
                {
                    Assert.That(recordedBytes, Is.Zero, "GC.Alloc bytes during frames 61..600");
                    Assert.That(recordedCalls, Is.Zero, "GC.Alloc calls during frames 61..600");
                }
                else
                {
                    Assert.That(allocated, Is.Zero, "Main-thread allocation fallback during frames 61..600");
                }
                Assert.That(fixture.Character.Diagnostics.NonFiniteInputCount, Is.Zero);
                var animator = fixture.Character.GetComponent<Animator>();
                Assert.That(animator, Is.Not.Null);
                Assert.That(animator.runtimeAnimatorController, Is.Null);
            }
        }

        [TestCase("GloomSprout")]
        [TestCase("IndependentMannequin")]
        [TestCase("zombie-rigged")]
        public void ProceduralWeightTransitionsDoNotJump(string name)
        {
            using (var fixture = new StandingFixture(name))
            {
                for (int frame = 0; frame < 60; frame++)
                    fixture.Step();
                // A small real offset makes this exercise blending rather than only identity targets.
                var hips = fixture.Measurements.Rig[BoneRole.Hips];
                var referenceHipsRotation = hips.rotation;
                fixture.Character.SetMotionSource(new PelvisSource());
                for (int frame = 0; frame < 60; frame++)
                    fixture.Step();
                Assert.That(Quaternion.Angle(referenceHipsRotation, hips.rotation), Is.EqualTo(8f).Within(.1f),
                    "The job must apply the pelvis offset; a graph that never evaluates must not pass.");
                fixture.Snapshot();
                for (int frame = 0; frame < 180; frame++)
                {
                    fixture.Character.ProceduralWeight = frame < 90 ? 0 : 1;
                    fixture.Step();
                    fixture.AssertRotationStepAndSnapshot(15f);
                }
            }
        }

        [TestCase("GloomSprout", false)]
        [TestCase("GloomSprout", true)]
        [TestCase("zombie-rigged", false)]
        [TestCase("zombie-rigged", true)]
        [TestCase("IndependentMannequin", false)]
        public void WeightZeroUsesBindPoseAndIsContinuousAtBothEndpoints(string name, bool removeAvatar)
        {
            using (var fixture = new StandingFixture(name, removeAvatar))
            {
                fixture.Character.SetMotionSource(new PelvisSource());
                for (int frame = 0; frame < 60; frame++)
                    fixture.Step();
                fixture.Snapshot();
                for (int frame = 0; frame < 30; frame++)
                {
                    fixture.Character.ProceduralWeight = 0;
                    fixture.Step();
                    fixture.AssertRotationStepAndSnapshot(15f);
                }
                fixture.AssertAtBindPose();
                // Repeated zero evaluations must also write the baseline instead of allowing
                // the Animator's defaults to reappear after the first zero-weight evaluation.
                for (int frame = 0; frame < 10; frame++)
                    fixture.Step();
                fixture.AssertAtBindPose();
                fixture.Snapshot();
                for (int frame = 0; frame < 30; frame++)
                {
                    fixture.Character.ProceduralWeight = 1;
                    fixture.Step();
                    fixture.AssertRotationStepAndSnapshot(15f);
                }
            }
        }

        [TestCase("GloomSprout")]
        [TestCase("IndependentMannequin")]
        [TestCase("zombie-rigged")]
        public void ManualEvaluateRunsTheJobEveryFrame(string name)
        {
            using (var fixture = new StandingFixture(name))
            {
                int before = fixture.Character.Diagnostics.EvaluationCount;
                for (int frame = 0; frame < 10; frame++)
                    fixture.Step();
                Assert.That(fixture.Character.Diagnostics.EvaluationCount - before, Is.EqualTo(10),
                    "ProcessAnimation must run once per manual Evaluate.");
            }
        }

        [TestCase("GloomSprout")]
        [TestCase("IndependentMannequin")]
        [TestCase("zombie-rigged")]
        public void NaNTargetIsRejectedAndBonesRemainFinite(string name)
        {
            using (var fixture = new StandingFixture(name))
            {
                for (int frame = 0; frame < 60; frame++)
                    fixture.Step();
                int before = fixture.Character.Diagnostics.NonFiniteInputCount;
                fixture.Snapshot();
                var source = new NaNSource();
                fixture.Character.SetMotionSource(source);
                fixture.Step();
                fixture.Step();
                Assert.That(source.FillCount, Is.EqualTo(2), "Custom input must be filled before graph evaluation.");
                Assert.That(fixture.Character.Diagnostics.NonFiniteInputCount, Is.GreaterThan(before),
                    "NaN packet must be rejected by ProcessAnimation after Evaluate.");
                fixture.AssertStable();
                foreach (var bone in fixture.Bones)
                {
                    Assert.That(math.all(math.isfinite((float3)bone.position)), Is.True, bone.name);
                    Assert.That(math.all(math.isfinite(((quaternion)bone.rotation).value)), Is.True, bone.name);
                }
            }
        }

        [TestCase("GloomSprout")]
        [TestCase("IndependentMannequin")]
        [TestCase("zombie-rigged")]
        public void LimbDiagnosticsDescribeOnlyTheMostRecentEvaluation(string name)
        {
            using (var fixture = new StandingFixture(name))
            {
                fixture.Character.SetMotionSource(new UnreachableSource());
                fixture.Step();
                Assert.That(fixture.Character.Diagnostics.UnreachableCount, Is.GreaterThan(0));
                Assert.That(fixture.Character.Diagnostics.MaxLimbError, Is.GreaterThan(0));

                fixture.Character.SetMotionSource(new NaNSource());
                fixture.Step();
                var rejected = fixture.Character.Diagnostics;
                Assert.That(rejected.NonFiniteInputCount, Is.GreaterThan(0));
                Assert.That(rejected.UnreachableCount, Is.Zero);
                Assert.That(rejected.MaxLimbError, Is.Zero);

                fixture.Character.SetMotionSource(null);
                fixture.Character.ProceduralWeight = 0;
                for (int frame = 0; frame < 30; frame++)
                    fixture.Step();
                var disabled = fixture.Character.Diagnostics;
                Assert.That(disabled.NonFiniteInputCount, Is.EqualTo(rejected.NonFiniteInputCount));
                Assert.That(disabled.UnreachableCount, Is.Zero);
                Assert.That(disabled.MaxLimbError, Is.Zero);
            }
        }

        [TestCase("GloomSprout")]
        [TestCase("IndependentMannequin")]
        [TestCase("zombie-rigged")]
        public void TorsoOffsetsUseRootAxesAndIdentityPreservesThePose(string name)
        {
            using (var fixture = new StandingFixture(name))
            {
                fixture.Step();
                var source = new TorsoSource();
                fixture.Character.SetMotionSource(source);
                var roles = new[] { BoneRole.Spine, BoneRole.Chest, BoneRole.Neck, BoneRole.Head };
                foreach (var role in roles)
                {
                    var bone = fixture.Measurements.Rig[role];
                    if (bone == null) continue;
                    source.Role = role;
                    source.Offset = quaternion.identity;
                    fixture.Step();
                    Quaternion baseline = bone.rotation;
                    source.Offset = quaternion.RotateX(math.radians(11f));
                    fixture.Step();
                    var root = fixture.Measurements.Rig.Root;
                    Quaternion worldOffset = root.rotation * (Quaternion)source.Offset * Quaternion.Inverse(root.rotation);
                    Assert.That(Quaternion.Angle(worldOffset * baseline, bone.rotation), Is.LessThan(.1f), role.ToString());
                    source.Offset = quaternion.identity;
                    fixture.Step();
                    Assert.That(Quaternion.Angle(baseline, bone.rotation), Is.LessThan(.1f), role + " identity");
                    // Existing sources that leave the extension zero initialized retain identity semantics.
                    source.Offset = default;
                    fixture.Step();
                    Assert.That(Quaternion.Angle(baseline, bone.rotation), Is.LessThan(.1f), role + " default");
                }
                Assert.That(fixture.Character.Diagnostics.NonFiniteInputCount, Is.Zero);
            }
        }

        private sealed class TorsoSource : IUHPAMotionSource
        {
            public BoneRole Role;
            public quaternion Offset;
            public void Fill(ref UHPAPoseInput input, float deltaTime)
            {
                input.SpineRotation = input.ChestRotation = input.NeckRotation = input.HeadRotation = quaternion.identity;
                switch (Role)
                {
                    case BoneRole.Spine: input.SpineRotation = Offset; break;
                    case BoneRole.Chest: input.ChestRotation = Offset; break;
                    case BoneRole.Neck: input.NeckRotation = Offset; break;
                    case BoneRole.Head: input.HeadRotation = Offset; break;
                }
            }
        }

        private sealed class UnreachableSource : IUHPAMotionSource
        {
            public void Fill(ref UHPAPoseInput input, float deltaTime)
            {
                input.LeftLeg.Position += new float3(0, -100, 0);
            }
        }

        private sealed class NaNSource : IUHPAMotionSource
        {
            public int FillCount { get; private set; }
            public void Fill(ref UHPAPoseInput input, float deltaTime)
            {
                FillCount++;
                input.LeftLeg.Position.x = float.NaN;
                input.LeftLeg.Weight = 1;
            }
        }

        private sealed class PelvisSource : IUHPAMotionSource
        {
            public void Fill(ref UHPAPoseInput input, float deltaTime)
            {
                input.PelvisRotation = quaternion.AxisAngle(math.forward(), math.radians(8f));
                input.LeftLeg.Weight = 0;
                input.RightLeg.Weight = 0;
                input.LeftArm.Weight = 0;
                input.RightArm.Weight = 0;
            }
        }

        private sealed class StandingFixture : IDisposable
        {
            private readonly GameObject actor;
            private readonly Vector3[] positions;
            private readonly Quaternion[] rotations;
            private readonly Vector3[] bindPositions;
            private readonly Quaternion[] bindRotations;
            public readonly UHPACharacter Character;
            public readonly Transform[] Bones;
            public readonly HumanoidMeasurements Measurements;

            public StandingFixture(string name, bool removeAvatar = false)
            {
                string prefix = "Assets/UHPAPlayground/";
                var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(prefix + "Fixtures/LabBodies/" + name + "-lab.prefab");
                var profile = UnityEditor.AssetDatabase.LoadAssetAtPath<RigDefinition>(prefix + "Data/Profiles/" + name + "-candidate.asset");
                Assert.That(prefab, Is.Not.Null, name);
                Assert.That(profile, Is.Not.Null, name);
                actor = Object.Instantiate(prefab, new Vector3(31, 7, -19), Quaternion.Euler(0, 37, 0));
                actor.SetActive(false);
                var root = actor.transform.Find("Visual");
                Assert.That(root, Is.Not.Null);
                Assert.That(RigBinder.TryBind(root, profile, out var binding, out var report), Is.True, name);
                Measurements = HumanoidMeasurements.Capture(binding);
                Bones = new Transform[binding.Bones.Count];
                int index = 0;
                foreach (var pair in binding.Bones)
                    Bones[index++] = pair.Value;
                positions = new Vector3[Bones.Length];
                rotations = new Quaternion[Bones.Length];
                bindPositions = new Vector3[Bones.Length];
                bindRotations = new Quaternion[Bones.Length];
                for (int i = 0; i < Bones.Length; i++)
                {
                    bindPositions[i] = Bones[i].localPosition;
                    bindRotations[i] = Bones[i].localRotation;
                }
                var existingAnimator = root.GetComponent<Animator>();
                if (removeAvatar && existingAnimator != null)
                    existingAnimator.avatar = null;
                Character = root.gameObject.AddComponent<UHPACharacter>();
                Character.Initialize(profile);
                actor.SetActive(true);
                Assert.That(Character.Graph, Is.Not.Null, "OnEnable must bind and create the graph.");
                Character.Graph.SetManualUpdate(true);
            }

            public void Step()
            {
                Character.Tick(DeltaTime);
                Character.Graph.Evaluate(DeltaTime);
            }

            public void Snapshot()
            {
                for (int i = 0; i < Bones.Length; i++)
                {
                    positions[i] = Bones[i].position;
                    rotations[i] = Bones[i].rotation;
                }
            }

            public void AssertAtBindPose()
            {
                for (int i = 0; i < Bones.Length; i++)
                {
                    Assert.That(Vector3.Distance(bindPositions[i], Bones[i].localPosition),
                        Is.LessThan(1e-4f * Measurements.Height), Bones[i].name + " bind position");
                    Assert.That(Quaternion.Angle(bindRotations[i], Bones[i].localRotation),
                        Is.LessThan(.1f), Bones[i].name + " bind rotation");
                }
            }

            public void AssertStable()
            {
                for (int i = 0; i < Bones.Length; i++)
                {
                    Assert.That(Quaternion.Angle(rotations[i], Bones[i].rotation), Is.LessThan(.1f), Bones[i].name);
                    Assert.That(Vector3.Distance(positions[i], Bones[i].position), Is.LessThan(1e-4f * Measurements.Height), Bones[i].name);
                }
            }

            public void AssertRotationStepAndSnapshot(float maximumAngle)
            {
                for (int i = 0; i < Bones.Length; i++)
                    Assert.That(Quaternion.Angle(rotations[i], Bones[i].rotation), Is.LessThanOrEqualTo(maximumAngle), Bones[i].name);
                Snapshot();
            }

            public void AssertFeetAtReference()
            {
                AssertFoot(Measurements.LeftLeg);
                AssertFoot(Measurements.RightLeg);
            }

            private void AssertFoot(LimbAnatomy limb)
            {
                var root = Measurements.Rig.Root;
                var end = Measurements.Rig[limb.EndRole];
                var expectedEnd = root.position + root.rotation * limb.EndReference;
                var expectedContact = root.position + root.rotation * limb.ContactReference;
                var actualContact = end.position + end.rotation * limb.SupportOffsetMetres;
                float tolerance = 1e-3f * Measurements.Height;
                Assert.That(Vector3.Distance(end.position, expectedEnd), Is.LessThan(tolerance), end.name + " end");
                Assert.That(Vector3.Distance(actualContact, expectedContact), Is.LessThan(tolerance), end.name + " contact");
            }

            public void Dispose()
            {
                Object.DestroyImmediate(actor);
            }
        }
    }
}
#endif
