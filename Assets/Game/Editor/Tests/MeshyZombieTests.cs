using UnityEngine.Playables;
using UnityEngine.Animations;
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
        [System.Serializable] private class SourceSkin { public Vector3[] vertices; public SourceWeights[] weights; }
        [System.Serializable] private class SourceWeights { public string[] names; public float[] values; }

        [Test]
        public void RaisedShoulderPlateCannotFollowTheHiddenSkull()
        {
            var data = JsonUtility.FromJson<SourceSkin>(System.IO.File.ReadAllText(
                MeshyZombieSetup.Folder + "/MeshyZombie_Source.json"));
            int checkedVertices = 0;
            for (int i = 0; i < data.vertices.Length; i++)
            {
                var p = data.vertices[i];
                if (p.z >= .24f || p.z < .16f || Mathf.Abs(p.x) <= .20f) continue;
                checkedVertices++;
                Assert.That(data.weights[i].names, Does.Not.Contain("Head"), $"Shoulder vertex {i}");
                Assert.That(data.weights[i].names, Does.Not.Contain("Neck"), $"Shoulder vertex {i}");
            }
            Assert.That(checkedVertices, Is.GreaterThan(5));
        }

        [Test]
        public void HidingTheHeadLeavesOutboardShoulderVerticesInPlace()
        {
            var original = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Models/zombie-rigged.fbx");
            var root = Object.Instantiate(original);
            var baked = new Mesh();
            try
            {
                var skin = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
                MeshyZombieSetup.ApplyVisual(skin);
                var head = root.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head);
                skin.BakeMesh(baked, true); var before = baked.vertices;
                head.localScale = Vector3.zero;
                skin.BakeMesh(baked, true); var after = baked.vertices;
                int checkedVertices = 0;
                for (int i = 0; i < before.Length; i++)
                {
                    var world = skin.transform.TransformPoint(before[i]);
                    if (Mathf.Abs(world.x - head.position.x) <= .20f ||
                        world.y > head.position.y + .035f || world.y < head.position.y - .035f) continue;
                    checkedVertices++;
                    Assert.That(Vector3.Distance(world, skin.transform.TransformPoint(after[i])),
                        Is.LessThan(.001f), $"Head hiding pulls shoulder vertex {i}");
                }
                Assert.That(checkedVertices, Is.GreaterThan(5));
            }
            finally { Object.DestroyImmediate(baked); Object.DestroyImmediate(root); }
        }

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
        public void NetworkPlayerUsesTheAcceptedSharedBaseWithoutChangingItsBoneOrder()
        {
            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/NetPlayer.prefab");
            var skin = player.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == "ZombieBody");
            // Meshy remains an import/retargeting fixture; the accepted live base is Gloom Sprout.
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(GloomSproutSetup.BasePath)
                .GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.That(skin.sharedMesh, Is.EqualTo(source.sharedMesh));
            Assert.That(skin.sharedMaterials.Length, Is.EqualTo(1));
            Assert.That(skin.sharedMaterial, Is.EqualTo(source.sharedMaterial));
            Assert.That(skin.bones.Select(b => b.name), Is.EqualTo(source.bones.Select(b => b.name)));
            Assert.That(player.GetComponentInChildren<Animator>(true).avatar.isValid, Is.True);
        }

        [UnityTest]
        public IEnumerator SuppliedHumanoidMotionRetargetsToPreparedMesh()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var original = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Models/zombie-rigged.fbx");
            var target = Object.Instantiate(original); target.name = "MeshyMotionTarget";
            MeshyZombieSetup.ApplyVisual(target.GetComponentInChildren<SkinnedMeshRenderer>(true));
            yield return new EnterPlayMode();
            if (!Application.isPlaying) yield return new EnterPlayMode();
            yield return null;
            target = GameObject.Find("MeshyMotionTarget");
            var animator = target.GetComponent<Animator>();
            var skin = target.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var clip = AssetDatabase.LoadAllAssetsAtPath(MeshyZombieMotionSetup.MotionPath)
                .OfType<AnimationClip>().First(c => c.name == "Meshy_Biped_Motion");
            animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var graph = UnityEngine.Playables.PlayableGraph.Create("Meshy motion validation");
            graph.SetTimeUpdateMode(UnityEngine.Playables.DirectorUpdateMode.Manual);
            var playable = UnityEngine.Animations.AnimationClipPlayable.Create(graph, clip);
            var output = UnityEngine.Animations.AnimationPlayableOutput.Create(graph, "Motion", animator);
            output.SetSourcePlayable(playable); graph.Play();
            var baked = new Mesh(); Vector3[] initial = null; float maxMotion = 0f;
            System.IO.Directory.CreateDirectory("output/meshy-zombie/motion");
            for (int i = 0; i < 8; i++)
            {
                float time = clip.length * i / 8f;
                playable.SetTime(time); graph.Evaluate(0f);
                yield return null;
                skin.BakeMesh(baked, true); var vertices = baked.vertices;
                if (initial == null) initial = vertices;
                else for (int j = 0; j < vertices.Length; j++)
                    maxMotion = Mathf.Max(maxMotion, Vector3.Distance(initial[j],vertices[j]));
                MeshyZombieSetup.RenderPreview(target,skin,$"motion/frame-{i}-{time:F2}s.png");
            }
            System.IO.File.WriteAllText("output/meshy-zombie/motion/retarget-validation.txt",
                $"humanMotion={clip.isHumanMotion} duration={clip.length} localMeshDisplacement={maxMotion}");
            graph.Destroy(); Object.Destroy(baked);
            bool moved = maxMotion > .0001f;
            yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            Assert.That(moved, Is.True, "Retargeted humanoid clip must deform the new mesh.");
        }

        [UnityTest]
        public IEnumerator AcceptedSharedBaseSurvivesHeadHidingKnockdownAndRecovery()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Game/Scenes/Tests/DarkFantasy_Test.unity");
            foreach (var root in scene.GetRootGameObjects()) if (root.name == "VoiceChat") root.SetActive(false);
            yield return new EnterPlayMode();
            if (!Application.isPlaying) yield return new EnterPlayMode();
            yield return null;
            var player = GameObject.Find("Player");
            var skin = player.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == "ZombieBody");
            var expectedSkin = AssetDatabase.LoadAssetAtPath<GameObject>(GloomSproutSetup.BasePath)
                .GetComponentInChildren<SkinnedMeshRenderer>(true);
            bool visualCorrect = skin.sharedMesh == expectedSkin.sharedMesh;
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
            bool stillCorrect = skin.sharedMesh == expectedSkin.sharedMesh
                && skin.sharedMaterials.SequenceEqual(expectedSkin.sharedMaterials);
            System.IO.File.WriteAllText("output/meshy-zombie/play-validation.txt",
                $"visualCorrect={visualCorrect} headHidden={hidden} knocked={knocked} finite={finite} recovered={recovered} stillCorrect={stillCorrect}");
            yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            Assert.That(visualCorrect && hidden && knocked && finite && recovered && stillCorrect, Is.True);
        }
    }
}
