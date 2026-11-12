using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Locomotion;
using DarkFantasy.Skeleton;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    public static class RouteWalkthrough
    {
        public const string Dir="output/route-walkthrough";
        static double ready; static string mode;
        static RouteWalkthrough(){EditorApplication.update+=Poll;}
        static void Poll()
        {
            if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
            if(mode!=null&&EditorApplication.isPlaying&&double.IsPositiveInfinity(ready)){ready=EditorApplication.timeSinceStartup+5;return;}
            if(mode!=null&&EditorApplication.isPlaying&&EditorApplication.timeSinceStartup>ready)
            {
                var m=mode;mode=null;var player=GameObject.Find("Player");
                try { player.AddComponent<RouteWalkthroughDriver>().Begin(m); }
                catch(Exception e){File.WriteAllText(Dir+"/error.txt",e.ToString());EditorApplication.isPlaying=false;}
                return;
            }
            if(EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists(Dir+"/run.request"))return;
            var s=SceneManager.GetActiveScene();var requested=File.ReadAllText(Dir+"/run.request").Trim();
            if(s.name!="FranksConveyor"||(s.isDirty&&!requested.EndsWith("-after"))){File.WriteAllText(Dir+"/error.txt","Refused: saved clean FranksConveyor required; user changes untouched.");File.Delete(Dir+"/run.request");return;}
            mode=File.ReadAllText(Dir+"/run.request").Trim();File.Delete(Dir+"/run.request");
            if(mode!="diagnostic"&&mode!="video"&&mode!="smoke"&&mode!="stairs-smoke"&&mode!="lift-smoke"&&!mode.StartsWith("lamp-")&&!mode.StartsWith("garden-")){mode=null;return;}
            ready=double.PositiveInfinity;EditorApplication.ExecuteMenuItem("Window/General/Game");EditorApplication.isPlaying=true;
        }
    }

    [DefaultExecutionOrder(10000)]
    public sealed class RouteWalkthroughDriver : MonoBehaviour
    {
        struct Stop { public Vector3 point,look; public string name; public float pause; public bool ride; }
        readonly List<Stop> route=new List<Stop>();
        PlayerBodyMover mover; SkeletonBody body; CharacterController cc; Camera cam; RuneFreightLift lift;
        string dir,mode; int node,shot,frame; float started,lastAdvance,lastKeyshot,pauseStart=-1,rideStart=-1,best=9999,nextVideo; bool running,walking,use,pausedShot,ridePressed,actionInvoked; Vector2 mouse;
        Vector3 lastPosition; Quaternion scriptedLook; float travelled,sensitivity,lastGroundedY,keyUntil,nextUse;
        void Add(Vector3 p,string name="walk",float pause=0,Vector3? look=null,bool ride=false){route.Add(new Stop{point=p,name=name,pause=pause,look=look??(p+Vector3.forward*3+Vector3.up*1.5f),ride=ride});}
        Vector3 Ground(float x,float z){var ground=GameObject.Find("Relief | Continuous authoritative terrain").GetComponent<MeshCollider>();if(!ground.Raycast(new Ray(new Vector3(x,100,z),Vector3.down),out var h,200))throw new Exception("No ground at "+x+","+z);return h.point;}
        public void Begin(string kind)
        {
            mode=kind;dir=RouteWalkthrough.Dir+"/"+kind+"-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");Directory.CreateDirectory(dir+"/frames");Directory.CreateDirectory(dir+"/keyframes");
            File.WriteAllText(RouteWalkthrough.Dir+"/latest.txt",dir);
            mover=GetComponent<PlayerBodyMover>();body=GetComponent<SkeletonBody>();cc=GetComponent<CharacterController>();cam=GetComponent<DarkFantasy.Dialogue.WorkerDialogueInteractor>().ViewCamera;lift=FindAnyObjectByType<RuneFreightLift>();
            if(!mover.enabled||!cc.enabled||!cam||!lift.AtUpper)throw new Exception("Requires enabled ordinary mover/controller/camera and upper lift: mover="+mover.enabled+" cc="+cc.enabled+" cam="+(bool)cam+" upper="+lift.AtUpper);
            sensitivity=new SerializedObject(body&&body.Controls?(UnityEngine.Object)body:mover).FindProperty(body&&body.Controls?"mouseSensitivity":"lookSensitivity").floatValue;
            var start=Ground(0,-98)+Vector3.up*.08f;
            cc.enabled=false;transform.position=start;cc.enabled=true;mover.ResetMotionAfterRecovery();Physics.SyncTransforms();
            Add(start,"portal",3.5f,new Vector3(0,-2.7f,-100.8f));
            for(float z=-96;z< -4;z+=2)Add(Ground(TerrainRemodelPass.HillRoadCentre(z),z),"forest-road");
            Add(new Vector3(0,6,-5.6f),"front-threshold",2,new Vector3(0,6.1f,-3));
            Add(new Vector3(0,6,-1),"inside-lookback",2,new Vector3(0,6.2f,-7));
            Add(new Vector3(0,6,8),"house-interior",2,new Vector3(0,7.1f,17));
            Add(new Vector3(0,6,19.55f),"backyard-entry",2,new Vector3(-15,5,32));
            Vector3 prior=route.Last().point;
            foreach(var p in BackyardRebuildR3Pass.ProofRoute())if(Vector3.Distance(prior,p)>1.4f){Add(p,"yard-path");prior=p;}
            // Authored smooth path already passes the garden and side of the lift; no shortcut through beds.
            Add(new Vector3(0,0,85.25f),"lift-threshold",2,new Vector3(0,2.3f,89.5f));
            Add(new Vector3(0,0,89.5f),"lift-ride",1,new Vector3(2.25f,1.15f,89.5f),true);
            Vector3 o=new Vector3(0,-26,89.5f);
            Add(o+new Vector3(0,0,4.1f),"lower-exit",2,o+new Vector3(.1f,1.45f,7.5f));
            Add(o+new Vector3(0,0,7.62f),"north-corridor");Add(o+new Vector3(29.96f,0,7.62f),"east-turn",2,o+new Vector3(30,1.6f,20));
            Add(o+new Vector3(30,0,18.83f),"rest-turn");Add(o+new Vector3(34.15f,0,18.83f),"rest-threshold");Add(o+new Vector3(34.25f,0,22.35f),"rest-interior",3,o+new Vector3(37.2f,1.05f,25.7f));Add(o+new Vector3(34.15f,0,18.83f),"rest-return");Add(o+new Vector3(30,0,18.83f),"east-route");
            Add(o+new Vector3(30,0,31.58f),"storage-turn");Add(o+new Vector3(34.05f,0,31.58f),"storage-threshold");Add(o+new Vector3(34.2f,0,34.15f),"storage-interior",3,o+new Vector3(37.5f,1.15f,36.7f));Add(o+new Vector3(34.05f,0,31.58f),"storage-return");Add(o+new Vector3(30,0,31.58f),"east-route");
            Add(o+new Vector3(30,0,43.82f),"south-turn");Add(o+new Vector3(17.5f,0,44.75f),"work-hall",3,o+new Vector3(5.5f,2.3f,23));
            Add(o+new Vector3(12.8f,0,44.75f),"table-west-clearance");Add(o+new Vector3(12.8f,0,48.4f),"table-rear-clearance");Add(o+new Vector3(15.2f,0,48.4f),"observer-glass",3,o+new Vector3(16.5f,1.75f,54.6f));
            Add(o+new Vector3(12.8f,0,48.4f),"table-return");Add(o+new Vector3(12.8f,0,44.75f),"south-deck");Add(o+new Vector3(8,0,43f),"bridge-entry");
            Add(o+new Vector3(8,0,35.3f),"bridge-over-water",3,o+new Vector3(-4,-1.35f,26));Add(o+new Vector3(8,0,44.75f),"bridge-return");
            Add(o+new Vector3(-5.48f,0,44.75f),"west-route");Add(o+new Vector3(-5.48f,0,50.85f),"booth-stairs-entry");Add(o+new Vector3(-8.27f,.155f,50.86f),"stairs");
            Add(o+new Vector3(-8.27f,3.55f,44.22f),"stairs-top");Add(o+new Vector3(-8.27f,3.55f,43.02f),"booth-door");Add(o+new Vector3(-10.65f,3.55f,40.75f),"booth-room",1,o+new Vector3(-10.6f,4.8f,33));
            Add(o+new Vector3(-10.65f,3.55f,37.8f),"booth-controls",3,o+new Vector3(-10.6f,4.8f,33));
            if(kind=="lift-smoke"){var ride=route[131];route.Clear();route.Add(ride);start=o+new Vector3(0,26.08f,0);}
            if(kind=="stairs-smoke"){route.RemoveRange(0,156);start=o+new Vector3(-5.48f,.08f,50.85f);}
            if(kind.StartsWith("lamp-")){route.Clear();start=Ground(-4,-80)+Vector3.up*.08f;Add(start,"lamp-matched",4,new Vector3(2,-1.6f,-66));Add(Ground(TerrainRemodelPass.HillRoadCentre(-74),-74),"lamp-walk",2,new Vector3(4,0,-65));}
            if(kind.StartsWith("garden-")){route.Clear();start=Ground(26,78)+Vector3.up*.08f;Add(start,"garden-rows",4,new Vector3(23,-1f,65));Add(Ground(26,74),"garden-contact",4,new Vector3(23,-1f,73));}
            if(kind=="lift-smoke"||kind=="stairs-smoke"||kind.StartsWith("lamp-")||kind.StartsWith("garden-")){cc.enabled=false;transform.position=start;cc.enabled=true;mover.ResetMotionAfterRecovery();Physics.SyncTransforms();}
            float length=0;for(int i=1;i<route.Count;i++)length+=Vector3.Distance(route[i-1].point,route[i].point);
            File.WriteAllText(dir+"/route.txt","Harness revision focused-action-v5. Stock mover.Autopilot walk/turn and smooth ordinary view; normal focused Use action (same path as F), action locks respected; no teleport after initial pre-record spawn. Ordinary mover/head/rig enabled; original speed/timeScale.\nlength="+length+" WalkSpeed="+mover.WalkSpeed+" Controls="+(body&&body.Controls)+" sensitivity="+sensitivity+"\n"+string.Join("\n",route.Select((s,i)=>i+" "+s.name+" point="+s.point+" pause="+s.pause)));
            scriptedLook=mover.RecoveryViewRotation;mover.Autopilot=true;Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;started=Time.realtimeSinceStartup;lastAdvance=started;lastPosition=transform.position;lastGroundedY=transform.position.y;running=true;
            InputSystem.onBeforeUpdate+=Input;StartCoroutine(Capture());
        }
        void Input(){if(!running||InputState.currentUpdateType!=InputUpdateType.Dynamic||Keyboard.current==null||Mouse.current==null)return;InputSystem.QueueStateEvent(Keyboard.current,Time.realtimeSinceStartup<keyUntil?new KeyboardState(Key.F):new KeyboardState());use=false;}
        void Update()
        {
            if(!running)return;
            mover.AutoMove=walking?Vector2.up:Vector2.zero;mover.AutoTurn=Mathf.Clamp(Mathf.DeltaAngle(transform.eulerAngles.y,CurrentLook().eulerAngles.y)*3/220f,-75f/220f,75f/220f);
            if(mode=="smoke"&&Time.realtimeSinceStartup-started>15){Finish(true,"15 second capture/input smoke completed");return;}
            if(File.Exists(RouteWalkthrough.Dir+"/stop.request")){File.Delete(RouteWalkthrough.Dir+"/stop.request");Finish(false,"Stopped by owner request");return;}
            Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;
            Vector3 previousPosition=lastPosition;float now=Time.realtimeSinceStartup;float moved=Vector3.Distance(transform.position,lastPosition);travelled+=moved;lastPosition=transform.position;
            if(node>=route.Count){Finish(true,"Requested continuous route finished");return;}
            var s=route[node];var flat=s.point-transform.position;flat.y=0;float distance=flat.magnitude;
            if(mover.IsGrounded)lastGroundedY=transform.position.y;
            if(!mover.IsGrounded&&transform.position.y<lastGroundedY-3&&!s.ride){Finish(false,"Unexpected fall at "+s.name);return;}
            Vector3 a=previousPosition;a.y=0;Vector3 b=transform.position;b.y=0;Vector3 goal=s.point;goal.y=0;Vector3 step=b-a;float along=step.sqrMagnitude>.000001f?Mathf.Clamp01(Vector3.Dot(goal-a,step)/step.sqrMagnitude):0;float swept=Vector3.Distance(a+step*along,goal);
            if(distance<.4f||(!s.ride&&s.pause==0&&swept<.65f))
            {
                walking=false;lastAdvance=now;
                if(pauseStart<0){pauseStart=now;pausedShot=false;File.AppendAllText(dir+"/progress.txt",(now-started).ToString("F2")+" node="+node+" "+s.name+" feet="+transform.position+" grounded="+mover.IsGrounded+" camera="+cam.transform.position+"\n");}
                Look((s.ride?lift.Cabin.position+new Vector3(2.25f,1.15f,0):s.look)-cam.transform.position);
                if(s.ride)
                {
                    if(!actionInvoked&&now-pauseStart>2)
                    {
                        var focus=GetComponent<ConveyorPlayerInteraction>().Focus;
                        if(focus&&focus.Action==FarmAction.LiftToggle&&!DarkFantasy.EventFocus.PlayerActionLocks.Blocks(GetComponent<ConveyorPlayerInteraction>())&&SkeletonBody.AllowsBodyInput(GetComponent<ConveyorPlayerInteraction>())){focus.Use();actionInvoked=true;File.AppendAllText(dir+"/progress.txt",(now-started).ToString("F2")+" normal focused Use action invoked; focus="+focus.name+"\n");}
                        else if(now-pauseStart>7){Finish(false,"Cannot aim actual lift lever; focus="+(focus?focus.name:"none"));return;}
                    }
                    if(!ridePressed&&(lift.IsMoving||!lift.AtUpper)){ridePressed=true;rideStart=now;File.AppendAllText(dir+"/progress.txt",(now-started).ToString("F2")+" lift movement confirmed\n");}
                    if(now-pauseStart>25){Finish(false,"Lift did not finish actual ride");return;}
                    if(ridePressed&&!lift.IsMoving&&!lift.AtUpper&&Mathf.Abs(transform.position.y+26)<.5f){Next();return;}
                    return;
                }
                if(now-pauseStart>=s.pause){Next();return;}
            }
            else
            {
                if(distance<best-.12f){best=distance;lastAdvance=now;}
                if(now-lastAdvance>8){var hits=Physics.OverlapSphere(transform.position+Vector3.up,.85f,~0,QueryTriggerInteraction.Ignore);Finish(false,"BLOCKED node="+node+" "+s.name+" goal="+s.point+" feet="+transform.position+" gaze="+CurrentLook().eulerAngles+" body="+transform.eulerAngles+" mouse="+mouse+" walking="+walking+" nearby="+string.Join(";",hits.Select(h=>h.name).Distinct()));return;}
                var gaze=CurrentLook();float yaw=Quaternion.LookRotation(flat).eulerAngles.y;float angle=Mathf.Abs(Mathf.DeltaAngle(gaze.eulerAngles.y,yaw));walking=angle<25&&Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y,yaw))<15;
                Look(flat.normalized*6+Vector3.down*.15f);
            }
            if(now-started>1000)Finish(false,"Safety timeout");
        }
        Quaternion CurrentLook()=>mover.Autopilot?scriptedLook:body&&body.Controls?body.SkullLook:mover.RecoveryViewRotation;
        void Look(Vector3 direction){var wanted=Quaternion.LookRotation(direction);scriptedLook=Quaternion.RotateTowards(scriptedLook,wanted,75*Mathf.Min(Time.unscaledDeltaTime,.15f));mover.SetEventFocusLook(scriptedLook);}

        void Next(){node++;pauseStart=-1;best=9999;lastAdvance=Time.realtimeSinceStartup;mouse=Vector2.zero;}
        IEnumerator Capture()
        {
            while(running)
            {
                yield return new WaitForEndOfFrame();if(!running)break;float t=Time.realtimeSinceStartup-started;
                if((mode=="video"||mode=="smoke")&&t>=nextVideo){ScreenCapture.CaptureScreenshot(dir+"/frames/"+frame.ToString("D6")+".png");File.AppendAllText(dir+"/frames.csv",frame+","+t.ToString("F6",System.Globalization.CultureInfo.InvariantCulture)+"\n");frame++;nextVideo=t+.05f;}
                bool paused=node<route.Count&&route[node].pause>0&&pauseStart>=0&&Time.realtimeSinceStartup-pauseStart>Mathf.Min(2.8f,route[node].pause-.35f)&&!pausedShot;
                if(travelled-lastKeyshot>=7||paused||shot==0){string name=shot.ToString("D3")+"-"+(node<route.Count?route[node].name:"end");ScreenCapture.CaptureScreenshot(dir+"/keyframes/"+name+".png");File.AppendAllText(dir+"/keyframes.txt",name+" t="+t+" feet="+transform.position+" camera="+cam.transform.position+"\n");shot++;lastKeyshot=travelled;if(paused)pausedShot=true;}
            }
        }
        void Finish(bool pass,string message)
        {
            if(!running)return;running=false;walking=false;mover.AutoMove=Vector2.zero;mover.AutoTurn=0;mover.Autopilot=false;mouse=Vector2.zero;InputSystem.onBeforeUpdate-=Input;InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());InputSystem.QueueDeltaStateEvent(Mouse.current.delta,Vector2.zero);
            File.WriteAllText(dir+"/result.txt",DateTime.UtcNow.ToString("O")+" PASS="+pass+" elapsed="+(Time.realtimeSinceStartup-started)+" travelled="+travelled+" node="+node+"/"+route.Count+"\n"+message);
            ScreenCapture.CaptureScreenshot(dir+"/final.png");double end=EditorApplication.timeSinceStartup+.7;EditorApplication.CallbackFunction done=null;done=()=>{if(EditorApplication.timeSinceStartup<end)return;EditorApplication.update-=done;EditorApplication.isPlaying=false;};EditorApplication.update+=done;
        }
        void OnDestroy(){InputSystem.onBeforeUpdate-=Input;if(Keyboard.current!=null)InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());}
    }
}
