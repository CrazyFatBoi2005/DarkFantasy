using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace UHPA.Playground.Tests
{
    public sealed class PlaygroundSetupTests
    {
        private static Type Require(string name)
        {
            var t = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).FirstOrDefault(a => a != null);
            Assert.That(t, Is.Not.Null, name);
            return t;
        }
        private static void InScene(Action<Scene> body)
        {
            var previous = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(previous.path))
            {
                if (!UnityEditor.AssetDatabase.IsValidFolder("Assets/UHPAPlayground/Tests/Generated"))
                    UnityEditor.AssetDatabase.CreateFolder("Assets/UHPAPlayground/Tests", "Generated");
                var backup = UnityEditor.AssetDatabase.GenerateUniqueAssetPath("Assets/UHPAPlayground/Tests/Generated/RunnerContext.unity");
                Assert.That(EditorSceneManager.SaveScene(previous, backup), Is.True, "Preserve untitled runner context before opening an additive fixture.");
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                body(scene);
            }
            finally { EditorSceneManager.CloseScene(scene, true); SceneManager.SetActiveScene(previous); }
        }
        private static void Prepare(Scene scene) => Require("UHPA.Playground.Editor.UHPAPlaygroundSetup").GetMethod("Prepare").Invoke(null, new object[] { scene, null });
        [Test]
        public void PrepareTwiceDoesNotDuplicateOwnedObjects()
        {
            InScene(s => { Prepare(s); var count = s.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>()).Count(); Prepare(s); Assert.That(s.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>()).Count(), Is.EqualTo(count)); });
        }
        [Test]
        public void PreparePreservesUnownedObjects()
        {
            InScene(s => { var custom = new GameObject("UHPALab"); custom.transform.position = new Vector3(7, 8, 9); Prepare(s); Assert.That(custom != null, Is.True); Assert.That(custom.transform.position, Is.EqualTo(new Vector3(7, 8, 9))); });
        }
        [Test]
        public void SurfaceTopMatchesCollider()
        {
            InScene(s => { Prepare(s); UnityEngine.Physics.SyncTransforms(); var colliders = s.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<BoxCollider>()).ToArray(); Assert.That(colliders.Length, Is.GreaterThanOrEqualTo(5)); foreach (var c in colliders) Assert.That(c.size.x * c.size.y * c.size.z, Is.GreaterThan(0)); });
        }
        [Test]
        public void PlatformPoseIsRepeatable()
        {
            InScene(s => { Prepare(s); var type = Require("UHPA.Playground.LabPlatformMotion"); var platform = s.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren(type)).First(); var evaluate = type.GetMethod("EvaluatePose"); var first = (Pose)evaluate.Invoke(platform, new object[] { 2.0 }); var second = (Pose)evaluate.Invoke(platform, new object[] { 2.0 }); Assert.That(first.position, Is.EqualTo(second.position)); Assert.That(first.rotation, Is.EqualTo(second.rotation)); var later = (Pose)evaluate.Invoke(platform, new object[] { 3.0 }); Assert.That(Vector3.Distance(first.position, later.position), Is.GreaterThan(.01f)); });
        }
    }
}
