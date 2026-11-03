using System;
using System.IO;
using AsciiRenderer;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
namespace DarkFantasy.EditorTools
{
    public static class ColdFogReview
    {
        public static void VerifyAndBuild()
        {
            Run();
            AsciiCanvasValidation.Build();
        }
        public static void Run()
        {
            ColdFogDiffusionSetup.EnsureInstalled();
            Render("Assets/Game/Scenes/Game/PortalFloor.unity", "portal", new Vector3(8,1.7f,0), Quaternion.LookRotation(Vector3.left));
            Render("Assets/Game/Scenes/Tests/DarkFantasy_Test.unity", "character", new Vector3(0,2.75f,-14),Quaternion.identity);
            Debug.Log("COLD_FOG_REVIEW_COMPLETE");
        }
        static void Render(string scene,string prefix,Vector3 position,Quaternion rotation)
        {
            EditorSceneManager.OpenScene(scene);
            var cameraObject=new GameObject("Cold Fog Review Camera");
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
            var study=new Material(original);
            if(study.shader==null || !study.shader.isSupported) throw new Exception("Study shader unavailable");
            feature.passMaterial=study;
            var target=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32);
            camera.targetTexture=target;
            var output=Path.GetFullPath("output/fog-visibility-loss");Directory.CreateDirectory(output);
            try
            {
                Shader.SetGlobalVector("_DFColdFogParams",new Vector4(controller.Settings.coldFogStrength,controller.Settings.coldFogStart,controller.Settings.coldFogEnd,controller.Settings.coldFogSoftness));
                Capture(camera,target,study,output,prefix+"-after",0,0,0,5,30);
                var diffusion=ColdFogDiffusionSetup.EnsureInstalled();
                var diffusionMaterial=diffusion.passMaterial;
                var probe=new Material(Shader.Find("Hidden/DarkFantasy/FogPassProbe"));
                diffusion.passMaterial=probe;
                Capture(camera,target,study,output,prefix+"-probe",0,0,0,5,30);
                diffusion.passMaterial=diffusionMaterial;
                UnityEngine.Object.DestroyImmediate(probe);
                Capture(camera,target,study,output,prefix+"-after",0,0,0,5,30);
                diffusion.SetActive(false);
                Capture(camera,target,study,output,prefix+"-no-diffusion",0,0,0,5,30);
                var shader=study.shader;
                study.shader=Shader.Find("Hidden/DarkFantasy/FogDepthReview");
                Capture(camera,target,study,output,prefix+"-depth",0,0,0,5,30);
                study.shader=shader;
                study.SetFloat("_ColdFogStrength",0);
                Capture(camera,target,study,output,prefix+"-no-fog",0,0,0,5,30);
                if(prefix=="character")
                {
                    var preview=GameObject.Find("GloomSprout_Preview");
                    if(preview!=null)
                    {
                        var skins=preview.GetComponentsInChildren<SkinnedMeshRenderer>();
                        var bounds=skins[0].bounds; foreach(var skin in skins) bounds.Encapsulate(skin.bounds);
                        var focus=bounds.center+Vector3.up*.1f;
                        camera.transform.position=focus+preview.transform.forward*12f+Vector3.up*.2f;
                        camera.transform.LookAt(focus);
                        // Keep projected character size comparable while testing actual eye depth.
                        camera.fieldOfView=2*Mathf.Atan(Mathf.Tan(55*Mathf.Deg2Rad*.5f)*3.2f/12f)*Mathf.Rad2Deg;
                        var hidden=new System.Collections.Generic.List<Renderer>();
                        foreach(var renderer in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                        {
                            if(renderer.enabled && !renderer.transform.IsChildOf(preview.transform) && renderer.gameObject.name!="Floor")
                            {renderer.enabled=false;hidden.Add(renderer);}
                        }
                        Capture(camera,target,study,output,"character-12m-no-fog",0,0,0,5,30);
                        study.SetFloat("_ColdFogStrength",.98f);
                        diffusion.SetActive(true);
                        Shader.SetGlobalVector("_DFColdFogParams",new Vector4(.98f,2f,14f,8f));
                        Capture(camera,target,study,output,"character-12m-fog",0,0,0,5,30);
                        foreach(var renderer in hidden) renderer.enabled=true;
                    }
                }
                diffusion.SetActive(true);
            }
            finally
            {
                feature.passMaterial=original;camera.targetTexture=null;target.Release();
                UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(study);UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }
        static void Capture(Camera camera,RenderTexture target,Material material,string output,string name,int steps,float dither,float fog,float fogStart,float fogEnd)
        {
            // Warm both depth and screen-space shading before the audited capture.
            camera.Render(); camera.Render(); camera.Render();
            Debug.Log("FOG_CAPTURE " + name + " global=" + Shader.GetGlobalVector("_DFColdFogParams"));
            var previous=RenderTexture.active;RenderTexture.active=target;
            var pixels=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            try {pixels.ReadPixels(new Rect(0,0,target.width,target.height),0,0);pixels.Apply();File.WriteAllBytes(Path.Combine(output,name+".png"),pixels.EncodeToPNG());}
            finally {RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(pixels);}
        }
    }
}
