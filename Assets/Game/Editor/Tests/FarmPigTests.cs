using System.Linq;
using System.Reflection;
using DarkFantasy.FranksConveyor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class FarmPigTests
    {
        private const string PigPrefab = "Assets/Game/Art/FarmLivestock/Generated/LivestockPart02.prefab";

        [Test]
        public void BothPenPigsUseTheSharedArticulatedModel()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/Game/Scenes/FranksConveyor.unity");
            try
            {
                var pigs = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                    .Where(t => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject) == PigPrefab
                        && PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)).ToArray();
                Assert.That(pigs, Has.Length.EqualTo(2));
                foreach (var pig in pigs)
                {
                    var skin = pig.GetComponent<SkinnedMeshRenderer>();
                    Assert.That(skin, Is.Not.Null, pig.name);
                    Assert.That(skin.bones.Length, Is.GreaterThanOrEqualTo(6), "Body, head and four legs");
                    Assert.That(skin.sharedMesh.boneWeights, Has.Length.EqualTo(skin.sharedMesh.vertexCount));
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void EachPigWalksOnClearGroundAndWallowingSkinMeetsTheMud()
        {
            var previous = EditorSceneManager.GetSceneManagerSetup();
            var scene = EditorSceneManager.OpenScene("Assets/Game/Scenes/FranksConveyor.unity");
            var mesh = new Mesh();
            try
            {
                var pigs = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<FarmPig>()).ToArray();
                Assert.That(pigs, Has.Length.EqualTo(2));
                var ground = GameObject.Find("Relief | Continuous authoritative terrain").GetComponent<Collider>();
                var mud = GameObject.Find("Pig wallow").GetComponentInChildren<MeshRenderer>();
                Assert.That(mud.sharedMaterial.mainTexture, Is.Not.Null);
                Physics.SyncTransforms();
                var anchors = pigs.Select(p => p.transform.position).ToArray();
                var walked = new bool[2];
                var plantedSteps = new bool[2];
                var restFeet = pigs.Select(p => p.GetComponent<SkinnedMeshRenderer>().bones.Skip(2)
                    .Select(foot => foot.localPosition.y).ToArray()).ToArray();
                var rolled = new bool[2];
                var rose = new bool[2];
                foreach (var pig in pigs)
                    typeof(FarmPig).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(pig, null);

                for (int frame = 0; frame < 260; frame++)
                {
                    for (int i = 0; i < pigs.Length; i++)
                    {
                        var pig = pigs[i];
                        pig.ApplyTime(frame * .11d);
                        var skin = pig.GetComponent<SkinnedMeshRenderer>();
                        Vector3 pos = pig.transform.position;
                        Assert.That(ground.Raycast(new Ray(pos + Vector3.up, Vector3.down), out var hit, 2f), Is.True);
                        Assert.That(pos.y - hit.point.y, Is.InRange(-.015f, .04f), pig.name);
                        foreach (var other in Physics.OverlapSphere(pos + .39f * Vector3.up, .52f, ~0, QueryTriggerInteraction.Ignore))
                            Assert.That(other, Is.EqualTo(ground), $"{pig.name} at {pos} clips {other.name}");

                        float tilt = Vector3.Angle(skin.bones[0].up, Vector3.up);
                        if (tilt > 5f)
                        {
                            Assert.That(Vector3.Distance(pos, anchors[i]), Is.LessThan(.01f));
                            Assert.That(mud.bounds.Contains(new Vector3(pos.x, mud.bounds.center.y, pos.z)), Is.True);
                            skin.BakeMesh(mesh);
                            float lowest = mesh.vertices.Min(vertex => vertex.y);
                            float contact = skin.transform.TransformPoint(Vector3.up * lowest).y - mud.bounds.center.y;
                            Assert.That(contact, Is.InRange(-.055f, .045f), $"{pig.name} wallow contact");
                            rolled[i] |= tilt > 65f;
                        }
                        if (Vector3.Distance(pos, anchors[i]) > .65f && tilt < 10f)
                        {
                            walked[i] = true;
                            var lifts = skin.bones.Skip(2).Select((foot, j) => foot.localPosition.y - restFeet[i][j]);
                            plantedSteps[i] |= lifts.Min() < .001f && lifts.Max() > .025f;
                            rose[i] |= rolled[i];
                        }
                    }
                    Assert.That(Vector3.Distance(pigs[0].transform.position, pigs[1].transform.position), Is.GreaterThan(1.2f));
                }
                Assert.That(walked, Is.All.True);
                Assert.That(plantedSteps, Is.All.True);
                Assert.That(rolled, Is.All.True);
                Assert.That(rose, Is.All.True);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
                if (previous.Any(entry => entry.isLoaded && !string.IsNullOrEmpty(entry.path)))
                    EditorSceneManager.RestoreSceneManagerSetup(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }
    }
}
