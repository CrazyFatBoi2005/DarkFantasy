using NUnit.Framework;
using UHPA.Body;
using UHPA.Locomotion;
using UnityEngine;
namespace UHPA.Tests
{
    public sealed class FootStepPlannerTests
    {
        private static HumanoidMotionInput Input(HumanoidTestRig rig, Vector3 offset, Vector3 velocity, float yaw = 0) =>
            new HumanoidMotionInput(new Pose(rig.Root.transform.position + offset, Quaternion.AngleAxis(yaw, Vector3.up) * rig.Root.transform.rotation), velocity, 0,
                new Pose(rig.Root.transform.position, Quaternion.identity), Vector3.up, new BodyState(LimbAvailability.All, HandMask.None, 0));
        [TestCase(1f/30)] [TestCase(1f/60)] [TestCase(1f/120)]
        public void IdleDoesNotAccumulateStepsOrMoveContacts(float dt)
        {
            using (var rig = new HumanoidTestRig())
            {
                var start = Input(rig, Vector3.zero, Vector3.zero);
                var planner = new FootStepPlanner(HumanoidMeasurements.Capture(rig.Binding), GaitSettings.Neutral, start);
                var left = planner.Left.Position; var right = planner.Right.Position;
                for (int i = 0; i < Mathf.CeilToInt(30/dt); i++) Assert.That(planner.Step(start, dt).Failed, Is.False);
                Assert.That(planner.TotalSteps, Is.Zero);
                Assert.That(Vector3.Distance(left, planner.Left.Position), Is.LessThan(1e-6f));
                Assert.That(Vector3.Distance(right, planner.Right.Position), Is.LessThan(1e-6f));
            }
        }
        [TestCase(1f/30)] [TestCase(1f/60)] [TestCase(1f/120)]
        public void RunningContainsAnActualFlightInterval(float dt)
        {
            using(var rig=new HumanoidTestRig())
            {
                var m=HumanoidMeasurements.Capture(rig.Binding);
                var planner=new FootStepPlanner(m,GaitSettings.Neutral,Input(rig,Vector3.zero,Vector3.zero));
                bool flight=false;
                for(int i=1;i<=Mathf.CeilToInt(3/dt);i++)
                {
                    var velocity=rig.Root.transform.forward*m.MinimumLegReach*1.4f;
                    var moving=Input(rig,velocity*(i*dt),velocity);
                    var running=new HumanoidMotionInput(moving.RootPose,moving.Velocity,0,moving.GroundPose,moving.GroundNormal,moving.State,true);
                    Assert.That(planner.Step(running,dt).Failed,Is.False);
                    flight|=planner.Left.Position.y>rig.Root.transform.position.y+.001f&&planner.Right.Position.y>rig.Root.transform.position.y+.001f;
                }
                Assert.That(flight,Is.True,"Run must include both feet above the plane, not only relabel a faster walk.");
            }
        }
        [Test]
        public void PlantedContactStaysInWorldSpaceWhenTheBodyMoves()
        {
            using (var rig = new HumanoidTestRig())
            {
                var measured = HumanoidMeasurements.Capture(rig.Binding);
                var planner = new FootStepPlanner(measured, GaitSettings.Neutral, Input(rig, Vector3.zero, Vector3.zero));
                var right = planner.Right.Position;
                var motion = rig.Root.transform.forward * measured.MinimumLegReach * .18f;
                planner.Step(Input(rig, motion, rig.Root.transform.forward * measured.MinimumLegReach * .6f), .02f);
                Assert.That(planner.Left.Planted, Is.False);
                Assert.That(planner.Right.Planted, Is.True);
                Assert.That(Vector3.Distance(right, planner.Right.Position), Is.LessThan(1e-6f));
            }
        }
        [Test]
        public void StoppingInSwingSettlesWithoutTeleportOrEndlessMarching()
        {
            using (var rig = new HumanoidTestRig())
            {
                var measured = HumanoidMeasurements.Capture(rig.Binding);
                var planner = new FootStepPlanner(measured, GaitSettings.Neutral, Input(rig, Vector3.zero, Vector3.zero));
                var continuation = new FootStepPlanner(measured, GaitSettings.Neutral, Input(rig, Vector3.zero, Vector3.zero));
                var offset = rig.Root.transform.forward * measured.MinimumLegReach * .18f;
                var moving = Input(rig, offset, rig.Root.transform.forward * measured.MinimumLegReach * .6f);
                for (int i = 0; i < 6; i++) { planner.Step(moving, .02f); continuation.Step(moving, .02f); }
                Assert.That(planner.Left.Planted, Is.False);
                var stopped = Input(rig, offset, Vector3.zero);
                planner.Step(stopped, .02f);
                continuation.Step(moving, .02f);
                Assert.That(Vector3.Distance(continuation.Left.Position, planner.Left.Position), Is.LessThan(1e-6f), "Stopping must continue the already-started trajectory, not replace it.");
                Assert.That(planner.Left.Position.y, Is.GreaterThan(rig.Root.transform.position.y), "The foot must not teleport onto the plane.");
                for (int i = 0; i < 150; i++) Assert.That(planner.Step(stopped, .02f).Failed, Is.False);
                Assert.That(planner.Left.Planted && planner.Right.Planted, Is.True);
                int count = planner.TotalSteps;
                for (int i = 0; i < 100; i++) planner.Step(stopped, .02f);
                Assert.That(planner.TotalSteps, Is.EqualTo(count));
            }
        }
        [Test]
        public void TurnInPlacePlacesBothFeetForTheNewHeading()
        {
            using (var rig = new HumanoidTestRig())
            {
                var measured = HumanoidMeasurements.Capture(rig.Binding);
                var planner = new FootStepPlanner(measured, GaitSettings.Neutral, Input(rig, Vector3.zero, Vector3.zero));
                var turned = Input(rig, Vector3.zero, Vector3.zero, 90);
                for (int i = 0; i < 150; i++) Assert.That(planner.Step(turned, .02f).Failed, Is.False);
                var expected = turned.RootPose.position + turned.RootPose.rotation * measured.LeftLeg.ContactReference;
                Assert.That(Vector3.Distance(planner.Left.Position, expected), Is.LessThan(measured.MinimumLegReach * .02f));
                Assert.That(planner.TotalSteps, Is.GreaterThanOrEqualTo(2));
                Assert.That(planner.Left.Planted && planner.Right.Planted, Is.True);
            }
        }
        [Test]
        public void UnreachableRootDiscontinuityDoesNotTeleportPlantedFeet()
        {
            using (var rig = new HumanoidTestRig())
            {
                var planner = new FootStepPlanner(HumanoidMeasurements.Capture(rig.Binding), GaitSettings.Neutral, Input(rig, Vector3.zero, Vector3.zero));
                var before = planner.Left.Position;
                var result = planner.Step(Input(rig, Vector3.forward * 100, Vector3.zero), .02f);
                Assert.That(result.Failed, Is.True);
                Assert.That(result.Reason, Is.Not.Empty);
                Assert.That(planner.Left.Position, Is.EqualTo(before));
            }
        }
    }
}
