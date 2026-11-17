using System;
using System.IO;
using System.Linq;
using DarkFantasy.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static partial class FrankHouseFirstFloorSetup
    {
        public static void CaptureFurnishing(string state,bool handheldLantern=false)
        {
            if(state!="before"&&state!="after")throw new ArgumentException("Use before or after.");
            var original=SceneManager.GetActiveScene();
            if(original.path!=ScenePath||original.isDirty||EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Capture requires the saved, stopped house scene.");
            RenderFurnitureViews(state,handheldLantern);
        }
        static void RenderFurnitureViews(string state,bool handheldLantern)
        {
            var player=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Player.prefab");
            var source=player.GetComponentInChildren<ReadablePixelCanvas>(true);
            var settings=new SerializedObject(source);var preview=new SerializedObject(source.GetComponent<ReadableRendererPreview>());
            var camera=new GameObject("Furniture review camera").AddComponent<Camera>();
            camera.CopyFrom(source.GetComponent<Camera>());camera.enabled=false;camera.allowMSAA=false;camera.allowDynamicResolution=false;
            if(handheldLantern)
            {
                var lamp=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/LightSources/RingLantern/RingLantern_Fitting.prefab"),camera.transform);
                lamp.name="Review only | visible handheld game lantern";
                lamp.transform.localPosition=new Vector3(.31f,-.42f,.52f);lamp.transform.localRotation=Quaternion.identity;
                foreach(var fire in lamp.GetComponentsInChildren<Fire>()){fire.RefreshVisual();fire.Ignite();}
            }
            int renderer=preview.FindProperty("readableIndex").intValue;
            camera.GetUniversalAdditionalCameraData().SetRenderer(renderer);
            camera.GetUniversalAdditionalCameraData().renderPostProcessing=source.GetComponent<Camera>().GetUniversalAdditionalCameraData().renderPostProcessing;
            int lines=settings.FindProperty("lines").intValue,columns=Mathf.RoundToInt(lines*16f/9f);
            if(lines!=224||settings.FindProperty("disableDithering").boolValue)throw new InvalidOperationException("Expected player 224-line dithered render.");
            var target=RenderTexture.GetTemporary(columns,lines,24,RenderTextureFormat.ARGBHalf);target.filterMode=FilterMode.Point;camera.targetTexture=target;
            var display=RenderTexture.GetTemporary(columns*2,lines*2,0,RenderTextureFormat.ARGB32);
            var output=new Texture2D(display.width,display.height,TextureFormat.RGB24,false);
            var presentation=new Material((Shader)settings.FindProperty("presentation").objectReferenceValue);
            float strength=settings.FindProperty("ditherStrength").floatValue;
            presentation.SetVector("_WorldDither",new Vector4(strength>0?strength:.85f,settings.FindProperty("ditherSteps").intValue,0,0));
            var previous=RenderTexture.active;
            void Grade(ScriptableRenderContext ctx,Camera active){
                if(active!=camera)return;
                Shader.SetGlobalFloat("_DFWorldPixelGrain",settings.FindProperty("grain").floatValue);
                Shader.SetGlobalFloat("_DFWallStudyPalette",source.PaletteStrength);
                Shader.SetGlobalFloat("_DFWarmLightPreservation",source.WarmLightPreservation);
            }
            RenderPipelineManager.beginCameraRendering+=Grade;
            string folder="docs/testing/frank-house-interior-r1";Directory.CreateDirectory(folder);
            try
            {
                View("living",new Vector3(-3.98f,1.62f,-2.40f),new Vector3(-7.12f,.95f,1.60f));
                View("living-chair",new Vector3(-5.18f,1.58f,-2.33f),new Vector3(-8.1f,.96f,-.85f));
                View("kitchen",new Vector3(1.72f,1.62f,-1.62f),new Vector3(-.99f,.99f,2.22f));
                View("sewing",new Vector3(5.79f,1.62f,1.26f),new Vector3(8.2f,1,3.31f));
                View("bedroom",new Vector3(-4.32f,Upper+1.62f,3.69f),new Vector3(-7.40f,Upper+.90f,2.15f));
                View("letter",new Vector3(1.54f,Upper+1.62f,-1.57f),new Vector3(-3.5f,Upper+.90f,-.65f));
                View("nursery",new Vector3(5.87f,Upper+1.62f,.26f),new Vector3(7.18f,Upper+.90f,3.65f));
                View("office",new Vector3(8.21f,Upper+1.62f,-3.05f),new Vector3(6.8f,Upper+1,-1.25f));
                View("linen",new Vector3(.15f,Upper+1.62f,3.11f),new Vector3(3.1f,Upper+.9f,4.29f));
                View("workshop",new Vector3(6.29f,Lower+1.62f,-1.62f),new Vector3(7.6f,Lower+1,1.33f));
                View("meat",new Vector3(3.28f,Lower+1.62f,-3.85f),new Vector3(.23f,Lower+.91f,-4.20f));
                View("pantry",new Vector3(3.31f,Lower+1.62f,-.59f),new Vector3(1.70f,Lower+.8f,1.12f));
                Debug.Log($"[DarkFantasy] Captured twelve {state} house views: actual player renderer {renderer}, {columns}x{lines}, PixelPresent dither, unchanged scene light.");
            }
            finally
            {
                RenderPipelineManager.beginCameraRendering-=Grade;
                Shader.SetGlobalFloat("_DFWorldPixelGrain",0);Shader.SetGlobalFloat("_DFWallStudyPalette",0);Shader.SetGlobalFloat("_DFWarmLightPreservation",0);
                RenderTexture.active=previous;camera.targetTexture=null;RenderTexture.ReleaseTemporary(target);RenderTexture.ReleaseTemporary(display);
                Object.DestroyImmediate(output);Object.DestroyImmediate(presentation);Object.DestroyImmediate(camera.gameObject);
            }
            void View(string id,Vector3 eye,Vector3 aim){
                camera.transform.SetPositionAndRotation(PlanPoint(eye),Quaternion.LookRotation(PlanPoint(aim-eye)));
                camera.Render();Graphics.Blit(target,display,presentation);RenderTexture.active=display;
                output.ReadPixels(new Rect(0,0,output.width,output.height),0,0);output.Apply(false);
                File.WriteAllBytes(folder+"/"+id+"-"+state+(handheldLantern?"-lantern":"")+".png",output.EncodeToPNG());
            }
        }
    }
}
