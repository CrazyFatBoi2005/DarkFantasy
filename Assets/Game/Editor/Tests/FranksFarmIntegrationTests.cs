using NUnit.Framework;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;
using DarkFantasy.Tests;
using DarkFantasy.Locomotion;
using DarkFantasy.Rendering;

namespace DarkFantasy.EditorTests
{
    public class FranksFarmIntegrationTests
    {
        [Test]
        public void SleepingFarmHasSkyExteriorMistAndNoLitInteriorLanterns()
        {
            var scene=EditorSceneManager.OpenPreviewScene("Assets/Game/Scenes/FranksFarm.unity");
            try
            {
                var roots=scene.GetRootGameObjects();
                var lights=roots.Where(g=>g.name.StartsWith("Interior")).SelectMany(g=>g.GetComponentsInChildren<Light>()).Where(l=>l.enabled).ToArray();
                Assert.That(lights.Length,Is.EqualTo(1));
                Assert.That(lights[0].name,Does.Contain("ember"));Assert.That(lights[0].intensity,Is.LessThanOrEqualTo(.3f));
                Assert.That(roots.SelectMany(g=>g.GetComponentsInChildren<FogController>()).Count(),Is.EqualTo(1));
                var camera=roots.Single(g=>g.name=="Player").GetComponentInChildren<Camera>();
                Assert.That(camera.clearFlags,Is.EqualTo(CameraClearFlags.Skybox));
                var sky=AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/FranksFarmAtmosphere/FarmNightSky.mat");
                Assert.That(sky.GetTexture("_MainTex"),Is.Not.Null);
                Assert.That(ShaderUtil.ShaderHasError(Shader.Find("Hidden/DarkFantasy/FarmMist")),Is.False);
                var renderer=AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRendererData>("Assets/Game/Art/FranksFarmAtmosphere/FarmReadableRenderer.asset");
                Assert.That(renderer.rendererFeatures.OfType<UnityEngine.Rendering.Universal.FullScreenPassRendererFeature>().Any(f=>f.passMaterial!=null && f.passMaterial.shader.name=="Hidden/DarkFantasy/FarmMist" && f.isActive),Is.True);
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
        [Test]
        public void HabitatBoundsUsePenCenterAndIndependentExtents()
        {
            var center=new Vector3(0,0,54.5f);var half=new Vector2(19.5f,4.5f);
            Assert.That(SheepWanderAgent.IsInsideHabitat(new Vector3(19,0,54),center,half),Is.True);
            Assert.That(SheepWanderAgent.IsInsideHabitat(new Vector3(0,0,59.1f),center,half),Is.False);
            Assert.That(SheepWanderAgent.IsInsideHabitat(Vector3.zero,center,half),Is.False);
            Assert.That(SheepWanderAgent.IsInsideHabitat(new Vector3(-19.6f,0,54),center,half),Is.False);
            Assert.That(SheepWanderAgent.IsInsideHabitat(new Vector3(8.5f,0,-8.5f),Vector3.zero,Vector2.one*8.5f),Is.True);
        }
        [Test]
        public void FarmReusesScriptedSheepAndGameplayPlayerWithoutLabControls()
        {
            var scene=EditorSceneManager.OpenPreviewScene("Assets/Game/Scenes/FranksFarm.unity");
            try
            {
                var all=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToArray();
                var sheep=all.Select(t=>t.GetComponent<SheepWanderAgent>()).Where(c=>c!=null).ToArray();
                Assert.That(sheep.Length,Is.EqualTo(30));
                foreach(var s in sheep)
                {
                    Assert.That(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(s.gameObject),Is.EqualTo("Assets/Game/Prefabs/FranksFarm_WanderingSheep.prefab"));
                    Assert.That(s.GetComponentInChildren<Animator>().runtimeAnimatorController,Is.Not.Null);
                }
                Assert.That(all.Any(t=>t.GetComponent<SheepWalkaroundLabControls>()),Is.False);
                Assert.That(all.Count(t=>t.GetComponent<PlayerZombieMover>()),Is.EqualTo(1));
                Assert.That(all.Count(t=>t.GetComponent<ReadablePixelCanvas>()),Is.EqualTo(1));
                Assert.That(all.Count(t=>t.GetComponent<WatcherFloatingSkull>()),Is.EqualTo(1));
                Assert.That(all.Any(t=>t.GetComponent<FirstPersonController>() && t.GetComponent<FirstPersonController>().enabled),Is.False);
                Assert.That(all.Any(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)>0),Is.False);
                Assert.That(all.Any(t=>t.name=="Landscape base"),Is.False);
                Assert.That(all.Count(t=>t.name.StartsWith("Front entrance step")),Is.EqualTo(3));
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
    }
}
