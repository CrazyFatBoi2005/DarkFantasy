using System.IO;
using System.Linq;
using DarkFantasy.EditorTools;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Rendering;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTests
{
    public sealed class LowerFreightArtworkTests
    {
        private const string Art = "Assets/Game/Art/FranksConveyor/Straight Dock/";

        [Test]
        public void TheRackStoneEmitsAlongMineralVeinsAndRetainsDarkRock()
        {
            var stone = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Inspection glowstone.prefab");
            var material = stone.GetComponent<MeshRenderer>().sharedMaterial;
            var mask = (Texture2D)material.GetTexture("_EmissionMap");
            Assert.That(material.IsKeywordEnabled("_EMISSION"), Is.True);
            Assert.That(mask, Is.Not.EqualTo(material.GetTexture("_BaseMap")));
            Assert.That((mask.width, mask.height, mask.filterMode), Is.EqualTo((64,64,FilterMode.Point)));
            var readable = new Texture2D(2,2);
            try
            {
                Assert.That(readable.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(mask))), Is.True);
                var pixels = readable.GetPixels32();
                Assert.That(pixels.Count(p => p.r < 20), Is.GreaterThan(pixels.Length / 2));
                Assert.That(pixels.Count(p => p.r > 220), Is.GreaterThan(pixels.Length / 12));
            }
            finally { Object.DestroyImmediate(readable); }
        }

        [Test]
        public void CagedLampsUseAnAnimatedWickAndKeepTheirOwnLight()
        {
            var lamp = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Caged lantern.prefab");
            Assert.That(lamp.transform.Find("Lantern glass and flame"), Is.Null);
            var fire = lamp.GetComponentInChildren<Fire>(true);
            Assert.That(fire, Is.Not.Null);
            Assert.That(fire.Profile.Columns * fire.Profile.Rows, Is.EqualTo(16));
            Assert.That((fire.Profile.Atlas.width, fire.Profile.Atlas.height, fire.Profile.Atlas.filterMode),
                Is.EqualTo((64,64,FilterMode.Point)));
            Assert.That(new SerializedObject(fire).FindProperty("sourceLight").objectReferenceValue, Is.Null);
            Assert.That(lamp.GetComponentsInChildren<Light>(true).Length, Is.EqualTo(1));
        }

        [Test]
        public void BothNightVariantsAndAllDayDeliveriesAreEnlargedOnlyInTheShippingScene()
        {
            var scene = SceneManager.GetSceneByPath(LowerShiftIntegration.FarmScene);
            bool openedHere = !scene.IsValid() || !scene.isLoaded;
            if (openedHere) scene = EditorSceneManager.OpenScene(LowerShiftIntegration.FarmScene,OpenSceneMode.Additive);
            try
            {
                var bunker = scene.GetRootGameObjects().Single(root => root.name == "Lower bunker | north bypass and south shift");
                var activeCores = bunker.GetComponentsInChildren<MeshRenderer>(false)
                    .Where(core => core.enabled && core.name is "Mine lantern amber flame" or "Amber core");
                Assert.That(activeCores, Is.Empty);
                var sorting = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<ConveyorSorting>(true)).Single();
                var entries = new SerializedObject(sorting).FindProperty("animals");
                Assert.That(entries.arraySize, Is.EqualTo(8));
                for (int i=0; i<entries.arraySize; i++)
                {
                    var root = (GameObject)entries.GetArrayElementAtIndex(i).FindPropertyRelative("visual").objectReferenceValue;
                    var source = PrefabUtility.GetCorrespondingObjectFromSource(root);
                    Assert.That(root.transform.localScale, Is.EqualTo(source.transform.localScale * (i == 7 ? 1f : 1.5f)), root.name);
                    if (i==7) continue;
                    var travel = new SerializedObject(root.GetComponent<ConveyorCreaturePresentation>()).FindProperty("cageTravel").vector2Value;
                    Assert.That(travel.y - travel.x, Is.GreaterThan(.16f), root.name + " needs room to step and recoil.");
                }
            }
            finally { if (openedHere) EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
