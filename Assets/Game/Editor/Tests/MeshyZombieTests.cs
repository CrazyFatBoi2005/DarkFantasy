using System.Collections;
using System.Linq;
using DarkFantasy.EditorTools;
using DarkFantasy.Locomotion;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace DarkFantasy.EditorTests
{
    public class MeshyZombieTests
    {
        [Test]
        public void PreparedMeshHasCompleteUvsNormalizedWeightsAndTheOriginalSkeleton()
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshyZombieSetup.MeshPath);
            Assert.That(mesh, Is.Not.Null);
            Assert.That(mesh.triangles.Length / 3, Is.EqualTo(5208));
            Assert.That(mesh.subMeshCount, Is.EqualTo(1));
            Assert.That(mesh.uv.Length, Is.EqualTo(mesh.vertexCount));
            Assert.That(mesh.bindposes.Length, Is.EqualTo(19));
            Assert.That(mesh.boneWeights.Length, Is.EqualTo(mesh.vertexCount));
            foreach (var weight in mesh.boneWeights)
            {
                Assert.That(weight.weight0 + weight.weight1 + weight.weight2 + weight.weight3,
                    Is.EqualTo(1f).Within(.001f));
                Assert.That(weight.boneIndex0, Is.InRange(0,18));
                Assert.That(weight.boneIndex1, Is.InRange(0,18));
            }
            foreach (var v in mesh.vertices)
                Assert.That(float.IsNaN(v.sqrMagnitude) || float.IsInfinity(v.sqrMagnitude), Is.False);
        }

        [Test]
        public void NetworkPlayerUsesTheNewVisualWithoutChangingItsBoneOrder()
        {
            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/NetPlayer.prefab");
            var skin = player.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == "ZombieBody");
            var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Models/zombie-rigged.fbx")
                .GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.That(skin.sharedMesh, Is.EqualTo(AssetDatabase.LoadAssetAtPath<Mesh>(MeshyZombieSetup.MeshPath)));
            Assert.That(skin.sharedMaterials.Length, Is.EqualTo(1));
            Assert.That(skin.sharedMaterial, Is.EqualTo(AssetDatabase.LoadAssetAtPath<Material>(MeshyZombieSetup.MaterialPath)));
            Assert.That(skin.bones.Select(b => b.name), Is.EqualTo(source.bones.Select(b => b.name)));
            Assert.That(player.GetComponentInChildren<Animator>(true).avatar.isValid, Is.True);
        }

        [UnityTest]
        public IEnumerator NewVisualSurvivesHeadHidingKnockdownAndRecovery()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Game/Scenes/DarkFantasy_Test.unity");
            foreach (var root in scene.GetRootGameObjects()) if (root.name == "VoiceChat") root.SetActive(false);
            yield return new EnterPlayMode();
            if (!Application.isPlaying) yield return new EnterPlayMode();
            yield return null;
            var player = GameObject.Find("Player");
            var skin = player.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == "ZombieBody");
            bool visualCorrect = skin.sharedMesh.name == "MeshyZombie";
            var animator = skin.GetComponentInParent<Animator>();
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            bool hidden = head.localScale.sqrMagnitude < .001f;
            var ragdoll = player.GetComponent<ZombieRagdoll>();
            bool knocked = ragdoll.KnockDown(Vector3.forward * 1.5f, .5f);
            bool finite = true;
            float deadline = Time.time + 10f;
            do
            {
                finite &= !float.IsNaN(skin.bounds.center.sqrMagnitude) && skin.bounds.size.magnitude < 10f;
                yield return null;
            } while (ragdoll.Dead && Time.time < deadline);
            bool recovered = !ragdoll.Dead && player.GetComponent<PlayerZombieMover>().enabled;
            bool stillCorrect = skin.sharedMesh.name == "MeshyZombie" && skin.sharedMaterials.Length == 1;
            System.IO.File.WriteAllText("output/meshy-zombie/play-validation.txt",
                $"visualCorrect={visualCorrect} headHidden={hidden} knocked={knocked} finite={finite} recovered={recovered} stillCorrect={stillCorrect}");
            yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            Assert.That(visualCorrect && hidden && knocked && finite && recovered && stillCorrect, Is.True);
        }
    }
}
