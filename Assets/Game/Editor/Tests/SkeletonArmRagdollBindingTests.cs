using DarkFantasy.Skeleton;
using NUnit.Framework;
using UHPA.Anatomy;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class SkeletonArmRagdollBindingTests
    {
        [Test] public void AuthoredArmMappingWorksWithoutHumanoidAvatar()
        {
            var root = new GameObject("generic rig");
            var definition = ScriptableObject.CreateInstance<RigDefinition>();
            try
            {
                var animator = root.AddComponent<Animator>();
                var elbow = new GameObject("authored elbow").transform; elbow.SetParent(root.transform);
                var wrist = new GameObject("authored wrist").transform; wrist.SetParent(elbow);
                definition.Configure(new[] {
                    new BoneDefinition(BoneRole.LeftLowerArm,"authored elbow",Vector3.zero,Quaternion.identity),
                    new BoneDefinition(BoneRole.LeftHand,"authored elbow/authored wrist",Vector3.zero,Quaternion.identity)
                }, "test-generic-avatar-detached");
                Assert.That(animator.avatar, Is.Null);
                Assert.That(SkeletonArmRagdoll.ResolveAuthoredBone(root.transform,definition,HumanBodyBones.LeftLowerArm),Is.SameAs(elbow));
                Assert.That(SkeletonArmRagdoll.ResolveAuthoredBone(root.transform,definition,HumanBodyBones.LeftHand),Is.SameAs(wrist));
                Assert.That(SkeletonArmRagdoll.ResolveAuthoredBone(root.transform,definition,HumanBodyBones.LeftMiddleDistal),Is.Null);
                Assert.That(SkeletonArmRagdoll.ResolveBone(animator,HumanBodyBones.LeftHand),Is.Null);
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(definition); }
        }
    }
}
