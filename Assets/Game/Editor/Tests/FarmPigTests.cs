using System.Linq;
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
    }
}
