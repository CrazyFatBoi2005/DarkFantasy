using System;
using System.IO;
using UnityEditor;
using UnityEngine;
namespace DarkFantasy.EditorTools {
[InitializeOnLoad] public static class PortalRuntimeReview {
const string Dir="output/portal-restoration-r4"; static Camera cam; static int frame; static double start,next;
static PortalRuntimeReview(){EditorApplication.update+=Tick;}
static void Tick(){
 const string key="PortalR4Capture";
 if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
 if(!EditorApplication.isPlayingOrWillChangePlaymode&&File.Exists(Dir+"/play.request")){
 File.Delete(Dir+"/play.request");if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty){File.WriteAllText(Dir+"/play-error.txt","Save scene first");return;}SessionState.SetBool(key,true);EditorApplication.isPlaying=true;return;}
 if(!SessionState.GetBool(key,false))return;
 if(!EditorApplication.isPlaying){if(!EditorApplication.isPlayingOrWillChangePlaymode)SessionState.SetBool(key,false);return;}
 try{
 if(cam==null){cam=new GameObject("Portal runtime review camera").AddComponent<Camera>();cam.enabled=false;cam.fieldOfView=58;cam.nearClipPlane=.05f;cam.farClipPlane=250;frame=0;start=next=EditorApplication.timeSinceStartup;Directory.CreateDirectory(Dir+"/runtime-frames");}
 if(EditorApplication.timeSinceStartup<next)return;
 float angle=frame<72?0:Mathf.Lerp(0,42,(frame-72)/71f)*Mathf.Deg2Rad;
 cam.transform.position=new Vector3(Mathf.Sin(angle)*9,2.2f,-101+Mathf.Cos(angle)*9);cam.transform.LookAt(new Vector3(0,2.7f,-101));
 MagicalSignR4Review.Render(cam,Dir+"/runtime-frames/"+frame.ToString("D4")+".png",960,600,false);frame++;next=EditorApplication.timeSinceStartup+1.0/24;
 if(frame>=144){File.WriteAllText(Dir+"/runtime.txt","Actual Play Mode shader time, 144 frames; fixed first72 then controlled orbit42 degrees. Elapsed="+(EditorApplication.timeSinceStartup-start)+"s. Default renderer960x600, no manual shader advancement. Silent video. Playback24fps differs from actual elapsed. ");SessionState.SetBool(key,false);EditorApplication.isPlaying=false;}
 }catch(Exception e){File.WriteAllText(Dir+"/play-error.txt",e.ToString());SessionState.SetBool(key,false);EditorApplication.isPlaying=false;}
}
}}
