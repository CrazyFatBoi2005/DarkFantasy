using System;
using System.Collections.Generic;
using System.Linq;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    public static partial class LowerBunkerMineCorridorPass
    {
        public const float LandingRise=2.10f;
        const string DescentName="12 | Winding mine descent and timbered lower rooms";
        static readonly Vector3[] Knots={
            new(0,LandingRise,3.14f),new(.05f,LandingRise,4.75f),new(.18f,LandingRise,6.20f),
            new(1.70f,LandingRise,7.50f),new(4.55f,1.94f,7.12f),new(8.04f,1.44f,4.36f),
            new(12.25f,.96f,4.28f),new(16.50f,.53f,6.97f),new(20.60f,.24f,7.43f),
            new(24.70f,.09f,6.26f),new(28.0f,.02f,6.48f),new(29.95f,0,8.70f),
            new(31.82f,0,12.14f),new(30.50f,0,15.20f),new(30,0,17.60f),new(30,0,20.10f),
            new(30.18f,0,24.40f),new(30.12f,0,27.75f),new(30,0,30.30f),new(30,0,32.90f),
            new(30.20f,0,36.50f),new(30,0,39.70f),new(30,0,42.72f)
        };

        struct Station
        {
            public Vector3 Floor, Right, Forward;
            public float Width;
            public Vector3 P(float x,float h)=>Floor+Right*x+Vector3.up*h;
        }

        static Station[] DescentStations()
        {
            var floor=new List<Vector3>();
            for(int i=0;i<Knots.Length-1;i++)
            {
                var a=Knots[Math.Max(i-1,0)]; var b=Knots[i]; var c=Knots[i+1]; var d=Knots[Math.Min(i+2,Knots.Length-1)];
                int n=Mathf.CeilToInt(Vector3.Distance(b,c)/.53f);
                for(int j=0;j<n;j++)
                {
                    float t=j/(float)n,tt=t*t;
                    var p=.5f*(2*b+(c-a)*t+(2*a-5*b+4*c-d)*tt+(3*b-a-3*c+d)*tt*t);
                    p.y=Mathf.SmoothStep(b.y,c.y,t);
                    // Keep doorway rows at the precise authored station; also keep the lift threshold square to its walls.
                    if(i==0) p.x=Mathf.SmoothStep(b.x,c.x,t);
                    floor.Add(p);
                }
            }
            floor.Add(Knots[^1]);
            return floor.Select((p,i)=>
            {
                var f=floor[Math.Min(i+1,floor.Count-1)]-floor[Math.Max(0,i-1)];
                f.y=0; f.Normalize();
                if(i==0||i==floor.Count-1||p.z>=16.5f&&p.z<21.2f||p.z>=29.8f&&p.z<34.1f)
                    f=Vector3.forward;
                // A wider threshold makes room for the lift call and its clearance.
                float width=p.x<1.4f?Mathf.Lerp(1.55f,1.30f,Mathf.InverseLerp(4.60f,6.6f,p.z)):1.30f;
                return new Station{Floor=p,Forward=f,Right=Vector3.Cross(Vector3.up,f),Width=width};
            }).ToArray();
        }

        static Transform Require(Transform root,string rel) => root.Find(rel) ??
            throw new InvalidOperationException("Missing bunker scene object: "+rel);

        [MenuItem("Dark Fantasy/Franks Conveyor/Install Winding Mine Descent")]
        public static void InstallDescent()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(scene.path!=FranksConveyorBuilder.ScenePath||scene.isDirty||EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open the saved FranksConveyor scene in Edit Mode.");
            var bunker=scene.GetRootGameObjects().Single(o=>o.name==LowerBunkerPass.RootName).transform;
            if(bunker.Find(DescentName))return;
            var prev=Require(bunker,RootName);
            var old=Require(bunker,"01 | Closed lift bypass and old barn branch");
            var architecture=Require(bunker,"10 | R2 vaulted stone, iron fronts and bridge joinery");
            var vault=Require(architecture,"01 | Joined low-poly barrel vault and masonry rhythm");
            var flags=Require(architecture,"04 | Irregular broad limestone floor flags/Flagstones").GetComponent<MeshFilter>();
            var accents=Require(bunker,"12 | Lower bunker rebuild/01 | Lift landing and narrow bypass");
            var fixtureRoot=Require(bunker,"10 | Lower bunker R2 dressing/Task lights | physical housings");
            var lift=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<RuneFreightLift>(true)).Single();
            var rows=DescentStations();

            Undo.IncrementCurrentGroup();
            int undo=Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Replace the bunker approach with a descending mine");
            try
            {
                var seal=Require(prev,"Sealed service door | rock-backed scenery");
                var route=Child(bunker,DescentName);
                Undo.RegisterCreatedObjectUndo(route.gameObject,"Install mine descent");
                var corridor=Child(route,"01 | S bends from the raised landing");
                var stone=Need<Material>(Art+"/Ash shale.mat");
                var wood=Need<Material>(Art+"/Soot-dark mine oak.mat");
                var floor=Need<Material>(Art+"/Packed floor shale.mat");

                foreach(Transform item in old.Cast<Transform>().ToArray())
                {
                    string n=item.name;
                    if(n=="East bypass | outer wall"&&item.localPosition.z>38)
                    {
                        Undo.RecordObject(item,"Keep the east wall only south of the new passage");
                        item.localPosition+=Vector3.forward*((42.72f-32.9f)*.5f);
                        item.localScale-=Vector3.forward*(42.72f-32.9f);
                        continue;
                    }
                    if(n.Contains("light",StringComparison.OrdinalIgnoreCase) || n=="Recessed stone frame to working deck")
                        continue;
                    Undo.DestroyObjectImmediate(item.gameObject);
                }
                Undo.DestroyObjectImmediate(vault.gameObject);
                Undo.DestroyObjectImmediate(Require(bunker,"North bypass | east stone endcap").gameObject);
                Undo.DestroyObjectImmediate(accents.gameObject);
                foreach(Transform ember in Require(bunker,"07 | First material and task light pass").Cast<Transform>().ToArray())
                    if(ember.localPosition.z<42&&ember.localPosition.y<3&&ember.localPosition.x<31)
                        Undo.DestroyObjectImmediate(ember.gameObject);
                foreach(Transform f in fixtureRoot.Cast<Transform>().ToArray())
                    if(f.localPosition.z<42&&f.localPosition.x<31&&f.localPosition.x>=0)
                        Undo.DestroyObjectImmediate(f.gameObject);
                KeepDeckFlagstones(flags);
                foreach(var r in old.GetComponentsInChildren<Renderer>(true))
                    if(r.transform.IsChildOf(Require(old,"Recessed stone frame to working deck")))
                    {Undo.RecordObject(r,"Replace stone arcade with mine shoring");r.enabled=false;}

                var sealSeat=rows.First(v=>v.Floor.x>4.7f);
                Undo.SetTransformParent(seal,corridor,"Fit sealed door to rock");
                Undo.RecordObject(seal,"Align service door to the left wall");
                seal.SetLocalPositionAndRotation(sealSeat.P(-sealSeat.Width+.12f,.015f),
                    Quaternion.LookRotation(-sealSeat.Right));
                Undo.DestroyObjectImmediate(prev.gameObject);
                RaiseLanding(bunker,lift,stone);

                BuildDescent(corridor,rows,stone,wood,floor);
                DressLowerRooms(route,stone,wood);
                Physics.SyncTransforms();
                foreach(var s in rows)
                {
                    var p=bunker.TransformPoint(s.Floor);
                    if(!Physics.Raycast(p+Vector3.up*.28f,Vector3.down,out var ground,.53f)||
                       Mathf.Abs(ground.point.y-p.y)>.08f)
                        throw new InvalidOperationException($"Missing walkable surface at {p:F2}");
                }
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Could not save the mine descent.");
                Undo.CollapseUndoOperations(undo);
                Debug.Log($"[DarkFantasy] Mine descent installed: {rows.Length} stations, {LandingRise:F2} m descent, "+
                    $"{route.GetComponentsInChildren<MeshFilter>().Sum(m=>m.sharedMesh.triangles.Length/3)} visible mesh triangles.");
            }
            catch { Undo.RevertAllDownToGroup(undo); throw; }
        }

        static void KeepDeckFlagstones(MeshFilter flags)
        {
            var original=flags.sharedMesh;
            var mesh=UnityEngine.Object.Instantiate(original);
            mesh.name="Work deck flagstones without old corridors";
            var v=mesh.vertices;
            var t=mesh.triangles;
            var keep=new List<int>();
            for(int i=0;i<t.Length;i+=3)
                if((v[t[i]].z+v[t[i+1]].z+v[t[i+2]].z)/3>42.6f)
                    keep.AddRange(new[]{t[i],t[i+1],t[i+2]});
            if(keep.Count==0||keep.Count==t.Length)throw new InvalidOperationException("Could not isolate work deck paving.");
            mesh.SetTriangles(keep,0);
            mesh.RecalculateBounds();
            string path=Art+"/"+mesh.name+".asset";
            var prior=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(prior){UnityEngine.Object.DestroyImmediate(mesh);mesh=prior;}
            else AssetDatabase.CreateAsset(mesh,path);
            Undo.RecordObject(flags,"Retain only the visible work deck flagstones");
            flags.sharedMesh=mesh;
        }

        [MenuItem("Dark Fantasy/Franks Conveyor/Repair Lower Lift and Mine Seams")]
        public static void RepairLowerSeams()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(scene.path!=FranksConveyorBuilder.ScenePath||scene.isDirty||EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open the saved FranksConveyor scene in Edit Mode.");
            var lift=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<RuneFreightLift>(true)).Single();
            Undo.IncrementCurrentGroup();
            int undo=Undo.GetCurrentGroup();
            try
            {
                var bunker=scene.GetRootGameObjects().Single(o=>o.name==LowerBunkerPass.RootName).transform;
                bool wallChanged=SealUnusedLowerOpening(lift);
                bool seamsChanged=JoinMineRooms(bunker);
                if(!wallChanged&&!seamsChanged)return;
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("Could not save the lower lift and mine seams.");
                Undo.CollapseUndoOperations(undo);
            }
            catch { Undo.RevertAllDownToGroup(undo); throw; }
        }

        static bool SealUnusedLowerOpening(RuneFreightLift lift)
        {
            var wall=Require(lift.transform.parent,"Shaft enclosure | south stonework");
            var collider=wall.GetComponent<BoxCollider>();
            var renderer=wall.GetComponent<MeshRenderer>();
            if(!renderer||!renderer.enabled)
                throw new InvalidOperationException("The shaft wall must be visible.");
            var dock=lift.Landing(false);
            var obsoleteGate=lift.transform.parent.Find("Lower landing rear gate/Lower landing front gate");
            float extension=renderer.bounds.min.y-(dock.y-.55f);
            if(extension>.01f)
            {
                Undo.RecordObject(wall,"Extend the shaft below the landing floor");
                var scale=wall.localScale;
                scale.y*=1f+extension/renderer.bounds.size.y;
                wall.localScale=scale;
                wall.position-=Vector3.up*(extension*.5f);
            }
            bool changed=extension>.01f||!collider||obsoleteGate;
            if(!collider)collider=Undo.AddComponent<BoxCollider>(wall.gameObject);
            if(obsoleteGate)Undo.DestroyObjectImmediate(obsoleteGate.gameObject);
            if(!collider.enabled||collider.isTrigger||renderer.bounds.min.y>=dock.y)
                throw new InvalidOperationException("The unused lower opening must be covered by solid stone.");
            return changed;
        }

        static void RaiseLanding(Transform bunker,RuneFreightLift lift,Material rock)
        {
            var liftRoom=lift.transform.parent;
            var so=new SerializedObject(lift);
            var stop=so.FindProperty("lower");
            if(Mathf.Abs(stop.vector3Value.y-bunker.position.y)>.02f)
                throw new InvalidOperationException("The old lower stop is not aligned to the bunker.");
            stop.vector3Value+=Vector3.up*LandingRise;
            so.ApplyModifiedProperties();

            foreach(Transform t in liftRoom)
            {
                if((t.name is "Stone threshold | fixed landing" or "Fixed landing stone finish") && t.position.y<bunker.position.y+.1f ||
                    t.name=="Lower landing rear gate" || t.name=="Call lift from pier")
                {
                    Undo.RecordObject(t,"Raise the lower gate, threshold and call control");
                    t.position+=Vector3.up*LandingRise;
                }
                if(t.name is "Shaft enclosure | north stonework" or "Shaft enclosure | south stonework")
                {
                    Undo.RecordObject(t,"Open head clearance at the raised lower landing");
                    t.localScale-=Vector3.up*LandingRise;
                    t.position+=Vector3.up*LandingRise*.5f;
                }
            }
            SealUnusedLowerOpening(lift);
            var mine=Require(bunker,DescentName+"/01 | S bends from the raised landing");
            var side=new Faces();
            // Cover the exposed foundation below the raised sill and join the larger stone gate to the smaller drift.
            foreach(float x in new[]{-2.15f,2.15f})
                side.Box(new Vector3(x,LandingRise+1.33f,3.22f),new Vector3(1.22f,2.66f,.39f));
            side.Box(new Vector3(0,LandingRise+2.99f,3.22f),new Vector3(5.5f,.65f,.39f));
            side.Box(new Vector3(0,LandingRise-1.05f,3.22f),new Vector3(5.50f,2.08f,.39f));
            PlaceMesh(mine,"Seated rock shoulders around the lift threshold",side,rock);
        }

        static bool Door(float z)=>(z>17.60f&&z<20.10f)||(z>30.30f&&z<32.90f);

        static readonly Vector2[] MineProfile={new Vector2(-1,-.1f),new Vector2(-1,.71f),new Vector2(-1,1.55f),
                new Vector2(-1,2.34f),new Vector2(-.77f,2.70f),new Vector2(-.34f,3.01f),
                new Vector2(.30f,2.98f),new Vector2(.78f,2.76f),new Vector2(1,2.34f),
                new Vector2(1,1.55f),new Vector2(1,.71f),new Vector2(1,-.1f)};

        static Vector3 RockPoint(Station[] rows,int i,int j)
        {
            var p=MineProfile[j];
            float outwards=.13f+.10f*Mathf.Sin(i*.72f+j*1.12f)+.035f*Mathf.Cos(i*1.91f-j*2.4f);
            float y=p.y;
            if(y>2.36f)y+=.079f*Mathf.Sin(i*1.21f+j*2.6f);
            if(y>.2f&&y<2.28f)y+=.136f*Mathf.Sin(i*.71f+j*1.69f);
            var s=rows[i];
            return s.P(p.x*s.Width+Mathf.Sign(p.x)*outwards,y);
        }

        static Vector3 RoomFloorEdge(Station[] rows,int i)
        {
            var edge=RockPoint(rows,i,MineProfile.Length-1);
            edge.y=rows[i].Floor.y+.014f+.016f*Mathf.Sin(i*1.9f+4*3.3f);
            return edge;
        }

        static bool JoinMineRooms(Transform bunker)
        {
            var passage=Require(bunker,DescentName+"/01 | S bends from the raised landing");
            const string joinName="Fitted thresholds and reveals to the east rooms";
            bool shellsChanged=false;
            var rooms=Require(bunker,RoomFinishName);
            foreach(var (path,store,name) in new[]{
                ("01 | Timber sleeping quarters/Uneven rock around sleeping quarters",false,"Sleeping room rock without folded header"),
                ("02 | Rock-cut provisions store/Excavated store chamber",true,"Store rock without folded header")})
            {
                var shell=Require(rooms,path).GetComponent<MeshFilter>();
                if(shell.sharedMesh.name==name)continue;
                Undo.RecordObject(shell,"Unfold the rock above the room doorway");
                shell.sharedMesh=BuildMesh(name,EastRoomShell(store));
                shellsChanged=true;
            }
            if(passage.Find(joinName))return shellsChanged;

            const float roomFace=31.65f;
            const float bedLift=.024f;
            var rows=DescentStations();
            var shale=Need<Material>(Art+"/Packed floor shale.mat");
            var rock=Need<Material>(Art+"/Ash shale.mat");
            var joint=Child(passage,joinName);
            Undo.RegisterCreatedObjectUndo(joint.gameObject,"Join the mine to the east rooms");
            var floor=new Faces();
            var sides=new Faces();

            foreach(var (start,end,roomX,roomY) in new[]{(17.60f,20.10f,roomFace+.01f,.026f),(30.30f,32.90f,roomFace,.023f)})
            {
                int a=Array.FindIndex(rows,r=>Mathf.Abs(r.Floor.z-start)<.001f);
                int b=Array.FindIndex(rows,r=>Mathf.Abs(r.Floor.z-end)<.001f);
                if(a<0||b<=a)throw new InvalidOperationException("Mine doorway stations are missing.");
                for(int i=a;i<b;i++)
                {
                    var e=RoomFloorEdge(rows,i)+Vector3.up*bedLift;
                    var f=RoomFloorEdge(rows,i+1)+Vector3.up*bedLift;
                    floor.Quad(e,f,new Vector3(roomX,roomY,f.z),new Vector3(roomX,roomY,e.z));
                    var h=RockPoint(rows,i,8);
                    var k=RockPoint(rows,i+1,8);
                    sides.Quad(k,h,new Vector3(roomFace+.014f,2.412f,h.z),new Vector3(roomFace+.014f,2.412f,k.z));
                }
                foreach(int i in new[]{a,b})
                {
                    float z=rows[i].Floor.z+(i==a?-.035f:.035f);
                    for(int j=8;j<MineProfile.Length-1;j++)
                    {
                        var top=RockPoint(rows,i,j);
                        var bottom=RockPoint(rows,i,j+1);
                        var rt=new Vector3(roomFace+.015f,j==8?2.412f:top.y,z);
                        var rb=new Vector3(roomFace+.015f,bottom.y,z);
                        if(i==a)sides.Quad(bottom,rb,rt,top);
                        else sides.Quad(rb,bottom,top,rt);
                    }
                }
            }
            PlaceMesh(joint,"Shale steps flush with the room floors",floor,shale);
            PlaceMesh(joint,"Solid rock behind both timber door frames",sides,rock);

            var bed=Require(passage,"One continuous sloping shale bed").GetComponent<MeshFilter>();
            ReplaceVisibleMesh(bed,"Shale corridor bed clear of room slabs",p=>
            {
                if(p.x>28f&&p.z>=16f&&p.z<=40f&&p.y>-.02f&&p.y<.04f)
                    p.y+=bedLift*Mathf.Min(Mathf.InverseLerp(16f,17.4f,p.z),Mathf.InverseLerp(40f,33f,p.z));
                return p;
            });

            var stores=Require(rooms,"02 | Rock-cut provisions store/Broken shale floor in the stores").GetComponent<MeshFilter>();
            ReplaceVisibleMesh(stores,"Store shale floor fitted to the doorway",p=>
                Mathf.Abs(p.x-roomFace)<.001f ? new Vector3(p.x,.023f,p.z) : p);

            var east=Require(bunker,"03 | Water hall and two tiers of pens/East high shell");
            var panel=east.GetComponent<MeshFilter>();
            if(panel&&east.GetComponent<MeshRenderer>().enabled)
            {
                // Keep the hall face and collision; tuck only the tunnel-facing side behind its shale.
                float limit=east.InverseTransformPoint(bunker.TransformPoint(new Vector3(28.04f,0,0))).x;
                ReplaceVisibleMesh(panel,"East cistern masonry behind the mine",p=>new Vector3(Mathf.Min(p.x,limit),p.y,p.z));
            }
            return true;
        }

        static void ReplaceVisibleMesh(MeshFilter filter,string name,Func<Vector3,Vector3> move)
        {
            var path=Art+"/"+name+".asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!mesh)
            {
                mesh=UnityEngine.Object.Instantiate(filter.sharedMesh);
                mesh.name=name;
                mesh.vertices=mesh.vertices.Select(move).ToArray();
                mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh,path);
            }
            Undo.RecordObject(filter,"Fit the visible geometry without changing collision");
            filter.sharedMesh=mesh;
        }

        static void BuildDescent(Transform parent,Station[] rows,Material rock,Material wood,Material shale)
        {
            var profile=MineProfile;
            var shell=new Faces();var bed=new Faces();var collision=new Faces();var timber=new Faces();
            var template=Need<GameObject>(Art+"/Hewn mine support.prefab");
            var floors=new[]{-1f,-.55f,0,.55f,1f};
            Vector3 Rock(int i,int j)=>RockPoint(rows,i,j);
            Vector3 Foot(int i,int j)
            {
                var s=rows[i];
                float y=.014f+(i==0||i==rows.Length-1?0:.016f*Mathf.Sin(i*1.9f+j*3.3f));
                if(j==0||j==floors.Length-1)
                {
                    var edge=Rock(i,j==0?0:profile.Length-1);
                    edge.y=s.Floor.y+y;
                    return edge;
                }
                return s.P(floors[j]*s.Width,y);
            }
            for(int i=0;i<rows.Length-1;i++)
            {
                var a=rows[i];var b=rows[i+1];var m=(a.Floor+b.Floor)*.5f;
                bool opening=m.x>29&&Door(m.z);
                for(int j=0;j<profile.Length-1;j++)
                {
                    if(opening&&j>=8)continue;
                    shell.Quad(Rock(i+1,j),Rock(i,j),Rock(i,j+1),Rock(i+1,j+1));
                }
                for(int j=0;j<floors.Length-1;j++)
                    bed.Quad(Foot(i,j),Foot(i+1,j),Foot(i+1,j+1),Foot(i,j+1));
                collision.Quad(a.P(-a.Width,0),b.P(-b.Width,0),b.P(b.Width,0),a.P(a.Width,0));
                collision.Quad(b.P(-b.Width,0),a.P(-a.Width,0),a.P(-a.Width,2.34f),b.P(-b.Width,2.34f));
                collision.Quad(a.P(-a.Width,2.48f),a.P(a.Width,2.48f),b.P(b.Width,2.48f),b.P(-b.Width,2.48f));
                if(!opening)
                    collision.Quad(a.P(a.Width,0),b.P(b.Width,0),b.P(b.Width,2.34f),a.P(a.Width,2.34f));
            }
            
            // Join the collision at the portals, without a lip or invisible obstruction.
            var threshold=Child(parent,"Continuous walkable grade and clear room doors");
            threshold.gameObject.AddComponent<MeshCollider>().sharedMesh=BuildMesh(threshold.name,collision,true);

            PlaceMesh(parent,"Continuous fractured shale walls and roof",shell,rock);

            foreach(float z in new[]{17.60f,20.10f,30.30f,32.90f})
            {
                var s=rows.Single(r=>Mathf.Abs(r.Floor.z-z)<.001f && r.Floor.x==30);
                var jamb=new Faces();
                jamb.Beam(s.P(s.Width+.13f,0),s.P(s.Width+.12f,2.37f),.26f,.23f,23);
                jamb.Box(s.P(s.Width+.20f,2.51f),new Vector3(.36f,.35f,.26f));
                PlaceMesh(parent,"Timber door jamb "+z.ToString("00.00",System.Globalization.CultureInfo.InvariantCulture),jamb,wood);
            }

            float walked=0,nextSupport=1.66f,nextTie=.65f;
            int support=0;
            for(int i=1;i<rows.Length-2;i++)
            {
                var s=rows[i];
                walked+=Vector3.Distance(s.Floor,rows[i-1].Floor);
                bool byDoor=s.Floor.x>29&&(Door(s.Floor.z-.55f)||Door(s.Floor.z+.55f));
                if(walked>=nextTie)
                {
                    nextTie=walked+.48f+.16f*Mathf.Abs(Mathf.Sin(i*1.37f));
                    var a=s.P(-s.Width+.15f,.022f);var b=s.P(s.Width-.15f,.018f)+s.Forward*(.05f*Mathf.Sin(i*2.2f));
                    timber.Beam(a,b,.08f,.19f+.045f*Mathf.Abs(Mathf.Sin(i*1.7f)),i,Vector3.up);
                    foreach(var endSeat in new[]{a,b})
                        bed.Beam(endSeat-Vector3.up*.085f,endSeat+Vector3.up*.029f,.24f,.215f,i+6);
                }
                if(walked<nextSupport||byDoor)continue;
                nextSupport=walked+2.65f+.55f*Mathf.Abs(Mathf.Sin(i*1.17f));
                float yaw=Quaternion.LookRotation(s.Forward).eulerAngles.y;
                var pos=s.Floor;
                PlaceShore(parent,template,pos,yaw,new Vector3((s.Width-.10f)/1.44f,.90f+.023f*Mathf.Sin(i*2f),.98f+.08f*Mathf.Cos(i)));
                if(support%3==0&&i+2<rows.Length-2&&Vector3.Dot(s.Right,rows[i+2].Right)>.97f)
                {
                    // The plank sits on the room side of the posts; the closest rock lies behind it, including at bends.
                    var e=rows[i+2];
                    for(int j=0;j<4;j++)
                        timber.Beam(s.P(-s.Width+.20f,.38f+.43f*j),e.P(-e.Width+.20f,.39f+.43f*j),
                            .26f,.085f,i+j,Vector3.up);
                }
                support++;
            }
            PlaceMesh(parent,"Wood crosspieces and inset timber lagging",timber,wood);
            PlaceMesh(parent,"One continuous sloping shale bed",bed,shale);

            var fixtures=Require(parent.parent.parent,"01 | Closed lift bypass and old barn branch").GetComponentsInChildren<Light>();
            var where=new[]{rows[4],rows.First(r=>r.Floor.x>14.0f),rows.First(r=>r.Floor.z>28.20f&&r.Floor.x>29f)};
            foreach(var (fixture,idx) in fixtures.Select((l,i)=>(l,i)))
            {
                var s=where[fixture.name=="Junction light"?0:fixture.name.Contains("North turn")?1:2];
                Undo.RecordObject(fixture.transform,"Fit task light to the descending route");
                fixture.transform.position=parent.TransformPoint(s.P(s.Width-.66f,2.00f));
                Undo.RecordObject(fixture,"Keep spare warm light in the mine");
                fixture.range=6.6f;fixture.intensity=1.75f;
                AddCage(parent,s.P(s.Width-.64f,2.06f),"Suspended amber cage "+idx);
            }
            var end=rows[^1];
            PlaceShore(parent,template,end.Floor,0,new Vector3(.86f,.91f,1));
            int lamp=0;
            foreach(var s in new[]{rows.First(r=>r.Floor.x>9.2f),rows.First(r=>r.Floor.x>23f),
                         rows.First(r=>r.Floor.z>11.3f),rows.First(r=>r.Floor.z>22f),rows.First(r=>r.Floor.z>37.2f)})
            {
                var p=s.P(s.Width-.64f,2.05f);
                AddCage(parent,p,"Amber mine cage "+lamp);
                TaskLight(parent,p,"Small gallery lamp "+lamp++,5.8f,1.05f);
            }
        }

        static void AddCage(Transform parent,Vector3 p,string name)
        {
            var lantern=Child(parent,name);
            lantern.localPosition=p;
            p=Vector3.zero;
            var iron=Need<Material>(Arch+"Black_iron.mat");
            var cage=new Faces(); var glass=new Faces();
            cage.Box(p+Vector3.up*.17f,new Vector3(.25f,.07f,.25f));
            cage.Box(p-Vector3.up*.16f,new Vector3(.23f,.055f,.23f));
            cage.Beam(p+Vector3.up*.20f,p+Vector3.up*.80f,.041f,.041f,29);
            foreach(float x in new[]{-.103f,.103f})
            foreach(float z in new[]{-.103f,.103f})
                cage.Box(p+new Vector3(x,0,z),new Vector3(.025f,.33f,.025f));
            glass.Box(p,new Vector3(.172f,.25f,.172f));
            var ember=Need<Material>("Assets/Game/Art/LowerBunkerR2/TaskLampR2.mat");
            PlaceMesh(lantern,"Forged mine lantern cage",cage,iron);PlaceMesh(lantern,"Mine lantern amber flame",glass,ember);
        }

        static void TaskLight(Transform parent,Vector3 pos,string name,float range,float intensity)
        {
            var t=Child(parent,name);t.localPosition=pos;
            var l=t.gameObject.AddComponent<Light>();l.type=LightType.Point;l.range=range;l.intensity=intensity;
            l.color=new Color(1,.64f,.32f);
        }

        static void DressLowerRooms(Transform route,Material rock,Material wood)
        {
            var floorplan=new[]{
                (name:"02 | Bunks and dry stores",walls:new[]{(39.0f,16.35f,27.44f,3.06f),(39.0f,29.65f,39.35f,3.07f)}),
                (name:"03 | Cistern walls and work deck",walls:new[]{(27.81f,10.20f,41.80f,7.07f),(-16.35f,16.20f,49.80f,7.07f),(31.22f,43.35f,51.2f,4.5f)}),
                (name:"04 | Inspection and staircase",walls:new[]{(-6.96f,44.85f,49.72f,5.65f),(-15.42f,35.0f,42.1f,6.60f)}),
                (name:"05 | Behind the observer glass",walls:new[]{(23.19f,52.0f,56.82f,4.27f)})
            };
            foreach(var zone in floorplan)
            {
                var group=Child(route,zone.name);
                var wall=new Faces();var supports=new Faces();
                foreach(var (x,start,end,top) in zone.walls)
                {
                    bool east=x>0; float direction=east?-1:1;
                    int n=Mathf.CeilToInt((end-start)/.83f);
                    Vector3 P(int i,int j)
                    {
                        float z=Mathf.Lerp(start,end,i/(float)n);
                        if(i>0&&i<n) z+=.15f*Mathf.Sin(i*2.21f+j*3.42f);
                        float height=top*(j/5f)+((j==0||j==5)?0:.23f*Mathf.Cos(i*2.12f-j*.8f));
                        float relief=.08f+.10f*Mathf.Abs(Mathf.Sin(i*1.61f+j*3.17f));
                        return new Vector3(x+direction*relief,height,z);
                    }
                    for(int i=0;i<n;i++)
                    for(int j=0;j<5;j++)
                    {
                        var a=P(i,j); var b=P(i+1,j); var c=P(i+1,j+1); var d=P(i,j+1);
                        if(east)wall.Quad(a,b,c,d);else wall.Quad(b,a,d,c);
                    }
                    for(int i=2;i<n-1;i+=5)
                    {
                        float z=Mathf.Lerp(start,end,i/(float)n);
                        // High braces sit on the room side of the render skin, away from the walking lanes and openings.
                        supports.Beam(new Vector3(x+direction*.25f,top*.64f,z),new Vector3(x+direction*.46f,top-.10f,z+.58f),
                            .20f,.15f,i+17);
                    }
                }
                PlaceMesh(group,group.name[..2]+" fractured lower rock",wall,rock);
                PlaceMesh(group,group.name[..2]+" seated timber braces",supports,wood);
            }
            var rooms=route.Find("02 | Bunks and dry stores");
            var bunks=new Faces();var stores=new Faces();
            foreach(float z in new[]{20.28f,24.65f})
            {
                bunks.Beam(new Vector3(32.00f,2.54f,z),new Vector3(38.86f,2.75f,z+.36f),.27f,.26f,(int)z,Vector3.up);
                bunks.Beam(new Vector3(38.80f,1.98f,z-.44f),new Vector3(37.84f,2.70f,z+.31f),.20f,.22f,16);
            }
            foreach(float z in new[]{32.55f,36.82f})
            {
                stores.Beam(new Vector3(32.04f,2.59f,z),new Vector3(38.93f,2.71f,z-.24f),.29f,.29f,(int)z,Vector3.up);
                stores.Beam(new Vector3(38.84f,.05f,z),new Vector3(38.80f,2.74f,z-.24f),.25f,.24f,(int)z+5);
                stores.Beam(new Vector3(38.74f,1.83f,z),new Vector3(37.86f,2.66f,z-.17f),.20f,.22f,28);
            }
            PlaceMesh(rooms,"Rough load beams above bunks",bunks,wood);
            PlaceMesh(rooms,"Timber lintels over the dry stores",stores,wood);

            var observer=route.Find("05 | Behind the observer glass");
            var header=new Faces();var rear=new Faces();
            header.Beam(new Vector3(4.20f,3.43f,56.65f),new Vector3(23.28f,3.50f,56.66f),.30f,.22f,32,Vector3.up);
            Vector3 Back(int i,int j) => new(4.29f+i*1.52f,.04f+j*1.10f+.12f*Mathf.Sin(i*1.62f+j),
                56.83f-.07f*Mathf.Abs(Mathf.Cos(i*1.2f+j*2.65f)));
            for(int i=0;i<12;i++)
            for(int j=0;j<4;j++)
                rear.Quad(Back(i,j),Back(i,j+1),Back(i+1,j+1),Back(i+1,j));
            PlaceMesh(observer,"Rear oak beam behind the observer glazing",header,wood);
            PlaceMesh(observer,"Uneven shale behind the observer",rear,rock);

            var booth=route.Find("04 | Inspection and staircase");
            var frame=new Faces();
            foreach(float x in new[]{-12.63f,-8.56f})
                frame.Beam(new Vector3(x,3.55f,34.88f),new Vector3(x-.045f,6.68f,34.90f),.25f,.23f,(int)(x*9));
            frame.Beam(new Vector3(-12.77f,6.30f,34.88f),new Vector3(-8.41f,6.43f,34.90f),.31f,.30f,34,Vector3.up);
            PlaceMesh(booth,"Timber surround outside the inspection aperture",frame,wood);

            var bridge=Child(route,"06 | Bridge underframe and pen sill");
            var struts=new Faces();var overhang=new Faces();
            Vector3 Roof(int i,int j) => new(6.10f+i*3.58f,
                6.15f+.77f*j+.39f*Mathf.Cos(i*1.50f+j*1.77f),
                27.82f+j*3.18f+.36f*Mathf.Sin(i*1.43f+j*2.8f));
            for(int i=0;i<6;i++)
            for(int j=0;j<3;j++)
                overhang.Quad(Roof(i,j),Roof(i+1,j),Roof(i+1,j+1),Roof(i,j+1));
            // Timber in the upper recess keeps both tiers visible from the work deck.
            foreach(float x in new[]{8.7f,15.25f,22.55f})
                struts.Beam(new Vector3(x,5.88f,27.86f),new Vector3(x+.22f,7.10f,31.72f),.32f,.33f,(int)x);
            PlaceMesh(bridge,"Cistern ceiling fractured above the pens",overhang,rock);
            foreach(float x in new[]{6.40f,9.60f})
            foreach(float z in new[]{33.2f,37.4f,41.2f})
            {
                float inward=x<8?1:-1;
                struts.Beam(new Vector3(x,-1.42f,z),new Vector3(x+inward*.85f,-.23f,z+.63f),.22f,.22f,(int)z);
                struts.Beam(new Vector3(x,-.36f,z-.81f),new Vector3(x,-.36f,z+.82f),.20f,.20f,(int)z+1);
            }
            PlaceMesh(bridge,"Tar-dark braces beneath the bridge",struts,wood);
        }
    }
}
