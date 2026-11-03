using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace DarkFantasy.EditorTools
{
    public static class ColdFogDiffusionSetup
    {
        public const string Name="Cold Fog Diffusion";
        public static FullScreenPassRendererFeature EnsureInstalled()
        {
            const string path="Assets/AsciiRenderer/Materials/ColdFogDiffusion.mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(material==null)
            {
                material=new Material(Shader.Find("Hidden/AsciiRenderer/ColdFogDiffusion"));
                AssetDatabase.CreateAsset(material,path);
            }
            var data=AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/SourceFiles/Settings/PC_Renderer.asset");
            var feature=data.rendererFeatures.OfType<FullScreenPassRendererFeature>().FirstOrDefault(f=>f.name==Name);
            if(feature==null)
            {
                feature=ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();feature.name=Name;
                AssetDatabase.AddObjectToAsset(feature,data);data.rendererFeatures.Add(feature);
            }
            feature.injectionPoint=FullScreenPassRendererFeature.InjectionPoint.AfterRenderingPostProcessing;
            feature.fetchColorBuffer=true;feature.requirements=ScriptableRenderPassInput.Depth;
            feature.passMaterial=material;feature.passIndex=0;feature.bindDepthStencilAttachment=false;feature.SetActive(true);
            data.SetDirty();EditorUtility.SetDirty(feature);EditorUtility.SetDirty(data);AssetDatabase.SaveAssets();
            return feature;
        }
    }
}
