using NUnit.Framework;
using UHPA.Physics;
using UnityEngine;
namespace UHPA.Tests
{
    public sealed class PhysicsJointCalibrationTests
    {
        [Test]
        public void PositiveHingeRotationIncreasesTheConfiguredFlexion()
        {
            var upper = new Vector3(0, 1, 0);
            var middle = new Vector3(0, .5f, .2f);
            var end = Vector3.zero;
            var lowerDirection = (end - middle).normalized;
            var axis = PhysicsJointCalibration.HingeAxis(lowerDirection, Vector3.forward);
            float before = PhysicsJointCalibration.Flexion(upper, middle, end);
            float after = PhysicsJointCalibration.Flexion(upper, middle, middle + Quaternion.AngleAxis(10, axis) * lowerDirection);
            Assert.That(after - before, Is.EqualTo(10).Within(1e-3));
        }
        [Test]
        public void ReferenceFlexionIsSubtractedFromTheAbsoluteLimits()
        {
            Assert.That(PhysicsJointCalibration.RelativeLimits(new Vector2(0, 155), 30), Is.EqualTo(new Vector2(-30, 125)));
        }
    }
}
