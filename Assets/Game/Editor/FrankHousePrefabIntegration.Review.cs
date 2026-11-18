using System.IO;
using DarkFantasy.Rendering;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;
namespace DarkFantasy.EditorTools
{
    public static partial class FrankHousePrefabIntegration
    {
        public static void Capture(string state)
        {
            var player=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Player.prefab");
            var source=player.GetComponentInChildren<ReadablePixelCanvas>(true);
            var settings=new SerializedObject(source);var preview=new SerializedObject(source.GetComponent<ReadableRendererPreview>());
            var camera=new GameObject("House transfer review camera").AddComponent<Camera>();
            camera.CopyFrom(source.GetComponent<Camera>());camera.enabled=false;camera.allowMSAA=false;
            camera.GetUniversalAdditionalCameraData().SetRenderer(preview.FindProperty("readableIndex").intValue);
            camera.GetUniversalAdditionalCameraData().renderPostProcessing=source.GetComponent<Camera>().GetUniversalAdditionalCameraData().renderPostProcessing;
            int lines=settings.FindProperty("lines").intValue,columns=Mathf.RoundToInt(lines*16f/9f);
            var target=RenderTexture.GetTemporary(columns,lines,24,RenderTextureFormat.ARGBHalf);target.filterMode=FilterMode.Point;camera.targetTexture=target;
            var display=RenderTexture.GetTemporary(columns*2,lines*2,0,RenderTextureFormat.ARGB32);
            var output=new Texture2D(display.width,display.height,TextureFormat.RGB24,false);
            var material=new Material((Shader)settings.FindProperty("presentation").objectReferenceValue);
            material.SetVector("_WorldDither",new Vector4(settings.FindProperty("ditherStrength").floatValue,settings.FindProperty("ditherSteps").intValue,0,0));
            var previous=RenderTexture.active;
            void Grade(ScriptableRenderContext ctx,Camera active)
            {
                if(active!=camera)return;
                Shader.SetGlobalFloat("_DFWorldPixelGrain",settings.FindProperty("grain").floatValue);
                Shader.SetGlobalFloat("_DFWallStudyPalette",source.PaletteStrength);
                Shader.SetGlobalFloat("_DFWarmLightPreservation",source.WarmLightPreservation);
            }
            RenderPipelineManager.beginCameraRendering+=Grade;
            string folder="docs/testing/frank-house-prefab";Directory.CreateDirectory(folder);
            try
            {
                if(state.StartsWith("fence-")){View("perimeter",new Vector3(21,20,-1),new Vector3(8,6,12));return;}
                View("conveyor-exterior",new Vector3(17,10,-19),new Vector3(-1,9,5));
                View("conveyor-entry",new Vector3(0,7.7f,-7),new Vector3(0,7.5f,2));
                if(state=="after")
                {
                    View("conveyor-cellar",FarmPosition+Vector3.Scale(new Vector3(6.29f,-.93f,-1.62f),new Vector3(1.04f,1,1.04f)),FarmPosition+Vector3.Scale(new Vector3(7.6f,-1.55f,1.33f),new Vector3(1.04f,1,1.04f)));
                    View("conveyor-living",FarmPosition+new Vector3(-4.1392f,1.62f,-2.496f),FarmPosition+new Vector3(-7.4048f,.95f,1.664f));
                }
            }
            finally
            {
                RenderPipelineManager.beginCameraRendering-=Grade;
                Shader.SetGlobalFloat("_DFWorldPixelGrain",0);Shader.SetGlobalFloat("_DFWallStudyPalette",0);Shader.SetGlobalFloat("_DFWarmLightPreservation",0);
                RenderTexture.active=previous;camera.targetTexture=null;RenderTexture.ReleaseTemporary(target);RenderTexture.ReleaseTemporary(display);
                Object.DestroyImmediate(output);Object.DestroyImmediate(material);Object.DestroyImmediate(camera.gameObject);
            }
            void View(string id,Vector3 eye,Vector3 aim)
            {
                camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));camera.Render();
                Graphics.Blit(target,display,material);RenderTexture.active=display;output.ReadPixels(new Rect(0,0,output.width,output.height),0,0);output.Apply(false);
                File.WriteAllBytes(folder+"/"+id+"-"+state+".png",output.EncodeToPNG());
            }
        }
    }
}
