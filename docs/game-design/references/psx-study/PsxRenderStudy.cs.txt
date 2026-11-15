using System;
using System.IO;
using AsciiRenderer;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
namespace DarkFantasy.EditorTools
{
    public static class PsxRenderStudy
    {
        public static void Run()
        {
            Render("Assets/Game/Scenes/Game/PortalFloor.unity", "portal", new Vector3(8,1.7f,0), Quaternion.LookRotation(Vector3.left));
            Render("Assets/Game/Scenes/Tests/DarkFantasy_Test.unity", "character", new Vector3(0,2.75f,-14),Quaternion.identity);
            Debug.Log("PSX_STUDIES_COMPLETE");
        }
        static void Render(string scene,string prefix,Vector3 position,Quaternion rotation)
        {
            EditorSceneManager.OpenScene(scene);
            var cameraObject=new GameObject("PSX Study Camera");
            var camera=cameraObject.AddComponent<Camera>();
            camera.transform.SetPositionAndRotation(position,rotation);
            camera.fieldOfView=70;camera.nearClipPlane=.05f;camera.farClipPlane=200;
            if(prefix == "character")
            {
                var player=GameObject.Find("Player"); if(player!=null) player.SetActive(false);
                var preview=GameObject.Find("GloomSprout_Preview");
                if(preview!=null)
                {
                    var skins=preview.GetComponentsInChildren<SkinnedMeshRenderer>();
                    if(skins.Length>0)
                    {
                        var bounds=skins[0].bounds; foreach(var skin in skins) bounds.Encapsulate(skin.bounds);
                        camera.transform.position=bounds.center + preview.transform.forward * 3.2f + Vector3.up * .2f;
                        camera.transform.LookAt(bounds.center + Vector3.up * .1f);
                        camera.fieldOfView=55;
                    }
                }
            }
            var data=camera.GetUniversalAdditionalCameraData();data.renderPostProcessing=true;data.requiresDepthTexture=true;data.antialiasing=AntialiasingMode.None;
            var controller=UnityEngine.Object.FindFirstObjectByType<AsciiRuntimeController>();
            if(controller==null) controller=AsciiRendererPrefab.EnsureInScene().GetComponent<AsciiRuntimeController>();
            controller.Settings.columns=240;controller.Settings.styleStrength=.45f;controller.Apply();
            var serialized=new SerializedObject(controller);
            var feature=(FullScreenPassRendererFeature)serialized.FindProperty("rendererFeature").objectReferenceValue;
            var original=feature.passMaterial;
            var study=new Material(original);study.shader=Shader.Find("Hidden/DarkFantasy/PsxStudy");
            if(study.shader==null || !study.shader.isSupported) throw new Exception("Study shader unavailable");
            feature.passMaterial=study;
            var target=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32);
            camera.targetTexture=target;
            var output=Path.GetFullPath("output/psx-studies");Directory.CreateDirectory(output);
            try
            {
                Capture(camera,target,study,output,prefix+"-0-current",0,0,0,5,30);
                Capture(camera,target,study,output,prefix+"-1-soft",32,.45f,0,5,30);
                Capture(camera,target,study,output,prefix+"-2-raw",12,.9f,0,5,30);
                Capture(camera,target,study,output,prefix+"-3-fog",24,.6f,.82f,5,30);
            }
            finally
            {
                feature.passMaterial=original;camera.targetTexture=null;target.Release();
                UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(study);UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }
        static void Capture(Camera camera,RenderTexture target,Material material,string output,string name,int steps,float dither,float fog,float fogStart,float fogEnd)
        {
            material.SetFloat("_PsxSteps",steps);material.SetFloat("_PsxDither",dither);
            material.SetFloat("_PsxFogAmount",fog);material.SetFloat("_PsxFogStart",fogStart);material.SetFloat("_PsxFogEnd",fogEnd);
            material.SetColor("_PsxFogColor",new Color(.24f,.22f,.34f,1).linear);
            // Warm both depth and screen-space shading before the audited capture.
            camera.Render(); camera.Render(); camera.Render();
            var previous=RenderTexture.active;RenderTexture.active=target;
            var pixels=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            try {pixels.ReadPixels(new Rect(0,0,target.width,target.height),0,0);pixels.Apply();File.WriteAllBytes(Path.Combine(output,name+".png"),pixels.EncodeToPNG());}
            finally {RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(pixels);}
        }
    }
}
