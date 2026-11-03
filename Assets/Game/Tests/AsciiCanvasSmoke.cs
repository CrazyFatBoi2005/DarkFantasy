#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using AsciiRenderer;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace DarkFantasy
{
    public sealed class AsciiCanvasSmoke : MonoBehaviour
    {
        string output;
        string report = "";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Environment.GetCommandLineArgs().Contains("-asciiSmoke"))
                new GameObject("ASCII Smoke").AddComponent<AsciiCanvasSmoke>();
        }
        IEnumerator Start()
        {
            output = Environment.GetEnvironmentVariable("ASCII_SMOKE_OUTPUT") ?? Path.Combine(Application.persistentDataPath,"ascii-smoke");
            Directory.CreateDirectory(output);
            Application.logMessageReceived += Log;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 30;
            Time.timeScale = 0;
            yield return null;
            var camera = Camera.main;
            if (camera == null)
            {
                var rig = new GameObject("ASCII Smoke Camera") { tag = "MainCamera" };
                camera = rig.AddComponent<Camera>();
                camera.nearClipPlane = .05f; camera.farClipPlane = 200;
                camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            }
            camera.transform.SetPositionAndRotation(new Vector3(8,1.7f,0),Quaternion.LookRotation(Vector3.left));
            camera.fieldOfView = 70;
            camera.GetUniversalAdditionalCameraData().antialiasing = AntialiasingMode.None;
            // Native-resolution text also proves the world presentation does not cover UI.
            var ui = new GameObject("Smoke UI",typeof(Canvas));
            var canvas = ui.GetComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceOverlay; canvas.sortingOrder=100;
            var label = new GameObject("Label",typeof(RectTransform),typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(ui.transform,false);
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize=24; label.text="ASCII B / 240 / NATIVE UI"; label.color=Color.white;
            label.rectTransform.anchorMin=label.rectTransform.anchorMax=new Vector2(0,1);
            label.rectTransform.pivot=new Vector2(0,1); label.rectTransform.anchoredPosition=new Vector2(16,-16);
            label.rectTransform.sizeDelta=new Vector2(500,40);
            yield return null;
            foreach(var size in new[]{new Vector2Int(1280,720),new Vector2Int(1920,1080),new Vector2Int(2560,1440),new Vector2Int(3840,2160),new Vector2Int(2560,1080)})
            {
                Screen.SetResolution(size.x,size.y,FullScreenMode.Windowed);
                for(int frame=0;frame<12;frame++) yield return new WaitForEndOfFrame();
                var fixedCanvas=FindFirstObjectByType<AsciiFixedCanvas>();
                if(fixedCanvas==null || fixedCanvas.Texture==null) throw new Exception("Missing fixed canvas");
                var shot=ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(output,$"display-{size.x}x{size.y}.png"),shot.EncodeToPNG());
                var actual=new Vector2Int(shot.width,shot.height); Destroy(shot);
                string hash=SaveTarget(fixedCanvas.Texture,$"canvas-{size.x}x{size.y}.png");
                report += $"requested={size} screen={Screen.width}x{Screen.height} screenshot={actual} canvas={fixedCanvas.Texture.width}x{fixedCanvas.Texture.height} hash={hash}\n";
                File.WriteAllText(Path.Combine(output,"report.txt"),report);
            }
            Screen.SetResolution(1280,720,FullScreenMode.Windowed);
            for(int i=0;i<12;i++) yield return new WaitForEndOfFrame();
            for(int i=0;i<60;i++)
            {
                float t=i/59f;
                camera.transform.position=new Vector3(8-t*2,1.7f,Mathf.Sin(t*Mathf.PI*2)*.7f);
                camera.transform.rotation=Quaternion.Euler(0,-90+Mathf.Sin(t*Mathf.PI*2)*15,0);
                yield return new WaitForEndOfFrame();
                var shot=ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(output,$"motion-{i:D3}.png"),shot.EncodeToPNG()); Destroy(shot);
            }
            var fog=FindAnyObjectByType<DarkFantasy.Rendering.FogController>();
            if(fog==null || !fog.TryGetState(camera,out var fogState)) throw new Exception("Fog did not render the world camera");
            report += "worldFogDensity="+fogState.Density+"\n";
            fog.enabled=false;DarkFantasy.Rendering.FogController.ApplyForCamera(camera,true);
            if(Shader.GetGlobalFloat("_DFWorldFogActive")!=0) throw new Exception("Disabled fog remained active");
            report += "fogDisableClears=true\n";
            fog.enabled=true;
            for(int i=0;i<3;i++) yield return new WaitForEndOfFrame();
            if(!fog.TryGetState(camera,out _)) throw new Exception("Fog did not recover after reenable");
            report += "fogReenableRecovers=true\n";
            // Disable/re-enable must restore the camera and recover without a stale target.
            var controller=FindFirstObjectByType<AsciiRuntimeController>();
            controller.enabled=false; yield return new WaitForEndOfFrame();
            report += "disableRestoresTarget="+(camera.targetTexture==null)+"\n";
            controller.enabled=true;
            for(int i=0;i<3;i++) yield return new WaitForEndOfFrame();
            report += "reenableRestoresCanvas="+(camera.targetTexture!=null)+"\nSMOKE_COMPLETE\n";
            File.WriteAllText(Path.Combine(output,"report.txt"),report);
            Application.Quit();
        }
        string SaveTarget(RenderTexture target,string file)
        {
            var previous=RenderTexture.active; RenderTexture.active=target;
            var pixels=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            pixels.ReadPixels(new Rect(0,0,target.width,target.height),0,0); pixels.Apply();
            var bytes=pixels.EncodeToPNG(); File.WriteAllBytes(Path.Combine(output,file),bytes);
            RenderTexture.active=previous; Destroy(pixels);
            using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
        }
        void Log(string message,string trace,LogType type)
        {
            if(type==LogType.Error || type==LogType.Exception)
                File.AppendAllText(Path.Combine(output,"errors.txt"),message+"\n"+trace+"\n");
        }
    }
}

#endif
