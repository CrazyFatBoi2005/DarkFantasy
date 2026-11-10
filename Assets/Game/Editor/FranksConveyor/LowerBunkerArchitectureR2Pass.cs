using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    /// <summary>Visual architecture over the already-installed bunker. Existing collision remains authoritative.</summary>
    public static class LowerBunkerArchitectureR2Pass
    {
        public const string RootName="10 | R2 vaulted stone, iron fronts and bridge joinery";
        const string Output="output/franks-lower-bunker/architecture-r2.txt";
        const string Art="Assets/Game/Art/FranksConveyor/";
        const string Arch="Assets/Game/Art/FranksFarmArchitecture/";
        const float North=7.6f, East=30f;

        [MenuItem("Dark Fantasy/Franks Conveyor/Apply Lower Bunker Architecture R2")]
        public static void Apply()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=FranksConveyorBuilder.ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Saved, idle FranksConveyor is required.");
            var bunker=scene.GetRootGameObjects().Single(g=>g.name==LowerBunkerPass.RootName && g.activeSelf).transform;
            if(bunker.Find(RootName))return;
            var approach=bunker.Find("01 | Closed lift bypass and old barn branch");
            var hall=bunker.Find("03 | Water hall and two tiers of pens");
            var work=bunker.Find("05 | South work deck and bridge");
            if(!approach || !hall || !work || !bunker.Find("08 | Lift junction and stair route repaired"))
                throw new InvalidOperationException("Expected the installed and repaired lower bunker.");
            if(hall.Cast<Transform>().Count(t=>t.name.StartsWith("Pen ",StringComparison.Ordinal))!=10)
                throw new InvalidOperationException("Expected five installed pen faces per tier.");
            var oldRibs=approach.Cast<Transform>().Where(t=>t.name.StartsWith("Weathered vault rib ",StringComparison.Ordinal)).ToArray();
            if(oldRibs.Length!=20 || oldRibs.Any(t=>t.GetComponentsInChildren<Collider>(true).Length!=0))
                throw new InvalidOperationException("Existing decorative vault ribs differ.");
            Physics.SyncTransforms();
            var oldColliders=bunker.GetComponentsInChildren<Collider>(true).Select(c=>new CollisionPose(c)).ToArray();
            var stone=bunker.GetComponentsInChildren<MeshRenderer>().Select(r=>r.sharedMaterial).FirstOrDefault(m=>m && m.name=="WetStone");
            var dark=bunker.GetComponentsInChildren<MeshRenderer>().Select(r=>r.sharedMaterial).FirstOrDefault(m=>m && m.name=="DeepStone");
            if(!stone || !dark)throw new InvalidOperationException("Existing bunker stone materials are required.");
            var iron=Need(Arch+"Black_iron.mat");var wood=Need(Arch+"Old_oak.mat");
            var folder=Art+"LowerBunkerArchitectureR2_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            Directory.CreateDirectory(folder);Directory.CreateDirectory(Path.GetDirectoryName(Output));AssetDatabase.Refresh();
            if(!EditorSceneManager.SaveScene(scene,folder+"/Before.unity",true))throw new IOException("Could not back up the installed bunker.");
            Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Dress lower bunker architecture R2");
            try
            {
                var root=Group(bunker,RootName);
                var vault=Group(root,"01 | Joined low-poly barrel vault and masonry rhythm");
                var wet=new Batch();var deep=new Batch();
                VaultRun(wet,deep,true,2.38f,28.5f,17);
                // East room apertures stay free, including their complete side-facing head clearance.
                VaultRun(wet,deep,false,9.38f,17.32f,37);
                VaultRun(wet,deep,false,20.37f,30.01f,57);
                VaultRun(wet,deep,false,33.14f,41.88f,73);
                AuditCorridor(wet);AuditCorridor(deep);
                int corridorTris=Save(vault,wet,stone,folder+"/WetVault.asset")+Save(vault,deep,dark,folder+"/DeepVault.asset");
                foreach(var rib in oldRibs)
                    foreach(var r in rib.GetComponentsInChildren<Renderer>())
                    {Undo.RecordObject(r,"Retire superseded decorative rib renderers");r.enabled=false;}

                var pens=Group(root,"02 | Two tiers of framed opaque iron");
                wet=new Batch();deep=new Batch();var metal=new Batch();
                PenFaces(wet,deep,metal);
                HallRibs(deep);
                int penTris=Save(pens,wet,stone,folder+"/PenStone.asset")+Save(pens,deep,dark,folder+"/PenDeepStone.asset")+
                    Save(pens,metal,iron,folder+"/PenIronwork.asset");

                var rail=Group(root,"03 | Bridge timber joinery and iron straps");
                var timber=new Batch();metal=new Batch();
                RailCaps(timber,metal,false,6.43f,31.6f,42.65f);
                RailCaps(timber,metal,false,9.57f,31.6f,42.65f);
                RailCaps(timber,metal,true,31.5f,6.43f,9.57f);
                RailCaps(timber,metal,true,42.57f,-15.4f,6.43f);
                RailCaps(timber,metal,true,42.57f,9.57f,28.65f);
                int railTris=Save(rail,timber,wood,folder+"/BridgeTimber.asset")+Save(rail,metal,iron,folder+"/BridgeIron.asset");

                var paving=Group(root,"04 | Irregular broad limestone floor flags");
                var flags=new Batch();
                Flagstones(flags,1.41f,28.91f,6.46f,8.72f,19,false);
                Flagstones(flags,28.87f,31.13f,8.88f,42.52f,41,false);
                Flagstones(flags,-15.24f,31.23f,42.73f,51.31f,71,true);
                int floorTris=Save(paving,flags,stone,folder+"/Flagstones.asset");

                Physics.SyncTransforms();
                if(root.GetComponentsInChildren<Collider>(true).Length!=0 || oldColliders.Any(p=>!p.Matches()) ||
                    oldColliders.Length!=bunker.GetComponentsInChildren<Collider>(true).Length)
                    throw new InvalidOperationException("An existing bunker collision changed.");
                AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);
                File.WriteAllLines(Output,new[]{
                    $"{DateTime.UtcNow:O} R2 lower architecture installed; backup {folder}/Before.unity.",
                    $"Visual geometry: corridor {corridorTris}, pen fronts and hall {penTris}, bridge {railTris}, flagstones {floorTris} triangles in 8 material batches.",
                    $"Existing {oldColliders.Length} bunker collider transforms, shape extents and enabled states match exactly. R2 owns zero colliders.",
                    "Vault vertices in the central ±.70 m route stay above 2.55 m. Rest/store door intervals are empty of new vault meshes.",
                    "Floor flagstones sit 0.015 m over existing slabs, with no collider and no pieces over the stair approach.",
                    "Ten pen surrounds dress the fixed iron wings and sealed upper panels; working gate faces, bars, number plates and moving cargo remain untouched.",
                    "Only prior decorative vault rib renderers were hidden. Existing lights, materials, fog and global palette were not changed.",
                    "These are edit-time geometry checks. Verify actual route and appearance again in Unity Game View."
                });
                Undo.CollapseUndoOperations(undo);
                Debug.Log("[DarkFantasy] Lower architecture R2 staged. Review and save in Unity.");
            }
            catch{Undo.RevertAllDownToGroup(undo);throw;}
        }

        [MenuItem("Dark Fantasy/Franks Conveyor/Finish Installed Lower Bunker Rooms R2")]
        public static void FinishRooms()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=FranksConveyorBuilder.ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Saved, idle FranksConveyor is required.");
            var bunker=scene.GetRootGameObjects().Single(g=>g.name==LowerBunkerPass.RootName && g.activeSelf).transform;
            var architecture=bunker.Find(RootName);
            if(!architecture || !architecture.Find("04 | Irregular broad limestone floor flags"))
                throw new InvalidOperationException("Apply R2 architecture before finishing its rooms.");
            const string marker="05 | East rooms and booth | joined stone shells";
            if(architecture.Find(marker))return;
            if(!bunker.Find("02 | East rest and dry storage") || !bunker.Find("04 | Southwest barred inspection booth"))
                throw new InvalidOperationException("Installed room layout differs.");
            var materials=bunker.GetComponentsInChildren<MeshRenderer>().Select(r=>r.sharedMaterial).Where(m=>m).Distinct().ToArray();
            Material MaterialNamed(string primary,string fallback)=>materials.FirstOrDefault(m=>m.name==primary) ??
                materials.FirstOrDefault(m=>m.name==fallback) ?? throw new InvalidOperationException("Missing bunker material "+primary);
            var wet=MaterialNamed("WetStoneR2","WetStone");var dark=MaterialNamed("DeepStoneR2","DeepStone");
            Physics.SyncTransforms();
            var colliders=bunker.GetComponentsInChildren<Collider>(true).Select(c=>new CollisionPose(c)).ToArray();
            string folder=Art+"LowerBunkerRoomsR2_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            Directory.CreateDirectory(folder);AssetDatabase.Refresh();
            if(!EditorSceneManager.SaveScene(scene,folder+"/Before.unity",true))throw new IOException("Room finish backup failed.");
            Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Finish R2 lower room stone shells");
            try
            {
                var room=Group(architecture,marker);
                var face=new Batch();var shadow=new Batch();
                // The vaults sit beneath the installed ceiling slabs. Their shallow shoulders
                // end inside the rooms and above the full eye/door clearance.
                RoomVault(face,shadow,35.29f,3.51f,16.37f,27.46f,2.23f,2.935f,9);
                RoomVault(face,shadow,35.29f,3.51f,29.65f,39.34f,2.23f,2.935f,16);
                RoomVault(face,shadow,-10.64f,4.30f,34.80f,44.00f,5.91f,6.600f,31);
                EastCourses(face,shadow,16.33f,27.48f,17.54f,20.17f,23);
                EastCourses(face,shadow,29.62f,39.32f,30.24f,32.97f,37);

                // Booth side walls, untouched apertures: south stair/stowed leaf and
                // north-facing barred window, console and signage.
                Courses(face,shadow,false,-14.962f,34.83f,44.02f,3.57f,5.89f,61);
                Courses(face,shadow,false,-6.325f,34.83f,44.02f,3.57f,5.89f,62);
                Courses(face,shadow,true,44.104f,-14.95f,-12.23f,3.57f,5.89f,63);
                Courses(face,shadow,true,44.104f,-10.00f,-9.49f,3.57f,5.89f,64);
                Courses(face,shadow,true,44.104f,-7.08f,-6.38f,3.57f,5.89f,65);
                Courses(face,shadow,true,34.726f,-14.95f,-12.35f,3.57f,5.09f,66);
                Courses(face,shadow,true,34.726f,-8.83f,-6.34f,3.57f,5.89f,67);
                // Separate dark bed below the shallow existing flags so wide joints
                // read at 224 lines without raising or replacing the physical floor.
                shadow.Box(new Vector3(15.16f,.0028f,7.59f),new Vector3(27.50f,.0023f,2.26f),Quaternion.identity);
                shadow.Box(new Vector3(30,.0028f,25.70f),new Vector3(2.26f,.0023f,33.64f),Quaternion.identity);
                int tris=Save(room,face,wet,folder+"/RoomStone.asset")+Save(room,shadow,dark,folder+"/RoomDeepStoneAndMortar.asset");
                Physics.SyncTransforms();
                if(room.GetComponentsInChildren<Collider>(true).Length!=0 || colliders.Any(p=>!p.Matches()) ||
                    colliders.Length!=bunker.GetComponentsInChildren<Collider>(true).Length)
                    throw new InvalidOperationException("Existing bunker collision changed.");
                AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);
                File.AppendAllLines(Output,new[]{
                    $"{DateTime.UtcNow:O} R2 room finish added: {tris} triangles in two visual batches.",
                    "Faceted masonry shells and staggered stone courses in both east rooms and booth. Corridor joints now use dark mortar below prior flags.",
                    $"All {colliders.Length} existing bunker colliders match; no new collision, material edits, lights, or furniture changes. Backup {folder}/Before.unity."
                });
                Undo.CollapseUndoOperations(undo);
            }
            catch{Undo.RevertAllDownToGroup(undo);throw;}
        }
        static void RoomVault(Batch wet,Batch deep,float center,float width,float z0,float z1,float shoulder,float crown,int seed)
        {
            const int wedges=9;
            int bays=Mathf.CeilToInt((z1-z0)/2.05f);
            Vector3 Map(float u,float y,float z)=>new Vector3(center+u,y,z);
            for(int bay=0;bay<bays;bay++)
            {
                float a=Mathf.Lerp(z0,z1,bay/(float)bays),b=Mathf.Lerp(z0,z1,(bay+1f)/bays);
                for(int j=0;j<wedges;j++)
                {
                    float lo=j*Mathf.PI/wedges,hi=(j+1f)*Mathf.PI/wedges;
                    float n=.018f*Mathf.Sin(seed+bay*2.45f+j*2.97f);
                    Vector2 Edge(float t,float shell)=>new Vector2((width+shell)*Mathf.Cos(t),shoulder+(crown-shoulder+shell)*Mathf.Sin(t));
                    var p=Edge(lo+.0035f,0);var q=Edge(hi-.0035f,0);
                    p.y+=n;q.y+=n;
                    var u=Edge(lo,.09f);var v=Edge(hi,.09f);
                    Extrude(wet,Map,p,q,v,u,a+.012f,b-.012f);
                    if(bay+1<bays)
                    {
                        p.y-=.08f;q.y-=.08f;
                        Extrude(j%4==0?deep:wet,Map,p,q,v,u,b-.092f,b+.105f);
                    }
                }
            }
        }
        static void EastCourses(Batch face,Batch deep,float from,float to,float doorMin,float doorMax,int seed)
        {
            Courses(face,deep,false,38.845f,from,to,.05f,2.23f,seed);
            Courses(face,deep,false,31.735f,from,doorMin,.05f,2.23f,seed+1);
            Courses(face,deep,false,31.735f,doorMax,to,.05f,2.23f,seed+2);
            Courses(face,deep,true,from,31.78f,38.79f,.05f,2.23f,seed+3);
            Courses(face,deep,true,to,31.78f,38.79f,.05f,2.23f,seed+4);
        }
        static void Courses(Batch face,Batch deep,bool alongX,float plane,float a,float b,float low,float high,int seed)
        {
            const int rows=4;
            float h=(high-low)/rows;
            for(int row=0;row<rows;row++)
            {
                int i=0;
                for(float x=a-(row%2)*.35f;x<b-.05f;i++)
                {
                    float n=Mathf.Sin(seed*1.68f+row*4.11f+i*2.57f);
                    float length=1.19f+n*.33f;
                    float l=Mathf.Max(a,x)+.020f,r=Mathf.Min(b,x+length)-.020f;x+=length;
                    if(r-l<.1f)continue;
                    float y=low+h*(row+.5f)+n*.022f;
                    float d=.094f+n*.022f;
                    var p=alongX?new Vector3((l+r)*.5f,y,plane):new Vector3(plane,y,(l+r)*.5f);
                    var size=alongX?new Vector3(r-l,h-.063f,d):new Vector3(d,h-.063f,r-l);
                    (Mathf.Abs(n)>.88f?deep:face).Box(p,size,Quaternion.Euler(alongX?0:n*1.35f,0,alongX?n*1.35f:0));
                }
            }
        }

        static void VaultRun(Batch wet,Batch deep,bool alongX,float from,float to,int seed)
        {
            const int facets=9;
            int bays=Mathf.CeilToInt((to-from)/2.30f);
            Vector3 At(float u,float y,float station)=>alongX?new Vector3(station,y,North+u):new Vector3(East+u,y,station);
            for(int bay=0;bay<bays;bay++)
            {
                float a=Mathf.Lerp(from,to,bay/(float)bays),b=Mathf.Lerp(from,to,(bay+1f)/bays);
                for(int f=0;f<facets;f++)
                {
                    float p=Mathf.PI*f/facets,q=Mathf.PI*(f+1)/facets;
                    float wobble=.018f*Mathf.Sin(seed+f*2.2f+bay*.87f);
                    Vector2 Inner(float t)=>new Vector2(Mathf.Cos(t)*(1.187f+wobble),1.855f+Mathf.Sin(t)*(1.177f+wobble));
                    Vector2 Outer(float t)=>new Vector2(Mathf.Cos(t)*1.275f,1.855f+Mathf.Sin(t)*1.26f);
                    var v0=Inner(p+.004f);var v1=Inner(q-.004f);var o0=Outer(p);var o1=Outer(q);
                    Extrude(wet,At,v0,v1,o1,o0,a+.010f,b-.010f);
                    if(bay==0)
                        Extrude(deep,At,v0*.997f,v1*.997f,o1,o0,a,a+.10f);
                    if(bay+1<bays)
                    {
                        // A real ring, built as wedge blocks instead of detached rectangular ribs.
                        var r0=new Vector2(v0.x*.94f,v0.y-.044f);var r1=new Vector2(v1.x*.94f,v1.y-.044f);
                        Extrude(f%4==0?deep:wet,At,r0,r1,o1,o0,b-.11f,b+.12f);
                    }
                }
                if(bay+1>=bays)continue;
                foreach(float s in new[]{-1f,1f})
                {
                    float x=s*(1.173f+.013f*Mathf.Sin(seed+bay));
                    var center=At(x,.91f,b);
                    var size=alongX?new Vector3(.20f,1.81f,.12f):new Vector3(.12f,1.81f,.20f);
                    deep.Box(center,size,Quaternion.identity);
                    wet.Box(At(x,1.82f,b),alongX?new Vector3(.31f,.20f,.17f):new Vector3(.17f,.20f,.31f),Quaternion.identity);
                }
            }
        }
        static void Extrude(Batch m,Func<float,float,float,Vector3> v,Vector2 a,Vector2 b,Vector2 c,Vector2 d,float front,float back)
        {
            m.Prism(new[]{v(a.x,a.y,front),v(b.x,b.y,front),v(c.x,c.y,front),v(d.x,d.y,front),
                v(a.x,a.y,back),v(b.x,b.y,back),v(c.x,c.y,back),v(d.x,d.y,back)});
        }
        static void AuditCorridor(Batch m)
        {
            foreach(var p in m.Vertices)
            {
                bool north=p.x>=2.37f && p.x<=28.51f && Mathf.Abs(p.z-North)<1.5f;
                bool east=Mathf.Abs(p.x-East)<1.5f && p.z>=9.36f;
                if((north && Mathf.Abs(p.z-North)<.70f || east && Mathf.Abs(p.x-East)<.70f) && p.y<2.55f)
                    throw new InvalidOperationException("R2 vault obstructs central visual head clearance.");
                if(east && (p.z>=17.55f && p.z<=20.16f || p.z>=30.23f && p.z<=32.98f))
                    throw new InvalidOperationException("R2 vault intrudes into an east room threshold.");
            }
        }

        static void PenFaces(Batch stone,Batch dark,Batch iron)
        {
            float[] xs={-8.9f,-1.7f,5.5f,12.7f,19.9f};
            for(int tier=0;tier<2;tier++)
            for(int i=0;i<xs.Length;i++)
            {
                float x=xs[i],h=tier*3.55f;
                foreach(float s in new[]{-1f,1f})
                {
                    for(int row=0;row<4;row++)
                    {
                        float n=Mathf.Sin(i*4.15f+row*2.53f+tier);
                        (row%3==0?dark:stone).Box(new Vector3(x+s*(3.17f+n*.024f),h+.31f+row*.68f,25.76f),
                            new Vector3(.42f+n*.04f,.64f,.49f),Quaternion.Euler(0,n*3,0));
                    }
                    // Fixed wing panel strips. Keep these outside the moving central shutter envelope.
                    iron.Box(new Vector3(x+s*2.54f,h+1.47f,25.666f),new Vector3(1.48f,.17f,.095f),Quaternion.identity);
                    foreach(float y in new[]{.46f,1.47f,2.43f})
                        iron.Box(new Vector3(x+s*2.93f,h+y,25.746f),new Vector3(.13f,.13f,.075f),Quaternion.Euler(0,0,8));
                }
                for(int j=0;j<7;j++)
                {
                    float a=(j+.5f)*Mathf.PI/7;
                    float n=Mathf.Sin(i*7.1f+j*3.04f+tier*2);
                    stone.Box(new Vector3(x+1.87f*Mathf.Cos(a),h+2.37f+.78f*Mathf.Sin(a),25.77f),
                        new Vector3(.59f+n*.035f,.27f,.46f),Quaternion.Euler(0,0,a*Mathf.Rad2Deg-90+n*2.2f));
                }
                dark.Box(new Vector3(x,h+.044f,25.72f),new Vector3(6.5f,.125f,.44f),Quaternion.identity);
                if(tier==1)
                {
                    foreach(float y in new[]{.68f,1.75f})
                        iron.Box(new Vector3(x,h+y,25.687f),new Vector3(3.51f,.14f,.081f),Quaternion.identity);
                }
            }
        }
        static void HallRibs(Batch stone)
        {
            foreach(float z in new[]{13.75f,17.06f,29.95f,37.7f,41.06f})
            {
                for(int j=0;j<15;j++)
                {
                    float a=j*Mathf.PI/15,q=(j+1)*Mathf.PI/15;
                    Vector2 A(float t,float w,float y)=>new Vector2(5.7f+w*Mathf.Cos(t),4.60f+y*Mathf.Sin(t));
                    Vector3 At(float x,float y,float d)=>new Vector3(x,y,d);
                    Extrude(stone,At,A(a+.003f,21.36f,2.36f),A(q-.003f,21.36f,2.36f),
                        A(q,21.72f,2.69f),A(a,21.72f,2.69f),z-.29f,z+.29f);
                }
            }
        }
        static void RailCaps(Batch timber,Batch iron,bool alongX,float line,float from,float to)
        {
            Vector3 At(float along,float y,float outwards)=>alongX?new Vector3(along,y,line+outwards):new Vector3(line+outwards,y,along);
            for(float p=from;p<=to+.005f;p+=1.70f)
            {
                timber.Box(At(p,.965f,0),new Vector3(.222f,.10f,.222f),Quaternion.Euler(0,Mathf.Sin(p*1.67f)*3,0));
                timber.Box(At(p,.105f,0),new Vector3(.205f,.145f,.205f),Quaternion.identity);
                foreach(float s in new[]{-1f,1f})
                {
                    var dimensions=alongX?new Vector3(.215f,.19f,.026f):new Vector3(.026f,.19f,.215f);
                    iron.Box(At(p,.868f,s*.094f),dimensions,Quaternion.identity);
                    var bolt=alongX?new Vector3(.070f,.070f,.03f):new Vector3(.03f,.070f,.070f);
                    iron.Box(At(p,.868f,s*.113f),bolt,Quaternion.identity);
                }
            }
        }

        static void Flagstones(Batch batch,float x0,float x1,float z0,float z1,int seed,bool work)
        {
            const float joint=.029f;
            int row=0;
            for(float z=z0;z<z1-.12f;row++)
            {
                float depth=.78f+.22f*Mathf.Sin(seed+row*2.19f);
                float next=Mathf.Min(z1,z+depth);
                float x=x0-((row&1)==0?0:.36f);
                for(int col=0;x<x1-.10f;col++)
                {
                    float n=Mathf.Sin(seed+row*17.7f+col*2.93f);
                    float width=1.02f+.31f*n;
                    float a=Mathf.Max(x,x0)+joint,b=Mathf.Min(x1,x+width)-joint,c=z+joint,d=next-joint;
                    x+=width;
                    if(b-a<.13f || d-c<.13f)continue;
                    if(work && a< -6.97f && b> -9.62f && d>44.05f)continue;
                    float bevel=Mathf.Min(.09f+Mathf.Abs(n)*.045f,Mathf.Min(b-a,d-c)*.30f);
                    batch.Flag(a,b,c,d,bevel,.012f+Mathf.Abs(n)*.003f);
                }
                z=next;
            }
        }

        static int Save(Transform parent,Batch b,Material m,string path)
        {
            if(b.Vertices.Count==0)return 0;
            var mesh=new Mesh{name=Path.GetFileNameWithoutExtension(path)};
            mesh.SetVertices(b.Vertices);mesh.SetUVs(0,b.Uvs);mesh.SetTriangles(b.Indices,0);
            mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,path);
            var t=Group(parent,mesh.name);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=m;
            return b.Indices.Count/3;
        }
        sealed class Batch
        {
            public readonly List<Vector3> Vertices=new List<Vector3>();
            public readonly List<Vector2> Uvs=new List<Vector2>();
            public readonly List<int> Indices=new List<int>();
            public void Flag(float a,float b,float c,float d,float q,float y)
            {
                // Convex clipped corners, with a shallow visible lip and no physics.
                var p=new[]{new Vector2(a+q,c),new Vector2(b-q,c),new Vector2(b,c+q),new Vector2(b,d-q),
                    new Vector2(b-q,d),new Vector2(a+q,d),new Vector2(a,d-q),new Vector2(a,c+q)};
                int start=Vertices.Count;
                void Add(Vector2 v,float h){Vertices.Add(new Vector3(v.x,h,v.y));Uvs.Add(v*.7f);}
                Add(new Vector2((a+b)*.5f,(c+d)*.5f),y+.001f);
                foreach(var v in p)Add(v,y);
                foreach(var v in p)Add(v,.0005f);
                for(int i=0;i<8;i++)
                {
                    int j=(i+1)%8;
                    Indices.AddRange(new[]{start,start+1+j,start+1+i,
                        start+1+i,start+1+j,start+9+i,start+1+j,start+9+j,start+9+i});
                }
            }
            public void Box(Vector3 p,Vector3 size,Quaternion q)
            {
                var v=new Vector3[8];
                for(int i=0;i<8;i++)
                {
                    var a=new Vector3((i&1)==0?-.5f:.5f,(i&2)==0?-.5f:.5f,(i&4)==0?-.5f:.5f);
                    v[i]=p+q*Vector3.Scale(size,a);
                }
                Prism(new[]{v[0],v[1],v[3],v[2],v[4],v[5],v[7],v[6]});
            }
            public void Prism(Vector3[] v)
            {
                var center=Vector3.zero;foreach(var p in v)center+=p;center/=8;
                Face(v[0],v[1],v[2],v[3],center);Face(v[4],v[5],v[6],v[7],center);
                Face(v[0],v[1],v[5],v[4],center);Face(v[1],v[2],v[6],v[5],center);
                Face(v[2],v[3],v[7],v[6],center);Face(v[3],v[0],v[4],v[7],center);
            }
            void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 origin)
            {
                var n=Vector3.Cross(b-a,c-a);
                if(n.sqrMagnitude<1e-10f)throw new InvalidOperationException("Degenerate R2 architectural face.");
                if(Vector3.Dot(n,(a+b+c+d)*.25f-origin)<0){var p=b;b=d;d=p;n=-n;}
                var normal=n.normalized;int i=Vertices.Count;
                foreach(var p in new[]{a,b,c,d})
                {
                    Vertices.Add(p);
                    Uvs.Add(.7f*(Mathf.Abs(normal.y)>.56f?new Vector2(p.x,p.z):Mathf.Abs(normal.x)>.56f?new Vector2(p.z,p.y):new Vector2(p.x,p.y)));
                }
                Indices.AddRange(new[]{i,i+1,i+2,i,i+2,i+3});
            }
        }
        readonly struct CollisionPose
        {
            readonly Collider target;readonly Matrix4x4 matrix;readonly Bounds bounds;
            readonly bool enabled,trigger,active;
            public CollisionPose(Collider c){target=c;matrix=c.transform.localToWorldMatrix;bounds=c.bounds;enabled=c.enabled;trigger=c.isTrigger;active=c.gameObject.activeInHierarchy;}
            public bool Matches()=>target && target.transform.localToWorldMatrix.Equals(matrix) && target.bounds.Equals(bounds) &&
                target.enabled==enabled && target.isTrigger==trigger && target.gameObject.activeInHierarchy==active;
        }
        static Transform Group(Transform parent,string name)
        {
            var go=new GameObject(name);go.transform.SetParent(parent,false);
            Undo.RegisterCreatedObjectUndo(go,"Build R2 lower architecture");return go.transform;
        }
        static Material Need(string path)=>AssetDatabase.LoadAssetAtPath<Material>(path) ?? throw new InvalidOperationException("Missing "+path);
    }
}
