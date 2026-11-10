using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Items;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    /// <summary>Fits the accepted three terrace plan into the live farmhouse and its existing lift.</summary>
    public static class BackyardTerracesPass
    {
        public const string RootName="Backyard | three terraces and feed routes";
        const string Architecture="Assets/Game/Art/FranksFarmArchitecture/";
        const string Bag="Assets/AssetReview/q_fantasy-props-megakit/FBX_Exports/Bag.fbx";
        const string Report="output/house-night/backyard-terraces.txt";
        const float Upper=6, Middle=2.5f, Lower=-1.4f, RouteHalf=1.48f;
        // World Y includes the approved +6 m farmhouse rise. The lift cabin remains at its existing y=0.
        static readonly Vector3[] RouteAnchors={
            new Vector3(0,6,19.55f),new Vector3(0,6,23.3f),new Vector3(-11.5f,5.8f,24.8f),
            new Vector3(-21.5f,4.82f,28.3f),new Vector3(-25.5f,4.17f,34.7f),
            new Vector3(-17.4f,3.45f,38.5f),new Vector3(-8.2f,2.65f,41.6f),
            new Vector3(-3.8f,2.5f,44.3f),new Vector3(2.5f,2.5f,49.5f),new Vector3(3,2.5f,54.4f),
            new Vector3(3.15f,1.73f,61.5f),new Vector3(3.4f,.91f,69),new Vector3(4.75f,.05f,76.9f),
            new Vector3(10.3f,-.68f,81.8f),new Vector3(17.2f,-1.35f,83),new Vector3(25,-1.4f,82.7f),
            new Vector3(28.5f,-1.37f,85.8f),new Vector3(24.5f,-1.03f,89.0f),
            new Vector3(16.5f,-.45f,88.6f),new Vector3(11.8f,-.08f,84.85f),
            new Vector3(7.3f,0,83.9f),new Vector3(1.3f,0,83.55f),new Vector3(0,0,84.12f),new Vector3(0,0,85.25f)
        };
        static readonly Vector3[] OrchardService={
            new Vector3(25,Lower,82.7f),new Vector3(31.15f,Lower,79),new Vector3(31.15f,Lower,70),
            new Vector3(31.15f,Lower,56),new Vector3(30.7f,Lower,45),
            new Vector3(27,Lower,40.2f),new Vector3(19,Lower,39.3f),new Vector3(14.1f,Lower,39.1f)
        };

        [MenuItem("Dark Fantasy/Franks Conveyor/Install Three Backyard Terraces")]
        public static void Apply()
        {
            FenceSceneMigration.RequireLegacyScene();
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=FranksConveyorBuilder.ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Save FranksConveyor in idle Edit Mode first.");
            var roots=scene.GetRootGameObjects();
            if(roots.Any(g=>g.name==RootName))throw new InvalidOperationException("Backyard terraces already installed.");
            var all=roots.SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToArray();
            Transform Find(string n)=>all.Single(t=>t.name==n);
            var terrain=Find(TerrainRemodelPass.RootName);
            var mf=terrain.Find("Relief | Continuous authoritative terrain").GetComponent<MeshFilter>();
            var ground=mf.GetComponent<MeshCollider>();
            if(!ground || !ground.enabled || ground.sharedMesh!=mf.sharedMesh || !ground.transform.localToWorldMatrix.Equals(Matrix4x4.identity))
                throw new InvalidOperationException("Expected current shared world-space terrain and collider.");
            var farm=Find("04 | Spacious surface farm");
            var freight=Find("12 | Far yard freight house and approach");
            var landscape=Find("01 | Cliff and forest approach");
            var decoration=Find("14 | Worn earth vegetation and wind");
            var correction=Find(EnvironmentRouteCorrectionPass.RootName);
            Find(EnvironmentRouteFinishPass.RootName); // Existing physical exterior closures must be present.
            var meadow=terrain.Find("Ground cover | continuous meadow");
            if(!meadow)throw new InvalidOperationException("Missing terrain meadow.");
            var guards=correction.GetComponentsInChildren<Transform>().Where(t=>
                t.name=="Rear descent | ground-following handrails" || t.name=="Rear route | pavers fitted to slope").ToArray();
            if(guards.Length!=2)throw new InvalidOperationException("Existing rear approach layout differs.");
            var lift=Find("Rune freight lift").GetComponent<RuneFreightLift>();
            var liftData=new SerializedObject(lift);
            var upper=liftData.FindProperty("upper").vector3Value;
            var lower=liftData.FindProperty("lower").vector3Value;
            if(Mathf.Abs(upper.y)>.06f || Mathf.Abs(upper.z-89.5f)>.15f)
                throw new InvalidOperationException("The freight lift upper endpoint differs from the yard route contract.");
            var poses=new[]{"Wayfinding destination | first forest bend","Distant castle and long bridge | 2D backdrop",
                "Front door | locked at night","Moving room","Call lift from yard","Call lift from pier",
                "East wall | keyed cliff cap","West wall | keyed cliff cap"}
                .Select(n=>new Pose(Find(n))).ToArray();
            var stone=Required<Material>(Architecture+"Weathered_limestone.mat");
            var wood=Required<Material>(Architecture+"Old_oak.mat");
            var roof=Required<Material>(Architecture+"Slate_tiles.mat");
            var bag=Required<GameObject>(Bag);
            var old=mf.sharedMesh;
            Physics.SyncTransforms();
            if(Mathf.Abs(Floor(ground,0,19.6f)-Upper)>.06f || Mathf.Abs(Floor(ground,7.7f,85.2f))>.07f)
                throw new InvalidOperationException("The rear threshold or lift approach does not match the saved terrain.");
            var targets=ReadMoves(ground,farm,freight,landscape,decoration);
            var route=Smooth(RouteAnchors);
            var orchard=Smooth(OrchardService);
            string run="Assets/Game/Art/TerrainRemodel/BackyardTerraces_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            Directory.CreateDirectory(run);AssetDatabase.Refresh();
            if(!EditorSceneManager.SaveScene(scene,run+"/Before.unity",true))throw new IOException("Backup failed.");
            Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Fit three backyard terraces");
            try
            {
                var root=Zone(null,RootName);
                var stonework=Zone(root,"01 | Winding descent and middle pen access");
                var feed=Zone(root,"02 | Upper feed store and guarded sack chute");
                var garden=Zone(root,"03 | Lower garden and freight approach");
                ReplaceTerrain(mf,ground,route,run);
                foreach(var t in guards){Undo.RecordObject(t.gameObject,"Retire prior straight descent");t.gameObject.SetActive(false);}
                foreach(Transform t in freight)
                    if(t.name=="Worn yard paving" && t.position.z<84)
                        foreach(var r in t.GetComponentsInChildren<Renderer>()){Undo.RecordObject(r,"Retire old paving");r.enabled=false;}
                int moved=MoveGrounded(ground,targets);
                int chunks=MoveMeadow(ground,meadow,route,orchard,run);
                PathStone(stonework,ground,route,stone,RouteHalf,run+"/WindingStone.asset");
                PathStone(stonework,ground,new[]{new Vector3(-6.08f,Middle,44.4f),new Vector3(-6.08f,Middle,78.8f)},
                    stone,.88f,run+"/MiddlePenWalk.asset");
                PathStone(garden,ground,orchard,stone,.90f,run+"/OrchardService.asset");
                Rails(stonework,ground,route,wood);
                BuildFeed(feed,ground,stone,wood,roof,bag);
                SetChuteFriction(feed,run+"/SackChuteSliding.asset");
                var stats=CheckRoute(ground,route);
                foreach(var p in poses)if(!p.Matches())throw new InvalidOperationException("Protected transform changed: "+p.target.name);
                liftData.Update();
                if(liftData.FindProperty("upper").vector3Value!=upper || liftData.FindProperty("lower").vector3Value!=lower)
                    throw new InvalidOperationException("Freight lift endpoints changed.");
                AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);
                Directory.CreateDirectory(Path.GetDirectoryName(Report));
                File.WriteAllLines(Report,new[]{
                    $"Terrace support samples: upper {Floor(ground,7,25):F2}, livestock {Floor(ground,-19,60):F2}, lower {Floor(ground,22,66):F2}; freight fixed {upper:F2}.",
                    $"Winding path {stats.length:F1}m. MeshCollider sample grade max {stats.grade:P1}, shaft intentionally open.",
                    $"Regrounded {moved} existing direct surface objects / {chunks} meadow meshes. Existing three sheep pens and farm interaction components retained.",
                    "Physical feed sacks use existing HeldItem carry/throw, with an item-width gravity chute and catch shelf. Existing feed/pump/brush quest actions are unchanged.",
                    "Static native samples and protected pose checks do not substitute for actual Player movement or a physical sack test."
                });
                Undo.CollapseUndoOperations(undo);
                Debug.Log("[DarkFantasy] Three backyard terraces and physical feed props ready to review and save.");
            }
            catch {Undo.RevertAllDownToGroup(undo);throw;}
        }

        [MenuItem("Dark Fantasy/Franks Conveyor/Key Upper Feed Guard Into Cliff Rim")]
        public static void FixUpperGuardRim()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=FranksConveyorBuilder.ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Save FranksConveyor in idle Edit Mode first.");
            var root=scene.GetRootGameObjects().Single(g=>g.name==RootName && g.activeSelf);
            var guard=root.GetComponentsInChildren<BoxCollider>().Where(c=>c.name=="High ledge masonry and slot guard" && c.enabled)
                .OrderByDescending(c=>c.transform.position.x).First();
            var t=guard.transform;
            if(Vector3.Dot(t.forward,Vector3.right)<.999f || !t.parent.localToWorldMatrix.Equals(Matrix4x4.identity))
                throw new InvalidOperationException("Upper guard frame changed.");
            float existing=t.position.x+t.localScale.z*.5f;
            float wanted=TerrainRemodelPass.HillCoastTopX(t.position.z)+.16f;
            float delta=wanted-existing;
            if(delta<.015f)return;
            if(delta>1.65f)throw new InvalidOperationException("Unexpected guard endpoint; inspect before extending.");
            Undo.RecordObject(t,"Extend eastern feed guard to actual cliff rim");
            t.position+=Vector3.right*(delta*.5f);
            t.localScale+=Vector3.forward*delta;
            Physics.SyncTransforms();
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[DarkFantasy] Upper feed guard eastern endpoint keyed into cliff at x={wanted:F2}; chute untouched.");
        }

        [MenuItem("Dark Fantasy/Franks Conveyor/Finish Installed Backyard Surface and Pen Edges")]
        public static void FinishInstalledYardClutter()
        {
            FenceSceneMigration.RequireLegacyScene();
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=FranksConveyorBuilder.ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Save FranksConveyor in idle Edit Mode first.");
            Transform Root(string n)=>scene.GetRootGameObjects().Single(g=>g.name==n && g.activeSelf).transform;
            var terrace=Root(RootName);
            const string marker="04 | Open pen rails and retired legacy floor overlays";
            if(terrace.Find(marker))return;
            var ground=Root(TerrainRemodelPass.RootName).Find("Relief | Continuous authoritative terrain").GetComponent<MeshCollider>();
            var farm=Root("04 | Spacious surface farm");
            var overnight=Root(OvernightEnvironmentPass.RootName);
            var names=new HashSet<string>{"Relief | Yard south","Relief | Yard central route","Relief | Yard far landing"};
            var overlays=overnight.Cast<Transform>().Where(t=>names.Contains(t.name)).ToArray();
            var near=farm.Cast<Transform>().Where(t=>t.name=="Pen side" && Mathf.Abs(t.position.x+8)<.1f)
                .Select(t=>t.GetComponent<BoxCollider>()).ToArray();
            if(overlays.Length!=names.Count || !names.SetEquals(overlays.Select(t=>t.name)) ||
                overlays.Any(t=>!t.TryGetComponent<MeshCollider>(out var c) || !c.enabled) ||
                near.Length!=3 || near.Any(c=>!c || !c.enabled))
                throw new InvalidOperationException($"Unexpected prior yard layout: active floor overlays={overlays.Length}, active near pen sides={near.Count(c=>c && c.enabled)}.");
            var wood=Required<Material>(Architecture+"Old_oak.mat");
            Physics.SyncTransforms();
            var edges=near.Select(c=>c.bounds).ToArray();
            Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Retire old yard floor overlays and open pen views");
            try
            {
                var rails=Zone(terrace,marker);
                int visual=0,collision=0;
                void Retire(Transform t)
                {
                    foreach(var r in t.GetComponents<Renderer>())
                        if(r.enabled){Undo.RecordObject(r,"Hide obsolete yard geometry");r.enabled=false;visual++;}
                    foreach(var c in t.GetComponents<Collider>())
                        if(c.enabled && !c.isTrigger){Undo.RecordObject(c,"Retire obsolete yard collision");c.enabled=false;collision++;}
                }
                foreach(var t in overlays)Retire(t);
                for(int i=0;i<near.Length;i++)
                {
                    var b=edges[i];
                    var x=b.center.x;float from=b.min.z,to=b.max.z;
                    var pen=Zone(rails,"Open service-side pen fence "+(i+1));
                    int sections=Mathf.CeilToInt((to-from)/2.04f);
                    for(int j=0;j<=sections;j++)
                    {
                        float z=Mathf.Lerp(from,to,j/(float)sections),y=Floor(ground,x,z);
                        Block(pen,"Weathered fence post",new Vector3(x,y+.52f,z),new Vector3(.18f,1.10f,.18f),Quaternion.identity,wood,true);
                        if(j==sections)continue;
                        float zz=Mathf.Lerp(from,to,(j+1)/(float)sections),yy=Floor(ground,x,zz);
                        foreach(float height in new[]{.32f,.82f})
                            Beam(pen,"Open pen rail",new Vector3(x,y+height,z),new Vector3(x,yy+height,zz),.135f,.15f,wood,true);
                    }
                    Retire(near[i].transform);
                }
                Physics.SyncTransforms();
                EditorSceneManager.MarkSceneDirty(scene);
                Directory.CreateDirectory(Path.GetDirectoryName(Report));
                File.AppendAllText(Report,Environment.NewLine+$"Visual correction: retired {visual} stale/opaque renderers and {collision} matching colliders; installed 3 open grounded livestock fronts. No animals, quest actions, terrace mesh or lift pose changed. Recheck Play capture and routes."+Environment.NewLine);
                Undo.CollapseUndoOperations(undo);
            }
            catch {Undo.RevertAllDownToGroup(undo);throw;}
        }

        [MenuItem("Dark Fantasy/Franks Conveyor/Correct Installed Garden Clearance and Chute Friction")]
        public static void FixGardenAndSack()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=FranksConveyorBuilder.ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Save FranksConveyor in idle Edit Mode first.");
            Transform Root(string n)=>scene.GetRootGameObjects().Single(g=>g.name==n && g.activeSelf).transform;
            var terrace=Root(RootName);
            const string marker="05 | Garden aisle clearance and sack slide contact";
            if(terrace.Find(marker))return;
            var terrain=Root(TerrainRemodelPass.RootName);
            var ground=terrain.Find("Relief | Continuous authoritative terrain").GetComponent<MeshCollider>();
            var meadow=terrain.Find("Ground cover | continuous meadow");
            var old=terrace.GetComponentsInChildren<MeshRenderer>().Single(r=>r.name=="OrchardService" && r.enabled);
            var route=Smooth(OrchardService);
            string run="Assets/Game/Art/TerrainRemodel/BackyardContact_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            Directory.CreateDirectory(run);AssetDatabase.Refresh();
            if(!EditorSceneManager.SaveScene(scene,run+"/Before.unity",true))throw new IOException("Backup failed.");
            Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Move orchard aisle off cliff parapet and restore sack slide");
            try
            {
                var group=Zone(terrace,marker);
                PathStone(group,ground,route,old.sharedMaterial,.90f,run+"/OrchardService.asset");
                Undo.RecordObject(old,"Retire previous orchard aisle visual");old.enabled=false;
                int chunks=ClearGardenAisle(meadow,route,run);
                SetChuteFriction(terrace,run+"/SackChuteSliding.asset");
                Physics.SyncTransforms();
                AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);
                File.AppendAllText(Report,Environment.NewLine+$"Contact correction: orchard aisle moved inward; cleared {chunks} local grass chunks. Only three chute surfaces received a lower-friction material. Rerun actual controller and sack proof."+Environment.NewLine);
                Undo.CollapseUndoOperations(undo);
            }
            catch {Undo.RevertAllDownToGroup(undo);throw;}
        }

        [MenuItem("Dark Fantasy/Franks Conveyor/Clear Barrels From Installed Receiving Aisle")]
        public static void ClearGardenReceivingBarrels()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=FranksConveyorBuilder.ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Save FranksConveyor in idle Edit Mode first.");
            Transform Root(string n)=>scene.GetRootGameObjects().Single(g=>g.name==n && g.activeSelf).transform;
            var terrace=Root(RootName);
            const string marker="06 | Apple barrels clear of receiving aisle";
            if(terrace.Find(marker))return;
            var ground=Root(TerrainRemodelPass.RootName).Find("Relief | Continuous authoritative terrain").GetComponent<MeshCollider>();
            var farm=Root("04 | Spacious surface farm");
            var pieces=new List<(Transform t,Vector3 next)>();
            foreach(float x in new[]{15f,17f,19f,21f,23f})
            {
                foreach(string name in new[]{"Barrel_Apples","Barrel_Apples collision"})
                {
                    var t=farm.Cast<Transform>().Single(o=>o.name==name && Mathf.Abs(o.position.x-x)<.14f && Mathf.Abs(o.position.z-39)<.14f);
                    var p=t.position;float z=p.z+8.9f;
                    pieces.Add((t,new Vector3(p.x,p.y+Floor(ground,p.x,z)-Floor(ground,p.x,p.z),z)));
                }
            }
            Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Reground existing apple barrels off receiving aisle");
            try
            {
                Zone(terrace,marker);
                foreach(var (t,next) in pieces)
                {
                    Undo.RecordObject(t,"Keep barrel visual and collider together off aisle");
                    t.position=next;PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                }
                Physics.SyncTransforms();EditorSceneManager.MarkSceneDirty(scene);
                File.AppendAllText(Report,Environment.NewLine+"Receiving aisle: five apple barrels and their original collision pairs moved together to the lower storage row at z≈47.9. Rerun the same Play route."+Environment.NewLine);
                Undo.CollapseUndoOperations(undo);
            }
            catch {Undo.RevertAllDownToGroup(undo);throw;}
        }

        static int ClearGardenAisle(Transform meadow,Vector3[] route,string run)
        {
            int changed=0;
            foreach(var filter in meadow.GetComponentsInChildren<MeshFilter>())
            {
                var b=filter.GetComponent<MeshRenderer>().bounds;
                if(b.min.x>33 || b.max.x<12 || b.min.z>85 || b.max.z<37)continue;
                var old=filter.sharedMesh;
                var vv=old.vertices;
                if(vv.Length%5!=0)throw new InvalidOperationException("Unexpected meadow encoding.");
                var removed=new HashSet<int>();
                for(int i=0;i<vv.Length;i+=5)
                {
                    var p=filter.transform.TransformPoint((vv[i]+vv[i+1])*.5f);
                    if(Nearest(route,p.x,p.z).distance<.89f)removed.Add(i/5);
                }
                if(removed.Count==0)continue;
                Mesh copy=null;
                for(int s=0;s<old.subMeshCount;s++)
                {
                    var tris=old.GetTriangles(s);var result=new List<int>(tris.Length);
                    for(int i=0;i<tris.Length;i+=3)
                        if(!removed.Contains(tris[i]/5))result.AddRange(new[]{tris[i],tris[i+1],tris[i+2]});
                    if(result.Count==tris.Length)continue;
                    if(!copy)copy=Object.Instantiate(old);
                    copy.SetTriangles(result,s,false);
                }
                if(!copy)continue;
                AssetDatabase.CreateAsset(copy,run+"/Meadow_"+changed+".asset");changed++;
                Undo.RecordObject(filter,"Clear grass only under updated orchard stone");
                filter.sharedMesh=copy;
            }
            return changed;
        }
        static void SetChuteFriction(Transform root,string path)
        {
            var surfaces=root.GetComponentsInChildren<BoxCollider>()
                .Where(c=>c.name=="Closed-bottom gravity chute" || c.name=="Sack chute sideboard").ToArray();
            if(surfaces.Length!=3 || surfaces.Any(c=>!c.enabled))
                throw new InvalidOperationException("Expected exactly one chute base and two active sides.");
            var slide=new PhysicsMaterial("Smooth worn feed chute") {
                staticFriction=.065f,dynamicFriction=.075f,bounciness=0,
                frictionCombine=PhysicsMaterialCombine.Minimum,bounceCombine=PhysicsMaterialCombine.Minimum
            };
            AssetDatabase.CreateAsset(slide,path);
            foreach(var c in surfaces){Undo.RecordObject(c,"Smooth sack contact surfaces");c.sharedMaterial=slide;}
        }

        // Editor-only proof uses the exact smoothed design line used to build the terrain and pavers.
        internal static Vector3[] ProofRoute()=>Smooth(RouteAnchors);
        internal static Vector3[] ProofOrchardRoute()=>Smooth(OrchardService);

        static Vector3[] Smooth(Vector3[] input)
        {
            var points=input.ToList();
            for(int pass=0;pass<2;pass++)
            {
                var next=new List<Vector3>{points[0]};
                for(int i=0;i+1<points.Count;i++)
                {next.Add(Vector3.Lerp(points[i],points[i+1],.25f));next.Add(Vector3.Lerp(points[i],points[i+1],.75f));}
                next.Add(points[points.Count-1]);points=next;
            }
            return points.ToArray();
        }
        static (float distance,float y) Nearest(IReadOnlyList<Vector3> route,float x,float z)
        {
            var p=new Vector2(x,z);float best=float.PositiveInfinity,y=0;
            for(int i=1;i<route.Count;i++)
            {
                var a=route[i-1];var b=route[i];var q=new Vector2(a.x,a.z);var d=new Vector2(b.x-a.x,b.z-a.z);
                if(d.sqrMagnitude<.000001f)continue;
                float t=Mathf.Clamp01(Vector2.Dot(p-q,d)/d.sqrMagnitude),s=(p-(q+d*t)).sqrMagnitude;
                if(s>=best)continue;
                best=s;y=Mathf.Lerp(a.y,b.y,t);
            }
            return (Mathf.Sqrt(best),y);
        }
        static float S(float a,float b,float p)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,p));
        static float Grade(float x,float z,float old,Vector3[] route)
        {
            if(z<=19.6f || z>=95)return old;
            float farm=Mathf.Lerp(Upper,Middle,S(27,42,z));
            farm=Mathf.Lerp(farm,Lower,S(5.8f,11.3f,x)*S(28,36.5f,z));
            var (d,y)=Nearest(route,x,z);
            farm=Mathf.Lerp(farm,y,1-S(RouteHalf+.20f,RouteHalf+2.25f,d));
            // Preserve the original threshold and the exact lift shaft/landing apron, without capping the hole.
            float lift= S(81.9f,84.2f,z)*(1-S(7.8f,10.4f,Mathf.Abs(x)));
            farm=Mathf.Lerp(farm,old,lift);
            farm=Mathf.Lerp(old,farm,S(19.6f,22.2f,z)*(1-S(91.5f,95,z)));
            return farm;
        }
        static void ReplaceTerrain(MeshFilter mf,MeshCollider ground,Vector3[] route,string run)
        {
            var m=Object.Instantiate(mf.sharedMesh);
            m.name="Continuous terrain | fitted three backyard terraces";
            var vv=m.vertices;var road=m.uv;var foot=m.uv2;
            var top=new HashSet<int>(m.GetTriangles(0));
            foreach(int i in top)
            {
                var p=vv[i];if(p.z<=19.6f || p.z>=95)continue;
                vv[i].y=Grade(p.x,p.z,p.y,route);
                if(p.z>20 && p.z<84)foot[i].y=Mathf.Lerp(foot[i].y,-1.1f,S(20,22,p.z)*(1-S(81,84,p.z)));
            }
            m.vertices=vv;m.uv=road;m.uv2=foot;m.RecalculateNormals();m.RecalculateBounds();
            AssetDatabase.CreateAsset(m,run+"/ContinuousTerrain.asset");
            Undo.RecordObject(mf,"Replace terrace relief");Undo.RecordObject(ground,"Keep authoritative floor collision");
            mf.sharedMesh=m;ground.sharedMesh=null;ground.sharedMesh=m;Physics.SyncTransforms();
        }

        readonly struct Move
        {
            public readonly Transform t;
            public readonly float y,z;
            public Move(Transform t,float y,float z){this.t=t;this.y=y;this.z=z;}
        }
        static List<Move> ReadMoves(MeshCollider ground,Transform farm,Transform freight,Transform landscape,Transform decoration)
        {
            var moves=new List<Move>();
            foreach(var scope in new[]{farm,freight,landscape,decoration})
            foreach(Transform t in scope.Cast<Transform>().SelectMany(t=>
                t.name=="Farm livestock | static pig and hen review"?t.Cast<Transform>():new[]{t}))
            {
                if(!t.gameObject.activeSelf || TerrainRemodelPass.IsOldTerrain(t))continue;
                var p=t.position;
                if(p.z<22 || p.z>94.7f || p.y< -9 || p.y>9)continue;
                bool parapet=t.name=="Cliff parapet" || t.name=="Parapet coping" || t.name=="East cliff parapet";
                if(scope==freight && !parapet)continue;
                if(scope==farm && p.z>=84 && t.name.Contains("ПРИЁМКА"))continue;
                if(scope==landscape && (t.name=="North boundary" || t.name=="West boundary"))continue;
                if(!TryFloor(ground,p.x,p.z,out float y))continue;
                bool shore=t.name=="East cliff parapet" || t.name=="Cliff parapet" || t.name=="Parapet coping";
                if(shore)y=t.name=="East cliff parapet"?p.y-.55f:0;
                bool awning=scope==farm && p.z>=31.5f && p.z<=35.1f &&
                    (t.name.Contains("Awning") || t.name=="Service awning" || t.name.Contains("Stall_Cart") || t.name.StartsWith("Crate_Wooden"));
                moves.Add(new Move(t,y,p.z+(awning?10:0)));
            }
            return moves;
        }
        static int MoveGrounded(MeshCollider ground,List<Move> moves)
        {
            int n=0;
            foreach(var item in moves)
            {
                var p=item.t.position;
                if(!TryFloor(ground,p.x,item.z,out float y))continue;
                if(Mathf.Abs(y-item.y)<.0001f && Mathf.Abs(item.z-p.z)<.0001f)continue;
                Undo.RecordObject(item.t,"Reground surface prop on terrace");
                float delta=y-item.y;
                item.t.position=new Vector3(p.x,p.y+delta,item.z);
                PrefabUtility.RecordPrefabInstancePropertyModifications(item.t);
                if(item.t.TryGetComponent<VegetationWind>(out var wind))
                {
                    var so=new SerializedObject(wind);
                    so.FindProperty("anchor").vector3Value+=new Vector3(0,delta,item.z-p.z);
                    so.ApplyModifiedProperties();
                }
                n++;
            }
            Physics.SyncTransforms();return n;
        }
        static int MoveMeadow(MeshCollider ground,Transform root,Vector3[] route,Vector3[] orchard,string run)
        {
            int n=0;
            foreach(var f in root.GetComponentsInChildren<MeshFilter>())
            {
                var b=f.GetComponent<MeshRenderer>().bounds;
                if(b.max.z<19.6f || b.min.z>95)continue;
                var src=f.sharedMesh;var vv=src.vertices;var uv=src.uv;
                if(vv.Length%5!=0 || uv.Length!=vv.Length)throw new InvalidOperationException("Unexpected grass mesh.");
                var remove=new HashSet<int>();bool changed=false;
                for(int i=0;i<vv.Length;i+=5)
                {
                    var p=f.transform.TransformPoint((vv[i]+vv[i+1])*.5f);
                    if(p.z<19.6f || p.z>=95 || !TryFloor(ground,p.x,p.z,out float y))continue;
                    if(Nearest(route,p.x,p.z).distance<RouteHalf || Nearest(orchard,p.x,p.z).distance<.90f ||
                        (p.z>20 && p.z<29 && p.x>8 && p.x<17))
                    {remove.Add(i/5);changed=true;continue;}
                    float newY=y+.006f,dy=newY-uv[i].x;if(Mathf.Abs(dy)<.0001f)continue;
                    var local=f.transform.InverseTransformVector(Vector3.up*dy);
                    for(int j=i;j<i+5;j++){vv[j]+=local;uv[j].x=newY;}
                    changed=true;
                }
                if(!changed)continue;
                var m=Object.Instantiate(src);m.vertices=vv;m.uv=uv;
                for(int s=0;s<m.subMeshCount;s++)
                {
                    var tris=m.GetTriangles(s);var keep=new List<int>(tris.Length);
                    for(int i=0;i<tris.Length;i+=3)if(!remove.Contains(tris[i]/5))keep.AddRange(new[]{tris[i],tris[i+1],tris[i+2]});
                    m.SetTriangles(keep,s,false);
                }
                m.RecalculateBounds();var expanded=m.bounds;expanded.Expand(.6f);m.bounds=expanded;
                AssetDatabase.CreateAsset(m,run+"/Meadow_"+n+".asset");n++;
                Undo.RecordObject(f,"Reground terrace grass");f.sharedMesh=m;
            }
            return n;
        }

        static List<(Vector3 p,Vector3 right)> Samples(IReadOnlyList<Vector3> line,float step)
        {
            var cumulative=new float[line.Count];
            for(int i=1;i<line.Count;i++)cumulative[i]=cumulative[i-1]+Vector2.Distance(XZ(line[i-1]),XZ(line[i]));
            var length=cumulative[cumulative.Length-1];var list=new List<(Vector3,Vector3)>();
            Vector3 Point(float d)
            {
                d=Mathf.Clamp(d,0,length);
                int i=1;while(i<cumulative.Length-1 && cumulative[i]<d)i++;
                return Vector3.Lerp(line[i-1],line[i],Mathf.InverseLerp(cumulative[i-1],cumulative[i],d));
            }
            for(int i=0,count=Mathf.CeilToInt(length/step);i<=count;i++)
            {
                float d=i*length/count;var p=Point(d);var f=Point(d+.2f)-Point(d-.2f);f.y=0;
                list.Add((p,Vector3.Cross(Vector3.up,f.normalized)));
            }
            return list;
        }
        static Vector2 XZ(Vector3 p)=>new Vector2(p.x,p.z);
        static void PathStone(Transform root,MeshCollider ground,IReadOnlyList<Vector3> line,Material stone,float half,string path)
        {
            var samples=Samples(line,.53f);var vv=new List<Vector3>();var uv=new List<Vector2>();var tris=new List<int>();
            int Add(Vector3 p)
            {
                int i=vv.Count;vv.Add(new Vector3(p.x,Floor(ground,p.x,p.z)+.021f,p.z));uv.Add(XZ(p)*.56f);return i;
            }
            for(int i=0;i+1<samples.Count;i++)
            {
                var a=samples[i];var b=samples[i+1];var f=(b.p-a.p)*.028f;
                for(int col=0;col<4;col++)
                {
                    float lo=Mathf.Lerp(-half,half,col/4f)+.023f,hi=Mathf.Lerp(-half,half,(col+1)/4f)-.023f;
                    int c0=Add(a.p+a.right*lo+f),c1=Add(a.p+a.right*hi+f),c2=Add(b.p+b.right*lo-f),c3=Add(b.p+b.right*hi-f);
                    tris.AddRange(new[]{c0,c2,c1,c1,c2,c3});
                }
            }
            var mesh=new Mesh{name="Terrace stone setts"};
            mesh.SetVertices(vv);mesh.SetUVs(0,uv);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh,path);
            var t=Zone(root,Path.GetFileNameWithoutExtension(path));t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=stone;
        }
        static void Rails(Transform group,MeshCollider ground,Vector3[] route,Material wood)
        {
            var rail=Zone(group,"Oak rails at exposed banks");
            var samples=Samples(route,1.65f);
            foreach(float side in new[]{-1f,1f})
            for(int i=0;i+1<samples.Count;i++)
            {
                var a=samples[i];var b=samples[i+1];
                // Keep door and service branch junctions open; retain railing only beside a drop.
                if(a.p.z<23 || (a.p.x<0 && a.p.z>39 && a.p.z<51) || (a.p.z>82 && a.p.x<11))continue;
                var pa=a.p+a.right*(side*1.65f);var pb=b.p+b.right*(side*1.65f);
                var outer=a.p+a.right*(side*2.75f);
                if(!TryFloor(ground,pa.x,pa.z,out float ga) || !TryFloor(ground,pb.x,pb.z,out float gb))continue;
                if(TryFloor(ground,outer.x,outer.z,out var edge) && a.p.y-edge<.56f)continue;
                pa.y=ga+.92f;pb.y=gb+.92f;
                Block(rail,"Oak rail post",pa-Vector3.up*.42f,new Vector3(.15f,.98f,.15f),Quaternion.identity,wood,true);
                Beam(rail,"Oak handrail",pa,pb,.13f,.14f,wood,true);
            }
        }

        static void BuildFeed(Transform group,MeshCollider ground,Material stone,Material wood,Material roof,GameObject bag)
        {
            const float x=14.1f;
            var y=Floor(ground,x,25.0f);
            if(Mathf.Abs(y-Upper)>.15f)throw new InvalidOperationException("Upper feed store must be level.");
            Block(group,"Feed store | limestone plinth",new Vector3(11.8f,y+.075f,24.8f),new Vector3(6.9f,.15f,3.5f),Quaternion.identity,stone,true);
            foreach(float px in new[]{8.55f,15.05f})
            foreach(float z in new[]{23.15f,26.25f})
                Block(group,"Feed store | oak post",new Vector3(px,y+1.40f,z),new Vector3(.27f,2.75f,.27f),Quaternion.identity,wood,true);
            Block(group,"Feed store | slate lean-to",new Vector3(11.8f,y+2.78f,24.75f),new Vector3(7.15f,.18f,3.94f),
                Quaternion.Euler(8,0,0),roof,false);
            Block(group,"Feed store | work shelf",new Vector3(10.15f,y+.51f,25.25f),new Vector3(2.0f,1.02f,.81f),Quaternion.identity,wood,true);
            CarrySack(group,bag,wood,new Vector3(9.75f,y+1.02f,25.24f),-21);
            CarrySack(group,bag,wood,new Vector3(10.49f,y+1.02f,25.18f),15);

            // Vertical shortcut from the feed deck to the orchard side, screened against player passage.
            var lip=Zone(group,"Sack chute | narrow opening and guard");
            float startZ=28.05f, endZ=38.72f;
            var start=new Vector3(x,y+.26f,startZ);
            var end=new Vector3(x,Lower+.23f,endZ);
            Block(lip,"Feed lip | item presentation shelf",new Vector3(x,y+.15f,27.44f),new Vector3(.66f,.18f,1.53f),Quaternion.identity,wood,true);
            Beam(lip,"Closed-bottom gravity chute",start,end,.62f,.17f,wood,true);
            foreach(float side in new[]{-1f,1f})
                Beam(lip,"Sack chute sideboard",start+new Vector3(side*.32f,.17f,0),end+new Vector3(side*.32f,.17f,0),.09f,.37f,wood,true);
            float guardZ=27.42f;
            Block(lip,"Item-only slot | low sill",new Vector3(x,y+.13f,guardZ),new Vector3(.64f,.22f,.18f),Quaternion.identity,wood,true);
            Block(lip,"Item-only slot | high guard",new Vector3(x,y+1.42f,guardZ),new Vector3(.67f,1.23f,.26f),Quaternion.identity,wood,true);
            // Join the slot to solid guarding over the upper ledge; no player-size opening beside it.
            foreach(var span in new[]{(a:7.1f,b:x-.32f),(a:x+.32f,b:TerrainRemodelPass.HillCoastTopX(guardZ)+.16f)})
            {
                var a=new Vector3(span.a,y+1.04f,guardZ);var b=new Vector3(span.b,y+1.04f,guardZ);
                Beam(lip,"High ledge masonry and slot guard",a,b,.64f,2.16f,stone,true);
            }
            var receive=Zone(group,"Lower feed receiving bay");
            Block(receive,"Receiving bay | stone foundation",new Vector3(x,Lower+.06f,39.18f),new Vector3(2.8f,.12f,2.22f),Quaternion.identity,stone,true);
            Block(receive,"Receiving bay | sack backstop",new Vector3(x,Lower+.26f,40.05f),new Vector3(1.44f,.46f,.21f),Quaternion.identity,wood,true);
        }
        static void CarrySack(Transform group,GameObject asset,Material fallback,Vector3 point,float yaw)
        {
            var t=Zone(group,"Мешок с кормом | переносимый");
            t.SetPositionAndRotation(point,Quaternion.Euler(0,yaw,0));
            var go=(GameObject)PrefabUtility.InstantiatePrefab(asset,t);
            Undo.RegisterCreatedObjectUndo(go,"Create physical feed sack visual");
            var rr=go.GetComponentsInChildren<Renderer>();
            if(rr.Length==0)throw new InvalidOperationException("Bag model has no renderer.");
            Bounds B(){var b=rr[0].bounds;foreach(var r in rr)b.Encapsulate(r.bounds);return b;}
            go.transform.localScale*=.37f/Mathf.Max(.001f,B().size.y);
            var bounds=B();
            go.transform.position+=point-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
            foreach(var r in rr)
            {
                var mats=r.sharedMaterials;
                for(int i=0;i<mats.Length;i++)
                {
                    var original=mats[i];
                    mats[i]=original?AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/FranksConveyor/Prop_"+original.name.Replace('/','_')+".mat"):null;
                    if(!mats[i])mats[i]=fallback;
                }
                r.sharedMaterials=mats;
            }
            foreach(var c in go.GetComponentsInChildren<Collider>())Object.DestroyImmediate(c);
            var box=Undo.AddComponent<BoxCollider>(t.gameObject);box.center=new Vector3(0,.185f,0);
            box.size=new Vector3(Mathf.Clamp(bounds.size.x,.18f,.39f),.37f,Mathf.Clamp(bounds.size.z,.16f,.39f));
            var rb=Undo.AddComponent<Rigidbody>(t.gameObject);rb.mass=1.6f;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            var grip=Zone(t,"Grip | tied sack top");grip.localPosition=new Vector3(0,.335f,0);
            var item=Undo.AddComponent<HeldItem>(t.gameObject);
            var so=new SerializedObject(item);so.FindProperty("displayName").stringValue="Мешок с кормом";
            so.FindProperty("grip").objectReferenceValue=grip;so.ApplyModifiedProperties();
        }

        static (float length,float grade) CheckRoute(MeshCollider ground,Vector3[] route)
        {
            var samples=Samples(route,.40f);float length=0,max=0,prev=0;
            for(int i=0;i<samples.Count;i++)
            {
                var p=samples[i].p;float floor=Floor(ground,p.x,p.z);
                if(i>0)
                {
                    float step=Vector2.Distance(XZ(p),XZ(samples[i-1].p));length+=step;
                    if(step>.001f)max=Mathf.Max(max,Mathf.Abs(floor-prev)/step);
                }
                if(Mathf.Abs(floor-p.y)>.31f)throw new InvalidOperationException($"Actual route disagrees with terrace grade at {p:F2}: {floor:F2}.");
                prev=floor;
            }
            if(max>.19f)throw new InvalidOperationException($"A route segment exceeds the 19% native collision guard ({max:P1}).");
            if(TryFloor(ground,0,90,out _))throw new InvalidOperationException("Lift shaft was unexpectedly capped.");
            return (length,max);
        }
        static bool TryFloor(MeshCollider ground,float x,float z,out float y)
        {
            bool ok=ground.Raycast(new Ray(new Vector3(x,23,z),Vector3.down),out var hit,41);
            y=hit.point.y;return ok && hit.normal.y>.23f;
        }
        static float Floor(MeshCollider ground,float x,float z)
        {if(TryFloor(ground,x,z,out var y))return y;throw new InvalidOperationException($"No terrain floor at ({x:F2}, {z:F2}).");}
        static void Beam(Transform group,string name,Vector3 a,Vector3 b,float width,float h,Material m,bool collision)
        {
            var d=b-a;Block(group,name,(a+b)*.5f,new Vector3(width,h,d.magnitude+.06f),Quaternion.LookRotation(d),m,collision);
        }
        static void Block(Transform group,string name,Vector3 p,Vector3 size,Quaternion q,Material m,bool collision)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name=name;go.transform.SetParent(group,false);go.transform.SetPositionAndRotation(p,q);go.transform.localScale=size;
            go.GetComponent<MeshRenderer>().sharedMaterial=m;
            if(!collision)Object.DestroyImmediate(go.GetComponent<BoxCollider>());
            Undo.RegisterCreatedObjectUndo(go,"Construct backyard scene prop");
        }
        static Transform Zone(Transform parent,string name)
        {
            var go=new GameObject(name);go.transform.SetParent(parent,false);
            Undo.RegisterCreatedObjectUndo(go,"Organize backyard terrace");return go.transform;
        }
        static T Required<T>(string path) where T:Object=>AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing "+path);
        readonly struct Pose
        {
            public readonly Transform target;readonly Transform parent;readonly Vector3 p,lp,s;readonly Quaternion r,lr;
            public Pose(Transform t){target=t;parent=t.parent;p=t.position;lp=t.localPosition;s=t.localScale;r=t.rotation;lr=t.localRotation;}
            public bool Matches()=>target && target.parent==parent && target.position.Equals(p) && target.localPosition.Equals(lp) &&
                target.localScale.Equals(s) && target.rotation.Equals(r) && target.localRotation.Equals(lr);
        }
    }
}
