using System;
using System.IO;
using DarkFantasy.Rendering;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class WallPaletteStudy
    {
        [MenuItem("Tools/DarkFantasy/Rendering/Capture wall palette comparison")]
        public static void Capture() => CaptureFrames(144);
        public static void CaptureFrames(int frames)
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.name!="ReadablePixelLab" || EditorApplication.isPlaying)
                throw new InvalidOperationException("Open ReadablePixelLab outside Play mode.");
            var wall=GameObject.Find("Wall_N").GetComponent<Renderer>();
            var lamp=GameObject.Find("RingLantern_Fitting").transform;
            var light=lamp.GetComponentInChildren<Light>(true);
            var preview=Object.FindFirstObjectByType<ReadableRendererPreview>();
            int index=new SerializedObject(preview).FindProperty("readableIndex").intValue;
            var oldPosition=lamp.position; var oldMaterial=wall.sharedMaterial;
            var oldLight=light.enabled;
            var palette=Shader.GetGlobalFloat("_DFWallStudyPalette");
            var grain=Shader.GetGlobalFloat("_DFWorldPixelGrain");
            var oldRT=RenderTexture.active;
            var rig=new GameObject("Wall study camera"){hideFlags=HideFlags.HideAndDontSave};
            var rt=RenderTexture.GetTemporary(398,224,24,RenderTextureFormat.ARGBHalf);
            var display=RenderTexture.GetTemporary(398,224,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var pixels=new Texture2D(398,224,TextureFormat.RGB24,false);
            var paint=new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Rendering/Readable/Studies/tile-Stone-b85387.mat"));
            try
            {
                var cam=rig.AddComponent<Camera>();cam.enabled=false;
                cam.GetUniversalAdditionalCameraData().SetRenderer(index);cam.clearFlags=CameraClearFlags.SolidColor;
                cam.fieldOfView=48;cam.nearClipPlane=.05f;cam.targetTexture=rt;
                // A fixed frontal view of a real wall; all three draws occur before the lamp moves again.
                cam.transform.position=new Vector3(3.2f,2.05f,16.95f);
                cam.transform.rotation=Quaternion.identity;
                wall.sharedMaterial=paint;light.enabled=true;
                Shader.SetGlobalFloat("_DFWorldPixelGrain",.85f);
                for(int i=0;i<frames;i++)
                {
                    float a=2*Mathf.PI*i/frames;
                    lamp.position=new Vector3(3.2f-1.40f*Mathf.Cos(a),1.65f+.25f*Mathf.Sin(a),18.83f+.13f*Mathf.Sin(a));
                    for(int v=0;v<3;v++)
                    {
                        Shader.SetGlobalFloat("_DFWallStudyPalette",v==0?0:.91f);
                        paint.SetFloat("_PlasterStudy",v==2?1:0);
                        UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(cam,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});
                        Graphics.Blit(rt,display);RenderTexture.active=display;
                        pixels.ReadPixels(new Rect(0,0,398,224),0,0);pixels.Apply();
                        var dir=Path.Combine("Library/WallPaletteCapture",v.ToString());
                        Directory.CreateDirectory(dir);File.WriteAllBytes(Path.Combine(dir,i.ToString("D3")+".png"),pixels.EncodeToPNG());
                    }
                }
            }
            finally
            {
                lamp.position=oldPosition;light.enabled=oldLight;wall.sharedMaterial=oldMaterial;
                Shader.SetGlobalFloat("_DFWallStudyPalette",palette);Shader.SetGlobalFloat("_DFWorldPixelGrain",grain);
                RenderTexture.active=oldRT;Object.DestroyImmediate(rig);Object.DestroyImmediate(paint);Object.DestroyImmediate(pixels);
                RenderTexture.ReleaseTemporary(rt);RenderTexture.ReleaseTemporary(display);
            }
        }
    }
}
