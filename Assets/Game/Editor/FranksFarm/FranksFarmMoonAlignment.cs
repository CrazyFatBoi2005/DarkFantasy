using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static partial class FranksFarmArchitecture
    {
        public static void AlignMoonShadows()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=ScenePath||EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Open farm outside Play.");
            Directory.CreateDirectory("output/franks-farm-moon-alignment");
            EditorSceneManager.SaveScene(scene,AssetDatabase.GenerateUniqueAssetPath("Assets/Game/Scenes/Backups/FranksFarm_before_moon_alignment.unity"),true);
            var moon=SceneObjects(scene).Select(g=>g.GetComponent<Light>()).First(l=>l!=null&&l.type==LightType.Directional&&l.name=="Moonlight");
            // Measure the rendered panorama rather than assuming an equirectangular UV convention.
            var probe=new GameObject("Temporary sky direction probe").AddComponent<Camera>();
            var rt=new RenderTexture(256,256,24,RenderTextureFormat.ARGBHalf);
            var image=new Texture2D(256,256,TextureFormat.RGBAFloat,false,true);
            var oldRT=RenderTexture.active;Vector3 direction=Vector3.up;float peak=-1;
            try
            {
                probe.enabled=false;probe.cullingMask=0;probe.clearFlags=CameraClearFlags.Skybox;probe.allowHDR=true;
                probe.fieldOfView=90;probe.aspect=1;probe.targetTexture=rt;
                var data=probe.GetUniversalAdditionalCameraData();data.SetRenderer(0);data.renderPostProcessing=false;
                Action sample=()=>
                {
                    probe.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,256,256),0,0);image.Apply();
                    var pixels=image.GetPixels();
                    for(int i=0;i<pixels.Length;i++)
                    {
                        float value=pixels[i].maxColorComponent;
                        if(value>peak){peak=value;direction=probe.ViewportPointToRay(new Vector3((i%256+.5f)/256f,(i/256+.5f)/256f,0)).direction;}
                    }
                };
                foreach(var forward in new[]{Vector3.forward,Vector3.back,Vector3.left,Vector3.right,Vector3.up})
                {probe.transform.rotation=Quaternion.LookRotation(forward,forward==Vector3.up?Vector3.forward:Vector3.up);sample();}
                if(peak<=0||direction.y<=0)throw new InvalidOperationException("No valid moon peak above horizon.");
                probe.transform.rotation=Quaternion.LookRotation(direction);probe.fieldOfView=12;peak=-1;sample();
                var previous=moon.transform.eulerAngles;
                moon.transform.rotation=Quaternion.LookRotation(-direction,Vector3.up);
                EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
                File.WriteAllText("output/franks-farm-moon-alignment/complete.txt",$"Rendered moon direction: {direction:F5}\nOld Euler: {previous}\nNew Euler: {moon.transform.eulerAngles}\nLight travel: {moon.transform.forward:F5}\nAlignment dot: {Vector3.Dot(-moon.transform.forward,direction):F6}\nSky material unchanged: {AssetDatabase.GetAssetPath(RenderSettings.skybox)}\nSky rotation unchanged: {RenderSettings.skybox.GetFloat("_Rotation")}\n");
                Debug.Log("[FarmMoonAlignment] Directional light aligned to rendered moon; panorama unchanged.");
            }
            finally
            {
                RenderTexture.active=oldRT;probe.targetTexture=null;UnityEngine.Object.DestroyImmediate(probe.gameObject);
                rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(image);
                // The temporary probe must never be serialized into the scene.
                EditorSceneManager.SaveScene(scene);
            }
        }
    }
}
