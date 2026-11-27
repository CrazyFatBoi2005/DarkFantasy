using System.Linq;
using System.Reflection;
using DarkFantasy.FranksConveyor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class FarmHenTests
    {
        private const string HenPrefab = "Assets/Game/Art/FarmLivestock/Generated/LivestockPart01.prefab";

        [Test]
        public void AllYardHensShareTheSkinnedPrefabAndHaveSeparateRoutes()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/Game/Scenes/FranksConveyor.unity");
            try
            {
                var hens = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<FarmHen>(true)).ToArray();
                Assert.That(hens, Has.Length.EqualTo(3));
                foreach (var hen in hens)
                {
                    Assert.That(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(hen.gameObject), Is.EqualTo(HenPrefab));
                    var rig = hen.GetComponent<SkinnedMeshRenderer>();
                    Assert.That(rig.bones, Has.Length.EqualTo(4));
                    Assert.That(rig.sharedMesh.boneWeights, Has.Length.EqualTo(rig.sharedMesh.vertexCount));
                    Assert.That(new SerializedObject(hen).FindProperty("waypoints").arraySize, Is.EqualTo(4));
                }
                Assert.That(hens.Select(h => new SerializedObject(h).FindProperty("phaseOffset").floatValue).Distinct().Count(), Is.EqualTo(3));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void GaitLiftsARealFootAndPeckLowersTheBeakToGroundLevel()
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(HenPrefab));
            var mesh = new Mesh();
            try
            {
                var hen = root.GetComponent<FarmHen>();
                hen.SetRoute(new[] { Vector3.zero, Vector3.forward }, 0f);
                typeof(FarmHen).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hen, null);
                var skin = root.GetComponent<SkinnedMeshRenderer>();
                var rest = skin.sharedMesh.vertices;
                var beak = Enumerable.Range(0, rest.Length)
                    .Where(i => Vector3.Dot(rest[i], FarmHen.ModelForward) > .154f && rest[i].y is > .31f and < .39f).ToArray();
                Assert.That(beak, Is.Not.Empty);
                hen.ApplyTime(.83d);
                Assert.That(hen.transform.position.z, Is.GreaterThan(.08f));
                var feet = new[] { skin.bones[2], skin.bones[3] };
                Assert.That(feet.Max(foot => foot.localPosition.y), Is.GreaterThan(.015f));
                double peck = .42d + 1d / .43d + .34d + .18d;
                hen.ApplyTime(peck);
                Assert.That(hen.transform.position, Is.EqualTo(Vector3.forward));
                skin.BakeMesh(mesh);
                var animated = mesh.vertices;
                Assert.That(beak.Min(i => animated[i].y), Is.InRange(-.025f, .06f));
                Assert.That(feet.All(foot => Mathf.Abs(foot.localPosition.y) < .0001f), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(root);
            }
        }
    }
}
