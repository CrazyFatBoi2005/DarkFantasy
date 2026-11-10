using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    /// <summary>Explicit fresh Play proof against the actual saved scene. Never saves runtime mutations.</summary>
    [InitializeOnLoad]
    public static class BackyardTerracesProof
    {
        const string Folder="output/house-night";
        public const string Request=Folder+"/backyard-proof.request";
        public const string Report=Folder+"/backyard-proof.txt";
        const string Active="DarkFantasy.BackyardTerracesProof.Active";
        static readonly List<string> Rows=new List<string>();
        static int phase;
        static double editorStarted,releaseTime;
        static Rigidbody sack;
        static Collider sackShape,receiver;
        static bool houseWalk,downWalk,upWalk,serviceWalk;
        static float stableTime,priorFixed,furthest,lowest;

        static BackyardTerracesProof()
        {
            EditorApplication.update+=Tick;
            EditorApplication.playModeStateChanged+=OnPlayChange;
        }

        [MenuItem("Dark Fantasy/Franks Conveyor/Run Backyard Terrace Play Proof")]
        public static void RequestFromMenu()
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Request,"Explicit editor menu request.");
        }

        static void OnPlayChange(PlayModeStateChange state)
        {
            if(!SessionState.GetBool(Active,false))return;
            if(state==PlayModeStateChange.EnteredPlayMode)
            { phase=0;editorStarted=EditorApplication.timeSinceStartup; }
            else if(state==PlayModeStateChange.ExitingPlayMode)
                Finish(false,"Play stopped before backyard proof completed.",false);
        }

        static void Tick()
        {
            if(EditorApplication.isCompiling || EditorApplication.isUpdating)return;
            if(!EditorApplication.isPlayingOrWillChangePlaymode && File.Exists(Request))
            {
                File.Delete(Request);
                var scene=SceneManager.GetActiveScene();
                if(scene.path!=FranksConveyorBuilder.ScenePath || scene.isDirty ||
                    !scene.GetRootGameObjects().Any(g=>g.name==BackyardTerracesPass.RootName && g.activeSelf))
                {
                    File.WriteAllText(Report,"NOT RUN: saved, installed FranksConveyor in Edit Mode is required.");
                    return;
                }
                Rows.Clear();phase=0;editorStarted=EditorApplication.timeSinceStartup;
                SessionState.SetBool(Active,true);
                File.WriteAllText(Report,"STARTING fresh Play Mode at "+DateTime.UtcNow.ToString("O"));
                EditorApplication.isPlaying=true;
                return;
            }
            if(!EditorApplication.isPlaying || !SessionState.GetBool(Active,false))return;
            try
            {
                if(phase==0)
                {
                    if(editorStarted==0)editorStarted=EditorApplication.timeSinceStartup;
                    if(Time.fixedTime<3.0f)
                    {
                        if(EditorApplication.timeSinceStartup-editorStarted>15)Finish(false,"Fresh Play physics did not advance.");
                        return;
                    }
                    phase=1;
                    RunController();
                    StartSack();
                    phase=2;
                }
                else if(phase==2)UpdateSack();
            }
            catch(Exception ex){Finish(false,ex.ToString());}
        }

        static Vector3[] CurrentRoute(string method,Vector3[] fallback)
        {
            var type=typeof(BackyardTerracesProof).Assembly.GetType("DarkFantasy.EditorTools.BackyardRebuildR3Pass");
            if(type==null)return fallback;
            var rootName=(string)type.GetField("RootName").GetValue(null);
            if(!SceneManager.GetActiveScene().GetRootGameObjects().Any(g=>g.name==rootName&&g.activeSelf))return fallback;
            return (Vector3[])type.GetMethod(method).Invoke(null,null);
        }

        static void RunController()
        {
            Rows.Clear();
            Rows.Add("Actual Play CharacterController.Move with 0.05 m collision steps, then an actual existing HeldItem release under real fixed-step physics.");
            Rows.Add("Scripted walk; not a manual keyboard run. Sack staged at the chute lip, not a test of aiming or handoff inputs.");
            var scene=SceneManager.GetActiveScene();
            var player=scene.GetRootGameObjects().Single(g=>g.name=="Player");
            var controller=player.GetComponent<CharacterController>();
            var mover=player.GetComponent<PlayerBodyMover>();
            var terrain=scene.GetRootGameObjects().Single(g=>g.name==TerrainRemodelPass.RootName).GetComponentsInChildren<MeshCollider>()
                .Single(c=>c.name=="Relief | Continuous authoritative terrain");
            if(!controller || !controller.enabled || !mover || !terrain)throw new InvalidOperationException("Actual scene controller and terrain required: cc="+(bool)controller+" enabled="+(controller?controller.enabled:false)+" mover="+(bool)mover+" ground="+(bool)terrain);
            mover.enabled=false;
            var line=CurrentRoute("ProofRoute",BackyardTerracesPass.ProofRoute());
            var house=new[]{new Vector3(0,0,-5.6f),line[0]};
            Snap(controller,terrain,house[0]);
            houseWalk=Walk("Front entrance through house and out rear stairs",controller,terrain,house,Rows);
            if(!houseWalk)Snap(controller,terrain,line[0]);
            downWalk=Walk("Winding descent to freight apron",controller,terrain,line,Rows);
            if(!downWalk)Snap(controller,terrain,line[line.Length-1]);
            upWalk=Walk("Freight apron back to rear stairs",controller,terrain,line.Reverse().ToArray(),Rows);
            var service=CurrentRoute("ProofOrchardRoute",BackyardTerracesPass.ProofOrchardRoute());
            Snap(controller,terrain,service[0]);
            serviceWalk=Walk("Lower garden to sack receiving bay",controller,terrain,service,Rows);
            // Keep the pawn clear of the falling rigidbody and the lower backstop.
            Snap(controller,terrain,new Vector3(16.7f,0,41.1f));
        }

        static bool Walk(string label,CharacterController cc,MeshCollider terrain,IReadOnlyList<Vector3> line,List<string> rows)
        {
            float worst=0,vertical=0;int steps=0,grounded=0;
            Vector3 worstTarget=default,failedAt=default;bool aborted=false;
            for(int i=1;i<line.Count && !aborted;i++)
            {
                var a=line[i-1];var b=line[i];
                float distance=Vector2.Distance(new Vector2(a.x,a.z),new Vector2(b.x,b.z));
                int n=Mathf.Max(1,Mathf.CeilToInt(distance/.05f));
                for(int k=1;k<=n;k++)
                {
                    var next=Vector3.Lerp(a,b,k/(float)n);
                    var p=cc.transform.position;
                    var flags=cc.Move(new Vector3(next.x-p.x,-.07f,next.z-p.z));
                    p=cc.transform.position;steps++;
                    if((flags&CollisionFlags.Below)!=0 || cc.isGrounded)grounded++;
                    float e=Mathf.Sqrt((next.x-p.x)*(next.x-p.x)+(next.z-p.z)*(next.z-p.z));
                    if(e>worst){worst=e;worstTarget=next;}
                    if(Ground(terrain,next,out float y))vertical=Mathf.Max(vertical,Mathf.Abs(p.y-y));
                    if(e>.50f){aborted=true;failedAt=next;break;}
                }
            }
            bool pass=!aborted && worst<.25f && vertical<.72f && grounded>steps*.65f;
            var end=cc.transform.position;
            rows.Add($"{label}: {(pass?"PASS":"FAIL")} steps={steps} grounded={grounded}; maxXZ={worst:F3}m at {worstTarget:F2}; maxFloorDelta={vertical:F3}m; end={end:F2}.");
            if(aborted)
            {
                var touched=Physics.OverlapSphere(end+Vector3.up*.9f,.83f,~0,QueryTriggerInteraction.Ignore)
                    .Where(c=>c!=terrain && !c.transform.IsChildOf(cc.transform))
                    .Select(c=>c.name).Distinct().Take(14);
                rows.Add($"  Blocked near {failedAt:F2}; nearby collision candidates: {string.Join(", ",touched)}");
            }
            return pass;
        }

        static void Snap(CharacterController cc,MeshCollider terrain,Vector3 p)
        {
            if(!Ground(terrain,p,out float y))throw new InvalidOperationException("No floor at proof start "+p);
            cc.enabled=false;cc.transform.position=new Vector3(p.x,y+.13f,p.z);cc.enabled=true;
            Physics.SyncTransforms();
            cc.Move(Vector3.down*.24f);
        }

        static bool Ground(MeshCollider terrain,Vector3 p,out float y)
        {
            bool hit=terrain.Raycast(new Ray(new Vector3(p.x,23,p.z),Vector3.down),out var r,36);
            y=r.point.y;return hit;
        }

        static void StartSack()
        {
            var root=SceneManager.GetActiveScene().GetRootGameObjects().Single(g=>g.name==BackyardTerracesPass.RootName);
            var item=root.GetComponentsInChildren<HeldItem>().First(i=>i.DisplayName=="Мешок с кормом");
            var chute=root.GetComponentsInChildren<BoxCollider>().Single(c=>c.name=="Closed-bottom gravity chute");
            receiver=root.GetComponentsInChildren<BoxCollider>().Single(c=>c.name=="Receiving bay | stone foundation");
            sack=item.GetComponent<Rigidbody>();
            sackShape=item.GetComponent<BoxCollider>();
            if(!sack || !sackShape || !chute.enabled || !receiver.enabled)
                throw new InvalidOperationException("Existing sack, chute collider and receiving shelf required.");
            Vector3 lip=chute.transform.TransformPoint(new Vector3(0,.5f,-.43f));
            var socket=new GameObject("Runtime backyard proof socket");
            item.AttachTo(socket.transform);
            if(!item.IsHeld || !sack.isKinematic || sackShape.enabled)
                throw new InvalidOperationException("Existing HeldItem did not attach correctly.");
            Vector3 start=lip+Vector3.up*.135f;
            socket.transform.position+=start-item.transform.position;
            Physics.SyncTransforms();
            item.Release(Vector3.zero);
            UnityEngine.Object.Destroy(socket);
            Physics.SyncTransforms();
            if(item.IsHeld || sack.isKinematic || !sackShape.enabled || sack.linearVelocity.sqrMagnitude>.0001f)
                throw new InvalidOperationException("Existing HeldItem did not restore free physics from rest.");
            releaseTime=EditorApplication.timeSinceStartup;stableTime=0;priorFixed=Time.fixedTime;
            furthest=sack.position.z;lowest=sack.position.y;
            Rows.Add($"Sack released from rest at actual upper chute lip {sack.position:F3}; receiver top {receiver.bounds.max.y:F3}.");
            File.WriteAllLines(Report,Rows);
        }

        static void UpdateSack()
        {
            if(!sack || !receiver)throw new InvalidOperationException("Sack or receiver disappeared during Play.");
            if(Time.fixedTime<=priorFixed)return;
            float dt=Time.fixedTime-priorFixed;priorFixed=Time.fixedTime;
            var p=sack.position;var b=receiver.bounds;var shape=sackShape.bounds;
            furthest=Mathf.Max(furthest,p.z);lowest=Mathf.Min(lowest,p.y);
            bool onShelf=shape.center.x>b.min.x && shape.center.x<b.max.x &&
                shape.center.z>b.min.z && shape.center.z<b.max.z &&
                Mathf.Abs(shape.min.y-b.max.y)<.12f && sack.linearVelocity.magnitude<.38f;
            stableTime=onShelf?stableTime+dt:0;
            if(stableTime>=.38f)
            {
                Rows.Add($"Gravity sack: PASS settled on actual receiving shelf at {p:F3}, speed={sack.linearVelocity.magnitude:F3}m/s.");
                Finish(houseWalk && downWalk && upWalk && serviceWalk,"Finished controller and gravity checks.");
            }
            else if(p.y<b.min.y-1.2f || p.z>b.max.z+1.0f || EditorApplication.timeSinceStartup-releaseTime>23)
            {
                Rows.Add($"Gravity sack: FAIL receiver not reached or sack did not settle. End={p:F3}; maxZ={furthest:F3}; minY={lowest:F3}; speed={sack.linearVelocity.magnitude:F3}m/s.");
                Finish(false,"Backyard verification identified a physical failure.");
            }
        }

        static void Finish(bool pass,string reason,bool stop=true)
        {
            SessionState.SetBool(Active,false);
            Directory.CreateDirectory(Folder);
            Rows.Insert(0,DateTime.UtcNow.ToString("O")+" "+(pass?"PASS":"FAIL")+" "+reason);
            File.WriteAllLines(Report,Rows);
            if(stop && EditorApplication.isPlaying)EditorApplication.isPlaying=false;
        }
    }
}
