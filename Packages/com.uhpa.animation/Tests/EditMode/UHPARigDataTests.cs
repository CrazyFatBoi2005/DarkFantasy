using System;
using System.Collections.Generic;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Baked;
using UHPA.Locomotion;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace UHPA.Tests
{
    internal sealed class UHPARigDataTests
    {
        [TestCase(1f)]
        [TestCase(.01f)]
        [TestCase(2.5f)]
        public void BakePreservesAllMeasurements(float scale)
        {
            using (var rig = new HumanoidTestRig(scale))
            {
                var measurements = HumanoidMeasurements.Capture(rig.Binding);
                using (var baked = UHPARigData.Bake(measurements))
                {
                    BakedMeasurementAssertions.Body(baked.Body, measurements);
                    Assert.That(baked.Definition, Is.SameAs(rig.Definition));
                    Assert.That(baked.Revision, Is.EqualTo(rig.Definition.Revision));
                    Assert.That(baked.Fingerprint, Is.EqualTo(rig.Definition.Fingerprint));
                    var body = baked.Body;
                    Assert.That(UHPABodyData.GetLimb(in body, LimbId.LeftLeg), Is.EqualTo(body.LeftLeg));
                    Assert.That(UHPABodyData.GetLimb(in body, LimbId.RightLeg), Is.EqualTo(body.RightLeg));
                    Assert.That(UHPABodyData.GetLimb(in body, LimbId.LeftArm), Is.EqualTo(body.LeftArm));
                    Assert.That(UHPABodyData.GetLimb(in body, LimbId.RightArm), Is.EqualTo(body.RightArm));
                }
            }
        }

        [Test]
        public void BoneSlotsPreserveDefinitionsAndOptionalAbsence()
        {
            using (var rig = new HumanoidTestRig())
            {
                var mappings = new List<BoneDefinition>();
                foreach (var bone in rig.Definition.Bones)
                    mappings.Add(bone.WithPhysicsSphere(new Vector3(.01f, .02f, .03f), .04f));
                rig.Definition.Configure(mappings, "physics-sphere-fixture");
                using (var baked = UHPARigData.Bake(HumanoidMeasurements.Capture(rig.Binding)))
                {
                    Assert.That(baked.Bones.Length, Is.EqualTo(Enum.GetValues(typeof(BoneRole)).Length));
                    foreach (BoneRole role in Enum.GetValues(typeof(BoneRole)))
                    {
                        BoneDefinition mapping = null;
                        foreach (var candidate in rig.Definition.Bones)
                            if (candidate.Role == role)
                                mapping = candidate;
                        var actual = baked.Bones[(int)role];
                        Assert.That(actual.Role, Is.EqualTo((int)role));
                        Assert.That(actual.Present, Is.EqualTo(mapping == null ? (byte)0 : (byte)1));
                        if (mapping == null)
                            continue;
                        BakedMeasurementAssertions.Vector(actual.RestLocalPosition, mapping.RestPosition);
                        BakedMeasurementAssertions.Rotation(actual.RestLocalRotation, mapping.RestRotation);
                        BakedMeasurementAssertions.Vector(actual.PrimaryAxis, mapping.PrimaryAxis);
                        BakedMeasurementAssertions.Vector(actual.BendAxis, mapping.BendAxis);
                        BakedMeasurementAssertions.Vector(actual.SupportOffsetLocal, mapping.SupportOffset);
                        BakedMeasurementAssertions.Limits(actual.FlexionLimitsRadians, mapping.FlexionLimits);
                        BakedMeasurementAssertions.Vector(actual.PhysicsSphere.xyz, mapping.PhysicsCenter);
                        Assert.That(actual.PhysicsSphere.w, Is.EqualTo(mapping.PhysicsRadius).Within(1e-6f));
                    }
                }
            }
        }

        [Test]
        public void RegistrySharesReferencesAndRetainsOldRevisionsUntilReleased()
        {
            int baseline = UHPARigDataRegistry.LiveCount;
            using (var rig = new HumanoidTestRig())
            {
                UHPARigData first = null;
                UHPARigData second = null;
                UHPARigData revised = null;
                try
                {
                    var measurements = HumanoidMeasurements.Capture(rig.Binding);
                    first = UHPARigDataRegistry.Acquire(measurements);
                    second = UHPARigDataRegistry.Acquire(measurements);
                    Assert.That(second, Is.SameAs(first));
                    Assert.That(UHPARigDataRegistry.LiveCount, Is.EqualTo(baseline + 1));
                    int originalRevision = first.Revision;
                    rig.Definition.PinRole(BoneRole.Head, true);
                    revised = UHPARigDataRegistry.Acquire(HumanoidMeasurements.Capture(rig.Binding));
                    Assert.That(revised, Is.Not.SameAs(first));
                    Assert.That(first.Revision, Is.EqualTo(originalRevision));
                    Assert.That(revised.Revision, Is.EqualTo(rig.Definition.Revision));
                    Assert.That(UHPARigDataRegistry.LiveCount, Is.EqualTo(baseline + 2));
                    UHPARigDataRegistry.Release(second);
                    second = null;
                    Assert.That(first.IsCreated, Is.True);
                    var released = first;
                    UHPARigDataRegistry.Release(first);
                    first = null;
                    Assert.That(released.IsCreated, Is.False);
                    Assert.That(revised.IsCreated, Is.True);
                }
                finally
                {
                    if (first != null) UHPARigDataRegistry.Release(first);
                    if (second != null) UHPARigDataRegistry.Release(second);
                    if (revised != null) UHPARigDataRegistry.Release(revised);
                }
                Assert.That(revised.IsCreated, Is.False);
                Assert.That(UHPARigDataRegistry.LiveCount, Is.EqualTo(baseline));
            }
        }

        [Test]
        public void DistinctProfileObjectsDoNotShareAnEntry()
        {
            int baseline = UHPARigDataRegistry.LiveCount;
            using (var a = new HumanoidTestRig())
            using (var b = new HumanoidTestRig())
            {
                var first = UHPARigDataRegistry.Acquire(HumanoidMeasurements.Capture(a.Binding));
                UHPARigData second = null;
                try
                {
                    second = UHPARigDataRegistry.Acquire(HumanoidMeasurements.Capture(b.Binding));
                    Assert.That(second, Is.Not.SameAs(first));
                    Assert.That(UHPARigDataRegistry.LiveCount, Is.EqualTo(baseline + 2));
                }
                finally
                {
                    UHPARigDataRegistry.Release(first);
                    if (second != null) UHPARigDataRegistry.Release(second);
                }
            }
            Assert.That(UHPARigDataRegistry.LiveCount, Is.EqualTo(baseline));
        }

        [Test]
        public void SameProfileAtDifferentScaleGetsItsOwnSnapshot()
        {
            int baseline = UHPARigDataRegistry.LiveCount;
            using (var rig = new HumanoidTestRig())
            {
                var normal = UHPARigDataRegistry.Acquire(HumanoidMeasurements.Capture(rig.Binding));
                UHPARigData scaled = null;
                try
                {
                    rig.Binding.Root.localScale *= 2f;
                    scaled = UHPARigDataRegistry.Acquire(HumanoidMeasurements.Capture(rig.Binding));
                    Assert.That(scaled, Is.Not.SameAs(normal));
                    Assert.That(scaled.Body.LeftLeg.Reach, Is.EqualTo(normal.Body.LeftLeg.Reach * 2f).Within(1e-4f));
                    Assert.That(UHPARigDataRegistry.LiveCount, Is.EqualTo(baseline + 2));
                }
                finally
                {
                    UHPARigDataRegistry.Release(normal);
                    if (scaled != null) UHPARigDataRegistry.Release(scaled);
                }
            }
            Assert.That(UHPARigDataRegistry.LiveCount, Is.EqualTo(baseline));
        }

        [Test]
        public void RuntimeOwnsOnlyItsInstanceStateAndDisposeIsIdempotent()
        {
            using (var rig = new HumanoidTestRig())
            using (var baked = UHPARigData.Bake(HumanoidMeasurements.Capture(rig.Binding)))
            {
                using (var first = new UHPABodyRuntime(baked))
                using (var second = new UHPABodyRuntime(baked))
                {
                    Assert.That(first.Rig, Is.SameAs(baked));
                    Assert.That(first.Limbs.Length, Is.EqualTo(4));
                    first.State = new UHPABodyState { GaitPhase = .4f, FrameIndex = 5 };
                    var limbs = first.Limbs;
                    limbs[0] = new UHPALimbState { Planted = 1, AnchorWorld = new float3(1, 2, 3) };
                    Assert.That(second.State.GaitPhase, Is.Zero);
                    Assert.That(second.Limbs[0].Planted, Is.Zero);
                    first.Dispose();
                    first.Dispose();
                    Assert.That(first.Limbs.IsCreated, Is.False);
                    Assert.That(baked.IsCreated, Is.True);
                    Assert.That(second.Limbs.IsCreated, Is.True);
                }
                baked.Dispose();
                baked.Dispose();
                Assert.That(baked.IsCreated, Is.False);
            }
        }

        [Test]
        public void BurstJobReadsBodyAndBones()
        {
            using (var rig = new HumanoidTestRig())
            using (var baked = UHPARigData.Bake(HumanoidMeasurements.Capture(rig.Binding)))
            using (var result = new NativeArray<float>(1, Allocator.TempJob))
            {
                float expected = baked.Body.LeftLeg.Reach;
                for (int i = 0; i < baked.Bones.Length; i++)
                {
                    var p = baked.Bones[i].RestLocalPosition;
                    expected += p.x + p.y + p.z;
                }
                new ReadBakedRigJob { Body = baked.Body, Bones = baked.Bones, Result = result }.Run();
                Assert.That(result[0], Is.EqualTo(expected).Within(1e-6f));
            }
        }
    }

    [BurstCompile(CompileSynchronously = true)]
    internal struct ReadBakedRigJob : IJob
    {
        public UHPABodyData Body;
        [ReadOnly] public NativeArray<UHPABoneData> Bones;
        [WriteOnly] public NativeArray<float> Result;

        public void Execute()
        {
            float value = Body.LeftLeg.Reach;
            for (int i = 0; i < Bones.Length; i++)
            {
                float3 position = Bones[i].RestLocalPosition;
                value += position.x + position.y + position.z;
            }
            Result[0] = value;
        }
    }
}
