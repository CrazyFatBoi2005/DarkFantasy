using DarkFantasy.Items;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class ItemCarryPoseTests
    {
        [TestCase(.15f, .1f, .15f)]
        [TestCase(5f, 5f, 5f)]
        public void PhysicalArmReachesWithoutStretchingAndKeepsGrip(float x, float y, float z)
        {
            var upper = new GameObject("Upper") { hideFlags = HideFlags.HideAndDontSave };
            var lower = new GameObject("Lower"); lower.transform.SetParent(upper.transform, false); lower.transform.localPosition = Vector3.forward * .2f;
            var hand = new GameObject("Hand"); hand.transform.SetParent(lower.transform, false); hand.transform.localPosition = Vector3.forward * .18f;
            var prop = new GameObject("Held prop");
            try
            {
                var grip = new GameObject("Grip").transform; grip.SetParent(prop.transform, false);
                grip.localPosition = new Vector3(.03f, .1f, .02f); grip.localRotation = Quaternion.Euler(20, 45, 60);
                var held = prop.AddComponent<HeldItem>();
                var so = new UnityEditor.SerializedObject(held); so.FindProperty("grip").objectReferenceValue = grip; so.ApplyModifiedPropertiesWithoutUndo();
                held.AttachTo(hand.transform);
                Vector3 target = new Vector3(x, y, z);
                ItemCarryPose.SolveArm(upper.transform, lower.transform, hand.transform, target, Vector3.right);
                Assert.That(Vector3.Distance(upper.transform.position, lower.transform.position), Is.EqualTo(.2f).Within(.00001f));
                Assert.That(Vector3.Distance(lower.transform.position, hand.transform.position), Is.EqualTo(.18f).Within(.00001f));
                Assert.That(Vector3.Distance(grip.position, hand.transform.position), Is.LessThan(.00001f));
                Assert.That(Quaternion.Angle(grip.rotation, hand.transform.rotation), Is.LessThan(.001f));
                if (target.magnitude < .38f) Assert.That(Vector3.Distance(hand.transform.position, target), Is.LessThan(.0001f));
                else Assert.That(hand.transform.position.magnitude, Is.LessThan(.38f));
                Assert.That(prop.transform.parent, Is.EqualTo(hand.transform));
            }
            finally { Object.DestroyImmediate(prop); Object.DestroyImmediate(upper); }
        }
    }
}
