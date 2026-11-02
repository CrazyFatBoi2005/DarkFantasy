using DarkFantasy.Locomotion;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public class ZombieRecoveryTests
    {
        [Test]
        public void GetUpBlendsRotationWithoutChangingBoneLength()
        {
            for (int i = 0; i <= 20; i++)
            {
                Vector3 position = ZombieRecovery.FixedLengthBlend(new Vector3(.5f, .1f, 0f), Vector3.up * .31f, i / 20f);
                Assert.That(position.magnitude, Is.EqualTo(.31f).Within(.00001f));
            }
        }

        [Test]
        public void YawMatchingDoesNotRollTheCharacterRoot()
        {
            Quaternion yaw = ZombieRecovery.RecoveryYaw(new Vector3(0f, .2f, 1f), new Vector3(1f, -.3f, 0f));
            Assert.That(Vector3.Dot(yaw * Vector3.forward, Vector3.right), Is.GreaterThan(.999f));
            Assert.That(Vector3.Dot(yaw * Vector3.up, Vector3.up), Is.GreaterThan(.999f));
            Assert.That(ZombieRecovery.RecoveryYaw(Vector3.up, Vector3.down), Is.EqualTo(Quaternion.identity));
        }

        [Test]
        public void StandingPlacementRequiresFloorAndRejectsLowCeiling()
        {
            var host = new GameObject("Recovery placement");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var ceiling = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Vector3 origin = new Vector3(12000f, 100f, 12000f);
            try
            {
                host.transform.position = origin;
                var controller = host.AddComponent<CharacterController>();
                controller.height = 1.8f;
                controller.center = Vector3.up * .9f;
                controller.radius = .25f;
                var recovery = host.AddComponent<ZombieRecovery>();
                Assert.That(recovery.TryFindPlacement(origin + Vector3.up * .4f, controller, out _), Is.False);
                floor.transform.position = origin - Vector3.up * .1f;
                floor.transform.localScale = new Vector3(5f, .2f, 5f);
                ceiling.transform.position = origin + Vector3.up * .9f;
                ceiling.transform.localScale = new Vector3(5f, .2f, 5f);
                Assert.That(recovery.TryFindPlacement(origin + Vector3.up * .4f, controller, out _), Is.False);
                ceiling.SetActive(false);
                Assert.That(recovery.TryFindPlacement(origin + Vector3.up * .4f, controller, out Vector3 position), Is.True);
                Assert.That(position.y, Is.EqualTo(origin.y - controller.skinWidth + .002f).Within(.001f));
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(floor);
                Object.DestroyImmediate(ceiling);
            }
        }
    }
}
