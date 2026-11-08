using System;
using System.IO;
using System.Reflection;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using DarkFantasy.Skeleton;
using DarkFantasy.Locomotion;
using UnityEngine.Rendering.Universal;
namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad] public static class PigArtifactReview
    {
        const string Output="output/pig-transformation";static int phase;static double next,started;static PigTransformation target;static NetworkArtifact item;static SkeletonBody actor;static float height;static int charges;static Ray aim;static readonly Dictionary<Renderer,bool> partStates=new Dictionary<Renderer,bool>();static Camera comparisonCamera;static ArtifactAimFeedback feedback;static readonly List<string> report=new List<string>();static readonly List<string> errors=new List<string>();
        static PigArtifactReview(){EditorApplication.update+=Tick;Application.logMessageReceived+=(m,t,k)=>{if(SessionState.GetBool("PigReview",false)&&(k==LogType.Error||k==LogType.Exception)&&!m.StartsWith("connection.state_change"))errors.Add(m);};}
        public static void RunBatch(){File.WriteAllText(Output+"/play.request","");}
        static void Check(bool value,string message){if(!value)throw new Exception(message);report.Add("PASS "+message);}
        static void Tick()
        {
            if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
            if(!EditorApplication.isPlayingOrWillChangePlaymode&&File.Exists(Output+"/play.request")){File.Delete(Output+"/play.request");EditorSceneManager.OpenScene(PigArtifactSetup.ScenePath);SessionState.SetBool("PigReview",true);phase=0;next=EditorApplication.timeSinceStartup+3;report.Clear();errors.Clear();EditorApplication.EnterPlaymode();return;}
            if(!EditorApplication.isPlaying||!SessionState.GetBool("PigReview",false)||EditorApplication.timeSinceStartup<next)return;
            try
            {
                if(phase==0)
                {
                    var bodies=UnityEngine.Object.FindObjectsByType<SkeletonBody>(FindObjectsSortMode.None).OrderBy(b=>b.BodyId).ToArray();var world=UnityEngine.Object.FindFirstObjectByType<SkeletonWorld>();foreach(var b in bodies)if(!b.World)world.Register(b);actor=bodies[0];target=bodies[1].GetComponent<PigTransformation>();
                    foreach(var b in bodies){b.GetComponent<PlayerZombieMover>().enabled=false;var cc=b.GetComponent<CharacterController>();cc.enabled=false;b.transform.position=b==actor?new Vector3(0,.1f,0):b==bodies[1]?new Vector3(0,.1f,3):new Vector3(8,.1f,3);cc.enabled=true;}
                    item=UnityEngine.Object.FindObjectsByType<NetworkArtifact>(FindObjectsSortMode.None).First(a=>a.Definition&&a.Definition.DefinitionId=="frank.pig-transformation");item.transform.SetParent(actor.transform,true);
                    height=target.GetComponent<CharacterController>().height;Physics.SyncTransforms();aim=new Ray(actor.transform.position+Vector3.up,Vector3.forward);partStates.Clear();foreach(var part in target.GetComponent<SkeletonBody>().World.Parts)if(part&&part.Location==PartLocation.Installed&&part.Target==target.GetComponent<SkeletonBody>().BodyId)foreach(var r in part.GetComponentsInChildren<Renderer>(true))partStates[r]=r.forceRenderingOff;
                    Check(partStates.Count>0,"External installed skeleton renderers found");
                    feedback=actor.GetComponent<ArtifactAimFeedback>();
                    var go=new GameObject("Feedback comparison camera");comparisonCamera=go.AddComponent<Camera>();comparisonCamera.enabled=false;comparisonCamera.GetUniversalAdditionalCameraData().SetRenderer(1);comparisonCamera.transform.position=target.transform.position+new Vector3(1.8f,1.5f,-3.4f);comparisonCamera.transform.LookAt(target.transform.position+Vector3.up*.9f);comparisonCamera.fieldOfView=38;
                    phase=-3;next=EditorApplication.timeSinceStartup+1;return;
                }
                if(phase<0){foreach(var animator in target.GetComponentsInChildren<Animator>())animator.speed=0;CaptureFeedback(phase==-3?Color.white:phase==-2?new Color32(241,230,204,255):new Color32(138,187,199,255),phase!=-3,phase==-3?"outline-white":phase==-2?"activation-bone":"activation-cold");phase++;if(phase==0){UnityEngine.Object.Destroy(comparisonCamera.gameObject);phase=1;}next=EditorApplication.timeSinceStartup+1;return;}
                if(phase==1){item.BeginUse(ArtifactUseMode.Self,aim);Check(!actor.GetComponent<PigTransformation>().Active,"Self use rejected");item.EndUse();item.BeginUse(ArtifactUseMode.Primary,aim);item.EndUse();Check(target.Active,"Aimed artifact transforms other player");charges=item.State.Charges(ArtifactUseMode.Primary);started=EditorApplication.timeSinceStartup;phase=2;next=started+1;return;}
                if(phase==2){Check(target.GetComponent<CharacterController>().height<height,"Capsule shrinks");Check(target.StealthBonus==3,"Temporary stealth bonus");Check(partStates.Keys.All(r=>r&&r.forceRenderingOff),"Installed head and arms hidden during pig form");Capture();phase=3;next=started+5.5;return;}
                if(phase==3){Check(!target.Active,"Form ends after five seconds");Check(partStates.All(p=>p.Key&&p.Key.forceRenderingOff==p.Value),"Installed head and arms visibility restored");Check(Mathf.Abs(target.GetComponent<CharacterController>().height-height)<.001f,"Capsule restores");Check(target.StealthBonus==0,"Stealth bonus removed");item.BeginUse(ArtifactUseMode.Primary,aim);item.EndUse();Check(!target.Active,"Cooldown blocks early reuse");phase=4;next=started+15.5;return;}
                if(phase==4){item.BeginUse(ArtifactUseMode.Primary,aim);item.EndUse();Check(target.Active,"Reusable after fifteen seconds");Check(item.State.Charges(ArtifactUseMode.Primary)==charges,"Infinite charge pool preserved");Check(errors.Count==0,"No runtime errors");Finish();}
            }
            catch(Exception e){report.Add("FAIL "+e);report.AddRange(errors);Finish();}
        }
        static void Finish(){File.WriteAllLines(Output+"/play-report.txt",report);SessionState.SetBool("PigReview",false);EditorApplication.ExitPlaymode();if(Application.isBatchMode)EditorApplication.delayCall+=()=>EditorApplication.Exit(report.Any(x=>x.StartsWith("FAIL"))?1:0);}
        static void CaptureFeedback(Color color,bool active,string file)
        {
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;var type=typeof(ArtifactAimFeedback);
            type.GetField("view",flags).SetValue(feedback,comparisonCamera);feedback.ActivationColor=color;
            type.GetMethod("Collect",flags).Invoke(feedback,new object[]{target.GetComponent<ArtifactTarget>()});
            var renderers=(HashSet<Renderer>)type.GetField("renderers",flags).GetValue(feedback);
            foreach(var r in renderers)type.GetMethod("Draw",flags).Invoke(feedback,new object[]{r,active});
            if(file=="outline-white")File.WriteAllLines(Output+"/feedback-renderers.txt",renderers.Select(r=>r.name+" "+r.GetType().Name+" enabled="+r.enabled+" off="+r.forceRenderingOff+" scale="+r.transform.lossyScale+" bounds="+r.bounds));
            if(file=="outline-white"){var meshes=(Dictionary<SkinnedMeshRenderer,Mesh>)type.GetField("baked",flags).GetValue(feedback);File.AppendAllLines(Output+"/feedback-renderers.txt",meshes.Select(p=>"BAKED "+p.Key.name+" "+p.Value.bounds+" localScale "+p.Key.transform.localScale+" pos "+p.Key.transform.position));}
            var rt=new RenderTexture(1200,900,24);var tex=new Texture2D(1200,900,TextureFormat.RGB24,false);var previous=RenderTexture.active;
            try{comparisonCamera.targetTexture=rt;Shader.SetGlobalFloat("_DFWallStudyPalette",.91f);comparisonCamera.Render();Shader.SetGlobalFloat("_DFWallStudyPalette",0);RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1200,900),0,0);tex.Apply();File.WriteAllBytes(Output+"/"+file+".png",tex.EncodeToPNG());}
            finally{RenderTexture.active=previous;comparisonCamera.targetTexture=null;rt.Release();UnityEngine.Object.Destroy(rt);UnityEngine.Object.Destroy(tex);}
            feedback.ActivationColor=new Color32(241,230,204,255);
        }
        static void Capture()
        {
            var go=new GameObject("Pig review camera");var c=go.AddComponent<Camera>();c.GetUniversalAdditionalCameraData().SetRenderer(-1);c.transform.position=target.transform.position+new Vector3(1.4f,.9f,1.5f);c.transform.LookAt(target.transform.position+Vector3.up*.3f);c.fieldOfView=48;
            var rt=new RenderTexture(960,640,24);var tex=new Texture2D(960,640,TextureFormat.RGB24,false);var previous=RenderTexture.active;
            try{c.targetTexture=rt;c.Render();c.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,960,640),0,0);tex.Apply();File.WriteAllBytes(Output+"/pig-form.png",tex.EncodeToPNG());}
            finally{RenderTexture.active=previous;c.targetTexture=null;rt.Release();UnityEngine.Object.Destroy(rt);UnityEngine.Object.Destroy(tex);UnityEngine.Object.Destroy(go);}
        }
    }
}
