using DarkFantasy.UI;
using NUnit.Framework;

namespace DarkFantasy.EditorTests
{
    public sealed class EquipmentCameraMathTests
    {
        [Test] public void ARestrictedCenterRequiresMoreDistance()
        {
            float full = EquipmentCameraMath.DistanceToFit(.8f, 1, .4f, 35, 1.78f, 1, 1.1f);
            float panels = EquipmentCameraMath.DistanceToFit(.8f, 1, .4f, 35, 1.78f, .34f, 1.1f);
            Assert.That(panels, Is.GreaterThan(full));
        }
        [Test] public void PortraitAspectRequiresMoreDistanceThanWideAspect()
        {
            float wide = EquipmentCameraMath.DistanceToFit(.8f, 1, .4f, 35, 2.4f, .34f, 1.1f);
            float narrow = EquipmentCameraMath.DistanceToFit(.8f, 1, .4f, 35, 1, .34f, 1.1f);
            Assert.That(narrow, Is.GreaterThan(wide));
        }
        [Test] public void FitDistanceAndFovAgreeForAnUnobstructedCamera()
        {
            float distance = EquipmentCameraMath.DistanceToFit(.8f, 1, .4f, 35, 1.78f, .34f, 1.1f);
            float fov = EquipmentCameraMath.FovToFit(.8f, 1, .4f, distance, 1.78f, .34f, 1.1f, 20, 90);
            Assert.That(fov, Is.EqualTo(35).Within(.001f));
        }
        [Test] public void ObstructionsIncreaseFovWithinTheConfiguredLimit()
        {
            float far = EquipmentCameraMath.FovToFit(.8f, 1, .4f, 5, 1.78f, .34f, 1.1f, 35, 75);
            float near = EquipmentCameraMath.FovToFit(.8f, 1, .4f, .5f, 1.78f, .34f, 1.1f, 35, 75);
            Assert.That(near, Is.GreaterThan(far));
            Assert.That(near, Is.EqualTo(75));
        }
        [Test] public void APointSubjectStillProducesAFinitePositiveDistance()
        {
            float distance = EquipmentCameraMath.DistanceToFit(0, 0, 0, 0, 0, 0, 0);
            Assert.That(float.IsNaN(distance) || float.IsInfinity(distance), Is.False);
            Assert.That(distance, Is.GreaterThan(0));
        }
    }
}
