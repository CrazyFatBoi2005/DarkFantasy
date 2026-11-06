using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UHPA.Anatomy;
namespace UHPA.Tests
{
    public sealed class RigBindingTests
    {
        private GameObject root;
        private RigDefinition definition;
        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Rig");
            definition = ScriptableObject.CreateInstance<RigDefinition>();
        }
        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(definition);
        }
        private List<BoneDefinition> Build()
        {
            var result = new List<BoneDefinition>();
            foreach (var role in RigDefinition.RequiredRoles)
            {
                var bone = new GameObject(role.ToString()).transform;
                bone.SetParent(root.transform, false);
                bone.localPosition = Vector3.up * (1 + (int)role * .1f);
                result.Add(new BoneDefinition(role, role.ToString(), bone.localPosition, bone.localRotation));
            }
            foreach (var prefix in new[] { "Left", "Right" })
                foreach (var limb in new[] { new[] { "UpperLeg", "LowerLeg", "Foot" }, new[] { "UpperArm", "LowerArm", "Hand" } })
                {
                    var a = root.transform.Find(prefix + limb[0]);
                    var b = root.transform.Find(prefix + limb[1]);
                    var c = root.transform.Find(prefix + limb[2]);
                    b.SetParent(a, true);
                    c.SetParent(b, true);
                }
            return result.Select(b => { var t = root.GetComponentsInChildren<Transform>().First(t => t.name == b.Role.ToString()); return new BoneDefinition(b.Role, UnityEditor.AnimationUtility.CalculateTransformPath(t, root.transform), t.localPosition, t.localRotation); }).ToList();
        }
        [Test]
        public void MissingRequiredRoleExplainsFailure()
        {
            definition.Configure(new BoneDefinition[0], "test");
            Assert.That(RigBinder.TryBind(root.transform, definition, out _, out var report), Is.False);
            Assert.That(report.Issues.Any(i => i.Role == BoneRole.Hips && i.Message.Contains("required")), Is.True);
        }
        [Test]
        public void DuplicateRoleIsRejected()
        {
            var bones = Build();
            bones.Add(bones[0]);
            definition.Configure(bones, "test");
            RigBinder.TryBind(root.transform, definition, out _, out var report);
            Assert.That(report.Issues.Any(i => i.Code == "duplicate-role"), Is.True);
        }
        [Test]
        public void DifferentInstanceDoesNotRewriteDefinition()
        {
            var bones = Build();
            definition.Configure(bones, "test");
            var before = JsonUtility.ToJson(definition);
            var copy = Object.Instantiate(root);
            copy.transform.localScale = Vector3.one * 2;
            try
            {
                Assert.That(RigBinder.TryBind(root.transform, definition, out var a, out _), Is.True);
                Assert.That(RigBinder.TryBind(copy.transform, definition, out var b, out _), Is.True);
                Assert.That(a[BoneRole.Head], Is.Not.SameAs(b[BoneRole.Head]));
                Assert.That(b.Height, Is.EqualTo(a.Height * 2).Within(.0001f));
                Assert.That(JsonUtility.ToJson(definition), Is.EqualTo(before));
            }
            finally { Object.DestroyImmediate(copy); }
        }
        [Test]
        public void RenamedBoneInvalidatesPathBinding()
        {
            var bones = Build();
            definition.Configure(bones, "test");
            root.transform.Find("Head").name = "Changed";
            Assert.That(RigBinder.TryBind(root.transform, definition, out _, out var report), Is.False);
            Assert.That(report.Issues.Any(i => i.Role == BoneRole.Head && i.Path == "Head"), Is.True);
        }
        [Test]
        public void IntermediateTwistBoneDoesNotBecomeExtraKnee()
        {
            var bones = Build();
            var upper = root.transform.Find("LeftUpperLeg");
            var knee = root.GetComponentsInChildren<Transform>().First(t => t.name == "LeftLowerLeg");
            var twist = new GameObject("helper").transform;
            twist.SetParent(upper, false);
            knee.SetParent(twist, true);
            int index = bones.FindIndex(b => b.Role == BoneRole.LeftLowerLeg);
            bones[index] = new BoneDefinition(BoneRole.LeftLowerLeg, "LeftUpperLeg/helper/LeftLowerLeg", knee.localPosition, knee.localRotation);
            bones = bones.Select(b => { var t = root.GetComponentsInChildren<Transform>().First(t => t.name == b.Role.ToString()); return new BoneDefinition(b.Role, UnityEditor.AnimationUtility.CalculateTransformPath(t, root.transform), t.localPosition, t.localRotation); }).ToList();
            definition.Configure(bones, "test");
            Assert.That(RigBinder.TryBind(root.transform, definition, out var binding, out _), Is.True);
            Assert.That(binding[BoneRole.LeftLowerLeg], Is.SameAs(knee));
            Assert.That(binding.Bones.Count, Is.EqualTo(RigDefinition.RequiredRoles.Count));
        }
    }
}
