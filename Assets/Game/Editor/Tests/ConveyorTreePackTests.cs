using System;
using System.IO;
using System.Linq;
using DarkFantasy.EditorTools;
using DarkFantasy.FranksConveyor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTests
{
    public sealed class ConveyorTreePackTests
    {
        string scratch;

        [SetUp]
        public void CreateScratch()
        {
            scratch = Path.Combine(Path.GetTempPath(), "conveyor-tree-pack-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(scratch);
        }

        [TearDown]
        public void DeleteScratch()
        {
            Directory.Delete(scratch, true);
        }

        [Test]
        public void LinkedWorktreeFindsTheCacheOwnedByThePrimaryRepository()
        {
            string common = Path.Combine(scratch, "repo", ".git");
            string linked = Path.Combine(common, "worktrees", "linked");
            string checkout = Path.Combine(scratch, "linked");
            Directory.CreateDirectory(linked);
            Directory.CreateDirectory(checkout);
            File.WriteAllText(Path.Combine(checkout, ".git"), "gitdir: ../repo/.git/worktrees/linked\n");
            File.WriteAllText(Path.Combine(linked, "commondir"), "../..\n");

            Assert.That(ConveyorTreePack.ResolveCommonGitDirectory(checkout), Is.EqualTo(common));
            Assert.That(ConveyorTreePack.ResolveCommonGitDirectory(Path.Combine(scratch, "repo")), Is.EqualTo(common));
            Assert.That(ConveyorTreePack.ResolveCommonGitDirectory(scratch), Is.Null);
        }

        [Test]
        public void RestoreRepairsAnIncompletePairWithoutOverwritingACompleteInstall()
        {
            string cache = Directory.CreateDirectory(Path.Combine(scratch, "cache")).FullName;
            string destination = Directory.CreateDirectory(Path.Combine(scratch, "destination")).FullName;
            string live = ConveyorTreePrefab.LiveModelName + ".glb";
            string dead = ConveyorTreePrefab.DeadModelName + ".glb";
            File.WriteAllText(Path.Combine(cache, live), "cached live");
            File.WriteAllText(Path.Combine(destination, live), "existing live");
            Assert.That(ConveyorTreePack.RestoreIfMissing(cache, destination), Is.False);
            Assert.That(File.ReadAllText(Path.Combine(destination, live)), Is.EqualTo("existing live"));

            File.WriteAllText(Path.Combine(cache, dead), "cached dead");
            Assert.That(ConveyorTreePack.RestoreIfMissing(cache, destination), Is.True);
            Assert.That(File.ReadAllText(Path.Combine(destination, live)), Is.EqualTo("cached live"));
            Assert.That(File.ReadAllText(Path.Combine(destination, dead)), Is.EqualTo("cached dead"));
            Assert.That(ConveyorTreePack.RestoreIfMissing(cache, destination), Is.False);
        }

        [Test]
        public void BuildWithConveyorRequiresBothModelsButOtherBuildsDoNot()
        {
            var other = new[] { "Assets/Game/Scenes/SomeOtherScene.unity" };
            var conveyor = new[] { "Assets/Game/Scenes/FranksConveyor.unity" };
            Assert.DoesNotThrow(() => ConveyorTreePack.ValidateBuild(other, conveyor[0], _ => false));
            Assert.That(() => ConveyorTreePack.ValidateBuild(conveyor, other[0],
                path => !path.EndsWith("/" + ConveyorTreePrefab.DeadModelName + ".glb", StringComparison.Ordinal)),
                Throws.TypeOf<BuildFailedException>().With.Message.EqualTo(ConveyorTreePrefab.MissingPackMessage));
            Assert.Throws<BuildFailedException>(() => ConveyorTreePack.ValidateBuild(Array.Empty<string>(), conveyor[0], _ => false));
            Assert.DoesNotThrow(() => ConveyorTreePack.ValidateBuild(conveyor, other[0], _ => true));
        }

        [TestCase(ConveyorTreePrefab.LivePrefabName, ConveyorTreePrefab.LiveModelName)]
        [TestCase(ConveyorTreePrefab.DeadPrefabName, ConveyorTreePrefab.DeadModelName)]
        public void BothTreePrefabsContainAStandingSolidTrunk(string prefabName, string modelName)
        {
            var prefab = Resources.Load<GameObject>(ConveyorTreePrefab.PrefabResourceFolder + "/" + prefabName);
            Assert.That(prefab, Is.Not.Null);
            var tree = prefab.GetComponent<ConveyorTreePrefab>();
            Assert.That(tree, Is.Not.Null);
            Assert.That(new SerializedObject(tree).FindProperty("modelName").stringValue, Is.EqualTo(modelName));

            var capsule = prefab.GetComponent<CapsuleCollider>();
            Assert.That(capsule, Is.Not.Null);
            Assert.That(capsule.enabled && !capsule.isTrigger && capsule.direction == 1, Is.True);
            Assert.That(capsule.radius, Is.InRange(.01f, .04f));
            Assert.That(capsule.center.y - capsule.height * .5f, Is.InRange(-.04f, 0f));
            Assert.That(capsule.center.y + capsule.height * .5f, Is.LessThan(.5f));
        }

        [Test]
        public void SavedSceneContainsIndividuallyEditableTreePrefabs()
        {
            const string path = "Assets/Game/Scenes/FranksConveyor.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool openedForTest = !scene.isLoaded;
            if (openedForTest) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var forest = scene.GetRootGameObjects().Single(root => root.name == "Forest | PSX Trees");
                var trees = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ConveyorTreePrefab>()).ToArray();
                Assert.That(forest.transform.Find("Forest and approach").GetComponentsInChildren<ConveyorTreePrefab>(), Is.Not.Empty);
                Assert.That(forest.transform.Find("West bank").GetComponentsInChildren<ConveyorTreePrefab>(), Is.Not.Empty);
                Assert.That(forest.GetComponentsInChildren<ConveyorTreePrefab>(), Is.EquivalentTo(trees));
                Assert.That(trees.Select(tree => tree.name).Distinct().Count(), Is.EqualTo(trees.Length));

                var live = Resources.Load<GameObject>(ConveyorTreePrefab.PrefabResourceFolder + "/" + ConveyorTreePrefab.LivePrefabName);
                var dead = Resources.Load<GameObject>(ConveyorTreePrefab.PrefabResourceFolder + "/" + ConveyorTreePrefab.DeadPrefabName);
                var originals = trees.Select(tree => PrefabUtility.GetCorrespondingObjectFromSource(tree.gameObject)).ToArray();
                Assert.That(originals.Contains(live) && originals.Contains(dead), Is.True);
                Assert.That(originals.All(prefab => prefab == live || prefab == dead), Is.True);

                foreach (var tree in trees)
                {
                    Assert.That(tree.gameObject.hideFlags, Is.EqualTo(HideFlags.None), tree.name);
                    Assert.That(tree.GetComponent<CapsuleCollider>().enabled, Is.True, tree.name);
                    var fallback = new SerializedObject(tree).FindProperty("fallbackRenderer").objectReferenceValue as Renderer;
                    Assert.That(fallback && fallback.enabled && fallback.transform.IsChildOf(tree.transform), Is.True, tree.name);
                }
            }
            finally
            {
                if (openedForTest) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
