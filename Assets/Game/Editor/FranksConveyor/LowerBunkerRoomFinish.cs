using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    public static partial class LowerBunkerMineCorridorPass
    {
        const string RoomFinishName="13 | Rooms with separate silhouettes";

        [MenuItem("Dark Fantasy/Franks Conveyor/Finish Mine Rooms")]
        public static void InstallRoomFinish()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(scene.path!=FranksConveyorBuilder.ScenePath||scene.isDirty||EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open the saved FranksConveyor scene in Edit Mode.");
            var bunker=scene.GetRootGameObjects().Single(g=>g.name==LowerBunkerPass.RootName).transform;
            if(bunker.Find(RoomFinishName)) return;
            Undo.IncrementCurrentGroup();
            int undo=Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Replace the generic lower room interiors");
            try
            {
                var colliders=bunker.GetComponentsInChildren<Collider>(true);
                var geometry=colliders.Select(c=>(c,c.transform.localToWorldMatrix,c.enabled,c.gameObject.activeInHierarchy)).ToArray();
                TrimTopTread(Require(bunker,"04 | Southwest barred inspection booth"));
                var descent=Require(bunker,DescentName);
                var east=Require(descent,"02 | Bunks and dry stores");
                var booth=Require(descent,"04 | Inspection and staircase");
                var observer=Require(descent,"05 | Behind the observer glass");
                var oldShell=Require(bunker,"10 | R2 vaulted stone, iron fronts and bridge joinery/05 | East rooms and booth | joined stone shells");
                foreach(var retired in new[]{oldShell,Require(east,"02 fractured lower rock"),Require(east,"02 seated timber braces"),
                    Require(east,"Rough load beams above bunks"),Require(east,"Timber lintels over the dry stores"),
                    Require(booth,"Timber surround outside the inspection aperture"),Require(observer,"Uneven shale behind the observer"),
                    Require(observer,"Rear oak beam behind the observer glazing")})
                {
                    if(retired.GetComponentsInChildren<Collider>(true).Length>0)
                        throw new InvalidOperationException("A previous room dressing unexpectedly contains a collider: "+retired.name);
                    Undo.DestroyObjectImmediate(retired.gameObject);
                }
                var root=Child(bunker,RoomFinishName);
                Undo.RegisterCreatedObjectUndo(root.gameObject,"Rebuild lower room interiors");
                var rock=Need<Material>(Art+"/Ash shale.mat");
                var shale=Need<Material>(Art+"/Packed floor shale.mat");
                var wood=Need<Material>(Art+"/Soot-dark mine oak.mat");
                var iron=Need<Material>(Arch+"Black_iron.mat");
                EastRoom(Child(root,"01 | Timber sleeping quarters"),false,rock,shale,wood);
                EastRoom(Child(root,"02 | Rock-cut provisions store"),true,rock,shale,wood);
                BoothFinish(Child(root,"03 | Iron inspection station"),rock,shale,wood,iron);
                ObserverFinish(Child(root,"04 | Survey behind glass"),rock,wood);
                DeckFinish(Child(root,"05 | Dispatch over the water"),rock,wood,iron);
                JoinMineRooms(bunker);

                if(bunker.GetComponentsInChildren<Collider>(true).Length!=colliders.Length ||
                    geometry.Any(p=>!p.c||p.c.transform.localToWorldMatrix!=p.localToWorldMatrix||
                        p.c.enabled!=p.enabled||p.c.gameObject.activeInHierarchy!=p.activeInHierarchy))
                    throw new InvalidOperationException("The room finish changed existing collision.");
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Could not save lower room finish.");
                Undo.CollapseUndoOperations(undo);
                Debug.Log($"[DarkFantasy] Rebuilt five lower interiors, preserving all {colliders.Length} existing colliders.");
            }
            catch { Undo.RevertAllDownToGroup(undo); throw; }
        }

        static void TrimTopTread(Transform booth)
        {
            Physics.SyncTransforms();
            var floor=Require(booth,"Raised inspection booth floor").GetComponent<BoxCollider>().bounds;
            var tread=booth.Cast<Transform>().Where(t=>t.name=="Worn stone stair tread")
                .OrderByDescending(t=>t.localPosition.y).First();
            var filter=tread.GetComponent<MeshFilter>();
            var rendered=tread.GetComponent<MeshRenderer>().bounds;
            float overlap=floor.max.z-rendered.min.z;
            if(overlap<=0 || overlap>.10f || Mathf.Abs(floor.max.y-rendered.max.y)>.002f ||
                Vector3.Dot(tread.forward,Vector3.forward)<.999f)
                throw new InvalidOperationException($"Unexpected upper stair seam: {overlap:F3} m overlap.");
            var mesh=UnityEngine.Object.Instantiate(filter.sharedMesh);
            mesh.name="Upper inspection tread cut flush with landing";
            // Trim only the visible cube; its collider already joins the landing safely.
            float cut=tread.InverseTransformPoint(new Vector3(rendered.center.x,rendered.center.y,floor.max.z)).z;
            var vertices=mesh.vertices;
            for(int i=0;i<vertices.Length;i++)
                vertices[i].z=Mathf.Max(vertices[i].z,cut);
            mesh.vertices=vertices;
            mesh.RecalculateBounds();
            var path=Art+"/"+mesh.name+".asset";
            var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(existing){Undo.RecordObject(existing,"Trim the upper tread");EditorUtility.CopySerialized(mesh,existing);UnityEngine.Object.DestroyImmediate(mesh);mesh=existing;}
            else AssetDatabase.CreateAsset(mesh,path);
            Undo.RecordObject(filter,"Trim the visible tread at the landing");
            filter.sharedMesh=mesh;
            if(Mathf.Abs(filter.transform.TransformPoint(mesh.bounds.min).z-floor.max.z)>.0001f)
                throw new InvalidOperationException("The visible upper tread must meet the landing without overlap.");
            Debug.Log($"[DarkFantasy] Removed {overlap*100:F1} cm of overlapping upper tread surface.");
        }

        static void RockWall(Faces f,Vector3 a,Vector3 b,float low,float high,float relief,int seed)
        {
            int spans=Mathf.CeilToInt(Vector3.Distance(a,b)/1.08f);
            var inward=Vector3.Cross(b-a,Vector3.up).normalized;
            Vector3 P(int i,int j)
            {
                float t=i/(float)spans;
                var p=Vector3.Lerp(a,b,t);
                if(i>0&&i<spans&&j>0&&j<4)
                    p+=(b-a).normalized*(.17f*Mathf.Sin(i*1.83f+j*2.34f+seed));
                // A shallow doorway header needs less relief so adjacent rows cannot fold over.
                float ry=(j==0||j==4)?0:Mathf.Min(.15f,(high-low)*.08f)*Mathf.Sin(i*1.33f+j*2.71f+seed);
                float inset=(i==0||i==spans||j==0||j==4)?0:relief*(.53f+.47f*Mathf.Sin(i*2.1f+j*1.7f+seed));
                return p+Vector3.up*(Mathf.Lerp(low,high,j*.25f)+ry)+inward*inset;
            }
            for(int i=0;i<spans;i++)
            for(int j=0;j<4;j++)
                f.Quad(P(i,j),P(i+1,j),P(i+1,j+1),P(i,j+1));
        }

        static Faces EastRoomShell(bool store)
        {
            float start=store?29.69f:16.46f, end=store?39.32f:27.44f;
            float entry0=store?30.28f:17.57f,entry1=store?32.94f:20.13f;
            const float left=31.65f,right=38.89f;
            float head=store?2.76f:2.64f;
            var shell=new Faces();
            RockWall(shell,new Vector3(left,0,entry0),new Vector3(left,0,start),0,head,.07f,1);
            RockWall(shell,new Vector3(left,0,end),new Vector3(left,0,entry1),0,head,.07f,2);
            RockWall(shell,new Vector3(left,0,entry1),new Vector3(left,0,entry0),2.41f,head,.035f,3);
            RockWall(shell,new Vector3(right,0,start),new Vector3(right,0,end),0,head,.052f,4);
            RockWall(shell,new Vector3(left,0,start),new Vector3(right,0,start),0,head+.28f,.13f,5);
            RockWall(shell,new Vector3(right,0,end),new Vector3(left,0,end),0,head+.28f,store?.24f:.13f,11);
            Vector3 Ceiling(int i,int j)
            {
                float z=Mathf.Lerp(start,end,j/7f);
                float x=Mathf.Lerp(left,right,i/6f);
                float center=Mathf.Sin(i*Mathf.PI/6f);
                return new Vector3(x,head-.09f+.20f*center+center*.15f*Mathf.Cos(i*2.17f+j*1.58f+(store?1:4)),z);
            }
            for(int i=0;i<6;i++)
            for(int j=0;j<7;j++)
                shell.Quad(Ceiling(i,j),Ceiling(i+1,j),Ceiling(i+1,j+1),Ceiling(i,j+1));
            return shell;
        }

        static void EastRoom(Transform room,bool store,Material rock,Material shale,Material wood)
        {
            float start=store?29.69f:16.46f, end=store?39.32f:27.44f;
            const float left=31.65f,right=38.89f;
            var shell=EastRoomShell(store);var joists=new Faces();var floor=new Faces();
            if(store)
            {
                int cols=7, rows=9;
                Vector3 Ground(int i,int j)
                {
                    float x=Mathf.Lerp(left,right,i/(float)cols),z=Mathf.Lerp(start,end,j/(float)rows);
                    if(i>0&&i<cols&&j>0&&j<rows){x+=.24f*Mathf.Sin(i*2.1f+j*3.1f);z+=.22f*Mathf.Cos(i*1.23f+j*2.7f);}
                    return new Vector3(x,.023f+.013f*Mathf.Sin(i*2.22f+j*1.7f),z);
                }
                for(int i=0;i<cols;i++)
                for(int j=0;j<rows;j++)
                    floor.Quad(Ground(i,j),Ground(i,j+1),Ground(i+1,j+1),Ground(i+1,j));
                foreach(float x in new[]{37.70f,38.57f})
                    foreach(float z in new[]{31.41f,35.42f})
                        joists.Beam(new Vector3(x,.029f,z),new Vector3(x+.015f,2.46f,z),.17f,.16f,(int)(z*12));
                joists.Beam(new Vector3(37.7f,2.40f,31.40f),new Vector3(37.7f,2.45f,35.45f),.19f,.17f,41,Vector3.up);
                joists.Beam(new Vector3(37.73f,1.81f,35.35f),new Vector3(37.73f,2.42f,34.62f),.13f,.11f,26);
                for(int i=0;i<9;i++)
                {
                    float z=37.43f+i*.116f;
                    joists.Beam(new Vector3(35.1f,.038f,z),new Vector3(37.98f,.038f,z),.055f,.10f,16+i,Vector3.up);
                }
            }
            else
            {
                for(int i=0;i<24;i++)
                {
                    float x=Mathf.Lerp(left+.01f,right-.012f,i/24f),w=(right-left)/24f-.012f;
                    float seam=start+2.4f+i%4*1.7f;
                    Vector3 P(float x1,float z) => new Vector3(x1,.026f+.01f*Mathf.Sin(i*1.17f),z);
                    foreach(var (a,b) in new[]{(start,seam-.014f),(seam+.014f,end)})
                        floor.Quad(P(x,a),P(x,b),P(x+w,b),P(x+w,a));
                }
                foreach(float z in new[]{20.82f,24.37f})
                {
                    joists.Beam(new Vector3(left+.03f,2.39f,z),new Vector3(right-.04f,2.49f,z+.15f),.29f,.31f,(int)(z*11),Vector3.up);
                    joists.Beam(new Vector3(left+.16f,.035f,z),new Vector3(left+.18f,2.41f,z),.29f,.30f,(int)z);
                    joists.Beam(new Vector3(left+.17f,1.72f,z),new Vector3(left+1.10f,2.42f,z+.025f),.23f,.24f,82);
                }
                var warm=new Vector3(35.66f,1.76f,22.4f);
                AddCage(room,warm,"Low lamp marking the bunks");
                TaskLight(room,warm,"Warm light at the bunks",5.1f,1.62f);
            }
            PlaceMesh(room,store?"Excavated store chamber":"Uneven rock around sleeping quarters",shell,rock);
            PlaceMesh(room,store?"Broken shale floor in the stores":"Long oak boards under the bunks",floor,store?shale:wood);
            PlaceMesh(room,store?"Heavy shelf frame and crate skid":"Through beams and wooden sleeping-room frames",joists,wood);
        }

        static void BoothFinish(Transform room,Material rock,Material shale,Material wood,Material iron)
        {
            var shell=new Faces(); var surround=new Faces();var trim=new Faces();var floor=new Faces();
            const float z=34.91f;
            RockWall(shell,new Vector3(-14.84f,0,z),new Vector3(-12.50f,0,z),3.55f,6.68f,.12f,65);
            RockWall(shell,new Vector3(-8.65f,0,z),new Vector3(-6.34f,0,z),3.55f,6.68f,.12f,71);
            RockWall(shell,new Vector3(-12.50f,0,z),new Vector3(-8.65f,0,z),6.07f,6.68f,.10f,77);
            RockWall(shell,new Vector3(-14.93f,0,44.02f),new Vector3(-14.93f,0,34.91f),3.56f,6.69f,.13f,93);
            RockWall(shell,new Vector3(-6.32f,0,34.91f),new Vector3(-6.32f,0,44.02f),3.56f,6.69f,.13f,102);
            foreach(float x in new[]{-12.62f,-8.53f})
            {
                surround.Beam(new Vector3(x,3.55f,35.11f),new Vector3(x-.02f,6.55f,35.16f),.33f,.29f,(int)(x*12));
                for(int j=0;j<3;j++)
                    trim.Box(new Vector3(x,4.40f+.77f*j,35.30f),new Vector3(.23f,.075f,.042f));
            }
            surround.Beam(new Vector3(-12.87f,6.33f,35.20f),new Vector3(-8.29f,6.36f,35.20f),.36f,.34f,11,Vector3.up);
            surround.Beam(new Vector3(-14.97f,6.32f,38.55f),new Vector3(-6.26f,6.48f,38.43f),.31f,.29f,24,Vector3.up);
            floor.Quad(new Vector3(-14.91f,3.567f,34.95f),new Vector3(-14.91f,3.567f,43.99f),
                new Vector3(-6.34f,3.567f,43.99f),new Vector3(-6.34f,3.567f,34.95f));
            PlaceMesh(room,"Booth rock jambs and deep walls",shell,rock);
            PlaceMesh(room,"Booth worn rock floor",floor,shale);
            PlaceMesh(room,"Railway timbers flank the booth window",surround,wood);
            PlaceMesh(room,"Black iron straps on the booth timbers",trim,iron);
        }

        static void ObserverFinish(Transform room,Material rock,Material wood)
        {
            var strata=new Faces();var timbers=new Faces();
            RockWall(strata,new Vector3(23.29f,0,56.80f),new Vector3(4.20f,0,56.80f),.015f,4.31f,.23f,163);
            // All new wood is inside the gallery, clear of the existing glazing, furniture, and the observer.
            foreach(float x in new[]{8.57f,12.96f,17.67f,22.23f})
                timbers.Beam(new Vector3(x,0,56.30f),new Vector3(x+.04f,4.10f,56.45f),.24f,.24f,(int)(x*14));
            timbers.Beam(new Vector3(4.21f,3.43f,56.32f),new Vector3(23.30f,3.55f,56.31f),.32f,.25f,45,Vector3.up);
            var p=new Vector3(15.98f,2.51f,54.61f);
            TaskLight(room,p,"Observer desk warm pool",3.5f,1.34f);
            PlaceMesh(room,"Faceted rear wall of the observation gallery",strata,rock);
            PlaceMesh(room,"Heavy uprights behind the observer glass",timbers,wood);
        }

        static void DeckFinish(Transform room,Material rock,Material wood,Material iron)
        {
            var shelter=new Faces();var anchors=new Faces();var planks=new Faces();var wall=new Faces();
            RockWall(wall,new Vector3(31.11f,0,43.52f),new Vector3(31.11f,0,50.98f),0,4.52f,.32f,248);
            foreach(float z in new[]{45.88f,50.63f})
            {
                shelter.Beam(new Vector3(30.72f,.014f,z),new Vector3(30.63f,3.64f,z-.08f),.34f,.35f,(int)z);
                shelter.Beam(new Vector3(30.68f,3.51f,z),new Vector3(24.79f,3.31f,z+.23f),.34f,.45f,(int)(z*5),Vector3.up);
                shelter.Beam(new Vector3(30.67f,2.66f,z),new Vector3(29.38f,3.48f,z+.035f),.22f,.25f,53);
                anchors.Box(new Vector3(30.45f,2.28f,z),new Vector3(.064f,.18f,.29f));
            }
            for(int i=0;i<20;i++)
            {
                float z=44.07f+i*.315f;
                // The boards end inside the deck, short of the bridge rail and doorway.
                planks.Beam(new Vector3(25.12f,.025f,z),new Vector3(30.77f,.024f,z+.04f*Mathf.Sin(i*2.7f)),
                    .047f,.288f,i+247,Vector3.up);
            }
            var p=new Vector3(25.18f,2.67f,45.95f);
            AddCage(room,p,"Lamp marks the edge of dispatch");
            TaskLight(room,p,"Dispatch edge amber pool",5.5f,1.72f);
            PlaceMesh(room,"Shale face at the end of the working deck",wall,rock);
            PlaceMesh(room,"Heavy cantilevered work-deck timbers",shelter,wood);
            PlaceMesh(room,"Iron joinery on the work-deck tips",anchors,iron);
            PlaceMesh(room,"Wet timber staging deck",planks,wood);
        }
    }
}
