using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace DarkFantasy.EditorTools
{
 public static class MagicalSignVideo
 {
  const string Output="output/magical-sign-v2";
  public static void Stills()=>Render(false);
  public static void Capture()=>Render(true);
  static void Render(bool video)
  {
   Directory.CreateDirectory(Output+"/video");
   var scene=EditorSceneManager.NewPreviewScene();RenderTexture rt=null;Texture2D pixels=null;
   var materials=new System.Collections.Generic.List<Material>();
   float oldGrade=Shader.GetGlobalFloat("_DFWallStudyPalette"),oldGrain=Shader.GetGlobalFloat("_DFWorldPixelGrain");
   try {
    var sign=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(MagicalSignBuilder.PrefabPath),scene);
    sign.GetComponent<MagicalWayfindingSign>().SetWorldDestination(Vector3.right*10);sign.GetComponent<MagicalWayfindingSign>().Tick(0,true);
    foreach(var renderer in sign.GetComponentsInChildren<Renderer>()){
     if(renderer.sharedMaterial!=null&&renderer.sharedMaterial.HasProperty("_CaptureTime")){var m=new Material(renderer.sharedMaterial);renderer.sharedMaterial=m;materials.Add(m);}
    }
    foreach(var text in sign.GetComponentsInChildren<TMPro.TMP_Text>())text.ForceMeshUpdate();
    var go=new GameObject("Capture camera");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);
    var cam=go.AddComponent<Camera>();cam.scene=scene;cam.transform.position=new Vector3(0,0,-5);cam.orthographic=true;cam.orthographicSize=1.28f;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.045f,.055f,.07f);
    var ps=sign.GetComponentInChildren<ParticleSystem>();ps.useAutoRandomSeed=false;ps.randomSeed=42;ps.Simulate(2,true,true);
    int w=1280,h=720;rt=new RenderTexture(w,h,24);cam.targetTexture=rt;pixels=new Texture2D(w,h,TextureFormat.RGB24,false);
    void Save(string name){cam.Render();var old=RenderTexture.active;try{RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);pixels.Apply();File.WriteAllBytes(Output+"/"+name,pixels.EncodeToPNG());}finally{RenderTexture.active=old;}}
    foreach(var mat in materials)mat.SetFloat("_CaptureTime",2);
    if(video){
     for(int i=0;i<192;i++){foreach(var mat in materials)mat.SetFloat("_CaptureTime",i/24f+2);ps.Simulate(1f/24,true,false);Save("video/frame-"+i.ToString("D4")+".png");}
     File.WriteAllText(Output+"/video/complete.txt","192 direct Unity frames / 24 fps / 8 seconds. Fixed camera, deterministic shader time and particles. Preview scene, not an in-level playthrough.");
    }else{
     Save("front.png");cam.orthographicSize=.85f;Save("lettering-close.png");cam.orthographicSize=1.28f;
     cam.transform.position=new Vector3(0,0,5);cam.transform.rotation=Quaternion.Euler(0,180,0);Save("back.png");
     cam.transform.position=new Vector3(2,0,-5);cam.transform.LookAt(Vector3.zero);Save("oblique.png");
     cam.transform.position=new Vector3(0,0,-5);cam.transform.rotation=Quaternion.identity;
     // Actual Readable renderer at native 224 rows; settings are scoped to this preview camera.
     var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
     var so=new SerializedObject(pipeline);var list=so.FindProperty("m_RendererDataList");int index=-1;
     for(int i=0;i<list.arraySize;i++)if(AssetDatabase.GetAssetPath(list.GetArrayElementAtIndex(i).objectReferenceValue)=="Assets/Game/Rendering/Readable/Readable_Renderer.asset")index=i;
     if(index<0)throw new Exception("Readable renderer not installed in active pipeline; 224p validation unavailable");
     cam.GetUniversalAdditionalCameraData().SetRenderer(index);
     cam.targetTexture=null;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(pixels);
     rt=new RenderTexture(398,224,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){filterMode=FilterMode.Point};pixels=new Texture2D(398,224,TextureFormat.RGB24,false);cam.targetTexture=rt;
     Shader.SetGlobalFloat("_DFWallStudyPalette",.91f);Shader.SetGlobalFloat("_DFWorldPixelGrain",.85f);
     Save("front-224.png");cam.transform.position=new Vector3(0,0,5);cam.transform.rotation=Quaternion.Euler(0,180,0);Save("back-224.png");
     File.WriteAllText(Output+"/capture.txt","Front/back/oblique/lettering: Unity URP preview. 224: native 398x224 through existing Readable_Renderer; local palette .91 grain .85; global values restored. No farm scene or exposure edits.");
    }
   }finally{
    Shader.SetGlobalFloat("_DFWallStudyPalette",oldGrade);Shader.SetGlobalFloat("_DFWorldPixelGrain",oldGrain);
    EditorSceneManager.ClosePreviewScene(scene);if(rt!=null){rt.Release();UnityEngine.Object.DestroyImmediate(rt);}if(pixels!=null)UnityEngine.Object.DestroyImmediate(pixels);foreach(var m in materials)UnityEngine.Object.DestroyImmediate(m);
   }
  }
 }
}
