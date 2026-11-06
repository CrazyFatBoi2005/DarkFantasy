using NUnit.Framework;
using UHPA.Physics;
using UnityEngine;
namespace UHPA.Tests
{
    public sealed class PhysicsMassPropertiesTests
    {
        [Test]
        public void SolidSphereUsesMetricMassAndSquaredRadius()
        {
            Assert.That(Vector3.Distance(PhysicsMassProperties.Sphere(20, 2), Vector3.one * 32), Is.LessThan(1e-5));
        }
        [Test]
        public void CapsuleIncludesTheSeparatedHemispheres()
        {
            Assert.That(Vector3.Distance(PhysicsMassProperties.Capsule(10, 1, 2), new Vector3(12.1f, 4.6f, 12.1f)), Is.LessThan(1e-4));
        }
    }
}
