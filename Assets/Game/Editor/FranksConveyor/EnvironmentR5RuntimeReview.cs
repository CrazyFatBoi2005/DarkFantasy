using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
namespace DarkFantasy.EditorTools {
[InitializeOnLoad] public static class EnvironmentR5RuntimeReview {
const string Dir="output/portal-r5";static Camera cam;static int frame;static double start,next;static Transform[] roots;static Vector3[] positions;static float grade;
static EnvironmentR5RuntimeReview(){EditorApplication.update+=Tick;}
static void Tick(){const string key="EnvironmentR5Capture";if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
if(!EditorApplication.isPlayingOrWillChangePlaymode&&File.Exists(Dir+"/play.request")){File.Delete(Dir+"/play.request");if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty){File.WriteAllText(Dir+"/play-error.txt","Save scene first");return;}SessionState.SetBool(key,true);EditorApplication.isPlaying=true;return;}
if(!SessionState.GetBool(key,false))return;if(!EditorApplication.isPlaying){if(!EditorApplication.isPlayingOrWillChangePlaymode)SessionState.SetBool(key,false);return;}
try{if(cam==null){var source=Camera.main;if(source==null)throw new Exception("No player main camera");cam=new GameObject("Location R5 runtime evidence camera").AddComponent<Camera>();cam.CopyFrom(source);cam.enabled=false;cam.targetTexture=null;cam.fieldOfView=60;cam.nearClipPlane=.05f;cam.farClipPlane=500;var a=source.GetUniversalAdditionalCameraData();var b=cam.GetUniversalAdditionalCameraData();b.renderPostProcessing=a.renderPostProcessing;b.volumeLayerMask=a.volumeLayerMask;b.volumeTrigger=cam.transform;
var canvas=source.GetComponent<DarkFantasy.Rendering.ReadablePixelCanvas>();grade=canvas==null?0:new SerializedObject(canvas).FindProperty("paletteStrength").floatValue;
roots=UnityEngine.Object.FindObjectsByType<DarkFantasy.FranksConveyor.VegetationWind>(FindObjectsSortMode.None).Select(w=>w.transform).ToArray();positions=roots.Select(t=>t.position).ToArray();frame=0;start=next=EditorApplication.timeSinceStartup;Directory.CreateDirectory(Dir+"/runtime-frames");File.WriteAllText(Dir+"/runtime-pipeline.txt","Player grade="+grade+" renderPostProcessing="+a.renderPostProcessing+" volumeMask="+a.volumeLayerMask.value+" windRoots="+roots.Length);}
if(EditorApplication.timeSinceStartup<next)return;
int part=frame/60;cam.transform.position=part==0?new Vector3(0,2.6f,-89):part==1?new Vector3(-4,1.7f,-80):new Vector3(5.3f,1.7f,-94);cam.transform.LookAt(part==0?new Vector3(0,3.3f,-100.8f):part==1?new Vector3(2,3,-66):new Vector3(55,-19,-94));float old=Shader.GetGlobalFloat("_DFWallStudyPalette");try{Shader.SetGlobalFloat("_DFWallStudyPalette",grade);MagicalSignR4Review.Render(cam,Dir+"/runtime-frames/"+frame.ToString("D4")+".png",398,224,true);}finally{Shader.SetGlobalFloat("_DFWallStudyPalette",old);}
frame++;next=EditorApplication.timeSinceStartup+1.0/24;if(frame>=180){float max=0;for(int i=0;i<roots.Length;i++)if(roots[i]!=null)max=Mathf.Max(max,Vector3.Distance(positions[i],roots[i].position));File.WriteAllText(Dir+"/runtime.txt","Actual Play180frames; 3 fixed controlled cameras portal/forest/river; native398x224, player renderer/postprocessing/grade; elapsed="+(EditorApplication.timeSinceStartup-start)+"s. Wind root max displacement="+max+"m. Shader time live; no manual advance. Silent24fps encoding differs from actual elapsed.");SessionState.SetBool(key,false);EditorApplication.isPlaying=false;}}
catch(Exception e){File.WriteAllText(Dir+"/play-error.txt",e.ToString());SessionState.SetBool(key,false);EditorApplication.isPlaying=false;}
}
}}
