using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace DarkFantasy.EditorTools
{
 [InitializeOnLoad] public static class MagicalSignR4Review
 {
  public const string Output="output/magical-sign-r4";
  static MagicalSignR4Review(){EditorApplication.update+=Poll;}
  static void Poll(){if(PlayCapture())return;if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;if(File.Exists(Output+"/integrate.request")){File.Delete(Output+"/integrate.request");try{Integrate();}catch(Exception e){File.WriteAllText(Output+"/integration-error.txt",e.ToString());}return;}foreach(var prefix in new[]{"before","after","video"}){string req=Output+"/"+prefix+".request";if(!File.Exists(req))continue;File.Delete(req);try{Stills(prefix);}catch(Exception e){Directory.CreateDirectory(Output);File.WriteAllText(Output+"/error.txt",e.ToString());Debug.LogException(e);}return;}}
  static Camera runtimeCamera;static int runtimeFrame;static double runtimeStart,runtimeNext;static Vector3 firstGlyphPosition;static Transform trackedGlyph;
  static bool PlayCapture(){
   const string key="SignR4RuntimeCapture";
   if(!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling&&(File.Exists(Output+"/play.request")||File.Exists(Output+"/play-fixed.request"))){
    SessionState.SetBool("SignR4Fixed",File.Exists(Output+"/play-fixed.request"));File.Delete(Output+"/play-fixed.request");File.Delete(Output+"/play.request");if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty){File.WriteAllText(Output+"/play-error.txt","Scene dirty; save before capture");return true;}
    SessionState.SetBool(key,true);EditorApplication.isPlaying=true;return true;
   }
   if(!SessionState.GetBool(key,false))return false;if(!EditorApplication.isPlaying){if(!EditorApplication.isPlayingOrWillChangePlaymode)SessionState.SetBool(key,false);return true;}
   bool fixedView=SessionState.GetBool("SignR4Fixed",false);string runtimeFolder=fixedView?"runtime-fixed-frames":"runtime-frames";
   try{
    if(runtimeCamera==null){
     var sign=UnityEngine.Object.FindFirstObjectByType<MagicalWayfindingSign>();if(sign==null)throw new Exception("Runtime sign absent");
     var go=new GameObject("R4 runtime evidence camera");runtimeCamera=go.AddComponent<Camera>();runtimeCamera.enabled=false;runtimeCamera.fieldOfView=50;runtimeCamera.nearClipPlane=.05f;runtimeCamera.farClipPlane=200;
     File.WriteAllText(Output+"/runtime-camera.txt","Main camera="+(Camera.main==null?"null":Camera.main.name)+"; depth="+(Camera.main!=null&&Camera.main.GetUniversalAdditionalCameraData().requiresDepthTexture));
     runtimeFrame=0;runtimeStart=EditorApplication.timeSinceStartup;runtimeNext=runtimeStart;trackedGlyph=sign.GetComponentInChildren<MagicalGlyphLabel>().transform.GetChild(0);firstGlyphPosition=trackedGlyph.localPosition;Directory.CreateDirectory(Output+"/"+runtimeFolder);
    }
    if(EditorApplication.timeSinceStartup<runtimeNext)return true;
    var liveSign=trackedGlyph.GetComponentInParent<MagicalWayfindingSign>();var centre=liveSign.transform.position;
    float angle=(fixedView?0:Mathf.Lerp(-20,72,runtimeFrame/95f))*Mathf.Deg2Rad;float distance=fixedView?3.5f:4.2f;
    var pivot=liveSign.transform.GetChild(0);runtimeCamera.transform.position=centre+pivot.TransformDirection(new Vector3(Mathf.Sin(angle)*distance,.25f,-Mathf.Cos(angle)*distance));runtimeCamera.transform.LookAt(centre);
    Render(runtimeCamera,Output+"/"+runtimeFolder+"/"+runtimeFrame.ToString("D4")+".png",640,360,false);runtimeFrame++;runtimeNext=EditorApplication.timeSinceStartup+1.0/24;
    if(runtimeFrame>=96){File.WriteAllText(Output+(fixedView?"/runtime-fixed.txt":"/runtime.txt"),"Actual Play Mode; Unity Update and shader_Time, no manual glyph/shader advancement. Controlled "+(fixedView?"fixed":"orbit")+" camera; 96 frames, elapsed="+(EditorApplication.timeSinceStartup-runtimeStart)+" sec; glyph displacement="+Vector3.Distance(firstGlyphPosition,trackedGlyph.localPosition)+"m. Playback24fps may differ from measured capture duration.\n");SessionState.SetBool(key,false);EditorApplication.isPlaying=false;}
   }catch(Exception e){File.WriteAllText(Output+"/play-error.txt",e.ToString());SessionState.SetBool(key,false);EditorApplication.isPlaying=false;}return true;
  }
  public static void Stills(string prefix){
   Directory.CreateDirectory(Output);var scene=EditorSceneManager.NewPreviewScene();var copies=new System.Collections.Generic.List<Material>();
   try{
    var sign=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(MagicalSignBuilder.PrefabPath),scene);
    sign.GetComponent<MagicalWayfindingSign>().SetWorldDestination(Vector3.right*10);sign.GetComponent<MagicalWayfindingSign>().Tick(0,true);
    foreach(var r in sign.GetComponentsInChildren<Renderer>()){var mats=r.sharedMaterials;for(int i=0;i<mats.Length;i++){if(mats[i]==null)continue;var m=new Material(mats[i]);copies.Add(m);mats[i]=m;if(m.HasProperty("_CaptureTime"))m.SetFloat("_CaptureTime",2);}r.sharedMaterials=mats;}
    foreach(var motion in sign.GetComponentsInChildren<MagicalGlyphMotion>())motion.ApplyAtTime(2);
    foreach(var ps in sign.GetComponentsInChildren<ParticleSystem>())ps.Simulate(2,true,true);
    var lightGo=new GameObject("Local review light");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(lightGo,scene);var light=lightGo.AddComponent<Light>();light.type=LightType.Directional;light.intensity=1;light.transform.rotation=Quaternion.Euler(25,-20,0);
    var go=new GameObject("R4 review camera");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);var camera=go.AddComponent<Camera>();camera.scene=scene;camera.orthographic=true;camera.orthographicSize=1.65f;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.035f,.045f,.065f);camera.GetUniversalAdditionalCameraData().requiresDepthTexture=true;
    var positions=new[]{new Vector3(0,0,-6),new Vector3(3,0,-5),new Vector3(5,0,-1),new Vector3(0,0,6)};var names=new[]{"front","oblique","edge","back"};
    for(int i=0;i<positions.Length;i++){camera.transform.position=positions[i];camera.transform.LookAt(Vector3.zero);Render(camera,Output+"/"+prefix+"-"+names[i]+".png",1280,720,false);Render(camera,Output+"/"+prefix+"-"+names[i]+"-224.png",398,224,true);}
    if(prefix=="video"){
     Directory.CreateDirectory(Output+"/frames");
     for(int frame=0;frame<144;frame++){
      float t=frame/24f;foreach(var material in copies)if(material.HasProperty("_CaptureTime"))material.SetFloat("_CaptureTime",t);
      foreach(var motion in sign.GetComponentsInChildren<MagicalGlyphMotion>())motion.ApplyAtTime(t);
      foreach(var ps in sign.GetComponentsInChildren<ParticleSystem>())ps.Simulate(t,true,true);
      float angle=Mathf.Lerp(-18,80,frame/143f)*Mathf.Deg2Rad;
      camera.transform.position=new Vector3(Mathf.Sin(angle)*6,.22f, -Mathf.Cos(angle)*6);camera.transform.LookAt(Vector3.zero);
      Render(camera,Output+"/frames/"+frame.ToString("D4")+".png",960,540,false);
     }
    }
    var blocker=GameObject.CreatePrimitive(PrimitiveType.Cube);UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(blocker,scene);
    blocker.name="Depth verification foreground blocker";blocker.transform.position=new Vector3(-1,0,-1);blocker.transform.localScale=new Vector3(1.2f,2,.15f);
    camera.transform.position=new Vector3(0,0,-6);camera.transform.LookAt(Vector3.zero);
    Render(camera,Output+"/"+prefix+"-depth-ortho.png",1280,720,false);camera.orthographic=false;camera.fieldOfView=35;
    Render(camera,Output+"/"+prefix+"-depth-perspective.png",1280,720,false);
    File.WriteAllText(Output+"/"+prefix+"-capture.txt","Native Unity preview scene. Same orthographic size1.65; front/oblique/edge/back. 1280x720 default renderer,398x224 existing Readable renderer. Camera depth requested. No palette/exposure/global edits.\n"+DateTime.UtcNow.ToString("O"));
   }finally{EditorSceneManager.ClosePreviewScene(scene);foreach(var m in copies)UnityEngine.Object.DestroyImmediate(m);}
  }
  public static void Integrate(){
   var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
   if(scene.path!="Assets/Game/Scenes/FranksConveyor.unity"||scene.isDirty)throw new Exception("Expected saved FranksConveyor scene");
   var mount=GameObject.Find("VFX sign mount - reserved");var target=GameObject.Find("Wayfinding destination | first forest bend");
   if(mount==null||target==null)throw new Exception("Mount/route waypoint missing");
   var old=mount.GetComponentInChildren<MagicalWayfindingSign>();
   if(old==null)throw new Exception("Old mounted sign missing");
   var pos=old.transform.position;var scale=old.transform.localScale;
   // Prefab instances already inherit the new asset: baseline preview was captured before asset rebuild.
   Undo.DestroyObjectImmediate(old.gameObject);
   var obj=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(MagicalSignBuilder.PrefabPath),scene);
   Undo.RegisterCreatedObjectUndo(obj,"Replace approved R4 sign");obj.transform.SetParent(mount.transform,false);obj.transform.position=pos;obj.transform.localScale=scale;
   var sign=obj.GetComponent<MagicalWayfindingSign>();sign.Target=target.transform;sign.Tick(0,true);
   PrefabUtility.RecordPrefabInstancePropertyModifications(sign);PrefabUtility.RecordPrefabInstancePropertyModifications(obj.transform);
   CaptureScene(sign,"after");EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
   File.WriteAllText(Output+"/integration.txt","R4 prefab mounted; target="+target.transform.position+"; scale="+scale+"; saved "+DateTime.UtcNow.ToString("O"));
  }
  static void CaptureScene(MagicalWayfindingSign sign,string prefix){
   var go=new GameObject("Temporary sign approach camera");try{
    var camera=go.AddComponent<Camera>();camera.fieldOfView=65;camera.nearClipPlane=.05f;camera.farClipPlane=250;
    camera.transform.position=new Vector3(0,1.7f,-96);camera.transform.LookAt(sign.transform.position+Vector3.forward*1);
    Render(camera,Output+"/"+prefix+"-approach-224.png",398,224,true);
    Render(camera,Output+"/"+prefix+"-approach.png",1280,720,false);
   }finally{UnityEngine.Object.DestroyImmediate(go);}
  }
  public static void Render(Camera camera,string path,int width,int height,bool readable){
   int renderer=-1;if(readable){var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;var list=new SerializedObject(pipeline).FindProperty("m_RendererDataList");for(int i=0;i<list.arraySize;i++)if(AssetDatabase.GetAssetPath(list.GetArrayElementAtIndex(i).objectReferenceValue)=="Assets/Game/Rendering/Readable/Readable_Renderer.asset")renderer=i;if(renderer<0)throw new Exception("Readable renderer absent");}
   camera.GetUniversalAdditionalCameraData().SetRenderer(renderer);camera.GetUniversalAdditionalCameraData().requiresDepthTexture=true;
   var rt=new RenderTexture(width,height,24);var tex=new Texture2D(width,height,TextureFormat.RGB24,false);var old=RenderTexture.active;try{camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,width,height),0,0);tex.Apply();File.WriteAllBytes(path,tex.EncodeToPNG());}finally{camera.targetTexture=null;RenderTexture.active=old;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);}
  }
 }
}
