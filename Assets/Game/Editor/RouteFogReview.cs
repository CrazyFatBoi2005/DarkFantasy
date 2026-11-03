using System;
using System.IO;
using System.Reflection;
using AsciiRenderer;
using DarkFantasy.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.EditorTools
{
    public static class RouteFogReview
    {
        public static void Run()
        {
            FogSetup.Install();
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Game/PortalFloor.unity");
            var cameraGO=new GameObject("Route fog review camera",typeof(Camera));var camera=cameraGO.GetComponent<Camera>();camera.enabled=false;
            camera.transform.SetPositionAndRotation(new Vector3(8,1.7f,0),Quaternion.LookRotation(Vector3.left));
            camera.nearClipPlane=.05f;camera.farClipPlane=200;camera.fieldOfView=70;
            var data=camera.GetUniversalAdditionalCameraData();data.renderPostProcessing=true;data.requiresDepthTexture=true;
            var ascii=UnityEngine.Object.FindAnyObjectByType<AsciiRuntimeController>();
            if(ascii==null)ascii=AsciiRendererPrefab.EnsureInScene().GetComponent<AsciiRuntimeController>();
            var fog=ascii.GetComponent<FogController>();if(fog==null)fog=ascii.gameObject.AddComponent<FogController>();
            Set(fog,"targetCamera",camera);ascii.Settings.fixedCanvas=false;ascii.Apply();
            var target=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32);target.Create();camera.targetTexture=target;
            var texture=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            Directory.CreateDirectory("output/route-fog/motion");
            try
            {
                fog.enabled=false;Capture(camera,target,texture,"output/route-fog/portal-no-fog.png");
                fog.enabled=true;Capture(camera,target,texture,"output/route-fog/portal-background-fog.png");
                var routeGO=new GameObject("Review route",typeof(FogRoute));var route=routeGO.GetComponent<FogRoute>();
                var points=new[]{new Vector3(8,1.7f,0),new Vector3(5,1.7f,2),new Vector3(2,2.7f,2),new Vector3(0,3.7f,0)};
                Set(route,"points",points);Set(route,"from",new FogState(.25f,new Color(.28f,.31f,.38f),5,30,2));
                Set(route,"to",FogState.Default);route.Invalidate();
                var observerGO=new GameObject("Review observer");Set(fog,"observer",observerGO.transform);
                var samples=route.Samples;
                for(int i=0;i<72;i++)
                {
                    float t=i/71f;float progress=t<=.5f?t*2f:2f-t*2f;
                    observerGO.transform.position=samples[Mathf.RoundToInt(progress*(samples.Count-1))];
                    camera.transform.position=new Vector3(8,1.7f,0)+new Vector3(-.6f,0,0)*Mathf.Sin(t*Mathf.PI*2);
                    Capture(camera,target,texture,$"output/route-fog/motion/frame-{i:D3}.png");
                    if(i==0||i==35||i==71)File.WriteAllBytes($"output/route-fog/route-{i:D2}.png",texture.EncodeToPNG());
                }
                Debug.Log("[DarkFantasy] Route fog review complete: baseline, no fog, 72 forward/back moving frames; scene not saved.");
            }
            finally
            {
                camera.targetTexture=null;target.Release();UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(texture);
                UnityEngine.Object.DestroyImmediate(cameraGO);
            }
        }
        private static void Set(object obj,string name,object value)=>obj.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(obj,value);
        private static void Capture(Camera camera,RenderTexture target,Texture2D pixels,string path)
        {
            FogController.ApplyForCamera(camera,true);
            if(path.EndsWith("route-00.png") || path.EndsWith("portal-background-fog.png")) Debug.Log("ROUTE_REVIEW_GLOBAL "+Shader.GetGlobalVector("_DFWorldFogParams"));
            UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=target});
            var active=RenderTexture.active;RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,target.width,target.height),0,0);pixels.Apply();RenderTexture.active=active;
            File.WriteAllBytes(path,pixels.EncodeToPNG());
        }
    }
}
