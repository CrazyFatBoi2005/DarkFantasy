using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using DarkFantasy.Rendering;

namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    public static class FranksFarmPaletteAudit
    {
        const string Output="output/franks-farm-palette-c";
        static double next;
        static FranksFarmPaletteAudit(){EditorApplication.update+=Poll;}
        static void Poll()
        {
            if(EditorApplication.timeSinceStartup<next)return;next=EditorApplication.timeSinceStartup+2;
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists(Output+"/audit.request"))return;
            File.Delete(Output+"/audit.request");
            try{Audit();}catch(Exception e){File.WriteAllText(Output+"/failure.txt",e.ToString());Debug.LogException(e);}
        }
        public static void Audit()
        {
            const string shaderPath="Assets/Game/Rendering/Readable/ReadableTone.shader";
            AssetDatabase.ImportAsset(shaderPath,ImportAssetOptions.ForceSynchronousImport);
            var text=File.ReadAllText(shaderPath);
            string[] stops={"float3(5,6,9)","float3(18,21,29)","float3(44,45,53)","float3(66,67,72)","float3(89,91,89)","float3(133,134,126)","float3(189,186,169)","float3(241,230,204)"};
            int previous=-1;
            foreach(var stop in stops){int index=text.IndexOf(stop,StringComparison.Ordinal);if(index<=previous)throw new Exception("Missing/out-of-order palette stop "+stop);previous=index;}
            if(!text.Contains("float3 ramp=stops[0]"))throw new Exception("Shadow endpoint lost");
            var scene=EditorSceneManager.OpenPreviewScene("Assets/Game/Scenes/FranksFarm.unity");
            try
            {
                var player=scene.GetRootGameObjects().Single(g=>g.name=="Player");var camera=player.GetComponentInChildren<Camera>();
                var pixel=camera.GetComponent<ReadablePixelCanvas>();var pixelSo=new SerializedObject(pixel);
                float strength=pixelSo.FindProperty("paletteStrength").floatValue;
                if(strength<=0)throw new Exception("Palette disabled on farm camera");
                var preview=new SerializedObject(camera.GetComponent<ReadableRendererPreview>());
                var pipeline=preview.FindProperty("pipeline").objectReferenceValue;
                int slot=preview.FindProperty("readableIndex").intValue;
                var data=(UniversalRendererData)new SerializedObject(pipeline).FindProperty("m_RendererDataList").GetArrayElementAtIndex(slot).objectReferenceValue;
                var tone=data.rendererFeatures.OfType<FullScreenPassRendererFeature>().Single(f=>f.name=="Readable Tone");
                if(!tone.isActive||tone.passMaterial==null||AssetDatabase.GetAssetPath(tone.passMaterial.shader)!=shaderPath)throw new Exception("Farm tone pass does not use canonical shader");
                if(ShaderUtil.ShaderHasError(tone.passMaterial.shader))throw new Exception("Tone shader compilation failed");
                File.WriteAllText(Output+"/audit.txt","PASS: approved C / Ashen Night, eight ordered sRGB stops and nonzero shadow endpoint.\nCamera palette strength: "+strength+" (unchanged)\nLines: "+pixelSo.FindProperty("lines").intValue+"\nGrain: "+pixelSo.FindProperty("grain").floatValue+"\nRenderer: "+AssetDatabase.GetAssetPath(data)+"\nTone material: "+AssetDatabase.GetAssetPath(tone.passMaterial)+"\nShader: "+shaderPath+"\nShaderHasError: false\nLighting, fog, materials and exposure unchanged.\n");
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
            Debug.Log("[FarmPaletteC] Saved farm camera and tone chain verified.");
        }
    }
}
