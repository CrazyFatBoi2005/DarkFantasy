using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Globalization;
using UnityEngine;
using UnityEditor;
using UnityEngine.Playables;
using UnityEngine.Animations;
public static class Probe
{
 static HumanBodyBones[] slots={HumanBodyBones.Hips,HumanBodyBones.Spine,HumanBodyBones.Chest,HumanBodyBones.Head,HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.LeftHand,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand,HumanBodyBones.LeftUpperLeg,HumanBodyBones.LeftLowerLeg,HumanBodyBones.LeftFoot,HumanBodyBones.RightUpperLeg,HumanBodyBones.RightLowerLeg,HumanBodyBones.RightFoot};
 public static void RunHybrid(){
 foreach(var name in new[]{"Walking","Running","Blended"}){
 var root=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gloom.prefab"));var a=root.GetComponent<Animator>();a.Rebind();a.Update(0);
 var all=root.GetComponentsInChildren<Transform>(true);var poses=all.Select(b=>b.localPosition).ToArray();var rots=all.Select(b=>b.localRotation).ToArray();
 AnimationClip w=AssetDatabase.LoadAllAssetsAtPath("Assets/Walking.fbx").OfType<AnimationClip>().First(c=>!c.name.StartsWith("__preview__"));
 AnimationClip r=AssetDatabase.LoadAllAssetsAtPath("Assets/Running.fbx").OfType<AnimationClip>().First(c=>!c.name.StartsWith("__preview__"));
 var sampler=new DarkFantasy.Locomotion.HybridLocomotionPose(a,w,r,all,poses,rots);
 var csv=new StringBuilder("frame,time,phase,bone,x,y,z,qx,qy,qz,qw\n");float length=name=="Walking"?w.length:r.length;int count=Mathf.CeilToInt(length*60);
 for(int f=0;f<count*4;f++){
 float phase=Mathf.Repeat(f/60f/length,1);sampler.Apply(1f/60,true,phase,.7f,name=="Walking"?1:name=="Running"?3:2,1,3,true,1,.09f);
 if(f<count*3)continue;
 foreach(var slot in slots){var b=a.GetBoneTransform(slot);var p=b.position;var q=b.localRotation;csv.AppendLine($"{f-count*3},{f/60f:R},{phase:R},{slot},{p.x:R},{p.y:R},{p.z:R},{q.x:R},{q.y:R},{q.z:R},{q.w:R}");}
 }
 File.WriteAllText(name+"-hybrid.csv",csv.ToString());sampler.Dispose();UnityEngine.Object.DestroyImmediate(root);
 }
 }
 public static void Run(){
 CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
 RunHybrid();
 var summary=new StringBuilder();
 foreach(var name in new[]{"Walking","Running"}){
 var root=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gloom.prefab"));
 var a=root.GetComponent<Animator>();a.applyRootMotion=false;a.cullingMode=AnimatorCullingMode.AlwaysAnimate;a.Rebind();a.Update(0);
 var bones=slots.Select(s=>a.GetBoneTransform(s)).ToArray();
 if(name=="Walking") File.WriteAllText("metrics.json",JsonUtility.ToJson(DarkFantasy.Locomotion.RigMetrics.Measure(a,root.GetComponentInChildren<SkinnedMeshRenderer>()),true));
 var clip=AssetDatabase.LoadAllAssetsAtPath("Assets/"+name+".fbx").OfType<AnimationClip>().First(c=>!c.name.StartsWith("__preview__"));
 var graph=PlayableGraph.Create("Frames");graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);var play=AnimationClipPlayable.Create(graph,clip);play.SetSpeed(0);AnimationPlayableOutput.Create(graph,"pose",a).SetSourcePlayable(play);graph.Play();
 var csv=new StringBuilder("frame,time,phase,bone,x,y,z,qx,qy,qz,qw\n");int frames=Mathf.CeilToInt(clip.length*60);Quaternion[] first=null,last=null,prev=null;Vector3[] fp=null,lp=null;float maxAngle=0;string worst="";float best=float.MinValue,peak=0;
 for(int f=0;f<=frames;f++){
 float t=Mathf.Min(f/60f,clip.length);play.SetTime(t);graph.Evaluate(0);
 var qs=bones.Select(b=>b.localRotation).ToArray();var ps=bones.Select(b=>b.position).ToArray();
 if(f==0){first=qs;fp=ps;}
 for(int b=0;b<bones.Length;b++){
 var p=ps[b];var q=qs[b];csv.AppendLine($"{f},{t:R},{t/clip.length:R},{slots[b]},{p.x:R},{p.y:R},{p.z:R},{q.x:R},{q.y:R},{q.z:R},{q.w:R}");
 if(prev!=null){float delta=Quaternion.Angle(prev[b],q);if(delta>maxAngle){maxAngle=delta;worst=$"frame{f}:{slots[b]}";}}
 }
 float lift=ps[12].y-ps[15].y;if(lift>best){best=lift;peak=t/clip.length;}
 prev=qs;last=qs;lp=ps;
 }
 summary.AppendLine($"{name}: length={clip.length:F4}s, frames={frames+1}, max interior adjacent rotation={maxAngle:F3}deg at {worst}, left lift peak phase={peak:F4}");
 for(int b=0;b<bones.Length;b++)summary.AppendLine($"  {slots[b]} seam angle={Quaternion.Angle(first[b],last[b]):F3}deg; seam world distance={(fp[b]-lp[b]).magnitude:F5}m");
 File.WriteAllText(name+"-frames.csv",csv.ToString());graph.Destroy();UnityEngine.Object.DestroyImmediate(root);
 }
 File.WriteAllText("summary.txt",summary.ToString());Debug.Log("NATIVE_FRAME_CHECK_PASSED");
 }
}
