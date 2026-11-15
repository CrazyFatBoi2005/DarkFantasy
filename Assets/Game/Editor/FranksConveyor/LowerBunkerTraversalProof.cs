using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Locomotion;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    /// <summary>Explicit fresh Play collision proof for the saved bunker. Runtime-only; does not save.</summary>
    [InitializeOnLoad]
    public static class LowerBunkerTraversalProof
    {
        const string Folder="output/franks-lower-bunker";
        public const string Request=Folder+"/traverse.request";
        public const string Report=Folder+"/traverse.txt";
        const string Key="DarkFantasy.LowerBunkerTraversalProof.Active";
        static readonly List<string> Log=new List<string>();
        static int phase;
        static double phaseStarted;
        static PlayerBodyMover mover;
        static CharacterController capsule;
        static RuneFreightLift lift;
        static bool originalMover,originalCapsule,rideStarted;
        static Vector3 originalPosition,bottom;
        static Quaternion originalRotation;

        static LowerBunkerTraversalProof()
        {
            EditorApplication.update+=Tick;
            EditorApplication.playModeStateChanged+=State;
        }
        [MenuItem("Dark Fantasy/Franks Conveyor/Run Lower Bunker Capsule Proof")]
        public static void Queue()
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Request,"Explicit lower bunker Play request.");
        }
        static void State(PlayModeStateChange change)
        {
            if(!SessionState.GetBool(Key,false))return;
            if(change==PlayModeStateChange.EnteredPlayMode){phase=0;phaseStarted=EditorApplication.timeSinceStartup;}
            if(change==PlayModeStateChange.ExitingPlayMode)Finish(false,"Play stopped before route proof completed.",false);
        }

        static void Tick()
        {
            if(EditorApplication.isCompiling || EditorApplication.isUpdating)return;
            if(!EditorApplication.isPlayingOrWillChangePlaymode && File.Exists(Request))
            {
                File.Delete(Request);
                var scene=SceneManager.GetActiveScene();
                if(scene.path!=FranksConveyorBuilder.ScenePath || scene.isDirty ||
                    !scene.GetRootGameObjects().Any(g=>g.name==LowerBunkerPass.RootName && g.activeSelf))
                {
                    File.WriteAllText(Report,"NOT RUN: active saved FranksConveyor with installed bunker required.");
                    return;
                }
                ResetState();
                SessionState.SetBool(Key,true);
                File.WriteAllText(Report,"STARTING fresh Play at "+DateTime.UtcNow.ToString("O"));
                EditorApplication.isPlaying=true;
                return;
            }
            if(!EditorApplication.isPlaying || !SessionState.GetBool(Key,false))return;
            try
            {
                if(phase==0)
                {
                    if(phaseStarted==0)phaseStarted=EditorApplication.timeSinceStartup;
                    if(Time.fixedTime<.40f)
                    {
                        if(EditorApplication.timeSinceStartup-phaseStarted>15)Finish(false,"Fresh Play physics did not advance.");
                        return;
                    }
                    BeginRide();
                    phase=1;phaseStarted=EditorApplication.timeSinceStartup;
                    return;
                }
                if(phase!=1)return;
                if(EditorApplication.timeSinceStartup-phaseStarted>20){Finish(false,"Freight lift did not reach the lower stop in real Play frames.");return;}
                if(lift.IsMoving || Vector3.Distance(lift.Cabin.position,bottom)>.055f)return;
                phase=2;
                float shift=Vector3.Distance(capsule.transform.position,lift.Cabin.position);
                Log.Add($"{(rideStarted?"Actual live lower lift ride":"Cabin was already parked at lower stop")}: cabin={lift.Cabin.position:F3}, capsule={capsule.transform.position:F3}, offset={shift:F3}m.");
                if(shift>.36f){Finish(false,"Existing cabin did not deliver the actual controller to the lower stop.");return;}
                Physics.SyncTransforms();
                RunRoute();
            }
            catch(Exception e){Finish(false,e.ToString());}
        }

        static void BeginRide()
        {
            var scene=SceneManager.GetActiveScene();
            var roots=scene.GetRootGameObjects();
            var p=roots.Single(r=>r.name=="Player");
            var bunker=roots.Single(r=>r.name==LowerBunkerPass.RootName);
            bottom=bunker.transform.position;
            capsule=p.GetComponent<CharacterController>();
            mover=p.GetComponent<PlayerBodyMover>();
            lift=roots.SelectMany(r=>r.GetComponentsInChildren<RuneFreightLift>(true)).Single();
            if(!capsule || !capsule.enabled || !mover || !lift || !lift.Cabin)
                throw new InvalidOperationException("Actual player, freight cabin and controller required.");
            originalPosition=p.transform.position;originalRotation=p.transform.rotation;
            originalMover=mover.enabled;originalCapsule=capsule.enabled;
            mover.enabled=false;
            capsule.enabled=false;
            p.transform.position=lift.Cabin.position+Vector3.up*.115f;
            capsule.enabled=true;Physics.SyncTransforms();capsule.Move(Vector3.down*.18f);
            rideStarted=Vector3.Distance(lift.Cabin.position,bottom)>.06f;
            if(rideStarted && !lift.Request(false))throw new InvalidOperationException("Existing cabin rejected the lower ride.");
            Log.Add("Fresh Play with the actual Watcher CharacterController. 0.045m scripted collision steps, not keyboard or network role testing.");
            Log.Add($"Controller radius={capsule.radius:F3} height={capsule.height:F3} step={capsule.stepOffset:F3}; no controller parameters changed.");
        }

        static void RunRoute()
        {
            var segments=new[]{
                new Segment("Cabin across the open lower gate to north junction",0,
                    V(0,0,0),V(0,0,3.65f),V(0,0,6.62f),V(0,0,7.62f)),
                new Segment("Northern blind bypass and east elbow",0,
                    V(0,0,7.62f),V(29.96f,0,7.62f),V(30,0,9.12f),V(30,0,18.83f)),
                new Segment("East rest room entry and return",0,
                    V(30,0,18.83f),V(34.15f,0,18.83f),V(34.25f,0,22.35f),
                    V(34.15f,0,18.83f),V(30,0,18.83f)),
                new Segment("Diagonal from the rest room entrance past the quoit stand",0,
                    V(30,0,18.83f),V(34.65f,0,20.45f),V(35.15f,0,18.83f),V(30,0,18.83f)),
                new Segment("East dry storage entry and return",0,
                    V(30,0,18.83f),V(30,0,31.58f),V(34.05f,0,31.58f),V(34.20f,0,34.15f),
                    V(34.05f,0,31.58f),V(30,0,31.58f)),
                new Segment("East bypass to south work deck",0,
                    V(30,0,31.58f),V(30,0,43.82f),V(28.25f,0,44.75f),V(18,0,44.75f),V(-5.48f,0,44.75f)),
                new Segment("South deck lateral entry to stair toe",.155f,
                    V(-5.48f,0,44.75f),V(-5.48f,0,50.85f),V(-8.27f,.155f,50.86f)),
                new Segment("Actual raised stair and booth door",3.55f,
                    V(-8.27f,.155f,50.86f),V(-8.27f,3.55f,44.22f),V(-8.27f,3.55f,43.02f),V(-10.65f,3.55f,40.75f))
            };
            bool all=true;
            foreach(var s in segments)
            {
                if(!all){Log.Add(s.name+": NOT RUN (continuous route failed before this segment).");continue;}
                all=Walk(s);
            }
            Finish(all,all?"Continuous capsule route, side rooms and raised booth verified.":"Continuous lower bunker route blocked; see first failed segment.");
        }

        readonly struct Segment
        {
            public readonly string name;
            public readonly float targetY;
            public readonly Vector3[] points;
            public Segment(string n,float y,params Vector3[] p){name=n;targetY=y;points=p;}
        }
        static bool Walk(Segment segment)
        {
            float worst=0;int samples=0,grounded=0;
            Vector3 where=default,failed=default;
            bool blocked=false;
            for(int i=1;i<segment.points.Length&&!blocked;i++)
            {
                var a=segment.points[i-1];var b=segment.points[i];
                float distance=Vector2.Distance(new Vector2(a.x,a.z),new Vector2(b.x,b.z));
                int count=Mathf.Max(1,Mathf.CeilToInt(distance/.045f));
                for(int j=1;j<=count;j++)
                {
                    var next=bottom+Vector3.Lerp(a,b,j/(float)count);
                    var p=capsule.transform.position;
                    var flags=capsule.Move(V(next.x-p.x,-.058f,next.z-p.z));
                    p=capsule.transform.position;samples++;
                    if(capsule.isGrounded || (flags&CollisionFlags.Below)!=0)grounded++;
                    float error=new Vector2(next.x-p.x,next.z-p.z).magnitude;
                    if(error>worst){worst=error;where=next;}
                    if(error>.46f || p.y<bottom.y-.58f){failed=next;blocked=true;break;}
                }
            }
            var end=capsule.transform.position;
            float yError=Mathf.Abs(end.y-(bottom.y+segment.targetY));
            var target=bottom+segment.points[segment.points.Length-1];
            float finalXZ=new Vector2(end.x-target.x,end.z-target.z).magnitude;
            bool pass=!blocked && finalXZ<.12f && yError<.235f && grounded>=samples*.72f;
            Log.Add($"{segment.name}: {(pass?"PASS":"FAIL")} steps={samples} grounded={grounded} finalXZ={finalXZ:F3}m maxXZ={worst:F3}m at {where:F2}; y-error={yError:F3}m; end={end:F3}.");
            if(!pass)
            {
                var blockers=Physics.OverlapCapsule(end+Vector3.up*.23f,end+Vector3.up*1.5f,.73f,~0,QueryTriggerInteraction.Ignore)
                    .Where(c=>c!=capsule && !c.transform.IsChildOf(capsule.transform))
                    .Select(c=>c.name).Distinct().Take(20);
                Log.Add($"  First blocked target {failed:F2}; actual nearby colliders: {string.Join(", ",blockers)}.");
            }
            return pass;
        }
        static void Finish(bool ok,string reason,bool stop=true)
        {
            SessionState.SetBool(Key,false);
            Directory.CreateDirectory(Folder);
            Log.Insert(0,DateTime.UtcNow.ToString("O")+" "+(ok?"PASS":"FAIL")+" "+reason);
            File.WriteAllLines(Report,Log);
            if(capsule)
            {
                capsule.enabled=false;
                capsule.transform.SetPositionAndRotation(originalPosition,originalRotation);
                capsule.enabled=originalCapsule;
            }
            if(mover)mover.enabled=originalMover;
            if(stop && EditorApplication.isPlaying)EditorApplication.isPlaying=false;
            ResetState();
        }
        static void ResetState(){phase=0;phaseStarted=0;Log.Clear();capsule=null;mover=null;lift=null;rideStarted=false;}
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
    }
}
