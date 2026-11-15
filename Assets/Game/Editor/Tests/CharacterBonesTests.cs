using DarkFantasy.Locomotion;
using NUnit.Framework;
using UHPA.Anatomy;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class CharacterBonesTests
    {
        [Test] public void FarmSkeletonResolvesItsAuthoredHeadAndLimbs()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/FranksFarm_WatcherPlayer.prefab");
            Assert.That(prefab, Is.Not.Null);
            var rig = prefab.GetComponent<WatcherUhpaLocomotion>();
            Assert.That(rig, Is.Not.Null);
            Assert.That(rig.Model.avatar, Is.Not.Null);
            Assert.That(rig.Model.avatar.isValid, Is.True);
            foreach (var bone in new[] { HumanBodyBones.Head, HumanBodyBones.Hips, HumanBodyBones.LeftFoot,
                HumanBodyBones.RightFoot, HumanBodyBones.LeftHand, HumanBodyBones.RightHand })
                Assert.That(CharacterBones.Resolve(rig.Model, bone), Is.Not.Null, bone.ToString());

        }

        [TestCase("Watcher_RiggedBody")]
        [TestCase("Watcher_Floating_Skull")]
        [TestCase("Watcher_Jaw")]
        public void FarmSkeletonIncludesRealBodySkullAndJawMeshData(string part)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/FranksFarm_WatcherPlayer.prefab");
            Assert.That(prefab, Is.Not.Null);
            var renderer = System.Array.Find(prefab.GetComponentsInChildren<Renderer>(true), value => value.name == part);
            Assert.That(renderer, Is.Not.Null, part);
            Assert.That(renderer.sharedMaterial?.name, Is.EqualTo("Watcher_Matte"));
            var mesh = renderer is SkinnedMeshRenderer skin ? skin.sharedMesh : renderer.GetComponent<MeshFilter>()?.sharedMesh;
            Assert.That(mesh, Is.Not.Null, part);
            Assert.That(mesh.vertexCount, Is.GreaterThan(0), part + " needs the actual LFS mesh, not a pointer.");
            Assert.That(mesh.bounds.extents.sqrMagnitude, Is.GreaterThan(0), part);
        }

        [Test] public void FarmCharacterShaderHasNoImportErrors()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Game/Rendering/Readable/MatteStudy.shader");
            Assert.That(shader, Is.Not.Null);
            Assert.That(ShaderUtil.ShaderHasError(shader), Is.False, "The farm character must include its real lighting and PSX shader dependencies.");
        }

        [Test] public void UnmappedGenericAnimatorReturnsNullRatherThanCallingHumanoidApi()
        {
            var root = new GameObject("Unmapped generic rig");
            try
            {
                var animator = root.AddComponent<Animator>();
                Assert.That(CharacterBones.Resolve(animator, HumanBodyBones.Head), Is.Null);
                Assert.That(CharacterBones.Resolve(animator, HumanBodyBones.LastBone), Is.Null);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test] public void ReconfiguringAnatomyInvalidatesPreviouslyResolvedBones()
        {
            var root = new GameObject("Generic rig");
            var profile = ScriptableObject.CreateInstance<RigDefinition>();
            try
            {
                var model = new GameObject("Model"); model.transform.SetParent(root.transform);
                var a = new GameObject("A"); a.transform.SetParent(model.transform);
                var b = new GameObject("B"); b.transform.SetParent(model.transform);
                var animator = model.AddComponent<Animator>();
                var rig = root.AddComponent<WatcherUhpaLocomotion>();
                profile.Configure(new[] { new BoneDefinition(BoneRole.Head, "A", Vector3.zero, Quaternion.identity) }, "first");
                rig.Configure(animator, profile);
                Assert.That(CharacterBones.Resolve(animator, HumanBodyBones.Head), Is.SameAs(a.transform));
                profile.Configure(new[] { new BoneDefinition(BoneRole.Head, "B", Vector3.zero, Quaternion.identity) }, "second");
                rig.Configure(animator, profile);
                Assert.That(CharacterBones.Resolve(animator, HumanBodyBones.Head), Is.SameAs(b.transform));
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(profile); }
        }
    }
}