using System;
using System.IO;
using UnityEditor;
using UnityEngine;
namespace DarkFantasy.EditorTools
{
 [InitializeOnLoad] public static class GroundRoadReview
 {
  public const string Output="output/ground-road-r1";
  static GroundRoadReview(){EditorApplication.update+=Poll;}
  static void Poll(){if(Walk())return;if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
   if(File.Exists(Output+"/apply.request")){File.Delete(Output+"/apply.request");try{GroundRoadR1.Apply();Capture("after");}catch(Exception e){File.WriteAllText(Output+"/apply-error.txt",e.ToString());}return;}
   foreach(var prefix in new[]{"before","after"}){string req=Output+"/"+prefix+".request";if(!File.Exists(req))continue;File.Delete(req);try{Capture(prefix);}catch(Exception e){File.WriteAllText(Output+"/error.txt",e.ToString());}return;}
  }
  static Camera walkCamera;static CharacterController controller;static int frame;static double started,next;static float maxError,minY,maxY;
  static bool Walk(){
   const string key="GroundReviewWalk";
   if(!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling&&File.Exists(Output+"/walk.request")){
    File.Delete(Output+"/walk.request");if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty){File.WriteAllText(Output+"/walk-error.txt","Save scene first");return true;}SessionState.SetBool(key,true);EditorApplication.isPlaying=true;return true;
   }
   if(!SessionState.GetBool(key,false))return false;if(!EditorApplication.isPlaying){if(!EditorApplication.isPlayingOrWillChangePlaymode)SessionState.SetBool(key,false);return true;}
   try{
    if(walkCamera==null){
     foreach(var cc in UnityEngine.Object.FindObjectsByType<CharacterController>(FindObjectsSortMode.None))if(cc.name=="Player")controller=cc;
     if(controller==null)throw new Exception("Player controller absent");var mover=controller.GetComponent<DarkFantasy.Locomotion.PlayerZombieMover>();if(mover!=null)mover.enabled=false;
     controller.enabled=false;controller.transform.position=new Vector3(0,.15f,-99);controller.enabled=true;Physics.SyncTransforms();
     walkCamera=new GameObject("Ground walk evidence camera").AddComponent<Camera>();walkCamera.enabled=false;walkCamera.fieldOfView=65;walkCamera.nearClipPlane=.05f;walkCamera.farClipPlane=250;
     frame=0;started=EditorApplication.timeSinceStartup;next=started;maxError=0;minY=100;maxY=-100;Directory.CreateDirectory(Output+"/walk-frames");
    }
    if(EditorApplication.timeSinceStartup<next)return true;
    float z=-99+(frame+1)*.12f;float x=Centre(z);controller.Move(new Vector3(x-controller.transform.position.x,-.05f,z-controller.transform.position.z));var p=controller.transform.position;
    maxError=Mathf.Max(maxError,Vector2.Distance(new Vector2(p.x,p.z),new Vector2(x,z)));minY=Mathf.Min(minY,p.y);maxY=Mathf.Max(maxY,p.y);
    walkCamera.transform.position=p+Vector3.up*1.65f;walkCamera.transform.LookAt(new Vector3(Centre(z+5),.45f,z+5));
    MagicalSignR4Review.Render(walkCamera,Output+"/walk-frames/"+frame.ToString("D4")+".png",398,224,true);
    frame++;next=EditorApplication.timeSinceStartup+1.0/24;
    if(frame>=160){string seamReport=CheckEndSeam();File.WriteAllText(Output+"/walk.txt","Actual Play CharacterController.Move, scripted .12m path increments (not human input or traversal-time balancing). 160 frames; elapsed="+(EditorApplication.timeSinceStartup-started)+"; maxHorizontalError="+maxError+"; Y="+minY+".."+maxY+"; PASS="+(maxError<.25f&&minY>-.3f&&maxY<1.5f)+"\n"+seamReport);SessionState.SetBool(key,false);EditorApplication.isPlaying=false;}
   }catch(Exception e){File.WriteAllText(Output+"/walk-error.txt",e.ToString());SessionState.SetBool(key,false);EditorApplication.isPlaying=false;}return true;
  }
  static string CheckEndSeam(){
   var points=new System.Collections.Generic.List<Vector2>{new Vector2(-5.64f,-34)};
   foreach(var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))if(t.name=="Winding trail"&&t.position.z>=-34&&t.position.z<0)points.Add(new Vector2(t.position.x,t.position.z));
   points.Sort((a,b)=>a.y.CompareTo(b.y));if(points.Count<2)return "Forecourt seam: missing route samples";
   controller.enabled=false;controller.transform.position=new Vector3(Centre(-36),.15f,-36);controller.enabled=true;Physics.SyncTransforms();float error=0,low=100,high=-100;
   for(float z=-35.9f;z<=-28;z+=.1f){float x=points[points.Count-1].x;if(z<=-34)x=Centre(z);else for(int j=1;j<points.Count;j++)if(z<=points[j].y){x=Mathf.Lerp(points[j-1].x,points[j].x,Mathf.InverseLerp(points[j-1].y,points[j].y,z));break;}controller.Move(new Vector3(x-controller.transform.position.x,-.05f,z-controller.transform.position.z));var p=controller.transform.position;error=Mathf.Max(error,Vector2.Distance(new Vector2(p.x,p.z),new Vector2(x,z)));low=Mathf.Min(low,p.y);high=Mathf.Max(high,p.y);}
   return "Forecourt seam actual controller -36→-28; error="+error+" Y="+low+".."+high+" PASS="+(error<.25f&&low>-.3f&&high<1.5f);
  }
  static float Centre(float z){var type=z<-89.36f?typeof(PortalArrivalPass):typeof(ForestApproachPass);string method=z<-89.36f?"RoadX":"Centre";return (float)type.GetMethod(method,System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static).Invoke(null,new object[]{z});}
  public static void Capture(string prefix){
   Directory.CreateDirectory(Output);var go=new GameObject("Ground review camera");try{
    var camera=go.AddComponent<Camera>();camera.fieldOfView=65;camera.nearClipPlane=.05f;camera.farClipPlane=250;camera.clearFlags=CameraClearFlags.Skybox;
    var sign=UnityEngine.Object.FindFirstObjectByType<MagicalWayfindingSign>();if(sign==null)throw new Exception("Accepted sign missing");
    var eyes=new[]{new Vector3(0,1.7f,-96),new Vector3(0,1.7f,-96),new Vector3(-2,1.7f,-88),new Vector3(-2,1.7f,-40)};
    var targets=new[]{sign.transform.position+Vector3.forward,new Vector3(-1,0,-91),new Vector3(-4,.3f,-80),new Vector3(-5.64f,.3f,-31)};
    var names=new[]{"approved-view","road-detail","junction","forest-end-seam"};
    for(int i=0;i<eyes.Length;i++){camera.transform.position=eyes[i];camera.transform.LookAt(targets[i]);MagicalSignR4Review.Render(camera,Output+"/"+prefix+"-"+names[i]+".png",1280,720,false);MagicalSignR4Review.Render(camera,Output+"/"+prefix+"-"+names[i]+"-224.png",398,224,true);}
    var checks="Sign target="+(sign.Target==null?"MISSING":sign.Target.position.ToString())+"; label="+sign.Label+"; scale="+sign.transform.localScale+"\n"+ForestApproachPass.ValidateWalkRoad()+"\n"+ForestCliffReveal.ValidateEdge();
    foreach(var guid in AssetDatabase.FindAssets("t:Material",new[]{"Assets/Game/Art/GroundRoadR1"})){var material=AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));checks+="\nMaterial "+material.name+" shader="+material.shader.name+" errors="+ShaderUtil.ShaderHasError(material.shader);}
    File.WriteAllText(Output+"/"+prefix+"-validation.txt",checks);
    File.WriteAllText(Output+"/"+prefix+"-capture.txt","Native Unity fixed cameras. Existing Readable renderer at398x224; default at1280x720. No scene objects hidden; no lighting,palette,exposure/global edits. "+DateTime.UtcNow.ToString("O"));
   }finally{UnityEngine.Object.DestroyImmediate(go);}
  }
 }
}
