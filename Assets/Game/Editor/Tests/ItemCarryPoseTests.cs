using DarkFantasy.Items;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class ItemCarryPoseTests
    {
        [Test]
        public void RealHumanoidWristRollIsStabilizedWithoutDetachingTheItem()
        {
            var root = new GameObject("Real carry pose fixture") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var model = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Models/GloomSprout/GloomSprout.prefab"), root.transform);
                var animator = model.GetComponentInChildren<Animator>();
                var upper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                var lower = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                var socket = new GameObject("ItemSocket_R").transform; socket.SetParent(hand, false);
                var hands = root.AddComponent<ItemHands>();
                var settings = new UnityEditor.SerializedObject(hands); settings.FindProperty("rightSocket").objectReferenceValue = socket; settings.ApplyModifiedPropertiesWithoutUndo();
                var prop = new GameObject("Physical prop"); prop.transform.SetParent(root.transform, false);
                var grip = new GameObject("Grip").transform; grip.SetParent(prop.transform, false); grip.localPosition = Vector3.up * .12f; grip.localRotation = Quaternion.Euler(20, 35, 65);
                var item = prop.AddComponent<HeldItem>();
                var itemSettings = new UnityEditor.SerializedObject(item); itemSettings.FindProperty("grip").objectReferenceValue = grip; itemSettings.ApplyModifiedPropertiesWithoutUndo();
                item.AttachTo(socket);
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                typeof(ItemHands).GetField("held", flags).SetValue(hands, item);
                var pose = root.AddComponent<ItemCarryPose>(); typeof(ItemCarryPose).GetMethod("Awake", flags).Invoke(pose, null);
                pose.Tick(1f);
                Quaternion stableUpper = upper.localRotation, stableLower = lower.localRotation;
                for (int i = 0; i < 30; i++)
                {
                    upper.localRotation = Quaternion.Euler(i * 31f, i * 17f, i * 43f);
                    lower.localRotation = Quaternion.Euler(i * 23f, i * 61f, i * 11f);
                    pose.Tick(1f / 60f);
                    Assert.That(Quaternion.Angle(upper.localRotation, stableUpper), Is.LessThan(.1f), "Gait twist must not survive the carry solve.");
                    Assert.That(Quaternion.Angle(lower.localRotation, stableLower), Is.LessThan(.1f), "A stable item is insufficient if its elbow still twists.");
                    Assert.That(Vector3.Angle(item.transform.up, Vector3.up), Is.LessThan(.05f));
                    Assert.That(Vector3.Distance(item.Grip.position, socket.position), Is.LessThan(.00001f));
                    Assert.That(item.transform.parent, Is.EqualTo(socket));
                }
                Assert.That(root.GetComponentsInChildren<SkinnedMeshRenderer>().Length, Is.EqualTo(model.GetComponentsInChildren<SkinnedMeshRenderer>().Length));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [TestCase(90f)]
        [TestCase(-90f)]
        public void WristRollIsSharedWithoutMovingContact(float roll)
        {
            var lower = new GameObject("Forearm");
            var hand = new GameObject("Hand").transform; hand.SetParent(lower.transform, false);
            hand.localPosition = Vector3.up * .18f;
            try
            {
                Vector3 contact = hand.position;
                Quaternion desired = Quaternion.AngleAxis(roll, Vector3.up);
                ItemCarryPose.ShareWristTwist(lower.transform, hand, desired, .5f);
                Assert.That(Vector3.Distance(hand.position, contact), Is.LessThan(.00001f));
                Assert.That(Quaternion.Angle(hand.rotation, desired), Is.LessThan(.01f));
                Assert.That(Quaternion.Angle(lower.transform.rotation, Quaternion.identity), Is.EqualTo(45f).Within(.01f));
                Assert.That(Quaternion.Angle(hand.localRotation, Quaternion.identity), Is.EqualTo(45f).Within(.01f));
            }
            finally { Object.DestroyImmediate(lower); }
        }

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
