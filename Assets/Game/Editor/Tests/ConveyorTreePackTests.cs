using System;
using System.Collections.Generic;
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
            string live = ConveyorTreeDressing.LiveModelName + ".glb";
            string dead = ConveyorTreeDressing.DeadModelName + ".glb";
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
                path => !path.EndsWith("/" + ConveyorTreeDressing.DeadModelName + ".glb", StringComparison.Ordinal)),
                Throws.TypeOf<BuildFailedException>().With.Message.EqualTo(ConveyorTreeDressing.MissingPackMessage));
            Assert.Throws<BuildFailedException>(() => ConveyorTreePack.ValidateBuild(Array.Empty<string>(), conveyor[0], _ => false));
            Assert.DoesNotThrow(() => ConveyorTreePack.ValidateBuild(conveyor, other[0], _ => true));
        }

        [TestCase(ConveyorTreeDressing.LivePrefabName, ConveyorTreeDressing.LiveModelName)]
        [TestCase(ConveyorTreeDressing.DeadPrefabName, ConveyorTreeDressing.DeadModelName)]
        public void BothTreePrefabsContainAStandingSolidTrunk(string prefabName, string modelName)
        {
            var prefab = Resources.Load<GameObject>(ConveyorTreeDressing.PrefabResourceFolder + "/" + prefabName);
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
        public void SavedSceneBindsAllStandingDecorativeTreesExactlyOnce()
        {
            const string path = "Assets/Game/Scenes/FranksConveyor.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool openedForTest = !scene.isLoaded;
            if (openedForTest) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var dressing = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<ConveyorTreeDressing>())
                    .Single();
                var placements = new SerializedObject(dressing).FindProperty("placements");
                var valley = scene.GetRootGameObjects().Single(root => root.name == "West bank | wooded valley beyond the boundary");
                Assert.That(valley.GetComponentsInChildren<Collider>(true), Is.Empty);
                var distantPines = valley.GetComponentsInChildren<MeshRenderer>()
                    .Where(renderer => renderer.gameObject != valley).ToArray();
                Assert.That(distantPines.Length, Is.EqualTo(32));
                Assert.That(placements.arraySize - distantPines.Length, Is.EqualTo(191));
                var sources = new HashSet<Renderer>();
                int dead = 0;
                for (int i = 0; i < placements.arraySize; i++)
                {
                    var placement = placements.GetArrayElementAtIndex(i);
                    var source = placement.FindPropertyRelative("source").objectReferenceValue as Renderer;
                    Assert.That(source && source.enabled && source.gameObject.activeInHierarchy, Is.True, $"Placement {i + 1}");
                    Assert.That(sources.Add(source), Is.True, $"Duplicate source at placement {i + 1}");
                    if (placement.FindPropertyRelative("dead").boolValue) dead++;
                }
                Assert.That(dead, Is.EqualTo(5));
                Assert.That(distantPines.All(renderer => sources.Contains(renderer)), Is.True);
                Assert.That(new SerializedObject(dressing).FindProperty("crownWidth").floatValue, Is.EqualTo(1.55f).Within(.001f));
                foreach(var renderer in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MeshRenderer>()))
                {
                    var filter=renderer.GetComponent<MeshFilter>();
                    if (!renderer.enabled || !filter) continue;
                    string asset=AssetDatabase.GetAssetPath(filter.sharedMesh);
                    if (System.Text.RegularExpressions.Regex.IsMatch(asset, @"/(?:Pine|CommonTree|DeadTree)_\d+\.fbx$"))
                        Assert.That(sources.Contains(renderer), Is.True, $"Unbound old tree: {renderer.name}");
                }
            }
            finally
            {
                if (openedForTest) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
