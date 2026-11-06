using System;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Body;
using UHPA.Locomotion;
using UnityEngine;
namespace UHPA.Tests
{
    public sealed class HumanoidMeasurementTests
    {
        [TestCase(1f)] [TestCase(100f)]
        public void MeasurementsUseWorldMetresDespiteImportedScaleAndJointAxes(float scale)
        {
            using (var rig = new HumanoidTestRig(scale))
            {
                var measured = HumanoidMeasurements.Capture(rig.Binding);
                float expected = 2 * Mathf.Sqrt(.45f * .45f + .04f * .04f);
                Assert.That(measured.LeftLeg.Reach, Is.EqualTo(expected).Within(1e-5f));
                Assert.That(measured.RightLeg.Reach, Is.EqualTo(expected).Within(1e-5f));
                Assert.That(measured.LeftLeg.ContactReference.y, Is.EqualTo(0).Within(1e-5f));
                Assert.That(measured.LeftLeg.SupportOffsetMetres.magnitude, Is.EqualTo(.1f).Within(1e-5f));
                Assert.That(measured.LeftLeg.ContactReference.x, Is.EqualTo(-.15f).Within(1e-5f));
            }
        }
        [Test]
        public void MeasuringDoesNotRewriteTheProfileOrBorrowedPose()
        {
            using (var rig = new HumanoidTestRig())
            {
                string before = JsonUtility.ToJson(rig.Definition);
                var hips = new Pose(rig.Binding[BoneRole.Hips].position, rig.Binding[BoneRole.Hips].rotation);
                var root = new Pose(rig.Root.transform.position, rig.Root.transform.rotation);
                HumanoidMeasurements.Capture(rig.Binding);
                Assert.That(JsonUtility.ToJson(rig.Definition), Is.EqualTo(before));
                Assert.That(Vector3.Distance(hips.position, rig.Binding[BoneRole.Hips].position), Is.Zero);
                Assert.That(Quaternion.Angle(hips.rotation, rig.Binding[BoneRole.Hips].rotation), Is.LessThan(.001f));
                Assert.That(Vector3.Distance(root.position, rig.Root.transform.position), Is.Zero);
            }
        }
        [Test]
        public void GroundAttachmentVelocityIsNotWalking()
        {
            var input = new HumanoidMotionInput(new Pose(Vector3.zero, Quaternion.identity), Vector3.down * .3f, 0,
                new Pose(Vector3.zero, Quaternion.identity), Vector3.up, new BodyState(LimbAvailability.All, HandMask.None, 0));
            Assert.That(input.PlanarVelocity, Is.EqualTo(Vector3.zero));
        }
        [Test]
        public void InvalidMotionInputIsRejectedBeforeAPlannerCanUseIt()
        {
            var pose = new Pose(Vector3.zero, Quaternion.identity);
            var state = new BodyState(LimbAvailability.All, HandMask.None, 0);
            Assert.Throws<ArgumentException>(() => new HumanoidMotionInput(pose, new Vector3(float.NaN, 0, 0), 0, pose, Vector3.up, state));
            Assert.Throws<ArgumentException>(() => new HumanoidMotionInput(pose, Vector3.zero, 0, pose, Vector3.zero, state));
        }
        [Test]
        public void GaitSettingsAreCapturedRatherThanChangedUnderARunningDriver()
        {
            var profile = ScriptableObject.CreateInstance<HumanoidGaitProfile>();
            try
            {
                var captured = profile.Capture();
                var serialized = new UnityEditor.SerializedObject(profile);
                serialized.FindProperty("footLiftFraction").floatValue = .2f;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(captured.FootLiftFraction, Is.EqualTo(.08f));
                Assert.That(profile.Capture().FootLiftFraction, Is.EqualTo(.2f));
            }
            finally { UnityEngine.Object.DestroyImmediate(profile); }
        }
    }
}
