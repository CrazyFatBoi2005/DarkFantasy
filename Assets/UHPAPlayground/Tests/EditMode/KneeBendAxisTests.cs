using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Editor.Tools;
using UnityEditor;
using UnityEngine;

namespace UHPA.Playground.Tests
{
    public sealed class KneeBendAxisTests
    {
        // The crawl knee IK twists the thigh so its bend axis is the knee front. An unauthored axis
        // (RigDefinition default local +Z) points backwards on Mixamo thighs: Watcher knelt on its calves
        // with the shin rolled 180 deg and sank ~4.5 cm into the floor. Every showcase body must have
        // the knee front facing the character's forward in its reference pose.
        [Test]
        public void ShowcaseThighBendAxesPointForward()
        {
            var matrix = AssetDatabase.LoadMainAssetAtPath("Assets/UHPAPlayground/Data/ShowcaseFixtures.asset");
            Assert.That(matrix, Is.Not.Null);
            var fixtures = new SerializedObject(matrix).FindProperty("fixtures");
            Assert.That(fixtures.arraySize, Is.GreaterThan(0));
            for (int i = 0; i < fixtures.arraySize; i++)
            {
                var entry = fixtures.GetArrayElementAtIndex(i);
                string name = entry.FindPropertyRelative("fixtureName").stringValue;
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(entry.FindPropertyRelative("sourcePath").stringValue);
                var profile = entry.FindPropertyRelative("profile").objectReferenceValue as RigDefinition;
                Assert.That(source, Is.Not.Null, name);
                Assert.That(profile, Is.Not.Null, name);
                var instance = Object.Instantiate(source);
                try
                {
                    UHPAAuthoring.ApplyReferencePose(instance.transform, profile);
                    Assert.That(RigBinder.TryBind(instance.transform, profile, out var binding, out _), Is.True, name);
                    foreach (var role in new[] { BoneRole.LeftUpperLeg, BoneRole.RightUpperLeg })
                    {
                        BoneDefinition mapping = null;
                        foreach (var bone in profile.Bones) if (bone.Role == role) mapping = bone;
                        Assert.That(mapping, Is.Not.Null, name + " " + role);
                        var thigh = binding[role];
                        Vector3 down = (binding[role == BoneRole.LeftUpperLeg ? BoneRole.LeftLowerLeg : BoneRole.RightLowerLeg].position - thigh.position).normalized;
                        Vector3 front = Vector3.ProjectOnPlane(thigh.TransformDirection(mapping.BendAxis), down).normalized;
                        Vector3 forward = Vector3.ProjectOnPlane(binding.Root.forward, down).normalized;
                        Assert.That(Vector3.Dot(front, forward), Is.GreaterThan(.5f), $"{name} {role}: knee front {front} vs forward {forward}");
                    }
                }
                finally { Object.DestroyImmediate(instance); }
            }
        }
    }
}
