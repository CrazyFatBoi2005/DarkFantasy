using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class BackyardRebuildR3Pass
    {
        public const string RootName="Backyard R3 | compact livestock shelf and defined garden";
        const string Arch="Assets/Game/Art/FranksFarmArchitecture/";
        const string Output="output/house-night/backyard-r3.txt";
        const float Upper=6,Middle=2.5f,Lower=-1.4f,Half=1.43f;
        static readonly float[] PenLeft={-29,-16.2f,-3.4f};
        static readonly Vector3[] Anchors={
            V(0,6,19.55f),V(0,6,23.3f),V(-11.5f,5.8f,24.8f),V(-21.5f,4.82f,28.3f),
            V(-25.5f,4.17f,34.7f),V(-17.4f,3.45f,38.5f),V(-8.2f,2.60f,40.45f),V(-3.8f,2.5f,40.55f),
            V(4.65f,2.5f,40.65f),V(8.96f,2.50f,42.7f),V(9.12f,2.02f,47.1f),V(9.08f,1.42f,53),
            V(7.2f,.70f,59.6f),V(4.0f,-.03f,66),V(4.5f,-.73f,72.3f),V(8.6f,-1.28f,78),
            V(13.6f,-1.4f,81.35f),V(20,-1.4f,82.5f),V(25,-1.4f,82.7f),V(28.5f,-1.37f,85.8f),
            V(24.5f,-1.03f,89),V(16.5f,-.45f,88.6f),V(11.8f,-.08f,84.85f),
            V(7.3f,0,83.9f),V(1.3f,0,83.55f),V(0,0,84.12f),V(0,0,85.25f)
        };
        public static Vector3[] ProofRoute()=>Smooth(Anchors);
        public static Vector3[] ProofOrchardRoute()=>BackyardTerracesPass.ProofOrchardRoute();

        [MenuItem("Dark Fantasy/Franks Conveyor/Rebuild Backyard R3")]
        public static void Apply()
        {
            FenceSceneMigration.RequireLegacyScene();
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=FranksConveyorBuilder.ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Saved idle FranksConveyor is required.");
            var roots=scene.GetRootGameObjects();
            if(roots.Any(g=>g.name==RootName))return;
            Transform Root(string n)=>roots.Single(g=>g.name==n && g.activeSelf).transform;
            var terrain=Root(TerrainRemodelPass.RootName);
            var mf=terrain.Find("Relief | Continuous authoritative terrain").GetComponent<MeshFilter>();
            var ground=mf.GetComponent<MeshCollider>();
            if(!ground || ground.sharedMesh!=mf.sharedMesh || !mf.transform.localToWorldMatrix.Equals(Matrix4x4.identity))
                throw new InvalidOperationException("Expected the installed authoritative terrain.");
            var previous=Root(BackyardTerracesPass.RootName);
            var oldRoute=previous.Find("01 | Winding descent and middle pen access");
            var oldRails=previous.Find("04 | Open pen rails and retired legacy floor overlays");
            var feed=previous.Find("02 | Upper feed store and guarded sack chute");
            if(!oldRoute || !oldRails || !feed)throw new InvalidOperationException("Expected the saved terrace installation.");
            var farm=Root("04 | Spacious surface farm");var cliff=Root("01 | Cliff and forest approach");
            var far=Root("12 | Far yard freight house and approach");
            var decor=Root("14 | Worn earth vegetation and wind");
            var liftRoot=Root("07 | Rune freight room");
            var meadow=terrain.Find("Ground cover | continuous meadow");
            if(!meadow)throw new InvalidOperationException("Expected the authoritative meadow chunks.");
            var all=roots.SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToArray();
            Transform Named(string n)=>all.Single(t=>t.name==n);
            var poses=Root("02 | Compact house shell").GetComponentsInChildren<Transform>(true)
                .Concat(Root("Portal arrival | art pass").GetComponentsInChildren<Transform>(true))
                .Concat(liftRoot.GetComponentsInChildren<Transform>(true))
                .Concat(feed.GetComponentsInChildren<Transform>(true))
                .Concat(new[]{"Wayfinding destination | first forest bend","Distant castle and long bridge | 2D backdrop"}
                    .Select(Named)).Distinct().Select(t=>new Pose(t)).ToArray();
            var lift=liftRoot.GetComponentInChildren<RuneFreightLift>();
            var beforeLift=new SerializedObject(lift);
            var upper=beforeLift.FindProperty("upper").vector3Value;
            var lower=beforeLift.FindProperty("lower").vector3Value;
            Physics.SyncTransforms();
            if(Mathf.Abs(Floor(ground,0,19.6f)-Upper)>.07f ||
                Mathf.Abs(Floor(ground,14.1f,39.18f)-Lower)>.07f ||
                Mathf.Abs(Floor(ground,0,85.2f))>.07f)
                throw new InvalidOperationException("Rear threshold, receiver or freight landing differs from the approved current scene.");
            var route=ProofRoute();
            var moves=PlanMoves(ground,farm,cliff,decor).ToArray();
            var penMoves=moves.Count(m=>m.Pen>=0);
            if(penMoves<65 || moves.Count(m=>m.t.name=="Ordinary sheep")!=12)
                throw new InvalidOperationException("Unexpected original pen or livestock count.");
            var stone=Need(Arch+"Weathered_limestone.mat");var rock=Need(Arch+"Damp_foundation_stone.mat");
            var wood=Need(Arch+"Old_oak.mat");var iron=Need(Arch+"Black_iron.mat");
            string run="Assets/Game/Art/TerrainRemodel/BackyardR3_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            Directory.CreateDirectory(run);Directory.CreateDirectory(Path.GetDirectoryName(Output));AssetDatabase.Refresh();
            if(!EditorSceneManager.SaveScene(scene,run+"/Before.unity",true))throw new IOException("Backyard backup failed.");
            Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Rebuild backyard terrain before refitting reused farm pieces");
            try
            {
                var root=Zone(null,RootName);
                // Stage 1: finish and validate the new floor before moving objects.
                var yOld=InstallRelief(mf,ground,route,run);
                var metric=AuditRoute(ground,route);
                Retire(oldRoute);
                foreach(Transform t in oldRails)
                    if(t.name.StartsWith("Open service-side pen fence ",StringComparison.Ordinal))Retire(t);
                foreach(var t in cliff.Cast<Transform>().Concat(far.Cast<Transform>()))
                    if(t.position.z>=20 && (t.name=="East cliff parapet" || t.name=="Cliff parapet" || t.name=="Parapet coping"))
                        Retire(t);
                var paved=Zone(root,"01 | Winding lane and north livestock service aisle");
                StonePath(paved,ground,route,stone,Half,run+"/Winding.asset");
                var service=new[]{V(-28.5f,Middle,40.7f),V(-22.5f,Middle,40.7f),V(-15,Middle,40.7f),
                    V(-9,Middle,40.65f),V(-4,Middle,40.65f),V(3,Middle,40.65f)};
                StonePath(paved,ground,service,stone,.97f,run+"/PenService.asset",route);
                var edge=Zone(root,"02 | High stone perimeter and terraced banks");
                Perimeter(edge,ground,rock,stone,iron);
                InternalBanks(edge,ground,stone,route);
                RouteRails(paved,ground,route,wood);

                // Stage 2: move the original pens, their animals and actions as a set.
                int moved=0;
                foreach(var m in moves)if(ApplyMove(m,ground))moved++;
                var fronts=Zone(root,"03 | Reused pens with open service frontage");
                ReplaceFronts(fronts,farm,ground,wood);
                RebuildBeds(Zone(root,"04 | Garden soil follows the lower shelf"),farm,ground,run);
                int grass=RefreshMeadow(meadow,ground,route,service,run);
                Physics.SyncTransforms();
                if(poses.Any(p=>!p.Matches()))throw new InvalidOperationException("A protected house, portal, freight, feed or user transform changed.");
                beforeLift.Update();
                if(beforeLift.FindProperty("upper").vector3Value!=upper || beforeLift.FindProperty("lower").vector3Value!=lower)
                    throw new InvalidOperationException("Freight endpoints changed.");
                if(moves.Any(m=>m.Expected!=FarmAction.LiftDown &&
                    (!m.t.TryGetComponent<ConveyorInteraction>(out var a)||a.Action!=m.Expected)))
                    throw new InvalidOperationException("An original farm interaction changed.");
                AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);
                File.WriteAllLines(Output,new[]{
                    $"{DateTime.UtcNow:O} R3 installed; backup {run}/Before.unity.",
                    $"Relief changed {yOld} top vertices, old XZ topology and shaft retained. Route {metric.distance:F1} m, peak measured grade {metric.grade:P1}.",
                    $"Refit {moved} existing objects, {penMoves} identified pen/animal pieces and {grass} meadow chunks.",
                    "Three side-by-side pens at z43–56. Upper chute/receiver kept with the garden aisle. Existing action components, animals and freight endpoints preserved.",
                    "Retired the prior winding pavers/rails, previous near pen fronts and overlapping cliff parapets. Protected house/portal/feed/lift/user transforms exact.",
                    "Saved-scene geometry checks only. Native Play traversal, sack physics, animal containment and Game View review required."
                });
                Undo.CollapseUndoOperations(undo);
                Debug.Log("[DarkFantasy] R3 backyard ready for native review and save.");
            }
            catch{Undo.RevertAllDownToGroup(undo);throw;}
        }

        [MenuItem("Dark Fantasy/Franks Conveyor/Finish Installed Backyard R3")]
        public static void FinishR3()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=FranksConveyorBuilder.ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Saved idle FranksConveyor is required.");
            Transform Root(string n)=>scene.GetRootGameObjects().Single(g=>g.name==n && g.activeSelf).transform;
            var root=Root(RootName);
            const string marker="05 | Upper work lane and seated garden fixtures";
            if(root.Find(marker))return;
            var farm=Root("04 | Spacious surface farm");
            var cliff=Root("01 | Cliff and forest approach");
            var ground=Root(TerrainRemodelPass.RootName).Find("Relief | Continuous authoritative terrain").GetComponent<MeshCollider>();
            var awning=farm.Cast<Transform>().Single(t=>t.name=="Service awning" && t.gameObject.activeSelf);
            var posts=farm.Cast<Transform>().Where(t=>t.name=="Awning support" && t.gameObject.activeSelf).OrderBy(t=>t.position.x).ToArray();
            if(posts.Length!=2 || !awning.GetComponent<MeshRenderer>() || !ground.enabled)
                throw new InvalidOperationException("Expected the original awning, two posts and authoritative terrain.");
            var buttresses=cliff.Cast<Transform>().Where(t=>t.name=="Natural cliff buttress" && t.gameObject.activeInHierarchy)
                .Select(t=>(t,r:t.GetComponent<MeshRenderer>())).Where(p=>p.r && p.r.enabled &&
                    p.r.bounds.max.z>44 && p.r.bounds.min.z<82 && p.r.bounds.max.y>-1.6f).ToArray();
            if(buttresses.Length==0 || buttresses.Any(p=>p.t.GetComponentsInChildren<Collider>().Any(c=>c.enabled) ||
                    Vector3.Dot(p.t.up,Vector3.up)<.9999f))
                throw new InvalidOperationException("Unexpected coastal buttress layout or collision.");
            string run="Assets/Game/Art/TerrainRemodel/BackyardR3Finish_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            Directory.CreateDirectory(run);AssetDatabase.Refresh();
            if(!EditorSceneManager.SaveScene(scene,run+"/Before.unity",true))throw new IOException("Backyard finish backup failed.");
            Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Connect upper feed lane and seat garden fixtures");
            try
            {
                var finish=Zone(root,marker);
                var wood=posts[0].GetComponent<MeshRenderer>().sharedMaterial;
                var stone=Need(Arch+"Weathered_limestone.mat");
                // This visual-only branch joins the existing rear-door lane to the intact feed store.
                var workLane=Smooth(new[]{V(0,6,22.85f),V(2.15f,6,23.18f),V(5.45f,6,23.70f),V(7.62f,6,24.50f),V(8.42f,6,24.75f)});
                StonePath(finish,ground,workLane,stone,.84f,run+"/FeedWorkLane.asset",ProofRoute());
                // Reuse the same cliff meshes, preserving their footprint and their lower edge.
                foreach(var entry in buttresses)
                {
                    var t=entry.t;var b=entry.r.bounds;
                    float factor=(-1.63f-b.min.y)/b.size.y;
                    if(factor<=.5f || factor>=1f)throw new InvalidOperationException("Unexpected cliff height.");
                    Undo.RecordObject(t,"Bring historic rock tops below the garden floor");
                    var scale=t.localScale;t.localScale=V(scale.x,scale.y*factor,scale.z);
                    var p=t.position;t.position=V(p.x,b.min.y+(p.y-b.min.y)*factor,p.z);
                }
                // The relocated roof and posts had drifted apart. Seat both on a small lower work bay.
                Undo.RecordObject(awning,"Refit original service roof");
                const float x=20,z=45;
                awning.position=V(x,Floor(ground,x,z)+2.58f,z);
                awning.localScale=V(4.45f,.22f,3.25f);
                var n=awning.up;
                int count=0;
                foreach(float dz in new[]{-1.25f,1.25f})
                foreach(float dx in new[]{-1.83f,1.83f})
                {
                    var px=x+dx;var pz=z+dz;
                    var floor=Floor(ground,px,pz)-.05f;
                    var ceiling=awning.position.y-(n.x*dx+n.z*dz)/n.y-.095f;
                    var size=V(.24f,ceiling-floor,.24f);
                    var pose=V(px,(floor+ceiling)*.5f,pz);
                    if(count<posts.Length)
                    {
                        var post=posts[count];Undo.RecordObject(post,"Seat original awning support");
                        post.position=pose;post.localScale=size;post.rotation=Quaternion.identity;
                    }
                    else Block(finish,"Grounded rear awning support",pose,size,Quaternion.identity,wood,true);
                    count++;
                }
                AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);
                Directory.CreateDirectory(Path.GetDirectoryName(Output));
                File.AppendAllText(Output,$"\n{DateTime.UtcNow:O} Finished upper feed link and refit awning; lowered {buttresses.Length} legacy cliff crowns without changing bases. Backup {run}/Before.unity. Native visual and walk review required.\n");
                Undo.CollapseUndoOperations(undo);
            }
            catch {Undo.RevertAllDownToGroup(undo);throw;}
        }

        static int InstallRelief(MeshFilter filter,MeshCollider ground,Vector3[] route,string run)
        {
            var source=filter.sharedMesh;var mesh=Object.Instantiate(source);
            mesh.name="Continuous terrain | defined R3 backyard shelves";
            var vv=mesh.vertices;var uv=mesh.uv2;var priorNormals=mesh.normals;int n=0;
            var top=new HashSet<int>(mesh.GetTriangles(0));
            foreach(int i in top)
            {
                var p=vv[i];if(p.z<=19.6f || p.z>=84)continue;
                var distance=Near(route,p.x,p.z);
                float h=Mathf.Lerp(Upper,Middle,S(27.0f,40.1f,p.z));
                float east=S(7.05f,11.35f,p.x)*S(27.9f,36.8f,p.z);
                float lip=57.45f+.52f*Mathf.Sin(p.x*.255f)+.20f*Mathf.Cos(p.x*.51f);
                float south=S(lip,lip+7.0f,p.z);
                h=Mathf.Lerp(h,Lower,Mathf.Max(east,south));
                // Loose ground undulation is kept out of the actual pen deck,
                // bedding rows, preserved chute and measured walking ribbon.
                float fringe=(1-S(-30,-23,p.x))*S(21,25,p.z)*(1-S(38,41,p.z));
                h+=fringe*(.28f*Mathf.Sin(p.x*.24f+p.z*.34f)+.15f*Mathf.Sin(p.z*.48f));
                // Keep the physical feed chute's terrain support and lower receiver plate.
                float feed=1-S(2.9f,5.1f,Mathf.Abs(p.x-14.1f));
                feed*=S(21,24,p.z)*(1-S(40,43,p.z));
                h=Mathf.Lerp(h,p.y,feed);
                float side=(p.x>9.2f && p.z>48 && p.z<77)?2.45f:3.62f;
                h=Mathf.Lerp(h,distance.y,1-S(Half+.15f,side,distance.distance));
                float influence=S(19.6f,22.25f,p.z)*(1-S(81.4f,84,p.z));
                h=Mathf.Lerp(p.y,h,influence);
                if(Mathf.Abs(p.y-h)>.001f)n++;
                vv[i].y=h;
                if(uv.Length==vv.Length)uv[i].y=Mathf.Lerp(uv[i].y,-1.1f,influence);
            }
            mesh.vertices=vv;if(uv.Length==vv.Length)mesh.uv2=uv;
            mesh.RecalculateNormals();
            var normals=mesh.normals;
            if(priorNormals.Length==normals.Length)
            {
                for(int i=0;i<normals.Length;i++)if(vv[i].z<=19.5f || vv[i].z>=84.5f)normals[i]=priorNormals[i];
                mesh.normals=normals;
            }
            mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,run+"/ContinuousTerrain.asset");
            Undo.RecordObject(filter,"Set R3 visual terrain");Undo.RecordObject(ground,"Set matching R3 terrain collision");
            filter.sharedMesh=mesh;ground.sharedMesh=null;ground.sharedMesh=mesh;Physics.SyncTransforms();
            return n;
        }
        readonly struct Move
        {
            public readonly Transform t;public readonly Vector3 goal;
            public readonly float oldFloor,xScale;public readonly int Pen;public readonly FarmAction Expected;
            public Move(Transform t,Vector3 p,float oldY,float scale,int pen,FarmAction action)
            {this.t=t;goal=p;oldFloor=oldY;xScale=scale;Pen=pen;Expected=action;}
        }
        static IEnumerable<Move> PlanMoves(MeshCollider ground,Transform farm,Transform cliff,Transform decor)
        {
            var pens=new HashSet<string>{"Fence post","Fence rail","Pen side","Trough","Trough water","Ordinary sheep"};
            int tree=0;
            var orchard=new[]{V(22.4f,0,45.7f),V(26.3f,0,49.2f),V(-21.8f,0,68.2f),
                V(-26.4f,0,74.1f),V(-16.1f,0,72.2f),V(-11.8f,0,77.1f),V(-6.7f,0,70.3f)};
            foreach(var scope in new[]{farm,cliff,decor})
            foreach(var t in scope.Cast<Transform>().SelectMany(t=>t.name=="Farm livestock | static pig and hen review"?t.Cast<Transform>():new[]{t}))
            {
                if(!t.gameObject.activeInHierarchy || TerrainRemodelPass.IsOldTerrain(t))continue;
                var p=t.position;
                if(p.z<19.6f || p.z>=92 || p.y<-8 || p.y>10)continue;
                if(scope==cliff && (t.name=="East cliff parapet" || t.name=="North boundary" || t.name=="West boundary"))continue;
                if(!TryFloor(ground,p.x,p.z,out var y))continue;
                int pen=-1;float scale=1;
                var action=t.TryGetComponent<ConveyorInteraction>(out var a)?a.Action:FarmAction.LiftDown;
                if(scope==cliff && t.name=="CommonTree_2" && p.z>=42 && p.z<=80.4f && tree<orchard.Length)
                {
                    var destination=orchard[tree++];p.x=destination.x;p.z=destination.z;
                }
                if(scope==farm)
                {
                    int which=p.z>=76.9f?2:p.z>=59.9f?1:0;
                    if((pens.Contains(t.name) || t.parent.name=="Farm livestock | static pig and hen review") &&
                        p.z>=42.92f && p.z<=90.08f && p.x>=-29.1f && p.x<=-7.8f)
                    {
                        pen=which;
                        p.x=PenLeft[pen]+(p.x+29)*.50f;p.z-=17*pen;
                        if(t.name=="Fence rail")scale=.50f;
                    }
                    else if(action==FarmAction.Feed || action==FarmAction.Pump || action==FarmAction.Brush ||
                        t.name.StartsWith("Sign | КОРМ",StringComparison.Ordinal) || t.name=="Pump handle")
                    {
                        pen=action==FarmAction.Brush?2:action==FarmAction.Pump || t.name=="Pump handle"?1:0;
                        p.x=PenLeft[pen]+5.4f+(t.name=="Pump handle"?.35f:0);p.z=42.17f;
                    }
                }
                yield return new Move(t,p,y,scale,pen,action);
            }
        }
        static bool ApplyMove(Move m,MeshCollider floor)
        {
            var t=m.t;var before=t.position;
            if(!TryFloor(floor,m.goal.x,m.goal.z,out float y))throw new InvalidOperationException("Prop has no new terrace support: "+t.name);
            var target=new Vector3(m.goal.x,before.y+y-m.oldFloor,m.goal.z);
            if((target-before).sqrMagnitude<.000001f && m.xScale==1)return false;
            Undo.RecordObject(t,"Reground original backyard piece");
            t.position=target;
            if(m.xScale!=1){var s=t.localScale;s.x*=m.xScale;t.localScale=s;}
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            if(t.TryGetComponent<VegetationWind>(out var wind))
            {
                var data=new SerializedObject(wind);data.FindProperty("anchor").vector3Value+=target-before;data.ApplyModifiedProperties();
            }
            return true;
        }

        static void ReplaceFronts(Transform root,Transform farm,MeshCollider ground,Material wood)
        {
            var old=farm.Cast<Transform>().Where(t=>t.name=="Fence rail" && Mathf.Abs(t.position.z-43)<.11f).ToArray();
            if(old.Length!=6)throw new InvalidOperationException("Expected two original rails at each new pen frontage.");
            foreach(var t in old)Retire(t);
            // Existing posts remain, and former east sides retired in the prior pass receive new visible side rails.
            foreach(float left in PenLeft)
            {
                float right=left+10.5f;
                Rail(root,ground,V(left,0,43),V(right,0,43),wood,false);
                Rail(root,ground,V(right,0,43),V(right,0,56),wood);
            }
        }
        static void Rail(Transform root,MeshCollider ground,Vector3 a,Vector3 b,Material wood,bool posts=true)
        {
            int n=Mathf.CeilToInt(Vector2.Distance(XZ(a),XZ(b))/2.10f);
            for(int i=0;i<=n;i++)
            {
                var p=Vector3.Lerp(a,b,i/(float)n);p.y=Floor(ground,p.x,p.z);
                if(posts)Block(root,"Weathered pen post",p+Vector3.up*.55f,V(.15f,1.12f,.15f),Quaternion.identity,wood,true);
                if(i==n)continue;
                var q=Vector3.Lerp(a,b,(i+1f)/n);q.y=Floor(ground,q.x,q.z);
                foreach(float h in new[]{.28f,.78f})
                    Beam(root,"Open farm rail",p+Vector3.up*h,q+Vector3.up*h,.13f,.145f,wood,true);
            }
        }

        static void Perimeter(Transform root,MeshCollider ground,Material stone,Material cap,Material iron)
        {
            foreach(bool east in new[]{false,true})
            {
                float start=east?15.45f:5.8f;
                int n=Mathf.CeilToInt((97.25f-start)/2.75f);
                Vector3 At(float z)
                {
                    float x=east?TerrainRemodelPass.HillCoastTopX(z)-.77f:TerrainRemodelPass.HillWestX(z)+.73f;
                    return V(x,Floor(ground,x,z),z);
                }
                for(int i=0;i<n;i++)
                    FenceBay(root,At(Mathf.Lerp(start,97.25f,i/(float)n)),At(Mathf.Lerp(start,97.25f,(i+1f)/n)),
                        2.40f+.10f*Mathf.Sin(i*1.3f),stone,cap,iron);
            }
            float zEnd=97.25f,x0=TerrainRemodelPass.HillWestX(zEnd)+.73f,x1=TerrainRemodelPass.HillCoastTopX(zEnd)-.77f;
            int count=Mathf.CeilToInt((x1-x0)/2.85f);
            for(int i=0;i<count;i++)
            {
                float a=Mathf.Lerp(x0,x1,i/(float)count),b=Mathf.Lerp(x0,x1,(i+1f)/count);
                FenceBay(root,V(a,Floor(ground,a,zEnd),zEnd),V(b,Floor(ground,b,zEnd),zEnd),2.42f,stone,cap,iron);
            }
        }
        static void FenceBay(Transform root,Vector3 a,Vector3 b,float h,Material stone,Material cap,Material iron)
        {
            Beam(root,"Tall damp perimeter masonry",a+Vector3.up*(h*.5f-.20f),b+Vector3.up*(h*.5f-.20f),.78f,h+.21f,stone,true);
            Beam(root,"Uneven perimeter coping",a+Vector3.up*(h-.08f),b+Vector3.up*(h-.08f),.92f,.17f,cap,false);
            for(int i=1;i<4;i++)
            {
                var p=Vector3.Lerp(a,b,i*.25f)+Vector3.up*(h+.19f);
                Block(root,"Dark perimeter thorn",p,V(.072f,.57f,.073f),Quaternion.Euler(13*(i-2),0,18*(i-2)),iron,false);
            }
        }
        static void InternalBanks(Transform root,MeshCollider ground,Material stone,Vector3[] route)
        {
            // Irregular short buttresses expose the actual rising shelf between
            // segments instead of replacing the whole hillside with a wall.
            int i=0;
            for(float x=-28.8f;x<2.2f;x+=3.35f,i++)
            {
                float z=61.2f+.48f*Mathf.Sin(i*1.8f);
                var a=V(x,Floor(ground,x,z),z);
                var b=V(x+2.33f,Floor(ground,x+2.33f,z+.13f),z+.13f);
                Beam(root,"Short weathered shelf buttress",a+Vector3.up*.22f,b+Vector3.up*.22f,.56f,1.12f,stone,false);
            }
            for(float z=49.5f;z<71;z+=2.75f)
            {
                float x=11.07f+.14f*Mathf.Sin(z*.8f);
                float h=Floor(ground,x,z);
                if(h<Lower+.13f)continue;
                Beam(root,"Short garden edge support",V(x,h-.18f,z),V(x+.09f,Floor(ground,x+.09f,z+1.85f)-.18f,z+1.85f),.43f,.76f,stone,false);
            }
        }
        static void RebuildBeds(Transform root,Transform farm,MeshCollider ground,string run)
        {
            var beds=farm.Cast<Transform>().Where(t=>t.name=="Vegetable bed").ToArray();
            if(beds.Length!=4)throw new InvalidOperationException("Expected four existing cultivated beds.");
            for(int i=0;i<beds.Length;i++)
            {
                var old=beds[i];var center=old.position;
                var renderer=old.GetComponent<MeshRenderer>();
                var material=renderer.sharedMaterial;
                Retire(old);
                var vertices=new List<Vector3>();var uv=new List<Vector2>();var tris=new List<int>();
                int Add(float x,float z,float height)
                {
                    int k=vertices.Count;vertices.Add(V(x,Floor(ground,x,z)+height,z));uv.Add(new Vector2(x*.68f,z*.68f));return k;
                }
                for(int j=0;j<=24;j++)
                {
                    float z=center.z-11.97f+j*.9975f;
                    float half=1.33f+.06f*Mathf.Sin(z*.77f+i);
                    Add(center.x-half,z,.015f);Add(center.x-half+.16f,z,.125f);
                    Add(center.x,z,.17f);Add(center.x+half-.16f,z,.125f);Add(center.x+half,z,.015f);
                    if(j==0)continue;
                    for(int k=0;k<4;k++)
                    {
                        int a=(j-1)*5+k,b=a+1,c=j*5+k,d=c+1;
                        tris.AddRange(new[]{a,c,b,b,c,d});
                    }
                }
                var mesh=new Mesh{name="Draped cultivated soil "+(i+1)};
                mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh,run+"/CultivatedBed_"+i+".asset");
                var go=Zone(root,mesh.name).gameObject;
                go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=material;
                go.AddComponent<MeshCollider>().sharedMesh=mesh;
                foreach(var t in farm.Cast<Transform>().Where(t=>t.name=="Cabbage" && Mathf.Abs(t.position.x-center.x)<.10f))
                {
                    var p=t.position;float y=Floor(ground,p.x,p.z)+.46f;
                    Undo.RecordObject(t,"Rest existing crop on shaped bed");t.position=V(p.x,y,p.z);
                }
            }
        }
        static void RouteRails(Transform root,MeshCollider ground,Vector3[] route,Material wood)
        {
            var samples=Samples(route,2.05f);
            for(int i=0;i+1<samples.Count;i++)
            {
                var a=samples[i];var b=samples[i+1];
                if(a.p.z<24 || a.p.z>81 || a.p.z>39 && a.p.z<46)continue;
                foreach(float s in new[]{-1f,1f})
                {
                    var p=a.p+a.right*(s*1.65f);var q=b.p+b.right*(s*1.65f);
                    var edge=a.p+a.right*(s*2.7f);
                    if(!TryFloor(ground,p.x,p.z,out float y)||!TryFloor(ground,q.x,q.z,out float yy))continue;
                    if(TryFloor(ground,edge.x,edge.z,out var outer) && a.p.y-outer<.43f)continue;
                    p.y=y;q.y=yy;
                    Block(root,"Grounded winding rail post",p+Vector3.up*.47f,V(.14f,1.03f,.14f),Quaternion.identity,wood,true);
                    Beam(root,"Winding handrail",p+Vector3.up*.88f,q+Vector3.up*.88f,.13f,.14f,wood,true);
                }
            }
        }

        static int RefreshMeadow(Transform meadow,MeshCollider ground,Vector3[] route,Vector3[] service,string run)
        {
            int count=0;var orchard=ProofOrchardRoute();
            foreach(var mf in meadow.GetComponentsInChildren<MeshFilter>())
            {
                if(!mf.name.StartsWith("Meadow chunk ",StringComparison.Ordinal))continue;
                var b=mf.GetComponent<MeshRenderer>().bounds;
                if(b.max.z<19.6f || b.min.z>84)continue;
                var old=mf.sharedMesh;var v=old.vertices;var uv=old.uv;
                if(v.Length%5!=0 || uv.Length!=v.Length || old.subMeshCount!=1)
                    throw new InvalidOperationException("Unexpected meadow encoding.");
                var keep=new List<int>();var oldIndices=old.GetTriangles(0);
                for(int i=0;i<oldIndices.Length;i+=3)
                {
                    int k=oldIndices[i]/5*5;
                    float z=mf.transform.TransformPoint((v[k]+v[k+1])*.5f).z;
                    if(z<=19.6f || z>=84)keep.AddRange(new[]{oldIndices[i],oldIndices[i+1],oldIndices[i+2]});
                }
                for(int k=0;k<v.Length;k+=5)
                {
                    var p=mf.transform.TransformPoint((v[k]+v[k+1])*.5f);
                    if(p.z<=19.6f || p.z>=84 || !TryFloor(ground,p.x,p.z,out var y))continue;
                    if(Near(route,p.x,p.z).distance<Half || Near(service,p.x,p.z).distance<.97f ||
                        Near(orchard,p.x,p.z).distance<.90f ||
                        p.z>21 && p.z<29 && p.x>8 && p.x<17)continue;
                    float next=y+.006f,delta=next-uv[k].x;
                    var shift=mf.transform.InverseTransformVector(Vector3.up*delta);
                    for(int j=k;j<k+5;j++){v[j]+=shift;uv[j].x=next;}
                    keep.AddRange(new[]{k,k+3,k+1,k+1,k+3,k+2,k+3,k+4,k+2});
                }
                var mesh=Object.Instantiate(old);mesh.vertices=v;mesh.uv=uv;mesh.SetTriangles(keep,0);
                mesh.RecalculateBounds();var bounds=mesh.bounds;bounds.Expand(.6f);mesh.bounds=bounds;
                AssetDatabase.CreateAsset(mesh,run+"/Meadow_"+count++ +".asset");
                Undo.RecordObject(mf,"Replant meadow on rebuilt shelves");mf.sharedMesh=mesh;
            }
            return count;
        }

        static void StonePath(Transform parent,MeshCollider ground,IReadOnlyList<Vector3> path,Material material,float half,string asset,Vector3[] join=null)
        {
            var samples=Samples(path,.64f);
            var vv=new List<Vector3>();var uv=new List<Vector2>();var indices=new List<int>();
            int Add(Vector3 p)
            {
                int n=vv.Count;vv.Add(V(p.x,Floor(ground,p.x,p.z)+.023f,p.z));uv.Add(XZ(p)*.55f);return n;
            }
            for(int i=0;i+1<samples.Count;i++)
            {
                var a=samples[i];var b=samples[i+1];var f=(b.p-a.p)*.028f;
                for(int c=0;c<4;c++)
                {
                    float x0=Mathf.Lerp(-half,half,c/4f)+.021f,x1=Mathf.Lerp(-half,half,(c+1)/4f)-.021f;
                    var center=(a.p+b.p)*.5f+(a.right+b.right)*((x0+x1)*.25f);
                    if(join!=null && Near(join,center.x,center.z).distance<Half+.15f)continue;
                    int p0=Add(a.p+a.right*x0+f),p1=Add(a.p+a.right*x1+f),p2=Add(b.p+b.right*x0-f),p3=Add(b.p+b.right*x1-f);
                    indices.AddRange(new[]{p0,p2,p1,p1,p2,p3});
                }
            }
            var mesh=new Mesh{name=Path.GetFileNameWithoutExtension(asset)};
            mesh.SetVertices(vv);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh,asset);
            var go=Zone(parent,mesh.name).gameObject;go.AddComponent<MeshFilter>().sharedMesh=mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial=material;
        }

        static (float distance,float grade) AuditRoute(MeshCollider ground,Vector3[] route)
        {
            var path=Samples(route,.35f);float len=0,max=0,previous=0;
            for(int i=0;i<path.Count;i++)
            {
                var p=path[i].p;float y=Floor(ground,p.x,p.z);
                if(Mathf.Abs(y-p.y)>.32f)throw new InvalidOperationException("Baked terrace disagrees with route near "+p);
                if(i>0)
                {
                    float d=Vector2.Distance(XZ(p),XZ(path[i-1].p));len+=d;
                    if(d>.01f)max=Mathf.Max(max,Mathf.Abs(y-previous)/d);
                }
                previous=y;
            }
            if(max>.18f || TryFloor(ground,0,90,out _))throw new InvalidOperationException($"Route grade {max:P1} or shaft opening failed.");
            return (len,max);
        }
        static Vector3[] Smooth(Vector3[] points)
        {
            var arr=points.ToList();
            for(int i=0;i<2;i++)
            {
                var next=new List<Vector3>{arr[0]};
                for(int j=0;j+1<arr.Count;j++){next.Add(Vector3.Lerp(arr[j],arr[j+1],.25f));next.Add(Vector3.Lerp(arr[j],arr[j+1],.75f));}
                next.Add(arr[arr.Count-1]);arr=next;
            }
            return arr.ToArray();
        }
        static (float distance,float y) Near(IReadOnlyList<Vector3> p,float x,float z)
        {
            var q=new Vector2(x,z);float dist=float.PositiveInfinity,y=0;
            for(int i=1;i<p.Count;i++)
            {
                var a=XZ(p[i-1]);var b=XZ(p[i]);var d=b-a;
                if(d.sqrMagnitude<.00001f)continue;
                float t=Mathf.Clamp01(Vector2.Dot(q-a,d)/d.sqrMagnitude);float e=(q-a-d*t).sqrMagnitude;
                if(e>=dist)continue;
                dist=e;y=Mathf.Lerp(p[i-1].y,p[i].y,t);
            }
            return (Mathf.Sqrt(dist),y);
        }
        static List<(Vector3 p,Vector3 right)> Samples(IReadOnlyList<Vector3> p,float step)
        {
            var d=new float[p.Count];
            for(int i=1;i<p.Count;i++)d[i]=d[i-1]+Vector2.Distance(XZ(p[i-1]),XZ(p[i]));
            float total=d[d.Length-1];
            Vector3 At(float q)
            {
                q=Mathf.Clamp(q,0,total);int i=1;while(i<d.Length-1&&d[i]<q)i++;
                return Vector3.Lerp(p[i-1],p[i],Mathf.InverseLerp(d[i-1],d[i],q));
            }
            int n=Mathf.CeilToInt(total/step);var list=new List<(Vector3,Vector3)>();
            for(int i=0;i<=n;i++)
            {
                float q=i*total/n;var f=At(q+.19f)-At(q-.19f);f.y=0;
                list.Add((At(q),Vector3.Cross(Vector3.up,f.normalized)));
            }
            return list;
        }
        static bool TryFloor(MeshCollider ground,float x,float z,out float y)
        {
            bool hit=ground.Raycast(new Ray(V(x,24,z),Vector3.down),out var r,40);
            y=r.point.y;return hit && r.normal.y>.20f;
        }
        static float Floor(MeshCollider g,float x,float z)=>TryFloor(g,x,z,out var y)?y:
            throw new InvalidOperationException($"R3 floor missing at ({x:F2}, {z:F2}).");
        static float S(float a,float b,float x)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));
        static Vector2 XZ(Vector3 p)=>new Vector2(p.x,p.z);
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        static void Retire(Transform t){Undo.RecordObject(t.gameObject,"Retire superseded backyard overlay");t.gameObject.SetActive(false);}
        static Transform Zone(Transform parent,string name)
        {
            var go=new GameObject(name);go.transform.SetParent(parent,false);
            Undo.RegisterCreatedObjectUndo(go,"Build R3 backyard");return go.transform;
        }
        static void Beam(Transform g,string n,Vector3 a,Vector3 b,float width,float h,Material m,bool solid)
        {var d=b-a;Block(g,n,(a+b)*.5f,V(width,h,d.magnitude+.075f),Quaternion.LookRotation(d),m,solid);}
        static void Block(Transform g,string n,Vector3 p,Vector3 size,Quaternion q,Material m,bool solid)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=n;go.transform.SetParent(g,false);
            go.transform.SetPositionAndRotation(p,q);go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=m;
            if(!solid)Object.DestroyImmediate(go.GetComponent<Collider>());
            Undo.RegisterCreatedObjectUndo(go,"Build R3 terrace joinery");
        }
        static Material Need(string path)=>AssetDatabase.LoadAssetAtPath<Material>(path) ?? throw new InvalidOperationException("Missing "+path);
        readonly struct Pose
        {
            readonly Transform t,parent;
            readonly Vector3 p,local,scale;readonly Quaternion q,localQ;
            public Pose(Transform t){this.t=t;parent=t.parent;p=t.position;local=t.localPosition;scale=t.localScale;q=t.rotation;localQ=t.localRotation;}
            public bool Matches()=>t && t.parent==parent && t.position.Equals(p) && t.localPosition.Equals(local) &&
                t.localScale.Equals(scale) && t.rotation.Equals(q) && t.localRotation.Equals(localQ);
        }
    }
}
