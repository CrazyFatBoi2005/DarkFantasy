using DarkFantasy.Locomotion;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class RecoveryPlacementTests
    {
        [TestCase(0f, false)]
        [TestCase(10f, false)]
        [TestCase(25f, false)]
        [TestCase(10f, true)]
        public void CapsuleFitsAnInclinedFloorButDoesNotStandThroughACeiling(float slope, bool withCeiling)
        {
            var origin = new Vector3(0f, 300f, 0f);
            var player = new GameObject("Recovery player");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            GameObject ceiling = null;
            try
            {
                floor.transform.SetPositionAndRotation(origin - Vector3.up * .5f, Quaternion.Euler(slope, 0, 0));
                floor.transform.localScale = new Vector3(5, 1, 5);
                player.transform.position = origin;
                var capsule = player.AddComponent<CharacterController>();
                capsule.height = 1.8f;
                capsule.center = Vector3.up * .85f;
                capsule.radius = .34f;
                capsule.skinWidth = .04f;
                capsule.enabled = false;
                if (withCeiling)
                {
                    ceiling = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    ceiling.transform.position = origin + Vector3.up * 1.35f;
                    ceiling.transform.localScale = new Vector3(5f, .20f, 5f);
                }

                var recovery = player.AddComponent<PlayerRecovery>();
                bool placed = recovery.TryFindPlacement(origin + Vector3.up * .10f, capsule, out Vector3 point);
                Assert.That(placed, Is.EqualTo(!withCeiling));
                if (placed)
                {
                    Assert.That(recovery.CanStandAt(point, capsule), Is.True);
                    Assert.That(point.y, Is.EqualTo(origin.y).Within(.12f));
                    Assert.That(Vector2.Distance(new Vector2(point.x, point.z), Vector2.zero), Is.LessThan(.01f),
                        "Open landing should be usable directly where the pelvis came to rest.");
                }
            }
            finally
            {
                Object.DestroyImmediate(player);
                Object.DestroyImmediate(floor);
                if (ceiling) Object.DestroyImmediate(ceiling);
            }
        }
    }
}
