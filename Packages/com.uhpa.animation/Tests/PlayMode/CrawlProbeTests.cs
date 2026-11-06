using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Body;
using UHPA.Contacts;
using UHPA.Locomotion;
using UHPA.Poses;
using UHPA.Recovery;
using UnityEngine;
namespace UHPA.Tests
{
    public sealed class CrawlProbeTests
    {
        [Test]
        public void StoppingMidSwingDoesNotTeleportTheSupport()
        {
            using (var fixture = new TestRigFixture())
            {
                var state = new BodyState(LimbAvailability.All & ~LimbAvailability.LeftLeg, HandMask.None, 1);
                var contacts = new List<SupportContact>
                {
                    new SupportContact(BoneRole.LeftHand, new Vector3(49.8f, .02f, .45f), Vector3.up),
                    new SupportContact(BoneRole.RightHand, new Vector3(50.2f, .02f, .45f), Vector3.up),
                    new SupportContact(BoneRole.RightFoot, new Vector3(50.15f, .02f, -.3f), Vector3.up)
                };
                RecoveryPlanner.TryPlan(fixture.Binding, state, new BodyPose(fixture.Binding),
                    new RecoveryContext { GroundPose = new Pose(new Vector3(50, 0, 0), Quaternion.identity), SpaceClear = true, GameAllowed = true, Supports = contacts }, out var plan);
                new RecoveryPoseDriver(fixture.Binding).Step(plan, plan.Duration, state);
                var driver = new CrawlProbeDriver(fixture.Binding, plan);
                float height = fixture.Binding.Height;
                bool found = false;
                for (int step = 0; step < 200; step++)
                {
                    var root = new Pose(new Vector3(50, 0, step * height * .15f / 60), Quaternion.identity);
                    driver.Step(new CrawlProbeInput(root, Vector3.forward * height * .15f, state), 1f / 60);
                    var hand = fixture.Binding[BoneRole.LeftHand];
                    if (hand.position.y < .02f + height * .04f)
                        continue;
                    var before = hand.position;
                    driver.Step(new CrawlProbeInput(root, Vector3.zero, state), 1f / 60);
                    Assert.That(Vector3.Distance(before, hand.position), Is.LessThan(height * .01f));
                    found = true;
                    break;
                }
                Assert.That(found, Is.True, "The scenario must actually stop during a lifted hand swing.");
            }
        }

        [Test]
        public void LowPoseUsesTheCalibratedBendFrame()
        {
            using (var fixture = new TestRigFixture())
            {
                var state = new BodyState(LimbAvailability.All & ~LimbAvailability.RightLeg, HandMask.None, 1);
                var contacts = new List<SupportContact>
                {
                    new SupportContact(BoneRole.LeftHand, new Vector3(49.8f, .02f, .45f), Vector3.up),
                    new SupportContact(BoneRole.RightHand, new Vector3(50.2f, .02f, .45f), Vector3.up),
                    new SupportContact(BoneRole.LeftFoot, new Vector3(49.85f, .02f, -.3f), Vector3.up)
                };
                var reference = fixture.Binding[BoneRole.LeftUpperLeg].rotation;
                var original = fixture.Definition.Bones.ToArray();
                float Solve(Vector3 worldBend)
                {
                    fixture.Definition.Configure(original.Select(b => b.Role != BoneRole.LeftUpperLeg ? b :
                        new BoneDefinition(b.Role, b.Path, b.RestPosition, b.RestRotation, b.PrimaryAxis,
                            Quaternion.Inverse(reference) * worldBend, b.SupportOffset)), "synthetic");
                    LowPoseSolver.Apply(fixture.Binding, state, contacts, new Pose(new Vector3(50, 0, 0), Quaternion.identity));
                    return fixture.Binding[BoneRole.LeftLowerLeg].position.x;
                }
                float right = Solve(Vector3.right);
                float left = Solve(Vector3.left);
                Assert.That(right - left, Is.GreaterThan(.2f));
            }
        }
        [Test]
        public void OneBodyLengthCrawlMovesSupportsAndPreservesSegments()
        {
            using (var f = new TestRigFixture())
            {
                var state = new BodyState(LimbAvailability.All & ~LimbAvailability.LeftLeg, HandMask.None, 1);
                float h = f.Binding.Height;
                var contacts = new List<SupportContact> { new SupportContact(BoneRole.LeftHand, new Vector3(49.8f, .02f, .45f), Vector3.up), new SupportContact(BoneRole.RightHand, new Vector3(50.2f, .02f, .45f), Vector3.up), new SupportContact(BoneRole.RightFoot, new Vector3(50.15f, .02f, -.3f), Vector3.up) };
                RecoveryPlanner.TryPlan(f.Binding, state, new BodyPose(f.Binding), new RecoveryContext { GroundPose = new Pose(new Vector3(50, 0, 0), Quaternion.identity), SpaceClear = true, GameAllowed = true, Supports = contacts }, out var plan);
                Assert.That(plan, Is.Not.Null);
                new RecoveryPoseDriver(f.Binding).Step(plan, plan.Duration, state);
                var driver = new CrawlProbeDriver(f.Binding, plan);
                var start = f.Binding[BoneRole.LeftHand].position;
                float segment = f.Binding.SegmentLength(BoneRole.RightUpperLeg, BoneRole.RightLowerLeg);
                CrawlProbeResult result = default;
                for (int i = 0; i < 420; i++)
                {
                    var pose = new Pose(new Vector3(50, 0, h * i / 419f), Quaternion.identity);
                    result = driver.Step(new CrawlProbeInput(pose, Vector3.forward * h / 7, state), 1f / 60f);
                    Assert.That(result.Failed, Is.False, result.Reason);
                }
                Assert.That(f.Binding.Root.position.z, Is.GreaterThanOrEqualTo(h - .001f));
                Assert.That(Vector3.Distance(start, f.Binding[BoneRole.LeftHand].position), Is.GreaterThan(h * .5f));
                Assert.That(f.Binding.SegmentLength(BoneRole.RightUpperLeg, BoneRole.RightLowerLeg), Is.EqualTo(segment).Within(1e-4));
                Assert.That(result.SupportRoles.Contains(BoneRole.LeftFoot), Is.False);
            }
        }
    }
}
