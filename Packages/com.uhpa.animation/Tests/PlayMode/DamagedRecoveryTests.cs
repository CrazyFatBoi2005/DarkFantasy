using System.Collections.Generic;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Body;
using UHPA.Contacts;
using UHPA.Poses;
using UHPA.Recovery;
using UnityEngine;
namespace UHPA.Tests
{
    public sealed class DamagedRecoveryTests
    {
        private static RecoveryContext Context(TestRigFixture f) => new RecoveryContext { GroundPose = new Pose(new Vector3(50, 0, 0), Quaternion.identity), SpaceClear = true, GameAllowed = true, Supports = new List<SupportContact> { new SupportContact(BoneRole.LeftHand, new Vector3(49.8f, .02f, .45f), Vector3.up), new SupportContact(BoneRole.RightHand, new Vector3(50.2f, .02f, .45f), Vector3.up), new SupportContact(BoneRole.RightFoot, new Vector3(50.15f, .02f, -.3f), Vector3.up) } };
        [Test]
        public void RecoveryDoesNotRequireLostFoot()
        {
            using (var f = new TestRigFixture())
            {
                var state = new BodyState(LimbAvailability.All & ~LimbAvailability.LeftLeg, HandMask.None, 1);
                Assert.That(RecoveryPlanner.TryPlan(f.Binding, state, new BodyPose(f.Binding), Context(f), out var plan), Is.True);
                Assert.That(plan.Supports.Exists(c => c.Role == BoneRole.LeftFoot), Is.False);
            }
        }
        [Test]
        public void MissingArmIsNotChosenAsSupport()
        {
            using (var f = new TestRigFixture())
            {
                var state = new BodyState(LimbAvailability.RightArm | LimbAvailability.RightLeg, HandMask.None, 1);
                Assert.That(RecoveryPlanner.TryPlan(f.Binding, state, new BodyPose(f.Binding), Context(f), out var plan), Is.True);
                Assert.That(plan.Supports.Exists(c => c.Role == BoneRole.LeftHand), Is.False);
            }
        }
        [Test]
        public void BlockedRecoveryDoesNotEnableStandingCapsule()
        {
            using (var f = new TestRigFixture())
            {
                var context = Context(f);
                context.SpaceClear = false;
                Assert.That(RecoveryPlanner.TryPlan(f.Binding, new BodyState(LimbAvailability.All & ~LimbAvailability.LeftLeg, HandMask.None, 1), new BodyPose(f.Binding), context, out _), Is.False);
            }
        }
        [Test]
        public void NewDamageInvalidatesOldRecovery()
        {
            using (var f = new TestRigFixture())
            {
                var state = new BodyState(LimbAvailability.All & ~LimbAvailability.LeftLeg, HandMask.None, 1);
                RecoveryPlanner.TryPlan(f.Binding, state, new BodyPose(f.Binding), Context(f), out var plan);
                var driver = new RecoveryPoseDriver(f.Binding);
                var progress = driver.Step(plan, .1f, new BodyState(LimbAvailability.RightLeg | LimbAvailability.RightArm, HandMask.None, 2));
                Assert.That(progress.Failed, Is.True);
            }
        }
        [Test]
        public void RootHandoffHasNoPoseJump()
        {
            using (var f = new TestRigFixture())
            {
                var state = new BodyState(LimbAvailability.All & ~LimbAvailability.LeftLeg, HandMask.None, 1);
                var initial = new BodyPose(f.Binding);
                RecoveryPlanner.TryPlan(f.Binding, state, initial, Context(f), out var plan);
                var driver = new RecoveryPoseDriver(f.Binding);
                driver.Step(plan, 0, state);
                Assert.That(Vector3.Distance(f.Binding[BoneRole.Hips].position, initial.WorldBones[BoneRole.Hips].position), Is.LessThan(1e-5));
            }
        }
        [Test]
        public void LostSupportCancelsPlanSafely()
        {
            using (var f = new TestRigFixture())
            {
                var state = new BodyState(LimbAvailability.All & ~LimbAvailability.LeftLeg, HandMask.None, 1);
                var context = Context(f);
                var surface = new GameObject("Temporary support");
                var collider = surface.AddComponent<BoxCollider>();
                context.Supports[0] = new SupportContact(BoneRole.LeftHand, context.Supports[0].WorldPoint, Vector3.up, collider);
                RecoveryPlanner.TryPlan(f.Binding, state, new BodyPose(f.Binding), context, out var plan);
                Object.DestroyImmediate(surface);
                Assert.That(new RecoveryPoseDriver(f.Binding).Step(plan, .1f, state).Failed, Is.True);
            }
        }
    }
}
