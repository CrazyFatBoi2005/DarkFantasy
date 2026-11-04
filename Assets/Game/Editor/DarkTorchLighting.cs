using AsciiRenderer;
using DarkFantasy.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static class DarkTorchLighting
    {
        public static void ConfigureTorch(Light light)
        {
            light.type=LightType.Point; light.color=new Color(1f,.72f,.45f);
            light.intensity=10f; light.range=4.5f; light.shadows=LightShadows.None;
        }
        public static void ApplyToScene(Scene scene)
        {
            RenderSettings.fog=false;
            RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.006f,.008f,.013f);
            var probe=new SphericalHarmonicsL2();probe.AddAmbientLight(RenderSettings.ambientLight.linear);
            RenderSettings.ambientProbe=probe;
            int sources=0;
            foreach(var root in scene.GetRootGameObjects())
            {
                foreach(var light in root.GetComponentsInChildren<Light>(true))
                {
                    if(light.name=="Moonlight") {light.intensity=0f; light.enabled=false;}
                    if(light.name=="Torch_Light" || light.name.StartsWith("Torch_"))
                    {ConfigureTorch(light);EditorUtility.SetDirty(light);sources++;}
                }
                foreach(var ascii in root.GetComponentsInChildren<AsciiRuntimeController>(true))
                {
                    ascii.Settings.colorLift=.001f;ascii.Settings.blackPoint=.012f;
                    ascii.Settings.backgroundColor=new Color(.004f,.005f,.008f,1f);
                    ascii.Settings.coldFogStrength=1f;ascii.Settings.coldFogStart=2.5f;
                    ascii.Settings.coldFogEnd=8f;ascii.Settings.coldFogSoftness=10f;
                    ascii.Settings.coldFogColor=FogState.Default.Color;
                    var fog=FogSetup.EnsureSceneController(ascii);fog.Background=FogState.Default;
                    EditorUtility.SetDirty(fog);EditorUtility.SetDirty(ascii);ascii.Apply();
                }
                foreach(var route in root.GetComponentsInChildren<FogRoute>(true))
                {
                    // Keep authored route progression/densities, migrate only the rejected bright haze color.
                    var so=new SerializedObject(route);
                    so.FindProperty("from.color").colorValue=FogState.Default.Color;
                    so.FindProperty("to.color").colorValue=FogState.Default.Color;
                    so.ApplyModifiedProperties();route.Invalidate();
                }
            }
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[DarkFantasy] Applied dark torch recipe: "+sources+" local sources, dark fog and ambient; route progress settings preserved.");
        }
        [MenuItem("Dark Fantasy/Rendering/Apply Dark Torch Lighting")]
        public static void Apply()
        {
            AsciiRendererPrefab.Rebuild();
            const string path="Assets/Game/Prefabs/Item_Torch.prefab";
            if(AssetDatabase.LoadAssetAtPath<GameObject>(path)!=null)
            {
                var root=PrefabUtility.LoadPrefabContents(path);
                try
                {
                    foreach(var light in root.GetComponentsInChildren<Light>(true)) ConfigureTorch(light);
                    PrefabUtility.SaveAsPrefabAsset(root,path);
                }
                finally {PrefabUtility.UnloadPrefabContents(root);}
            }
            var scene=SceneManager.GetActiveScene();ApplyToScene(scene);
            AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene);
        }
    }
}
