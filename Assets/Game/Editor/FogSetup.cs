using System.Linq;
using DarkFantasy.Rendering;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.EditorTools
{
    public static class FogSetup
    {
        public const string FeatureName="World Fog Before Transparencies";
        public static FogController EnsureSceneController(GameObject host)
        {
            if(host==null || !host.scene.IsValid() ||
                UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(host.scene)) return null;
            var fog=host.GetComponent<FogController>();
            if(fog==null) fog=Undo.AddComponent<FogController>(host);
            return fog;
        }
        [MenuItem("Dark Fantasy/Rendering/Install Route Fog")]
        public static void Install()
        {
            var data=AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/SourceFiles/Settings/PC_Renderer.asset");
            var material=AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Materials/WorldFog.mat");
            if(material==null)
            {
                material=new Material(Shader.Find("Hidden/DarkFantasy/WorldFog"));
                AssetDatabase.CreateAsset(material,"Assets/Game/Materials/WorldFog.mat");
            }
            var feature=data.rendererFeatures.OfType<FullScreenPassRendererFeature>().FirstOrDefault(f=>f.name==FeatureName);
            if(feature==null)
            {
                feature=ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();feature.name=FeatureName;
                AssetDatabase.AddObjectToAsset(feature,data);data.rendererFeatures.Insert(0,feature);
            }
            feature.injectionPoint=FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingTransparents;
            feature.fetchColorBuffer=true;feature.requirements=ScriptableRenderPassInput.Depth;
            feature.passMaterial=material;feature.passIndex=0;feature.SetActive(true);
            data.SetDirty();EditorUtility.SetDirty(data);EditorUtility.SetDirty(feature);
            var ember=AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Materials/Ember_Particle.mat");
            if(ember!=null) {ember.shader=Shader.Find("DarkFantasy/Fog Ember");EditorUtility.SetDirty(ember);}
            int sceneControllersAdded=0;
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.IsValid() && scene.isLoaded && !scene.GetRootGameObjects()
                .Any(root => root.GetComponentsInChildren<FogController>(true).Length > 0))
            {
                var host = new GameObject("World Atmosphere");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(host, scene);
                EnsureSceneController(host); sceneControllersAdded++;
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[DarkFantasy] Installed route fog: 1 renderer feature; "+sceneControllersAdded+" scene controllers added; ember material migrated.");
        }
    }
}
