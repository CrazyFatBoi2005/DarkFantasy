using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UHPA.Anatomy;
using UHPA.Editor.Calibration;
namespace UHPA.Tests
{
    public sealed class RigProbeTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void ProbeAlwaysRestoresTheBorrowedPose(bool cancel)
        {
            var root = new GameObject("Probe");
            var profile = ScriptableObject.CreateInstance<RigDefinition>();
            var a = new GameObject("Upper").transform;
            a.SetParent(root.transform, false);
            a.rotation = Quaternion.Euler(31, 42, 17);
            var b = new GameObject("Knee").transform;
            b.SetParent(a, false);
            b.position = Vector3.down;
            var c = new GameObject("Foot").transform;
            c.SetParent(b, false);
            c.position = Vector3.down * 1.8f + Vector3.forward * .1f;
            var poseA = a.localRotation;
            var poseB = b.localRotation;
            var end = c.position;
            var binding = new RigBinding(root.transform, profile, new Dictionary<BoneRole, Transform> { { BoneRole.LeftUpperLeg, a }, { BoneRole.LeftLowerLeg, b }, { BoneRole.LeftFoot, c } });
            try
            {
                RigProbeRunner.Run(binding, new RigProbeSettings { CancelRequested = cancel, AttemptBudget = 3 });
                Assert.That(Quaternion.Angle(a.localRotation, poseA), Is.LessThan(.001));
                Assert.That(Quaternion.Angle(b.localRotation, poseB), Is.LessThan(.001));
                Assert.That(Vector3.Distance(c.position, end), Is.LessThan(1e-5));
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(profile); }
        }
        [Test]
        public void EmptyBudgetDoesNotMoveAnyJoint()
        {
            var root = new GameObject("Probe");
            var profile = ScriptableObject.CreateInstance<RigDefinition>();
            try
            {
                var report = RigProbeRunner.Run(new RigBinding(root.transform, profile, new Dictionary<BoneRole, Transform>()), new RigProbeSettings { AttemptBudget = 0 });
                Assert.That(report.Passed, Is.False);
                Assert.That(report.Attempts, Is.Zero);
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(profile); }
        }
    }
}
